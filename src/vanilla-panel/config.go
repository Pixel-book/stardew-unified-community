// The panel is a LAN-only control plane for the licensed, local Windows or Linux host.
package main

import (
	"bytes"
	"crypto/rand"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net"
	"net/netip"
	"os"
	"path/filepath"
	"regexp"
	"runtime"
	"strconv"
	"strings"
	"time"
	"unicode"
	"unicode/utf8"
)

type Route struct {
	Public int `json:"public"`
	Gate   int `json:"gate"`
}

type Config struct {
	Listen       string   `json:"listen"`
	Local        string   `json:"lan"`
	Data         string   `json:"data"`
	Engine       string   `json:"engine"`
	Dotnet       string   `json:"dotnet"`
	Game         string   `json:"game"`
	Addons       string   `json:"addons"`
	TLSCert      string   `json:"cert"`
	TLSKey       string   `json:"key"`
	FirstPort    int      `json:"firstPort"`
	PublicIP     string   `json:"publicIP"`
	Routes       []Route  `json:"routes"`
	Domains      []string `json:"domains"`
	RouteStatus  string   `json:"routeStatus"`
	RouteRequest string   `json:"routeRequest"`
	lan          netip.Prefix
	local        netip.AddrPort
}

func loadConfig(path string) (Config, error) {
	var c Config
	if err := loadJSON(path, &c); err != nil {
		return c, err
	}
	return c, c.validate()
}
func (c *Config) validate() error {
	a, err := netip.ParseAddrPort(c.Listen)
	if err != nil || !a.Addr().Is4() || (!a.Addr().IsLoopback() && !a.Addr().IsPrivate()) || a.Port() < 1024 {
		return errors.New("请给面板指定局域网 IPv4 地址和端口")
	}
	lan, err := netip.ParsePrefix(c.Local)
	if err != nil || lan != lan.Masked() || !lan.Contains(a.Addr()) || !(lan.Addr().IsPrivate() || lan.Addr().IsLoopback()) || lan.Bits() < 8 {
		return errors.New("请核对管理网段和监听地址")
	}
	if !a.Addr().IsLoopback() {
		valid := false
		for _, block := range []string{"10.0.0.0/8", "192.168.0.0/16", "172.16.0.0/12"} {
			prefix := netip.MustParsePrefix(block)
			if prefix.Contains(a.Addr()) && lan.Bits() >= prefix.Bits() {
				valid = true
			}
		}
		if !valid {
			return errors.New("管理网段不能覆盖公网地址")
		}
	}
	c.lan, c.local = lan, a
	if c.FirstPort < 1024 || c.FirstPort > 60000 {
		return errors.New("起始端口超出范围")
	}
	if len(c.Routes) > 16 {
		return errors.New("最多设置 16 个转发入口")
	}
	if len(c.Routes) > 0 {
		ip, err := netip.ParseAddr(c.PublicIP)
		if err != nil || !ip.Is4() || !ip.IsGlobalUnicast() || !filepath.IsAbs(c.RouteStatus) || !filepath.IsAbs(c.RouteRequest) || c.RouteStatus == c.RouteRequest {
			return errors.New("请核对直连入口及线路状态文件")
		}
	}
	seen := map[int]bool{}
	for _, r := range c.Routes {
		if r.Public < 1024 || r.Gate < 1024 || r.Public > 65535 || r.Gate > 65535 || seen[r.Public] || seen[r.Gate] || r.Public == r.Gate {
			return errors.New("转发端口重复或超出范围")
		}
		seen[r.Public] = true
		seen[r.Gate] = true
	}
	for _, s := range c.Domains {
		if !domainOK(s) {
			return errors.New("域名格式不正确，请使用 ASCII 或 Punycode")
		}
	}
	for _, p := range []string{c.Data, c.Engine, c.Dotnet, c.Game, c.Addons, c.TLSCert, c.TLSKey} {
		if !filepath.IsAbs(p) {
			return errors.New("运行目录、证书和程序路径需使用绝对路径")
		}
	}
	return nil
}
func (c Config) checkFiles() error {
	files := []string{c.Dotnet, c.edge(), c.host(), c.TLSCert, c.TLSKey}
	if runtime.GOOS != "windows" {
		files = append(files, filepath.Join(c.Engine, "host", "liblwjgl_lz4.so"))
	}
	for _, d := range []string{"Stardew Valley", "StardewValley.GameData", "MonoGame.Framework", "xTile", "Lidgren.Network", "System.Data.HashFunction.Interfaces", "System.Data.HashFunction.Core", "System.Data.HashFunction.xxHash"} {
		files = append(files, filepath.Join(c.Game, d+".dll"))
	}
	for _, p := range files {
		f, err := os.Open(p)
		if err != nil {
			return fmt.Errorf("请补齐本机文件 %s", p)
		}
		st, err := f.Stat()
		f.Close()
		if err != nil || !st.Mode().IsRegular() || st.Size() == 0 {
			return fmt.Errorf("文件不可用 %s", p)
		}
	}
	if st, err := os.Stat(filepath.Join(c.Game, "Content", "Maps")); err != nil || !st.IsDir() {
		return errors.New("找不到游戏地图目录 Content/Maps")
	}
	return nil
}
func (c Config) edge() string {
	if runtime.GOOS == "windows" {
		return filepath.Join(c.Engine, "vanilla-edge.exe")
	}
	return filepath.Join(c.Engine, "vanilla-edge")
}
func (c Config) host() string { return filepath.Join(c.Engine, "host", "Unified.VanillaHost.dll") }
func (c Config) root() string { return filepath.Join(c.Data, "farms") }
func (c Config) route(port int) (Route, bool) {
	for _, r := range c.Routes {
		if port == r.Public {
			return r, true
		}
	}
	return Route{}, false
}
func (c Config) address() string { return c.local.Addr().String() }
func (c Config) childEnv(home string) []string {
	if runtime.GOOS == "windows" {
		system := os.Getenv("SystemRoot")
		return []string{"SystemRoot=" + system, "WINDIR=" + system, "PATH=" + filepath.Dir(c.Dotnet) + ";" + filepath.Join(system, "System32"),
			"DOTNET_ROOT=" + filepath.Dir(c.Dotnet), "DOTNET_CLI_TELEMETRY_OPTOUT=1", "DOTNET_GCConserveMemory=5",
			"USERPROFILE=" + home, "HOME=" + home, "APPDATA=" + home, "LOCALAPPDATA=" + home, "TEMP=" + home, "TMP=" + home,
			"SDL_AUDIODRIVER=dummy", "ALSOFT_DRIVERS=null"}
	}
	return []string{"PATH=" + filepath.Dir(c.Dotnet) + ":/usr/bin:/bin", "DOTNET_ROOT=" + filepath.Dir(c.Dotnet), "HOME=" + home,
		"LANG=C.UTF-8", "TZ=Asia/Shanghai", "SDL_VIDEODRIVER=offscreen", "SDL_AUDIODRIVER=dummy", "ALSOFT_DRIVERS=null",
		"EGL_PLATFORM=surfaceless", "LIBGL_ALWAYS_SOFTWARE=1", "LP_NUM_THREADS=1", "DOTNET_GCConserveMemory=5",
		"DOTNET_CLI_TELEMETRY_OPTOUT=1", "LD_LIBRARY_PATH=" + filepath.Join(c.Engine, "host")}
}
func (c Config) hostPermitted(domain string) bool {
	if !domainOK(domain) {
		return false
	}
	for _, zone := range c.Domains {
		name, child := strings.CutSuffix(domain, "."+zone)
		if child && !strings.Contains(name, ".") {
			return true
		}
	}
	return false
}

var idPattern = regexp.MustCompile(`^[a-f0-9]{24}$`)
var hashPattern = regexp.MustCompile(`^[a-f0-9]{64}$`)
var labelPattern = regexp.MustCompile(`^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$`)

func domainOK(d string) bool {
	if len(d) > 253 || !strings.Contains(d, ".") {
		return false
	}
	if _, err := netip.ParseAddr(d); err == nil {
		return false
	}
	for _, part := range strings.Split(d, ".") {
		if !labelPattern.MatchString(part) {
			return false
		}
	}
	return true
}
func validText(s string, limit int) bool {
	return s != "" && strings.TrimSpace(s) == s && utf8.ValidString(s) && utf8.RuneCountInString(s) <= limit && strings.IndexFunc(s, unicode.IsControl) < 0
}
func randomID(n int) string {
	p := make([]byte, n)
	if _, err := rand.Read(p); err != nil {
		panic(err)
	}
	return hex.EncodeToString(p)
}
func portAddr(ip string, port int) string { return net.JoinHostPort(ip, strconv.Itoa(port)) }
func decode(r io.Reader, v any) error {
	d := json.NewDecoder(r)
	d.DisallowUnknownFields()
	if err := d.Decode(v); err != nil {
		return err
	}
	if d.Decode(new(any)) != io.EOF {
		return errors.New("内容末尾有多余数据")
	}
	return nil
}
func loadJSON(file string, v any) error {
	b, err := os.ReadFile(file)
	if err != nil {
		return err
	}
	return decode(bytes.NewReader(b), v)
}
func writeJSON(file string, v any) error {
	b, err := json.MarshalIndent(v, "", "  ")
	if err != nil {
		return err
	}
	return replaceFile(file, append(b, '\n'))
}
func replaceFile(file string, data []byte) error {
	dir := filepath.Dir(file)
	f, err := os.CreateTemp(dir, ".tmp-")
	if err != nil {
		return err
	}
	defer os.Remove(f.Name())
	if _, err = f.Write(data); err == nil {
		err = f.Sync()
	}
	closeErr := f.Close()
	if err != nil {
		return err
	}
	if closeErr != nil {
		return closeErr
	}
	if err = os.Rename(f.Name(), file); err != nil {
		return err
	}
	if d, e := os.Open(dir); e == nil {
		d.Sync()
		d.Close()
	}
	return nil
}

type RouteState struct {
	Updated time.Time `json:"updated"`
	Ports   []int     `json:"ports"`
}

func (c Config) liveRoutes() []int {
	var state RouteState
	if c.RouteStatus != "" && loadJSON(c.RouteStatus, &state) == nil && time.Since(state.Updated) < 35*time.Second && !state.Updated.After(time.Now().Add(3*time.Second)) {
		return state.Ports
	}
	return nil
}
