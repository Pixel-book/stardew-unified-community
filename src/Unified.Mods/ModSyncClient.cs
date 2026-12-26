using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace Unified.Mods;

/// <summary>Fetches trusted code packages into isolated profiles. This is not a code sandbox.</summary>
public sealed class ModSyncClient : IDisposable
{
    private readonly HttpClient http;

    /// <param name="handler">Optional test transport. Production uses an owned handler with redirects disabled.</param>
    public ModSyncClient(HttpMessageHandler? handler = null) : this(handler, false) { }

    public ModSyncClient(bool direct) : this(null, direct) { }

    private ModSyncClient(HttpMessageHandler? handler, bool direct)
    {
        http = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = !direct,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            MaxResponseHeadersLength = 32
        }) { Timeout = TimeSpan.FromMinutes(2) };
    }

    public async Task<ModSyncResult> SyncAsync(Uri serverBaseUri, string profileDirectory,
        string platform, string pinnedPublicKeySha256, ModSyncOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new ModSyncOptions();
        options.Validate();
        if (platform is not ("windows" or "macos" or "linux" or "android" or "ios"))
            throw new ArgumentException("Unknown client platform.", nameof(platform));
        ValidateServer(serverBaseUri, options);
        var manifestBytes = await GetBytesAsync(new Uri(serverBaseUri, "manifest.json"), options.MaxManifestBytes, cancellationToken);
        var publicKey = await GetBytesAsync(new Uri(serverBaseUri, "manifest.pub"), 4096, cancellationToken);
        var signature = await GetBytesAsync(new Uri(serverBaseUri, "manifest.sig"), 128, cancellationToken);
        ManifestSigning.Verify(manifestBytes, signature, publicKey, pinnedPublicKeySha256);
        if (options.ExpectedManifestSha256 is { } expected &&
            !Convert.ToHexString(SHA256.HashData(manifestBytes)).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("服务器签名清单与要求的版本不符。");
        var manifest = ManifestValidation.Parse(manifestBytes);
        var packages = ManifestValidation.Validate(manifest, platform);
        long declaredDownload = 0;
        foreach (var package in packages)
        {
            if (package.Size > options.MaxPackageBytes || package.Size > options.MaxTotalDownloadBytes - declaredDownload)
                throw new InvalidDataException("MOD downloads exceed configured limits.");
            declaredDownload += package.Size;
        }

        var root = Path.GetFullPath(profileDirectory);
        Directory.CreateDirectory(root);
        PackageFiles.RejectLink(root);
        var marker = Path.Combine(root, ".unified-profile");
        if (!File.Exists(marker))
        {
            if (Directory.EnumerateFileSystemEntries(root).Any())
                throw new IOException("Select an empty profile directory; never use the game installation directory.");
            await File.WriteAllTextAsync(marker, "Unified MOD profile v1\n", cancellationToken);
        }
        PackageFiles.RejectLink(marker);
        var lockPath = Path.Combine(root, ".sync.lock");
        if (File.Exists(lockPath)) PackageFiles.RejectLink(lockPath);
        await using var syncLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var generations = Path.Combine(root, "generations");
        Directory.CreateDirectory(generations);
        PackageFiles.RejectLink(generations);
        var generation = Guid.NewGuid().ToString("N");
        // A generation has no authority until current.json selects it. Write its unique
        // directory in place: Windows refuses to rename a populated directory while
        // an otherwise harmless reader holds any child without FILE_SHARE_DELETE.
        var stage = Path.Combine(generations, generation);
        if (File.Exists(stage) || Directory.Exists(stage)) throw new IOException("The new MOD generation already exists.");
        Directory.CreateDirectory(stage);
        PackageFiles.RejectLink(stage);
        var pointerTemporary = Path.Combine(root, ".current-" + generation + ".tmp");
        bool selected = false;
        Exception? primaryFailure = null;
        try
        {
            var downloads = Path.Combine(stage, ".downloads");
            Directory.CreateDirectory(downloads);
            var mods = Path.Combine(stage, "Mods");
            Directory.CreateDirectory(mods);
            long extracted = 0;
            foreach (var package in packages)
            {
                var download = Path.Combine(downloads, package.Id + ".zip");
                await FetchPackageAsync(new Uri(serverBaseUri, package.PackagePath), download, package, options.PackageCacheDirectory, cancellationToken);
                extracted += await PackageFiles.ExtractAsync(download, Path.Combine(mods, package.Id), options,
                    options.MaxTotalExtractedBytes - extracted, cancellationToken);
                File.Delete(download);
            }
            Directory.Delete(downloads);
            await WriteGenerationMetadataAsync(Path.Combine(stage, "manifest.json"), manifestBytes, cancellationToken);
            await WriteGenerationMetadataAsync(Path.Combine(stage, "manifest.pub"), publicKey, cancellationToken);
            await WriteGenerationMetadataAsync(Path.Combine(stage, "manifest.sig"), signature, cancellationToken);
            var manifestHash = Convert.ToHexString(SHA256.HashData(manifestBytes)).ToLowerInvariant();
            var pointer = new ProfilePointer(generation, manifestHash, platform);
            // All signed bytes are verified before atomically replacing the sole commit pointer.
            await using (var file = new FileStream(pointerTemporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(file, pointer, ManifestJson.Options, cancellationToken);
                await file.FlushAsync(cancellationToken);
                file.Flush(flushToDisk: true);
            }
            cancellationToken.ThrowIfCancellationRequested();
            var current = Path.Combine(root, "current.json");
            if (File.Exists(current)) PackageFiles.RejectLink(current);
            File.Move(pointerTemporary, current, overwrite: true);
            selected = true;
            return new ModSyncResult(generation, Path.Combine(stage, "Mods"), manifestHash,
                ManifestSigning.Fingerprint(publicKey), packages.Select(p => p.Id).ToArray(), RequiresRestart: true);
        }
        catch (Exception error) { primaryFailure = error; throw; }
        finally
        {
            // Cleanup must not hide the original rejection/cancellation, or delete a
            // generation whose pointer commit has already succeeded.
            if (!selected) CleanupUnselected(stage, generations, generation, primaryFailure);
            try { if (File.Exists(pointerTemporary)) File.Delete(pointerTemporary); }
            catch (Exception cleanup) when (primaryFailure != null && cleanup is IOException or UnauthorizedAccessException)
            { primaryFailure.Data["Unified.Mods.PointerCleanupFailure"] = cleanup; }
        }
    }

    private static async Task WriteGenerationMetadataAsync(string path, byte[] bytes, CancellationToken cancellationToken)
    {
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            4096, FileOptions.Asynchronous | FileOptions.WriteThrough);
        await output.WriteAsync(bytes, cancellationToken);
        await output.FlushAsync(cancellationToken);
        output.Flush(flushToDisk: true);
    }

    private static void CleanupUnselected(string directory, string generations, string generation, Exception? primaryFailure)
    {
        if (Path.GetDirectoryName(Path.GetFullPath(directory)) != Path.GetFullPath(generations) || Path.GetFileName(directory) != generation)
            throw new InvalidOperationException("Refusing to clean a directory outside this MOD generation.");
        try
        {
            if (!Directory.Exists(directory)) return;
            PackageFiles.RejectLink(directory);
            Directory.Delete(directory, recursive: true);
        }
        catch (Exception cleanup) when (primaryFailure != null && cleanup is IOException or UnauthorizedAccessException)
        { primaryFailure.Data["Unified.Mods.GenerationCleanupFailure"] = cleanup; }
    }

    public static string GetCurrentModsDirectory(string profileDirectory)
    {
        var root = Path.GetFullPath(profileDirectory);
        PackageFiles.RejectLink(root);
        var path = Path.Combine(root, "current.json");
        PackageFiles.RejectLink(path);
        var pointer = JsonSerializer.Deserialize<ProfilePointer>(File.ReadAllBytes(path), ManifestJson.Options)
            ?? throw new InvalidDataException("Empty profile pointer.");
        if (!Guid.TryParseExact(pointer.Generation, "N", out _) || pointer.ManifestSha256 is null ||
            pointer.ManifestSha256.Length != 64 || !pointer.ManifestSha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("Invalid profile pointer.");
        var generations = Path.Combine(root, "generations");
        PackageFiles.RejectLink(generations);
        var directory = Path.Combine(generations, pointer.Generation);
        PackageFiles.RejectLink(directory);
        var manifest = Path.Combine(directory, "manifest.json");
        PackageFiles.RejectLink(manifest);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(manifest))),
            pointer.ManifestSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Installed profile manifest has changed.");
        var mods = Path.Combine(directory, "Mods");
        PackageFiles.RejectLink(mods);
        if (!Directory.Exists(mods)) throw new InvalidDataException("Missing MOD generation.");
        return mods;
    }

    private static void ValidateServer(Uri uri, ModSyncOptions options)
    {
        if (!uri.IsAbsoluteUri || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            !uri.AbsolutePath.EndsWith('/') ||
            (uri.Scheme != Uri.UriSchemeHttps && !(options.AllowHttpLoopback && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
            throw new ArgumentException("Server URL must be an HTTPS release directory ending in '/'; HTTP is loopback opt-in only.");
    }

    private async Task<byte[]> GetBytesAsync(Uri uri, int limit, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        EnsureResponse(response, uri);
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Manifest response exceeds limits.");
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        using MemoryStream output = new();
        byte[] buffer = new byte[8192];
        int count;
        while ((count = await input.ReadAsync(buffer, cancellationToken)) != 0)
        {
            if (output.Length > limit - count) throw new InvalidDataException("Manifest response exceeds limits.");
            output.Write(buffer, 0, count);
        }
        return output.ToArray();
    }

    private async Task DownloadAsync(Uri uri, string path, ModPackage package, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        EnsureResponse(response, uri);
        if (response.Content.Headers.ContentLength is long length && length != package.Size)
            throw new InvalidDataException($"Package length differs from signed manifest: {package.Id}");
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            81920, FileOptions.Asynchronous);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[81920];
        long total = 0;
        int count;
        while ((count = await input.ReadAsync(buffer, cancellationToken)) != 0)
        {
            if (total > package.Size - count) throw new InvalidDataException($"Package exceeds signed size: {package.Id}");
            total += count;
            hash.AppendData(buffer, 0, count);
            await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
        }
        if (total != package.Size || !CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), Convert.FromHexString(package.Sha256)))
            throw new InvalidDataException($"Package size or SHA-256 mismatch: {package.Id}");
    }

    private async Task FetchPackageAsync(Uri uri, string destination, ModPackage package, string? directory, CancellationToken token)
    {
        if (directory == null)
        {
            await DownloadAsync(uri, destination, package, token);
            return;
        }
        Directory.CreateDirectory(directory);
        PackageFiles.RejectLink(directory);
        var path = Path.Combine(directory, package.Sha256.ToLowerInvariant() + ".zip");
        if (File.Exists(path))
        {
            PackageFiles.RejectLink(path);
            if (new FileInfo(path).Length == package.Size)
            {
                File.Copy(path, destination);
                await using (var input = File.OpenRead(destination))
                {
                    if (CryptographicOperations.FixedTimeEquals(await SHA256.HashDataAsync(input, token),
                        Convert.FromHexString(package.Sha256))) return;
                }
                File.Delete(destination);
            }
        }
        await DownloadAsync(uri, destination, package, token);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.Copy(destination, temp); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static void EnsureResponse(HttpResponseMessage response, Uri requestedUri)
    {
        if (response.RequestMessage?.RequestUri is Uri actual && actual != requestedUri)
            throw new HttpRequestException("Redirected MOD requests are forbidden.");
        if ((int)response.StatusCode is >= 300 and < 400)
            throw new HttpRequestException("Redirected MOD requests are forbidden.");
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentEncoding.Count != 0)
            throw new InvalidDataException("HTTP content encoding is unsupported for signed MOD bytes.");
    }

    public void Dispose() => http.Dispose();
}
