# API

Fase 1: API interna do Core — ver `src/Zeus.Core/README.md` e os contratos de entrada em `src/Zeus.Input/InputContracts.cs`.

## Entrada e controle virtual (Fases 3–5)

```csharp
// Sensibilidade
runtime.Sensitivity.Apply(new SensitivitySettings { RightStick = new StickSettings { InnerDeadzone = 0.06 } }); // valida e salva
double cm = SensitivityCalculator.CmPer360(dpi: 800, sensitivity: 0.1, yaw: 0.022);

// Teclado e mouse
var kbm = runtime.Kbm;                                   // "zeus.kbm", também é um IInputStage
kbm.Apply(settings);                                     // KbmSettings { ActiveProfile, Profiles, OutputToggleKey, WheelPulseMs }
kbm.CaptureNext(src => ...);                             // próxima tecla/botão/roda pressionada
GamepadState frame = kbm.Compose(dtSeconds);             // estado de controle a partir de KB&M

// Calibração (somente medição)
var stick = runtime.Calibration.BeginStick(padId, StickSide.Left);
runtime.Calibration.Sync(() => { stick.BeginRange(); return 0; });
StickCalibration r = runtime.Calibration.Sync(stick.Finish);
runtime.Calibration.Save(padId, c => c.LeftStick = r);

// Controle virtual (opcional, começa desligado)
var vc = runtime.Controller;                             // "zeus.controller"
DriverStatus d = vc.RefreshDriver();                     // Available / NotInstalled / Unsupported / Error
vc.Apply(new ControllerSettings { Source = ControllerSource.Both, PhysicalDeviceId = padId, RateHz = 500 });
vc.Enable();                                             // InvalidOperationException se o driver não estiver disponível
ControllerStats s = vc.Stats();                          // estado, jogo que pausou, relatórios, Hz, desvio, montagem
vc.Disable();
```

Backends de saída implementam `IVirtualPadFactory { Probe(); Create(); }` e `IVirtualPad { Submit(in GamepadState) }`.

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
