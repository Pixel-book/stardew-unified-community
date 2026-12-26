using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Unified.Mods;
using Xunit;

namespace Unified.Mods.Tests;

public sealed class ModSyncTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "Unified.Mods.Tests-" + Guid.NewGuid().ToString("N"));

    public ModSyncTests() => Directory.CreateDirectory(root);

    [Fact]
    public void SignatureBindsExactBytesAndPinnedKey()
    {
        var privateKey = ManifestSigning.CreatePrivateKeyPem();
        var publicKey = ManifestSigning.ExportPublicKey(privateKey);
        var bytes = Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"mods\":[]}");
        var signature = ManifestSigning.Sign(bytes, privateKey);
        ManifestSigning.Verify(bytes, signature, publicKey, ManifestSigning.Fingerprint(publicKey));
        Assert.Throws<CryptographicException>(() => ManifestSigning.Verify([.. bytes, (byte)' '], signature, publicKey, ManifestSigning.Fingerprint(publicKey)));
        Assert.Throws<CryptographicException>(() => ManifestSigning.Verify(bytes, signature, publicKey, new string('0', 64)));
        Assert.Throws<CryptographicException>(() => ManifestSigning.Verify(bytes, signature, publicKey, "bad"));
    }

    [Fact]
    public void DependencyGraphRejectsCyclesMissingAndVersionConflict()
    {
        var dependency = Package("B");
        var consumer = Package("A") with { Dependencies = new Dictionary<string, string> { ["B"] = "1.0.0" } };
        Assert.Equal(["B", "A"], ManifestValidation.Validate(new(1, [consumer, dependency])).Select(p => p.Id));
        Assert.Throws<InvalidDataException>(() => ManifestValidation.Validate(new(1, [consumer])));
        Assert.Throws<InvalidDataException>(() => ManifestValidation.Validate(new(1, [consumer, dependency with { Version = "2.0.0" }])));
        Assert.Throws<InvalidDataException>(() => ManifestValidation.Validate(new(1, [consumer, dependency with { Dependencies = new Dictionary<string, string> { ["A"] = "1.0.0" } }])));
        Assert.Throws<InvalidDataException>(() => ManifestValidation.Validate(new(1, [dependency, Package("b")])));
    }

    [Theory]
    [InlineData("../a.zip")]
    [InlineData("/a.zip")]
    [InlineData("https://evil.example/a.zip")]
    [InlineData("%2e%2e/a.zip")]
    [InlineData("a\\b.zip")]
    [InlineData("a.zip?x=1")]
    [InlineData("a//b.zip")]
    public void RejectUnsafePackageUri(string path) =>
        Assert.Throws<InvalidDataException>(() => ManifestValidation.ValidatePackagePath(path));

    [Fact]
    public void RejectDuplicateJsonPropertiesAndUnsupportedPlatform()
    {
        Assert.Throws<InvalidDataException>(() => ManifestValidation.Parse(Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"schemaVersion\":1,\"mods\":[]}")));
        Assert.Throws<InvalidDataException>(() => ManifestValidation.Validate(new(1, [Package("A")]), "ios"));
    }

    [Fact]
    public async Task SyncInstallsAndFailurePreservesLastGeneration()
    {
        var fixture = Signed(Zip("manifest.json", "{\"Name\":\"Test\",\"UniqueID\":\"Test.Mod\",\"Version\":\"1.0.0\"}"));
        using var client = new ModSyncClient(fixture.Handler);
        var profile = Path.Combine(root, "profile");
        var result = await client.SyncAsync(new Uri("https://example.test/release/"), profile, "windows", fixture.Pin);
        Assert.True(result.RequiresRestart);
        Assert.Equal(result.ModsDirectory, ModSyncClient.GetCurrentModsDirectory(profile));
        Assert.True(File.Exists(Path.Combine(result.ModsDirectory, "Test.Mod", "manifest.json")));
        var originalPointer = await File.ReadAllTextAsync(Path.Combine(profile, "current.json"));
        fixture.Handler.Files["package.zip"][0] ^= 0xFF;
        await Assert.ThrowsAsync<InvalidDataException>(() => client.SyncAsync(new Uri("https://example.test/release/"), profile, "windows", fixture.Pin));
        Assert.Equal(originalPointer, await File.ReadAllTextAsync(Path.Combine(profile, "current.json")));
        Assert.Empty(Directory.EnumerateDirectories(profile, ".staging-*"));
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("..\\escape.txt")]
    [InlineData("C:/escape.txt")]
    [InlineData("/escape.txt")]
    [InlineData("a/../../escape.txt")]
    [InlineData("NUL.txt")]
    [InlineData("data/file.")]
    public async Task RejectZipTraversalEvenWhenSigned(string entry)
    {
        var fixture = Signed(Zip(entry, "bad"));
        using var client = new ModSyncClient(fixture.Handler);
        var profile = Path.Combine(root, "profile");
        await Assert.ThrowsAsync<InvalidDataException>(() => client.SyncAsync(new Uri("https://example.test/"), profile, "windows", fixture.Pin));
        Assert.False(File.Exists(Path.Combine(profile, "current.json")));
        Assert.False(File.Exists(Path.Combine(root, "escape.txt")));
    }

    [Fact]
    public async Task RejectZipSymlinksAndCompressionBombs()
    {
        using var bytes = new MemoryStream();
        using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("link");
            entry.ExternalAttributes = unchecked((int)0xA1FF0000);
            using var writer = new StreamWriter(entry.Open());
            writer.Write("../../outside");
        }
        foreach (var package in new[] { bytes.ToArray(), Zip("large.txt", new string('a', 100_000)) })
        {
            var fixture = Signed(package);
            using var client = new ModSyncClient(fixture.Handler);
            await Assert.ThrowsAsync<InvalidDataException>(() => client.SyncAsync(new Uri("https://example.test/"),
                Path.Combine(root, Guid.NewGuid().ToString("N")), "windows", fixture.Pin));
        }
    }

    [Fact]
    public async Task RejectDuplicateCasePathsAndFileDirectoryCollisions()
    {
        foreach (var names in new[] { new[] { "data.txt", "DATA.txt" }, new[] { "data", "data/child.txt" } })
        {
            using var bytes = new MemoryStream();
            using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
                foreach (var name in names)
                {
                    using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                    writer.Write("content");
                }
            var fixture = Signed(bytes.ToArray());
            using var client = new ModSyncClient(fixture.Handler);
            await Assert.ThrowsAsync<InvalidDataException>(() => client.SyncAsync(new Uri("https://example.test/"),
                Path.Combine(root, Guid.NewGuid().ToString("N")), "windows", fixture.Pin));
        }
    }

    [Fact]
    public async Task RejectSizeMismatchSignatureFailureAndUnsafeHttpBeforeInstallation()
    {
        var fixture = Signed(Zip("data.txt", "hello"));
        using var client = new ModSyncClient(fixture.Handler);
        await Assert.ThrowsAsync<ArgumentException>(() => client.SyncAsync(new Uri("http://example.test/"), root, "windows", fixture.Pin));
        await Assert.ThrowsAsync<ArgumentException>(() => client.SyncAsync(new Uri("http://localhost/"), root, "windows", fixture.Pin));
        fixture.Handler.Files["manifest.sig"][0] ^= 1;
        await Assert.ThrowsAsync<CryptographicException>(() => client.SyncAsync(new Uri("https://example.test/"), root, "windows", fixture.Pin));
        Assert.Empty(Directory.EnumerateFileSystemEntries(root));
    }

    [Fact]
    public async Task RejectHttpRedirectAndExistingGameDirectory()
    {
        var fixture = Signed(Zip("data.txt", "hello"));
        fixture.Handler.Redirect = true;
        using var client = new ModSyncClient(fixture.Handler);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.SyncAsync(new Uri("https://example.test/"), root, "windows", fixture.Pin));
        fixture.Handler.Redirect = false;
        await File.WriteAllTextAsync(Path.Combine(root, "Stardew Valley.dll"), "untouched");
        await Assert.ThrowsAsync<IOException>(() => client.SyncAsync(new Uri("https://example.test/"), root, "windows", fixture.Pin));
        Assert.Equal("untouched", await File.ReadAllTextAsync(Path.Combine(root, "Stardew Valley.dll")));
    }

    [Fact]
    public async Task PackageBuilderProducesHashAndPublisherWritesVerifiableBytes()
    {
        var source = Path.Combine(root, "source");
        Directory.CreateDirectory(source);
        await File.WriteAllTextAsync(Path.Combine(source, "manifest.json"), "{\"UniqueID\":\"Test.Mod\"}");
        var output = Path.Combine(root, "release");
        Directory.CreateDirectory(output);
        var zipPath = Path.Combine(output, "package.zip");
        var digest = await ModPackageBuilder.CreateZipAsync(source, zipPath);
        Assert.Equal(new FileInfo(zipPath).Length, digest.Size);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(zipPath))).ToLowerInvariant(), digest.Sha256);
        var privateKey = ManifestSigning.CreatePrivateKeyPem();
        var package = Package("Test.Mod") with { Size = digest.Size, Sha256 = digest.Sha256 };
        await ManifestSigning.WriteSignedManifestAsync(new(1, [package]), privateKey, output);
        var pub = await File.ReadAllBytesAsync(Path.Combine(output, "manifest.pub"));
        var manifestBytes = await File.ReadAllBytesAsync(Path.Combine(output, "manifest.json"));
        var signature = await File.ReadAllBytesAsync(Path.Combine(output, "manifest.sig"));
        ManifestSigning.Verify(manifestBytes, signature, pub, ManifestSigning.Fingerprint(pub));
        await Assert.ThrowsAsync<IOException>(() => ManifestSigning.WriteSignedManifestAsync(new(1, [package]), privateKey, output));
    }

    [Fact]
    public async Task PackageLimitsAreEnforcedBeforeDownload()
    {
        var fixture = Signed(Zip("data.txt", "hello"));
        using var client = new ModSyncClient(fixture.Handler);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.SyncAsync(new Uri("https://example.test/"), root,
            "windows", fixture.Pin, new ModSyncOptions { MaxPackageBytes = 1 }));
        Assert.Empty(Directory.EnumerateFileSystemEntries(root));
    }

    private static ModPackage Package(string id) => new(id, "1.0.0", new Dictionary<string, string>(),
        ["windows", "macos", "android"], id + ".zip", new string('0', 64), 1);

    private static byte[] Zip(string name, string content)
    {
        using var bytes = new MemoryStream();
        using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write(content);
        }
        return bytes.ToArray();
    }

    private static (MemoryHandler Handler, string Pin) Signed(byte[] packageBytes)
    {
        var key = ManifestSigning.CreatePrivateKeyPem();
        var publicKey = ManifestSigning.ExportPublicKey(key);
        var package = Package("Test.Mod") with
        {
            PackagePath = "package.zip", Size = packageBytes.LongLength,
            Sha256 = Convert.ToHexString(SHA256.HashData(packageBytes)).ToLowerInvariant()
        };
        var manifest = ManifestValidation.Serialize(new(1, [package]));
        return (new MemoryHandler(new Dictionary<string, byte[]>
        {
            ["manifest.json"] = manifest, ["manifest.pub"] = publicKey,
            ["manifest.sig"] = ManifestSigning.Sign(manifest, key), ["package.zip"] = packageBytes
        }), ManifestSigning.Fingerprint(publicKey));
    }

    private sealed class MemoryHandler(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = files;
        public bool Redirect { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.Segments.Last();
            var response = new HttpResponseMessage(Redirect ? HttpStatusCode.Redirect : HttpStatusCode.OK)
            { Content = new ByteArrayContent(Files[path]), RequestMessage = request };
            if (Redirect) response.Headers.Location = new Uri("https://evil.test/");
            return Task.FromResult(response);
        }
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
