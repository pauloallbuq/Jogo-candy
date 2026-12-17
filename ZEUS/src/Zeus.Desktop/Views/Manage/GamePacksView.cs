using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Zeus.Desktop.Views.ScriptStudio;
using Zeus.GamePacks;

namespace Zeus.Desktop.Views.Manage;

/// <summary>GamePack Manager: built-in and installed packs, details/notes, apply, install, export, uninstall.</summary>
public sealed class GamePacksView : DockPanel
{
    private sealed record Row(string Id, string Game, string Name, string Version, string Controller, string Origin);

    private readonly DataGrid _grid = Ui.Grid(("Jogo", nameof(Row.Game), 1), ("Pacote", nameof(Row.Name), 2), ("Versão", nameof(Row.Version), 0.5),
                                              ("Controle virtual", nameof(Row.Controller), 1), ("Origem", nameof(Row.Origin), 0.7));
    private readonly TextBlock _details = Ui.Muted();
    private readonly TextBlock _status = Ui.Muted();

    private static GamePackManager Gm => App.Runtime.GamePacks;

    public GamePacksView()
    {
        var top = new StackPanel();
        top.Children.Add(Ui.H1(Services.Strings.Get("GamePacks")));
        top.Children.Add(Ui.Muted("Pacotes por jogo com perfis prontos e orientações. Aplicar adiciona os perfis ao Profile Manager com troca automática pelo jogo."));
        top.Children.Add(Ui.Toolbar(
            Ui.Button("Aplicar e ativar", (_, _) => Do(id => $"Perfis: {string.Join(", ", Gm.Apply(id, activateFirst: true))} (ativado o primeiro)."), accent: true),
            Ui.Button("Aplicar (só adicionar perfis)", (_, _) => Do(id => $"Perfis adicionados: {string.Join(", ", Gm.Apply(id))}.")),
            Ui.Button("Instalar de arquivo…", (_, _) => Install()),
            Ui.Button("Exportar…", (_, _) => Do(Export)),
            Ui.Button("Remover", (_, _) => Do(id => { Gm.Uninstall(id); return "Removido."; }))));
        SetDock(top, Dock.Top);
        Children.Add(top);
        var bottom = new StackPanel();
        bottom.Children.Add(_details);
        bottom.Children.Add(_status);
        var card = Ui.Card(bottom);
        SetDock(card, Dock.Bottom);
        Children.Add(card);
        Children.Add(_grid);

        _grid.SelectionChanged += (_, _) => ShowDetails();
        Action refresh = () => Dispatcher.BeginInvoke(Refresh);
        Loaded += (_, _) => { Gm.Changed += refresh; Refresh(); };
        Unloaded += (_, _) => Gm.Changed -= refresh;
    }

    private string? Selected => (_grid.SelectedItem as Row)?.Id;

    private void Refresh()
    {
        var rows = Gm.All.Select(p => new Row(p.Id, p.Game, p.Name, p.Version, p.VirtualControllerAllowed ? "Permitido" : "Bloqueado (KB&M)", p.BuiltIn ? "Interno" : "Instalado")).ToList();
        _grid.ItemsSource = rows;
        if (rows.Count > 0) _grid.SelectedIndex = 0;
    }

    private void ShowDetails()
    {
        var p = Gm.All.FirstOrDefault(x => x.Id == Selected);
        if (p is null) { _details.Text = ""; return; }
        _details.Text = $"{p.Name} {p.Version}{(p.Author is null ? "" : " — " + p.Author)}\n{p.Description}\n" +
                        $"Executáveis: {string.Join(", ", p.Processes.Select(x => x + ".exe"))}\n" +
                        $"Perfis: {string.Join(", ", p.Profiles.Select(x => x.Name))}\n\n" +
                        string.Join("\n", p.Notes.Select(n => "• " + n));
    }

    private void Do(Func<string, string> action)
    {
        if (Selected is not { } id) { _status.Text = "Selecione um GamePack."; return; }
        try { var m = action(id); if (m.Length > 0) _status.Text = m; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException) { _status.Text = ex.Message; }
    }

    private string Export(string id)
    {
        var dlg = new SaveFileDialog { FileName = id + GamePackManager.Extension, Filter = "GamePack ZEUS (*.zeuspack.json)|*.zeuspack.json" };
        if (dlg.ShowDialog() != true) return "";
        Gm.Export(id, dlg.FileName);
        return "Exportado para " + dlg.FileName;
    }

    private void Install()
    {
        var dlg = new OpenFileDialog { Filter = "GamePack ZEUS (*.zeuspack.json;*.json)|*.zeuspack.json;*.json" };
        if (dlg.ShowDialog() != true) return;
        try { var p = Gm.Install(dlg.FileName); _status.Text = $"Instalado: {p.Name} {p.Version}."; }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or System.Text.Json.JsonException) { _status.Text = "Não instalado: " + ex.Message; }
    }
}
