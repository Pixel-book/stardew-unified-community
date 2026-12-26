using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unified.Mods;

public sealed record ModManifest(int SchemaVersion, IReadOnlyList<ModPackage> Mods);

public sealed record ModPackage(
    string Id,
    string Version,
    IReadOnlyDictionary<string, string> Dependencies,
    IReadOnlyList<string> Platforms,
    string PackagePath,
    string Sha256,
    long Size);

public sealed record ModSyncOptions
{
    /// <summary>Explicitly permit HTTP for loopback development only. Remote servers always require HTTPS.</summary>
    public bool AllowHttpLoopback { get; init; }
    public string? ExpectedManifestSha256 { get; init; }
    public string? PackageCacheDirectory { get; init; }
    public int MaxManifestBytes { get; init; } = 1024 * 1024;
    public long MaxPackageBytes { get; init; } = 256L * 1024 * 1024;
    public long MaxTotalDownloadBytes { get; init; } = 1024L * 1024 * 1024;
    public long MaxExtractedPackageBytes { get; init; } = 512L * 1024 * 1024;
    public long MaxTotalExtractedBytes { get; init; } = 1024L * 1024 * 1024;
    public int MaxFilesPerPackage { get; init; } = 10_000;
    public double MaxCompressionRatio { get; init; } = 200;

    internal void Validate()
    {
        if (MaxManifestBytes < 1 || MaxPackageBytes < 1 || MaxTotalDownloadBytes < 1 ||
            MaxExtractedPackageBytes < 1 || MaxTotalExtractedBytes < 1 || MaxFilesPerPackage < 1 ||
            !double.IsFinite(MaxCompressionRatio) || MaxCompressionRatio < 1)
            throw new ArgumentOutOfRangeException(nameof(ModSyncOptions), "Package limits must be positive and finite.");
    }
}

public sealed record ModSyncResult(
    string Generation,
    string ModsDirectory,
    string ManifestSha256,
    string PublicKeySha256,
    IReadOnlyList<string> InstalledMods,
    bool RequiresRestart);

public sealed record ProfilePointer(string Generation, string ManifestSha256, string Platform);

internal static class ManifestJson
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 32,
        WriteIndented = true
    };

    internal static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException($"Duplicate JSON property: {property.Name}");
                RejectDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                RejectDuplicateProperties(child);
        }
    }
}
