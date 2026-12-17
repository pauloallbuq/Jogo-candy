# Zeus.Core

Estado: **implementado (Fase 1)**.

| Componente | Arquivo | Função |
|---|---|---|
| `ZeusLogger`, `SourceLogger` | Logging/ZeusLogger.cs | Logger central; sinks isolados (um sink com falha não derruba o chamador). |
| `MemoryLogSink` | Logging/MemoryLogSink.cs | Buffer circular para a UI (Logs, Dashboard). |
| `FileLogSink` | Logging/FileLogSink.cs | Escrita assíncrona em arquivo, rotação diária, retenção de 14 dias. |
| `IZeusModule`, `ModuleHost` | Modules/ | Ciclo de vida dos motores: ordem por dependências, detecção de ciclos, isolamento de falhas, estado `NotImplemented` honesto. |
| `EventBus` | Events/EventBus.cs | Pub/sub tipado entre módulos (não usado no caminho quente de entrada). |
| `AppPaths` | Configuration/AppPaths.cs | `%APPDATA%\ZEUS\{config,profiles,logs,backups,gamepacks,scripts}`. |
| `JsonFileStore` | Configuration/JsonFileStore.cs | Gravação atômica (tmp → replace) com `.bak` e recuperação de arquivo corrompido. |
| `SettingsStore`, `ZeusSettings` | Configuration/ZeusSettings.cs | Idioma, tema, inicialização com Windows, perfil ativo, nível de log. |
| `ProcessMetrics` | Metrics/ProcessMetrics.cs | CPU % e memória reais do processo. |
