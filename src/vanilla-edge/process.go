package main

import (
	"bufio"
	"context"
	"errors"
	"fmt"
	"log"
	"os"
	"os/exec"
	"strings"
	"sync"
	"time"
)

// One process per farm. Only the listener loop can start it. No packet bytes
// are command arguments, and no shell is involved.
type engine struct {
	ready      chan struct{}
	done       chan struct{}
	mu         sync.Mutex
	closing    bool
	latestJoin time.Time
	exitErr    error // Written before done closes; read only after receiving done.
}

const hostShutdownGrace = 40 * time.Second

var errHostShutdownPending = errors.New("host shutdown still pending")

// A hidden Windows console can't receive Ctrl+C from the operator. Keep this
// opt-in signal local and use the same save-aware shutdown as a console stop.
// Never write, remove, follow or execute the marker.
func watchStopFile(ctx context.Context, cancel context.CancelFunc, path string) {
	ticker := time.NewTicker(500 * time.Millisecond)
	defer ticker.Stop()
	for {
		select {
		case <-ctx.Done():
			return
		case <-ticker.C:
			if info, err := os.Lstat(path); err == nil && info.Mode().IsRegular() {
				log.Print("STOP_REQUEST local file")
				cancel()
				return
			}
		}
	}
}

func (e *engine) waitStopped(timeout time.Duration) error {
	if e == nil {
		return nil
	}
	timer := time.NewTimer(timeout)
	defer timer.Stop()
	select {
	case <-e.done:
		return e.exitErr
	case <-timer.C:
		return fmt.Errorf("%w after %s", errHostShutdownPending, timeout)
	}
}

// Serialize discovery against the game's idle shutdown request. A client only
// sends one discovery, so losing it in the exit window would time out the join.
func (e *engine) admit(now time.Time) bool {
	e.mu.Lock()
	defer e.mu.Unlock()
	if e.closing {
		return false
	}
	e.latestJoin = now
	return true
}

func (e *engine) drain(now time.Time) bool {
	e.mu.Lock()
	defer e.mu.Unlock()
	if now.Sub(e.latestJoin) < 5*time.Second {
		return false
	}
	e.closing = true
	return true
}

func (e *engine) running() bool {
	if e == nil {
		return false
	}
	select {
	case <-e.done:
		return false
	default:
		return true
	}
}

func (e *engine) waitReady(ctx context.Context) bool {
	if e == nil {
		return true
	} // existing upstream
	timeout := time.NewTimer(discoveryWindow)
	defer timeout.Stop()
	select {
	case <-ctx.Done():
		return false
	case <-e.done:
		return false
	case <-timeout.C:
		return false
	case <-e.ready:
		return e.running()
	}
}

func startEngine(ctx context.Context, c config) (*engine, error) {
	if len(c.command) == 0 {
		return nil, errors.New("no host command")
	}
	cmd := exec.Command(c.command[0], c.command[1:]...)
	cmd.Stderr = os.Stderr
	cmd.Env = append(os.Environ(), "UNIFIED_EDGE_CONTROL=1")
	control, err := cmd.StdinPipe()
	if err != nil {
		return nil, err
	}
	output, err := cmd.StdoutPipe()
	if err != nil {
		control.Close()
		return nil, err
	}
	if err := cmd.Start(); err != nil {
		control.Close()
		output.Close()
		return nil, err
	}
	e := &engine{ready: make(chan struct{}), done: make(chan struct{}), latestJoin: time.Now()}
	log.Printf("START pid=%d", cmd.Process.Pid)
	go func() {
		defer close(e.done)
		defer control.Close()
		scanner := bufio.NewScanner(output)
		announced := false
		for scanner.Scan() {
			line := scanner.Text()
			log.Print(line)
			if !announced && strings.HasPrefix(line, "READY "+c.upstream.String()+" ") {
				announced = true
				e.admit(time.Now())
				close(e.ready)
			}
			if announced && line == "IDLE_REQUEST" {
				if e.drain(time.Now()) {
					control.Close()
				} else {
					if _, err := control.Write([]byte("EXTEND\n")); err != nil {
						log.Printf("idle response: %v", err)
					}
				}
			}
		}
		if err := scanner.Err(); err != nil {
			log.Printf("host output: %v", err)
			control.Close()
		}
		e.exitErr = cmd.Wait()
		if e.exitErr != nil {
			log.Printf("host exit: %v", e.exitErr)
		}
		log.Printf("STOP pid=%d", cmd.Process.Pid)
	}()
	go func() {
		select {
		case <-ctx.Done():
			control.Close()
		case <-e.done:
		}
	}()
	return e, nil
}
