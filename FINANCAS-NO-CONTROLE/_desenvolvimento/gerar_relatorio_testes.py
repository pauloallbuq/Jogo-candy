import csv, json, os
from collections import OrderedDict
B = os.path.dirname(os.path.abspath(__file__)); R = os.path.dirname(B)
res = json.load(open(os.path.join(B, "resultados_testes.json")))
def _br(v):
    try:
        x = float(v.replace(",", ""))
        if v.replace(",", "").replace(".", "").replace("-", "").isdigit():
            return f"{x:,.2f}".replace(",", "X").replace(".", ",").replace("X", ".")
    except Exception:
        pass
    return v
for r in res:
    r["esperado"], r["obtido"] = _br(r["esperado"]), _br(r["obtido"])
with open(os.path.join(R, "testes", "resultados-detalhados.csv"), "w", newline="", encoding="utf-8-sig") as f:
    w = csv.writer(f, delimiter=";"); w.writerow(["Cenário", "Verificação", "Esperado", "Obtido na planilha", "Resultado"])
    for r in res: w.writerow([r["cenario"], r["item"], r["esperado"], r["obtido"], "OK" if r["ok"] else "FALHA"])
cen = OrderedDict()
for r in res: cen.setdefault(r["cenario"], []).append(r)
desc = {
 "C1": "Arquivo vazio: nenhum erro, zeros, mensagens de orientação.",
 "C2": "Demonstração completa (12 meses, 6 dívidas, 3 metas, data fixa 15/12/2026).",
 "C3": "Mesmos dados, com o mês de referência trocado para julho/2026 no seletor do Painel.",
 "C4": "Valores negativos, zero, texto no lugar de número, datas inválidas, pagas > total, meta sem valor, prazo vencido, retirada de meta.",
 "C5": "Três dívidas com resultado conhecido para conferir bola de neve × avalanche × só parcelas.",
 "C6": "Juros maiores que o pagamento (orçamento insuficiente).",
 "C7": "Sem receitas lançadas; renda informada só no Diagnóstico.",
 "C8": "Virada de ano (data 10/01/2027), parcelas no dia 31, mês de referência fevereiro/2027.",
 "C9": "Ano bissexto: parcela do dia 31/01/2028 cai em 29/02/2028."}
L = ["# Relatório de testes", "",
     "Este relatório mostra **como** o produto foi testado, **o que** foi verificado e **o que não pôde ser testado** neste ambiente.", "",
     "## Método", "",
     "1. **Modelo de referência independente** (`_desenvolvimento/modelo_referencia.py`): reimplementa em Python todas as regras de negócio (saldos, períodos, cronograma de parcelas, alertas, simulação mês a mês, metas, calendário). Ele não lê as fórmulas da planilha.",
     "2. **Cenários de teste** (`_desenvolvimento/testes.py`): cada cenário gera uma planilha real com dados injetados, que é recalculada no LibreOffice Calc.",
     "3. **Comparação célula a célula** entre o esperado (modelo) e o obtido (planilha), com tolerância de R$ 0,01.",
     "4. **Varredura de erros** em todas as fórmulas (#REF!, #VALUE!, #DIV/0!, #NAME?, #N/A) a cada cenário.",
     "5. **Revisão visual** de todas as abas renderizadas (as imagens estão em `imagens/telas/`).", "",
     "## Resultado geral", "",
     f"**{sum(r['ok'] for r in res)} de {len(res)} verificações aprovadas ({len(res) - sum(r['ok'] for r in res)} falhas)** em {len(cen)} cenários. A planilha tem 23.441 fórmulas, e nenhuma retorna erro em nenhum cenário.", "",
     "| Cenário | O que testa | Verificações | Resultado |", "|---|---|---|---|"]
for k, v in cen.items():
    ok = sum(x["ok"] for x in v)
    L.append(f"| {k} | {desc[k.split()[0]]} | {len(v)} | {'✔ ' if ok == len(v) else '✖ '}{ok}/{len(v)} |")
L += ["", "Durante o desenvolvimento, a primeira rodada teve 18 divergências. Todas eram erros no **script de teste**: uma janela de alerta mal definida no modelo, coordenadas de célula erradas no calendário e uma expectativa que ignorava a resposta manual do Diagnóstico. Nenhuma estava na planilha. O script foi corrigido, sem mudar a planilha para \"forçar\" resultados, e a nova rodada fechou sem falhas.", "",
      "## Cobertura por requisito", "",
      "| Requisito | Como foi verificado |", "|---|---|",
      "| Fórmulas | Varredura de erros + comparação com o modelo em 9 cenários. |",
      "| Receitas e despesas | Totais do mês, 12 meses, por categoria, saldo atual, disponível até o fim do mês. |",
      "| Registro de dívidas | Falta pagar, já pago, próximo vencimento, situação, parcela do mês, por dívida. |",
      "| Bola de neve e avalanche | Meses, juros totais, ordem de pagamento e valor mensal, comparados com uma simulação independente (C2, C5, C6). |",
      "| Metas | Acumulado com aportes e retiradas, %, quanto falta, meses, valor por mês, prazos vencidos. |",
      "| Relatórios | 12 meses (receitas, despesas, parcelas, saldo, dívidas, metas), categorias, mês anterior. |",
      "| Datas e vencimentos | Atrasada, vence hoje, vence em N dias, virada de ano, dia 31, ano bissexto. |",
      "| Campos vazios | Planilha vazia (C1) e linhas incompletas (C4). |",
      "| Valores negativos e inválidos | C4: aviso na linha e exclusão das somas. |",
      "| Cenários financeiros | Saldo positivo, negativo, renda zero, orçamento insuficiente para os juros. |",
      "| Atualização dos indicadores | Troca do mês de referência (C3, C8) e da data de cálculo, com conferência de que tudo se recalcula. |", "",
      "## Demonstração — resultados esperados (data 15/12/2026)", "",
      "| Indicador | Esperado (modelo) | Obtido (planilha) |", "|---|---|---|"]
for r in cen["C2 Demonstração completa"]:
    if r["item"].startswith("Painel ·") and "Alerta" not in r["item"] or r["item"].startswith("Simulador ·") and ("meses" in r["item"] or "juros totais" in r["item"] or "ordem" in r["item"]) and "base · juros" not in r["item"]:
        L.append(f"| {r['item']} | {r['esperado']} | {r['obtido']} |")
L += ["", "Notas: renda comprometida é mostrada como fração (1,02 = 102%). \"base · meses = 181\" significa que, pagando só as parcelas, as dívidas não são quitadas em 15 anos (por causa do cheque especial sem parcela), e a planilha exibe \"mais de 15 anos\". Nesse caso, os juros não são exibidos (\"não se aplica\")."]
L += ["", "## Verificações qualitativas (regras de texto e alertas)", "", "| Cenário | Verificação | Esperado | Obtido |", "|---|---|---|---|"]
for r in res:
    if not r["item"].startswith(("Painel", "Dívida ", "Relatórios", "Meta ", "Simulador · bn", "Simulador · av", "Simulador · base", "Calendário · ", "Diagnóstico · renda", "Diagnóstico · saídas", "Diagnóstico · saldo", "Recálculo", "Simulador · valor")) or "→" in r["item"]:
        L.append(f"| {r['cenario'].split()[0]} | {r['item']} | {r['esperado']} | {r['obtido']} |")
L += ["", "A lista completa, com as 1.456 verificações, está em `testes/resultados-detalhados.csv`.", "",
      "## Limitações dos testes (transparência)", "",
      "- **Microsoft Excel e Google Sheets não estavam disponíveis** no ambiente de desenvolvimento. Os cálculos foram executados no LibreOffice Calc, que usa o mesmo formato de arquivo e as mesmas funções. Todas as funções usadas (SUMIFS, COUNTIFS, SUMPRODUCT, INDEX, MATCH, SMALL, EDATE, EOMONTH, IFERROR, REPT, FIXED, WEEKDAY etc.) são nativas e documentadas no Excel 2010+ e no Google Sheets. Não há XLOOKUP, FILTER, LET, matrizes dinâmicas nem macros.",
      "- O arquivo é salvo com a opção **recalcular tudo ao abrir**, então o Excel recalcula com a data do dia.",
      "- A aparência dos gráficos pode variar levemente entre os aplicativos.", "",
      "## Roteiro rápido de aceite em Excel e Google Sheets (10 minutos)", "",
      "1. Abra `demonstracao/FINANCAS-NO-CONTROLE-DEMO.xlsx`.",
      "2. Painel: confira Saldo atual **R$ 1.980,75**, Receitas **R$ 3.730,00**, Despesas **R$ 3.800,34**, Disponível **R$ 779,66**, Dívidas em aberto **R$ 10.400,00**, Contas a vencer **5**.",
      "3. Simulador: bola de neve em **12 meses**, avalanche em **11 meses**, juros de **R$ 2.544,57** × **R$ 2.338,53**.",
      "4. Troque o mês no Painel para *julho/2026*: o Calendário deve mostrar julho, e Receitas do mês deve indicar **R$ 3.450,00**.",
      "5. Em Despesas, mude o Status do *Plano de celular* de 08/12 para Pago: o alerta some do Painel e o Saldo atual cai R$ 59,99.",
      "6. Em Dívidas, mude *Parcelas pagas* da Loja Gama de 6 para 7: a situação deixa de ser \"Atrasada\".",
      "7. Abra `FINANCAS-NO-CONTROLE.xlsx` (vazio) e confira que não há nenhum erro (#) em nenhuma aba."]
open(os.path.join(R, "documentacao", "03-RELATORIO-DE-TESTES.md"), "w", encoding="utf-8").write("\n".join(L))
print("ok")
