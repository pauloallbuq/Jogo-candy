using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Zeus.Scripts.Import;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>Import by file, paste or drag-and-drop; shows language detection, integrity check and a preview.</summary>
internal sealed class ImportTab : StudioTab
{
    private readonly Action<Type> _go;
    private readonly DockPanel _root = new() { AllowDrop = true };
    private readonly TextBox _paste = Ui.Code(readOnly: false);
    private readonly TextBox _pasteName = Ui.Input("colado", 220);
    private readonly StackPanel _result = new();
    private readonly TextBox _preview = Ui.Code();

    public override string Title => "Importar";
    public override FrameworkElement View => _root;

    public ImportTab(StudioSession session, Action<Type> go) : base(session)
    {
        _go = go;
        var top = new StackPanel();
        top.Children.Add(Ui.Muted("Formatos: .gpc, .txt, .json, .lua, .js (até 2 MB). Arraste um arquivo para esta área, escolha um arquivo ou cole o código. " +
                                  "O conteúdo é apenas lido e analisado — nunca executado no processo do ZEUS."));
        top.Children.Add(Ui.Toolbar(Ui.Button("Escolher arquivo…", (_, _) => PickFile(), accent: true)));

        var pasteBox = new DockPanel { Height = 180 };
        var pasteBar = Ui.Toolbar(new TextBlock { Text = "Nome: ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 8) },
                                  _pasteName, Ui.Button("Importar texto colado", (_, _) => ImportPaste()));
        ((TextBlock)pasteBar.Children[0]).SetResourceReference(TextBlock.ForegroundProperty, "Text");
        DockPanel.SetDock(pasteBar, Dock.Bottom);
        pasteBox.Children.Add(pasteBar);
        pasteBox.Children.Add(_paste);
        top.Children.Add(Ui.Titled("Colar código", pasteBox));
        top.Children.Add(_result);
        DockPanel.SetDock(top, Dock.Top);
        _root.Children.Add(top);
        _root.Children.Add(Ui.Titled("Pré-visualização", _preview));

        _root.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        _root.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) foreach (var f in files) ImportFile(f);
            else if (e.Data.GetData(DataFormats.UnicodeText) is string text) { _paste.Text = text; ImportPaste(); }
            e.Handled = true;
        };
        // The paste box handles its own text drops; files dropped on it still import.
        _paste.PreviewDragOver += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } };
    }

    public override void Refresh() { }

    private void PickFile()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Scripts (*.gpc;*.txt;*.json;*.lua;*.js)|*.gpc;*.txt;*.json;*.lua;*.js|Todos os arquivos (*.*)|*.*",
            Multiselect = true,
        };
        if (dlg.ShowDialog() == true) foreach (var f in dlg.FileNames) ImportFile(f);
    }

    private void ImportFile(string path)
    {
        try { Show(Session.Studio.ImportFile(path)); }
        catch (Exception ex) when (ex is ScriptImportException or IOException or UnauthorizedAccessException)
        {
            ShowError($"{Path.GetFileName(path)}: {ex.Message}");
        }
    }

    private void ImportPaste()
    {
        try { Show(Session.Studio.ImportPaste(_paste.Text, string.IsNullOrWhiteSpace(_pasteName.Text) ? null : _pasteName.Text.Trim())); }
        catch (ScriptImportException ex) { ShowError(ex.Message); }
    }

    private void ShowError(string message)
    {
        _result.Children.Clear();
        _result.Children.Add(Ui.Status("Importação recusada: " + message, "Bad"));
    }

    private void Show((ScriptDocument Document, Zeus.Scripts.Library.LibraryEntry Entry) imported)
    {
        var (doc, entry) = imported;
        _result.Children.Clear();
        var d = doc.Detection;
        _result.Children.Add(Ui.Status($"Importado: {doc.Name} → {entry.Name} (biblioteca, v{entry.CurrentVersion})", doc.Integrity.Ok ? "Ok" : "Warn"));
        _result.Children.Add(Ui.Muted($"Linguagem detectada: {d.Language} · confiança {d.Confidence:P0}" +
                                      (d.Evidence.Count > 0 ? " · indícios: " + string.Join("; ", d.Evidence.Take(6)) : "")));
        var i = doc.Integrity;
        _result.Children.Add(Ui.Muted($"Integridade: {(i.Ok ? "OK" : "com problemas")} · {i.Lines} linhas · {i.Characters:N0} caracteres · SHA-256 {i.Sha256[..16]}…"));
        foreach (var p in i.Problems) _result.Children.Add(Ui.Status("⚠ " + p, "Warn"));
        if (doc.Language is ScriptLanguage.Lua or ScriptLanguage.JavaScript or ScriptLanguage.Json or ScriptLanguage.PlainText)
            _result.Children.Add(Ui.Muted("Somente scripts GPC são convertidos para ZEUS IR. Lua/JS/JSON são analisados (estrutura, funções, parâmetros), não convertidos."));
        _result.Children.Add(Ui.Toolbar(Ui.Button("Abrir no Editor", (_, _) => { Session.Open(entry.Id); _go(typeof(EditorTab)); }, accent: true),
                                        Ui.Button("Analisar", (_, _) => { Session.Open(entry.Id); Session.Analyze(); _go(typeof(AnalyzerTab)); })));
        var lines = doc.Content.Split('\n');
        _preview.Text = string.Join('\n', lines.Take(400)) + (lines.Length > 400 ? $"\n… (+{lines.Length - 400} linhas)" : "");
        Session.NotifyLibraryChanged();
    }
}
