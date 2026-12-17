using System.Diagnostics;
using System.Runtime.Versioning;
using Zeus.Input.Translation;
using static Zeus.Input.Windows.NativeMethods;

namespace Zeus.Input.Windows;

/// <summary>
/// Polls the four XInput slots (Xbox-compatible controllers). XInput has no event API, so polling is required.
/// Connected slots are polled every <see cref="PollInterval"/>; empty slots only every second because
/// XInputGetState on a disconnected slot is slow and would steal time from connected ones.
/// The system timer resolution is raised to 1 ms only while polling runs.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class XInputSource : IInputSource
{
    private readonly GamepadState[] _last = new GamepadState[4];
    private readonly uint[] _packet = new uint[4];
    private readonly bool[] _connected = new bool[4];
    private readonly long[] _nextProbe = new long[4];
    private readonly InputEvent[] _scratch = new InputEvent[24];
    private static readonly string[] Ids = ["xinput:0", "xinput:1", "xinput:2", "xinput:3"];
    private IInputSink? _sink;
    private Thread? _thread;
    private volatile bool _running;

    public string Name => "XInput";
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(1);

    public void Start(IInputSink sink)
    {
        if (_running) return;
        // Fail fast if xinput1_4.dll is missing.
        XInputGetState(0, out _);
        _sink = sink;
        _running = true;
        _thread = new Thread(Run) { IsBackground = true, Name = "ZEUS.XInput", Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join(2000);
        _thread = null;
    }

    public void Dispose() => Stop();

    private void Run()
    {
        timeBeginPeriod(1);
        try
        {
            long probeEvery = Stopwatch.Frequency; // 1 s
            while (_running)
            {
                long now = Stopwatch.GetTimestamp();
                for (uint i = 0; i < 4; i++)
                {
                    if (!_connected[i] && now < _nextProbe[i]) continue;
                    uint rc = XInputGetState(i, out var st);
                    long ts = Stopwatch.GetTimestamp();
                    if (rc == ERROR_SUCCESS)
                    {
                        if (!_connected[i])
                        {
                            _connected[i] = true;
                            _last[i] = default;
                            _sink!.OnDeviceChanged(new DeviceInfo(Ids[i], DeviceKind.Gamepad, $"Controle XInput #{i + 1}", 0, 0, Name), true);
                        }
                        if (st.PacketNumber == _packet[i]) continue;
                        _packet[i] = st.PacketNumber;
                        var g = st.Gamepad;
                        var cur = new GamepadState(g.Buttons, g.LeftTrigger, g.RightTrigger, g.ThumbLX, g.ThumbLY, g.ThumbRX, g.ThumbRY);
                        int n = XInputTranslator.Diff(_last[i], cur, Ids[i], ts, _scratch);
                        _last[i] = cur;
                        for (int k = 0; k < n; k++) _sink!.Post(_scratch[k]);
                    }
                    else
                    {
                        if (_connected[i])
                        {
                            _connected[i] = false;
                            _packet[i] = 0;
                            _sink!.OnDeviceChanged(new DeviceInfo(Ids[i], DeviceKind.Gamepad, "", 0, 0, Name), false);
                        }
                        _nextProbe[i] = now + probeEvery;
                    }
                }
                Thread.Sleep(PollInterval);
            }
        }
        finally
        {
            timeEndPeriod(1);
        }
    }
}
