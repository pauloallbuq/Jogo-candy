using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;
using Zeus.Core.Modules;
using Zeus.Scripts;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.IR;
using Zeus.Scripts.Library;
using Zeus.Scripts.Modules;
using Zeus.Scripts.Sandbox;

namespace Zeus.IntegrationTests;

/// <summary>
/// Runs the real Zeus.ScriptHost child process (copied next to the test assembly by the project reference).
/// </summary>
public class ScriptSandboxTests
{
    private static IrModule Module(List<IrStmt> main, params IrVariable[] vars) => new()
    {
        Name = "it",
        Variables = vars.ToList(),
        Main = main,
    };

    private static IrModule InfiniteLoop() => Module([new IrLoop(new IrConst(1), [new IrAssign("x", null, "+=", new IrConst(1))], [], false)],
        new IrVariable("x", 1, [0], false, false));

    private static SandboxRequest Request(IrModule m, int frames, int maxSteps = 100_000, int maxArray = 65_536) => new()
    {
        Module = m,
        Frames = Enumerable.Range(0, frames).Select(_ => new SandboxFrame { DtMs = 10, Inputs = new() { ["A"] = 100 } }).ToList(),
        MaxStepsPerTick = maxSteps,
        MaxArrayLength = maxArray,
    };

    [Fact]
    public void Host_is_deployed_next_to_the_application()
    {
        Assert.NotNull(new SandboxRunner().FindHost());
    }

    [Fact]
    public async Task Runs_module_in_child_process_and_returns_outputs()
    {
        // output[B] = input[A] / 2
        var m = Module([new IrSetOutput(new IrConst((int)Control.B), new IrBinary("/", new IrGet(new IrConst((int)Control.A), ReadMode.Input), new IrConst(2)))]);
        var r = await new SandboxRunner().RunAsync(Request(m, 5));
        Assert.Equal(SandboxStatus.Ok, r.Status);
        Assert.Equal(0, r.ExitCode);
        Assert.Equal(5, r.Response!.Ticks);
        Assert.All(r.Response.Outputs, o => Assert.Equal(50, o["B"]));
    }

    [Fact]
    public async Task Runtime_errors_are_reported_with_tick()
    {
        var r = await new SandboxRunner().RunAsync(Request(InfiniteLoop(), 3));
        Assert.Equal(SandboxStatus.RuntimeError, r.Status);
        Assert.Equal("BUDGET", r.Response!.ErrorCode);
        Assert.Equal(0, r.Response.FailedAtTick);
    }

    [Fact]
    public async Task Timeout_kills_the_process()
    {
        var runner = new SandboxRunner(new SandboxOptions { Timeout = TimeSpan.FromMilliseconds(800) });
        // Each tick runs a 200 000-iteration loop (well under the 10 M step budget) and there are 100 000 ticks:
        // the run can only end by the timeout, however fast the machine is.
        var main = new List<IrStmt>
        {
            new IrAssign("x", null, "=", new IrConst(0)),
            new IrLoop(new IrBinary("<", new IrVar("x"), new IrConst(200_000)), [new IrAssign("x", null, "+=", new IrConst(1))], [], false),
        };
        var r = await runner.RunAsync(Request(Module(main, new IrVariable("x", 1, [0], false, false)), 100_000, maxSteps: 10_000_000));
        Assert.Equal(SandboxStatus.Timeout, r.Status);
        Assert.InRange(r.ElapsedMs, 700, 10_000);
    }

    [Fact]
    public async Task Memory_limit_stops_the_script()
    {
        var runner = new SandboxRunner(new SandboxOptions { MemoryLimitMb = 64, Timeout = TimeSpan.FromSeconds(20) });
        // Three arrays of 50 M ints (≈ 600 MB) against a 64 MB limit.
        var vars = Enumerable.Range(0, 3).Select(i => new IrVariable("a" + i, 50_000_000, [], false, true)).ToArray();
        var r = await runner.RunAsync(Request(Module([], vars), 1, maxArray: 100_000_000));
        Assert.Equal(SandboxStatus.MemoryLimit, r.Status);
    }

    [Fact]
    public async Task Cancellation_stops_immediately()
    {
        var runner = new SandboxRunner(new SandboxOptions { Timeout = TimeSpan.FromSeconds(30) });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var r = await runner.RunAsync(Request(InfiniteLoop(), 100_000, maxSteps: 10_000_000), cts.Token);
        Assert.Equal(SandboxStatus.Cancelled, r.Status);
        Assert.True(r.ElapsedMs < 5_000, $"took {r.ElapsedMs} ms");
    }

    [Fact]
    public async Task Missing_host_is_reported()
    {
        var runner = new SandboxRunner(new SandboxOptions { HostDirectory = Path.GetTempPath() });
        var r = await runner.RunAsync(Request(Module([]), 1));
        Assert.Equal(SandboxStatus.HostMissing, r.Status);
    }

    [Fact]
    public async Task Script_studio_full_pipeline_inside_module_host()
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-it-" + Guid.NewGuid()));
        paths.EnsureCreated();
        var events = new EventBus();
        var imported = new List<ScriptImported>();
        var generated = new List<ScriptModuleGenerated>();
        using var s1 = events.Subscribe<ScriptImported>(imported.Add);
        using var s2 = events.Subscribe<ScriptModuleGenerated>(generated.Add);
        var host = new ModuleHost(new ZeusLogger(), events, paths);
        var studio = new ScriptStudio();
        host.Register(studio);
        await host.StartAllAsync();
        Assert.Equal(ModuleState.Running, host.GetState(ScriptStudio.ModuleId));

        const string source = """
            int scale = 50;
            main {
                set_val(PS4_LX, get_val(PS4_LX) * scale / 100);
            }
            """;
        var file = Path.Combine(paths.Root, "half.gpc");
        await File.WriteAllTextAsync(file, source);
        var (doc, entry) = studio.ImportFile(file);
        Assert.Equal(Zeus.Scripts.Import.ScriptLanguage.Gpc, doc.Language);

        var report = studio.Analyze(entry.Id, doc.Content);
        var conversion = studio.Convert(entry.Id, report);
        var module = studio.GenerateModule(entry.Id, doc.Content, report, conversion, new ModuleRequest("Metade"));
        Assert.Equal("1.0.0", module.Version);
        Assert.Equal(LibraryItemKind.Module, studio.Library.Get(entry.Id)!.Kind);

        var r = await studio.RunSandboxAsync(module, "30ms LX=-80", null, CancellationToken.None);
        Assert.Equal(SandboxStatus.Ok, r.Status);
        Assert.All(r.Response!.Outputs, o => Assert.Equal(-40, o["LX"]));

        // Parameter override reaches the child process.
        r = await studio.RunSandboxAsync(module, "10ms LX=-80", new Dictionary<string, int> { ["scale"] = 25 }, CancellationToken.None);
        Assert.Equal(-20, r.Response!.Outputs[0]["LX"]);

        Assert.Single(imported);
        Assert.Single(generated);
        await host.StopAllAsync();
    }
}
