"""Bateria de testes: gera cenários, recalcula no LibreOffice e compara com o modelo de referência."""
import json, os, subprocess, sys, glob
from datetime import date, datetime
from openpyxl import load_workbook

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build import construir, DIV1, MET1, NDIV
from dados_demo import dados_demo
from modelo_referencia import Modelo, D, edate

BASE = os.path.dirname(os.path.abspath(__file__))
TMP = os.path.join(BASE, "_cenarios")
os.makedirs(TMP, exist_ok=True)
RECALC = glob.glob("/root/.claude/skills/synced/*/xlsx/scripts/recalc.py")[0]
HOJE = date(2026, 12, 15)
TOL = 0.011
resultados = []


def recalc(path):
    out = subprocess.run([sys.executable, RECALC, path, "300"], capture_output=True, text=True)
    return json.loads(out.stdout)


def chk(cen, item, esperado, obtido):
    if isinstance(esperado, (int, float)) and not isinstance(esperado, bool):
        ok = isinstance(obtido, (int, float)) and abs(esperado - obtido) <= TOL
    elif isinstance(esperado, date):
        ok = obtido is not None and D(obtido) == esperado
    elif callable(esperado):
        ok = bool(esperado(obtido)); esperado = getattr(esperado, "desc", "regra")
    else:
        ok = (esperado == obtido) or (esperado in ("", None) and obtido in ("", None))
    resultados.append(dict(cenario=cen, item=item, esperado=fmt(esperado), obtido=fmt(obtido), ok=ok))
    return ok


def fmt(v):
    if isinstance(v, float):
        return f"{v:,.2f}"
    if isinstance(v, (date, datetime)):
        return D(v).strftime("%d/%m/%Y")
    return "" if v is None else str(v)


def regra(desc, f):
    f.desc = desc
    return f


def rodar(nome, dados, cfg, extra_checks=None):
    cfg = dict(cfg)
    cfg.setdefault("data_calc", HOJE)
    path = os.path.join(TMP, nome.split(" ")[0] + ".xlsx")
    construir(path, dados, cfg)
    rc = recalc(path)
    chk(nome, "Recálculo sem erros de fórmula (#REF!, #VALUE!, #DIV/0!, #NAME?…)", "0", str(rc.get("total_errors", rc)))
    wb = load_workbook(path, data_only=True)
    m = Modelo(dados, cfg)
    P, Mo, Dv, Rl, Me, Si, Ca, Di = (wb[n] for n in ["Painel", "Motor", "Dívidas", "Relatórios", "Metas", "Simulador", "Calendário", "Diagnóstico"])
    p = m.painel()
    # ---- Painel
    for ref, k, rot in [("B8", "saldo", "Saldo atual"), ("D8", "rec", "Receitas do mês"), ("F8", "des", "Despesas + parcelas do mês"),
                        ("H8", "disp", "Disponível até o fim do mês"), ("B13", "falta", "Dívidas em aberto"),
                        ("D13", "pago", "Já pago em dívidas"), ("H13", "avencer_qtd", "Contas a vencer (qtd)")]:
        chk(nome, f"Painel · {rot}", float(p[k]), P[ref].value)
    chk(nome, "Painel · Renda comprometida", p["comp"] if p["comp"] == "—" else float(p["comp"]), P["F13"].value)
    chk(nome, "Painel · Contas a vencer (R$)", float(p["avencer_val"]), Mo["L2"].value)
    chk(nome, "Painel · Contas atrasadas (qtd)", float(p["atras_qtd"]), Mo["I2"].value)
    chk(nome, "Painel · Contas atrasadas (R$)", float(p["atras_val"]), Mo["J2"].value)
    lista = p["lista"]
    for k in range(6):
        r = 19 + k
        if k < len(lista):
            chk(nome, f"Painel · Alerta {k + 1} (conta)", lista[k][0], P[f"B{r}"].value)
            chk(nome, f"Painel · Alerta {k + 1} (vencimento)", lista[k][1], P[f"D{r}"].value)
            chk(nome, f"Painel · Alerta {k + 1} (valor)", float(lista[k][2]), P[f"F{r}"].value)
        elif k == 0:
            chk(nome, "Painel · Mensagem sem alertas", regra("começa com ✔", lambda v: str(v).startswith("✔")), P["B19"].value)
    # ---- Dívidas
    for i, row in enumerate(dados.get("dividas", [])):
        c = m.div_calc(row); r = DIV1 + i
        chk(nome, f"Dívida {i + 1} · Falta pagar", float(c["M"]), Dv[f"M{r}"].value)
        chk(nome, f"Dívida {i + 1} · Já pago", float(c["N"]), Dv[f"N{r}"].value)
        chk(nome, f"Dívida {i + 1} · Próximo vencimento", c["L"] if c["L"] else "", Dv[f"L{r}"].value)
        chk(nome, f"Dívida {i + 1} · Código de situação", float(c["Y"]), Dv[f"Y{r}"].value)
        v, venc, paga = m.parcela_mes_info(row)
        chk(nome, f"Dívida {i + 1} · Parcela no mês de referência", float(v), Dv[f"S{r}"].value)
    # ---- Relatórios (12 meses)
    for i in range(12):
        k = i - 11; r = 16 + i; e = m.relatorio_linha(k)
        for col, key in zip("CDEGHIJ", ["rec", "des", "par", "saldo", "pago", "falta", "metas"]):
            chk(nome, f"Relatórios · mês {k:+d} · {key}", float(e[key]), Rl[f"{col}{r}"].value)
    # categorias no mês de referência
    from build import CAT_DES
    for j, cat in enumerate(CAT_DES):
        chk(nome, f"Relatórios · categoria {cat} (mês ref.)", float(m.des_periodo(m.ref, m.ref_fim, cat)), Rl[f"N{32 + j}"].value)
    # ---- Metas
    for i, mt in enumerate(dados.get("metas", [])):
        c = m.meta_calc(mt); r = MET1 + i
        chk(nome, f"Meta {i + 1} · Acumulado", float(c["acum"]), Me[f"G{r}"].value)
        chk(nome, f"Meta {i + 1} · % concluído", float(c["pct"]), Me[f"H{r}"].value)
        chk(nome, f"Meta {i + 1} · Quanto falta", float(c["falta"]), Me[f"I{r}"].value)
        if c["meses"] is not None:
            chk(nome, f"Meta {i + 1} · Meses até a data", float(c["meses"]), Me[f"J{r}"].value)
            chk(nome, f"Meta {i + 1} · Guardar por mês", float(c["por_mes"]), Me[f"K{r}"].value)
    # ---- Simulador
    sim = m.simulacao(cfg.get("extra", 0) or 0)
    Ms = wb["MotorSim"]
    if sim:
        for col, key in (("S", "bn"), ("T", "av"), ("U", "base")):
            chk(nome, f"Simulador · {key} · meses", float(sim[key]["meses"]), Ms[f"{col}1"].value)
        for col, key in (("V", "bn"), ("W", "av"), ("X", "base")):
            chk(nome, f"Simulador · {key} · juros totais", round(sim[key]["juros"], 2), round(Ms[f"{col}1"].value, 2))
        for key, r0 in (("bn", 22), ("av", 40)):
            got = [str(Si[f"B{r0 + k}"].value).split("  ", 1)[-1] for k in range(len(sim[key]["ordem"]))]
            chk(nome, f"Simulador · ordem {key}", " > ".join(sim[key]["ordem"]), " > ".join(got))
        chk(nome, "Simulador · valor mensal destinado", float(sim["T"]), Ms["B18"].value)
    else:
        chk(nome, "Simulador · sem dívidas mostra '—'", "—", Si["C12"].value)
    # ---- Calendário (agenda do mês)
    dias = {}
    for r in m.rec_validas():
        if m.ref <= D(r[2]) <= m.ref_fim: dias.setdefault(D(r[2]), [0, 0, 0])[0] += r[1]
    for r in m.des_validas():
        if m.ref <= D(r[2]) <= m.ref_fim: dias.setdefault(D(r[2]), [0, 0, 0])[1] += r[1]
    for row in dados.get("dividas", []):
        v, venc, _ = m.parcela_mes_info(row)
        if v: dias.setdefault(venc, [0, 0, 0])[2] += v
    for k, dd in enumerate(sorted(dias)):
        r = 21 + k
        chk(nome, f"Calendário · agenda dia {dd.strftime('%d/%m')}", dd, Ca[f"B{r}"].value)
        for col, j in zip("CDE", range(3)):
            chk(nome, f"Calendário · {dd.strftime('%d/%m')} col {col}", float(dias[dd][j]), Ca[f"{col}{r}"].value)
    chk(nome, "Calendário · nº de dias com movimento", len(dias), sum(1 for k in range(31) if Ca[f"B{21 + k}"].value not in (None, "")))
    # ---- Diagnóstico
    resp = cfg.get("diagnostico", {})
    renda = resp["renda"] + max(0, m.rec_periodo(m.ref, m.ref_fim) - m.rec_periodo(m.ref, m.ref_fim, "Salário")) if "renda" in resp else m.rec_periodo(m.ref, m.ref_fim)
    saidas = p["des"]
    chk(nome, "Diagnóstico · renda total", float(renda), Di["C17"].value)
    chk(nome, "Diagnóstico · saídas", float(saidas), Di["C18"].value)
    chk(nome, "Diagnóstico · saldo estimado", float(renda - saidas), Di["C19"].value)
    if extra_checks:
        extra_checks(nome, wb, m, chk)
    return wb


# =============================================================== CENÁRIOS
def cen_vazio(n, wb, m, chk):
    chk(n, "Vazio · Diagnóstico indica 'Informe sua renda'", regra("começa com –", lambda v: str(v).startswith("–")), wb["Diagnóstico"]["C27"].value)
    chk(n, "Vazio · Primeira sugestão orienta cadastrar receitas", regra("menciona Receitas", lambda v: "Receitas" in str(v)), wb["Diagnóstico"]["B34"].value)
    chk(n, "Vazio · Simulador pede cadastro", regra("menciona Dívidas", lambda v: "Dívidas" in str(v)), wb["Simulador"]["B17"].value)
    chk(n, "Vazio · Desafio em 0%", 0.0, wb["Desafio 30 Dias"]["H5"].value)
    chk(n, "Vazio · Renda comprometida mostra '—'", "—", wb["Painel"]["F13"].value)


def cen_demo(n, wb, m, chk):
    S = wb["Despesas"]; Dv = wb["Dívidas"]
    sit = {S[f"B{r}"].value + S[f"D{r}"].value.strftime("%d/%m"): S[f"I{r}"].value for r in range(7, 200) if S[f"B{r}"].value and S[f"D{r}"].value.month == 12}
    chk(n, "Despesas · Plano de celular 08/12 pendente → Atrasada", "✖ Atrasada", sit.get("Plano de celular08/12"))
    chk(n, "Despesas · Internet 15/12 → Vence hoje", "! Vence hoje", sit.get("Internet15/12"))
    chk(n, "Despesas · Água 18/12 → Vence em 3 dias", "! Vence em 3 dia(s)", sit.get("Água18/12"))
    chk(n, "Despesas · Streaming 22/12 (7 dias, alerta=5) → Pendente", "Pendente", sit.get("Streaming22/12"))
    chk(n, "Despesas · Aluguel pago → ✔ Pago", "✔ Pago", sit.get("Aluguel10/12"))
    chk(n, "Dívida 3 (Loja Gama) → atrasada desde 05/12", "✖ Atrasada desde 05/12", Dv["P10"].value)
    chk(n, "Dívida 5 (tio) → vence hoje", "! Vence hoje", Dv["P12"].value)
    chk(n, "Dívida 6 → Quitada", "✔ Quitada", Dv["P13"].value)
    chk(n, "Dívida 1 · barra de progresso", regra("contém ■ e %", lambda v: "■" in str(v) and str(v).endswith("%")), Dv["O8"].value)
    chk(n, "Receitas · venda 20/12 → A receber", "A receber", next(wb["Receitas"][f"H{r}"].value for r in range(7, 40) if wb["Receitas"][f"B{r}"].value == "Venda de doces"))
    chk(n, "Simulador · avalanche começa pelo cheque especial (7,9%)", regra("Cheque especial", lambda v: "Cheque especial" in str(v)), wb["Simulador"]["B40"].value)
    chk(n, "Simulador · conclusão gerada", regra("texto com 'juros'", lambda v: "juros" in str(v)), wb["Simulador"]["B17"].value)
    chk(n, "Simulador · aviso de dívida sem juros", regra("menciona 'sem juros'", lambda v: "sem juros" in str(v)), wb["Simulador"]["B17"].value)
    chk(n, "Desafio · 8 tarefas marcadas + detectadas ≥ 40%", regra("≥ 0.40", lambda v: v >= 0.40), wb["Desafio 30 Dias"]["H5"].value)
    chk(n, "Calendário · dia 08/12 marcado como atraso (código 3)", 3.0, wb["Calendário"]["M9"].value)
    chk(n, "Calendário · hoje (15/12) destacado (código 2)", 2.0, wb["Calendário"]["M10"].value)
    chk(n, "Diagnóstico · indicador de atraso", regra("começa com ✖", lambda v: str(v).startswith("✖")), wb["Diagnóstico"]["C30"].value)
    chk(n, "Diagnóstico · 1ª sugestão trata das contas em atraso", regra("menciona atraso", lambda v: "atraso" in str(v)), wb["Diagnóstico"]["B34"].value)
    chk(n, "Diagnóstico · sugestão sobre juros não informados", regra("presente", lambda v: any("juros de cada dívida" in str(wb["Diagnóstico"][f"B{r}"].value) for r in range(34, 40))), True)
    chk(n, "Relatórios · comparação com mês anterior (receitas)", float(m.rec_periodo(date(2026, 11, 1), date(2026, 11, 30))), wb["Relatórios"]["D7"].value)


def cen_invalidos(n, wb, m, chk):
    R = wb["Receitas"]; S = wb["Despesas"]; Dv = wb["Dívidas"]
    chk(n, "Receita negativa → ⚠ Valor inválido", "⚠ Valor inválido", R["H7"].value)
    chk(n, "Receita com texto no valor → ⚠ Valor inválido", "⚠ Valor inválido", R["H8"].value)
    chk(n, "Receita sem data → ⚠ Informe a data", "⚠ Informe a data", R["H9"].value)
    chk(n, "Despesa zero → ⚠ Valor inválido", "⚠ Valor inválido", S["I7"].value)
    chk(n, "Despesa com data em texto → ⚠ Informe a data", "⚠ Informe a data", S["I8"].value)
    chk(n, "Despesa negativa → ⚠ Valor inválido", "⚠ Valor inválido", S["I9"].value)
    chk(n, "Dívida com pagas > total → ⚠ Pagas > total", "⚠ Pagas > total", Dv["P8"].value)
    chk(n, "Dívida sem data → ⚠ Informe o vencimento", "⚠ Informe o vencimento", Dv["P9"].value)
    chk(n, "Meta com valor 0 → ⚠ Informe o valor desejado", "⚠ Informe o valor desejado", wb["Metas"]["M7"].value)
    chk(n, "Meta com prazo vencido → ! Prazo encerrado", "! Prazo encerrado", wb["Metas"]["M8"].value)


def cen_simulador(n, wb, m, chk):
    chk(n, "Bola de neve: ordem por menor saldo", regra("1º Dívida B", lambda v: "Dívida B" in str(v)), wb["Simulador"]["B22"].value)
    chk(n, "Avalanche: ordem por maior juros", regra("1º Dívida C", lambda v: "Dívida C" in str(v)), wb["Simulador"]["B40"].value)


def cen_insuficiente(n, wb, m, chk):
    chk(n, "Juros > pagamento → 'mais de 15 anos'", "mais de 15 anos", wb["Simulador"]["C12"].value)
    chk(n, "Aviso de orçamento insuficiente", regra("começa com ⚠", lambda v: str(v).startswith("⚠")), wb["Simulador"]["B17"].value)


def cen_renda_zero(n, wb, m, chk):
    chk(n, "Comprometida sem renda → '—'", "—", wb["Painel"]["F13"].value)
    chk(n, "Indicador de equilíbrio (2.500 − 900) → sobra", regra("começa com ✔", lambda v: str(v).startswith("✔")), wb["Diagnóstico"]["C29"].value)
    chk(n, "Indicador de comprometimento usa renda informada (36%)", regra("começa com ✔", lambda v: str(v).startswith("✔")), wb["Diagnóstico"]["C27"].value)
    chk(n, "Diagnóstico usa resposta manual de renda quando informada", 2500.0, wb["Diagnóstico"]["D7"].value)


def cen_virada(n, wb, m, chk):
    Dv = wb["Dívidas"]
    chk(n, "1ª parcela 31/01/2026, 12 pagas → próximo 31/01/2027", date(2027, 1, 31), Dv["L8"].value)
    chk(n, "1ª parcela 31/10/2026 → parcela de fev/2027 vence 28/02", date(2027, 2, 28), Dv["T9"].value)


def cen_bissexto(n, wb, m, chk):
    chk(n, "1ª parcela 31/01/2028 → fev/2028 vence 29/02 (bissexto)", date(2028, 2, 29), wb["Dívidas"]["T8"].value)


if __name__ == "__main__":
    dd, cfgd = dados_demo()
    d = date
    cenarios = [
        ("C1 Planilha vazia", {}, {}, cen_vazio),
        ("C2 Demonstração completa", dd, cfgd, cen_demo),
        ("C3 Mês anterior selecionado (julho/2026)", dd, dict(cfgd, mes_ref="julho/2026", mes_ref_data=d(2026, 7, 1)), None),
        ("C4 Valores inválidos e campos vazios", {
            "receitas": [("Negativa", -500, d(2026, 12, 2), "Salário", "Única", ""), ("Texto", "abc", d(2026, 12, 3), "Salário", "Única", ""),
                         ("Sem data", 300, None, "Freelance", "Única", ""), ("Válida", 1000, d(2026, 12, 4), "Salário", "Mensal", "")],
            "despesas": [("Zero", 0, d(2026, 12, 2), "Outros", "Pago", "Pix", "Única"), ("Data texto", 50, "31/02/2026", "Outros", "Pendente", "Pix", "Única"),
                         ("Negativa", -20, d(2026, 12, 3), "Outros", "Pago", "Pix", "Única"), ("Válida", 200, d(2026, 12, 5), "Moradia", None, "Pix", "Única"),
                         ("Sem categoria", 30, d(2026, 12, 6), None, "Pago", None, None)],
            "dividas": [("Pagas demais", "Outros", 1000, None, 0.02, 100, 10, 12, d(2026, 1, 10), "Ativa"),
                        ("Sem data", "Outros", 500, 500, None, None, None, None, None, "Ativa"),
                        ("Negociando", "Empréstimo pessoal", 2000, 1800, 0.03, 200, 10, 1, d(2026, 11, 28), "Negociando")],
            "metas": [("Meta zero", "Outro", 0, 0, d(2027, 1, 1)), ("Prazo vencido", "Comprar algo", 1000, 200, d(2026, 10, 1)),
                      ("Sem data", "Outro", 500, 100, None)],
            "aportes": [(d(2026, 12, 1), "Prazo vencido", 100, ""), (d(2026, 12, 2), "Prazo vencido", -50, "retirada")]},
         {"saldo": 100, "inicio": d(2026, 12, 1)}, cen_invalidos),
        ("C5 Simulador — três dívidas conhecidas", {"dividas": [
            ("Dívida A", "Outros", 1000, 1000, 0.0, 100, 10, 0, d(2027, 1, 10), "Ativa"),
            ("Dívida B", "Outros", 500, 500, 0.02, 50, 12, 0, d(2027, 1, 10), "Ativa"),
            ("Dívida C", "Outros", 3000, 3000, 0.05, 150, 36, 0, d(2027, 1, 10), "Ativa")]}, {"extra": 100}, cen_simulador),
        ("C6 Simulador — orçamento insuficiente", {"dividas": [
            ("Rotativo", "Cartão de crédito", 10000, 10000, 0.05, 300, None, None, d(2027, 1, 10), "Ativa")]}, {"extra": 0}, cen_insuficiente),
        ("C7 Renda zero (só despesas)", {"despesas": [("Aluguel", 900, d(2026, 12, 10), "Moradia", "Pendente", "Boleto", "Mensal")]},
         {"diagnostico": {"renda": 2500}}, cen_renda_zero),
        ("C8 Virada de ano e fim de mês", {"dividas": [
            ("Cartão X", "Cartão de crédito", 1400, None, 0.03, 100, 14, 12, d(2026, 1, 31), "Ativa"),
            ("Loja Y", "Crediário / loja", 600, None, None, 100, 6, 2, d(2026, 10, 31), "Ativa")],
            "receitas": [("Salário", 3000, d(2027, 1, 5), "Salário", "Mensal", ""), ("Salário", 3000, d(2026, 12, 5), "Salário", "Mensal", "")]},
         {"data_calc": d(2027, 1, 10), "mes_ref": "fevereiro/2027", "mes_ref_data": d(2027, 2, 1), "inicio": d(2026, 12, 1), "saldo": 500}, cen_virada),
        ("C9 Ano bissexto (fevereiro/2028)", {"dividas": [("Parcelado Z", "Outros", 1200, None, 0.0, 100, 12, 0, d(2028, 1, 31), "Ativa")]},
         {"data_calc": d(2028, 2, 10), "inicio": d(2028, 2, 1)}, cen_bissexto),
    ]
    # o modelo usa mes_ref_data; a planilha recebe o texto mes_ref
    import modelo_referencia as mr
    _orig = mr.Modelo.__init__
    def _init(self, dados, cfg):
        _orig(self, dados, cfg)
        if cfg.get("mes_ref_data"):
            self.ref = cfg["mes_ref_data"]; self.ref_fim = mr.eomonth(self.ref)
    mr.Modelo.__init__ = _init
    for nome, dados, cfg, extra in cenarios:
        rodar(nome, dados, cfg, extra)
        ok = sum(1 for r in resultados if r["cenario"] == nome and r["ok"])
        tot = sum(1 for r in resultados if r["cenario"] == nome)
        print(f"{nome}: {ok}/{tot}")
    falhas = [r for r in resultados if not r["ok"]]
    for f in falhas[:60]:
        print("FALHA", f)
    json.dump(resultados, open(os.path.join(BASE, "resultados_testes.json"), "w"), ensure_ascii=False, indent=1)
    print("TOTAL", len(resultados), "falhas", len(falhas))
