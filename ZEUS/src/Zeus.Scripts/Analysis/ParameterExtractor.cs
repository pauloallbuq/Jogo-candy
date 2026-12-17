using System.Globalization;
using System.Text.Json;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Analysis;

/// <summary>
/// Finds the configurable values of a script and proposes a UI control for each.
/// Limits are "explicit" when the script clamps the value itself, otherwise inferred from usage and marked as such.
/// </summary>
public static class ParameterExtractor
{
    public static List<ScriptParameter> FromGpc(ProgramNode program, GpcSymbols sym)
    {
        var result = new List<ScriptParameter>();
        var all = AstWalker.Descendants(program).ToList();

        // Variables assigned at runtime with something other than a toggle are state, not configuration.
        var assigned = new Dictionary<string, bool>(StringComparer.Ordinal); // name -> onlyToggles
        var clamps = ClampAssignments(all, sym);
        foreach (var a in all.OfType<AssignExpr>())
        {
            if (a.Target is not Ident t) continue;
            if (clamps.Contains(a)) continue; // "if (x > 90) x = 90;" bounds a setting, it is not state
            bool toggle = a.Op == "=" && a.Value is UnaryExpr { Op: "!" } u && u.Operand is Ident ui && ui.Name == t.Name;
            assigned[t.Name] = assigned.TryGetValue(t.Name, out var prev) ? prev && toggle : toggle;
        }
        foreach (var u in all.OfType<UnaryExpr>().Where(u => u.Op is "++" or "--" && u.Operand is Ident))
            assigned[((Ident)u.Operand).Name] = false;

        var candidates = new List<(string Name, int Value, string Source, SourceSpan Span)>();
        foreach (var (name, expr) in sym.Defines)
        {
            if (sym.ResolveControl(expr) is not null && expr is Ident) continue; // control alias, not a value
            if (expr is NumberLit { IsInteger: true } or UnaryExpr && sym.ConstInt(expr) is { } v)
                candidates.Add((name, v, "define", expr.Span));
        }
        foreach (var v in sym.Globals.Values)
        {
            if (v.IsArray || v.IsConst || v.TypeName == "string") continue;
            if (assigned.TryGetValue(v.Name, out var onlyToggles) && !onlyToggles) continue;
            int value = v.Init is null ? 0 : sym.ConstInt(v.Init) ?? int.MinValue;
            if (value == int.MinValue) continue;
            if (v.Init is not null && sym.ResolveControl(v.Init) is not null && v.Init is Ident) continue;
            candidates.Add((v.Name, value, "variável global", v.Span));
        }

        var parents = ParentMap(program);
        foreach (var (name, value, source, span) in candidates)
        {
            var uses = all.OfType<Ident>().Where(i => i.Name == name).ToList();
            if (uses.Count == 0) continue;

            bool toggled = assigned.TryGetValue(name, out var t) && t;
            bool usedAsCondition = uses.Any(u => IsConditionUse(u, parents));
            bool usedArithmetic = uses.Any(u => parents.TryGetValue(u, out var p) && p is BinaryExpr { Op: "+" or "-" or "*" or "/" or "%" });
            var compared = uses.Select(u => parents.TryGetValue(u, out var p) ? p : null)
                .OfType<BinaryExpr>().Where(b => b.Op == "==")
                .Select(b => sym.ConstInt(b.Left is Ident li && li.Name == name ? b.Right : b.Left))
                .Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();

            if ((value is 0 or 1) && (toggled || usedAsCondition) && !usedArithmetic && compared.All(c => c is 0 or 1))
            {
                result.Add(new ScriptParameter(name, ParamValueType.Bool, UiControlKind.Checkbox, value == 1 ? "true" : "false",
                    0, 1, 1, true, [], source, span));
                continue;
            }
            if (compared.Count >= 3)
            {
                var options = compared.Append(value).Distinct().OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList();
                result.Add(new ScriptParameter(name, ParamValueType.Option, UiControlKind.Select, value.ToString(CultureInfo.InvariantCulture),
                    null, null, null, true, options, source, span));
                continue;
            }

            var (min, max, explicitLimits) = Limits(name, value, all, uses, parents, sym);
            result.Add(new ScriptParameter(name, ParamValueType.Number, UiControlKind.Slider, value.ToString(CultureInfo.InvariantCulture),
                min, max, 1, explicitLimits, [], source, span));
        }
        return result.OrderBy(p => p.Span.Offset).ToList();
    }

    private static (double Min, double Max, bool Explicit) Limits(string name, int value, List<Node> all, List<Ident> uses,
        Dictionary<Node, Node> parents, GpcSymbols sym)
    {
        double? lo = null, hi = null;
        // if (x > N) x = N;   if (x < M) x = M;
        foreach (var iff in all.OfType<IfNode>())
        {
            if (iff.Condition is not BinaryExpr { Op: ">" or ">=" or "<" or "<=" } c) continue;
            if (c.Left is not Ident l || l.Name != name || sym.ConstInt(c.Right) is not { } bound) continue;
            bool assignsBound = AstWalker.Descendants(iff.Then).OfType<AssignExpr>()
                .Any(a => a.Target is Ident t && t.Name == name && sym.ConstInt(a.Value) == bound);
            if (!assignsBound) continue;
            if (c.Op is ">" or ">=") hi = bound; else lo = bound;
        }
        foreach (var call in all.OfType<CallExpr>().Where(c => c.CalleeName == "clamp" && c.Args.Count == 3))
            if (call.Args[0] is Ident id && id.Name == name && sym.ConstInt(call.Args[1]) is { } a && sym.ConstInt(call.Args[2]) is { } b)
            { lo = a; hi = b; }
        if (lo is not null && hi is not null) return (lo.Value, hi.Value, true);

        // Inferred from usage
        bool inSetVal = uses.Any(u => Ancestors(u, parents).OfType<CallExpr>().Any(c => c.CalleeName == "set_val"));
        bool inWait = uses.Any(u => Ancestors(u, parents).OfType<CallExpr>().Any(c => c.CalleeName is "wait" or "block"));
        int mag = Math.Max(100, Math.Abs(value) * 2);
        if (inWait) return (lo ?? 0, hi ?? Math.Max(1000, Math.Abs(value) * 2), false);
        if (inSetVal) return (lo ?? -100, hi ?? 100, false);
        return (lo ?? (value < 0 ? -mag : 0), hi ?? mag, false);
    }

    private static bool IsConditionUse(Ident use, Dictionary<Node, Node> parents)
    {
        Node cur = use;
        while (parents.TryGetValue(cur, out var p))
        {
            if (p is IfNode i) return ReferenceEquals(i.Condition, cur);
            if (p is WhileNode w) return ReferenceEquals(w.Condition, cur);
            if (p is UnaryExpr { Op: "!" } || p is BinaryExpr { Op: "&&" or "||" }) { cur = p; continue; }
            return false;
        }
        return false;
    }

    private static IEnumerable<Node> Ancestors(Node n, Dictionary<Node, Node> parents)
    {
        while (parents.TryGetValue(n, out var p)) { yield return p; n = p; }
    }

    /// <summary>Assignments of the form <c>if (x &gt; N) x = N;</c> (any of &gt; &gt;= &lt; &lt;=), where the branch
    /// does nothing else: these only enforce a limit on a configuration value.</summary>
    private static HashSet<AssignExpr> ClampAssignments(List<Node> all, GpcSymbols sym)
    {
        var set = new HashSet<AssignExpr>(ReferenceEqualityComparer.Instance);
        foreach (var iff in all.OfType<IfNode>())
        {
            if (iff.Else is not null) continue;
            if (iff.Condition is not BinaryExpr { Op: ">" or ">=" or "<" or "<=" } c) continue;
            if (c.Left is not Ident l || sym.ConstInt(c.Right) is not { } bound) continue;
            var stmt = iff.Then is BlockNode { Statements.Count: 1 } b ? b.Statements[0] : iff.Then;
            if (stmt is ExprStmt { Expression: AssignExpr { Op: "=", Target: Ident t } a } && t.Name == l.Name && sym.ConstInt(a.Value) == bound)
                set.Add(a);
        }
        return set;
    }

    private static Dictionary<Node, Node> ParentMap(Node root)
    {
        var map = new Dictionary<Node, Node>(ReferenceEqualityComparer.Instance);
        foreach (var n in AstWalker.Descendants(root))
            foreach (var c in n.Children) map[c] = n;
        return map;
    }

    /// <summary>Lua / JavaScript: top-level declarations initialised with a literal.</summary>
    public static List<ScriptParameter> FromStructural(ProgramNode program)
    {
        var result = new List<ScriptParameter>();
        foreach (var v in program.Items.OfType<VarDeclNode>())
        {
            switch (v.Init)
            {
                case NumberLit n:
                    double mag = Math.Max(100, Math.Abs(n.Value) * 2);
                    result.Add(new ScriptParameter(v.Name, ParamValueType.Number, UiControlKind.Slider, n.Raw,
                        n.Value < 0 ? -mag : 0, mag, n.IsInteger ? 1 : 0.01, false, [], v.TypeName, v.Span));
                    break;
                case BoolLit b:
                    result.Add(new ScriptParameter(v.Name, ParamValueType.Bool, UiControlKind.Checkbox, b.Value ? "true" : "false", 0, 1, 1, true, [], v.TypeName, v.Span));
                    break;
                case StringLit s:
                    result.Add(new ScriptParameter(v.Name, ParamValueType.Text, UiControlKind.Input, s.Value, null, null, null, false, [], v.TypeName, v.Span));
                    break;
            }
        }
        return result;
    }

    /// <summary>JSON: every primitive leaf becomes a parameter (dotted path); arrays of strings become selects.</summary>
    public static List<ScriptParameter> FromJson(string json)
    {
        var result = new List<ScriptParameter>();
        using var doc = JsonDocument.Parse(json);
        void Walk(JsonElement e, string path)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var p in e.EnumerateObject()) Walk(p.Value, path.Length == 0 ? p.Name : $"{path}.{p.Name}");
                    break;
                case JsonValueKind.Number:
                    double d = e.GetDouble();
                    double mag = Math.Max(100, Math.Abs(d) * 2);
                    result.Add(new ScriptParameter(path, ParamValueType.Number, UiControlKind.Slider, e.GetRawText(), d < 0 ? -mag : 0, mag,
                        e.TryGetInt64(out _) ? 1 : 0.01, false, [], "json", default));
                    break;
                case JsonValueKind.True:
                case JsonValueKind.False:
                    result.Add(new ScriptParameter(path, ParamValueType.Bool, UiControlKind.Checkbox, e.GetBoolean() ? "true" : "false", 0, 1, 1, true, [], "json", default));
                    break;
                case JsonValueKind.String:
                    result.Add(new ScriptParameter(path, ParamValueType.Text, UiControlKind.Input, e.GetString() ?? "", null, null, null, false, [], "json", default));
                    break;
                case JsonValueKind.Array when e.GetArrayLength() > 0 && e.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String):
                    var opts = e.EnumerateArray().Select(x => x.GetString() ?? "").ToList();
                    result.Add(new ScriptParameter(path, ParamValueType.Option, UiControlKind.Select, opts[0], null, null, null, true, opts, "json", default));
                    break;
            }
        }
        Walk(doc.RootElement, "");
        return result;
    }
}
