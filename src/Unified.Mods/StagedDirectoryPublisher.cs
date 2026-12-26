using System.Diagnostics;

namespace Unified.Mods;

/// <summary>
/// Moves a prepared, unpublished directory without replacing a destination.
/// Only the reviewed Windows access/sharing failures get a short retry window.
/// This is not a save-store commit or a general filesystem retry policy.
/// </summary>
public static class StagedDirectoryPublisher
{
    private static readonly TimeSpan RetryWindow = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(40);

    public static void Move(string source, string destination)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try { Directory.Move(source, destination); return; }
            catch (IOException error) when (IsCandidate(error))
            {
                if (!CanRetry(source, destination, clock)) throw;
                Thread.Sleep(Delay(clock));
                if (!CanRetry(source, destination, clock)) throw;
            }
        }
    }

    public static async Task MoveAsync(string source, string destination, CancellationToken cancellationToken = default)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try { Directory.Move(source, destination); return; }
            catch (IOException error) when (IsCandidate(error))
            {
                if (!CanRetry(source, destination, clock)) throw;
                await Task.Delay(Delay(clock), cancellationToken).ConfigureAwait(false);
                if (!CanRetry(source, destination, clock)) throw;
            }
        }
    }

    private static bool IsCandidate(IOException error) => OperatingSystem.IsWindows()
        && error.GetType() == typeof(IOException)
        && error.HResult is unchecked((int)0x80070005) or unchecked((int)0x80070020);

    private static bool CanRetry(string source, string destination, Stopwatch clock) => Directory.Exists(source)
        && !Directory.Exists(destination) && !File.Exists(destination) && clock.Elapsed < RetryWindow;

    private static TimeSpan Delay(Stopwatch clock)
    {
        var remaining = RetryWindow - clock.Elapsed;
        return remaining <= TimeSpan.Zero ? TimeSpan.Zero : remaining < RetryInterval ? remaining : RetryInterval;
    }
}
