namespace Zeus.Core.Logging;

/// <summary>Destination for log entries. Implementations must be thread-safe and must not throw.</summary>
public interface ILogSink
{
    void Write(in LogEntry entry);
}
