using System.Diagnostics;
using System.Security.Cryptography;

namespace HarmanPCTools.Services;

public sealed record BenchmarkResult(double HashMiBPerSecond, double CopyMiBPerSecond, DateTimeOffset CompletedAt);

public static class BenchmarkService
{
    // Small, bounded tests: one worker, 8 MiB buffers, no disk writes, no system tuning.
    // Results are local observations; do not compare with unlike tests or use as health scores.
    public static BenchmarkResult Run(CancellationToken cancellation, IProgress<string>? progress = null, TimeSpan? duration = null)
    {
        var interval = duration ?? TimeSpan.FromSeconds(2);
        if (interval <= TimeSpan.Zero || interval > TimeSpan.FromSeconds(3)) throw new ArgumentOutOfRangeException(nameof(duration));
        const int bytes = 8 * 1024 * 1024;
        var source = new byte[bytes];
        var destination = new byte[bytes];
        RandomNumberGenerator.Fill(source);
        cancellation.ThrowIfCancellationRequested();
        progress?.Report("CPU • SHA-256 throughput");
        _ = SHA256.HashData(source);
        long hashCount = 0;
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < interval)
        {
            cancellation.ThrowIfCancellationRequested();
            _ = SHA256.HashData(source);
            hashCount++;
        }
        double hashRate = hashCount * 8d / stopwatch.Elapsed.TotalSeconds;
        cancellation.ThrowIfCancellationRequested();
        progress?.Report("Memory • buffer copy throughput");
        // Copy alternating buffers so the result is observable, not an optimized-away loop.
        Buffer.BlockCopy(source, 0, destination, 0, bytes);
        long copyCount = 0;
        stopwatch.Restart();
        while (stopwatch.Elapsed < interval)
        {
            cancellation.ThrowIfCancellationRequested();
            Buffer.BlockCopy(source, 0, destination, 0, bytes);
            (source, destination) = (destination, source);
            copyCount++;
        }
        double copyRate = copyCount * 8d / stopwatch.Elapsed.TotalSeconds;
        GC.KeepAlive(source);
        GC.KeepAlive(destination);
        return new(hashRate, copyRate, DateTimeOffset.Now);
    }
}
