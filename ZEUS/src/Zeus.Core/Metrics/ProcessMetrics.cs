using System.Diagnostics;

namespace Zeus.Core.Metrics;

public readonly record struct ProcessSample(double CpuPercent, long WorkingSetBytes, long ManagedHeapBytes, int ThreadCount);

/// <summary>
/// Real CPU/RAM usage of the ZEUS process. CPU% is computed from the delta of TotalProcessorTime
/// between two calls, normalised by logical processor count (0–100 for the whole machine).
/// </summary>
public sealed class ProcessMetrics
{
    private readonly Process _proc = Process.GetCurrentProcess();
    private TimeSpan _lastCpu;
    private long _lastTicks;

    public ProcessMetrics()
    {
        _lastCpu = _proc.TotalProcessorTime;
        _lastTicks = Stopwatch.GetTimestamp();
    }

    public ProcessSample Sample()
    {
        _proc.Refresh();
        var cpu = _proc.TotalProcessorTime;
        var now = Stopwatch.GetTimestamp();
        var wall = Stopwatch.GetElapsedTime(_lastTicks, now);
        double pct = wall.TotalMilliseconds <= 0 ? 0
            : (cpu - _lastCpu).TotalMilliseconds / (wall.TotalMilliseconds * Environment.ProcessorCount) * 100.0;
        _lastCpu = cpu; _lastTicks = now;
        return new ProcessSample(Math.Clamp(pct, 0, 100), _proc.WorkingSet64, GC.GetTotalMemory(false), _proc.Threads.Count);
    }
}
