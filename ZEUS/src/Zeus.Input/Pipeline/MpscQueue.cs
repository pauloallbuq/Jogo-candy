using System.Runtime.InteropServices;

namespace Zeus.Input.Pipeline;

/// <summary>Producer/consumer positions on separate cache lines (explicit layout cannot be nested in a generic type).</summary>
[StructLayout(LayoutKind.Explicit, Size = 192)]
internal struct QueueIndices
{
    [FieldOffset(64)] public long Enqueue;
    [FieldOffset(128)] public long Dequeue;
}

/// <summary>
/// Bounded lock-free queue (Vyukov sequence-cell algorithm): many producers, ONE consumer.
/// No allocation after construction. Capacity is rounded up to a power of two.
/// </summary>
public sealed class MpscQueue<T> where T : struct
{
    private struct Cell { public long Sequence; public T Value; }

    private readonly Cell[] _cells;
    private readonly long _mask;
    private QueueIndices _idx;

    public MpscQueue(int capacity)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        int size = 1;
        while (size < capacity) size <<= 1;
        _cells = new Cell[size];
        for (int i = 0; i < size; i++) _cells[i].Sequence = i;
        _mask = size - 1;
    }

    public int Capacity => _cells.Length;

    public int ApproximateCount => (int)Math.Max(0, Volatile.Read(ref _idx.Enqueue) - Volatile.Read(ref _idx.Dequeue));

    public bool TryEnqueue(in T value)
    {
        long pos = Volatile.Read(ref _idx.Enqueue);
        while (true)
        {
            ref Cell cell = ref _cells[pos & _mask];
            long seq = Volatile.Read(ref cell.Sequence);
            long dif = seq - pos;
            if (dif == 0)
            {
                if (Interlocked.CompareExchange(ref _idx.Enqueue, pos + 1, pos) == pos)
                {
                    cell.Value = value;
                    Volatile.Write(ref cell.Sequence, pos + 1);
                    return true;
                }
            }
            else if (dif < 0)
            {
                return false; // full
            }
            pos = Volatile.Read(ref _idx.Enqueue);
        }
    }

    /// <summary>Single consumer only.</summary>
    public bool TryDequeue(out T value)
    {
        long pos = _idx.Dequeue;
        ref Cell cell = ref _cells[pos & _mask];
        long seq = Volatile.Read(ref cell.Sequence);
        if (seq == pos + 1)
        {
            value = cell.Value;
            cell.Value = default;
            Volatile.Write(ref cell.Sequence, pos + _mask + 1);
            Volatile.Write(ref _idx.Dequeue, pos + 1);
            return true;
        }
        value = default;
        return false;
    }
}
