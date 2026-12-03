# FINANÇAS NO CONTROLE — Planejamento técnico e funcional

## 1. Skills analisadas e uso no projeto

| Skill disponível | Adequada? | Uso no projeto |
|---|---|---|
| `xlsx` (planilhas Excel) | **Sim — principal** | Construção do .xlsx com openpyxl, fórmulas nativas, validação de dados, formatação condicional, proteção; recálculo e checagem de erros com LibreOffice (`recalc.py`). |
| `dataviz` (visualização de dados) | **Sim** | Escolha do tipo de gráfico, paleta validada para daltonismo com o script `validate_palette.js` (verde `#14724A` × coral `#E8875F` × azul `#2F6BA8` — todas as checagens passaram). |
| `pdf` | **Sim** | Manual, guia de instalação, identidade visual e relatório de testes em PDF (reportlab). |
| `google-workspace` | Não aplicável | Exige conector Google Drive com arquivo existente; não há conta Google conectada. A versão Google Sheets é entregue por importação do .xlsx + guia. |
| `web-design-guidelines` | Parcial | Princípios de hierarquia/acessibilidade aplicados ao layout das abas e às imagens de apresentação. |
| Figma / artifacts / docx / pptx | Não necessários | O pedido não exige Figma, Word ou PowerPoint. |

Ferramentas reais do ambiente: Python 3 + openpyxl 3.1, reportlab 5, LibreOffice (recálculo e renderização), Chromium/Playwright (imagens), poppler (PDF→PNG). **Não há Microsoft Excel nem Google Sheets neste ambiente** — os testes de fórmula são feitos no LibreOffice Calc, e as funções foram escolhidas entre as suportadas pelas três plataformas.

## 2. Decisões técnicas

1. **Um único arquivo universal (.xlsx)** que funciona em Excel (desktop, web, mobile) e Google Sheets (importação). Sem macros/VBA, sem Apps Script.
2. **Somente funções compatíveis** com Excel 2010+, Google Sheets e LibreOffice: `SUMIFS, COUNTIFS, SUMPRODUCT, INDEX, MATCH, SMALL, EDATE, EOMONTH, IFERROR, REPT, FIXED, DATE, YEAR, MONTH, DAY, WEEKDAY, TODAY`. Proibidas: `XLOOKUP, FILTER, SORT, UNIQUE, LET, LAMBDA, SEQUENCE`, matrizes dinâmicas.
3. **Nada de `TEXT()` com códigos de data** (quebra em Excel pt-BR: "yyyy" × "aaaa"). Rótulos de mês são montados com uma lista de nomes.
4. **Formatação condicional só referencia a própria aba** (o Google Sheets não aceita referências a outras abas em regras importadas). Onde preciso, há colunas auxiliares ocultas na mesma aba.
5. **Barras de progresso com `REPT("■")`** em vez de "barras de dados" (que o Google Sheets não importa).
6. **Cada linha = um lançamento** em Receitas/Despesas. "Recorrência" classifica fixo × variável (usado em relatórios, diagnóstico e calendário). Dívidas parceladas geram automaticamente o cronograma de parcelas mês a mês.
7. **Parcelas de dívidas ficam só na aba Dívidas** (não lançar em Despesas), evitando contagem dupla. O fluxo do mês = Receitas − Despesas − Parcelas.
8. **Simulador sem macros**: motor mês a mês (até 180 meses, 15 dívidas) com fórmulas, para bola de neve, avalanche e "só parcelas".
9. **Data para cálculos configurável** (vazia = hoje). Permite planejar datas futuras e torna a demonstração e os testes reprodutíveis.
10. **Proteção sem senha**: fórmulas bloqueadas, campos de preenchimento liberados (fundo amarelo-claro). O usuário avançado pode desproteger em Revisão › Desproteger.
11. **Mobile**: aba **Celular** em coluna única com cards empilhados, tabelas com colunas essenciais à esquerda e cabeçalho congelado, listas suspensas em vez de digitação.

## 3. Estrutura do produto (abas)

Início (boas-vindas + configuração guiada) · Painel · Celular · Diagnóstico · Receitas · Despesas · Dívidas · Simulador · Calendário · Metas · Desafio 30 Dias · Relatórios · Ajuda · (ocultas: Listas, Motor, MotorSim).

## 4. Testes planejados

Modelo de referência independente em Python que recalcula os resultados esperados; cenários injetados na planilha; recálculo no LibreOffice; comparação célula a célula; varredura de erros (#REF!, #VALUE!, #DIV/0!, #NAME?). Cenários: planilha vazia, demonstração, renda zero, valores negativos/inválidos, dívida sem juros, sem parcela, quitada, em atraso, virada de ano, dia 31/fevereiro, metas com prazo vencido, orçamento insuficiente no simulador.

## 5. Entregáveis

Ver `README.md` na raiz da pasta.
