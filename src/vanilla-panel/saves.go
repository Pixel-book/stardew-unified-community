package main

import (
	"errors"
	"fmt"
	"os"
	"path/filepath"
	"slices"
	"strconv"
	"strings"
	"time"

	"stardew-unified/vanilla-panel/internal/savecheck"
)

type Backup struct {
	Key      string         `json:"key"`
	When     time.Time      `json:"when"`
	Size     int64          `json:"size"`
	Save     savecheck.Info `json:"save"`
	Valid    bool           `json:"valid"`
	Previous bool           `json:"previous"`
}

func (f *Farm) fileFor(key string) (string, error) {
	if key == "original" && f.spec.Source != "" {
		return f.archive(), nil
	}
	version, hash, ok := strings.Cut(key, ".")
	if !ok || !idPattern.MatchString(version) || !hashPattern.MatchString(hash) {
		return "", errors.New("请选择已有的存档")
	}
	return filepath.Join(f.dir(), "versions", version, "Backups", "day-"+strings.ToUpper(hash)+".zip"), nil
}
func (f *Farm) checked(key string) (string, savecheck.Info, error) {
	var info savecheck.Info
	src, err := f.fileFor(key)
	if err != nil {
		return "", info, err
	}
	if key == "original" {
		digest, err := hashFile(src)
		if err != nil || digest != f.spec.Source {
			return "", info, errors.New("上传原件哈希不一致，已停止操作")
		}
	}
	info, err = savecheck.Inspect(src)
	if err != nil || key != "original" && !strings.HasSuffix(key, "."+info.Digest) {
		return "", info, errors.New("备份没有通过完整性校验，请选择其他日期")
	}
	return src, info, nil
}
func (f *Farm) backups() []Backup {
	f.op.Lock()
	defer f.op.Unlock()
	f.mu.Lock()
	active := f.spec.Version
	versions := filepath.Join(f.dir(), "versions")
	f.mu.Unlock()
	dirs, _ := os.ReadDir(versions)
	var all []Backup
	next := map[string]Backup{}
	for _, dir := range dirs {
		if !dir.IsDir() || !idPattern.MatchString(dir.Name()) {
			continue
		}
		root := filepath.Join(versions, dir.Name(), "Backups")
		entries, _ := os.ReadDir(root)
		for _, e := range entries {
			key := strings.ToLower(strings.TrimSuffix(strings.TrimPrefix(e.Name(), "day-"), ".zip"))
			if !hashPattern.MatchString(key) || e.Name() != "day-"+strings.ToUpper(key)+".zip" {
				continue
			}
			st, err := e.Info()
			if err != nil || !st.Mode().IsRegular() {
				continue
			}
			ref := dir.Name() + "." + key
			old, hit := f.cache[ref]
			if !hit || old.Size != st.Size() || !old.When.Equal(st.ModTime()) {
				old = Backup{Key: ref, When: st.ModTime(), Size: st.Size()}
				info, err := savecheck.Inspect(filepath.Join(root, e.Name()))
				if err == nil && info.Digest == key {
					old.Save = info
					old.Valid = true
				}
			}
			old.Previous = dir.Name() != active
			next[ref] = old
			all = append(all, old)
		}
	}
	f.cache = next
	slices.SortFunc(all, func(a, b Backup) int {
		if a.Previous != b.Previous {
			if a.Previous {
				return 1
			}
			return -1
		}
		return b.When.Compare(a.When)
	})
	return all
}

func (f *Farm) restore(key string) error {
	f.op.Lock()
	defer f.op.Unlock()
	f.mu.Lock()
	defer f.mu.Unlock()
	if f.active() {
		return errors.New("请等玩家过夜并离开，再停服恢复存档")
	}
	previous := f.world()
	pin := identity(previous)
	if pin == "" {
		return errors.New("无法确认当前农场与房主编号，请保留数据目录并核对原件")
	}
	selectLatest := key == "recover"
	src := previous
	var intended savecheck.Info
	if !selectLatest {
		var err error
		src, intended, err = f.checked(key)
		if err != nil {
			return err
		}
	}
	version := randomID(12)
	target := filepath.Join(f.dir(), "versions", version)
	installed := false
	defer func() {
		if !installed {
			os.RemoveAll(target)
		}
	}()
	info, err := prepare(f.cfg, f.dir(), target, src, f.spec.OwnerSeat, selectLatest)
	if err != nil {
		return err
	}
	if identity(target) != pin || !selectLatest && info.Digest != intended.Digest {
		return errors.New("农场编号、房主或主档校验不一致，未切换存档")
	}
	next := f.spec
	next.Version = version
	next.Enabled = false
	if err = f.save(next); err != nil {
		return err
	}
	installed = true
	f.info = info
	f.live = Live{Phase: "off"}
	f.note("已切换到验证通过的存档，旧进度仍在备份列表")
	return nil
}
func (f *Farm) download(key string) (*os.File, string, error) {
	f.op.Lock()
	defer f.op.Unlock()
	f.mu.Lock()
	defer f.mu.Unlock()
	var src string
	var info savecheck.Info
	var err error
	if key == "export" {
		if f.active() {
			return nil, "", errors.New("导出当前进度需要先停服。在线时可下载上次过夜备份。")
		}
		src = filepath.Join(f.dir(), ".export-"+randomID(10)+".zip")
		defer os.Remove(src) // The Linux response keeps its read descriptor.
		if err = native(f.cfg, f.dir(), "--export", "--state", f.world(), "--output", src); err != nil {
			return nil, "", err
		}
		info, err = savecheck.Inspect(src)
		if err != nil || f.info.Digest != info.Digest {
			return nil, "", errors.New("导出文件与当前存档校验不一致")
		}
	} else {
		src, info, err = f.checked(key)
		if err != nil {
			return nil, "", err
		}
	}
	file, err := os.Open(src)
	if err != nil {
		return nil, "", errors.New("下载的备份已轮换，请刷新列表")
	}
	return file, fmt.Sprintf("farm-%s-%s-%02d-%s.zip", strconv.Itoa(info.Year), info.Season, info.Day, info.Digest[:8]), nil
}

// Archive moves a stopped farm intact, with every generation, log and source.
// It never frees an address or moves a directory while an engine is running.
func (p *Panel) archiveFarm(f *Farm, label string) error {
	p.change.Lock()
	defer p.change.Unlock()
	f.op.Lock()
	defer f.op.Unlock()
	f.mu.Lock()
	defer f.mu.Unlock()
	if f.active() {
		return errors.New("请先关闭入口，再收起农场")
	}
	if f.spec.Label != label {
		return errors.New("请准确输入要归档的服务器名称")
	}
	if err := os.Rename(f.dir(), filepath.Join(p.cfg.Data, "retired", f.id)); err != nil {
		return errors.New("归档失败，未清理任何存档")
	}
	f.retired = true
	p.mu.Lock()
	delete(p.farms, f.id)
	p.mu.Unlock()
	return nil
}

type Retired struct {
	ID    string `json:"id"`
	Label string `json:"label"`
}

func (p *Panel) archived() []Retired {
	var all []Retired
	dir := filepath.Join(p.cfg.Data, "retired")
	files, _ := os.ReadDir(dir)
	for _, e := range files {
		var s Spec
		if e.IsDir() && idPattern.MatchString(e.Name()) && loadJSON(filepath.Join(dir, e.Name(), "farm.json"), &s) == nil && s.ID == e.Name() {
			all = append(all, Retired{ID: s.ID, Label: s.Label})
		}
	}
	return all
}
func (p *Panel) unarchive(id string) error {
	p.change.Lock()
	defer p.change.Unlock()
	if !idPattern.MatchString(id) || p.byID(id) != nil || len(p.list()) >= farmLimit {
		return errors.New("找不到归档或已达到农场上限")
	}
	dir := filepath.Join(p.cfg.Data, "retired", id)
	var s Spec
	if loadJSON(filepath.Join(dir, "farm.json"), &s) != nil || s.ID != id || !idPattern.MatchString(s.Version) {
		return errors.New("归档配置无法读取")
	}
	pin := identity(filepath.Join(dir, "versions", s.Version))
	if pin != "" {
		for _, f := range p.list() {
			f.mu.Lock()
			same := identity(f.world()) == pin
			f.mu.Unlock()
			if same {
				return errors.New("列表中已有同一农场，请先处理另一份副本")
			}
		}
	}
	s.Enabled = false
	s.Domain = ""
	s.Public = 0
	a, b, err := p.ports()
	if err != nil {
		return err
	}
	s.Port = a
	s.Backend = b
	if err = s.validate(p.cfg); err != nil {
		return err
	}
	f := newFarm(p.cfg, s)
	if err = writeJSON(filepath.Join(dir, "farm.json"), s); err != nil {
		return errors.New("无法分配新的端口")
	}
	if err = os.Rename(dir, f.dir()); err != nil {
		return errors.New("无法移出归档，原件仍保留")
	}
	f.refresh()
	p.mu.Lock()
	p.farms[id] = f
	p.mu.Unlock()
	return nil
}
