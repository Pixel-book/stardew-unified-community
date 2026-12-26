using System.Text.Json;

namespace Unified.Launcher.Shared;

// No network identity or authority. A local profile only records which offered farmer to highlight.
internal sealed partial class FarmLibrary
{
    internal sealed record LocalPlayer(string Id,string Name);
    internal sealed record Preferences(string Language,string Theme,string Player,LocalPlayer[] Players,
        int MusicVolume=35,bool MusicMuted=false);
    internal sealed record LastFarmer(string Id,string Name,string Farm,string World);
    private string PreferencesPath => Path.Combine(root,"preferences.json");

    private Preferences PlayerSettings()
    {
        if (!File.Exists(PreferencesPath)) return new("zh","spring","default",[new("default","Player 1")]);
        var settings=Read<Preferences>(PreferencesPath);
        if (settings.Players is not {Length: >0 and <=16} || !settings.Players.Any(p=>p.Id==settings.Player) ||
            settings.Players.Any(p=>p.Id!="default" && !Guid.TryParseExact(p.Id,"N",out _)))
            throw new InvalidDataException("本机玩家列表损坏。");
        return settings.MusicVolume is >=1 and <=100 && settings.MusicVolume%5==0 ? settings : settings with {MusicVolume=35};
    }

    // Per device, independent of the farmer, server pack and in-game music slider.
    internal Preferences SetLauncherMusic(string? value)
    {
        var prefs=PlayerSettings();
        var changed=value switch
        {
            "mute" => prefs with { MusicMuted=true },
            "unmute" => prefs with { MusicMuted=false },
            _ when int.TryParse(value,System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out int volume) && volume is >=1 and <=100 && volume%5==0
                => prefs with { MusicVolume=volume, MusicMuted=false },
            _ => throw new InvalidDataException("启动器音乐设置无效。")
        };
        Replace(PreferencesPath,changed);
        return changed;
    }

    private string FarmerFile(string player,string target) =>
        Path.Combine(root,"farmer-"+LauncherPage.Digest(player+"\n"+target.Trim().ToLowerInvariant())+".json");

    private LastFarmer? BoundFarmer(string player,string target)
    {
        string path=FarmerFile(player,target);
        if (!File.Exists(path)) return null;
        try
        {
            var item=Read<LastFarmer>(path);
            return long.TryParse(item.Id,out long id) && id!=0 ? item : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        { return null; } // A single optional hint must not block other farms.
    }

    internal object UpdatePlayer(string operation,string? value,string? host)
    {
        var p=PlayerSettings();
        switch (operation)
        {
            case "language" when value is "zh" or "en" or "ja": p=p with { Language=value }; break;
            case "theme" when value is "spring" or "sunset" or "night" or "winter": p=p with { Theme=value }; break;
            case "player" when value!=null && p.Players.Any(x=>x.Id==value): p=p with {Player=value};break;
            case "new-player":
            case "rename-player":
                string name=(value??"").Trim();
                if (name.Length is <1 or >24 || name.Any(char.IsControl) ||
                    p.Players.Any(x=>Names.Equals(x.Name,name) && (operation=="new-player" || x.Id!=p.Player)))
                    throw new InvalidDataException("请输入不重复的玩家名，最多 24 个字符。");
                if (operation=="new-player")
                {
                    if (p.Players.Length>=16) throw new InvalidDataException("最多保存 16 个本机玩家。");
                    var item=new LocalPlayer(NewName(),name);
                    p=p with { Player=item.Id,Players=[..p.Players,item] };
                }
                else p=p with {Players=p.Players.Select(x=>x.Id==p.Player?x with {Name=name}:x).ToArray()};
                break;
            case "forget" when host!=null && RoomAddress.IsValid(host):
                string path=FarmerFile(p.Player,host);
                if (File.Exists(path)) { NoLink(path); File.Delete(path); }
                return Snapshot();
            default: throw new InvalidDataException("本机玩家设置无效。");
        }
        Replace(PreferencesPath,p);
        return Snapshot();
    }

    private static string Scope(Selection choice) =>
        Guid.TryParseExact(choice.Instance,"N",out _) ? "instance:"+choice.Instance : Key(choice);

    private LibraryState AdoptCreatedFarm(LibraryState state)
    {
        if (!state.Profiles.TryGetValue("create:",out var draft) || !Guid.TryParseExact(draft.Instance,"N",out _)) return state;
        var receipt=Path.Combine(root,"created-"+draft.Instance+".json");
        if (!File.Exists(receipt)) return state;
        string slot;
        try { slot=Read<string>(receipt); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        { return state; } // Keep both the draft and library intact if a write was interrupted.
        var key="save:"+slot;
        // A cancelled creation, renamed directory or unrelated save must never take over an instance.
        if (state.Profiles.ContainsKey(key) || !Farms().Any(f=>f.Id==slot)) return state;
        state.Profiles[key]=draft with {Kind="save",Target=slot};
        state.Profiles.Remove("create:");
        if (state.Current=="create:") state=state with {Current=key};
        Replace(statePath,state);
        File.Delete(receipt);
        return state;
    }
}
