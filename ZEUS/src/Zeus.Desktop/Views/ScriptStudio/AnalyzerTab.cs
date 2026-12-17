using System.Windows;
using System.Windows.Controls;
using Zeus.Scripts.Analysis;
using Zeus.Scripts.Syntax;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>Analyzer: summary, combat-policy result, diagnostics/findings, symbols, events and the AST.</summary>
internal sealed class AnalyzerTab(StudioSession session) : StudioTab(session)
{
    private readonly ScrollViewer _root = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public override string Title => "Analisador";
    public override FrameworkElement View => _root;

    public override void Refresh()
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        _root.Content = panel;
        if (Session.Entry is null) { panel.Children.Add(NoScript()); return; }
        panel.Children.Add(Ui.Toolbar(Ui.Button("Analisar novamente", (_, _) => Run(), accent: true)));

        var r = Session.EnsureReport();
        if (r is null) return;

        panel.Children.Add(Ui.Muted(
            $"Linguagem: {r.Language} · {r.Functions.Count} função(ões) · {r.Symbols.Count} símbolo(s) · {r.Conditionals} condicional(is) · {r.Loops} laço(s) · " +
            $"{r.Events.Count} evento(s) · dependências: {(r.Dependencies.Count == 0 ? "nenhuma" : string.Join(", ", r.Dependencies))}"));
        if (r.Language != Zeus.Scripts.Import.ScriptLanguage.Gpc)
            panel.Children.Add(Ui.Muted("Lua/JavaScript são analisados estruturalmente (funções, variáveis, condicionais, laços, dependências). " +
                                        "Construções fora desse subconjunto aparecem como trechos não reconhecidos — nada é presumido."));

        if (r.IsBlocked)
        {
            panel.Children.Add(Ui.Status("Automação de combate detectada — conversão e geração de módulo bloqueadas.", "Bad"));
            var g = Ui.Grid(("Regra", nameof(PolicyViolation.Rule), 0), ("Linha", "Span.Line", 0), ("Descrição", nameof(PolicyViolation.Message), 2), ("Código", nameof(PolicyViolation.Code), 2));
            g.ItemsSource = r.PolicyViolations;
            g.MaxHeight = 220;
            panel.Children.Add(g);
        }
        else panel.Children.Add(Ui.Status("Política de uso: nenhuma automação de combate encontrada.", "Ok"));

        panel.Children.Add(Ui.H2($"Erros e avisos ({r.Diagnostics.Count + r.Findings.Count})"));
        var diag = Ui.Grid(("Linha", "Line", 0), ("Tipo", "Kind", 0), ("Gravidade", "Severity", 0), ("Mensagem", "Message", 3));
        diag.ItemsSource = r.Diagnostics.Select(d => new { d.Span.Line, Kind = d.Code, d.Severity, d.Message })
            .Concat(r.Findings.Select(f => new { f.Span.Line, Kind = f.Kind.ToString(), f.Severity, f.Message }))
            .OrderBy(x => x.Line).ToList();
        diag.MaxHeight = 260;
        panel.Children.Add(diag);

        panel.Children.Add(Ui.H2($"Variáveis, constantes e defines ({r.Symbols.Count})"));
        var sym = Ui.Grid(("Nome", nameof(SymbolInfo.Name), 1), ("Tipo", nameof(SymbolInfo.Kind), 0), ("Declarado como", nameof(SymbolInfo.Type), 0),
                          ("Valor", nameof(SymbolInfo.Value), 1), ("Global", nameof(SymbolInfo.IsGlobal), 0), ("Escopo", nameof(SymbolInfo.Scope), 1), ("Linha", "Span.Line", 0));
        sym.ItemsSource = r.Symbols;
        sym.MaxHeight = 260;
        panel.Children.Add(sym);

        panel.Children.Add(Ui.H2($"Eventos ({r.Events.Count})"));
        var ev = Ui.Grid(("Evento", nameof(EventInfo.Kind), 0), ("Detalhe", nameof(EventInfo.Detail), 2), ("Onde", nameof(EventInfo.Where), 1), ("Linha", "Span.Line", 0));
        ev.ItemsSource = r.Events;
        ev.MaxHeight = 220;
        panel.Children.Add(ev);

        panel.Children.Add(Ui.H2("Árvore sintática (AST)"));
        if (r.Ast is null) panel.Children.Add(Ui.Muted("Sem AST para este formato."));
        else
        {
            var tree = new TreeView { MinHeight = 240, MaxHeight = 480 };
            Ui.Theme(tree);
            tree.Items.Add(TreeItem(r.Ast, expand: true));
            panel.Children.Add(tree);
        }
    }

    private void Run()
    {
        try { Session.Analyze(); }
        catch (Exception ex) { Ui.Error("Análise", ex); }
    }

    /// <summary>Children are created on expand, so very large scripts stay responsive.</summary>
    private static TreeViewItem TreeItem(Node node, bool expand = false)
    {
        var item = new TreeViewItem { Header = $"{node.Label}   · linha {node.Span.Line}", Tag = node };
        item.SetResourceReference(Control.ForegroundProperty, node is UnknownNode ? "Warn" : "Text");
        if (node.Children.Any())
        {
            item.Items.Add(new TreeViewItem { Header = "…" });
            item.Expanded += (_, e) =>
            {
                if (!ReferenceEquals(e.OriginalSource, item) || item.Items.Count != 1 || item.Items[0] is not TreeViewItem { Tag: null }) return;
                item.Items.Clear();
                foreach (var c in node.Children.Take(2000)) item.Items.Add(TreeItem(c));
            };
        }
        if (expand) item.IsExpanded = true;
        return item;
    }
}

/// <summary>Function detector: every function, combo and entry point with category, parameters and compatibility.</summary>
internal sealed class FunctionsTab(StudioSession session) : StudioTab(session)
{
    private readonly DockPanel _root = new();

    public override string Title => "Funções";
    public override FrameworkElement View => _root;

    public override void Refresh()
    {
        _root.Children.Clear();
        if (Session.Entry is null) { _root.Children.Add(NoScript()); return; }
        var r = Session.EnsureReport();
        if (r is null) return;

        var head = new StackPanel();
        var byCat = r.Functions.GroupBy(f => f.Category).Select(g => $"{g.Key}: {g.Count()}");
        head.Children.Add(Ui.Muted($"{r.Functions.Count} detectada(s) · {string.Join(" · ", byCat)}"));
        head.Children.Add(Ui.Muted("Categoria = inferida dos comandos usados. Compatibilidade: Full (converte igual), Partial (converte com diferenças/omissões), " +
                                   "Incompatible (depende do hardware Cronus ou de comandos desconhecidos), Blocked (automação de combate), AnalysisOnly (Lua/JS)."));
        DockPanel.SetDock(head, Dock.Top);
        _root.Children.Add(head);

        var detail = Ui.Muted();
        DockPanel.SetDock(detail, Dock.Bottom);
        _root.Children.Add(detail);

        var g = Ui.Grid(("Nome", "Name", 1), ("Tipo", "Kind", 0), ("Categoria", "Category", 0), ("Parâmetros", "Params", 1), ("Comandos", "Builtins", 2),
                        ("Dependências", "Deps", 1), ("Compatibilidade", "Compatibility", 0), ("Convertível", "Convertible", 0), ("Linha", "Line", 0));
        g.ItemsSource = r.Functions.Select(f => new
        {
            f.Name, f.Kind, f.Category,
            Params = string.Join(", ", f.Parameters.Select((p, i) => i < f.Defaults.Count && f.Defaults[i] is { } d ? $"{p} = {d}" : p)),
            Builtins = string.Join(", ", f.BuiltinsUsed), Deps = string.Join(", ", f.Dependencies),
            f.Compatibility, Convertible = f.Convertible ? "sim" : "não", Line = f.Span.Line, Info = f,
        }).ToList();
        g.SelectionChanged += (_, _) =>
        {
            var info = g.SelectedItem?.GetType().GetProperty("Info")?.GetValue(g.SelectedItem) as FunctionInfo;
            detail.Text = info is null ? "" : $"{info.Name}: {info.Description}" + (string.IsNullOrEmpty(info.Notes) ? "" : $" — {info.Notes}");
        };
        _root.Children.Add(g);
    }
}
