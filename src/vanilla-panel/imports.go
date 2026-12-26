package main

import (
	"archive/zip"
	"context"
	"crypto/sha256"
	"encoding/hex"
	"errors"
	"io"
	"net/http"
	"os"
	"os/exec"
	"path/filepath"
	"strconv"
	"strings"
	"time"

	"stardew-unified/vanilla-panel/internal/savecheck"
)

const maxUpload = 168 << 20
const previewLife = 30 * time.Minute

type Preview struct {
	Ticket string         `json:"ticket"`
	Save   savecheck.Info `json:"save"`
}
type Create struct {
	Settings
	Launcher  bool   `json:"launcher,omitempty"`
	NewName   string `json:"newName"`
	Layout    string `json:"layout"`
	Cabins    int    `json:"cabins"`
	OwnerSeat bool   `json:"ownerSeat"`
	Ticket    string `json:"ticket"`
}

func (p *Panel) incoming() string { return filepath.Join(p.cfg.Data, "incoming") }
func (p *Panel) trimPreviews() int {
	files, _ := os.ReadDir(p.incoming())
	count := 0
	for _, file := range files {
		if file.IsDir() && idPattern.MatchString(file.Name()) {
			info, err := file.Info()
			if err == nil && time.Since(info.ModTime()) > previewLife {
				os.RemoveAll(filepath.Join(p.incoming(), file.Name()))
				continue
			}
			count++
		}
	}
	return count
}

// A browser never provides a filesystem path. Preserve raw ZIP bytes, or wrap
// one native primary (plus optional summary) without modifying its contents.
func (p *Panel) preview(w http.ResponseWriter, r *http.Request) (Preview, error) {
	var out Preview
	if !p.upload.TryLock() {
		return out, errors.New("有另一个存档正在上传，请稍后再试")
	}
	defer p.upload.Unlock()
	if p.trimPreviews() >= 8 {
		return out, errors.New("待确认的存档过多，请先导入或取消其他存档")
	}
	r.Body = http.MaxBytesReader(w, r.Body, maxUpload)
	reader, err := r.MultipartReader()
	if err != nil {
		return out, errors.New("请选择存档文件")
	}
	ticket := randomID(12)
	folder := filepath.Join(p.incoming(), ticket)
	if err = os.Mkdir(folder, 0700); err != nil {
		return out, errors.New("无法建立预检目录")
	}
	ok := false
	defer func() {
		if !ok {
			os.RemoveAll(folder)
		}
	}()
	dst := filepath.Join(folder, "source.zip")
	f, err := os.OpenFile(dst, os.O_CREATE|os.O_EXCL|os.O_WRONLY, 0600)
	if err != nil {
		return out, errors.New("无法暂存文件")
	}
	defer f.Close()
	var z *zip.Writer
	count := 0
	for {
		part, err := reader.NextPart()
		if err == io.EOF {
			break
		}
		if err != nil {
			return out, errors.New("上传没有完成，单次最多 168 MiB")
		}
		name := part.FileName()
		count++
		if part.FormName() != "file" || count > 2 || !validText(name, 160) || strings.ContainsAny(name, "/\\:") || name == "." || name == ".." {
			return out, errors.New("一次请选择一个 ZIP 或同一农场的主存档与 SaveGameInfo")
		}
		var writer io.Writer
		if strings.EqualFold(filepath.Ext(name), ".zip") {
			if count != 1 {
				return out, errors.New("ZIP 请单独上传")
			}
			writer = f
		} else {
			if count == 1 {
				z = zip.NewWriter(f)
			}
			if z == nil {
				return out, errors.New("ZIP 请单独上传")
			}
			if !strings.EqualFold(name, "SaveGameInfo") && !strings.HasSuffix(strings.ToLower(name), ".xml") && !nativeName(name) {
				return out, errors.New("请选择名称以农场编号结尾的主文件，或上传整个农场的 ZIP")
			}
			writer, err = z.CreateHeader(&zip.FileHeader{Name: name, Method: zip.Store})
			if err != nil {
				return out, errors.New("无法打包主存档")
			}
		}
		if n, err := io.Copy(writer, part); n <= 0 || err != nil {
			return out, errors.New("文件为空、上传中断或超过 168 MiB")
		}
		part.Close()
	}
	if z != nil {
		if err = z.Close(); err != nil {
			return out, errors.New("写入存档包失败")
		}
	}
	if err = f.Sync(); err != nil {
		return out, errors.New("磁盘写入失败")
	}
	if err = f.Close(); err != nil {
		return out, errors.New("存档包未写完")
	}
	out.Save, err = savecheck.Inspect(dst)
	if err != nil {
		return out, safeInspect(err)
	}
	if err = os.Chmod(dst, 0400); err != nil {
		return out, errors.New("无法保护上传副本")
	}
	ok = true
	out.Ticket = ticket
	return out, nil
}
func nativeName(name string) bool {
	i := strings.LastIndexByte(name, '_')
	if i <= 0 {
		return false
	}
	_, err := strconv.ParseUint(name[i+1:], 10, 64)
	return err == nil
}
func safeInspect(err error) error {
	if strings.ContainsAny(err.Error(), "/\\") || len(err.Error()) > 240 {
		return errors.New("存档预检未通过，请核对文件或改用另一份备份")
	}
	return err
}

func hashFile(path string) (string, error) {
	f, err := os.Open(path)
	if err != nil {
		return "", err
	}
	defer f.Close()
	h := sha256.New()
	if _, err = io.Copy(h, f); err != nil {
		return "", err
	}
	return hex.EncodeToString(h.Sum(nil)), nil
}
func native(c Config, home string, args ...string) error {
	ctx, cancel := context.WithTimeout(context.Background(), 90*time.Second)
	defer cancel()
	cmd := exec.CommandContext(ctx, c.Dotnet, append([]string{c.host()}, args...)...)
	cmd.Env = c.childEnv(home)
	cmd.Dir = home
	out, err := cmd.CombinedOutput()
	if err == nil {
		return nil
	}
	msg := string(out)
	switch {
	case strings.Contains(msg, "no spare native"):
		return errors.New("这个存档没有空余的原版联机位置，无法释放原房主")
	case strings.Contains(msg, "Playable owner requires"):
		return errors.New("原房主入场需 1.6.15 存档。请先在本机用游戏副本加载并过夜，或关闭原房主入场。")
	case strings.Contains(msg, "Ambiguous multiplayer"):
		return errors.New("存档有重复角色编号，请改用更早的备份")
	case strings.Contains(msg, "No verified backup"):
		return errors.New("没有查到通过校验且属于同一房主的备份")
	case strings.Contains(msg, "being used") || strings.Contains(msg, "in use"):
		return errors.New("另一进程正在使用农场，请等它退出")
	case strings.Contains(msg, "SaveGameInfo"):
		return errors.New("主存档与摘要不匹配，请选择同一天的文件")
	}
	return errors.New("原生存档工具未能完成操作。当前农场未被替换，请检查文件、版本和磁盘空间。")
}
func prepare(c Config, home, world, src string, owner, recover bool) (savecheck.Info, error) {
	arg := "--import"
	if recover {
		arg = "--recover-from"
	}
	err := native(c, home, "--prepare", "--state", world, arg, src, "--playable-owner", strconv.FormatBool(owner))
	if err != nil {
		return savecheck.Info{}, err
	}
	info, err := savecheck.Inspect(world)
	if err != nil {
		return info, errors.New("准备后的存档未通过复查")
	}
	if identity(world) == "" {
		return info, errors.New("无法确认原房主身份")
	}
	return info, nil
}
func identity(world string) string {
	slot, err := os.ReadFile(filepath.Join(world, ".farm-slot"))
	if err != nil || len(slot) == 0 {
		return ""
	}
	owner, err := os.ReadFile(filepath.Join(world, ".farm-owner"))
	if err != nil || len(owner) == 0 {
		return ""
	}
	return string(slot) + "\x00" + string(owner)
}
func (p *Panel) create(input Create) (*Farm, error) {
	p.change.Lock()
	defer p.change.Unlock()
	if p.closing {
		return nil, errors.New("面板正在关闭")
	}
	if len(p.list()) >= farmLimit {
		return nil, errors.New("已达到本机农场上限，请先归档不用的农场")
	}
	a, b, err := p.ports()
	if err != nil {
		return nil, err
	}
	id := randomID(12)
	spec := Spec{Settings: input.Settings, Launcher: input.Launcher, ID: id, Created: time.Now(), NewName: input.NewName, Layout: input.Layout, Cabins: input.Cabins,
		OwnerSeat: input.OwnerSeat, Version: randomID(12), Port: a, Backend: b, Friends: map[string]string{}, Mods: map[string]string{}}
	if input.Ticket != "" {
		if !idPattern.MatchString(input.Ticket) || input.NewName != "" {
			return nil, errors.New("导入记录无效，请重新上传")
		}
		spec.Layout = "Imported"
		spec.Cabins = 0
		p.upload.Lock()
		defer p.upload.Unlock()
		p.trimPreviews()
	} else if input.NewName == "" {
		return nil, errors.New("请先选择要导入的存档，或填写新农场名称")
	}
	f := newFarm(p.cfg, spec)
	tmp := filepath.Join(p.cfg.root(), ".building-"+id)
	if err = os.Mkdir(tmp, 0700); err != nil {
		return nil, errors.New("无法建立服务器目录")
	}
	defer os.RemoveAll(tmp)
	versions := filepath.Join(tmp, "versions")
	if err = os.Mkdir(versions, 0700); err != nil {
		return nil, errors.New("无法建立存档目录")
	}
	if input.Ticket != "" {
		src := filepath.Join(p.incoming(), input.Ticket, "source.zip")
		if err = os.Link(src, filepath.Join(tmp, "source.zip")); err != nil {
			return nil, errors.New("预检已过期，请重新上传")
		}
		original, err := savecheck.Inspect(src)
		if err != nil {
			return nil, safeInspect(err)
		}
		spec.Source, err = hashFile(src)
		if err != nil {
			return nil, errors.New("无法核对上传文件")
		}
		world := filepath.Join(versions, spec.Version)
		info, err := prepare(p.cfg, tmp, world, src, spec.OwnerSeat, false)
		if err != nil {
			return nil, err
		}
		if info.Digest != original.Digest {
			return nil, errors.New("导入前后主存档哈希不同，已取消启用")
		}
		key := identity(world)
		for _, other := range p.list() {
			other.mu.Lock()
			same := key == identity(other.world()) || other.spec.Source == spec.Source || other.info.Digest == info.Digest
			other.mu.Unlock()
			if same {
				return nil, errors.New("这座农场已在列表中。请使用已有服务器，避免两份进度分叉。")
			}
		}
		f.spec = spec
		f.info = info
		f.note("存档导入完成，已保留只读原件")
	} else {
		f.note("新农场会在第一次加入时生成")
	}
	if err = spec.validate(p.cfg); err != nil {
		return nil, err
	}
	if err = writeJSON(filepath.Join(tmp, "farm.json"), spec); err != nil {
		return nil, errors.New("写入配置失败")
	}
	if err = os.Rename(tmp, f.dir()); err != nil {
		return nil, errors.New("无法启用服务器目录")
	}
	if input.Ticket != "" {
		os.RemoveAll(filepath.Join(p.incoming(), input.Ticket))
	}
	p.mu.Lock()
	p.farms[id] = f
	p.mu.Unlock()
	return f, nil
}
