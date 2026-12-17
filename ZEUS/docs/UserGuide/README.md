# Guia do usuário (Fases 1, 2 e 7)

- **Dashboard**: estado real de cada módulo (`Running`, `Faulted`, `NotImplemented — Fase N`), CPU e memória do processo, últimas entradas de log.
- **Device Manager**: teclados, mouses e controles XInput detectados, com estado, VID:PID, número de eventos, último evento e reconexões. Marque/desmarque **Ativo** para o ZEUS ignorar um dispositivo; edite o nome para dar um apelido.
- **Dashboard (Fase 2)**: latência interna p50/p99 do último segundo, eventos por segundo e dispositivos conectados — todos medidos.
- **Performance**: CPU, working set, heap, threads, coletas de GC (atualização a cada 0,5 s).
- **Settings**: idioma PT/EN, tema escuro/claro, iniciar com o Windows, iniciar minimizado.
- **Logs**: log ao vivo, exportação para .txt, abrir pasta de logs.
- Demais seções exibem a fase em que serão entregues; não mostram dados simulados.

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
bloqueada. Comandos do hardware Cronus (OLED, LED, slots…) são omitidos. Módulos ainda não controlam um controle virtual: isso
chega com a Fase 4.
