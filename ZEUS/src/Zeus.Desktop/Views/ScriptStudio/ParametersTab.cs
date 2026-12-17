using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Zeus.Scripts.Analysis;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>
/// Parameter Manager: one control per detected parameter (slider, checkbox, input or select). Values are stored on
/// the library entry and, when a module exists, in the module settings used by the sandbox.
/// </summary>
internal sealed class ParametersTab(StudioSession session) : StudioTab(session)
{
    private readonly ScrollViewer _root = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public override string Title => "Parâmetros";
    public override FrameworkElement View => _root;

    public override void Refresh()
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        _root.Content = panel;
        if (Session.Entry is null) { panel.Children.Add(NoScript()); return; }
        var r = Session.EnsureReport();
        if (r is null) return;

        panel.Children.Add(Ui.Muted("Parâmetros são valores de configuração detectados no script (defines e variáveis globais usadas como ajuste). " +
                                    "Limites marcados como \"do script\" vêm de verificações no próprio código; os demais são estimados."));
        panel.Children.Add(Ui.Toolbar(Ui.Button("Restaurar padrões", (_, _) => Session.ResetParameters())));
        if (r.Parameters.Count == 0) { panel.Children.Add(Ui.Muted("Nenhum parâmetro configurável encontrado.")); return; }

        var values = Session.ParameterValues;
        foreach (var p in r.Parameters)
        {
            var current = values.TryGetValue(p.Name, out var v) ? v : p.DefaultValue;
            var row = new StackPanel();
            var title = Ui.H2(p.Name);
            title.Margin = new Thickness(0, 0, 0, 2);
            row.Children.Add(title);
            row.Children.Add(Ui.Muted($"{p.Ui} · padrão {p.DefaultValue} · origem: {p.Source} (linha {p.Span.Line})" +
                                      (p.Min is not null ? $" · limites {p.Min}–{p.Max} ({(p.LimitsExplicit ? "do script" : "estimados")})" : "")));
            row.Children.Add(Editor(p, current));
            panel.Children.Add(Ui.Card(row));
        }
    }

    private FrameworkElement Editor(ScriptParameter p, string current)
    {
        switch (p.Ui)
        {
            case UiControlKind.Checkbox:
            {
                bool on = current is "1" or "true" or "True";
                var cb = new CheckBox { Content = "Ativado", IsChecked = on };
                cb.SetResourceReference(Control.ForegroundProperty, "Text");
                cb.Click += (_, _) => Session.SetParameter(p.Name, cb.IsChecked == true ? "1" : "0");
                return cb;
            }
            case UiControlKind.Select:
            {
                var combo = new ComboBox { Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
                Ui.Theme(combo);
                foreach (var o in p.Options) combo.Items.Add(o);
                combo.SelectedItem = p.Options.Contains(current) ? current : p.DefaultValue;
                combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is string s) Session.SetParameter(p.Name, s); };
                return combo;
            }
            case UiControlKind.Slider:
            {
                double min = p.Min ?? 0, max = p.Max ?? 100;
                double.TryParse(current, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
                var panel = new DockPanel();
                var box = Ui.Input(current, 90);
                DockPanel.SetDock(box, Dock.Right);
                var slider = new Slider
                {
                    Minimum = Math.Min(min, value), Maximum = Math.Max(max, value), Value = value, TickFrequency = p.Step ?? 1,
                    IsSnapToTickEnabled = true, Margin = new Thickness(0, 4, 12, 0),
                };
                slider.ValueChanged += (_, _) =>
                {
                    var s = ((int)Math.Round(slider.Value)).ToString(CultureInfo.InvariantCulture);
                    if (box.Text != s) box.Text = s;
                };
                box.LostFocus += (_, _) => Commit();
                box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Commit(); };
                slider.PreviewMouseUp += (_, _) => Commit();
                void Commit()
                {
                    if (!int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) { box.Text = ((int)slider.Value).ToString(CultureInfo.InvariantCulture); return; }
                    if (p.LimitsExplicit && p.Min is { } lo && p.Max is { } hi) n = (int)Math.Clamp(n, lo, hi);
                    box.Text = n.ToString(CultureInfo.InvariantCulture);
                    if (n >= slider.Minimum && n <= slider.Maximum) slider.Value = n;
                    Session.SetParameter(p.Name, box.Text);
                }
                panel.Children.Add(box);
                panel.Children.Add(slider);
                return panel;
            }
            default:
            {
                var box = Ui.Input(current, 260);
                box.HorizontalAlignment = HorizontalAlignment.Left;
                box.LostFocus += (_, _) => Session.SetParameter(p.Name, box.Text);
                return box;
            }
        }
    }
}
