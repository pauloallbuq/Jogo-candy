using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zeus.Input.Translation;
using Zeus.Sensitivity;

namespace Zeus.Desktop.Views.Input;

/// <summary>Draws a stick area: outer circle, deadzone rings and the current position.</summary>
internal sealed class StickVisual : FrameworkElement
{
    private double _x, _y;
    public double Inner { get; set; }
    public double Outer { get; set; } = 1;
    public string Caption { get; set; } = "";

    public StickVisual(double size = 140)
    {
        Width = size;
        Height = size + 18;
        Margin = new Thickness(0, 0, 16, 8);
    }

    /// <summary>x, y in -1..1, Y up positive.</summary>
    public void Set(double x, double y)
    {
        if (Math.Abs(x - _x) < 1e-4 && Math.Abs(y - _y) < 1e-4) return;
        _x = x; _y = y;
        InvalidateVisual();
    }

    public void Set(short x, short y) => Set(XInputTranslator.NormalizeThumb(x), XInputTranslator.NormalizeThumb(y));

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight - 18);
        double r = size / 2 - 2;
        var c = new Point(size / 2, size / 2);
        var border = (Brush)FindResource("Border");
        var surface = (Brush)FindResource("SurfaceAlt");
        var accent = (Brush)FindResource("Accent");
        var muted = (Brush)FindResource("TextMuted");
        dc.DrawEllipse(surface, new Pen(border, 1), c, r, r);
        if (Inner > 0) dc.DrawEllipse(null, new Pen(muted, 1) { DashStyle = DashStyles.Dash }, c, r * Inner, r * Inner);
        if (Outer < 1) dc.DrawEllipse(null, new Pen(muted, 1) { DashStyle = DashStyles.Dot }, c, r * Outer, r * Outer);
        dc.DrawLine(new Pen(border, 1), new Point(c.X - r, c.Y), new Point(c.X + r, c.Y));
        dc.DrawLine(new Pen(border, 1), new Point(c.X, c.Y - r), new Point(c.X, c.Y + r));
        dc.DrawEllipse(accent, null, new Point(c.X + _x * r, c.Y - _y * r), 6, 6);
        var text = new FormattedText($"{Caption}  {_x:0.00}, {_y:0.00}", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                                     new Typeface("Segoe UI"), 11, muted, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, new Point(0, size + 3));
    }
}

/// <summary>Plots a response curve (x: input 0..1, y: output 0..1).</summary>
internal sealed class CurvePreview : FrameworkElement
{
    private ResponseCurve _curve = ResponseCurve.Linear;

    public CurvePreview()
    {
        Width = 160;
        Height = 160;
        Margin = new Thickness(0, 0, 16, 8);
    }

    public void Set(ResponseCurve curve)
    {
        _curve = curve;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle((Brush)FindResource("SurfaceAlt"), new Pen((Brush)FindResource("Border"), 1), new Rect(0, 0, w, h));
        dc.DrawLine(new Pen((Brush)FindResource("Border"), 1) { DashStyle = DashStyles.Dot }, new Point(0, h), new Point(w, 0));
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            bool first = true;
            foreach (var (x, y) in _curve.Sample(64))
            {
                var p = new Point(x * w, h - Math.Min(1, y) * h);
                if (first) { g.BeginFigure(p, false, false); first = false; }
                else g.LineTo(p, true, false);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, new Pen((Brush)FindResource("Accent"), 2), geo);
    }
}

/// <summary>Label + slider + value; <see cref="Value"/> reads the current value.</summary>
internal sealed class SliderRow : DockPanel
{
    private readonly Slider _slider;
    private readonly TextBlock _value = new() { Width = 70, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly string _format;

    public event Action? Changed;

    public SliderRow(string label, double min, double max, double value, string format = "0.00", double step = 0.01, string? tip = null)
    {
        _format = format;
        Margin = new Thickness(0, 0, 0, 6);
        var l = new TextBlock { Text = label, Width = 230, VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
        l.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        _value.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        _slider = new Slider { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), SmallChange = step, LargeChange = step * 10,
                               TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
        SetDock(l, Dock.Left);
        SetDock(_value, Dock.Right);
        Children.Add(l);
        Children.Add(_value);
        Children.Add(_slider);
        _slider.ValueChanged += (_, _) => { Show(); Changed?.Invoke(); };
        Show();
    }

    public double Value
    {
        get => _slider.Value;
        set => _slider.Value = Math.Clamp(value, _slider.Minimum, _slider.Maximum);
    }

    private void Show() => _value.Text = _slider.Value.ToString(_format, CultureInfo.CurrentCulture);
}

internal static class InputUi
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    /// <summary>Deep copy through JSON (settings objects are edited as copies and applied at once).</summary>
    public static T Clone<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, Json), Json)!;

    public static CheckBox Check(string text, bool value)
    {
        var c = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0, 2, 16, 8) };
        c.SetResourceReference(Control.ForegroundProperty, "Text");
        return c;
    }

    public static ComboBox Combo<T>(IEnumerable<T> items, T? selected, double width = 200)
    {
        var c = new ComboBox { Width = width, Margin = new Thickness(0, 0, 8, 8) };
        ScriptStudio.Ui.Theme(c);
        foreach (var i in items) c.Items.Add(i!);
        if (selected is not null) c.SelectedItem = selected;
        if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0;
        return c;
    }

    public static TextBlock Label(string text)
    {
        var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 8) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        return t;
    }

    public static string Buttons(ushort b)
    {
        var names = new List<string>();
        foreach (var (flag, n) in new (int, string)[] { (0x1000, "A"), (0x2000, "B"), (0x4000, "X"), (0x8000, "Y"), (0x0100, "LB"), (0x0200, "RB"),
                                                        (0x0020, "Back"), (0x0010, "Start"), (0x0400, "Guide"), (0x0040, "LS"), (0x0080, "RS"),
                                                        (0x0001, "↑"), (0x0002, "↓"), (0x0004, "←"), (0x0008, "→") })
            if ((b & flag) != 0) names.Add(n);
        return names.Count == 0 ? "—" : string.Join(" ", names);
    }

    /// <summary>Live view of a controller frame: two sticks, triggers and buttons.</summary>
    public sealed class FrameView : StackPanel
    {
        private readonly StickVisual _l = new() { Caption = "Esq." }, _r = new() { Caption = "Dir." };
        private readonly ProgressBar _lt = Bar(), _rt = Bar();
        private readonly TextBlock _buttons = ScriptStudio.Ui.Muted();

        public FrameView()
        {
            var sticks = new WrapPanel();
            sticks.Children.Add(_l);
            sticks.Children.Add(_r);
            var triggers = new StackPanel { Width = 160, VerticalAlignment = VerticalAlignment.Center };
            triggers.Children.Add(Label("LT"));
            triggers.Children.Add(_lt);
            triggers.Children.Add(Label("RT"));
            triggers.Children.Add(_rt);
            sticks.Children.Add(triggers);
            Children.Add(sticks);
            Children.Add(_buttons);
        }

        private static ProgressBar Bar()
        {
            var b = new ProgressBar { Minimum = 0, Maximum = 255, Height = 12, Margin = new Thickness(0, 0, 0, 8) };
            b.SetResourceReference(Control.ForegroundProperty, "Accent");
            b.SetResourceReference(Control.BackgroundProperty, "SurfaceAlt");
            return b;
        }

        public void Show(in GamepadState f)
        {
            _l.Set(f.LeftX, f.LeftY);
            _r.Set(f.RightX, f.RightY);
            _lt.Value = f.LeftTrigger;
            _rt.Value = f.RightTrigger;
            _buttons.Text = "Botões: " + Buttons(f.Buttons);
        }
    }
}
