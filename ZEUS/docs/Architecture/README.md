# ZEUS — Arquitetura

## Visão geral

```
            ┌──────────────────────── Zeus.Desktop (WPF, ZEUS Studio) ────────────────────────┐
            │ Dashboard · Devices · KB&M · Virtual Controller · Sensitivity · Calibration ·    │
            │ Profiles · GamePacks · Scripts · Monitor · Performance · Settings · Logs         │
            └───────────────▲──────────────────────────────────────────────────────▲───────────┘
                            │ EventBus (estado, alertas)                            │ snapshots
┌───────────────────────────┴─────────── Zeus.Core ─────────────────────────────────┴───────────┐
│ ModuleHost (ciclo de vida) · ZeusLogger · SettingsStore · JsonFileStore · AppPaths · Metrics  │
└───────▲──────────────▲──────────────▲───────────────▲───────────────▲───────────────▲─────────┘
        │              │              │               │               │               │
  Zeus.Input ──► Zeus.KeyboardMouse ──► Zeus.Sensitivity ──► Zeus.Controller (saída opcional)
  (Raw Input,     (mapeamento,          /Calibration          (controle virtual)
   XInput/HID)     deadzone, curvas)
        │
  Zeus.Devices · Zeus.Monitor · Zeus.Profiles · Zeus.Scripts · Zeus.GamePacks · Zeus.Diagnostics
```

### Caminho quente (Fases 2–4)
`Raw Input (WM_INPUT, thread dedicada com janela message-only)` → `InputEvent` (struct, sem alocação)
→ fila SPSC → thread de processamento (mapeamento → sensibilidade/curva → deadzone) → saída
(controle virtual ou nenhuma). O `EventBus` **não** é usado aqui; a UI lê snapshots a ~30–60 Hz.
Cada `InputEvent` carrega o `Stopwatch` timestamp da captura, permitindo medir latência interna real.

## Decisões de tecnologia

| Área | Escolha | Motivo |
|---|---|---|
| Linguagem | C# / .NET 8 (LTS) | Integração Windows, P/Invoke direto para Raw Input/XInput, suporte até nov/2026. Migração para .NET 10 LTS avaliada na Fase 11. |
| UI | WPF | Estável, madura, sem dependência de runtime extra (WinUI 3 exige Windows App SDK). |
| Baixo nível | P/Invoke em C#; C++ só se a medição mostrar necessidade | Evita complexidade de interop antes de haver números. |
| Captura | Raw Input (`RegisterRawInputDevices`, `RIDEV_INPUTSINK`) | Movimento de mouse sem aceleração do Windows, identifica cada dispositivo. |
| Controles | XInput + HID | XInput para controles Xbox; HID para os demais. |
| Perfis | JSON (`JsonFileStore`) | Legível, versionável, importável/exportável. |
| Histórico/índices | SQLite (Microsoft.Data.Sqlite), a partir da Fase 6 se necessário | Só será adicionado quando houver dados que justifiquem. |

## Riscos técnicos

1. **Driver de controle virtual (Fase 4).** Decisão: **ViGEmBus** via `Nefarius.ViGEm.Client` 1.21.256 (MIT). O ViGEmBus
   foi descontinuado pelo autor em 2023, mas é o único driver de controle virtual assinado e amplamente instalado. Driver
   próprio exigiria certificado EV + assinatura da Microsoft. Mitigações: o módulo é **opcional** e começa desligado; a
   ausência do driver é detectada (`Probe`) e mostrada com link; o backend fica atrás de `IVirtualPadFactory`, então pode
   ser trocado sem mudar o resto. O ZEUS funciona sem ele.
2. **Políticas de jogos e anticheat.** Fortnite (Epic) e outros jogos proíbem dispositivos/softwares que fazem teclado e mouse
   se passarem por controle, e automação de mira/recuo. Por isso: (a) não haverá compensação automática de recuo,
   automação de combate nem evasão de anticheat; (b) o perfil Fortnite (Fase 10) configura apenas teclado/mouse e não usa
   o controle virtual; (c) o controle virtual se destina a jogos/apps que aceitam explicitamente esse uso.
3. **Ambiente de build.** O desenvolvimento desta fase foi feito em contêiner Linux: o WPF compila
   (`EnableWindowsTargeting`) mas não executa. Execução e testes de UI/Raw Input exigem Windows (CI `windows-latest`
   e a máquina do desenvolvedor).
4. **Latência.** O Windows não garante tempo real; a meta é medir (não estimar) a latência interna por evento e
   publicá-la no Device Monitor. Nenhum número de latência será divulgado sem medição.
5. **Controles não-XInput** (DualShock/DualSense/HID genérico) exigem leitura HID por modelo; ainda não suportados.
6. **Raw Input em segundo plano** exige `RIDEV_INPUTSINK` e uma janela própria; jogos com captura exclusiva podem
   alterar o comportamento — testar por jogo.

## Plano de fases

| Fase | Entrega | Estado |
|---|---|---|
| 1 | Arquitetura, estrutura, Core, shell da interface | **Concluída** |
| 2 | Input Engine + Device Manager | **Concluída** (controles não-XInput pendentes) |
| 3 | Keyboard & Mouse Engine | **Concluída** (lê KB&M; não bloqueia a entrada original) |
| 4 | Virtual Controller Engine (opcional) | **Concluída** (ViGEmBus; não executado em Windows real neste ambiente) |
| 5 | Sensitivity + Calibration | **Concluída** (somente medição/curvas; sem compensação de recuo) |
| 6 | Profile Manager | **Concluída** |
| 7 | Script Studio (importação, análise, conversão GPC → ZEUS IR, módulos, biblioteca, sandbox) | **Concluída** (execução no controle virtual depende da Fase 4) |
| 8 | GamePack Manager | **Concluída** |
| 9 | Device Monitor + medição de latência | **Concluída** |
| 10 | Perfil Fortnite (somente KB&M) | **Concluída** (GamePack interno `zeus.fortnite`) |
| 11 | Testes de estabilidade, otimização, instalador | **Em validação**: instalador (Inno Setup) e workflow prontos; falta rodar em Windows real |

## Entrada → controle virtual (Fases 3–5)

```
Raw Input/XInput ─► InputPipeline ─► GamepadStateTracker (controle físico) ─┐
                                 └─► KbmEngine (bindings, toggle, captura)   │
                                                                             ▼
 thread "ZEUS.VirtualController" (125–1000 Hz): KbmEngine.Compose + Shape(físico, Calibração, Sensibilidade) → Merge
                                   → GameGuard (jogo bloqueado em 1º plano? → neutro) → IVirtualPad.Submit (ViGEm)
```

- `Zeus.Sensitivity`: curvas, deadzones, mouse → analógico, calculadora. `Zeus.Calibration`: medições por dispositivo.
- O KB&M é lido em paralelo: o jogo também recebe o teclado/mouse originais (sem supressão nem injeção).
- Medição do loop de saída: `tests/PerformanceTests` e `docs/Performance.md`.

## Script Studio (Fase 7)

`Zeus.Scripts` (módulo `zeus.scripts`) e `Zeus.ScriptHost` (processo do sandbox). Ver `src/Zeus.Scripts/README.md`.

- Usa os serviços do Core: logger, EventBus (`ScriptImported`, `ScriptModuleGenerated`), `AppPaths.Scripts` e `JsonFileStore`.
- Código importado **nunca** é executado no processo do ZEUS: o `SandboxRunner` serializa o ZEUS IR para o
  `Zeus.ScriptHost` via stdin/stdout, com timeout, limite de memória (GC hard limit + Job Object no Windows), diretório temporário e
  ambiente mínimo.
- Interface: seção **Script Studio** (Importar, Editor, Analisador, Funções, Parâmetros, Conversor, Módulo, Biblioteca, Sandbox,
  Histórico). O editor usa AvalonEdit (MIT).
