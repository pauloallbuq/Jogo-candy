# Zeus.Scripts — Script Studio

Módulo `zeus.scripts` (classe `ScriptStudio`, registrado no `ModuleHost`). Importa, analisa, converte para ZEUS IR,
gera módulos versionados, mantém uma biblioteca local e testa módulos num **processo separado**.

## Fluxo

```
IMPORTADOR → PARSER → AST → DETECTOR DE FUNÇÕES → VERIFICAÇÃO DE COMPATIBILIDADE/POLÍTICA → ZEUS IR → GERADOR DE MÓDULO
                                                                                              ↓
                                                                     SANDBOX (Zeus.ScriptHost, outro processo)
```

| Pasta | Conteúdo |
|---|---|
| `Import/` | `ScriptImporter` (arquivo/colado, ≤ 2 MB, rejeita binário, UTF-8 → Latin-1, BOM, CRLF), `LanguageDetector` (pontuação por indícios + confiança), relatório de integridade (SHA-256, linhas, problemas). |
| `Syntax/` | Lexer comum, AST, `ParserBase` (precedência de operadores, recuperação de erros), `AstPrinter`, `CodeFormatter`. |
| `Gpc/` | `GpcParser` (gramática completa: define, data, enum, remap/unmap, init, main, combo, function, arrays), `GpcCatalog` (built-ins com categoria e suporte; tabela de controles), `GpcSymbols`. |
| `Structural/` | `LuaParser`, `JsParser` — análise estrutural (funções, variáveis, condicionais, laços, dependências). Construções fora do subconjunto viram `UnknownNode`. |
| `Analysis/` | `ScriptAnalyzer` (relatório), `ParameterExtractor` (slider/checkbox/input/select e limites), `CombatPolicy`. |
| `IR/` | ZEUS IR (registros JSON polimórficos, sem nenhuma capacidade de arquivo/rede/processo), `IrPrinter`. |
| `Conversion/` | `GpcConverter`: item a item, com estado Convertido/Parcial/Omitido/Bloqueado e linha de origem. |
| `Runtime/` | `IrInterpreter`: modelo de tick do GPC (combos com `wait`, `event_press`, `get_ptime`, remaps), orçamento de passos por tick, limites de arrays/variáveis/combos. |
| `Modules/` | `ModuleGenerator` → `ZeusScriptModule` (IR, parâmetros, configurações, dependências, compatibilidade, histórico, semver). |
| `Library/` | `ScriptLibrary` em `%APPDATA%\ZEUS\scripts` com `JsonFileStore` do Core: versões, rascunho automático, favoritos, tags, busca, exportação/importação com verificação de hash, exclusão com backup. |
| `Sandbox/` | `SandboxRunner` (processo filho), protocolo JSON, linha do tempo de entrada, `SandboxExecutor` (só roda dentro do host). |
| `Editing/` | `TextSearch` (localizar/substituir, regex com timeout) e `Completion` usados pelo editor. |

## O que é convertido

Somente **GPC** é convertido. Lua, JavaScript e JSON são **analisados** (estrutura, funções, parâmetros, dependências), não
convertidos — não há como presumir a semântica de APIs desconhecidas.

No GPC, comandos que dependem do hardware Cronus (OLED, LED, slots, rumble, detecção de console…), comandos desconhecidos,
recursão e `wait` aninhado em blocos são **omitidos e listados** no relatório. Nada é inventado para eles. Um módulo de uma
conversão parcial só é gerado com `AllowPartial`.

## Política de uso

`CombatPolicy` bloqueia conversão e geração de módulo quando o script automatiza combate. Inclui uma análise de
contaminação: valores derivados de gatilho/mira passam por variáveis e aliases (`define FIRE = PS4_R2`).

| Regra | Exemplo |
|---|---|
| `AIM_MANIPULATION` | escrever no analógico de mira (RX/RY) — anti-recoil, aim assist |
| `AUTO_FIRE` | combo que pressiona/solta gatilho em sequência — rapid fire |
| `ACTION_WHILE_FIRING` | ações automáticas condicionadas a atirar/mirar — drop shot, jump shot |

Não há mecanismos de evasão de anticheat.

## Sandbox

`SandboxRunner` executa o IR no **Zeus.ScriptHost**, nunca no processo do ZEUS:

- tempo limite (padrão 5 s), com encerramento imediato do processo;
- limite de memória: `DOTNET_GCHeapHardLimit`, um watchdog de working set e, no Windows, um Job Object (memória por
  processo, sem processos filhos, encerrado junto com o ZEUS);
- pasta de trabalho temporária vazia e ambiente mínimo;
- o IR não tem instruções de arquivo, rede ou processo;
- orçamento de passos por tick, limites de arrays, variáveis e combos;
- exceções retornadas com código e tick;
- cancelamento (botão Parar) que mata o processo.

## Testes

- `tests/UnitTests/ScriptStudioTests.cs`, `EditorServicesTests.cs`: importação, detecção, parsers, análise, política,
  parâmetros, conversão, semântica do interpretador, módulos, biblioteca, localizar/substituir e autocompletar.
- `tests/IntegrationTests/ScriptSandboxTests.cs`: processo real do host (ok, erro, timeout, memória, cancelamento, host
  ausente) e o pipeline completo dentro do `ModuleHost`.
