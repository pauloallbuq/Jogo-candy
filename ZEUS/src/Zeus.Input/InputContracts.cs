namespace Zeus.Input;

public enum DeviceKind { Keyboard, Mouse, Gamepad, Other }

public enum InputEventKind
{
    KeyDown, KeyUp,
    MouseMove, MouseMoveAbsolute, MouseButtonDown, MouseButtonUp, MouseWheel,
    GamepadButtonDown, GamepadButtonUp, GamepadAxis,
}

/// <summary>
/// Stable description of a physical device.
/// Id: Raw Input device path (stable across reconnects on the same port) or "xinput:N" for XInput slots.
/// </summary>
public sealed record DeviceInfo(string Id, DeviceKind Kind, string Name, ushort VendorId, ushort ProductId, string Source);

/// <summary>
/// One normalised input event. Value type: no allocation on the hot path.
/// <list type="bullet">
/// <item>KeyDown/KeyUp: Code = virtual-key (left/right modifiers resolved), Y = scan code.</item>
/// <item>MouseMove: X/Y = relative counts. MouseMoveAbsolute: X/Y in 0..65535.</item>
/// <item>MouseButton*: Code = 0 left, 1 right, 2 middle, 3 X1, 4 X2.</item>
/// <item>MouseWheel: Code = 0 vertical, 1 horizontal; Value = notches (delta / 120).</item>
/// <item>GamepadButton*: Code = <see cref="GamepadButton"/> flag.</item>
/// <item>GamepadAxis: Code = <see cref="GamepadAxis"/>; Value = [-1, 1] sticks, [0, 1] triggers; X = raw value.</item>
/// </list>
/// Timestamp: <see cref="System.Diagnostics.Stopwatch"/> ticks when ZEUS received the event (not hardware time).
/// </summary>
public readonly record struct InputEvent(
    InputEventKind Kind, string DeviceId, int Code, int X, int Y, float Value, long Timestamp);

[Flags]
public enum GamepadButton : ushort
{
    DPadUp = 0x0001, DPadDown = 0x0002, DPadLeft = 0x0004, DPadRight = 0x0008,
    Start = 0x0010, Back = 0x0020, LeftThumb = 0x0040, RightThumb = 0x0080,
    LeftShoulder = 0x0100, RightShoulder = 0x0200,
    A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000,
}

public enum GamepadAxis { LeftX = 0, LeftY = 1, RightX = 2, RightY = 3, LeftTrigger = 4, RightTrigger = 5 }

/// <summary>Where sources deliver events. Must be callable from any thread.</summary>
public interface IInputSink
{
    /// <returns>false when the event was dropped (queue full).</returns>
    bool Post(in InputEvent e);
    void OnDeviceChanged(DeviceInfo device, bool connected);
}

/// <summary>A capture backend (Raw Input, XInput...). Runs its own thread(s).</summary>
public interface IInputSource : IDisposable
{
    string Name { get; }
    void Start(IInputSink sink);
    void Stop();
}
