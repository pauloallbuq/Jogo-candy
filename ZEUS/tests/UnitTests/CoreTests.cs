using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Metrics;
using Zeus.Core.Modules;

namespace Zeus.UnitTests;

public class LoggingTests
{
    [Fact]
    public void MemorySink_keeps_last_N_in_order()
    {
        var sink = new MemoryLogSink(3);
        var log = new ZeusLogger();
        log.AddSink(sink);
        for (int i = 0; i < 5; i++) log.Log(LogLevel.Info, "t", $"m{i}");
        Assert.Equal(new[] { "m2", "m3", "m4" }, sink.Snapshot().Select(e => e.Message));
    }

    [Fact]
    public void Logger_respects_minimum_level()
    {
        var sink = new MemoryLogSink();
        var log = new ZeusLogger { MinimumLevel = LogLevel.Warning };
        log.AddSink(sink);
        log.For("x").Info("ignored");
        log.For("x").Error("kept");
        Assert.Single(sink.Snapshot());
    }

    private sealed class ThrowingSink : ILogSink { public void Write(in LogEntry e) => throw new IOException(); }

    [Fact]
    public void Failing_sink_does_not_break_caller_or_other_sinks()
    {
        var mem = new MemoryLogSink();
        var log = new ZeusLogger();
        log.AddSink(new ThrowingSink());
        log.AddSink(mem);
        log.For("x").Info("hello");
        Assert.Single(mem.Snapshot());
    }
}

public class EventBusTests
{
    private sealed record Ping(int N);

    [Fact]
    public void Publish_reaches_subscribers_and_unsubscribe_works()
    {
        var bus = new EventBus();
        int sum = 0;
        var sub = bus.Subscribe<Ping>(p => sum += p.N);
        bus.Publish(new Ping(2));
        sub.Dispose();
        bus.Publish(new Ping(5));
        Assert.Equal(2, sum);
    }

    [Fact]
    public void Throwing_handler_is_reported_and_isolated()
    {
        var bus = new EventBus();
        Exception? reported = null;
        bus.HandlerFailed += (_, ex) => reported = ex;
        bool secondRan = false;
        bus.Subscribe<Ping>(_ => throw new InvalidOperationException("boom"));
        bus.Subscribe<Ping>(_ => secondRan = true);
        bus.Publish(new Ping(1));
        Assert.True(secondRan);
        Assert.IsType<InvalidOperationException>(reported);
    }
}

public class ModuleHostTests
{
    private sealed class TestModule(string id, params string[] deps) : IZeusModule
    {
        public string Id => id;
        public string DisplayName => id;
        public IReadOnlyList<string> DependsOn => deps;
        public Func<Task>? OnStart;
        public List<string>? Journal;
        public Task StartAsync(ModuleContext c, CancellationToken ct) { Journal?.Add("start:" + id); return OnStart?.Invoke() ?? Task.CompletedTask; }
        public Task StopAsync(CancellationToken ct) { Journal?.Add("stop:" + id); return Task.CompletedTask; }
    }

    private static ModuleHost NewHost(out EventBus bus)
    {
        bus = new EventBus();
        return new ModuleHost(new ZeusLogger(), bus, new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-test-" + Guid.NewGuid())));
    }

    [Fact]
    public async Task Starts_in_dependency_order_and_stops_in_reverse()
    {
        var host = NewHost(out _);
        var journal = new List<string>();
        host.Register(new TestModule("c", "b") { Journal = journal });
        host.Register(new TestModule("a") { Journal = journal });
        host.Register(new TestModule("b", "a") { Journal = journal });
        await host.StartAllAsync();
        await host.StopAllAsync();
        Assert.Equal(new[] { "start:a", "start:b", "start:c", "stop:c", "stop:b", "stop:a" }, journal);
    }

    [Fact]
    public void Cycle_is_detected()
    {
        var host = NewHost(out _);
        host.Register(new TestModule("a", "b"));
        host.Register(new TestModule("b", "a"));
        Assert.Throws<InvalidOperationException>(() => host.ResolveOrder());
    }

    [Fact]
    public void Unknown_dependency_is_detected()
    {
        var host = NewHost(out _);
        host.Register(new TestModule("a", "missing"));
        Assert.Throws<InvalidOperationException>(() => host.ResolveOrder());
    }

    [Fact]
    public async Task Faulted_module_skips_dependents_but_not_others()
    {
        var host = NewHost(out var bus);
        var changes = new List<ModuleStateChanged>();
        bus.Subscribe<ModuleStateChanged>(changes.Add);
        host.Register(new TestModule("bad") { OnStart = () => throw new InvalidOperationException("driver missing") });
        host.Register(new TestModule("dependent", "bad"));
        host.Register(new TestModule("independent"));
        await host.StartAllAsync();
        Assert.Equal(ModuleState.Faulted, host.GetState("bad"));
        Assert.Equal(ModuleState.Faulted, host.GetState("dependent"));
        Assert.Equal(ModuleState.Running, host.GetState("independent"));
        Assert.Contains(changes, c => c.ModuleId == "bad" && c.Error == "driver missing");
    }

    [Fact]
    public async Task NotImplemented_is_reported_honestly()
    {
        var host = NewHost(out _);
        host.Register(new TestModule("future") { OnStart = () => throw new NotImplementedException("Fase 7") });
        await host.StartAllAsync();
        var s = host.GetStatuses().Single();
        Assert.Equal(ModuleState.NotImplemented, s.State);
        Assert.Equal("Fase 7", s.LastError);
    }

    [Fact]
    public void Duplicate_registration_throws()
    {
        var host = NewHost(out _);
        host.Register(new TestModule("a"));
        Assert.Throws<InvalidOperationException>(() => host.Register(new TestModule("a")));
    }
}

public class ConfigurationTests
{
    private static string TempDir() => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zeus-test-" + Guid.NewGuid())).FullName;

    [Fact]
    public void Settings_roundtrip()
    {
        var paths = new AppPaths(TempDir());
        paths.EnsureCreated();
        new SettingsStore(paths).Update(s => { s.Language = AppLanguage.English; s.Theme = AppTheme.Light; });
        var reloaded = new SettingsStore(paths).Current;
        Assert.Equal(AppLanguage.English, reloaded.Language);
        Assert.Equal(AppTheme.Light, reloaded.Theme);
    }

    [Fact]
    public void Corrupt_file_falls_back_to_backup()
    {
        var file = Path.Combine(TempDir(), "s.json");
        JsonFileStore.Save(file, new ZeusSettings { StartMinimized = true });
        JsonFileStore.Save(file, new ZeusSettings { StartMinimized = false }); // creates .bak with "true"
        File.WriteAllText(file, "{ not json");
        var loaded = JsonFileStore.Load<ZeusSettings>(file);
        Assert.NotNull(loaded);
        Assert.True(loaded!.StartMinimized);
    }

    [Fact]
    public void Missing_file_returns_null()
    {
        Assert.Null(JsonFileStore.Load<ZeusSettings>(Path.Combine(TempDir(), "none.json")));
    }
}

public class MetricsTests
{
    [Fact]
    public void Sample_returns_plausible_values()
    {
        var m = new ProcessMetrics();
        var end = DateTime.UtcNow.AddMilliseconds(100);
        double x = 0; while (DateTime.UtcNow < end) x += Math.Sqrt(x + 1); // burn some CPU
        var s = m.Sample();
        Assert.InRange(s.CpuPercent, 0, 100);
        Assert.True(s.WorkingSetBytes > 0);
        Assert.True(s.ThreadCount > 0);
    }
}
