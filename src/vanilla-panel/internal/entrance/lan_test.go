package entrance

import (
	"bytes"
	"net"
	"net/netip"
	"testing"
	"time"
)

func TestLauncherSinglePeer(t *testing.T) {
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
	if !g.Grant(loop) {
		t.Fatal("grant rejected")
	}
	attempt(a, true)
	attempt(a, true)
	attempt(b, false)
	if !g.Grant(loop) {
		t.Fatal("grant rejected")
	}
	g.mu.Lock()
	g.grants[loop] = time.Now().Add(-time.Second)
	g.mu.Unlock()
	attempt(b, false)
}
