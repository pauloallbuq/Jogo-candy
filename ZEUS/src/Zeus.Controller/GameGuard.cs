using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Zeus.Controller;

/// <summary>Name (without .exe) of the process that owns the foreground window, or null when unknown.</summary>
public interface IForegroundProcess
{
    string? CurrentProcessName();
}

public sealed class NoForegroundProcess : IForegroundProcess
{
    public string? CurrentProcessName() => null;
}

[SupportedOSPlatform("windows")]
public sealed partial class WindowsForegroundProcess : IForegroundProcess
{
    private uint _lastPid;
    private string? _lastName;

    [LibraryImport("user32.dll")] private static partial IntPtr GetForegroundWindow();
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    public string? CurrentProcessName()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return null;
        if (pid == _lastPid) return _lastName;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            _lastName = p.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _lastName = null;
        }
        _lastPid = pid;
        return _lastName;
    }
}

/// <summary>
/// Policy guard: pauses the virtual controller (sends a neutral state) while a game whose rules forbid controller
/// emulation from keyboard/mouse or other input-modifying devices is in the foreground. Built-in entries cannot be
/// removed; users can add more. This is a compliance safeguard, not a detection workaround.
/// </summary>
public sealed class GameGuard
{
    /// <summary>Process name → game. Games that publicly prohibit input emulation/adapter devices or software.</summary>
    public static readonly IReadOnlyDictionary<string, string> BuiltIn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["FortniteClient-Win64-Shipping"] = "Fortnite",
        ["FortniteLauncher"] = "Fortnite",
        ["cod"] = "Call of Duty",
        ["ModernWarfare"] = "Call of Duty",
        ["BlackOpsColdWar"] = "Call of Duty",
        ["r5apex"] = "Apex Legends",
        ["r5apex_dx12"] = "Apex Legends",
        ["RainbowSix"] = "Rainbow Six Siege",
        ["RainbowSix_BE"] = "Rainbow Six Siege",
        ["RainbowSix_Vulkan"] = "Rainbow Six Siege",
    };

    private volatile HashSet<string> _custom = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Custom => _custom;

    public void SetCustom(IEnumerable<string> names) =>
        _custom = new HashSet<string>(names.Select(Normalize).Where(n => n.Length > 0), StringComparer.OrdinalIgnoreCase);

    public static string Normalize(string name)
    {
        var n = name.Trim();
        return n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n;
    }

    /// <summary>Game name if the process is blocked, otherwise null.</summary>
    public string? BlockedBy(string? processName)
    {
        if (string.IsNullOrEmpty(processName)) return null;
        if (BuiltIn.TryGetValue(processName, out var game)) return game;
        return _custom.TryGetValue(processName, out var configured) ? configured : null;
    }
}
