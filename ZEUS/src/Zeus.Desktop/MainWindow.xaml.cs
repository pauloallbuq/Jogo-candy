using Zeus.Desktop.Views.Input;
using Zeus.Desktop.Views.Manage;
using System.Windows;
using System.Windows.Controls;
using Zeus.Desktop.Services;
using Zeus.Desktop.Views;

namespace Zeus.Desktop;

public partial class MainWindow : Window
{
    private sealed record Page(string Key, int Phase, Func<FrameworkElement>? Factory);

    // The 13 sections requested. Phase = when the section becomes functional (0 = available now).
    private static readonly Page[] Pages =
    [
        new("Dashboard", 0, () => new DashboardView()),
        new("DeviceManager", 0, () => new DeviceManagerView()),
        new("KeyboardMouse", 0, () => new KeyboardMouseView()),
        new("VirtualController", 0, () => new VirtualControllerView()),
        new("Sensitivity", 0, () => new SensitivityView()),
        new("Calibration", 0, () => new CalibrationView()),
        new("Profiles", 0, () => new ProfilesView()),
        new("GamePacks", 0, () => new GamePacksView()),
        new("Scripts", 0, () => new ScriptStudioView()),
        new("Monitor", 0, () => new MonitorView()),
        new("Performance", 0, () => new PerformanceView()),
        new("Settings", 0, () => new SettingsView()),
        new("Logs", 0, () => new LogsView()),
    ];

    private readonly Dictionary<string, FrameworkElement> _cache = new();

    public MainWindow()
    {
        InitializeComponent();
        BuildNav();
        Nav.SelectedIndex = 0;
    }

    public void BuildNav()
    {
        int sel = Math.Max(Nav.SelectedIndex, 0);
        Nav.Items.Clear();
        _cache.Clear();
        for (int i = 0; i < Pages.Length; i++)
            Nav.Items.Add(new ListBoxItem { Content = $"{i + 1,2}.  {Strings.Get(Pages[i].Key)}", Tag = Pages[i] });
        Nav.SelectedIndex = sel;
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedItem is not ListBoxItem { Tag: Page p }) return;
        if (!_cache.TryGetValue(p.Key, out var view))
        {
            view = p.Factory?.Invoke() ?? new PlannedView(Strings.Get(p.Key), p.Phase);
            _cache[p.Key] = view;
        }
        Host.Content = view;
    }
}
