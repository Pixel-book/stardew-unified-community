package main

import (
	"encoding/json"
	"strings"
	"testing"
)

func TestPackOwnershipAndPrivacy(t *testing.T) {
	p := testPanel(t)
	owner := p.login(t, "owner", panelOwnerPass, "owner")
	spec := Create{Settings: Settings{Label: "Valley", Mode: "pause", Idle: 30}, NewName: "Pine", Layout: "Forest", Cabins: 1, Launcher: true}
	var farm Summary
	if json.Unmarshal(p.request(t, owner, "farms", spec, 200).Body.Bytes(), &farm) != nil {
		t.Fatal("create")
	}
	base := "farms/" + farm.ID + "/"
	path := base + "client-pack"
	pack := ClientPack{URL: "https://mods.example.org/seed/1/", Pin: strings.Repeat("a", 64), RequiredHash: strings.Repeat("b", 64)}
	edit := PackSettings{Launcher: true, Pack: &pack}
	p.request(t, nil, path, edit, 401)
	p.request(t, owner, path, PackSettings{Pack: &pack}, 400)
	p.request(t, owner, path, edit, 200)
	for _, role := range []string{"player", "manager", "viewer"} {
		user := EditUser{User: User{Name: "qa" + role, Role: role}, Action: "create", Password: randomID(12)}
		p.request(t, owner, "accounts", user, 200)
		session := p.login(t, user.Name, user.Password, role)
		p.request(t, session, path, PackSettings{}, 403)
		body := p.request(t, session, "status", nil, 200).Body.String()
		for _, marker := range []string{p.cfg.PublicIP, "publicIP", "onlinePorts", "routes", "domains", "friends-secret", p.cfg.Data} {
			if strings.Contains(body, marker) {
				t.Errorf("%s sees private connection data: %s", role, marker)
			}
		}
		if !strings.Contains(body, pack.RequiredHash) || !strings.Contains(body, pack.URL) {
			t.Fatal("missing pack")
		}
		if role == "player" {
			reply := p.request(t, session, base+"play", map[string]string{"version": farm.Version, "requiredHash": strings.Repeat("c", 64)}, 400)
			if !strings.Contains(reply.Body.String(), "整合包已变化") {
				t.Fatal("missing pack rejection")
			}
		}
	}
	if !strings.Contains(p.request(t, owner, "status", nil, 200).Body.String(), p.cfg.PublicIP) {
		t.Fatal("owner lost private route controls")
	}
	restored, err := openPanel(p.cfg)
	if err != nil {
		t.Fatal(err)
	}
	f := restored.byID(farm.ID)
	if f == nil || f.spec.Pack == nil || *f.spec.Pack != pack {
		t.Fatal("not restored")
	}
	f.proc = &process{}
	if f.setPack(PackSettings{}) == nil {
		t.Fatal("edited while running")
	}
	f.proc = nil
	f.live.Players = 1
	if f.setPack(PackSettings{}) == nil {
		t.Fatal("edited with connected player")
	}
	f.live.Players = 0
	if err = f.setPack(PackSettings{}); err != nil || f.spec.Pack != nil || f.spec.Launcher {
		t.Fatal("unsetting pack", err)
	}
}

func TestPackURLAndHashes(t *testing.T) {
	good := ClientPack{URL: "https://mods.example.org/release/", Pin: strings.Repeat("a", 64), RequiredHash: strings.Repeat("b", 64)}
	for _, url := range []string{"http://mods.example.org/", "https://mods.example.org/missing-slash", "https://example.org/?key=test", "https://login@example.org/", "https://example.org/#fragment", "https://example.org/?", "https:///nohost/"} {
		bad := good
		bad.URL = url
		if bad.validate() == nil {
			t.Error("accepted", url)
		}
	}
	missing := good
	missing.RequiredHash = ""
	if missing.validate() == nil {
		t.Fatal("no version pin")
	}
}
