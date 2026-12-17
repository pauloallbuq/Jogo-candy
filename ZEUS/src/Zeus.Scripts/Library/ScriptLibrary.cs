using System.Text.Json;
using Zeus.Core.Configuration;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Import;
using Zeus.Scripts.Modules;

namespace Zeus.Scripts.Library;

public enum LibraryItemKind { Imported, Analyzed, Converted, Module }

public sealed record LibraryVersion(int Number, string Sha256, DateTimeOffset CreatedAt, string Note, int Characters);
public sealed record LibraryHistoryEntry(DateTimeOffset At, string Action, string Detail);

public sealed class LibraryEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public ScriptLanguage Language { get; set; }
    public ScriptFormat Format { get; set; }
    public LibraryItemKind Kind { get; set; }
    public FunctionCategory? Category { get; set; }
    public bool Favorite { get; set; }
    public List<string> Tags { get; set; } = new();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int CurrentVersion { get; set; }
    public List<LibraryVersion> Versions { get; set; } = new();
    public List<LibraryHistoryEntry> History { get; set; } = new();
    public string? ModuleId { get; set; }
    public string? ModuleVersion { get; set; }
    public string? LastStatus { get; set; }
    public Dictionary<string, string> ParameterValues { get; set; } = new();
}

public sealed class LibraryIndex
{
    public int SchemaVersion { get; set; } = 1;
    public List<LibraryEntry> Entries { get; set; } = new();
}

public sealed record LibraryQuery(string? Text = null, LibraryItemKind? Kind = null, ScriptLanguage? Language = null,
                                  FunctionCategory? Category = null, bool FavoritesOnly = false);

/// <summary>
/// Local script library in %APPDATA%\ZEUS\scripts (ZEUS <see cref="AppPaths.Scripts"/>), persisted with the
/// Core's atomic <see cref="JsonFileStore"/>. Each entry keeps every saved version, an autosave draft,
/// its history and, once generated, its module.
/// </summary>
public sealed class ScriptLibrary
{
    public const string BundleFormat = "zeus-script-bundle/1";
    private readonly string _root;
    private readonly string _backups;
    private readonly string _indexFile;
    private readonly object _gate = new();
    private LibraryIndex _index;

    public event Action? Changed;

    public ScriptLibrary(AppPaths paths)
    {
        _root = paths.Scripts;
        _backups = Path.Combine(paths.Backups, "scripts");
        Directory.CreateDirectory(_root);
        _indexFile = Path.Combine(_root, "index.json");
        _index = JsonFileStore.Load<LibraryIndex>(_indexFile) ?? new LibraryIndex();
    }

    public IReadOnlyList<LibraryEntry> Entries { get { lock (_gate) return _index.Entries.ToList(); } }

    public LibraryEntry? Get(string id) { lock (_gate) return _index.Entries.FirstOrDefault(e => e.Id == id); }

    private string Dir(string id)
    {
        if (id.Length == 0 || id.Any(c => !char.IsLetterOrDigit(c))) throw new ArgumentException("Id inválido.", nameof(id));
        return Path.Combine(_root, id);
    }

    private static string Ext(LibraryEntry e) => e.Language switch
    {
        ScriptLanguage.Gpc => ".gpc", ScriptLanguage.Lua => ".lua", ScriptLanguage.JavaScript => ".js", ScriptLanguage.Json => ".json", _ => ".txt",
    };

    private void Persist()
    {
        JsonFileStore.Save(_indexFile, _index);
        Changed?.Invoke();
    }

    /// <summary>Adds an imported document. Importing identical content again returns the existing entry.</summary>
    public LibraryEntry Add(ScriptDocument doc)
    {
        lock (_gate)
        {
            var existing = _index.Entries.FirstOrDefault(e => e.Versions.Any(v => v.Sha256 == doc.Integrity.Sha256));
            if (existing is not null)
            {
                existing.History.Add(new LibraryHistoryEntry(DateTimeOffset.Now, "Reimportado", doc.SourcePath ?? "colado"));
                Persist();
                return existing;
            }
            var now = DateTimeOffset.Now;
            var e = new LibraryEntry
            {
                Id = Guid.NewGuid().ToString("N")[..12], Name = doc.Name, Language = doc.Language, Format = doc.Format,
                Kind = LibraryItemKind.Imported, CreatedAt = now, UpdatedAt = now,
            };
            Directory.CreateDirectory(Dir(e.Id));
            WriteVersion(e, doc.Content, "Importado" + (doc.SourcePath is null ? " (colado)" : $" de {Path.GetFileName(doc.SourcePath)}"));
            e.History.Add(new LibraryHistoryEntry(now, "Importado", $"{doc.Language}, {doc.Integrity.Lines} linhas, sha256 {doc.Integrity.Sha256[..12]}"));
            _index.Entries.Add(e);
            Persist();
            return e;
        }
    }

    private void WriteVersion(LibraryEntry e, string content, string note)
    {
        int n = e.CurrentVersion + 1;
        File.WriteAllText(Path.Combine(Dir(e.Id), $"v{n}{Ext(e)}"), content);
        e.Versions.Add(new LibraryVersion(n, ScriptDocument.Hash(content), DateTimeOffset.Now, note, content.Length));
        e.CurrentVersion = n;
        e.UpdatedAt = DateTimeOffset.Now;
    }

    /// <summary>Saves a new version if the content changed. Returns the current version number.</summary>
    public int SaveVersion(string id, string content, string note = "Salvo no editor")
    {
        content = content.Replace("\r\n", "\n");   // the Windows editor yields CRLF; versions are stored with LF
        lock (_gate)
        {
            var e = Get(id) ?? throw new KeyNotFoundException(id);
            if (e.Versions.LastOrDefault()?.Sha256 == ScriptDocument.Hash(content)) return e.CurrentVersion;
            WriteVersion(e, content, note);
            e.History.Add(new LibraryHistoryEntry(DateTimeOffset.Now, "Nova versão", $"v{e.CurrentVersion}: {note}"));
            ClearDraftCore(e);
            Persist();
            return e.CurrentVersion;
        }
    }

    public string ReadVersion(string id, int? version = null)
    {
        var e = Get(id) ?? throw new KeyNotFoundException(id);
        return File.ReadAllText(Path.Combine(Dir(id), $"v{version ?? e.CurrentVersion}{Ext(e)}"));
    }

    public void SaveDraft(string id, string content)
    {
        var e = Get(id) ?? throw new KeyNotFoundException(id);
        var file = Path.Combine(Dir(id), "draft" + Ext(e));
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, file, overwrite: true);
    }

    public string? ReadDraft(string id)
    {
        var e = Get(id) ?? throw new KeyNotFoundException(id);
        var file = Path.Combine(Dir(id), "draft" + Ext(e));
        return File.Exists(file) ? File.ReadAllText(file) : null;
    }

    private void ClearDraftCore(LibraryEntry e)
    {
        var file = Path.Combine(Dir(e.Id), "draft" + Ext(e));
        if (File.Exists(file)) File.Delete(file);
    }

    public void Update(string id, Action<LibraryEntry> change, string? historyAction = null, string? detail = null)
    {
        lock (_gate)
        {
            var e = Get(id) ?? throw new KeyNotFoundException(id);
            change(e);
            e.UpdatedAt = DateTimeOffset.Now;
            if (historyAction is not null) e.History.Add(new LibraryHistoryEntry(DateTimeOffset.Now, historyAction, detail ?? ""));
            Persist();
        }
    }

    public void SaveModule(string id, ZeusScriptModule module)
    {
        lock (_gate)
        {
            var e = Get(id) ?? throw new KeyNotFoundException(id);
            JsonFileStore.Save(Path.Combine(Dir(id), "module.json"), module);
            e.Kind = LibraryItemKind.Module;
            e.ModuleId = module.Id;
            e.ModuleVersion = module.Version;
            e.Category = module.Category;
            e.UpdatedAt = DateTimeOffset.Now;
            e.History.Add(new LibraryHistoryEntry(DateTimeOffset.Now, "Módulo gerado", $"{module.Id} v{module.Version}"));
            Persist();
        }
    }

    public ZeusScriptModule? ReadModule(string id) => JsonFileStore.Load<ZeusScriptModule>(Path.Combine(Dir(id), "module.json"));

    public IReadOnlyList<LibraryEntry> Search(LibraryQuery q)
    {
        IEnumerable<LibraryEntry> r = Entries;
        if (!string.IsNullOrWhiteSpace(q.Text))
        {
            var t = q.Text.Trim();
            r = r.Where(e => e.Name.Contains(t, StringComparison.OrdinalIgnoreCase)
                             || e.Tags.Any(x => x.Contains(t, StringComparison.OrdinalIgnoreCase))
                             || (e.ModuleId?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (q.Kind is { } k) r = r.Where(e => e.Kind == k);
        if (q.Language is { } l) r = r.Where(e => e.Language == l);
        if (q.Category is { } c) r = r.Where(e => e.Category == c);
        if (q.FavoritesOnly) r = r.Where(e => e.Favorite);
        return r.OrderByDescending(e => e.Favorite).ThenByDescending(e => e.UpdatedAt).ToList();
    }

    // ---------- export / import / delete ----------
    private sealed class Bundle
    {
        public string Format { get; set; } = BundleFormat;
        public LibraryEntry Entry { get; set; } = new();
        public Dictionary<int, string> Versions { get; set; } = new();
        public ZeusScriptModule? Module { get; set; }
    }

    public void Export(string id, string path)
    {
        var e = Get(id) ?? throw new KeyNotFoundException(id);
        var b = new Bundle { Entry = e, Module = ReadModule(id) };
        foreach (var v in e.Versions) b.Versions[v.Number] = ReadVersion(id, v.Number);
        JsonFileStore.Save(path, b);
        Update(id, _ => { }, "Exportado", Path.GetFileName(path));
    }

    public LibraryEntry ImportBundle(string path)
    {
        var b = JsonFileStore.Load<Bundle>(path) ?? throw new InvalidDataException("Arquivo de exportação inválido.");
        if (b.Format != BundleFormat) throw new InvalidDataException($"Formato desconhecido: {b.Format}.");
        lock (_gate)
        {
            var e = b.Entry;
            e.Id = Guid.NewGuid().ToString("N")[..12];
            Directory.CreateDirectory(Dir(e.Id));
            foreach (var v in e.Versions)
            {
                if (!b.Versions.TryGetValue(v.Number, out var content)) throw new InvalidDataException($"Versão {v.Number} ausente.");
                if (ScriptDocument.Hash(content) != v.Sha256) throw new InvalidDataException($"Versão {v.Number} corrompida (hash diferente).");
                File.WriteAllText(Path.Combine(Dir(e.Id), $"v{v.Number}{Ext(e)}"), content);
            }
            if (b.Module is not null) JsonFileStore.Save(Path.Combine(Dir(e.Id), "module.json"), b.Module);
            e.History.Add(new LibraryHistoryEntry(DateTimeOffset.Now, "Importado de pacote", Path.GetFileName(path)));
            _index.Entries.Add(e);
            Persist();
            return e;
        }
    }

    /// <summary>Removes the entry; its folder is moved to backups/scripts so it can be recovered.</summary>
    public void Delete(string id)
    {
        lock (_gate)
        {
            var e = Get(id) ?? throw new KeyNotFoundException(id);
            Directory.CreateDirectory(_backups);
            var target = Path.Combine(_backups, $"{id}-{DateTime.Now:yyyyMMddHHmmss}");
            if (Directory.Exists(Dir(id))) Directory.Move(Dir(id), target);
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "entry.json"), JsonSerializer.Serialize(e, JsonFileStore.Options));
            _index.Entries.Remove(e);
            Persist();
        }
    }
}
