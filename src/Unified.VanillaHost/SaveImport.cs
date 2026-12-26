using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Unified.VanillaHost;

// Source files are read-only. Only selected files are streamed into a fresh sibling
// of Saves, and the complete native pair becomes visible in one directory rename.
internal static class SaveImport
{
    private const long MainLimit = 128L << 20;
    private const long InfoLimit = 24L << 20;
    private const int MaxEntries = 4096;
    private const string Info = "SaveGameInfo";
    private sealed record Entry(string Path, long Length, Func<Stream> Open);
    private sealed record Farm(string Slot, string? Host, string? Name);

    public static string SourceKey(HostOptions options)
    {
        string path = Path.TrimEndingDirectorySeparator(options.Import!);
        if (OperatingSystem.IsWindows()) path = path.ToUpperInvariant();
        var key = $"{path}\0{options.ImportSlot}\0{options.Previous}\0{options.RebuildInfo}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    internal sealed record BackupPin(string Slot, string Owner, string Hash);

    public static string Install(HostOptions options, string saves, BackupPin? expected = null)
    {
        string source = options.Import!;
        WorldDirectory.RejectLink(source);
        bool archive = File.Exists(source) && source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
        using var zip = archive ? ZipFile.OpenRead(source) : null;
        bool single = !archive && File.Exists(source);
        string? selected = single ? Path.GetFileName(source) : null;
        bool previous = options.Previous || selected?.EndsWith("_old", StringComparison.OrdinalIgnoreCase) == true;
        if (previous && selected?.EndsWith("_old", StringComparison.OrdinalIgnoreCase) == true) selected = selected[..^4];
        var entries = (zip != null ? ZipEntries(zip) : DiskEntries(source, single)).Take(MaxEntries + 1).ToList();
        if (entries.Count > MaxEntries) throw new InvalidDataException("Too many files in save input.");
        if (expected != null && (zip?.Entries.Count != 2 || entries.Count != 2
            || !entries.Any(e => e.Path == expected.Slot + "/" + expected.Slot)
            || !entries.Any(e => e.Path == expected.Slot + "/" + Info)))
            throw new InvalidDataException("Backup must contain the exact primary and summary for this farm.");
        string suffix = previous ? "_old" : "";
        var matches = new List<Entry>();
        foreach (var entry in entries)
        {
            var name = Path.GetFileName(entry.Path);
            if (name.EndsWith("_old", StringComparison.OrdinalIgnoreCase) != previous) continue;
            name = name[..(name.Length - suffix.Length)];
            if (name.Equals(Info, StringComparison.OrdinalIgnoreCase)) continue;
            if (selected != null && !selected.Equals(Info, StringComparison.OrdinalIgnoreCase))
            {
                if (name != selected) continue;
            }
            else if (!LooksLikeSlot(name) && !name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) continue;
            if (options.ImportSlot != null && options.ImportSlot != name) continue;
            matches.Add(entry);
        }
        if (matches.Count == 0)
            throw new InvalidDataException("No matching save. Select the main file, or check --import-slot and --import-day.");
        if (matches.Count > 1)
            throw new InvalidDataException("Multiple saves. Pass --import-slot <name_id> or a single farm: " +
                string.Join(", ", matches.Take(8).Select(m => Path.GetFileName(m.Path))));

        var primary = matches.Single();
        string prefix = primary.Path[..(primary.Path.LastIndexOf('/') + 1)];
        Entry? Find(string file) => entries.SingleOrDefault(e => e.Path.Equals(prefix + file, StringComparison.OrdinalIgnoreCase));
        var mainName = Path.GetFileName(primary.Path)[..^suffix.Length];
        var staging = Path.Combine(options.State, ".import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var farm = ReadPair(staging, primary, Find(Info + suffix), mainName, options);
            if (expected != null)
            {
                using var input = File.OpenRead(Path.Combine(staging, farm.Slot));
                if (farm.Slot != expected.Slot || farm.Host != expected.Owner ||
                    Convert.ToHexString(SHA256.HashData(input)) != expected.Hash)
                    throw new InvalidDataException("Backup farm, owner or primary hash mismatch.");
            }
            if (!previous && Find(mainName + "_old") is Entry old)
            {
                string backup = Path.Combine(staging, "previous");
                Directory.CreateDirectory(backup);
                try
                {
                    var last = ReadPair(backup, old, Find(Info + "_old"), mainName, options);
                    if (farm.Slot != last.Slot || farm.Host != last.Host || (farm.Host == null && farm.Name != last.Name))
                        throw new InvalidDataException("Previous save belongs to a different host or slot.");
                    foreach (string file in new[] { farm.Slot, Info })
                        File.Move(Path.Combine(backup, file), Path.Combine(staging, file + "_old"));
                }
                catch (Exception error) when (error is XmlException or InvalidDataException)
                {
                    Console.Error.WriteLine($"PREVIOUS_SKIPPED {error.Message}");
                }
                finally { Directory.Delete(backup, recursive: true); }
            }
            Directory.Move(staging, Path.Combine(saves, farm.Slot));
            Console.WriteLine($"IMPORTED slot={farm.Slot} previous={previous}");
            return farm.Slot;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }

    private static bool LooksLikeSlot(string name)
    {
        int index = name.LastIndexOf('_');
        return index >= 0 && index + 1 < name.Length && name[(index + 1)..].All(char.IsAsciiDigit);
    }

    private static IEnumerable<Entry> ZipEntries(ZipArchive zip)
    {
        if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("Too many archive entries.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in zip.Entries)
        {
            var name = item.FullName.Replace('\\', '/');
            if (name.StartsWith('/') || name.Contains(':') || name.Any(char.IsControl) ||
                name.Split('/').Any(part => part is "." or "..") || (item.ExternalAttributes >> 16 & 0xf000) == 0xa000)
                throw new InvalidDataException("Unsafe ZIP entry.");
            if (name.EndsWith('/') || name.StartsWith("__MACOSX/", StringComparison.Ordinal)) continue;
            if (!seen.Add(name)) throw new InvalidDataException("Duplicate ZIP entry.");
            yield return new Entry(name, item.Length, item.Open);
        }
    }

    private static IEnumerable<Entry> DiskEntries(string source, bool single)
    {
        var root = new DirectoryInfo(single ? Path.GetDirectoryName(source)! : source);
        WorldDirectory.RejectLink(root.FullName);
        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false,
            RecurseSubdirectories = !single, MaxRecursionDepth = 1 };
        foreach (var file in root.EnumerateFiles("*", options))
        {
            var name = Path.GetRelativePath(root.FullName, file.FullName).Replace(Path.DirectorySeparatorChar, '/');
            if (name.Contains('\\') || name.Any(char.IsControl)) continue;
            yield return new Entry(name, file.Length, file.OpenRead);
        }
    }

    private static Farm ReadPair(string dir, Entry main, Entry? info, string name, HostOptions options)
    {
        string temp = Path.Combine(dir, ".main");
        CopyXml(main, temp, MainLimit);
        var (farm, player) = InspectMain(temp, name, options.PlayableOwner);
        string metadata = Path.Combine(dir, Info);
        if (info == null || options.RebuildInfo)
        {
            player.Name = "Farmer";
            player.SetAttributeValue(XNamespace.Xmlns + "xsi", "http://www.w3.org/2001/XMLSchema-instance");
            player.SetAttributeValue(XNamespace.Xmlns + "xsd", "http://www.w3.org/2001/XMLSchema");
            player.Save(metadata, SaveOptions.DisableFormatting);
            Console.WriteLine("REBUILT_INFO from primary player record");
        }
        else CopyXml(info, metadata, InfoLimit);
        CheckInfo(metadata, farm, player);
        File.Move(temp, Path.Combine(dir, farm.Slot));
        return farm;
    }

    public static string? CheckExisting(string main, string metadata, bool playableOwner)
    {
        var (farm, player) = InspectMain(main, Path.GetFileName(main), playableOwner);
        CheckInfo(metadata, farm, player);
        return farm.Host;
    }

    private static (Farm Farm, XElement Player) InspectMain(string path, string name, bool playableOwner)
    {
        using var reader = OpenXml(path, MainLimit);
        reader.MoveToContent();
        reader.ReadStartElement("SaveGame");
        XElement? player = null;
        XElement? guests = null;
        string? saveFix = null;
        string? id = null;
        bool locations = false;
        while (reader.MoveToContent() == XmlNodeType.Element)
        {
            switch (reader.Name)
            {
                case "player":
                    if (player != null) throw new InvalidDataException("Duplicate host player.");
                    player = (XElement)XNode.ReadFrom(reader);
                    break;
                case "farmhands" when playableOwner:
                    if (guests != null) throw new InvalidDataException("Duplicate farmhand list.");
                    guests = (XElement)XNode.ReadFrom(reader);
                    break;
                case "lastAppliedSaveFix" when playableOwner:
                    if (saveFix != null) throw new InvalidDataException("Duplicate save revision.");
                    saveFix = reader.ReadElementContentAsString();
                    break;
                case "uniqueIDForThisGame":
                    if (id != null) throw new InvalidDataException("Duplicate world ID.");
                    id = reader.ReadElementContentAsString();
                    break;
                case "gameVersion":
                    string version = reader.ReadElementContentAsString();
                    if (Version.TryParse(version, out var v) && new Version(v.Major, v.Minor, Math.Max(0, v.Build)) > new Version(1, 6, 15))
                        throw new InvalidDataException($"Save version {version} is newer than the host.");
                    break;
                case "whichFarm":
                    string layout = reader.ReadElementContentAsString();
                    if (layout is not ("0" or "1" or "2" or "3" or "4" or "5" or "6" or "MeadowlandsFarm"))
                        throw new InvalidDataException("Unknown farm layout. Use an installation with the matching map.");
                    break;
                case "currentSeason":
                    if (reader.ReadElementContentAsString() is not ("spring" or "summer" or "fall" or "winter"))
                        throw new InvalidDataException("Invalid season.");
                    break;
                case "dayOfMonth":
                    if (!int.TryParse(reader.ReadElementContentAsString(), out var day) || day is < 1 or > 28)
                        throw new InvalidDataException("Invalid day in save.");
                    break;
                case "locations":
                    using (var list = reader.ReadSubtree())
                    {
                        list.MoveToContent();
                        list.ReadStartElement();
                        locations = list.MoveToContent() == XmlNodeType.Element && list.Name == "GameLocation";
                    }
                    reader.Read();
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }
        reader.ReadEndElement();
        while (reader.Read()) { }
        reader.Close();
        if (player == null || !locations || !ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numeric))
            throw new InvalidDataException("Incomplete save. Expected player, locations and a numeric world ID.");
        string worldId = numeric.ToString(CultureInfo.InvariantCulture);
        string stem;
        if (LooksLikeSlot(name))
        {
            int split = name.LastIndexOf('_');
            if (name[(split + 1)..] != worldId)
                throw new InvalidDataException("Save filename and world ID do not match.");
            stem = name[..split];
        }
        else stem = (string?)player.Element("farmName") ?? (string?)player.Element("name") ?? "";
        stem = new string(stem.Where(char.IsLetterOrDigit).Take(64).ToArray());
        if (stem.Length == 0) stem = "Farm";
        string slot = stem + "_" + worldId;
        var hostId = (string?)player.Element("UniqueMultiplayerID");
        var hostName = (string?)player.Element("name");
        if (string.IsNullOrWhiteSpace(hostId) && string.IsNullOrWhiteSpace(hostName))
            throw new InvalidDataException("Save has no identifiable owner.");
        if (hostId != null && !long.TryParse(hostId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
            throw new InvalidDataException("Invalid host ID.");
        if (playableOwner) CheckPlayableOwner(player, guests, saveFix);
        return (new Farm(slot, hostId, hostName), player);
    }

    // Also runs in --prepare, without loading the game. Refuse an ambiguous
    // former host conversion before it can be installed as the active slot.
    private static void CheckPlayableOwner(XElement owner, XElement? guests, string? saveFix)
    {
        if (saveFix != "98" || (string?)owner.Element("isCustomized") != "true"
            || (string?)owner.Element("homeLocation") != "FarmHouse")
            throw new InvalidDataException("Playable owner requires a current 1.6.15 save with a customized farmhouse owner.");
        var ids = new HashSet<long>();
        foreach (var farmer in (guests?.Elements() ?? []).Prepend(owner))
        {
            if (farmer.Elements("UniqueMultiplayerID").Count() != 1 ||
                !long.TryParse((string?)farmer.Element("UniqueMultiplayerID"), NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out long id) || id is 0 or -1 || !ids.Add(id))
                throw new InvalidDataException("Missing or duplicate multiplayer ID. Restore a known good backup.");
            if (farmer == owner) continue;
            if (farmer.Name != "Farmer" || ids.Count > 7)
                throw new InvalidDataException("Playable owner supports up to six native farmhands.");
            if ((string?)farmer.Element("isCustomized") != "true") continue;
            string? farm = (string?)farmer.Element("farmName");
            if ((string?)farmer.Element("homeLocation") == "FarmHouse" ||
                (!string.IsNullOrEmpty(farm) && farm != (string?)owner.Element("farmName")))
                throw new InvalidDataException("Conflicting owner or farm name. Restore a backup from before the host change.");
        }
    }

    private static void CheckInfo(string metadata, Farm farm, XElement player)
    {
        using var check = OpenXml(metadata, InfoLimit);
        XElement summary = XElement.Load(check);
        if (summary.Name != "Farmer" || (farm.Host != null && (string?)summary.Element("UniqueMultiplayerID") != farm.Host)
            || (farm.Name != null && (string?)summary.Element("name") != farm.Name))
            throw new InvalidDataException("SaveGameInfo owner mismatch. Check the save pair before opting into --rebuild-info true.");
        // Native saves replace the primary and the summary in separate moves.
        // A crash can leave the right farmer from the wrong morning. saveTime
        // itself is assigned between these writes and normally differs.
        foreach (var key in new[] { "farmName", "dayOfMonthForSaveGame", "seasonForSaveGame", "yearForSaveGame",
                     "money", "totalMoneyEarned", "millisecondsPlayed", "useSeparateWallets", "houseUpgradeLevel" })
        {
            if (player.Element(key) is { } value && value.Value != (string?)summary.Element(key))
                throw new InvalidDataException($"SaveGameInfo disagrees with the primary player ({key}). Verify the primary before rebuilding the summary on a copy.");
        }
    }

    private static XmlReader OpenXml(string path, long limit) => XmlReader.Create(path, new XmlReaderSettings
    {
        DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = limit
    });

    private static void CopyXml(Entry entry, string path, long limit)
    {
        if (entry.Length < 1 || entry.Length > limit) throw new InvalidDataException("Invalid save file size.");
        using (var input = entry.Open())
        using (var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            CopyLimited(input, output, limit);
            if (output.Length != entry.Length) throw new InvalidDataException("Truncated save input.");
        }
        // Some native saves are zlib streams. Decode them inside staging only.
        using (var raw = File.OpenRead(path))
        {
            if (raw.ReadByte() != 0x78) return;
            raw.Position = 0;
            using var decoded = new ZLibStream(raw, CompressionMode.Decompress);
            using var output = File.Open(path + ".decoded", FileMode.CreateNew, FileAccess.Write, FileShare.None);
            CopyLimited(decoded, output, limit);
        }
        File.Move(path + ".decoded", path, overwrite: true);
    }

    private static void CopyLimited(Stream input, Stream output, long limit)
    {
        var buffer = new byte[65536];
        int count;
        while ((count = input.Read(buffer)) > 0)
        {
            if ((limit -= count) < 0) throw new InvalidDataException("Save exceeds size limit.");
            output.Write(buffer, 0, count);
        }
    }
}
