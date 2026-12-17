using System.Diagnostics;
using Zeus.Calibration;
using Zeus.Controller;
using Zeus.Input;
using Zeus.Input.Translation;
using Zeus.KeyboardMouse;
using Zeus.Sensitivity;

namespace Zeus.UnitTests;

public class SensitivityTests
{
    [Fact]
    public void Curves_map_magnitudes()
    {
        Assert.Equal(0.5, ResponseCurve.Linear.Apply(0.5), 6);
        Assert.Equal(0.25, new ResponseCurve { Kind = CurveKind.Power, Exponent = 2 }.Apply(0.5), 6);
        var accel = new ResponseCurve { Kind = CurveKind.Acceleration, AccelRate = 1, AccelCap = 1.5 };
        Assert.Equal(0.3125, accel.Apply(0.25), 6);
        Assert.Equal(1.5, accel.Apply(1), 6);
        var custom = new ResponseCurve { Kind = CurveKind.Custom, Points = [new(0, 0), new(0.5, 0.2), new(1, 1)] };
        custom.Validate();
        Assert.Equal(0.1, custom.Apply(0.25), 6);
        Assert.Equal(0.6, custom.Apply(0.75), 6);
        Assert.Equal(0, custom.Apply(double.NaN));
        Assert.Equal(0, custom.Apply(-1));
        Assert.Equal(1, custom.Apply(3), 6);
        Assert.Throws<ArgumentException>(() => new ResponseCurve { Kind = CurveKind.Custom, Points = [new(0.5, 0), new(0.4, 1)] }.Validate());
        Assert.Throws<ArgumentException>(() => new ResponseCurve { Kind = CurveKind.Power, Exponent = 0 }.Validate());
    }

    [Fact]
    public void Stick_shaper_applies_deadzones_curve_and_anti_deadzone()
    {
        var s = new StickSettings { InnerDeadzone = 0.1, OuterDeadzone = 0.9 };
        Assert.Equal((0.0, 0.0), StickShaper.Apply(0.05, 0, s));
        Assert.Equal(1, StickShaper.Apply(0.9, 0, s).X, 6);
        Assert.Equal(0.5, StickShaper.Apply(0.5, 0, s).X, 6);
        var (x, y) = StickShaper.Apply(0.3, 0.4, s);              // magnitude 0.5 keeps its direction
        Assert.Equal(0.3, x, 6);
        Assert.Equal(0.4, y, 6);
        Assert.Equal(0.2, StickShaper.Apply(0.1001, 0, new StickSettings { InnerDeadzone = 0.1, OuterDeadzone = 0.9, AntiDeadzone = 0.2 }).X, 3);
        Assert.Equal(-0.5, StickShaper.Apply(0, 0.5, new StickSettings { InnerDeadzone = 0.1, OuterDeadzone = 0.9, InvertY = true }).Y, 6);
        var axial = StickShaper.Apply(0.05, 0.5, new StickSettings { InnerDeadzone = 0.1, OuterDeadzone = 0.9, Radial = false });
        Assert.Equal((0.0, 0.5), (axial.X, Math.Round(axial.Y, 6)));
        Assert.Equal(0, StickShaper.Trigger(0.01, 0.02, 1));
        Assert.Equal(0.5, StickShaper.Trigger(0.51, 0.02, 1), 6);
        Assert.Throws<ArgumentException>(() => new StickSettings { InnerDeadzone = 0.5, OuterDeadzone = 0.52 }.Validate());
    }

    private static MouseToStick M(double fullSpeed = 1000, double windowMs = 10, double smoothing = 0, double anti = 0, bool invert = false, double sx = 1) =>
        new(new MouseToStickSettings { FullSpeed = fullSpeed, WindowMs = windowMs, Smoothing = smoothing, AntiDeadzone = anti, InvertY = invert, SensitivityX = sx });

    [Fact]
    public void Mouse_speed_becomes_stick_deflection()
    {
        var m = M();
        m.Accumulate(5, 0);                       // 5 counts in 10 ms = 500 counts/s = half of full speed
        Assert.Equal((0.5, 0.0), Round(m.Sample(0.01)));
        Assert.Equal((0.0, 0.0), Round(m.Sample(0.01))); // stopped
        m.Accumulate(0, 5);                       // mouse down → stick down
        Assert.Equal((0.0, -0.5), Round(m.Sample(0.01)));
        var inv = M(invert: true);
        inv.Accumulate(0, 5);
        Assert.Equal((0.0, 0.5), Round(inv.Sample(0.01)));
        var fast = M();
        fast.Accumulate(1000, 0);
        Assert.Equal((1.0, 0.0), Round(fast.Sample(0.01)));    // clamped
        var mult = M(sx: 2);
        mult.Accumulate(5, 0);
        Assert.Equal((1.0, 0.0), Round(mult.Sample(0.01)));
    }

    [Fact]
    public void Mouse_window_anti_deadzone_and_smoothing()
    {
        var w = M(windowMs: 20);
        w.Accumulate(10, 0);
        Assert.Equal(1.0, Round(w.Sample(0.01)).Item1);      // 10 counts / 10 ms
        Assert.Equal(0.5, Round(w.Sample(0.01)).Item1);      // 10 counts / 20 ms window
        var a = M(anti: 0.2);
        a.Accumulate(5, 0);
        Assert.Equal(0.6, Round(a.Sample(0.01)).Item1);
        var s = M(smoothing: 0.5);
        s.Accumulate(10, 0);
        Assert.Equal(0.5, Round(s.Sample(0.01)).Item1);
    }

    [Fact]
    public void Mouse_accumulation_is_thread_safe()
    {
        var m = M(fullSpeed: 100_000);
        Parallel.For(0, 4, _ => { for (int i = 0; i < 1000; i++) m.Accumulate(1, 0); });
        Assert.Equal(0.04, Round(m.Sample(1.0)).Item1);       // 4000 counts in 1 s / 100 000
    }

    private static (double, double) Round((double X, double Y) v) => (Math.Round(v.X, 4), Math.Round(v.Y, 4));

    [Fact]
    public void Calculator_matches_known_values()
    {
        Assert.Equal(51.95, SensitivityCalculator.CmPer360(800, 1, 0.022), 2);
        Assert.Equal(800, SensitivityCalculator.Edpi(400, 2));
        Assert.Equal(3.3333, SensitivityCalculator.Convert(1, 0.022, 800, 0.0066, 800), 4);
        Assert.Equal(1, SensitivityCalculator.ForNewDpi(2, 800, 1600), 6);
        Assert.Throws<ArgumentException>(() => SensitivityCalculator.CmPer360(0, 1, 0.022));
    }

    [Fact]
    public void Engine_rejects_invalid_settings_and_keeps_current()
    {
        var e = new SensitivityEngine();
        int changed = 0;
        e.Changed += _ => changed++;
        var good = new SensitivitySettings { TriggerDeadzone = 0.1 };
        e.Apply(good);
        Assert.Same(good, e.Current);
        Assert.Throws<ArgumentException>(() => e.Apply(new SensitivitySettings { TriggerDeadzone = 0.9 }));
        Assert.Same(good, e.Current);
        Assert.Equal(1, changed);
    }
}

public class CalibrationTests
{
    [Fact]
    public void Stick_calibration_finds_centre_noise_and_range()
    {
        var c = new StickCalibrator();
        var rnd = new Random(7);
        for (int i = 0; i < 100; i++) c.Add(0.03 + (rnd.NextDouble() - 0.5) * 0.02, -0.02 + (rnd.NextDouble() - 0.5) * 0.02);
        c.BeginRange();
        for (int i = 0; i < 720; i++)
        {
            double a = i * Math.PI / 360;
            c.Add(0.03 + 0.95 * Math.Cos(a), -0.02 + 0.95 * Math.Sin(a));
        }
        var r = c.Finish();
        Assert.InRange(r.CenterX, 0.025, 0.035);
        Assert.InRange(r.CenterY, -0.025, -0.015);
        Assert.InRange(r.RestNoise, 0.001, 0.015);
        Assert.InRange(r.RecommendedInnerDeadzone, 0.055, 0.075);
        Assert.InRange(r.ReachedRadius, 0.94, 0.951);
        Assert.InRange(r.RecommendedOuterDeadzone, 0.92, 0.94);
        Assert.Equal(1, r.Coverage, 2);
    }

    [Fact]
    public void Stick_calibration_requires_samples_and_coverage()
    {
        var c = new StickCalibrator();
        Assert.Throws<InvalidOperationException>(() => c.BeginRange());
        for (int i = 0; i < 30; i++) c.Add(0, 0);
        c.BeginRange();
        for (int i = 0; i < 50; i++) c.Add(0.9, 0.01 * i);   // only one direction
        Assert.Throws<InvalidOperationException>(() => c.Finish());
    }

    [Fact]
    public void Trigger_dpi_and_polling_measurements()
    {
        var t = new TriggerCalibrator();
        for (int i = 0; i < 20; i++) t.Add(i % 4 * 0.01);
        Assert.Throws<InvalidOperationException>(() => t.Finish());
        t.BeginPress();
        t.Add(0.5); t.Add(0.99);
        var tr = t.Finish();
        Assert.Equal((0.05, 0.97), (tr.RecommendedDeadzone, tr.RecommendedSaturation));

        var d = new MouseDpiCalibrator();
        d.Start(); d.Add(800); d.Add(-800);
        Assert.Equal(1600, d.Stop(2.54).Dpi, 3);
        d.Start(); d.Add(1580);
        d.Stop(2.54);
        var dr = d.Result();
        Assert.Equal(1590, dr.Dpi);
        Assert.Equal(14.1, dr.StdDev);
        d.Start(); d.Add(10);
        Assert.Throws<InvalidOperationException>(() => d.Stop(2.54));

        var p = new PollingRateMeter(stopwatchFrequency: 1_000_000);
        long ts = 0;
        for (int i = 0; i < 300; i++) { p.Add(ts); ts += i == 150 ? 100_000 : 1000; }   // 1 ms reports, one 100 ms pause
        var pr = p.Result();
        Assert.Equal(1000, pr.MedianHz);
        Assert.Equal(298, pr.Samples);
    }

    [Fact]
    public void Engine_routes_only_the_selected_device()
    {
        var engine = new CalibrationEngine(new InputEngine(() => []));
        var dpi = engine.BeginDpi("mouse1");
        dpi.Start();
        Process(engine, new InputEvent(InputEventKind.MouseMove, "mouse1", 0, 300, 0, 0, 1));
        Process(engine, new InputEvent(InputEventKind.MouseMove, "mouse2", 0, 999, 0, 0, 2));
        Assert.Equal(300, dpi.CurrentCounts);

        Process(engine, new InputEvent(InputEventKind.GamepadAxis, "xinput:0", (int)GamepadAxis.LeftX, 16384, 0, 0.5f, 3));
        var stick = engine.BeginStick("xinput:0", StickSide.Left);
        for (int i = 0; i < 5; i++) engine.SamplePad();
        Assert.True(stick.RestSamples >= 5);
        engine.Cancel();
        Assert.False(engine.Active);
    }

    private static void Process(CalibrationEngine e, InputEvent ev) => e.Process(ref ev);
}

public class KeyboardMouseTests
{
    private static KbmEngine Engine() => new(new InputEngine(() => []), new SensitivityEngine());

    private static void Send(KbmEngine k, InputEventKind kind, int code = 0, int x = 0, float value = 0, long? ts = null)
    {
        var e = new InputEvent(kind, "dev", code, x, 0, value, ts ?? Stopwatch.GetTimestamp());
        k.Process(ref e);
    }

    [Fact]
    public void Keys_drive_the_left_stick_with_circular_diagonals()
    {
        var k = Engine();
        Send(k, InputEventKind.KeyDown, 'W');
        Assert.Equal(32767, k.Compose(0.002).LeftY);
        Send(k, InputEventKind.KeyDown, 'D');
        var f = k.Compose(0.002);
        Assert.Equal((23170, 23170), (f.LeftX, f.LeftY));
        Send(k, InputEventKind.KeyUp, 'W');
        Send(k, InputEventKind.KeyUp, 'D');
        Assert.Equal(default, k.Compose(0.002));
    }

    [Fact]
    public void Buttons_triggers_and_wheel()
    {
        var k = Engine();
        Send(k, InputEventKind.KeyDown, 0x20);
        Send(k, InputEventKind.MouseButtonDown, 0);
        var f = k.Compose(0.002);
        Assert.Equal((ushort)GamepadButton.A, f.Buttons);
        Assert.Equal(255, f.RightTrigger);
        Send(k, InputEventKind.MouseWheel, 0, value: 1);
        Assert.True((k.Compose(0.002).Buttons & (ushort)GamepadButton.DPadUp) != 0);
        Send(k, InputEventKind.MouseWheel, 0, value: -1, ts: Stopwatch.GetTimestamp() - Stopwatch.Frequency); // pulse already over
        Assert.Equal(0, k.Compose(0.002).Buttons & (ushort)GamepadButton.DPadDown);
    }

    [Fact]
    public void Toggle_ignores_key_repeat()
    {
        var k = Engine();
        var s = new KbmSettings { Profiles = [new KbmProfile { Name = "T", MouseToRightStick = false, Bindings = [new() { Source = new(KbmSourceKind.Key, 'Q'), Target = KbmTarget.Y, Mode = BindingMode.Toggle }] }], ActiveProfile = "T" };
        k.Apply(s);
        Send(k, InputEventKind.KeyDown, 'Q');
        Send(k, InputEventKind.KeyDown, 'Q');   // auto-repeat
        Send(k, InputEventKind.KeyUp, 'Q');
        Assert.Equal((ushort)GamepadButton.Y, k.Compose(0.002).Buttons);
        Send(k, InputEventKind.KeyDown, 'Q');
        Send(k, InputEventKind.KeyUp, 'Q');
        Assert.Equal(0, k.Compose(0.002).Buttons);
    }

    [Fact]
    public void Mouse_moves_the_right_stick()
    {
        var k = Engine();
        Send(k, InputEventKind.MouseMove, 0, x: 20);
        var f = k.Compose(0.01);                 // 20 counts / 10 ms = 2000 counts/s = half of the default 4000
        Assert.Equal(16384, f.RightX);
        Assert.Equal(0, f.RightY);
    }

    [Fact]
    public void Disabled_toggle_key_and_capture()
    {
        var k = Engine();
        int toggles = 0;
        k.OutputToggleRequested += () => toggles++;
        Send(k, InputEventKind.KeyDown, 0x13);
        Assert.Equal(1, toggles);

        KbmSource? captured = null;
        k.CaptureNext(s => captured = s);
        Send(k, InputEventKind.MouseButtonDown, 3);
        Assert.Equal(new KbmSource(KbmSourceKind.MouseButton, 3), captured);

        Send(k, InputEventKind.KeyDown, 'W');
        k.Enabled = false;
        Assert.Equal(default, k.Compose(0.002));
    }

    [Fact]
    public void Settings_are_validated()
    {
        var k = Engine();
        Assert.Throws<ArgumentException>(() => k.Apply(new KbmSettings { Profiles = [new() { Name = "A" }, new() { Name = "a" }], ActiveProfile = "A" }));
        Assert.Throws<ArgumentException>(() => k.Apply(new KbmSettings { Profiles = [new() { Name = "A", Bindings = [new() { Value = 2 }] }], ActiveProfile = "A" }));
        Assert.Equal("Padrão", k.ActiveProfile.Name);
        Assert.Equal("Espaço", KeyNames.Name(0x20));
        Assert.Equal("F12", KeyNames.Name(0x7B));
        Assert.Equal("W", new KbmSource(KbmSourceKind.Key, 'W').Display);
    }
}

public class VirtualControllerLogicTests
{
    [Fact]
    public void Guard_blocks_listed_games_only()
    {
        var g = new GameGuard();
        Assert.Equal("Fortnite", g.BlockedBy("FortniteClient-Win64-Shipping"));
        Assert.Null(g.BlockedBy("notepad"));
        Assert.Null(g.BlockedBy(null));
        g.SetCustom(["MyGame.exe", " "]);
        Assert.Equal("MyGame", g.BlockedBy("mygame"));
        g.SetCustom([]);
        Assert.Equal("Fortnite", g.BlockedBy("fortniteclient-win64-shipping")); // built-ins stay
    }

    [Fact]
    public void Physical_frames_get_calibration_and_shaping()
    {
        var sens = new SensitivitySettings();   // inner 0.08, outer 0.98, trigger deadzone 0.02
        var raw = new GamepadState(0x1000, 3, 255, 1638, 0, 16384, 0);   // LX 0.05 (inside deadzone), RX 0.5
        var f = VirtualControllerEngine.Shape(raw, sens, null);
        Assert.Equal(0x1000, f.Buttons);
        Assert.Equal(0, f.LeftX);
        Assert.InRange(f.RightX, 15250, 15330);                          // (0.5-0.08)/(0.9) = 0.467
        Assert.Equal(0, f.LeftTrigger);
        Assert.Equal(255, f.RightTrigger);

        var cal = new DeviceCalibration { RightStick = new StickCalibration(0.5, 0, 0, 0.08, 1, 0.98, 1, 0, 0) };
        Assert.Equal(0, VirtualControllerEngine.Shape(raw, sens, cal).RightX);   // a stick resting off-centre reads 0
    }

    [Fact]
    public void Merge_combines_sources()
    {
        var a = new GamepadState(0x1000, 10, 0, 32767, 0, 0, 0);
        var b = new GamepadState(0x2000, 0, 200, 0, 32767, 0, 0);
        var m = VirtualControllerEngine.Merge(a, b);
        Assert.Equal(0x3000, m.Buttons);
        Assert.Equal((10, 200), (m.LeftTrigger, m.RightTrigger));
        Assert.Equal((23170, 23170), (m.LeftX, m.LeftY));
    }

    [Fact]
    public void Settings_validation()
    {
        Assert.Throws<ArgumentException>(() => new ControllerSettings { RateHz = 300 }.Validate());
        Assert.Throws<ArgumentException>(() => new ControllerSettings { Source = ControllerSource.Physical }.Validate());
        new ControllerSettings { Source = ControllerSource.Both, PhysicalDeviceId = "xinput:0" }.Validate();
    }
}
