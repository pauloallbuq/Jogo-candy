using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Devices;
using Zeus.Calibration;
using Zeus.Controller;
using Zeus.GamePacks;
using Zeus.Monitor;
using Zeus.Profiles;
using Zeus.Input;
using Zeus.KeyboardMouse;
using Zeus.Scripts;
using Zeus.Scripts.Sandbox;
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
    public ScriptStudio Scripts { get; } = new(new SandboxOptions { SelfHostArgument = ScriptHostEntry.Argument });
    public SensitivityEngine Sensitivity { get; } = new();
    public KbmEngine Kbm { get; }
    public CalibrationEngine Calibration { get; }
    public VirtualControllerEngine Controller { get; }
    public ProfileManager Profiles { get; }
    public GamePackManager GamePacks { get; }
    public DeviceMonitor Monitor { get; }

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

        // Engines (registration order does not matter: ModuleHost resolves DependsOn).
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
        Profiles = new ProfileManager(Sensitivity, Kbm, Controller);
        GamePacks = new GamePackManager(Profiles);
        Monitor = new DeviceMonitor(Input, Controller, DeviceManager.DisplayNameFor);
        Modules.Register(Profiles);
        Modules.Register(Scripts);
        Modules.Register(GamePacks);
        Modules.Register(Monitor);
    }

    public Task StartAsync() => Modules.StartAllAsync();

    public async ValueTask DisposeAsync()
    {
        await Modules.StopAllAsync();
        Logger.For("ZEUS").Info("Shutdown.");
        Monitor.Dispose();
        Profiles.Dispose();
        Controller.Dispose();
        Calibration.Dispose();
        Input.Dispose();
        await FileLog.DisposeAsync();
    }
}
