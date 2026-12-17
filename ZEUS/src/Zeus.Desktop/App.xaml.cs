using System.Windows;
using System.Windows.Threading;
using Zeus.Core.Configuration;
using Zeus.Desktop.Services;

namespace Zeus.Desktop;

public partial class App : Application
{
    public static ZeusRuntime Runtime { get; private set; } = null!;
    private static Mutex? _singleInstance;

    protected override async void OnStartup(StartupEventArgs e)
    {
        _singleInstance = new Mutex(true, @"Local\ZEUS.SingleInstance", out bool created);
        if (!created)
        {
            MessageBox.Show("ZEUS já está em execução.", "ZEUS");
            Shutdown();
            return;
        }

        base.OnStartup(e);
        Runtime = new ZeusRuntime();
        var log = Runtime.Logger.For("ZEUS");
        log.Info($"ZEUS {typeof(App).Assembly.GetName().Version} starting. Data: {Runtime.Paths.Root}");

        // Crash recovery: every unhandled exception is logged; UI exceptions are contained when possible.
        DispatcherUnhandledException += (_, a) => { log.Error("Unhandled UI exception.", a.Exception); a.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, a) => log.Error("Unhandled exception.", a.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, a) => { log.Error("Unobserved task exception.", a.Exception); a.SetObserved(); };

        Strings.Language = Runtime.Settings.Current.Language;
        ApplyTheme(Runtime.Settings.Current.Theme);

        var window = new MainWindow();
        if (e.Args.Contains("--minimized") || Runtime.Settings.Current.StartMinimized)
            window.WindowState = WindowState.Minimized;
        window.Show();

        await Runtime.StartAsync();
    }

    public static void ApplyTheme(AppTheme theme)
    {
        var dicts = Current.Resources.MergedDictionaries;
        dicts[0] = new ResourceDictionary
        {
            Source = new Uri(theme == AppTheme.Light ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative)
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Runtime?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _singleInstance?.ReleaseMutex();
        base.OnExit(e);
    }
}
