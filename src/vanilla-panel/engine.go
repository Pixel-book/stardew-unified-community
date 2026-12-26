package main

import (
	"bufio"
	"context"
	"errors"
	"fmt"
	"io"
	"log"
	"net"
	"net/netip"
	"os"
	"os/exec"
	"path/filepath"
	"regexp"
	"slices"
	"strconv"
	"strings"
	"time"

	"stardew-unified/vanilla-panel/internal/entrance"
)

type process struct {
	cmd       *exec.Cmd
	done      chan struct{}
	listening chan struct{}
	stopFile  string
	stopping  bool
}

var worldLine = regexp.MustCompile(`world peers=(\d+) players=(\d+) day=(\d+) time=(\d+) paused=(True|False) menu=\S+ rss_kib=(\d+)`)
var backupLine = regexp.MustCompile(`BACKUP sha256=([0-9A-Fa-f]{64})$`)
var cabinLine = regexp.MustCompile(` cabins=(\d+) `)

func (f *Farm) line(pr *process, line string) {
	f.mu.Lock()
	defer f.mu.Unlock()
	if f.proc != pr {
		return
	}
	now := time.Now()
	switch {
	case strings.Contains(line, "LISTEN ") && strings.Contains(line, "on_demand=true"):
		f.live = Live{Phase: "listening", Updated: now}
		f.note("入口已打开，玩家加入时加载农场")
		select {
		case <-pr.listening:
		default:
			close(pr.listening)
		}
		f.notify("start", "")
	case strings.Contains(line, "START pid="):
		f.live = Live{Phase: "loading", Updated: now}
		f.note("正在加载农场")
	case strings.Contains(line, "READY 127.0.0.1:"):
		f.live.Phase = "ready"
		if match := cabinLine.FindStringSubmatch(line); match != nil {
			f.live.Cabins = parseInt(match[1])
		}
		f.note("农场已加载")
	case strings.Contains(line, "CABIN_ADDED "):
		f.note("已在空地新增小屋，过夜保存后生效")
	case strings.Contains(line, "No unobstructed, accessible cabin site"):
		f.live.Alert = "没有可通行的空地。请停服后撤销计划，或先在游戏中腾出地方。"
		f.note(f.live.Alert)
	case strings.Contains(line, "world peers="):
		m := worldLine.FindStringSubmatch(line)
		if m == nil {
			return
		}
		old := f.live.Players
		f.live.Phase = "ready"
		f.live.Peers = parseInt(m[1])
		f.live.Players = parseInt(m[2])
		f.live.Day = parseInt(m[3])
		f.live.Time = parseInt(m[4])
		f.live.Paused = m[5] == "True"
		f.live.Memory = parseInt(m[6])
		f.live.Updated = now
		if f.live.Players > old {
			f.note(fmt.Sprintf("有人加入，现在有 %d 人在线", f.live.Players))
			f.notify("join", "")
		}
		if f.live.Players < old {
			f.note(fmt.Sprintf("有人离开，现在有 %d 人在线", f.live.Players))
			f.notify("leave", "")
		}
	case strings.Contains(line, "BACKUP_FAILED"):
		f.live.BackupError = true
		f.live.Alert = "备份失败，游戏正在重试。请检查磁盘空间，暂时不要停服。"
		f.note(f.live.Alert)
	case strings.Contains(line, "BACKUP sha256="):
		m := backupLine.FindStringSubmatch(line)
		if m == nil {
			return
		}
		before := f.info.Digest
		f.live.BackupError = false
		f.live.Alert = ""
		f.refresh()
		if f.live.Alert != "" {
			f.live.BackupError = true
		} else if !strings.EqualFold(m[1], f.info.Digest) {
			f.live.BackupError = true
			f.live.Alert = "最近一次保存的校验值不一致，请检查存档。"
		} else if f.info.Digest != before {
			f.live.Cabins = f.info.Cabins
			f.note(fmt.Sprintf("已保留第 %d 年第 %d 天的存档", f.info.Year, f.info.Day))
			if before != "" {
				f.notify("saved", filepath.Join(f.world(), "Backups", "day-"+strings.ToUpper(m[1])+".zip"))
			}
		}
	case strings.Contains(line, "STOP pid="):
		f.live = Live{Phase: "listening", Updated: now, Alert: f.live.Alert, BackupError: f.live.BackupError}
		f.note("游戏进程已退出，入口仍在等待玩家")
	case strings.Contains(line, "host exit:") || strings.Contains(line, "start failed:") || strings.Contains(line, "shutdown still pending"):
		if f.live.Alert == "" {
			f.live.Alert = "引擎意外退出，请先核对最近的备份和服务器日志。"
		}
		f.note(f.live.Alert)
	}
}

func (f *Farm) watch(pr *process, output io.ReadCloser) {
	defer close(pr.done)
	scan := bufio.NewScanner(output)
	scan.Buffer(make([]byte, 8192), 1024*1024)
	for scan.Scan() {
		line := scan.Text()
		f.line(pr, line)
		// Native logs stay with the local service. Never return them via the LAN API.
		if strings.Contains(line, "Exception") || strings.Contains(line, "BACKUP_FAILED") || strings.Contains(line, "host exit:") ||
			strings.Contains(line, "LISTEN ") || strings.Contains(line, "READY ") || strings.Contains(line, "world peers=") ||
			strings.Contains(line, "BACKUP sha256=") || strings.Contains(line, "STOP pid=") || strings.Contains(line, "START pid=") ||
			strings.Contains(line, "OWNER_SERIALIZED") || strings.Contains(line, "address already in use") {
			log.Printf("[%s] %s", filepath.Base(filepath.Dir(pr.stopFile)), line)
		}
	}
	if scan.Err() != nil {
		_, _ = io.Copy(io.Discard, output)
	}
	err := pr.cmd.Wait()
	f.mu.Lock()
	defer f.mu.Unlock()
	if f.proc != pr {
		return
	}
	if f.gate != nil {
		f.gate.Close()
		f.gate = nil
	}
	if f.lanGate != nil {
		f.lanGate.Close()
		f.lanGate = nil
	}
	f.proc = nil
	os.Remove(pr.stopFile)
	f.live = Live{Phase: "off", Updated: time.Now(), Alert: f.live.Alert, BackupError: f.live.BackupError}
	if err != nil || !pr.stopping {
		f.live.Alert = "游戏入口异常退出。检查端口和上次存档后再启动。"
		log.Printf("entry %s stopped (%v)", f.spec.ID, err)
	}
	f.note("游戏入口已关闭")
	f.notify("stop", "")
}

func (f *Farm) args(stop string) []string {
	c, s := f.cfg, f.spec
	listen, allowed := "0.0.0.0", "127.0.0.1,"+c.Local
	if s.Launcher {
		listen, allowed = "127.0.0.1", "127.0.0.1"
	}
	args := []string{"-listen", portAddr(listen, s.Port), "-allow", allowed,
		"-stop-file", stop, "-upstream", portAddr("127.0.0.1", s.Backend), "--", c.Dotnet, c.host(),
		"--game", c.Game, "--state", f.world(), "--port", strconv.Itoa(s.Backend), "--empty-mode", s.Mode,
		"--idle-exit", strconv.Itoa(s.Idle), "--playable-owner", strconv.FormatBool(s.OwnerSeat), "--min-cabins", strconv.Itoa(s.Extra)}
	if s.NewName != "" && f.info.Digest == "" {
		args = append(args, "--new-farm", s.NewName, "--farm-type", s.Layout, "--cabins", strconv.Itoa(s.Cabins))
	}
	return args
}
func (f *Farm) start(remember bool) error {
	f.op.Lock()
	defer f.op.Unlock()
	f.mu.Lock()
	if f.retired {
		f.mu.Unlock()
		return errors.New("农场已归档")
	}
	if f.active() {
		f.mu.Unlock()
		return errors.New("服务器已启动")
	}
	if f.spec.NewName == "" || f.info.Digest != "" {
		f.live.Alert = ""
		f.refresh()
		if f.live.Alert != "" {
			f.mu.Unlock()
			return errors.New("当前存档无法读取，请先从备份恢复")
		}
	}
	test, err := net.ListenPacket("udp4", portAddr("127.0.0.1", f.spec.Backend))
	if err != nil {
		f.mu.Unlock()
		return errors.New("游戏内部端口已被占用")
	}
	test.Close()
	pr := &process{stopFile: filepath.Join(f.dir(), ".stop-"+randomID(8)), done: make(chan struct{}), listening: make(chan struct{})}
	pr.cmd = exec.Command(f.cfg.edge(), f.args(pr.stopFile)...)
	pr.cmd.Env = f.cfg.childEnv(f.dir())
	if f.spec.Harvest != "" {
		content := filepath.Join(f.cfg.Engine, "harvest.json")
		if digest, err := hashFile(content); err != nil || digest != f.spec.Harvest {
			f.mu.Unlock()
			return errors.New("四季丰收与服务器固定版本不一致，未启动")
		}
		pr.cmd.Env = append(pr.cmd.Env, "UNIFIED_HARVEST_CONTENT="+content, "UNIFIED_HARVEST_SHA256="+f.spec.Harvest)
	}
	pr.cmd.Dir = f.dir()
	output, err := pr.cmd.StdoutPipe()
	if err != nil {
		f.mu.Unlock()
		return errors.New("无法读取引擎运行状态")
	}
	pr.cmd.Stderr = pr.cmd.Stdout
	if err = pr.cmd.Start(); err != nil {
		output.Close()
		f.mu.Unlock()
		return errors.New("游戏入口启动失败，请核对执行权限")
	}
	f.proc = pr
	f.live = Live{Phase: "starting", Updated: time.Now()}
	f.mu.Unlock()
	go f.watch(pr, output)
	select {
	case <-pr.listening:
	case <-pr.done:
		return errors.New("入口没有启动，请检查端口冲突")
	case <-time.After(8 * time.Second):
		f.requestStop(false, true)
		return errors.New("入口启动超时")
	}
	f.mu.Lock()
	if f.proc != pr {
		f.mu.Unlock()
		return errors.New("游戏入口意外退出")
	}
	s := f.spec
	if s.Launcher {
		f.lanGate, err = entrance.ListenLAN(f.cfg.local.Addr(), s.Port)
		if err != nil {
			err = errors.New("账号联机入口绑定失败，请检查局域网端口")
		}
	}
	if r, ok := f.cfg.route(s.Public); ok && err == nil {
		f.gate, err = entrance.Listen(r.Gate, s.Port, s.Friends)
		f.routeID = randomID(12)
		if err != nil {
			err = errors.New("公网入口被占用，请检查本机转发设置")
		}
	}
	if err == nil && remember && !s.Enabled {
		s.Enabled = true
		err = f.save(s)
	}
	f.mu.Unlock()
	if err != nil {
		f.requestStop(false, true)
	}
	return err
}

func (f *Farm) stop(remember, shutdown bool) error {
	f.op.Lock()
	defer f.op.Unlock()
	return f.requestStop(remember, shutdown)
}
func (f *Farm) requestStop(remember, shutdown bool) error {
	f.mu.Lock()
	if !shutdown && f.active() && (f.inUse() || f.live.BackupError) {
		f.mu.Unlock()
		return errors.New("还有玩家、正在保存或运行状态不明，请等过夜存档并离开后再停服")
	}
	s := f.spec
	if remember && s.Enabled {
		s.Enabled = false
		if err := f.save(s); err != nil {
			f.mu.Unlock()
			return err
		}
	}
	pr := f.proc
	if pr == nil {
		f.mu.Unlock()
		return nil
	}
	if !pr.stopping {
		mark, err := os.OpenFile(pr.stopFile, os.O_WRONLY|os.O_CREATE|os.O_EXCL, 0600)
		if err != nil {
			f.mu.Unlock()
			return errors.New("无法写入停服请求，请检查磁盘状态")
		}
		mark.Close()
		pr.stopping = true
		f.live.Phase = "stopping"
		if f.gate != nil {
			f.gate.Close()
			f.gate = nil
		}
	}
	f.mu.Unlock()
	select {
	case <-pr.done:
		f.mu.Lock()
		defer f.mu.Unlock()
		if pr.cmd.ProcessState == nil || !pr.cmd.ProcessState.Success() {
			return errors.New("未正常退出，请确认最新存档并检查日志")
		}
		return nil
	case <-time.After(48 * time.Second):
		return errors.New("引擎仍在处理停服请求，未强制中断")
	}
}

func (p *Panel) configureRoute(f *Farm, on bool, port int, domain string) error {
	p.change.Lock()
	defer p.change.Unlock()
	if p.byID(f.id) != f {
		return errors.New("服务器已归档")
	}
	f.op.Lock()
	defer f.op.Unlock()
	domain = strings.TrimSuffix(strings.ToLower(strings.TrimSpace(domain)), ".")
	if on {
		var err error
		if port, err = p.publicSlot(f, port); err != nil {
			return err
		}
		if domain != "" {
			if !p.cfg.hostPermitted(domain) {
				return errors.New("请从本机已经配置的域名中选择")
			}
			ctx, cancel := context.WithTimeout(context.Background(), 4*time.Second)
			defer cancel()
			ips, err := net.DefaultResolver.LookupNetIP(ctx, "ip", domain+".")
			if err != nil || len(ips) == 0 || !slices.ContainsFunc(ips, func(ip netip.Addr) bool { return ip.Unmap().String() == p.cfg.PublicIP }) {
				return errors.New("域名尚未指向国内入口。请先用 IP 地址，或在域名服务商处完成 DNS 解析。")
			}
			for _, ip := range ips {
				if ip.Unmap().String() != p.cfg.PublicIP {
					return errors.New("域名还指向其他地址，请先核对解析记录")
				}
			}
		}
	} else {
		port = 0
		domain = ""
	}
	f.mu.Lock()
	defer f.mu.Unlock()
	s := f.spec
	change := port != s.Public
	if change && s.Public != 0 && f.inUse() {
		return errors.New("还有玩家在线，请等离开后再切换公网入口")
	}
	s.Public = port
	s.Domain = domain
	var gate *entrance.Gate
	if change && on && f.active() {
		r, _ := p.cfg.route(port)
		var err error
		gate, err = entrance.Listen(r.Gate, s.Port, s.Friends)
		if err != nil {
			return errors.New("转发端口被占用")
		}
	}
	if err := f.save(s); err != nil {
		if gate != nil {
			gate.Close()
		}
		return err
	}
	if change {
		if f.gate != nil {
			f.gate.Close()
		}
		f.gate = gate
		f.routeID = randomID(12)
	}
	f.note("已更新联机地址")
	return nil
}
