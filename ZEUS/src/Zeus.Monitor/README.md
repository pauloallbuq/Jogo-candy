# Zeus.Monitor

**Implementado (Fase 9).** Módulo `zeus.monitor`. A cada 1 s mede eventos/s e pico por dispositivo, latência interna do
último segundo (p50/p95/p99/máx) e estatísticas do controle virtual. Guarda 10 min de histórico (exportação CSV) e gera
alertas: dispositivo desconectado/reconectado, p99 acima do limite (padrão 2000 µs), controle virtual pausado ou em falha.
