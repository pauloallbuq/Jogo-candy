namespace Zeus.Core.Logging;

/// <summary>Bounded in-memory ring buffer used by the UI (Logs page, Dashboard "últimas atividades").</summary>
public sealed class MemoryLogSink : ILogSink
{
    private readonly LogEntry[] _buffer;
    private int _next;
    private int _count;
    private readonly object _gate = new();

    public event Action<LogEntry>? EntryWritten;

    public MemoryLogSink(int capacity = 2000)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _buffer = new LogEntry[capacity];
    }

    public int Capacity => _buffer.Length;

    public void Write(in LogEntry entry)
    {
        lock (_gate)
        {
            _buffer[_next] = entry;
            _next = (_next + 1) % _buffer.Length;
            if (_count < _buffer.Length) _count++;
        }
        EntryWritten?.Invoke(entry);
    }

    /// <summary>Returns entries oldest → newest.</summary>
    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_gate)
        {
            var result = new LogEntry[_count];
            int start = (_next - _count + _buffer.Length) % _buffer.Length;
            for (int i = 0; i < _count; i++) result[i] = _buffer[(start + i) % _buffer.Length];
            return result;
        }
    }
}
