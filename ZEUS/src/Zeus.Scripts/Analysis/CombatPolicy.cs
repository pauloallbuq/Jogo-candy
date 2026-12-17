using Zeus.Scripts.Gpc;
using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Analysis;

/// <summary>
/// Detects combat automation in GPC scripts. ZEUS does not convert, generate or run such code.
/// <para>Rules:</para>
/// <list type="number">
/// <item><b>AIM_MANIPULATION</b> — writing the right stick (aim/camera) with anything other than a scaled or
/// remapped stick value. Catches anti-recoil, aim assist, jitter/strafe aim, auto-aim patterns.</item>
/// <item><b>AUTO_FIRE</b> — writing fire/aim triggers with generated values (rapid fire, burst, auto ADS, quick scope).
/// Passing another control's value through (remap) or zero (block) is allowed.</item>
/// <item><b>ACTION_WHILE_FIRING</b> — any output action (set_val, combos, user functions that write outputs) that runs
/// because fire/aim is held or pressed, directly or through variables/combos derived from it
/// (drop shot, jump shot, slide cancel, strafe shot, auto reload while firing…).</item>
/// </list>
/// The analysis is conservative: when in doubt, a pattern tied to fire/aim is blocked.
/// </summary>
public sealed class CombatPolicy
{
    private readonly GpcSymbols _sym;
    private readonly HashSet<string> _taintedVars = new(StringComparer.Ordinal);
    private readonly HashSet<string> _fireCombos = new(StringComparer.Ordinal);
    private readonly HashSet<string> _writerFunctions = new(StringComparer.Ordinal);
    private readonly List<PolicyViolation> _violations = new();
    private bool _report;

    private static readonly HashSet<string> ReadFns = ["get_val", "get_ival", "get_lval", "event_press", "event_release", "get_ptime", "get_brtime"];
    private static readonly HashSet<string> ComboFns = ["combo_run", "combo_restart", "call"];
    private static readonly HashSet<string> AllowedInFire = ["sensitivity", "deadzone", "stickize", "combo_stop"];

    private CombatPolicy(GpcSymbols sym) => _sym = sym;

    public static IReadOnlyList<PolicyViolation> Check(ProgramNode program, GpcSymbols symbols)
    {
        var p = new CombatPolicy(symbols);
        p.Run(program);
        return p._violations
            .GroupBy(v => (v.Rule, v.Span.Offset))
            .Select(g => g.First())
            .OrderBy(v => v.Span.Offset)
            .ToList();
    }

    private void Run(ProgramNode program)
    {
        // Functions/combos that write outputs (used when called under fire).
        foreach (var f in _sym.Functions.Values.Concat(_sym.Combos.Values))
            if (AstWalker.Descendants(f.Body).OfType<CallExpr>().Any(c => c.CalleeName is "set_val" or "combo_run" or "call" or "combo_restart"))
                _writerFunctions.Add(f.Name);

        // Fixed point: taint variables/combos reachable from fire conditions.
        for (int pass = 0; pass < 6; pass++)
        {
            int before = _taintedVars.Count + _fireCombos.Count + _writerFunctions.Count;
            WalkAll(program);
            foreach (var f in _sym.Functions.Values)
                if (AstWalker.Descendants(f.Body).OfType<CallExpr>().Any(c => c.CalleeName is { } n && _writerFunctions.Contains(n)))
                    _writerFunctions.Add(f.Name);
            if (_taintedVars.Count + _fireCombos.Count + _writerFunctions.Count == before) break;
        }
        _report = true;
        WalkAll(program);
    }

    private void WalkAll(ProgramNode program)
    {
        foreach (var item in program.Items)
        {
            if (item is FunctionNode f)
            {
                bool comboUnderFire = f.Kind == FunctionKind.Combo && _fireCombos.Contains(f.Name);
                Stmt(f.Body, comboUnderFire, f);
            }
        }
    }

    private void Stmt(Stmt s, bool fire, FunctionNode owner)
    {
        switch (s)
        {
            case BlockNode b: foreach (var x in b.Statements) Stmt(x, fire, owner); break;
            case IfNode i:
                bool f2 = fire || IsFireCondition(i.Condition);
                Expr(i.Condition, fire, owner);
                Stmt(i.Then, f2, owner);
                // else-branch runs when fire is NOT held: still tied to fire state
                if (i.Else is not null) Stmt(i.Else, f2, owner);
                break;
            case WhileNode w:
                bool fw = fire || IsFireCondition(w.Condition);
                Expr(w.Condition, fire, owner);
                Stmt(w.Body, fw, owner);
                break;
            case ForNode fo:
                if (fo.Init is not null) Stmt(fo.Init, fire, owner);
                if (fo.Condition is not null) Expr(fo.Condition, fire, owner);
                if (fo.Step is not null) Expr(fo.Step, fire, owner);
                Stmt(fo.Body, fire || (fo.Condition is not null && IsFireCondition(fo.Condition)), owner);
                break;
            case ExprStmt e: Expr(e.Expression, fire, owner); break;
            case ReturnNode r when r.Value is not null: Expr(r.Value, fire, owner); break;
            case VarDeclNode v when v.Init is not null:
                if (fire || IsFireCondition(v.Init)) _taintedVars.Add(v.Name);
                Expr(v.Init, fire, owner);
                break;
        }
    }

    private void Expr(Expr e, bool fire, FunctionNode owner)
    {
        switch (e)
        {
            case AssignExpr a:
                if ((fire || IsFireCondition(a.Value)) && a.Target is Ident t) _taintedVars.Add(t.Name);
                Expr(a.Value, fire, owner);
                break;
            case UnaryExpr { Op: "++" or "--" } u when fire && u.Operand is Ident ui:
                _taintedVars.Add(ui.Name);
                break;
            case CallExpr c:
                foreach (var arg in c.Args) Expr(arg, fire, owner);
                CheckCall(c, fire, owner);
                break;
            case BinaryExpr b: Expr(b.Left, fire, owner); Expr(b.Right, fire, owner); break;
            case ConditionalExpr ce: Expr(ce.Condition, fire, owner); Expr(ce.WhenTrue, fire || IsFireCondition(ce.Condition), owner); Expr(ce.WhenFalse, fire || IsFireCondition(ce.Condition), owner); break;
        }
    }

    private void CheckCall(CallExpr c, bool fire, FunctionNode owner)
    {
        var name = c.CalleeName;
        if (name is null) return;

        if (ComboFns.Contains(name) && c.Args.FirstOrDefault() is Ident comboId)
        {
            if (fire) _fireCombos.Add(comboId.Name);
            if (fire) Violate("ACTION_WHILE_FIRING", $"Combo '{comboId.Name}' é acionado enquanto o tiro/mira está ativo.", c);
            return;
        }
        if (_writerFunctions.Contains(name) && fire)
        {
            Violate("ACTION_WHILE_FIRING", $"Função '{name}' altera saídas e é chamada enquanto o tiro/mira está ativo.", c);
            return;
        }
        if (name != "set_val" || c.Args.Count < 2) return;

        var target = c.Args[0];
        var value = c.Args[1];
        var control = _sym.ResolveControl(target);

        if (control is { } ctl && GpcCatalog.IsAimAxis(ctl) && !IsAllowedStickValue(value))
        {
            Violate("AIM_MANIPULATION", $"set_val em {ctl} com valor gerado ({AstPrinter.Print(value)}): manipulação de mira/recuo.", c);
            return;
        }
        if (_sym.IsFireOrAim(target) && !IsPassThroughOrZero(value))
        {
            Violate("AUTO_FIRE", $"Acionamento automático de tiro/mira: set_val({AstPrinter.Print(target)}, {AstPrinter.Print(value)}).", c);
            return;
        }
        if (fire && !(control is { } same && IsPassThroughOf(value, same)))
            Violate("ACTION_WHILE_FIRING", $"set_val({AstPrinter.Print(target)}, …) executado enquanto o tiro/mira está ativo.", c);
    }

    private void Violate(string rule, string message, CallExpr at)
    {
        if (_report) _violations.Add(new PolicyViolation(rule, message, AstPrinter.Print(at), at.Span));
    }

    // ---- condition analysis ----
    private bool IsFireCondition(Expr e) => AstWalker.Descendants(e).Any(n => n switch
    {
        CallExpr c when c.CalleeName is { } nm && ReadFns.Contains(nm) && c.Args.Count > 0 => _sym.IsFireOrAim(c.Args[0]),
        CallExpr c when c.CalleeName is "combo_running" or "combo_stopped" && c.Args.FirstOrDefault() is Ident ci => _fireCombos.Contains(ci.Name),
        Ident id => _taintedVars.Contains(id.Name),
        _ => false,
    });

    // ---- value shapes ----
    private bool IsStickRead(Expr e) =>
        e is CallExpr { CalleeName: "get_val" or "get_ival" or "get_lval" } c && c.Args.Count == 1
        && _sym.ResolveControl(c.Args[0]) is { } k && GpcCatalog.IsStick(k);

    private bool IsScalar(Expr e) => e switch
    {
        NumberLit => true,
        Ident id => !_taintedVars.Contains(id.Name),
        UnaryExpr { Op: "-" } u => IsScalar(u.Operand),
        BinaryExpr { Op: "*" or "/" } b => IsScalar(b.Left) && IsScalar(b.Right),
        _ => false,
    };

    /// <summary>Allowed: 0, stick read, inv/negation of it, or it multiplied/divided by constants/parameters.</summary>
    private bool IsAllowedStickValue(Expr e) => e switch
    {
        NumberLit { Value: 0 } => true,
        _ when IsStickRead(e) => true,
        UnaryExpr { Op: "-", Prefix: true } u => IsAllowedStickValue(u.Operand),
        CallExpr { CalleeName: "inv" } c when c.Args.Count == 1 => IsAllowedStickValue(c.Args[0]),
        BinaryExpr { Op: "*" } b => (IsAllowedStickValue(b.Left) && IsScalar(b.Right)) || (IsScalar(b.Left) && IsAllowedStickValue(b.Right)),
        BinaryExpr { Op: "/" } b => IsAllowedStickValue(b.Left) && IsScalar(b.Right),
        _ => false,
    };

    private bool IsPassThroughOrZero(Expr e) =>
        e is NumberLit { Value: 0 } || e is BoolLit { Value: false } ||
        (e is CallExpr { CalleeName: "get_val" or "get_ival" } c && c.Args.Count == 1 && _sym.ResolveControl(c.Args[0]) is not null);

    private bool IsPassThroughOf(Expr e, Control control) =>
        e is CallExpr { CalleeName: "get_val" or "get_ival" } c && c.Args.Count == 1 && _sym.ResolveControl(c.Args[0]) == control;
}
