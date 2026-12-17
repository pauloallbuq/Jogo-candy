using System.Text;
using Zeus.Scripts.Import;

namespace Zeus.Scripts.Syntax;

/// <summary>
/// Re-indents code without changing its tokens: comments and strings are preserved verbatim.
/// Brace languages (GPC, JavaScript, JSON) indent by { }, Lua by block keywords.
/// Trailing spaces are removed and runs of blank lines collapse to one.
/// </summary>
public static class CodeFormatter
{
    public static string Format(string code, ScriptLanguage language, int indentSize = 4)
    {
        var lines = (code ?? "").Replace("\r\n", "\n").Split('\n');
        var sb = new StringBuilder();
        int depth = 0, blank = 0;
        bool inBlockComment = false;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                if (++blank <= 1) sb.Append('\n');
                continue;
            }
            blank = 0;
            int opens, closes, leadingCloses;
            if (language == ScriptLanguage.Lua) (opens, closes, leadingCloses) = LuaDelta(line);
            else (opens, closes, leadingCloses) = BraceDelta(line, ref inBlockComment);

            int lineDepth = Math.Max(0, depth - leadingCloses);
            sb.Append(' ', lineDepth * indentSize).Append(line).Append('\n');
            depth = Math.Max(0, depth + opens - closes);
        }
        return sb.ToString().TrimEnd('\n') + "\n";
    }

    private static (int Opens, int Closes, int Leading) BraceDelta(string line, ref bool inBlock)
    {
        int opens = 0, closes = 0, leading = 0;
        bool leadingPhase = true;
        char quote = '\0';
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inBlock)
            {
                if (c == '*' && i + 1 < line.Length && line[i + 1] == '/') { inBlock = false; i++; }
                continue;
            }
            if (quote != '\0')
            {
                if (c == '\\') { i++; continue; }
                if (c == quote) quote = '\0';
                continue;
            }
            if (c == '/' && i + 1 < line.Length && line[i + 1] == '/') break;
            if (c == '/' && i + 1 < line.Length && line[i + 1] == '*') { inBlock = true; i++; continue; }
            if (c is '"' or '\'' or '`') { quote = c; leadingPhase = false; continue; }
            if (c is '{' or '[' or '(') { opens++; leadingPhase = false; }
            else if (c is '}' or ']' or ')') { closes++; if (leadingPhase) leading++; }
            else if (!char.IsWhiteSpace(c)) leadingPhase = false;
        }
        return (opens, closes, leading);
    }

    private static readonly string[] LuaOpeners = ["function", "then", "do", "repeat"];

    private static (int, int, int) LuaDelta(string line)
    {
        var code = line.Split("--")[0];
        var words = System.Text.RegularExpressions.Regex.Matches(code, @"[A-Za-z_]\w*|[{}]").Select(m => m.Value).ToList();
        int opens = 0, closes = 0, leading = 0;
        for (int i = 0; i < words.Count; i++)
        {
            var w = words[i];
            if (w == "do" && words.Take(i).Contains("while")) continue; // "while … do" counts once (do)
            if (w == "do" && words.Take(i).Contains("for")) { opens++; continue; }
            if (LuaOpeners.Contains(w) || w == "{") opens++;
            else if (w is "end" or "until" or "}") { closes++; if (opens == 0 && i == leading) leading++; }
            // else/elseif close the previous branch and open a new one ("elseif … then" opens via "then").
            else if (w is "else" or "elseif") { closes++; if (i == leading) leading++; if (w == "else") opens++; }
        }
        return (opens, closes, leading);
    }
}
