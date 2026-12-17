using Zeus.Scripts.Analysis;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.IR;
using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Conversion;

public enum ConversionStatus { Complete, Partial, Blocked, Failed }
public enum ItemStatus { Converted, Partial, Omitted, Blocked }

public sealed record ConversionItem(ItemStatus Status, int Line, string Original, string? Converted, string Message);

public sealed record ConversionResult(ConversionStatus Status, IrModule? Module, IReadOnlyList<ConversionItem> Items, string? IrText)
{
    public int Converted => Items.Count(i => i.Status == ItemStatus.Converted);
    public int Omitted => Items.Count(i => i.Status == ItemStatus.Omitted);
    public string Summary => Status switch
    {
        ConversionStatus.Blocked => "Bloqueado: o script contém automação de combate. Nada foi convertido.",
        ConversionStatus.Failed => "Falhou: o script tem erros de sintaxe ou nenhuma parte convertível.",
        ConversionStatus.Partial => $"Conversão parcial: {Converted} item(ns) convertido(s), {Omitted} omitido(s). Veja o relatório.",
        _ => $"Conversão completa: {Converted} item(ns) convertido(s).",
    };
}

internal sealed class ConversionError(string message) : Exception(message);

/// <summary>
/// GPC AST → ZEUS IR. Only constructs with known semantics are converted; everything else is omitted and listed in the
/// report (never approximated silently). Scripts flagged by <see cref="CombatPolicy"/> are not converted at all.
/// </summary>
public sealed class GpcConverter
{
    private readonly ProgramNode _program;
    private readonly GpcSymbols _sym;
    private readonly AnalysisReport _analysis;
    private readonly List<ConversionItem> _items = new();
    private readonly IrModule _m = new();
    private readonly HashSet<string> _paramNames;
    private readonly HashSet<string> _unsupportedFunctions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _unsupportedCombos = new(StringComparer.Ordinal);
    private readonly HashSet<string> _globalVars = new(StringComparer.Ordinal);
    private Dictionary<string, string> _scope = new(StringComparer.Ordinal);
    private string _scopeName = "";
    private bool _inComboTop;

    private static readonly HashSet<string> BinaryOps = ["+", "-", "*", "/", "%", "<<", ">>", "&", "|", "^", "==", "!=", "<", ">", "<=", ">=", "&&", "||"];
    private static readonly HashSet<string> AssignOps = ["=", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", "<<=", ">>="];

    private GpcConverter(ProgramNode program, GpcSymbols sym, AnalysisReport analysis)
    {
        _program = program; _sym = sym; _analysis = analysis;
        _paramNames = analysis.Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
    }

    public static ConversionResult Convert(AnalysisReport analysis, string moduleName)
    {
        if (analysis.Language != Import.ScriptLanguage.Gpc || analysis.Ast is null)
            return new ConversionResult(ConversionStatus.Failed, null,
                [new ConversionItem(ItemStatus.Omitted, 0, analysis.Language.ToString(), null, "Somente scripts GPC são convertidos. Lua, JavaScript e JSON são apenas analisados.")], null);
        if (analysis.IsBlocked)
            return new ConversionResult(ConversionStatus.Blocked, null,
                analysis.PolicyViolations.Select(v => new ConversionItem(ItemStatus.Blocked, v.Span.Line, v.Code, null, $"[{v.Rule}] {v.Message}")).ToList(), null);
        if (analysis.HasSyntaxErrors)
            return new ConversionResult(ConversionStatus.Failed, null,
                analysis.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)
                    .Select(d => new ConversionItem(ItemStatus.Omitted, d.Span.Line, d.Code, null, d.Message)).ToList(), null);

        var c = new GpcConverter(analysis.Ast, new GpcSymbols(analysis.Ast), analysis);
        c._m.Name = moduleName;
        c.Run();
        bool anyOmitted = c._items.Any(i => i.Status is ItemStatus.Omitted or ItemStatus.Partial);
        bool anyConverted = c._items.Any(i => i.Status == ItemStatus.Converted);
        var status = !anyConverted ? ConversionStatus.Failed : anyOmitted ? ConversionStatus.Partial : ConversionStatus.Complete;
        return new ConversionResult(status, anyConverted ? c._m : null, c._items, anyConverted ? IrPrinter.Print(c._m) : null);
    }

    private void Ok(Node n, string converted) => _items.Add(new ConversionItem(ItemStatus.Converted, n.Span.Line, Short(n), converted, "convertido"));
    private void Omit(Node n, string why) => _items.Add(new ConversionItem(ItemStatus.Omitted, n.Span.Line, Short(n), null, why));
    private void Partial(Node n, string converted, string why) => _items.Add(new ConversionItem(ItemStatus.Partial, n.Span.Line, Short(n), converted, why));

    private static string Short(Node n)
    {
        string s = n switch
        {
            ExprStmt e => AstPrinter.Print(e.Expression),
            Expr e => AstPrinter.Print(e),
            VarDeclNode v => v.Label,
            FunctionNode f => f.Label,
            DefineNode d => $"define {d.Name} = {AstPrinter.Print(d.Value)}",
            UnknownNode u => u.Text,
            _ => n.Label,
        };
        return s.Length > 120 ? s[..120] + "…" : s;
    }

    private void Run()
    {
        DetectUnsupportedFunctions();

        // Globals and configurable defines become variables.
        foreach (var item in _program.Items)
        {
            switch (item)
            {
                case DefineNode d when _paramNames.Contains(d.Name) && _sym.ConstInt(d.Value) is { } dv:
                    _m.Variables.Add(new IrVariable(d.Name, 1, [dv], false, false));
                    _m.Parameters.Add(d.Name);
                    _globalVars.Add(d.Name);
                    Ok(d, $"param {d.Name} = {dv}");
                    break;
                case VarDeclNode v: Global(v); break;
                case RemapNode r: StaticRemap(r); break;
            }
        }

        foreach (var f in _program.Items.OfType<FunctionNode>().Where(f => f.Kind == FunctionKind.Function))
        {
            if (_unsupportedFunctions.Contains(f.Name)) { Omit(f, "Função recursiva ou com construções não suportadas: omitida (e as chamadas a ela)."); continue; }
            EnterScope(f.Name, f.Parameters);
            var ps = f.Parameters.Select(p => _scope[p]).ToList();
            foreach (var p in ps) _m.Variables.Add(new IrVariable(p, 1, [0], false, false));
            _m.Functions.Add(new IrFunction(f.Name, ps, Block(f.Body), f.Span.Line));
            Ok(f, $"fn {f.Name}({string.Join(", ", ps)})");
        }
        foreach (var c in _program.Items.OfType<FunctionNode>().Where(f => f.Kind == FunctionKind.Combo))
        {
            if (_unsupportedCombos.Contains(c.Name)) { Omit(c, "Combo com wait/call dentro de if ou laço: a semântica de tempo não é preservada, combo omitido."); continue; }
            EnterScope(c.Name, []);
            _inComboTop = true;
            var body = new List<IrStmt>();
            foreach (var s in c.Body.Statements) body.AddRange(Stmt(s, top: true));
            _inComboTop = false;
            _m.Combos.Add(new IrFunction(c.Name, [], body, c.Span.Line));
            Ok(c, $"sequence {c.Name}");
        }
        if (_sym.Init is { } init) { EnterScope("init", []); _m.Init.AddRange(Block(init.Body)); }
        if (_sym.Main is { } main) { EnterScope("main", []); _m.Main.AddRange(Block(main.Body)); }
        else Omit(_program, "Script sem bloco main: nada é executado a cada iteração.");
    }

    private void DetectUnsupportedFunctions()
    {
        // recursion (direct or indirect)
        var graph = _sym.Functions.ToDictionary(kv => kv.Key,
            kv => AstWalker.Descendants(kv.Value.Body).OfType<CallExpr>().Select(c => c.CalleeName).Where(n => n is not null && _sym.Functions.ContainsKey(n)).Cast<string>().ToHashSet());
        foreach (var start in graph.Keys)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>(graph[start]);
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                if (n == start) { _unsupportedFunctions.Add(start); break; }
                if (seen.Add(n)) foreach (var x in graph[n]) stack.Push(x);
            }
        }
        foreach (var c in _sym.Combos.Values)
        {
            bool nested = c.Body.Statements.Any(s => s is not ExprStmt && AstWalker.Descendants(s).OfType<CallExpr>().Any(x => x.CalleeName is "wait" or "call"));
            if (nested) _unsupportedCombos.Add(c.Name);
        }
    }

    private void EnterScope(string name, IEnumerable<string> parameters)
    {
        _scopeName = name;
        _scope = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in parameters) _scope[p] = $"{name}.{p}";
    }

    private void Global(VarDeclNode v)
    {
        try
        {
            if (v.TypeName is "string" or "image" or "data") throw new ConversionError($"Tipo '{v.TypeName}' não é suportado pela IR (somente inteiros).");
            if (v.TypeName == "fix32") throw new ConversionError("Tipo fix32 (ponto fixo) não é suportado.");
            List<int> values;
            int length;
            if (v.IsArray)
            {
                values = (v.ArrayInit ?? []).Select(e => _sym.ConstInt(e) ?? throw new ConversionError("Inicialização de array não constante.")).ToList();
                length = v.ArrayLength is null ? values.Count : _sym.ConstInt(v.ArrayLength) ?? throw new ConversionError("Tamanho de array não constante.");
                if (length <= 0) throw new ConversionError("Array sem tamanho.");
            }
            else
            {
                values = [v.Init is null ? 0 : _sym.ConstInt(v.Init) ?? throw new ConversionError("Valor inicial não constante.")];
                length = 1;
            }
            _m.Variables.Add(new IrVariable(v.Name, length, values, v.IsConst, v.IsArray));
            _globalVars.Add(v.Name);
            if (_paramNames.Contains(v.Name)) _m.Parameters.Add(v.Name);
            Ok(v, $"{(v.IsConst ? "const" : "var")} {v.Name}");
        }
        catch (ConversionError ex) { Omit(v, ex.Message); }
    }

    private void StaticRemap(RemapNode r)
    {
        try
        {
            IrStmt s = r.To is null ? new IrUnmap(ControlConst(r.From)) : new IrRemap(ControlConst(r.From), ControlConst(r.To));
            _m.Remaps.Add(s with { Line = r.Span.Line });
            Ok(r, IrPrinter.Line(s));
        }
        catch (ConversionError ex) { Omit(r, ex.Message); }
    }

    private IrExpr ControlConst(Expr e) =>
        _sym.ResolveControl(e) is { } c ? new IrConst((int)c) : throw new ConversionError($"Controle não reconhecido: {AstPrinter.Print(e)}.");

    private List<IrStmt> Block(Stmt s)
    {
        var list = new List<IrStmt>();
        if (s is BlockNode b) foreach (var x in b.Statements) list.AddRange(Stmt(x, top: false));
        else list.AddRange(Stmt(s, top: false));
        return list;
    }

    private List<IrStmt> Stmt(Stmt s, bool top)
    {
        bool savedTop = _inComboTop;
        _inComboTop = savedTop && top;
        try
        {
            var r = StmtCore(s);
            switch (s)
            {
                case BlockNode: break; // children report themselves
                case IfNode: Ok(s, "if (…)"); break;
                case WhileNode or ForNode: Ok(s, "loop (…)"); break;
                default: foreach (var x in r) Ok(s, IrPrinter.Line(x)); break;
            }
            return r.Select(x => x.Line == 0 ? x with { Line = s.Span.Line } : x).ToList();
        }
        catch (ConversionError ex)
        {
            Omit(s, ex.Message);
            return [];
        }
        finally { _inComboTop = savedTop; }
    }

    private List<IrStmt> StmtCore(Stmt s)
    {
        switch (s)
        {
            case BlockNode b: return b.Statements.SelectMany(x => Stmt(x, false)).ToList();
            case IfNode i: return [new IrIf(Expr(i.Condition), Block(i.Then), i.Else is null ? [] : Block(i.Else))];
            case WhileNode w: return [new IrLoop(Expr(w.Condition), Block(w.Body), [], w.IsDoWhile)];
            case ForNode f:
            {
                var init = f.Init is null ? [] : StmtCore(f.Init);
                var step = f.Step is null ? new List<IrStmt>() : ExprStatement(f.Step);
                return [.. init, new IrLoop(f.Condition is null ? null : Expr(f.Condition), Block(f.Body), step, false)];
            }
            case ReturnNode r: return [new IrReturn(r.Value is null ? null : Expr(r.Value))];
            case BreakNode: return [new IrBreak()];
            case ContinueNode: return [new IrContinue()];
            case VarDeclNode v:
            {
                if (v.IsArray || v.TypeName is "string") throw new ConversionError("Arrays/strings locais não são suportados.");
                var name = $"{_scopeName}.{v.Name}";
                _scope[v.Name] = name;
                if (!_m.Variables.Any(x => x.Name == name)) _m.Variables.Add(new IrVariable(name, 1, [0], false, false));
                return v.Init is null ? [new IrAssign(name, null, "=", new IrConst(0))] : [new IrAssign(name, null, "=", Expr(v.Init))];
            }
            case ExprStmt e: return ExprStatement(e.Expression);
            case UnknownNode u: throw new ConversionError($"Trecho não interpretado: {u.Reason}.");
            case RemapNode: throw new ConversionError("remap/unmap só no nível do script.");
        }
        throw new ConversionError($"Instrução não suportada: {s.Label}.");
    }

    private List<IrStmt> ExprStatement(Expr e)
    {
        switch (e)
        {
            case AssignExpr a:
            {
                if (!AssignOps.Contains(a.Op)) throw new ConversionError($"Operador '{a.Op}' não suportado.");
                var (name, idx) = Target(a.Target);
                return [new IrAssign(name, idx, a.Op, Expr(a.Value))];
            }
            case UnaryExpr { Op: "++" or "--" } u:
            {
                var (name, idx) = Target(u.Operand);
                return [new IrAssign(name, idx, u.Op == "++" ? "+=" : "-=", new IrConst(1))];
            }
            case CallExpr c: return CallStatement(c);
        }
        throw new ConversionError("Expressão sem efeito como instrução.");
    }

    private (string, IrExpr?) Target(Expr t) => t switch
    {
        Ident id => (VarName(id.Name), null),
        IndexExpr { Target: Ident arr } ix => (VarName(arr.Name), Expr(ix.Index)),
        _ => throw new ConversionError("Destino de atribuição não suportado."),
    };

    private string VarName(string n)
    {
        if (_scope.TryGetValue(n, out var local)) return local;
        if (_globalVars.Contains(n)) return n;
        if (_sym.Defines.ContainsKey(n)) throw new ConversionError($"'{n}' é um define (constante), não pode ser alterado.");
        throw new ConversionError($"Variável '{n}' não declarada ou não convertida.");
    }

    private List<IrStmt> CallStatement(CallExpr c)
    {
        var name = c.CalleeName ?? throw new ConversionError("Chamada indireta não suportada.");
        IrExpr Arg(int i) => i < c.Args.Count ? Expr(c.Args[i]) : throw new ConversionError($"{name}: argumentos insuficientes.");
        string ComboArg()
        {
            if (c.Args.FirstOrDefault() is not Ident id || !_sym.Combos.ContainsKey(id.Name)) throw new ConversionError($"{name}: combo inexistente.");
            if (_unsupportedCombos.Contains(id.Name)) throw new ConversionError($"Combo '{id.Name}' foi omitido.");
            return id.Name;
        }

        switch (name)
        {
            case "set_val": return [new IrSetOutput(Arg(0), Arg(1))];
            case "combo_run": return [new IrComboControl(ComboArg(), ComboAction.Run)];
            case "combo_stop": return [new IrComboControl(ComboArg(), ComboAction.Stop)];
            case "combo_restart": return [new IrComboControl(ComboArg(), ComboAction.Restart)];
            case "call":
                if (!_inComboTop) throw new ConversionError("call() só no nível principal de um combo.");
                return [new IrCallCombo(ComboArg())];
            case "wait":
                if (!_inComboTop) throw new ConversionError("wait() só no nível principal de um combo.");
                return [new IrWait(Arg(0))];
            case "remap": return [new IrRemap(Arg(0), Arg(1))];
            case "unmap": return [new IrUnmap(Arg(0))];
            case "swap": { var x1 = Arg(0); var x2 = Arg(1); return [new IrRemap(x1, x2), new IrRemap(x2, x1)]; }
            case "block": return [new IrBlock(Arg(0), Arg(1))];
            case "sensitivity":
                if (c.Args.Count != 3 || _sym.ConstInt(c.Args[1]) != -1)
                    throw new ConversionError("sensitivity() com midpoint diferente de NOT_USE não é reproduzido.");
                return [new IrSensitivity(Arg(0), Arg(2))];
        }
        if (_sym.Functions.ContainsKey(name)) return [new IrEval(Expr(c))];
        if (GpcCatalog.Builtins.TryGetValue(name, out var b))
        {
            if (b.Support is BuiltinSupport.HardwareSpecific) throw new ConversionError($"{name}: recurso do hardware Cronus, sem equivalente no PC.");
            if (b.Support is BuiltinSupport.Unsupported) throw new ConversionError($"{name}: não suportado. {b.Description}");
            return [new IrEval(Expr(c))];
        }
        throw new ConversionError($"Comando desconhecido '{name}': não convertido.");
    }

    private IrExpr Expr(Expr e)
    {
        switch (e)
        {
            case NumberLit { IsInteger: true } n: return new IrConst((int)n.Value);
            case NumberLit n: throw new ConversionError($"Número não inteiro ({n.Raw}) não é suportado.");
            case BoolLit b: return new IrConst(b.Value ? 1 : 0);
            case Ident id: return Name(id.Name);
            case IndexExpr { Target: Ident arr } ix: return new IrIndex(VarName(arr.Name), Expr(ix.Index));
            case UnaryExpr { Prefix: true, Op: "!" or "-" or "~" or "+" } u: return new IrUnary(u.Op, Expr(u.Operand));
            case BinaryExpr b when BinaryOps.Contains(b.Op): return new IrBinary(b.Op, Expr(b.Left), Expr(b.Right));
            case ConditionalExpr ce: return new IrConditional(Expr(ce.Condition), Expr(ce.WhenTrue), Expr(ce.WhenFalse));
            case CallExpr c: return CallExpression(c);
        }
        throw new ConversionError($"Expressão não suportada: {AstPrinter.Print(e)}.");
    }

    private IrExpr Name(string n)
    {
        if (_scope.TryGetValue(n, out var local)) return new IrVar(local);
        if (_globalVars.Contains(n)) return new IrVar(n);
        if (GpcCatalog.TryControl(n, out var ctl)) return new IrConst((int)ctl);
        if (GpcCatalog.Constants.TryGetValue(n, out var k)) return new IrConst(k);
        if (_sym.Defines.TryGetValue(n, out var d)) return _sym.ConstInt(d) is { } dv ? new IrConst(dv) : Expr(d);
        throw new ConversionError($"Identificador desconhecido '{n}'.");
    }

    private IrExpr CallExpression(CallExpr c)
    {
        var name = c.CalleeName ?? throw new ConversionError("Chamada indireta não suportada.");
        IrExpr Arg(int i) => i < c.Args.Count ? Expr(c.Args[i]) : throw new ConversionError($"{name}: argumentos insuficientes.");
        switch (name)
        {
            case "get_val": return new IrGet(Arg(0), ReadMode.Current);
            case "get_ival": return new IrGet(Arg(0), ReadMode.Input);
            case "get_lval": return new IrGet(Arg(0), ReadMode.Previous);
            case "get_ptime": return new IrPressTime(Arg(0));
            case "event_press": return new IrEvent(Arg(0), true);
            case "event_release": return new IrEvent(Arg(0), false);
            case "combo_running":
            case "combo_stopped":
                if (c.Args.FirstOrDefault() is not Ident id || !_sym.Combos.ContainsKey(id.Name)) throw new ConversionError($"{name}: combo inexistente.");
                if (_unsupportedCombos.Contains(id.Name)) throw new ConversionError($"Combo '{id.Name}' foi omitido.");
                return new IrComboState(id.Name, name == "combo_running");
            case "get_rtime": return new IrBuiltin("tick_ms", []);
            case "abs" or "inv" or "isqrt": return new IrBuiltin(name, [Arg(0)]);
            case "pow" or "min" or "max" or "test_bit": return new IrBuiltin(name, [Arg(0), Arg(1)]);
            case "clamp": return new IrBuiltin(name, [Arg(0), Arg(1), Arg(2)]);
        }
        if (_sym.Functions.ContainsKey(name))
        {
            if (_unsupportedFunctions.Contains(name)) throw new ConversionError($"Função '{name}' foi omitida.");
            return new IrCall(name, c.Args.Select(Expr).ToList());
        }
        if (GpcCatalog.Builtins.TryGetValue(name, out var b))
            throw new ConversionError(b.Support == BuiltinSupport.HardwareSpecific
                ? $"{name}: recurso do hardware Cronus, sem equivalente no PC."
                : $"{name}: não suportado em expressão.");
        throw new ConversionError($"Comando desconhecido '{name}'.");
    }
}
