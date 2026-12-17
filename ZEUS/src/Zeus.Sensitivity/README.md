# Zeus.Sensitivity

Estado: **implementado (Fase 5)**. Módulo `zeus.sensitivity`, sem dependências.

- `ResponseCurve`: *Linear*, *Power* (expoente), *Acceleration* (taxa e limite) e *Custom* (pontos lineares por partes).
  Validada antes do uso, então o caminho quente nunca lança exceção.
- `StickShaper`: deadzone interna e externa (radial ou por eixo), anti-deadzone, sensibilidade, inversão de Y e curva. Inclui o
  `Trigger` com deadzone e saturação.
- `MouseToStick`: acumula o movimento do mouse sem lock (thread de entrada) e o converte, na thread de saída, em posição de
  analógico. Usa velocidade média numa janela, multiplicadores X/Y, curva, anti-deadzone, saída máxima e suavização exponencial.
- `SensitivityCalculator`: eDPI, cm/360° (`360 ÷ (sens × yaw) ÷ DPI × 2,54`), conversão entre jogos/DPIs.
- Configuração salva em `config/sensitivity.json`; o evento `Changed` notifica o KB&M e o Controle Virtual.

Não altera a sensibilidade do Windows nem a dos jogos.
