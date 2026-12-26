package main

import (
	"errors"
	"fmt"
	"maps"
	"net"
	"net/netip"
	"os"
	"path/filepath"
	"regexp"
	"slices"
	"strconv"
	"strings"
	"sync"
	"time"

	"stardew-unified/vanilla-panel/internal/addons"
	"stardew-unified/vanilla-panel/internal/entrance"
	"stardew-unified/vanilla-panel/internal/savecheck"
)

const farmLimit = 16

var layouts = []string{"Standard", "Riverland", "Forest", "Hilltop", "Wilderness", "FourCorners", "Beach", "Meadowlands"}
var namePattern = regexp.MustCompile(`^[\p{L}\p{Nd}]{1,12}$`)

type Settings struct {
	Label string `json:"label"`
	Mode  string `json:"mode"`
	Idle  int    `json:"idle"`
	Extra int    `json:"extra"`
}

type Spec struct {
	Pack *ClientPack `json:"pack,omitempty"`
	Settings
	Launcher  bool              `json:"launcher,omitempty"`
	Harvest   string            `json:"harvest,omitempty"`
	ID        string            `json:"id"`
	Created   time.Time         `json:"created"`
	Layout    string            `json:"layout"`
	NewName   string            `json:"newName,omitempty"`
	Cabins    int               `json:"cabins"`
	OwnerSeat bool              `json:"ownerSeat"`
	Version   string            `json:"version"`
	Source    string            `json:"source,omitempty"`
	Port      int               `json:"port"`
	Backend   int               `json:"backend"`
	Enabled   bool              `json:"enabled"`
	Public    int               `json:"public"`
	Domain    string            `json:"domain"`
	Friends   map[string]string `json:"friends"`
	Mods      map[string]string `json:"mods"`
}

func (s Spec) validate(c Config) error {
	if s.Pack != nil {
		if !s.Launcher {
			return errors.New("签名包需要启动器模式")
		}
		if err := s.Pack.validate(); err != nil {
			return err
		}
	}
	if s.Harvest != "" && (!s.Launcher || !hashPattern.MatchString(s.Harvest)) {
		return errors.New("农场规则摘要无效")
	}
	if !idPattern.MatchString(s.ID) || !idPattern.MatchString(s.Version) || !validText(s.Label, 36) {
		return errors.New("请填写 1 到 36 个字的服务器名称")
	}
	if s.Mode != "pause" && s.Mode != "last-save" {
		return errors.New("请选择无人在线时的处理方式")
	}
	if s.Idle < 30 || s.Idle > 86400 {
		return errors.New("等待时间可设为 30 秒至 24 小时")
	}
	if s.Port < 1024 || s.Backend < 1024 || s.Port > 65535 || s.Backend > 65535 || s.Port == s.Backend {
		return errors.New("端口设置无效")
	}
	if s.NewName != "" {
		if !namePattern.MatchString(s.NewName) || len([]rune(s.NewName)) > 12 || s.OwnerSeat || s.Source != "" || !slices.Contains(layouts, s.Layout) || s.Cabins < 1 || s.Cabins > 7 {
			return errors.New("新农场名称限 1 到 12 个汉字、字母或数字，请选择地图和 1 至 7 间小屋")
		}
	} else if !hashPattern.MatchString(s.Source) {
		return errors.New("缺少原始存档记录")
	}
	if s.Extra < 0 || s.Extra > 7 || s.OwnerSeat && s.Extra > 6 {
		return errors.New("请检查小屋数量，保留原房主时最多设置 6 间访客小屋")
	}
	if s.Public != 0 {
		if _, ok := c.route(s.Public); !ok {
			return errors.New("这个公网端口还没有配置国内转发")
		}
	}
	if s.Domain != "" && (s.Public == 0 || !c.hostPermitted(s.Domain)) {
		return errors.New("请在已绑定的域名下选择子域名")
	}
	if len(s.Friends) > 64 {
		return errors.New("一台服务器最多保留 64 个好友地址")
	}
	for k, v := range s.Friends {
		a, err := netip.ParseAddr(k)
		if err != nil || !a.Is4() || !a.IsGlobalUnicast() || !validText(v, 26) {
			return errors.New("请填写好友的 IPv4 地址和备注名")
		}
	}
	return nil
}

type Live struct {
	Phase       string    `json:"phase"`
	Peers       int       `json:"peers"`
	Players     int       `json:"players"`
	Cabins      int       `json:"cabins"`
	Day         int       `json:"day"`
	Time        int       `json:"time"`
	Paused      bool      `json:"paused"`
	Memory      int       `json:"memoryKiB"`
	Updated     time.Time `json:"updated"`
	Alert       string    `json:"alert,omitempty"`
	BackupError bool      `json:"backupError"`
}

type Note struct {
	At      time.Time `json:"at"`
	Message string    `json:"message"`
}

type Farm struct {
	id      string
	retired bool
	op      sync.Mutex // Only one start, stop, restore or export per farm.
	mu      sync.Mutex // Never hold during a native operation or while waiting for a child.
	cfg     Config
	spec    Spec
	info    savecheck.Info
	live    Live
	notes   []Note
	proc    *process
	gate    *entrance.Gate
	lanGate *entrance.Gate
	routeID string
	cache   map[string]Backup
}

func (f *Farm) dir() string     { return filepath.Join(f.cfg.root(), f.id) }
func (f *Farm) world() string   { return filepath.Join(f.dir(), "versions", f.spec.Version) }
func (f *Farm) archive() string { return filepath.Join(f.dir(), "source.zip") }
func (f *Farm) save(s Spec) error {
	if f.retired {
		return errors.New("这座农场已归档，请刷新列表")
	}
	if err := s.validate(f.cfg); err != nil {
		return err
	}
	if err := writeJSON(filepath.Join(f.dir(), "farm.json"), s); err != nil {
		return errors.New("保存设置失败，请检查磁盘空间")
	}
	f.spec = s
	return nil
}
func (f *Farm) note(message string) {
	n := Note{At: time.Now(), Message: message}
	f.notes = append([]Note{n}, f.notes...)
	if len(f.notes) > 40 {
		f.notes = f.notes[:40]
	}
}
func (f *Farm) notify(kind, archive string) {
	for _, r := range addons.Run(f.cfg.Addons, f.spec.Mods, filepath.Join(f.dir(), "addons-state"), addons.Event{Kind: kind, Farm: f.spec.Label, Players: f.live.Players, Archive: archive}) {
		if r.Error != "" {
			f.note("扩展 " + r.ID + " 未执行，" + r.Error)
		} else if r.Message != "" {
			f.note(r.Message)
		}
	}
}
func (f *Farm) active() bool { return f.proc != nil }
func (f *Farm) inUse() bool {
	return f.live.Peers > 0 || f.live.Players > 0 || f.live.Phase == "loading" || (f.live.Phase == "ready" && (time.Since(f.live.Updated) > 50*time.Second || !f.live.Paused))
}
func (f *Farm) refresh() {
	if _, err := os.Stat(filepath.Join(f.world(), ".farm-slot")); err != nil && f.spec.NewName != "" && errors.Is(err, os.ErrNotExist) {
		return
	}
	info, err := savecheck.Inspect(f.world())
	if err != nil {
		f.live.Alert = "当前存档无法核对，请停服后从已验证的备份恢复。"
		return
	}
	f.info = info
}

type Summary struct {
	Spec
	Live      Live               `json:"live"`
	Running   bool               `json:"running"`
	Protected bool               `json:"protected"`
	GateReady bool               `json:"gateReady"`
	Save      savecheck.Info     `json:"save"`
	Activity  []Note             `json:"activity"`
	Requests  []entrance.Request `json:"requests"`
}

func (f *Farm) summary(owner bool) Summary {
	f.mu.Lock()
	defer f.mu.Unlock()
	s := Summary{Spec: f.spec, Live: f.live, Running: f.active(), Protected: f.inUse(), GateReady: f.gate != nil, Save: f.info, Activity: slices.Clone(f.notes)}
	if owner {
		if f.gate != nil {
			s.Requests = f.gate.Requests()
		}
	} else {
		s.Friends = nil
		s.Source = ""
		s.Public = 0
		s.Domain = ""
		s.Backend = 0
		s.GateReady = false
	}
	return s
}

type Panel struct {
	cfg     Config
	mu      sync.RWMutex
	change  sync.Mutex // Serialize port/identity reservations, never gameplay.
	upload  sync.Mutex
	farms   map[string]*Farm
	auth    *Accounts
	closing bool
}

func (p *Panel) list() []*Farm {
	p.mu.RLock()
	all := make([]*Farm, 0, len(p.farms))
	for _, v := range p.farms {
		all = append(all, v)
	}
	p.mu.RUnlock()
	slices.SortFunc(all, func(a, b *Farm) int { return a.created().Compare(b.created()) })
	return all
}
func (f *Farm) created() time.Time { f.mu.Lock(); defer f.mu.Unlock(); return f.spec.Created }
func (p *Panel) byID(id string) *Farm {
	p.mu.RLock()
	defer p.mu.RUnlock()
	return p.farms[id]
}
func (p *Panel) ports() (int, int, error) {
	taken := map[int]bool{}
	for _, r := range p.cfg.Routes {
		taken[r.Gate] = true
	}
	for _, f := range p.list() {
		f.mu.Lock()
		taken[f.spec.Backend] = true
		taken[f.spec.Port] = true
		f.mu.Unlock()
	}
	pick := func(first int) int {
		for port := first; port < first+128; port++ {
			if taken[port] {
				continue
			}
			conn, err := net.ListenPacket("udp4", portAddr("0.0.0.0", port))
			if err == nil {
				conn.Close()
				taken[port] = true
				return port
			}
		}
		return 0
	}
	a, b := pick(p.cfg.FirstPort), pick(p.cfg.FirstPort+2000)
	if a == 0 || b == 0 {
		return 0, 0, errors.New("没有空闲的游戏端口，请检查本机网络设置")
	}
	return a, b, nil
}
func (p *Panel) publicSlot(caller *Farm, port int) (int, error) {
	used := map[int]bool{}
	for _, f := range p.list() {
		if f != caller {
			f.mu.Lock()
			used[f.spec.Public] = true
			f.mu.Unlock()
		}
	}
	for _, r := range p.cfg.Routes {
		if !used[r.Public] && (port == 0 || r.Public == port) {
			return r.Public, nil
		}
	}
	return 0, errors.New("没有可用的公网入口。可以先用局域网，或把另一座农场改为仅限局域网。")
}
func newFarm(c Config, s Spec) *Farm {
	return &Farm{id: s.ID, cfg: c, spec: s, live: Live{Phase: "off"}, cache: map[string]Backup{}}
}
func (p *Panel) loadFarms() error {
	entries, err := os.ReadDir(p.cfg.root())
	if err != nil {
		return err
	}
	used := map[int]bool{}
	public := map[int]bool{}
	for _, entry := range entries {
		if !entry.IsDir() || !idPattern.MatchString(entry.Name()) {
			continue
		}
		var s Spec
		path := filepath.Join(p.cfg.root(), entry.Name(), "farm.json")
		if err := loadJSON(path, &s); err != nil {
			return fmt.Errorf("无法读取服务器配置 %s", entry.Name())
		}
		if s.ID != entry.Name() || used[s.Port] || used[s.Backend] || s.Public != 0 && public[s.Public] {
			return errors.New("服务器编号或端口冲突，请检查数据目录")
		}
		if err := s.validate(p.cfg); err != nil {
			return err
		}
		used[s.Port] = true
		used[s.Backend] = true
		public[s.Public] = true
		f := newFarm(p.cfg, s)
		f.refresh()
		p.farms[s.ID] = f
	}
	return nil
}
func (f *Farm) settings(v Settings) error {
	f.op.Lock()
	defer f.op.Unlock()
	f.mu.Lock()
	defer f.mu.Unlock()
	s := f.spec
	if f.active() && (s.Idle != v.Idle || s.Mode != v.Mode || s.Extra != v.Extra) {
		return errors.New("调整无人策略或添置小屋前，请先停服")
	}
	s.Settings = v
	return f.save(s)
}
func (f *Farm) friend(ip, name string, remove bool) error {
	f.mu.Lock()
	defer f.mu.Unlock()
	s := f.spec
	s.Friends = maps.Clone(s.Friends)
	if s.Friends == nil {
		s.Friends = map[string]string{}
	}
	if remove {
		if f.inUse() {
			return errors.New("有人在线或正在连接。请等大家离开再移除地址。")
		}
		delete(s.Friends, ip)
	} else {
		s.Friends[ip] = strings.TrimSpace(name)
	}
	if err := f.save(s); err != nil {
		return err
	}
	if f.gate != nil {
		f.gate.Update(s.Friends)
	}
	f.note("已更新好友名单")
	return nil
}
func (f *Farm) addon(id, hash string, on bool) error {
	f.mu.Lock()
	defer f.mu.Unlock()
	s := f.spec
	s.Mods = maps.Clone(s.Mods)
	if s.Mods == nil {
		s.Mods = map[string]string{}
	}
	items, _ := addons.Catalog(f.cfg.Addons)
	name := id
	index := slices.IndexFunc(items, func(m addons.Manifest) bool { return m.ID == id })
	if index >= 0 {
		name = items[index].Name
	}
	if !on {
		delete(s.Mods, id)
	} else {
		if index < 0 || items[index].SHA256 != hash {
			return errors.New("扩展内容已变动，请刷新后重新确认")
		}
		s.Mods[id] = hash
	}
	if err := f.save(s); err != nil {
		return err
	}
	if on {
		f.note("已启用「" + name + "」")
	} else {
		f.note("已停用「" + name + "」")
	}
	return nil
}

func parseInt(s string) int { n, _ := strconv.Atoi(s); return n }
