using System.IO;
using System.Windows;
using System.Windows.Threading;
using Zeus.Core.Configuration;
using Zeus.Desktop.Services;

namespace Zeus.Desktop;

public partial class App : Application
{
    public static ZeusRuntime Runtime { get; private set; } = null!;
    private static Mutex? _singleInstance;
    private static bool _ownsMutex;

    protected override async void OnStartup(StartupEventArgs e)
    {
        // Registered first: any failure from here on is reported, never a silent exit.
        DispatcherUnhandledException += (_, a) =>
        {
            Log("Unhandled UI exception.", a.Exception);
            a.Handled = true;
            if (Runtime is null) Fatal(a.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, a) =>
        {
            Log("Unhandled exception.", a.ExceptionObject as Exception);
            if (a.IsTerminating) WriteCrashFile(a.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (_, a) => { Log("Unobserved task exception.", a.Exception); a.SetObserved(); };

        bool smoke = e.Args.Contains("--smoke-test");
        try
        {
            _singleInstance = new Mutex(true, @"Local\ZEUS.SingleInstance", out bool created);
            _ownsMutex = created;
            if (!created && !smoke)
            {
                MessageBox.Show("ZEUS já está em execução (veja a bandeja/barra de tarefas ou o Gerenciador de Tarefas).", "ZEUS");
                Shutdown();
                return;
            }

            base.OnStartup(e);
            Runtime = new ZeusRuntime();
            var log = Runtime.Logger.For("ZEUS");
            log.Info($"ZEUS {typeof(App).Assembly.GetName().Version} starting. Data: {Runtime.Paths.Root}");

            Strings.Language = Runtime.Settings.Current.Language;
            ApplyTheme(Runtime.Settings.Current.Theme);

            var window = new MainWindow();
            if (!smoke && (e.Args.Contains("--minimized") || Runtime.Settings.Current.StartMinimized))
                window.WindowState = WindowState.Minimized;
            window.Show();

            await Runtime.StartAsync();

            if (smoke)
            {
                // CI check: the real app started, the window opened, every module reports its state.
                // Also runs the script sandbox, which re-launches this executable as its child host.
                var sandbox = await Runtime.Scripts.Sandbox.RunAsync(new Zeus.Scripts.Sandbox.SandboxRequest
                {
                    Module = new Zeus.Scripts.IR.IrModule { Name = "smoke" },
                    Frames = [new(), new(), new()],
                });
                var report = string.Join(Environment.NewLine, Runtime.Modules.GetStatuses()
                    .Select(m => $"{m.Id}\t{m.State}\t{m.LastError}"))
                    + $"{Environment.NewLine}sandbox\t{sandbox.Status}\t{sandbox.Message} {sandbox.Stderr}";
                File.WriteAllText(Path.Combine(Runtime.Paths.Logs, "smoke-test.txt"), report);
                bool ok = Runtime.Modules.GetStatuses().All(m => m.State == Zeus.Core.Modules.ModuleState.Running)
                          && sandbox.Status == Zeus.Scripts.Sandbox.SandboxStatus.Ok && sandbox.Response?.Outputs.Count == 3;
                Shutdown(ok ? 0 : 2);
            }
        }
        catch (Exception ex)
        {
            Log("Startup failed.", ex);
            if (smoke) { WriteCrashFile(ex); Shutdown(1); }
            else Fatal(ex);
        }
    }

    private static void Log(string message, Exception? ex)
    {
        try { Runtime?.Logger.For("ZEUS").Error(message, ex); } catch { /* logging must never throw here */ }
    }

    /// <summary>Writes the error next to the logs (or in %TEMP%) and returns the file path.</summary>
    private static string WriteCrashFile(Exception? ex)
    {
        string text = $"{DateTime.Now:O}{Environment.NewLine}ZEUS {typeof(App).Assembly.GetName().Version}{Environment.NewLine}" +
                      $"{Environment.OSVersion} / .NET {Environment.Version}{Environment.NewLine}{ex}";
        foreach (var dir in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZEUS", "logs"), Path.GetTempPath() })
        {
            try
            {
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, "startup-error.txt");
                File.WriteAllText(file, text);
                return file;
            }
            catch (Exception) { /* try the next location */ }
        }
        return "(não foi possível gravar o arquivo)";
    }

    private void Fatal(Exception ex)
    {
        var file = WriteCrashFile(ex);
        MessageBox.Show($"O ZEUS não conseguiu iniciar.\n\n{ex.GetType().Name}: {ex.Message}\n\nDetalhes salvos em:\n{file}",
                        "ZEUS — erro ao iniciar", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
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
        // Disposed on the thread pool: blocking the UI thread on async continuations that need it would deadlock
        // and leave ZEUS.exe running invisibly after the window closes.
        try
        {
            var rt = Runtime;
            if (rt is not null && !Task.Run(() => rt.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(5)))
                WriteCrashFile(new TimeoutException("Encerramento dos módulos passou de 5 s; saindo mesmo assim."));
        }
        catch (Exception ex) { WriteCrashFile(ex); }
        if (_ownsMutex) _singleInstance?.ReleaseMutex();
        base.OnExit(e);
    }
}
