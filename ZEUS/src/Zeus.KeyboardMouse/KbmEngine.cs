using System.Diagnostics;
using Zeus.Core.Configuration;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input;
using Zeus.Input.Pipeline;
using Zeus.Input.Translation;
using Zeus.Sensitivity;

namespace Zeus.KeyboardMouse;

/// <summary>
/// Keyboard &amp; Mouse Engine ("zeus.kbm"). Tracks keyboard and mouse state from the Input pipeline (read-only stage) and
/// turns it into a controller frame on demand (<see cref="Compose"/>) using the active profile's bindings and the
/// Sensitivity Engine's mouse→stick settings. It never injects keyboard/mouse input and never hides it from Windows
/// or games. Key contents are not logged.
/// </summary>
public sealed class KbmEngine : IZeusModule, IInputStage
{
    public const string ModuleId = "zeus.kbm";
    private readonly InputEngine _input;
    private readonly SensitivityEngine _sensitivity;
    private readonly MouseToStick _mouse = new();
    private readonly int[] _keys = new int[256];
    private readonly int[] _buttons = new int[5];
    private long _wheelUpUntil, _wheelDownUntil;
    private volatile int[] _toggles = [];
    private volatile KbmProfile _profile = KbmProfile.CreateDefault();
    private volatile KbmSettings _settings = new();
    private Action<KbmSource>? _capture; // swapped with Interlocked
    private string? _file;
    private SourceLogger _log;
    private volatile bool _enabled = true;
    private long _lastMouseTicks;

    public string Id => ModuleId;
    public string DisplayName => "Keyboard & Mouse Engine";
    public IReadOnlyList<string> DependsOn => [InputEngine.ModuleId, SensitivityEngine.ModuleId];

    public KbmEngine(InputEngine input, SensitivityEngine sensitivity)
    {
        _input = input;
        _sensitivity = sensitivity;
    }

    public KbmSettings Settings => _settings;
    public KbmProfile ActiveProfile => _profile;
    public MouseToStick Mouse => _mouse;

    /// <summary>Mapping on/off. When off, <see cref="Compose"/> returns a neutral frame.</summary>
    public bool Enabled
    {
        get => _enabled;
        set { _enabled = value; if (!value) _mouse.Reset(); }
    }

    /// <summary>Raised on the input thread when the output toggle key is pressed. Handlers must return quickly.</summary>
    public event Action? OutputToggleRequested;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _log = context.Logger.For("KB&M");
        _file = Path.Combine(context.Paths.Config, "kbm.json");
        var loaded = JsonFileStore.Load<KbmSettings>(_file);
        KbmSettings settings;
        try
        {
            settings = loaded ?? Defaults();
            settings.Validate();
        }
        catch (ArgumentException ex)
        {
            _log.Warn($"kbm.json inválido ({ex.Message}); usando o perfil padrão.");
            settings = Defaults();
        }
        Activate(settings);
        _mouse.Settings = _sensitivity.Current.MouseToStick;
        _sensitivity.Changed += OnSensitivityChanged;
        _input.Pipeline.AddStage(this);
        _log.Info($"Perfil ativo: {_profile.Name} ({_profile.Bindings.Count} associações).");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        _input.Pipeline.RemoveStage(this);
        _sensitivity.Changed -= OnSensitivityChanged;
        return Task.CompletedTask;
    }

    private void OnSensitivityChanged(SensitivitySettings s) => _mouse.Settings = s.MouseToStick;

    private static KbmSettings Defaults() => new() { Profiles = [KbmProfile.CreateDefault()], ActiveProfile = "Padrão" };

    private void Activate(KbmSettings s)
    {
        var profile = s.Profiles.First(p => p.Name == s.ActiveProfile);
        _settings = s;
        _toggles = new int[profile.Bindings.Count];
        _profile = profile;
        _mouse.Reset();
    }

    /// <summary>Validates, applies and saves (config/kbm.json). Throws <see cref="ArgumentException"/> and keeps the old settings when invalid.</summary>
    public void Apply(KbmSettings settings)
    {
        settings.Validate();
        Activate(settings);
        if (_file is not null) JsonFileStore.Save(_file, settings);
        _log.Info($"Perfil ativo: {_profile.Name} ({_profile.Bindings.Count} associações).");
    }

    /// <summary>The next key, mouse button or wheel notch is reported to <paramref name="callback"/> (on the input thread), once.</summary>
    public void CaptureNext(Action<KbmSource>? callback) => _capture = callback;

    // ---------- input thread ----------
    public bool Process(ref InputEvent e)
    {
        switch (e.Kind)
        {
            case InputEventKind.KeyDown:
                if ((uint)e.Code < 256)
                {
                    bool wasDown = Interlocked.Exchange(ref _keys[e.Code], 1) == 1; // auto-repeat sends KeyDown again
                    if (!wasDown) OnPress(new KbmSource(KbmSourceKind.Key, e.Code));
                }
                break;
            case InputEventKind.KeyUp:
                if ((uint)e.Code < 256) Volatile.Write(ref _keys[e.Code], 0);
                break;
            case InputEventKind.MouseButtonDown:
                if ((uint)e.Code < 5)
                {
                    bool wasDown = Interlocked.Exchange(ref _buttons[e.Code], 1) == 1;
                    if (!wasDown) OnPress(new KbmSource(KbmSourceKind.MouseButton, e.Code));
                }
                break;
            case InputEventKind.MouseButtonUp:
                if ((uint)e.Code < 5) Volatile.Write(ref _buttons[e.Code], 0);
                break;
            case InputEventKind.MouseWheel when e.Code == 0 && e.Value != 0:
            {
                long until = e.Timestamp + _settings.WheelPulseMs * Stopwatch.Frequency / 1000;
                var src = new KbmSource(e.Value > 0 ? KbmSourceKind.WheelUp : KbmSourceKind.WheelDown, 0);
                if (e.Value > 0) Interlocked.Exchange(ref _wheelUpUntil, until);
                else Interlocked.Exchange(ref _wheelDownUntil, until);
                OnPress(src);
                break;
            }
            case InputEventKind.MouseMove:
                if (_enabled) _mouse.Accumulate(e.X, e.Y);
                Volatile.Write(ref _lastMouseTicks, e.Timestamp);
                break;
        }
        return true;
    }

    private void OnPress(KbmSource src)
    {
        if (Interlocked.Exchange(ref _capture, null) is { } capture) { capture(src); return; }
        if (src.Kind == KbmSourceKind.Key && src.Code == _settings.OutputToggleKey && src.Code != 0)
        {
            OutputToggleRequested?.Invoke();
            return;
        }
        var bindings = _profile.Bindings;
        var toggles = _toggles;
        for (int i = 0; i < bindings.Count && i < toggles.Length; i++)
            if (bindings[i].Mode == BindingMode.Toggle && bindings[i].Source == src)
                Interlocked.Exchange(ref toggles[i], toggles[i] ^ 1);
    }

    // ---------- output side ----------
    public bool IsDown(KbmSource s) => s.Kind switch
    {
        KbmSourceKind.Key => (uint)s.Code < 256 && Volatile.Read(ref _keys[s.Code]) == 1,
        KbmSourceKind.MouseButton => (uint)s.Code < 5 && Volatile.Read(ref _buttons[s.Code]) == 1,
        KbmSourceKind.WheelUp => Stopwatch.GetTimestamp() < Interlocked.Read(ref _wheelUpUntil),
        _ => Stopwatch.GetTimestamp() < Interlocked.Read(ref _wheelDownUntil),
    };

    /// <summary>Keys currently held (for the live view).</summary>
    public IReadOnlyList<KbmSource> Held()
    {
        var list = new List<KbmSource>();
        for (int i = 0; i < 256; i++) if (Volatile.Read(ref _keys[i]) == 1) list.Add(new KbmSource(KbmSourceKind.Key, i));
        for (int i = 0; i < 5; i++) if (Volatile.Read(ref _buttons[i]) == 1) list.Add(new KbmSource(KbmSourceKind.MouseButton, i));
        return list;
    }

    /// <summary>
    /// Builds the controller frame for an output tick of <paramref name="dtSeconds"/>. Single consumer (the output loop),
    /// because the mouse→stick velocity window advances on every call.
    /// </summary>
    public GamepadState Compose(double dtSeconds)
    {
        if (!_enabled) return default;
        var profile = _profile;
        var toggles = _toggles;
        ushort buttons = 0;
        double lt = 0, rt = 0, lx = 0, ly = 0, rx = 0, ry = 0;
        for (int i = 0; i < profile.Bindings.Count; i++)
        {
            var b = profile.Bindings[i];
            bool on = b.Mode == BindingMode.Toggle ? i < toggles.Length && Volatile.Read(ref toggles[i]) == 1 : IsDown(b.Source);
            if (!on) continue;
            switch (b.Target)
            {
                case KbmTarget.LT: lt = Math.Max(lt, b.Value); break;
                case KbmTarget.RT: rt = Math.Max(rt, b.Value); break;
                case KbmTarget.LeftStickUp: ly += b.Value; break;
                case KbmTarget.LeftStickDown: ly -= b.Value; break;
                case KbmTarget.LeftStickLeft: lx -= b.Value; break;
                case KbmTarget.LeftStickRight: lx += b.Value; break;
                case KbmTarget.RightStickUp: ry += b.Value; break;
                case KbmTarget.RightStickDown: ry -= b.Value; break;
                case KbmTarget.RightStickLeft: rx -= b.Value; break;
                case KbmTarget.RightStickRight: rx += b.Value; break;
                default: buttons |= TargetMap.Button(b.Target); break;
            }
        }
        if (profile.MouseToRightStick)
        {
            var (mx, my) = _mouse.Sample(dtSeconds);
            rx += mx;
            ry += my;
        }
        (lx, ly) = ClampCircle(lx, ly);
        (rx, ry) = ClampCircle(rx, ry);
        return new GamepadState(buttons, Trigger(lt), Trigger(rt), Axis(lx), Axis(ly), Axis(rx), Axis(ry));
    }

    private static (double, double) ClampCircle(double x, double y)
    {
        double m = Math.Sqrt(x * x + y * y);
        return m > 1 ? (x / m, y / m) : (x, y);
    }

    internal static short Axis(double v) => (short)Math.Round(Math.Clamp(v, -1, 1) * 32767);
    internal static byte Trigger(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
}
