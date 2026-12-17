using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Zeus.Desktop.Views.ScriptStudio;
using Zeus.Profiles;

namespace Zeus.Desktop.Views.Manage;

/// <summary>Profile Manager: list, activate, save current, rename, duplicate, delete, import/export, auto-switch processes.</summary>
public sealed class ProfilesView : DockPanel
{
    private sealed record Row(string Name, string Game, string Mode, string AutoSwitch, string Active, string Updated);

    private readonly DataGrid _grid = Ui.Grid(("Perfil", nameof(Row.Name), 2), ("Jogo", nameof(Row.Game), 1), ("Controle virtual", nameof(Row.Mode), 1.3),
                                              ("Troca automática", nameof(Row.AutoSwitch), 2), ("Ativo", nameof(Row.Active), 0.5), ("Atualizado", nameof(Row.Updated), 1));
    private readonly TextBlock _status = Ui.Muted();
    private readonly TextBox _desc = Ui.Input("", 420);
    private readonly TextBox _procs = Ui.Input("", 420);
    private readonly CheckBox _kbmOnly = new() { Content = "Somente teclado e mouse (desliga o controle virtual ao ativar)", VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _auto = new() { Content = "Trocar de perfil automaticamente pelo jogo em primeiro plano", VerticalAlignment = VerticalAlignment.Center };

    private static ProfileManager Pm => App.Runtime.Profiles;

    public ProfilesView()
    {
        _kbmOnly.SetResourceReference(Control.ForegroundProperty, "Text");
        _auto.SetResourceReference(Control.ForegroundProperty, "Text");
        var top = new StackPanel();
        top.Children.Add(Ui.H1(Services.Strings.Get("Profiles")));
        top.Children.Add(Ui.Muted("Um perfil guarda Sensibilidade, mapeamento de Teclado & Mouse e configuração do Controle Virtual. " +
                                  "Ativar aplica tudo de uma vez."));
        top.Children.Add(Ui.Toolbar(
            Ui.Button("Ativar", (_, _) => Do(n => { Pm.Activate(n); return $"Perfil \"{n}\" ativado."; }), accent: true),
            Ui.Button("Salvar configuração atual como novo…", (_, _) => SaveCurrent(null)),
            Ui.Button("Atualizar com a configuração atual", (_, _) => Do(n => { SaveCurrent(n); return $"\"{n}\" atualizado."; })),
            Ui.Button("Duplicar", (_, _) => Do(n => { var c = Pm.Get(n)!; return $"Criado \"{Pm.Add(c)}\"."; })),
            Ui.Button("Renomear…", (_, _) => Do(n => { var nn = Prompt.Ask("Renomear", "Novo nome:", n); if (nn is null) return ""; Pm.Rename(n, nn.Trim()); return "Renomeado."; })),
            Ui.Button("Excluir", (_, _) => Do(n => { if (MessageBox.Show($"Excluir \"{n}\"? (fica uma cópia em backups)", "ZEUS", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return ""; Pm.Delete(n); return "Excluído."; })),
            Ui.Button("Importar…", (_, _) => Import()),
            Ui.Button("Exportar…", (_, _) => Do(Export))));
        top.Children.Add(_auto);
        SetDock(top, Dock.Top);
        Children.Add(top);

        var edit = new StackPanel();
        edit.Children.Add(Ui.H2("Detalhes do perfil selecionado"));
        edit.Children.Add(Ui.Toolbar(new TextBlock { Text = "Descrição:", Width = 230 }, _desc));
        edit.Children.Add(Ui.Toolbar(new TextBlock { Text = "Executáveis (troca automática, separados por ;):", Width = 230, TextWrapping = TextWrapping.Wrap }, _procs));
        edit.Children.Add(_kbmOnly);
        edit.Children.Add(Ui.Toolbar(Ui.Button("Salvar detalhes", (_, _) => Do(SaveDetails))));
        edit.Children.Add(_status);
        var card = Ui.Card(edit);
        SetDock(card, Dock.Bottom);
        Children.Add(card);
        Children.Add(_grid);

        _auto.IsChecked = Pm.AutoSwitch;
        _auto.Click += (_, _) => Pm.AutoSwitch = _auto.IsChecked == true;
        _grid.SelectionChanged += (_, _) => ShowSelected();
        Action refresh = () => Dispatcher.BeginInvoke(Refresh);
        Loaded += (_, _) => { Pm.Changed += refresh; Refresh(); };
        Unloaded += (_, _) => Pm.Changed -= refresh;
    }

    private string? Selected => (_grid.SelectedItem as Row)?.Name;

    private void Refresh()
    {
        var sel = Selected;
        var active = Pm.ActiveProfile;
        var rows = Pm.All.Select(p => new Row(p.Name, p.Game ?? "", p.KeyboardMouseOnly ? "Desligado (KB&M)" : p.Controller.Source.ToString(),
            string.Join(", ", p.AutoSwitchProcesses), string.Equals(p.Name, active, StringComparison.OrdinalIgnoreCase) ? "●" : "",
            p.UpdatedAt.LocalDateTime.ToString("g"))).ToList();
        _grid.ItemsSource = rows;
        _grid.SelectedItem = rows.FirstOrDefault(r => r.Name == sel) ?? rows.FirstOrDefault(r => r.Active != "");
    }

    private void ShowSelected()
    {
        var p = Selected is { } n ? Pm.Get(n) : null;
        _desc.Text = p?.Description ?? "";
        _procs.Text = p is null ? "" : string.Join("; ", p.AutoSwitchProcesses);
        _kbmOnly.IsChecked = p?.KeyboardMouseOnly ?? false;
    }

    private void Do(Func<string, string> action)
    {
        if (Selected is not { } n) { _status.Text = "Selecione um perfil."; return; }
        try { var msg = action(n); if (msg.Length > 0) _status.Text = msg; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or System.Text.Json.JsonException) { _status.Text = ex.Message; }
    }

    private void SaveCurrent(string? name)
    {
        try
        {
            name ??= Prompt.Ask("Novo perfil", "Nome do perfil:", "Meu perfil")?.Trim();
            if (string.IsNullOrEmpty(name)) return;
            var p = Pm.Capture(name);
            if (Pm.Get(name) is { } old) { p.Game = old.Game; p.Description = old.Description; p.AutoSwitchProcesses = old.AutoSwitchProcesses; p.KeyboardMouseOnly = old.KeyboardMouseOnly; }
            Pm.Save(p);
            _status.Text = $"Perfil \"{name}\" salvo.";
        }
        catch (ArgumentException ex) { _status.Text = ex.Message; }
    }

    private string SaveDetails(string n)
    {
        var p = Pm.Get(n)!;
        p.Description = _desc.Text.Trim();
        p.AutoSwitchProcesses = _procs.Text.Split(';', ',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        p.KeyboardMouseOnly = _kbmOnly.IsChecked == true;
        Pm.Save(p);
        return "Detalhes salvos.";
    }

    private string Export(string n)
    {
        var dlg = new SaveFileDialog { FileName = n + ProfileManager.Extension, Filter = "Perfil ZEUS (*.zeusprofile.json)|*.zeusprofile.json" };
        if (dlg.ShowDialog() != true) return "";
        Pm.Export(n, dlg.FileName);
        return "Exportado para " + dlg.FileName;
    }

    private void Import()
    {
        var dlg = new OpenFileDialog { Filter = "Perfil ZEUS (*.zeusprofile.json;*.json)|*.zeusprofile.json;*.json" };
        if (dlg.ShowDialog() != true) return;
        try { _status.Text = $"Importado como \"{Pm.Import(dlg.FileName)}\"."; }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or System.Text.Json.JsonException) { _status.Text = "Não importado: " + ex.Message; }
    }
}
