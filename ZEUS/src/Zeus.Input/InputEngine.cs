using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input.Devices;
using Zeus.Input.Pipeline;
using Zeus.Input.Windows;

namespace Zeus.Input;

public sealed record DeviceChangedMessage(DeviceInfo Device, DeviceChange Change);

/// <summary>
/// ZEUS Input Engine module ("zeus.input"). Owns the capture sources, the device registry and the processing pipeline.
/// Sources are Raw Input (keyboard/mouse) and XInput (Xbox-compatible controllers) on Windows; tests may inject others.
/// Key contents are never written to the log (privacy): only device and engine events are logged.
/// </summary>
public sealed class InputEngine : IZeusModule, IInputSink, IDisposable
{
    public const string ModuleId = "zeus.input";
    private readonly Func<IReadOnlyList<IInputSource>> _sourceFactory;
    private readonly List<IInputSource> _active = new();
    private ModuleContext? _ctx;
    private SourceLogger _log;
    private long _lastStageErrorLog;

    public string Id => ModuleId;
    public string DisplayName => "Input Engine";
    public IReadOnlyList<string> DependsOn => [];

    public InputPipeline Pipeline { get; }
    public DeviceRegistry Devices { get; } = new();
    public IReadOnlyList<string> ActiveSources => _active.Select(s => s.Name).ToList();

    /// <param name="sourceFactory">Overrides the default Windows sources (used by tests).</param>
    public InputEngine(Func<IReadOnlyList<IInputSource>>? sourceFactory = null, int queueCapacity = 8192)
    {
        _sourceFactory = sourceFactory ?? DefaultSources;
        Pipeline = new InputPipeline(queueCapacity);
    }

    private static IReadOnlyList<IInputSource> DefaultSources()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Input capture requires Windows 10/11.");
        return [new RawInputSource(), new XInputSource()];
    }

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _log = context.Logger.For("Input");
        Devices.Changed += OnRegistryChanged;
        Pipeline.StageFailed += OnStageFailed;
        Pipeline.Start();

        var sources = _sourceFactory();
        foreach (var s in sources)
        {
            try
            {
                s.Start(this);
                _active.Add(s);
                _log.Info($"Source '{s.Name}' started.");
            }
            catch (Exception ex)
            {
                // One backend failing (e.g. XInput DLL missing) must not take keyboard/mouse down.
                _log.Error($"Source '{s.Name}' failed to start.", ex);
                s.Dispose();
            }
        }
        if (_active.Count == 0)
        {
            Pipeline.Stop();
            throw new InvalidOperationException("No input source could be started.");
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        foreach (var s in _active)
        {
            try { s.Stop(); s.Dispose(); }
            catch (Exception ex) { _log.Warn($"Source '{s.Name}' did not stop cleanly.", ex); }
        }
        _active.Clear();
        Pipeline.Stop();
        Devices.Changed -= OnRegistryChanged;
        Pipeline.StageFailed -= OnStageFailed;
        _log.Info($"Stopped. Processed={Pipeline.Processed} Dropped={Pipeline.Dropped}.");
        return Task.CompletedTask;
    }

    // IInputSink — called from capture threads.
    public bool Post(in InputEvent e)
    {
        Devices.Touch(e.DeviceId, e.Timestamp);
        return Pipeline.Post(e);
    }

    public void OnDeviceChanged(DeviceInfo device, bool connected)
    {
        if (connected) Devices.Connect(device);
        else Devices.Disconnect(device.Id);
    }

    private void OnRegistryChanged(DeviceInfo d, DeviceChange c)
    {
        _log.Info($"{c}: {d.Kind} '{d.Name}' [{d.Source}]");
        _ctx?.Events.Publish(new DeviceChangedMessage(d, c));
    }

    private void OnStageFailed(IInputStage stage, Exception ex)
    {
        // Rate-limit: at most one log line per second from the hot path.
        long now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _lastStageErrorLog) < 1000) return;
        Interlocked.Exchange(ref _lastStageErrorLog, now);
        _log.Error($"Stage {stage.GetType().Name} threw (total errors: {Pipeline.StageErrors}).", ex);
    }

    public void Dispose() => Pipeline.Dispose();
}
