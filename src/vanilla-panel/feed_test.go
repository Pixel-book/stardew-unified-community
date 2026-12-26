package main

import (
	"crypto/ecdsa"
	"crypto/elliptic"
	"crypto/rand"
	"crypto/sha256"
	"crypto/x509"
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

func TestSelectedPackOnly(t *testing.T) {
	panel := testPanel(t)
	root := filepath.Join(panel.cfg.feedRoot(), "Example")
	if err := os.Mkdir(root, 0700); err != nil {
		t.Fatal(err)
	}
	key, err := ecdsa.GenerateKey(elliptic.P256(), rand.Reader)
	if err != nil {
		t.Fatal(err)
	}
	public, err := x509.MarshalPKIXPublicKey(&key.PublicKey)
	if err != nil {
		t.Fatal(err)
	}
	write := func(n string, b []byte) {
		t.Helper()
		if err := os.WriteFile(filepath.Join(root, n), b, 0600); err != nil {
			t.Fatal(err)
		}
	}
	archive := []byte("signed fixture bytes")
	data := []byte(fmt.Sprintf(`{"schemaVersion":1,"mods":[{"id":"QA.Asset","version":"1.0.0","packagePath":"mod-0001.zip","sha256":"%x","size":%d}]}`, sha256.Sum256(archive), len(archive)))
	hash := sha256.Sum256(data)
	r, s, err := ecdsa.Sign(rand.Reader, key, hash[:])
	if err != nil {
		t.Fatal(err)
	}
	sig := append(r.FillBytes(make([]byte, 32)), s.FillBytes(make([]byte, 32))...)
	write("manifest.json", data)
	write("manifest.pub", public)
	write("manifest.sig", sig)
	write("mod-0001.zip", archive)
	write("mod-9999.zip", []byte("not in the manifest"))
	write("config.json", []byte("private settings"))
	owner := panel.login(t, "owner", panelOwnerPass, "owner")
	var feeds []localPack
	if json.Unmarshal(panel.request(t, owner, "client-packs", nil, 200).Body.Bytes(), &feeds) != nil || len(feeds) != 1 || feeds[0].Count != 1 {
		t.Fatal("catalog")
	}
	farm := Create{Settings: Settings{Label: "Pine", Mode: "pause", Idle: 60}, NewName: "Pine", Layout: "Forest", Cabins: 2}
	var item Summary
	if json.Unmarshal(panel.request(t, owner, "farms", farm, 200).Body.Bytes(), &item) != nil {
		t.Fatal("create")
	}
	base := "client-packs/Example/"
	choose := "farms/" + item.ID + "/client-pack"
	panel.request(t, nil, base+"mod-0001.zip", nil, 401)
	panel.request(t, owner, base+"mod-0001.zip", nil, 404)
	panel.request(t, owner, choose, PackSettings{Launcher: true, Pack: &feeds[0].Feed}, 200)
	for _, role := range []string{"player", "viewer"} {
		u := EditUser{User: User{Name: "test" + role, Role: role}, Action: "create", Password: randomID(12)}
		panel.request(t, owner, "accounts", u, 200)
		ck := panel.login(t, u.Name, u.Password, role)
		panel.request(t, ck, "client-packs", nil, 403)
		if role == "viewer" {
			panel.request(t, ck, base+"manifest.json", nil, 404)
			continue
		}
		panel.request(t, ck, base+"config.json", nil, 404)
		panel.request(t, ck, base+"mod-9999.zip", nil, 404)
		panel.request(t, ck, base+"../accounts.json", nil, 404)
		panel.request(t, ck, base+"mod-0001.zip?token=test", nil, 404)
		got := panel.request(t, ck, base+"mod-0001.zip", nil, 200)
		if got.Body.String() != string(archive) || !strings.Contains(got.Header().Get("Cache-Control"), "no-store") {
			t.Fatal("wrong bytes/cache")
		}
		panel.request(t, ck, "logout", struct{}{}, 200)
		panel.request(t, ck, base+"mod-0001.zip", nil, 401)
	}
	write("manifest.sig", make([]byte, 64))
	if len(panel.listPacks()) != 0 {
		t.Fatal("bad signature listed")
	}
	panel.request(t, owner, base+"manifest.json", nil, 404)
	write("manifest.sig", sig)
	write("mod-0001.zip", []byte("truncated"))
	panel.request(t, owner, base+"manifest.json", nil, 404)
	write("mod-0001.zip", archive)
	panel.request(t, owner, base+"manifest.json", nil, 200)
	panel.request(t, owner, choose, PackSettings{}, 200)
	panel.request(t, owner, base+"mod-0001.zip", nil, 404)
}

func TestPanelCertificateAndIsolatedInit(t *testing.T) {
	c := panelConfig(t)
	if err := c.validate(); err != nil {
		t.Fatal(err)
	}
	if err := createCertificate(c); err != nil {
		t.Fatal(err)
	}
	if err := showCertificate(c); err != nil {
		t.Fatal(err)
	}
	info, err := os.Stat(c.TLSCert)
	if err != nil || info.ModTime().After(time.Now().Add(time.Minute)) {
		t.Fatal("not persisted")
	}
	path := filepath.Join(c.Data, "config.json")
	before, _ := os.ReadFile(c.TLSCert)
	if initialize(path, c.Game, c.Listen, c.Local, 24642, randomID(12)) == nil {
		t.Fatal("overwrote existing directory")
	}
	after, _ := os.ReadFile(c.TLSCert)
	if string(before) != string(after) || len(after) == 0 {
		t.Fatal("replaced key material")
	}
}
