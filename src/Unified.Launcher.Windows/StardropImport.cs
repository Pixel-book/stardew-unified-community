using System.Text.Json;

namespace Unified.Launcher.Windows;

internal static class StardropImport
{
    // Only loose, unambiguous entries are automatically matched. Never mutate the upstream profile.
    public static (string[] ids, int skipped) Read(string file)
    {
        if (new FileInfo(file).Length>4*1024*1024) throw new InvalidDataException("配置文件过大。");
        using var document=JsonDocument.Parse(File.ReadAllText(file),new JsonDocumentOptions{MaxDepth=40});
        if (!document.RootElement.TryGetProperty("EnabledModIds",out var enabled) || enabled.ValueKind!=JsonValueKind.Array)
            throw new InvalidDataException("没有找到 Stardrop 启用列表。");
        var loose=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unresolved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int invalid=0;
        foreach (var item in enabled.EnumerateArray())
        {
            string? id=item.ValueKind==JsonValueKind.String?item.GetString():item.ValueKind==JsonValueKind.Object &&
                item.TryGetProperty("UniqueId",out var token)?token.GetString():null;
            if(string.IsNullOrWhiteSpace(id)){invalid++;continue;}
            if(item.ValueKind==JsonValueKind.Object && item.TryGetProperty("SourceId",out var source) && !string.IsNullOrEmpty(source.GetString())
                || !loose.Add(id)) unresolved.Add(id);
        }
        loose.ExceptWith(unresolved);
        return (loose.ToArray(),invalid+unresolved.Count);
    }
}
