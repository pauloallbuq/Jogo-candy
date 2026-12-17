namespace Zeus.Core.Logging;

public enum LogLevel { Trace, Debug, Info, Warning, Error, Critical }

public readonly record struct LogEntry(DateTimeOffset Timestamp, LogLevel Level, string Source, string Message, string? Exception)
{
    public override string ToString() =>
        $"{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level,-8}] {Source}: {Message}{(Exception is null ? "" : Environment.NewLine + Exception)}";
}
