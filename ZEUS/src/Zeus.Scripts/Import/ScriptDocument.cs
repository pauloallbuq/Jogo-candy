using System.Security.Cryptography;
using System.Text;

namespace Zeus.Scripts.Import;

public enum ScriptLanguage { Gpc, Lua, JavaScript, Json, PlainText }

/// <summary>Container format (file extension or "paste").</summary>
public enum ScriptFormat { Gpc, Txt, Json, Lua, Js, Pasted }

public sealed record LanguageGuess(ScriptLanguage Language, double Confidence, IReadOnlyList<string> Evidence);

public sealed record IntegrityReport(bool Ok, string Sha256, int Lines, int Characters, IReadOnlyList<string> Problems);

/// <summary>An imported script: text plus everything learned at import time.</summary>
public sealed record ScriptDocument(
    string Name, string Content, ScriptFormat Format, ScriptLanguage Language, LanguageGuess Detection,
    IntegrityReport Integrity, DateTimeOffset ImportedAt, string? SourcePath)
{
    public static string Hash(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();

    public string Extension => Language switch
    {
        ScriptLanguage.Gpc => ".gpc",
        ScriptLanguage.Lua => ".lua",
        ScriptLanguage.JavaScript => ".js",
        ScriptLanguage.Json => ".json",
        _ => ".txt",
    };
}
