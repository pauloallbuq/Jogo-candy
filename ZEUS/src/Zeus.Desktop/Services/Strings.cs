using Zeus.Core.Configuration;

namespace Zeus.Desktop.Services;

/// <summary>Minimal PT/EN string table for the shell. Expanded per phase.</summary>
public static class Strings
{
    private static readonly Dictionary<string, (string Pt, string En)> Table = new()
    {
        ["Dashboard"] = ("Dashboard", "Dashboard"),
        ["DeviceManager"] = ("Dispositivos", "Device Manager"),
        ["KeyboardMouse"] = ("Teclado & Mouse", "Keyboard & Mouse"),
        ["VirtualController"] = ("Controle Virtual", "Virtual Controller"),
        ["Sensitivity"] = ("Sensibilidade", "Sensitivity"),
        ["Calibration"] = ("Calibração", "Calibration"),
        ["Profiles"] = ("Perfis", "Profiles"),
        ["GamePacks"] = ("GamePacks", "GamePacks"),
        ["Scripts"] = ("Script Studio", "Script Studio"),
        ["Monitor"] = ("Monitor", "Device Monitor"),
        ["Performance"] = ("Desempenho", "Performance"),
        ["Settings"] = ("Configurações", "Settings"),
        ["Logs"] = ("Logs", "Logs"),
        ["PlannedFor"] = ("Planejado para a Fase", "Planned for Phase"),
        ["Status"] = ("Estado", "Status"),
    };

    public static AppLanguage Language { get; set; } = AppLanguage.Portuguese;

    public static string Get(string key) =>
        Table.TryGetValue(key, out var v) ? (Language == AppLanguage.English ? v.En : v.Pt) : key;
}
