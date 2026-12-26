package main

import (
	"encoding/json"
	"strconv"
	"testing"
)

func TestLauncherAccess(t *testing.T) {
	p := testPanel(t)
	owner := p.login(t, "owner", panelOwnerPass, "owner")
	spec := Create{Settings: Settings{Label: "松林", Mode: "pause", Idle: 300}, NewName: "松林", Layout: "Forest", Cabins: 1, Launcher: true}
	var farm Summary
	if json.Unmarshal(p.request(t, owner, "farms", spec, 200).Body.Bytes(), &farm) != nil || !farm.Launcher {
		t.Fatal("launcher farm not persisted")
	}
	path := "farms/" + farm.ID + "/"
	play := map[string]string{"version": farm.Version, "harvest": ""}
	p.request(t, nil, path+"play", play, 401)
	for _, role := range []string{"viewer", "player"} {
		account := EditUser{User: User{Name: "tester" + role, Role: role}, Action: "create", Password: "synthetic-launcher-only"}
		p.request(t, owner, "accounts", account, 200)
		user := p.login(t, account.Name, account.Password, role)
		p.request(t, user, "farms", spec, 403)
		p.request(t, user, path+"start", struct{}{}, 403)
		p.request(t, user, path+"stop", struct{}{}, 403)
		if role == "viewer" {
			p.request(t, user, path+"play", play, 403)
			continue
		}
		p.request(t, user, "status", nil, 200)
		p.request(t, user, path+"play", play, 400)
		p.request(t, user, path+"export", nil, 403)
		p.request(t, user, "logout", struct{}{}, 200)
		p.request(t, user, path+"play", play, 401)
	}
	f := p.byID(farm.ID)
	if args := f.args("stop"); args[1] != "127.0.0.1:"+strconv.Itoa(farm.Port) || args[3] != "127.0.0.1" {
		t.Fatal("private backend exposed")
	}
}
