using Zeus.Input;
using Zeus.Input.Translation;
using static Zeus.Input.Translation.RawInputTranslator;

namespace Zeus.UnitTests;

public class RawInputTranslatorTests
{
    [Theory]
    [InlineData(0x10, 0x2A, 0, 0xA0)]           // left shift
    [InlineData(0x10, 0x36, 0, 0xA1)]           // right shift
    [InlineData(0x11, 0x1D, 0, 0xA2)]           // left ctrl
    [InlineData(0x11, 0x1D, RI_KEY_E0, 0xA3)]   // right ctrl
    [InlineData(0x12, 0x38, 0, 0xA4)]           // left alt
    [InlineData(0x12, 0x38, RI_KEY_E0, 0xA5)]   // right alt (AltGr)
    [InlineData(0x57, 0x11, 0, 0x57)]           // 'W' unchanged
    public void Resolves_left_right_modifiers(int vk, int make, int flags, int expected) =>
        Assert.Equal(expected, ResolveVirtualKey((ushort)vk, (ushort)make, (ushort)flags));

    [Fact]
    public void Key_down_and_up()
    {
        Assert.True(TryKeyboard(0x57, 0x11, 0, "kb", 5, out var down));
        Assert.Equal(InputEventKind.KeyDown, down.Kind);
        Assert.Equal(0x57, down.Code);
        Assert.Equal(0x11, down.Y);
        Assert.True(TryKeyboard(0x57, 0x11, RI_KEY_BREAK, "kb", 6, out var up));
        Assert.Equal(InputEventKind.KeyUp, up.Kind);
    }

    [Fact]
    public void Fake_key_is_ignored() => Assert.False(TryKeyboard(0xFF, 0x2A, 0, "kb", 0, out _));

    [Fact]
    public void Relative_move_with_buttons_and_wheel()
    {
        Span<InputEvent> buf = new InputEvent[16];
        // left down (0x1) + right up (0x8) + wheel (0x400), delta -120
        int n = Mouse(0, 0x1 | 0x8 | 0x400, unchecked((ushort)(short)-120), 3, -2, "m", 42, buf);
        Assert.Equal(4, n);
        Assert.Equal(new InputEvent(InputEventKind.MouseMove, "m", 0, 3, -2, 0f, 42), buf[0]);
        Assert.Equal((InputEventKind.MouseButtonDown, 0), (buf[1].Kind, buf[1].Code));
        Assert.Equal((InputEventKind.MouseButtonUp, 1), (buf[2].Kind, buf[2].Code));
        Assert.Equal(InputEventKind.MouseWheel, buf[3].Kind);
        Assert.Equal(-1f, buf[3].Value);
    }

    [Fact]
    public void X_buttons_and_horizontal_wheel()
    {
        Span<InputEvent> buf = new InputEvent[16];
        int n = Mouse(0, 0x40 | 0x200 | 0x800, 240, 0, 0, "m", 0, buf);
        Assert.Equal(3, n);
        Assert.Equal((InputEventKind.MouseButtonDown, 3), (buf[0].Kind, buf[0].Code));
        Assert.Equal((InputEventKind.MouseButtonUp, 4), (buf[1].Kind, buf[1].Code));
        Assert.Equal((1, 2f), (buf[2].Code, buf[2].Value));
    }

    [Fact]
    public void Zero_motion_produces_nothing()
    {
        Span<InputEvent> buf = new InputEvent[16];
        Assert.Equal(0, Mouse(0, 0, 0, 0, 0, "m", 0, buf));
    }

    [Fact]
    public void Absolute_move_is_flagged()
    {
        Span<InputEvent> buf = new InputEvent[16];
        Assert.Equal(1, Mouse(MOUSE_MOVE_ABSOLUTE, 0, 0, 32768, 100, "m", 0, buf));
        Assert.Equal(InputEventKind.MouseMoveAbsolute, buf[0].Kind);
    }

    [Theory]
    [InlineData(@"\\?\HID#VID_046D&PID_C539&MI_01&Col01#8&1234#{378de44c}", 0x046D, 0xC539)]
    [InlineData(@"\\?\hid#vid_1532&pid_0084#7&abc#{884b96c3}", 0x1532, 0x0084)]
    [InlineData(@"\\?\ACPI#PNP0303#4&2f94427b&0#{884b96c3}", 0, 0)]
    [InlineData(null, 0, 0)]
    public void Parses_vid_pid(string? path, int vid, int pid) =>
        Assert.Equal(((ushort)vid, (ushort)pid), ParseVidPid(path));
}

public class XInputTranslatorTests
{
    [Fact]
    public void Normalisation_bounds()
    {
        Assert.Equal(-1f, XInputTranslator.NormalizeThumb(short.MinValue));
        Assert.Equal(1f, XInputTranslator.NormalizeThumb(short.MaxValue));
        Assert.Equal(0f, XInputTranslator.NormalizeThumb(0));
        Assert.Equal(1f, XInputTranslator.NormalizeTrigger(255));
        Assert.Equal(0f, XInputTranslator.NormalizeTrigger(0));
    }

    [Fact]
    public void Diff_reports_only_changes()
    {
        Span<InputEvent> buf = new InputEvent[24];
        var a = new GamepadState((ushort)GamepadButton.A, 0, 0, 0, 0, 0, 0);
        var b = new GamepadState((ushort)GamepadButton.B, 0, 128, 1000, 0, 0, 0);
        int n = XInputTranslator.Diff(a, b, "x", 9, buf);
        Assert.Equal(4, n);
        Assert.Contains(buf[..n].ToArray(), e => e.Kind == InputEventKind.GamepadButtonUp && e.Code == (int)GamepadButton.A);
        Assert.Contains(buf[..n].ToArray(), e => e.Kind == InputEventKind.GamepadButtonDown && e.Code == (int)GamepadButton.B);
        Assert.Contains(buf[..n].ToArray(), e => e.Code == (int)GamepadAxis.LeftX && e.X == 1000);
        Assert.Contains(buf[..n].ToArray(), e => e.Code == (int)GamepadAxis.RightTrigger && Math.Abs(e.Value - 128 / 255f) < 1e-6);
        Assert.Equal(0, XInputTranslator.Diff(b, b, "x", 9, buf));
    }

    [Fact]
    public void Diff_handles_all_buttons_and_axes_at_once()
    {
        Span<InputEvent> buf = new InputEvent[24];
        var cur = new GamepadState(0xFFFF, 255, 255, -1, -1, -1, -1);
        Assert.Equal(22, XInputTranslator.Diff(default, cur, "x", 0, buf));
    }
}
