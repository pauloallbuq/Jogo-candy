using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Zeus.Desktop.Views.ScriptStudio;
using Zeus.Monitor;

namespace Zeus.Desktop.Views.Manage;

/// <summary>Device Monitor: per-device rate, latency of the last second with a 2-minute chart, controller stats, alerts, CSV export.</summary>
public sealed class MonitorView : ScrollViewer
{
    private sealed record DevRow(string Name, string Kind, string State, string Rate, string Peak, string Total, string Last);
    private sealed record AlertRow(string Time, string Level, string Source, string Message);

    private readonly StackPanel _root = new() { Margin = new Thickness(0, 0, 12, 0) };
    private readonly TextBlock _summary = Ui.Status("", "Text");
    private readonly TextBlock _controller = Ui.Muted();
    private readonly Canvas _chart = new() { Height = 120, Margin = new Thickness(0, 6, 0, 6), ClipToBounds = true };
    private readonly DataGrid _devices = Ui.Grid(("Dispositivo", nameof(DevRow.Name), 2), ("Tipo", nameof(DevRow.Kind), 0.7), ("Estado", nameof(DevRow.State), 0.8),
                                                 ("Eventos/s", nameof(DevRow.Rate), 0.7), ("Pico/s", nameof(DevRow.Peak), 0.7), ("Total", nameof(DevRow.Total), 0.8), ("Último evento", nameof(DevRow.Last), 0.9));
    private readonly DataGrid _alerts = Ui.Grid(("Hora", nameof(AlertRow.Time), 0.6), ("Nível", nameof(AlertRow.Level), 0.5), ("Origem", nameof(AlertRow.Source), 0.8), ("Mensagem", nameof(AlertRow.Message), 4));
    private readonly TextBox _threshold = Ui.Input("", 80);

    private static DeviceMonitor Mon => App.Runtime.Monitor;

    public MonitorView()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Content = _root;
        _devices.MaxHeight = 260;
        _alerts.MaxHeight = 240;
        _chart.SetResourceReference(Panel.BackgroundProperty, "Surface");
        _threshold.Text = Mon.Settings.LatencyP99AlertUs.ToString("0");

        _root.Children.Add(Ui.H1(Services.Strings.Get("Monitor")));
        _root.Children.Add(Ui.Muted("Medições reais, a cada 1 s: latência interna (captura → fim do processamento no ZEUS; não inclui USB, " +
                                    "Windows nem o jogo), eventos por dispositivo e o loop do controle virtual."));
        _root.Children.Add(_summary);
        var chartCard = new StackPanel();
        chartCard.Children.Add(Ui.H2("Latência interna p99 — últimos 2 minutos"));
        chartCard.Children.Add(_chart);
        chartCard.Children.Add(_controller);
        _root.Children.Add(Ui.Card(chartCard));
        _root.Children.Add(Ui.Card(Ui.Titled("Dispositivos", _devices)));
        _root.Children.Add(Ui.Card(Ui.Titled("Alertas", _alerts)));
        _root.Children.Add(Ui.Toolbar(
            new TextBlock { Text = "Alertar se p99 > (µs):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) }, _threshold,
            Ui.Button("Aplicar", (_, _) => { if (double.TryParse(_threshold.Text, out var v) && v >= 100) Mon.Settings.LatencyP99AlertUs = v; }),
            Ui.Button("Limpar alertas", (_, _) => { Mon.ClearAlerts(); ShowAlerts(); }),
            Ui.Button("Exportar histórico (CSV)…", (_, _) => Export())));

        Action<MonitorSample> onSample = s => Dispatcher.BeginInvoke(() => Show(s));
        Action<MonitorAlert> onAlert = _ => Dispatcher.BeginInvoke(ShowAlerts);
        Loaded += (_, _) =>
        {
            Mon.Sampled += onSample;
            Mon.Alert += onAlert;
            if (Mon.History.LastOrDefault() is { } last) Show(last);
            ShowAlerts();
        };
        Unloaded += (_, _) => { Mon.Sampled -= onSample; Mon.Alert -= onAlert; };
    }

    private void Show(MonitorSample s)
    {
        var l = s.Latency;
        _summary.Text = l.Count == 0 ? $"{s.EventsPerSecond:0} eventos/s · sem eventos no último segundo"
            : $"{s.EventsPerSecond:0} eventos/s · latência interna p50 {l.P50Us:0} µs · p95 {l.P95Us:0} µs · p99 {l.P99Us:0} µs · máx {l.MaxUs:0} µs (n={l.Count})";
        _devices.ItemsSource = s.Devices.Select(d => new DevRow(d.Name, d.Kind.ToString(), d.Connected ? "Conectado" : "Desconectado",
            d.EventsPerSecond.ToString("0"), d.PeakPerSecond.ToString("0"), d.Total.ToString("N0"),
            d.SinceLastEvent is { } t ? (t.TotalSeconds < 1 ? $"{t.TotalMilliseconds:0} ms" : $"{t.TotalSeconds:0} s") : "—")).ToList();
        var c = s.Controller;
        _controller.Text = c is null || c.Reports == 0 ? "Controle virtual: desligado." :
            $"Controle virtual: {c.State}{(c.PausedBy is null ? "" : " (" + c.PausedBy + ")")} · {c.AchievedHz:0} Hz · desvio p99 {c.Jitter.P99Us:0} µs · falhas {c.Errors}";
        DrawChart();
    }

    private void DrawChart()
    {
        _chart.Children.Clear();
        var pts = Mon.History.TakeLast(120).ToList();
        double w = _chart.ActualWidth, h = _chart.ActualHeight;
        if (pts.Count < 2 || w <= 0) return;
        double max = Math.Max(500, pts.Max(p => p.Latency.P99Us)) * 1.1;
        var line = new Polyline { StrokeThickness = 1.5 };
        line.SetResourceReference(Shape.StrokeProperty, "Accent");
        for (int i = 0; i < pts.Count; i++)
            line.Points.Add(new Point(w * i / 119.0 + (120 - pts.Count) * w / 119.0, h - h * pts[i].Latency.P99Us / max));
        double ty = h - h * Mon.Settings.LatencyP99AlertUs / max;
        if (ty > 0)
        {
            var limit = new Line { X1 = 0, X2 = w, Y1 = ty, Y2 = ty, StrokeThickness = 1, StrokeDashArray = [4, 4] };
            limit.SetResourceReference(Shape.StrokeProperty, "Warn");
            _chart.Children.Add(limit);
        }
        _chart.Children.Add(line);
        var label = new TextBlock { Text = $"escala: 0–{max:0} µs", FontSize = 11 };
        label.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        _chart.Children.Add(label);
    }

    private void ShowAlerts() =>
        _alerts.ItemsSource = Mon.Alerts.Select(a => new AlertRow(a.Time.LocalDateTime.ToString("HH:mm:ss"), a.Level.ToString(), a.Source, a.Message)).ToList();

    private void Export()
    {
        var dlg = new SaveFileDialog { FileName = $"zeus-monitor-{DateTime.Now:yyyyMMdd-HHmmss}.csv", Filter = "CSV (*.csv)|*.csv" };
        if (dlg.ShowDialog() == true) File.WriteAllText(dlg.FileName, Mon.ExportCsv());
    }
}
