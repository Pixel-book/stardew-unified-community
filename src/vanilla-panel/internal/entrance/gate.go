// Package entrance admits vanilla friends behind a local, trusted frpc.
// The game only sees UDP payloads. No inventory, movement or other game
// messages are interpreted or replayed here.
package entrance

import (
	"bytes"
	"encoding/binary"
	"errors"
	"net"
	"net/netip"
	"slices"
	"sync"
	"sync/atomic"
	"time"
)

var (
	header    = []byte("\r\n\r\n\x00\r\nQUIT\n")
	discovery = []byte{0x88, 0, 0, 0, 0}
	loop      = netip.MustParseAddr("127.0.0.1")
)

const (
	ttl        = 35 * time.Second
	maxPayload = 1500
)

type Request struct {
	IP string    `json:"ip"`
	At time.Time `json:"at"`
}

type Gate struct {
	sock    *net.UDPConn
	port    uint16
	to      *net.UDPAddr
	mu      sync.Mutex
	allowed map[string]string
	// Non-nil only on the LAN socket. A login can open one UDP peer; the
	// permanent FRP allow-list is never reused to authenticate a LAN peer.
	grants   map[string]pendingJoin
	requests []Request
	active   map[netip.AddrPort]*peer
	done     chan struct{}
	replies  sync.WaitGroup
}

type peer struct {
	ip      string
	conn    *net.UDPConn
	expires atomic.Int64
}

func Listen(port, upstream int, friends map[string]string) (*Gate, error) {
	if port < 1024 || port > 65535 || upstream < 1024 || upstream > 65535 || port == upstream {
		return nil, errors.New("公网转发端口无效")
	}
	sock, err := net.ListenUDP("udp4", &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1), Port: port})
	if err != nil {
		return nil, err
	}
	g := &Gate{sock: sock, port: uint16(port), to: &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1), Port: upstream}, allowed: friends, active: make(map[netip.AddrPort]*peer), done: make(chan struct{})}
	go g.serve()
	return g, nil
}

func ListenLAN(ip netip.Addr, port int) (*Gate, error) {
	if !ip.Is4() || ip.IsUnspecified() || ip == loop || port < 1024 || port > 65535 {
		return nil, errors.New("invalid LAN listener")
	}
	sock, err := net.ListenUDP("udp4", net.UDPAddrFromAddrPort(netip.AddrPortFrom(ip, uint16(port))))
	if err != nil {
		return nil, err
	}
	g := &Gate{sock: sock, to: &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1), Port: port}, grants: map[string]pendingJoin{}, active: map[netip.AddrPort]*peer{}, done: make(chan struct{})}
	go g.serve()
	return g, nil
}

// IP alone is not a unique reservation key. Several household members may
// launch simultaneously from one address, with different UDP source ports.
// Keep at most one outstanding reservation per authenticated account per farm.
type pendingJoin struct {
	address netip.Addr
	until   time.Time
}

func (g *Gate) Grant(ip netip.Addr, account string) bool {
	g.mu.Lock()
	defer g.mu.Unlock()
	if g.grants == nil || account == "" || !ip.Is4() || ip.IsUnspecified() {
		return false
	}
	now := time.Now()
	for k, v := range g.grants {
		if !v.until.After(now) {
			delete(g.grants, k)
		}
	}
	if _, known := g.grants[account]; !known && len(g.grants) >= 128 {
		return false
	}
	g.grants[account] = pendingJoin{address: ip, until: now.Add(3 * time.Minute)}
	return true
}

// Called under mu. The native discovery datagram carries no account ID.
// Consume the oldest matching admission only for the first discovery from
// a new source port. Retries by an active peer never debit a second slot.
func (g *Gate) consume(ip netip.Addr, now time.Time) bool {
	var selected string
	var oldest time.Time
	for key, grant := range g.grants {
		if !grant.until.After(now) {
			delete(g.grants, key)
		} else if grant.address == ip && (selected == "" || grant.until.Before(oldest)) {
			selected = key
			oldest = grant.until
		}
	}
	if selected == "" {
		return false
	}
	delete(g.grants, selected)
	return true
}

func (g *Gate) Close() {
	g.sock.Close()
	<-g.done
	g.replies.Wait()
}

func (g *Gate) Requests() []Request {
	g.mu.Lock()
	defer g.mu.Unlock()
	var list []Request
	for _, r := range g.requests {
		if time.Since(r.At) < 15*time.Minute {
			if _, ok := g.allowed[r.IP]; !ok {
				list = append(list, r)
			}
		}
	}
	return list
}

// The caller always publishes a fresh, immutable map.
func (g *Gate) Update(friends map[string]string) {
	g.mu.Lock()
	defer g.mu.Unlock()
	g.allowed = friends
	for _, p := range g.active {
		if _, ok := friends[p.ip]; !ok && p.conn != nil {
			p.conn.Close()
			p.conn = nil
		}
	}
}

// frpc v0.70.1 prefixes only the FIRST datagram per mapping. Tie that
// header to the local UDP endpoint, including for rejected applicants.
// Never reinterpret subsequent bytes as a new identity.
func first(b []byte, port uint16) (string, bool) {
	if len(b) != 28+len(discovery) || !bytes.Equal(b[:12], header) || b[12] != 0x21 || b[13] != 0x12 ||
		binary.BigEndian.Uint16(b[14:]) != 12 || !bytes.Equal(b[20:24], []byte{127, 0, 0, 1}) ||
		binary.BigEndian.Uint16(b[24:]) == 0 || binary.BigEndian.Uint16(b[26:]) != port ||
		!bytes.Equal(b[28:], discovery) {
		return "", false
	}
	src := netip.AddrFrom4([4]byte(b[16:20]))
	if !src.IsGlobalUnicast() || src.IsLoopback() || src.IsUnspecified() {
		return "", false
	}
	return src.String(), true
}

func (g *Gate) serve() {
	defer close(g.done)
	defer func() {
		g.mu.Lock()
		defer g.mu.Unlock()
		for _, p := range g.active {
			if p.conn != nil {
				p.conn.Close()
			}
		}
	}()
	var buf [65535]byte
	// Install a deadline before the very first read, even on a coarse clock.
	var next time.Time
	for {
		if time.Now().After(next) {
			now := time.Now()
			g.mu.Lock()
			for key, p := range g.active {
				if p.expires.Load() <= now.UnixNano() {
					if p.conn != nil {
						p.conn.Close()
					}
					delete(g.active, key)
				}
			}
			g.mu.Unlock()
			next = now.Add(3 * time.Second)
			g.sock.SetReadDeadline(next)
		}
		n, src, err := g.sock.ReadFromUDPAddrPort(buf[:])
		if err != nil {
			if ne, ok := err.(net.Error); ok && ne.Timeout() {
				continue
			}
			return
		}
		if (g.grants == nil && src.Addr() != loop) || n == 0 {
			continue
		}
		g.send(src, buf[:n], time.Now())
	}
}

func (g *Gate) send(src netip.AddrPort, b []byte, now time.Time) {
	g.mu.Lock()
	defer g.mu.Unlock()
	p := g.active[src]
	if g.grants != nil && p == nil {
		if !bytes.Equal(b, discovery) || len(g.active) >= 32 || !g.consume(src.Addr(), now) {
			return
		}
		p = &peer{ip: src.Addr().String()}
		g.active[src] = p
	}
	if p == nil {
		if len(g.active) >= 512 {
			return
		}
		ip, ok := first(b, g.port)
		p = &peer{}
		g.active[src] = p
		if ok {
			p.ip = ip
			b = b[28:]
			if _, allowed := g.allowed[ip]; !allowed {
				g.requests = slices.DeleteFunc(g.requests, func(r Request) bool { return r.IP == ip })
				g.requests = append([]Request{{ip, now}}, g.requests...)
				if len(g.requests) > 16 {
					g.requests = g.requests[:16]
				}
			}
		}
	}
	p.expires.Store(now.Add(ttl).UnixNano())
	if p.ip == "" || len(b) > maxPayload || bytes.HasPrefix(b, header) {
		return
	}
	if _, ok := g.allowed[p.ip]; g.grants == nil && !ok {
		return
	}
	if p.conn == nil {
		if !bytes.Equal(b, discovery) {
			return
		}
		count := 0
		for _, q := range g.active {
			if q.conn != nil {
				count++
			}
		}
		if count >= 32 {
			return
		}
		sock, err := net.DialUDP("udp4", nil, g.to)
		if err != nil {
			return
		}
		p.conn = sock
		g.replies.Add(1)
		go g.reply(sock, src, p)
	}
	_, _ = p.conn.Write(b)
}

func (g *Gate) reply(c *net.UDPConn, dest netip.AddrPort, p *peer) {
	defer g.replies.Done()
	defer c.Close()
	var b [maxPayload + 1]byte
	for {
		n, err := c.Read(b[:])
		if err != nil {
			return
		}
		if n == 0 || n > maxPayload {
			continue
		}
		p.expires.Store(time.Now().Add(ttl).UnixNano())
		_, _ = g.sock.WriteToUDPAddrPort(b[:n], dest)
	}
}
