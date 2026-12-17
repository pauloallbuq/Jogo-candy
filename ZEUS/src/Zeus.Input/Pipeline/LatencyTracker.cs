using System.Diagnostics;

namespace Zeus.Input.Pipeline;

public readonly record struct LatencyStats(long Count, double MeanUs, double P50Us, double P95Us, double P99Us, double MaxUs)
{
    public static readonly LatencyStats Empty = new(0, 0, 0, 0, 0, 0);
}

/// <summary>
/// Histogram of internal latency (capture timestamp → end of processing) with 1 µs buckets up to 4095 µs
/// plus an overflow bucket. Single writer (pipeline thread), any number of readers.
/// Percentiles are bucket-accurate (±1 µs) below 4 ms; values above are reported via Max.
/// </summary>
public sealed class LatencyTracker
{
    public const int Buckets = 4096;
    private readonly long[] _counts = new long[Buckets + 1];
    private long _total, _sumUs, _maxUs;

    public void RecordTicks(long ticks)
    {
        long us = ticks <= 0 ? 0 : ticks * 1_000_000 / Stopwatch.Frequency;
        RecordMicroseconds(us);
    }

    public void RecordMicroseconds(long us)
    {
        if (us < 0) us = 0;
        Interlocked.Increment(ref _counts[us < Buckets ? us : Buckets]);
        Interlocked.Increment(ref _total);
        Interlocked.Add(ref _sumUs, us);
        long max;
        while (us > (max = Volatile.Read(ref _maxUs)) && Interlocked.CompareExchange(ref _maxUs, us, max) != max) { }
    }

    public Histogram Capture()
    {
        var copy = new long[_counts.Length];
        for (int i = 0; i < copy.Length; i++) copy[i] = Volatile.Read(ref _counts[i]);
        return new Histogram(copy, Volatile.Read(ref _sumUs), Volatile.Read(ref _maxUs));
    }

    public LatencyStats GetStats() => Capture().ToStats();

    /// <summary>Immutable copy; subtract two captures to get statistics for an interval.</summary>
    public sealed class Histogram(long[] counts, long sumUs, long maxUs)
    {
        internal long[] Counts { get; } = counts;
        public long SumUs { get; } = sumUs;
        public long MaxUs { get; } = maxUs;

        public LatencyStats Since(Histogram earlier)
        {
            var d = new long[Counts.Length];
            long maxBucket = 0;
            for (int i = 0; i < d.Length; i++) { d[i] = Counts[i] - earlier.Counts[i]; if (d[i] > 0) maxBucket = i; }
            // Interval max: highest non-empty bucket (overflow bucket uses the global max).
            long max = maxBucket >= Buckets ? MaxUs : maxBucket;
            return Compute(d, SumUs - earlier.SumUs, max);
        }

        public LatencyStats ToStats() => Compute(Counts, SumUs, MaxUs);

        private static LatencyStats Compute(long[] c, long sum, long max)
        {
            long n = 0;
            foreach (var x in c) n += x;
            if (n == 0) return LatencyStats.Empty;
            return new LatencyStats(n, (double)sum / n, Pct(c, n, 0.50, max), Pct(c, n, 0.95, max), Pct(c, n, 0.99, max), max);
        }

        private static double Pct(long[] c, long n, double p, long max)
        {
            long rank = (long)Math.Ceiling(p * n), acc = 0;
            for (int i = 0; i < c.Length; i++)
            {
                acc += c[i];
                if (acc >= rank) return i >= Buckets ? max : i;
            }
            return max;
        }
    }
}
