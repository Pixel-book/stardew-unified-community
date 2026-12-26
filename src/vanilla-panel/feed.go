package main

// Serve only a farm's selected signed pack. A pack directory is not a static web root.
import (
	"crypto/ecdsa"
	"crypto/elliptic"
	"crypto/sha256"
	"crypto/x509"
	"encoding/hex"
	"encoding/json"
	"errors"
	"io"
	"math/big"
	"net/http"
	"os"
	"path/filepath"
	"regexp"
	"strings"
)

const packAPI = "/api/client-packs/"

var feedName = regexp.MustCompile("^[a-zA-Z0-9][a-zA-Z0-9_-]{0,47}$")
var modZip = regexp.MustCompile("^mod-[0-9]{4}[.]zip$")
var errPack = errors.New("请检查本地整合包目录、签名和文件")

type packIndex struct {
	Schema int `json:"schemaVersion"`
	Mods   []struct {
		File string `json:"packagePath"`
		Hash string `json:"sha256"`
		Size int64  `json:"size"`
	} `json:"mods"`
}
type localPack struct {
	Name  string     `json:"name"`
	Feed  ClientPack `json:"feed"`
	Count int        `json:"count"`
	sizes map[string]int64
}

func (c Config) feedRoot() string { return filepath.Join(c.Data, "client-packs") }

func normalFolder(path string) bool {
	st, err := os.Lstat(path)
	return err == nil && st.IsDir() && st.Mode()&os.ModeSymlink == 0
}

func openRegular(path string, limit int64) (*os.File, error) {
	st, err := os.Lstat(path)
	if err != nil || !st.Mode().IsRegular() || st.Size() < 1 || st.Size() > limit {
		return nil, errPack
	}
	f, err := os.Open(path)
	if err != nil {
		return nil, errPack
	}
	actual, err := f.Stat()
	if err != nil || !os.SameFile(st, actual) || actual.Size() != st.Size() {
		f.Close()
		return nil, errPack
	}
	return f, nil
}

func readSmall(dir, name string, limit int64) ([]byte, error) {
	f, err := openRegular(filepath.Join(dir, name), limit)
	if err != nil {
		return nil, err
	}
	defer f.Close()
	b, err := io.ReadAll(io.LimitReader(f, limit+1))
	if err != nil || int64(len(b)) > limit {
		return nil, errPack
	}
	return b, nil
}

func (c Config) inspectPack(name string) (localPack, error) {
	var pack localPack
	dir := filepath.Join(c.feedRoot(), name)
	if !feedName.MatchString(name) || !normalFolder(c.feedRoot()) || !normalFolder(dir) {
		return pack, errPack
	}
	data, err := readSmall(dir, "manifest.json", 1<<20)
	if err != nil {
		return pack, err
	}
	sig, err := readSmall(dir, "manifest.sig", 64)
	if err != nil || len(sig) != 64 {
		return pack, errPack
	}
	pub, err := readSmall(dir, "manifest.pub", 512)
	if err != nil {
		return pack, err
	}
	k, err := x509.ParsePKIXPublicKey(pub)
	key, ok := k.(*ecdsa.PublicKey)
	digest := sha256.Sum256(data)
	if err != nil || !ok || key.Curve != elliptic.P256() || !ecdsa.Verify(key, digest[:], new(big.Int).SetBytes(sig[:32]), new(big.Int).SetBytes(sig[32:])) {
		return pack, errPack
	}
	var manifest packIndex
	if json.Unmarshal(data, &manifest) != nil || manifest.Schema != 1 || len(manifest.Mods) < 1 || len(manifest.Mods) > 1000 {
		return pack, errPack
	}
	files := map[string]int64{"manifest.json": int64(len(data)), "manifest.sig": 64, "manifest.pub": int64(len(pub))}
	var total int64
	for _, m := range manifest.Mods {
		if !modZip.MatchString(m.File) || !hashPattern.MatchString(m.Hash) || m.Size < 1 || m.Size > 256<<20 || files[m.File] != 0 {
			return pack, errPack
		}
		st, err := os.Lstat(filepath.Join(dir, m.File))
		if err != nil || !st.Mode().IsRegular() || st.Size() != m.Size {
			return pack, errPack
		}
		total += m.Size
		if total > 1<<30 {
			return pack, errPack
		}
		files[m.File] = m.Size
	}
	pin := sha256.Sum256(pub)
	pack = localPack{Name: name, Count: len(manifest.Mods), sizes: files, Feed: ClientPack{
		URL: "https://" + c.Listen + packAPI + name + "/", Pin: hex.EncodeToString(pin[:]), RequiredHash: hex.EncodeToString(digest[:])}}
	return pack, nil
}

func (p *Panel) listPacks() []localPack {
	visible := []localPack{}
	entries, err := os.ReadDir(p.cfg.feedRoot())
	if err != nil {
		return visible
	}
	for _, e := range entries {
		if len(visible) >= 64 {
			break
		}
		if !e.IsDir() {
			continue
		}
		if pack, err := p.cfg.inspectPack(e.Name()); err == nil {
			visible = append(visible, pack)
		}
	}
	return visible
}

func (p *Panel) servePack(w http.ResponseWriter, r *http.Request, u User) {
	reject := func() { http.NotFound(w, r) }
	parts := strings.Split(strings.TrimPrefix(r.URL.Path, packAPI), "/")
	if len(parts) != 2 || r.URL.RawQuery != "" || r.URL.RawPath != "" || u.Role == "viewer" || !feedName.MatchString(parts[0]) {
		reject()
		return
	}
	url := "https://" + p.cfg.Listen + packAPI + parts[0] + "/"
	var chosen []ClientPack
	for _, farm := range p.list() {
		farm.mu.Lock()
		if s := farm.spec.Pack; s != nil && s.URL == url {
			chosen = append(chosen, *s)
		}
		farm.mu.Unlock()
	}
	if len(chosen) == 0 {
		reject()
		return
	}
	pack, err := p.cfg.inspectPack(parts[0])
	size := pack.sizes[parts[1]]
	if err != nil || size == 0 {
		reject()
		return
	}
	for _, selected := range chosen {
		if selected.RequiredHash != pack.Feed.RequiredHash || selected.Pin != pack.Feed.Pin {
			continue
		}
		file, err := openRegular(filepath.Join(p.cfg.feedRoot(), parts[0], parts[1]), size)
		if err != nil {
			reject()
			return
		}
		defer file.Close()
		st, err := file.Stat()
		if err != nil || st.Size() != size {
			reject()
			return
		}
		w.Header().Set("Content-Type", "application/octet-stream")
		w.Header().Set("Cache-Control", "private, no-store")
		w.Header().Set("Content-Disposition", "attachment")
		http.ServeContent(w, r, parts[1], st.ModTime(), file)
		return
	}
	reject()
}
