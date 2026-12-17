using System.Text;
using System.Threading.Channels;

namespace Zeus.Core.Logging;

/// <summary>
/// Asynchronous file sink: callers only enqueue, a background task writes.
/// Rotates daily (zeus-yyyyMMdd.log) and keeps at most <see cref="RetainDays"/> files.
/// </summary>
public sealed class FileLogSink : ILogSink, IAsyncDisposable
{
    private readonly Channel<LogEntry> _channel = Channel.CreateBounded<LogEntry>(
        new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly string _directory;
    private readonly Task _writer;

    public int RetainDays { get; init; } = 14;

    public FileLogSink(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
        _writer = Task.Run(WriteLoopAsync);
    }

    public string CurrentFile => Path.Combine(_directory, $"zeus-{DateTime.Now:yyyyMMdd}.log");

    public void Write(in LogEntry entry) => _channel.Writer.TryWrite(entry);

    private async Task WriteLoopAsync()
    {
        CleanupOldFiles();
        var reader = _channel.Reader;
        while (await reader.WaitToReadAsync().ConfigureAwait(false))
        {
            var sb = new StringBuilder();
            while (reader.TryRead(out var e)) sb.AppendLine(e.ToString());
            try { await File.AppendAllTextAsync(CurrentFile, sb.ToString()).ConfigureAwait(false); }
            catch (IOException) { /* disk issue: drop batch rather than stall */ }
            catch (UnauthorizedAccessException) { }
        }
    }

    private void CleanupOldFiles()
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-RetainDays);
            foreach (var f in Directory.EnumerateFiles(_directory, "zeus-*.log"))
                if (File.GetLastWriteTime(f) < cutoff) File.Delete(f);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public async ValueTask DisposeAsync()
    {
        _channel.Writer.TryComplete();
        await _writer.ConfigureAwait(false);
    }
}
