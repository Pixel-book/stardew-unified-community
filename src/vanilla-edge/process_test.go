package main

import (
	"context"
	"errors"
	"fmt"
	"io"
	"net"
	"net/netip"
	"os"
	"os/exec"
	"path/filepath"
	"testing"
	"time"
)

// Re-execute the test binary, never the game or a shell.
func TestHostHelper(t *testing.T) {
	if os.Getenv("VANILLA_EDGE_TEST_HOST") != "1" {
		return
	}
	mode, endpoint, marker := os.Args[len(os.Args)-3], os.Args[len(os.Args)-2], os.Args[len(os.Args)-1]
	fmt.Printf("READY %s helper\n", endpoint)
	if mode == "recover" {
		file, err := os.OpenFile(marker, os.O_CREATE|os.O_EXCL|os.O_WRONLY, 0600)
		if err == nil {
			file.Close()
			os.Exit(23)
		}
		if !errors.Is(err, os.ErrExist) {
			os.Exit(24)
		}
		marker += ".recovered"
	}
	if mode == "idle" {
		deadline := time.Now().Add(3 * time.Second)
		for {
			if _, err := os.Stat(marker); err == nil {
				break
			}
			if time.Now().After(deadline) {
				os.Exit(25)
			}
			time.Sleep(5 * time.Millisecond)
		}
		fmt.Println("IDLE_REQUEST")
	} else if err := os.WriteFile(marker, []byte("ready"), 0600); err != nil {
		os.Exit(26)
	}
	io.Copy(io.Discard, os.Stdin)
	if mode == "slow" {
		time.Sleep(300 * time.Millisecond)
	}
	if mode == "fail" {
		os.Exit(23)
	}
	os.Exit(0)
}

func helperConfig(t *testing.T, mode, marker string) config {
	t.Helper()
	t.Setenv("VANILLA_EDGE_TEST_HOST", "1")
	upstream := loopback(t).LocalAddr().(*net.UDPAddr).AddrPort()
	return config{
		upstream: upstream,
		allowed:  []netip.Prefix{netip.MustParsePrefix("127.0.0.1/32")},
		maxPeers: 2, idle: time.Second,
		command: []string{os.Args[0], "-test.run=^TestHostHelper$", "--", mode, upstream.String(), marker},
	}
}

func waitMarker(t *testing.T, marker string, timeout time.Duration) {
	t.Helper()
	deadline := time.Now().Add(timeout)
	for time.Now().Before(deadline) {
		if _, err := os.Stat(marker); err == nil {
			return
		}
		time.Sleep(5 * time.Millisecond)
	}
	t.Fatal("helper did not reach", marker)
}

func TestHostIdleShutdown(t *testing.T) {
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	marker := filepath.Join(t.TempDir(), "idle")
	e, err := startEngine(ctx, helperConfig(t, "idle", marker))
	if err != nil {
		t.Fatal(err)
	}
	defer func() { cancel(); e.waitStopped(4 * time.Second) }()
	if !e.waitReady(ctx) {
		t.Fatal("helper did not announce readiness")
	}
	e.mu.Lock()
	e.latestJoin = time.Now().Add(-10 * time.Second)
	e.mu.Unlock()
	if err := os.WriteFile(marker, nil, 0600); err != nil {
		t.Fatal(err)
	}
	if err := e.waitStopped(4 * time.Second); err != nil {
		t.Fatal(err)
	}
}

func TestHostShutdownTimeoutIsFailure(t *testing.T) {
	ctx, cancel := context.WithCancel(context.Background())
	marker := filepath.Join(t.TempDir(), "slow")
	e, err := startEngine(ctx, helperConfig(t, "slow", marker))
	if err != nil {
		cancel()
		t.Fatal(err)
	}
	defer func() { cancel(); e.waitStopped(4 * time.Second) }()
	waitMarker(t, marker, 4*time.Second)
	cancel()
	if err := e.waitStopped(20 * time.Millisecond); !errors.Is(err, errHostShutdownPending) {
		t.Fatalf("pending shutdown reported as %v", err)
	}
	if err := e.waitStopped(4 * time.Second); err != nil {
		t.Fatal(err)
	}
}

func TestStopFile(t *testing.T) {
	dir := t.TempDir()
	stop := filepath.Join(dir, "stop request")
	args := []string{"-stop-file", stop}
	if _, err := parse(args); err != nil {
		t.Fatal(err)
	}
	for _, path := range []string{"relative", dir, filepath.Join(dir, "missing", "stop")} {
		if _, err := parse([]string{"-stop-file", path}); err == nil {
			t.Fatalf("unexpectedly accepted %q", path)
		}
	}
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	front, player := loopback(t), loopback(t)
	marker := filepath.Join(dir, "ready")
	c := helperConfig(t, "slow", marker)
	c.stopFile = stop
	result := make(chan error, 1)
	go func() { result <- serve(ctx, front, c) }()
	send(t, player, front.LocalAddr().(*net.UDPAddr).AddrPort(), discovery)
	waitMarker(t, marker, 4*time.Second)
	if err := os.WriteFile(stop, []byte("keep"), 0600); err != nil {
		t.Fatal(err)
	}
	select {
	case err := <-result:
		if err != nil {
			t.Fatalf("unclean stop: %v", err)
		}
	case <-time.After(5 * time.Second):
		t.Fatal("listener ignored the stop request")
	}
	if _, err := parse(args); err == nil {
		t.Fatal("stale stop request was accepted")
	}
	if data, err := os.ReadFile(stop); err != nil || string(data) != "keep" {
		t.Fatal("stop file was modified or removed")
	}
}

func TestServePropagatesHostFailure(t *testing.T) {
	marker := filepath.Join(t.TempDir(), "fail")
	front, player := loopback(t), loopback(t)
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	result := make(chan error, 1)
	c := helperConfig(t, "fail", marker)
	go func() { result <- serve(ctx, front, c) }()
	send(t, player, front.LocalAddr().(*net.UDPAddr).AddrPort(), discovery)
	waitMarker(t, marker, 4*time.Second)
	cancel()
	select {
	case err := <-result:
		var exit *exec.ExitError
		if !errors.As(err, &exit) || exit.ExitCode() != 23 {
			t.Fatalf("host failure was swallowed: %v", err)
		}
	case <-time.After(5 * time.Second):
		t.Fatal("entrypoint did not finish")
	}
}

func TestServeRecoversAfterHostFailure(t *testing.T) {
	marker := filepath.Join(t.TempDir(), "first")
	front, player := loopback(t), loopback(t)
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	result := make(chan error, 1)
	c := helperConfig(t, "recover", marker)
	go func() { result <- serve(ctx, front, c) }()
	deadline := time.Now().Add(8 * time.Second)
	for {
		send(t, player, front.LocalAddr().(*net.UDPAddr).AddrPort(), discovery)
		if _, err := os.Stat(marker + ".recovered"); err == nil {
			break
		}
		if time.Now().After(deadline) {
			t.Fatal("a failed host prevented the next cold start")
		}
		time.Sleep(20 * time.Millisecond)
	}
	cancel()
	select {
	case err := <-result:
		if err != nil {
			t.Fatalf("healthy replacement host could not stop cleanly: %v", err)
		}
	case <-time.After(5 * time.Second):
		t.Fatal("entrypoint did not finish")
	}
}
