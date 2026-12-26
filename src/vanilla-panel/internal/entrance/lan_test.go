package entrance

import (
	"bytes"
	"net"
	"net/netip"
	"testing"
	"time"
)

func TestLauncherSinglePeerAndSharedIP(t *testing.T) {
	back := loopSocket(t)
	ip := netip.MustParseAddr("127.0.0.2")
	g, err := ListenLAN(ip, int(endpoint(back).Port()))
	if err != nil {
		t.Fatal(err)
	}
	defer g.Close()
	a, b := loopSocket(t), loopSocket(t)
	to := netip.AddrPortFrom(ip, endpoint(back).Port())
	attempt := func(c *net.UDPConn, want bool) {
		t.Helper()
		if _, err := c.WriteToUDPAddrPort(discovery, to); err != nil {
			t.Fatal(err)
		}
		back.SetReadDeadline(time.Now().Add(140 * time.Millisecond))
		var buf [128]byte
		n, remote, err := back.ReadFromUDPAddrPort(buf[:])
		if want != (err == nil) {
			t.Fatalf("admission wanted=%t result=%v", want, err)
		}
		if want {
			if !bytes.Equal(buf[:n], discovery) {
				t.Fatal("payload changed")
			}
			back.WriteToUDPAddrPort([]byte("ok"), remote)
			c.SetReadDeadline(time.Now().Add(time.Second))
			n, _, err = c.ReadFromUDPAddrPort(buf[:])
			if err != nil || string(buf[:n]) != "ok" {
				t.Fatal("reply")
			}
		}
	}
	attempt(a, false)
	if !g.Grant(loop, "first") {
		t.Fatal("grant rejected")
	}
	attempt(a, true)
	attempt(a, true)
	attempt(b, false)
	if !g.Grant(loop, "first") {
		t.Fatal("grant rejected")
	}
	g.mu.Lock()
	g.grants["first"] = pendingJoin{loop, time.Now().Add(-time.Second)}
	g.mu.Unlock()
	attempt(b, false)

	// Two launcher logins can complete before either local game has booted.
	c, d := loopSocket(t), loopSocket(t)
	if !g.Grant(loop, "first") || !g.Grant(loop, "second") || !g.Grant(loop, "first") {
		t.Fatal("co-located players could not reserve seats")
	}
	attempt(b, true)
	attempt(b, true)
	attempt(c, true)
	attempt(d, false)
}

func TestGrantRefreshMovesAddressAndDoesNotStack(t *testing.T) {
	other := netip.MustParseAddr("127.0.0.3")
	g := Gate{grants: map[string]pendingJoin{}}
	if g.Grant(loop, "") || !g.Grant(loop, "player") || !g.Grant(other, "player") {
		t.Fatal("invalid grant transition")
	}
	now := time.Now()
	if g.consume(loop, now) || !g.consume(other, now) || g.consume(other, now) {
		t.Fatal("wrong source or reused reservation")
	}
	g.grants["old"] = pendingJoin{loop, now.Add(time.Second)}
	g.grants["recent"] = pendingJoin{loop, now.Add(2 * time.Second)}
	if !g.consume(loop, now) || g.consume(loop, now.Add(2*time.Second)) || len(g.grants) != 0 {
		t.Fatal("expiry")
	}
	for i := 1; i <= 128; i++ {
		if !g.Grant(loop, string(rune(i))) {
			t.Fatal("premature capacity")
		}
	}
	if g.Grant(loop, "another") || !g.Grant(loop, string(rune(1))) || len(g.grants) != 128 {
		t.Fatal("reservation capacity")
	}
}
