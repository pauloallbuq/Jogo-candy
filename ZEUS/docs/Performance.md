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

### Loop do controle virtual (Fase 4) — mesmo contêiner, 2 execuções
Saída para um controle nulo (mede só o loop do ZEUS, não o driver ViGEm). Uma rodada de aquecimento é descartada: nos
primeiros segundos do processo (compilação JIT) os desvios são maiores (p95 até ~3,8 ms observado).

| Taxa | Obtida | Desvio do período p50 / p99 / máx | Montagem do quadro p99 |
|---|---|---|---|
| 125 Hz | 125,0 Hz | 0 µs / 140–495 µs / 0,7–0,8 ms | 3 µs |
| 250 Hz | 250,0 Hz | 0 µs / 389–513 µs / 0,9–2,5 ms | 2 µs |
| 500 Hz | 499,9 Hz | 0 µs / 65–94 µs / 1,6–2,1 ms | 2 µs |
| 1000 Hz | 999,7 Hz | 0 µs / 1–143 µs / 0,4–1,9 ms | 1–2 µs |

## Windows (máquina de referência: Ryzen 7, 32 GB, Win 10/11)
**Ainda não medido** (inclusive o loop do controle virtual com o ViGEmBus real). Rodar o comando acima e o Dashboard com mouse real e registrar aqui.
