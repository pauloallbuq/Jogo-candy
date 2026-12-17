using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zeus.Core.Configuration;

/// <summary>
/// Crash-safe JSON persistence: write to a temp file, flush to disk, then atomically replace the target,
/// keeping the previous version as .bak. On load, a corrupt primary file falls back to .bak.
/// </summary>
public static class JsonFileStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(fs, value, Options);
            fs.Flush(flushToDisk: true);
        }
        if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", ignoreMetadataErrors: true);
        else File.Move(tmp, path);
    }

    /// <summary>Returns the stored value, the backup if the primary is corrupt, or null when neither is usable.</summary>
    public static T? Load<T>(string path) where T : class
    {
        foreach (var candidate in new[] { path, path + ".bak" })
        {
            if (!File.Exists(candidate)) continue;
            try
            {
                using var fs = File.OpenRead(candidate);
                var v = JsonSerializer.Deserialize<T>(fs, Options);
                if (v is not null) return v;
            }
            catch (JsonException) { /* try backup */ }
        }
        return null;
    }
}
