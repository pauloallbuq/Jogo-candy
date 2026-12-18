using Zeus.Scripts.Sandbox;

namespace Zeus.Desktop;

/// <summary>Entry point: the WPF app, or the script sandbox child process when started with --script-host.</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == ScriptHostEntry.Argument)
            return ScriptHostEntry.Run(Console.In, Console.Out, Console.Error);

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
