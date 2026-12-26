using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Unified.Mods;
using Xunit;

namespace Unified.Mods.Tests;

// Real filesystem handles and signed transport fixtures. Payloads are plain text,
// not substitute SMAPI/game assemblies, and these tests execute no MOD code.
public sealed class GenerationCommitTests
{
    [Fact]
    public async Task WindowsChildReadHandleBlocksOldDirectoryRenameButNotVerifiedPointerCommit()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        FileStream? held = null; int? renameError = null;
        fixture.Handler.BeforeSecondPackage = () =>
        {
            string generation = Directory.EnumerateDirectories(fixture.Generations).Single();
            held = new FileStream(Path.Combine(generation, "Mods", "Test.First", "data.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);
            var error = Assert.Throws<IOException>(() => Directory.Move(generation, Path.Combine(fixture.Root, "old-rename-target")));
            renameError = error.HResult & 0xFFFF;
            Assert.True(renameError is 5 or 32, "Expected a real Windows access/sharing failure, got " + error.HResult);
            Assert.False(File.Exists(fixture.Pointer));
        };
        try
        {
            var installed = await fixture.Sync();
            Assert.NotNull(renameError); Assert.NotNull(held);
            Assert.Equal(installed.ModsDirectory, ModSyncClient.GetCurrentModsDirectory(fixture.Profile));
            fixture.AssertExactPayloads(installed.ModsDirectory);
            Assert.Equal(1, fixture.Handler.SecondDownloads);
            Console.WriteLine("Observed real locked-directory rename Win32 error=" + renameError + "; verified current-pointer publication succeeded with the same read handle still open.");
        }
        finally { held?.Dispose(); }
    }

    [Fact]
    public async Task ExistingPointerIsNotPublishedUntilBothSignedPackagesHaveBeenVerified()
    {
        using var fixture = new Fixture();
        var old = await fixture.Sync(); byte[] oldPointer = File.ReadAllBytes(fixture.Pointer);
        fixture.Handler.BeforeSecondPackage = () =>
        {
            Assert.Equal(oldPointer, File.ReadAllBytes(fixture.Pointer));
            Assert.Equal(old.ModsDirectory, ModSyncClient.GetCurrentModsDirectory(fixture.Profile));
        };
        var installed = await fixture.Sync();
        Assert.NotEqual(old.Generation, installed.Generation);
        Assert.Equal(installed.ModsDirectory, ModSyncClient.GetCurrentModsDirectory(fixture.Profile));
        fixture.AssertExactPayloads(installed.ModsDirectory); fixture.AssertExactPayloads(old.ModsDirectory);
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("size")]
    [InlineData("hash")]
    [InlineData("zip")]
    [InlineData("cancel")]
    public async Task RejectedOrCanceledGenerationNeverReplacesThePreviousPointer(string failure)
    {
        using var fixture = new Fixture();
        var old = await fixture.Sync(); byte[] oldPointer = File.ReadAllBytes(fixture.Pointer);
        using var canceled = new CancellationTokenSource();
        if (failure == "signature") fixture.Handler.Files["manifest.sig"][0] ^= 1;
        if (failure == "size") fixture.Handler.Files["second.zip"] = [.. fixture.Handler.Files["second.zip"], 1];
        if (failure == "hash") fixture.Handler.Files["second.zip"][0] ^= 1;
        if (failure == "zip") fixture.ReplaceSecondWithTraversal();
        if (failure == "cancel") fixture.Handler.BeforeSecondPackage = () => canceled.Cancel();
        var rejection = await Record.ExceptionAsync(() => fixture.Sync(canceled.Token));
        Assert.NotNull(rejection);
        if (failure == "signature") Assert.IsType<CryptographicException>(rejection);
        else if (failure == "cancel") Assert.IsAssignableFrom<OperationCanceledException>(rejection);
        else Assert.IsType<InvalidDataException>(rejection);
        Assert.Equal(oldPointer, File.ReadAllBytes(fixture.Pointer));
        Assert.Equal(old.ModsDirectory, ModSyncClient.GetCurrentModsDirectory(fixture.Profile));
        fixture.AssertExactPayloads(old.ModsDirectory);
        Assert.Single(Directory.EnumerateDirectories(fixture.Generations));
        Assert.Empty(Directory.EnumerateFiles(fixture.Profile, ".current-*.tmp"));
    }

    [Fact]
    public async Task WindowsLockedPointerRejectsPublicationWithoutSelectingOrDeletingTheOldGeneration()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var old = await fixture.Sync(); byte[] oldPointer = File.ReadAllBytes(fixture.Pointer);
        using (var pointerReader = new FileStream(fixture.Pointer, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var error = await Record.ExceptionAsync(() => fixture.Sync());
            Assert.True(error is IOException or UnauthorizedAccessException);
            Assert.True((error!.HResult & 0xFFFF) is 5 or 32);
            Assert.Equal(oldPointer, File.ReadAllBytes(fixture.Pointer));
            Assert.Equal(old.ModsDirectory, ModSyncClient.GetCurrentModsDirectory(fixture.Profile));
            fixture.AssertExactPayloads(old.ModsDirectory);
            Assert.Single(Directory.EnumerateDirectories(fixture.Generations));
            Assert.Empty(Directory.EnumerateFiles(fixture.Profile, ".current-*.tmp"));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WindowsFailedCleanupPreservesThePrimaryHashRejectionOrCancellationAndOldPointer(bool cancel)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var fixture = new Fixture();
        var old = await fixture.Sync(); byte[] oldPointer = File.ReadAllBytes(fixture.Pointer);
        FileStream? held = null; using var canceled = new CancellationTokenSource();
        fixture.Handler.BeforeSecondPackage = () =>
        {
            string candidate = Directory.EnumerateDirectories(fixture.Generations).Single(path => Path.GetFileName(path) != old.Generation);
            held = new FileStream(Path.Combine(candidate, "Mods", "Test.First", "data.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);
            if (cancel) canceled.Cancel();
        };
        if (!cancel) fixture.Handler.Files["second.zip"][0] ^= 1;
        try
        {
            var error = await Record.ExceptionAsync(() => fixture.Sync(canceled.Token));
            Assert.NotNull(error);
            if (cancel) Assert.IsAssignableFrom<OperationCanceledException>(error);
            else Assert.IsType<InvalidDataException>(error);
            Assert.True(error.Data["Unified.Mods.GenerationCleanupFailure"] is IOException or UnauthorizedAccessException);
            Assert.Equal(oldPointer, File.ReadAllBytes(fixture.Pointer));
            Assert.Equal(old.ModsDirectory, ModSyncClient.GetCurrentModsDirectory(fixture.Profile));
            fixture.AssertExactPayloads(old.ModsDirectory);
            Assert.Equal(2, Directory.EnumerateDirectories(fixture.Generations).Count());
        }
        finally { held?.Dispose(); }
    }

    sealed class Fixture : IDisposable
    {
        readonly string parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.GetEnvironmentVariable("UNIFIED_TEST_OUTPUT_ROOT") ?? Path.GetTempPath()));
        readonly string key = ManifestSigning.CreatePrivateKeyPem();
        readonly byte[] first = Encoding.UTF8.GetBytes("first verified text payload\n");
        readonly byte[] second = Encoding.UTF8.GetBytes("second verified text payload\n");
        readonly ModSyncClient client;
        public string Root { get; }
        public string Profile => Path.Combine(Root, "profile");
        public string Generations => Path.Combine(Profile, "generations");
        public string Pointer => Path.Combine(Profile, "current.json");
        public Handler Handler { get; }
        public Fixture()
        {
            Root = Path.Combine(parent, "Unified.Generation.Tests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Root);
            Handler = new(new Dictionary<string, byte[]> { ["first.zip"] = Zip("data.txt", first), ["second.zip"] = Zip("data.txt", second) });
            Sign(); client = new(Handler);
        }
        void Sign()
        {
            ModPackage Package(string id, string name, IReadOnlyDictionary<string, string> dependencies) => new(id, "1.0.0", dependencies,
                ["windows"], name, Convert.ToHexString(SHA256.HashData(Handler.Files[name])).ToLowerInvariant(), Handler.Files[name].LongLength);
            byte[] manifest = ManifestValidation.Serialize(new(1,
                [Package("Test.First", "first.zip", new Dictionary<string, string>()),
                 Package("Test.Second", "second.zip", new Dictionary<string, string> { ["Test.First"] = "1.0.0" })]));
            Handler.Files["manifest.json"] = manifest; Handler.Files["manifest.pub"] = ManifestSigning.ExportPublicKey(key);
            Handler.Files["manifest.sig"] = ManifestSigning.Sign(manifest, key);
        }
        public Task<ModSyncResult> Sync(CancellationToken cancellation = default) => client.SyncAsync(new("https://fixture.invalid/release/"),
            Profile, "windows", ManifestSigning.Fingerprint(Handler.Files["manifest.pub"]), cancellationToken: cancellation);
        public void ReplaceSecondWithTraversal() { Handler.Files["second.zip"] = Zip("../outside.txt", second); Sign(); }
        public void AssertExactPayloads(string mods)
        {
            foreach (var (id, bytes) in new[] { ("Test.First", first), ("Test.Second", second) })
            {
                byte[] actual = File.ReadAllBytes(Path.Combine(mods, id, "data.txt"));
                Assert.Equal(bytes, actual); Assert.Equal(SHA256.HashData(bytes), SHA256.HashData(actual));
            }
        }
        static byte[] Zip(string name, byte[] data)
        {
            using var bytes = new MemoryStream();
            using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
            using (var output = zip.CreateEntry(name).Open()) output.Write(data);
            return bytes.ToArray();
        }
        public void Dispose()
        {
            client.Dispose();
            if (Path.GetDirectoryName(Path.GetFullPath(Root)) != parent || !Path.GetFileName(Root).StartsWith("Unified.Generation.Tests-", StringComparison.Ordinal))
                throw new IOException("Unexpected generation fixture path.");
            Directory.Delete(Root, true);
        }
    }

    sealed class Handler(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = files;
        public Action? BeforeSecondPackage { get; set; }
        public int SecondDownloads { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string name = request.RequestUri!.Segments.Last();
            if (name == "second.zip") { SecondDownloads++; BeforeSecondPackage?.Invoke(); }
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new ByteArrayContent(Files[name]) });
        }
    }
}
