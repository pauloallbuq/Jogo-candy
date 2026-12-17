using Zeus.Core.Events;
using Zeus.Core.Logging;

namespace Zeus.Core.Modules;

public sealed record ModuleStatus(string Id, string DisplayName, ModuleState State, string? LastError);

public sealed record ModuleStateChanged(string ModuleId, ModuleState OldState, ModuleState NewState, string? Error);

/// <summary>
/// Starts modules in dependency order, isolates failures (a faulted module does not stop others
/// unless they depend on it) and stops modules in reverse order.
/// </summary>
public sealed class ModuleHost
{
    private sealed class Entry
    {
        public required IZeusModule Module;
        public ModuleState State = ModuleState.Registered;
        public string? LastError;
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly List<string> _startOrder = new();
    private readonly object _gate = new();
    private readonly ZeusLogger _logger;
    private readonly EventBus _events;
    private readonly Configuration.AppPaths _paths;

    public ModuleHost(ZeusLogger logger, EventBus events, Configuration.AppPaths paths)
    {
        _logger = logger; _events = events; _paths = paths;
    }

    public void Register(IZeusModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        lock (_gate)
        {
            if (_entries.ContainsKey(module.Id))
                throw new InvalidOperationException($"Module '{module.Id}' already registered.");
            _entries[module.Id] = new Entry { Module = module };
        }
    }

    public IReadOnlyList<ModuleStatus> GetStatuses()
    {
        lock (_gate)
            return _entries.Values.Select(e => new ModuleStatus(e.Module.Id, e.Module.DisplayName, e.State, e.LastError)).ToList();
    }

    public ModuleState GetState(string id)
    {
        lock (_gate) return _entries.TryGetValue(id, out var e) ? e.State : throw new KeyNotFoundException(id);
    }

    /// <summary>Topological order; throws on missing dependency or cycle.</summary>
    public IReadOnlyList<string> ResolveOrder()
    {
        lock (_gate)
        {
            var order = new List<string>();
            var mark = new Dictionary<string, int>(); // 1 = visiting, 2 = done
            void Visit(string id, string? from)
            {
                if (!_entries.TryGetValue(id, out var e))
                    throw new InvalidOperationException($"Module '{from}' depends on unknown module '{id}'.");
                if (mark.TryGetValue(id, out var m))
                {
                    if (m == 1) throw new InvalidOperationException($"Dependency cycle detected at '{id}'.");
                    return;
                }
                mark[id] = 1;
                foreach (var d in e.Module.DependsOn) Visit(d, id);
                mark[id] = 2;
                order.Add(id);
            }
            foreach (var id in _entries.Keys.OrderBy(k => k, StringComparer.Ordinal)) Visit(id, null);
            return order;
        }
    }

    public async Task StartAllAsync(CancellationToken ct = default)
    {
        var order = ResolveOrder();
        lock (_gate) { _startOrder.Clear(); _startOrder.AddRange(order); }
        var ctx = new ModuleContext(_logger, _events, _paths, this);
        var log = _logger.For("ModuleHost");

        foreach (var id in order)
        {
            Entry e;
            lock (_gate) e = _entries[id];
            var failedDep = e.Module.DependsOn.FirstOrDefault(d => GetState(d) != ModuleState.Running);
            if (failedDep is not null)
            {
                SetState(e, ModuleState.Faulted, $"Dependency '{failedDep}' is not running.");
                log.Warn($"Skipping {id}: dependency {failedDep} not running.");
                continue;
            }
            SetState(e, ModuleState.Starting, null);
            try
            {
                await e.Module.StartAsync(ctx, ct).ConfigureAwait(false);
                SetState(e, ModuleState.Running, null);
                log.Info($"{e.Module.DisplayName} started.");
            }
            catch (NotImplementedException ex)
            {
                SetState(e, ModuleState.NotImplemented, ex.Message);
                log.Info($"{e.Module.DisplayName}: not implemented yet ({ex.Message}).");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                SetState(e, ModuleState.Faulted, ex.Message);
                log.Error($"{e.Module.DisplayName} failed to start.", ex);
            }
        }
    }

    public async Task StopAllAsync(CancellationToken ct = default)
    {
        List<string> order;
        lock (_gate) order = Enumerable.Reverse(_startOrder).ToList();
        var log = _logger.For("ModuleHost");
        foreach (var id in order)
        {
            Entry e;
            lock (_gate) e = _entries[id];
            if (e.State != ModuleState.Running) continue;
            SetState(e, ModuleState.Stopping, null);
            try
            {
                await e.Module.StopAsync(ct).ConfigureAwait(false);
                SetState(e, ModuleState.Stopped, null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                SetState(e, ModuleState.Faulted, ex.Message);
                log.Error($"{e.Module.DisplayName} failed to stop cleanly.", ex);
            }
        }
    }

    private void SetState(Entry e, ModuleState state, string? error)
    {
        ModuleState old;
        lock (_gate) { old = e.State; e.State = state; e.LastError = error; }
        _events.Publish(new ModuleStateChanged(e.Module.Id, old, state, error));
    }
}
