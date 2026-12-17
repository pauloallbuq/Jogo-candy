using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;

namespace Zeus.IntegrationTests;

public class CoreIntegrationTests
{
    private sealed class SlowModule : IZeusModule
    {
        public string Id => "slow";
        public string DisplayName => "Slow";
        public IReadOnlyList<string> DependsOn => [];
        public async Task StartAsync(ModuleContext c, CancellationToken ct) { await Task.Delay(20, ct); c.Logger.For(Id).Info("ready"); }
        public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task Host_logs_lifecycle_to_disk()
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-it-" + Guid.NewGuid()));
        paths.EnsureCreated();
        var logger = new ZeusLogger();
        var file = new FileLogSink(paths.Logs);
        logger.AddSink(file);
        var host = new ModuleHost(logger, new EventBus(), paths);
        host.Register(new SlowModule());

        await host.StartAllAsync();
        await host.StopAllAsync();
        await file.DisposeAsync();

        var text = await File.ReadAllTextAsync(file.CurrentFile);
        Assert.Contains("slow: ready", text);
        Assert.Contains("Slow started.", text);
    }
}
