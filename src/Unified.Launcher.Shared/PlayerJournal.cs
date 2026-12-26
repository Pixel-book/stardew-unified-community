using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Unified.Launcher.Shared;

internal sealed partial class FarmLibrary
{
    // Local display data only. Never use these files as account, ownership or mod attestations.
    private sealed record Badge(int Id, string Name, string Description);
    private sealed record Journal(string World, string Farmer, string Name, string Farm, string Mode, Badge[] Badges);
    private string OptionsFile => Path.Combine(root,"game-options.json");

    internal Dictionary<int,int> GameOptions(Dictionary<int,int>? changes = null)
    {
        var options = changes ?? (File.Exists(OptionsFile) ? Read<Dictionary<int,int>>(OptionsFile) : new());
        foreach (var (key,value) in options)
        {
            bool allowed = key switch {
                1 or 2 or 20 or 21 => value is >= 0 and <= 100,
                0 or 3 or 7 or 8 or 9 or 10 or 11 or 12 or 15 or 24 or 34 or 35 => value is 0 or 1,
                _ => false
            };
            if (!allowed) throw new InvalidDataException("不支持的游戏设置或数值。");
        }
        if (changes != null) Replace(OptionsFile,options);
        return options;
    }

    internal object Journals()
    {
        var rows = new List<Journal>();
        var skipped = 0;
        var folder = Path.Combine(root,"achievements");
        if (Directory.Exists(folder))
        {
            NoLink(folder);
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc).Take(128))
            {
                try
                {
                    var item = Read<Journal>(file.FullName);
                    if (!ulong.TryParse(item.World, out _) || !long.TryParse(item.Farmer,out _) ||
                        item.Badges == null || item.Badges.Length > 512 || item.Badges.Any(b=>b==null || b.Name==null || b.Description==null))
                        throw new InvalidDataException();
                    rows.Add(item);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException) { skipped++; }
            }
        }
        // Read only the small local owner summary. Never deserialize a whole save or overwrite it.
        foreach (var farm in Farms())
        {
            try
            {
                string file=Path.Combine(saves,farm.Id,"SaveGameInfo");
                NoLink(file);
                using var input=XmlReader.Create(file,new XmlReaderSettings {
                    DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=8*1024*1024 });
                var player=XElement.Load(input);
                string? id=player.Element("UniqueMultiplayerID")?.Value;
                if (!long.TryParse(id,NumberStyles.Integer,CultureInfo.InvariantCulture,out _)) continue;
                string world=farm.Id[(farm.Id.LastIndexOf('_')+1)..];
                var match=rows.FindIndex(r=>r.World==world && r.Farmer==id && r.Mode=="save");
                var titles=match>=0 ? rows[match].Badges : Array.Empty<Badge>();
                var badges=(player.Element("achievements")?.Elements() ?? Enumerable.Empty<XElement>())
                    .Select(e=>int.TryParse(e.Value,out var num) ? num : -1).Where(i=>i>=0).Distinct().OrderBy(i=>i).Take(512)
                    .Select(i=>titles.FirstOrDefault(b=>b.Id==i) ?? new Badge(i,"成就 #"+i,"进入农场后读取本地化名称")).ToArray();
                var row=new Journal(world,id!,player.Element("name")?.Value ?? "",player.Element("farmName")?.Value ?? farm.Id,"save",badges);
                if(match>=0) rows[match]=row;
                else rows.Add(row);
            }
            catch(Exception e) when(e is XmlException or IOException or UnauthorizedAccessException or InvalidDataException) { skipped++; }
        }
        return new { rows, skipped };
    }
}
