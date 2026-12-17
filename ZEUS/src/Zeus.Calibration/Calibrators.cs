namespace Zeus.Calibration;

/// <summary>Result of a stick calibration. Values are in the normalised -1..1 space.</summary>
/// <param name="RestNoise">Largest distance from the centre seen while the stick was released (noise + drift).</param>
/// <param name="RecommendedInnerDeadzone">Centre offset + rest noise + safety margin.</param>
/// <param name="ReachedRadius">Radius the stick actually reaches (median of the per-direction maxima).</param>
/// <param name="RecommendedOuterDeadzone">Saturation point, slightly under the reached radius.</param>
/// <param name="Coverage">Share of the 36 directions that reached at least 95 % of the reached radius.</param>
public sealed record StickCalibration(
    double CenterX, double CenterY, double RestNoise, double RecommendedInnerDeadzone,
    double ReachedRadius, double RecommendedOuterDeadzone, double Coverage, int RestSamples, int RangeSamples);

public enum StickPhase { Rest, Range, Done }

/// <summary>
/// Two-step stick calibration. Rest: the user leaves the stick alone and samples measure centre offset and noise.
/// Range: the user rotates the stick along its full edge; per-direction maxima give the reachable radius.
/// Pure logic — samples come from <see cref="CalibrationEngine"/> or tests.
/// </summary>
public sealed class StickCalibrator
{
    public const int Directions = 36;
    private readonly List<(double X, double Y)> _rest = new();
    private readonly double[] _maxByDirection = new double[Directions];
    private int _rangeSamples;
    private double _cx, _cy;

    public StickPhase Phase { get; private set; } = StickPhase.Rest;
    public int RestSamples => _rest.Count;
    public int RangeSamples => _rangeSamples;
    public double DirectionsCovered => _maxByDirection.Count(m => m > 0.5) / (double)Directions;

    public void Add(double x, double y)
    {
        if (Phase == StickPhase.Rest) _rest.Add((x, y));
        else if (Phase == StickPhase.Range)
        {
            double dx = x - _cx, dy = y - _cy;
            double r = Math.Sqrt(dx * dx + dy * dy);
            if (r < 0.2) return;
            int bucket = (int)((Math.Atan2(dy, dx) + Math.PI) / (2 * Math.PI) * Directions) % Directions;
            if (r > _maxByDirection[bucket]) _maxByDirection[bucket] = r;
            _rangeSamples++;
        }
    }

    /// <summary>Ends the rest phase. Requires at least 20 samples.</summary>
    public void BeginRange()
    {
        if (Phase != StickPhase.Rest) throw new InvalidOperationException("Fase de repouso já concluída.");
        if (_rest.Count < 20) throw new InvalidOperationException("Poucas amostras em repouso: mantenha o controle conectado e o analógico solto por alguns segundos.");
        _cx = _rest.Average(p => p.X);
        _cy = _rest.Average(p => p.Y);
        Phase = StickPhase.Range;
    }

    public StickCalibration Finish()
    {
        if (Phase == StickPhase.Rest) BeginRange();
        var reached = _maxByDirection.Where(m => m > 0).OrderBy(m => m).ToArray();
        if (reached.Length < Directions / 2)
            throw new InvalidOperationException($"Gire o analógico por toda a borda (cobertura atual {DirectionsCovered:P0}, mínimo 50 %).");
        Phase = StickPhase.Done;

        double noise = _rest.Max(p => Math.Sqrt((p.X - _cx) * (p.X - _cx) + (p.Y - _cy) * (p.Y - _cy)));
        double centreOffset = Math.Sqrt(_cx * _cx + _cy * _cy);
        double inner = Math.Clamp(Math.Round(centreOffset + noise + 0.02, 3), 0.02, 0.9);
        double median = reached[reached.Length / 2];
        double outer = Math.Clamp(Math.Round(median * 0.98, 3), Math.Min(1, inner + 0.1), 1);
        double coverage = _maxByDirection.Count(m => m >= 0.95 * median) / (double)Directions;
        return new StickCalibration(_cx, _cy, noise, inner, median, outer, coverage, _rest.Count, _rangeSamples);
    }
}

public sealed record TriggerCalibration(double RestMax, double PressedMax, double RecommendedDeadzone, double RecommendedSaturation);

/// <summary>Trigger calibration: released value (noise) and fully pressed value.</summary>
public sealed class TriggerCalibrator
{
    private double _restMax, _pressedMax;
    private int _rest;
    public bool Pressing { get; private set; }

    public void Add(double v)
    {
        if (!Pressing) { _restMax = Math.Max(_restMax, v); _rest++; }
        else _pressedMax = Math.Max(_pressedMax, v);
    }

    public void BeginPress()
    {
        if (_rest < 10) throw new InvalidOperationException("Poucas amostras com o gatilho solto.");
        Pressing = true;
    }

    public TriggerCalibration Finish()
    {
        if (!Pressing || _pressedMax < 0.5) throw new InvalidOperationException("Pressione o gatilho até o fim antes de concluir.");
        double dz = Math.Clamp(Math.Round(_restMax + 0.02, 3), 0, 0.5);
        double sat = Math.Clamp(Math.Round(_pressedMax * 0.98, 3), Math.Min(1, dz + 0.1), 1);
        return new TriggerCalibration(_restMax, _pressedMax, dz, sat);
    }
}

public sealed record DpiTrial(double DistanceCm, long Counts, double Dpi);
public sealed record DpiResult(double Dpi, double StdDev, IReadOnlyList<DpiTrial> Trials);

/// <summary>
/// Measures real mouse DPI: the user moves the mouse a known horizontal distance (e.g. along a ruler) and the
/// horizontal counts are summed. Several trials are averaged.
/// </summary>
public sealed class MouseDpiCalibrator
{
    private readonly List<DpiTrial> _trials = new();
    private long _counts;
    public bool Measuring { get; private set; }
    public IReadOnlyList<DpiTrial> Trials => _trials;
    public long CurrentCounts => Interlocked.Read(ref _counts);

    public void Start()
    {
        Interlocked.Exchange(ref _counts, 0);
        Measuring = true;
    }

    public void Add(int dx)
    {
        if (Measuring) Interlocked.Add(ref _counts, Math.Abs((long)dx));
    }

    public DpiTrial Stop(double distanceCm)
    {
        if (!Measuring) throw new InvalidOperationException("Medição não iniciada.");
        if (distanceCm is < 1 or > 200) throw new ArgumentException("Distância deve estar entre 1 e 200 cm.");
        Measuring = false;
        long counts = Interlocked.Read(ref _counts);
        if (counts < 50) throw new InvalidOperationException("Movimento muito curto: arraste o mouse pela distância informada.");
        var t = new DpiTrial(distanceCm, counts, counts / (distanceCm / 2.54));
        _trials.Add(t);
        return t;
    }

    public DpiResult Result()
    {
        if (_trials.Count == 0) throw new InvalidOperationException("Nenhuma medição concluída.");
        double mean = _trials.Average(t => t.Dpi);
        double sd = _trials.Count < 2 ? 0 : Math.Sqrt(_trials.Sum(t => (t.Dpi - mean) * (t.Dpi - mean)) / (_trials.Count - 1));
        return new DpiResult(Math.Round(mean), Math.Round(sd, 1), _trials.ToList());
    }
}

public sealed record PollingResult(double MedianHz, double MedianIntervalMs, double P95IntervalMs, double P99IntervalMs, int Samples);

/// <summary>
/// Estimates mouse report rate from the time between consecutive movement events while the mouse moves continuously.
/// Times are when ZEUS received each event (Stopwatch), so OS scheduling adds jitter; the median is the robust figure.
/// </summary>
public sealed class PollingRateMeter
{
    private readonly List<long> _stamps = new();
    private readonly object _gate = new();
    private readonly long _frequency;

    public PollingRateMeter(long stopwatchFrequency = 0) =>
        _frequency = stopwatchFrequency > 0 ? stopwatchFrequency : System.Diagnostics.Stopwatch.Frequency;

    public int Samples { get { lock (_gate) return _stamps.Count; } }

    public void Add(long timestamp)
    {
        lock (_gate) { if (_stamps.Count < 200_000) _stamps.Add(timestamp); }
    }

    public PollingResult Result()
    {
        long[] s;
        lock (_gate) s = _stamps.ToArray();
        if (s.Length < 50) throw new InvalidOperationException("Poucas amostras: mova o mouse continuamente durante a medição.");
        // Gaps over 50 ms mean the mouse stopped; they are not report intervals.
        var intervals = new List<double>(s.Length);
        for (int i = 1; i < s.Length; i++)
        {
            double ms = (s[i] - s[i - 1]) * 1000.0 / _frequency;
            if (ms > 0 && ms < 50) intervals.Add(ms);
        }
        if (intervals.Count < 50) throw new InvalidOperationException("Movimento interrompido demais: mova o mouse sem parar.");
        intervals.Sort();
        double P(double q) => intervals[Math.Min(intervals.Count - 1, (int)(q * intervals.Count))];
        double median = P(0.5);
        return new PollingResult(Math.Round(1000 / median), Math.Round(median, 3), Math.Round(P(0.95), 3), Math.Round(P(0.99), 3), intervals.Count);
    }
}
