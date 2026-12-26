package main

import (
	"embed"
	"encoding/json"
	"errors"
	"fmt"
	"io/fs"
	"log"
	"mime"
	"net/http"
	"net/netip"
	"os"
	"path/filepath"
	"strings"

	"stardew-unified/vanilla-panel/internal/addons"
)

//go:embed web/*
var resources embed.FS

func respond(w http.ResponseWriter, status int, v any) {
	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	w.WriteHeader(status)
	_ = json.NewEncoder(w).Encode(v)
}
func fail(w http.ResponseWriter, status int, message string) {
	respond(w, status, map[string]string{"error": message})
}
func bind(w http.ResponseWriter, r *http.Request, dest any) error {
	typ, _, _ := mime.ParseMediaType(r.Header.Get("Content-Type"))
	if typ != "application/json" || decode(http.MaxBytesReader(w, r.Body, 16384), dest) != nil {
		return errors.New("提交格式不正确，请刷新面板再试")
	}
	return nil
}
func (p *Panel) handler() http.Handler {
	root, _ := fs.Sub(resources, "web")
	static := http.FileServer(http.FS(root))
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("X-Content-Type-Options", "nosniff")
		w.Header().Set("Referrer-Policy", "no-referrer")
		w.Header().Set("X-Frame-Options", "DENY")
		w.Header().Set("Permissions-Policy", "camera=(), microphone=(), geolocation=()")
		w.Header().Set("Content-Security-Policy", "default-src 'self'; img-src 'self' data:; connect-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'; form-action 'self'")
		w.Header().Set("Cache-Control", "no-store")
		addr, err := netip.ParseAddrPort(r.RemoteAddr)
		if err != nil || !(p.cfg.lan.Contains(addr.Addr().Unmap()) || addr.Addr().IsLoopback()) || r.Host != p.cfg.Listen || r.TLS == nil {
			fail(w, 403, "请用安装时的局域网地址打开面板")
			return
		}
		if !strings.HasPrefix(r.URL.Path, "/api/") {
			switch r.URL.Path {
			case "/", "/index.html", "/app.js", "/app.css", "/farm.svg", "/mark.svg", "/icons.svg":
				static.ServeHTTP(w, r)
			default:
				http.NotFound(w, r)
			}
			return
		}
		if r.Method != "GET" && r.Method != "POST" {
			w.Header().Set("Allow", "GET, POST")
			fail(w, 405, "不支持这个操作")
			return
		}
		if r.Method == "POST" && (r.Header.Get("Origin") != "https://"+p.cfg.Listen || r.Header.Get("X-Farm-Panel") != "1") {
			fail(w, 403, "请从面板页面提交操作")
			return
		}
		if r.URL.Path == "/api/login" && r.Method == "POST" {
			var creds struct {
				Name     string `json:"name"`
				Password string `json:"password"`
			}
			if err := bind(w, r, &creds); err != nil {
				fail(w, 400, err.Error())
				return
			}
			user, status := p.auth.login(w, r, creds.Name, creds.Password)
			if status == 429 {
				fail(w, 429, "尝试次数过多，请稍后再试")
				return
			}
			if status != 200 {
				fail(w, 401, "账号或密码不正确")
				return
			}
			respond(w, 200, user)
			return
		}
		user, ok := p.auth.current(r)
		if r.Method == "GET" && r.URL.Path == "/api/session" {
			respond(w, 200, map[string]bool{"active": ok})
			return
		}
		if !ok {
			fail(w, 401, "请先登录")
			return
		}
		if r.Method == "GET" {
			p.read(w, r, user)
			return
		}
		payload, err := p.write(w, r, user)
		// Log action, actor and outcome only. Request bodies can contain secrets.
		log.Printf("actor=%s action=%s success=%t", user.Name, safeAction(r.URL.Path), err == nil)
		if err != nil {
			if errors.Is(err, noAccess) {
				fail(w, 403, noAccess.Error())
			} else {
				fail(w, 400, err.Error())
			}
			return
		}
		if payload == nil {
			payload = map[string]bool{"ok": true}
		}
		respond(w, 200, payload)
	})
}

var noAccess = errors.New("当前账号没有这个权限")

func safeAction(path string) string {
	parts := strings.Split(path, "/")
	if len(parts) > 0 && userPattern.MatchString(parts[len(parts)-1]) {
		return parts[len(parts)-1]
	}
	return "other"
}

func (p *Panel) read(w http.ResponseWriter, r *http.Request, u User) {
	if r.URL.Path == "/api/client-packs" {
		if u.Role != "owner" {
			fail(w, 403, noAccess.Error())
			return
		}
		respond(w, 200, p.listPacks())
		return
	}
	if strings.HasPrefix(r.URL.Path, packAPI) {
		p.servePack(w, r, u)
		return
	}
	if u.Role == "player" && r.URL.Path != "/api/status" {
		fail(w, 403, noAccess.Error())
		return
	}
	if r.URL.Path == "/api/status" {
		list := []Summary{}
		for _, f := range p.list() {
			item := f.summary(u.Role == "owner")
			if u.Role == "player" {
				item.Activity = nil
				item.Mods = nil
				item.Save = Summary{}.Save
			}
			list = append(list, item)
		}
		catalog, err := addons.Catalog(p.cfg.Addons)
		data := map[string]any{"user": u, "farms": list, "address": p.cfg.address(),
			"addons": catalog, "addonWarning": err != nil, "layouts": layouts}
		if u.Role == "owner" {
			data["publicIP"] = p.cfg.PublicIP
			data["routes"] = p.cfg.Routes
			data["onlinePorts"] = p.cfg.liveRoutes()
			data["users"] = p.auth.list()
			data["domains"] = p.cfg.Domains
			data["archived"] = p.archived()
		}
		respond(w, 200, data)
		return
	}
	parts := strings.Split(strings.TrimPrefix(r.URL.Path, "/api/farms/"), "/")
	if !strings.HasPrefix(r.URL.Path, "/api/farms/") || len(parts) != 2 {
		fail(w, 404, "找不到此页面")
		return
	}
	f := p.byID(parts[0])
	if f == nil {
		fail(w, 404, "找不到这座农场")
		return
	}
	switch parts[1] {
	case "backups":
		respond(w, 200, f.backups())
	case "download":
		if u.Role != "owner" {
			fail(w, 403, noAccess.Error())
			return
		}
		file, name, err := f.download(r.URL.Query().Get("key"))
		if err != nil {
			fail(w, 409, err.Error())
			return
		}
		defer file.Close()
		info, err := file.Stat()
		if err != nil {
			fail(w, 409, "无法读取备份")
			return
		}
		w.Header().Set("Content-Disposition", fmt.Sprintf(`attachment; filename="%s"`, name))
		w.Header().Set("Content-Type", "application/zip")
		http.ServeContent(w, r, name, info.ModTime(), file)
	default:
		fail(w, 404, "找不到此页面")
	}
}
func (p *Panel) write(w http.ResponseWriter, r *http.Request, u User) (any, error) {
	owner := u.Role == "owner"
	path := r.URL.Path
	switch path {
	case "/api/logout":
		p.auth.logout(w, r)
		return nil, nil
	case "/api/accounts":
		var v EditUser
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		if !owner && (v.Action != "password" || v.Name != u.Name) {
			return nil, noAccess
		}
		return nil, p.auth.edit(u, v)
	case "/api/import":
		if !owner {
			return nil, noAccess
		}
		return p.preview(w, r)
	case "/api/discard":
		if !owner {
			return nil, noAccess
		}
		var v struct {
			Ticket string `json:"ticket"`
		}
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		if !idPattern.MatchString(v.Ticket) {
			return nil, errors.New("预检编号无效")
		}
		p.upload.Lock()
		defer p.upload.Unlock()
		if os.RemoveAll(filepath.Join(p.incoming(), v.Ticket)) != nil {
			return nil, errors.New("暂存文件保留至预检过期")
		}
		return nil, nil
	case "/api/farms":
		if !owner {
			return nil, noAccess
		}
		var v Create
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		f, err := p.create(v)
		if err != nil {
			return nil, err
		}
		return f.summary(true), nil
	case "/api/unarchive":
		if !owner {
			return nil, noAccess
		}
		var v struct {
			ID string `json:"id"`
		}
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		return nil, p.unarchive(v.ID)
	}
	parts := strings.Split(strings.TrimPrefix(path, "/api/farms/"), "/")
	if !owner && u.Role != "manager" && !(u.Role == "player" && len(parts) == 2 && parts[1] == "play") {
		return nil, noAccess
	}
	if !strings.HasPrefix(path, "/api/farms/") || len(parts) != 2 {
		return nil, errors.New("操作不存在")
	}
	f := p.byID(parts[0])
	if f == nil {
		return nil, errors.New("找不到这座农场")
	}
	switch parts[1] {
	case "play":
		var req struct {
			Version      string `json:"version"`
			Harvest      string `json:"harvest"`
			RequiredHash string `json:"requiredHash"`
		}
		if err := bind(w, r, &req); err != nil {
			return nil, err
		}
		ip, err := netip.ParseAddrPort(r.RemoteAddr)
		if err != nil || !p.cfg.lan.Contains(ip.Addr().Unmap()) {
			return nil, noAccess
		}
		f.mu.Lock()
		defer f.mu.Unlock()
		if (f.spec.Pack != nil && f.spec.Pack.RequiredHash != req.RequiredHash) || (f.spec.Pack == nil && req.RequiredHash != "") {
			return nil, errors.New("整合包已变化，请重新同步")
		}
		if !f.active() || f.proc.stopping || f.spec.Version != req.Version || f.spec.Harvest != req.Harvest {
			return nil, errors.New("房间已关闭或存档、模组发生变化，请刷新")
		}
		if f.spec.Launcher && (f.lanGate == nil || !f.lanGate.Grant(ip.Addr().Unmap(), u.Name)) {
			return nil, errors.New("联机入口暂不可用")
		}
		return map[string]any{"port": f.spec.Port, "user": u.Name}, nil
	case "start":
		return nil, f.start(true)
	case "stop":
		return nil, f.stop(true, false)
	}
	if !owner {
		return nil, noAccess
	}
	switch parts[1] {
	case "client-pack":
		var edit PackSettings
		if err := bind(w, r, &edit); err != nil {
			return nil, err
		}
		return nil, f.setPack(edit)
	case "settings":
		var v Settings
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		return nil, f.settings(v)
	case "route":
		var v struct {
			On     bool   `json:"on"`
			Port   int    `json:"port"`
			Domain string `json:"domain"`
		}
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		return nil, p.configureRoute(f, v.On, v.Port, v.Domain)
	case "friend":
		var v struct {
			IP     string `json:"ip"`
			Name   string `json:"name"`
			Remove bool   `json:"remove"`
		}
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		return nil, f.friend(v.IP, v.Name, v.Remove)
	case "addon":
		var v struct {
			ID   string `json:"id"`
			Hash string `json:"hash"`
			On   bool   `json:"on"`
		}
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		return nil, f.addon(v.ID, v.Hash, v.On)
	case "restore":
		var v struct {
			Key string `json:"key"`
		}
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		return nil, f.restore(v.Key)
	case "archive":
		var v struct {
			Label string `json:"label"`
		}
		if err := bind(w, r, &v); err != nil {
			return nil, err
		}
		return nil, p.archiveFarm(f, v.Label)
	default:
		return nil, errors.New("找不到这个操作")
	}
}
