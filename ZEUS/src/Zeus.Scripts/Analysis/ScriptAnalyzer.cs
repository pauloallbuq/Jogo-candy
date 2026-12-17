using System.Text.Json;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Import;
using Zeus.Scripts.Structural;
using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Analysis;

/// <summary>Entry point: parses a document with the right front-end and builds the full analysis report.</summary>
public static class ScriptAnalyzer
{
    public static AnalysisReport Analyze(ScriptDocument doc) => Analyze(doc.Content, doc.Language);

    public static AnalysisReport Analyze(string content, ScriptLanguage language) => language switch
    {
        ScriptLanguage.Gpc => AnalyzeGpc(content),
        ScriptLanguage.Lua => AnalyzeStructural(LuaParser.Parse(content, out var d1), d1, language),
        ScriptLanguage.JavaScript => AnalyzeStructural(JsParser.Parse(content, out var d2), d2, language),
        ScriptLanguage.Json => AnalyzeJson(content),
        _ => Empty(language, [new Diagnostic(DiagnosticSeverity.Info, "ANA000", "Texto simples: nenhuma linguagem reconhecida para análise.", default)]),
    };

    private static AnalysisReport Empty(ScriptLanguage l, List<Diagnostic> d) =>
        new(l, null, d, [], [], [], [], [], [], [], 0, 0);

    // ---------------- GPC ----------------
    public static AnalysisReport AnalyzeGpc(string content)
    {
        var program = GpcParser.Parse(content, out var diagnostics);
        var sym = new GpcSymbols(program);
        var violations = CombatPolicy.Check(program, sym);
        var findings = new List<Finding>();
        var symbols = new List<SymbolInfo>();
        var events = new List<EventInfo>();

        foreach (var d in diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
            findings.Add(new Finding(FindingKind.Syntax, DiagnosticSeverity.Error, d.Message, d.Code, d.Span));
        foreach (var u in AstWalker.Descendants(program).OfType<UnknownNode>())
            findings.Add(new Finding(FindingKind.Syntax, DiagnosticSeverity.Error, $"Trecho não interpretado ({u.Reason}): {Trim(u.Text)}", u.Text, u.Span));

        foreach (var (name, value) in sym.Defines)
            symbols.Add(new SymbolInfo(name, SymbolKind.Define, "define", AstPrinter.Print(value), true, "global", value.Span));
        foreach (var v in sym.Globals.Values)
            symbols.Add(Symbol(v, "global"));

        var functions = new List<FunctionInfo>();
        foreach (var f in program.Items.OfType<FunctionNode>())
        {
            var locals = new HashSet<string>(f.Parameters, StringComparer.Ordinal);
            foreach (var v in AstWalker.Descendants(f.Body).OfType<VarDeclNode>())
            {
                locals.Add(v.Name);
                symbols.Add(Symbol(v, f.Kind is FunctionKind.Main or FunctionKind.Init ? f.Kind.ToString().ToLowerInvariant() : f.Name));
            }
            foreach (var p in f.Parameters)
                symbols.Add(new SymbolInfo(p, SymbolKind.Parameter, "int", null, false, f.Name, f.Span));

            var calls = AstWalker.Descendants(f.Body).OfType<CallExpr>().ToList();
            var builtins = new List<string>();
            var deps = new List<string>();
            var notes = new List<string>();
            var support = BuiltinSupport.Supported;

            foreach (var c in calls)
            {
                var n = c.CalleeName ?? "?";
                if (GpcCatalog.Builtins.TryGetValue(n, out var b))
                {
                    builtins.Add(n);
                    if (b.Support > support) support = b.Support;
                    if (b.Support != BuiltinSupport.Supported)
                        findings.Add(new Finding(
                            b.Support switch { BuiltinSupport.HardwareSpecific => FindingKind.HardwareSpecific, BuiltinSupport.Partial => FindingKind.Partial, _ => FindingKind.Unsupported },
                            b.Support == BuiltinSupport.Partial ? DiagnosticSeverity.Info : DiagnosticSeverity.Warning,
                            $"{n}: {b.Description}", n, c.Span));
                    if (n is "combo_run" or "combo_stop" or "combo_restart" or "call" or "combo_running" or "combo_stopped" && c.Args.FirstOrDefault() is Ident ci)
                    {
                        deps.Add("combo " + ci.Name);
                        if (!sym.Combos.ContainsKey(ci.Name))
                            findings.Add(new Finding(FindingKind.UnknownIdentifier, DiagnosticSeverity.Error, $"Combo '{ci.Name}' não existe.", ci.Name, ci.Span));
                    }
                    if (n is "event_press" or "event_release" && c.Args.FirstOrDefault() is { } arg)
                        events.Add(new EventInfo(n, ControlName(arg, sym), f.Name, c.Span));
                }
                else if (sym.Functions.ContainsKey(n)) deps.Add("function " + n);
                else
                {
                    findings.Add(new Finding(FindingKind.UnknownCommand, DiagnosticSeverity.Error, $"Comando desconhecido '{n}' — não será convertido.", n, c.Span));
                    support = BuiltinSupport.Unsupported;
                    notes.Add($"comando desconhecido {n}");
                }
            }

            foreach (var id in AstWalker.Descendants(f.Body).OfType<Ident>())
            {
                if (calls.Any(c => ReferenceEquals(c.Callee, id))) continue;
                if (!sym.IsKnownName(id.Name, locals))
                    findings.Add(new Finding(FindingKind.UnknownIdentifier, DiagnosticSeverity.Warning, $"Identificador desconhecido '{id.Name}'.", id.Name, id.Span));
            }

            bool blocked = violations.Any(v => v.Span.Offset >= f.Span.Offset && v.Span.Offset <= f.Body.Span.Offset + f.Body.Span.Length);
            bool hasUnknownNodes = AstWalker.Descendants(f.Body).OfType<UnknownNode>().Any();
            var compat = blocked ? Compatibility.Blocked
                : hasUnknownNodes ? Compatibility.Partial
                : support switch
                {
                    BuiltinSupport.Supported => Compatibility.Full,
                    BuiltinSupport.Partial => Compatibility.Partial,
                    _ when builtins.All(b => GpcCatalog.Builtins[b].Support is BuiltinSupport.HardwareSpecific or BuiltinSupport.Unsupported) && builtins.Count > 0 => Compatibility.Incompatible,
                    _ => Compatibility.Partial,
                };
            if (blocked) notes.Add("contém automação de combate (bloqueado)");

            if (f.Kind == FunctionKind.Main) events.Insert(0, new EventInfo("main", "executa a cada iteração", "main", f.Span));
            if (f.Kind == FunctionKind.Init) events.Insert(0, new EventInfo("init", "executa uma vez ao carregar", "init", f.Span));
            if (f.Kind == FunctionKind.Combo) events.Add(new EventInfo("combo", f.Name, f.Name, f.Span));

            functions.Add(new FunctionInfo(
                f.Kind is FunctionKind.Main or FunctionKind.Init ? f.Kind.ToString().ToLowerInvariant() : f.Name,
                f.Kind, Categorize(f, builtins, sym), Describe(f, calls, builtins, sym),
                f.Parameters, f.Parameters.Select(_ => (string?)null).ToList(),
                deps.Distinct().ToList(), builtins.Distinct().ToList(), compat,
                compat is Compatibility.Full or Compatibility.Partial, string.Join("; ", notes.Distinct()), f.Span));
        }

        var all = AstWalker.Descendants(program).ToList();
        var parameters = ParameterExtractor.FromGpc(program, sym);
        return new AnalysisReport(ScriptLanguage.Gpc, program, diagnostics, functions, symbols, events,
            [], DedupeFindings(findings), parameters, violations,
            all.Count(n => n is IfNode or ConditionalExpr), all.Count(n => n is WhileNode or ForNode));
    }

    private static List<Finding> DedupeFindings(List<Finding> f) =>
        f.GroupBy(x => (x.Kind, x.Span.Offset, x.Subject)).Select(g => g.First()).OrderBy(x => x.Span.Offset).ToList();

    private static string Trim(string s) => s.Length > 60 ? s[..60] + "…" : s.Replace('\n', ' ');

    private static SymbolInfo Symbol(VarDeclNode v, string scope) => new(v.Name,
        v.IsArray ? SymbolKind.Array : v.IsConst ? SymbolKind.Constant : SymbolKind.Variable, v.TypeName,
        v.Init is not null ? AstPrinter.Print(v.Init) : v.ArrayInit is { } ai ? $"{{{string.Join(", ", ai.Take(8).Select(AstPrinter.Print))}{(ai.Count > 8 ? ", …" : "")}}}" : null,
        v.IsGlobal, scope, v.Span);

    private static string ControlName(Expr e, GpcSymbols sym) =>
        sym.ResolveControl(e) is { } c ? $"{AstPrinter.Print(e)} ({c})" : AstPrinter.Print(e);

    private static FunctionCategory Categorize(FunctionNode f, List<string> builtins, GpcSymbols sym)
    {
        if (f.Kind is FunctionKind.Main or FunctionKind.Init) return FunctionCategory.Event;
        if (builtins.Count == 0) return FunctionCategory.Utility;
        if (builtins.Contains("sensitivity")) return FunctionCategory.Sensitivity;
        if (builtins.Any(b => b is "deadzone" or "stickize")) return FunctionCategory.Calibration;
        if (builtins.Any(b => b is "set_val" or "remap" or "swap" or "unmap" or "block")) return FunctionCategory.Controller;
        return builtins.GroupBy(b => GpcCatalog.Builtins[b].Category).OrderByDescending(g => g.Count()).First().Key;
    }

    private static string Describe(FunctionNode f, List<CallExpr> calls, List<string> builtins, GpcSymbols sym)
    {
        var parts = new List<string>();
        var writes = calls.Where(c => c.CalleeName == "set_val" && c.Args.Count > 0)
            .Select(c => sym.ResolveControl(c.Args[0])?.ToString() ?? AstPrinter.Print(c.Args[0])).Distinct().ToList();
        var reads = calls.Where(c => c.CalleeName is "get_val" or "event_press" or "event_release" or "get_ptime" && c.Args.Count > 0)
            .Select(c => sym.ResolveControl(c.Args[0])?.ToString() ?? AstPrinter.Print(c.Args[0])).Distinct().ToList();
        int waits = calls.Count(c => c.CalleeName == "wait");
        string kind = f.Kind switch
        {
            FunctionKind.Main => "Laço principal",
            FunctionKind.Init => "Inicialização",
            FunctionKind.Combo => "Sequência temporizada (combo)",
            _ => $"Função com {f.Parameters.Count} parâmetro(s)",
        };
        parts.Add(kind);
        if (reads.Count > 0) parts.Add($"lê {string.Join(", ", reads)}");
        if (writes.Count > 0) parts.Add($"altera {string.Join(", ", writes)}");
        if (waits > 0) parts.Add($"{waits} espera(s)");
        var remaps = calls.Count(c => c.CalleeName is "remap" or "swap" or "unmap");
        if (remaps > 0) parts.Add($"{remaps} remapeamento(s)");
        if (AstWalker.Descendants(f.Body).OfType<ReturnNode>().Any(r => r.Value is not null)) parts.Add("retorna valor");
        return string.Join("; ", parts) + ".";
    }

    // ---------------- Lua / JavaScript ----------------
    private static AnalysisReport AnalyzeStructural(ProgramNode program, List<Diagnostic> diagnostics, ScriptLanguage language)
    {
        var all = AstWalker.Descendants(program).ToList();
        var funcs = all.OfType<FunctionNode>().ToList();
        var declaredFns = new HashSet<string>(funcs.Select(f => f.Name), StringComparer.Ordinal);
        var functions = funcs.Select(f =>
        {
            var calls = AstWalker.Descendants(f.Body).OfType<CallExpr>().Select(c => c.CalleeName).Where(n => n is not null).Cast<string>().Distinct().ToList();
            var deps = calls.Where(declaredFns.Contains).Select(n => "function " + n).ToList();
            return new FunctionInfo(f.Name, f.Kind, FunctionCategory.Other,
                $"{(f.Kind == FunctionKind.Arrow ? "Arrow function" : "Função")} com {f.Parameters.Count} parâmetro(s); chama {calls.Count} função(ões).",
                f.Parameters, f.Defaults.Select(d => d is null ? null : AstPrinter.Print(d)).ToList(), deps, calls.Where(c => !declaredFns.Contains(c)).ToList(),
                Compatibility.AnalysisOnly, false, $"{language} é apenas analisado; conversão disponível para GPC.", f.Span);
        }).ToList();

        var symbols = all.OfType<VarDeclNode>().Select(v => new SymbolInfo(v.Name, v.IsConst ? SymbolKind.Constant : SymbolKind.Variable,
            v.TypeName, v.Init is null ? null : AstPrinter.Print(v.Init), v.IsGlobal, v.IsGlobal ? "global" : "local", v.Span))
            .Concat(funcs.SelectMany(f => f.Parameters.Select(p => new SymbolInfo(p, SymbolKind.Parameter, "", null, false, f.Name, f.Span))))
            .ToList();

        var findings = all.OfType<UnknownNode>()
            .Select(u => new Finding(FindingKind.Syntax, DiagnosticSeverity.Warning, $"Trecho fora do subconjunto analisado: {Trim(u.Text)}", u.Text, u.Span))
            .ToList();
        var deps = all.OfType<ImportNode>().Select(i => i.Module)
            // require("x") (Lua/CommonJS) and dynamic import("x") are ordinary calls in the AST.
            .Concat(all.OfType<CallExpr>()
                .Where(c => c.CalleeName is "require" or "import" && c.Args.Count == 1 && c.Args[0] is StringLit)
                .Select(c => ((StringLit)c.Args[0]).Value))
            .Distinct().ToList();
        var events = all.OfType<CallExpr>()
            .Where(c => c.CalleeName is { } n && (n.EndsWith("addEventListener") || n.EndsWith(".on") || n == "setInterval" || n == "setTimeout"))
            .Select(c => new EventInfo(c.CalleeName!, c.Args.FirstOrDefault() is { } a ? AstPrinter.Print(a) : "", "", c.Span)).ToList();

        return new AnalysisReport(language, program, diagnostics, functions, symbols, events, deps, findings,
            ParameterExtractor.FromStructural(program), [],
            all.Count(n => n is IfNode or ConditionalExpr), all.Count(n => n is WhileNode or ForNode));
    }

    // ---------------- JSON ----------------
    private static AnalysisReport AnalyzeJson(string content)
    {
        try
        {
            var parameters = ParameterExtractor.FromJson(content);
            var symbols = parameters.Select(p => new SymbolInfo(p.Name, SymbolKind.Variable, p.Type.ToString(), p.DefaultValue, true, "json", default)).ToList();
            return new AnalysisReport(ScriptLanguage.Json, null, [], [], symbols, [], [], [], parameters, [], 0, 0);
        }
        catch (JsonException ex)
        {
            return Empty(ScriptLanguage.Json, [new Diagnostic(DiagnosticSeverity.Error, "JSON001", ex.Message, default)]);
        }
    }
}
