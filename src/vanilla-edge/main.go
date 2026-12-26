// vanilla-edge preserves each direct-IP client's UDP endpoint while the farm
// starts on demand. It does not translate, synthesize or modify gameplay data.
package main

import (
	"context"
	"errors"
	"flag"
	"fmt"
	"log"
	"net"
	"net/netip"
	"os"
	"os/signal"
	"path/filepath"
	"strconv"
	"strings"
	"syscall"
	"time"
)

type config struct {
	listen, upstream netip.AddrPort
	allowed          []netip.Prefix
	maxPeers         int
	idle, quitAfter  time.Duration
	command          []string
	activated        bool
	stopFile         string
}

func parse(args []string) (config, error) {
	var c config
	f := flag.NewFlagSet("vanilla-edge", flag.ContinueOnError)
	listen := f.String("listen", "127.0.0.1:24642", "UDP IPv4 address:port")
	backend := f.String("upstream", "127.0.0.1:24643", "loopback or private farm IPv4:port")
	allow := f.String("allow", "127.0.0.1/32", "comma-separated player IPv4 addresses or CIDRs")
	f.IntVar(&c.maxPeers, "max-peers", 24, "maximum concurrent endpoint mappings")
	f.DurationVar(&c.idle, "idle", 75*time.Second, "remove inactive mappings after this time")
	f.DurationVar(&c.quitAfter, "quit-after", 0, "exit after inactivity with no farm process or mappings (socket activation)")
	f.BoolVar(&c.activated, "systemd", false, "use one inherited systemd UDP socket")
	f.StringVar(&c.stopFile, "stop-file", "", "gracefully stop when this new absolute local file appears")
	if err := f.Parse(args); err != nil {
		return c, err
	}
	var err error
	c.command = f.Args()
	if c.stopFile != "" {
		if !filepath.IsAbs(c.stopFile) {
			return c, errors.New("stop-file must be an absolute path")
		}
		if dir, err := os.Stat(filepath.Dir(c.stopFile)); err != nil || !dir.IsDir() {
			return c, errors.New("stop-file directory is unavailable")
		}
		if _, err := os.Lstat(c.stopFile); !errors.Is(err, os.ErrNotExist) {
			return c, errors.New("stop-file already exists or is inaccessible")
		}
	}
	if c.listen, err = netip.ParseAddrPort(*listen); err != nil || !c.listen.Addr().Is4() || c.listen.Port() == 0 || c.listen.Addr().IsMulticast() {
		return c, errors.New("expected IPv4:port for listen")
	}
	if c.upstream, err = netip.ParseAddrPort(*backend); err != nil || !c.upstream.Addr().Is4() ||
		(!c.upstream.Addr().IsLoopback() && !c.upstream.Addr().IsPrivate()) || c.upstream.Port() == 0 {
		return c, errors.New("upstream must be a private or loopback IPv4 endpoint")
	}
	if c.listen.Port() == c.upstream.Port() && (c.listen.Addr().IsUnspecified() || c.listen == c.upstream) {
		return c, errors.New("listener and upstream must be distinct")
	}
	if len(c.command) > 0 && c.upstream.Addr() != netip.MustParseAddr("127.0.0.1") {
		return c, errors.New("on-demand host must use 127.0.0.1")
	}
	if c.maxPeers < 1 || c.maxPeers > 128 || c.idle < 35*time.Second || c.quitAfter < 0 {
		return c, errors.New("invalid limits (1–128 peers, idle >= 35s, quit-after >= 0)")
	}
	for _, token := range strings.Split(*allow, ",") {
		token = strings.TrimSpace(token)
		if !strings.Contains(token, "/") {
			token += "/32"
		}
		p, err := netip.ParsePrefix(token)
		if err != nil || !p.Addr().Is4() || p.Bits() == 0 || p != p.Masked() {
			return c, fmt.Errorf("expected an explicit player IPv4 address or network, got %q", token)
		}
		c.allowed = append(c.allowed, p)
	}
	return c, nil
}

func (c config) accepts(ip netip.Addr) bool {
	for _, p := range c.allowed {
		if p.Contains(ip) {
			return true
		}
	}
	return false
}

func listenUDP(c config) (*net.UDPConn, error) {
	if !c.activated {
		return net.ListenUDP("udp4", net.UDPAddrFromAddrPort(c.listen))
	}
	if os.Getenv("LISTEN_PID") != strconv.Itoa(os.Getpid()) || os.Getenv("LISTEN_FDS") != "1" {
		return nil, errors.New("expected one systemd socket")
	}
	file := os.NewFile(3, "vanilla.socket")
	if file == nil {
		return nil, errors.New("missing systemd descriptor")
	}
	defer file.Close()
	conn, err := net.FilePacketConn(file)
	if err != nil {
		return nil, err
	}
	udp, ok := conn.(*net.UDPConn)
	if !ok || udp.LocalAddr().(*net.UDPAddr).AddrPort() != c.listen {
		conn.Close()
		return nil, errors.New("inherited UDP address does not match -listen")
	}
	return udp, nil
}

func main() {
	c, err := parse(os.Args[1:])
	if errors.Is(err, flag.ErrHelp) {
		return
	}
	if err != nil {
		log.Fatal(err)
	}
	listener, err := listenUDP(c)
	if err != nil {
		log.Fatal(err)
	}
	ctx, cancel := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	defer cancel()
	log.Printf("LISTEN %s upstream=%s on_demand=%t", listener.LocalAddr(), c.upstream, len(c.command) > 0)
	if err := serve(ctx, listener, c); err != nil {
		log.Fatal(err)
	}
}
