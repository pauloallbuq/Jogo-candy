using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;
using Zeus.Scripts.Analysis;
using Zeus.Scripts.Editing;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Import;
using Zeus.Scripts.Syntax;

using Control = System.Windows.Controls.Control;
using TextSearch = Zeus.Scripts.Editing.TextSearch;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>
/// Code editor: highlighting, line numbers, autocomplete, live syntax errors, formatting, find/replace,
/// undo history, autosave of a draft every 2 s, and a side-by-side comparison with any saved version.
/// </summary>
internal sealed class EditorTab : StudioTab
{
    private readonly DockPanel _root = new();
    private readonly TextEditor _editor = NewEditor(readOnly: false);
    private readonly TextEditor _compare = NewEditor(readOnly: true);
    private readonly Grid _split = new();
    private readonly ComboBox _compareVersion = new() { Width = 200, Margin = new Thickness(0, 0, 8, 8) };
    private readonly ListBox _errors = new() { Height = 110 };
    private readonly TextBlock _status = Ui.Muted();
    private readonly ErrorLineRenderer _errorLines = new();

    private readonly TextBox _find = Ui.Input("", 200);
    private readonly TextBox _replace = Ui.Input("", 200);
    private readonly CheckBox _case = new() { Content = "Aa", ToolTip = "Diferenciar maiúsculas", Margin = new Thickness(0, 0, 8, 8), VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _word = new() { Content = "Palavra", ToolTip = "Palavra inteira", Margin = new Thickness(0, 0, 8, 8), VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _regex = new() { Content = ".*", ToolTip = "Expressão regular", Margin = new Thickness(0, 0, 8, 8), VerticalAlignment = VerticalAlignment.Center };
    private readonly WrapPanel _findBar;

    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _lint = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private CompletionWindow? _completion;
    private ScriptLanguage _language = ScriptLanguage.PlainText;
    private string? _loadedEntry;
    private bool _syncing, _draftPending;

    public override string Title => "Editor";
    public override FrameworkElement View => _root;

    public EditorTab(StudioSession session) : base(session)
    {
        foreach (var cb in new[] { _case, _word, _regex }) cb.SetResourceReference(Control.ForegroundProperty, "Text");
        Ui.Theme(_compareVersion);
        Ui.Theme(_errors);

        var bar = Ui.Toolbar(
            Ui.Button("Salvar versão", (_, _) => SaveVersion(), accent: true),
            Ui.Button("Desfazer", (_, _) => _editor.Undo()),
            Ui.Button("Refazer", (_, _) => _editor.Redo()),
            Ui.Button("Formatar", (_, _) => Format()),
            Ui.Button("Localizar/Substituir", (_, _) => ToggleFind()),
            Ui.Button("Analisar", (_, _) => { try { Session.Analyze(); } catch (Exception ex) { Ui.Error("Análise", ex); } }),
            new TextBlock { Text = "Comparar com:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 8) },
            _compareVersion);
        ((TextBlock)bar.Children[^2]).SetResourceReference(TextBlock.ForegroundProperty, "Text");

        _findBar = Ui.Toolbar(_find, Ui.Button("◀", (_, _) => FindNext(true)), Ui.Button("▶", (_, _) => FindNext(false)),
                              _case, _word, _regex, _replace, Ui.Button("Substituir", (_, _) => ReplaceOne()), Ui.Button("Substituir tudo", (_, _) => ReplaceAll()));
        _findBar.Visibility = Visibility.Collapsed;
        _find.KeyDown += (_, e) => { if (e.Key == Key.Enter) { FindNext(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); e.Handled = true; } };

        var top = new StackPanel();
        top.Children.Add(bar);
        top.Children.Add(_findBar);
        DockPanel.SetDock(top, Dock.Top);
        _root.Children.Add(top);

        var bottom = new StackPanel();
        bottom.Children.Add(_status);
        bottom.Children.Add(_errors);
        DockPanel.SetDock(bottom, Dock.Bottom);
        _root.Children.Add(bottom);

        _split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        _split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        _split.Children.Add(_editor);
        var splitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent };
        Grid.SetColumn(splitter, 1);
        _split.Children.Add(splitter);
        Grid.SetColumn(_compare, 2);
        _split.Children.Add(_compare);
        _root.Children.Add(_split);

        _editor.TextArea.TextView.BackgroundRenderers.Add(_errorLines);
        _editor.TextChanged += (_, _) => OnTextChanged();
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.TextArea.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control) { ShowCompletion(force: true); e.Handled = true; }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { ToggleFind(show: true); e.Handled = true; }
            else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { SaveVersion(); e.Handled = true; }
        };
        _errors.MouseDoubleClick += (_, _) => { if (_errors.SelectedItem is ListBoxItem { Tag: SourceSpan s }) GoTo(s); };
        _compareVersion.SelectionChanged += (_, _) => UpdateCompare();

        _autosave.Tick += (_, _) => FlushDraft();
        _lint.Tick += (_, _) => { _lint.Stop(); Lint(); };
        _root.Loaded += (_, _) => _autosave.Start();
        _root.Unloaded += (_, _) => { _autosave.Stop(); FlushDraft(); };
    }

    private static TextEditor NewEditor(bool readOnly)
    {
        var e = new TextEditor
        {
            ShowLineNumbers = true, IsReadOnly = readOnly, FontFamily = Ui.Mono, FontSize = 13,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(4), BorderThickness = new Thickness(1),
        };
        e.Options.ConvertTabsToSpaces = true;
        e.Options.IndentationSize = 4;
        e.Options.HighlightCurrentLine = !readOnly;
        e.SetResourceReference(Control.BackgroundProperty, "Surface");
        e.SetResourceReference(Control.ForegroundProperty, "Text");
        e.SetResourceReference(Control.BorderBrushProperty, "Border");
        e.SetResourceReference(TextEditor.LineNumbersForegroundProperty, "TextMuted");
        return e;
    }

    public override void Refresh()
    {
        var entry = Session.Entry;
        _editor.IsEnabled = entry is not null;
        if (entry is null)
        {
            _syncing = true; _editor.Text = ""; _syncing = false;
            _status.Text = "Nenhum script aberto. Use a aba Importar ou a Biblioteca.";
            _loadedEntry = null;
            return;
        }
        if (_editor.Text != Session.Content)
        {
            _syncing = true;
            _editor.Document.Text = Session.Content;
            if (_loadedEntry != entry.Id) _editor.Document.UndoStack.ClearAll(); // a different script: separate history
            _syncing = false;
        }
        if (_loadedEntry != entry.Id || _language != entry.Language)
        {
            _language = entry.Language;
            _editor.SyntaxHighlighting = Highlighting.For(_language);
            _compare.SyntaxHighlighting = _editor.SyntaxHighlighting;
            _loadedEntry = entry.Id;
            _compareVersion.Items.Clear();
            _compareVersion.Items.Add(new ComboBoxItem { Content = "(nenhuma)", Tag = 0 });
            foreach (var v in entry.Versions.OrderByDescending(v => v.Number))
                _compareVersion.Items.Add(new ComboBoxItem { Content = $"v{v.Number} · {v.CreatedAt.LocalDateTime:g}", Tag = v.Number });
            _compareVersion.SelectedIndex = 0;
        }
        Lint();
    }

    public override void Leaving() => FlushDraft();

    // ---------- text sync, autosave, lint ----------
    private void OnTextChanged()
    {
        if (_syncing || Session.Entry is null) return;
        _draftPending = true;
        Session.SetContent(_editor.Text, this);
        _lint.Stop();
        _lint.Start();
    }

    private void FlushDraft()
    {
        if (!_draftPending) return;
        _draftPending = false;
        try { Session.SaveDraft(); _status.Text = $"Rascunho salvo automaticamente às {DateTime.Now:T}."; }
        catch (Exception ex) { App.Runtime.Logger.For("Scripts").Error("Falha ao salvar rascunho.", ex); }
    }

    private void Lint()
    {
        if (Session.Entry is null) return;
        AnalysisReport report;
        try { report = ScriptAnalyzer.Analyze(_editor.Text, _language); }
        catch (Exception ex) { _status.Text = "Analisador falhou: " + ex.Message; return; }

        _errors.Items.Clear();
        foreach (var d in report.Diagnostics.OrderBy(d => d.Span.Offset))
            _errors.Items.Add(Item($"{d.Span.Line}:{d.Span.Column}  {Sev(d.Severity)} {d.Code}: {d.Message}", d.Span, d.Severity == DiagnosticSeverity.Error ? "Bad" : "Warn"));
        foreach (var f in report.Findings.Where(f => f.Kind != FindingKind.Syntax))
            _errors.Items.Add(Item($"{f.Span.Line}:{f.Span.Column}  {Sev(f.Severity)} {f.Kind}: {f.Message}", f.Span, "Warn"));
        foreach (var v in report.PolicyViolations)
            _errors.Items.Add(Item($"{v.Span.Line}:{v.Span.Column}  BLOQUEADO {v.Rule}: {v.Message}", v.Span, "Bad"));

        _errorLines.Lines = report.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Span.Line)
            .Concat(report.PolicyViolations.Select(v => v.Span.Line)).ToHashSet();
        _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
        int errors = report.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);
        _status.Text = $"{_language} · {_editor.Document.LineCount} linhas · {errors} erro(s) · {report.Findings.Count} aviso(s)"
                       + (report.IsBlocked ? " · contém automação de combate (conversão bloqueada)" : "") + " · duplo clique num item para ir à linha";
    }

    private static string Sev(DiagnosticSeverity s) => s switch { DiagnosticSeverity.Error => "ERRO", DiagnosticSeverity.Warning => "aviso", _ => "info" };

    private static ListBoxItem Item(string text, SourceSpan span, string brush)
    {
        var i = new ListBoxItem { Content = text, Tag = span, FontFamily = Ui.Mono };
        i.SetResourceReference(Control.ForegroundProperty, brush);
        return i;
    }

    private void GoTo(SourceSpan s)
    {
        if (s.Line < 1 || s.Line > _editor.Document.LineCount) return;
        int offset = Math.Clamp(s.Offset, 0, _editor.Document.TextLength);
        _editor.Select(offset, Math.Clamp(s.Length, 0, _editor.Document.TextLength - offset));
        _editor.ScrollTo(s.Line, Math.Max(1, s.Column));
        _editor.Focus();
    }

    // ---------- commands ----------
    private void SaveVersion()
    {
        if (Session.Entry is null) return;
        try
        {
            int v = Session.SaveVersion("Salvo no editor");
            _draftPending = false;
            _status.Text = $"Versão v{v} salva.";
            _loadedEntry = null; // reload the version list
            Refresh();
        }
        catch (Exception ex) { Ui.Error("Salvar", ex); }
    }

    private void Format()
    {
        if (Session.Entry is null) return;
        var formatted = CodeFormatter.Format(_editor.Text, _language);
        if (formatted == _editor.Text) { _status.Text = "Já formatado."; return; }
        _editor.Document.Replace(0, _editor.Document.TextLength, formatted); // undoable
        _status.Text = "Código formatado (Desfazer reverte).";
    }

    private void ToggleFind(bool? show = null)
    {
        bool visible = show ?? _findBar.Visibility != Visibility.Visible;
        _findBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible)
        {
            if (_editor.SelectionLength > 0 && !_editor.SelectedText.Contains('\n')) _find.Text = _editor.SelectedText;
            _find.Focus();
            _find.SelectAll();
        }
    }

    private SearchOptions Options => new(_case.IsChecked == true, _word.IsChecked == true, _regex.IsChecked == true);

    private void FindNext(bool backwards)
    {
        try
        {
            int from = backwards ? _editor.SelectionStart : _editor.SelectionStart + Math.Max(_editor.SelectionLength, 0);
            if (!backwards && _editor.SelectionLength == 0) from = _editor.CaretOffset;
            var m = TextSearch.FindNext(_editor.Text, _find.Text, Options, from, backwards);
            if (m is not { } match) { _status.Text = "Nada encontrado."; return; }
            _editor.Select(match.Offset, match.Length);
            var loc = _editor.Document.GetLocation(match.Offset);
            _editor.ScrollTo(loc.Line, loc.Column);
            _status.Text = $"{TextSearch.FindAll(_editor.Text, _find.Text, Options).Count} ocorrência(s).";
        }
        catch (ArgumentException ex) { _status.Text = "Busca inválida: " + ex.Message; }
    }

    private void ReplaceOne()
    {
        try
        {
            var text = _editor.Text;
            var current = TextSearch.FindAll(text, _find.Text, Options).FirstOrDefault(m => m.Offset == _editor.SelectionStart && m.Length == _editor.SelectionLength);
            if (current.Length > 0)
            {
                var replacement = TextSearch.ReplacementFor(text, current, _find.Text, _replace.Text, Options);
                _editor.Document.Replace(current.Offset, current.Length, replacement);
                _editor.Select(current.Offset + replacement.Length, 0);
            }
            FindNext(false);
        }
        catch (ArgumentException ex) { _status.Text = "Busca inválida: " + ex.Message; }
    }

    private void ReplaceAll()
    {
        try
        {
            var (result, count) = TextSearch.ReplaceAll(_editor.Text, _find.Text, _replace.Text, Options);
            if (count > 0) _editor.Document.Replace(0, _editor.Document.TextLength, result);
            _status.Text = $"{count} substituição(ões).";
        }
        catch (ArgumentException ex) { _status.Text = "Busca inválida: " + ex.Message; }
    }

    private void UpdateCompare()
    {
        int version = _compareVersion.SelectedItem is ComboBoxItem { Tag: int v } ? v : 0;
        bool on = version > 0 && Session.EntryId is not null;
        _split.ColumnDefinitions[1].Width = new GridLength(on ? 6 : 0);
        _split.ColumnDefinitions[2].Width = on ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        _compare.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on) _compare.Text = Session.Library.ReadVersion(Session.EntryId!, version);
    }

    // ---------- autocomplete ----------
    private void OnTextEntered(object sender, TextCompositionEventArgs e)
    {
        if (e.Text.Length == 1 && (char.IsLetter(e.Text[0]) || e.Text[0] == '_')) ShowCompletion(force: false);
    }

    private void ShowCompletion(bool force)
    {
        if (_completion is not null) return;
        int caret = _editor.CaretOffset;
        var text = _editor.Text;
        var prefix = Completion.WordBefore(text, caret);
        if (prefix.Length < (force ? 1 : 2)) return;
        var words = _language == ScriptLanguage.Gpc ? GpcCatalog.CompletionWords : [];
        var candidates = Completion.Candidates(prefix, words, text);
        if (candidates.Count == 0) return;

        _completion = new CompletionWindow(_editor.TextArea) { StartOffset = caret - prefix.Length, EndOffset = caret };
        foreach (var c in candidates) _completion.CompletionList.CompletionData.Add(new Word(c, Describe(c)));
        _completion.CompletionList.SelectItem(prefix);
        _completion.Closed += (_, _) => _completion = null;
        _completion.Show();
    }

    private static string Describe(string w) =>
        GpcCatalog.Builtins.TryGetValue(w, out var b) ? $"{b.Signature}\n{b.Description}\n{b.Category} · {b.Support}"
        : GpcCatalog.TryControl(w, out var c) ? $"Controle → {c}"
        : GpcCatalog.Constants.TryGetValue(w, out var v) ? $"Constante = {v}"
        : "Identificador do documento";

    private sealed class Word(string text, string description) : ICompletionData
    {
        public ImageSource? Image => null;
        public string Text { get; } = text;
        public object Content => Text;
        public object Description { get; } = description;
        public double Priority => 0;
        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs) =>
            textArea.Document.Replace(completionSegment, Text);
    }

    /// <summary>Tints lines that contain errors or blocked code.</summary>
    private sealed class ErrorLineRenderer : IBackgroundRenderer
    {
        private static readonly Brush Fill = Freeze(new SolidColorBrush(Color.FromArgb(0x40, 0xE5, 0x48, 0x4D)));
        public HashSet<int> Lines { get; set; } = new();
        public KnownLayer Layer => KnownLayer.Background;

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (Lines.Count == 0 || !textView.VisualLinesValid) return;
            foreach (var vl in textView.VisualLines)
            {
                if (!Lines.Contains(vl.FirstDocumentLine.LineNumber)) continue;
                double y = vl.VisualTop - textView.ScrollOffset.Y;
                drawingContext.DrawRectangle(Fill, null, new Rect(0, y, textView.ActualWidth, vl.Height));
            }
        }

        private static Brush Freeze(Brush b) { b.Freeze(); return b; }
    }
}
