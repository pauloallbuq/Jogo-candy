using System.Text.Json;
using System.Text.Json.Serialization;
using Zeus.Scripts.Gpc;

namespace Zeus.Scripts.IR;

/// <summary>
/// ZEUS IR — the intermediate representation produced by the converter and executed by <see cref="Runtime.IrInterpreter"/>.
/// It is capability-free by construction: there are no instructions for files, network, processes, time of day or
/// randomness. A module can only read controller inputs, its own variables, and write controller outputs.
/// Values are 32-bit integers on the GPC scale (sticks −100..100, buttons/triggers 0..100).
/// </summary>
public sealed class IrModule
{
    public const int FormatVersion = 1;
    public int Format { get; set; } = FormatVersion;
    public string Name { get; set; } = "";
    public string SourceLanguage { get; set; } = "GPC";
    public List<IrVariable> Variables { get; set; } = new();
    public List<string> Parameters { get; set; } = new();
    public List<IrFunction> Functions { get; set; } = new();
    public List<IrFunction> Combos { get; set; } = new();
    public List<IrStmt> Init { get; set; } = new();
    public List<IrStmt> Main { get; set; } = new();
    /// <summary>Module-level remaps/unmaps (GPC "remap A -> B;"), active on every tick.</summary>
    public List<IrStmt> Remaps { get; set; } = new();
}

public sealed record IrVariable(string Name, int Length, List<int> Initial, bool IsConst, bool IsArray);

public sealed record IrFunction(string Name, List<string> Parameters, List<IrStmt> Body, int SourceLine);

public enum ReadMode { Current, Input, Previous }
public enum ComboAction { Run, Stop, Restart }

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$e")]
[JsonDerivedType(typeof(IrConst), "const")]
[JsonDerivedType(typeof(IrVar), "var")]
[JsonDerivedType(typeof(IrIndex), "index")]
[JsonDerivedType(typeof(IrGet), "get")]
[JsonDerivedType(typeof(IrEvent), "event")]
[JsonDerivedType(typeof(IrPressTime), "ptime")]
[JsonDerivedType(typeof(IrComboState), "combo_state")]
[JsonDerivedType(typeof(IrBuiltin), "builtin")]
[JsonDerivedType(typeof(IrUnary), "unary")]
[JsonDerivedType(typeof(IrBinary), "binary")]
[JsonDerivedType(typeof(IrCall), "call")]
[JsonDerivedType(typeof(IrConditional), "cond")]
public abstract record IrExpr;

public sealed record IrConst(int Value) : IrExpr;
public sealed record IrVar(string Name) : IrExpr;
public sealed record IrIndex(string Array, IrExpr Index) : IrExpr;
public sealed record IrGet(IrExpr Control, ReadMode Mode) : IrExpr;
public sealed record IrEvent(IrExpr Control, bool Press) : IrExpr;
public sealed record IrPressTime(IrExpr Control) : IrExpr;
public sealed record IrComboState(string Combo, bool Running) : IrExpr;
/// <summary>abs, inv, pow, isqrt, min, max, clamp, test_bit, tick_ms.</summary>
public sealed record IrBuiltin(string Name, List<IrExpr> Args) : IrExpr;
public sealed record IrUnary(string Op, IrExpr Operand) : IrExpr;
public sealed record IrBinary(string Op, IrExpr Left, IrExpr Right) : IrExpr;
public sealed record IrCall(string Function, List<IrExpr> Args) : IrExpr;
public sealed record IrConditional(IrExpr Condition, IrExpr WhenTrue, IrExpr WhenFalse) : IrExpr;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$s")]
[JsonDerivedType(typeof(IrAssign), "assign")]
[JsonDerivedType(typeof(IrSetOutput), "set")]
[JsonDerivedType(typeof(IrIf), "if")]
[JsonDerivedType(typeof(IrLoop), "loop")]
[JsonDerivedType(typeof(IrBreak), "break")]
[JsonDerivedType(typeof(IrContinue), "continue")]
[JsonDerivedType(typeof(IrReturn), "return")]
[JsonDerivedType(typeof(IrEval), "eval")]
[JsonDerivedType(typeof(IrComboControl), "combo")]
[JsonDerivedType(typeof(IrCallCombo), "call_combo")]
[JsonDerivedType(typeof(IrWait), "wait")]
[JsonDerivedType(typeof(IrRemap), "remap")]
[JsonDerivedType(typeof(IrUnmap), "unmap")]
[JsonDerivedType(typeof(IrBlock), "block")]
[JsonDerivedType(typeof(IrSensitivity), "sensitivity")]
public abstract record IrStmt
{
    /// <summary>Line in the original script (0 = generated).</summary>
    public int Line { get; init; }
}

public sealed record IrAssign(string Name, IrExpr? Index, string Op, IrExpr Value) : IrStmt;
public sealed record IrSetOutput(IrExpr Control, IrExpr Value) : IrStmt;
public sealed record IrIf(IrExpr Condition, List<IrStmt> Then, List<IrStmt> Else) : IrStmt;
/// <summary>while / do-while / for (Step runs after each iteration, also after continue).</summary>
public sealed record IrLoop(IrExpr? Condition, List<IrStmt> Body, List<IrStmt> Step, bool TestAfter) : IrStmt;
public sealed record IrBreak : IrStmt;
public sealed record IrContinue : IrStmt;
public sealed record IrReturn(IrExpr? Value) : IrStmt;
public sealed record IrEval(IrExpr Expression) : IrStmt;
public sealed record IrComboControl(string Combo, ComboAction Action) : IrStmt;
public sealed record IrCallCombo(string Combo) : IrStmt;
public sealed record IrWait(IrExpr Milliseconds) : IrStmt;
public sealed record IrRemap(IrExpr From, IrExpr To) : IrStmt;
public sealed record IrUnmap(IrExpr Control) : IrStmt;
public sealed record IrBlock(IrExpr Control, IrExpr Milliseconds) : IrStmt;
public sealed record IrSensitivity(IrExpr Control, IrExpr Percent) : IrStmt;

public static class IrSerializer
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        MaxDepth = 256,
    };

    public static string Serialize(IrModule m) => JsonSerializer.Serialize(m, Options);
    public static IrModule Deserialize(string json) =>
        JsonSerializer.Deserialize<IrModule>(json, Options) ?? throw new JsonException("IR vazia.");

    public static string ControlName(IrExpr e) => e is IrConst c && Enum.IsDefined((Control)c.Value) ? ((Control)c.Value).ToString() : IrPrinter.Expr(e);
}
