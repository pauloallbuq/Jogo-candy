using System.Collections.Concurrent;

namespace Zeus.Core.Events;

/// <summary>
/// Synchronous, thread-safe, typed publish/subscribe bus for inter-module communication.
/// Handlers run on the publisher's thread; a throwing handler is reported via <see cref="HandlerFailed"/>
/// and does not prevent other handlers from running. Not intended for the per-input hot path
/// (Input Engine uses its own lock-free pipeline).
/// </summary>
public sealed class EventBus
{
    private readonly ConcurrentDictionary<Type, ImmutableHandlers> _handlers = new();

    public event Action<Type, Exception>? HandlerFailed;

    public IDisposable Subscribe<T>(Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Action<object> wrapped = o => handler((T)o);
        _handlers.AddOrUpdate(typeof(T), _ => new ImmutableHandlers([wrapped]), (_, h) => h.Add(wrapped));
        return new Subscription(() => _handlers.AddOrUpdate(typeof(T), _ => ImmutableHandlers.Empty, (_, h) => h.Remove(wrapped)));
    }

    public void Publish<T>(T message) where T : notnull
    {
        if (!_handlers.TryGetValue(typeof(T), out var hs)) return;
        foreach (var h in hs.Items)
        {
            try { h(message); }
            catch (Exception ex) { HandlerFailed?.Invoke(typeof(T), ex); }
        }
    }

    private sealed record ImmutableHandlers(Action<object>[] Items)
    {
        public static readonly ImmutableHandlers Empty = new(Array.Empty<Action<object>>());
        public ImmutableHandlers Add(Action<object> a) => new([.. Items, a]);
        public ImmutableHandlers Remove(Action<object> a) => new(Items.Where(x => x != a).ToArray());
    }

    private sealed class Subscription(Action dispose) : IDisposable
    {
        private Action? _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
