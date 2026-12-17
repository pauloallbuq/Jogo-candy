# ZEUS

Software para Windows de configuração e processamento de entradas (teclado, mouse, controles) para jogos de PC.

- Arquitetura, riscos e plano: [docs/Architecture](docs/Architecture/README.md)
- Build: [docs/Installation](docs/Installation/README.md)
- Medições (micro-benchmarks do Core): `dotnet run -c Release --project tests/PerformanceTests`

**Fora do escopo, por decisão de projeto:** compensação automática de recuo (anti-recoil), automação de combate,
mascaramento de teclado/mouse como controle em jogos que proíbem isso, e qualquer evasão de anticheat.
