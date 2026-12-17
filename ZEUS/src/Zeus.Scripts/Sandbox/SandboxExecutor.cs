using System.Diagnostics;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Runtime;

namespace Zeus.Scripts.Sandbox;

/// <summary>Runs a request with the interpreter. Used ONLY inside the Zeus.ScriptHost child process.</summary>
public static class SandboxExecutor
{
    public static SandboxResponse Execute(SandboxRequest req)
    {
        var resp = new SandboxResponse();
        var sw = Stopwatch.StartNew();
        int tick = -1;
        try
        {
            var limits = new InterpreterLimits { MaxStepsPerTick = Math.Clamp(req.MaxStepsPerTick, 1, 10_000_000), MaxArrayLength = Math.Clamp(req.MaxArrayLength, 1, 100_000_000) };
            var interp = new IrInterpreter(req.Module, req.Parameters, limits);
            resp.Log.Add($"Módulo '{req.Module.Name}' carregado: {req.Module.Variables.Count} variável(is), {req.Module.Combos.Count} combo(s).");
            var input = new int[IrInterpreter.ControlCount];
            string? lastRunning = null;
            for (tick = 0; tick < req.Frames.Count; tick++)
            {
                Array.Clear(input);
                foreach (var (name, v) in req.Frames[tick].Inputs)
                    if (Enum.TryParse<Control>(name, out var c)) input[(int)c] = v;
                var output = interp.Tick(req.Frames[tick].DtMs, input);
                var nz = new Dictionary<string, int>();
                for (int c = 0; c < output.Length; c++)
                    if (output[c] != 0) nz[Enum.IsDefined((Control)c) ? ((Control)c).ToString() : $"#{c}"] = output[c];
                resp.Outputs.Add(nz);
                var running = string.Join(",", interp.RunningCombos);
                if (running != lastRunning) { resp.Log.Add($"tick {tick}: combos ativos [{running}]"); lastRunning = running; }
                resp.PeakManagedBytes = Math.Max(resp.PeakManagedBytes, GC.GetTotalMemory(false));
            }
            resp.Ok = true;
            resp.Ticks = interp.Ticks;
        }
        catch (ScriptRuntimeException ex)
        {
            resp.ErrorCode = ex.Code; resp.Error = ex.Message; resp.FailedAtTick = tick;
        }
        catch (OutOfMemoryException)
        {
            resp.ErrorCode = "MEMORY"; resp.Error = "Limite de memória do sandbox atingido."; resp.FailedAtTick = tick;
        }
        resp.ElapsedMs = sw.Elapsed.TotalMilliseconds;
        return resp;
    }
}
