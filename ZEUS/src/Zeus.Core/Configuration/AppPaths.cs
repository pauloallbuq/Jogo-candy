namespace Zeus.Core.Configuration;

/// <summary>Filesystem layout. On Windows: %APPDATA%\ZEUS\{config,profiles,logs,backups,gamepacks,scripts}.</summary>
public sealed class AppPaths
{
    public string Root { get; }
    public string Config => Path.Combine(Root, "config");
    public string Profiles => Path.Combine(Root, "profiles");
    public string Logs => Path.Combine(Root, "logs");
    public string Backups => Path.Combine(Root, "backups");
    public string GamePacks => Path.Combine(Root, "gamepacks");
    public string Scripts => Path.Combine(Root, "scripts");

    public AppPaths(string? root = null)
    {
        Root = root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZEUS");
    }

    public void EnsureCreated()
    {
        foreach (var d in new[] { Root, Config, Profiles, Logs, Backups, GamePacks, Scripts })
            Directory.CreateDirectory(d);
    }
}
