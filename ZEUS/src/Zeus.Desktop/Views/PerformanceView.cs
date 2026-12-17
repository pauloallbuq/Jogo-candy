using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Zeus.Core.Metrics;

namespace Zeus.Desktop.Views;

/// <summary>Live process metrics (real values from the OS/runtime).</summary>
public sealed class PerformanceView : StackPanel
{
    private readonly ProcessMetrics _metrics = new();
    private readonly TextBlock _body = new() { FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 14 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public PerformanceView()
    {
        Children.Add(new TextBlock { Text = "Performance", Style = (Style)Application.Current.FindResource("H1") });
        var card = new Border { Style = (Style)Application.Current.FindResource("Card"), Child = _body, HorizontalAlignment = HorizontalAlignment.Left };
        _body.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        Children.Add(card);
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private void Refresh()
    {
        var s = _metrics.Sample();
        _body.Text =
            $"CPU (processo)     {s.CpuPercent,8:F2} %\n" +
            $"Working set        {s.WorkingSetBytes / 1048576.0,8:F1} MB\n" +
            $"Heap gerenciado    {s.ManagedHeapBytes / 1048576.0,8:F1} MB\n" +
            $"Threads            {s.ThreadCount,8}\n" +
            $"GC gen0/1/2        {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}\n" +
            $"Núcleos lógicos    {Environment.ProcessorCount,8}\n" +
            $"Runtime            {Environment.Version}";
    }
}
