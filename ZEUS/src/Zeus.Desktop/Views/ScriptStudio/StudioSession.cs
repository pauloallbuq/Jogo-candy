using System.Globalization;
using Zeus.Scripts.Analysis;
using Zeus.Scripts.Conversion;
using Zeus.Scripts.Library;
using Zeus.Scripts.Modules;
using Studio = Zeus.Scripts.ScriptStudio;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>
/// The script currently open in Script Studio, shared by every tab. All work is delegated to the
/// <see cref="Studio"/> module; this class only keeps the current results together.
/// </summary>
internal sealed class StudioSession
{
    private readonly Studio _studio;

    public StudioSession(Studio studio) => _studio = studio;

    public Studio Studio => _studio;
    public ScriptLibrary Library => _studio.Library;

    public string? EntryId { get; private set; }
    public LibraryEntry? Entry => EntryId is null ? null : Library.Get(EntryId);
    public string Content { get; private set; } = "";
    public bool Dirty { get; private set; }
    public AnalysisReport? Report { get; private set; }
    public ConversionResult? Conversion { get; private set; }
    public ZeusScriptModule? Module { get; private set; }

    /// <summary>Raised after any state change. <c>source</c> is the object that caused it (to avoid feedback loops).</summary>
    public event Action<object?>? Changed;

    private void Raise(object? source = null) => Changed?.Invoke(source);

    public void Open(string entryId)
    {
        var entry = Library.Get(entryId) ?? throw new KeyNotFoundException("Script não encontrado na biblioteca.");
        EntryId = entry.Id;
        var draft = Library.ReadDraft(entry.Id);
        Content = draft ?? Library.ReadVersion(entry.Id);
        Dirty = draft is not null;
        Report = null;
        Conversion = null;
        Module = Library.ReadModule(entry.Id);
        Raise();
    }

    public void OpenVersion(int version)
    {
        if (EntryId is null) return;
        Content = Library.ReadVersion(EntryId, version);
        Dirty = true;
        Report = null;
        Conversion = null;
        Raise();
    }

    public void SetContent(string text, object? source)
    {
        if (text == Content) return;
        Content = text;
        Dirty = true;
        Report = null;        // results no longer match the text
        Conversion = null;
        Raise(source);
    }

    public void SaveDraft()
    {
        if (EntryId is not null && Dirty) Library.SaveDraft(EntryId, Content);
    }

    public int SaveVersion(string note)
    {
        var id = EntryId ?? throw new InvalidOperationException("Nenhum script aberto.");
        int v = Library.SaveVersion(id, Content, note);
        Dirty = false;
        Raise();
        return v;
    }

    public AnalysisReport Analyze()
    {
        var id = EntryId ?? throw new InvalidOperationException("Nenhum script aberto.");
        Report = _studio.Analyze(id, Content);
        Conversion = null;
        Raise();
        return Report;
    }

    /// <summary>The current report, analysing first if needed (without raising <see cref="Changed"/>; used while a tab refreshes).</summary>
    public AnalysisReport? EnsureReport()
    {
        if (Report is not null || EntryId is null) return Report;
        Report = _studio.Analyze(EntryId, Content);
        return Report;
    }

    public ConversionResult Convert()
    {
        var id = EntryId ?? throw new InvalidOperationException("Nenhum script aberto.");
        Report ??= _studio.Analyze(id, Content);
        Conversion = _studio.Convert(id, Report);
        Raise();
        return Conversion;
    }

    public ZeusScriptModule Generate(ModuleRequest request)
    {
        var id = EntryId ?? throw new InvalidOperationException("Nenhum script aberto.");
        if (Conversion is null) Convert();
        Module = _studio.GenerateModule(id, Content, Report!, Conversion!, request);
        Dirty = false;
        Raise();
        return Module;
    }

    /// <summary>Parameter values chosen in the Parameter Manager (stored on the library entry).</summary>
    public IReadOnlyDictionary<string, string> ParameterValues => Entry?.ParameterValues ?? new Dictionary<string, string>();

    /// <summary>Stores a chosen value on the library entry. Module defaults stay unchanged; <see cref="SandboxParameters"/> applies the choice on top.</summary>
    public void SetParameter(string name, string value)
    {
        if (EntryId is null) return;
        Library.Update(EntryId, e => e.ParameterValues[name] = value);
    }

    public void ResetParameters()
    {
        if (EntryId is null) return;
        Library.Update(EntryId, e => e.ParameterValues.Clear(), "Parâmetros", "Valores padrão restaurados");
        Raise();
    }

    /// <summary>Values for the sandbox: chosen values over module defaults, as integers (GPC scale).</summary>
    public Dictionary<string, int> SandboxParameters()
    {
        var result = new Dictionary<string, int>(Module?.Settings ?? new Dictionary<string, int>());
        foreach (var (k, v) in ParameterValues)
        {
            if (!result.ContainsKey(k)) continue;
            if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) result[k] = i;
            else if (bool.TryParse(v, out bool b)) result[k] = b ? 1 : 0;
        }
        return result;
    }

    public void Closed(string entryId)
    {
        if (EntryId != entryId) return;
        EntryId = null;
        Content = "";
        Dirty = false;
        Report = null;
        Conversion = null;
        Module = null;
        Raise();
    }

    public void NotifyLibraryChanged() => Raise();
}
