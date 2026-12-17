using System.Text;

namespace Zeus.Scripts.Syntax;

/// <summary>Prints expressions back to compact source text (reports, defaults, descriptions).</summary>
public static class AstPrinter
{
    public static string Print(Expr? e) => e switch
    {
        null => "",
        NumberLit n => n.Raw,
        StringLit s => $"\"{s.Value}\"",
        BoolLit b => b.Value ? "TRUE" : "FALSE",
        NullLit => "null",
        Ident i => i.Name,
        CallExpr c => $"{(c.CalleeName ?? Print(c.Callee))}({string.Join(", ", c.Args.Select(Print))})",
        MemberExpr m => m.FullName,
        IndexExpr ix => $"{Print(ix.Target)}[{Print(ix.Index)}]",
        BinaryExpr b => $"{Wrap(b.Left)} {b.Op} {Wrap(b.Right)}",
        UnaryExpr u => u.Prefix ? $"{u.Op}{Wrap(u.Operand)}" : $"{Wrap(u.Operand)}{u.Op}",
        AssignExpr a => $"{Print(a.Target)} {a.Op} {Print(a.Value)}",
        ConditionalExpr c => $"{Wrap(c.Condition)} ? {Print(c.WhenTrue)} : {Print(c.WhenFalse)}",
        OpaqueExpr o => o.Text,
        _ => "?",
    };

    private static string Wrap(Expr e) => e is BinaryExpr or ConditionalExpr or AssignExpr ? $"({Print(e)})" : Print(e);

    /// <summary>Indented tree for the AST viewer / tests.</summary>
    public static string Tree(Node root)
    {
        var sb = new StringBuilder();
        void Walk(Node n, int depth)
        {
            sb.Append(' ', depth * 2).Append(n.Label).Append("  @").AppendLine(n.Span.ToString());
            foreach (var c in n.Children) Walk(c, depth + 1);
        }
        Walk(root, 0);
        return sb.ToString();
    }
}
