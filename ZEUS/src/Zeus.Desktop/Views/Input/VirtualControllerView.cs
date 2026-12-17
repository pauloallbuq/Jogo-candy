using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Zeus.Controller;
using Zeus.Input;
using Zeus.Desktop.Views.ScriptStudio;
using Zeus.Input.Devices;
using Zeus.KeyboardMouse;

namespace Zeus.Desktop.Views.Input;

/// <summary>Virtual Controller Engine: driver status, sources, rate, game guard, on/off and measured output.</summary>
public sealed class VirtualControllerView : ScrollViewer
{
    private sealed record SourceItem(ControllerSource Value, string Text) { public override string ToString() => Text; }
    private sealed record DeviceItem(string Id, string Text) { public override string ToString() => Text; }

    private readonly StackPanel _root = new() { Margin = new Thickness(0, 0, 12, 0) };
    private readonly TextBlock _driver = Ui.Muted();
    private readonly TextBlock _state = Ui.Status("", "Text");
    private readonly TextBlock _stats = Ui.Muted();
    private readonly TextBlock _status = Ui.Muted();
    private readonly Button _toggle;
    private readonly ComboBox _source, _rate, _device;
    private readonly ListBox _custom = new() { Height = 110, Width = 320, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBox _newGame = Ui.Input("", 220);
    private readonly InputUi.FrameView _frame = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public VirtualControllerView()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Content = _root;
        var vc = App.Runtime.Controller;
        var s = vc.Settings;

        _root.Children.Add(Ui.H1(Services.Strings.Get("VirtualController")));
        if (App.Runtime.Modules.GetState(VirtualControllerEngine.ModuleId) != Zeus.Core.Modules.ModuleState.Running)
            _root.Children.Add(Ui.Status("O Virtual Controller Engine não está ativo — veja Logs.", "Bad"));

        var policy = new StackPanel();
        policy.Children.Add(Ui.Status("Uso permitido", "Warn"));
        policy.Children.Add(Ui.Muted(
            "Cria um controle Xbox 360 virtual para jogos e aplicativos que aceitam esse uso (jogos sem suporte a teclado/mouse, " +
            "acessibilidade, correção de drift do seu controle). Vários jogos online proíbem fazer teclado e mouse se passarem por " +
            "controle — no Fortnite, Call of Duty, Apex Legends e Rainbow Six Siege a saída é pausada automaticamente enquanto o jogo " +
            "está em primeiro plano. Você pode acrescentar outros jogos abaixo. O dispositivo virtual não é disfarçado: aparece como " +
            "controle virtual ViGEm. Desligado sempre que o ZEUS inicia."));
        _root.Children.Add(Ui.Card(policy));

        var driverPanel = new StackPanel();
        driverPanel.Children.Add(Ui.H2("Driver"));
        driverPanel.Children.Add(_driver);
        var link = new TextBlock();
        var h = new Hyperlink(new Run("Página de downloads do ViGEmBus")) { NavigateUri = new Uri(ViGEmPadFactoryInfo.Url) };
        h.RequestNavigate += (_, e) => Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        link.Inlines.Add(h);
        driverPanel.Children.Add(link);
        driverPanel.Children.Add(Ui.Toolbar(Ui.Button("Verificar novamente", (_, _) => { vc.RefreshDriver(); ShowDriver(); })));
        _root.Children.Add(Ui.Card(driverPanel));

        var sources = new[]
        {
            new SourceItem(ControllerSource.KeyboardMouse, "Teclado e mouse (Keyboard & Mouse)"),
            new SourceItem(ControllerSource.Physical, "Controle físico (calibrado)"),
            new SourceItem(ControllerSource.Both, "Ambos"),
        };
        _source = InputUi.Combo(sources, sources.FirstOrDefault(x => x.Value == s.Source), 280);
        _device = InputUi.Combo(Array.Empty<DeviceItem>(), null, 260);
        _rate = InputUi.Combo(new[] { 125, 250, 500, 1000 }, s.RateHz, 100);
        var config = new StackPanel();
        config.Children.Add(Ui.H2("Configuração"));
        config.Children.Add(Ui.Toolbar(InputUi.Label("Origem:"), _source, InputUi.Label("Controle físico:"), _device,
                                                    Ui.Button("Atualizar lista", (_, _) => LoadDevices()),
                                                    InputUi.Label("Taxa (Hz):"), _rate));
        config.Children.Add(Ui.Toolbar(Ui.Button("Salvar configuração", (_, _) => SaveSettings())));
        _root.Children.Add(Ui.Card(config));

        _toggle = Ui.Button("Ligar controle virtual", (_, _) => Toggle(), accent: true);
        var run = new StackPanel();
        run.Children.Add(_state);
        run.Children.Add(Ui.Toolbar(_toggle));
        run.Children.Add(Ui.Muted($"Atalho global: {KeyNames.Name(App.Runtime.Kbm.Settings.OutputToggleKey)} (altere em Teclado & Mouse)."));
        run.Children.Add(_stats);
        run.Children.Add(_frame);
        _root.Children.Add(Ui.Card(run));

        var guard = new StackPanel();
        guard.Children.Add(Ui.H2("Jogos em que a saída é pausada"));
        guard.Children.Add(Ui.Muted("Fixos: " + string.Join(", ", GameGuard.BuiltIn.GroupBy(kv => kv.Value).Select(g => $"{g.Key} ({string.Join(", ", g.Select(kv => kv.Key + ".exe"))})"))));
        Ui.Theme(_custom);
        guard.Children.Add(_custom);
        guard.Children.Add(Ui.Toolbar(InputUi.Label("Executável:"), _newGame,
            Ui.Button("Adicionar", (_, _) => { var n = GameGuard.Normalize(_newGame.Text); if (n.Length > 0 && !_custom.Items.Contains(n)) _custom.Items.Add(n); _newGame.Clear(); }),
            Ui.Button("Remover selecionado", (_, _) => { if (_custom.SelectedItem is not null) _custom.Items.Remove(_custom.SelectedItem); }),
            Ui.Button("Salvar lista", (_, _) => SaveSettings())));
        foreach (var g in s.BlockedProcesses) _custom.Items.Add(g);
        _root.Children.Add(Ui.Card(guard));
        _root.Children.Add(_status);

        LoadDevices();
        ShowDriver();
        _timer.Tick += (_, _) => Live();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private void LoadDevices()
    {
        var current = (_device.SelectedItem as DeviceItem)?.Id ?? App.Runtime.Controller.Settings.PhysicalDeviceId;
        _device.Items.Clear();
        var rt = App.Runtime;
        var ids = rt.Input.Devices.Snapshot().Where(d => d.Info.Kind == DeviceKind.Gamepad)
            .Select(d => new DeviceItem(d.Info.Id, $"{rt.DeviceManager.DisplayNameFor(d.Info)} ({d.Info.Id}){(d.Connected ? "" : " — desconectado")}"))
            .ToList();
        if (current is not null && ids.All(i => i.Id != current)) ids.Add(new DeviceItem(current, current + " — não visto nesta sessão"));
        foreach (var i in ids) _device.Items.Add(i);
        _device.SelectedItem = ids.FirstOrDefault(i => i.Id == current) ?? ids.FirstOrDefault();
    }

    private void ShowDriver()
    {
        var d = App.Runtime.Controller.Driver;
        _driver.Text = $"{d.State}: {d.Message}";
        _driver.SetResourceReference(TextBlock.ForegroundProperty, d.Available ? "Ok" : "Warn");
    }

    private bool SaveSettings()
    {
        try
        {
            App.Runtime.Controller.Apply(new ControllerSettings
            {
                Source = ((SourceItem)_source.SelectedItem).Value,
                PhysicalDeviceId = (_device.SelectedItem as DeviceItem)?.Id,
                RateHz = (int)_rate.SelectedItem,
                BlockedProcesses = _custom.Items.Cast<string>().ToList(),
            });
            _status.Text = "Configuração salva.";
            return true;
        }
        catch (ArgumentException ex) { _status.Text = "Não salvo: " + ex.Message; return false; }
    }

    private void Toggle()
    {
        var vc = App.Runtime.Controller;
        if (vc.State is OutputState.Running or OutputState.Paused) { vc.Disable(); return; }
        if (!SaveSettings()) return;
        try { vc.Enable(); _status.Text = "Controle virtual ligado."; }
        catch (InvalidOperationException ex) { _status.Text = ex.Message; ShowDriver(); }
    }

    private void Live()
    {
        var vc = App.Runtime.Controller;
        var st = vc.Stats();
        (string text, string brush) = st.State switch
        {
            OutputState.Running => ("Ligado — enviando ao controle virtual", "Ok"),
            OutputState.Paused => ($"Pausado: {st.PausedBy} em primeiro plano (enviando controle neutro)", "Warn"),
            OutputState.Faulted => ("Desligado por erro: " + vc.LastError, "Bad"),
            _ => ("Desligado", "TextMuted"),
        };
        _state.Text = text;
        _state.SetResourceReference(TextBlock.ForegroundProperty, brush);
        _toggle.Content = st.State is OutputState.Running or OutputState.Paused ? "Desligar controle virtual" : "Ligar controle virtual";
        _stats.Text = st.Reports == 0 ? "Sem medições ainda." :
            $"Medido: {st.Reports:N0} relatórios · {st.AchievedHz:F0} Hz · desvio do período p50 {st.Jitter.P50Us:F0} µs, p99 {st.Jitter.P99Us:F0} µs, máx. {st.Jitter.MaxUs:F0} µs · " +
            $"montagem do quadro p99 {st.BuildTime.P99Us:F0} µs · falhas de envio {st.Errors}";
        _frame.Show(st.LastFrame);
    }
}

/// <summary>Keeps the Windows-only factory type out of this view's signatures.</summary>
internal static class ViGEmPadFactoryInfo
{
    public const string Url = "https://github.com/nefarius/ViGEmBus/releases";
}
