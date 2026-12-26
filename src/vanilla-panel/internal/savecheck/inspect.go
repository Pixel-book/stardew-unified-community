// Package savecheck reads native farm metadata without extracting or modifying saves.
package savecheck

import (
	"archive/zip"
	"bufio"
	"compress/zlib"
	"crypto/sha256"
	"encoding/hex"
	"errors"
	"io"
	"io/fs"
	"os"
	"path"
	"path/filepath"
	"regexp"
	"strings"
	"unicode"
)

type Info struct {
	Farm     string   `json:"farm"`
	Owner    string   `json:"owner"`
	Players  []string `json:"players"`
	Cabins   int      `json:"cabins"`
	Occupied int      `json:"occupied"`
	Year     int      `json:"year"`
	Season   string   `json:"season"`
	Day      int      `json:"day"`
	Money    int64    `json:"money"`
	Digest   string   `json:"digest"`
}

const (
	mainLimit  = 128 << 20
	infoLimit  = 24 << 20
	maxEntries = 4096
)

var slot = regexp.MustCompile(`_[0-9]+$`)
var errSize = errors.New("存档为空或超过大小限制")
var errPath = errors.New("存档路径无效，请去掉链接、重复项或异常路径")

type entry struct {
	name string
	size uint64
	open func() (io.ReadCloser, error)
}

// Inspect accepts a state root, Saves or slot directory, ZIP or a single world.
// Digest covers the exact XML bytes installed by the host after zlib decoding.
func Inspect(source string) (Info, error) {
	st, err := os.Lstat(source)
	if err != nil {
		return Info{}, err
	}
	if st.IsDir() {
		root, err := os.OpenRoot(source)
		if err != nil {
			return Info{}, err
		}
		defer root.Close()
		return directory(root)
	}
	if !st.Mode().IsRegular() {
		return Info{}, errPath
	}
	if st.Size() <= 0 || st.Size() > 2*(mainLimit+infoLimit)+(8<<20) {
		return Info{}, errSize
	}
	f, err := os.Open(source)
	if err != nil {
		return Info{}, err
	}
	defer f.Close()
	var magic [4]byte
	if _, err = f.ReadAt(magic[:], 0); err != nil {
		return Info{}, errSize
	}
	if string(magic[:]) == "PK\x03\x04" || strings.EqualFold(filepath.Ext(source), ".zip") {
		z, err := zip.NewReader(f, st.Size())
		if err != nil {
			return Info{}, errors.New("无法读取 ZIP 存档")
		}
		if len(z.File) > maxEntries {
			return Info{}, errSize
		}
		var files []entry
		seen := make(map[string]bool)
		for _, file := range z.File {
			name := strings.ReplaceAll(file.Name, `\`, "/")
			key := strings.ToLower(strings.TrimSuffix(name, "/"))
			if key == "." || !fs.ValidPath(key) || strings.Contains(name, ":") || strings.IndexFunc(name, unicode.IsControl) >= 0 ||
				(!file.Mode().IsRegular() && !file.Mode().IsDir()) || seen[key] {
				return Info{}, errPath
			}
			seen[key] = true
			if strings.HasSuffix(name, "/") || strings.HasPrefix(name, "__MACOSX/") {
				continue
			}
			files = append(files, entry{name, file.UncompressedSize64, file.Open})
		}
		return selectPair(files, false)
	}
	name := filepath.Base(source)
	if strings.HasSuffix(strings.ToLower(name), "_old") {
		name = name[:len(name)-4]
	}
	return inspectPair(entry{name, uint64(st.Size()), func() (io.ReadCloser, error) { return io.NopCloser(f), nil }}, nil)
}

func directory(root *os.Root) (Info, error) {
	start := "."
	if st, err := root.Lstat("Saves"); err == nil {
		if !st.IsDir() {
			return Info{}, errPath
		}
		start = "Saves"
	} else if !errors.Is(err, fs.ErrNotExist) {
		return Info{}, err
	}
	var files []entry
	dirs := []string{start}
	remaining := maxEntries
	for i := 0; i < len(dirs); i++ {
		d, err := root.Open(dirs[i])
		if err != nil {
			return Info{}, err
		}
		items, err := d.ReadDir(remaining + 1)
		d.Close()
		if err != nil && err != io.EOF {
			return Info{}, err
		}
		remaining -= len(items)
		if remaining < 0 {
			return Info{}, errSize
		}
		for _, item := range items {
			name := path.Join(dirs[i], item.Name())
			if item.IsDir() {
				if i == 0 {
					dirs = append(dirs, name)
				}
				continue
			}
			st, err := item.Info()
			if err != nil {
				return Info{}, err
			}
			if !st.Mode().IsRegular() {
				return Info{}, errPath
			}
			files = append(files, entry{name, uint64(st.Size()), func() (io.ReadCloser, error) { return root.Open(name) }})
		}
	}
	return selectPair(files, true)
}

func selectPair(files []entry, directory bool) (Info, error) {
	var main, summary *entry
	for i := range files {
		base := path.Base(files[i].name)
		if slot.MatchString(base) || strings.EqualFold(path.Ext(base), ".xml") || (directory && base == "world") {
			if main != nil {
				return Info{}, errors.New("检测到多个主存档，请一次只导入一个农场")
			}
			main = &files[i]
		}
	}
	if main == nil {
		return Info{}, errors.New("找不到主存档，请选择原版存档文件或单个农场的 ZIP")
	}
	for i := range files {
		if strings.EqualFold(files[i].name, path.Join(path.Dir(main.name), "SaveGameInfo")) {
			if summary != nil {
				return Info{}, errPath
			}
			summary = &files[i]
		}
	}
	return inspectPair(*main, summary)
}

func (e entry) read(limit int64) (document, error) {
	var doc document
	if e.size == 0 || e.size > uint64(limit) {
		return doc, errSize
	}
	f, err := e.open()
	if err != nil {
		return doc, err
	}
	defer f.Close()
	raw := &io.LimitedReader{R: f, N: int64(e.size) + 1}
	b := bufio.NewReader(raw)
	first, err := b.Peek(1)
	if err != nil {
		return doc, err
	}
	var input io.Reader = b
	if first[0] == 0x78 {
		z, err := zlib.NewReader(b)
		if err != nil {
			return doc, err
		}
		defer z.Close()
		input = z
	}
	decoded := &io.LimitedReader{R: input, N: limit + 1}
	h := sha256.New()
	err = doc.parse(io.TeeReader(decoded, h), limit == infoLimit)
	if decoded.N == 0 {
		return doc, errSize
	}
	if err != nil {
		return doc, err
	}
	// Force ZIP CRC validation even if a nested zlib stream ended first.
	if _, err := b.ReadByte(); err != io.EOF || raw.N != 1 {
		return doc, errors.New("存档不完整或包含多余数据")
	}
	doc.digest = hex.EncodeToString(h.Sum(nil))
	return doc, nil
}
