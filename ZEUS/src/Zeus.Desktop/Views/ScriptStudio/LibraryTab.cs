using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Import;
using Zeus.Scripts.Library;

using Control = System.Windows.Controls.Control;
using TextSearch = Zeus.Scripts.Editing.TextSearch;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>Script library (ZEUS local storage): search, filters, favorites, tags, rename, export/import and delete with backup.</summary>
internal sealed class LibraryTab : StudioTab
{
    private readonly Action<Type> _go;
    private readonly DockPanel _root = new();
    private readonly TextBox _search = Ui.Input("", 220);
    private readonly ComboBox _kind = Filter<LibraryItemKind>();
    private readonly ComboBox _lang = Filter<ScriptLanguage>();
    private readonly ComboBox _cat = Filter<FunctionCategory>();
    private readonly CheckBox _fav = new() { Content = "Só favoritos", Margin = new Thickness(0, 4, 8, 8) };
    private readonly DataGrid _grid;
    private readonly TextBlock _info = Ui.Muted();

    public override string Title => "Biblioteca";
    public override FrameworkElement View => _root;

    public LibraryTab(StudioSession session, Action<Type> go) : base(session)
    {
        _go = go;
        _fav.SetResourceReference(Control.ForegroundProperty, "Text");
        var filters = Ui.Toolbar(_search, _kind, _lang, _cat, _fav);
        _search.TextChanged += (_, _) => Refresh();
        foreach (var c in new[] { _kind, _lang, _cat }) c.SelectionChanged += (_, _) => Refresh();
        _fav.Click += (_, _) => Refresh();

        var actions = Ui.Toolbar(
            Ui.Button("Abrir no Editor", (_, _) => Open(), accent: true),
            Ui.Button("★ Favorito", (_, _) => WithSelected(e => Session.Library.Update(e.Id, x => x.Favorite = !x.Favorite))),
            Ui.Button("Renomear", (_, _) => WithSelected(Rename)),
            Ui.Button("Tags", (_, _) => WithSelected(EditTags)),
            Ui.Button("Exportar…", (_, _) => WithSelected(Export)),
            Ui.Button("Importar pacote…", (_, _) => ImportBundle()),
            Ui.Button("Excluir", (_, _) => WithSelected(Delete)));

        var top = new StackPanel();
        top.Children.Add(Ui.Muted("Scripts importados, analisados, convertidos e módulos gerados — armazenados localmente em " + App.Runtime.Paths.Scripts));
        top.Children.Add(filters);
        top.Children.Add(actions);
        DockPanel.SetDock(top, Dock.Top);
        _root.Children.Add(top);
        DockPanel.SetDock(_info, Dock.Bottom);
        _root.Children.Add(_info);

        _grid = Ui.Grid(("★", "Fav", 0), ("Nome", "Name", 2), ("Linguagem", "Language", 0), ("Estado", "Kind", 0), ("Categoria", "Category", 0),
                        ("Versão", "Version", 0), ("Módulo", "Module", 1), ("Tags", "Tags", 1), ("Atualizado", "Updated", 0), ("Último resultado", "Status", 2));
        _grid.MouseDoubleClick += (_, _) => Open();
        _root.Children.Add(_grid);
    }

    private static ComboBox Filter<T>() where T : struct, Enum
    {
        var c = new ComboBox { Width = 140, Margin = new Thickness(0, 0, 8, 8) };
        Ui.Theme(c);
        c.Items.Add($"({typeof(T).Name}: todos)");
        foreach (var v in Enum.GetValues<T>()) c.Items.Add(v);
        c.SelectedIndex = 0;
        return c;
    }

    public override void Refresh()
    {
        if (_grid is null) return; // during construction
        var q = new LibraryQuery(_search.Text, _kind.SelectedItem as LibraryItemKind?, _lang.SelectedItem as ScriptLanguage?,
                                 _cat.SelectedItem as FunctionCategory?, _fav.IsChecked == true);
        var rows = Session.Library.Search(q).Select(e => new Row(e)).ToList();
        _grid.ItemsSource = rows;
        _info.Text = $"{rows.Count} de {Session.Library.Entries.Count} item(ns).";
    }

    private sealed class Row(LibraryEntry e)
    {
        public LibraryEntry Entry { get; } = e;
        public string Fav => Entry.Favorite ? "★" : "";
        public string Name => Entry.Name;
        public ScriptLanguage Language => Entry.Language;
        public LibraryItemKind Kind => Entry.Kind;
        public string Category => Entry.Category?.ToString() ?? "—";
        public string Version => $"v{Entry.CurrentVersion}";
        public string Module => Entry.ModuleId is null ? "—" : $"{Entry.ModuleId} v{Entry.ModuleVersion}";
        public string Tags => string.Join(", ", Entry.Tags);
        public string Updated => Entry.UpdatedAt.LocalDateTime.ToString("g");
        public string Status => Entry.LastStatus ?? "";
    }

    private void WithSelected(Action<LibraryEntry> action)
    {
        if (_grid.SelectedItem is not Row row) { _info.Text = "Selecione um item."; return; }
        try { action(row.Entry); Refresh(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or KeyNotFoundException)
        {
            Ui.Error("Biblioteca", ex);
        }
    }

    private void Open()
    {
        if (_grid.SelectedItem is not Row row) return;
        Session.SaveDraft();
        Session.Open(row.Entry.Id);
        _go(typeof(EditorTab));
    }

    private void Rename(LibraryEntry e)
    {
        var name = Prompt.Ask("Renomear", "Novo nome:", e.Name);
        if (!string.IsNullOrWhiteSpace(name)) Session.Library.Update(e.Id, x => x.Name = name.Trim(), "Renomeado", name.Trim());
    }

    private void EditTags(LibraryEntry e)
    {
        var tags = Prompt.Ask("Tags", "Tags separadas por vírgula:", string.Join(", ", e.Tags));
        if (tags is null) return;
        var list = tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        Session.Library.Update(e.Id, x => x.Tags = list, "Tags", string.Join(", ", list));
    }

    private void Export(LibraryEntry e)
    {
        var dlg = new SaveFileDialog { FileName = ModulesSlug(e.Name) + ".zeusscript.json", Filter = "Pacote de script ZEUS (*.zeusscript.json)|*.zeusscript.json" };
        if (dlg.ShowDialog() == true) { Session.Library.Export(e.Id, dlg.FileName); _info.Text = "Exportado para " + dlg.FileName; }
    }

    private static string ModulesSlug(string name) => Zeus.Scripts.Modules.ModuleGenerator.Slug(name);

    private void ImportBundle()
    {
        var dlg = new OpenFileDialog { Filter = "Pacote de script ZEUS (*.zeusscript.json;*.json)|*.zeusscript.json;*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var e = Session.Library.ImportBundle(dlg.FileName);
            _info.Text = $"Importado: {e.Name} ({e.Versions.Count} versão(ões)).";
            Refresh();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException) { Ui.Error("Importar pacote", ex); }
    }

    private void Delete(LibraryEntry e)
    {
        if (MessageBox.Show($"Excluir \"{e.Name}\"? Uma cópia fica em backups\\scripts.", "Biblioteca", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Session.Library.Delete(e.Id);
        Session.Closed(e.Id);
    }
}

/// <summary>Minimal text prompt dialog.</summary>
internal static class Prompt
{
    public static string? Ask(string title, string label, string initial)
    {
        var box = Ui.Input(initial, 320);
        var ok = new Button { Content = "OK", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancelar", IsCancel = true, Width = 80 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(16) };
        var l = new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 6) };
        l.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        panel.Children.Add(l);
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        var w = new Window
        {
            Title = title, Content = panel, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Application.Current.MainWindow,
        };
        w.SetResourceReference(Control.BackgroundProperty, "Bg");
        ok.Click += (_, _) => w.DialogResult = true;
        box.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return w.ShowDialog() == true ? box.Text : null;
    }
}
