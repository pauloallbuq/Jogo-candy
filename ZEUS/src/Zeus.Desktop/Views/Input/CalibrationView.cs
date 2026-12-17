using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Zeus.Calibration;
using Zeus.Desktop.Views.ScriptStudio;
using Zeus.Input;
using Zeus.Input.Translation;
using Zeus.Sensitivity;

namespace Zeus.Desktop.Views.Input;

/// <summary>
/// Input Calibration Engine: measures sticks, triggers, mouse DPI and mouse report rate. It only measures and recommends
/// settings (deadzones, real DPI); it does not compensate recoil or assist aim.
/// </summary>
public sealed class CalibrationView : ScrollViewer
{
    private sealed record DeviceItem(string Id, DeviceKind Kind, string Text) { public override string ToString() => Text; }

    private readonly StackPanel _root = new() { Margin = new Thickness(0, 0, 12, 0) };
    private readonly ComboBox _pads = InputUi.Combo(Array.Empty<DeviceItem>(), null, 320);
    private readonly ComboBox _mice = InputUi.Combo(Array.Empty<DeviceItem>(), null, 320);
    private readonly StickVisual _liveLeft = new(130) { Caption = "Esquerdo" };
    private readonly StickVisual _liveRight = new(130) { Caption = "Direito" };
    private readonly TextBlock _liveTriggers = Ui.Muted();

    private readonly ComboBox _stickSide = InputUi.Combo(Enum.GetValues<StickSide>(), StickSide.Left, 100);
    private readonly TextBlock _stickInfo = Ui.Muted();
    private readonly Button _stickNext;
    private StickCalibration? _stickResult;

    private readonly ComboBox _trigSide = InputUi.Combo(Enum.GetValues<StickSide>(), StickSide.Left, 100);
    private readonly TextBlock _trigInfo = Ui.Muted();
    private readonly Button _trigNext;
    private TriggerCalibration? _trigResult;

    private readonly TextBox _distance = Ui.Input("10", 70);
    private readonly TextBlock _dpiInfo = Ui.Muted();
    private readonly Button _dpiNext;
    private DpiResult? _dpiResult;

    private readonly TextBlock _pollInfo = Ui.Muted();
    private DateTime _pollEnds;
    private PollingResult? _pollResult;

    private readonly StackPanel _saved = new();
    private readonly TextBlock _status = Ui.Muted();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private DateTime _restEnds;

    private static CalibrationEngine Cal => App.Runtime.Calibration;

    public CalibrationView()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Content = _root;
        _root.Children.Add(Ui.H1(Services.Strings.Get("Calibration")));
        _root.Children.Add(Ui.Muted(
            "Mede seus dispositivos e recomenda ajustes: centro e deadzones dos analógicos, curso dos gatilhos, DPI real e taxa " +
            "de envio do mouse. Somente medição — não há compensação de recuo nem assistência de mira."));
        if (App.Runtime.Modules.GetState(CalibrationEngine.ModuleId) != Zeus.Core.Modules.ModuleState.Running)
            _root.Children.Add(Ui.Status("O Input Calibration Engine não está ativo — veja Logs.", "Bad"));

        _root.Children.Add(Ui.Toolbar(InputUi.Label("Controle:"), _pads, InputUi.Label("Mouse:"), _mice,
                                      Ui.Button("Atualizar dispositivos", (_, _) => LoadDevices())));

        var live = new StackPanel();
        live.Children.Add(Ui.H2("Controle — leitura bruta ao vivo"));
        var sticks = new WrapPanel();
        sticks.Children.Add(_liveLeft);
        sticks.Children.Add(_liveRight);
        live.Children.Add(sticks);
        live.Children.Add(_liveTriggers);
        _root.Children.Add(Ui.Card(live));

        // stick wizard
        _stickNext = Ui.Button("Iniciar", (_, _) => StickStep(), accent: true);
        var stick = new StackPanel();
        stick.Children.Add(Ui.H2("Analógico"));
        stick.Children.Add(Ui.Muted("1) Solte o analógico por 3 s (mede centro e ruído). 2) Gire devagar encostando na borda, algumas voltas. 3) Concluir."));
        stick.Children.Add(Ui.Toolbar(InputUi.Label("Lado:"), _stickSide, _stickNext,
            Ui.Button("Salvar calibração", (_, _) => SaveStick()),
            Ui.Button("Aplicar deadzones na Sensibilidade", (_, _) => ApplyStick()),
            Ui.Button("Cancelar", (_, _) => CancelAll())));
        stick.Children.Add(_stickInfo);
        _root.Children.Add(Ui.Card(stick));

        // trigger wizard
        _trigNext = Ui.Button("Iniciar", (_, _) => TriggerStep(), accent: true);
        var trig = new StackPanel();
        trig.Children.Add(Ui.H2("Gatilho"));
        trig.Children.Add(Ui.Muted("1) Solte o gatilho e clique em Iniciar. 2) Clique em Medir pressão e aperte até o fim algumas vezes. 3) Concluir."));
        trig.Children.Add(Ui.Toolbar(InputUi.Label("Lado:"), _trigSide, _trigNext,
            Ui.Button("Salvar calibração", (_, _) => SaveTrigger()),
            Ui.Button("Aplicar na Sensibilidade", (_, _) => ApplyTrigger()),
            Ui.Button("Cancelar", (_, _) => CancelAll())));
        trig.Children.Add(_trigInfo);
        _root.Children.Add(Ui.Card(trig));

        // dpi wizard
        _dpiNext = Ui.Button("Iniciar medição", (_, _) => DpiStep(), accent: true);
        var dpi = new StackPanel();
        dpi.Children.Add(Ui.H2("DPI real do mouse"));
        dpi.Children.Add(Ui.Muted("Com uma régua: clique em Iniciar, arraste o mouse na horizontal exatamente a distância informada e clique em Parar. " +
                                  "Repita 3 ou mais vezes; o resultado é a média. Mantenha a aceleração do mouse desligada no Windows."));
        dpi.Children.Add(Ui.Toolbar(InputUi.Label("Distância (cm):"), _distance, _dpiNext,
            Ui.Button("Salvar resultado", (_, _) => SaveDpi()),
            Ui.Button("Cancelar", (_, _) => CancelAll())));
        dpi.Children.Add(_dpiInfo);
        _root.Children.Add(Ui.Card(dpi));

        // polling
        var poll = new StackPanel();
        poll.Children.Add(Ui.H2("Taxa de envio (polling) do mouse"));
        poll.Children.Add(Ui.Muted("Clique em Medir e mova o mouse em círculos sem parar por 3 s. O intervalo é medido na chegada dos eventos " +
                                   "ao ZEUS, então o agendamento do Windows aumenta a variação; a mediana é o número confiável."));
        poll.Children.Add(Ui.Toolbar(Ui.Button("Medir (3 s)", (_, _) => StartPolling(), accent: true),
                                     Ui.Button("Salvar resultado", (_, _) => SavePolling())));
        poll.Children.Add(_pollInfo);
        _root.Children.Add(Ui.Card(poll));

        var saved = new StackPanel();
        saved.Children.Add(Ui.H2("Calibrações salvas"));
        saved.Children.Add(Ui.Muted("O Controle Virtual aplica automaticamente o centro medido de cada controle físico."));
        saved.Children.Add(_saved);
        _root.Children.Add(Ui.Card(saved));
        _root.Children.Add(_status);

        LoadDevices();
        ShowSaved();
        Cal.Saved += OnSaved;
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => { _timer.Stop(); Cal.Saved -= OnSaved; CancelAll(); };
    }

    private void OnSaved(string _) => Dispatcher.BeginInvoke(ShowSaved);

    private string? PadId => (_pads.SelectedItem as DeviceItem)?.Id;
    private string? MouseId => (_mice.SelectedItem as DeviceItem)?.Id;

    private void LoadDevices()
    {
        var rt = App.Runtime;
        var all = rt.Input.Devices.Snapshot()
            .Select(d => new DeviceItem(d.Info.Id, d.Info.Kind,
                $"{rt.DeviceManager.DisplayNameFor(d.Info)}{(d.Connected ? "" : " — desconectado")}"))
            .ToList();
        Fill(_pads, all.Where(d => d.Kind == DeviceKind.Gamepad));
        Fill(_mice, all.Where(d => d.Kind == DeviceKind.Mouse));
    }

    private static void Fill(ComboBox box, IEnumerable<DeviceItem> items)
    {
        var current = (box.SelectedItem as DeviceItem)?.Id;
        box.Items.Clear();
        foreach (var i in items) box.Items.Add(i);
        box.SelectedItem = box.Items.Cast<DeviceItem>().FirstOrDefault(i => i.Id == current) ?? (box.Items.Count > 0 ? box.Items[0] : null);
    }

    private void CancelAll()
    {
        Cal.Cancel();
        _stickNext.Content = "Iniciar";
        _trigNext.Content = "Iniciar";
        _dpiNext.Content = "Iniciar medição";
        _pollEnds = default;
    }

    private bool Fail(Action a)
    {
        try { a(); return true; }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { _status.Text = ex.Message; return false; }
    }

    // ---------- stick ----------
    private void StickStep()
    {
        var s = Cal.Stick;
        if (s is null || Cal.ActiveDevice != PadId)
        {
            if (PadId is null) { _status.Text = "Nenhum controle detectado. Conecte um controle XInput e clique em Atualizar dispositivos."; return; }
            CancelAll();
            Cal.BeginStick(PadId, (StickSide)_stickSide.SelectedItem);
            _stickResult = null;
            _restEnds = DateTime.UtcNow.AddSeconds(3);
            _stickNext.Content = "Medindo repouso…";
            _status.Text = "";
            return;
        }
        var phase = Cal.Sync(() => s.Phase);
        if (phase == StickPhase.Rest)
        {
            if (DateTime.UtcNow < _restEnds) return;
            if (Fail(() => Cal.Sync(() => { s.BeginRange(); return 0; }))) _stickNext.Content = "Concluir";
            return;
        }
        if (phase == StickPhase.Range && Fail(() => _stickResult = Cal.Sync(s.Finish)))
        {
            Cal.Cancel();
            _stickNext.Content = "Iniciar";
        }
    }

    private void SaveStick()
    {
        if (_stickResult is null || PadId is null) { _status.Text = "Conclua uma calibração de analógico primeiro."; return; }
        var r = _stickResult;
        bool left = (StickSide)_stickSide.SelectedItem == StickSide.Left;
        Cal.Save(PadId, c => { if (left) c.LeftStick = r; else c.RightStick = r; });
        _status.Text = "Calibração do analógico salva.";
    }

    private void ApplyStick()
    {
        if (_stickResult is null) { _status.Text = "Conclua uma calibração de analógico primeiro."; return; }
        var cur = InputUi.Clone(App.Runtime.Sensitivity.Current);
        bool left = (StickSide)_stickSide.SelectedItem == StickSide.Left;
        var old = left ? cur.LeftStick : cur.RightStick;
        var updated = new StickSettings
        {
            InnerDeadzone = _stickResult.RecommendedInnerDeadzone, OuterDeadzone = _stickResult.RecommendedOuterDeadzone,
            AntiDeadzone = old.AntiDeadzone, Sensitivity = old.Sensitivity, Radial = old.Radial, InvertY = old.InvertY, Curve = old.Curve,
        };
        if (left) cur.LeftStick = updated; else cur.RightStick = updated;
        if (Fail(() => App.Runtime.Sensitivity.Apply(cur)))
            _status.Text = $"Deadzones aplicadas na Sensibilidade ({(left ? "esquerdo" : "direito")}): interna {updated.InnerDeadzone:0.000}, externa {updated.OuterDeadzone:0.000}.";
    }

    // ---------- trigger ----------
    private void TriggerStep()
    {
        var t = Cal.Trigger;
        if (t is null || Cal.ActiveDevice != PadId)
        {
            if (PadId is null) { _status.Text = "Nenhum controle detectado."; return; }
            CancelAll();
            Cal.BeginTrigger(PadId, (StickSide)_trigSide.SelectedItem);
            _trigResult = null;
            _restEnds = DateTime.UtcNow.AddSeconds(1);
            _trigNext.Content = "Medir pressão";
            _status.Text = "";
            return;
        }
        if (!Cal.Sync(() => t.Pressing))
        {
            if (DateTime.UtcNow < _restEnds) return;
            Cal.Sync(() => { t.BeginPress(); return 0; });
            _trigNext.Content = "Concluir";
            return;
        }
        if (Fail(() => _trigResult = Cal.Sync(t.Finish)))
        {
            Cal.Cancel();
            _trigNext.Content = "Iniciar";
        }
    }

    private void SaveTrigger()
    {
        if (_trigResult is null || PadId is null) { _status.Text = "Conclua uma calibração de gatilho primeiro."; return; }
        var r = _trigResult;
        bool left = (StickSide)_trigSide.SelectedItem == StickSide.Left;
        Cal.Save(PadId, c => { if (left) c.LeftTrigger = r; else c.RightTrigger = r; });
        _status.Text = "Calibração do gatilho salva.";
    }

    private void ApplyTrigger()
    {
        if (_trigResult is null) { _status.Text = "Conclua uma calibração de gatilho primeiro."; return; }
        var cur = InputUi.Clone(App.Runtime.Sensitivity.Current);
        cur.TriggerDeadzone = Math.Max(cur.TriggerDeadzone, _trigResult.RecommendedDeadzone);
        cur.TriggerSaturation = Math.Min(cur.TriggerSaturation, _trigResult.RecommendedSaturation);
        if (Fail(() => App.Runtime.Sensitivity.Apply(cur)))
            _status.Text = $"Gatilhos (ambos) na Sensibilidade: deadzone {cur.TriggerDeadzone:0.00}, saturação {cur.TriggerSaturation:0.00}.";
    }

    // ---------- dpi ----------
    private void DpiStep()
    {
        if (MouseId is null) { _status.Text = "Nenhum mouse detectado (a captura Raw Input só funciona no Windows)."; return; }
        var d = Cal.Dpi;
        if (d is null || Cal.ActiveDevice != MouseId)
        {
            CancelAll();
            d = Cal.BeginDpi(MouseId);
            _dpiResult = null;
        }
        if (!d.Measuring)
        {
            d.Start();
            _dpiNext.Content = "Parar";
            return;
        }
        if (!double.TryParse(_distance.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var cm))
        {
            _status.Text = "Distância inválida.";
            return;
        }
        _dpiNext.Content = "Iniciar próxima medição";
        if (Fail(() => d.Stop(cm))) _dpiResult = d.Result();
    }

    private void SaveDpi()
    {
        if (_dpiResult is null || MouseId is null) { _status.Text = "Faça ao menos uma medição de DPI."; return; }
        var r = _dpiResult;
        Cal.Save(MouseId, c => c.MouseDpi = r);
        _status.Text = $"DPI medido salvo: {r.Dpi:0}.";
    }

    // ---------- polling ----------
    private void StartPolling()
    {
        if (MouseId is null) { _status.Text = "Nenhum mouse detectado."; return; }
        CancelAll();
        Cal.BeginPolling(MouseId);
        _pollResult = null;
        _pollEnds = DateTime.UtcNow.AddSeconds(3);
    }

    private void SavePolling()
    {
        if (_pollResult is null || MouseId is null) { _status.Text = "Faça uma medição de polling primeiro."; return; }
        var r = _pollResult;
        Cal.Save(MouseId, c => c.Polling = r);
        _status.Text = "Taxa de envio salva.";
    }

    // ---------- live ----------
    private void Tick()
    {
        if (PadId is { } pad && Cal.TryGetPad(pad, out var g))
        {
            _liveLeft.Set(g.LeftX, g.LeftY);
            _liveRight.Set(g.RightX, g.RightY);
            _liveTriggers.Text = $"LT {XInputTranslator.NormalizeTrigger(g.LeftTrigger):P0} · RT {XInputTranslator.NormalizeTrigger(g.RightTrigger):P0} · botões: {InputUi.Buttons(g.Buttons)}";
        }
        else _liveTriggers.Text = PadId is null ? "Nenhum controle detectado." : "Aguardando dados do controle (mexa em algo).";

        if (Cal.Stick is { } s)
        {
            var (phase, rest, cov, range) = Cal.Sync(() => (s.Phase, s.RestSamples, s.DirectionsCovered, s.RangeSamples));
            if (phase == StickPhase.Rest)
            {
                var left = _restEnds - DateTime.UtcNow;
                _stickInfo.Text = left > TimeSpan.Zero ? $"Repouso: não toque no analógico… {left.TotalSeconds:0.0} s ({rest} amostras)"
                                                       : $"Repouso medido ({rest} amostras). Clique em Iniciar giro → agora gire o analógico.";
                if (left <= TimeSpan.Zero && (string)_stickNext.Content != "Iniciar giro") _stickNext.Content = "Iniciar giro";
            }
            else if (phase == StickPhase.Range)
                _stickInfo.Text = $"Gire encostando na borda — cobertura {cov:P0} das {StickCalibrator.Directions} direções ({range} amostras). Mínimo 50 %.";
        }
        else if (_stickResult is { } r)
            _stickInfo.Text = $"Centro ({r.CenterX:+0.000;-0.000}, {r.CenterY:+0.000;-0.000}) · ruído em repouso {r.RestNoise:0.000} · raio alcançado (mediana) {r.ReachedRadius:0.000} · " +
                              $"cobertura {r.Coverage:P0}\nRecomendado: deadzone interna {r.RecommendedInnerDeadzone:0.000}, externa {r.RecommendedOuterDeadzone:0.000}";

        if (Cal.Trigger is { } t)
            _trigInfo.Text = Cal.Sync(() => t.Pressing) ? "Aperte o gatilho até o fim algumas vezes e clique em Concluir." : "Repouso: não toque no gatilho…";
        else if (_trigResult is { } tr)
            _trigInfo.Text = $"Repouso máx. {tr.RestMax:0.000} · pressionado máx. {tr.PressedMax:0.000} → deadzone {tr.RecommendedDeadzone:0.000}, saturação {tr.RecommendedSaturation:0.000}";

        if (Cal.Dpi is { } d)
        {
            var trials = string.Join("  ", d.Trials.Select((x, i) => $"#{i + 1}: {x.Dpi:0} ({x.Counts} contagens / {x.DistanceCm:0.#} cm)"));
            _dpiInfo.Text = (d.Measuring ? $"Medindo… {d.CurrentCounts} contagens horizontais\n" : "") + trials +
                            (_dpiResult is { } dr ? $"\nDPI médio: {dr.Dpi:0} (desvio padrão {dr.StdDev:0.#}, {dr.Trials.Count} medições)" : "");
        }

        if (_pollEnds != default && Cal.Polling is { } p)
        {
            if (DateTime.UtcNow < _pollEnds) _pollInfo.Text = $"Mova o mouse… {(_pollEnds - DateTime.UtcNow).TotalSeconds:0.0} s ({p.Samples} eventos)";
            else
            {
                _pollEnds = default;
                try
                {
                    var r = p.Result();
                    _pollResult = r;
                    _pollInfo.Text = $"Mediana {r.MedianHz:0} Hz (intervalo {r.MedianIntervalMs:0.000} ms) · p95 {r.P95IntervalMs:0.000} ms · p99 {r.P99IntervalMs:0.000} ms · {r.Samples} intervalos";
                }
                catch (InvalidOperationException ex) { _pollInfo.Text = ex.Message; }
                Cal.Cancel();
            }
        }
    }

    private void ShowSaved()
    {
        _saved.Children.Clear();
        var all = Cal.All;
        if (all.Count == 0) { _saved.Children.Add(Ui.Muted("Nenhuma.")); return; }
        foreach (var c in all)
        {
            var parts = new List<string>();
            if (c.LeftStick is { } l) parts.Add($"analógico esq. dz {l.RecommendedInnerDeadzone:0.000}/{l.RecommendedOuterDeadzone:0.000}");
            if (c.RightStick is { } r) parts.Add($"analógico dir. dz {r.RecommendedInnerDeadzone:0.000}/{r.RecommendedOuterDeadzone:0.000}");
            if (c.LeftTrigger is { } lt) parts.Add($"LT dz {lt.RecommendedDeadzone:0.00}");
            if (c.RightTrigger is { } rt) parts.Add($"RT dz {rt.RecommendedDeadzone:0.00}");
            if (c.MouseDpi is { } d) parts.Add($"DPI {d.Dpi:0}");
            if (c.Polling is { } p) parts.Add($"{p.MedianHz:0} Hz");
            var id = c.DeviceId;
            var row = Ui.Toolbar(InputUi.Label($"{id} — {string.Join(" · ", parts)} ({c.UpdatedAt.LocalDateTime:g})"),
                                 Ui.Button("Esquecer", (_, _) => { Cal.Forget(id); ShowSaved(); }));
            _saved.Children.Add(row);
        }
    }
}
