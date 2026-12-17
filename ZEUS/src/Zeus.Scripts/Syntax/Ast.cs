namespace Zeus.Scripts.Syntax;

/// <summary>
/// Shared abstract syntax tree used by every front-end (GPC full grammar; Lua/JavaScript structural).
/// Constructs a front-end does not understand become <see cref="UnknownNode"/> — they are never guessed.
/// </summary>
public abstract record Node(SourceSpan Span)
{
    /// <summary>Label shown in the AST viewer.</summary>
    public abstract string Label { get; }
    public virtual IEnumerable<Node> Children => [];
}

public abstract record Expr(SourceSpan Span) : Node(Span);
public abstract record Stmt(SourceSpan Span) : Node(Span);

public sealed record ProgramNode(string Language, List<Node> Items, SourceSpan Span) : Node(Span)
{
    public override string Label => $"Program ({Language})";
    public override IEnumerable<Node> Children => Items;
}

public sealed record DefineNode(string Name, Expr Value, SourceSpan Span) : Node(Span)
{
    public override string Label => $"define {Name}";
    public override IEnumerable<Node> Children => [Value];
}

/// <summary>Variable or constant declaration. ArrayLength/ArrayInit set for arrays.</summary>
public sealed record VarDeclNode(string TypeName, string Name, Expr? Init, bool IsConst, bool IsArray, Expr? ArrayLength,
                                 List<Expr>? ArrayInit, bool IsGlobal, SourceSpan Span) : Stmt(Span)
{
    public override string Label => $"{(IsConst ? "const " : "")}{TypeName} {Name}{(IsArray ? "[]" : "")}";
    public override IEnumerable<Node> Children =>
        (Init is null ? [] : new Node[] { Init }).Concat(ArrayLength is null ? [] : [ArrayLength]).Concat(ArrayInit ?? []);
}

public enum FunctionKind { Function, Combo, Main, Init, Local, Arrow, Method }

public sealed record FunctionNode(FunctionKind Kind, string Name, List<string> Parameters, List<Expr?> Defaults, BlockNode Body, SourceSpan Span) : Node(Span)
{
    public override string Label => Kind switch
    {
        FunctionKind.Main => "main",
        FunctionKind.Init => "init",
        _ => $"{Kind.ToString().ToLowerInvariant()} {Name}({string.Join(", ", Parameters)})",
    };
    public override IEnumerable<Node> Children => [Body];
}

public sealed record BlockNode(List<Stmt> Statements, SourceSpan Span) : Stmt(Span)
{
    public override string Label => "{ }";
    public override IEnumerable<Node> Children => Statements;
}

public sealed record IfNode(Expr Condition, Stmt Then, Stmt? Else, SourceSpan Span) : Stmt(Span)
{
    public override string Label => "if";
    public override IEnumerable<Node> Children => Else is null ? [Condition, Then] : [Condition, Then, Else];
}

public sealed record WhileNode(Expr Condition, Stmt Body, bool IsDoWhile, SourceSpan Span) : Stmt(Span)
{
    public override string Label => IsDoWhile ? "do-while" : "while";
    public override IEnumerable<Node> Children => [Condition, Body];
}

public sealed record ForNode(Stmt? Init, Expr? Condition, Expr? Step, Stmt Body, SourceSpan Span) : Stmt(Span)
{
    public override string Label => "for";
    public override IEnumerable<Node> Children =>
        new Node?[] { Init, Condition, Step, Body }.Where(n => n is not null).Cast<Node>();
}

public sealed record ReturnNode(Expr? Value, SourceSpan Span) : Stmt(Span)
{
    public override string Label => "return";
    public override IEnumerable<Node> Children => Value is null ? [] : [Value];
}

/// <summary>GPC top-level "remap A -> B;" or "unmap A;" declaration (To is null for unmap).</summary>
public sealed record RemapNode(Expr From, Expr? To, SourceSpan Span) : Stmt(Span)
{
    public override string Label => To is null ? "unmap" : "remap";
    public override IEnumerable<Node> Children => To is null ? [From] : [From, To];
}

/// <summary>Module dependency (import/require/#include).</summary>
public sealed record ImportNode(string Module, SourceSpan Span) : Stmt(Span)
{
    public override string Label => $"import {Module}";
}

public sealed record BreakNode(SourceSpan Span) : Stmt(Span) { public override string Label => "break"; }
public sealed record ContinueNode(SourceSpan Span) : Stmt(Span) { public override string Label => "continue"; }

public sealed record ExprStmt(Expr Expression, SourceSpan Span) : Stmt(Span)
{
    public override string Label => "expr";
    public override IEnumerable<Node> Children => [Expression];
}

/// <summary>Source the parser could not interpret. Text is kept verbatim for reports.</summary>
public sealed record UnknownNode(string Text, string Reason, SourceSpan Span) : Stmt(Span)
{
    public override string Label => $"? {Reason}";
}

public sealed record NumberLit(string Raw, double Value, bool IsInteger, SourceSpan Span) : Expr(Span)
{
    public override string Label => Raw;
}

public sealed record StringLit(string Value, SourceSpan Span) : Expr(Span)
{
    public override string Label => $"\"{Value}\"";
}

public sealed record BoolLit(bool Value, SourceSpan Span) : Expr(Span)
{
    public override string Label => Value ? "true" : "false";
}

public sealed record NullLit(SourceSpan Span) : Expr(Span) { public override string Label => "null"; }

public sealed record Ident(string Name, SourceSpan Span) : Expr(Span) { public override string Label => Name; }

public sealed record CallExpr(Expr Callee, List<Expr> Args, SourceSpan Span) : Expr(Span)
{
    public string? CalleeName => Callee switch { Ident i => i.Name, MemberExpr m => m.FullName, _ => null };
    public override string Label => $"call {CalleeName ?? "(expr)"}";
    public override IEnumerable<Node> Children => Args;
}

public sealed record MemberExpr(Expr Target, string Member, SourceSpan Span) : Expr(Span)
{
    public string FullName => Target switch { Ident i => $"{i.Name}.{Member}", MemberExpr m => $"{m.FullName}.{Member}", _ => $"?.{Member}" };
    public override string Label => $".{Member}";
    public override IEnumerable<Node> Children => [Target];
}

public sealed record IndexExpr(Expr Target, Expr Index, SourceSpan Span) : Expr(Span)
{
    public override string Label => "[ ]";
    public override IEnumerable<Node> Children => [Target, Index];
}

public sealed record BinaryExpr(string Op, Expr Left, Expr Right, SourceSpan Span) : Expr(Span)
{
    public override string Label => Op;
    public override IEnumerable<Node> Children => [Left, Right];
}

public sealed record UnaryExpr(string Op, Expr Operand, bool Prefix, SourceSpan Span) : Expr(Span)
{
    public override string Label => Prefix ? $"{Op}x" : $"x{Op}";
    public override IEnumerable<Node> Children => [Operand];
}

public sealed record AssignExpr(string Op, Expr Target, Expr Value, SourceSpan Span) : Expr(Span)
{
    public override string Label => Op;
    public override IEnumerable<Node> Children => [Target, Value];
}

public sealed record ConditionalExpr(Expr Condition, Expr WhenTrue, Expr WhenFalse, SourceSpan Span) : Expr(Span)
{
    public override string Label => "?:";
    public override IEnumerable<Node> Children => [Condition, WhenTrue, WhenFalse];
}

/// <summary>Expression the structural front-ends keep as raw text.</summary>
public sealed record OpaqueExpr(string Text, SourceSpan Span) : Expr(Span) { public override string Label => $"‹{Text}›"; }

public static class AstWalker
{
    public static IEnumerable<Node> Descendants(Node root)
    {
        var stack = new Stack<Node>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            yield return n;
            foreach (var c in n.Children.Reverse()) stack.Push(c);
        }
    }
}
