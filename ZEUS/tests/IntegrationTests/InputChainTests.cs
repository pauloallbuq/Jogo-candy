using System.Collections.Concurrent;
using System.Diagnostics;
using Zeus.Calibration;
using Zeus.Controller;
using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input;
using Zeus.Input.Translation;
using Zeus.KeyboardMouse;
using Zeus.Sensitivity;

namespace Zeus.IntegrationTests;

/// <summary>
/// Input → KB&amp;M / Calibration / Sensitivity → Virtual Controller, running in the real ModuleHost and pipeline.
/// Only the edges are replaced: events come from a scripted source and frames go to a recording pad.
/// </summary>
public sealed class InputChainTests : IAsyncLifetime
{
    private sealed class Source : IInputSource
    {
        public IInputSink Sink = null!;
        public string Name => "test";
        public void Start(IInputSink sink) => Sink = sink;
        public void Stop() { }
        public void Dispose() { }
    }

    private sealed class RecordingPad : IVirtualPad
    {
        public readonly ConcurrentQueue<GamepadState> Frames = new();
        public volatile bool Disposed;
        public string Name => "recording";
        public void Submit(in GamepadState state) { Frames.Enqueue(state); while (Frames.Count > 5000) Frames.TryDequeue(out _); }
        public void Dispose() => Disposed = true;
    }

    private sealed class Factory : IVirtualPadFactory
    {
        public bool Installed = true;
        public RecordingPad? Pad;
        public DriverStatus Probe() => Installed ? new(DriverState.Available, "ok") : new(DriverState.NotInstalled, "Driver ausente.");
        public IVirtualPad Create() => Pad = new RecordingPad();
    }

    private sealed class Foreground : IForegroundProcess
    {
        public volatile string? Name = "explorer";
        public string? CurrentProcessName() => Name;
    }

    private readonly Source _src = new();
    private readonly Factory _factory = new();
    private readonly Foreground _fg = new();
    private AppPaths _paths = null!;
    private ModuleHost _host = null!;
    private InputEngine _input = null!;
    private KbmEngine _kbm = null!;
    private VirtualControllerEngine _vc = null!;
    private CalibrationEngine _cal = null!;

    public async Task InitializeAsync()
    {
        _paths = new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-chain-" + Guid.NewGuid()));
        _paths.EnsureCreated();
        _input = new InputEngine(() => [_src]);
        var sens = new SensitivityEngine();
        _kbm = new KbmEngine(_input, sens);
        _cal = new CalibrationEngine(_input);
        _vc = new VirtualControllerEngine(_input, _kbm, sens, _cal, _factory, _fg);
        _host = new ModuleHost(new ZeusLogger(), new EventBus(), _paths);
        // registered out of order on purpose: the host resolves dependencies
        _host.Register(_vc);
        _host.Register(_kbm);
        _host.Register(_cal);
        _host.Register(sens);
        _host.Register(_input);
        await _host.StartAllAsync();
        foreach (var id in new[] { InputEngine.ModuleId, SensitivityEngine.ModuleId, KbmEngine.ModuleId, CalibrationEngine.ModuleId, VirtualControllerEngine.ModuleId })
            Assert.Equal(ModuleState.Running, _host.GetState(id));
    }

    public async Task DisposeAsync()
    {
        await _host.StopAllAsync();
        _input.Dispose();
    }

    private void Post(InputEventKind kind, string device, int code, int x = 0, float value = 0) =>
        _src.Sink.Post(new InputEvent(kind, device, code, x, 0, value, Stopwatch.GetTimestamp()));

    private static void WaitFor(Func<bool> cond, string what)
    {
        var sw = Stopwatch.StartNew();
        while (!cond())
        {
            if (sw.ElapsedMilliseconds > 5000) throw new TimeoutException("Esperando: " + what);
            Thread.Sleep(5);
        }
    }

    private GamepadState Latest() => _factory.Pad!.Frames.LastOrDefault();

    [Fact]
    public void Output_is_off_until_enabled_and_needs_the_driver()
    {
        Assert.Equal(OutputState.Off, _vc.State);
        Assert.Null(_factory.Pad);
        _factory.Installed = false;
        var ex = Assert.Throws<InvalidOperationException>(() => _vc.Enable());
        Assert.Contains("Driver ausente", ex.Message);
        Assert.Equal(OutputState.Off, _vc.State);
    }

    [Fact]
    public void Keyboard_reaches_the_virtual_pad_at_the_configured_rate()
    {
        _vc.Apply(new ControllerSettings { RateHz = 1000 });
        _vc.Enable();
        Assert.Equal(OutputState.Running, _vc.State);
        Post(InputEventKind.KeyDown, "kb", 'W');
        WaitFor(() => Latest().LeftY == 32767, "W → analógico esquerdo para cima");
        Post(InputEventKind.KeyUp, "kb", 'W');
        WaitFor(() => Latest().LeftY == 0, "soltar W");

        Thread.Sleep(300);
        var st = _vc.Stats();
        Assert.True(st.Reports > 100, $"relatórios: {st.Reports}");
        Assert.True(st.AchievedHz > 100, $"taxa: {st.AchievedHz:F0} Hz");
        Assert.True(st.Jitter.Count > 100);

        _vc.Disable();
        Assert.True(_factory.Pad!.Disposed);
        Assert.Equal(default, Latest());                // neutral state sent before disconnecting
        Assert.Equal(OutputState.Off, _vc.State);
    }

    [Fact]
    public void Blocked_game_in_foreground_pauses_output()
    {
        _vc.Enable();
        Post(InputEventKind.KeyDown, "kb", 'W');
        WaitFor(() => Latest().LeftY == 32767, "saída ativa");
        _fg.Name = "FortniteClient-Win64-Shipping";
        WaitFor(() => _vc.State == OutputState.Paused, "pausa no Fortnite");
        // The state flips just before the neutral frame is built and submitted, so wait for the frame instead of a fixed delay.
        WaitFor(() => Latest().Equals(default(GamepadState)), "estado neutro enquanto pausado");
        Thread.Sleep(50);
        Assert.Equal(default, Latest());                // and it stays neutral while paused
        Assert.Equal("Fortnite", _vc.Stats().PausedBy);
        _fg.Name = "explorer";
        WaitFor(() => _vc.State == OutputState.Running && Latest().LeftY == 32767, "retomada");
    }

    [Fact]
    public void Toggle_key_switches_output()
    {
        Post(InputEventKind.KeyDown, "kb", 0x13);
        WaitFor(() => _vc.State == OutputState.Running, "ligar pela tecla");
        Post(InputEventKind.KeyUp, "kb", 0x13);
        Post(InputEventKind.KeyDown, "kb", 0x13);
        WaitFor(() => _vc.State == OutputState.Off, "desligar pela tecla");
    }

    [Fact]
    public void Physical_controller_passthrough_uses_calibration_and_merges_with_keyboard()
    {
        _src.Sink.OnDeviceChanged(new DeviceInfo("xinput:0", DeviceKind.Gamepad, "Pad", 0, 0, "test"), true);
        Post(InputEventKind.GamepadAxis, "xinput:0", (int)GamepadAxis.RightX, 16384, 0.5f);
        Post(InputEventKind.GamepadButtonDown, "xinput:0", (int)GamepadButton.B);
        WaitFor(() => _vc.PhysicalControllers.Contains("xinput:0"), "controle físico visto");

        _vc.Apply(new ControllerSettings { Source = ControllerSource.Both, PhysicalDeviceId = "xinput:0", RateHz = 500 });
        _vc.Enable();
        Post(InputEventKind.KeyDown, "kb", 0x20);
        WaitFor(() => Latest().Buttons == ((ushort)GamepadButton.A | (ushort)GamepadButton.B), "botões dos dois");
        Assert.InRange(Latest().RightX, 15250, 15330);

        // Calibration says this stick rests at X = 0.5: it must now read as centred.
        _cal.Save("xinput:0", d => d.RightStick = new StickCalibration(0.5, 0, 0, 0.08, 1, 0.98, 1, 0, 0));
        WaitFor(() => Latest().RightX == 0, "centro calibrado");
        _vc.Disable();

        // settings and calibration were persisted
        Assert.True(File.Exists(Path.Combine(_paths.Config, "controller.json")));
        Assert.Contains("xinput:0", File.ReadAllText(Path.Combine(_paths.Config, "calibration.json")));
    }
}

/// <summary>Real ViGEmBus backend. On machines without the driver it must report that clearly, never throw.</summary>
public class ViGEmTests
{
    [WindowsFact]
    public void Probe_reports_driver_state_and_pad_works_when_installed()
    {
        if (!OperatingSystem.IsWindows()) return;
        var f = new ViGEmPadFactory();
        var status = f.Probe();
        Assert.False(string.IsNullOrWhiteSpace(status.Message));
        if (!status.Available) return; // e.g. CI runners: driver not installed
        using var pad = f.Create();
        pad.Submit(new GamepadState((ushort)GamepadButton.A, 0, 255, 0, 32767, 0, 0));
        pad.Submit(default);
    }
}
