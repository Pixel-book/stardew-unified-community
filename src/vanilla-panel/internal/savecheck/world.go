package savecheck

import (
	"bytes"
	"encoding/xml"
	"errors"
	"io"
	"path"
	"strconv"
	"strings"
)

type fields map[string]string

type document struct {
	world, owner fields
	guests       []fields
	cabins       int
	digest       string
}

var errXML = errors.New("存档 XML 无效或缺少必要字段")

func farmerField(key string) bool {
	switch key {
	case "name", "UniqueMultiplayerID", "farmName", "dayOfMonthForSaveGame", "seasonForSaveGame", "yearForSaveGame",
		"money", "totalMoneyEarned", "millisecondsPlayed", "useSeparateWallets", "houseUpgradeLevel":
		return true
	}
	return false
}

// Read only top-level game fields and direct farmer fields. Inventory items,
// NPCs and buildings can contain unrelated elements with the same names.
func (doc *document) parse(r io.Reader, summary bool) error {
	d := xml.NewDecoder(r)
	doc.world, doc.owner = fields{}, fields{}
	var stack []string
	var root, player, locations, farmhands bool
	var target fields
	var location, building fields
	var count int
	var value strings.Builder
	for {
		token, err := d.Token()
		if err == io.EOF {
			break
		}
		if err != nil {
			return errXML
		}
		switch t := token.(type) {
		case xml.Directive:
			return errXML
		case xml.StartElement:
			if target != nil || len(stack) >= 256 {
				return errXML
			}
			key := t.Name.Local
			switch len(stack) {
			case 0:
				if root || (summary && key != "Farmer") || (!summary && key != "SaveGame") {
					return errXML
				}
				root = true
			case 1:
				if summary {
					if farmerField(key) {
						target = doc.owner
					}
				} else {
					switch key {
					case "player":
						if player {
							return errXML
						}
						player = true
					case "farmhands":
						if farmhands {
							return errXML
						}
						farmhands = true
					case "year", "dayOfMonth", "currentSeason", "uniqueIDForThisGame":
						target = doc.world
					}
				}
			case 2:
				if !summary {
					switch stack[1] {
					case "player":
						if farmerField(key) {
							target = doc.owner
						}
					case "locations":
						if key == "GameLocation" {
							locations = true
							location = fields{}
							count = 0
							for _, a := range t.Attr {
								if a.Name.Local == "type" {
									location["kind"] = a.Value
								}
							}
						}
					case "farmhands":
						if key != "Farmer" || len(doc.guests) >= 64 {
							return errXML
						}
						doc.guests = append(doc.guests, fields{})
					}
				}
			case 3:
				if !summary && stack[1] == "farmhands" && (key == "name" || key == "isCustomized") {
					target = doc.guests[len(doc.guests)-1]
				}
				if !summary && stack[1] == "locations" && stack[2] == "GameLocation" && key == "name" {
					target = location
				}
			case 4:
				if !summary && stack[1] == "locations" && stack[2] == "GameLocation" && stack[3] == "buildings" && key == "Building" {
					building = fields{}
				}
			case 5:
				if !summary && stack[1] == "locations" && stack[2] == "GameLocation" && stack[3] == "buildings" && stack[4] == "Building" && key == "buildingType" {
					target = building
				}
			}
			stack = append(stack, key)
		case xml.CharData:
			if target != nil {
				if value.Len()+len(t) > 4096 {
					return errXML
				}
				value.Write(t)
			} else if len(stack) == 0 && len(bytes.TrimSpace(bytes.TrimPrefix(t, []byte("\xef\xbb\xbf")))) != 0 {
				return errXML
			}
		case xml.EndElement:
			if !summary && len(stack) == 5 && stack[1] == "locations" && stack[2] == "GameLocation" && stack[3] == "buildings" && stack[4] == "Building" && building["buildingType"] == "Cabin" {
				count++
			}
			if !summary && len(stack) == 3 && stack[1] == "locations" && stack[2] == "GameLocation" && (location["kind"] == "Farm" || location["name"] == "Farm") {
				doc.cabins = count
			}
			if target != nil {
				if _, ok := target[t.Name.Local]; ok {
					return errXML
				}
				target[t.Name.Local] = value.String()
				target = nil
				value.Reset()
			}
			stack = stack[:len(stack)-1]
		}
	}
	if !root || (!summary && (!player || !locations)) {
		return errXML
	}
	return nil
}

func inspectPair(main entry, summary *entry) (Info, error) {
	doc, err := main.read(mainLimit)
	if err != nil {
		return Info{}, err
	}
	id, err := strconv.ParseUint(doc.world["uniqueIDForThisGame"], 10, 64)
	if err != nil {
		return Info{}, errXML
	}
	if suffix := slot.FindString(path.Base(main.name)); suffix != "" && suffix != "_"+strconv.FormatUint(id, 10) {
		return Info{}, errors.New("文件名和存档里的农场编号不一致")
	}
	info := Info{Farm: doc.owner["farmName"], Owner: strings.TrimSpace(doc.owner["name"]), Season: doc.world["currentSeason"], Digest: doc.digest}
	if info.Owner == "" {
		return Info{}, errXML
	}
	info.Year, err = strconv.Atoi(doc.world["year"])
	if err != nil || info.Year < 1 {
		return Info{}, errXML
	}
	info.Day, err = strconv.Atoi(doc.world["dayOfMonth"])
	if err != nil || info.Day < 1 || info.Day > 28 {
		return Info{}, errXML
	}
	switch info.Season {
	case "spring", "summer", "fall", "winter":
	default:
		return Info{}, errXML
	}
	info.Money, err = strconv.ParseInt(doc.owner["money"], 10, 64)
	if err != nil {
		return Info{}, errXML
	}
	// PlayableOwner restores the real owner to player before writing the world.
	info.Players = []string{info.Owner}
	info.Cabins = doc.cabins
	seen := map[string]bool{info.Owner: true}
	for _, g := range doc.guests {
		name := strings.TrimSpace(g["name"])
		if strings.EqualFold(g["isCustomized"], "true") || (g["isCustomized"] == "" && name != "") {
			info.Occupied++
		}
		if name != "" && !seen[name] {
			info.Players = append(info.Players, name)
			seen[name] = true
		}
	}
	if summary != nil {
		meta, err := summary.read(infoLimit)
		if err != nil {
			return Info{}, err
		}
		for key, value := range doc.owner {
			if other, ok := meta.owner[key]; !ok || other != value {
				return Info{}, errors.New("SaveGameInfo 与主存档不匹配，请选择同一天的文件")
			}
		}
	}
	return info, nil
}
