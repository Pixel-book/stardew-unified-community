package main

import (
	"bytes"
	"encoding/json"
	"net/http"
	"net/http/httptest"
	"path/filepath"
	"strings"
	"testing"
)

func panelConfig(t *testing.T) Config {
	dir := t.TempDir()
	return Config{
		Listen: "192.168.17.5:8443", Local: "192.168.17.0/24", Data: dir, FirstPort: 24642,
		Engine: filepath.Join(dir, "engine"), Dotnet: filepath.Join(dir, "dotnet"), Game: filepath.Join(dir, "game"),
		Addons: filepath.Join(dir, "addons"), TLSCert: filepath.Join(dir, "panel.crt"), TLSKey: filepath.Join(dir, "panel.key"),
		PublicIP: "203.0.113.8", RouteStatus: filepath.Join(dir, "route.json"), RouteRequest: filepath.Join(dir, "request.json"),
		Routes: []Route{{Public: 24642, Gate: 24643}, {Public: 24644, Gate: 24645}}, Domains: []string{"farm.example"},
	}
}

func TestPanelConfig(t *testing.T) {
	c := panelConfig(t)
	if err := c.validate(); err != nil {
		t.Fatal(err)
	}
	if !c.hostPermitted("s-1.farm.example") {
		t.Fatal("configured subdomain rejected")
	}
	for _, name := range []string{"farm.example", "x.y.farm.example", "notfarm.example", "a.farm.example.org", "-a.farm.example", strings.Repeat("a", 64) + ".farm.example"} {
		if c.hostPermitted(name) {
			t.Errorf("unexpected allowed domain %q", name)
		}
	}
	for _, tc := range []struct {
		listen, lan string
		valid       bool
	}{
		{"127.0.0.1:8443", "127.0.0.0/8", true},
		{"10.1.1.1:8443", "10.0.0.0/8", true},
		{"172.16.1.1:8443", "172.16.0.0/12", true},
		{"0.0.0.0:8443", "0.0.0.0/0", false},
		{"203.0.113.8:8443", "203.0.113.0/24", false},
		{"192.168.17.5:8443", "192.168.18.0/24", false},
		{"192.168.17.5:8443", "192.168.0.0/15", false},
		{"192.168.17.5:443", "192.168.17.0/24", false},
	} {
		v := c
		v.Listen, v.Local = tc.listen, tc.lan
		if err := v.validate(); (err == nil) != tc.valid {
			t.Errorf("%s %s: %v", v.Listen, v.Local, err)
		}
	}
	for name, change := range map[string]func(*Config){
		"route files overlap": func(v *Config) { v.RouteRequest = v.RouteStatus },
		"low port":            func(v *Config) { v.FirstPort = 1023 },
		"high port":           func(v *Config) { v.FirstPort = 60001 },
		"overflow":            func(v *Config) { v.Routes = []Route{{Public: 65536, Gate: 2222}} },
		"duplicate":           func(v *Config) { v.Routes = []Route{{Public: 2222, Gate: 3333}, {Public: 3333, Gate: 4444}} },
		"gate":                func(v *Config) { v.Routes = []Route{{Public: 2222, Gate: 2222}} },
		"relative dir":        func(v *Config) { v.Data = "temp" },
		"ip as domain":        func(v *Config) { v.Domains = []string{"192.168.17.5"} },
		"invalid address":     func(v *Config) { v.PublicIP = "0.0.0.0" },
	} {
		v := c
		change(&v)
		if v.validate() == nil {
			t.Errorf("accepted %s", name)
		}
	}
}

const panelOwnerPass = "synthetic-owner-pass"

type panelFixture struct {
	*Panel
	http.Handler
}

func testPanel(t *testing.T) panelFixture {
	t.Helper()
	c := panelConfig(t)
	if err := c.validate(); err != nil {
		t.Fatal(err)
	}
	path := filepath.Join(c.Data, "accounts.json")
	if err := setupOwner(path, panelOwnerPass); err != nil {
		t.Fatal(err)
	}
	if err := setupOwner(path, "replacement-password"); err == nil {
		t.Fatal("overwrote existing owner")
	}
	p, err := openPanel(c)
	if err != nil {
		t.Fatal(err)
	}
	return panelFixture{p, p.handler()}
}

// Requests never leave the Go handler. HTTPS state comes from httptest.
func (p panelFixture) request(t *testing.T, ck *http.Cookie, path string, body any, want int, edit ...func(*http.Request)) *httptest.ResponseRecorder {
	t.Helper()
	method := "GET"
	var buf bytes.Buffer
	if body != nil {
		method = "POST"
		if err := json.NewEncoder(&buf).Encode(body); err != nil {
			t.Fatal(err)
		}
	}
	origin := "https://" + p.cfg.Listen
	r := httptest.NewRequest(method, origin+"/api/"+path, &buf)
	r.RemoteAddr = "192.168.17.8:55300"
	if ck != nil {
		r.AddCookie(ck)
	}
	if method == "POST" {
		r.Header.Set("Content-Type", "application/json")
		r.Header.Set("Origin", origin)
		r.Header.Set("X-Farm-Panel", "1")
	}
	for _, change := range edit {
		change(r)
	}
	w := httptest.NewRecorder()
	p.ServeHTTP(w, r)
	if w.Code != want {
		t.Fatalf("%s %s got %d, want %d: %s", method, path, w.Code, want, w.Body.String())
	}
	return w
}

func (p panelFixture) login(t *testing.T, name, pass, role string) *http.Cookie {
	t.Helper()
	w := p.request(t, nil, "login", map[string]string{"name": name, "password": pass}, 200)
	var user User
	if json.Unmarshal(w.Body.Bytes(), &user) != nil || user != (User{Name: name, Role: role}) {
		t.Fatal("wrong login identity")
	}
	cookies := w.Result().Cookies()
	if len(cookies) != 1 {
		t.Fatal("expected one session cookie")
	}
	ck := cookies[0]
	if ck.Name != "__Host-farm" || ck.Value == "" || !ck.Secure || !ck.HttpOnly || ck.SameSite != http.SameSiteStrictMode || ck.Path != "/" || ck.Domain != "" || ck.MaxAge <= 0 {
		t.Fatal("unexpected session cookie attributes")
	}
	return ck
}

func TestPanelSession(t *testing.T) {
	p := testPanel(t)
	checkSession := func(cookie *http.Cookie, active bool) {
		t.Helper()
		w := p.request(t, cookie, "session", nil, 200)
		var response map[string]bool
		if json.Unmarshal(w.Body.Bytes(), &response) != nil || len(response) != 1 {
			t.Fatal("expected only the session flag")
		}
		if got, ok := response["active"]; !ok || got != active {
			t.Fatalf("session flag should be %v", active)
		}
	}
	checkSession(nil, false)
	p.request(t, nil, "status", nil, 401)
	owner := p.login(t, "owner", panelOwnerPass, "owner")
	checkSession(owner, true)
	for _, edit := range []func(*http.Request){
		func(r *http.Request) { r.TLS = nil },
		func(r *http.Request) { r.RemoteAddr = "192.168.18.8:55300" },
		func(r *http.Request) { r.Host = "other.example" },
		func(r *http.Request) { r.Header.Del("Origin") },
		func(r *http.Request) { r.Header.Set("Origin", "https://other.example") },
		func(r *http.Request) { r.Header.Del("X-Farm-Panel") },
	} {
		p.request(t, owner, "logout", struct{}{}, 403, edit)
	}
	p.request(t, owner, "status", nil, 200)
	w := p.request(t, owner, "logout", struct{}{}, 200)
	cookies := w.Result().Cookies()
	if len(cookies) != 1 || cookies[0].Name != owner.Name || cookies[0].MaxAge >= 0 {
		t.Fatal("logout did not clear cookie")
	}
	p.request(t, owner, "status", nil, 401)
	checkSession(owner, false)
}

func (p panelFixture) createFarm(t *testing.T, owner *http.Cookie, label string) Summary {
	t.Helper()
	v := Create{Settings: Settings{Label: label, Mode: "pause", Idle: 300}, NewName: "青谷", Layout: "Forest", Cabins: 2}
	w := p.request(t, owner, "farms", v, 200)
	var farm Summary
	if err := json.Unmarshal(w.Body.Bytes(), &farm); err != nil {
		t.Fatal(err)
	}
	if !idPattern.MatchString(farm.ID) || farm.Enabled || farm.Running || farm.Live.Phase != "off" || farm.Label != label || farm.NewName != v.NewName || farm.Layout != v.Layout || farm.Cabins != 2 {
		t.Fatal("new farm settings mismatch")
	}
	return farm
}

func TestPanelPermissions(t *testing.T) {
	imported := newFarm(panelConfig(t), Spec{Source: strings.Repeat("f", 64)})
	if imported.summary(false).Source != "" || imported.summary(true).Source == "" {
		t.Fatal("only the owner needs original archive metadata")
	}
	p := testPanel(t)
	owner := p.login(t, "owner", panelOwnerPass, "owner")
	f := p.createFarm(t, owner, "青谷")
	path := "farms/" + f.ID + "/"
	p.request(t, owner, path+"friend", map[string]string{"ip": "192.168.17.22", "name": "guest"}, 200)
	v := EditUser{User: User{Name: "helper", Role: "viewer"}, Action: "create", Password: "synthetic-viewer-pass"}
	p.request(t, owner, "accounts", v, 200)
	p.request(t, owner, "accounts", EditUser{User: User{Name: "owner"}, Action: "remove"}, 400)
	w := p.request(t, owner, "status", nil, 200)
	var status struct {
		Users []User
		Farms []Summary
	}
	if json.Unmarshal(w.Body.Bytes(), &status) != nil || len(status.Users) != 2 || len(status.Farms) != 1 || len(status.Farms[0].Friends) != 1 {
		t.Fatal("owner status missing users or friends")
	}
	viewer := p.login(t, v.Name, v.Password, "viewer")
	limited := func(ck *http.Cookie, role string) {
		t.Helper()
		w := p.request(t, ck, "status", nil, 200)
		var s struct {
			User                     User
			Farms                    []Summary
			Users, Domains, Archived json.RawMessage
		}
		if json.Unmarshal(w.Body.Bytes(), &s) != nil || s.User.Role != role || len(s.Farms) != 1 || s.Farms[0].ID != f.ID || len(s.Farms[0].Friends) != 0 || s.Users != nil || s.Domains != nil || s.Archived != nil {
			t.Fatalf("unexpected status for %s", role)
		}
		p.request(t, ck, path+"backups", nil, 200)
		p.request(t, ck, path+"download", nil, 403)
		p.request(t, ck, "accounts", v, 403)
		for _, action := range []string{"farms", "import", "unarchive", path + "settings", path + "archive", path + "restore", path + "friend", path + "addon", path + "route"} {
			p.request(t, ck, action, struct{}{}, 403)
		}
	}
	limited(viewer, "viewer")
	p.request(t, viewer, path+"stop", struct{}{}, 403)
	change := EditUser{Action: "password", User: v.User, Old: v.Password, Password: "synthetic-changed-pass"}
	change.Role = "manager"
	p.request(t, viewer, "accounts", change, 200)
	p.request(t, viewer, "status", nil, 401)
	viewer = p.login(t, v.Name, change.Password, "viewer")
	v.Action = "role"
	v.Role = "manager"
	p.request(t, owner, "accounts", v, 200)
	p.request(t, viewer, "status", nil, 401)
	manager := p.login(t, v.Name, change.Password, "manager")
	limited(manager, "manager")
	p.request(t, manager, path+"stop", struct{}{}, 200)
	v.Action = "remove"
	p.request(t, owner, "accounts", v, 200)
	p.request(t, manager, "status", nil, 401)
	a, err := readAccounts(filepath.Join(p.cfg.Data, "accounts.json"))
	if err != nil || len(a.list()) != 1 {
		t.Fatal("account removal was not persisted")
	}
}

func TestPanelArchive(t *testing.T) {
	p := testPanel(t)
	owner := p.login(t, "owner", panelOwnerPass, "owner")
	first := p.createFarm(t, owner, "山谷")
	second := p.createFarm(t, owner, "海湾")
	used := map[int]bool{}
	for _, r := range p.cfg.Routes {
		used[r.Gate] = true
	}
	for _, port := range []int{first.Port, first.Backend, second.Port, second.Backend} {
		if port < 1024 || port > 65535 || used[port] {
			t.Fatalf("invalid or duplicate port %d", port)
		}
		used[port] = true
	}
	action := "farms/" + first.ID + "/archive"
	p.request(t, owner, action, map[string]string{"label": second.Label}, 400)
	if len(p.list()) != 2 {
		t.Fatal("wrong confirmation archived a farm")
	}
	p.request(t, owner, action, map[string]string{"label": first.Label}, 200)
	if all := p.archived(); len(all) != 1 || all[0].ID != first.ID || p.byID(first.ID) != nil {
		t.Fatal("archive mismatch")
	}
	reopened, err := openPanel(p.cfg)
	if err != nil {
		t.Fatal(err)
	}
	p = panelFixture{reopened, reopened.handler()}
	p.request(t, owner, "status", nil, 401)
	owner = p.login(t, "owner", panelOwnerPass, "owner")
	p.request(t, owner, "unarchive", map[string]string{"id": first.ID}, 200)
	p.request(t, owner, "unarchive", map[string]string{"id": first.ID}, 400)
	if len(p.archived()) != 0 || len(p.list()) != 2 || p.byID(first.ID) == nil {
		t.Fatal("restore mismatch")
	}
	restored := p.byID(first.ID).summary(true)
	if restored.Version != first.Version || restored.Settings != first.Settings || restored.Running || restored.Enabled || restored.Public != 0 || restored.Domain != "" {
		t.Fatal("restored farm should preserve settings and stay offline")
	}
	if _, err := openPanel(p.cfg); err != nil {
		t.Fatal(err)
	}
}
