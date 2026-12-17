# Medições

Comando: `dotnet run -c Release --project tests/PerformanceTests`. Cobrem apenas componentes internos do ZEUS.

## Contêiner Linux de desenvolvimento (4 vCPUs, .NET 8.0.34) — 17/12/2026
Ambiente compartilhado e virtualizado; caudas (p99/máx) variam bastante entre execuções.

| Medida | Resultado |
|---|---|
| EventBus.Publish | ~65–70 ns/op |
| MpscQueue enqueue+dequeue (1 thread) | ~49 ns/op |
| Pipeline, vazão saturada (2 produtores) | ~4,1 M eventos/s |
| Pipeline a 8 kHz, p50 / p95 | 12–13 µs / 18–32 µs |
| Pipeline a 8 kHz, p99 | 79–2124 µs (instável neste ambiente) |
| Pipeline a 8 kHz, máx | 2,4–5,3 ms |

## Windows (máquina de referência: Ryzen 7, 32 GB, Win 10/11)
**Ainda não medido.** Rodar o comando acima e o Dashboard com mouse real e registrar aqui.
