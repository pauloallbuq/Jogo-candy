namespace Zeus.Sensitivity;

public enum CurveKind
{
    /// <summary>y = x.</summary>
    Linear,
    /// <summary>y = x^Exponent (Exponent &gt; 1: finer control near the centre; &lt; 1: faster start).</summary>
    Power,
    /// <summary>Gain grows with input: y = x · (1 + Rate · x), capped at Cap · x. For mouse speed.</summary>
    Acceleration,
    /// <summary>Piecewise linear through the given points (x ascending, both in 0..1).</summary>
    Custom,
}

public sealed record CurvePoint(double X, double Y);

/// <summary>
/// Response curve applied to a magnitude in 0..1 (stick deflection or normalised mouse speed).
/// Immutable; validated on construction so the hot path never throws.
/// </summary>
public sealed class ResponseCurve
{
    public CurveKind Kind { get; init; } = CurveKind.Linear;
    public double Exponent { get; init; } = 1.0;
    public double AccelRate { get; init; } = 0.0;
    public double AccelCap { get; init; } = 2.0;
    public List<CurvePoint> Points { get; init; } = new();

    public static ResponseCurve Linear { get; } = new();

    /// <summary>Throws <see cref="ArgumentException"/> with a readable message when the settings are not usable.</summary>
    public void Validate()
    {
        switch (Kind)
        {
            case CurveKind.Power when Exponent is < 0.1 or > 10 || double.IsNaN(Exponent):
                throw new ArgumentException("Expoente da curva deve estar entre 0,1 e 10.");
            case CurveKind.Acceleration when AccelRate is < 0 or > 50 || AccelCap is < 1 or > 20:
                throw new ArgumentException("Aceleração: taxa 0–50 e limite 1–20.");
            case CurveKind.Custom:
                if (Points.Count < 2) throw new ArgumentException("A curva personalizada precisa de pelo menos 2 pontos.");
                for (int i = 0; i < Points.Count; i++)
                {
                    var p = Points[i];
                    if (p.X is < 0 or > 1 || p.Y is < 0 or > 1) throw new ArgumentException("Pontos da curva devem estar entre 0 e 1.");
                    if (i > 0 && p.X <= Points[i - 1].X) throw new ArgumentException("Os X dos pontos devem ser crescentes.");
                }
                break;
        }
    }

    /// <summary>Maps x (clamped to 0..1) to the output magnitude. Output is in 0..1 except Acceleration, which may exceed 1 before clamping by the caller.</summary>
    public double Apply(double x)
    {
        if (!(x > 0)) return 0;          // also NaN
        if (x > 1) x = 1;
        switch (Kind)
        {
            case CurveKind.Power: return Math.Pow(x, Exponent);
            case CurveKind.Acceleration: return x * Math.Min(1 + AccelRate * x, AccelCap);
            case CurveKind.Custom:
            {
                var pts = Points;
                if (x <= pts[0].X) return pts[0].X <= 0 ? pts[0].Y : pts[0].Y * x / pts[0].X;
                for (int i = 1; i < pts.Count; i++)
                {
                    if (x > pts[i].X) continue;
                    var a = pts[i - 1];
                    var b = pts[i];
                    return a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
                }
                return pts[^1].Y;
            }
            default: return x;
        }
    }

    /// <summary>Samples the curve for previews.</summary>
    public IReadOnlyList<(double X, double Y)> Sample(int count = 64)
    {
        var list = new List<(double, double)>(count + 1);
        for (int i = 0; i <= count; i++)
        {
            double x = (double)i / count;
            list.Add((x, Apply(x)));
        }
        return list;
    }
}
