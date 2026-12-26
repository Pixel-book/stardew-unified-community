package savecheck

import (
	"archive/zip"
	"bytes"
	"compress/zlib"
	"crypto/sha256"
	"errors"
	"fmt"
	"io"
	"os"
	"path/filepath"
	"reflect"
	"strings"
	"testing"
)

const farmer = `<name>A</name><farmName>青山</farmName><money>456</money><UniqueMultiplayerID>-8</UniqueMultiplayerID>`
const world = "\xef\xbb\xbf" + `<?xml version="1.0" encoding="utf-8"?><SaveGame><player>` + farmer + `<items><Item><name>Ignore</name></Item></items></player>
<locations><GameLocation><name>Other</name></GameLocation></locations>
<farmhands><Farmer><name>B</name></Farmer><Farmer/><Farmer><name>A</name></Farmer><Farmer><name> B </name></Farmer></farmhands>
<year>3</year><currentSeason>winter</currentSeason><dayOfMonth>23</dayOfMonth><uniqueIDForThisGame>123</uniqueIDForThisGame></SaveGame>`
const summary = `<Farmer>` + farmer + `</Farmer>`

func write(t *testing.T, name, data string) string {
	t.Helper()
	p := filepath.Join(t.TempDir(), name)
	if err := os.WriteFile(p, []byte(data), 0600); err != nil {
		t.Fatal(err)
	}
	return p
}

func TestSeatCount(t *testing.T) {
	input := strings.Replace(world, "</locations>", `<GameLocation><name>Farm</name><buildings><Building><buildingType>Cabin</buildingType></Building><Building><buildingType>Deluxe Coop</buildingType></Building><Building><buildingType>Cabin</buildingType></Building></buildings></GameLocation><GameLocation><name>Town</name><buildings><Building><buildingType>Cabin</buildingType></Building></buildings></GameLocation></locations>`, 1)
	input = strings.Replace(input, "<Farmer><name>A</name></Farmer><Farmer><name> B </name></Farmer>", "<Farmer><name>New</name><isCustomized>false</isCustomized></Farmer>", 1)
	info, err := Inspect(write(t, "Test_123", input))
	if err != nil || info.Cabins != 2 || info.Occupied != 1 {
		t.Fatalf("wrong farm seat count %+v %v", info, err)
	}
}

func compressed(t *testing.T, s string) string {
	t.Helper()
	var out bytes.Buffer
	w := zlib.NewWriter(&out)
	if _, err := io.WriteString(w, s); err != nil {
		t.Fatal(err)
	}
	if err := w.Close(); err != nil {
		t.Fatal(err)
	}
	return out.String()
}

func archive(t *testing.T, entries map[string]string) string {
	t.Helper()
	var b bytes.Buffer
	w := zip.NewWriter(&b)
	for name, data := range entries {
		member, err := w.Create(name)
		if err != nil {
			t.Fatal(err)
		}
		if _, err := io.WriteString(member, data); err != nil {
			t.Fatal(err)
		}
	}
	if err := w.Close(); err != nil {
		t.Fatal(err)
	}
	return write(t, "slot.zip", b.String())
}

func TestNativeInputs(t *testing.T) {
	root := t.TempDir()
	dir := filepath.Join(root, "Saves", "Farm_123")
	if err := os.MkdirAll(dir, 0700); err != nil {
		t.Fatal(err)
	}
	for name, data := range map[string]string{"Farm_123": world, "SaveGameInfo": summary, "Farm_123_old": "previous"} {
		if err := os.WriteFile(filepath.Join(dir, name), []byte(data), 0600); err != nil {
			t.Fatal(err)
		}
	}
	want := Info{Farm: "青山", Owner: "A", Players: []string{"A", "B"}, Occupied: 3, Year: 3, Season: "winter", Day: 23, Money: 456, Digest: fmt.Sprintf("%x", sha256.Sum256([]byte(world)))}
	z := compressed(t, world)
	for _, p := range []string{root, filepath.Dir(dir), dir, write(t, "world.xml", world), write(t, "Farm_123_old", z),
		archive(t, map[string]string{`slot\Farm_123`: z, "slot/SaveGameInfo": compressed(t, summary), "slot/Farm_123_old": "previous", "__MACOSX/file.xml": "ignored"}),
		archive(t, map[string]string{"world.xml": world})} {
		got, err := Inspect(p)
		if err != nil || !reflect.DeepEqual(got, want) {
			t.Errorf("%s: %+v, %v", p, got, err)
		}
	}
}

func TestPreparedWorld(t *testing.T) {
	dir := filepath.Dir(write(t, "world", world))
	if err := os.WriteFile(filepath.Join(dir, "SaveGameInfo"), []byte(summary), 0600); err != nil {
		t.Fatal(err)
	}
	if got, err := Inspect(dir); err != nil || got.Owner != "A" {
		t.Fatalf("prepared world: %+v, %v", got, err)
	}
}

func TestRejectAmbiguousOrUnsafe(t *testing.T) {
	for _, name := range []string{"other/Farm_123", "world.xml", "../file", "/file", `..\file`, "c:/file", "a//b", "FARM_123"} {
		if _, err := Inspect(archive(t, map[string]string{"Farm_123": world, name: world})); err == nil {
			t.Errorf("accepted %q", name)
		}
	}
	for _, bad := range []string{strings.Replace(summary, "456", "1", 1), strings.Replace(summary, "-8", "-9", 1), world} {
		if _, err := Inspect(archive(t, map[string]string{"Farm_123": world, "SaveGameInfo": bad})); err == nil {
			t.Error("accepted unrelated summary")
		}
	}
}

func TestRejectCorrupt(t *testing.T) {
	for _, bad := range []string{summary, world + "<second/>", world[:len(world)-2],
		compressed(t, world) + "trailer", strings.Replace(world, "<SaveGame>", "<!DOCTYPE SaveGame><SaveGame>", 1),
		strings.Replace(world, "<year>3", "<year>1</year><year>3", 1), strings.Replace(world, "23</day", "29</day", 1)} {
		if _, err := Inspect(write(t, "world.xml", bad)); err == nil {
			t.Error("accepted malformed save")
		}
	}
	if _, err := Inspect(write(t, "Farm_321", world)); err == nil {
		t.Error("accepted wrong world ID")
	}
}

func TestExpansionLimit(t *testing.T) {
	data := compressed(t, strings.Replace(world, "<locations>", strings.Repeat(" ", 4096)+"<locations>", 1))
	e := entry{"world.xml", uint64(len(data)), func() (io.ReadCloser, error) { return io.NopCloser(strings.NewReader(data)), nil }}
	if _, err := e.read(1024); !errors.Is(err, errSize) {
		t.Fatalf("expected expansion limit, got %v", err)
	}
}
