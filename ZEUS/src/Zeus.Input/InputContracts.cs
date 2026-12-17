namespace Zeus.Input;

public enum DeviceKind { Keyboard, Mouse, Gamepad, Other }

public enum InputEventKind
{
    KeyDown, KeyUp,
    MouseMove, MouseButtonDown, MouseButtonUp, MouseWheel,
    GamepadButtonDown, GamepadButtonUp, GamepadAxis,
    DeviceConnected, DeviceDisconnected,
}

/// <summary>Stable description of a physical device (Raw Input handle + HID path on Windows).</summary>
public sealed record DeviceInfo(string Id, DeviceKind Kind, string Name, ushort VendorId, ushort ProductId);

/// <summary>
/// One normalised input event. Value struct to avoid allocations on the hot path.
/// <para>Code: virtual-key for keyboard, button index for mouse/gamepad, axis index for GamepadAxis.</para>
/// <para>X/Y: relative counts for MouseMove; Value: wheel delta or normalised axis value [-1, 1].</para>
/// <para>Timestamp: Stopwatch ticks at capture, used for end-to-end latency measurement.</para>
/// </summary>
public readonly record struct InputEvent(
    InputEventKind Kind, string DeviceId, int Code, int X, int Y, float Value, long Timestamp);

/// <summary>A backend that produces input events (Raw Input, XInput, HID...).</summary>
public interface IInputSource : IDisposable
{
    string Name { get; }
    bool IsSupported { get; }
    IReadOnlyList<DeviceInfo> Devices { get; }
    event Action<InputEvent>? EventCaptured;
    void Start();
    void Stop();
}
