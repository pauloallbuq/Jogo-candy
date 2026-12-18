using System.Text.Json;
using Zeus.Scripts.IR;

namespace Zeus.Scripts.Sandbox;

/// <summary>
/// Child-process entry of the sandbox: reads one SandboxRequest (JSON) from stdin, executes it, writes one SandboxResponse
/// to stdout. Used by Zeus.ScriptHost.exe and by ZEUS.exe started with <c>--script-host</c> (single-file build).
/// Exit codes: 0 executed (see response.ok), 3 invalid request.
/// </summary>
public static class ScriptHostEntry
{
    public const string Argument = "--script-host";

    public static int Run(TextReader input, TextWriter output, TextWriter error)
    {
        try
        {
            var request = JsonSerializer.Deserialize<SandboxRequest>(input.ReadToEnd(), IrSerializer.Options);
            if (request is null) { error.WriteLine("Requisição vazia."); return 3; }
            var response = SandboxExecutor.Execute(request);
            output.Write(JsonSerializer.Serialize(response, IrSerializer.Options));
            output.Flush();
            return 0;
        }
        catch (JsonException ex)
        {
            error.WriteLine("Requisição inválida: " + ex.Message);
            return 3;
        }
    }
}
