using System.Collections.Concurrent;
using System.Diagnostics;

namespace Zeus.Input.Devices;

public enum DeviceChange { Connected, Reconnected, Disconnected }

public sealed record DeviceSnapshot(
    DeviceInfo Info, bool Connected, long EventCount, int ConnectCount,
    DateTimeOffset FirstSeen, DateTimeOffset LastChange, TimeSpan? SinceLastEvent);

/// <summary>
/// Source of truth for devices seen this session. A device that disconnects and comes back with the same Id
/// is reported as <see cref="DeviceChange.Reconnected"/> and keeps its counters.
/// <see cref="Touch"/> is called on the capture hot path and is lock-free.
/// </summary>
public sealed class DeviceRegistry
{
    private sealed class Entry(DeviceInfo info)
    {
        public DeviceInfo Info = info;
        public volatile bool Connected;
        public long EventCount;
        public long LastEventTicks;
        public int ConnectCount;
        public DateTimeOffset FirstSeen = DateTimeOffset.Now;
        public DateTimeOffset LastChange = DateTimeOffset.Now;
    }

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _changeGate = new();

    /// <summary>Raised outside of any lock, on the thread that reported the change.</summary>
    public event Action<DeviceInfo, DeviceChange>? Changed;

    public void Connect(DeviceInfo info)
    {
        DeviceChange change;
        lock (_changeGate)
        {
            if (_entries.TryGetValue(info.Id, out var e))
            {
                if (e.Connected) return; // duplicate notification
                e.Info = info;
                e.Connected = true;
                e.ConnectCount++;
                e.LastChange = DateTimeOffset.Now;
                change = DeviceChange.Reconnected;
            }
            else
            {
                _entries[info.Id] = new Entry(info) { Connected = true, ConnectCount = 1 };
                change = DeviceChange.Connected;
            }
        }
        Changed?.Invoke(info, change);
    }

    public void Disconnect(string id)
    {
        DeviceInfo info;
        lock (_changeGate)
        {
            if (!_entries.TryGetValue(id, out var e) || !e.Connected) return;
            e.Connected = false;
            e.LastChange = DateTimeOffset.Now;
            info = e.Info;
        }
        Changed?.Invoke(info, DeviceChange.Disconnected);
    }

    /// <summary>Counts an event for a device. Unknown ids are ignored (no allocation).</summary>
    public void Touch(string id, long timestamp)
    {
        if (_entries.TryGetValue(id, out var e))
        {
            Interlocked.Increment(ref e.EventCount);
            Volatile.Write(ref e.LastEventTicks, timestamp);
        }
    }

    public bool IsConnected(string id) => _entries.TryGetValue(id, out var e) && e.Connected;

    public int ConnectedCount => _entries.Values.Count(e => e.Connected);

    public IReadOnlyList<DeviceSnapshot> Snapshot()
    {
        long now = Stopwatch.GetTimestamp();
        return _entries.Values
            .Select(e =>
            {
                long last = Volatile.Read(ref e.LastEventTicks);
                return new DeviceSnapshot(e.Info, e.Connected, Interlocked.Read(ref e.EventCount), e.ConnectCount,
                    e.FirstSeen, e.LastChange, last == 0 ? null : Stopwatch.GetElapsedTime(last, now));
            })
            .OrderBy(s => s.Info.Kind).ThenBy(s => s.Info.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
