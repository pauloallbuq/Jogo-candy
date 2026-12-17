using System.Text.Json;
using Zeus.Scripts.IR;
using Zeus.Scripts.Sandbox;

// ZEUS Script Host: reads one SandboxRequest (JSON) from stdin, executes it, writes one SandboxResponse to stdout.
// Exit codes: 0 executed (see response.ok), 3 invalid request.
try
{
    var input = await Console.In.ReadToEndAsync();
    var request = JsonSerializer.Deserialize<SandboxRequest>(input, IrSerializer.Options);
    if (request is null) { Console.Error.WriteLine("Requisição vazia."); return 3; }
    var response = SandboxExecutor.Execute(request);
    Console.Out.Write(JsonSerializer.Serialize(response, IrSerializer.Options));
    return 0;
}
catch (JsonException ex)
{
    Console.Error.WriteLine("Requisição inválida: " + ex.Message);
    return 3;
}
