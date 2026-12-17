using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Scripts.Analysis;
using Zeus.Scripts.Conversion;
using Zeus.Scripts.Import;
using Zeus.Scripts.Library;
using Zeus.Scripts.Modules;
using Zeus.Scripts.Sandbox;

namespace Zeus.Scripts;

public sealed record ScriptImported(string EntryId, string Name, ScriptLanguage Language);
public sealed record ScriptModuleGenerated(string EntryId, string ModuleId, string Version);

/// <summary>
/// Script Studio module ("zeus.scripts"): import → analyse → convert → generate module → test in sandbox.
/// Uses ZEUS Core services (logger, event bus, AppPaths, JsonFileStore) and stores everything locally.
/// </summary>
public sealed class ScriptStudio : IZeusModule
{
    public const string ModuleId = "zeus.scripts";
    private ModuleContext? _ctx;
    private SourceLogger _log;
    private readonly SandboxOptions _sandboxOptions;

    public string Id => ModuleId;
    public string DisplayName => "Script Studio";
    public IReadOnlyList<string> DependsOn => [];

    public ScriptLibrary Library { get; private set; } = null!;
    public SandboxRunner Sandbox { get; }

    public ScriptStudio(SandboxOptions? sandboxOptions = null)
    {
        _sandboxOptions = sandboxOptions ?? new SandboxOptions();
        Sandbox = new SandboxRunner(_sandboxOptions);
    }

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _ctx = context;
        _log = context.Logger.For("Scripts");
        Library = new ScriptLibrary(context.Paths);
        _log.Info($"Biblioteca carregada: {Library.Entries.Count} script(s). Sandbox: {(Sandbox.FindHost() is null ? "host NÃO encontrado" : "pronto")}.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    public (ScriptDocument Document, LibraryEntry Entry) ImportFile(string path) => Store(ScriptImporter.FromFile(path));
    public (ScriptDocument Document, LibraryEntry Entry) ImportPaste(string text, string? name = null) => Store(ScriptImporter.FromPaste(text, name));

    private (ScriptDocument, LibraryEntry) Store(ScriptDocument doc)
    {
        var entry = Library.Add(doc);
        _log.Info($"Importado '{doc.Name}' ({doc.Language}, confiança {doc.Detection.Confidence:P0}, {doc.Integrity.Lines} linhas).");
        foreach (var p in doc.Integrity.Problems) _log.Warn($"'{doc.Name}': {p}");
        _ctx?.Events.Publish(new ScriptImported(entry.Id, entry.Name, doc.Language));
        return (doc, entry);
    }

    public AnalysisReport Analyze(string entryId, string content)
    {
        var entry = Library.Get(entryId) ?? throw new KeyNotFoundException(entryId);
        var report = ScriptAnalyzer.Analyze(content, entry.Language);
        string status = report.IsBlocked ? "Bloqueado (automação de combate)"
            : report.HasSyntaxErrors ? "Erros de sintaxe"
            : $"{report.Functions.Count} função(ões), {report.Parameters.Count} parâmetro(s)";
        Library.Update(entryId, e =>
        {
            if (e.Kind == LibraryItemKind.Imported) e.Kind = LibraryItemKind.Analyzed;
            e.LastStatus = status;
            if (e.Category is null && report.Functions.FirstOrDefault(f => f.Kind is not Syntax.FunctionKind.Main and not Syntax.FunctionKind.Init) is { } f0) e.Category = f0.Category;
        }, "Analisado", status);
        if (report.IsBlocked) _log.Warn($"'{entry.Name}': {report.PolicyViolations.Count} ocorrência(s) de automação de combate; conversão bloqueada.");
        return report;
    }

    public ConversionResult Convert(string entryId, AnalysisReport report)
    {
        var entry = Library.Get(entryId) ?? throw new KeyNotFoundException(entryId);
        var result = GpcConverter.Convert(report, entry.Name);
        Library.Update(entryId, e =>
        {
            if (result.Status is ConversionStatus.Complete or ConversionStatus.Partial && e.Kind != LibraryItemKind.Module) e.Kind = LibraryItemKind.Converted;
            e.LastStatus = result.Summary;
        }, "Convertido", result.Summary);
        _log.Info($"Conversão de '{entry.Name}': {result.Status}.");
        return result;
    }

    public ZeusScriptModule GenerateModule(string entryId, string content, AnalysisReport report, ConversionResult conversion, ModuleRequest request)
    {
        var previous = Library.ReadModule(entryId);
        var module = ModuleGenerator.Generate(conversion, report, request, ScriptDocument.Hash(content), previous);
        Library.SaveVersion(entryId, content, $"Fonte do módulo v{module.Version}");
        Library.SaveModule(entryId, module);
        _log.Info($"Módulo {module.Id} v{module.Version} gerado ({module.Compatibility.Status}).");
        _ctx?.Events.Publish(new ScriptModuleGenerated(entryId, module.Id, module.Version));
        return module;
    }

    public async Task<SandboxResult> RunSandboxAsync(ZeusScriptModule module, string timeline, IReadOnlyDictionary<string, int>? parameters, CancellationToken ct)
    {
        var request = new SandboxRequest
        {
            Module = module.Ir,
            Parameters = new Dictionary<string, int>(parameters ?? module.Settings),
            Frames = SandboxTimeline.Parse(timeline),
        };
        var result = await Sandbox.RunAsync(request, ct).ConfigureAwait(false);
        var msg = $"Sandbox '{module.Name}': {result.Status} — {result.Message}";
        if (result.Status == SandboxStatus.Ok) _log.Info(msg); else _log.Warn(msg);
        return result;
    }
}
