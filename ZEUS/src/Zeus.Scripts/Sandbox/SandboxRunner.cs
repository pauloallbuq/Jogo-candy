using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using Zeus.Scripts.IR;

namespace Zeus.Scripts.Sandbox;

public enum SandboxStatus { Ok, RuntimeError, Timeout, MemoryLimit, Cancelled, Crashed, HostMissing }

public sealed record SandboxResult(SandboxStatus Status, SandboxResponse? Response, string Message, double ElapsedMs, int? ExitCode, string Stderr);

public sealed class SandboxOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);
    public int MemoryLimitMb { get; init; } = 128;
    /// <summary>Directory containing Zeus.ScriptHost; defaults to the application directory.</summary>
    public string? HostDirectory { get; init; }
    /// <summary>
    /// When Zeus.ScriptHost is not next to the app, run the current executable with this argument instead
    /// (the single-file ZEUS.exe hosts the sandbox itself with <see cref="ScriptHostEntry.Argument"/>).
    /// </summary>
    public string? SelfHostArgument { get; init; }
}

/// <summary>
/// Runs IR in a separate process (Zeus.ScriptHost), never in the ZEUS process.
/// Protections: wall-clock timeout, GC heap hard limit, working-set watchdog, a Windows Job Object
/// (process memory limit, no child processes, killed with ZEUS), an empty working directory and a minimal environment.
/// The IR itself has no file, network or process instructions. Cancellation kills the process immediately.
/// </summary>
public sealed class SandboxRunner(SandboxOptions? options = null)
{
    private readonly SandboxOptions _opt = options ?? new SandboxOptions();
    private static readonly JsonSerializerOptions Json = IrSerializer.Options;

    public string? FindHost()
    {
        var dir = _opt.HostDirectory ?? AppContext.BaseDirectory;
        var exe = Path.Combine(dir, OperatingSystem.IsWindows() ? "Zeus.ScriptHost.exe" : "Zeus.ScriptHost");
        if (File.Exists(exe)) return exe;
        return _opt.SelfHostArgument is not null && Environment.ProcessPath is { } self && File.Exists(self) ? self : null;
    }

    public async Task<SandboxResult> RunAsync(SandboxRequest request, CancellationToken ct = default)
    {
        var host = FindHost();
        if (host is null) return new SandboxResult(SandboxStatus.HostMissing, null, "Zeus.ScriptHost não encontrado ao lado do aplicativo.", 0, null, "");

        var workDir = Directory.CreateTempSubdirectory("zeus-sandbox-").FullName;
        var psi = new ProcessStartInfo(host)
        {
            Arguments = Path.GetFileNameWithoutExtension(host).Equals("Zeus.ScriptHost", StringComparison.OrdinalIgnoreCase) ? "" : _opt.SelfHostArgument ?? "",
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = workDir,
        };
        var keep = new[] { "SystemRoot", "windir", "PATH", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT(x86)" };
        var saved = keep.Select(k => (k, Environment.GetEnvironmentVariable(k))).Where(x => x.Item2 is not null).ToList();
        psi.Environment.Clear();
        foreach (var (k, v) in saved) psi.Environment[k] = v;
        psi.Environment["TEMP"] = workDir;
        psi.Environment["TMP"] = workDir;
        psi.Environment["HOME"] = workDir;
        psi.Environment["DOTNET_GCHeapHardLimit"] = ((long)_opt.MemoryLimitMb * 1024 * 1024).ToString("X");
        psi.Environment["DOTNET_gcServer"] = "0";
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        // A single-file host extracts its native libraries under TEMP: keep using the app's cache, not the sandbox folder.
        psi.Environment["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = Environment.GetEnvironmentVariable("DOTNET_BUNDLE_EXTRACT_BASE_DIR")
                                                          ?? Path.Combine(Path.GetTempPath(), ".net");

        var sw = Stopwatch.StartNew();
        using var proc = new Process { StartInfo = psi };
        IDisposable? job = null;
        try
        {
            proc.Start();
            if (OperatingSystem.IsWindows()) job = JobObject.Confine(proc, (long)_opt.MemoryLimitMb * 1024 * 1024 * 3);

            var stdout = proc.StandardOutput.ReadToEndAsync(CancellationToken.None);
            var stderr = proc.StandardError.ReadToEndAsync(CancellationToken.None);
            await using (var stdin = proc.StandardInput)
                await stdin.WriteAsync(JsonSerializer.Serialize(request, Json).AsMemory(), ct).ConfigureAwait(false);

            SandboxStatus? killed = null;
            long memLimit = (long)_opt.MemoryLimitMb * 1024 * 1024 * 3; // managed limit + runtime overhead
            while (!proc.HasExited)
            {
                if (ct.IsCancellationRequested) killed = SandboxStatus.Cancelled;
                else if (sw.Elapsed > _opt.Timeout) killed = SandboxStatus.Timeout;
                else
                {
                    try { proc.Refresh(); if (proc.WorkingSet64 > memLimit) killed = SandboxStatus.MemoryLimit; }
                    catch (InvalidOperationException) { }
                }
                if (killed is not null) { Kill(proc); break; }
                await Task.WhenAny(proc.WaitForExitAsync(CancellationToken.None), Task.Delay(20, CancellationToken.None)).ConfigureAwait(false);
            }
            await proc.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            var err = await stderr.ConfigureAwait(false);
            var output = await stdout.ConfigureAwait(false);
            double ms = sw.Elapsed.TotalMilliseconds;

            if (killed is { } k)
                return new SandboxResult(k, null, k switch
                {
                    SandboxStatus.Cancelled => "Execução interrompida pelo usuário.",
                    SandboxStatus.Timeout => $"Tempo limite de {_opt.Timeout.TotalSeconds:F1} s excedido; processo encerrado.",
                    _ => $"Limite de memória ({_opt.MemoryLimitMb} MB) excedido; processo encerrado.",
                }, ms, null, err);

            SandboxResponse? resp = null;
            try { resp = JsonSerializer.Deserialize<SandboxResponse>(output, Json); } catch (JsonException) { }
            if (resp is null)
                return new SandboxResult(SandboxStatus.Crashed, null, $"O processo do sandbox terminou sem resposta válida (código {proc.ExitCode}).", ms, proc.ExitCode, err);
            if (resp.ErrorCode == "MEMORY")
                return new SandboxResult(SandboxStatus.MemoryLimit, resp, resp.Error ?? "Memória.", ms, proc.ExitCode, err);
            return new SandboxResult(resp.Ok ? SandboxStatus.Ok : SandboxStatus.RuntimeError, resp,
                resp.Ok ? $"{resp.Ticks} tick(s) executado(s) em {resp.ElapsedMs:F1} ms." : $"{resp.ErrorCode}: {resp.Error} (tick {resp.FailedAtTick})",
                ms, proc.ExitCode, err);
        }
        catch (OperationCanceledException)
        {
            Kill(proc);
            return new SandboxResult(SandboxStatus.Cancelled, null, "Execução interrompida pelo usuário.", sw.Elapsed.TotalMilliseconds, null, "");
        }
        finally
        {
            job?.Dispose();
            try { Directory.Delete(workDir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static void Kill(Process p)
    {
        try { if (!p.HasExited) p.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    /// <summary>Windows Job Object: memory cap, one process only (no child processes), killed when ZEUS closes.</summary>
    [SupportedOSPlatform("windows")]
    private sealed class JobObject : IDisposable
    {
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint LIMIT_PROCESS_MEMORY = 0x100, LIMIT_ACTIVE_PROCESS = 0x8, LIMIT_KILL_ON_JOB_CLOSE = 0x2000, LIMIT_DIE_ON_UNHANDLED_EXCEPTION = 0x400;

        [StructLayout(LayoutKind.Sequential)]
        private struct BASIC { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
        [StructLayout(LayoutKind.Sequential)]
        private struct IO { public ulong a, b, c, d, e, f; }
        [StructLayout(LayoutKind.Sequential)]
        private struct EXTENDED { public BASIC Basic; public IO Io; public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr a, string? name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int cls, ref EXTENDED info, int size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr h);

        private IntPtr _h;

        public static JobObject? Confine(Process p, long memoryBytes)
        {
            var h = CreateJobObject(IntPtr.Zero, null);
            if (h == IntPtr.Zero) return null;
            var info = new EXTENDED
            {
                Basic = new BASIC { LimitFlags = LIMIT_PROCESS_MEMORY | LIMIT_ACTIVE_PROCESS | LIMIT_KILL_ON_JOB_CLOSE | LIMIT_DIE_ON_UNHANDLED_EXCEPTION, ActiveProcessLimit = 1 },
                ProcessMemoryLimit = (UIntPtr)(ulong)memoryBytes,
            };
            if (!SetInformationJobObject(h, JobObjectExtendedLimitInformation, ref info, Marshal.SizeOf<EXTENDED>()) || !AssignProcessToJobObject(h, p.Handle))
            {
                CloseHandle(h);
                return null;
            }
            return new JobObject { _h = h };
        }

        public void Dispose()
        {
            if (_h != IntPtr.Zero) { CloseHandle(_h); _h = IntPtr.Zero; }
        }
    }
}
