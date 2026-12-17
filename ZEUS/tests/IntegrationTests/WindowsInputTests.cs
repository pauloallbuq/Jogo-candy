using System.Diagnostics;
using System.Runtime.InteropServices;
using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Input;
using Zeus.Input.Pipeline;
using Zeus.Input.Windows;

namespace Zeus.IntegrationTests;

/// <summary>Runs only on Windows; reported as skipped elsewhere (never as a silent pass).</summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows()) Skip = "Requires Windows (Raw Input / XInput).";
    }
}

public class WindowsInputTests
{
    private sealed class Collector : IInputStage
    {
        public readonly List<InputEvent> Events = new();
        public bool Process(ref InputEvent e) { lock (Events) Events.Add(e); return true; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)]
    private struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public MOUSEINPUT mi; }
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint n, INPUT[] inputs, int size);

    private static ModuleHost NewHost() =>
        new(new ZeusLogger(), new EventBus(), new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-it-" + Guid.NewGuid())));

    [WindowsFact]
    public async Task RawInput_captures_injected_mouse_move()
    {
        using var engine = new InputEngine();
        var collector = new Collector();
        engine.Pipeline.AddStage(collector);
        var host = NewHost();
        host.Register(engine);
        await host.StartAllAsync();
        Assert.Equal(ModuleState.Running, host.GetState(InputEngine.ModuleId));
        Assert.Contains("Raw Input", engine.ActiveSources);

        var input = new INPUT { type = 0, mi = new MOUSEINPUT { dx = 7, dy = -3, dwFlags = 0x0001 /* MOUSEEVENTF_MOVE */ } };
        uint sent = SendInput(1, [input], Marshal.SizeOf<INPUT>());
        Assert.Equal(1u, sent);

        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 3000)
        {
            lock (collector.Events)
                if (collector.Events.Any(e => e.Kind == InputEventKind.MouseMove && e.DeviceId == RawInputSource.InjectedDeviceId)) break;
            Thread.Sleep(5);
        }
        await host.StopAllAsync();
        lock (collector.Events)
            Assert.Contains(collector.Events, e => e.Kind == InputEventKind.MouseMove && e.X == 7 && e.Y == -3);
        Assert.True(engine.Pipeline.Latency.GetStats().Count > 0);
    }

    [WindowsFact]
    public async Task Engine_enumerates_devices_and_stops_cleanly()
    {
        using var engine = new InputEngine();
        var host = NewHost();
        host.Register(engine);
        await host.StartAllAsync();
        await Task.Delay(1500); // XInput probes empty slots once per second
        var devices = engine.Devices.Snapshot();
        await host.StopAllAsync();
        Assert.Equal(ModuleState.Stopped, host.GetState(InputEngine.ModuleId));
        // A CI machine may have no physical keyboard/mouse; only assert the call works and is consistent.
        Assert.All(devices, d => Assert.False(string.IsNullOrEmpty(d.Info.Id)));
    }
}
