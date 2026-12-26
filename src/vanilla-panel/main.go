package main

import (
	"bufio"
	"context"
	"crypto/tls"
	"errors"
	"flag"
	"fmt"
	"io"
	"log"
	"net"
	"net/http"
	"os"
	"os/signal"
	"path/filepath"
	"strings"
	"sync"
	"syscall"
	"time"
)

func openPanel(c Config) (*Panel, error) {
	for _, name := range []string{"farms", "incoming", "retired", "client-packs"} {
		if err := os.MkdirAll(filepath.Join(c.Data, name), 0700); err != nil {
			return nil, err
		}
	}
	a, err := readAccounts(filepath.Join(c.Data, "accounts.json"))
	if err != nil {
		return nil, err
	}
	p := &Panel{cfg: c, auth: a, farms: make(map[string]*Farm)}
	if err = p.loadFarms(); err != nil {
		return nil, err
	}
	p.trimPreviews()
	return p, nil
}
func (p *Panel) run(ctx context.Context) error {
	cert, err := tls.LoadX509KeyPair(p.cfg.TLSCert, p.cfg.TLSKey)
	if err != nil {
		return fmt.Errorf("读取 HTTPS 证书失败 %w", err)
	}
	listener, err := net.Listen("tcp4", p.cfg.Listen)
	if err != nil {
		return err
	}
	defer listener.Close()
	server := &http.Server{
		Handler: p.handler(), ReadHeaderTimeout: 6 * time.Second, ReadTimeout: 150 * time.Second,
		WriteTimeout: 240 * time.Second, IdleTimeout: 45 * time.Second, MaxHeaderBytes: 16384,
		TLSConfig: &tls.Config{Certificates: []tls.Certificate{cert}, MinVersion: tls.VersionTLS12},
	}
	for _, f := range p.list() {
		if f.spec.Enabled {
			if err = f.start(false); err != nil {
				f.mu.Lock()
				f.live.Alert = err.Error()
				f.mu.Unlock()
				log.Printf("farm %s not started: %v", f.id, err)
			}
		}
	}
	routes, closeRoutes := context.WithCancel(ctx)
	routeDone := make(chan struct{})
	go func() { defer close(routeDone); p.publishRoutes(routes) }()
	log.Printf("LAN panel https://%s", p.cfg.Listen)
	complete := make(chan error, 1)
	go func() { complete <- server.ServeTLS(listener, "", "") }()
	select {
	case <-ctx.Done():
	case err = <-complete:
		if errors.Is(err, http.ErrServerClosed) {
			err = nil
		}
	}
	p.change.Lock()
	p.closing = true
	p.change.Unlock()
	closeRoutes()
	<-routeDone
	timeout, cancel := context.WithTimeout(context.Background(), 15*time.Second)
	defer cancel()
	_ = server.Shutdown(timeout)
	var group sync.WaitGroup
	for _, f := range p.list() {
		group.Add(1)
		go func() {
			defer group.Done()
			if e := f.stop(false, true); e != nil {
				log.Printf("farm %s shutdown: %v", f.id, e)
			}
		}()
	}
	group.Wait()
	return err
}
func command() error {
	path := flag.String("config", defaultConfig(), "本机配置文件")
	initPanel := flag.Bool("init", false, "在全新数据目录创建面板，从标准输入读取 owner 密码")
	game := flag.String("game", "", "首次安装时的游戏目录")
	listen := flag.String("listen", "127.0.0.2:8462", "面板局域网 IPv4 和端口")
	lan := flag.String("lan", "127.0.0.0/8", "允许管理的本地网段")
	first := flag.Int("first-port", 24642, "游戏起始 UDP 端口")
	setup := flag.Bool("setup", false, "从标准输入读取初始密码，只创建一次 owner 账号")
	check := flag.Bool("check", false, "检查配置、依赖和账号，然后退出")
	flag.Parse()
	if *initPanel {
		if *setup || *check || *game == "" {
			return errors.New("首次安装请用 -init -game 游戏目录")
		}
		line, err := bufio.NewReader(io.LimitReader(os.Stdin, 260)).ReadString('\n')
		if err != nil && line == "" {
			return errors.New("需要通过标准输入提供初始密码")
		}
		return initialize(*path, *game, *listen, *lan, *first, strings.TrimRight(line, "\r\n"))
	}
	if *game != "" || *listen != "127.0.0.2:8462" || *lan != "127.0.0.0/8" || *first != 24642 {
		return errors.New("已有面板从本机 config.json 读取地址与路径")
	}
	c, err := loadConfig(*path)
	if err != nil {
		return err
	}
	if *setup {
		reader := bufio.NewReader(os.Stdin)
		line, e := reader.ReadString('\n')
		if e != nil && line == "" {
			return errors.New("未收到初始密码")
		}
		return setupOwner(filepath.Join(c.Data, "accounts.json"), strings.TrimRight(line, "\r\n"))
	}
	if err = c.checkFiles(); err != nil {
		return err
	}
	if err = showCertificate(c); err != nil {
		return err
	}
	p, err := openPanel(c)
	if err != nil {
		return err
	}
	if *check {
		log.Printf("检查通过，服务器数量 %d", len(p.farms))
		return nil
	}
	ctx, cancel := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	defer cancel()
	return p.run(ctx)
}
func main() {
	if err := command(); err != nil {
		log.Fatal(err)
	}
}
