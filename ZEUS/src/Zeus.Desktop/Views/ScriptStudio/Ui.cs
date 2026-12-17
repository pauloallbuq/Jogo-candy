using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>Small factory helpers so the code-only views share the ZEUS theme resources.</summary>
internal static class Ui
{
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Courier New");

    public static TextBlock H1(string text) => new() { Text = text, Style = (Style)Application.Current.FindResource("H1") };

    public static TextBlock H2(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        return t;
    }

    public static TextBlock Muted(string text = "")
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        return t;
    }

    public static TextBlock Status(string text, string brushKey)
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return t;
    }

    public static Button Button(string text, RoutedEventHandler onClick, bool accent = false)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 8), MinWidth = 80 };
        b.SetResourceReference(Control.BackgroundProperty, accent ? "Accent" : "SurfaceAlt");
        b.SetResourceReference(Control.ForegroundProperty, "Text");
        b.SetResourceReference(Control.BorderBrushProperty, "Border");
        b.Click += onClick;
        return b;
    }

    public static WrapPanel Toolbar(params UIElement[] items)
    {
        var p = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static TextBox Code(bool readOnly = true, bool wrap = false)
    {
        var t = new TextBox
        {
            IsReadOnly = readOnly, AcceptsReturn = true, AcceptsTab = true, FontFamily = Mono, FontSize = 13,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(6), BorderThickness = new Thickness(1),
        };
        Theme(t);
        return t;
    }

    public static TextBox Input(string text = "", double width = double.NaN)
    {
        var t = new TextBox { Text = text, Width = width, Padding = new Thickness(4, 3, 4, 3), Margin = new Thickness(0, 0, 8, 8), VerticalContentAlignment = VerticalAlignment.Center };
        Theme(t);
        return t;
    }

    public static void Theme(Control c)
    {
        c.SetResourceReference(Control.BackgroundProperty, "Surface");
        c.SetResourceReference(Control.ForegroundProperty, "Text");
        c.SetResourceReference(Control.BorderBrushProperty, "Border");
    }

    public static DataGrid Grid(params (string Header, string Path, double Star)[] columns)
    {
        var g = new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, IsReadOnly = true,
            HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            BorderThickness = new Thickness(1), SelectionMode = DataGridSelectionMode.Single,
        };
        Theme(g);
        g.SetResourceReference(DataGrid.RowBackgroundProperty, "Surface");
        g.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "Border");
        foreach (var (h, p, star) in columns)
            g.Columns.Add(new DataGridTextColumn
            {
                Header = h, Binding = new Binding(p),
                Width = star > 0 ? new DataGridLength(star, DataGridLengthUnitType.Star) : DataGridLength.Auto,
                ElementStyle = new Style(typeof(TextBlock)) { Setters = { new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap) } },
            });
        return g;
    }

    public static Border Card(UIElement child)
    {
        var b = new Border { Child = child, Style = (Style)Application.Current.FindResource("Card"), Margin = new Thickness(0, 0, 0, 12) };
        return b;
    }

    /// <summary>Two panes side by side with a draggable splitter.</summary>
    public static Grid SideBySide(UIElement left, UIElement right, string leftTitle, string rightTitle)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(Titled(leftTitle, left));
        var split = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent };
        System.Windows.Controls.Grid.SetColumn(split, 1);
        g.Children.Add(split);
        var r = Titled(rightTitle, right);
        System.Windows.Controls.Grid.SetColumn(r, 2);
        g.Children.Add(r);
        return g;
    }

    public static DockPanel Titled(string title, UIElement content)
    {
        var d = new DockPanel();
        var h = H2(title);
        DockPanel.SetDock(h, Dock.Top);
        d.Children.Add(h);
        d.Children.Add(content);
        return d;
    }

    public static void Error(string title, Exception ex) =>
        MessageBox.Show(ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
}
