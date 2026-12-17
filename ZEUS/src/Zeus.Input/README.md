# Zeus.Input — Input Engine

Estado: **implementado (Fase 2)**. Módulo `zeus.input`.

## Fluxo
```
RawInputSource (thread própria, janela message-only, WM_INPUT)  ─┐
XInputSource   (thread própria, polling 1 ms dos 4 slots)       ─┼─► InputEngine (IInputSink)
                                                                  │     ├─ DeviceRegistry.Touch (contagem por dispositivo, lock-free)
                                                                  │     └─ InputPipeline.Post → MpscQueue (lock-free)
                                                                  ▼
                                    Thread "ZEUS.InputPipeline": estágios em ordem → LatencyTracker
```

| Arquivo | Função |
|---|---|
| `InputContracts.cs` | `InputEvent` (struct), `DeviceInfo`, `IInputSource`, `IInputSink`, enums de botões/eixos. |
| `Pipeline/MpscQueue.cs` | Fila limitada lock-free (vários produtores, 1 consumidor), sem alocação. |
| `Pipeline/InputPipeline.cs` | Thread de processamento; estágios (`IInputStage`) podem alterar ou descartar eventos; isolamento de exceções; contadores. |
| `Pipeline/LatencyTracker.cs` | Histograma de 1 µs até 4 ms; p50/p95/p99/máx; estatística por intervalo. |
| `Devices/DeviceRegistry.cs` | Conexão, desconexão, **reconexão** (mesmo Id mantém contadores). |
| `Translation/RawInputTranslator.cs` | RAWKEYBOARD/RAWMOUSE → eventos; Shift/Ctrl/Alt esquerdo/direito; botões 1–5; roda vertical/horizontal; VID/PID. |
| `Translation/XInputTranslator.cs` | Diferença entre estados XInput → eventos de botão/eixo normalizados (sem deadzone). |
| `Windows/RawInputSource.cs` | Captura de teclado e mouse (RIDEV_INPUTSINK + RIDEV_DEVNOTIFY). Apenas leitura: não bloqueia nem altera a entrada. |
| `Windows/XInputSource.cs` | Controles compatíveis com Xbox; detecção de conexão/desconexão. |
| `InputEngine.cs` | Módulo: inicia fontes (uma falhar não derruba as outras), publica `DeviceChangedMessage`. |

## O que é "latência" aqui
Tempo entre o ZEUS **receber** o evento (WM_INPUT tratado / leitura XInput) e o fim de todos os estágios.
Não inclui USB, driver, Windows nem o jogo. Para XInput, soma-se até 1 intervalo de polling (~1–2 ms com `timeBeginPeriod(1)`).

## Privacidade
O conteúdo das teclas nunca é gravado em log; apenas eventos de dispositivo e do motor (há teste para isso).

## Limitações conhecidas
- Controles **não-XInput** (DualShock 4, DualSense, genéricos HID) ainda não são lidos. Planejado: leitura HID
  (`HidP_*`) ou `Windows.Gaming.Input`, a decidir com testes em hardware.
- `GetRawInputData` por mensagem; para mouses de 4–8 kHz, `GetRawInputBuffer` pode reduzir custo — avaliar com medição no Windows.
- Eventos injetados por software (SendInput) chegam com dispositivo `rawinput:injected`.
