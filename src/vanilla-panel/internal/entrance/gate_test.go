package entrance

import (
	"bytes"
	"errors"
	"net"
	"net/netip"
	"os"
	"sync"
	"testing"
	"time"
)

const friendIP = "192.0.2.22"

// Only the synthetic header uses a documentation IP. Every socket uses loopback.
func hello(port uint16) []byte {
	// PROXY v2, IPv4 UDP, source 192.0.2.22:45678, then a discovery payload.
	return []byte{
		13, 10, 13, 10, 0, 13, 10, 81, 85, 73, 84, 10,
		0x21, 0x12, 0, 12, 192, 0, 2, 22, 127, 0, 0, 1,
		0xb2, 0x6e, byte(port >> 8), byte(port),
		0x88, 0, 0, 0, 0,
	}
}

func loopSocket(t *testing.T) *net.UDPConn {
	t.Helper()
	c, err := net.ListenUDP("udp4", &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1)})
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { c.Close() })
	return c
}

func endpoint(c *net.UDPConn) netip.AddrPort {
	return c.LocalAddr().(*net.UDPAddr).AddrPort()
}

func testGate(t *testing.T, friends map[string]string) (*Gate, *net.UDPConn) {
	t.Helper()
	server := loopSocket(t)
	// Listen requires a concrete port, so borrow one from the OS.
	spare := loopSocket(t)
	port := endpoint(spare).Port()
	spare.Close()
	g, err := Listen(int(port), int(endpoint(server).Port()), friends)
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(g.Close)
	return g, server
}

func sendPacket(t *testing.T, c *net.UDPConn, to netip.AddrPort, b []byte) {
	t.Helper()
	if n, err := c.WriteToUDPAddrPort(b, to); err != nil || n != len(b) {
		t.Fatalf("send %d bytes: %v", n, err)
	}
}

func receive(t *testing.T, c *net.UDPConn, want []byte) netip.AddrPort {
	t.Helper()
	if err := c.SetReadDeadline(time.Now().Add(2 * time.Second)); err != nil {
		t.Fatal(err)
	}
	var buf [2048]byte
	n, from, err := c.ReadFromUDPAddrPort(buf[:])
	if err != nil {
		t.Fatal(err)
	}
	if !bytes.Equal(buf[:n], want) {
		t.Fatalf("got %x, want %x", buf[:n], want)
	}
	return from
}

func expectQuiet(t *testing.T, c *net.UDPConn) {
	t.Helper()
	if err := c.SetReadDeadline(time.Now().Add(150 * time.Millisecond)); err != nil {
		t.Fatal(err)
	}
	var buf [2048]byte
	n, from, err := c.ReadFromUDPAddrPort(buf[:])
	if !errors.Is(err, os.ErrDeadlineExceeded) {
		t.Fatalf("expected silence, got %d bytes from %v, error %v", n, from, err)
	}
}

func await(t *testing.T, what string, ok func() bool) {
	t.Helper()
	deadline := time.Now().Add(6 * time.Second)
	for !ok() {
		if time.Now().After(deadline) {
			t.Fatalf("timed out awaiting %s", what)
		}
		time.Sleep(10 * time.Millisecond)
	}
}

func TestPendingThenApproved(t *testing.T) {
	g, server := testGate(t, nil)
	local := loopSocket(t)
	addr := endpoint(g.sock)
	firstPacket := hello(addr.Port())
	probe := firstPacket[28:]
	started := time.Now()
	sendPacket(t, local, addr, firstPacket)
	await(t, "request", func() bool { return len(g.Requests()) > 0 })
	req := g.Requests()
	if len(req) != 1 || req[0].IP != friendIP || req[0].At.Before(started) {
		t.Fatal(req)
	}
	sendPacket(t, local, addr, probe)
	expectQuiet(t, server)
	g.Update(map[string]string{friendIP: "Alice"})
	if requests := g.Requests(); len(requests) != 0 {
		t.Fatal(requests)
	}
	// Same local port, no second metadata header.
	sendPacket(t, local, addr, probe)
	upstream := receive(t, server, probe)
	sendPacket(t, server, upstream, []byte("ready"))
	if got := receive(t, local, []byte("ready")); got != addr {
		t.Fatal(got)
	}
	g.Update(nil)
	sendPacket(t, local, addr, probe)
	expectQuiet(t, server)
}

func TestTwoPlayersShareIP(t *testing.T) {
	g, server := testGate(t, map[string]string{friendIP: "Household"})
	addr := endpoint(g.sock)
	a, b := loopSocket(t), loopSocket(t)
	packet := hello(addr.Port())
	sendPacket(t, a, addr, packet)
	firstA := receive(t, server, packet[28:])
	packet[25]++ // A second player from the same household.
	sendPacket(t, b, addr, packet)
	firstB := receive(t, server, packet[28:])
	if firstA == firstB {
		t.Fatal("shared upstream socket")
	}
	if len(g.Requests()) != 0 {
		t.Fatal("known players listed as pending")
	}
	for _, p := range []struct {
		local  *net.UDPConn
		remote netip.AddrPort
		data   []byte
	}{
		{a, firstA, []byte{0, 1, 255, 0, 2}},
		{b, firstB, bytes.Repeat([]byte{7, 0, 2}, 500)},
	} {
		sendPacket(t, p.local, addr, p.data)
		if got := receive(t, server, p.data); got != p.remote {
			t.Fatal(got)
		}
	}
	sendPacket(t, server, firstB, []byte("B"))
	sendPacket(t, server, firstA, []byte("A"))
	receive(t, a, []byte("A"))
	receive(t, b, []byte("B"))
}

func TestExpiryAndConcurrentClose(t *testing.T) {
	friends := map[string]string{friendIP: "Alice"}
	g, server := testGate(t, friends)
	addr := endpoint(g.sock)
	local := loopSocket(t)
	packet := hello(addr.Port())
	sendPacket(t, local, addr, packet)
	receive(t, server, packet[28:])
	// Advance one peer's deadline, then let the real periodic sweep run.
	g.mu.Lock()
	p := g.active[endpoint(local)]
	if p != nil {
		p.expires.Store(time.Now().Add(-time.Second).UnixNano())
	}
	g.mu.Unlock()
	if p == nil {
		t.Fatal("peer missing")
	}
	await(t, "expired mapping removal", func() bool {
		g.mu.Lock()
		defer g.mu.Unlock()
		return len(g.active) == 0
	})
	sendPacket(t, local, addr, packet)
	receive(t, server, packet[28:])

	var wg sync.WaitGroup
	start := make(chan struct{})
	for i := 0; i < 4; i++ {
		wg.Add(1)
		go func() {
			defer wg.Done()
			<-start
			if i%2 == 0 {
				g.Close()
				return
			}
			for j := 0; j < 20; j++ {
				g.Requests()
				g.Update(friends)
			}
		}()
	}
	close(start)
	done := make(chan struct{})
	go func() { wg.Wait(); close(done) }()
	select {
	case <-done:
	case <-time.After(3 * time.Second):
		t.Fatal("gate did not stop")
	}
	// Shutdown must release the listening port for a panel restart.
	rebound, err := net.ListenUDP("udp4", net.UDPAddrFromAddrPort(addr))
	if err != nil {
		t.Fatal(err)
	}
	rebound.Close()
}
