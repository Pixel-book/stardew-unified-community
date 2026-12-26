using System.IO.Compression;
using System.Security.Cryptography;

namespace Unified.VanillaHost;

internal sealed class WorldDirectory : IDisposable
{
    private readonly FileStream lease;
    private readonly string root;
    private readonly string saves;
    private readonly bool playableOwner;
    public string? Slot { get; private set; }

    private WorldDirectory(string root, FileStream lease, bool playableOwner)
    {
        this.root = root;
        this.lease = lease;
        this.playableOwner = playableOwner;
        saves = Path.Combine(root, "Saves");
    }

    public static WorldDirectory Open(HostOptions settings)
    {
        string root = settings.State;
        if (settings.RecoverFrom is string previous)
        {
            string relative = Path.GetRelativePath(previous, root);
            if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("Keep the recovery destination outside the original state.");
            if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
                throw new InvalidOperationException("Recovery requires a new, empty --state directory.");
        }
        if (settings.Import != null)
        {
            string source = settings.Import;
            if (File.Exists(source) && !source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                string parent = Path.GetDirectoryName(source)!;
                if (File.Exists(Path.Combine(parent, "SaveGameInfo")) || File.Exists(Path.Combine(parent, "SaveGameInfo_old"))
                    || Path.GetFileName(source) == Path.GetFileName(parent))
                    source = parent;
            }
            if (Directory.Exists(source))
            {
                string relative = Path.GetRelativePath(source, root);
                if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    throw new InvalidOperationException("Keep --state outside the imported folder.");
            }
        }
        string marker = Path.Combine(root, ".unified-vanilla-host");
        Directory.CreateDirectory(root);
        RejectLink(root);
        if (!File.Exists(marker))
        {
            if (Directory.EnumerateFileSystemEntries(root).Any())
                throw new InvalidOperationException("Use an empty private --state folder, never the game's save folder.");
            using var file = File.Open(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        RejectLink(marker);
        string lockPath = Path.Combine(root, ".world.lock");
        if (File.Exists(lockPath)) RejectLink(lockPath);
        var lease = File.Open(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
            var world = new WorldDirectory(root, lease, settings.PlayableOwner);
            Directory.CreateDirectory(world.saves);
            RejectLink(world.saves);
            world.Slot = world.FindSlot();
            if (world.Slot == null && (File.Exists(Path.Combine(root, ".farm-slot")) || File.Exists(Path.Combine(root, ".farm-owner"))))
                throw new InvalidDataException("Stored farm is missing. Restore the saved world first.");
            var origin = Path.Combine(root, ".import-source");
            if (File.Exists(origin) && world.Slot == null)
                throw new InvalidDataException("Missing previously imported world. Restore to a new state directory.");
            if (settings.RecoverFrom != null)
            {
                if (world.Slot != null) throw new InvalidDataException("Recovery destination already has a world.");
                var recovered = RecoverLatest(settings, world.saves);
                world.Slot = recovered.Slot;
                File.WriteAllText(origin, recovered.SourceKey);
            }
            else if (world.Slot == null && settings.Import != null)
            {
                world.Slot = SaveImport.Install(settings, world.saves);
                File.WriteAllText(origin, SaveImport.SourceKey(settings));
            }
            if (world.Slot == null && settings.NewFarm == null)
                throw new InvalidOperationException("First start needs --import <farm directory> or --new-farm <name>.");
            if (world.Slot != null)
            {
                VerifySlot(world.Slot);
                RejectLink(Path.Combine(world.saves, world.Slot));
                if (settings.Import != null && (File.Exists(origin)
                    ? File.ReadAllText(origin) != SaveImport.SourceKey(settings)
                    : new DirectoryInfo(settings.Import).Name != world.Slot || settings.Previous || settings.ImportSlot != null))
                    throw new InvalidOperationException("This state directory already belongs to another farm.");
                if (settings.NewFarm != null && !world.Slot.StartsWith(settings.NewFarm + "_", StringComparison.Ordinal))
                    throw new InvalidOperationException("New farm name does not match the stored world.");
                // Verify the actual pair and keep the last known copy before the engine
                // can run any migrations, provision cabins, or accept a connection.
                world.Snapshot();
            }
            return world;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private string? FindSlot() => Directory.EnumerateDirectories(saves).Select(Path.GetFileName).SingleOrDefault();

    // Only this host's pinned, offline state is eligible. No files in the
    // source are repaired, renamed or replaced, even if a snapshot is corrupt.
    private static FileStream OpenOffline(string source, out string slot, out string owner)
    {
        RejectLink(source);
        string Required(string name)
        {
            string file = Path.Combine(source, name);
            if (!File.Exists(file)) throw new InvalidDataException($"Missing {name} in offline source.");
            RejectLink(file);
            return file;
        }
        Required(".unified-vanilla-host");
        var offline = File.Open(Required(".world.lock"), FileMode.Open, FileAccess.Read, FileShare.None);
        try
        {
            slot = File.ReadAllText(Required(".farm-slot"));
            VerifySlot(slot);
            owner = File.ReadAllText(Required(".farm-owner"));
            if (!long.TryParse(owner, out long id) || id == 0)
                throw new InvalidDataException("Missing pinned owner in offline source.");
            return offline;
        }
        catch
        {
            offline.Dispose();
            throw;
        }
    }

    public static void Export(string source, string output)
    {
        using var offline = OpenOffline(source, out string slot, out string owner);
        string relative = Path.GetRelativePath(source, output);
        if (!Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Export outside the managed farm directory.");
        if (!output.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || File.Exists(output) || Directory.Exists(output))
            throw new IOException("Choose a new .zip file. Existing exports will not be overwritten.");
        RejectLink(Path.GetDirectoryName(output)!);
        var saves = Path.Combine(source, "Saves");
        var directory = Path.Combine(saves, slot);
        var main = Path.Combine(directory, slot);
        var info = Path.Combine(directory, "SaveGameInfo");
        foreach (string path in new[] { saves, directory, main, info }) RejectLink(path);
        if (SaveImport.CheckExisting(main, info, playableOwner: false) != owner)
            throw new InvalidDataException("Original owner does not match the pinned owner.");
        // Export only the committed native pair. Never rotate backups, repair
        // metadata or create a new farm when reading the operator's source.
        string temp = output + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            WritePair(temp, main, info, slot);
            string hash;
            using (var input = File.OpenRead(temp)) hash = Convert.ToHexString(SHA256.HashData(input));
            File.Move(temp, output);
            Console.WriteLine($"EXPORTED sha256={hash}");
        }
        finally { File.Delete(temp); }
    }

    private static (string Slot, string SourceKey) RecoverLatest(HostOptions settings, string saves)
    {
        string source = settings.RecoverFrom!;
        using var offline = OpenOffline(source, out string slot, out string owner);
        var backups = new DirectoryInfo(Path.Combine(source, "Backups"));
        RejectLink(backups.FullName);
        foreach (var file in DayFiles(backups).OrderByDescending(f => f.LastWriteTimeUtc).ThenBy(f => f.Name))
        {
            try
            {
                var candidate = settings with { Import = file.FullName, RecoverFrom = null };
                var expected = new SaveImport.BackupPin(slot, owner, file.Name[4..68]);
                var installed = SaveImport.Install(candidate, saves, expected);
                Console.WriteLine($"RECOVERED sha256={expected.Hash}");
                return (installed, SaveImport.SourceKey(candidate));
            }
            catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException)
            {
                Console.Error.WriteLine($"RECOVERY_SKIPPED {file.Name} {ex.Message}");
            }
        }
        throw new InvalidDataException("No verified backup for the pinned farm and owner. Source state was not changed.");
    }

    private static IEnumerable<FileInfo> DayFiles(DirectoryInfo backups) => backups.EnumerateFiles("day-*.zip")
        .Where(f => f.Name.Length == 72 && f.Name[4..68].All(char.IsAsciiHexDigitUpper));

    internal static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Server save and backup directories must not be links.");
    }

    private static void VerifySlot(string slot)
    {
        int divider = slot.LastIndexOf('_');
        if (divider < 1 || !ulong.TryParse(slot.AsSpan(divider + 1), out _) ||
            slot != Path.GetFileName(slot) || slot.Contains('\\') || slot.Contains('/'))
            throw new InvalidDataException("Expected a farm folder named <farm>_<id>.");
    }

    private void CheckPin(string file, string? value)
    {
        string path = Path.Combine(root, file);
        if (File.Exists(path))
        {
            RejectLink(path);
            if (File.ReadAllText(path) != value)
                throw new InvalidDataException("Stored farm or owner has changed. Restore the saved world to a new state directory.");
            return;
        }
        if (value == null) return;
        string temp = path + "-" + Guid.NewGuid().ToString("N");
        File.WriteAllText(temp, value);
        File.Move(temp, path);
    }

    private static void WritePair(string path, string main, string info, string slot)
    {
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            archive.CreateEntryFromFile(main, slot + "/" + slot, CompressionLevel.Fastest);
            archive.CreateEntryFromFile(info, slot + "/SaveGameInfo", CompressionLevel.Fastest);
        }
        if (!Matches(path, main, info, slot)) throw new InvalidDataException("Backup verification failed.");
    }

    private static bool Matches(string path, string main, string info, string slot)
    {
        try
        {
            using var archive = ZipFile.OpenRead(path);
            if (archive.Entries.Count != 2) return false;
            foreach (string file in new[] { main, info })
            {
                var entry = archive.GetEntry(slot + "/" + Path.GetFileName(file));
                using var original = File.OpenRead(file);
                if (entry == null || entry.Length != original.Length) return false;
                using var stored = entry.Open();
                byte[] buffer = new byte[32768], copy = new byte[buffer.Length];
                int count;
                while ((count = original.Read(buffer)) > 0)
                {
                    stored.ReadExactly(copy, 0, count);
                    if (!buffer.AsSpan(0, count).SequenceEqual(copy.AsSpan(0, count))) return false;
                }
                if (stored.ReadByte() != -1) return false;
            }
            return true;
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException)
        {
            return false;
        }
    }

    // Only called when the native save has completed. Never serialize a second
    // world model or write a mid-day approximation over the original save.
    public void Snapshot()
    {
        var slot = FindSlot() ?? throw new InvalidDataException("Missing saved farm.");
        VerifySlot(slot);
        if (Slot != null && Slot != slot) throw new InvalidDataException("Saved farm name changed.");
        Slot = slot;
        var dir = Path.Combine(saves, slot);
        var main = Path.Combine(dir, slot);
        var info = Path.Combine(dir, "SaveGameInfo");
        RejectLink(dir);
        RejectLink(main);
        RejectLink(info);
        var owner = SaveImport.CheckExisting(main, info, playableOwner);
        CheckPin(".farm-slot", slot);
        CheckPin(".farm-owner", owner is "0" ? null : owner);
        var backups = Directory.CreateDirectory(Path.Combine(root, "Backups"));
        RejectLink(backups.FullName);
        using var stream = File.OpenRead(main);
        string hash = Convert.ToHexString(SHA256.HashData(stream));
        string final = Path.Combine(backups.FullName, $"day-{hash}.zip");
        bool exists = File.Exists(final);
        if (exists)
        {
            RejectLink(final);
            if (Matches(final, main, info, slot)) return;
        }
        string tmp = final + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            WritePair(tmp, main, info, slot);
            if (exists)
            {
                string quarantine = final + "." + Guid.NewGuid().ToString("N") + ".invalid";
                File.Replace(tmp, final, quarantine);
                Console.Error.WriteLine($"BACKUP_REPAIRED previous={Path.GetFileName(quarantine)}");
            }
            else File.Move(tmp, final);
        }
        finally { File.Delete(tmp); }
        Console.WriteLine($"BACKUP sha256={hash}");
        // Only rotate this writer's exact content-addressed files in its own directory.
        foreach (var old in DayFiles(backups).Where(f => f.FullName != final)
            .OrderByDescending(f => f.LastWriteTimeUtc).Skip(13))
            old.Delete();
    }

    public void Dispose() => lease.Dispose();
}
