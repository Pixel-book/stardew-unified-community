using System.IO.Compression;
using System.Security.Cryptography;

namespace Unified.Mods;

public sealed record PackageDigest(string Sha256, long Size);

public static class ModPackageBuilder
{
    /// <summary>Extract an explicitly selected ZIP into a new private staging directory using the sync limits.</summary>
    public static Task<long> ExtractForImportAsync(string archivePath,string destination,CancellationToken cancel)
    {
        if (Directory.Exists(destination) || File.Exists(destination)) throw new IOException("Import requires an empty staging location.");
        return PackageFiles.ExtractAsync(archivePath,destination,new ModSyncOptions(),256L * 1024 * 1024,cancel);
    }

    /// <summary>Pack one MOD's contents, with manifest.json at its root, into a new ZIP outside the source directory.</summary>
    public static async Task<PackageDigest> CreateZipAsync(string sourceDirectory, string outputZip,
        CancellationToken cancellationToken = default)
    {
        var source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceDirectory));
        var destination = Path.GetFullPath(outputZip);
        if (destination.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The output ZIP must be outside the source MOD directory.");
        PackageFiles.RejectLink(source);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            81920, FileOptions.Asynchronous);
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in EnumerateFiles(source).Order(StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(source, file).Replace('\\', '/');
                PackageFiles.ValidateEntryName(relative);
                var entry = zip.CreateEntry(relative, CompressionLevel.Optimal);
                // ZIP transport timestamps must not change the digest of unchanged contents.
                entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                await using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read,
                    81920, FileOptions.Asynchronous);
                await using var encoded = entry.Open();
                await input.CopyToAsync(encoded, cancellationToken);
            }
        }
        await output.FlushAsync(cancellationToken);
        output.Flush(flushToDisk: true);
        output.Position = 0;
        return new PackageDigest(Convert.ToHexString(await SHA256.HashDataAsync(output, cancellationToken)).ToLowerInvariant(), output.Length);
    }

    private static IEnumerable<string> EnumerateFiles(string directory)
    {
        foreach (var path in Directory.EnumerateFileSystemEntries(directory))
        {
            PackageFiles.RejectLink(path);
            if (Directory.Exists(path))
            {
                foreach (var child in EnumerateFiles(path)) yield return child;
            }
            else yield return path;
        }
    }
}

internal static class PackageFiles
{
    internal static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException($"Links and reparse points are not allowed: {Path.GetFileName(path)}");
    }

    internal static string ValidateEntryName(string name)
    {
        if (name.Length == 0 || name.Length > 512 || name.StartsWith('/') || name.Contains('\\'))
            throw new InvalidDataException("ZIP entry has an unsafe path.");
        var trimmed = name.EndsWith('/') ? name[..^1] : name;
        foreach (var part in trimmed.Split('/'))
        {
            if (string.IsNullOrEmpty(part) || part is "." or ".." || part.EndsWith(' ') || part.EndsWith('.') ||
                part.Any(c => char.IsControl(c) || c is ':' or '*' or '?' or '"' or '<' or '>' or '|'))
                throw new InvalidDataException("ZIP entry has an unsafe path component.");
            // Reuse portable-name restrictions for Windows device names, without restricting Unicode filenames.
            var stem = part.Split('.')[0].ToUpperInvariant();
            if (stem is "CON" or "PRN" or "AUX" or "NUL" ||
                (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsAsciiDigit(stem[3])))
                throw new InvalidDataException("ZIP entry names a reserved device.");
        }
        return trimmed;
    }

    internal static async Task<long> ExtractAsync(string archivePath, string destination, ModSyncOptions options,
        long remainingTotalBytes, CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        if (archive.Entries.Count == 0 || archive.Entries.Count > options.MaxFilesPerPackage)
            throw new InvalidDataException("ZIP entry count is outside configured limits.");
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        Dictionary<string, bool> paths = new(StringComparer.OrdinalIgnoreCase);
        long declaredTotal = 0;
        foreach (var entry in archive.Entries)
        {
            var relative = ValidateEntryName(entry.FullName);
            bool directory = entry.FullName.EndsWith('/');
            int unixType = (entry.ExternalAttributes >> 16) & 0xF000;
            if (unixType is not (0 or 0x8000 or 0x4000) ||
                (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
                (unixType == 0x4000 && !directory) || (unixType == 0x8000 && directory))
                throw new InvalidDataException("ZIP links, device entries and inconsistent entry types are forbidden.");
            if (!paths.TryAdd(relative, directory))
                throw new InvalidDataException("ZIP contains duplicate paths (including case-only collisions).");
            if (directory && entry.Length != 0)
                throw new InvalidDataException("ZIP directory entries may not contain data.");
            try { declaredTotal = checked(declaredTotal + entry.Length); }
            catch (OverflowException) { throw new InvalidDataException("ZIP uncompressed size overflow."); }
            if (declaredTotal > options.MaxExtractedPackageBytes || declaredTotal > remainingTotalBytes ||
                (double)entry.Length / Math.Max(1, entry.CompressedLength) > options.MaxCompressionRatio)
                throw new InvalidDataException("ZIP exceeds extraction or compression ratio limits.");
            var full = Path.GetFullPath(Path.Combine(destination, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("ZIP entry leaves its MOD directory.");
        }
        foreach (var path in paths.Keys)
        {
            var parent = path;
            while ((parent = parent.Contains('/') ? parent[..parent.LastIndexOf('/')] : "").Length > 0)
                if (paths.TryGetValue(parent, out bool isDirectory) && !isDirectory)
                    throw new InvalidDataException("ZIP path is both a file and a directory.");
        }
        Directory.CreateDirectory(destination);
        long actualTotal = 0;
        byte[] buffer = new byte[81920];
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var full = Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar));
            if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(full); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await using var output = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                buffer.Length, FileOptions.Asynchronous);
            await using var input = entry.Open();
            long fileTotal = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) != 0)
            {
                fileTotal = checked(fileTotal + read);
                actualTotal = checked(actualTotal + read);
                if (fileTotal > entry.Length || actualTotal > declaredTotal || actualTotal > remainingTotalBytes)
                    throw new InvalidDataException("ZIP expanded beyond declared limits.");
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }
            if (fileTotal != entry.Length) throw new InvalidDataException("Truncated ZIP entry.");
            await output.FlushAsync(cancellationToken);
            output.Flush(flushToDisk: true);
        }
        return actualTotal;
    }
}
