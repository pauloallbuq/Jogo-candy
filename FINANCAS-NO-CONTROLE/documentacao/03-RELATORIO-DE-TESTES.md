# Relatório de testes

Este relatório mostra **como** o produto foi testado, **o que** foi verificado e **o que não pôde ser testado** neste ambiente.

## Método

1. **Modelo de referência independente** (`_desenvolvimento/modelo_referencia.py`): reimplementa em Python todas as regras de negócio (saldos, períodos, cronograma de parcelas, alertas, simulação mês a mês, metas, calendário). Ele não lê as fórmulas da planilha.
2. **Cenários de teste** (`_desenvolvimento/testes.py`): cada cenário gera uma planilha real com dados injetados, que é recalculada no LibreOffice Calc.
3. **Comparação célula a célula** entre o esperado (modelo) e o obtido (planilha), com tolerância de R$ 0,01.
4. **Varredura de erros** em todas as fórmulas (#REF!, #VALUE!, #DIV/0!, #NAME?, #N/A) a cada cenário.
5. **Revisão visual** de todas as abas renderizadas (as imagens estão em `imagens/telas/`).

## Resultado geral

**1456 de 1456 verificações aprovadas (0 falhas)** em 9 cenários. A planilha tem 23.441 fórmulas, e nenhuma retorna erro em nenhum cenário.

| Cenário | O que testa | Verificações | Resultado |
|---|---|---|---|
| C1 Planilha vazia | Arquivo vazio: nenhum erro, zeros, mensagens de orientação. | 116 | ✔ 116/116 |
| C2 Demonstração completa | Demonstração completa (12 meses, 6 dívidas, 3 metas, data fixa 15/12/2026). | 265 | ✔ 265/265 |
| C3 Mês anterior selecionado (julho/2026) | Mesmos dados, com o mês de referência trocado para julho/2026 no seletor do Painel. | 249 | ✔ 249/249 |
| C4 Valores inválidos e campos vazios | Valores negativos, zero, texto no lugar de número, datas inválidas, pagas > total, meta sem valor, prazo vencido, retirada de meta. | 175 | ✔ 175/175 |
| C5 Simulador — três dívidas conhecidas | Três dívidas com resultado conhecido para conferir bola de neve × avalanche × só parcelas. | 136 | ✔ 136/136 |
| C6 Simulador — orçamento insuficiente | Juros maiores que o pagamento (orçamento insuficiente). | 126 | ✔ 126/126 |
| C7 Renda zero (só despesas) | Sem receitas lançadas; renda informada só no Diagnóstico. | 121 | ✔ 121/121 |
| C8 Virada de ano e fim de mês | Virada de ano (data 10/01/2027), parcelas no dia 31, mês de referência fevereiro/2027. | 137 | ✔ 137/137 |
| C9 Ano bissexto (fevereiro/2028) | Ano bissexto: parcela do dia 31/01/2028 cai em 29/02/2028. | 131 | ✔ 131/131 |

Durante o desenvolvimento, a primeira rodada teve 18 divergências. Todas eram erros no **script de teste**: uma janela de alerta mal definida no modelo, coordenadas de célula erradas no calendário e uma expectativa que ignorava a resposta manual do Diagnóstico. Nenhuma estava na planilha. O script foi corrigido, sem mudar a planilha para "forçar" resultados, e a nova rodada fechou sem falhas.

## Cobertura por requisito

| Requisito | Como foi verificado |
|---|---|
| Fórmulas | Varredura de erros + comparação com o modelo em 9 cenários. |
| Receitas e despesas | Totais do mês, 12 meses, por categoria, saldo atual, disponível até o fim do mês. |
| Registro de dívidas | Falta pagar, já pago, próximo vencimento, situação, parcela do mês, por dívida. |
| Bola de neve e avalanche | Meses, juros totais, ordem de pagamento e valor mensal, comparados com uma simulação independente (C2, C5, C6). |
| Metas | Acumulado com aportes e retiradas, %, quanto falta, meses, valor por mês, prazos vencidos. |
| Relatórios | 12 meses (receitas, despesas, parcelas, saldo, dívidas, metas), categorias, mês anterior. |
| Datas e vencimentos | Atrasada, vence hoje, vence em N dias, virada de ano, dia 31, ano bissexto. |
| Campos vazios | Planilha vazia (C1) e linhas incompletas (C4). |
| Valores negativos e inválidos | C4: aviso na linha e exclusão das somas. |
| Cenários financeiros | Saldo positivo, negativo, renda zero, orçamento insuficiente para os juros. |
| Atualização dos indicadores | Troca do mês de referência (C3, C8) e da data de cálculo, com conferência de que tudo se recalcula. |

## Demonstração — resultados esperados (data 15/12/2026)

| Indicador | Esperado (modelo) | Obtido (planilha) |
|---|---|---|
| Painel · Saldo atual | 1.980,75 | 1.980,75 |
| Painel · Receitas do mês | 3.730,00 | 3.730,00 |
| Painel · Despesas + parcelas do mês | 3.800,34 | 3.800,34 |
| Painel · Disponível até o fim do mês | 779,66 | 779,66 |
| Painel · Dívidas em aberto | 10.400,00 | 10.400,00 |
| Painel · Já pago em dívidas | 5.950,00 | 5.950,00 |
| Painel · Contas a vencer (qtd) | 5,00 | 5,00 |
| Painel · Renda comprometida | 1,02 | 1,02 |
| Painel · Contas a vencer (R$) | 781,20 | 781,20 |
| Painel · Contas atrasadas (qtd) | 3,00 | 3,00 |
| Painel · Contas atrasadas (R$) | 509,99 | 509,99 |
| Simulador · bn · meses | 12,00 | 12,00 |
| Simulador · av · meses | 11,00 | 11,00 |
| Simulador · base · meses | 181,00 | 181,00 |
| Simulador · bn · juros totais | 2.544,57 | 2.544,57 |
| Simulador · av · juros totais | 2.338,53 | 2.338,53 |
| Simulador · ordem bn | Loja Gama (fictícia) > Empréstimo do tio (fictício) > Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) | Loja Gama (fictícia) > Empréstimo do tio (fictício) > Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) |
| Simulador · ordem av | Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) > Loja Gama (fictícia) > Empréstimo do tio (fictício) | Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) > Loja Gama (fictícia) > Empréstimo do tio (fictício) |

Notas: renda comprometida é mostrada como fração (1,02 = 102%). "base · meses = 181" significa que, pagando só as parcelas, as dívidas não são quitadas em 15 anos (por causa do cheque especial sem parcela), e a planilha exibe "mais de 15 anos". Nesse caso, os juros não são exibidos ("não se aplica").

## Verificações qualitativas (regras de texto e alertas)

| Cenário | Verificação | Esperado | Obtido |
|---|---|---|---|
| C1 | Simulador · sem dívidas mostra '—' | — | — |
| C1 | Vazio · Diagnóstico indica 'Informe sua renda' | começa com – | – Informe sua renda |
| C1 | Vazio · Primeira sugestão orienta cadastrar receitas | menciona Receitas | •  Comece cadastrando suas receitas na aba Receitas (ou responda à pergunta de renda): o diagnóstico fica mais preciso. |
| C1 | Vazio · Simulador pede cadastro | menciona Dívidas | Cadastre suas dívidas na aba Dívidas para ver a simulação. |
| C1 | Vazio · Desafio em 0% | 0,00 | 0,00 |
| C1 | Vazio · Renda comprometida mostra '—' | — | — |
| C2 | Simulador · ordem bn | Loja Gama (fictícia) > Empréstimo do tio (fictício) > Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) | Loja Gama (fictícia) > Empréstimo do tio (fictício) > Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) |
| C2 | Simulador · ordem av | Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) > Loja Gama (fictícia) > Empréstimo do tio (fictício) | Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) > Loja Gama (fictícia) > Empréstimo do tio (fictício) |
| C2 | Despesas · Plano de celular 08/12 pendente → Atrasada | ✖ Atrasada | ✖ Atrasada |
| C2 | Despesas · Internet 15/12 → Vence hoje | ! Vence hoje | ! Vence hoje |
| C2 | Despesas · Água 18/12 → Vence em 3 dias | ! Vence em 3 dia(s) | ! Vence em 3 dia(s) |
| C2 | Despesas · Streaming 22/12 (7 dias, alerta=5) → Pendente | Pendente | Pendente |
| C2 | Despesas · Aluguel pago → ✔ Pago | ✔ Pago | ✔ Pago |
| C2 | Dívida 3 (Loja Gama) → atrasada desde 05/12 | ✖ Atrasada desde 05/12 | ✖ Atrasada desde 05/12 |
| C2 | Dívida 5 (tio) → vence hoje | ! Vence hoje | ! Vence hoje |
| C2 | Dívida 6 → Quitada | ✔ Quitada | ✔ Quitada |
| C2 | Receitas · venda 20/12 → A receber | A receber | A receber |
| C2 | Simulador · conclusão gerada | texto com 'juros' | Com estes dados, a avalanche gera cerca de R$ 206.04 a menos em juros. A bola de neve quita a primeira dívida em 2 mês(es) — escolha o que for mais fácil de manter.  Atenção: 1 dívida(s) sem juros informados (consideradas 0%).  1 dívida(s) sem parcela: só recebem o valor extra. |
| C2 | Desafio · 8 tarefas marcadas + detectadas ≥ 40% | ≥ 0.40 | 0,60 |
| C2 | Diagnóstico · indicador de atraso | começa com ✖ | ✖ 3 conta(s) em atraso |
| C2 | Diagnóstico · 1ª sugestão trata das contas em atraso | menciona atraso | •  Há contas em atraso. Fale com o credor o quanto antes para negociar: juros e multas podem aumentar o valor. |
| C2 | Diagnóstico · sugestão sobre juros não informados | presente | True |
| C3 | Simulador · ordem bn | Loja Gama (fictícia) > Empréstimo do tio (fictício) > Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) | Loja Gama (fictícia) > Empréstimo do tio (fictício) > Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) |
| C3 | Simulador · ordem av | Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) > Loja Gama (fictícia) > Empréstimo do tio (fictício) | Cheque especial Banco Alfa > Cartão Banco Alfa (fictício) > Financeira Beta (fictícia) > Loja Gama (fictícia) > Empréstimo do tio (fictício) |
| C4 | Simulador · ordem bn | Sem data > Negociando | Sem data > Negociando |
| C4 | Simulador · ordem av | Negociando > Sem data | Negociando > Sem data |
| C4 | Receita negativa → ⚠ Valor inválido | ⚠ Valor inválido | ⚠ Valor inválido |
| C4 | Receita com texto no valor → ⚠ Valor inválido | ⚠ Valor inválido | ⚠ Valor inválido |
| C4 | Receita sem data → ⚠ Informe a data | ⚠ Informe a data | ⚠ Informe a data |
| C4 | Despesa zero → ⚠ Valor inválido | ⚠ Valor inválido | ⚠ Valor inválido |
| C4 | Despesa com data em texto → ⚠ Informe a data | ⚠ Informe a data | ⚠ Informe a data |
| C4 | Despesa negativa → ⚠ Valor inválido | ⚠ Valor inválido | ⚠ Valor inválido |
| C4 | Dívida com pagas > total → ⚠ Pagas > total | ⚠ Pagas > total | ⚠ Pagas > total |
| C4 | Dívida sem data → ⚠ Informe o vencimento | ⚠ Informe o vencimento | ⚠ Informe o vencimento |
| C4 | Meta com valor 0 → ⚠ Informe o valor desejado | ⚠ Informe o valor desejado | ⚠ Informe o valor desejado |
| C4 | Meta com prazo vencido → ! Prazo encerrado | ! Prazo encerrado | ! Prazo encerrado |
| C5 | Simulador · ordem bn | Dívida B > Dívida A > Dívida C | Dívida B > Dívida A > Dívida C |
| C5 | Simulador · ordem av | Dívida C > Dívida B > Dívida A | Dívida C > Dívida B > Dívida A |
| C5 | Bola de neve: ordem por menor saldo | 1º Dívida B | 1º  Dívida B |
| C5 | Avalanche: ordem por maior juros | 1º Dívida C | 1º  Dívida C |
| C6 | Simulador · ordem bn | Rotativo | Rotativo |
| C6 | Simulador · ordem av | Rotativo | Rotativo |
| C6 | Juros > pagamento → 'mais de 15 anos' | mais de 15 anos | mais de 15 anos |
| C6 | Aviso de orçamento insuficiente | começa com ⚠ | ⚠ Com o valor atual, as dívidas não são quitadas em 15 anos (os juros consomem os pagamentos ou há dívidas sem parcela). Aumente o valor extra ou negocie as condições. |
| C7 | Simulador · sem dívidas mostra '—' | — | — |
| C7 | Comprometida sem renda → '—' | — | — |
| C7 | Indicador de equilíbrio (2.500 − 900) → sobra | começa com ✔ | ✔ Sobra dinheiro no mês |
| C7 | Indicador de comprometimento usa renda informada (36%) | começa com ✔ | ✔ Dentro da referência (70%) |
| C7 | Diagnóstico usa resposta manual de renda quando informada | 2.500,00 | 2.500,00 |
| C8 | Simulador · ordem bn | Cartão X > Loja Y | Cartão X > Loja Y |
| C8 | Simulador · ordem av | Cartão X > Loja Y | Cartão X > Loja Y |
| C8 | 1ª parcela 31/01/2026, 12 pagas → próximo 31/01/2027 | 31/01/2027 | 31/01/2027 |
| C8 | 1ª parcela 31/10/2026 → parcela de fev/2027 vence 28/02 | 28/02/2027 | 28/02/2027 |
| C9 | Simulador · ordem bn | Parcelado Z | Parcelado Z |
| C9 | Simulador · ordem av | Parcelado Z | Parcelado Z |
| C9 | 1ª parcela 31/01/2028 → fev/2028 vence 29/02 (bissexto) | 29/02/2028 | 29/02/2028 |

A lista completa, com as 1.456 verificações, está em `testes/resultados-detalhados.csv`.

## Limitações dos testes (transparência)

- **Microsoft Excel e Google Sheets não estavam disponíveis** no ambiente de desenvolvimento. Os cálculos foram executados no LibreOffice Calc, que usa o mesmo formato de arquivo e as mesmas funções. Todas as funções usadas (SUMIFS, COUNTIFS, SUMPRODUCT, INDEX, MATCH, SMALL, EDATE, EOMONTH, IFERROR, REPT, FIXED, WEEKDAY etc.) são nativas e documentadas no Excel 2010+ e no Google Sheets. Não há XLOOKUP, FILTER, LET, matrizes dinâmicas nem macros.
- O arquivo é salvo com a opção **recalcular tudo ao abrir**, então o Excel recalcula com a data do dia.
- A aparência dos gráficos pode variar levemente entre os aplicativos.

## Roteiro rápido de aceite em Excel e Google Sheets (10 minutos)

1. Abra `demonstracao/FINANCAS-NO-CONTROLE-DEMO.xlsx`.
2. Painel: confira Saldo atual **R$ 1.980,75**, Receitas **R$ 3.730,00**, Despesas **R$ 3.800,34**, Disponível **R$ 779,66**, Dívidas em aberto **R$ 10.400,00**, Contas a vencer **5**.
3. Simulador: bola de neve em **12 meses**, avalanche em **11 meses**, juros de **R$ 2.544,57** × **R$ 2.338,53**.
4. Troque o mês no Painel para *julho/2026*: o Calendário deve mostrar julho, e Receitas do mês deve indicar **R$ 3.450,00**.
5. Em Despesas, mude o Status do *Plano de celular* de 08/12 para Pago: o alerta some do Painel e o Saldo atual cai R$ 59,99.
6. Em Dívidas, mude *Parcelas pagas* da Loja Gama de 6 para 7: a situação deixa de ser "Atrasada".
7. Abra `FINANCAS-NO-CONTROLE.xlsx` (vazio) e confira que não há nenhum erro (#) em nenhuma aba.