package main

import (
	"crypto/pbkdf2"
	"crypto/sha256"
	"crypto/subtle"
	"encoding/hex"
	"errors"
	"maps"
	"net"
	"net/http"
	"os"
	"regexp"
	"slices"
	"strings"
	"sync"
	"time"
	"unicode/utf8"
)

const cookieName = "__Host-farm"
const sessionLife = 12 * time.Hour

var userPattern = regexp.MustCompile(`^[a-zA-Z0-9][a-zA-Z0-9_.-]{1,31}$`)

type User struct {
	Name string `json:"name"`
	Role string `json:"role"`
}
type account struct {
	User
	Salt   string `json:"salt"`
	Digest string `json:"digest"`
}
type session struct {
	User
	Until time.Time
}
type attempts struct {
	Start time.Time
	Count int
}
type Accounts struct {
	mu       sync.Mutex
	file     string
	users    map[string]account
	sessions map[string]session
	failures map[string]attempts
}

func passwordKey(pass, salt string) string {
	key, err := pbkdf2.Key(sha256.New, pass, []byte(salt), 600000, 32)
	if err != nil {
		panic(err)
	}
	return hex.EncodeToString(key)
}
func credential(u User, pass string) (account, error) {
	if !userPattern.MatchString(u.Name) {
		return account{}, errors.New("账号用 2 到 32 个英文字母、数字、点、短横线或下划线")
	}
	if len(pass) > 256 || utf8.RuneCountInString(pass) < 12 || strings.TrimSpace(pass) == "" {
		return account{}, errors.New("密码至少 12 个字符，最多 256 字节")
	}
	salt := randomID(16)
	return account{User: u, Salt: salt, Digest: passwordKey(pass, salt)}, nil
}
func setupOwner(path, password string) error {
	if _, err := os.Lstat(path); !errors.Is(err, os.ErrNotExist) {
		return errors.New("已有账号文件，请保留现有账号")
	}
	user, err := credential(User{"owner", "owner"}, password)
	if err != nil {
		return err
	}
	return writeJSON(path, map[string]account{"owner": user})
}
func readAccounts(path string) (*Accounts, error) {
	a := &Accounts{file: path, sessions: map[string]session{}, failures: map[string]attempts{}}
	if err := loadJSON(path, &a.users); err != nil {
		return nil, errors.New("无法读取管理账号，请检查首次安装步骤")
	}
	if a.users["owner"].Role != "owner" {
		return nil, errors.New("管理账号记录不完整")
	}
	for id, acc := range a.users {
		if id != acc.Name || !userPattern.MatchString(id) || !hashPattern.MatchString(acc.Digest) || len(acc.Salt) < 24 ||
			!(acc.Role == "manager" || acc.Role == "player" || acc.Role == "viewer" || id == "owner" && acc.Role == "owner") {
			return nil, errors.New("账号配置无效")
		}
	}
	return a, nil
}
func (a *Accounts) login(w http.ResponseWriter, r *http.Request, name, password string) (User, int) {
	ip, _, _ := net.SplitHostPort(r.RemoteAddr)
	a.mu.Lock()
	defer a.mu.Unlock()
	now := time.Now()
	for k, v := range a.failures {
		if now.Sub(v.Start) > time.Minute {
			delete(a.failures, k)
		}
	}
	for k, v := range a.sessions {
		if !v.Until.After(now) {
			delete(a.sessions, k)
		}
	}
	at := a.failures[ip]
	if at.Count >= 6 {
		return User{}, http.StatusTooManyRequests
	}
	if at.Count == 0 {
		at.Start = now
	}
	acc, ok := a.users[name]
	if !ok {
		acc = a.users["owner"]
	}
	if subtle.ConstantTimeCompare([]byte(passwordKey(password, acc.Salt)), []byte(acc.Digest)) != 1 || !ok {
		at.Count++
		a.failures[ip] = at
		return User{}, http.StatusUnauthorized
	}
	delete(a.failures, ip)
	if len(a.sessions) >= 128 {
		return User{}, http.StatusTooManyRequests
	}
	key := randomID(32)
	a.sessions[key] = session{acc.User, now.Add(sessionLife)}
	http.SetCookie(w, &http.Cookie{Name: cookieName, Value: key, Path: "/", MaxAge: int(sessionLife.Seconds()), HttpOnly: true, Secure: true, SameSite: http.SameSiteStrictMode})
	return acc.User, http.StatusOK
}
func (a *Accounts) current(r *http.Request) (User, bool) {
	ck, err := r.Cookie(cookieName)
	if err != nil {
		return User{}, false
	}
	a.mu.Lock()
	defer a.mu.Unlock()
	s, ok := a.sessions[ck.Value]
	if ok && s.Until.After(time.Now()) {
		return s.User, true
	}
	delete(a.sessions, ck.Value)
	return User{}, false
}
func (a *Accounts) logout(w http.ResponseWriter, r *http.Request) {
	if c, e := r.Cookie(cookieName); e == nil {
		a.mu.Lock()
		delete(a.sessions, c.Value)
		a.mu.Unlock()
	}
	http.SetCookie(w, &http.Cookie{Name: cookieName, Path: "/", MaxAge: -1, HttpOnly: true, Secure: true, SameSite: http.SameSiteStrictMode})
}
func (a *Accounts) list() []User {
	a.mu.Lock()
	defer a.mu.Unlock()
	var result []User
	for _, acc := range a.users {
		result = append(result, acc.User)
	}
	slices.SortFunc(result, func(l, r User) int { return strings.Compare(l.Name, r.Name) })
	return result
}

type EditUser struct {
	User
	Action   string `json:"action"`
	Password string `json:"password"`
	Old      string `json:"old"`
}

func (a *Accounts) edit(by User, v EditUser) error {
	a.mu.Lock()
	defer a.mu.Unlock()
	next := maps.Clone(a.users)
	old, exists := next[v.Name]
	if v.Action == "password" {
		if !exists || by.Name != v.Name || subtle.ConstantTimeCompare([]byte(passwordKey(v.Old, old.Salt)), []byte(old.Digest)) != 1 {
			return errors.New("当前密码不正确")
		}
		v.Role = old.Role
	} else if by.Role != "owner" || v.Name == "owner" || !userPattern.MatchString(v.Name) {
		return errors.New("只能由所有者管理其他面板账号")
	} else if v.Role != "manager" && v.Role != "player" && v.Role != "viewer" && v.Action != "remove" {
		return errors.New("请选择管理范围")
	}
	switch v.Action {
	case "remove":
		if !exists {
			return errors.New("没有这个账号")
		}
		delete(next, v.Name)
	case "role":
		if !exists {
			return errors.New("没有这个账号")
		}
		old.Role = v.Role
		next[v.Name] = old
	case "create", "password", "reset":
		if v.Action == "create" && (exists || len(next) >= 32) {
			return errors.New("账号已存在，或已达到 32 个账号上限")
		}
		if v.Action == "reset" && !exists {
			return errors.New("没有这个账号")
		}
		acc, err := credential(v.User, v.Password)
		if err != nil {
			return err
		}
		next[v.Name] = acc
	default:
		return errors.New("请选择账号操作")
	}
	if err := writeJSON(a.file, next); err != nil {
		return errors.New("保存管理账号失败")
	}
	a.users = next
	for key, s := range a.sessions {
		if s.Name == v.Name {
			delete(a.sessions, key)
		}
	}
	return nil
}
