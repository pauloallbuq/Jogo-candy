# Zeus.KeyboardMouse

Estado: **implementado (Fase 3)**. Módulo `zeus.kbm`, depende de `zeus.input` e `zeus.sensitivity`.

Converte teclado e mouse (Raw Input) em um estado de controle Xbox (`GamepadState`), consumido pelo Controle Virtual (Fase 4).

- **Perfis** (`KbmProfile`): nome, lista de `KbmBinding` e a opção *mouse → analógico direito*. O perfil padrão usa WASD →
  analógico esquerdo, mouse esquerdo → RT, mouse direito → LT, roda → D-pad e teclas comuns → botões.
- **Binding**: origem (tecla, botão do mouse, roda para cima/baixo) → destino (botão, LT/RT, direção de um analógico),
  intensidade 0,05–1 e modo *Hold* ou *Toggle*. Repetição automática de tecla é ignorada (detecção de borda).
- **Composição** (`Compose(dt)`): botões por OU, gatilhos pelo máximo, direções somadas e limitadas ao círculo unitário,
  mouse → analógico pelo `MouseToStick` da Sensibilidade (velocidade em janela, curva, anti-deadzone, suavização).
- **Tecla de ativação** global (padrão *Pause*) liga/desliga o Controle Virtual.
- **Captura** (`CaptureNext`) para a UI definir a origem pressionando a tecla.
- Configuração salva em `config/kbm.json`.

Limitação: o ZEUS **lê** teclado e mouse, não os bloqueia. O jogo continua recebendo teclado e mouse ao mesmo tempo que o
controle virtual. Não existe supressão de entrada nem injeção de teclas.
