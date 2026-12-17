using Zeus.Core.Modules;

namespace Zeus.Desktop.Services;

/// <summary>
/// Placeholder registration for an engine scheduled in a later phase. It does NOT simulate the engine:
/// starting it reports NotImplemented so the Dashboard shows the true status.
/// Each one is replaced by the real module when its phase is delivered.
/// </summary>
public sealed class PlannedModule(string id, string name, int phase, params string[] dependsOn) : IZeusModule
{
    public string Id => id;
    public string DisplayName => name;
    public int Phase => phase;
    public IReadOnlyList<string> DependsOn => dependsOn;
    public Task StartAsync(ModuleContext context, CancellationToken ct) => throw new NotImplementedException($"Fase {phase}");
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
