using System.Text;

namespace Zeus.Scripts.Import;

public sealed class ScriptImportException(string message) : Exception(message);

/// <summary>Imports scripts from files, pasted text or drag-and-drop (which arrives as file paths).</summary>
public static class ScriptImporter
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public static readonly IReadOnlyDictionary<string, ScriptFormat> Extensions = new Dictionary<string, ScriptFormat>(StringComparer.OrdinalIgnoreCase)
    {
        [".gpc"] = ScriptFormat.Gpc, [".txt"] = ScriptFormat.Txt, [".json"] = ScriptFormat.Json,
        [".lua"] = ScriptFormat.Lua, [".js"] = ScriptFormat.Js,
    };

    public static ScriptDocument FromFile(string path)
    {
        var ext = Path.GetExtension(path);
        if (!Extensions.TryGetValue(ext, out var format))
            throw new ScriptImportException($"Formato não suportado: '{ext}'. Use .gpc, .txt, .json, .lua ou .js.");
        var info = new FileInfo(path);
        if (!info.Exists) throw new ScriptImportException("Arquivo não encontrado.");
        if (info.Length > MaxBytes) throw new ScriptImportException($"Arquivo maior que {MaxBytes / 1024 / 1024} MB.");
        var bytes = File.ReadAllBytes(path);
        return FromBytes(Path.GetFileNameWithoutExtension(path), bytes, format, path);
    }

    public static ScriptDocument FromBytes(string name, byte[] bytes, ScriptFormat format, string? sourcePath = null)
    {
        if (bytes.Length > MaxBytes) throw new ScriptImportException($"Conteúdo maior que {MaxBytes / 1024 / 1024} MB.");
        var problems = new List<string>();
        if (Array.IndexOf(bytes, (byte)0) >= 0)
            throw new ScriptImportException("O arquivo parece ser binário (contém bytes nulos), não um script de texto.");

        string text;
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.Latin1.GetString(bytes);
            problems.Add("Codificação não é UTF-8; lido como Latin-1.");
        }
        if (text.Length > 0 && text[0] == '\uFEFF') text = text[1..];
        return Build(name, text, format, sourcePath, problems);
    }

    public static ScriptDocument FromPaste(string text, string? name = null)
    {
        if (Encoding.UTF8.GetByteCount(text ?? "") > MaxBytes) throw new ScriptImportException("Texto colado é grande demais.");
        return Build(string.IsNullOrWhiteSpace(name) ? $"Colado {DateTime.Now:yyyy-MM-dd HH-mm}" : name!, text ?? "", ScriptFormat.Pasted, null, new List<string>());
    }

    private static ScriptDocument Build(string name, string text, ScriptFormat format, string? path, List<string> problems)
    {
        text = text.Replace("\r\n", "\n");
        if (string.IsNullOrWhiteSpace(text)) problems.Add("Conteúdo vazio.");
        int control = text.Count(c => char.IsControl(c) && c is not '\n' and not '\t' and not '\r');
        if (control > 0) problems.Add($"{control} caractere(s) de controle inesperado(s).");
        if (text.Contains('\uFFFD')) problems.Add("Contém caracteres inválidos (�).");

        var guess = LanguageDetector.Detect(text, format);
        if (format == ScriptFormat.Json && guess.Language != ScriptLanguage.Json) problems.Add("Extensão .json, mas o conteúdo não é JSON válido.");

        var integrity = new IntegrityReport(
            problems.Count == 0 || problems.All(p => p.StartsWith("Codificação")),
            ScriptDocument.Hash(text), text.Count(c => c == '\n') + 1, text.Length, problems);
        return new ScriptDocument(name, text, format, guess.Language, guess, integrity, DateTimeOffset.Now, path);
    }
}
