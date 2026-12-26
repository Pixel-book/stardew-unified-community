package main

import (
	"bytes"
	"context"
	"errors"
	"log"
	"net"
	"net/netip"
	"sync"
	"sync/atomic"
	"time"
)

// Stock Lidgren DiscoverKnownPeer (1.6.15). Only this small, exact datagram
// can allocate a mapping or wake the engine. Other frames stay opaque.
var discovery = []byte{0x88, 0, 0, 0, 0}

const maxDatagram = 1500
const discoveryWindow = 39 * time.Second

type route struct {
	socket   *net.UDPConn
	engine   *engine
	active   atomic.Bool
	finished atomic.Bool
	last     atomic.Int64
	// Admission and rate counters are owned by the one UDP reader.
	since time.Time
	count int
}

func (r *route) forward(data []byte, now time.Time) {
	if !r.active.Load() {
		return
	}
	if now.Sub(r.since) >= time.Second {
		r.since = now
		r.count = 0
	}
	if r.count >= 1500 {
		return
	}
	r.count++
	r.last.Store(now.UnixNano())
	if _, err := r.socket.Write(data); err != nil {
		r.socket.Close()
	}
}

func (r *route) receive(ctx context.Context, front *net.UDPConn, client netip.AddrPort, ttl time.Duration) {
	defer r.finished.Store(true)
	defer r.socket.Close()
	if !r.engine.waitReady(ctx) {
		return
	}
	r.last.Store(time.Now().UnixNano())
	if _, err := r.socket.Write(discovery); err != nil {
		return
	}
	// Across a private link the one-shot discovery (or its reply) may get lost.
	// Retry only this fixed, idempotent request. Never replay gameplay messages.
	// Loading an old world can take longer than the first few retries. Keep
	// the same upstream port until the reply, with time left for the handshake.
	start := time.Now()
	stopDiscovery := start.Add(discoveryWindow)
	interval := 1250 * time.Millisecond
	nextDiscovery := start.Add(interval)
	var packet [maxDatagram + 1]byte
	for {
		expires := time.Unix(0, r.last.Load()).Add(ttl)
		if time.Now().After(expires) {
			return
		}
		if r.engine == nil && !r.active.Load() {
			now := time.Now()
			if !now.Before(stopDiscovery) {
				return
			}
			if !now.Before(nextDiscovery) {
				if _, err := r.socket.Write(discovery); err != nil {
					return
				}
				interval = min(2*interval, 3*time.Second)
				nextDiscovery = now.Add(interval)
			}
			if stopDiscovery.Before(expires) {
				expires = stopDiscovery
			}
			if nextDiscovery.Before(expires) {
				expires = nextDiscovery
			}
		}
		if err := r.socket.SetReadDeadline(expires); err != nil {
			return
		}
		n, err := r.socket.Read(packet[:])
		if err != nil {
			if timeout, ok := err.(net.Error); ok && timeout.Timeout() {
				continue
			}
			return
		}
		if n == 0 || n > maxDatagram {
			continue
		}
		if !r.active.Load() {
			if n < 5 || packet[0] != 0x89 {
				continue
			}
			r.active.Store(true)
		}
		if _, err = front.WriteToUDPAddrPort(packet[:n], client); err != nil {
			return
		}
	}
}

func serve(parent context.Context, front *net.UDPConn, c config) (result error) {
	ctx, cancel := context.WithCancel(parent)
	defer cancel()
	if c.stopFile != "" {
		go watchStopFile(ctx, cancel, c.stopFile)
	}
	go func() { <-ctx.Done(); front.Close() }()
	peers := make(map[netip.AddrPort]*route)
	var farm *engine
	var nextStart time.Time
	var wg sync.WaitGroup
	defer func() {
		cancel()
		for _, p := range peers {
			p.socket.Close()
		}
		wg.Wait()
		// Closing stdin requests a native, save-aware stop. Never turn a pending
		// shutdown or a failed host into a successful entrypoint exit.
		if err := farm.waitStopped(hostShutdownGrace); err != nil {
			result = errors.Join(result, err)
		}
	}()
	prune := func() {
		for k, p := range peers {
			if p.finished.Load() || (p.engine != nil && !p.engine.running()) {
				p.socket.Close()
				delete(peers, k)
			}
		}
	}
	upstream := net.UDPAddrFromAddrPort(c.upstream)
	last := time.Now()
	var deadline time.Time
	// A single shared buffer avoids OS-specific truncation errors for oversized
	// UDP datagrams. The per-client path still enforces maxDatagram.
	var packet [65535]byte
	for {
		if c.quitAfter > 0 && !time.Now().Before(deadline) {
			prune()
			if len(peers) == 0 && !farm.running() && time.Since(last) >= c.quitAfter {
				return nil
			}
			deadline = time.Now().Add(c.quitAfter)
			if err := front.SetReadDeadline(deadline); err != nil {
				return err
			}
		}
		n, addr, err := front.ReadFromUDPAddrPort(packet[:])
		if err != nil {
			if ctx.Err() != nil || errors.Is(err, net.ErrClosed) {
				return nil
			}
			if timeout, ok := err.(net.Error); ok && timeout.Timeout() {
				continue
			}
			if temporary, ok := err.(net.Error); ok && temporary.Temporary() {
				continue
			}
			return err
		}
		if n == 0 || n > maxDatagram || !c.accepts(addr.Addr()) {
			continue
		}
		now := time.Now()
		isJoin := bytes.Equal(packet[:n], discovery)
		if isJoin && farm.running() && !farm.admit(now) {
			select {
			case <-ctx.Done():
				return nil
			case <-farm.done:
				now = time.Now()
			case <-time.After(5 * time.Second):
				continue
			}
		}
		p := peers[addr]
		if p != nil && !p.finished.Load() && (p.engine == nil || p.engine.running()) {
			p.forward(packet[:n], now)
			last = now
			continue
		}
		if !isJoin {
			continue
		}
		prune()
		if len(peers) >= c.maxPeers {
			continue
		}
		if len(c.command) > 0 && !farm.running() {
			if now.Before(nextStart) {
				continue
			}
			nextStart = now.Add(4 * time.Second)
			farm, err = startEngine(ctx, c)
			if err != nil {
				log.Printf("start failed: %v", err)
				continue
			}
		}
		conn, err := net.DialUDP("udp4", nil, upstream)
		if err != nil {
			log.Printf("upstream: %v", err)
			continue
		}
		last = now
		p = &route{socket: conn, engine: farm}
		peers[addr] = p
		wg.Add(1)
		go func(r *route, client netip.AddrPort) {
			defer wg.Done()
			r.receive(ctx, front, client, c.idle)
		}(p, addr)
	}
}
