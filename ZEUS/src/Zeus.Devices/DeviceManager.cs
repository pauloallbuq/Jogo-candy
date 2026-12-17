using Zeus.Core.Configuration;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input;
using Zeus.Input.Pipeline;

namespace Zeus.Devices;

/// <summary>User preferences for one device, persisted in config/devices.json.</summary>
public sealed class DevicePreference
{
    public string Id { get; set; } = "";
    public string? Alias { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed class DevicePreferences
{
    public int SchemaVersion { get; set; } = 1;
    public List<DevicePreference> Devices { get; set; } = new();
}

/// <summary>
/// Device Manager module ("zeus.devices"): aliases and enable/disable per device.
/// Disabled devices are filtered out at the first pipeline stage, so later engines never see their input.
/// Disabling only affects ZEUS processing; Windows and other apps still receive the device's input.
/// </summary>
public sealed class DeviceManager : IZeusModule, IInputStage
{
    private readonly InputEngine _engine;
    private readonly object _gate = new();
    private string _file = "";
    private DevicePreferences _prefs = new();
    private volatile HashSet<string> _disabled = new(StringComparer.OrdinalIgnoreCase);
    private SourceLogger _log;

    public string Id => "zeus.devices";
    public string DisplayName => "Device Manager";
    public IReadOnlyList<string> DependsOn => [InputEngine.ModuleId];

    public DeviceManager(InputEngine engine) => _engine = engine;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _log = context.Logger.For("Devices");
        _file = Path.Combine(context.Paths.Config, "devices.json");
        _prefs = JsonFileStore.Load<DevicePreferences>(_file) ?? new DevicePreferences();
        RebuildDisabled();
        _engine.Pipeline.AddStage(this);
        _log.Info($"Loaded {_prefs.Devices.Count} device preference(s).");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        _engine.Pipeline.RemoveStage(this);
        return Task.CompletedTask;
    }

    public bool Process(ref InputEvent e) => !_disabled.Contains(e.DeviceId);

    public bool IsEnabled(string id) => !_disabled.Contains(id);

    public string DisplayNameFor(DeviceInfo d)
    {
        lock (_gate) return _prefs.Devices.FirstOrDefault(p => Eq(p.Id, d.Id))?.Alias is { Length: > 0 } a ? a : d.Name;
    }

    public void SetEnabled(string id, bool enabled)
    {
        Mutate(id, p => p.Enabled = enabled);
        _log.Info($"Device {(enabled ? "enabled" : "disabled")}: {id}");
    }

    public void SetAlias(string id, string? alias) => Mutate(id, p => p.Alias = string.IsNullOrWhiteSpace(alias) ? null : alias.Trim());

    private void Mutate(string id, Action<DevicePreference> change)
    {
        lock (_gate)
        {
            var p = _prefs.Devices.FirstOrDefault(x => Eq(x.Id, id));
            if (p is null) { p = new DevicePreference { Id = id }; _prefs.Devices.Add(p); }
            change(p);
            JsonFileStore.Save(_file, _prefs);
            RebuildDisabled();
        }
    }

    private void RebuildDisabled() =>
        _disabled = new HashSet<string>(_prefs.Devices.Where(p => !p.Enabled).Select(p => p.Id), StringComparer.OrdinalIgnoreCase);

    private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
