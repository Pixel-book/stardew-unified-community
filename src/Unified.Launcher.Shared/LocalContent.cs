using System.Text.Json;
using System.Text.RegularExpressions;
using Unified.Mods;

namespace Unified.Launcher.Shared;

internal sealed partial class FarmLibrary
{
    private static bool FarmMap(Bundle mod)
    {
        string file=Path.Combine(mod.Source,"content.json");
        if (!mod.Needs.Any(n=>Names.Equals(n.Id,"Pathoschild.ContentPatcher")) || !File.Exists(file)) return false;
        try
        {
            NoLink(file);
            if (new FileInfo(file).Length>2097152) return false;
            using var data=SmapiJson.Parse(File.ReadAllBytes(file),new() {AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
            return data.RootElement.TryGetProperty("Changes",out var list) && list.EnumerateArray().Any(change=>
                change.TryGetProperty("Target",out var name) && name.ValueKind==JsonValueKind.String &&
                name.GetString()!.Split(',').Any(t=>IsMapTarget(change,t.Trim().Replace('\\','/'))));
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidOperationException or UnauthorizedAccessException or InvalidDataException) { return false; }
    }

    // A seasonal EditMap on the farm is an overlay, not a replacement layout.
    private static bool IsMapTarget(JsonElement change,string target) =>
        Names.Equals(target,"Data/AdditionalFarms") ||
        Names.Equals(target,"Maps/Farm") && change.TryGetProperty("Action",out var action) &&
        action.ValueKind==JsonValueKind.String && Names.Equals(action.GetString(),"Load");

    private static readonly string[] NativeFarms = ["Standard","Riverland","Forest","Hills","Wilderness","Four Corners","Beach","ModFarm_MeadowlandsFarm"];
    private static string[] MapChoices(Bundle mod)
    {
        if (!FarmMap(mod)) return [];
        using var data=SmapiJson.Parse(File.ReadAllBytes(Path.Combine(mod.Source,"content.json")),
            new(){AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
        var ids = new HashSet<string>(StringComparer.Ordinal);
        void Register(string? id)
        {
            id=id?.Replace("{{ModId}}",mod.Id,StringComparison.OrdinalIgnoreCase);
            if (Token(id)) ids.Add("ModFarm_"+id);
        }
        foreach (var change in data.RootElement.GetProperty("Changes").EnumerateArray())
        {
            if (!change.TryGetProperty("Target",out var target) || target.ValueKind!=JsonValueKind.String) continue;
            foreach (var name in target.GetString()!.Split(',').Select(t=>t.Trim().Replace('\\','/')))
            {
                if (!IsMapTarget(change,name)) continue;
                if (Names.Equals(name,"Maps/Farm")) { ids.Add("Standard"); continue; }
                if (!change.TryGetProperty("Entries",out var entries)) continue;
                if (entries.ValueKind==JsonValueKind.Object)
                    foreach (var row in entries.EnumerateObject())
                        if (row.Value.ValueKind==JsonValueKind.Object)
                            Register(row.Value.TryGetProperty("Id",out var id) && id.ValueKind==JsonValueKind.String ? id.GetString() : row.Name);
                if (entries.ValueKind==JsonValueKind.Array)
                    foreach (var row in entries.EnumerateArray())
                        if (row.ValueKind==JsonValueKind.Object && row.TryGetProperty("Id",out var id) && id.ValueKind==JsonValueKind.String)
                            Register(id.GetString());
            }
        }
        return ids.ToArray();
    }

    private sealed record Overlay(string Id,string Version,string Digest,string Json);
    // The verified translation can be cached once. Only a farm which selected this digest uses it.
    private string LocalePath(string digest)
    {
        if (digest is not {Length:64} || !digest.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("汉化记录无效，请重新预览。");
        return Path.Combine(root,"locale-"+digest+".json");
    }
    private static Dictionary<string,string> Strings(string text)
    {
        using var json=JsonDocument.Parse(text,new() {AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip,MaxDepth=4});
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if (json.RootElement.ValueKind!=JsonValueKind.Object) throw new InvalidDataException("请使用 i18n 的 JSON 键值表。");
        foreach (var entry in json.RootElement.EnumerateObject())
            if (entry.Value.ValueKind!=JsonValueKind.String || !result.TryAdd(entry.Name,entry.Value.GetString()!))
                throw new InvalidDataException("存在重复键或非文本内容。");
        if (result.Count==0) throw new InvalidDataException("译文不能为空。");
        return result;
    }

    // Substitutions may move within a dialogue segment. Commands, branch separators,
    // line breaks and unnumbered printf arguments retain their order.
    private static string[] Tokens(string text)
    {
        const string pattern = @"\{\{[^{}\r\n]*\}\}|\{[A-Za-z0-9_][^{}\r\n]*\}|%[0-9]+\$[A-Za-z]|\$\{|\}\$|\$(?:action|query|[cdpqrvty])(?=[ \t])[^#|\r\n]*|\$[A-Za-z0-9]|%[A-Za-z]+|%%|[{}$#|^¦@*\r\n\t]";
        var matches=Regex.Matches(text,pattern,RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150));
        var result=new List<string>();
        var substitutions=new List<string>();
        void Flush()
        {
            result.AddRange(substitutions.Order(StringComparer.Ordinal).Select(s=>"value:"+s));
            substitutions.Clear();
        }
        foreach (Match match in matches)
        {
            string token=match.Value;
            if (token.StartsWith("{{",StringComparison.Ordinal) ||
                token.StartsWith('{') && token.Length>2 ||
                Regex.IsMatch(token,@"^%[0-9]+\$[A-Za-z]$") ||
                token=="@" || token.StartsWith('%') && token.Length>2 && token!="%%")
                substitutions.Add(token);
            else
            {
                Flush();
                result.Add("control:"+token);
            }
        }
        Flush();
        return result.ToArray();
    }

    private static (string Digest,Dictionary<string,string> Original,Dictionary<string,string> Chinese) CheckLocale(Bundle mod,string text)
    {
        if (ChineseLocale(mod.Source)!="missing") throw new InvalidDataException("已有简体中文文件，保留原包。");
        string folder=Path.Combine(mod.Source,"i18n");
        string path=Path.Combine(folder,"default.json");
        if (!File.Exists(path)) throw new InvalidDataException("此模组没有可匹配的 i18n/default.json。");
        NoLink(folder); NoLink(path);
        if (new FileInfo(path).Length>1048576 || text.Length>150000) throw new InvalidDataException("语言文件过大。");
        string source=File.ReadAllText(path);
        var original=Strings(source);
        var translated=Strings(text);
        if (!original.Keys.Order(StringComparer.Ordinal).SequenceEqual(translated.Keys.Order(StringComparer.Ordinal)))
            throw new InvalidDataException("译文键名或数量与当前版本不一致。");
        foreach (var (key,value) in original)
            if ((!string.IsNullOrWhiteSpace(value) && string.IsNullOrWhiteSpace(translated[key])) ||
                !Tokens(value).SequenceEqual(Tokens(translated[key])))
                throw new InvalidDataException("译文为空或占位符不一致："+key);
        return (LauncherPage.Digest(JsonSerializer.Serialize(new[]{mod.Id,mod.Version,source,text})),original,translated);
    }

    internal object PreviewLocale(string id,string version,string text,string? confirmed)
    {
        var matches=new List<Bundle>();
        foreach (var dir in LibraryFolders().Take(512))
        {
            try { var mod=Inspect(dir); if (Names.Equals(id,mod.Id)) matches.Add(mod); }
            catch(Exception e) when(e is InvalidDataException or JsonException or IOException or UnauthorizedAccessException or InvalidOperationException) { }
        }
        if (matches.Count!=1 || matches[0].Version!=version) throw new InvalidDataException("本地模组版本变化或重复，请刷新。");
        var item=matches[0];
        var (digest,original,translated)=CheckLocale(item,text);
        if (confirmed!=null)
        {
            if (confirmed!=digest) throw new InvalidDataException("译文或原文已改变，请重新预览。");
            Replace(LocalePath(digest),new Overlay(item.Id,version,digest,text));
        }
        return new {digest,count=original.Count,lines=original.Take(8).Select(e=>new {key=e.Key,source=e.Value,zh=translated[e.Key]})};
    }

    private void ApplyLocale(Bundle mod,string destination,string? digest)
    {
        if (digest==null || ChineseLocale(destination)!="missing") return;
        string file=LocalePath(digest);
        if (!File.Exists(file)) throw new InvalidDataException("汉化记录无效，请重新预览。");
        var saved=Read<Overlay>(file);
        if (saved.Digest!=digest || !Names.Equals(saved.Id,mod.Id) || saved.Version!=mod.Version)
            throw new InvalidDataException("汉化版本不匹配，请重新预览或恢复原文。");
        var verified=CheckLocale(mod with {Source=destination},saved.Json);
        if (verified.Digest!=saved.Digest) throw new InvalidDataException("原文已变化，请重新预览汉化。");
        Replace(Path.Combine(destination,"i18n","zh.json"),verified.Chinese);
    }
}
