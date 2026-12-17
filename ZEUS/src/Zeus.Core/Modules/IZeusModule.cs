namespace Zeus.Core.Modules;

public enum ModuleState { Registered, Starting, Running, Stopping, Stopped, Faulted, NotImplemented }

/// <summary>Contract every ZEUS engine implements to be hosted by <see cref="ModuleHost"/>.</summary>
public interface IZeusModule
{
    /// <summary>Stable identifier, e.g. "zeus.input".</summary>
    string Id { get; }
    string DisplayName { get; }
    /// <summary>Ids of modules that must be running before this one starts.</summary>
    IReadOnlyList<string> DependsOn { get; }
    Task StartAsync(ModuleContext context, CancellationToken ct);
    Task StopAsync(CancellationToken ct);
}
