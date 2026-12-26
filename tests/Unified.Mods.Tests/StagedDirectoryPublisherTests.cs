using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Unified.Mods;
using Xunit;

namespace Unified.Mods.Tests;

public sealed class StagedDirectoryPublisherTests
{
    [WindowsFact]
    public void WindowsSyncWaitsForDirectoryHandleReleaseAfterRealFailure()
    {
        using var fixture = new Fixture();
        using var held = fixture.HoldDirectory();
        Exception? failure = null;
        var worker = new Thread(() =>
        {
            try { StagedDirectoryPublisher.Move(fixture.Source, fixture.Destination); }
            catch (Exception error) { failure = error; }
        }) { IsBackground = true };
        using var observed = new MoveFailureObserver(worker.ManagedThreadId);
        worker.Start();
        try
        {
            Assert.True(SpinWait.SpinUntil(() => observed.Count > 0 || !worker.IsAlive, TimeSpan.FromSeconds(5)));
            Assert.True(observed.Count > 0, "The publisher must actually encounter the held Windows handle before it is released.");
            fixture.AssertUnpublished();
            held.Dispose();
            Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
            Assert.Null(failure);
            fixture.AssertPublished();
        }
        finally { held.Dispose(); worker.Join(TimeSpan.FromSeconds(5)); }
    }

    [WindowsFact]
    public async Task WindowsAsyncWaitsForChildHandleReleaseAfterRealFailure()
    {
        using var fixture = new Fixture();
        using var held = fixture.HoldChild();
        using var observed = new MoveFailureObserver(Environment.CurrentManagedThreadId);
        Task publish = StagedDirectoryPublisher.MoveAsync(fixture.Source, fixture.Destination);
        try
        {
            // The async method executes its real first move synchronously before the first delay.
            Assert.True(observed.Count > 0);
            Assert.False(publish.IsCompleted);
            fixture.AssertUnpublished();
            held.Dispose();
            await publish.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.AssertPublished();
        }
        finally
        {
            held.Dispose();
            try { await publish.WaitAsync(TimeSpan.FromSeconds(5)); } catch { }
        }
    }

    [WindowsFact]
    public void WindowsPersistentChildLockFailsWithinRetryWindow()
    {
        using var fixture = new Fixture();
        using var held = fixture.HoldChild();
        using var observed = new MoveFailureObserver(Environment.CurrentManagedThreadId);
        var clock = Stopwatch.StartNew();
        var error = Assert.Throws<IOException>(() => StagedDirectoryPublisher.Move(fixture.Source, fixture.Destination));
        clock.Stop();
        Assert.True(error.HResult is unchecked((int)0x80070005) or unchecked((int)0x80070020));
        Assert.True(observed.Count > 0);
        Assert.InRange(clock.Elapsed, TimeSpan.FromMilliseconds(950), TimeSpan.FromSeconds(5));
        Assert.Contains(nameof(StagedDirectoryPublisher), error.StackTrace ?? "");
        fixture.AssertUnpublished();
        held.Dispose();
        Directory.Move(fixture.Source, fixture.Destination);
        fixture.AssertPublished();
    }

    [WindowsFact]
    public async Task WindowsCancellationDuringActualChildLockDoesNotPublish()
    {
        using var fixture = new Fixture();
        using var held = fixture.HoldChild();
        using var canceled = new CancellationTokenSource();
        using var observed = new MoveFailureObserver(Environment.CurrentManagedThreadId);
        Task publish = StagedDirectoryPublisher.MoveAsync(fixture.Source, fixture.Destination, canceled.Token);
        try
        {
            Assert.True(observed.Count > 0);
            Assert.False(publish.IsCompleted);
            canceled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => publish);
            fixture.AssertUnpublished();
        }
        finally
        {
            canceled.Cancel(); held.Dispose();
            try { await publish.WaitAsync(TimeSpan.FromSeconds(5)); } catch { }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingDirectoryOrFileIsNeverOverwrittenOrRetried(bool file)
    {
        using var fixture = new Fixture();
        string sentinel;
        if (file) { sentinel = fixture.Destination; File.WriteAllText(sentinel, "existing target"); }
        else { Directory.CreateDirectory(fixture.Destination); sentinel = Path.Combine(fixture.Destination, "keep.txt"); File.WriteAllText(sentinel, "existing target"); }
        Task publish = StagedDirectoryPublisher.MoveAsync(fixture.Source, fixture.Destination);
        Assert.True(publish.IsCompleted); // No asynchronous retry delay for an occupied destination.
        await Assert.ThrowsAnyAsync<IOException>(() => publish);
        Assert.Equal("existing target", File.ReadAllText(sentinel));
        Assert.True(Directory.Exists(fixture.Source));
        Assert.Equal(Fixture.Payload, File.ReadAllBytes(Path.Combine(fixture.Source, "marker.txt")));
        Assert.ThrowsAny<IOException>(() => StagedDirectoryPublisher.Move(fixture.Source, fixture.Destination));
        Assert.Equal("existing target", File.ReadAllText(sentinel));
    }

    [Fact]
    public async Task UnrelatedArgumentOrMissingSourceErrorsHaveNoAsyncRetryDelay()
    {
        using var fixture = new Fixture();
        Task invalid = StagedDirectoryPublisher.MoveAsync("", fixture.Destination);
        Assert.True(invalid.IsCompleted);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => invalid);
        Task missing = StagedDirectoryPublisher.MoveAsync(Path.Combine(fixture.Root, "missing"), fixture.Destination);
        Assert.True(missing.IsCompleted);
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => missing);
        fixture.AssertUnpublished();
    }

    [Fact]
    public async Task UnlockedPreparedDirectoriesPublishThroughBothEntryPoints()
    {
        using var sync = new Fixture();
        StagedDirectoryPublisher.Move(sync.Source, sync.Destination); sync.AssertPublished();
        using var asyncFixture = new Fixture();
        await StagedDirectoryPublisher.MoveAsync(asyncFixture.Source, asyncFixture.Destination); asyncFixture.AssertPublished();
    }

    // Only observes an actual IOException thrown on this test's exact move thread.
    // No injected move/clock, production callback or friend API can fabricate a retry success.
    private sealed class MoveFailureObserver : IDisposable
    {
        private readonly int thread;
        private int count;
        public int Count => Volatile.Read(ref count);
        public MoveFailureObserver(int thread) { this.thread = thread; AppDomain.CurrentDomain.FirstChanceException += Observe; }
        private void Observe(object? sender, FirstChanceExceptionEventArgs args)
        {
            if (Environment.CurrentManagedThreadId == thread && args.Exception.GetType() == typeof(IOException)
                && args.Exception.HResult is unchecked((int)0x80070005) or unchecked((int)0x80070020))
                Interlocked.Increment(ref count);
        }
        public void Dispose() => AppDomain.CurrentDomain.FirstChanceException -= Observe;
    }

    private sealed class Fixture : IDisposable
    {
        internal static readonly byte[] Payload = Encoding.UTF8.GetBytes("owned staged-directory publication fixture");
        private readonly string parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.GetEnvironmentVariable("UNIFIED_TEST_OUTPUT_ROOT") ?? Path.GetTempPath()));
        public string Root { get; }
        public string Source => Path.Combine(Root, "stage");
        public string Destination => Path.Combine(Root, "published");
        public Fixture()
        {
            Root = Path.Combine(parent, "Unified.StagedDirectory.Tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Source); File.WriteAllBytes(Path.Combine(Source, "marker.txt"), Payload);
        }
        public FileStream HoldChild() => new(Path.Combine(Source, "marker.txt"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Write);
        public SafeFileHandle HoldDirectory()
        {
            var handle = CreateFile(Source, 0x80000000, 1 | 2, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            if (handle.IsInvalid) { int code = Marshal.GetLastWin32Error(); handle.Dispose(); throw new System.ComponentModel.Win32Exception(code); }
            return handle;
        }
        public void AssertUnpublished()
        {
            Assert.True(Directory.Exists(Source)); Assert.False(Directory.Exists(Destination)); Assert.False(File.Exists(Destination));
            Assert.Equal(Payload, File.ReadAllBytes(Path.Combine(Source, "marker.txt")));
        }
        public void AssertPublished()
        {
            Assert.False(Directory.Exists(Source)); Assert.True(Directory.Exists(Destination));
            Assert.Equal(Payload, File.ReadAllBytes(Path.Combine(Destination, "marker.txt")));
        }
        public void Dispose()
        {
            if (Path.GetDirectoryName(Path.GetFullPath(Root)) != parent || !Path.GetFileName(Root).StartsWith("Unified.StagedDirectory.Tests-", StringComparison.Ordinal))
                throw new IOException("Unexpected staged-directory fixture path.");
            Directory.Delete(Root, true);
        }
        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    }
}

internal sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() { if (!OperatingSystem.IsWindows()) Skip = "Requires actual Windows directory/file sharing semantics."; }
}
