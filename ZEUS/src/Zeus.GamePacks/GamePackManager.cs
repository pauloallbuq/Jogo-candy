using System.Text.Json;
using Zeus.Controller;
using Zeus.Core.Configuration;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Profiles;

namespace Zeus.GamePacks;

/// <summary>A per-game package: which executables it covers, whether a virtual controller is allowed, notes and profiles.</summary>
public sealed class GamePack
{
    public int Format { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Game { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public string? Author { get; set; }
    public string? Description { get; set; }
    public List<string> Processes { get; set; } = new();
    public bool VirtualControllerAllowed { get; set; }
    public List<string> Notes { get; set; } = new();
    public List<ZeusProfile> Profiles { get; set; } = new();
    /// <summary>Set by the manager: built-in packs ship with ZEUS and cannot be removed.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool BuiltIn { get; set; }

    /// <summary>Validates and enforces policy: games ZEUS blocks for the virtual controller get KB&amp;M-only profiles.</summary>
    public void Validate()
    {
        if (Format != 1) throw new ArgumentException($"Formato de GamePack {Format} não suportado.");
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64 || Id.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new ArgumentException("Id do GamePack inválido (letras, números, - _ .).");
        if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Game)) throw new ArgumentException("GamePack sem nome ou jogo.");
        if (Profiles.Count == 0) throw new ArgumentException("GamePack sem perfis.");
        Processes = Processes.Select(GameGuard.Normalize).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (Processes.Any(p => GameGuard.BuiltIn.ContainsKey(p))) VirtualControllerAllowed = false;
        foreach (var p in Profiles)
        {
            p.Game = Game;
            if (!VirtualControllerAllowed) p.KeyboardMouseOnly = true;
            p.AutoSwitchProcesses = Processes.ToList();
            p.Validate();
        }
    }
}

/// <summary>GamePack Manager ("zeus.gamepacks"): built-in and installed packs; applying a pack adds its profiles.</summary>
public sealed class GamePackManager : IZeusModule
{
    public const string ModuleId = "zeus.gamepacks";
    public const string Extension = ".zeuspack.json";

    private readonly ProfileManager _profiles;
    private readonly object _gate = new();
    private readonly Dictionary<string, GamePack> _packs = new(StringComparer.OrdinalIgnoreCase);
    private AppPaths? _paths;
    private SourceLogger _log;

    public string Id => ModuleId;
    public string DisplayName => "GamePack Manager";
    public IReadOnlyList<string> DependsOn => [ProfileManager.ModuleId];
    public event Action? Changed;

    public GamePackManager(ProfileManager profiles) => _profiles = profiles;

    public IReadOnlyList<GamePack> All { get { lock (_gate) return _packs.Values.OrderBy(p => p.Game).ThenBy(p => p.Name).ToList(); } }

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _paths = context.Paths;
        _log = context.Logger.For("GamePacks");
        Directory.CreateDirectory(_paths.GamePacks);
        lock (_gate)
        {
            foreach (var b in BuiltInPacks.All()) { b.Validate(); b.BuiltIn = true; _packs[b.Id] = b; }
            foreach (var file in Directory.EnumerateFiles(_paths.GamePacks, "*" + Extension))
            {
                try
                {
                    var p = Read(file);
                    if (_packs.TryGetValue(p.Id, out var e) && e.BuiltIn) continue;
                    _packs[p.Id] = p;
                }
                catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or InvalidDataException)
                {
                    _log.Warn($"GamePack ignorado ({Path.GetFileName(file)}): {ex.Message}");
                }
            }
        }
        _log.Info($"{_packs.Count} GamePack(s).");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    private static GamePack Read(string file)
    {
        var p = JsonFileStore.Load<GamePack>(file) ?? throw new InvalidDataException("Arquivo vazio.");
        p.Validate();
        return p;
    }

    /// <summary>Installs (or updates) a pack from a file. Built-in ids cannot be replaced.</summary>
    public GamePack Install(string file)
    {
        var p = Read(file);
        lock (_gate)
        {
            if (_packs.TryGetValue(p.Id, out var e) && e.BuiltIn) throw new ArgumentException("Esse Id pertence a um GamePack interno.");
            _packs[p.Id] = p;
            JsonFileStore.Save(Path.Combine(_paths!.GamePacks, p.Id + Extension), p);
        }
        _log.Info($"GamePack instalado: {p.Name} {p.Version}.");
        Changed?.Invoke();
        return p;
    }

    public void Uninstall(string id)
    {
        lock (_gate)
        {
            if (!_packs.TryGetValue(id, out var p)) return;
            if (p.BuiltIn) throw new ArgumentException("GamePacks internos não podem ser removidos.");
            _packs.Remove(id);
            var f = Path.Combine(_paths!.GamePacks, id + Extension);
            if (File.Exists(f)) File.Delete(f);
        }
        Changed?.Invoke();
    }

    public void Export(string id, string path)
    {
        GamePack p;
        lock (_gate) p = _packs.TryGetValue(id, out var x) ? x : throw new ArgumentException("GamePack não encontrado.");
        JsonFileStore.Save(path, p);
    }

    /// <summary>Adds the pack's profiles to the Profile Manager (auto-switch by game). Returns the stored names.</summary>
    public IReadOnlyList<string> Apply(string id, bool activateFirst = false)
    {
        GamePack p;
        lock (_gate) p = _packs.TryGetValue(id, out var x) ? x : throw new ArgumentException("GamePack não encontrado.");
        var names = new List<string>();
        foreach (var prof in p.Profiles)
        {
            var existing = _profiles.Get(prof.Name);
            if (existing is not null && existing.Game == p.Game) { _profiles.Save(prof); names.Add(prof.Name); }
            else names.Add(_profiles.Add(prof));
        }
        if (activateFirst && names.Count > 0) _profiles.Activate(names[0]);
        _log.Info($"GamePack aplicado: {p.Name} → {string.Join(", ", names)}.");
        return names;
    }
}
