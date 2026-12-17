# Zeus.Controller

Estado: **implementado (Fase 4)**. Módulo `zeus.controller`, opcional. Depende de input, kbm, sensitivity e calibration.

Cria um controle Xbox 360 virtual via **ViGEmBus** (pacote `Nefarius.ViGEm.Client` 1.21.256, MIT).

- **Desligado ao iniciar.** Só envia algo depois que o usuário liga (botão ou tecla de ativação).
- **Driver**: `Probe()` informa *Available / NotInstalled / Unsupported / Error*. Sem o ViGEmBus, o ZEUS funciona normalmente
  e mostra o link de download. O ViGEmBus foi descontinuado pelo autor em 2023; a instalação é feita pelo usuário.
- **Fontes**: teclado e mouse (Fase 3), controle físico (com centro da Calibração, deadzones e curvas da Sensibilidade) ou ambos
  (botões por OU, gatilhos pelo máximo, analógicos somados e limitados ao círculo).
- **Loop de saída** em thread dedicada a 125/250/500/1000 Hz (`timeBeginPeriod(1)` no Windows, espera híbrida
  sleep/yield/spin). Mede a taxa obtida, o desvio do período e o tempo de montagem do quadro (`Stats()`).
  Após 50 falhas seguidas de envio, o módulo entra em *Faulted* e desliga.
- **GameGuard**: enquanto o processo em primeiro plano é Fortnite, Call of Duty, Apex Legends ou Rainbow Six Siege, o
  controle recebe estado neutro (*Paused*). Esses jogos proíbem teclado e mouse se passando por controle. A lista fixa não pode
  ser removida, e o usuário pode acrescentar executáveis.
- O dispositivo virtual **não é disfarçado**: aparece como controle virtual ViGEm.
- Configuração salva em `config/controller.json`.

Não faz: compensação de recuo, automação de combate, macros de mira, ocultação para anticheat.
