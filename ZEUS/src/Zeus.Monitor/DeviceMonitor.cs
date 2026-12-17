using System.Globalization;
using System.Text;
using Zeus.Controller;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input;
using Zeus.Input.Devices;
using Zeus.Input.Pipeline;

namespace Zeus.Monitor;

public enum AlertLevel { Info, Warning, Error }
public sealed record MonitorAlert(DateTimeOffset Time, AlertLevel Level, string Source, string Message);
public sealed record DeviceRate(string DeviceId, string Name, DeviceKind Kind, bool Connected, double EventsPerSecond, double PeakPerSecond, long Total, TimeSpan? SinceLastEvent);
public sealed record MonitorSample(DateTimeOffset Time, LatencyStats Latency, double EventsPerSecond, IReadOnlyList<DeviceRate> Devices, ControllerStats? Controller);

public sealed class MonitorSettings
{
    /// <summary>Alert when the internal p99 latency of the last second exceeds this (µs).</summary>
    public double LatencyP99AlertUs { get; set; } = 2000;
}

/// <summary>
/// Device Monitor ("zeus.monitor"): once per second it measures events/s per device, the internal latency of that second
/// (capture → end of pipeline), and the virtual controller's stats; keeps 10 minutes of history and raises alerts for
/// disconnects, latency spikes, controller pauses and faults. Everything shown is measured, nothing is estimated.
/// </summary>
public sealed class DeviceMonitor : IZeusModule, IDisposable
{
    public const string ModuleId = "zeus.monitor";
    private const int HistorySeconds = 600;

    private readonly InputEngine _input;
    private readonly VirtualControllerEngine? _controller;
    private readonly Func<DeviceInfo, string>? _names;
    private readonly object _gate = new();
    private readonly Queue<MonitorSample> _history = new();
    private readonly Queue<MonitorAlert> _alerts = new();
    private readonly Dictionary<string, (long Count, double Peak)> _last = new();
    private LatencyTracker.Histogram? _prevHist;
    private long _prevTicks;
    private Timer? _timer;
    private IDisposable? _sub;
    private SourceLogger _log;
    private OutputState _lastControllerState;
    private DateTimeOffset _lastLatencyAlert;

    public MonitorSettings Settings { get; } = new();
    public string Id => ModuleId;
    public string DisplayName => "Device Monitor";
    public IReadOnlyList<string> DependsOn => [InputEngine.ModuleId];

    public event Action<MonitorSample>? Sampled;
    public event Action<MonitorAlert>? Alert;

    public DeviceMonitor(InputEngine input, VirtualControllerEngine? controller = null, Func<DeviceInfo, string>? displayName = null)
    {
        _input = input;
        _controller = controller;
        _names = displayName;
    }

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _log = context.Logger.For("Monitor");
        _sub = context.Events.Subscribe<DeviceChangedMessage>(m =>
        {
            var lvl = m.Change == DeviceChange.Disconnected ? AlertLevel.Warning : AlertLevel.Info;
            Raise(lvl, m.Device.Kind.ToString(), $"{m.Device.Name} ({m.Device.Id}): {m.Change switch
            {
                DeviceChange.Connected => "conectado",
                DeviceChange.Reconnected => "reconectado",
                _ => "desconectado",
            }}");
        });
        _prevHist = _input.Pipeline.Latency.Capture();
        _prevTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        _timer = new Timer(_ => Tick(), null, 1000, 1000);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        _sub?.Dispose();
        _sub = null;
    }

    /// <summary>Takes one sample now (the timer calls this every second; public for tests).</summary>
    public MonitorSample Tick()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        MonitorSample sample;
        lock (_gate)
        {
            double secs = Math.Max(1e-3, (now - _prevTicks) / (double)System.Diagnostics.Stopwatch.Frequency);
            _prevTicks = now;
            var hist = _input.Pipeline.Latency.Capture();
            var lat = _prevHist is null ? hist.ToStats() : hist.Since(_prevHist);
            _prevHist = hist;

            var devices = new List<DeviceRate>();
            double total = 0;
            foreach (var d in _input.Devices.Snapshot())
            {
                _last.TryGetValue(d.Info.Id, out var prev);
                double rate = Math.Max(0, d.EventCount - prev.Count) / secs;
                double peak = Math.Max(prev.Peak, rate);
                _last[d.Info.Id] = (d.EventCount, peak);
                total += rate;
                devices.Add(new DeviceRate(d.Info.Id, _names?.Invoke(d.Info) ?? d.Info.Name, d.Info.Kind, d.Connected, rate, peak, d.EventCount, d.SinceLastEvent));
            }

            ControllerStats? cs = _controller?.Stats();
            sample = new MonitorSample(DateTimeOffset.Now, lat, total, devices, cs);
            _history.Enqueue(sample);
            while (_history.Count > HistorySeconds) _history.Dequeue();

            if (lat.Count > 0 && lat.P99Us > Settings.LatencyP99AlertUs && DateTimeOffset.Now - _lastLatencyAlert > TimeSpan.FromSeconds(30))
            {
                _lastLatencyAlert = DateTimeOffset.Now;
                RaiseLocked(AlertLevel.Warning, "Latência", $"p99 interna {lat.P99Us:0} µs no último segundo (limite {Settings.LatencyP99AlertUs:0} µs).");
            }
            if (cs is not null)
            {
                if (cs.State != _lastControllerState)
                {
                    if (cs.State == OutputState.Faulted) RaiseLocked(AlertLevel.Error, "Controle virtual", "Desligado por falhas de envio ao driver: " + _controller!.LastError);
                    else if (cs.State == OutputState.Paused) RaiseLocked(AlertLevel.Info, "Controle virtual", $"Pausado: {cs.PausedBy} em primeiro plano.");
                    _lastControllerState = cs.State;
                }
            }
        }
        Sampled?.Invoke(sample);
        return sample;
    }

    public IReadOnlyList<MonitorSample> History { get { lock (_gate) return _history.ToList(); } }
    public IReadOnlyList<MonitorAlert> Alerts { get { lock (_gate) return _alerts.Reverse().ToList(); } }

    public void ClearAlerts() { lock (_gate) _alerts.Clear(); }

    private void Raise(AlertLevel level, string source, string message)
    {
        lock (_gate) RaiseLocked(level, source, message);
    }

    private void RaiseLocked(AlertLevel level, string source, string message)
    {
        var a = new MonitorAlert(DateTimeOffset.Now, level, source, message);
        _alerts.Enqueue(a);
        while (_alerts.Count > 500) _alerts.Dequeue();
        if (level == AlertLevel.Info) _log.Info($"[{source}] {message}"); else _log.Warn($"[{source}] {message}");
        ThreadPool.QueueUserWorkItem(_ => Alert?.Invoke(a));
    }

    /// <summary>History as CSV (one row per second).</summary>
    public string ExportCsv()
    {
        var sb = new StringBuilder("time,events_per_s,latency_count,latency_p50_us,latency_p99_us,latency_max_us,controller_state,controller_hz,controller_jitter_p99_us\n");
        foreach (var s in History)
        {
            var c = s.Controller;
            sb.AppendLine(string.Join(',',
                s.Time.ToString("O", CultureInfo.InvariantCulture),
                s.EventsPerSecond.ToString("0.#", CultureInfo.InvariantCulture),
                s.Latency.Count.ToString(CultureInfo.InvariantCulture),
                s.Latency.P50Us.ToString("0", CultureInfo.InvariantCulture),
                s.Latency.P99Us.ToString("0", CultureInfo.InvariantCulture),
                s.Latency.MaxUs.ToString("0", CultureInfo.InvariantCulture),
                c?.State.ToString() ?? "",
                c?.AchievedHz.ToString("0.#", CultureInfo.InvariantCulture) ?? "",
                c?.Jitter.P99Us.ToString("0", CultureInfo.InvariantCulture) ?? ""));
        }
        return sb.ToString();
    }
}
