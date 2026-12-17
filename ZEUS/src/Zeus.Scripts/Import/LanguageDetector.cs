using System.Text.Json;
using System.Text.RegularExpressions;

namespace Zeus.Scripts.Import;

/// <summary>
/// Scores the text against signatures of each language. The extension is a strong hint
/// but content wins when it clearly disagrees (e.g. a GPC script saved as .txt).
/// </summary>
public static partial class LanguageDetector
{
    [GeneratedRegex(@"^\s*main\s*\{", RegexOptions.Multiline)] private static partial Regex GpcMain();
    [GeneratedRegex(@"^\s*combo\s+\w+\s*\{", RegexOptions.Multiline)] private static partial Regex GpcCombo();
    [GeneratedRegex(@"\b(set_val|get_val|event_press|event_release|combo_run|get_ptime|get_ival)\s*\(")] private static partial Regex GpcBuiltin();
    [GeneratedRegex(@"\b(PS[345]|XB1|XB360)_[A-Z0-9]+\b")] private static partial Regex GpcControl();
    [GeneratedRegex(@"^\s*define\s+\w+\s*=", RegexOptions.Multiline)] private static partial Regex GpcDefine();

    [GeneratedRegex(@"\blocal\s+(function\s+)?\w+")] private static partial Regex LuaLocal();
    [GeneratedRegex(@"\bthen\b[\s\S]*?\bend\b")] private static partial Regex LuaThenEnd();
    [GeneratedRegex(@"--(\[\[)?")] private static partial Regex LuaComment();
    [GeneratedRegex(@"~=|\.\.|\bnil\b|\belseif\b")] private static partial Regex LuaOps();

    [GeneratedRegex(@"\b(const|let|var)\s+\w+\s*=")] private static partial Regex JsDecl();
    [GeneratedRegex(@"=>|===|!==|\bconsole\.|\brequire\(|\bimport\s+.*\bfrom\b|\bexport\s+")] private static partial Regex JsOps();
    [GeneratedRegex(@"\bfunction\s+\w+\s*\([^)]*\)\s*\{")] private static partial Regex JsFunction();

    public static LanguageGuess Detect(string content, ScriptFormat format)
    {
        var text = content ?? "";
        var trimmed = text.TrimStart();

        if ((trimmed.StartsWith('{') || trimmed.StartsWith('[')) && IsJson(text))
            return new LanguageGuess(ScriptLanguage.Json, 1.0, ["JSON válido"]);

        var scores = new Dictionary<ScriptLanguage, (double Score, List<string> Ev)>
        {
            [ScriptLanguage.Gpc] = (0, new()), [ScriptLanguage.Lua] = (0, new()), [ScriptLanguage.JavaScript] = (0, new()),
        };
        void Add(ScriptLanguage l, Regex r, double w, string label)
        {
            int n = r.Matches(text).Count;
            if (n == 0) return;
            var (s, ev) = scores[l];
            scores[l] = (s + w * Math.Min(n, 5), ev);
            ev.Add($"{label} ×{n}");
        }
        Add(ScriptLanguage.Gpc, GpcMain(), 3, "bloco main");
        Add(ScriptLanguage.Gpc, GpcCombo(), 3, "combo");
        Add(ScriptLanguage.Gpc, GpcBuiltin(), 2, "funções GPC");
        Add(ScriptLanguage.Gpc, GpcControl(), 1.5, "identificadores de controle");
        Add(ScriptLanguage.Gpc, GpcDefine(), 1, "define");
        Add(ScriptLanguage.Lua, LuaLocal(), 2, "local");
        Add(ScriptLanguage.Lua, LuaThenEnd(), 2, "then…end");
        Add(ScriptLanguage.Lua, LuaComment(), 0.5, "comentário --");
        Add(ScriptLanguage.Lua, LuaOps(), 1.5, "operadores Lua");
        Add(ScriptLanguage.JavaScript, JsDecl(), 2, "const/let/var");
        Add(ScriptLanguage.JavaScript, JsOps(), 2, "sintaxe JS");
        Add(ScriptLanguage.JavaScript, JsFunction(), 1.5, "function {…}");

        // Extension hint
        var hinted = format switch
        {
            ScriptFormat.Gpc => ScriptLanguage.Gpc,
            ScriptFormat.Lua => ScriptLanguage.Lua,
            ScriptFormat.Js => ScriptLanguage.JavaScript,
            _ => (ScriptLanguage?)null,
        };
        if (hinted is { } h && scores.TryGetValue(h, out var hs))
        {
            scores[h] = (hs.Score + 3, hs.Ev);
            hs.Ev.Add("extensão do arquivo");
        }

        var best = scores.OrderByDescending(kv => kv.Value.Score).First();
        double total = scores.Values.Sum(v => v.Score);
        if (best.Value.Score < 3)
            return new LanguageGuess(ScriptLanguage.PlainText, 1 - Math.Min(1, best.Value.Score / 3), ["nenhuma assinatura suficiente"]);
        return new LanguageGuess(best.Key, Math.Round(best.Value.Score / total, 2), best.Value.Ev);
    }

    private static bool IsJson(string text)
    {
        try { using var _ = JsonDocument.Parse(text); return true; }
        catch (JsonException) { return false; }
    }
}
