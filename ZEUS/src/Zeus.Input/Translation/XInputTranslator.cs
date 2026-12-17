namespace Zeus.Input.Translation;

/// <summary>Raw XINPUT_GAMEPAD values.</summary>
public readonly record struct GamepadState(ushort Buttons, byte LeftTrigger, byte RightTrigger,
                                            short LeftX, short LeftY, short RightX, short RightY);

/// <summary>
/// Turns consecutive XInput states into button/axis change events. Values are normalised but NOT deadzoned:
/// deadzone and curves belong to the Keyboard &amp; Mouse / Sensitivity engines.
/// </summary>
public static class XInputTranslator
{
    public static float NormalizeThumb(short v) => v < 0 ? v / 32768f : v / 32767f;
    public static float NormalizeTrigger(byte v) => v / 255f;

    /// <summary>Writes up to 22 events (16 buttons + 6 axes). Returns the count.</summary>
    public static int Diff(in GamepadState prev, in GamepadState cur, string deviceId, long timestamp, Span<InputEvent> output)
    {
        int n = 0;
        int changed = prev.Buttons ^ cur.Buttons;
        for (int bit = 0; bit < 16 && changed != 0; bit++)
        {
            int mask = 1 << bit;
            if ((changed & mask) == 0) continue;
            changed &= ~mask;
            var kind = (cur.Buttons & mask) != 0 ? InputEventKind.GamepadButtonDown : InputEventKind.GamepadButtonUp;
            output[n++] = new InputEvent(kind, deviceId, mask, 0, 0, 0f, timestamp);
        }
        Axis(prev.LeftX, cur.LeftX, GamepadAxis.LeftX, deviceId, timestamp, output, ref n);
        Axis(prev.LeftY, cur.LeftY, GamepadAxis.LeftY, deviceId, timestamp, output, ref n);
        Axis(prev.RightX, cur.RightX, GamepadAxis.RightX, deviceId, timestamp, output, ref n);
        Axis(prev.RightY, cur.RightY, GamepadAxis.RightY, deviceId, timestamp, output, ref n);
        if (prev.LeftTrigger != cur.LeftTrigger)
            output[n++] = new InputEvent(InputEventKind.GamepadAxis, deviceId, (int)GamepadAxis.LeftTrigger, cur.LeftTrigger, 0, NormalizeTrigger(cur.LeftTrigger), timestamp);
        if (prev.RightTrigger != cur.RightTrigger)
            output[n++] = new InputEvent(InputEventKind.GamepadAxis, deviceId, (int)GamepadAxis.RightTrigger, cur.RightTrigger, 0, NormalizeTrigger(cur.RightTrigger), timestamp);
        return n;
    }

    private static void Axis(short p, short c, GamepadAxis axis, string deviceId, long timestamp, Span<InputEvent> output, ref int n)
    {
        if (p != c)
            output[n++] = new InputEvent(InputEventKind.GamepadAxis, deviceId, (int)axis, c, 0, NormalizeThumb(c), timestamp);
    }
}
