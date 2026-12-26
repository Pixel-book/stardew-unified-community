using System.IO.Compression;
using System.Text.Json;

namespace Unified.Launcher.Shared;

internal static class LocalLighting
{
    internal const string Id = "phuicmt.SDVRadiance";
    internal const string Version = "2.5.2";
    internal const string SignedConflict = "光影是个人选项，请让服主从必需模组中移除 SDV-Radiance。";
    private const string Resource = "Launcher.Radiance.zip";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth=4 };
    private static bool Available => typeof(LocalLighting).Assembly.GetManifestResourceInfo(Resource) != null;
    private static string Preferences(string root) => Path.Combine(root,"lighting.json");
    private static string Pending(string root) => Path.Combine(root,"lighting.pending");
    private static string Warning(string root) => Path.Combine(root,"lighting.warning");

    internal sealed record State(bool Available, string Version, LightingOptions Options, string? Warning);
    internal static State Read(string root)
    {
        var off = new State(Available,Version,new(),null);
        if (!off.Available) return off;
        try
        {
            if (Linked(root)) return off with { Warning="invalid" };
            string path=Preferences(root);
            if (!File.Exists(path)) return off;
            if (Linked(path) || new FileInfo(path).Length > 2048) return off with { Warning="invalid" };
            var options=JsonSerializer.Deserialize<LightingOptions>(File.ReadAllBytes(path),Json);
            if (options == null || !options.Valid()) return off with { Warning="invalid" };
            if (File.Exists(Pending(root)))
                return off with { Options=options with { Mode="off" }, Warning="interrupted" };
            string? warning = null;
            if (File.Exists(Warning(root)) && !Linked(Warning(root)) && new FileInfo(Warning(root)).Length < 40)
                warning = File.ReadAllText(Warning(root)) == "conflict" ? "conflict" : "invalid";
            return off with { Options=options, Warning=warning };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { return off with { Warning="invalid" }; }
    }

    internal static State Save(string root, LightingOptions options)
    {
        if (!options.Valid() || options.Mode!="off" && !Available || Linked(root))
            throw new InvalidDataException("光影设置无效。");
        Atomic(Preferences(root),JsonSerializer.Serialize(options,Json));
        File.Delete(Pending(root));
        File.Delete(Warning(root));
        return Read(root);
    }

    // Only a built-in, version-pinned resource may be mounted. The signed mod set is already
    // verified, and neither the personal library nor any downloaded generation is writable here.
    internal static bool Mount(string root, string mods, IEnumerable<string> ids)
    {
        var state=Read(root);
        if (state.Options.Mode=="off") return false;
        var token=Guid.NewGuid().ToString("N");
        var stage=Path.Combine(Path.GetDirectoryName(mods)!,".lighting-"+token);
        try
        {
            if (ids.Intersect(new[] { Id, "aurpine.ClearGlasses", "ameisen.SpriteMaster" }, StringComparer.OrdinalIgnoreCase).Any())
            {
                Atomic(Warning(root),"conflict");
                return false;
            }
            using var archive=typeof(LocalLighting).Assembly.GetManifestResourceStream(Resource)
                ?? throw new InvalidDataException();
            Extract(archive,stage);
            File.WriteAllText(Path.Combine(stage,"unified.json"),JsonSerializer.Serialize(state.Options,Json));
            File.WriteAllText(Path.Combine(stage,"session.txt"),token);
            // Prevent restoration of another installation's global SMAPI config backup.
            File.WriteAllText(Path.Combine(stage,"config.json"),"{\"ConfigVersion\":5}");
            File.Delete(Warning(root));
            Atomic(Pending(root),token);
            Directory.Move(stage,Path.Combine(mods,Id));
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            try
            {
                if (Directory.Exists(stage) && !Linked(stage)) Directory.Delete(stage,true);
                Atomic(Warning(root),"invalid");
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }

    internal static void Extract(Stream archive, string stage)
    {
        using var zip=new ZipArchive(archive,ZipArchiveMode.Read);
        if (zip.Entries.Count>256 || zip.Entries.Sum(entry=>entry.Length)>64*1024*1024
            || zip.Entries.Count(entry=>entry.Name.EndsWith(".mgfxo",StringComparison.Ordinal))!=20
            || zip.Entries.Count(entry=>entry.Name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))!=1
            || zip.GetEntry("SDV-Radiance.dll")==null || zip.GetEntry("LICENSE")==null
            || zip.GetEntry("i18n/zh.json")==null || zip.GetEntry("manifest.json") is not { } manifest)
            throw new InvalidDataException();
        using var stream=manifest.Open();
        using var doc=JsonDocument.Parse(stream);
        foreach ((string key,string value) in new[] { ("UniqueID",Id), ("Version",Version), ("EntryDll","SDV-Radiance.dll") })
            if (!doc.RootElement.TryGetProperty(key,out var field) || field.ValueKind!=JsonValueKind.String || field.GetString()!=value)
                throw new InvalidDataException();
        zip.ExtractToDirectory(stage);
    }

    private static bool Linked(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
    private static void Atomic(string path,string text)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var writer=new StreamWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)))
                writer.Write(text);
            File.Move(temp,path,true);
        }
        finally { File.Delete(temp); }
    }
}
