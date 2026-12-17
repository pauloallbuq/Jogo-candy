using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Structural;

/// <summary>
/// Structural JavaScript front-end. Builds a real AST for functions (declarations and arrow functions),
/// variable declarations, conditionals, loops, returns, calls and imports. Constructs outside that subset
/// (classes, destructuring, object/array literals...) are kept as <see cref="UnknownNode"/>/<see cref="OpaqueExpr"/>.
/// JavaScript is analysed only; it is never converted or executed.
/// </summary>
public sealed class JsParser : ParserBase
{
    private static readonly HashSet<string> Kw =
    [
        "function", "const", "let", "var", "if", "else", "for", "while", "do", "return", "break", "continue", "class",
        "import", "export", "from", "new", "typeof", "void", "delete", "await", "async", "true", "false", "null", "undefined",
        "switch", "case", "default", "try", "catch", "finally", "throw",
    ];

    public static readonly LexerOptions Options = new()
    {
        CStyleComments = true, Keywords = Kw, Operators = LexerOptions.COperators,
    };

    public JsParser(string source) : base(source, Options) { }

    public static ProgramNode Parse(string source, out List<Diagnostic> diagnostics)
    {
        var p = new JsParser(source);
        var items = new List<Node>();
        var start = p.Cur.Span;
        while (!p.AtEnd) items.AddRange(p.StatementSafe(isGlobal: true));
        diagnostics = p.Diagnostics;
        return new ProgramNode("JavaScript", items, start);
    }

    protected override bool IsTypeofLike() => Cur.Kind == TokenKind.Keyword && Cur.Text is "new" or "typeof" or "void" or "delete" or "await";

    private List<Stmt> StatementSafe(bool isGlobal)
    {
        int before = Pos;
        try { return Statement(isGlobal); }
        catch (ParseException ex)
        {
            Diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, "JS001", "Construção fora do subconjunto analisado: " + ex.Message, ex.Span));
            Pos = before;
            var sp = Cur.Span;
            Synchronize();
            if (Pos == before) Pos++;
            return [new UnknownNode(TextBetween(before, Pos), "construção JavaScript não analisada", sp)];
        }
    }

    private BlockNode Block()
    {
        var open = Expect("{");
        var list = new List<Stmt>();
        while (!Check("}") && !AtEnd) list.AddRange(StatementSafe(false));
        var close = Expect("}");
        return new BlockNode(list, Join(open.Span, close.Span));
    }

    private Stmt Single()
    {
        var l = Statement(false);
        return l.Count == 1 ? l[0] : new BlockNode(l, Cur.Span);
    }

    private List<Stmt> Statement(bool isGlobal)
    {
        var t = Cur;
        if (Accept(";")) return [];
        if (Check("{")) return [Block()];
        if (Check("export")) { Take(); Accept("default"); return Statement(isGlobal); }
        if (Check("import"))
        {
            Take();
            while (!AtEnd && Cur.Kind != TokenKind.String && !Check(";")) Pos++;
            var module = Cur.Kind == TokenKind.String ? Take().Text : "?";
            Accept(";");
            return [new ImportNode(module, t.Span)];
        }
        if (Check("async") && PeekTok().Is("function")) Take();
        if (Check("function"))
        {
            Take();
            var name = ExpectIdentifier();
            var (ps, defs) = Params();
            return [new FunctionNode(FunctionKind.Function, name.Text, ps, defs, Block(), t.Span).AsStmt()];
        }
        if (Check("const") || Check("let") || Check("var"))
        {
            var kind = Take().Text;
            var result = new List<Stmt>();
            do
            {
                var name = ExpectIdentifier();
                Expr? init = null;
                if (Accept("="))
                {
                    var fn = TryArrow(name.Text);
                    if (fn is not null) { result.Add(fn.AsStmt()); continue; }
                    init = ParseExpression();
                }
                result.Add(new VarDeclNode(kind, name.Text, init, kind == "const", false, null, null, isGlobal, name.Span));
            } while (Accept(","));
            Accept(";");
            return result;
        }
        if (Check("if"))
        {
            Take(); Expect("(");
            var c = ParseExpression(); Expect(")");
            var then = Single();
            Stmt? els = null;
            if (Check("else")) { Take(); els = Single(); }
            return [new IfNode(c, then, els, t.Span)];
        }
        if (Check("while"))
        {
            Take(); Expect("(");
            var c = ParseExpression(); Expect(")");
            return [new WhileNode(c, Single(), false, t.Span)];
        }
        if (Check("for"))
        {
            Take(); Expect("(");
            int from = Pos, depth = 1;
            while (!AtEnd && depth > 0) { if (Check("(")) depth++; else if (Check(")")) depth--; if (depth > 0) Pos++; }
            var header = TextBetween(from, Pos);
            Expect(")");
            return [new ForNode(null, new OpaqueExpr(header, t.Span), null, Single(), t.Span)];
        }
        if (Check("return"))
        {
            Take();
            Expr? v = Check(";") || Check("}") ? null : ParseExpression();
            Accept(";");
            return [new ReturnNode(v, t.Span)];
        }
        if (Check("break")) { Take(); Accept(";"); return [new BreakNode(t.Span)]; }
        if (Check("continue")) { Take(); Accept(";"); return [new ContinueNode(t.Span)]; }
        if (Cur.Kind == TokenKind.Keyword && Cur.Text is "class" or "switch" or "try" or "throw" or "do")
            throw new ParseException($"'{Cur.Text}' não é analisado estruturalmente.", Cur.Span);

        var e = ParseExpression();
        Accept(";");
        if (e is CallExpr { CalleeName: "require" } req && req.Args.FirstOrDefault() is StringLit s)
            return [new ImportNode(s.Value, t.Span)];
        return [new ExprStmt(e, e.Span)];
    }

    private (List<string>, List<Expr?>) Params()
    {
        Expect("(");
        var ps = new List<string>();
        var defs = new List<Expr?>();
        if (!Check(")"))
        {
            do
            {
                Accept("...");
                ps.Add(ExpectIdentifier().Text);
                defs.Add(Accept("=") ? ParseExpression() : null);
            } while (Accept(","));
        }
        Expect(")");
        return (ps, defs);
    }

    private FunctionNode? TryArrow(string name)
    {
        int save = Pos;
        var start = Cur.Span;
        Accept("async");
        if (Check("function"))
        {
            Take();
            if (Cur.Kind == TokenKind.Identifier) Take();
            var (ps, defs) = Params();
            return new FunctionNode(FunctionKind.Function, name, ps, defs, Block(), start);
        }
        try
        {
            List<string> ps; List<Expr?> defs;
            if (Cur.Kind == TokenKind.Identifier && PeekTok().Is("=>")) { ps = [Take().Text]; defs = [null]; }
            else if (Check("(")) (ps, defs) = Params();
            else { Pos = save; return null; }
            if (!Accept("=>")) { Pos = save; return null; }
            BlockNode body;
            if (Check("{")) body = Block();
            else { var e = ParseAssignment(); body = new BlockNode([new ReturnNode(e, e.Span)], e.Span); }
            return new FunctionNode(FunctionKind.Arrow, name, ps, defs, body, start);
        }
        catch (ParseException)
        {
            Pos = save;
            return null;
        }
    }

    protected override Expr ParsePrimary()
    {
        // Array/object literals and function expressions are kept as opaque text.
        if (Check("[") || Check("{") || Check("function"))
        {
            var start = Cur.Span;
            int from = Pos;
            if (Check("function")) { Take(); if (Cur.Kind == TokenKind.Identifier) Take(); SkipBalanced("(", ")"); }
            if (Check("[")) SkipBalanced("[", "]"); else SkipBalanced("{", "}");
            return new OpaqueExpr(TextBetween(from, Pos), start);
        }
        return base.ParsePrimary();
    }

    private void SkipBalanced(string open, string close)
    {
        int depth = 0;
        do
        {
            if (Check(open)) depth++;
            else if (Check(close)) depth--;
            Pos++;
        } while (depth > 0 && !AtEnd);
    }
}

internal static class NodeExtensions
{
    /// <summary>Wraps a function so it can appear inside statement lists.</summary>
    public static Stmt AsStmt(this FunctionNode f) => new FunctionStmt(f, f.Span);
}

/// <summary>Function declared inside a statement list (JavaScript/Lua).</summary>
public sealed record FunctionStmt(FunctionNode Function, SourceSpan Span) : Stmt(Span)
{
    public override string Label => Function.Label;
    public override IEnumerable<Node> Children => [Function];
}
