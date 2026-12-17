# API

Fase 1: API interna do Core — ver `src/Zeus.Core/README.md` e os contratos de entrada em `src/Zeus.Input/InputContracts.cs`.

## Script Studio (Fase 7)

```csharp
var studio = runtime.Scripts;                                   // IZeusModule "zeus.scripts"
var (doc, entry) = studio.ImportFile(path);                     // ou ImportPaste(text, name)
var report = studio.Analyze(entry.Id, doc.Content);             // AST, funções, símbolos, eventos, parâmetros, política
var conversion = studio.Convert(entry.Id, report);              // GPC → ZEUS IR, relatório item a item
var module = studio.GenerateModule(entry.Id, doc.Content, report, conversion, new ModuleRequest("Nome"));
var result = await studio.RunSandboxAsync(module, "300ms A=100", parameters: null, ct);   // processo separado
```

### ZEUS IR (formato 1)

JSON com `IrModule { Format, Name, SourceLanguage, Variables, Parameters, Functions, Combos, Init, Main, Remaps }`.
Instruções (`"$s"`) e expressões (`"$e"`) são registros polimórficos com discriminador de tipo. Ver `src/Zeus.Scripts/IR/ZeusIr.cs`.

| Instrução | Significado |
|---|---|
| `IrSetOutput(control, value)` | escreve a saída do controle neste tick |
| `IrAssign(name, index?, op, value)` | atribuição a variável/array |
| `IrIf`, `IrLoop`, `IrBreak`, `IrContinue`, `IrReturn`, `IrEval` | controle de fluxo |
| `IrComboControl(combo, Run/Stop/Restart)`, `IrWait(ms)`, `IrCallCombo` | sequências temporizadas |
| `IrRemap(from, to)`, `IrUnmap(control)`, `IrBlock(control, ms)`, `IrSensitivity(control, %)` | mapeamento |

| Expressão | Significado |
|---|---|
| `IrGet(control, Input/Previous/Output)` | valor de entrada, do tick anterior ou de saída |
| `IrEvent(control, press)` | `event_press` / `event_release` |
| `IrPressTime(control)` | ms desde a última mudança |
| `IrComboState`, `IrCall`, `IrBuiltin`, `IrUnary`, `IrBinary`, `IrConditional`, `IrConst`, `IrVar`, `IrIndex` | demais |

Valores seguem a escala do GPC: analógicos −100..100, botões/gatilhos 0..100. O IR não possui nenhuma instrução de arquivo,
rede ou processo.

### Sandbox

`SandboxRequest { Module, Parameters, Frames[{DtMs, Inputs}], MaxStepsPerTick, MaxArrayLength }` →
`SandboxResponse { Ok, ErrorCode, Error, FailedAtTick, Outputs, Log, Ticks, ElapsedMs, PeakManagedBytes }`.
`SandboxStatus`: `Ok`, `RuntimeError`, `Timeout`, `MemoryLimit`, `Cancelled`, `Crashed`, `HostMissing`.
