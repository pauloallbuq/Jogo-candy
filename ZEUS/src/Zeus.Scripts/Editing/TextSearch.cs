using System.Text.RegularExpressions;

namespace Zeus.Scripts.Editing;

public sealed record SearchOptions(bool MatchCase = false, bool WholeWord = false, bool Regex = false);

public readonly record struct TextMatch(int Offset, int Length);

/// <summary>Find / replace used by the Script Studio editor. UI-free so it can be unit-tested.</summary>
public static class TextSearch
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

    /// <summary>Builds the matcher; throws <see cref="ArgumentException"/> for an invalid regular expression.</summary>
    public static Regex Build(string pattern, SearchOptions o)
    {
        if (string.IsNullOrEmpty(pattern)) throw new ArgumentException("Texto de busca vazio.");
        var p = o.Regex ? pattern : Regex.Escape(pattern);
        if (o.WholeWord) p = $@"(?<![\w]){p}(?![\w])";
        var flags = RegexOptions.CultureInvariant | RegexOptions.Multiline | (o.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
        return new Regex(p, flags, RegexTimeout);
    }

    public static IReadOnlyList<TextMatch> FindAll(string text, string pattern, SearchOptions o) =>
        Build(pattern, o).Matches(text).Where(m => m.Length > 0).Select(m => new TextMatch(m.Index, m.Length)).ToList();

    /// <summary>Next match starting at <paramref name="from"/> (wraps around), or previous when <paramref name="backwards"/>.</summary>
    public static TextMatch? FindNext(string text, string pattern, SearchOptions o, int from, bool backwards = false)
    {
        var all = FindAll(text, pattern, o);
        if (all.Count == 0) return null;
        if (!backwards) return all.FirstOrDefault(m => m.Offset >= from) is { Length: > 0 } f ? f : all[0];
        return all.LastOrDefault(m => m.Offset + m.Length <= from) is { Length: > 0 } b ? b : all[^1];
    }

    /// <summary>Replacement text for a single match (supports $1 groups when Regex is on).</summary>
    public static string ReplacementFor(string text, TextMatch match, string pattern, string replacement, SearchOptions o)
    {
        if (!o.Regex) return replacement;
        var m = Build(pattern, o).Match(text, match.Offset);
        return m.Success && m.Index == match.Offset ? m.Result(replacement) : replacement;
    }

    public static (string Text, int Count) ReplaceAll(string text, string pattern, string replacement, SearchOptions o)
    {
        int count = 0;
        var result = Build(pattern, o).Replace(text, m =>
        {
            if (m.Length == 0) return m.Value;
            count++;
            return o.Regex ? m.Result(replacement) : replacement;
        });
        return (result, count);
    }
}

/// <summary>Autocomplete candidates: language words plus identifiers already in the document.</summary>
public static partial class Completion
{
    [GeneratedRegex(@"[A-Za-z_]\w*")] private static partial Regex Word();

    public static string WordBefore(string text, int caret)
    {
        int i = Math.Clamp(caret, 0, text.Length);
        int s = i;
        while (s > 0 && (char.IsLetterOrDigit(text[s - 1]) || text[s - 1] == '_')) s--;
        return text[s..i];
    }

    public static IReadOnlyList<string> Candidates(string prefix, IEnumerable<string> languageWords, string document, int max = 50)
    {
        if (prefix.Length == 0) return [];
        var docWords = Word().Matches(document).Select(m => m.Value).Where(w => w != prefix);
        return languageWords.Concat(docWords)
            .Where(w => w.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && w.Length > prefix.Length)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(w => w.StartsWith(prefix, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(w => w.Length).ThenBy(w => w, StringComparer.Ordinal)
            .Take(max).ToList();
    }
}
