using System.Windows;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>One tab of Script Studio. <see cref="Refresh"/> is called when the tab is shown after the session changed.</summary>
internal abstract class StudioTab(StudioSession session)
{
    protected StudioSession Session { get; } = session;
    public abstract string Title { get; }
    public abstract FrameworkElement View { get; }
    public abstract void Refresh();
    /// <summary>Called when the section is left (flush autosave etc.).</summary>
    public virtual void Leaving() { }

    protected static UIElement NoScript() => Ui.Muted("Nenhum script aberto. Use a aba Importar ou a Biblioteca.");
}
