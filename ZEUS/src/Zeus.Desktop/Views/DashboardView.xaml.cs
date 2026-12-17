using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Zeus.Core.Logging;
using Zeus.Core.Metrics;
using Zeus.Core.Modules;

namespace Zeus.Desktop.Views;

public partial class DashboardView : UserControl
{
    private readonly ProcessMetrics _metrics = new();
    private Zeus.Input.Pipeline.LatencyTracker.Histogram? _lastHist;
    private long _lastProcessed;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public DashboardView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => { Refresh(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void Refresh()
    {
        var rt = App.Runtime;
        var s = _metrics.Sample();
        Cpu.Text = $"{s.CpuPercent:F1} %";
        Ram.Text = $"{s.WorkingSetBytes / 1024.0 / 1024.0:F0} MB";
        Profile.Text = rt.Settings.Current.ActiveProfileId ?? "—";
        // Latency over the last refresh interval, measured on real events. No events → no number.
        var input = rt.Input;
        var hist = input.Pipeline.Latency.Capture();
        var interval = _lastHist is null ? hist.ToStats() : hist.Since(_lastHist);
        _lastHist = hist;
        Latency.Text = interval.Count == 0 ? "—" : $"{interval.P50Us:F0} / {interval.P99Us:F0} µs";
        long processed = input.Pipeline.Processed;
        Rate.Text = $"{processed - _lastProcessed:N0}";
        _lastProcessed = processed;
        Devices.Text = input.Devices.ConnectedCount.ToString();

        var statuses = rt.Modules.GetStatuses();
        int running = statuses.Count(m => m.State == ModuleState.Running);
        int faulted = statuses.Count(m => m.State == ModuleState.Faulted);
        Overall.Text = faulted > 0 ? $"{faulted} com falha" : $"{running}/{statuses.Count} ativos";
        Overall.SetResourceReference(TextBlock.ForegroundProperty, faulted > 0 ? "Bad" : running == statuses.Count ? "Ok" : "Warn");

        ModuleList.Items.Clear();
        foreach (var m in statuses)
        {
            var row = new TextBlock { Margin = new Thickness(0, 2, 0, 2), FontSize = 13 };
            row.Text = $"{m.DisplayName,-30} {m.State}{(m.LastError is null ? "" : "  — " + m.LastError)}";
            row.SetResourceReference(TextBlock.ForegroundProperty, m.State switch
            {
                ModuleState.Running => "Ok",
                ModuleState.Faulted => "Bad",
                _ => "TextMuted",
            });
            ModuleList.Items.Add(row);
        }

        Activity.Items.Clear();
        foreach (var e in rt.MemoryLog.Snapshot().TakeLast(12).Reverse())
        {
            var t = new TextBlock { Text = $"{e.Timestamp:HH:mm:ss} {e.Level,-7} {e.Source}: {e.Message}" };
            t.SetResourceReference(TextBlock.ForegroundProperty, e.Level >= LogLevel.Error ? "Bad" : e.Level == LogLevel.Warning ? "Warn" : "TextMuted");
            Activity.Items.Add(t);
        }
    }
}
