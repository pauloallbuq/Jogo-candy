using Zeus.Scripts.Gpc;
using Zeus.Scripts.Import;
using Zeus.Scripts.Syntax;

namespace Zeus.Scripts.Analysis;

public enum Compatibility { Full, Partial, Incompatible, Blocked, AnalysisOnly }

public enum SymbolKind { Variable, Constant, Define, Array, Parameter }

public sealed record SymbolInfo(string Name, SymbolKind Kind, string Type, string? Value, bool IsGlobal, string Scope, SourceSpan Span);

public sealed record FunctionInfo(
    string Name, FunctionKind Kind, FunctionCategory Category, string Description,
    IReadOnlyList<string> Parameters, IReadOnlyList<string?> Defaults, IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> BuiltinsUsed, Compatibility Compatibility, bool Convertible, string Notes, SourceSpan Span);

public sealed record EventInfo(string Kind, string Detail, string Where, SourceSpan Span);

public enum FindingKind { UnknownCommand, UnknownIdentifier, HardwareSpecific, Unsupported, Partial, Syntax }

public sealed record Finding(FindingKind Kind, DiagnosticSeverity Severity, string Message, string Subject, SourceSpan Span);

public enum ParamValueType { Number, Bool, Text, Option }
public enum UiControlKind { Slider, Checkbox, Input, Select }

public sealed record ScriptParameter(
    string Name, ParamValueType Type, UiControlKind Ui, string DefaultValue,
    double? Min, double? Max, double? Step, bool LimitsExplicit, IReadOnlyList<string> Options, string Source, SourceSpan Span);

/// <summary>Combat-automation rule hit. Any violation blocks conversion and module generation.</summary>
public sealed record PolicyViolation(string Rule, string Message, string Code, SourceSpan Span);

public sealed record AnalysisReport(
    ScriptLanguage Language,
    ProgramNode? Ast,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<FunctionInfo> Functions,
    IReadOnlyList<SymbolInfo> Symbols,
    IReadOnlyList<EventInfo> Events,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<ScriptParameter> Parameters,
    IReadOnlyList<PolicyViolation> PolicyViolations,
    int Conditionals,
    int Loops)
{
    public bool HasSyntaxErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
    public bool IsBlocked => PolicyViolations.Count > 0;
    /// <summary>Only GPC is converted to ZEUS IR; other languages are analysed only.</summary>
    public bool Convertible => Language == ScriptLanguage.Gpc && !HasSyntaxErrors && !IsBlocked;
}
