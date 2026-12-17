using System.Text;
using System.Text.RegularExpressions;
using Zeus.Scripts.Analysis;
using Zeus.Scripts.Conversion;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.IR;

namespace Zeus.Scripts.Modules;

public sealed record ModuleHistoryEntry(DateTimeOffset At, string Version, string Change);

public sealed class ModuleCompatibility
{
    public string Status { get; set; } = "";              // Complete | Partial
    public string SourceLanguage { get; set; } = "GPC";
    public List<string> OmittedItems { get; set; } = new();
    public List<string> Notes { get; set; } = new();
}

/// <summary>A native ZEUS module generated from a converted script.</summary>
public sealed class ZeusScriptModule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public FunctionCategory Category { get; set; } = FunctionCategory.Utility;
    public List<ScriptParameter> Parameters { get; set; } = new();
    public Dictionary<string, int> Settings { get; set; } = new();
    public List<string> Dependencies { get; set; } = new();
    public ModuleCompatibility Compatibility { get; set; } = new();
    public List<ModuleHistoryEntry> History { get; set; } = new();
    public string SourceSha256 { get; set; } = "";
    public IrModule Ir { get; set; } = new();
}

public sealed record ModuleRequest(string Name, string? Description = null, FunctionCategory? Category = null, bool AllowPartial = false);

public sealed class ModuleGenerationException(string message) : Exception(message);

public static partial class ModuleGenerator
{
    [GeneratedRegex("[^a-z0-9]+")] private static partial Regex NonSlug();

    public static string Slug(string name)
    {
        var norm = name.Normalize(NormalizationForm.FormD);
        var ascii = new string(norm.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        var s = NonSlug().Replace(ascii.ToLowerInvariant(), "-").Trim('-');
        return s.Length == 0 ? "modulo" : s;
    }

    public static ZeusScriptModule Generate(ConversionResult conversion, AnalysisReport analysis, ModuleRequest request,
                                            string sourceSha256, ZeusScriptModule? previous = null)
    {
        if (conversion.Status == ConversionStatus.Blocked || analysis.IsBlocked)
            throw new ModuleGenerationException("Script bloqueado pela política de automação de combate: nenhum módulo é gerado.");
        if (conversion.Module is null || conversion.Status == ConversionStatus.Failed)
            throw new ModuleGenerationException("A conversão falhou; não há IR para gerar o módulo.");
        if (conversion.Status == ConversionStatus.Partial && !request.AllowPartial)
            throw new ModuleGenerationException("Conversão parcial: confirme que deseja gerar o módulo sem os itens omitidos.");
        if (string.IsNullOrWhiteSpace(request.Name)) throw new ModuleGenerationException("Informe um nome para o módulo.");

        var ir = conversion.Module;
        ir.Name = request.Name.Trim();
        var irJson = IrSerializer.Serialize(ir);

        string version;
        string change;
        if (previous is null) { version = "1.0.0"; change = "Módulo criado."; }
        else
        {
            var p = previous.Version.Split('.').Select(x => int.TryParse(x, out var n) ? n : 0).Concat([0, 0, 0]).Take(3).ToArray();
            bool logicChanged = IrSerializer.Serialize(previous.Ir) != irJson;
            version = logicChanged ? $"{p[0]}.{p[1] + 1}.0" : $"{p[0]}.{p[1]}.{p[2] + 1}";
            change = logicChanged ? "Lógica atualizada a partir de nova conversão." : "Metadados atualizados.";
        }

        var category = request.Category ?? analysis.Functions
            .Where(f => f.Kind is not Syntax.FunctionKind.Main and not Syntax.FunctionKind.Init && f.Compatibility is Compatibility.Full or Compatibility.Partial)
            .GroupBy(f => f.Category).OrderByDescending(g => g.Count()).Select(g => (FunctionCategory?)g.Key).FirstOrDefault()
            ?? FunctionCategory.Controller;

        var parameters = analysis.Parameters.Where(p => ir.Parameters.Contains(p.Name)).ToList();
        var settings = previous?.Settings.Where(kv => ir.Parameters.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value)
                       ?? new Dictionary<string, int>();
        foreach (var p in parameters)
            if (!settings.ContainsKey(p.Name))
                settings[p.Name] = p.Type == ParamValueType.Bool ? (p.DefaultValue == "true" ? 1 : 0) : int.TryParse(p.DefaultValue, out var v) ? v : 0;

        bool writesOutputs = Walk(ir).Any(s => s is IrSetOutput or IrRemap or IrUnmap or IrBlock or IrSensitivity) || ir.Remaps.Count > 0;
        var deps = new List<string> { "zeus.input" };
        if (writesOutputs) deps.Add("zeus.controller");
        deps.AddRange(ir.Combos.Select(c => $"sequence:{c.Name}"));
        deps.AddRange(ir.Functions.Select(f => $"function:{f.Name}"));

        var module = new ZeusScriptModule
        {
            Id = previous?.Id ?? "user." + Slug(request.Name),
            Name = ir.Name,
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? $"Gerado a partir de script {ir.SourceLanguage}: {analysis.Functions.Count} bloco(s), {parameters.Count} parâmetro(s)."
                : request.Description.Trim(),
            Version = version,
            Category = category,
            Parameters = parameters,
            Settings = settings,
            Dependencies = deps,
            Compatibility = new ModuleCompatibility
            {
                Status = conversion.Status.ToString(),
                SourceLanguage = ir.SourceLanguage,
                OmittedItems = conversion.Items.Where(i => i.Status == ItemStatus.Omitted).Select(i => $"linha {i.Line}: {i.Original} — {i.Message}").ToList(),
                Notes = writesOutputs
                    ? ["Saída para o jogo requer o Virtual Controller Engine (Fase 4). Até lá, o módulo é testado no Sandbox."]
                    : [],
            },
            History = [.. previous?.History ?? [], new ModuleHistoryEntry(DateTimeOffset.Now, version, change)],
            SourceSha256 = sourceSha256,
            Ir = ir,
        };
        return module;
    }

    private static IEnumerable<IrStmt> Walk(IrModule m)
    {
        IEnumerable<IrStmt> Rec(IEnumerable<IrStmt> list)
        {
            foreach (var s in list)
            {
                yield return s;
                var kids = s switch { IrIf i => i.Then.Concat(i.Else), IrLoop l => l.Body.Concat(l.Step), _ => [] };
                foreach (var k in Rec(kids)) yield return k;
            }
        }
        return Rec(m.Main.Concat(m.Init).Concat(m.Functions.SelectMany(f => f.Body)).Concat(m.Combos.SelectMany(c => c.Body)));
    }
}
