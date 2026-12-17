using System.Diagnostics;
using Zeus.Calibration;
using Zeus.Controller;
using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.GamePacks;
using Zeus.Input;
using Zeus.Input.Translation;
using Zeus.KeyboardMouse;
using Zeus.Monitor;
using Zeus.Profiles;
using Zeus.Sensitivity;

namespace Zeus.IntegrationTests;

/// <summary>Profiles, GamePacks (incl. the Fortnite pack) and the Device Monitor on the real ModuleHost.</summary>
public sealed class ManagementTests : IAsyncLifetime
{
    private sealed class Source : IInputSource
    {
        public IInputSink Sink = null!;
        public string Name => "test";
        public void Start(IInputSink sink) => Sink = sink;
        public void Stop() { }
        public void Dispose() { }
    }

    private sealed class NullPad : IVirtualPad
    {
        public string Name => "null";
        public void Submit(in GamepadState state) { }
        public void Dispose() { }
    }

    private sealed class Factory : IVirtualPadFactory
    {
        public DriverStatus Probe() => new(DriverState.Available, "ok");
        public IVirtualPad Create() => new NullPad();
    }

    private sealed class Foreground : IForegroundProcess
    {
        public volatile string? Name = "explorer";
        public string? CurrentProcessName() => Name;
    }

    private readonly Source _src = new();
    private readonly Foreground _fg = new();
    private AppPaths _paths = null!;
    private ModuleHost _host = null!;
    private InputEngine _input = null!;
    private SensitivityEngine _sens = null!;
    private KbmEngine _kbm = null!;
    private VirtualControllerEngine _vc = null!;
    private ProfileManager _pm = null!;
    private GamePackManager _gp = null!;
    private DeviceMonitor _mon = null!;

    public Task InitializeAsync() => Start(Path.Combine(Path.GetTempPath(), "zeus-mgmt-" + Guid.NewGuid()));

    private async Task Start(string root)
    {
        _paths = new AppPaths(root);
        _paths.EnsureCreated();
        _input = new InputEngine(() => [_src]);
        _sens = new SensitivityEngine();
        _kbm = new KbmEngine(_input, _sens);
        var cal = new CalibrationEngine(_input);
        _vc = new VirtualControllerEngine(_input, _kbm, _sens, cal, new Factory(), _fg);
        _pm = new ProfileManager(_sens, _kbm, _vc, _fg);
        _gp = new GamePackManager(_pm);
        _mon = new DeviceMonitor(_input, _vc);
        _host = new ModuleHost(new ZeusLogger(), new EventBus(), _paths);
        foreach (var m in new IZeusModule[] { _mon, _gp, _pm, _vc, cal, _kbm, _sens, _input }) _host.Register(m);
        await _host.StartAllAsync();
        foreach (var s in _host.GetStatuses()) Assert.Equal(ModuleState.Running, s.State);
    }

    public async Task DisposeAsync()
    {
        await _host.StopAllAsync();
        _input.Dispose();
    }

    [Fact]
    public async Task Profiles_capture_activate_and_persist()
    {
        Assert.Contains(_pm.All, p => p.Name == "Padrão");
        _sens.Apply(new SensitivitySettings { TriggerDeadzone = 0.2 });
        _pm.Save(_pm.Capture("Alto"));
        _sens.Apply(new SensitivitySettings());
        _pm.Activate("Alto");
        Assert.Equal(0.2, _sens.Current.TriggerDeadzone);
        Assert.Equal("Alto", _pm.ActiveProfile);
        Assert.Equal("Perfil: Alto", _kbm.Settings.ActiveProfile);

        var export = Path.Combine(_paths.Root, "x.zeusprofile.json");
        _pm.Export("Alto", export);
        Assert.Equal("Alto (2)", _pm.Import(export));
        _pm.Rename("Alto (2)", "Cópia");
        _pm.Delete("Cópia");
        Assert.Null(_pm.Get("Cópia"));

        // reload from disk
        var root = _paths.Root;
        await DisposeAsync();
        await Start(root);
        Assert.Equal("Alto", _pm.ActiveProfile);
        Assert.Equal(0.2, _pm.Get("Alto")!.Sensitivity.TriggerDeadzone);
    }

    [Fact]
    public void Fortnite_pack_is_keyboard_mouse_only_and_switches_automatically()
    {
        var pack = Assert.Single(_gp.All, p => p.Id == "zeus.fortnite");
        Assert.True(pack.BuiltIn);
        Assert.False(pack.VirtualControllerAllowed);
        var names = _gp.Apply(pack.Id);
        var prof = _pm.Get(names[0])!;
        Assert.True(prof.KeyboardMouseOnly);
        Assert.Contains("FortniteClient-Win64-Shipping", prof.AutoSwitchProcesses);
        Assert.Throws<ArgumentException>(() => _gp.Uninstall(pack.Id));

        _vc.Enable();
        Assert.Equal(OutputState.Running, _vc.State);
        _fg.Name = "FortniteClient-Win64-Shipping.exe";
        _pm.CheckForeground();
        Assert.Equal(names[0], _pm.ActiveProfile);
        Assert.Equal(OutputState.Off, _vc.State);       // KB&M-only profile turned the virtual controller off
    }

    [Fact]
    public void Installed_pack_for_a_blocked_game_is_forced_to_keyboard_mouse()
    {
        var pack = new GamePack
        {
            Id = "test.apex", Name = "Apex teste", Game = "Apex Legends", Processes = ["r5apex.exe"], VirtualControllerAllowed = true,
            Profiles = [new ZeusProfile { Name = "Apex" }],
        };
        var file = Path.Combine(_paths.Root, "p.zeuspack.json");
        JsonFileStore.Save(file, pack);
        var installed = _gp.Install(file);
        Assert.False(installed.VirtualControllerAllowed);
        Assert.True(installed.Profiles[0].KeyboardMouseOnly);
        Assert.True(File.Exists(Path.Combine(_paths.GamePacks, "test.apex.zeuspack.json")));
        _gp.Uninstall("test.apex");
        Assert.DoesNotContain(_gp.All, p => p.Id == "test.apex");
    }

    [Fact]
    public void Monitor_measures_rates_latency_and_alerts_on_disconnect()
    {
        var kb = new DeviceInfo("kb", DeviceKind.Keyboard, "Teclado", 0, 0, "test");
        _src.Sink.OnDeviceChanged(kb, true);
        _mon.Tick();
        for (int i = 0; i < 200; i++)
            _src.Sink.Post(new InputEvent(InputEventKind.KeyDown, "kb", 65, 0, 0, 0, Stopwatch.GetTimestamp()));
        var sw = Stopwatch.StartNew();
        while (_input.Pipeline.Processed < 200 && sw.ElapsedMilliseconds < 5000) Thread.Sleep(5);
        var s = _mon.Tick();
        var d = Assert.Single(s.Devices, x => x.DeviceId == "kb");
        Assert.True(d.EventsPerSecond > 0);
        Assert.Equal(200, d.Total);
        Assert.True(s.Latency.Count >= 200);

        _src.Sink.OnDeviceChanged(kb, false);
        Assert.Contains(_mon.Alerts, a => a.Level == AlertLevel.Warning && a.Message.Contains("desconectado"));
        Assert.Contains("events_per_s", _mon.ExportCsv());
    }
}
