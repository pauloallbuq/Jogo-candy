using System.Windows;
using System.Windows.Controls;
using Zeus.Desktop.Views.ScriptStudio;

namespace Zeus.Desktop.Views;

/// <summary>
/// SCRIPT STUDIO section: import, edit, analyse, convert to ZEUS IR, generate modules, keep a library and
/// test modules in the out-of-process sandbox. Every tab works on the same <see cref="StudioSession"/>.
/// </summary>
public sealed class ScriptStudioView : DockPanel
{
    private readonly StudioSession _session;
    private readonly TabControl _tabs = new();
    private readonly List<(StudioTab Tab, TabItem Item)> _items = new();
    private readonly TextBlock _current = Ui.Muted();
    private readonly HashSet<StudioTab> _stale = new();

    public ScriptStudioView()
    {
        _session = new StudioSession(App.Runtime.Scripts);

        var header = new StackPanel();
        header.Children.Add(Ui.H1("Script Studio"));
        header.Children.Add(_current);
        SetDock(header, Dock.Top);
        Children.Add(header);

        if (App.Runtime.Modules.GetState(Zeus.Scripts.ScriptStudio.ModuleId) != Zeus.Core.Modules.ModuleState.Running)
        {
            Children.Add(Ui.Status("O módulo Script Studio não está ativo — veja Logs.", "Bad"));
            return;
        }

        var tabs = new StudioTab[]
        {
            new ImportTab(_session, Go),
            new EditorTab(_session),
            new AnalyzerTab(_session),
            new FunctionsTab(_session),
            new ParametersTab(_session),
            new ConverterTab(_session),
            new ModuleTab(_session),
            new LibraryTab(_session, Go),
            new SandboxTab(_session),
            new HistoryTab(_session),
        };
        foreach (var t in tabs)
        {
            var item = new TabItem { Header = t.Title, Content = t.View };
            _items.Add((t, item));
            _tabs.Items.Add(item);
            _stale.Add(t);
        }
        Ui.Theme(_tabs);
        _tabs.SelectionChanged += (_, e) => { if (e.Source == _tabs) RefreshSelected(); };
        Children.Add(_tabs);

        _session.Changed += source =>
        {
            UpdateHeader();
            foreach (var (t, _) in _items) if (!ReferenceEquals(t, source)) _stale.Add(t);
            RefreshSelected();
        };
        App.Runtime.Scripts.Library.Changed += OnLibraryChanged;
        Unloaded += (_, _) =>
        {
            foreach (var (t, _) in _items) t.Leaving();
        };
        _tabs.SelectedIndex = 0;
        UpdateHeader();
    }

    private void OnLibraryChanged() => Dispatcher.BeginInvoke(() =>
    {
        foreach (var (t, _) in _items) if (t is LibraryTab or HistoryTab) _stale.Add(t);
        RefreshSelected();
        UpdateHeader();
    });

    /// <summary>Switches to a tab by its type (used by Import → Editor, Library → Editor...).</summary>
    private void Go(Type tab)
    {
        var item = _items.FirstOrDefault(i => i.Tab.GetType() == tab).Item;
        if (item is not null) _tabs.SelectedItem = item;
    }

    private void RefreshSelected()
    {
        var sel = _items.FirstOrDefault(i => ReferenceEquals(i.Item, _tabs.SelectedItem));
        if (sel.Tab is null || !_stale.Remove(sel.Tab)) return;
        try { sel.Tab.Refresh(); }
        catch (Exception ex) { App.Runtime.Logger.For("Scripts").Error($"Falha ao atualizar a aba {sel.Tab.Title}.", ex); }
    }

    private void UpdateHeader()
    {
        var e = _session.Entry;
        _current.Text = e is null
            ? "Nenhum script aberto. Importe um arquivo ou abra um item da Biblioteca. Scripts importados nunca são executados no processo do ZEUS."
            : $"Aberto: {e.Name} · {e.Language} · v{e.CurrentVersion}{(_session.Dirty ? " · alterações não salvas (rascunho automático)" : "")}"
              + (e.ModuleId is null ? "" : $" · módulo {e.ModuleId} v{e.ModuleVersion}") + (e.LastStatus is null ? "" : $" · {e.LastStatus}");
    }
}
