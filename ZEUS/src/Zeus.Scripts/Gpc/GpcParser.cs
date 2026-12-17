using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Gpc;

/// <summary>
/// Recursive-descent parser for the GPC language (C-like scripting used by Cronus devices).
/// Top level: define, data, enum, variable/const declarations, init, main, combo, function.
/// Errors are recorded and the parser resynchronises, so one bad line does not hide the rest.
/// </summary>
public sealed class GpcParser : ParserBase
{
    public static readonly HashSet<string> TypeNames =
        ["int", "int8", "int16", "int32", "uint8", "uint16", "uint32", "string", "image", "fix32", "bool"];

    public static readonly HashSet<string> Keywords =
    [
        "define", "data", "enum", "const", "init", "main", "combo", "function", "if", "else", "while", "for", "do",
        "return", "break", "continue", "TRUE", "FALSE",
        .. TypeNames,
    ];

    public static readonly LexerOptions Options = new()
    {
        CStyleComments = true, Keywords = Keywords, Operators = LexerOptions.COperators,
    };

    public GpcParser(string source) : base(source, Options) { }

    public static ProgramNode Parse(string source, out List<Diagnostic> diagnostics)
    {
        var p = new GpcParser(source);
        var prog = p.ParseProgram();
        diagnostics = p.Diagnostics;
        return prog;
    }

    public ProgramNode ParseProgram()
    {
        var items = new List<Node>();
        var start = Cur.Span;
        while (!AtEnd)
        {
            int before = Pos;
            try
            {
                items.AddRange(ParseTopLevel());
            }
            catch (ParseException ex)
            {
                Error(ex);
                Pos = before;
                var sp = Cur.Span;
                SynchronizeTopLevel(before);
                items.Add(new UnknownNode(TextBetween(before, Pos), "declaração não reconhecida", sp));
            }
        }
        return new ProgramNode("GPC", items, start);
    }

    private static readonly HashSet<string> DeclarationStarts =
        ["define", "int", "const", "main", "init", "combo", "function", "remap", "unmap", "enum", "data", "int8", "int16", "int32", "uint8", "uint16", "uint32", "fix32", "string"];

    /// <summary>Skips a broken top-level region: stops after a balanced <c>}</c> or <c>;</c>, or before the
    /// next declaration keyword at depth 0, so a valid declaration after garbage is never swallowed.</summary>
    private void SynchronizeTopLevel(int start)
    {
        int depth = 0;
        while (!AtEnd)
        {
            if (depth == 0 && Pos > start && Cur.Kind is TokenKind.Identifier or TokenKind.Keyword && DeclarationStarts.Contains(Cur.Text)) return;
            if (Check("{")) depth++;
            else if (Check("}")) { Pos++; if (depth <= 1) return; depth--; continue; }
            else if (Check(";") && depth == 0) { Pos++; return; }
            Pos++;
        }
        if (Pos == start && !AtEnd) Pos++;
    }

    private IEnumerable<Node> ParseTopLevel()
    {
        var t = Cur;
        if (CheckIdent("define"))
        {
            Take();
            var name = ExpectIdentifier();
            Expect("=");
            var value = ParseExpression();
            Expect(";");
            return [new DefineNode(name.Text, value, t.Span)];
        }
        if (CheckIdent("data"))
        {
            Take();
            Expect("(");
            var values = new List<Expr>();
            if (!Check(")")) do { values.Add(ParseExpression()); } while (Accept(","));
            Expect(")");
            Expect(";");
            return [new VarDeclNode("data", "data", null, true, true, null, values, true, t.Span)];
        }
        if (CheckIdent("enum")) return ParseEnum();
        if ((CheckIdent("remap") || CheckIdent("unmap")) && PeekTok().Kind == TokenKind.Identifier)
        {
            bool isUnmap = Take().Text == "unmap";
            var from = ParseExpression();
            Expr? to = null;
            if (!isUnmap) { Expect("->"); to = ParseExpression(); }
            Expect(";");
            return [new RemapNode(from, to, t.Span)];
        }
        if (CheckIdent("init") && PeekTok().Is("{")) { Take(); return [new FunctionNode(FunctionKind.Init, "init", [], [], ParseBlock(), t.Span)]; }
        if (CheckIdent("main") && PeekTok().Is("{")) { Take(); return [new FunctionNode(FunctionKind.Main, "main", [], [], ParseBlock(), t.Span)]; }
        if (CheckIdent("combo"))
        {
            Take();
            var name = ExpectIdentifier();
            return [new FunctionNode(FunctionKind.Combo, name.Text, [], [], ParseBlock(), t.Span)];
        }
        if (CheckIdent("function"))
        {
            Take();
            var name = ExpectIdentifier();
            Expect("(");
            var ps = new List<string>();
            if (!Check(")")) do { ps.Add(ExpectIdentifier().Text); } while (Accept(","));
            Expect(")");
            return [new FunctionNode(FunctionKind.Function, name.Text, ps, ps.Select(_ => (Expr?)null).ToList(), ParseBlock(), t.Span)];
        }
        if (CheckIdent("const") || TypeNames.Contains(Cur.Text))
            return ParseDeclaration(isGlobal: true);

        throw new ParseException($"Declaração de nível superior desconhecida: '{t.Text}'.", t.Span);
    }

    private IEnumerable<Node> ParseEnum()
    {
        var start = Take().Span;
        Expect("{");
        var result = new List<Node>();
        int next = 0;
        while (!Check("}"))
        {
            var name = ExpectIdentifier();
            Expr value;
            if (Accept("="))
            {
                value = ParseExpression();
                if (value is NumberLit { IsInteger: true } n) next = (int)n.Value;
            }
            else value = new NumberLit(next.ToString(), next, true, name.Span);
            next++;
            result.Add(new DefineNode(name.Text, value, name.Span));
            if (!Accept(",")) break;
        }
        Expect("}");
        Accept(";");
        return result;
    }

    private List<Node> ParseDeclaration(bool isGlobal)
    {
        var start = Cur.Span;
        bool isConst = Accept("const");
        string type = TypeNames.Contains(Cur.Text) ? Take().Text : "int";
        var decls = new List<Node>();
        do
        {
            var name = ExpectIdentifier();
            bool isArray = false;
            Expr? length = null, init = null;
            List<Expr>? arrayInit = null;
            while (Accept("["))
            {
                isArray = true;
                if (!Check("]")) length = ParseExpression();
                Expect("]");
            }
            if (Accept("="))
            {
                if (Accept("{"))
                {
                    arrayInit = new List<Expr>();
                    if (!Check("}")) do { if (Check("}")) break; arrayInit.Add(ParseArrayElement()); } while (Accept(","));
                    Expect("}");
                    isArray = true;
                }
                else init = ParseExpression();
            }
            decls.Add(new VarDeclNode(type, name.Text, init, isConst, isArray, length, arrayInit, isGlobal, name.Span));
        } while (Accept(","));
        Expect(";");
        return decls;
    }

    private Expr ParseArrayElement()
    {
        if (!Check("{")) return ParseExpression();
        // nested initialiser (2-D tables): flatten into an opaque marker
        var start = Cur.Span;
        int from = Pos;
        int depth = 0;
        do
        {
            if (Check("{")) depth++;
            else if (Check("}")) depth--;
            Pos++;
        } while (depth > 0 && !AtEnd);
        return new OpaqueExpr(TextBetween(from, Pos), start);
    }

    private BlockNode ParseBlock()
    {
        var open = Expect("{");
        var stmts = new List<Stmt>();
        while (!Check("}") && !AtEnd)
        {
            int before = Pos;
            try
            {
                stmts.AddRange(ParseStatement());
            }
            catch (ParseException ex)
            {
                Error(ex);
                Pos = before;
                var sp = Cur.Span;
                Synchronize();
                if (Pos == before) Pos++;
                stmts.Add(new UnknownNode(TextBetween(before, Pos), "instrução não reconhecida", sp));
            }
        }
        var close = Expect("}");
        return new BlockNode(stmts, Join(open.Span, close.Span));
    }

    private Stmt ParseSingle()
    {
        var list = ParseStatement();
        return list.Count == 1 ? list[0] : new BlockNode(list, list.Count > 0 ? list[0].Span : Cur.Span);
    }

    private List<Stmt> ParseStatement()
    {
        var t = Cur;
        if (Check("{")) return [ParseBlock()];
        if (Accept(";")) return [];
        if (CheckIdent("if"))
        {
            Take();
            Expect("(");
            var cond = ParseExpression();
            Expect(")");
            var then = ParseSingle();
            Stmt? els = null;
            if (CheckIdent("else")) { Take(); els = ParseSingle(); }
            return [new IfNode(cond, then, els, t.Span)];
        }
        if (CheckIdent("while"))
        {
            Take();
            Expect("(");
            var cond = ParseExpression();
            Expect(")");
            return [new WhileNode(cond, ParseSingle(), false, t.Span)];
        }
        if (CheckIdent("do"))
        {
            Take();
            var body = ParseSingle();
            if (!CheckIdent("while")) throw new ParseException("Esperado 'while' após bloco 'do'.", Cur.Span);
            Take();
            Expect("(");
            var cond = ParseExpression();
            Expect(")");
            Expect(";");
            return [new WhileNode(cond, body, true, t.Span)];
        }
        if (CheckIdent("for"))
        {
            Take();
            Expect("(");
            Stmt? init = null;
            if (!Check(";")) init = new ExprStmt(ParseExpression(), Cur.Span);
            Expect(";");
            Expr? cond = Check(";") ? null : ParseExpression();
            Expect(";");
            Expr? step = Check(")") ? null : ParseExpression();
            Expect(")");
            return [new ForNode(init, cond, step, ParseSingle(), t.Span)];
        }
        if (CheckIdent("return"))
        {
            Take();
            Expr? v = Check(";") ? null : ParseExpression();
            Expect(";");
            return [new ReturnNode(v, t.Span)];
        }
        if (CheckIdent("break")) { Take(); Expect(";"); return [new BreakNode(t.Span)]; }
        if (CheckIdent("continue")) { Take(); Expect(";"); return [new ContinueNode(t.Span)]; }
        if (CheckIdent("const") || (TypeNames.Contains(Cur.Text) && PeekTok().Kind == TokenKind.Identifier))
            return ParseDeclaration(isGlobal: false).Cast<Stmt>().ToList();

        var e = ParseExpression();
        Expect(";");
        return [new ExprStmt(e, e.Span)];
    }
}
