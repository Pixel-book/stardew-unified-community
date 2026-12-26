package addons

import (
	"archive/zip"
	"bytes"
	"crypto/sha256"
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"testing"
	"time"
)

func must(t *testing.T, err error) {
	t.Helper()
	if err != nil {
		t.Fatal(err)
	}
}

func enable(t *testing.T, dir string) map[string]string {
	t.Helper()
	list, err := Catalog(dir)
	must(t, err)
	enabled := map[string]string{}
	for _, m := range list {
		enabled[m.ID] = m.SHA256
	}
	return enabled
}

func read(t *testing.T, path string) []byte {
	t.Helper()
	b, err := os.ReadFile(path)
	must(t, err)
	return b
}

func TestCustomNotice(t *testing.T) {
	dir := t.TempDir()
	path := filepath.Join(dir, "welcome.json")
	const custom = `{"id":"welcome","name":"入场提醒","version":"1.0","description":"提醒面板管理员","events":["join"],"action":"notice","message":"朋友上线了"}`
	must(t, os.WriteFile(path, []byte(custom), 0600))
	hash := enable(t, dir)["welcome"]
	if hash != fmt.Sprintf("%x", sha256.Sum256([]byte(custom))) {
		t.Fatal(hash)
	}
	pins := map[string]string{"welcome": hash}
	e := Event{Kind: "join"}
	if got := Run(dir, pins, "", e); len(got) != 1 || got[0].Message != "朋友上线了" {
		t.Fatal(got)
	}
	if len(Run(dir, nil, "", e)) != 0 || len(Run(dir, pins, "", Event{Kind: "leave"})) != 0 {
		t.Fatal("unexpected notice")
	}
	must(t, os.WriteFile(path, []byte(custom+" "), 0600))
	if got := Run(dir, pins, "", e); len(got) != 1 || got[0].Error == "" || got[0].Message != "" {
		t.Fatal(got)
	}
	must(t, os.Remove(path))
	if got := Run(dir, pins, "", e); len(got) != 1 || got[0].Error == "" {
		t.Fatal(got)
	}
}

func TestInvalidManifests(t *testing.T) {
	dir := t.TempDir()
	const good = `{"id":"my-log","name":"进出记录","version":"1","description":"记录进出","events":["join","leave"],"action":"journal"}`
	for i, s := range []string{
		strings.Replace(good, "my-log", "../other", 1),
		strings.Replace(good, "my-log", "save-copy", 1),
		strings.Replace(good, "journal", "copy", 1),
		strings.Replace(good, "journal", "exec", 1),
		strings.Replace(good, "leave", "join", 1),
		strings.Replace(good, "join", "other", 1),
		strings.Replace(good, "{", `{"url":"https://example.com",`, 1),
		strings.Replace(good, "{", `{"path":"other",`, 1),
		good + good, good + strings.Repeat(" ", 8192),
	} {
		must(t, os.WriteFile(filepath.Join(dir, fmt.Sprintf("%02d.json", i)), []byte(s), 0600))
	}
	must(t, os.WriteFile(filepath.Join(dir, "log.json"), []byte(good), 0600))
	list, err := Catalog(dir)
	if len(list) != 4 || err == nil || len(strings.Split(err.Error(), "\n")) != 10 {
		t.Fatal(list, err)
	}
	for i := 0; i < 22; i++ {
		must(t, os.WriteFile(filepath.Join(dir, fmt.Sprintf("more%d.json", i)), nil, 0600))
	}
	if list, err = Catalog(dir); len(list) != 3 || err == nil {
		t.Fatal(list, err)
	}
}

func TestJournal(t *testing.T) {
	state := t.TempDir()
	hash := enable(t, "")["farm-journal"]
	pins := map[string]string{"farm-journal": hash}
	file := filepath.Join(state, "journal-farm-journal.jsonl")
	var wg sync.WaitGroup
	for _, k := range kinds {
		wg.Add(1)
		go func() {
			defer wg.Done()
			got := Run("", pins, state, Event{Kind: k, Farm: "../橡树", Players: 2, Archive: "private-path"})
			if len(got) != 1 || got[0].Error != "" {
				t.Error(got)
			}
		}()
	}
	wg.Wait()
	data := read(t, file)
	if bytes.Count(data, []byte("\n")) != 5 || bytes.Contains(data, []byte("private-path")) {
		t.Fatal(string(data))
	}
	must(t, os.WriteFile(file, bytes.Repeat([]byte("{}\n"), journalLimit/3), 0600))
	got := Run("", pins, state, Event{Kind: "leave"})
	data = read(t, file)
	if got[0].Error != "" || len(data) > journalLimit || !bytes.HasPrefix(data, []byte("{}\n")) || !bytes.Contains(data, []byte("leave")) {
		t.Fatal(got, len(data))
	}
}

func TestSevenCopies(t *testing.T) {
	state := t.TempDir()
	source := filepath.Join(t.TempDir(), "day.zip")
	pins := enable(t, "")
	if len(pins) != 3 {
		t.Fatal(pins)
	}
	event := Event{Kind: "saved", Archive: source}
	unrelated := filepath.Join(state, "copy-manual.zip")
	must(t, os.WriteFile(unrelated, []byte("keep"), 0600))
	var copies []string
	for day := 1; day <= 9; day++ {
		var b bytes.Buffer
		z := zip.NewWriter(&b)
		for _, name := range []string{"Test_123/Test_123", "Test_123/SaveGameInfo"} {
			w, err := z.Create(name)
			must(t, err)
			_, err = fmt.Fprintf(w, "<Data>%d</Data>", day)
			must(t, err)
		}
		must(t, z.Close())
		must(t, os.WriteFile(source, b.Bytes(), 0600))
		got := Run("", pins, state, event)
		if len(got) != 3 {
			t.Fatal(got)
		}
		for _, r := range got {
			if r.Error != "" || r.Message == "" {
				t.Fatal(r)
			}
		}
		copyPath := filepath.Join(state, fmt.Sprintf("copy-%x.zip", sha256.Sum256(b.Bytes())))
		if !bytes.Equal(read(t, copyPath), read(t, source)) || !bytes.Equal(read(t, source), b.Bytes()) {
			t.Fatal("copy differs")
		}
		stamp := time.Unix(int64(day), 0)
		must(t, os.Chtimes(copyPath, stamp, stamp))
		copies = append(copies, copyPath)
	}
	must(t, os.WriteFile(source, []byte("bad zip"), 0600))
	got := Run("", pins, state, event)
	if len(got) != 3 || got[1].Error == "" || got[2].Error != "" {
		t.Fatal(got)
	}
	for i, path := range copies {
		_, err := os.Stat(path)
		if (i < 2) != os.IsNotExist(err) {
			t.Fatal(i, err)
		}
	}
	if string(read(t, unrelated)) != "keep" {
		t.Fatal("unrelated file changed")
	}
	for _, line := range bytes.Split(bytes.TrimSpace(read(t, filepath.Join(state, "journal-farm-journal.jsonl"))), []byte("\n")) {
		if !json.Valid(line) {
			t.Fatal("invalid journal")
		}
	}
}
