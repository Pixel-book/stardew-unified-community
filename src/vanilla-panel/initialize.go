package main

import (
	"crypto/ecdsa"
	"crypto/elliptic"
	"crypto/rand"
	"crypto/sha256"
	"crypto/tls"
	"crypto/x509"
	"crypto/x509/pkix"
	"encoding/pem"
	"errors"
	"fmt"
	"math/big"
	"net"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"time"
)

func defaultConfig() string {
	home, err := os.UserConfigDir()
	if err != nil {
		return ""
	}
	return filepath.Join(home, "Stardew Unified Community", "Server", "config.json")
}

// Only issued at first creation. An existing farm or key is never replaced.
func createCertificate(c Config) error {
	key, err := ecdsa.GenerateKey(elliptic.P256(), rand.Reader)
	if err != nil {
		return err
	}
	serial, err := rand.Int(rand.Reader, new(big.Int).Lsh(big.NewInt(1), 128))
	if err != nil {
		return err
	}
	now := time.Now()
	template := &x509.Certificate{SerialNumber: serial, Subject: pkix.Name{CommonName: "Unified LAN"},
		NotBefore: now.Add(-5 * time.Minute), NotAfter: now.AddDate(1, 0, 0), IPAddresses: []net.IP{net.IP(c.local.Addr().AsSlice())},
		KeyUsage: x509.KeyUsageDigitalSignature, ExtKeyUsage: []x509.ExtKeyUsage{x509.ExtKeyUsageServerAuth},
		BasicConstraintsValid: true, IsCA: false}
	der, err := x509.CreateCertificate(rand.Reader, template, template, &key.PublicKey, key)
	if err != nil {
		return err
	}
	secret, err := x509.MarshalPKCS8PrivateKey(key)
	if err != nil {
		return err
	}
	if err = os.WriteFile(c.TLSKey, pem.EncodeToMemory(&pem.Block{Type: "PRIVATE KEY", Bytes: secret}), 0600); err != nil {
		return err
	}
	return os.WriteFile(c.TLSCert, pem.EncodeToMemory(&pem.Block{Type: "CERTIFICATE", Bytes: der}), 0600)
}

func showCertificate(c Config) error {
	pair, err := tls.LoadX509KeyPair(c.TLSCert, c.TLSKey)
	if err != nil {
		return errors.New("面板证书或密钥不可用")
	}
	leaf, err := x509.ParseCertificate(pair.Certificate[0])
	if err != nil {
		return err
	}
	if time.Now().After(leaf.NotAfter) || time.Now().Before(leaf.NotBefore) {
		return errors.New("面板证书不在有效期内，请核对系统时间或更换证书")
	}
	fmt.Printf("https://%s\nTLS SHA-256  %x\nExpires  %s\n", c.Listen, sha256.Sum256(pair.Certificate[0]), leaf.NotAfter.Format("2006-01-02"))
	return nil
}

func inside(parent, path string) bool {
	r, err := filepath.Rel(parent, path)
	return err == nil && r != ".." && !strings.HasPrefix(r, ".."+string(filepath.Separator))
}

func initialize(path, game, listen, lan string, port int, password string) error {
	if path == "" || game == "" {
		return errors.New("首次安装请提供游戏目录与独立配置路径")
	}
	file, err := filepath.Abs(path)
	if err != nil {
		return err
	}
	if filepath.Base(file) != "config.json" {
		return errors.New("首次创建的配置文件名应为 config.json")
	}
	home := filepath.Dir(file)
	if _, err = os.Lstat(home); !errors.Is(err, os.ErrNotExist) {
		return errors.New("数据目录已存在，不会覆盖。已有面板请去掉 -init")
	}
	binary, err := os.Executable()
	if err != nil {
		return err
	}
	engine := filepath.Dir(binary)
	game, err = filepath.Abs(game)
	if err != nil {
		return err
	}
	if inside(engine, home) || inside(game, home) {
		return errors.New("请把数据目录放在程序与游戏目录之外")
	}
	runtime, err := exec.LookPath("dotnet")
	if err != nil {
		return errors.New("请先安装 .NET 8 运行时")
	}
	runtime, err = filepath.EvalSymlinks(runtime)
	if err != nil {
		return err
	}
	c := Config{Listen: listen, Local: lan, Game: game, Engine: engine, FirstPort: port, Dotnet: runtime}
	setPaths := func(folder string) {
		c.Data = folder
		c.TLSCert = filepath.Join(folder, "panel.crt")
		c.TLSKey = filepath.Join(folder, "panel.key")
		c.Addons = filepath.Join(folder, "addons")
	}
	setPaths(home)
	if err = c.validate(); err != nil {
		return err
	}
	if c.address() == "127.0.0.1" {
		return errors.New("该地址为游戏后端保留。请用默认回环地址或本机局域网地址")
	}
	if err = os.MkdirAll(filepath.Dir(home), 0700); err != nil {
		return err
	}
	// Reserve the final directory exclusively before creating any state.
	if err = os.Mkdir(home, 0700); err != nil {
		return err
	}
	ready := false
	defer func() {
		if !ready {
			for _, p := range []string{c.TLSKey, c.TLSCert, filepath.Join(home, "accounts.json"), c.Addons, home} {
				_ = os.Remove(p)
			}
		}
	}()
	if err = os.Mkdir(c.Addons, 0700); err != nil {
		return err
	}
	if err = createCertificate(c); err != nil {
		return err
	}
	if err = c.checkFiles(); err != nil {
		return err
	}
	if err = setupOwner(filepath.Join(home, "accounts.json"), password); err != nil {
		return err
	}
	if err = writeJSON(file, c); err != nil {
		return err
	}
	ready = true
	fmt.Println("配置已创建", file)
	return showCertificate(c)
}
