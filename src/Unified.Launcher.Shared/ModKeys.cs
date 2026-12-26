using System.Text.Json;

namespace Unified.Launcher.Shared;

internal sealed partial class FarmLibrary
{
    // Null means "follow active mods". An explicit empty list hides the drawer.
    internal static string[] NormalizeKeys(IEnumerable<string?> values,bool strict)
    {
        var result=new List<string>();
        foreach (var raw in values)
        {
            var chord=(raw??"").Trim().ToUpperInvariant().Split('+',StringSplitOptions.TrimEntries);
            var key=chord[^1];
            string? prefix=chord.Length==1 ? "" : chord.Length!=2 ? null : chord[0] switch
            {
                "CTRL" or "CONTROL" or "LEFTCONTROL" => "LeftControl+",
                "SHIFT" or "LEFTSHIFT" => "LeftShift+",
                "ALT" or "LEFTALT" => "LeftAlt+",
                _ => null
            };
            if (key.Length==1 && char.IsAsciiDigit(key[0])) key="D"+key;
            bool valid=key.Length==1 && char.IsAsciiLetter(key[0]) ||
                key.Length==2 && key[0]=='D' && char.IsAsciiDigit(key[1]) ||
                key.Length is 2 or 3 && key[0]=='F' && int.TryParse(key.Substring(1),out int f) && f is >=1 and <=12 && key=="F"+f ||
                key is "SPACE" or "TAB" or "OEMPIPE" or "HOME" or "END" or "PAGEUP" or "PAGEDOWN" or "INSERT" or "DELETE";
            if (!valid || prefix==null)
            {
                if (strict) throw new InvalidDataException("快捷键支持字母、数字、F1 到 F12、空格和常见导航键，可加一个 Ctrl、Shift 或 Alt。");
                continue;
            }
            if (!result.Contains(prefix+key,Names)) result.Add(prefix+key);
            if (result.Count>8)
            {
                if (strict) throw new InvalidDataException("每份配置最多 8 个快捷键。");
                break;
            }
        }
        return result.Take(8).ToArray();
    }

    private static string[] DeclaredKeys(string id,JsonElement manifest)
    {
        // SMAPI preserves custom manifest properties. No mod code runs in the launcher.
        var value=manifest.EnumerateObject().FirstOrDefault(p=>Names.Equals(p.Name,"UnifiedMobileKeys")).Value;
        if (value.ValueKind==JsonValueKind.Array)
            return NormalizeKeys(value.EnumerateArray().Where(v=>v.ValueKind==JsonValueKind.String).Select(v=>v.GetString()),false);
        if (Names.Equals(id,"Pathoschild.LookupAnything")) return ["F1"];
        if (Names.Equals(id,"Bouhm.NPCMapLocations")) return ["TAB"];
        return [];
    }
}
