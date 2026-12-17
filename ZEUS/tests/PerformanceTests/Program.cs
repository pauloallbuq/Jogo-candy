using System.Diagnostics;
using Zeus.Core.Events;
using Zeus.Core.Logging;

// Micro-benchmarks for Core infrastructure. Numbers are measured on the machine that runs this,
// they are NOT input-to-output latency (that is measured in Phase 2/9 with real devices).
const int N = 1_000_000;

var bus = new EventBus();
long sink = 0;
bus.Subscribe<long>(v => sink += v);
for (int i = 0; i < 10_000; i++) bus.Publish((long)i); // warm-up
var sw = Stopwatch.StartNew();
for (int i = 0; i < N; i++) bus.Publish((long)i);
sw.Stop();
Console.WriteLine($"EventBus.Publish: {sw.Elapsed.TotalNanoseconds / N:F1} ns/op ({N:N0} ops)");

var logger = new ZeusLogger { MinimumLevel = LogLevel.Info };
logger.AddSink(new MemoryLogSink());
sw.Restart();
for (int i = 0; i < N; i++) logger.Log(LogLevel.Debug, "perf", "filtered");
sw.Stop();
Console.WriteLine($"Logger (filtered level): {sw.Elapsed.TotalNanoseconds / N:F1} ns/op");

sw.Restart();
for (int i = 0; i < N / 10; i++) logger.Log(LogLevel.Info, "perf", "kept");
sw.Stop();
Console.WriteLine($"Logger (memory sink):    {sw.Elapsed.TotalNanoseconds / (N / 10):F1} ns/op");
Console.WriteLine($"Runtime: {Environment.Version}, CPUs: {Environment.ProcessorCount}, OS: {Environment.OSVersion}");
GC.KeepAlive(sink);
