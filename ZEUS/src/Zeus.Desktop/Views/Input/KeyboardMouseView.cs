using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Zeus.Desktop.Views.ScriptStudio;
using Zeus.KeyboardMouse;

namespace Zeus.Desktop.Views.Input;

/// <summary>Keyboard &amp; Mouse Engine: profiles, bindings (with capture), mouse→stick switch, output toggle key and live state.</summary>
public sealed class KeyboardMouseView : DockPanel
{
    private sealed class Row
    {
        public KbmSource Source { get; set; } = new(KbmSourceKind.Key, 0);
        public string SourceText => Source.Display;
        public KbmTarget Target { get; set; }
        public double Value { get; set; } = 1;
        public Zeus.KeyboardMouse.BindingMode Mode { get; set; }
    }

    private KbmSettings _work;
    private readonly ComboBox _profiles = InputUi.Combo(Array.Empty<string>(), null, 220);
    private readonly CheckBox _mouseStick = InputUi.Check("Mouse → analógico direito", true);
    private readonly CheckBox _enabled = InputUi.Check("Mapeamento ativo", true);
    private readonly TextBlock _toggleKey = Ui.Muted();
    private readonly ObservableCollection<Row> _rows = new();
    private readonly DataGrid _grid;
    private readonly TextBlock _status = Ui.Muted();
    private readonly TextBlock _held = Ui.Muted();
    private readonly InputUi.FrameView _frame = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private bool _loading;

    public KeyboardMouseView()
    {
        var kbm = App.Runtime.Kbm;
        _work = InputUi.Clone(kbm.Settings);

        var header = new StackPanel();
        header.Children.Add(Ui.H1(Services.Strings.Get("KeyboardMouse")));
        header.Children.Add(Ui.Muted(
            "Converte teclado e mouse em um controle (saída pelo Controle Virtual). O ZEUS apenas lê o teclado e o mouse: " +
            "o Windows e os jogos continuam recebendo essas entradas normalmente. Não há turbo, macros de combate nem automação."));
        if (App.Runtime.Modules.GetState(KbmEngine.ModuleId) != Zeus.Core.Modules.ModuleState.Running)
            header.Children.Add(Ui.Status("O Keyboard & Mouse Engine não está ativo — veja Logs.", "Bad"));
        SetDock(header, Dock.Top);
        Children.Add(header);

        _enabled.IsChecked = kbm.Enabled;
        _enabled.Click += (_, _) => kbm.Enabled = _enabled.IsChecked == true;
        var top = Ui.Toolbar(_enabled, InputUi.Label("Perfil:"), _profiles,
            Ui.Button("Novo", (_, _) => NewProfile(false)),
            Ui.Button("Duplicar", (_, _) => NewProfile(true)),
            Ui.Button("Renomear", (_, _) => Rename()),
            Ui.Button("Excluir", (_, _) => DeleteProfile()),
            _mouseStick);
        var keyBar = Ui.Toolbar(_toggleKey, Ui.Button("Definir tecla de ativação…", (_, _) => CaptureToggleKey()));
        var actions = Ui.Toolbar(
            Ui.Button("Adicionar (pressione a tecla)…", (_, _) => Capture(null)),
            Ui.Button("Trocar origem…", (_, _) => { if (_grid!.SelectedItem is Row r) Capture(r); }),
            Ui.Button("Remover", (_, _) => { if (_grid!.SelectedItem is Row r) _rows.Remove(r); }),
            Ui.Button("Restaurar layout padrão", (_, _) => { _rows.Clear(); foreach (var b in KbmProfile.CreateDefault().Bindings) _rows.Add(ToRow(b)); }),
            Ui.Button("Salvar e aplicar", (_, _) => Save(), accent: true));

        var controls = new StackPanel();
        controls.Children.Add(top);
        controls.Children.Add(keyBar);
        controls.Children.Add(actions);
        controls.Children.Add(_status);
        SetDock(controls, Dock.Top);
        Children.Add(controls);

        var live = new StackPanel { Width = 360, Margin = new Thickness(16, 0, 0, 0) };
        live.Children.Add(Ui.H2("Ao vivo"));
        live.Children.Add(_held);
        live.Children.Add(_frame);
        live.Children.Add(Ui.Muted("Quando o Controle Virtual está ligado, mostra exatamente o que é enviado a ele."));
        SetDock(live, Dock.Right);
        Children.Add(live);

        _grid = new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, ItemsSource = _rows,
            HeadersVisibility = DataGridHeadersVisibility.Column, SelectionMode = DataGridSelectionMode.Single, RowHeight = 28,
        };
        Ui.Theme(_grid);
        _grid.SetResourceReference(DataGrid.RowBackgroundProperty, "Surface");
        _grid.Columns.Add(new DataGridTextColumn { Header = "Origem", Binding = new Binding(nameof(Row.SourceText)), IsReadOnly = true, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridComboBoxColumn { Header = "Destino no controle", ItemsSource = Enum.GetValues<KbmTarget>(), SelectedItemBinding = new Binding(nameof(Row.Target)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Intensidade (0,05–1)", Binding = new Binding(nameof(Row.Value)) { ConverterCulture = System.Globalization.CultureInfo.CurrentCulture } });
        _grid.Columns.Add(new DataGridComboBoxColumn { Header = "Modo", ItemsSource = Enum.GetValues<Zeus.KeyboardMouse.BindingMode>(), SelectedItemBinding = new Binding(nameof(Row.Mode)) });
        Children.Add(_grid);

        _profiles.SelectionChanged += (_, _) => { if (!_loading) { StoreRows(); _work.ActiveProfile = (string)_profiles.SelectedItem; LoadRows(); } };
        LoadProfiles();
        UpdateToggleKey();

        _timer.Tick += (_, _) => Live();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => { _timer.Stop(); kbm.CaptureNext(null); };
    }

    private KbmProfile Current => _work.Profiles.First(p => p.Name == _work.ActiveProfile);

    private static Row ToRow(KbmBinding b) => new() { Source = b.Source, Target = b.Target, Value = b.Value, Mode = b.Mode };

    private void LoadProfiles()
    {
        _loading = true;
        _profiles.Items.Clear();
        foreach (var p in _work.Profiles) _profiles.Items.Add(p.Name);
        _profiles.SelectedItem = _work.ActiveProfile;
        _loading = false;
        LoadRows();
    }

    private void LoadRows()
    {
        _rows.Clear();
        foreach (var b in Current.Bindings) _rows.Add(ToRow(b));
        _mouseStick.IsChecked = Current.MouseToRightStick;
    }

    private void StoreRows()
    {
        _grid.CommitEdit(DataGridEditingUnit.Row, true);
        var p = Current;
        p.Bindings = _rows.Select(r => new KbmBinding { Source = r.Source, Target = r.Target, Value = r.Value, Mode = r.Mode }).ToList();
        p.MouseToRightStick = _mouseStick.IsChecked == true;
    }

    private void Save()
    {
        StoreRows();
        try
        {
            App.Runtime.Kbm.Apply(InputUi.Clone(_work));
            _status.Text = $"Perfil \"{_work.ActiveProfile}\" aplicado ({Current.Bindings.Count} associações).";
        }
        catch (ArgumentException ex) { _status.Text = "Não salvo: " + ex.Message; }
    }

    private void Capture(Row? target)
    {
        _status.Text = "Pressione a tecla, o botão do mouse ou gire a roda… (Esc no teclado também é aceito)";
        App.Runtime.Kbm.CaptureNext(src => Dispatcher.BeginInvoke(() =>
        {
            if (target is null)
            {
                var row = new Row { Source = src, Target = KbmTarget.A };
                _rows.Add(row);
                _grid.SelectedItem = row;
                _grid.ScrollIntoView(row);
                _status.Text = $"{src.Display} adicionado — escolha o destino e clique em Salvar e aplicar.";
            }
            else
            {
                target.Source = src;
                _grid.Items.Refresh();
                _status.Text = $"Origem trocada para {src.Display}.";
            }
        }));
    }

    private void CaptureToggleKey()
    {
        _toggleKey.Text = "Pressione a nova tecla de ativação…";
        App.Runtime.Kbm.CaptureNext(src => Dispatcher.BeginInvoke(() =>
        {
            if (src.Kind != KbmSourceKind.Key) { _status.Text = "A tecla de ativação precisa ser do teclado."; UpdateToggleKey(); return; }
            _work.OutputToggleKey = src.Code;
            UpdateToggleKey();
            _status.Text = "Clique em Salvar e aplicar para confirmar a tecla.";
        }));
    }

    private void UpdateToggleKey() =>
        _toggleKey.Text = $"Tecla que liga/desliga o Controle Virtual de qualquer lugar: {KeyNames.Name(_work.OutputToggleKey)}";

    private void NewProfile(bool duplicate)
    {
        StoreRows();
        var name = Prompt.Ask("Novo perfil", "Nome do perfil:", duplicate ? Current.Name + " (cópia)" : "Novo perfil");
        if (string.IsNullOrWhiteSpace(name)) return;
        if (_work.Profiles.Any(p => p.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))) { _status.Text = "Já existe um perfil com esse nome."; return; }
        var p = duplicate ? InputUi.Clone(Current) : KbmProfile.CreateDefault();
        p.Name = name.Trim();
        _work.Profiles.Add(p);
        _work.ActiveProfile = p.Name;
        LoadProfiles();
    }

    private void Rename()
    {
        StoreRows();
        var name = Prompt.Ask("Renomear perfil", "Novo nome:", Current.Name)?.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        if (_work.Profiles.Any(p => p != Current && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) { _status.Text = "Já existe um perfil com esse nome."; return; }
        Current.Name = name;
        _work.ActiveProfile = name;
        LoadProfiles();
    }

    private void DeleteProfile()
    {
        if (_work.Profiles.Count == 1) { _status.Text = "É preciso manter pelo menos um perfil."; return; }
        _work.Profiles.Remove(Current);
        _work.ActiveProfile = _work.Profiles[0].Name;
        LoadProfiles();
        _status.Text = "Perfil removido — clique em Salvar e aplicar para confirmar.";
    }

    private void Live()
    {
        var rt = App.Runtime;
        var held = rt.Kbm.Held();
        _held.Text = "Pressionado: " + (held.Count == 0 ? "nada" : string.Join(", ", held.Select(h => h.Display)));
        // While the virtual controller runs it owns Compose (it advances the mouse window); show its output instead.
        var frame = rt.Controller.State is Zeus.Controller.OutputState.Running or Zeus.Controller.OutputState.Paused
            ? rt.Controller.Stats().LastFrame
            : rt.Kbm.Compose(_timer.Interval.TotalSeconds);
        _frame.Show(frame);
    }
}
