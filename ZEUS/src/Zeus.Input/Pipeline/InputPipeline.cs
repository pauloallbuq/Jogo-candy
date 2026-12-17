using System.Diagnostics;

namespace Zeus.Input.Pipeline;

/// <summary>A processing step. Return false to drop the event. Runs on the pipeline thread only.</summary>
public interface IInputStage
{
    bool Process(ref InputEvent e);
}

/// <summary>
/// Producers (capture threads) post into a lock-free queue; one dedicated high-priority thread runs the stages
/// in order and records internal latency (capture → all stages done) for every event.
/// The consumer spins briefly before blocking, trading a little CPU for latency.
/// </summary>
public sealed class InputPipeline : IDisposable
{
    private readonly MpscQueue<InputEvent> _queue;
    private readonly ManualResetEventSlim _signal = new(false);
    private volatile IInputStage[] _stages = [];
    private readonly object _stageGate = new();
    private Thread? _thread;
    private volatile bool _running;
    private int _waiting;
    private long _processed, _dropped, _stageErrors, _filtered;

    public LatencyTracker Latency { get; } = new();
    public long Processed => Interlocked.Read(ref _processed);
    public long Dropped => Interlocked.Read(ref _dropped);
    public long Filtered => Interlocked.Read(ref _filtered);
    public long StageErrors => Interlocked.Read(ref _stageErrors);
    public int QueueDepth => _queue.ApproximateCount;
    public bool IsRunning => _running;

    /// <summary>Raised on the pipeline thread when a stage throws. The event continues to the next stage.</summary>
    public event Action<IInputStage, Exception>? StageFailed;

    /// <summary>Spin iterations before blocking when the queue is empty.</summary>
    public int SpinIterations { get; init; } = 200;

    public InputPipeline(int capacity = 8192) => _queue = new MpscQueue<InputEvent>(capacity);

    public void AddStage(IInputStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        lock (_stageGate) _stages = [.. _stages, stage];
    }

    public void RemoveStage(IInputStage stage)
    {
        lock (_stageGate) _stages = _stages.Where(s => !ReferenceEquals(s, stage)).ToArray();
    }

    public bool Post(in InputEvent e)
    {
        if (!_queue.TryEnqueue(e)) { Interlocked.Increment(ref _dropped); return false; }
        Interlocked.MemoryBarrier();
        if (Volatile.Read(ref _waiting) == 1) _signal.Set();
        return true;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _thread = new Thread(Run) { IsBackground = true, Name = "ZEUS.InputPipeline", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _signal.Set();
        _thread?.Join(2000);
        _thread = null;
    }

    private void Run()
    {
        var spinner = new SpinWait();
        while (_running)
        {
            if (_queue.TryDequeue(out var e))
            {
                Handle(ref e);
                spinner.Reset();
                continue;
            }
            if (spinner.Count < SpinIterations) { spinner.SpinOnce(sleep1Threshold: -1); continue; }

            _signal.Reset();
            Interlocked.Exchange(ref _waiting, 1);
            if (_queue.TryDequeue(out e))
            {
                Interlocked.Exchange(ref _waiting, 0);
                Handle(ref e);
                continue;
            }
            _signal.Wait(50);
            Interlocked.Exchange(ref _waiting, 0);
            spinner.Reset();
        }
        // drain what is left so counters stay consistent
        while (_queue.TryDequeue(out var rest)) Handle(ref rest);
    }

    private void Handle(ref InputEvent e)
    {
        var stages = _stages;
        bool keep = true;
        for (int i = 0; i < stages.Length && keep; i++)
        {
            try { keep = stages[i].Process(ref e); }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _stageErrors);
                StageFailed?.Invoke(stages[i], ex);
            }
        }
        if (!keep) Interlocked.Increment(ref _filtered);
        Latency.RecordTicks(Stopwatch.GetTimestamp() - e.Timestamp);
        Interlocked.Increment(ref _processed);
    }

    public void Dispose()
    {
        Stop();
        _signal.Dispose();
    }
}
