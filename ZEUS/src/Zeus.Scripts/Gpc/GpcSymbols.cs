using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Gpc;

/// <summary>Program-wide symbol table for a GPC AST: defines, globals, functions, combos.</summary>
public sealed class GpcSymbols
{
    public Dictionary<string, Expr> Defines { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, VarDeclNode> Globals { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, FunctionNode> Functions { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, FunctionNode> Combos { get; } = new(StringComparer.Ordinal);
    public FunctionNode? Main { get; private set; }
    public FunctionNode? Init { get; private set; }

    public GpcSymbols(ProgramNode program)
    {
        foreach (var item in program.Items)
        {
            switch (item)
            {
                case DefineNode d: Defines[d.Name] = d.Value; break;
                case VarDeclNode v: Globals[v.Name] = v; break;
                case FunctionNode { Kind: FunctionKind.Main } m: Main = m; break;
                case FunctionNode { Kind: FunctionKind.Init } i: Init = i; break;
                case FunctionNode { Kind: FunctionKind.Combo } c: Combos[c.Name] = c; break;
                case FunctionNode f: Functions[f.Name] = f; break;
            }
        }
    }

    /// <summary>
    /// Resolves an expression to a controller identifier: control names (PS4_R2, XB1_RT…), define aliases,
    /// raw indices, and globals initialised with a control. Returns null when it is not statically known.
    /// </summary>
    public Control? ResolveControl(Expr? e, int depth = 0)
    {
        if (e is null || depth > 8) return null;
        switch (e)
        {
            case Ident id:
                if (GpcCatalog.TryControl(id.Name, out var c)) return c;
                if (Defines.TryGetValue(id.Name, out var d)) return ResolveControl(d, depth + 1);
                if (Globals.TryGetValue(id.Name, out var g) && g.Init is not null && !g.IsArray) return ResolveControl(g.Init, depth + 1);
                return null;
            case NumberLit { IsInteger: true } n:
                return GpcCatalog.TryControl((int)n.Value, out var ci) ? ci : null;
            default:
                return null;
        }
    }

    /// <summary>Evaluates constant integer expressions (literals, defines, enum values, simple arithmetic).</summary>
    public int? ConstInt(Expr? e, int depth = 0)
    {
        if (e is null || depth > 16) return null;
        switch (e)
        {
            case NumberLit { IsInteger: true } n: return (int)n.Value;
            case BoolLit b: return b.Value ? 1 : 0;
            case Ident id when GpcCatalog.Constants.TryGetValue(id.Name, out var k): return k;
            case Ident id when Defines.TryGetValue(id.Name, out var d): return ConstInt(d, depth + 1);
            case Ident id when GpcCatalog.TryControl(id.Name, out var ctl): return (int)ctl;
            case UnaryExpr { Prefix: true, Op: "-" } u: return -ConstInt(u.Operand, depth + 1);
            case BinaryExpr b:
                var l = ConstInt(b.Left, depth + 1); var r = ConstInt(b.Right, depth + 1);
                if (l is null || r is null) return null;
                return b.Op switch
                {
                    "+" => l + r, "-" => l - r, "*" => l * r,
                    "/" => r == 0 ? null : l / r, "%" => r == 0 ? null : l % r,
                    "<<" => l << r, ">>" => l >> r, "&" => l & r, "|" => l | r, "^" => l ^ r,
                    _ => null,
                };
            default: return null;
        }
    }

    /// <summary>True when the name refers to a fire/aim control (by resolution or by alias naming).</summary>
    public bool IsFireOrAim(Expr? e)
    {
        if (ResolveControl(e) is { } c && GpcCatalog.IsFireOrAim(c)) return true;
        return e is Ident id && !GpcCatalog.TryControl(id.Name, out _) && GpcCatalog.IsFireOrAimAlias(id.Name)
               && (Defines.ContainsKey(id.Name) || Globals.ContainsKey(id.Name));
    }

    public bool IsKnownName(string name, IEnumerable<string> locals) =>
        GpcCatalog.TryControl(name, out _) || GpcCatalog.Constants.ContainsKey(name) || Defines.ContainsKey(name) ||
        Globals.ContainsKey(name) || Functions.ContainsKey(name) || Combos.ContainsKey(name) || locals.Contains(name);
}
