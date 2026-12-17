using System.Windows;
using System.Windows.Controls;
using Zeus.Scripts.Conversion;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Modules;

using Control = System.Windows.Controls.Control;
using TextSearch = Zeus.Scripts.Editing.TextSearch;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>Converter: GPC → ZEUS IR with a per-item report and the original next to the result.</summary>
internal sealed class ConverterTab(StudioSession session) : StudioTab(session)
{
    private readonly DockPanel _root = new();

    public override string Title => "Conversor";
    public override FrameworkElement View => _root;

    public override void Refresh()
    {
        _root.Children.Clear();
        if (Session.Entry is null) { _root.Children.Add(NoScript()); return; }

        var head = new StackPanel();
        head.Children.Add(Ui.Muted("Pipeline: importador → parser → AST → detector de funções → verificação de compatibilidade → ZEUS IR. " +
                                   "Comandos desconhecidos ou dependentes do hardware Cronus são omitidos e listados — nunca inventados."));
        head.Children.Add(Ui.Toolbar(Ui.Button("Converter para ZEUS IR", (_, _) => Run(), accent: true)));
        DockPanel.SetDock(head, Dock.Top);
        _root.Children.Add(head);

        var c = Session.Conversion;
        if (c is null)
        {
            var r = Session.Report;
            var msg = Session.Entry.Language != Zeus.Scripts.Import.ScriptLanguage.Gpc
                ? "Somente GPC é convertido. Este script pode ser analisado nas abas Analisador e Funções."
                : r is { IsBlocked: true } ? "O script contém automação de combate; a conversão será recusada."
                : "Ainda não convertido.";
            _root.Children.Add(Ui.Muted(msg));
            return;
        }

        var summary = new StackPanel();
        summary.Children.Add(Ui.Status(c.Summary, c.Status switch
        {
            ConversionStatus.Complete => "Ok", ConversionStatus.Partial => "Warn", _ => "Bad",
        }));
        DockPanel.SetDock(summary, Dock.Top);
        _root.Children.Add(summary);

        var items = Ui.Grid(("Estado", nameof(ConversionItem.Status), 0), ("Linha", nameof(ConversionItem.Line), 0), ("Original", nameof(ConversionItem.Original), 2),
                            ("Convertido", nameof(ConversionItem.Converted), 2), ("Observação", nameof(ConversionItem.Message), 2));
        items.ItemsSource = c.Items.OrderBy(i => i.Line).ToList();
        items.Height = 220;
        DockPanel.SetDock(items, Dock.Top);
        _root.Children.Add(items);

        var original = Ui.Code();
        original.Text = Numbered(Session.Content);
        var ir = Ui.Code();
        ir.Text = c.IrText ?? "(sem IR)";
        _root.Children.Add(Ui.SideBySide(original, ir, "Original (GPC)", "ZEUS IR (// gpc:N = linha de origem)"));
    }

    private static string Numbered(string text) =>
        string.Join('\n', text.Split('\n').Select((l, i) => $"{i + 1,4}  {l}"));

    private void Run()
    {
        try { Session.Convert(); }
        catch (Exception ex) { Ui.Error("Conversão", ex); }
    }
}

/// <summary>Module Generator: turns a conversion into a versioned native ZEUS module stored in the library.</summary>
internal sealed class ModuleTab(StudioSession session) : StudioTab(session)
{
    private readonly ScrollViewer _root = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public override string Title => "Módulo";
    public override FrameworkElement View => _root;

    public override void Refresh()
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        _root.Content = panel;
        var entry = Session.Entry;
        if (entry is null) { panel.Children.Add(NoScript()); return; }

        panel.Children.Add(Ui.Muted("O módulo gerado contém o ZEUS IR, parâmetros, configurações, dependências, compatibilidade e histórico de versões. " +
                                    "Ele é executado no sandbox (aba Sandbox). A execução no controle virtual depende da Fase 4 (Virtual Controller Engine)."));

        var name = Ui.Input(Session.Module?.Name ?? entry.Name, 260);
        var desc = Ui.Input(Session.Module?.Description ?? "", 420);
        var cat = new ComboBox { Width = 180, Margin = new Thickness(0, 0, 8, 8) };
        Ui.Theme(cat);
        cat.Items.Add("(automática)");
        foreach (var c in Enum.GetValues<FunctionCategory>()) cat.Items.Add(c);
        cat.SelectedItem = Session.Module?.Category is { } mc ? mc : "(automática)";
        var partial = new CheckBox { Content = "Permitir conversão parcial", Margin = new Thickness(0, 4, 8, 8) };
        partial.SetResourceReference(Control.ForegroundProperty, "Text");

        var form = new StackPanel();
        form.Children.Add(Label("Nome")); form.Children.Add(name);
        form.Children.Add(Label("Descrição")); form.Children.Add(desc);
        form.Children.Add(Label("Categoria")); form.Children.Add(cat);
        form.Children.Add(partial);
        form.Children.Add(Ui.Toolbar(Ui.Button(Session.Module is null ? "Gerar módulo" : "Gerar nova versão", (_, _) =>
        {
            try
            {
                var m = Session.Generate(new ModuleRequest(name.Text.Trim(), string.IsNullOrWhiteSpace(desc.Text) ? null : desc.Text.Trim(),
                                                           cat.SelectedItem as FunctionCategory?, partial.IsChecked == true));
                MessageBox.Show($"Módulo {m.Id} v{m.Version} gerado.", "Script Studio", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { Ui.Error("Gerar módulo", ex); }
        }, accent: true)));
        panel.Children.Add(Ui.Card(form));

        var m = Session.Module;
        if (m is null) { panel.Children.Add(Ui.Muted("Nenhum módulo gerado para este script.")); return; }

        panel.Children.Add(Ui.H2($"{m.Name} — {m.Id} v{m.Version}"));
        panel.Children.Add(Ui.Status($"Compatibilidade: {m.Compatibility.Status} (origem {m.Compatibility.SourceLanguage})", m.Compatibility.Status == "Complete" ? "Ok" : "Warn"));
        panel.Children.Add(Ui.Muted($"Categoria {m.Category} · SHA-256 da fonte {m.SourceSha256[..Math.Min(16, m.SourceSha256.Length)]}… · " +
                                    $"dependências: {(m.Dependencies.Count == 0 ? "nenhuma" : string.Join(", ", m.Dependencies))}"));
        foreach (var o in m.Compatibility.OmittedItems) panel.Children.Add(Ui.Status("Omitido: " + o, "Warn"));
        foreach (var n in m.Compatibility.Notes) panel.Children.Add(Ui.Muted("• " + n));
        if (m.Settings.Count > 0) panel.Children.Add(Ui.Muted("Configurações: " + string.Join(", ", m.Settings.Select(kv => $"{kv.Key} = {kv.Value}"))));

        var hist = Ui.Grid(("Quando", "At", 0), ("Versão", "Version", 0), ("Alteração", "Change", 2));
        hist.ItemsSource = m.History.OrderByDescending(h => h.At).Select(h => new { At = h.At.LocalDateTime.ToString("g"), h.Version, h.Change }).ToList();
        hist.MaxHeight = 180;
        panel.Children.Add(Ui.H2("Histórico de versões do módulo"));
        panel.Children.Add(hist);

        var ir = Ui.Code();
        ir.Text = Zeus.Scripts.IR.IrPrinter.Print(m.Ir);
        ir.Height = 320;
        panel.Children.Add(Ui.H2("ZEUS IR"));
        panel.Children.Add(ir);
    }

    private static TextBlock Label(string text)
    {
        var t = new TextBlock { Text = text, Margin = new Thickness(0, 0, 0, 2) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        return t;
    }
}
