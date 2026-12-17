using Zeus.Core.Configuration;
using Zeus.Core.Logging;
using Zeus.Core.Modules;

namespace Zeus.Sensitivity;

/// <summary>Mouse sensitivity arithmetic. Yaw = degrees turned per mouse count at sensitivity 1 (game-specific; entered by the user).</summary>
public static class SensitivityCalculator
{
    public const double CmPerInch = 2.54;

    public static double Edpi(double dpi, double sensitivity) => dpi * sensitivity;

    /// <summary>Physical mouse travel (cm) for a 360° turn.</summary>
    public static double CmPer360(double dpi, double sensitivity, double yaw)
    {
        Check(dpi, sensitivity, yaw);
        return 360.0 / (sensitivity * yaw) / dpi * CmPerInch;
    }

    /// <summary>Sensitivity that gives the same cm/360 in a game with another yaw and/or DPI.</summary>
    public static double Convert(double sensitivity, double fromYaw, double fromDpi, double toYaw, double toDpi)
    {
        Check(fromDpi, sensitivity, fromYaw);
        Check(toDpi, 1, toYaw);
        return sensitivity * fromYaw * fromDpi / (toYaw * toDpi);
    }

    /// <summary>Sensitivity that keeps the same eDPI after a DPI change.</summary>
    public static double ForNewDpi(double sensitivity, double oldDpi, double newDpi)
    {
        Check(oldDpi, sensitivity, 1);
        Check(newDpi, 1, 1);
        return sensitivity * oldDpi / newDpi;
    }

    private static void Check(double dpi, double sens, double yaw)
    {
        if (!(dpi > 0) || !(sens > 0) || !(yaw > 0)) throw new ArgumentException("DPI, sensibilidade e yaw devem ser maiores que zero.");
    }
}

/// <summary>Everything the Sensitivity Engine stores (config/sensitivity.json). Profiles (Phase 6) will hold one of these each.</summary>
public sealed class SensitivitySettings
{
    public int SchemaVersion { get; set; } = 1;
    public MouseToStickSettings MouseToStick { get; set; } = new();
    public StickSettings LeftStick { get; set; } = new();
    public StickSettings RightStick { get; set; } = new();
    public double TriggerDeadzone { get; set; } = 0.02;
    public double TriggerSaturation { get; set; } = 1.0;

    public void Validate()
    {
        MouseToStick.Validate();
        LeftStick.Validate();
        RightStick.Validate();
        if (TriggerDeadzone is < 0 or > 0.5) throw new ArgumentException("Deadzone do gatilho deve estar entre 0 e 0,5.");
        if (TriggerSaturation is < 0.5 or > 1 || TriggerSaturation <= TriggerDeadzone) throw new ArgumentException("Saturação do gatilho deve estar entre 0,5 e 1 e acima da deadzone.");
    }
}

/// <summary>
/// Sensitivity Engine ("zeus.sensitivity"): owns the response settings used by the KB&amp;M mouse→stick translation and by
/// the physical-controller path of the Virtual Controller. Settings are validated before they replace the current ones,
/// so the hot path only ever sees a consistent, immutable set.
/// </summary>
public sealed class SensitivityEngine : IZeusModule
{
    public const string ModuleId = "zeus.sensitivity";
    private string? _file;
    private SourceLogger _log;
    private volatile SensitivitySettings _current = new();

    public string Id => ModuleId;
    public string DisplayName => "Sensitivity Engine";
    public IReadOnlyList<string> DependsOn => [];

    public SensitivitySettings Current => _current;

    /// <summary>Raised after new settings are applied (on the caller's thread).</summary>
    public event Action<SensitivitySettings>? Changed;

    public Task StartAsync(ModuleContext context, CancellationToken ct)
    {
        _log = context.Logger.For("Sensitivity");
        _file = Path.Combine(context.Paths.Config, "sensitivity.json");
        var loaded = JsonFileStore.Load<SensitivitySettings>(_file);
        if (loaded is not null)
        {
            try { loaded.Validate(); _current = loaded; }
            catch (ArgumentException ex) { _log.Warn($"sensitivity.json inválido ({ex.Message}); usando padrões."); }
        }
        _log.Info("Configurações de sensibilidade carregadas.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    /// <summary>Validates, applies and saves. Throws <see cref="ArgumentException"/> and keeps the old settings when invalid.</summary>
    public void Apply(SensitivitySettings settings)
    {
        settings.Validate();
        _current = settings;
        if (_file is not null) JsonFileStore.Save(_file, settings);
        Changed?.Invoke(settings);
    }
}
