using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Devices;
using Zeus.Input;
using Zeus.Scripts;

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
        Modules.Register(new PlannedModule("zeus.kbm", "Keyboard & Mouse Engine", 3, "zeus.input"));
        Modules.Register(new PlannedModule("zeus.controller", "Virtual Controller Engine", 4));
        Modules.Register(new PlannedModule("zeus.sensitivity", "Sensitivity Engine", 5));
        Modules.Register(new PlannedModule("zeus.calibration", "Input Calibration Engine", 5));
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
        Input.Dispose();
        await FileLog.DisposeAsync();
    }
}
