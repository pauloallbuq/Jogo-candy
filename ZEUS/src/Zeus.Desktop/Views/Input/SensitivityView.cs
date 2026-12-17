using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Zeus.Desktop.Views.ScriptStudio;
using Zeus.Sensitivity;

namespace Zeus.Desktop.Views.Input;

/// <summary>Curve type + parameters + preview. <see cref="Build"/> returns a new (unvalidated) curve.</summary>
internal sealed class CurveEditor : StackPanel
{
    private readonly ComboBox _kind;
    private readonly SliderRow _exp, _rate, _cap;
    private readonly TextBox _points = Ui.Input("", 300);
    private readonly CurvePreview _preview = new();
    private readonly TextBlock _error = Ui.Status("", "Bad");

    public event Action? Changed;

    public CurveEditor(ResponseCurve c)
    {
        _kind = InputUi.Combo(Enum.GetValues<CurveKind>(), c.Kind, 160);
        _exp = new SliderRow("Expoente (Power)", 0.2, 4, c.Exponent, "0.00", 0.05, ">1: mais precisão perto do centro; <1: resposta inicial mais rápida.");
        _rate = new SliderRow("Taxa de aceleração", 0, 10, c.AccelRate, "0.00", 0.05);
        _cap = new SliderRow("Limite da aceleração", 1, 5, c.AccelCap, "0.00", 0.05);
        _points.Text = string.Join("; ", c.Points.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.X:0.###}:{p.Y:0.###}")));
        _points.ToolTip = "Pontos x:y entre 0 e 1, x crescente. Ex.: 0:0; 0.5:0.3; 1:1";

        var left = new StackPanel { Width = 520 };
        left.Children.Add(Ui.Toolbar(InputUi.Label("Curva:"), _kind));
        left.Children.Add(_exp);
        left.Children.Add(_rate);
        left.Children.Add(_cap);
        left.Children.Add(Ui.Toolbar(InputUi.Label("Pontos (Custom):"), _points));
        left.Children.Add(_error);
        var row = new WrapPanel();
        row.Children.Add(left);
        row.Children.Add(_preview);
        Children.Add(row);

        _kind.SelectionChanged += (_, _) => Update();
        _exp.Changed += Update;
        _rate.Changed += Update;
        _cap.Changed += Update;
        _points.TextChanged += (_, _) => Update();
        Update();
    }

    public ResponseCurve Build() => new()
    {
        Kind = (CurveKind)_kind.SelectedItem,
        Exponent = _exp.Value,
        AccelRate = _rate.Value,
        AccelCap = _cap.Value,
        Points = ParsePoints(_points.Text),
    };

    private static List<CurvePoint> ParsePoints(string text)
    {
        var list = new List<CurvePoint>();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var xy = part.Split(':');
            if (xy.Length != 2 ||
                !double.TryParse(xy[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                !double.TryParse(xy[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                throw new ArgumentException($"Ponto inválido: \"{part}\" (use x:y).");
            list.Add(new CurvePoint(x, y));
        }
        return list;
    }

    private void Update()
    {
        var kind = (CurveKind)_kind.SelectedItem;
        _exp.Visibility = kind == CurveKind.Power ? Visibility.Visible : Visibility.Collapsed;
        _rate.Visibility = _cap.Visibility = kind == CurveKind.Acceleration ? Visibility.Visible : Visibility.Collapsed;
        ((FrameworkElement)_points.Parent).Visibility = kind == CurveKind.Custom ? Visibility.Visible : Visibility.Collapsed;
        try
        {
            var c = Build();
            c.Validate();
            _preview.Set(c);
            _error.Text = "";
        }
        catch (ArgumentException ex) { _error.Text = ex.Message; }
        Changed?.Invoke();
    }
}

/// <summary>Editor for one physical stick.</summary>
internal sealed class StickEditor : StackPanel
{
    private readonly SliderRow _inner, _outer, _anti, _sens;
    private readonly CheckBox _radial, _invert;
    private readonly CurveEditor _curve;

    public StickEditor(string title, StickSettings s)
    {
        Children.Add(Ui.H2(title));
        _inner = new SliderRow("Deadzone interna", 0, 0.9, s.InnerDeadzone, "0.000", 0.005, "Raio em que o analógico é lido como centralizado (drift/ruído).");
        _outer = new SliderRow("Deadzone externa", 0.5, 1, s.OuterDeadzone, "0.000", 0.005, "Raio em que a saída chega a 100 %.");
        _anti = new SliderRow("Anti-deadzone", 0, 0.9, s.AntiDeadzone, "0.00", 0.01, "Saída mínima fora da deadzone — compensa a deadzone do jogo.");
        _sens = new SliderRow("Sensibilidade", 0.1, 3, s.Sensitivity, "0.00", 0.05);
        _radial = InputUi.Check("Deadzone radial (circular)", s.Radial);
        _invert = InputUi.Check("Inverter eixo Y", s.InvertY);
        _curve = new CurveEditor(s.Curve);
        foreach (var c in new UIElement[] { _inner, _outer, _anti, _sens, Ui.Toolbar(_radial, _invert), _curve }) Children.Add(c);
    }

    public StickSettings Build() => new()
    {
        InnerDeadzone = _inner.Value, OuterDeadzone = _outer.Value, AntiDeadzone = _anti.Value, Sensitivity = _sens.Value,
        Radial = _radial.IsChecked == true, InvertY = _invert.IsChecked == true, Curve = _curve.Build(),
    };
}

/// <summary>Sensitivity Engine: mouse→stick, both sticks, triggers, and a cm/360 / eDPI calculator.</summary>
public sealed class SensitivityView : ScrollViewer
{
    private readonly StackPanel _root = new() { Margin = new Thickness(0, 0, 12, 0) };
    private readonly TextBlock _status = Ui.Muted();

    private SliderRow _fullSpeed = null!, _sx = null!, _sy = null!, _window = null!, _smooth = null!, _mAnti = null!, _max = null!;
    private CheckBox _mInvert = null!;
    private CurveEditor _mCurve = null!;
    private StickEditor _left = null!, _right = null!;
    private SliderRow _tDz = null!, _tSat = null!;

    public SensitivityView()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Content = _root;
        Build(App.Runtime.Sensitivity.Current);
    }

    private void Build(SensitivitySettings s)
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.H1(Services.Strings.Get("Sensitivity")));
        _root.Children.Add(Ui.Muted(
            "Curvas e deadzones usadas pelo Controle Virtual: mouse → analógico direito (Teclado & Mouse) e controle físico. " +
            "Não altera o mouse do Windows nem a sensibilidade dentro dos jogos."));

        var m = s.MouseToStick;
        var mouse = new StackPanel();
        mouse.Children.Add(Ui.H2("Mouse → analógico direito"));
        _fullSpeed = new SliderRow("Velocidade p/ deflexão total (contagens/s)", 500, 20000, m.FullSpeed, "0", 50,
                                   "Velocidade do mouse que gera 100 % de deflexão, antes dos multiplicadores. Menor = mais sensível.");
        _sx = new SliderRow("Multiplicador X", 0.05, 5, m.SensitivityX, "0.00", 0.05);
        _sy = new SliderRow("Multiplicador Y", 0.05, 5, m.SensitivityY, "0.00", 0.05);
        _window = new SliderRow("Janela de velocidade (ms)", 1, 50, m.WindowMs, "0", 1, "Maior = mais estável, porém reage mais devagar.");
        _smooth = new SliderRow("Suavização", 0, 0.95, m.Smoothing, "0.00", 0.01);
        _mAnti = new SliderRow("Anti-deadzone", 0, 0.9, m.AntiDeadzone, "0.00", 0.01);
        _max = new SliderRow("Saída máxima", 0.1, 1, m.MaxOutput, "0.00", 0.01);
        _mInvert = InputUi.Check("Inverter eixo Y", m.InvertY);
        _mCurve = new CurveEditor(m.Curve);
        foreach (var c in new UIElement[] { _fullSpeed, _sx, _sy, _window, _smooth, _mAnti, _max, _mInvert, _mCurve }) mouse.Children.Add(c);
        _root.Children.Add(Ui.Card(mouse));

        _left = new StickEditor("Analógico esquerdo (controle físico)", s.LeftStick);
        _right = new StickEditor("Analógico direito (controle físico)", s.RightStick);
        _root.Children.Add(Ui.Card(_left));
        _root.Children.Add(Ui.Card(_right));

        var trig = new StackPanel();
        trig.Children.Add(Ui.H2("Gatilhos (controle físico)"));
        _tDz = new SliderRow("Deadzone", 0, 0.5, s.TriggerDeadzone, "0.00", 0.01);
        _tSat = new SliderRow("Saturação (100 % a partir de)", 0.5, 1, s.TriggerSaturation, "0.00", 0.01);
        trig.Children.Add(_tDz);
        trig.Children.Add(_tSat);
        _root.Children.Add(Ui.Card(trig));

        _root.Children.Add(Ui.Toolbar(
            Ui.Button("Aplicar e salvar", (_, _) => Save(), accent: true),
            Ui.Button("Descartar alterações", (_, _) => Build(App.Runtime.Sensitivity.Current)),
            Ui.Button("Restaurar padrões", (_, _) => { Build(new SensitivitySettings()); _status.Text = "Padrões carregados — clique em Aplicar e salvar para usar."; })));
        _root.Children.Add(_status);
        _root.Children.Add(Ui.Card(Calculator()));
    }

    private void Save()
    {
        try
        {
            App.Runtime.Sensitivity.Apply(new SensitivitySettings
            {
                MouseToStick = new MouseToStickSettings
                {
                    FullSpeed = _fullSpeed.Value, SensitivityX = _sx.Value, SensitivityY = _sy.Value, WindowMs = _window.Value,
                    Smoothing = _smooth.Value, AntiDeadzone = _mAnti.Value, MaxOutput = _max.Value,
                    InvertY = _mInvert.IsChecked == true, Curve = _mCurve.Build(),
                },
                LeftStick = _left.Build(),
                RightStick = _right.Build(),
                TriggerDeadzone = _tDz.Value,
                TriggerSaturation = _tSat.Value,
            });
            _status.Text = $"Aplicado e salvo às {DateTime.Now:HH:mm:ss}.";
        }
        catch (ArgumentException ex) { _status.Text = "Não aplicado: " + ex.Message; }
    }

    // ---------- calculator ----------
    private static UIElement Calculator()
    {
        var p = new StackPanel();
        p.Children.Add(Ui.H2("Calculadora de sensibilidade"));
        p.Children.Add(Ui.Muted("cm/360 = 360 ÷ (sensibilidade × yaw) ÷ DPI × 2,54. O yaw (graus por contagem com sensibilidade 1) " +
                                "depende do jogo — informe o valor documentado pelo jogo ou medido por você."));
        var dpi = Ui.Input("800", 80);
        var sens = Ui.Input("0.1", 80);
        var yaw = Ui.Input("0.022", 80);
        var outA = Ui.Muted();
        var toDpi = Ui.Input("1600", 80);
        var toYaw = Ui.Input("0.022", 80);
        var outB = Ui.Muted();

        void Calc()
        {
            if (!Num(dpi, out var d) || !Num(sens, out var s) || !Num(yaw, out var y) || d <= 0 || s <= 0 || y <= 0)
            { outA.Text = "Informe números positivos."; outB.Text = ""; return; }
            outA.Text = $"eDPI {SensitivityCalculator.Edpi(d, s):0.##} · {SensitivityCalculator.CmPer360(d, s, y):0.##} cm/360°";
            if (!Num(toDpi, out var d2) || !Num(toYaw, out var y2) || d2 <= 0 || y2 <= 0) { outB.Text = ""; return; }
            double s2 = SensitivityCalculator.Convert(s, y, d, y2, d2);
            outB.Text = $"Sensibilidade equivalente: {s2:0.#####} (mesmos {SensitivityCalculator.CmPer360(d2, s2, y2):0.##} cm/360°)";
        }
        foreach (var t in new[] { dpi, sens, yaw, toDpi, toYaw }) t.TextChanged += (_, _) => Calc();

        p.Children.Add(Ui.Toolbar(InputUi.Label("DPI:"), dpi, InputUi.Label("Sensibilidade:"), sens, InputUi.Label("Yaw (°/contagem):"), yaw));
        p.Children.Add(outA);
        p.Children.Add(Ui.Toolbar(InputUi.Label("Converter para DPI:"), toDpi, InputUi.Label("Yaw do outro jogo:"), toYaw));
        p.Children.Add(outB);
        Calc();
        return p;
    }

    private static bool Num(TextBox t, out double v) =>
        double.TryParse(t.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
}
