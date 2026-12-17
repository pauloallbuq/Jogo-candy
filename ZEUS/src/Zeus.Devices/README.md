# Zeus.Devices — Device Manager

Estado: **implementado (Fase 2)**. Módulo `zeus.devices`, depende de `zeus.input`.

- Apelido por dispositivo e ativar/desativar, salvos em `%APPDATA%\ZEUS\config\devices.json` (gravação atômica).
- Dispositivo desativado é descartado no primeiro estágio do pipeline: os motores seguintes não recebem a entrada dele.
  O Windows e os outros programas continuam recebendo normalmente (o ZEUS só lê).
- Interface: página **Device Manager** (tabela com estado, VID:PID, eventos, último evento, número de conexões, origem).
