using System.Globalization;

namespace Zeus.Scripts.Syntax;

public sealed class ParseException(string message, SourceSpan span) : Exception(message)
{
    public SourceSpan Span { get; } = span;
}

/// <summary>Token cursor + C-family expression grammar (precedence climbing), shared by GPC and JavaScript.</summary>
public abstract class ParserBase
{
    protected readonly List<Token> Tokens;
    protected int Pos;
    public List<Diagnostic> Diagnostics { get; } = new();
    protected readonly string Source;

    protected ParserBase(string source, LexerOptions options)
    {
        Source = source;
        var lexer = new Lexer(source, options);
        Tokens = lexer.Tokenize();
        Diagnostics.AddRange(lexer.Diagnostics);
    }

    protected Token Cur => Tokens[Math.Min(Pos, Tokens.Count - 1)];
    protected Token PeekTok(int k = 1) => Tokens[Math.Min(Pos + k, Tokens.Count - 1)];
    protected bool AtEnd => Cur.Kind == TokenKind.Eof;
    protected bool Check(string text) => Cur.Is(text);
    protected bool CheckIdent(string name) => Cur.Kind is TokenKind.Identifier or TokenKind.Keyword && Cur.Text == name;

    protected Token Take() { var t = Cur; if (!AtEnd) Pos++; return t; }

    protected bool Accept(string text)
    {
        if (!Check(text)) return false;
        Pos++;
        return true;
    }

    protected Token Expect(string text)
    {
        if (Check(text)) return Take();
        throw new ParseException($"Esperado '{text}', encontrado '{(AtEnd ? "fim do arquivo" : Cur.Text)}'.", Cur.Span);
    }

    protected Token ExpectIdentifier()
    {
        if (Cur.Kind == TokenKind.Identifier) return Take();
        throw new ParseException($"Esperado identificador, encontrado '{(AtEnd ? "fim do arquivo" : Cur.Text)}'.", Cur.Span);
    }

    protected void Error(ParseException ex) =>
        Diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, "PAR001", ex.Message, ex.Span));

    protected string TextBetween(int fromTokenIdx, int toTokenIdx)
    {
        if (fromTokenIdx >= Tokens.Count || toTokenIdx <= fromTokenIdx) return "";
        int start = Tokens[fromTokenIdx].Span.Offset;
        var last = Tokens[Math.Min(toTokenIdx, Tokens.Count) - 1];
        int end = last.Span.Offset + last.Span.Length;
        return end > start && end <= Source.Length ? Source[start..end] : "";
    }

    /// <summary>Skips to just after the next ';' or before the next '}' at the current nesting level.</summary>
    protected void Synchronize()
    {
        int depth = 0;
        while (!AtEnd)
        {
            if (Check("{")) depth++;
            else if (Check("}")) { if (depth == 0) return; depth--; if (depth == 0) { Pos++; return; } }
            else if (Check(";") && depth == 0) { Pos++; return; }
            Pos++;
        }
    }

    protected static SourceSpan Join(SourceSpan a, SourceSpan b) =>
        new(a.Line, a.Column, a.Offset, Math.Max(a.Length, b.Offset + b.Length - a.Offset));

    // ---------- expressions ----------
    private static readonly string[][] BinaryLevels =
    [
        ["||"], ["&&"], ["|"], ["^"], ["&"], ["==", "!=", "===", "!=="], ["<", ">", "<=", ">="], ["<<", ">>"], ["+", "-"], ["*", "/", "%"],
    ];
    private static readonly HashSet<string> AssignOps = ["=", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", "<<=", ">>="];

    protected Expr ParseExpression() => ParseAssignment();

    protected virtual Expr ParseAssignment()
    {
        var left = ParseConditional();
        if (Cur.Kind == TokenKind.Operator && AssignOps.Contains(Cur.Text))
        {
            var op = Take().Text;
            var right = ParseAssignment();
            return new AssignExpr(op, left, right, Join(left.Span, right.Span));
        }
        return left;
    }

    private Expr ParseConditional()
    {
        var cond = ParseBinary(0);
        if (!Accept("?")) return cond;
        var a = ParseAssignment();
        Expect(":");
        var b = ParseAssignment();
        return new ConditionalExpr(cond, a, b, Join(cond.Span, b.Span));
    }

    private Expr ParseBinary(int level)
    {
        if (level >= BinaryLevels.Length) return ParseUnary();
        var left = ParseBinary(level + 1);
        while (Cur.Kind == TokenKind.Operator && BinaryLevels[level].Contains(Cur.Text))
        {
            var op = Take().Text;
            var right = ParseBinary(level + 1);
            left = new BinaryExpr(op, left, right, Join(left.Span, right.Span));
        }
        return left;
    }

    private Expr ParseUnary()
    {
        if (Cur.Kind == TokenKind.Operator && Cur.Text is "!" or "-" or "+" or "~" or "++" or "--")
        {
            var t = Take();
            var operand = ParseUnary();
            if (t.Text == "-" && operand is NumberLit n)
                return new NumberLit("-" + n.Raw, -n.Value, n.IsInteger, Join(t.Span, n.Span));
            return new UnaryExpr(t.Text, operand, true, Join(t.Span, operand.Span));
        }
        if (IsTypeofLike()) { var t = Take(); var o = ParseUnary(); return new UnaryExpr(t.Text, o, true, Join(t.Span, o.Span)); }
        return ParsePostfix(ParsePrimary());
    }

    protected virtual bool IsTypeofLike() => false;

    private Expr ParsePostfix(Expr e)
    {
        while (true)
        {
            if (Check("("))
            {
                Take();
                var args = new List<Expr>();
                if (!Check(")"))
                {
                    do { args.Add(ParseAssignment()); } while (Accept(","));
                }
                var close = Expect(")");
                e = new CallExpr(e, args, Join(e.Span, close.Span));
            }
            else if (Check("["))
            {
                Take();
                var idx = ParseExpression();
                var close = Expect("]");
                e = new IndexExpr(e, idx, Join(e.Span, close.Span));
            }
            else if (Check(".") && PeekTok().Kind is TokenKind.Identifier or TokenKind.Keyword)
            {
                Take();
                var name = Take();
                e = new MemberExpr(e, name.Text, Join(e.Span, name.Span));
            }
            else if (Cur.Kind == TokenKind.Operator && Cur.Text is "++" or "--")
            {
                var t = Take();
                e = new UnaryExpr(t.Text, e, false, Join(e.Span, t.Span));
            }
            else return e;
        }
    }

    protected virtual Expr ParsePrimary()
    {
        var t = Cur;
        switch (t.Kind)
        {
            case TokenKind.Number:
                Take();
                return MakeNumber(t);
            case TokenKind.String:
                Take();
                return new StringLit(t.Text, t.Span);
            case TokenKind.Identifier:
            case TokenKind.Keyword when t.Text is "true" or "false" or "TRUE" or "FALSE" or "null" or "undefined":
                Take();
                return t.Text switch
                {
                    "true" or "TRUE" => new BoolLit(true, t.Span),
                    "false" or "FALSE" => new BoolLit(false, t.Span),
                    "null" or "undefined" => new NullLit(t.Span),
                    _ => new Ident(t.Text, t.Span),
                };
        }
        if (Accept("("))
        {
            var inner = ParseExpression();
            Expect(")");
            return inner;
        }
        throw new ParseException($"Expressão inválida em '{(AtEnd ? "fim do arquivo" : t.Text)}'.", t.Span);
    }

    protected static NumberLit MakeNumber(Token t)
    {
        if (Lexer.TryParseInt(t.Text, out int i)) return new NumberLit(t.Text, i, true, t.Span);
        double.TryParse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d);
        return new NumberLit(t.Text, d, false, t.Span);
    }
}
