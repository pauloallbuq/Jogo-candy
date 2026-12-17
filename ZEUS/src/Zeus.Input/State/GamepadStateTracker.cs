using Zeus.Input.Pipeline;
using Zeus.Input.Translation;

namespace Zeus.Input.State;

/// <summary>
/// Pipeline stage that keeps the latest raw state of every physical gamepad, rebuilt from the
/// button/axis change events. Read-only: never drops or alters events. Readers on any thread get a consistent copy.
/// </summary>
public sealed class GamepadStateTracker : IInputStage
{
    private readonly object _gate = new();
    private readonly Dictionary<string, GamepadState> _states = new(StringComparer.OrdinalIgnoreCase);

    public bool Process(ref InputEvent e)
    {
        switch (e.Kind)
        {
            case InputEventKind.GamepadButtonDown:
            case InputEventKind.GamepadButtonUp:
            case InputEventKind.GamepadAxis:
                lock (_gate)
                {
                    _states.TryGetValue(e.DeviceId, out var s);
                    _states[e.DeviceId] = Apply(s, e);
                }
                break;
        }
        return true;
    }

    public static GamepadState Apply(GamepadState s, in InputEvent e) => e.Kind switch
    {
        InputEventKind.GamepadButtonDown => s with { Buttons = (ushort)(s.Buttons | e.Code) },
        InputEventKind.GamepadButtonUp => s with { Buttons = (ushort)(s.Buttons & ~e.Code) },
        InputEventKind.GamepadAxis => (GamepadAxis)e.Code switch
        {
            GamepadAxis.LeftX => s with { LeftX = (short)e.X },
            GamepadAxis.LeftY => s with { LeftY = (short)e.X },
            GamepadAxis.RightX => s with { RightX = (short)e.X },
            GamepadAxis.RightY => s with { RightY = (short)e.X },
            GamepadAxis.LeftTrigger => s with { LeftTrigger = (byte)e.X },
            GamepadAxis.RightTrigger => s with { RightTrigger = (byte)e.X },
            _ => s,
        },
        _ => s,
    };

    public bool TryGet(string deviceId, out GamepadState state)
    {
        lock (_gate) return _states.TryGetValue(deviceId, out state);
    }

    public IReadOnlyList<string> Devices
    {
        get { lock (_gate) return _states.Keys.ToList(); }
    }

    public void Forget(string deviceId)
    {
        lock (_gate) _states.Remove(deviceId);
    }
}
