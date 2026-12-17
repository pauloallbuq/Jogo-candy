namespace Zeus.Core.Logging;

/// <summary>
/// Central logger. Writing is non-blocking for callers: sinks decide how to persist.
/// A failing sink never propagates its exception to the caller (logging must not crash the input pipeline).
/// </summary>
public sealed class ZeusLogger
{
    private readonly List<ILogSink> _sinks = new();
    private readonly object _gate = new();

    public LogLevel MinimumLevel { get; set; } = LogLevel.Info;

    public void AddSink(ILogSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        lock (_gate) _sinks.Add(sink);
    }

    public SourceLogger For(string source) => new(this, source);

    public void Log(LogLevel level, string source, string message, Exception? ex = null)
    {
        if (level < MinimumLevel) return;
        var entry = new LogEntry(DateTimeOffset.Now, level, source, message, ex?.ToString());
        ILogSink[] sinks;
        lock (_gate) sinks = _sinks.ToArray();
        foreach (var s in sinks)
        {
            try { s.Write(entry); }
            catch { /* a broken sink must not break the caller */ }
        }
    }
}

/// <summary>Logger bound to a source name. A default instance (module not started) discards messages.</summary>
public readonly struct SourceLogger
{
    private readonly ZeusLogger _logger;
    public string Source { get; }

    internal SourceLogger(ZeusLogger logger, string source) { _logger = logger; Source = source; }

    public void Debug(string m) => _logger?.Log(LogLevel.Debug, Source, m);
    public void Info(string m) => _logger?.Log(LogLevel.Info, Source, m);
    public void Warn(string m, Exception? ex = null) => _logger?.Log(LogLevel.Warning, Source, m, ex);
    public void Error(string m, Exception? ex = null) => _logger?.Log(LogLevel.Error, Source, m, ex);
}
