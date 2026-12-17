# Zeus.Calibration

Estado: **implementado (Fase 5)**. Módulo `zeus.calibration`, depende de `zeus.input`. Somente **medição**.

- **Analógico** (`StickCalibrator`): repouso → centro e ruído; giro → raio alcançado em 36 direções. Recomenda a
  deadzone interna (`deslocamento do centro + ruído + 0,02`) e a externa (`mediana do raio × 0,98`). O centro medido é
  aplicado automaticamente pelo Controle Virtual.
- **Gatilho** (`TriggerCalibrator`): repouso e pressão máxima → deadzone e saturação recomendadas.
- **DPI do mouse** (`MouseDpiCalibrator`): contagens horizontais numa distância conhecida (régua), média de várias medições
  com desvio padrão.
- **Taxa de envio do mouse** (`PollingRateMeter`): mediana, p95 e p99 do intervalo entre eventos. Intervalos acima de 50 ms
  (mouse parado) são descartados. Os tempos são de chegada ao ZEUS e incluem o agendamento do Windows.
- Resultados por dispositivo em `config/calibration.json`.

Não existe compensação automática de recuo, de mira ou qualquer ajuste dependente do que acontece no jogo.
