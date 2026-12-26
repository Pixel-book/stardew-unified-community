package main

import (
	"crypto/sha256"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

func TestWorldSeatAndBackupUpdates(t *testing.T) {
	c := panelConfig(t)
	f := newFarm(c, Spec{ID: randomID(12), Version: randomID(12), OwnerSeat: true})
	pr := &process{listening: make(chan struct{})}
	f.proc = pr
	f.line(pr, "LISTEN 0.0.0.0:24642 on_demand=true")
	f.line(pr, "START pid=1")
	if !f.inUse() {
		t.Fatal("loading must block shutdown")
	}
	f.line(pr, "READY 127.0.0.1:26642 elapsed_ms=1 cabins=1 layout=Standard")
	f.line(pr, "world peers=2 players=2 day=1 time=620 paused=False menu=- rss_kib=12000")
	if !f.inUse() || f.live.Cabins != 1 || f.live.Players != 2 || f.live.Day != 1 || f.live.Time != 620 {
		t.Fatalf("in-game status: %+v", f.live)
	}
	if err := f.stop(true, false); err == nil {
		t.Fatal("allowed stop during play")
	}
	f.line(pr, "world peers=1 players=0 day=1 time=640 paused=True menu=- rss_kib=12000")
	if !f.inUse() {
		t.Fatal("must keep the join menu connected")
	}
	f.line(pr, "world peers=0 players=0 day=1 time=640 paused=True menu=- rss_kib=12000")
	if f.inUse() {
		t.Fatal("expected idle world")
	}
	f.live.Updated = time.Now().Add(-time.Minute)
	if !f.inUse() {
		t.Fatal("unknown state must block shutdown")
	}
	f.line(pr, "world peers=0 players=0 day=2 time=600 paused=True menu=- rss_kib=12000")
	f.line(pr, "BACKUP_FAILED")
	if !f.live.BackupError || f.stop(true, false) == nil {
		t.Fatal("allowed stop during save retry")
	}

	const owner = `<name>O</name><farmName>Sun</farmName><money>100</money><UniqueMultiplayerID>77</UniqueMultiplayerID>`
	const cabin = `<Building><buildingType>Cabin</buildingType></Building>`
	xml := `<SaveGame><player>` + owner + `</player><locations><GameLocation><name>Farm</name><buildings>` + strings.Repeat(cabin, 2) + `</buildings></GameLocation></locations><farmhands><Farmer><name>A</name><isCustomized>true</isCustomized></Farmer></farmhands><year>1</year><currentSeason>spring</currentSeason><dayOfMonth>2</dayOfMonth><uniqueIDForThisGame>100</uniqueIDForThisGame></SaveGame>`
	dir := filepath.Join(f.world(), "Saves", "Sun_100")
	if err := os.MkdirAll(dir, 0700); err != nil {
		t.Fatal(err)
	}
	main := filepath.Join(dir, "Sun_100")
	for file, data := range map[string]string{main: xml, filepath.Join(dir, "SaveGameInfo"): "<Farmer>" + owner + "</Farmer>"} {
		if err := os.WriteFile(file, []byte(data), 0600); err != nil {
			t.Fatal(err)
		}
	}
	backup := fmt.Sprintf("BACKUP sha256=%X", sha256.Sum256([]byte(xml)))
	f.line(pr, backup)
	if f.live.BackupError || f.live.Alert != "" || f.live.Cabins != 2 || f.info.Occupied != 1 || f.info.Day != 2 {
		t.Fatalf("valid overnight: %+v %+v", f.live, f.info)
	}
	f.line(&process{}, "BACKUP_FAILED")
	if f.live.BackupError {
		t.Fatal("accepted a stale process event")
	}
	if err := os.WriteFile(main, []byte("<incomplete>"), 0600); err != nil {
		t.Fatal(err)
	}
	f.line(pr, backup)
	if !f.live.BackupError || f.live.Alert == "" || f.stop(true, false) == nil {
		t.Fatal("stale digest accepted after failed read")
	}
}
