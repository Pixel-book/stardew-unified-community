using System.Text.Json;
using System.Text.RegularExpressions;

namespace Unified.Mods;

public static partial class ManifestValidation
{
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9_.-]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierPattern();

    public static byte[] Serialize(ModManifest manifest) => JsonSerializer.SerializeToUtf8Bytes(manifest, ManifestJson.Options);

    public static ModManifest Parse(ReadOnlyMemory<byte> bytes)
    {
        using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 32 });
        ManifestJson.RejectDuplicateProperties(document.RootElement);
        var manifest = document.RootElement.Deserialize<ModManifest>(ManifestJson.Options)
            ?? throw new InvalidDataException("The MOD manifest is null.");
        Validate(manifest);
        return manifest;
    }

    /// <summary>Returns dependencies before their consumers, using exact, case-sensitive version matches.</summary>
    public static IReadOnlyList<ModPackage> Validate(ModManifest manifest, string? platform = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (manifest.SchemaVersion != 1 || manifest.Mods is null || manifest.Mods.Count > 1000)
            throw new InvalidDataException("Unsupported manifest schema or MOD count.");
        Dictionary<string, ModPackage> packages = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> packagePaths = new(StringComparer.OrdinalIgnoreCase);
        foreach (var package in manifest.Mods)
        {
            if (package is null) throw new InvalidDataException("Null MOD entry.");
            ValidateIdentifier(package.Id);
            ValidateVersion(package.Version);
            if (!packages.TryAdd(package.Id, package))
                throw new InvalidDataException($"Duplicate or conflicting MOD: {package.Id}");
            ValidatePackagePath(package.PackagePath);
            if (!packagePaths.Add(package.PackagePath))
                throw new InvalidDataException($"Duplicate package path: {package.PackagePath}");
            if (package.Size < 1 || package.Sha256 is null || package.Sha256.Length != 64 ||
                !package.Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException($"Invalid size or SHA-256: {package.Id}");
            if (package.Dependencies is null || package.Platforms is null || package.Platforms.Count == 0 ||
                package.Platforms.Any(p => p is not ("windows" or "macos" or "linux" or "android" or "ios")))
                throw new InvalidDataException($"Invalid platform list or dependencies: {package.Id}");
            if (platform is not null && !package.Platforms.Contains(platform, StringComparer.Ordinal))
                throw new InvalidDataException($"MOD {package.Id} does not support {platform}.");
            HashSet<string> dependencyIds = new(StringComparer.OrdinalIgnoreCase);
            foreach (var dependency in package.Dependencies)
            {
                ValidateIdentifier(dependency.Key);
                ValidateVersion(dependency.Value);
                if (!dependencyIds.Add(dependency.Key))
                    throw new InvalidDataException($"Duplicate dependency in {package.Id}.");
            }
        }
        List<ModPackage> ordered = [];
        Dictionary<string, int> state = new(StringComparer.OrdinalIgnoreCase);
        foreach (var package in manifest.Mods) Visit(package);
        return ordered;

        void Visit(ModPackage package)
        {
            if (state.TryGetValue(package.Id, out var current))
            {
                if (current == 1) throw new InvalidDataException($"Dependency cycle at {package.Id}.");
                return;
            }
            state[package.Id] = 1;
            foreach (var dependency in package.Dependencies)
            {
                if (!packages.TryGetValue(dependency.Key, out var required))
                    throw new InvalidDataException($"Missing dependency {dependency.Key} for {package.Id}.");
                if (!string.Equals(required.Version, dependency.Value, StringComparison.Ordinal))
                    throw new InvalidDataException($"Version conflict: {package.Id} requires {dependency.Key} {dependency.Value}.");
                Visit(required);
            }
            state[package.Id] = 2;
            ordered.Add(package);
        }
    }

    public static void ValidateIdentifier(string? id)
    {
        if (id is null || !IdentifierPattern().IsMatch(id) || id.EndsWith('.') || IsDeviceName(id))
            throw new InvalidDataException("MOD IDs must be portable, non-reserved path components.");
    }

    private static bool IsDeviceName(string id)
    {
        var stem = id.Split('.')[0];
        return stem.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
            (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && stem[3] is >= '0' and <= '9');
    }

    private static void ValidateVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version) || version.Length > 128 || version.Any(char.IsControl))
            throw new InvalidDataException("MOD versions must be non-empty exact-version strings.");
    }

    public static void ValidatePackagePath(string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > 512 || path.StartsWith('/') ||
            !path.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or '/') ||
            path.Split('/').Any(s => s.Length == 0 || s is "." or "..") ||
            !path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Package paths must be relative, unescaped .zip URI paths without traversal.");
    }
}
