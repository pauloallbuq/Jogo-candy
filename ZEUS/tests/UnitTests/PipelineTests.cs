using System.Diagnostics;
using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Devices;
using Zeus.Input;
using Zeus.Input.Devices;
using Zeus.Input.Pipeline;

namespace Zeus.UnitTests;

public class MpscQueueTests
{
    [Fact]
    public void Fifo_and_full_detection()
    {
        var q = new MpscQueue<int>(4);
        for (int i = 0; i < 4; i++) Assert.True(q.TryEnqueue(i));
        Assert.False(q.TryEnqueue(99));
        for (int i = 0; i < 4; i++) { Assert.True(q.TryDequeue(out var v)); Assert.Equal(i, v); }
        Assert.False(q.TryDequeue(out _));
    }

    [Fact]
    public void Capacity_rounds_up_to_power_of_two() => Assert.Equal(8, new MpscQueue<int>(5).Capacity);

    [Fact]
    public void Concurrent_producers_lose_nothing()
    {
        const int producers = 4, perProducer = 200_000;
        var q = new MpscQueue<long>(1024);
        var seen = new long[producers];
        long received = 0;
        var consumer = Task.Run(() =>
        {
            var last = new long[producers];
            Array.Fill(last, -1);
            while (received < producers * perProducer)
            {
                if (!q.TryDequeue(out var v)) { Thread.SpinWait(10); continue; }
                int p = (int)(v >> 32); long seq = v & 0xFFFFFFFF;
                Assert.True(seq > last[p], "per-producer order must be preserved");
                last[p] = seq;
                seen[p]++;
                received++;
            }
        });
        var tasks = Enumerable.Range(0, producers).Select(p => Task.Run(() =>
        {
            for (long i = 0; i < perProducer; i++)
                while (!q.TryEnqueue(((long)p << 32) | i)) Thread.SpinWait(5);
        })).ToArray();
        Task.WaitAll(tasks);
        Assert.True(consumer.Wait(TimeSpan.FromSeconds(30)));
        Assert.All(seen, c => Assert.Equal(perProducer, c));
    }
}

public class LatencyTrackerTests
{
    [Fact]
    public void Percentiles_are_correct()
    {
        var t = new LatencyTracker();
        for (int i = 1; i <= 100; i++) t.RecordMicroseconds(i);
        var s = t.GetStats();
        Assert.Equal(100, s.Count);
        Assert.Equal(50, s.P50Us);
        Assert.Equal(95, s.P95Us);
        Assert.Equal(99, s.P99Us);
        Assert.Equal(100, s.MaxUs);
        Assert.Equal(50.5, s.MeanUs, 3);
    }

    [Fact]
    public void Overflow_uses_max()
    {
        var t = new LatencyTracker();
        t.RecordMicroseconds(10);
        t.RecordMicroseconds(50_000);
        var s = t.GetStats();
        Assert.Equal(50_000, s.MaxUs);
        Assert.Equal(50_000, s.P99Us);
    }

    [Fact]
    public void Interval_statistics()
    {
        var t = new LatencyTracker();
        for (int i = 0; i < 10; i++) t.RecordMicroseconds(1000);
        var before = t.Capture();
        for (int i = 0; i < 10; i++) t.RecordMicroseconds(5);
        var s = t.Capture().Since(before);
        Assert.Equal(10, s.Count);
        Assert.Equal(5, s.P99Us);
        Assert.Equal(5, s.MaxUs);
    }

    [Fact]
    public void Empty_is_zero() => Assert.Equal(LatencyStats.Empty, new LatencyTracker().GetStats());
}

public class DeviceRegistryTests
{
    private static DeviceInfo Mouse(string id = "m1") => new(id, DeviceKind.Mouse, "Mouse", 0x046D, 0xC539, "test");

    [Fact]
    public void Connect_disconnect_reconnect()
    {
        var r = new DeviceRegistry();
        var changes = new List<DeviceChange>();
        r.Changed += (_, c) => changes.Add(c);
        r.Connect(Mouse());
        r.Connect(Mouse()); // duplicate ignored
        r.Touch("m1", Stopwatch.GetTimestamp());
        r.Disconnect("m1");
        r.Disconnect("m1"); // duplicate ignored
        r.Connect(Mouse());
        Assert.Equal(new[] { DeviceChange.Connected, DeviceChange.Disconnected, DeviceChange.Reconnected }, changes);
        var s = r.Snapshot().Single();
        Assert.True(s.Connected);
        Assert.Equal(2, s.ConnectCount);
        Assert.Equal(1, s.EventCount); // counters survive reconnect
        Assert.NotNull(s.SinceLastEvent);
    }

    [Fact]
    public void Touch_unknown_device_is_ignored()
    {
        var r = new DeviceRegistry();
        r.Touch("nope", 1);
        Assert.Empty(r.Snapshot());
    }

    [Fact]
    public void Ids_are_case_insensitive()
    {
        var r = new DeviceRegistry();
        r.Connect(Mouse(@"\\?\HID#VID_046D"));
        r.Disconnect(@"\\?\hid#vid_046d");
        Assert.Equal(0, r.ConnectedCount);
    }
}

/// <summary>Test-only source that lets tests push events; production uses RawInputSource/XInputSource.</summary>
internal sealed class ScriptedSource(string name = "scripted") : IInputSource
{
    public IInputSink? Sink;
    public bool Stopped;
    public bool FailOnStart;
    public string Name => name;
    public void Start(IInputSink sink) { if (FailOnStart) throw new InvalidOperationException("boom"); Sink = sink; }
    public void Stop() => Stopped = true;
    public void Dispose() { }
}

public class InputPipelineTests
{
    private sealed class Counter : IInputStage
    {
        public int Count;
        public bool Process(ref InputEvent e) { Count++; return true; }
    }

    private sealed class DropOdd : IInputStage
    {
        public bool Process(ref InputEvent e) => e.Code % 2 == 0;
    }

    private sealed class Thrower : IInputStage
    {
        public bool Process(ref InputEvent e) => throw new InvalidOperationException();
    }

    private static InputEvent Ev(int code) => new(InputEventKind.KeyDown, "k", code, 0, 0, 0, Stopwatch.GetTimestamp());

    private static void WaitFor(Func<bool> cond)
    {
        var sw = Stopwatch.StartNew();
        while (!cond()) { if (sw.ElapsedMilliseconds > 5000) throw new TimeoutException(); Thread.Sleep(1); }
    }

    [Fact]
    public void Stages_run_in_order_and_can_filter()
    {
        using var p = new InputPipeline(64);
        var after = new Counter();
        p.AddStage(new DropOdd());
        p.AddStage(after);
        p.Start();
        for (int i = 0; i < 10; i++) Assert.True(p.Post(Ev(i)));
        WaitFor(() => p.Processed == 10);
        Assert.Equal(5, after.Count);
        Assert.Equal(5, p.Filtered);
        Assert.Equal(10, p.Latency.GetStats().Count);
    }

    [Fact]
    public void Throwing_stage_is_isolated()
    {
        using var p = new InputPipeline(64);
        var after = new Counter();
        int failures = 0;
        p.StageFailed += (_, _) => Interlocked.Increment(ref failures);
        p.AddStage(new Thrower());
        p.AddStage(after);
        p.Start();
        p.Post(Ev(1));
        WaitFor(() => p.Processed == 1);
        Assert.Equal(1, after.Count);
        Assert.Equal(1, failures);
        Assert.Equal(1, p.StageErrors);
    }

    [Fact]
    public void Full_queue_counts_drops()
    {
        using var p = new InputPipeline(4); // not started: nothing drains
        for (int i = 0; i < 6; i++) p.Post(Ev(i));
        Assert.Equal(2, p.Dropped);
    }

    [Fact]
    public void Wakes_up_after_idle()
    {
        using var p = new InputPipeline(64) { SpinIterations = 1 };
        p.Start();
        Thread.Sleep(200); // let consumer block
        p.Post(Ev(0));
        WaitFor(() => p.Processed == 1);
        Assert.True(p.Latency.GetStats().MaxUs < 50_000, "blocked consumer must be woken by Post, not by the 50 ms timeout");
    }
}

public class InputEngineTests
{
    private static ModuleHost Host(out AppPaths paths, out MemoryLogSink log)
    {
        paths = new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-ut-" + Guid.NewGuid()));
        paths.EnsureCreated();
        var logger = new ZeusLogger();
        log = new MemoryLogSink();
        logger.AddSink(log);
        return new ModuleHost(logger, new EventBus(), paths);
    }

    [Fact]
    public async Task Engine_routes_events_and_devices()
    {
        var src = new ScriptedSource();
        using var engine = new InputEngine(() => [src]);
        var host = Host(out _, out _);
        host.Register(engine);
        await host.StartAllAsync();
        Assert.Equal(ModuleState.Running, host.GetState(InputEngine.ModuleId));

        src.Sink!.OnDeviceChanged(new DeviceInfo("k1", DeviceKind.Keyboard, "KB", 0, 0, "scripted"), true);
        src.Sink.Post(new InputEvent(InputEventKind.KeyDown, "k1", 0x41, 0, 0, 0, Stopwatch.GetTimestamp()));
        var sw = Stopwatch.StartNew();
        while (engine.Pipeline.Processed < 1 && sw.ElapsedMilliseconds < 5000) Thread.Sleep(1);

        Assert.Equal(1, engine.Pipeline.Processed);
        Assert.Equal(1, engine.Devices.Snapshot().Single().EventCount);
        await host.StopAllAsync();
        Assert.True(src.Stopped);
    }

    [Fact]
    public async Task One_failing_source_does_not_stop_the_others()
    {
        var bad = new ScriptedSource("bad") { FailOnStart = true };
        var good = new ScriptedSource("good");
        using var engine = new InputEngine(() => [bad, good]);
        var host = Host(out _, out var log);
        host.Register(engine);
        await host.StartAllAsync();
        Assert.Equal(ModuleState.Running, host.GetState(InputEngine.ModuleId));
        Assert.Equal(new[] { "good" }, engine.ActiveSources);
        Assert.Contains(log.Snapshot(), e => e.Message.Contains("'bad' failed"));
    }

    [Fact]
    public async Task All_sources_failing_faults_the_module()
    {
        using var engine = new InputEngine(() => [new ScriptedSource { FailOnStart = true }]);
        var host = Host(out _, out _);
        host.Register(engine);
        await host.StartAllAsync();
        Assert.Equal(ModuleState.Faulted, host.GetState(InputEngine.ModuleId));
    }

    [Fact]
    public async Task Key_contents_are_not_logged()
    {
        var src = new ScriptedSource();
        using var engine = new InputEngine(() => [src]);
        var host = Host(out _, out var log);
        host.Register(engine);
        await host.StartAllAsync();
        src.Sink!.OnDeviceChanged(new DeviceInfo("k1", DeviceKind.Keyboard, "KB", 0, 0, "scripted"), true);
        for (int i = 0; i < 20; i++) src.Sink.Post(new InputEvent(InputEventKind.KeyDown, "k1", 0x41 + i, 0, 0, 0, Stopwatch.GetTimestamp()));
        await host.StopAllAsync();
        Assert.DoesNotContain(log.Snapshot(), e => e.Message.Contains("0x41") || e.Message.Contains("KeyDown"));
    }
}

public class DeviceManagerTests
{
    [Fact]
    public async Task Disabled_device_is_filtered_and_preferences_persist()
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-ut-" + Guid.NewGuid()));
        paths.EnsureCreated();
        var src = new ScriptedSource();
        using var engine = new InputEngine(() => [src]);
        var dm = new DeviceManager(engine);
        var host = new ModuleHost(new ZeusLogger(), new EventBus(), paths);
        host.Register(engine);
        host.Register(dm);
        await host.StartAllAsync();

        var counter = new CountingStage();
        engine.Pipeline.AddStage(counter);
        dm.SetEnabled("m2", false);
        dm.SetAlias("m1", "  Meu mouse  ");
        src.Sink!.Post(new InputEvent(InputEventKind.MouseMove, "m1", 0, 1, 1, 0, Stopwatch.GetTimestamp()));
        src.Sink.Post(new InputEvent(InputEventKind.MouseMove, "m2", 0, 1, 1, 0, Stopwatch.GetTimestamp()));
        var sw = Stopwatch.StartNew();
        while (engine.Pipeline.Processed < 2 && sw.ElapsedMilliseconds < 5000) Thread.Sleep(1);
        Assert.Equal(1, counter.Count);
        await host.StopAllAsync();

        // reload from disk
        using var engine2 = new InputEngine(() => [new ScriptedSource()]);
        var dm2 = new DeviceManager(engine2);
        var host2 = new ModuleHost(new ZeusLogger(), new EventBus(), paths);
        host2.Register(engine2);
        host2.Register(dm2);
        await host2.StartAllAsync();
        Assert.False(dm2.IsEnabled("M2"));
        Assert.Equal("Meu mouse", dm2.DisplayNameFor(new DeviceInfo("m1", DeviceKind.Mouse, "Mouse", 0, 0, "t")));
        await host2.StopAllAsync();
    }

    private sealed class CountingStage : IInputStage
    {
        public int Count;
        public bool Process(ref InputEvent e) { Count++; return true; }
    }
}
