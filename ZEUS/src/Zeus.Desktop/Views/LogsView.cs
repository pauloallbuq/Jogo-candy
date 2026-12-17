using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Zeus.Core.Logging;

namespace Zeus.Desktop.Views;

public sealed class LogsView : DockPanel
{
    private readonly TextBox _box = new()
    {
        IsReadOnly = true, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        BorderThickness = new Thickness(1), Padding = new Thickness(8),
    };

    public LogsView()
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock { Text = "Logs", Style = (Style)Application.Current.FindResource("H1") });
        var export = new Button { Content = "Exportar…", Margin = new Thickness(16, 0, 0, 16), VerticalAlignment = VerticalAlignment.Center };
        export.Click += (_, _) => Export();
        var open = new Button { Content = "Abrir pasta", Margin = new Thickness(8, 0, 0, 16), VerticalAlignment = VerticalAlignment.Center };
        open.Click += (_, _) => System.Diagnostics.Process.Start("explorer.exe", App.Runtime.Paths.Logs);
        header.Children.Add(export);
        header.Children.Add(open);
        SetDock(header, Dock.Top);
        Children.Add(header);
        _box.SetResourceReference(Control.BackgroundProperty, "Surface");
        _box.SetResourceReference(Control.ForegroundProperty, "Text");
        _box.SetResourceReference(Control.BorderBrushProperty, "Border");
        Children.Add(_box);

        Loaded += (_, _) =>
        {
            _box.Text = string.Join(Environment.NewLine, App.Runtime.MemoryLog.Snapshot());
            _box.ScrollToEnd();
            App.Runtime.MemoryLog.EntryWritten += OnEntry;
        };
        Unloaded += (_, _) => App.Runtime.MemoryLog.EntryWritten -= OnEntry;
    }

    private void OnEntry(LogEntry e) => Dispatcher.BeginInvoke(() => { _box.AppendText(Environment.NewLine + e); _box.ScrollToEnd(); });

    private void Export()
    {
        var dlg = new SaveFileDialog { FileName = $"zeus-logs-{DateTime.Now:yyyyMMdd-HHmmss}.txt", Filter = "Texto|*.txt" };
        if (dlg.ShowDialog() == true)
        {
            System.IO.File.WriteAllLines(dlg.FileName, App.Runtime.MemoryLog.Snapshot().Select(e => e.ToString()));
            App.Runtime.Logger.For("Logs").Info($"Logs exported to {dlg.FileName}");
        }
    }
}
