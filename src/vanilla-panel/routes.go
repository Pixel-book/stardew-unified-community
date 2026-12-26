package main

import (
	"context"
	"encoding/json"
	"log"
	"os"
	"path/filepath"
	"time"
)

// No credentials, player addresses or filenames cross the service boundary.
// The separate frpc supervisor only accepts preconfigured port numbers.
func (p *Panel) publishRoutes(ctx context.Context) {
	path := p.cfg.RouteRequest
	if len(p.cfg.Routes) == 0 {
		return
	}
	defer os.Remove(path)
	publish := func() error {
		requested := map[int]string{}
		for _, f := range p.list() {
			f.mu.Lock()
			if f.gate != nil && f.proc != nil && !f.proc.stopping {
				requested[f.spec.Public] = f.routeID
			}
			f.mu.Unlock()
		}
		data, err := json.Marshal(requested)
		if err != nil {
			return err
		}
		file, err := os.CreateTemp(filepath.Dir(path), ".routes-")
		if err != nil {
			return err
		}
		defer os.Remove(file.Name())
		if _, err = file.Write(data); err == nil {
			err = file.Chmod(0644)
		}
		closeErr := file.Close()
		if err != nil {
			return err
		}
		if closeErr != nil {
			return closeErr
		}
		return os.Rename(file.Name(), path)
	}
	ticker := time.NewTicker(3 * time.Second)
	defer ticker.Stop()
	failed := false
	for {
		e := publish()
		if e != nil && !failed {
			log.Printf("route request: %v", e)
		}
		failed = e != nil
		select {
		case <-ctx.Done():
			return
		case <-ticker.C:
		}
	}
}
