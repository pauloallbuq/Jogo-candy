using Zeus.Core.Configuration;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input;
using Zeus.Input.Pipeline;
using Zeus.Input.State;
using Zeus.Input.Translation;

namespace Zeus.Calibration;

public enum StickSide { Left, Right }

/// <summary>Saved calibration for one device (config/calibration.json).</summary>
public sealed class DeviceCalibration
{
    public string DeviceId { get; set; } = "";
    public StickCalibration? LeftStick { get; set; }
    public StickCalibration? RightStick { get; set; }
    public TriggerCalibration? LeftTrigger { get; set; }
    public TriggerCalibration? RightTrigger { get; set; }
    public DpiResult? MouseDpi { get; set; }
    public PollingResult? Polling { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CalibrationStore
{
    public int SchemaVersion { get; set; } = 1;
    public List<DeviceCalibration> Devices { get; set; } = new();
}

/// <summary>
/// Input Calibration Engine ("zeus.calibration"). Measures real devices: stick centre/noise/range, trigger range, mouse DPI
/// and mouse report rate. It only READS input (a pass-through pipeline stage) and never generates input.
/// It deliberately has no recoil/aim compensation of any kind.
/// </summary>
public sealed class CalibrationEngine : IZeusModule, IInputStage, IDisposable
{
    public const string ModuleId = "zeus.calibration";
    private readonly InputEngine _input;
    private readonly GamepadStateTracker _pads = new();
    private readonly object _gate = new();
    private CalibrationStore _store = new();
    private string? _file;
    private SourceLogger _log;
    private Timer? _sampler;

    // Active session (at most one).
    private string? _device;
    private StickSide _side;
    private StickCalibrator? _stick;
    private TriggerCalibrator? _trigger;
    private MouseDpiCalibrator? _dpi;
    private PollingRateMeter? _polling;

    public string Id => ModuleId;
    public string DisplayName => "Input Calibration Engine";
    public IReadOnlyList<string> DependsOn => [InputEngine.ModuleId];

    public CalibrationEngine(InputEngine input) => _input = input;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _log = context.Logger.For("Calibration");
        _file = Path.Combine(context.Paths.Config, "calibration.json");
        _store = JsonFileStore.Load<CalibrationStore>(_file) ?? new CalibrationStore();
        _input.Pipeline.AddStage(this);
        _log.Info($"{_store.Devices.Count} calibração(ões) salva(s).");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        Cancel();
        _input.Pipeline.RemoveStage(this);
        return Task.CompletedTask;
    }

    // ---------- pipeline (input thread) ----------
    public bool Process(ref InputEvent e)
    {
        _pads.Process(ref e);
        var device = _device;
        if (device is null || !string.Equals(device, e.DeviceId, StringComparison.OrdinalIgnoreCase)) return true;
        if (e.Kind == InputEventKind.MouseMove)
        {
            _dpi?.Add(e.X);
            _polling?.Add(e.Timestamp);
        }
        return true;
    }

    // ---------- sessions ----------
    public bool Active => _device is not null;
    public string? ActiveDevice => _device;
    public StickCalibrator? Stick => _stick;
    public TriggerCalibrator? Trigger => _trigger;
    public MouseDpiCalibrator? Dpi => _dpi;
    public PollingRateMeter? Polling => _polling;

    /// <summary>Starts a stick calibration on a gamepad. Samples are taken every 10 ms from the latest state.</summary>
    public StickCalibrator BeginStick(string deviceId, StickSide side)
    {
        lock (_gate)
        {
            Reset(deviceId);
            _side = side;
            _stick = new StickCalibrator();
            StartSampler();
            return _stick;
        }
    }

    public TriggerCalibrator BeginTrigger(string deviceId, StickSide side)
    {
        lock (_gate)
        {
            Reset(deviceId);
            _side = side;
            _trigger = new TriggerCalibrator();
            StartSampler();
            return _trigger;
        }
    }

    public MouseDpiCalibrator BeginDpi(string mouseId)
    {
        lock (_gate)
        {
            Reset(mouseId);
            _dpi = new MouseDpiCalibrator();
            return _dpi;
        }
    }

    public PollingRateMeter BeginPolling(string mouseId)
    {
        lock (_gate)
        {
            Reset(mouseId);
            _polling = new PollingRateMeter();
            return _polling;
        }
    }

    public void Cancel()
    {
        lock (_gate) Reset(null);
    }

    private void Reset(string? device)
    {
        _sampler?.Dispose();
        _sampler = null;
        _stick = null; _trigger = null; _dpi = null; _polling = null;
        _device = device;
    }

    private void StartSampler() => _sampler = new Timer(_ => SamplePad(), null, 0, 10);

    /// <summary>Takes one sample of the active gamepad (also called by tests).</summary>
    public void SamplePad()
    {
        string? device;
        StickCalibrator? stick;
        TriggerCalibrator? trigger;
        lock (_gate) { device = _device; stick = _stick; trigger = _trigger; }
        if (device is null || (stick is null && trigger is null)) return;
        if (!_pads.TryGet(device, out var s))
        {
            if (!_input.Devices.IsConnected(device)) return;
            s = default; // connected but every value still at rest (XInput reports only changes)
        }
        lock (_gate)
        {
            if (!ReferenceEquals(stick, _stick) || !ReferenceEquals(trigger, _trigger)) return;
            if (stick is not null)
            {
                var (x, y) = _side == StickSide.Left ? (s.LeftX, s.LeftY) : (s.RightX, s.RightY);
                stick.Add(XInputTranslator.NormalizeThumb(x), XInputTranslator.NormalizeThumb(y));
            }
            trigger?.Add(XInputTranslator.NormalizeTrigger(_side == StickSide.Left ? s.LeftTrigger : s.RightTrigger));
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> under the same lock as the gamepad sampler, so a view can read progress or change the
    /// phase of the active stick/trigger session without racing with samples taken on the timer thread.
    /// </summary>
    public T Sync<T>(Func<T> action)
    {
        lock (_gate) return action();
    }

    /// <summary>Latest raw state of a gamepad (for live views).</summary>
    public bool TryGetPad(string deviceId, out GamepadState state) => _pads.TryGet(deviceId, out state);

    // ---------- results ----------
    public DeviceCalibration? Get(string deviceId)
    {
        lock (_gate) return _store.Devices.FirstOrDefault(d => string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyList<DeviceCalibration> All
    {
        get { lock (_gate) return _store.Devices.ToList(); }
    }

    /// <summary>Saves a result for a device (atomic write of calibration.json).</summary>
    public void Save(string deviceId, Action<DeviceCalibration> change)
    {
        lock (_gate)
        {
            var d = _store.Devices.FirstOrDefault(x => string.Equals(x.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            if (d is null) { d = new DeviceCalibration { DeviceId = deviceId }; _store.Devices.Add(d); }
            change(d);
            d.UpdatedAt = DateTimeOffset.Now;
            if (_file is not null) JsonFileStore.Save(_file, _store);
        }
        _log.Info($"Calibração salva para {deviceId}.");
        Saved?.Invoke(deviceId);
    }

    public void Forget(string deviceId)
    {
        lock (_gate)
        {
            _store.Devices.RemoveAll(x => string.Equals(x.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            if (_file is not null) JsonFileStore.Save(_file, _store);
        }
        Saved?.Invoke(deviceId);
    }

    /// <summary>Raised after a device's calibration changes.</summary>
    public event Action<string>? Saved;

    public void Dispose() => Cancel();
}
