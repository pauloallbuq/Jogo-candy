# Guia do usuário

- **Dashboard**: estado real de cada módulo (`Running`, `Faulted`, `NotImplemented — Fase N`), CPU e memória do processo, últimas entradas de log.
- **Device Manager**: teclados, mouses e controles XInput detectados, com estado, VID:PID, número de eventos, último evento e reconexões. Marque/desmarque **Ativo** para o ZEUS ignorar um dispositivo; edite o nome para dar um apelido.
- **Dashboard (Fase 2)**: latência interna p50/p99 do último segundo, eventos por segundo e dispositivos conectados — todos medidos.
- **Performance**: CPU, working set, heap, threads, coletas de GC (atualização a cada 0,5 s).
- **Settings**: idioma PT/EN, tema escuro/claro, iniciar com o Windows, iniciar minimizado.
- **Logs**: log ao vivo, exportação para .txt, abrir pasta de logs.
- **Keyboard & Mouse** (Fase 3): perfis (novo, duplicar, renomear, excluir); tabela de mapeamentos — *Adicionar* e
  *Trocar origem* esperam você pressionar a tecla/botão/roda; destino, intensidade e modo (Hold/Toggle) editáveis; *Restaurar
  layout padrão*; *Salvar e aplicar*. Defina a tecla global que liga/desliga o controle virtual (padrão *Pause*). O painel
  *Ao vivo* mostra as teclas pressionadas e o controle resultante. O jogo continua recebendo teclado e mouse normalmente.
- **Virtual Controller** (Fase 4): estado do driver (com *Verificar novamente* e link do ViGEmBus), origem (KB&M, controle
  físico ou ambos), controle físico, taxa (125–1000 Hz), *Ligar/Desligar*. Mostra a taxa obtida, o desvio do período e o
  quadro enviado. Em Fortnite, Call of Duty, Apex Legends e Rainbow Six Siege a saída fica pausada (estado neutro); adicione
  outros executáveis na lista. Sempre desligado quando o ZEUS abre.
- **Sensitivity** (Fase 5): mouse → analógico direito (velocidade p/ deflexão total, multiplicadores X/Y, janela,
  suavização, anti-deadzone, saída máxima, inversão, curva com pré-visualização), analógicos esquerdo/direito e gatilhos do
  controle físico; *Aplicar e salvar*, *Descartar*, *Restaurar padrões*. Calculadora de eDPI, cm/360° e conversão de
  sensibilidade entre DPIs/jogos (informe o *yaw* do jogo).
- **Calibration** (Fase 5): leitura bruta ao vivo do controle; assistente do analógico (3 s em repouso → girar até ≥ 50 % de
  cobertura → Concluir → *Salvar* e/ou *Aplicar deadzones na Sensibilidade*); assistente do gatilho; DPI real do mouse com
  régua (várias medições, média e desvio); taxa de envio do mouse (3 s); lista de calibrações salvas com *Esquecer*.
- **Profiles**: salvar a configuração atual como perfil, ativar, renomear, duplicar, excluir, importar/exportar, troca automática por executável.
- **GamePacks**: pacotes por jogo (interno: Fortnite — Teclado e Mouse); aplicar adiciona os perfis; instalar/exportar/remover.
- **Monitor**: eventos/s por dispositivo, latência interna p99 dos últimos 2 min com gráfico, controle virtual, alertas e exportação CSV.

## Script Studio (Fase 7)

1. **Importar**: arraste um arquivo (.gpc, .txt, .json, .lua, .js), use *Escolher arquivo…* ou cole o código. São exibidos a
   linguagem detectada com a confiança, a verificação de integridade e uma pré-visualização. O script vai para a Biblioteca.
2. **Editor**: realce de sintaxe, números de linha, autocompletar (Ctrl+Espaço; comandos, controles e constantes GPC e
   identificadores do arquivo), erros ao vivo (duplo clique para ir à linha), *Formatar*, *Localizar/Substituir* (Ctrl+F; maiúsculas,
   palavra inteira, regex), Desfazer/Refazer, *Salvar versão* (Ctrl+S). Um rascunho é salvo automaticamente a cada 2 s.
   *Comparar com* mostra uma versão salva lado a lado.
3. **Analisador**: resumo, resultado da política de uso, erros/avisos, variáveis/constantes/defines, eventos e a árvore sintática.
4. **Funções**: cada função, combo, `main` e `init`, com categoria, parâmetros, comandos usados, dependências e compatibilidade.
5. **Parâmetros**: controles gerados automaticamente (slider, checkbox, campo, lista). Os valores ficam salvos com o script e são
   usados no Sandbox.
6. **Conversor** (somente GPC): converte para ZEUS IR e mostra cada item como convertido, parcial, omitido ou bloqueado, com o
   original ao lado do resultado.
7. **Módulo**: gera um módulo ZEUS versionado (nova versão a cada geração).
8. **Biblioteca**: busca, filtros (estado, linguagem, categoria, favoritos), favoritar, renomear, tags, exportar/importar
   pacote (`.zeusscript.json`, com verificação de hash) e excluir (cópia em `backups\scripts`).
9. **Sandbox**: descreva a entrada (`dt 10`, `300ms A=100 LX=-50`…) e execute. O módulo roda num processo separado com limite
   de tempo e de memória. *Parar* encerra na hora. São mostrados as saídas por tick, o log e as exceções.
10. **Histórico**: versões salvas (abrir/restaurar), atividade e versões do módulo.

Limites: scripts com automação de combate (anti-recoil, rapid fire, drop shot, aim assist…) são analisados, mas sua conversão é
bloqueada. Comandos do hardware Cronus (OLED, LED, slots…) são omitidos. Módulos de script ainda não são executados no controle
virtual (a ligação Script → saída fica para uma fase seguinte).
