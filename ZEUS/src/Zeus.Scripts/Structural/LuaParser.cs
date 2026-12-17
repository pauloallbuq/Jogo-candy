using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Structural;

/// <summary>
/// Structural Lua front-end: functions (global, local, methods), local/global assignments, if/elseif/else,
/// while/for/repeat, returns, calls and require(). Operators are normalised to the shared AST
/// (and→&amp;&amp;, or→||, not→!, ~=→!=). Table constructors are kept as opaque text.
/// Lua is analysed only; it is never converted or executed.
/// </summary>
public sealed class LuaParser
{
    private static readonly HashSet<string> Kw =
    [
        "and", "break", "do", "else", "elseif", "end", "false", "for", "function", "goto", "if", "in", "local",
        "nil", "not", "or", "repeat", "return", "then", "true", "until", "while",
    ];

    public static readonly LexerOptions Options = new()
    {
        CStyleComments = false, LuaComments = true, Keywords = Kw, Operators = LexerOptions.LuaOperators,
    };

    private readonly List<Token> _t;
    private readonly string _src;
    private int _p;
    public List<Diagnostic> Diagnostics { get; } = new();

    private LuaParser(string source)
    {
        _src = source;
        var lx = new Lexer(source, Options);
        _t = lx.Tokenize();
        Diagnostics.AddRange(lx.Diagnostics);
    }

    public static ProgramNode Parse(string source, out List<Diagnostic> diagnostics)
    {
        var p = new LuaParser(source);
        var start = p.Cur.Span;
        var items = p.BlockUntil(isGlobal: true).Cast<Node>().ToList();
        while (!p.AtEnd)
        {
            p.Diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, "LUA002", $"'{p.Cur.Text}' inesperado.", p.Cur.Span));
            p._p++;
            items.AddRange(p.BlockUntil(true));
        }
        diagnostics = p.Diagnostics;
        return new ProgramNode("Lua", items, start);
    }

    private Token Cur => _t[Math.Min(_p, _t.Count - 1)];
    private Token Peek(int k = 1) => _t[Math.Min(_p + k, _t.Count - 1)];
    private bool AtEnd => Cur.Kind == TokenKind.Eof;
    private bool Check(string s) => Cur.Is(s);
    private bool Accept(string s) { if (!Check(s)) return false; _p++; return true; }
    private Token Expect(string s) => Check(s) ? _t[_p++] : throw new ParseException($"Esperado '{s}', encontrado '{Cur.Text}'.", Cur.Span);
    private Token Name() => Cur.Kind == TokenKind.Identifier ? _t[_p++] : throw new ParseException($"Esperado nome, encontrado '{Cur.Text}'.", Cur.Span);

    private string Text(int from, int to)
    {
        if (to <= from) return "";
        int a = _t[from].Span.Offset;
        var last = _t[Math.Min(to, _t.Count) - 1];
        return _src[a..Math.Min(_src.Length, last.Span.Offset + last.Span.Length)];
    }

    private static bool IsBlockEnd(Token t) => t.Kind == TokenKind.Eof || (t.Kind == TokenKind.Keyword && t.Text is "end" or "else" or "elseif" or "until");

    private List<Stmt> BlockUntil(bool isGlobal)
    {
        var list = new List<Stmt>();
        while (!IsBlockEnd(Cur))
        {
            int before = _p;
            try { list.AddRange(Statement(isGlobal)); }
            catch (ParseException ex)
            {
                Diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, "LUA001", ex.Message, ex.Span));
                var sp = _t[before].Span;
                _p = before + 1;
                // skip to the next token that starts a statement on a later line
                while (!AtEnd && !IsBlockEnd(Cur) && Cur.Span.Line == sp.Line) _p++;
                list.Add(new UnknownNode(Text(before, _p), "construção Lua não analisada", sp));
            }
        }
        return list;
    }

    private BlockNode Body(SourceSpan at) => new(BlockUntil(false), at);

    private List<Stmt> Statement(bool isGlobal)
    {
        var t = Cur;
        if (Accept(";")) return [];
        if (Check("local") && Peek().Is("function"))
        {
            _p += 2;
            var name = Name().Text;
            return [Function(FunctionKind.Local, name, t.Span).AsStmt()];
        }
        if (Check("function"))
        {
            _p++;
            var name = Name().Text;
            var kind = FunctionKind.Function;
            while (Check(".") || Check(":")) { if (Cur.Text == ":") kind = FunctionKind.Method; _p++; name += (kind == FunctionKind.Method ? ":" : ".") + Name().Text; }
            return [Function(kind, name, t.Span).AsStmt()];
        }
        if (Accept("local"))
        {
            var names = new List<Token> { Name() };
            while (Accept(",")) names.Add(Name());
            var values = new List<Expr>();
            if (Accept("=")) { values.Add(Expr()); while (Accept(",")) values.Add(Expr()); }
            return names.Select((n, i) => (Stmt)new VarDeclNode("local", n.Text, i < values.Count ? values[i] : null, false, false, null, null, false, n.Span)).ToList();
        }
        if (Accept("if"))
        {
            var cond = Expr();
            Expect("then");
            var then = Body(t.Span);
            Stmt? els = ElseChain();
            return [new IfNode(cond, then, els, t.Span)];
        }
        if (Accept("while"))
        {
            var c = Expr(); Expect("do");
            var b = Body(t.Span); Expect("end");
            return [new WhileNode(c, b, false, t.Span)];
        }
        if (Accept("repeat"))
        {
            var b = Body(t.Span); Expect("until");
            return [new WhileNode(new UnaryExpr("!", Expr(), true, t.Span), b, true, t.Span)];
        }
        if (Accept("for"))
        {
            int from = _p;
            while (!AtEnd && !Check("do")) _p++;
            var header = Text(from, _p);
            Expect("do");
            var b = Body(t.Span); Expect("end");
            return [new ForNode(null, new OpaqueExpr(header, t.Span), null, b, t.Span)];
        }
        if (Accept("do")) { var b = Body(t.Span); Expect("end"); return [b]; }
        if (Accept("return"))
        {
            Expr? v = IsBlockEnd(Cur) || Check(";") ? null : Expr();
            while (Accept(",")) Expr();
            Accept(";");
            return [new ReturnNode(v, t.Span)];
        }
        if (Accept("break")) return [new BreakNode(t.Span)];
        if (Check("goto") || Check("::")) throw new ParseException("goto/labels não são analisados.", t.Span);

        // assignment or call
        var first = Suffixed();
        if (Check("=") || Check(","))
        {
            var targets = new List<Expr> { first };
            while (Accept(",")) targets.Add(Suffixed());
            Expect("=");
            var values = new List<Expr> { Expr() };
            while (Accept(",")) values.Add(Expr());
            return targets.Select((tg, i) =>
                tg is Ident id && isGlobal
                    ? (Stmt)new VarDeclNode("global", id.Name, i < values.Count ? values[i] : null, false, false, null, null, true, tg.Span)
                    : new ExprStmt(new AssignExpr("=", tg, i < values.Count ? values[i] : new NullLit(tg.Span), tg.Span), tg.Span)).ToList();
        }
        if (first is CallExpr { CalleeName: "require" } req && req.Args.FirstOrDefault() is StringLit s)
            return [new ImportNode(s.Value, t.Span)];
        if (first is not CallExpr) throw new ParseException("Instrução sem efeito ou não reconhecida.", t.Span);
        return [new ExprStmt(first, first.Span)];
    }

    private Stmt? ElseChain()
    {
        var t = Cur;
        if (Accept("elseif"))
        {
            var c = Expr(); Expect("then");
            var b = Body(t.Span);
            return new IfNode(c, b, ElseChain(), t.Span);
        }
        if (Accept("else")) { var b = Body(t.Span); Expect("end"); return b; }
        Expect("end");
        return null;
    }

    private FunctionNode Function(FunctionKind kind, string name, SourceSpan at)
    {
        Expect("(");
        var ps = new List<string>();
        if (kind == FunctionKind.Method) ps.Add("self");
        if (!Check(")")) do { if (Accept("...")) { ps.Add("..."); break; } ps.Add(Name().Text); } while (Accept(","));
        Expect(")");
        var body = Body(at);
        Expect("end");
        return new FunctionNode(kind, name, ps, ps.Select(_ => (Expr?)null).ToList(), body, at);
    }

    // ---------- expressions ----------
    private static readonly (string[] Ops, bool Right)[] Levels =
    [
        (["or"], false), (["and"], false), (["<", ">", "<=", ">=", "~=", "=="], false), (["|"], false), (["~"], false), (["&"], false),
        (["<<", ">>"], false), ([".."], true), (["+", "-"], false), (["*", "/", "//", "%"], false),
    ];

    private Expr Expr() => Binary(0);

    private Expr Binary(int level)
    {
        if (level >= Levels.Length) return Unary();
        var left = Binary(level + 1);
        while (Levels[level].Ops.Contains(Cur.Text) && Cur.Kind is TokenKind.Operator or TokenKind.Keyword)
        {
            var op = _t[_p++].Text;
            var right = Levels[level].Right ? Binary(level) : Binary(level + 1);
            left = new BinaryExpr(Normalize(op), left, right, left.Span);
        }
        return left;
    }

    private static string Normalize(string op) => op switch { "and" => "&&", "or" => "||", "~=" => "!=", "not" => "!", _ => op };

    private Expr Unary()
    {
        if (Cur.Text is "not" or "-" or "#" or "~" && Cur.Kind is TokenKind.Keyword or TokenKind.Operator)
        {
            var t = _t[_p++];
            var operand = Unary();
            if (t.Text == "-" && operand is NumberLit n) return new NumberLit("-" + n.Raw, -n.Value, n.IsInteger, t.Span);
            return new UnaryExpr(Normalize(t.Text), operand, true, t.Span);
        }
        var e = Primary();
        if (Check("^")) { _p++; e = new BinaryExpr("^", e, Unary(), e.Span); }
        return e;
    }

    private Expr Primary()
    {
        var t = Cur;
        switch (t.Kind)
        {
            case TokenKind.Number: _p++; return MakeNumber(t);
            case TokenKind.String: _p++; return new StringLit(t.Text, t.Span);
        }
        if (Accept("nil")) return new NullLit(t.Span);
        if (Accept("true")) return new BoolLit(true, t.Span);
        if (Accept("false")) return new BoolLit(false, t.Span);
        if (Accept("...")) return new Ident("...", t.Span);
        if (Check("{")) return Table();
        if (Accept("function"))
        {
            var f = Function(FunctionKind.Function, "<anonymous>", t.Span);
            return new OpaqueExpr($"function({string.Join(", ", f.Parameters)}) … end", t.Span);
        }
        return Suffixed();
    }

    private Expr Table()
    {
        var start = Cur.Span;
        int from = _p, depth = 0;
        do
        {
            if (Check("{")) depth++;
            else if (Check("}")) depth--;
            _p++;
        } while (depth > 0 && !AtEnd);
        return new OpaqueExpr(Text(from, _p), start);
    }

    private Expr Suffixed()
    {
        Expr e;
        var t = Cur;
        if (Accept("(")) { e = Expr(); Expect(")"); }
        else e = new Ident(Name().Text, t.Span);
        while (true)
        {
            if (Check(".")) { _p++; var n = Name(); e = new MemberExpr(e, n.Text, n.Span); }
            else if (Check("[")) { _p++; var i = Expr(); Expect("]"); e = new IndexExpr(e, i, e.Span); }
            else if (Check(":")) { _p++; var n = Name(); e = new MemberExpr(e, n.Text, n.Span); e = new CallExpr(e, Args(), e.Span); }
            else if (Check("(") || Cur.Kind == TokenKind.String || Check("{")) e = new CallExpr(e, Args(), e.Span);
            else return e;
        }
    }

    private List<Expr> Args()
    {
        if (Cur.Kind == TokenKind.String) { var s = _t[_p++]; return [new StringLit(s.Text, s.Span)]; }
        if (Check("{")) return [Table()];
        Expect("(");
        var a = new List<Expr>();
        if (!Check(")")) do { a.Add(Expr()); } while (Accept(","));
        Expect(")");
        return a;
    }

    private static NumberLit MakeNumber(Token t)
    {
        if (Lexer.TryParseInt(t.Text, out int i)) return new NumberLit(t.Text, i, true, t.Span);
        double.TryParse(t.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d);
        return new NumberLit(t.Text, d, false, t.Span);
    }
}
