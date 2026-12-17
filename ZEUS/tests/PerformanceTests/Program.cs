using System.Diagnostics;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Input;
using Zeus.Input.Pipeline;
using Zeus.Calibration;
using Zeus.Controller;
using Zeus.Input.Translation;
using Zeus.KeyboardMouse;
using Zeus.Sensitivity;

// Micro-benchmarks. Numbers are measured on the machine running this program.
// They cover ZEUS internals only — not USB, OS or game latency.
const int N = 1_000_000;
Console.WriteLine($"Runtime: {Environment.Version}, CPUs: {Environment.ProcessorCount}, OS: {Environment.OSVersion}");

// --- Core ---
var bus = new EventBus();
long sink = 0;
bus.Subscribe<long>(v => sink += v);
for (int i = 0; i < 10_000; i++) bus.Publish((long)i);
var sw = Stopwatch.StartNew();
for (int i = 0; i < N; i++) bus.Publish((long)i);
Console.WriteLine($"EventBus.Publish:            {sw.Elapsed.TotalNanoseconds / N,8:F1} ns/op");

var logger = new ZeusLogger { MinimumLevel = LogLevel.Info };
logger.AddSink(new MemoryLogSink());
sw.Restart();
for (int i = 0; i < N; i++) logger.Log(LogLevel.Debug, "perf", "filtered");
Console.WriteLine($"Logger (filtered):           {sw.Elapsed.TotalNanoseconds / N,8:F1} ns/op");

// --- Queue ---
var q = new MpscQueue<InputEvent>(1024);
var ev = new InputEvent(InputEventKind.MouseMove, "m", 0, 1, 1, 0, 0);
sw.Restart();
for (int i = 0; i < N; i++) { q.TryEnqueue(ev); q.TryDequeue(out _); }
Console.WriteLine($"MpscQueue enqueue+dequeue:   {sw.Elapsed.TotalNanoseconds / N,8:F1} ns/op (single thread)");

// --- Pipeline: throughput (2 producers, burst) ---
using (var p = new InputPipeline(8192))
{
    p.Start();
    sw.Restart();
    var producers = Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
    {
        for (int i = 0; i < N / 2; i++)
            while (!p.Post(new InputEvent(InputEventKind.MouseMove, "m", 0, 1, 1, 0, Stopwatch.GetTimestamp()))) Thread.SpinWait(1);
    })).ToArray();
    Task.WaitAll(producers);
    while (p.Processed < N) Thread.SpinWait(10);
    var elapsed = sw.Elapsed;
    Console.WriteLine($"Pipeline throughput:         {N / elapsed.TotalSeconds / 1e6,8:F2} M events/s (2 producers, saturated)");
}

// --- Pipeline: latency at a realistic rate (8000 Hz mouse = 1 event / 125 µs) ---
foreach (var (label, spin) in new[] { ("spin+block (default)", 200), ("block only", 0) })
{
    using var p = new InputPipeline(8192) { SpinIterations = spin };
    p.Start();
    var period = Stopwatch.Frequency / 8000;
    long next = Stopwatch.GetTimestamp();
    for (int i = 0; i < 40_000; i++)
    {
        while (Stopwatch.GetTimestamp() < next) Thread.SpinWait(5);
        next += period;
        p.Post(new InputEvent(InputEventKind.MouseMove, "m", 0, 1, 1, 0, Stopwatch.GetTimestamp()));
    }
    while (p.Processed < 40_000) Thread.Sleep(1);
    var s = p.Latency.GetStats();
    Console.WriteLine($"Pipeline latency @8 kHz [{label,-20}]: p50 {s.P50Us,5:F0} µs  p95 {s.P95Us,5:F0} µs  p99 {s.P99Us,5:F0} µs  max {s.MaxUs,6:F0} µs  (n={s.Count})");
}
// --- Virtual controller output loop: achieved rate, deviation from the period, frame build time ---
// The pad is a no-op sink, so this measures the ZEUS loop only (not the ViGEm driver). One warm-up run first:
// the first seconds of a process include JIT compilation and show larger deviations.
{
    var input = new InputEngine();
    var sens = new SensitivityEngine();
    var kbm = new KbmEngine(input, sens);
    var cal = new CalibrationEngine(input);
    foreach (var (hz, seconds, warmup) in new[] { (1000, 2, true), (125, 5, false), (250, 5, false), (500, 5, false), (1000, 5, false) })
    {
        var vc = new VirtualControllerEngine(input, kbm, sens, cal, new NullPadFactory(), new NoForegroundProcess());
        vc.Apply(new ControllerSettings { RateHz = hz });
        vc.Enable();
        Thread.Sleep(seconds * 1000);
        var s = vc.Stats();
        vc.Disable();
        if (warmup) continue;
        Console.WriteLine($"Controller loop @{hz,4} Hz: achieved {s.AchievedHz,7:F1} Hz  period deviation p50 {s.Jitter.P50Us,4:F0} µs  p99 {s.Jitter.P99Us,5:F0} µs  max {s.Jitter.MaxUs,5:F0} µs  frame build p99 {s.BuildTime.P99Us,4:F1} µs  (n={s.Reports})");
    }
}
GC.KeepAlive(sink);

sealed class NullPad : IVirtualPad
{
    public string Name => "null";
    public void Submit(in GamepadState state) { }
    public void Dispose() { }
}

sealed class NullPadFactory : IVirtualPadFactory
{
    public DriverStatus Probe() => new(DriverState.Available, "null sink");
    public IVirtualPad Create() => new NullPad();
}
