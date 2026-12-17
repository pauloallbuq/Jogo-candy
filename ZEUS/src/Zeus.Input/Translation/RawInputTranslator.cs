namespace Zeus.Input.Translation;

/// <summary>
/// Converts Raw Input payloads (RAWKEYBOARD / RAWMOUSE fields) into <see cref="InputEvent"/>s.
/// Pure functions: no Win32 calls, fully unit-testable on any OS.
/// </summary>
public static class RawInputTranslator
{
    // RAWKEYBOARD.Flags
    public const ushort RI_KEY_BREAK = 0x01;
    public const ushort RI_KEY_E0 = 0x02;
    // RAWMOUSE.usFlags
    public const ushort MOUSE_MOVE_ABSOLUTE = 0x01;
    // RAWMOUSE.usButtonFlags
    public const ushort RI_MOUSE_WHEEL = 0x0400, RI_MOUSE_HWHEEL = 0x0800;

    private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;
    private const int VK_LSHIFT = 0xA0, VK_RSHIFT = 0xA1, VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3, VK_LMENU = 0xA4, VK_RMENU = 0xA5;
    private const ushort ScanRightShift = 0x36;
    public const int WheelDelta = 120;

    /// <summary>Resolves generic Shift/Ctrl/Alt into left/right virtual keys.</summary>
    public static int ResolveVirtualKey(ushort vkey, ushort makeCode, ushort flags) => vkey switch
    {
        VK_SHIFT => makeCode == ScanRightShift ? VK_RSHIFT : VK_LSHIFT,
        VK_CONTROL => (flags & RI_KEY_E0) != 0 ? VK_RCONTROL : VK_LCONTROL,
        VK_MENU => (flags & RI_KEY_E0) != 0 ? VK_RMENU : VK_LMENU,
        _ => vkey,
    };

    /// <returns>false for fake keys (VKey 0xFF, sent as part of escape sequences) which must be ignored.</returns>
    public static bool TryKeyboard(ushort vkey, ushort makeCode, ushort flags, string deviceId, long timestamp, out InputEvent e)
    {
        if (vkey == 0xFF || vkey == 0) { e = default; return false; }
        var kind = (flags & RI_KEY_BREAK) != 0 ? InputEventKind.KeyUp : InputEventKind.KeyDown;
        e = new InputEvent(kind, deviceId, ResolveVirtualKey(vkey, makeCode, flags), 0, makeCode, 0f, timestamp);
        return true;
    }

    /// <summary>Writes 0..12 events to <paramref name="output"/> (needs length ≥ 13). Returns the count.</summary>
    public static int Mouse(ushort usFlags, ushort buttonFlags, ushort buttonData, int lastX, int lastY,
                            string deviceId, long timestamp, Span<InputEvent> output)
    {
        int n = 0;
        if ((usFlags & MOUSE_MOVE_ABSOLUTE) != 0)
            output[n++] = new InputEvent(InputEventKind.MouseMoveAbsolute, deviceId, 0, lastX, lastY, 0f, timestamp);
        else if (lastX != 0 || lastY != 0)
            output[n++] = new InputEvent(InputEventKind.MouseMove, deviceId, 0, lastX, lastY, 0f, timestamp);

        // Button down/up pairs: bit 2i = down, bit 2i+1 = up, for buttons 0..4.
        for (int b = 0; b < 5; b++)
        {
            if ((buttonFlags & (1 << (2 * b))) != 0)
                output[n++] = new InputEvent(InputEventKind.MouseButtonDown, deviceId, b, 0, 0, 0f, timestamp);
            if ((buttonFlags & (1 << (2 * b + 1))) != 0)
                output[n++] = new InputEvent(InputEventKind.MouseButtonUp, deviceId, b, 0, 0, 0f, timestamp);
        }

        short delta = unchecked((short)buttonData);
        if ((buttonFlags & RI_MOUSE_WHEEL) != 0)
            output[n++] = new InputEvent(InputEventKind.MouseWheel, deviceId, 0, 0, delta, delta / (float)WheelDelta, timestamp);
        if ((buttonFlags & RI_MOUSE_HWHEEL) != 0)
            output[n++] = new InputEvent(InputEventKind.MouseWheel, deviceId, 1, 0, delta, delta / (float)WheelDelta, timestamp);
        return n;
    }

    /// <summary>Extracts VID/PID from a device path such as <c>\\?\HID#VID_046D&amp;PID_C539&amp;MI_01#...</c>.</summary>
    public static (ushort Vid, ushort Pid) ParseVidPid(string? devicePath)
    {
        if (string.IsNullOrEmpty(devicePath)) return (0, 0);
        return (Hex4After(devicePath, "VID_"), Hex4After(devicePath, "PID_"));
    }

    private static ushort Hex4After(string s, string tag)
    {
        int i = s.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
        if (i < 0 || i + tag.Length + 4 > s.Length) return 0;
        return ushort.TryParse(s.AsSpan(i + tag.Length, 4), System.Globalization.NumberStyles.HexNumber, null, out var v) ? v : (ushort)0;
    }
}
