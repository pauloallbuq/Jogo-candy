using System.Globalization;
using System.Text;

namespace Zeus.Scripts.Syntax;

public enum TokenKind { Identifier, Number, String, Operator, Punct, Keyword, Eof }

public readonly record struct SourceSpan(int Line, int Column, int Offset, int Length)
{
    public override string ToString() => $"{Line}:{Column}";
}

public readonly record struct Token(TokenKind Kind, string Text, SourceSpan Span)
{
    public bool Is(string text) => Text == text && Kind is TokenKind.Operator or TokenKind.Punct or TokenKind.Keyword;
    public override string ToString() => $"{Kind}('{Text}') @{Span}";
}

public enum DiagnosticSeverity { Info, Warning, Error }

public sealed record Diagnostic(DiagnosticSeverity Severity, string Code, string Message, SourceSpan Span)
{
    public override string ToString() => $"{Span} {Severity} {Code}: {Message}";
}

public sealed class LexerOptions
{
    public bool CStyleComments { get; init; } = true;   // // and /* */
    public bool LuaComments { get; init; }              // -- and --[[ ]]
    public bool HashComments { get; init; }             // # (not used by GPC)
    public HashSet<string> Keywords { get; init; } = new();
    /// <summary>Operators, longest first matching is applied automatically.</summary>
    public string[] Operators { get; init; } = [];

    public static readonly string[] COperators =
    [
        ">>=", "<<=", "===", "!==", "...", "=>", "->",
        "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", "<<", ">>",
        "+", "-", "*", "/", "%", "=", "<", ">", "!", "~", "&", "|", "^", "?", ":", ".",
    ];

    public static readonly string[] LuaOperators =
    [
        "...", "==", "~=", "<=", ">=", "//", "..", "::", "<<", ">>",
        "+", "-", "*", "/", "%", "^", "#", "&", "~", "|", "<", ">", "=", ":", ".",
    ];
}

/// <summary>
/// Configurable lexer shared by the GPC, Lua and JavaScript front-ends.
/// Never throws: malformed input produces diagnostics and the lexer keeps going.
/// </summary>
public sealed class Lexer
{
    private const string Punctuation = "(){}[];,";
    private readonly string _src;
    private readonly LexerOptions _opt;
    private readonly string[] _ops;
    private int _pos, _line = 1, _col = 1;

    public List<Diagnostic> Diagnostics { get; } = new();

    public Lexer(string source, LexerOptions options)
    {
        _src = source ?? "";
        _opt = options;
        _ops = options.Operators.OrderByDescending(o => o.Length).ToArray();
    }

    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();
        while (true)
        {
            SkipTrivia();
            if (_pos >= _src.Length) { tokens.Add(new Token(TokenKind.Eof, "", Here(0))); return tokens; }
            tokens.Add(Next());
        }
    }

    private SourceSpan Here(int length) => new(_line, _col, _pos, length);

    private char Peek(int k = 0) => _pos + k < _src.Length ? _src[_pos + k] : '\0';

    private void Advance(int n = 1)
    {
        for (int i = 0; i < n && _pos < _src.Length; i++)
        {
            if (_src[_pos] == '\n') { _line++; _col = 1; } else _col++;
            _pos++;
        }
    }

    private void SkipTrivia()
    {
        while (_pos < _src.Length)
        {
            char c = Peek();
            if (char.IsWhiteSpace(c)) { Advance(); continue; }
            if (_opt.CStyleComments && c == '/' && Peek(1) == '/') { SkipLine(); continue; }
            if (_opt.CStyleComments && c == '/' && Peek(1) == '*') { SkipBlock("*/", 2); continue; }
            if (_opt.LuaComments && c == '-' && Peek(1) == '-')
            {
                if (Peek(2) == '[' && Peek(3) == '[') SkipBlock("]]", 4); else SkipLine();
                continue;
            }
            if (_opt.HashComments && c == '#') { SkipLine(); continue; }
            break;
        }
    }

    private void SkipLine() { while (_pos < _src.Length && Peek() != '\n') Advance(); }

    private void SkipBlock(string end, int openLen)
    {
        var start = Here(openLen);
        Advance(openLen);
        int idx = _src.IndexOf(end, _pos, StringComparison.Ordinal);
        if (idx < 0)
        {
            Diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, "LEX001", "Comentário de bloco não fechado.", start));
            Advance(_src.Length - _pos);
            return;
        }
        Advance(idx - _pos + end.Length);
    }

    private Token Next()
    {
        var start = Here(0);
        int begin = _pos;
        char c = Peek();

        if (char.IsLetter(c) || c == '_' || c == '$')
        {
            while (char.IsLetterOrDigit(Peek()) || Peek() == '_' || Peek() == '$') Advance();
            string text = _src[begin.._pos];
            return new Token(_opt.Keywords.Contains(text) ? TokenKind.Keyword : TokenKind.Identifier, text, start with { Length = _pos - begin });
        }

        if (char.IsDigit(c) || (c == '.' && char.IsDigit(Peek(1))))
        {
            if (c == '0' && (Peek(1) == 'x' || Peek(1) == 'X'))
            {
                Advance(2);
                while (Uri.IsHexDigit(Peek())) Advance();
            }
            else
            {
                while (char.IsDigit(Peek())) Advance();
                if (Peek() == '.' && Peek(1) != '.') { Advance(); while (char.IsDigit(Peek())) Advance(); }
                if (Peek() is 'e' or 'E' && (char.IsDigit(Peek(1)) || (Peek(1) is '+' or '-' && char.IsDigit(Peek(2)))))
                {
                    Advance(2);
                    while (char.IsDigit(Peek())) Advance();
                }
            }
            return new Token(TokenKind.Number, _src[begin.._pos], start with { Length = _pos - begin });
        }

        if (c is '"' or '\'' or '`')
        {
            char quote = c;
            Advance();
            var sb = new StringBuilder();
            while (_pos < _src.Length && Peek() != quote)
            {
                if (Peek() == '\n' && quote != '`') break;
                if (Peek() == '\\' && _pos + 1 < _src.Length) { sb.Append(Peek(1)); Advance(2); continue; }
                sb.Append(Peek());
                Advance();
            }
            if (Peek() == quote) Advance();
            else Diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, "LEX002", "Texto (string) não fechado.", start));
            return new Token(TokenKind.String, sb.ToString(), start with { Length = _pos - begin });
        }

        if (_opt.LuaComments && c == '[' && Peek(1) == '[') // Lua long string
        {
            Advance(2);
            int idx = _src.IndexOf("]]", _pos, StringComparison.Ordinal);
            int end = idx < 0 ? _src.Length : idx;
            string text = _src[_pos..end];
            Advance(end - _pos + (idx < 0 ? 0 : 2));
            return new Token(TokenKind.String, text, start with { Length = _pos - begin });
        }

        if (Punctuation.Contains(c))
        {
            Advance();
            return new Token(TokenKind.Punct, c.ToString(), start with { Length = 1 });
        }

        foreach (var op in _ops)
        {
            if (string.CompareOrdinal(_src, _pos, op, 0, op.Length) == 0)
            {
                Advance(op.Length);
                return new Token(TokenKind.Operator, op, start with { Length = op.Length });
            }
        }

        Diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, "LEX003", $"Caractere inesperado '{c}'.", start with { Length = 1 }));
        Advance();
        return new Token(TokenKind.Operator, c.ToString(), start with { Length = 1 });
    }

    /// <summary>Parses decimal / hex integer literals; returns false for floats or overflow.</summary>
    public static bool TryParseInt(string raw, out int value)
    {
        if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return int.TryParse(raw.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
