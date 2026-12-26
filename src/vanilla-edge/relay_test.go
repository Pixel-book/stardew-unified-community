package main

import (
	"bytes"
	"context"
	"net"
	"net/netip"
	"testing"
	"time"
)

func TestAllowAndBounds(t *testing.T) {
	c, err := parse([]string{"-allow", "192.0.2.4,198.51.100.0/24"})
	if err != nil {
		t.Fatal(err)
	}
	for ip, want := range map[string]bool{"192.0.2.4": true, "192.0.2.5": false, "198.51.100.1": true, "127.0.0.1": false} {
		if c.accepts(netip.MustParseAddr(ip)) != want {
			t.Fatal(ip)
		}
	}
	for _, args := range [][]string{{"-allow", "0.0.0.0/0"}, {"-allow", ""}, {"-allow", "127.0.0.1/24"},
		{"-upstream", "192.0.2.4:24643"}, {"-upstream", "127.0.0.1:24642"}, {"-max-peers", "129"}, {"-idle", "5s"},
		{"-listen", "[::1]:24642"}, {"-upstream", "10.0.0.2:24643", "--", "dotnet"}} {
		if _, err := parse(args); err == nil {
			t.Fatalf("unexpectedly accepted %v", args)
		}
	}
}

func loopback(t *testing.T) *net.UDPConn {
	t.Helper()
	conn, err := net.ListenUDP("udp4", &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1)})
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { conn.Close() })
	return conn
}

func send(t *testing.T, c *net.UDPConn, addr netip.AddrPort, data []byte) {
	t.Helper()
	if n, err := c.WriteToUDPAddrPort(data, addr); err != nil || n != len(data) {
		t.Fatalf("write %d: %v", n, err)
	}
}

func receive(t *testing.T, c *net.UDPConn, want []byte) netip.AddrPort {
	t.Helper()
	var buf [2000]byte
	duration := 2 * time.Second
	if want == nil {
		duration = 120 * time.Millisecond
	}
	c.SetReadDeadline(time.Now().Add(duration))
	n, who, err := c.ReadFromUDPAddrPort(buf[:])
	if want == nil {
		if timeout, ok := err.(net.Error); !ok || !timeout.Timeout() {
			t.Fatalf("unexpected forwarding: %d %v", n, err)
		}
	} else if err != nil || !bytes.Equal(want, buf[:n]) {
		t.Fatalf("wanted %d bytes, received %d: %v", len(want), n, err)
	}
	return who
}

func testRelay(t *testing.T, limit int, allow string, idle time.Duration) (*net.UDPConn, netip.AddrPort) {
	t.Helper()
	upstream, front := loopback(t), loopback(t)
	ctx, cancel := context.WithCancel(context.Background())
	result := make(chan error, 1)
	c := config{upstream: upstream.LocalAddr().(*net.UDPAddr).AddrPort(), allowed: []netip.Prefix{netip.MustParsePrefix(allow)}, maxPeers: limit, idle: idle}
	go func() { result <- serve(ctx, front, c) }()
	t.Cleanup(func() {
		cancel()
		select {
		case err := <-result:
			if err != nil {
				t.Error(err)
			}
		case <-time.After(2 * time.Second):
			t.Error("relay didn't stop")
		}
	})
	return upstream, front.LocalAddr().(*net.UDPAddr).AddrPort()
}

func TestTwoPlayersBehindOneIP(t *testing.T) {
	upstream, public := testRelay(t, 2, "127.0.0.1/32", 5*time.Second)
	a, b := loopback(t), loopback(t)
	response := []byte{0x89, 0, 0, 0, 0}
	connect := func(client *net.UDPConn) netip.AddrPort {
		send(t, client, public, discovery)
		source := receive(t, upstream, discovery)
		send(t, upstream, source, response)
		if got := receive(t, client, response); got != public {
			t.Fatalf("client saw wrong endpoint: %s", got)
		}
		return source
	}
	first, second := connect(a), connect(b)
	if first == second {
		t.Fatal("clients shared a mapping")
	}
	packet := bytes.Repeat([]byte{0, 1, 2, 3}, 300)
	send(t, a, public, packet)
	if receive(t, upstream, packet) != first {
		t.Fatal("unstable upstream identity")
	}
	send(t, upstream, second, []byte("two"))
	send(t, upstream, first, []byte("one"))
	receive(t, a, []byte("one"))
	receive(t, b, []byte("two"))
	send(t, b, public, make([]byte, maxDatagram+1))
	send(t, b, public, make([]byte, maxDatagram+512))
	send(t, loopback(t), public, discovery)
	receive(t, upstream, nil)
	send(t, a, public, packet)
	receive(t, upstream, packet)
}

func TestDiscoverySurvivesOneLostPacket(t *testing.T) {
	upstream, public := testRelay(t, 1, "127.0.0.1/32", 5*time.Second)
	client := loopback(t)
	send(t, client, public, discovery)
	first := receive(t, upstream, discovery)
	// Ignore the first request. The relay must keep its source endpoint.
	if receive(t, upstream, discovery) != first {
		t.Fatal("discovery retried from a different source")
	}
	response := []byte{0x89, 0, 0, 0, 0}
	send(t, upstream, first, response)
	receive(t, client, response)
	send(t, client, public, []byte("once"))
	receive(t, upstream, []byte("once"))
	receive(t, upstream, nil)
}

func TestLostDiscoveryReplyAfterColdStart(t *testing.T) {
	upstream, public := testRelay(t, 1, "127.0.0.1/32", 35*time.Second)
	client := loopback(t)
	send(t, client, public, discovery)
	first := receive(t, upstream, discovery)
	// The first requests arrive during a cold boot, then its reply gets lost.
	// The former retry limit left this client waiting until it timed out.
	var buf [64]byte
	upstream.SetReadDeadline(time.Now().Add(15 * time.Second))
	for i := 0; i < 4; i++ {
		n, from, err := upstream.ReadFromUDPAddrPort(buf[:])
		if err != nil || from != first || !bytes.Equal(buf[:n], discovery) {
			t.Fatalf("discovery retry %d: %s %v", i+1, from, err)
		}
	}
	response := []byte{0x89, 0, 0, 0, 0}
	send(t, upstream, first, response)
	receive(t, client, response)
	send(t, client, public, []byte("joined"))
	receive(t, upstream, []byte("joined"))
}

func TestRejectBeforeAllocation(t *testing.T) {
	upstream, public := testRelay(t, 1, "127.0.0.1/32", time.Second)
	blocked, other := testRelay(t, 1, "192.0.2.1/32", time.Second)
	client := loopback(t)
	send(t, client, public, []byte{0x88, 0, 0, 0, 0, 1})
	send(t, client, public, []byte{0x89, 0, 0, 0, 0})
	send(t, client, other, discovery)
	receive(t, upstream, nil)
	receive(t, blocked, nil)
	send(t, client, public, discovery)
	addr := receive(t, upstream, discovery)
	send(t, upstream, addr, []byte("not-discovery"))
	receive(t, client, nil)
}

func TestMappingExpires(t *testing.T) {
	upstream, public := testRelay(t, 1, "127.0.0.1/32", time.Second)
	send(t, loopback(t), public, discovery)
	receive(t, upstream, discovery)
	time.Sleep(1200 * time.Millisecond)
	send(t, loopback(t), public, discovery)
	receive(t, upstream, discovery)
}

func TestArrivalDuringShutdown(t *testing.T) {
	e := new(engine)
	now := time.Now()
	if !e.admit(now) || e.drain(now.Add(4*time.Second)) {
		t.Fatal("shut down during a join")
	}
	if !e.drain(now.Add(8*time.Second)) || e.admit(now.Add(9*time.Second)) {
		t.Fatal("accepted into terminating host")
	}
}
