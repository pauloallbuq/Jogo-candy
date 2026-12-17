using System.Text.Json;
using Zeus.Controller;
using Zeus.Core.Configuration;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.KeyboardMouse;
using Zeus.Sensitivity;

namespace Zeus.Profiles;

/// <summary>A complete ZEUS setup: sensitivity, KB&amp;M mapping and virtual controller settings, optionally tied to games.</summary>
public sealed class ZeusProfile
{
    public int SchemaVersion { get; set; } = 1;
    public string Name { get; set; } = "Novo perfil";
    public string? Game { get; set; }
    public string? Description { get; set; }
    public SensitivitySettings Sensitivity { get; set; } = new();
    public KbmProfile Kbm { get; set; } = KbmProfile.CreateDefault();
    public ControllerSettings Controller { get; set; } = new();
    /// <summary>When true, activating this profile turns the virtual controller off (e.g. games that forbid it).</summary>
    public bool KeyboardMouseOnly { get; set; }
    /// <summary>Executables (without .exe) that activate this profile automatically when in the foreground.</summary>
    public List<string> AutoSwitchProcesses { get; set; } = new();
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64) throw new ArgumentException("Nome do perfil deve ter 1–64 caracteres.");
        if (Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("Nome do perfil contém caracteres inválidos.");
        Sensitivity.Validate();
        Kbm.Validate();
        Controller.Validate();
        AutoSwitchProcesses = AutoSwitchProcesses.Select(GameGuard.Normalize).Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}

public sealed class ProfileManagerSettings
{
    public int SchemaVersion { get; set; } = 1;
    public string? ActiveProfile { get; set; }
    public bool AutoSwitch { get; set; } = true;
}

/// <summary>
/// Profile Manager ("zeus.profiles"): stores profiles as JSON files (profiles\*.zeusprofile.json), applies them to the
/// engines, imports/exports them and switches automatically by foreground game.
/// </summary>
public sealed class ProfileManager : IZeusModule, IDisposable
{
    public const string ModuleId = "zeus.profiles";
    public const string Extension = ".zeusprofile.json";

    private readonly SensitivityEngine _sensitivity;
    private readonly KbmEngine _kbm;
    private readonly VirtualControllerEngine _controller;
    private readonly IForegroundProcess _foreground;
    private readonly object _gate = new();
    private readonly Dictionary<string, ZeusProfile> _profiles = new(StringComparer.OrdinalIgnoreCase);
    private ProfileManagerSettings _settings = new();
    private AppPaths? _paths;
    private SourceLogger _log;
    private Timer? _watcher;
    private string? _lastForeground;

    public string Id => ModuleId;
    public string DisplayName => "Profile Manager";
    public IReadOnlyList<string> DependsOn => [SensitivityEngine.ModuleId, KbmEngine.ModuleId, VirtualControllerEngine.ModuleId];

    public event Action? Changed;

    public ProfileManager(SensitivityEngine sensitivity, KbmEngine kbm, VirtualControllerEngine controller, IForegroundProcess? foreground = null)
    {
        _sensitivity = sensitivity;
        _kbm = kbm;
        _controller = controller;
        _foreground = foreground ?? (OperatingSystem.IsWindows() ? new WindowsForegroundProcess() : new NoForegroundProcess());
    }

    public string? ActiveProfile { get { lock (_gate) return _settings.ActiveProfile; } }
    public bool AutoSwitch
    {
        get { lock (_gate) return _settings.AutoSwitch; }
        set { lock (_gate) { _settings.AutoSwitch = value; SaveSettings(); } Changed?.Invoke(); }
    }

    public IReadOnlyList<ZeusProfile> All { get { lock (_gate) return _profiles.Values.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); } }
    public ZeusProfile? Get(string name) { lock (_gate) return _profiles.GetValueOrDefault(name); }

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _paths = context.Paths;
        _log = context.Logger.For("Profiles");
        Directory.CreateDirectory(_paths.Profiles);
        lock (_gate)
        {
            _settings = JsonFileStore.Load<ProfileManagerSettings>(SettingsPath) ?? new();
            foreach (var file in Directory.EnumerateFiles(_paths.Profiles, "*" + Extension))
            {
                try
                {
                    var p = JsonFileStore.Load<ZeusProfile>(file) ?? throw new InvalidDataException("vazio");
                    p.Validate();
                    _profiles[p.Name] = p;
                }
                catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or InvalidDataException)
                {
                    _log.Warn($"Perfil ignorado ({Path.GetFileName(file)}): {ex.Message}");
                }
            }
            if (_profiles.Count == 0) StoreLocked(Capture("Padrão"));
        }
        _log.Info($"{_profiles.Count} perfil(is). Ativo: {ActiveProfile ?? "nenhum"}.");
        _watcher = new Timer(_ => CheckForeground(), null, 1000, 1000);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        _watcher?.Dispose();
        _watcher = null;
        return Task.CompletedTask;
    }

    public void Dispose() => _watcher?.Dispose();

    private string SettingsPath => Path.Combine(_paths!.Config, "profiles.json");
    private string FileFor(string name) => Path.Combine(_paths!.Profiles, name + Extension);
    private void SaveSettings() { if (_paths is not null) JsonFileStore.Save(SettingsPath, _settings); }

    /// <summary>Snapshot of the current engine settings as a profile (not stored).</summary>
    public ZeusProfile Capture(string name)
    {
        var kbm = _kbm.Settings;
        var kp = kbm.Profiles.FirstOrDefault(p => p.Name == kbm.ActiveProfile) ?? KbmProfile.CreateDefault();
        return Clone(new ZeusProfile
        {
            Name = name,
            Sensitivity = _sensitivity.Current,
            Kbm = kp,
            Controller = _controller.Settings,
        });
    }

    public void Save(ZeusProfile profile)
    {
        profile = Clone(profile);
        profile.Validate();
        profile.UpdatedAt = DateTimeOffset.Now;
        lock (_gate) StoreLocked(profile);
        Changed?.Invoke();
    }

    private void StoreLocked(ZeusProfile p)
    {
        _profiles[p.Name] = p;
        if (_paths is not null) JsonFileStore.Save(FileFor(p.Name), p);
    }

    public void Delete(string name)
    {
        lock (_gate)
        {
            if (!_profiles.Remove(name)) return;
            if (_paths is not null)
            {
                var file = FileFor(name);
                if (File.Exists(file))
                {
                    Directory.CreateDirectory(Path.Combine(_paths.Backups, "profiles"));
                    File.Copy(file, Path.Combine(_paths.Backups, "profiles", $"{name}.{DateTime.Now:yyyyMMddHHmmss}{Extension}"), true);
                    File.Delete(file);
                }
            }
            if (string.Equals(_settings.ActiveProfile, name, StringComparison.OrdinalIgnoreCase)) { _settings.ActiveProfile = null; SaveSettings(); }
        }
        Changed?.Invoke();
    }

    public void Rename(string oldName, string newName)
    {
        var p = Get(oldName) ?? throw new ArgumentException("Perfil não encontrado.");
        if (Get(newName) is not null) throw new ArgumentException("Já existe um perfil com esse nome.");
        var copy = Clone(p);
        copy.Name = newName;
        copy.Validate();
        bool wasActive = string.Equals(ActiveProfile, oldName, StringComparison.OrdinalIgnoreCase);
        Save(copy);
        Delete(oldName);
        if (wasActive) lock (_gate) { _settings.ActiveProfile = newName; SaveSettings(); }
        Changed?.Invoke();
    }

    /// <summary>Applies a profile to every engine and marks it active.</summary>
    public void Activate(string name)
    {
        var p = Get(name) ?? throw new ArgumentException($"Perfil \"{name}\" não encontrado.");
        p = Clone(p);
        _sensitivity.Apply(p.Sensitivity);

        var kbm = Clone(_kbm.Settings);
        var kp = p.Kbm;
        kp.Name = "Perfil: " + p.Name;
        kbm.Profiles.RemoveAll(x => x.Name == kp.Name);
        kbm.Profiles.Add(kp);
        kbm.ActiveProfile = kp.Name;
        _kbm.Apply(kbm);

        var cs = p.Controller;
        cs.BlockedProcesses = _controller.Settings.BlockedProcesses.Union(cs.BlockedProcesses, StringComparer.OrdinalIgnoreCase).ToList();
        _controller.Apply(cs);
        if (p.KeyboardMouseOnly && _controller.State is OutputState.Running or OutputState.Paused) _controller.Disable();

        lock (_gate) { _settings.ActiveProfile = p.Name; SaveSettings(); }
        _log.Info($"Perfil ativado: {p.Name}{(p.KeyboardMouseOnly ? " (somente teclado e mouse; controle virtual desligado)" : "")}.");
        Changed?.Invoke();
    }

    public void Export(string name, string path)
    {
        var p = Get(name) ?? throw new ArgumentException("Perfil não encontrado.");
        JsonFileStore.Save(path, p);
    }

    /// <summary>Imports a profile file. A name clash gets a numeric suffix. Returns the stored name.</summary>
    public string Import(string path)
    {
        var p = JsonFileStore.Load<ZeusProfile>(path) ?? throw new InvalidDataException("Arquivo de perfil vazio.");
        return Add(p);
    }

    /// <summary>Stores a profile under a free name (used by import and GamePacks).</summary>
    public string Add(ZeusProfile p)
    {
        p = Clone(p);
        string baseName = string.IsNullOrWhiteSpace(p.Name) ? "Importado" : p.Name.Trim();
        p.Name = baseName;
        for (int i = 2; Get(p.Name) is not null; i++) p.Name = $"{baseName} ({i})";
        Save(p);
        return p.Name;
    }

    /// <summary>Auto-switch: activates the profile whose process list matches the foreground app (once per change).</summary>
    public void CheckForeground()
    {
        string? fg;
        try { fg = _foreground.CurrentProcessName(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return; }
        if (fg is null || string.Equals(fg, _lastForeground, StringComparison.OrdinalIgnoreCase)) return;
        _lastForeground = fg;
        if (!AutoSwitch) return;
        var norm = GameGuard.Normalize(fg);
        var match = All.FirstOrDefault(p => p.AutoSwitchProcesses.Contains(norm, StringComparer.OrdinalIgnoreCase));
        if (match is null || string.Equals(match.Name, ActiveProfile, StringComparison.OrdinalIgnoreCase)) return;
        try { Activate(match.Name); }
        catch (Exception ex) when (ex is ArgumentException or IOException) { _log.Warn($"Troca automática falhou: {ex.Message}"); }
    }

    private static T Clone<T>(T v) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, JsonFileStore.Options), JsonFileStore.Options)!;
}
