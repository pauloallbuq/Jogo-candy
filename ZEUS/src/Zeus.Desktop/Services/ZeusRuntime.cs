using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Devices;
using Zeus.Calibration;
using Zeus.Controller;
using Zeus.Input;
using Zeus.KeyboardMouse;
using Zeus.Scripts;
using Zeus.Sensitivity;

namespace Zeus.Desktop.Services;

/// <summary>Composition root: builds Core services and registers every engine.</summary>
public sealed class ZeusRuntime : IAsyncDisposable
{
    public AppPaths Paths { get; }
    public ZeusLogger Logger { get; } = new();
    public MemoryLogSink MemoryLog { get; } = new(2000);
    public FileLogSink FileLog { get; }
    public EventBus Events { get; } = new();
    public SettingsStore Settings { get; }
    public ModuleHost Modules { get; }
    public InputEngine Input { get; } = new();
    public DeviceManager DeviceManager { get; }
    public ScriptStudio Scripts { get; } = new();
    public SensitivityEngine Sensitivity { get; } = new();
    public KbmEngine Kbm { get; }
    public CalibrationEngine Calibration { get; }
    public VirtualControllerEngine Controller { get; }

    public ZeusRuntime()
    {
        Paths = new AppPaths();
        Paths.EnsureCreated();
        FileLog = new FileLogSink(Paths.Logs);
        Logger.AddSink(MemoryLog);
        Logger.AddSink(FileLog);
        Settings = new SettingsStore(Paths);
        Logger.MinimumLevel = Settings.Current.MinimumLogLevel;
        Events.HandlerFailed += (t, ex) => Logger.Log(LogLevel.Error, "EventBus", $"Handler for {t.Name} failed.", ex);
        Modules = new ModuleHost(Logger, Events, Paths);

        // Engines by phase. PlannedModule entries are swapped for the real implementation as each phase lands.
        DeviceManager = new DeviceManager(Input);
        Modules.Register(Input);
        Modules.Register(DeviceManager);
        Kbm = new KbmEngine(Input, Sensitivity);
        Calibration = new CalibrationEngine(Input);
        Controller = new VirtualControllerEngine(Input, Kbm, Sensitivity, Calibration);
        Modules.Register(Sensitivity);
        Modules.Register(Kbm);
        Modules.Register(Calibration);
        Modules.Register(Controller);
        Modules.Register(new PlannedModule("zeus.profiles", "Profile Manager", 6));
        Modules.Register(Scripts);
        Modules.Register(new PlannedModule("zeus.gamepacks", "GamePack Manager", 8));
        Modules.Register(new PlannedModule("zeus.monitor", "Device Monitor", 9, "zeus.input"));
    }

    public Task StartAsync() => Modules.StartAllAsync();

    public async ValueTask DisposeAsync()
    {
        await Modules.StopAllAsync();
        Logger.For("ZEUS").Info("Shutdown.");
        Controller.Dispose();
        Calibration.Dispose();
        Input.Dispose();
        await FileLog.DisposeAsync();
    }
}
