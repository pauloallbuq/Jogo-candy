using System.Text;
using Zeus.Scripts.Gpc;

namespace Zeus.Scripts.IR;

/// <summary>Readable text form of ZEUS IR, shown next to the original script in the converter.</summary>
public static class IrPrinter
{
    public static string Print(IrModule m)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"// ZEUS IR v{m.Format} — módulo \"{m.Name}\" (origem: {m.SourceLanguage})");
        foreach (var v in m.Variables)
        {
            string kind = v.IsConst ? "const" : m.Parameters.Contains(v.Name) ? "param" : "var";
            sb.AppendLine(v.IsArray
                ? $"{kind} {v.Name}[{v.Length}] = {{{string.Join(", ", v.Initial.Take(16))}{(v.Initial.Count > 16 ? ", …" : "")}}};"
                : $"{kind} {v.Name} = {v.Initial.FirstOrDefault()};");
        }
        foreach (var r in m.Remaps) sb.AppendLine(Line(r) + ";");
        if (m.Init.Count > 0) Block(sb, "on init", m.Init);
        Block(sb, "on tick", m.Main);
        foreach (var c in m.Combos) Block(sb, $"sequence {c.Name}", c.Body, c.SourceLine);
        foreach (var f in m.Functions) Block(sb, $"fn {f.Name}({string.Join(", ", f.Parameters)})", f.Body, f.SourceLine);
        return sb.ToString();
    }

    private static void Block(StringBuilder sb, string header, List<IrStmt> body, int line = 0)
    {
        sb.AppendLine();
        sb.AppendLine(line > 0 ? $"{header} {{   // gpc:{line}" : $"{header} {{");
        Stmts(sb, body, 1);
        sb.AppendLine("}");
    }

    private static void Stmts(StringBuilder sb, List<IrStmt> list, int depth)
    {
        foreach (var s in list)
        {
            string pad = new(' ', depth * 4);
            string tag = s.Line > 0 ? $"   // gpc:{s.Line}" : "";
            switch (s)
            {
                case IrIf i:
                    sb.AppendLine($"{pad}if ({Expr(i.Condition)}) {{{tag}");
                    Stmts(sb, i.Then, depth + 1);
                    if (i.Else.Count > 0) { sb.AppendLine($"{pad}}} else {{"); Stmts(sb, i.Else, depth + 1); }
                    sb.AppendLine($"{pad}}}");
                    break;
                case IrLoop l:
                    sb.AppendLine($"{pad}{(l.TestAfter ? "do" : $"while ({(l.Condition is null ? "true" : Expr(l.Condition))})")} {{{tag}");
                    Stmts(sb, l.Body, depth + 1);
                    if (l.Step.Count > 0) { sb.AppendLine($"{pad}    // passo"); Stmts(sb, l.Step, depth + 1); }
                    sb.AppendLine(l.TestAfter ? $"{pad}}} while ({(l.Condition is null ? "true" : Expr(l.Condition))});" : $"{pad}}}");
                    break;
                default:
                    sb.AppendLine($"{pad}{Line(s)};{tag}");
                    break;
            }
        }
    }

    public static string Line(IrStmt s) => s switch
    {
        IrAssign a => $"{a.Name}{(a.Index is null ? "" : $"[{Expr(a.Index)}]")} {a.Op} {Expr(a.Value)}",
        IrSetOutput o => $"output[{Ctl(o.Control)}] = {Expr(o.Value)}",
        IrBreak => "break",
        IrContinue => "continue",
        IrReturn r => r.Value is null ? "return" : $"return {Expr(r.Value)}",
        IrEval e => Expr(e.Expression),
        IrComboControl c => $"sequence.{c.Action.ToString().ToLowerInvariant()}({c.Combo})",
        IrCallCombo c => $"sequence.call({c.Combo})",
        IrWait w => $"hold({Expr(w.Milliseconds)} ms)",
        IrRemap r => $"remap({Ctl(r.From)} -> {Ctl(r.To)})",
        IrUnmap u => $"unmap({Ctl(u.Control)})",
        IrBlock b => $"block({Ctl(b.Control)}, {Expr(b.Milliseconds)} ms)",
        IrSensitivity se => $"scale({Ctl(se.Control)}, {Expr(se.Percent)}%)",
        _ => s.GetType().Name,
    };

    private static string Ctl(IrExpr e) => e is IrConst c && Enum.IsDefined((Control)c.Value) ? ((Control)c.Value).ToString() : Expr(e);

    public static string Expr(IrExpr e) => e switch
    {
        IrConst c => c.Value.ToString(),
        IrVar v => v.Name,
        IrIndex i => $"{i.Array}[{Expr(i.Index)}]",
        IrGet g => g.Mode switch { ReadMode.Input => $"input[{Ctl(g.Control)}]", ReadMode.Previous => $"previous[{Ctl(g.Control)}]", _ => $"output[{Ctl(g.Control)}]" },
        IrEvent ev => $"{(ev.Press ? "pressed" : "released")}({Ctl(ev.Control)})",
        IrPressTime p => $"held_ms({Ctl(p.Control)})",
        IrComboState cs => $"sequence.{(cs.Running ? "running" : "stopped")}({cs.Combo})",
        IrBuiltin b => $"{b.Name}({string.Join(", ", b.Args.Select(Expr))})",
        IrUnary u => $"{u.Op}{Wrap(u.Operand)}",
        IrBinary b => $"{Wrap(b.Left)} {b.Op} {Wrap(b.Right)}",
        IrCall c => $"{c.Function}({string.Join(", ", c.Args.Select(Expr))})",
        IrConditional c => $"{Wrap(c.Condition)} ? {Expr(c.WhenTrue)} : {Expr(c.WhenFalse)}",
        _ => "?",
    };

    private static string Wrap(IrExpr e) => e is IrBinary or IrConditional ? $"({Expr(e)})" : Expr(e);
}
