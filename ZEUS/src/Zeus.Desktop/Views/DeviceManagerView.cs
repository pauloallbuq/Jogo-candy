using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Zeus.Input.Devices;

namespace Zeus.Desktop.Views;

/// <summary>Real devices from the Input Engine registry: state, events, reconnections, alias and enable/disable.</summary>
public sealed class DeviceManagerView : DockPanel
{
    public sealed class Row
    {
        public required string Id { get; init; }
        public required string Name { get; set; }
        public required string Kind { get; init; }
        public required string VidPid { get; init; }
        public required string State { get; init; }
        public required string Events { get; init; }
        public required string LastEvent { get; init; }
        public required string Connects { get; init; }
        public required string Source { get; init; }
        public bool Enabled { get; set; }
    }

    private readonly DataGrid _grid;
    private readonly TextBlock _summary = new() { Margin = new Thickness(0, 0, 0, 12) };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _editing;

    public DeviceManagerView()
    {
        var header = new StackPanel();
        header.Children.Add(new TextBlock { Text = Services.Strings.Get("DeviceManager"), Style = (Style)Application.Current.FindResource("H1") });
        _summary.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        header.Children.Add(_summary);
        SetDock(header, Dock.Top);
        Children.Add(header);

        _grid = new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, BorderThickness = new Thickness(1), RowHeight = 30,
        };
        _grid.SetResourceReference(Control.BackgroundProperty, "Surface");
        _grid.SetResourceReference(DataGrid.RowBackgroundProperty, "Surface");
        _grid.SetResourceReference(Control.ForegroundProperty, "Text");
        _grid.SetResourceReference(Control.BorderBrushProperty, "Border");
        _grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "Border");

        _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Ativo", Binding = new System.Windows.Data.Binding(nameof(Row.Enabled)) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged } });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Nome (editável)", Binding = new System.Windows.Data.Binding(nameof(Row.Name)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        foreach (var (h, p) in new[] { ("Tipo", nameof(Row.Kind)), ("VID:PID", nameof(Row.VidPid)), ("Estado", nameof(Row.State)), ("Eventos", nameof(Row.Events)),
                                        ("Último evento", nameof(Row.LastEvent)), ("Conexões", nameof(Row.Connects)), ("Origem", nameof(Row.Source)) })
            _grid.Columns.Add(new DataGridTextColumn { Header = h, Binding = new System.Windows.Data.Binding(p), IsReadOnly = true });

        _grid.BeginningEdit += (_, _) => _editing = true;
        _grid.CellEditEnding += OnCellEditEnding;
        Children.Add(_grid);

        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => { Refresh(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void OnCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        _editing = false;
        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not Row row) return;
        var dm = App.Runtime.DeviceManager;
        try
        {
            if (e.EditingElement is CheckBox cb) dm.SetEnabled(row.Id, cb.IsChecked == true);
            else if (e.EditingElement is TextBox tb) dm.SetAlias(row.Id, tb.Text);
        }
        catch (Exception ex)
        {
            App.Runtime.Logger.For("Devices").Error("Could not save device preference.", ex);
        }
    }

    private void Refresh()
    {
        if (_editing) return;
        var rt = App.Runtime;
        var snapshot = rt.Input.Devices.Snapshot();
        var sources = rt.Input.ActiveSources;
        _summary.Text = sources.Count == 0
            ? "Input Engine não está ativo — veja Logs."
            : $"Fontes ativas: {string.Join(", ", sources)} · {snapshot.Count(s => s.Connected)} conectado(s) · {snapshot.Count} visto(s) nesta sessão";

        _grid.ItemsSource = snapshot.Select(s => new Row
        {
            Id = s.Info.Id,
            Name = rt.DeviceManager.DisplayNameFor(s.Info),
            Kind = s.Info.Kind.ToString(),
            VidPid = s.Info.VendorId == 0 ? "—" : $"{s.Info.VendorId:X4}:{s.Info.ProductId:X4}",
            State = s.Connected ? "Conectado" : "Desconectado",
            Events = s.EventCount.ToString("N0"),
            LastEvent = s.SinceLastEvent is { } t ? (t.TotalSeconds < 1 ? "agora" : $"{t.TotalSeconds:F0} s") : "—",
            Connects = s.ConnectCount.ToString(),
            Source = s.Info.Source,
            Enabled = rt.DeviceManager.IsEnabled(s.Info.Id),
        }).ToList();
    }
}
