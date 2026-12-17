# Zeus.GamePacks

**Implementado (Fases 8 e 10).** Módulo `zeus.gamepacks`. Um `GamePack` (`.zeuspack.json`, formato 1) tem jogo,
executáveis, permissão de controle virtual, orientações e perfis. Aplicar adiciona os perfis ao Profile Manager com troca
automática. Pacotes de jogos bloqueados pelo GameGuard (Fortnite, CoD, Apex, R6) são forçados a "somente teclado e mouse".
Interno: **Fortnite — Teclado e Mouse** (`zeus.fortnite`), que não envia nada ao jogo e mantém o controle virtual desligado.
