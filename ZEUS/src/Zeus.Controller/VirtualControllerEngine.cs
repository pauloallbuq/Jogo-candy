using System.Diagnostics;
using System.Runtime.InteropServices;
using Zeus.Calibration;
using Zeus.Core.Configuration;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input;
using Zeus.Input.Pipeline;
using Zeus.Input.State;
using Zeus.Input.Translation;
using Zeus.KeyboardMouse;
using Zeus.Sensitivity;

namespace Zeus.Controller;

[Flags]
public enum ControllerSource
{
    None = 0,
    /// <summary>Keyboard &amp; Mouse Engine bindings.</summary>
    KeyboardMouse = 1,
    /// <summary>A physical XInput controller, with calibration and response curves applied.</summary>
    Physical = 2,
    Both = KeyboardMouse | Physical,
}

public sealed class ControllerSettings
{
    public int SchemaVersion { get; set; } = 1;
    public ControllerSource Source { get; set; } = ControllerSource.KeyboardMouse;
    /// <summary>Physical controller used with <see cref="ControllerSource.Physical"/> (e.g. "xinput:0").</summary>
    public string? PhysicalDeviceId { get; set; }
    /// <summary>Output reports per second: 125, 250, 500 or 1000.</summary>
    public int RateHz { get; set; } = 500;
    /// <summary>Extra executables (without .exe) where the output is paused.</summary>
    public List<string> BlockedProcesses { get; set; } = new();

    public void Validate()
    {
        if (RateHz is not (125 or 250 or 500 or 1000)) throw new ArgumentException("Taxa deve ser 125, 250, 500 ou 1000 Hz.");
        if (Source == ControllerSource.None) throw new ArgumentException("Escolha ao menos uma origem.");
        if (Source.HasFlag(ControllerSource.Physical) && string.IsNullOrWhiteSpace(PhysicalDeviceId))
            throw new ArgumentException("Escolha o controle físico.");
    }
}

public enum OutputState { Off, Running, Paused, Faulted }

public sealed record ControllerStats(
    OutputState State, string? PausedBy, long Reports, long Errors, double AchievedHz,
    LatencyStats Jitter, LatencyStats BuildTime, GamepadState LastFrame);

/// <summary>
/// Virtual Controller Engine ("zeus.controller"). Optional: starts OFF and only produces output after the user enables it.
/// A dedicated thread builds a frame at a fixed rate from the chosen sources (KB&amp;M bindings and/or a physical controller
/// with calibration and response curves), and submits it to the virtual pad. While a blocked game is in the foreground the
/// pad receives a neutral state. Timing is measured, not assumed: achieved rate, jitter and frame build time.
/// </summary>
public sealed class VirtualControllerEngine : IZeusModule, IDisposable
{
    public const string ModuleId = "zeus.controller";
    private const int MaxConsecutiveErrors = 50;

    private readonly InputEngine _input;
    private readonly KbmEngine _kbm;
    private readonly SensitivityEngine _sensitivity;
    private readonly CalibrationEngine _calibration;
    private readonly IVirtualPadFactory _factory;
    private readonly IForegroundProcess _foreground;
    private readonly GamepadStateTracker _pads = new();
    private readonly object _gate = new();
    private readonly LatencyTracker _jitter = new(), _build = new();

    private ControllerSettings _settings = new();
    private string? _file;
    private SourceLogger _log;
    private Thread? _thread;
    private volatile bool _run;
    private IVirtualPad? _pad;
    private volatile OutputState _state = OutputState.Off;
    private volatile string? _pausedBy;
    private long _reports, _errors, _startTicks;
    private GamepadState _last;

    public string Id => ModuleId;
    public string DisplayName => "Virtual Controller Engine";
    public IReadOnlyList<string> DependsOn => [InputEngine.ModuleId, KbmEngine.ModuleId, SensitivityEngine.ModuleId, CalibrationEngine.ModuleId];

    public GameGuard Guard { get; } = new();
    public DriverStatus Driver { get; private set; } = new(DriverState.Unsupported, "Ainda não verificado.");
    public ControllerSettings Settings { get { lock (_gate) return _settings; } }
    public OutputState State => _state;
    public string? LastError { get; private set; }

    /// <summary>Raised (on any thread) when the state changes.</summary>
    public event Action<OutputState>? StateChanged;

    public VirtualControllerEngine(InputEngine input, KbmEngine kbm, SensitivityEngine sensitivity, CalibrationEngine calibration,
                                   IVirtualPadFactory? factory = null, IForegroundProcess? foreground = null)
    {
        _input = input;
        _kbm = kbm;
        _sensitivity = sensitivity;
        _calibration = calibration;
        _factory = factory ?? DefaultFactory();
        _foreground = foreground ?? (OperatingSystem.IsWindows() ? new WindowsForegroundProcess() : new NoForegroundProcess());
    }

    private static IVirtualPadFactory DefaultFactory() => OperatingSystem.IsWindows()
        ? new ViGEmPadFactory()
        : new UnavailablePadFactory(new DriverStatus(DriverState.Unsupported, "O controle virtual exige Windows 10/11."));

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _log = context.Logger.For("Controller");
        _file = Path.Combine(context.Paths.Config, "controller.json");
        var loaded = JsonFileStore.Load<ControllerSettings>(_file);
        if (loaded is not null)
        {
            // Kept even if incomplete (e.g. no physical controller chosen yet): Enable() validates before any output.
            if (loaded.RateHz is not (125 or 250 or 500 or 1000)) loaded.RateHz = 500;
            loaded.BlockedProcesses ??= new();
            _settings = loaded;
        }
        Guard.SetCustom(_settings.BlockedProcesses);
        _input.Pipeline.AddStage(_pads);
        _kbm.OutputToggleRequested += OnToggleKey;
        Driver = _factory.Probe();
        _log.Info($"Driver: {Driver.State} — {Driver.Message} Saída desligada até ser ativada.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        _kbm.OutputToggleRequested -= OnToggleKey;
        Disable();
        _input.Pipeline.RemoveStage(_pads);
        return Task.CompletedTask;
    }

    /// <summary>Validates, applies and saves (config/controller.json). Takes effect on the next tick.</summary>
    public void Apply(ControllerSettings settings)
    {
        settings.Validate();
        settings.BlockedProcesses = settings.BlockedProcesses.Select(GameGuard.Normalize).Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        lock (_gate) _settings = settings;
        Guard.SetCustom(settings.BlockedProcesses);
        if (_file is not null) JsonFileStore.Save(_file, settings);
    }

    public DriverStatus RefreshDriver() => Driver = _factory.Probe();

    private void OnToggleKey() => ThreadPool.QueueUserWorkItem(_ =>
    {
        try
        {
            if (_state == OutputState.Off || _state == OutputState.Faulted) Enable();
            else Disable();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _log.Warn("Tecla de ativação: " + ex.Message);
        }
    });

    /// <summary>Connects the virtual pad and starts the output loop. Throws <see cref="InvalidOperationException"/> with a readable reason.</summary>
    public void Enable()
    {
        lock (_gate)
        {
            if (_run) return;
            _settings.Validate();
            Driver = _factory.Probe();
            if (!Driver.Available) throw new InvalidOperationException(Driver.Message);
            try { _pad = _factory.Create(); }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LastError = ex.Message;
                throw new InvalidOperationException("Não foi possível criar o controle virtual: " + ex.Message, ex);
            }
            Interlocked.Exchange(ref _reports, 0);
            Interlocked.Exchange(ref _errors, 0);
            _startTicks = Stopwatch.GetTimestamp();
            LastError = null;
            _run = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "ZEUS.VirtualController", Priority = ThreadPriority.Highest };
            _thread.Start();
        }
        _log.Info($"Controle virtual ativado ({_pad?.Name}, {_settings.RateHz} Hz, origem {_settings.Source}).");
        SetState(OutputState.Running);
    }

    public void Disable()
    {
        Thread? t;
        lock (_gate)
        {
            if (!_run && _pad is null) return;
            _run = false;
            t = _thread;
            _thread = null;
        }
        t?.Join(2000);
        lock (_gate)
        {
            try { _pad?.Submit(default); } catch (Exception ex) when (ex is not OutOfMemoryException) { }
            _pad?.Dispose();
            _pad = null;
        }
        _pausedBy = null;
        _log.Info("Controle virtual desativado.");
        if (_state != OutputState.Faulted) SetState(OutputState.Off);
    }

    private void SetState(OutputState s)
    {
        if (_state == s) return;
        _state = s;
        StateChanged?.Invoke(s);
    }

    // ---------- output thread ----------
    private void Loop()
    {
        bool timerRaised = OperatingSystem.IsWindows() && TimeBeginPeriod(1) == 0;
        try
        {
            long freq = Stopwatch.Frequency;
            long prev = Stopwatch.GetTimestamp();
            long next = prev;
            long lastGuardCheck = 0;
            int consecutiveErrors = 0;
            while (_run)
            {
                int rate;
                lock (_gate) rate = _settings.RateHz;
                long period = freq / rate;
                next += period;
                WaitUntil(next);
                long now = Stopwatch.GetTimestamp();
                if (now - next > period * 4) next = now; // fell far behind (system stall): resynchronise instead of bursting
                double dt = (now - prev) / (double)freq;
                _jitter.RecordMicroseconds(Math.Abs((now - prev) - period) * 1_000_000 / freq);
                prev = now;

                if (now - lastGuardCheck > freq / 4)
                {
                    lastGuardCheck = now;
                    _pausedBy = Guard.BlockedBy(_foreground.CurrentProcessName());
                    SetState(_pausedBy is null ? OutputState.Running : OutputState.Paused);
                }

                long t0 = Stopwatch.GetTimestamp();
                var frame = BuildFrame(dt);
                if (_pausedBy is not null) frame = default;
                _build.RecordTicks(Stopwatch.GetTimestamp() - t0);
                try
                {
                    _pad!.Submit(frame);
                    _last = frame;
                    Interlocked.Increment(ref _reports);
                    consecutiveErrors = 0;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Interlocked.Increment(ref _errors);
                    if (++consecutiveErrors >= MaxConsecutiveErrors)
                    {
                        LastError = "Falhas seguidas ao enviar ao driver: " + ex.Message;
                        _log.Error("Controle virtual desativado após falhas seguidas.", ex);
                        _run = false;
                        SetState(OutputState.Faulted);
                        ThreadPool.QueueUserWorkItem(_ => Disable());
                    }
                }
            }
        }
        finally
        {
            if (timerRaised) TimeEndPeriod(1);
        }
    }

    private static void WaitUntil(long target)
    {
        long freq = Stopwatch.Frequency;
        while (true)
        {
            long remaining = target - Stopwatch.GetTimestamp();
            if (remaining <= 0) return;
            if (remaining > freq * 2 / 1000) Thread.Sleep(1);       // > 2 ms: sleep (1 ms timer resolution on Windows)
            else if (remaining > freq / 5000) Thread.Yield();         // > 0.2 ms: yield
            else Thread.SpinWait(20);
        }
    }

    /// <summary>One output frame from the configured sources (public for tests and the live view).</summary>
    public GamepadState BuildFrame(double dtSeconds)
    {
        ControllerSettings s;
        lock (_gate) s = _settings;
        var kb = s.Source.HasFlag(ControllerSource.KeyboardMouse) ? _kbm.Compose(dtSeconds) : default;
        if (!s.Source.HasFlag(ControllerSource.Physical) || s.PhysicalDeviceId is null) return kb;
        if (!_pads.TryGet(s.PhysicalDeviceId, out var raw)) return kb;
        var phys = Shape(raw, _sensitivity.Current, _calibration.Get(s.PhysicalDeviceId));
        return s.Source.HasFlag(ControllerSource.KeyboardMouse) ? Merge(kb, phys) : phys;
    }

    /// <summary>Physical controller → calibrated, shaped frame: centre offset from calibration, then deadzones/curves from Sensitivity.</summary>
    public static GamepadState Shape(GamepadState raw, SensitivitySettings sens, DeviceCalibration? cal)
    {
        static double N(short v) => XInputTranslator.NormalizeThumb(v);
        var (lx, ly) = Stick(N(raw.LeftX), N(raw.LeftY), cal?.LeftStick, sens.LeftStick);
        var (rx, ry) = Stick(N(raw.RightX), N(raw.RightY), cal?.RightStick, sens.RightStick);
        double lt = StickShaper.Trigger(XInputTranslator.NormalizeTrigger(raw.LeftTrigger), sens.TriggerDeadzone, sens.TriggerSaturation);
        double rt = StickShaper.Trigger(XInputTranslator.NormalizeTrigger(raw.RightTrigger), sens.TriggerDeadzone, sens.TriggerSaturation);
        return new GamepadState(raw.Buttons, Byte(lt), Byte(rt), Short(lx), Short(ly), Short(rx), Short(ry));
    }

    private static (double, double) Stick(double x, double y, StickCalibration? c, StickSettings s)
    {
        if (c is not null) { x -= c.CenterX; y -= c.CenterY; }
        return StickShaper.Apply(Math.Clamp(x, -1, 1), Math.Clamp(y, -1, 1), s);
    }

    /// <summary>Both sources: buttons OR, triggers max, sticks summed and limited to the unit circle.</summary>
    public static GamepadState Merge(GamepadState a, GamepadState b)
    {
        static (short, short) Sum(short ax, short ay, short bx, short by)
        {
            double x = (ax + bx) / 32767.0, y = (ay + by) / 32767.0, m = Math.Sqrt(x * x + y * y);
            if (m > 1) { x /= m; y /= m; }
            return (Short(x), Short(y));
        }
        var (lx, ly) = Sum(a.LeftX, a.LeftY, b.LeftX, b.LeftY);
        var (rx, ry) = Sum(a.RightX, a.RightY, b.RightX, b.RightY);
        return new GamepadState((ushort)(a.Buttons | b.Buttons), Math.Max(a.LeftTrigger, b.LeftTrigger), Math.Max(a.RightTrigger, b.RightTrigger), lx, ly, rx, ry);
    }

    private static short Short(double v) => (short)Math.Round(Math.Clamp(v, -1, 1) * 32767);
    private static byte Byte(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);

    public IReadOnlyList<string> PhysicalControllers => _pads.Devices;

    public ControllerStats Stats()
    {
        long reports = Interlocked.Read(ref _reports);
        double secs = _startTicks == 0 ? 0 : (Stopwatch.GetTimestamp() - _startTicks) / (double)Stopwatch.Frequency;
        return new ControllerStats(_state, _pausedBy, reports, Interlocked.Read(ref _errors), secs > 0 && _run ? reports / secs : 0,
                                   _jitter.GetStats(), _build.GetStats(), _last);
    }

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] private static extern uint TimeBeginPeriod(uint ms);
    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")] private static extern uint TimeEndPeriod(uint ms);

    public void Dispose() => Disable();
}
