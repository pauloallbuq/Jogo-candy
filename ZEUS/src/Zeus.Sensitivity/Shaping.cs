namespace Zeus.Sensitivity;

/// <summary>Response settings for one analog stick (physical controller passthrough).</summary>
public sealed class StickSettings
{
    /// <summary>Radius below which the stick reads as centred (drift/noise), 0..0.9.</summary>
    public double InnerDeadzone { get; init; } = 0.08;
    /// <summary>Radius at which output reaches 100 % (worn sticks rarely reach 1.0), 0.5..1.</summary>
    public double OuterDeadzone { get; init; } = 0.98;
    /// <summary>Minimum output once outside the deadzone — compensates a game's own deadzone, 0..0.9.</summary>
    public double AntiDeadzone { get; init; } = 0.0;
    public double Sensitivity { get; init; } = 1.0;
    /// <summary>Radial (circular) deadzone; false = per axis (square).</summary>
    public bool Radial { get; init; } = true;
    public bool InvertY { get; init; }
    public ResponseCurve Curve { get; init; } = ResponseCurve.Linear;

    public void Validate()
    {
        if (InnerDeadzone is < 0 or > 0.9) throw new ArgumentException("Deadzone interna deve estar entre 0 e 0,9.");
        if (OuterDeadzone is < 0.5 or > 1 || OuterDeadzone <= InnerDeadzone + 0.05) throw new ArgumentException("Deadzone externa deve estar entre 0,5 e 1 e acima da interna.");
        if (AntiDeadzone is < 0 or > 0.9) throw new ArgumentException("Anti-deadzone deve estar entre 0 e 0,9.");
        if (Sensitivity is < 0.1 or > 5) throw new ArgumentException("Sensibilidade do analógico deve estar entre 0,1 e 5.");
        Curve.Validate();
    }
}

/// <summary>Applies deadzones, curve, anti-deadzone and sensitivity to stick values in -1..1 (Y up positive).</summary>
public static class StickShaper
{
    public static (double X, double Y) Apply(double x, double y, StickSettings s)
    {
        double ox, oy;
        if (s.Radial)
        {
            double m = Math.Sqrt(x * x + y * y);
            double mag = Shape1D(m, s);
            if (mag <= 0) { ox = 0; oy = 0; }
            else { ox = x / m * mag; oy = y / m * mag; }
        }
        else
        {
            ox = Math.CopySign(Shape1D(Math.Abs(x), s), x);
            oy = Math.CopySign(Shape1D(Math.Abs(y), s), y);
            double m = Math.Sqrt(ox * ox + oy * oy);
            if (m > 1) { ox /= m; oy /= m; }
        }
        if (s.InvertY) oy = -oy;
        return (ox, oy);
    }

    private static double Shape1D(double m, StickSettings s)
    {
        if (!(m > s.InnerDeadzone)) return 0;
        double n = Math.Min(1, (m - s.InnerDeadzone) / (s.OuterDeadzone - s.InnerDeadzone));
        double c = Math.Min(1, s.Curve.Apply(n) * s.Sensitivity);
        return Math.Min(1, s.AntiDeadzone + (1 - s.AntiDeadzone) * c);
    }

    /// <summary>Trigger: values below <paramref name="deadzone"/> read 0, above <paramref name="saturation"/> read 1.</summary>
    public static double Trigger(double v, double deadzone, double saturation)
    {
        if (!(v > deadzone)) return 0;
        return Math.Min(1, (v - deadzone) / Math.Max(1e-6, saturation - deadzone));
    }
}

/// <summary>Mouse → analog stick translation settings.</summary>
public sealed class MouseToStickSettings
{
    /// <summary>Mouse speed (counts per second) that produces full deflection before the multipliers.</summary>
    public double FullSpeed { get; init; } = 4000;
    public double SensitivityX { get; init; } = 1.0;
    public double SensitivityY { get; init; } = 1.0;
    /// <summary>Velocity averaging window (ms). Larger = steadier, but slower to react.</summary>
    public double WindowMs { get; init; } = 8;
    /// <summary>Exponential smoothing of the output, 0 (off) .. 0.95.</summary>
    public double Smoothing { get; init; } = 0;
    /// <summary>Minimum deflection once the mouse moves — compensates the game's stick deadzone.</summary>
    public double AntiDeadzone { get; init; } = 0;
    public double MaxOutput { get; init; } = 1.0;
    public bool InvertY { get; init; }
    public ResponseCurve Curve { get; init; } = ResponseCurve.Linear;

    public void Validate()
    {
        if (FullSpeed is < 100 or > 100_000) throw new ArgumentException("Velocidade para deflexão total deve estar entre 100 e 100 000 contagens/s.");
        if (SensitivityX is < 0.05 or > 20 || SensitivityY is < 0.05 or > 20) throw new ArgumentException("Multiplicadores X/Y devem estar entre 0,05 e 20.");
        if (WindowMs is < 1 or > 50) throw new ArgumentException("Janela deve estar entre 1 e 50 ms.");
        if (Smoothing is < 0 or > 0.95) throw new ArgumentException("Suavização deve estar entre 0 e 0,95.");
        if (AntiDeadzone is < 0 or > 0.9) throw new ArgumentException("Anti-deadzone deve estar entre 0 e 0,9.");
        if (MaxOutput is < 0.1 or > 1) throw new ArgumentException("Saída máxima deve estar entre 0,1 e 1.");
        Curve.Validate();
    }
}

/// <summary>
/// Converts relative mouse movement into a stick position. Movement is accumulated from the input thread
/// (<see cref="Accumulate"/>, lock-free) and consumed by one output thread (<see cref="Sample"/>), which turns it into a
/// velocity averaged over a short window, then applies multipliers, curve, anti-deadzone and smoothing.
/// </summary>
public sealed class MouseToStick
{
    private long _dx, _dy;
    private readonly (long Dx, long Dy, double Dt)[] _ring = new (long, long, double)[512];
    private int _head, _count;
    private double _outX, _outY;
    private volatile MouseToStickSettings _settings;

    public MouseToStick(MouseToStickSettings? settings = null) => _settings = settings ?? new MouseToStickSettings();

    public MouseToStickSettings Settings
    {
        get => _settings;
        set { value.Validate(); _settings = value; }
    }

    /// <summary>Any thread. dx right positive, dy down positive (Windows convention).</summary>
    public void Accumulate(int dx, int dy)
    {
        if (dx != 0) Interlocked.Add(ref _dx, dx);
        if (dy != 0) Interlocked.Add(ref _dy, dy);
    }

    /// <summary>Single consumer. Returns the stick position (Y up positive) for an output tick of <paramref name="dtSeconds"/>.</summary>
    public (double X, double Y) Sample(double dtSeconds)
    {
        var s = _settings;
        long dx = Interlocked.Exchange(ref _dx, 0), dy = Interlocked.Exchange(ref _dy, 0);
        if (!(dtSeconds > 0)) dtSeconds = 1e-3;

        _ring[_head] = (dx, dy, dtSeconds);
        _head = (_head + 1) % _ring.Length;
        if (_count < _ring.Length) _count++;

        // Sum the newest samples until the window is covered.
        double window = s.WindowMs / 1000.0, t = 0;
        long sx = 0, sy = 0;
        int used = 0;
        for (int i = 0; i < _count && (t < window || used == 0); i++)
        {
            var e = _ring[(_head - 1 - i + _ring.Length) % _ring.Length];
            sx += e.Dx; sy += e.Dy; t += e.Dt; used++;
        }
        _count = used; // older samples can never be needed again

        double vx = sx / t * s.SensitivityX, vy = -sy / t * s.SensitivityY; // counts/s; stick Y is up
        if (s.InvertY) vy = -vy;
        double speed = Math.Sqrt(vx * vx + vy * vy);
        double tx = 0, ty = 0;
        if (speed > 0)
        {
            double c = Math.Min(1, s.Curve.Apply(Math.Min(1, speed / s.FullSpeed)));
            double mag = Math.Min(s.MaxOutput, s.AntiDeadzone + (1 - s.AntiDeadzone) * c);
            tx = vx / speed * mag;
            ty = vy / speed * mag;
        }
        double k = 1 - s.Smoothing;
        _outX += k * (tx - _outX);
        _outY += k * (ty - _outY);
        if (Math.Abs(_outX) < 1e-4) _outX = 0;
        if (Math.Abs(_outY) < 1e-4) _outY = 0;
        return (_outX, _outY);
    }

    public void Reset()
    {
        Interlocked.Exchange(ref _dx, 0);
        Interlocked.Exchange(ref _dy, 0);
        _count = 0;
        _outX = _outY = 0;
    }
}
