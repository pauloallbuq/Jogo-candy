namespace Zeus.Core.Configuration;

public enum AppLanguage { Portuguese, English }
public enum AppTheme { Dark, Light }

public sealed class ZeusSettings
{
    public int SchemaVersion { get; set; } = 1;
    public AppLanguage Language { get; set; } = AppLanguage.Portuguese;
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public string? ActiveProfileId { get; set; }
    public Logging.LogLevel MinimumLogLevel { get; set; } = Logging.LogLevel.Info;
}

public sealed class SettingsStore
{
    private readonly string _file;
    public ZeusSettings Current { get; private set; }
    public event Action<ZeusSettings>? Changed;

    public SettingsStore(AppPaths paths)
    {
        _file = Path.Combine(paths.Config, "settings.json");
        Current = JsonFileStore.Load<ZeusSettings>(_file) ?? new ZeusSettings();
    }

    public void Update(Action<ZeusSettings> mutate)
    {
        mutate(Current);
        JsonFileStore.Save(_file, Current);
        Changed?.Invoke(Current);
    }
}
