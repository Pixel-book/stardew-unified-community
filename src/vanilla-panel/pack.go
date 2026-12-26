package main

import (
	"errors"
	"net/url"
	"strings"
)

// A farm only stores public release metadata. Never store download credentials or signing material here.
type ClientPack struct {
	URL          string `json:"url"`
	Pin          string `json:"pin"`
	RequiredHash string `json:"requiredHash"`
	ContentID    string `json:"contentId,omitempty"`
}

func (p *ClientPack) validate() error {
	u, e := url.Parse(p.URL)
	if e != nil || len(p.URL) > 1800 || u.Scheme != "https" || u.Hostname() == "" || u.User != nil || u.Fragment != "" ||
		u.RawQuery != "" || u.ForceQuery || !strings.HasSuffix(u.Path, "/") || strings.ContainsAny(p.URL, "\\ \r\n#") ||
		!hashPattern.MatchString(p.Pin) || !hashPattern.MatchString(p.RequiredHash) {
		return errors.New("请填写以 / 结尾的 HTTPS 资源目录、公钥指纹和清单 SHA-256，不得包含账号或凭据")
	}
	if p.ContentID != "" && (len(p.ContentID) > 128 || strings.Trim(p.ContentID, "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_.-") != "") {
		return errors.New("内容包 ID 无效")
	}
	return nil
}

type PackSettings struct {
	Launcher bool        `json:"launcher"`
	Pack     *ClientPack `json:"pack"`
}

func (f *Farm) setPack(edit PackSettings) error {
	f.op.Lock()
	defer f.op.Unlock()
	f.mu.Lock()
	defer f.mu.Unlock()
	if f.active() || f.inUse() {
		return errors.New("请先等玩家离线并停止服务器，再调整客户端模组")
	}
	spec := f.spec
	spec.Launcher = edit.Launcher
	spec.Pack = edit.Pack
	if edit.Pack != nil {
		edit.Pack.Pin = strings.ToLower(strings.TrimSpace(edit.Pack.Pin))
		edit.Pack.RequiredHash = strings.ToLower(strings.TrimSpace(edit.Pack.RequiredHash))
	}
	return f.save(spec)
}
