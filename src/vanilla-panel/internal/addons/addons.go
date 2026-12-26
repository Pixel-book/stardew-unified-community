// Package addons runs declarative host events. It never loads SMAPI mods, DLLs,
// executable scripts or game assets. The caller supplies a private stateDir per
// farm, separate from the save tree, and the host's completed backup on saved.
package addons

import (
	"archive/zip"
	"bytes"
	"crypto/sha256"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"os"
	"path/filepath"
	"regexp"
	"slices"
	"strings"
	"sync"
	"time"
	"unicode"
	"unicode/utf8"
)

type Manifest struct {
	ID          string `json:"id"`
	Name        string `json:"name"`
	Version     string `json:"version"`
	Description string `json:"description"`
	SHA256      string `json:"sha256"`
}

type Event struct {
	Kind, Farm, Archive string
	Players             int
}

type Result struct {
	ID      string `json:"id"`
	Message string `json:"message,omitempty"`
	Error   string `json:"error,omitempty"`
}

type rule struct {
	ID          string   `json:"id"`
	Name        string   `json:"name"`
	Version     string   `json:"version"`
	Description string   `json:"description"`
	Events      []string `json:"events"`
	Action      string   `json:"action"`
	Message     string   `json:"message,omitempty"`
	hash        string
}

var builtins = []string{
	`{"id":"farm-journal","name":"农场日志","version":"1.0","description":"在服务器记录开关服、玩家进出、在线人数和过夜存档。","events":["start","stop","join","leave","saved"],"action":"journal"}`,
	`{"id":"save-copy","name":"过夜副本","version":"1.0","description":"在本机另存最近 7 份过夜 ZIP，单份上限 160 MiB。","events":["saved"],"action":"copy"}`,
	`{"id":"save-notice","name":"过夜提醒","version":"1.0","description":"过夜保存后在面板显示提醒。","events":["saved"],"action":"notice","message":"农场已过夜保存。"}`,
}

var validID = regexp.MustCompile(`^[a-z][a-z0-9-]{0,39}$`)
var kinds = []string{"start", "stop", "join", "leave", "saved"}

func validText(s string, limit int) bool {
	return strings.TrimSpace(s) != "" && utf8.RuneCountInString(s) <= limit && strings.IndexFunc(s, unicode.IsControl) < 0
}

func parse(data []byte, builtin bool) (rule, error) {
	var r rule
	d := json.NewDecoder(bytes.NewReader(data))
	d.DisallowUnknownFields()
	if !utf8.Valid(data) || d.Decode(&r) != nil || d.Decode(new(any)) != io.EOF ||
		!validID.MatchString(r.ID) || !validText(r.Name, 64) || !validText(r.Version, 32) || !validText(r.Description, 256) {
		return r, errors.New("请检查 JSON 字段、扩展 ID、名称、版本和说明")
	}
	if len(r.Events) == 0 || len(r.Events) > len(kinds) {
		return r, errors.New("请选择触发事件")
	}
	for i, k := range r.Events {
		if !slices.Contains(kinds, k) || slices.Contains(r.Events[:i], k) {
			return r, errors.New("触发事件无效或重复")
		}
	}
	switch {
	case r.Action == "journal" && r.Message == "":
	case r.Action == "notice" && validText(r.Message, 256):
	case builtin && r.Action == "copy":
	default:
		return r, errors.New("仅支持 journal 或带 message 的 notice")
	}
	r.hash = fmt.Sprintf("%x", sha256.Sum256(data))
	return r, nil
}

func readLocal(path string, limit int64) ([]byte, error) {
	info, err := os.Lstat(path)
	if err != nil {
		return nil, err
	}
	if !info.Mode().IsRegular() || info.Size() > limit {
		return nil, errors.New("文件类型或大小不符")
	}
	f, err := os.Open(path)
	if err != nil {
		return nil, err
	}
	defer f.Close()
	data, err := io.ReadAll(io.LimitReader(f, limit+1))
	if int64(len(data)) > limit {
		return nil, errors.New("文件过大")
	}
	return data, err
}

func load(dir string) ([]rule, error) {
	var rules []rule
	seen := map[string]bool{}
	for _, s := range builtins {
		r, err := parse([]byte(s), true)
		if err != nil {
			return nil, err
		}
		rules = append(rules, r)
		seen[r.ID] = true
	}
	if dir == "" {
		return rules, nil
	}
	f, err := os.Open(dir)
	if errors.Is(err, os.ErrNotExist) {
		return rules, nil
	}
	if err != nil {
		return rules, errors.New("扩展目录无法打开")
	}
	entries, err := f.ReadDir(129)
	f.Close()
	if err != nil && err != io.EOF || len(entries) > 128 {
		return rules, errors.New("扩展目录不可读或超过 128 项")
	}
	var names []string
	for _, e := range entries {
		if strings.EqualFold(filepath.Ext(e.Name()), ".json") {
			names = append(names, e.Name())
		}
	}
	if len(names) > 32 {
		return rules, errors.New("本地 JSON 扩展最多 32 个")
	}
	slices.Sort(names)
	var problems []error
	for _, name := range names {
		data, err := readLocal(filepath.Join(dir, name), 8192)
		if err != nil {
			problems = append(problems, fmt.Errorf("%q 须为不超过 8 KiB 的普通文件", name))
			continue
		}
		r, err := parse(data, false)
		if err != nil {
			problems = append(problems, fmt.Errorf("%q %w", name, err))
			continue
		}
		if seen[r.ID] {
			problems = append(problems, fmt.Errorf("%q 扩展 ID 重复", name))
			continue
		}
		seen[r.ID] = true
		rules = append(rules, r)
	}
	return rules, errors.Join(problems...)
}

// Catalog returns usable entries even when some local manifests are invalid.
func Catalog(dir string) ([]Manifest, error) {
	rules, err := load(dir)
	out := make([]Manifest, 0, len(rules))
	for _, r := range rules {
		out = append(out, Manifest{r.ID, r.Name, r.Version, r.Description, r.hash})
	}
	return out, err
}

// Run rechecks the enabled content hashes on every event. An invalid local
// manifest must not disable a separately pinned built-in.
func Run(dir string, enabled map[string]string, stateDir string, event Event) []Result {
	if len(enabled) == 0 {
		return nil
	}
	rules, _ := load(dir)
	var out []Result
	for _, r := range rules {
		hash, ok := enabled[r.ID]
		if !ok {
			continue
		}
		result := Result{ID: r.ID}
		if hash != r.hash {
			result.Error = "扩展内容已变更，请检查后重新启用"
		} else if !slices.Contains(r.Events, event.Kind) {
			continue
		} else if r.Action == "notice" {
			result.Message = r.Message
		} else if err := writeState(stateDir, r, event); err != nil {
			result.Error = r.Name + "写入失败，请检查本地目录、备份文件和磁盘空间"
		} else {
			result.Message = r.Name + "已写入"
		}
		out = append(out, result)
	}
	for id := range enabled {
		if !slices.ContainsFunc(rules, func(r rule) bool { return r.ID == id }) {
			out = append(out, Result{ID: id, Error: "找不到有效扩展，请检查扩展目录"})
		}
	}
	return out
}

var stateMu sync.Mutex

const journalLimit = 256 << 10
const archiveLimit = 160 << 20

func writeState(dir string, r rule, e Event) error {
	stateMu.Lock()
	defer stateMu.Unlock()
	if dir == "" || len(e.Farm) > 1024 {
		return os.ErrInvalid
	}
	if err := os.MkdirAll(dir, 0700); err != nil {
		return err
	}
	if info, err := os.Lstat(dir); err != nil || !info.IsDir() {
		return os.ErrInvalid
	}

	tmp, err := os.CreateTemp(dir, ".pending-*")
	if err != nil {
		return err
	}
	defer os.Remove(tmp.Name())
	defer tmp.Close()
	var name string
	if r.Action == "copy" {
		name, err = copyArchive(tmp, e.Archive)
	} else {
		name = "journal-" + r.ID + ".jsonl"
		err = journal(tmp, filepath.Join(dir, name), e)
	}
	if err != nil {
		return err
	}
	if err = tmp.Sync(); err != nil {
		return err
	}
	if err = tmp.Close(); err != nil {
		return err
	}
	if err = os.Rename(tmp.Name(), filepath.Join(dir, name)); err != nil {
		return err
	}
	if r.Action == "copy" {
		return rotate(dir, name)
	}
	return nil
}

// Rewrite a bounded journal through a temporary file. Never append to an
// existing link, and never include the host's archive path in the log.
func journal(dst io.Writer, path string, e Event) error {
	data, err := readLocal(path, journalLimit)
	if err != nil && !errors.Is(err, os.ErrNotExist) {
		return err
	}
	line, err := json.Marshal(struct {
		Time    time.Time `json:"time"`
		Farm    string    `json:"farm"`
		Kind    string    `json:"kind"`
		Players int       `json:"players"`
	}{time.Now().UTC(), e.Farm, e.Kind, e.Players})
	if err != nil {
		return err
	}
	data = append(append(data, line...), '\n')
	if len(data) > journalLimit {
		data = data[len(data)-journalLimit:]
		data = data[bytes.IndexByte(data, '\n')+1:]
	}
	_, err = dst.Write(data)
	return err
}

// Host backups contain the main save and SaveGameInfo. Verify CRC and
// uncompressed bounds on the copy before replacing any older copy.
func copyArchive(dst *os.File, path string) (string, error) {
	info, err := os.Lstat(path)
	if err != nil || !info.Mode().IsRegular() || info.Size() > archiveLimit || !strings.EqualFold(filepath.Ext(path), ".zip") {
		return "", os.ErrInvalid
	}
	src, err := os.Open(path)
	if err != nil {
		return "", err
	}
	defer src.Close()
	h := sha256.New()
	n, err := io.Copy(io.MultiWriter(dst, h), io.LimitReader(src, archiveLimit+1))
	if err != nil || n != info.Size() {
		return "", os.ErrInvalid
	}
	z, err := zip.NewReader(dst, n)
	if err != nil || len(z.File) != 2 {
		return "", os.ErrInvalid
	}
	a, b := z.File[0], z.File[1]
	if strings.HasSuffix(a.Name, "/SaveGameInfo") {
		a, b = b, a
	}
	slot, base, ok := strings.Cut(a.Name, "/")
	if !ok || slot == "" || slot != base || b.Name != slot+"/SaveGameInfo" || !filepath.IsLocal(filepath.FromSlash(a.Name)) {
		return "", os.ErrInvalid
	}
	for i, entry := range []*zip.File{a, b} {
		limit := []int64{128 << 20, 24 << 20}[i]
		if entry.UncompressedSize64 == 0 || entry.UncompressedSize64 > uint64(limit) {
			return "", os.ErrInvalid
		}
		in, err := entry.Open()
		if err != nil {
			return "", err
		}
		size, err := io.Copy(io.Discard, io.LimitReader(in, limit+1))
		in.Close()
		if err != nil || size > limit {
			return "", os.ErrInvalid
		}
	}
	return fmt.Sprintf("copy-%x.zip", h.Sum(nil)), nil
}

var copyName = regexp.MustCompile(`^copy-[a-f0-9]{64}\.zip$`)

func rotate(dir, current string) error {
	entries, err := os.ReadDir(dir)
	if err != nil {
		return err
	}
	var old []os.FileInfo
	for _, e := range entries {
		if e.Name() == current || !copyName.MatchString(e.Name()) {
			continue
		}
		info, err := e.Info()
		if err != nil {
			return err
		}
		if info.Mode().IsRegular() {
			old = append(old, info)
		}
	}
	slices.SortStableFunc(old, func(a, b os.FileInfo) int { return b.ModTime().Compare(a.ModTime()) })
	for _, f := range old[min(6, len(old)):] {
		if err := os.Remove(filepath.Join(dir, f.Name())); err != nil {
			return err
		}
	}
	return nil
}
