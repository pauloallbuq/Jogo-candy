"""Gera a planilha FINANÇAS NO CONTROLE (.xlsx) — compatível com Excel e Google Sheets.

Uso:  python build.py                → gera arquivo vazio + demonstração
      (importado por testes.py para gerar cenários de teste)
"""
import datetime as dt
from openpyxl import Workbook
from openpyxl.chart import BarChart, LineChart, Reference
from openpyxl.chart.shapes import GraphicalProperties
from openpyxl.drawing.line import LineProperties
from openpyxl.formatting.rule import FormulaRule
from openpyxl.styles import Alignment, Border, Side
from openpyxl.utils import get_column_letter as L
from openpyxl.workbook.defined_name import DefinedName
from openpyxl.worksheet.datavalidation import DataValidation

from estilo import *  # noqa

# ------------------------------------------------------------------ dimensões
REC1, REC2 = 7, 306          # Receitas: 300 linhas
DES1, DES2 = 7, 1006         # Despesas: 1000 linhas
DIV1, DIV2 = 8, 22           # Dívidas: 15 linhas
MET1, MET2 = 7, 18           # Metas: 12
APO1, APO2 = 24, 223         # Aportes: 200
NDIV = DIV2 - DIV1 + 1
SIM_MESES = 180

CAT_REC = ["Salário", "Renda extra", "Freelance", "Comissão", "Outras entradas"]
CAT_DES = ["Moradia", "Alimentação", "Transporte", "Saúde", "Educação", "Lazer", "Assinaturas", "Compras", "Outros"]
FORMAS = ["Pix", "Dinheiro", "Cartão de débito", "Cartão de crédito", "Boleto", "Débito automático", "Outro"]
RECORR = ["Única", "Mensal"]
STATUS_DES = ["Pendente", "Pago"]
TIPOS_DIV = ["Cartão de crédito", "Empréstimo pessoal", "Consignado", "Financiamento", "Cheque especial",
             "Crediário / loja", "Acordo / renegociação", "Família ou amigos", "Outros"]
STATUS_DIV = ["Ativa", "Negociando", "Quitada"]
TIPOS_META = ["Reserva de emergência", "Comprar algo", "Quitar uma dívida", "Fazer uma viagem", "Economizar um valor", "Outro"]
MESES = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"]
MESES_C = ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"]
AUTO = "Automático (mês atual)"

# referências absolutas
def R(sh, col, r1, r2=None):
    sh_q = f"'{sh}'"
    return f"{sh_q}!${col}${r1}" + (f":${col}${r2}" if r2 else "")

REC_V, REC_D, REC_C, REC_RC = (R("Receitas", c, REC1, REC2) for c in "CDEF")
DES_V, DES_D, DES_C, DES_S, DES_F, DES_RC = (R("Despesas", c, DES1, DES2) for c in "CDEFGH")
DIV = {c: R("Dívidas", c, DIV1, DIV2) for c in "BCDEFGHIJKLMNOPQRSTUVWXYZ"}
APO_D, APO_M, APO_V = (R("Metas", c, APO1, APO2) for c in "BCD")


def lab(expr, curto=False):
    col = "B" if curto else "A"
    return f'INDEX(Listas!${col}$2:${col}$13,MONTH({expr}))&"/"&YEAR({expr})'


def ddmm(expr):
    return f'RIGHT("0"&DAY({expr}),2)&"/"&RIGHT("0"&MONTH({expr}),2)'


def dv_list(ws, opcoes, rng, prompt=None, title=None):
    if isinstance(opcoes, list):
        f = '"' + ",".join(opcoes) + '"'
    else:
        f = opcoes
    dv = DataValidation(type="list", formula1=f, allow_blank=True, showDropDown=False)
    dv.error = "Escolha uma opção da lista."
    dv.errorTitle = "Opção inválida"
    dv.showErrorMessage = True
    if prompt:
        dv.prompt, dv.promptTitle, dv.showInputMessage = prompt, title or "Dica", True
    ws.add_data_validation(dv)
    for part in rng.split(" "):
        dv.add(part)
    return dv


def dv_num(ws, rng, mn, mx, tipo="decimal", msg="Digite um número válido.", prompt=None):
    dv = DataValidation(type=tipo, operator="between", formula1=str(mn), formula2=str(mx), allow_blank=True)
    dv.error, dv.errorTitle, dv.showErrorMessage = msg, "Valor inválido", True
    if prompt:
        dv.prompt, dv.promptTitle, dv.showInputMessage = prompt, "Dica", True
    ws.add_data_validation(dv)
    dv.add(rng)


def dv_data(ws, rng, prompt=None):
    dv = DataValidation(type="date", operator="between", formula1="DATE(2000,1,1)", formula2="DATE(2100,12,31)", allow_blank=True)
    dv.error, dv.errorTitle, dv.showErrorMessage = "Digite uma data válida (dd/mm/aaaa).", "Data inválida", True
    if prompt:
        dv.prompt, dv.promptTitle, dv.showInputMessage = prompt, "Dica", True
    ws.add_data_validation(dv)
    dv.add(rng)


def cf(ws, rng, formula, cor_fonte=None, cor_fundo=None, bold=None):
    from openpyxl.styles import Font, PatternFill
    f = Font(color=cor_fonte, bold=bold) if cor_fonte or bold is not None else None
    p = PatternFill(start_color=cor_fundo, end_color=cor_fundo, fill_type="solid") if cor_fundo else None
    ws.conditional_formatting.add(rng, FormulaRule(formula=[formula], font=f, fill=p, stopIfTrue=False))


def proteger(ws):
    ws.protection.sheet = True
    ws.protection.formatColumns = False
    ws.protection.formatRows = False
    ws.protection.autoFilter = False
    ws.protection.sort = False
    ws.protection.selectLockedCells = False
    ws.protection.selectUnlockedCells = False


def nav(ws, col_ini=2, linha=1, destinos=("Início", "Painel")):
    for i, d in enumerate(destinos):
        link(ws, f"{L(col_ini + i)}{linha}", ("‹ " if d == "Início" else "") + d + ("" if d == "Início" else " ›"), d, size=9)
    ws.row_dimensions[linha].height = 18


def estilo_grafico(ch, titulo_txt, y_fmt='"R$" #,##0', legenda=True):
    ch.title = titulo_txt
    ch.roundedCorners = False
    ch.style = 2
    if legenda:
        ch.legend.position = "b"
        ch.legend.overlay = False
    else:
        ch.legend = None
    if hasattr(ch, "y_axis"):
        ch.y_axis.delete = False
        ch.x_axis.delete = False
        ch.y_axis.number_format = y_fmt
        ch.y_axis.majorGridlines.spPr = GraphicalProperties(ln=LineProperties(solidFill="E5E9E7"))
        ch.y_axis.spPr = GraphicalProperties(ln=LineProperties(noFill=True))
        ch.x_axis.spPr = GraphicalProperties(ln=LineProperties(solidFill="C9D1CD"))
        ch.x_axis.tickLblPos = "low"
    ch.visible_cells_only = False
    ch.graphical_properties = GraphicalProperties(ln=LineProperties(noFill=True))


def cor_serie(s, cor, linha=False, largura=28575):
    if linha:
        s.graphicalProperties.line.solidFill = cor
        s.graphicalProperties.line.width = largura
        s.smooth = False
    else:
        s.graphicalProperties.solidFill = cor
        s.graphicalProperties.line.noFill = True


# =================================================================== CONSTRUÇÃO
def construir(caminho, dados=None, cfg=None):
    dados = dados or {}
    cfg = cfg or {}
    wb = Workbook()
    wb.remove(wb.active)
    nomes = ["Início", "Painel", "Celular", "Diagnóstico", "Receitas", "Despesas", "Dívidas", "Simulador",
             "Calendário", "Metas", "Desafio 30 Dias", "Relatórios", "Ajuda", "Listas", "Motor", "MotorSim"]
    ws = {n: wb.create_sheet(n) for n in nomes}

    aba_listas(ws["Listas"])
    aba_inicio(ws["Início"], cfg)
    aba_receitas(ws["Receitas"], dados.get("receitas", []))
    aba_despesas(ws["Despesas"], dados.get("despesas", []))
    aba_dividas(ws["Dívidas"], dados.get("dividas", []))
    aba_metas(ws["Metas"], dados.get("metas", []), dados.get("aportes", []))
    aba_motor(ws["Motor"])
    aba_motorsim(ws["MotorSim"])
    aba_relatorios(ws["Relatórios"])
    aba_painel(ws["Painel"], cfg)
    aba_celular(ws["Celular"])
    aba_diagnostico(ws["Diagnóstico"], cfg.get("diagnostico", {}))
    aba_simulador(ws["Simulador"], cfg)
    aba_calendario(ws["Calendário"])
    aba_desafio(ws["Desafio 30 Dias"], cfg.get("desafio", []))
    aba_ajuda(ws["Ajuda"])

    for n in ["Listas", "Motor", "MotorSim"]:
        ws[n].sheet_state = "hidden"
    nomes_definidos = {
        "dtHoje": "Listas!$G$2", "dtRef": "Listas!$G$3", "dtRefFim": "Listas!$G$4", "nAlerta": "Listas!$G$5",
        "dtInicio": "Listas!$G$6", "saldoIni": "Listas!$G$7", "limComp1": "Listas!$G$8", "limComp2": "Listas!$G$9",
        "limParc": "Listas!$G$10", "limEcon": "Listas!$G$11", "vRecMes": "Listas!$G$12", "vDespMes": "Listas!$G$13",
        "vParcMes": "Listas!$G$14", "vSaldoAtual": "Listas!$G$15", "vDisponivel": "Listas!$G$16",
    }
    for k, v in nomes_definidos.items():
        wb.defined_names[k] = DefinedName(k, attr_text=v)
    for n, w in ws.items():
        proteger(w)
    wb.calculation.fullCalcOnLoad = True
    wb.active = 0
    wb.save(caminho)
    return caminho


# =================================================================== LISTAS (oculta)
def aba_listas(w):
    w["A1"], w["B1"], w["C1"], w["D1"] = "Mês", "Mês curto", "Opções de mês", "Data"
    for i, (m, c) in enumerate(zip(MESES, MESES_C), start=2):
        w[f"A{i}"], w[f"B{i}"] = m, c
    w["C2"] = AUTO
    for i in range(3, 51):
        w[f"D{i}"] = "=DATE(YEAR($G$2)-1,1,1)" if i == 3 else f"=EDATE(D{i-1},1)"
        w[f"D{i}"].number_format = F_DATA
        w[f"C{i}"] = f"={lab(f'D{i}')}"
    I = "'Início'!"
    rot = ["Data de hoje (cálculos)", "Mês de referência", "Fim do mês", "Dias de alerta", "Início do controle",
           "Saldo inicial", "Lim. comprometimento 1", "Lim. comprometimento 2", "Lim. parcelas", "Lim. economia",
           "Receitas do mês", "Despesas do mês", "Parcelas do mês", "Saldo atual", "Disponível até fim do mês"]
    for i, t in enumerate(rot, start=2):
        w[f"F{i}"] = t
    w["G2"] = f'=IF(ISNUMBER({I}$C$31),{I}$C$31,TODAY())'
    w["G3"] = (f'=IFERROR(IF(OR(Painel!$D$5="",Painel!$D$5=$C$2),DATE(YEAR(G2),MONTH(G2),1),'
               f'INDEX($D$3:$D$50,MATCH(Painel!$D$5,$C$3:$C$50,0))),DATE(YEAR(G2),MONTH(G2),1))')
    w["G4"] = "=EOMONTH(G3,0)"
    w["G5"] = f'=IF(ISNUMBER({I}$C$11),MAX(0,{I}$C$11),5)'
    w["G6"] = f'=IF(ISNUMBER({I}$C$10),{I}$C$10,DATE(YEAR(G2),MONTH(G2),1))'
    w["G7"] = f'=N({I}$C$9)'
    w["G8"] = f'=IF(ISNUMBER({I}$C$32),{I}$C$32,0.7)'
    w["G9"] = f'=IF(ISNUMBER({I}$C$33),{I}$C$33,0.9)'
    w["G10"] = f'=IF(ISNUMBER({I}$C$34),{I}$C$34,0.3)'
    w["G11"] = f'=IF(ISNUMBER({I}$C$35),{I}$C$35,0.1)'
    w["G12"] = f'=SUMIFS({REC_V},{REC_D},">="&G3,{REC_D},"<="&G4,{REC_V},">0")'
    w["G13"] = f'=SUMIFS({DES_V},{DES_D},">="&G3,{DES_D},"<="&G4,{DES_V},">0")'
    w["G14"] = f'=SUM({DIV["S"]})'
    w["G15"] = (f'=G7+SUMIFS({REC_V},{REC_D},">="&G6,{REC_D},"<="&G2,{REC_V},">0")'
                f'-SUMIFS({DES_V},{DES_S},"Pago",{DES_D},">="&G6,{DES_V},">0")-SUM({DIV["W"]})')
    w["G16"] = (f'=G15+SUMIFS({REC_V},{REC_D},">"&G2,{REC_D},"<="&EOMONTH(G2,0),{REC_V},">0")'
                f'-SUMIFS({DES_V},{DES_S},"<>Pago",{DES_D},"<="&EOMONTH(G2,0),{DES_V},">0")-SUM({DIV["Z"]})')
    for r in (2, 3, 4, 6):
        w[f"G{r}"].number_format = F_DATA


# =================================================================== INÍCIO
def aba_inicio(w, cfg):
    preparar_aba(w, [3, 50, 24, 3, 36, 30, 3], linhas=60)
    w.row_dimensions[1].height = 10
    c = w["B2"]; c.value = "FINANÇAS NO CONTROLE"; c.font = font(26, True, VERDE_ESCURO)
    w.row_dimensions[2].height = 40
    nota(w, "B3", "Organize seu dinheiro, suas contas e suas dívidas — sem precisar entender de planilhas.", TEXTO_SUAVE, 11)
    w.row_dimensions[3].height = 20
    # boas-vindas
    w.merge_cells("B5:F5")
    c = w["B5"]
    c.value = '="Olá"&IF(C8="","",", "&C8)&"! Comece em 3 passos: configure, lance seus dados e acompanhe."'
    c.font = font(13, True, BRANCO); c.fill = fill(VERDE_ESCURO)
    c.alignment = Alignment(indent=1, vertical="center")
    w.row_dimensions[5].height = 34
    for col in "CDEF":
        w[f"{col}5"].fill = fill(VERDE_ESCURO)

    secao(w, "B7", "PASSO 1 · Sua configuração (2 minutos)")
    w.row_dimensions[7].height = 26
    campos = [
        (8, "Seu nome (opcional)", None, "Usado apenas para a saudação.", cfg.get("nome")),
        (9, "Saldo em conta no dia em que começou (R$)", F_MOEDA, "Some conta corrente + dinheiro em mãos. Pode ser 0.", cfg.get("saldo")),
        (10, "Dia em que começou a usar a planilha", F_DATA, "Ex.: 01/12/2026. Em branco = dia 1º do mês atual.", cfg.get("inicio")),
        (11, "Avisar contas com quantos dias de antecedência?", F_INT, "Padrão: 5 dias.", cfg.get("dias", 5)),
    ]
    for r, rot, fmt, ajuda, val in campos:
        nota(w, f"B{r}", rot, TEXTO, 10)
        cc = w[f"C{r}"]; entrada(cc, fmt)
        if val is not None:
            cc.value = val
        w.merge_cells(f"E{r}:F{r}")
        nota(w, f"E{r}", ajuda, TEXTO_SUAVE, 9)
        w.row_dimensions[r].height = 24
    dv_num(w, "C9", -10000000, 100000000, msg="Digite um valor em reais. Ex.: 850,00")
    dv_data(w, "C10", "Use o formato dd/mm/aaaa.")
    dv_num(w, "C11", 0, 60, "whole", "Use um número de 0 a 60.")

    secao(w, "B13", "PASSO 2 · Lance seus dados")
    w.row_dimensions[13].height = 26
    botoes2 = [(14, "B", "1 · Receitas ›", "Receitas", "C", "Salário, renda extra, freelas…"),
               (14, "E", "2 · Despesas ›", "Despesas", "F", "Tudo o que você paga no mês."),
               (16, "B", "3 · Dívidas ›", "Dívidas", "C", "Cartão, empréstimos, parcelas…"),
               (16, "E", "4 · Metas ›", "Metas", "F", "Reserva, viagem, compra…")]
    botoes3 = [(19, "B", "Painel ›", "Painel", "C", "Visão geral do mês."),
               (19, "E", "Diagnóstico ›", "Diagnóstico", "F", "Como está sua saúde financeira."),
               (21, "B", "Simulador de dívidas ›", "Simulador", "C", "Bola de neve × avalanche."),
               (21, "E", "Calendário ›", "Calendário", "F", "O que vence e o que entra."),
               (23, "B", "Relatórios ›", "Relatórios", "C", "Mês a mês, para imprimir."),
               (23, "E", "Desafio 30 Dias ›", "Desafio 30 Dias", "F", "Passo a passo guiado."),
               (25, "B", "Versão para celular ›", "Celular", "C", "Resumo em uma coluna."),
               (25, "E", "Ajuda e dúvidas ›", "Ajuda", "F", "Perguntas frequentes.")]
    secao(w, "B18", "PASSO 3 · Acompanhe")
    w.row_dimensions[18].height = 26
    for r, col, txt, dest, cold, desc in botoes2 + botoes3:
        principal = r in (14, 16)
        link(w, f"{col}{r}", txt, dest, cor=BRANCO if principal else VERDE_ESCURO, size=11, fundo=VERDE if principal else VERDE_CLARO)
        nota(w, f"{cold}{r}", desc, TEXTO_SUAVE, 9)
        w.row_dimensions[r].height = 30
        w.row_dimensions[r + 1].height = 6

    secao(w, "B28", "Como funciona", 11)
    w["B29"].fill = fill(ENTRADA); w["B29"].border = BORDA_ENTRADA
    nota(w, "B29", "  Campos amarelo-claro: você preenche", TEXTO, 9)
    w["C29"].fill = fill(BRANCO); w["C29"].border = BORDA_CARD
    nota(w, "C29", "  Brancos: automáticos", TEXTO, 9)
    w.merge_cells("E29:F29")
    nota(w, "E29", "As fórmulas são protegidas para não serem apagadas por engano.", TEXTO_SUAVE, 9)

    w.row_dimensions[30].height = 30
    secao(w, "B30", "Ajustes avançados (opcional)", 11)
    avanc = [(31, "Data para cálculos (em branco = hoje)", F_DATA, "Útil para planejar ou revisar um dia específico.", cfg.get("data_calc")),
             (32, "Referência: renda comprometida — atenção a partir de", F_PCT, "Padrão 70%. Referência prática desta planilha, ajustável.", cfg.get("lim1")),
             (33, "Referência: renda comprometida — prioridade a partir de", F_PCT, "Padrão 90%.", cfg.get("lim2")),
             (34, "Referência: parcelas de dívidas sobre a renda", F_PCT, "Padrão 30%.", cfg.get("lim3")),
             (35, "Referência: quanto guardar da renda", F_PCT, "Padrão 10%.", cfg.get("lim4"))]
    for r, rot, fmt, ajuda, val in avanc:
        nota(w, f"B{r}", rot, TEXTO, 9)
        cc = w[f"C{r}"]; entrada(cc, fmt)
        if val is not None:
            cc.value = val
        w.merge_cells(f"E{r}:F{r}")
        nota(w, f"E{r}", ajuda, TEXTO_SUAVE, 9)
        w.row_dimensions[r].height = 22
    dv_data(w, "C31")
    dv_num(w, "C32:C35", 0, 2, msg="Digite um percentual. Ex.: 70%")

    w.merge_cells("B37:F37")
    nota(w, "B37", "Quer ver um exemplo preenchido antes? Abra o arquivo FINANCAS-NO-CONTROLE-DEMO.xlsx (dados fictícios). "
         "Este arquivo começa vazio, pronto para os seus dados.", VERDE_ESCURO, 9, wrap=True)
    w.row_dimensions[37].height = 30
    w.merge_cells("B38:F38")
    nota(w, "B38", "Esta ferramenta organiza informações e faz estimativas com base no que você preenche. "
         "Ela não substitui orientação financeira profissional e não garante a quitação de dívidas.", TEXTO_SUAVE, 8, True, wrap=True)
    w.row_dimensions[38].height = 28
    w.freeze_panes = None


# =================================================================== RECEITAS
def aba_receitas(w, linhas):
    preparar_aba(w, [2, 32, 16, 14, 18, 14, 30, 16], linhas=5, colunas=9)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Receitas", "Tudo o que entra: salário, renda extra, freelas, comissões. Uma linha para cada recebimento.")
    nota(w, "B4", '="Recebido no mês ("&' + lab("dtRef") + '&"):"', TEXTO, 10)
    c = w["C4"]; c.value = "=vRecMes"; c.number_format = F_MOEDA; c.font = font(12, True, VERDE)
    nota(w, "E4", "Exemplo de linha: Salário · 3.200,00 · 05/12/2026 · Salário · Mensal", TEXTO_SUAVE, 8, True)
    w.row_dimensions[4].height = 22
    cabecalho_tabela(w, 6, 2, ["Descrição", "Valor (R$)", "Data de recebimento", "Categoria", "Recorrência", "Observações", "Situação"])
    for r in range(REC1, REC2 + 1):
        for col, fmt in zip("BCDEFG", [None, F_MOEDA_TAB, F_DATA, None, None, None]):
            c = w[f"{col}{r}"]
            c.protection = DESBLOQ; c.border = BORDA_LINHA; c.font = font(10)
            if fmt: c.number_format = fmt
        w[f"D{r}"].alignment = Alignment(horizontal="center")
        h = w[f"H{r}"]
        h.value = (f'=IF(AND(B{r}="",C{r}=""),"",IF(NOT(ISNUMBER(C{r})),"⚠ Valor inválido",IF(C{r}<=0,"⚠ Valor inválido",'
                   f'IF(NOT(ISNUMBER(D{r})),"⚠ Informe a data",IF(D{r}>dtHoje,"A receber","✔ Recebido")))))')
        h.font = font(9, False, TEXTO_SUAVE); h.border = BORDA_LINHA
    for i, row in enumerate(linhas):
        r = REC1 + i
        for col, v in zip("BCDEFG", row):
            w[f"{col}{r}"].value = v
    rr = f"{REC1}:{REC2}"
    dv_list(w, CAT_REC, f"E{REC1}:E{REC2}")
    dv_list(w, RECORR, f"F{REC1}:F{REC2}", "Mensal = recebimento que se repete todo mês (ex.: salário). Lance uma linha por mês.", "Recorrência")
    dv_num(w, f"C{REC1}:C{REC2}", 0.01, 100000000, msg="Digite um valor maior que zero. Ex.: 1500,00")
    dv_data(w, f"D{REC1}:D{REC2}")
    cf(w, f"H{REC1}:H{REC2}", f'LEFT($H{REC1},1)="✔"', VERDE)
    cf(w, f"H{REC1}:H{REC2}", f'LEFT($H{REC1},1)="⚠"', VERMELHO)
    w.freeze_panes = "C7"
    w.auto_filter.ref = f"B6:H{REC2}"


# =================================================================== DESPESAS
def aba_despesas(w, linhas):
    preparar_aba(w, [2, 30, 15, 13, 16, 12, 18, 13, 22], linhas=5, colunas=10)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Despesas", "Tudo o que você gasta. Uma linha para cada conta ou compra. Parcelas de dívidas ficam na aba Dívidas.")
    nota(w, "B4", '="Gasto no mês ("&' + lab("dtRef") + '&"):"', TEXTO, 10)
    c = w["C4"]; c.value = "=vDespMes"; c.number_format = F_MOEDA; c.font = font(12, True, VERMELHO)
    nota(w, "E4", '="Pendentes no mês: R$ "&FIXED(SUMIFS(' + DES_V + ',' + DES_D + ',">="&dtRef,' + DES_D + ',"<="&dtRefFim,' + DES_S + ',"<>Pago",' + DES_V + ',">0"),2)', TEXTO, 9)
    nota(w, "G4", "Exemplo: Aluguel · 1.100,00 · 10/12/2026 · Moradia · Pendente · Boleto · Mensal", TEXTO_SUAVE, 8, True)
    w.row_dimensions[4].height = 22
    cabecalho_tabela(w, 6, 2, ["Descrição", "Valor (R$)", "Data / vencimento", "Categoria", "Status", "Forma de pagamento", "Recorrência", "Situação"])
    for r in range(DES1, DES2 + 1):
        for col, fmt in zip("BCDEFGH", [None, F_MOEDA_TAB, F_DATA, None, None, None, None]):
            c = w[f"{col}{r}"]
            c.protection = DESBLOQ; c.border = BORDA_LINHA; c.font = font(10)
            if fmt: c.number_format = fmt
        w[f"D{r}"].alignment = Alignment(horizontal="center")
        i = w[f"I{r}"]
        i.value = (f'=IF(AND(B{r}="",C{r}=""),"",IF(NOT(ISNUMBER(C{r})),"⚠ Valor inválido",IF(C{r}<=0,"⚠ Valor inválido",'
                   f'IF(F{r}="Pago","✔ Pago",IF(NOT(ISNUMBER(D{r})),"⚠ Informe a data",IF(D{r}<dtHoje,"✖ Atrasada",'
                   f'IF(D{r}=dtHoje,"! Vence hoje",IF(D{r}-dtHoje<=nAlerta,"! Vence em "&(D{r}-dtHoje)&" dia(s)","Pendente"))))))))')
        i.font = font(9, False, TEXTO_SUAVE); i.border = BORDA_LINHA
    for k, row in enumerate(linhas):
        r = DES1 + k
        for col, v in zip("BCDEFGH", row):
            w[f"{col}{r}"].value = v
    dv_list(w, CAT_DES, f"E{DES1}:E{DES2}")
    dv_list(w, STATUS_DES, f"F{DES1}:F{DES2}", "Marque Pago quando quitar a conta.", "Status")
    dv_list(w, FORMAS, f"G{DES1}:G{DES2}")
    dv_list(w, RECORR, f"H{DES1}:H{DES2}", "Mensal = conta fixa que se repete todo mês (aluguel, internet…).", "Recorrência")
    dv_num(w, f"C{DES1}:C{DES2}", 0.01, 100000000, msg="Digite um valor maior que zero. Ex.: 89,90")
    dv_data(w, f"D{DES1}:D{DES2}")
    rng = f"I{DES1}:I{DES2}"
    cf(w, rng, f'LEFT($I{DES1},1)="✔"', VERDE)
    cf(w, rng, f'LEFT($I{DES1},1)="✖"', VERMELHO, VERMELHO_CLARO, True)
    cf(w, rng, f'LEFT($I{DES1},1)="!"', AMBAR, AMBAR_CLARO, True)
    cf(w, rng, f'LEFT($I{DES1},1)="⚠"', VERMELHO)
    w.freeze_panes = "C7"
    w.auto_filter.ref = f"B6:I{DES2}"


# =================================================================== DÍVIDAS
def aba_dividas(w, linhas):
    larg = [2, 24, 19, 14, 14, 10, 13, 10, 10, 13, 12, 13, 14, 14, 20, 22, 2] + [11] * 9
    preparar_aba(w, larg, linhas=6, colunas=17)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Organizador de Dívidas", "Cadastre cada dívida uma vez. As parcelas aparecem sozinhas no calendário e no painel. Atualize 'Parcelas pagas' a cada pagamento.")
    cards = [("B", "B", "Total das dívidas (valor original)", f"=SUM({DIV['D']})", F_MOEDA, TEXTO),
             ("C", "D", "Já pago", f"=SUM({DIV['N']})", F_MOEDA, VERDE),
             ("E", "F", "Falta pagar", f"=SUM({DIV['M']})", F_MOEDA, VERMELHO),
             ("G", "I", '="Parcelas de "&' + lab("dtRef", True), f"=SUM({DIV['S']})", F_MOEDA, TEXTO),
             ("J", "L", "Dívidas em atraso", f"=COUNTIF({DIV['Y']},2)", '0" dívida(s)"', VERMELHO),
             ("M", "P", "Progresso de quitação", f'=IF(SUM({DIV["M"]})+SUM({DIV["N"]})>0,SUM({DIV["N"]})/(SUM({DIV["M"]})+SUM({DIV["N"]})),0)', F_PCT, VERDE)]
    for c1, c2, rot, f, fmt, cor in cards:
        if c1 != c2:
            w.merge_cells(f"{c1}4:{c2}4"); w.merge_cells(f"{c1}5:{c2}5")
        for col in range(ord(c1), ord(c2) + 1):
            for rr in (4, 5):
                w[f"{chr(col)}{rr}"].fill = fill(BRANCO)
                w[f"{chr(col)}{rr}"].border = Border(top=fino if rr == 4 else None, bottom=fino if rr == 5 else None,
                                                     left=fino if chr(col) == c1 else None, right=fino if chr(col) == c2 else None)
        a = w[f"{c1}4"]; a.value = rot; a.font = font(8, True, TEXTO_SUAVE); a.alignment = Alignment(indent=1, wrap_text=True, vertical="bottom")
        b = w[f"{c1}5"]; b.value = f; b.font = font(15, True, cor); b.number_format = fmt; b.alignment = Alignment(indent=1, horizontal="left")
    w.row_dimensions[4].height = 24; w.row_dimensions[5].height = 28
    nota(w, "B6", "Exemplo: Cartão Banco X · Cartão de crédito · 3.000 · 2.400 · 3,5% · 300 · 10 · 2 · 10/10/2026 · Ativa", TEXTO_SUAVE, 8, True)
    cab = ["Credor", "Tipo de dívida", "Valor original (R$)", "Valor atual / saldo devedor (R$)", "Juros ao mês (%)",
           "Valor da parcela (R$)", "Qtd. de parcelas", "Parcelas pagas", "Vencimento da 1ª parcela",
           "Status", "Próximo vencimento", "Falta pagar (R$)", "Já pago (R$)", "Progresso", "Situação"]
    cabecalho_tabela(w, 7, 2, cab, 44)
    for r in range(DIV1, DIV2 + 1):
        for col, fmt in zip("BCDEFGHIJK", [None, None, F_MOEDA_TAB, F_MOEDA_TAB, F_PCT_ENTRADA, F_MOEDA_TAB, F_INT, F_INT, F_DATA, None]):
            c = w[f"{col}{r}"]; c.protection = DESBLOQ; c.border = BORDA_LINHA; c.font = font(10)
            if fmt: c.number_format = fmt
        quit = f'OR(K{r}="Quitada",AND(N(H{r})>0,N(I{r})>=N(H{r})))'
        f = {
            "L": f'=IF(OR(B{r}="",NOT(ISNUMBER(J{r}))),"",IF({quit},"",IF(AND(N(G{r})>0,N(H{r})>0),EDATE(J{r},N(I{r})),J{r})))',
            "M": f'=IF(B{r}="","",IF({quit},0,IF(ISNUMBER(E{r}),MAX(0,E{r}),IF(AND(N(G{r})>0,N(H{r})>0),G{r}*MAX(0,H{r}-N(I{r})),MAX(0,N(D{r}))))))',
            "N": f'=IF(B{r}="","",IF(N(G{r})>0,G{r}*IF(N(H{r})>0,MIN(N(I{r}),H{r}),N(I{r})),0))',
            "O": (f'=IF(B{r}="","",REPT("■",ROUND(10*IF(M{r}+N{r}>0,N{r}/(M{r}+N{r}),IF({quit},1,0)),0))'
                  f'&REPT("□",10-ROUND(10*IF(M{r}+N{r}>0,N{r}/(M{r}+N{r}),IF({quit},1,0)),0))'
                  f'&"  "&ROUND(100*IF(M{r}+N{r}>0,N{r}/(M{r}+N{r}),IF({quit},1,0)),0)&"%")'),
            "P": (f'=IF(Y{r}=0,"",IF(Y{r}=1,"✔ Quitada",IF(Y{r}=2,"✖ Atrasada desde "&{ddmm(f"L{r}")},IF(Y{r}=3,'
                  f'IF(L{r}=dtHoje,"! Vence hoje","! Vence em "&(L{r}-dtHoje)&" dia(s)"),IF(Y{r}=5,"• Em negociação",'
                  f'IF(Y{r}=6,"⚠ Informe o vencimento",IF(Y{r}=7,"⚠ Pagas > total","Em dia")))))))'),
            # auxiliares (ocultas)
            "R": f'=IF(ISNUMBER(J{r}),(YEAR(dtRef)-YEAR(J{r}))*12+MONTH(dtRef)-MONTH(J{r}),"")',
            "S": f'=IF(AND(ISNUMBER(R{r}),N(G{r})>0,N(H{r})>0),IF(AND(R{r}>=0,R{r}<N(H{r}),OR(K{r}<>"Quitada",R{r}<N(I{r}))),G{r},0),0)',
            "T": f'=IF(S{r}>0,EDATE(J{r},R{r}),"")',
            "U": f'=IF(S{r}>0,IF(R{r}<N(I{r}),1,0),0)',
            "V": (f'=IF(AND(ISNUMBER(J{r}),N(G{r})>0),MAX(0,(YEAR(dtInicio)-YEAR(J{r}))*12+MONTH(dtInicio)-MONTH(J{r})'
                  f'+IF(EDATE(J{r},(YEAR(dtInicio)-YEAR(J{r}))*12+MONTH(dtInicio)-MONTH(J{r}))<dtInicio,1,0)),0)'),
            "W": f'=IF(N(G{r})>0,G{r}*MAX(0,IF(N(H{r})>0,MIN(N(I{r}),H{r}),N(I{r}))-V{r}),0)',
            "X": f'=IF(ISNUMBER(J{r}),(YEAR(dtHoje)-YEAR(J{r}))*12+MONTH(dtHoje)-MONTH(J{r}),"")',
            "Y": (f'=IF(B{r}="",0,IF(AND(N(H{r})>0,N(I{r})>N(H{r})),7,IF({quit},1,IF(NOT(ISNUMBER(L{r})),6,IF(L{r}<dtHoje,2,'
                  f'IF(L{r}-dtHoje<=nAlerta,3,IF(K{r}="Negociando",5,4)))))))'),
            "Z": f'=IF(AND(ISNUMBER(J{r}),N(G{r})>0,N(H{r})>0,K{r}<>"Quitada"),G{r}*MAX(0,MIN(N(H{r})-1,X{r})-N(I{r})+1),0)',
        }
        for col, v in f.items():
            c = w[f"{col}{r}"]; c.value = v; c.border = BORDA_LINHA
            c.font = font(9 if col in "OP" else 10, col in "M", TEXTO_SUAVE if col in "OP" else TEXTO)
        w[f"L{r}"].number_format = F_DATA; w[f"T{r}"].number_format = F_DATA
        w[f"M{r}"].number_format = F_MOEDA_TAB; w[f"N{r}"].number_format = F_MOEDA_TAB
        w[f"O{r}"].font = font(9, False, VERDE)
    for k, row in enumerate(linhas):
        r = DIV1 + k
        for col, v in zip("BCDEFGHIJK", row):
            w[f"{col}{r}"].value = v
    dv_list(w, TIPOS_DIV, f"C{DIV1}:C{DIV2}")
    dv_list(w, STATUS_DIV, f"K{DIV1}:K{DIV2}", "Ativa, Negociando ou Quitada.", "Status")
    dv_num(w, f"D{DIV1}:E{DIV2}", 0, 100000000, msg="Digite um valor em reais (0 ou maior).")
    dv_num(w, f"F{DIV1}:F{DIV2}", 0, 1, msg="Digite os juros ao mês em %. Ex.: 2,5%", prompt="Juros ao mês informados no contrato ou fatura. Ex.: 2,5%. Se não souber, deixe em branco.")
    dv_num(w, f"G{DIV1}:G{DIV2}", 0, 100000000, msg="Digite o valor da parcela em reais.")
    dv_num(w, f"H{DIV1}:I{DIV2}", 0, 600, "whole", "Digite um número inteiro de 0 a 600.")
    dv_data(w, f"J{DIV1}:J{DIV2}", "Data de vencimento da 1ª parcela (ou da dívida, se não for parcelada).")
    rng = f"P{DIV1}:P{DIV2}"
    cf(w, rng, f'$Y{DIV1}=1', VERDE, VERDE_CLARO, True)
    cf(w, rng, f'$Y{DIV1}=2', VERMELHO, VERMELHO_CLARO, True)
    cf(w, rng, f'$Y{DIV1}=3', AMBAR, AMBAR_CLARO, True)
    cf(w, rng, f'$Y{DIV1}>=6', VERMELHO)
    cf(w, f"E5", "$E$5>0", VERMELHO)
    for col in "RSTUVWXYZ":
        w.column_dimensions[col].hidden = True
    nota(w, f"B{DIV2+2}", "Como preencher: 'Valor atual' é quanto falta hoje (veja no app do banco). Se deixar em branco, a planilha estima: parcela × parcelas restantes.", TEXTO_SUAVE, 8)
    nota(w, f"B{DIV2+3}", "Juros: informe a taxa ao mês do contrato/fatura. A planilha não inventa taxas — sem juros informados, o simulador considera 0%.", TEXTO_SUAVE, 8)
    nota(w, f"B{DIV2+4}", "Dívida sem parcelas (ex.: cheque especial): preencha valor atual, juros e a data de vencimento. Deixe parcela e quantidade em branco.", TEXTO_SUAVE, 8)
    w.freeze_panes = "C8"


# =================================================================== METAS
def aba_metas(w, metas, aportes):
    preparar_aba(w, [2, 26, 21, 15, 15, 13, 15, 10, 14, 10, 15, 20, 22], linhas=5, colunas=14)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Metas financeiras", "Defina objetivos e registre cada valor guardado na tabela de aportes logo abaixo.")
    nota(w, "B4", "Total guardado em metas:", TEXTO, 10)
    c = w["C4"]; c.value = f"=SUM(G{MET1}:G{MET2})"; c.number_format = F_MOEDA; c.font = font(12, True, VERDE)
    nota(w, "D4", f'="de R$ "&FIXED(SUM(D{MET1}:D{MET2}),2)&" desejados"', TEXTO_SUAVE, 9)
    cab = ["Meta", "Tipo", "Valor desejado (R$)", "Já tinha guardado (R$)", "Data-alvo", "Acumulado (R$)", "% concluído",
           "Quanto falta (R$)", "Meses até a data", "Guardar por mês (R$)", "Progresso", "Situação"]
    cabecalho_tabela(w, 6, 2, cab, 40)
    for r in range(MET1, MET2 + 1):
        for col, fmt in zip("BCDEF", [None, None, F_MOEDA_TAB, F_MOEDA_TAB, F_DATA]):
            c = w[f"{col}{r}"]; c.protection = DESBLOQ; c.border = BORDA_LINHA; c.font = font(10)
            if fmt: c.number_format = fmt
        f = {
            "G": f'=IF(B{r}="","",N(E{r})+SUMIFS({APO_V},{APO_M},B{r}))',
            "H": f'=IF(B{r}="","",IF(N(D{r})>0,MIN(1,MAX(0,G{r}/D{r})),0))',
            "I": f'=IF(B{r}="","",MAX(0,N(D{r})-G{r}))',
            "J": f'=IF(OR(B{r}="",NOT(ISNUMBER(F{r}))),"",IF(F{r}<dtHoje,0,MAX(1,(YEAR(F{r})-YEAR(dtHoje))*12+MONTH(F{r})-MONTH(dtHoje))))',
            "K": f'=IF(OR(B{r}="",J{r}=""),"",IF(I{r}=0,0,IF(J{r}=0,I{r},I{r}/J{r})))',
            "L": f'=IF(B{r}="","",REPT("■",ROUND(H{r}*10,0))&REPT("□",10-ROUND(H{r}*10,0)))',
            "M": (f'=IF(B{r}="","",IF(N(D{r})<=0,"⚠ Informe o valor desejado",IF(I{r}=0,"✔ Meta alcançada",'
                  f'IF(NOT(ISNUMBER(F{r})),"Defina uma data-alvo",IF(F{r}<dtHoje,"! Prazo encerrado","Em andamento")))))'),
        }
        for col, v in f.items():
            c = w[f"{col}{r}"]; c.value = v; c.border = BORDA_LINHA; c.font = font(10)
        w[f"G{r}"].number_format = F_MOEDA_TAB; w[f"I{r}"].number_format = F_MOEDA_TAB; w[f"K{r}"].number_format = F_MOEDA_TAB
        w[f"H{r}"].number_format = "0%"; w[f"J{r}"].number_format = F_INT
        w[f"L{r}"].font = font(10, False, VERDE); w[f"M{r}"].font = font(9, False, TEXTO_SUAVE)
    for k, row in enumerate(metas):
        for col, v in zip("BCDEF", row):
            w[f"{col}{MET1 + k}"].value = v
    dv_list(w, TIPOS_META, f"C{MET1}:C{MET2}")
    dv_num(w, f"D{MET1}:E{MET2}", 0, 100000000, msg="Digite um valor em reais (0 ou maior).")
    dv_data(w, f"F{MET1}:F{MET2}")
    cf(w, f"M{MET1}:M{MET2}", f'LEFT($M{MET1},1)="✔"', VERDE, VERDE_CLARO, True)
    cf(w, f"M{MET1}:M{MET2}", f'LEFT($M{MET1},1)="!"', AMBAR, AMBAR_CLARO, True)

    secao(w, f"B{APO1-4}", "Aportes — registre cada valor guardado")
    nota(w, f"B{APO1-3}", "Escolha a meta na lista. Para retirar dinheiro de uma meta, use valor negativo.", TEXTO_SUAVE, 9)
    cabecalho_tabela(w, APO1 - 1, 2, ["Data", "Meta", "Valor (R$)", "Observação"], 26)
    for r in range(APO1, APO2 + 1):
        for col, fmt in zip("BCDE", [F_DATA, None, F_MOEDA_TAB, None]):
            c = w[f"{col}{r}"]; c.protection = DESBLOQ; c.border = BORDA_LINHA; c.font = font(10)
            if fmt: c.number_format = fmt
    for k, row in enumerate(aportes):
        for col, v in zip("BCDE", row):
            w[f"{col}{APO1 + k}"].value = v
    dv_list(w, f"=$B${MET1}:$B${MET2}", f"C{APO1}:C{APO2}")
    dv_data(w, f"B{APO1}:B{APO2}")
    dv_num(w, f"D{APO1}:D{APO2}", -100000000, 100000000)
    w.freeze_panes = "C7"


# =================================================================== MOTOR (oculta)
def aba_motor(w):
    w["A1"], w["B1"], w["C1"], w["D1"], w["E1"], w["F1"] = "Descrição", "Data", "Valor", "Tipo", "Chave (vence até alerta)", "Chave atrasada"
    n_des = DES2 - DES1 + 1
    for k in range(n_des):
        r, s = 2 + k, DES1 + k
        w[f"A{r}"] = f'=Despesas!B{s}&""'
        w[f"B{r}"] = f'=IF(ISNUMBER(Despesas!D{s}),Despesas!D{s},"")'
        w[f"C{r}"] = f'=IF(ISNUMBER(Despesas!C{s}),Despesas!C{s},0)'
        w[f"D{r}"] = "Despesa"
        pend = f'AND(C{r}>0,ISNUMBER(B{r}),Despesas!F{s}<>"Pago")'
        w[f"E{r}"] = f'=IF({pend},IF(B{r}<=dtHoje+nAlerta,B{r}+ROW()/1000000,""),"")'
        w[f"F{r}"] = f'=IF({pend},IF(B{r}<dtHoje,1,0),0)'
    base = 2 + n_des
    for k in range(NDIV):
        r, s = base + k, DIV1 + k
        w[f"A{r}"] = f"='Dívidas'!B{s}&\"\""
        w[f"B{r}"] = f"=IF(ISNUMBER('Dívidas'!L{s}),'Dívidas'!L{s},\"\")"
        w[f"C{r}"] = f"=IF(N('Dívidas'!G{s})>0,'Dívidas'!G{s},N('Dívidas'!M{s}))"
        w[f"D{r}"] = "Parcela de dívida"
        pend = f"AND('Dívidas'!B{s}<>\"\",ISNUMBER(B{r}))"
        w[f"E{r}"] = f'=IF({pend},IF(B{r}<=dtHoje+nAlerta,B{r}+ROW()/1000000,""),"")'
        w[f"F{r}"] = f'=IF({pend},IF(B{r}<dtHoje,1,0),0)'
    last = base + NDIV - 1
    w["H1"] = "Última linha"; w["H2"] = last
    w["I1"] = "Atrasadas (qtd)"; w["I2"] = f"=SUM(F2:F{last})"
    w["J1"] = "Atrasadas (R$)"; w["J2"] = f"=SUMIF(F2:F{last},1,C2:C{last})"
    w["K1"] = "A vencer (qtd)"; w["K2"] = f'=COUNTIF(E2:E{last},">="&dtHoje)'
    w["L1"] = "A vencer (R$)"; w["L2"] = f'=SUMIF(E2:E{last},">="&dtHoje,C2:C{last})'
    # Sugestões do diagnóstico
    D = "'Diagnóstico'!"
    sug = [
        (f'{D}$C$17=0', "Comece cadastrando suas receitas na aba Receitas (ou responda à pergunta de renda): o diagnóstico fica mais preciso."),
        (f'COUNT({DES_V})=0', "Registre as despesas do mês na aba Despesas para descobrir para onde vai o dinheiro."),
        ('$I$2>0', "Há contas em atraso. Fale com o credor o quanto antes para negociar: juros e multas podem aumentar o valor."),
        (f'{D}$C$19<0', "Suas saídas estão maiores que as entradas. Liste as despesas do mês e escolha 2 ou 3 para reduzir ou pausar."),
        (f'AND({D}$C$17>0,{D}$D$10/{D}$C$17>limParc)', "As parcelas ocupam boa parte da renda. Use o Simulador para definir a ordem de pagamento e avalie renegociar a dívida de maior juros."),
        (f'AND({D}$C$17>0,{D}$C$19>=0,{D}$C$18/{D}$C$17>limComp1)', "Sobra pouco depois das contas. Revise assinaturas e gastos de lazer: costumam ser os mais fáceis de ajustar."),
        (f"COUNTIFS({DIV['B']},\"<>\",{DIV['F']},\"\",{DIV['Y']},\">1\")>0", "Informe os juros de cada dívida (estão no contrato ou na fatura) para o Simulador comparar os métodos com precisão."),
        (f'{D}$D$13<=0', "Defina um valor fixo para guardar assim que receber, mesmo que pequeno. Constância vale mais que o valor."),
        (f'COUNTIF(Metas!$C${MET1}:$C${MET2},"Reserva de emergência")=0', "Crie uma meta de Reserva de emergência na aba Metas: ela evita novas dívidas em imprevistos."),
        (f'AND({D}$C$17>0,{D}$C$19>0,{D}$C$18/{D}$C$17<=limComp1)', "Bom sinal: sobra dinheiro no mês. Decida para onde vai essa sobra: reserva, metas ou antecipar dívidas."),
        ('TRUE', "Siga o Desafio 30 Dias para criar o hábito de acompanhar suas finanças toda semana."),
    ]
    w["N1"], w["O1"], w["P1"] = "Condição", "Sugestão", "Chave"
    for i, (cond, txt) in enumerate(sug, start=2):
        w[f"N{i}"] = f"=IFERROR(IF({cond},1,0),0)"
        w[f"O{i}"] = txt
        w[f"P{i}"] = f'=IF(N{i}=1,ROW(),"")'
    w["Q1"] = "Últ"; w["Q2"] = 1 + len(sug)


# =================================================================== MOTOR DO SIMULADOR (oculta)
def aba_motorsim(w):
    P = [L(3 + k) for k in range(NDIV)]                # C..Q parâmetros / R bola de neve
    ES = [L(19 + k) for k in range(NDIV)]              # S..AG  saldo bola de neve
    RA = [L(38 + k) for k in range(NDIV)]              # AL..AZ resto avalanche
    EA = [L(54 + k) for k in range(NDIV)]              # BB..BP saldo avalanche
    EB = [L(73 + k) for k in range(NDIV)]              # BU..CI saldo só parcelas
    LS, IS, TS = L(34), L(35), L(36)
    LA, IA, TA = L(69), L(70), L(71)
    IB, TB = L(88), L(89)
    rot = {2: "Índice", 3: "Credor", 4: "Ativa", 5: "Saldo", 6: "Juros a.m.", 7: "Parcela", 8: "Saldo p/ ordem",
           9: "Juros p/ ordem", 10: "Ordem bola de neve", 11: "Ordem avalanche", 12: "Quitação BN (meses)",
           13: "Quitação AV (meses)", 14: "Quitação só parcelas", 15: "Sem juros informados", 16: "Sem parcela"}
    for r, t in rot.items():
        w[f"B{r}"] = t
    f0, fN = 20, 20 + SIM_MESES
    for k, c in enumerate(P):
        s = DIV1 + k
        Dv = "'Dívidas'!"
        w[f"{c}2"] = k + 1
        w[f"{c}3"] = f'=IF({Dv}B{s}="","",{Dv}B{s})'
        w[f"{c}4"] = f'=IF(AND({Dv}B{s}<>"",N({Dv}M{s})>0),1,0)'
        w[f"{c}5"] = f'=IF({c}4=1,N({Dv}M{s}),0)'
        w[f"{c}6"] = f'=IF({c}4=1,MAX(0,N({Dv}F{s})),0)'
        w[f"{c}7"] = f'=IF({c}4=1,MAX(0,N({Dv}G{s})),0)'
        w[f"{c}8"] = f'=IF({c}4=1,{c}5,1000000000000+{c}2)'
        w[f"{c}9"] = f'=IF({c}4=1,{c}6,-1)'
        w[f"{c}10"] = f'=1+SUMPRODUCT(($C$8:$Q$8<{c}8)*1)+SUMPRODUCT(($C$8:$Q$8={c}8)*($C$2:$Q$2<{c}2))'
        w[f"{c}11"] = (f'=1+SUMPRODUCT(($C$9:$Q$9>{c}9)*1)+SUMPRODUCT(($C$9:$Q$9={c}9)*($C$8:$Q$8<{c}8))'
                       f'+SUMPRODUCT(($C$9:$Q$9={c}9)*($C$8:$Q$8={c}8)*($C$2:$Q$2<{c}2))')
        w[f"{c}12"] = f'=IF({c}4=1,COUNTIF({ES[k]}{f0+1}:{ES[k]}{fN},">0.005")+1,"")'
        w[f"{c}13"] = f'=IF({c}4=1,COUNTIF({EA[k]}{f0+1}:{EA[k]}{fN},">0.005")+1,"")'
        w[f"{c}14"] = f'=IF({c}4=1,COUNTIF({EB[k]}{f0+1}:{EB[k]}{fN},">0.005")+1,"")'
        w[f"{c}15"] = f'=IF(AND({c}4=1,NOT(ISNUMBER({Dv}F{s}))),1,0)'
        w[f"{c}16"] = f'=IF(AND({c}4=1,N({Dv}G{s})=0),1,0)'
    w["A18"] = "Total mensal (T)"; w["B18"] = "=SUM($C$7:$Q$7)+MAX(0,N(Simulador!$C$5))"
    w["A19"] = "Dívidas ativas"; w["B19"] = "=SUM($C$4:$Q$4)"
    w["C19"] = "Saldo inicial total"; w["D19"] = "=SUM($C$5:$Q$5)"
    # linha mês 0
    w[f"A{f0}"] = 0
    for k in range(NDIV):
        for blk in (ES, EA, EB):
            w[f"{blk[k]}{f0}"] = f"={P[k]}$5"
    w[f"{TS}{f0}"] = f"=SUM({ES[0]}{f0}:{ES[-1]}{f0})"
    w[f"{TA}{f0}"] = f"=SUM({EA[0]}{f0}:{EA[-1]}{f0})"
    w[f"{TB}{f0}"] = f"=SUM({EB[0]}{f0}:{EB[-1]}{f0})"
    for t in range(f0 + 1, fN + 1):
        p = t - 1
        w[f"A{t}"] = t - f0
        for (Rc, Ec, Lc, Ic, Tc, rank) in ((P, ES, LS, IS, TS, 10), (RA, EA, LA, IA, TA, 11)):
            prevE = f"{Ec[0]}{p}:{Ec[-1]}{p}"
            for k in range(NDIV):
                w[f"{Rc[k]}{t}"] = f"=MAX(0,{Ec[k]}{p}*(1+{P[k]}$6)-{P[k]}$7)"
            rowR = f"{Rc[0]}{t}:{Rc[-1]}{t}"
            w[f"{Lc}{t}"] = f"=$B$18-(SUM({prevE})+SUMPRODUCT({prevE},$C$6:$Q$6))+SUM({rowR})"
            for k in range(NDIV):
                w[f"{Ec[k]}{t}"] = (f"={Rc[k]}{t}-MIN({Rc[k]}{t},MAX(0,{Lc}{t}-SUMPRODUCT(($C${rank}:$Q${rank}<{P[k]}${rank})*({rowR}))))")
            w[f"{Ic}{t}"] = f"=SUMPRODUCT({prevE},$C$6:$Q$6)"
            w[f"{Tc}{t}"] = f"=SUM({Ec[0]}{t}:{Ec[-1]}{t})"
        prevB = f"{EB[0]}{p}:{EB[-1]}{p}"
        for k in range(NDIV):
            w[f"{EB[k]}{t}"] = f"=MAX(0,{EB[k]}{p}*(1+{P[k]}$6)-{P[k]}$7)"
        w[f"{IB}{t}"] = f"=SUMPRODUCT({prevB},$C$6:$Q$6)"
        w[f"{TB}{t}"] = f"=SUM({EB[0]}{t}:{EB[-1]}{t})"
    # resumo (linha 1, colunas S..)
    res = {"S1": f'=IF($B$19=0,0,COUNTIF({TS}{f0+1}:{TS}{fN},">0.005")+1)',
           "T1": f'=IF($B$19=0,0,COUNTIF({TA}{f0+1}:{TA}{fN},">0.005")+1)',
           "U1": f'=IF($B$19=0,0,COUNTIF({TB}{f0+1}:{TB}{fN},">0.005")+1)',
           "V1": f"=SUM({IS}{f0+1}:{IS}{fN})", "W1": f"=SUM({IA}{f0+1}:{IA}{fN})", "X1": f"=SUM({IB}{f0+1}:{IB}{fN})",
           "Y1": f"=SUM($C$15:$Q$15)", "Z1": f"=SUM($C$16:$Q$16)",
           "AA1": f'=IF($B$19=0,0,MIN($C$12:$Q$12))', "AB1": f'=IF($B$19=0,0,MIN($C$13:$Q$13))', "AC1": f'=IF($B$19=0,0,MIN($C$14:$Q$14))'}
    for k, v in res.items():
        w[k] = v
    w["R1"] = "Resumo →"
    w[f"{TS}19"], w[f"{TA}19"], w[f"{TB}19"] = "Total BN", "Total AV", "Total só parcelas"


# =================================================================== RELATÓRIOS
def mes_expr(k):  # k = deslocamento em meses a partir de dtRef (0 = mês de referência)
    return f"EDATE(dtRef,{k})", f"EOMONTH(dtRef,{k})"


def parcelas_mes_expr(ini):
    off = f"((YEAR({ini})-YEAR({DIV['J']}))*12+MONTH({ini})-MONTH({DIV['J']}))"
    return (f"IFERROR(SUMPRODUCT({DIV['G']}*({DIV['J']}<>\"\")*({off}>=0)*({off}<{DIV['H']})"
            f"*((({DIV['K']}<>\"Quitada\")+({off}<{DIV['I']}))>0)),0)")


def clip_pago_expr(ini, cap):
    off1 = f"((YEAR({ini})-YEAR({DIV['J']}))*12+MONTH({ini})-MONTH({DIV['J']})+1)"
    y = f"(({off1}+{cap}-ABS({off1}-{cap}))/2)"      # min(off+1, cap)
    return f"(({y}+ABS({y}))/2)"                        # max(0, ...)


def aba_relatorios(w):
    preparar_aba(w, [2, 22] + [13] * 12 + [2], linhas=95, colunas=15)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Relatórios", None)
    nota(w, "B3", '="Mês de referência: "&' + lab("dtRef") + '&"  ·  Troque o mês no Painel. Para imprimir ou salvar em PDF: Arquivo › Imprimir."', TEXTO_SUAVE, 10)
    # ---- resumo
    secao(w, "B5", '="Resumo de "&' + lab("dtRef"))
    w["B5"].value = '="Resumo de "&' + lab("dtRef")
    cabecalho_tabela(w, 6, 2, ["", "Este mês", "Mês anterior", "Diferença", "Variação"], 24)
    ini0, fim0 = mes_expr(0); ini1, fim1 = mes_expr(-1)

    def rec(i, f): return f'SUMIFS({REC_V},{REC_D},">="&{i},{REC_D},"<="&{f},{REC_V},">0")'
    def des(i, f): return f'SUMIFS({DES_V},{DES_D},">="&{i},{DES_D},"<="&{f},{DES_V},">0")'
    linhas = [("Receitas", rec(ini0, fim0), rec(ini1, fim1), F_MOEDA_TAB),
              ("Despesas", des(ini0, fim0), des(ini1, fim1), F_MOEDA_TAB),
              ("Parcelas de dívidas", parcelas_mes_expr(ini0), parcelas_mes_expr(ini1), F_MOEDA_TAB),
              ("Total de saídas", "D9+D8", "E9+E8", F_MOEDA_TAB),
              ("Saldo do mês", "D7-D10", "E7-E10", F_MOEDA_TAB),
              ("Renda comprometida", 'IF(D7>0,D10/D7,"—")', 'IF(E7>0,E10/E7,"—")', F_PCT)]
    # colunas: B rótulo, C (vazio mesclado), usamos C..F -> ajustar: C=Este mês etc.
    for i, (rot, a, b, fmt) in enumerate(linhas):
        r = 7 + i
        w[f"B{r}"] = rot; w[f"B{r}"].font = font(10, True)
        a2 = a.replace("D9", "C9").replace("D8", "C8").replace("D7", "C7").replace("D10", "C10")
        b2 = b.replace("E9", "D9").replace("E8", "D8").replace("E7", "D7").replace("E10", "D10")
        w[f"C{r}"] = "=" + a2; w[f"D{r}"] = "=" + b2
        w[f"E{r}"] = f'=IF(AND(ISNUMBER(C{r}),ISNUMBER(D{r})),C{r}-D{r},"—")'
        w[f"F{r}"] = f'=IF(AND(ISNUMBER(C{r}),ISNUMBER(D{r})),IF(D{r}<>0,(C{r}-D{r})/ABS(D{r}),"—"),"—")'
        for col in "BCDEF":
            w[f"{col}{r}"].fill = fill(BRANCO); w[f"{col}{r}"].border = BORDA_LINHA
        for col in "CDE":
            w[f"{col}{r}"].number_format = fmt
        w[f"F{r}"].number_format = F_PCT
        if rot == "Renda comprometida":
            w[f"E{r}"].number_format = '+0.0%;-0.0%;0.0%'
    cf(w, "C11:E11", "C11<0", VERMELHO); cf(w, "C11:E11", "C11>0", VERDE)
    nota(w, "H7", "Como ler: a coluna Diferença mostra quanto cada item subiu (+) ou caiu (−)", TEXTO_SUAVE, 8)
    nota(w, "H8", "em relação ao mês anterior. Em despesas, queda é bom sinal.", TEXTO_SUAVE, 8)

    # ---- 12 meses
    secao(w, "B14", "Últimos 12 meses")
    cabecalho_tabela(w, 15, 2, ["Mês", "Receitas", "Despesas", "Parcelas", "Total de saídas", "Saldo do mês",
                                "Pago em dívidas (acum.)", "Falta pagar em parcelas", "Guardado em metas (acum.)", "Renda comprometida"], 36)
    for i in range(12):
        r, k = 16 + i, i - 11
        ini, fim = mes_expr(k)
        pago = clip_pago_expr(ini, DIV["I"])
        pago_h = clip_pago_expr(ini, DIV["H"])
        w[f"B{r}"] = "=" + lab(ini, True)
        w[f"C{r}"] = "=" + rec(ini, fim)
        w[f"D{r}"] = "=" + des(ini, fim)
        w[f"E{r}"] = "=" + parcelas_mes_expr(ini)
        w[f"F{r}"] = f"=D{r}+E{r}"
        w[f"G{r}"] = f"=C{r}-F{r}"
        w[f"H{r}"] = f"=IFERROR(SUMPRODUCT({DIV['G']}*({DIV['H']}>0)*({DIV['J']}<>\"\")*{pago}),0)"
        w[f"I{r}"] = (f"=IFERROR(SUMPRODUCT({DIV['G']}*({DIV['H']}>0)*({DIV['J']}<>\"\")*({DIV['K']}<>\"Quitada\")"
                      f"*({DIV['H']}-{pago})),0)")
        w[f"J{r}"] = f'=SUM(Metas!$E${MET1}:$E${MET2})+SUMIFS({APO_V},{APO_D},"<="&{fim})'
        w[f"K{r}"] = f'=IF(C{r}>0,F{r}/C{r},"—")'
        for col in "BCDEFGHIJK":
            c = w[f"{col}{r}"]; c.fill = fill(BRANCO); c.border = BORDA_LINHA
            c.number_format = F_PCT if col == "K" else F_MOEDA_TAB
        w[f"B{r}"].font = font(10, True)
    cf(w, "G16:G27", "G16<0", VERMELHO)
    w["B27"].fill = fill(VERDE_CLARO)
    nota(w, "B28", "'Pago em dívidas' considera as parcelas marcadas como pagas, na ordem do cronograma. Dívidas sem parcelas não entram nesta coluna.", TEXTO_SUAVE, 8)

    # ---- categorias × meses
    secao(w, "B30", "Despesas por categoria (R$)")
    cabecalho_tabela(w, 31, 2, ["Categoria"] + [""] * 12, 22)
    for i in range(12):
        c = w.cell(row=31, column=3 + i); c.value = "=" + lab(mes_expr(i - 11)[0], True)
    for j, cat in enumerate(CAT_DES):
        r = 32 + j
        w[f"B{r}"] = cat; w[f"B{r}"].font = font(10, True)
        for i in range(12):
            ini, fim = mes_expr(i - 11)
            c = w.cell(row=r, column=3 + i)
            c.value = f'=SUMIFS({DES_V},{DES_C},$B{r},{DES_D},">="&{ini},{DES_D},"<="&{fim},{DES_V},">0")'
            c.number_format = F_MOEDA_TAB
        for col in range(2, 15):
            w.cell(row=r, column=col).fill = fill(BRANCO); w.cell(row=r, column=col).border = BORDA_LINHA
    rt = 32 + len(CAT_DES)
    w[f"B{rt}"] = "Total"; w[f"B{rt}"].font = font(10, True)
    for i in range(12):
        col = L(3 + i)
        w[f"{col}{rt}"] = f"=SUM({col}32:{col}{rt-1})"; w[f"{col}{rt}"].number_format = F_MOEDA_TAB
        w[f"{col}{rt}"].font = font(10, True)
    nota(w, f"B{rt+1}", "Despesas sem categoria não aparecem nesta tabela (mas entram nos totais do mês). Parcelas de dívidas ficam na tabela de 12 meses.", TEXTO_SUAVE, 8)

    # ---- receitas por categoria
    r0 = rt + 3
    secao(w, f"B{r0}", "Receitas por categoria (R$)")
    cabecalho_tabela(w, r0 + 1, 2, ["Categoria"] + [""] * 12, 22)
    for i in range(12):
        w.cell(row=r0 + 1, column=3 + i).value = "=" + lab(mes_expr(i - 11)[0], True)
    for j, cat in enumerate(CAT_REC):
        r = r0 + 2 + j
        w[f"B{r}"] = cat; w[f"B{r}"].font = font(10, True)
        for i in range(12):
            ini, fim = mes_expr(i - 11)
            c = w.cell(row=r, column=3 + i)
            c.value = f'=SUMIFS({REC_V},{REC_C},$B{r},{REC_D},">="&{ini},{REC_D},"<="&{fim},{REC_V},">0")'
            c.number_format = F_MOEDA_TAB
        for col in range(2, 15):
            w.cell(row=r, column=col).fill = fill(BRANCO); w.cell(row=r, column=col).border = BORDA_LINHA

    # ---- metas e dívidas atuais
    r1 = r0 + 2 + len(CAT_REC) + 2
    secao(w, f"B{r1}", "Metas — situação atual")
    cabecalho_tabela(w, r1 + 1, 2, ["Meta", "Desejado", "Acumulado", "% concluído", "Falta", "Por mês"], 22)
    for k in range(MET2 - MET1 + 1):
        r, s = r1 + 2 + k, MET1 + k
        vals = [f'=IF(Metas!B{s}="","",Metas!B{s})', f'=IF(Metas!B{s}="","",N(Metas!D{s}))', f'=Metas!G{s}', f'=Metas!H{s}', f'=Metas!I{s}', f'=Metas!K{s}']
        for col, v, fmt in zip("BCDEFG", vals, [None, F_MOEDA_TAB, F_MOEDA_TAB, "0%", F_MOEDA_TAB, F_MOEDA_TAB]):
            c = w[f"{col}{r}"]; c.value = v; c.fill = fill(BRANCO); c.border = BORDA_LINHA
            if fmt: c.number_format = fmt
    r2 = r1 + 2 + (MET2 - MET1 + 1) + 1
    w._rel_charts_row = r2
    secao(w, f"B{r2}", "Gráficos")
    ch = BarChart(); ch.type = "col"; ch.grouping = "clustered"; ch.overlap = -10; ch.gapWidth = 60
    estilo_grafico(ch, "Receitas × Saídas (12 meses)")
    for col, cor in (("C", VERDE), ("F", CORAL)):
        ch.add_data(Reference(w, min_col=ord(col) - 64, min_row=15, max_row=27), titles_from_data=True)
    for s, cor in zip(ch.series, (VERDE, CORAL)):
        cor_serie(s, cor)
    ch.set_categories(Reference(w, min_col=2, min_row=16, max_row=27))
    ch.width, ch.height = 17, 7.5
    w.add_chart(ch, f"B{r2+1}")
    ch2 = LineChart(); estilo_grafico(ch2, "Evolução das dívidas parceladas (12 meses)")
    for col in ("H", "I"):
        ch2.add_data(Reference(w, min_col=ord(col) - 64, min_row=15, max_row=27), titles_from_data=True)
    for s, cor in zip(ch2.series, (VERDE, CORAL)):
        cor_serie(s, cor, linha=True)
    ch2.set_categories(Reference(w, min_col=2, min_row=16, max_row=27))
    ch2.width, ch2.height = 15, 7.5
    w.add_chart(ch2, f"I{r2+1}")
    w.print_area = f"A1:O{r2+18}"
    w.page_setup.orientation = "landscape"; w.page_setup.paperSize = 9
    w.page_setup.fitToWidth = 1; w.page_setup.fitToHeight = 0
    w.sheet_properties.pageSetUpPr.fitToPage = True
    w.print_options.horizontalCentered = True
    w.page_margins.left = w.page_margins.right = 0.4


# =================================================================== PAINEL
def aba_painel(w, cfg):
    preparar_aba(w, [2, 27, 2, 27, 2, 27, 2, 27, 2], linhas=64, colunas=9)
    nav(w, 2, 1, ("Início",))
    link(w, "D1", "Celular ›", "Celular", size=9); link(w, "F1", "Relatórios ›", "Relatórios", size=9)
    titulo(w, "Painel financeiro", None)
    nota(w, "B3", '="Visão de "&' + lab("dtRef") + '&"  ·  cálculos com data de "&' + ddmm("dtHoje") + '&"/"&YEAR(dtHoje)', TEXTO_SUAVE, 10)
    nota(w, "B5", "Mês de referência  ▸", TEXTO, 10)
    w["B5"].font = font(10, True, VERDE_ESCURO); w["B5"].alignment = Alignment(horizontal="right", vertical="center")
    c = w["D5"]; entrada(c); c.value = cfg.get("mes_ref", AUTO); c.font = font(11, True)
    dv_list(w, "=Listas!$C$2:$C$50", "D5", "Escolha 'Automático' para ver sempre o mês atual.", "Mês")
    nota(w, "F5", "Toque na célula amarela e escolha o mês.", TEXTO_SUAVE, 8)
    w.row_dimensions[5].height = 26
    # helpers de cores (mesma aba)
    w["K7"] = "=limComp1"; w["K8"] = "=limComp2"
    for r in (7, 8):
        w[f"K{r}"].font = font(8, False, FUNDO)
    pago_tot, falta_tot = f"SUM({DIV['N']})", f"SUM({DIV['M']})"
    alturas_card(w, 7); alturas_card(w, 12)
    card(w, 7, 2, "SALDO ATUAL (HOJE)", "=vSaldoAtual", sub='="Saldo inicial + entradas − saídas pagas desde "&' + ddmm("dtInicio"))
    card(w, 7, 4, "RECEITAS DO MÊS", "=vRecMes", cor_valor=VERDE,
         sub=f'=COUNTIFS({REC_D},">="&dtRef,{REC_D},"<="&dtRefFim,{REC_V},">0")&" recebimento(s) lançados"')
    card(w, 7, 6, "DESPESAS DO MÊS", "=vDespMes+vParcMes", cor_valor=VERMELHO, sub='="Inclui R$ "&FIXED(vParcMes,2)&" em parcelas de dívidas"')
    card(w, 7, 8, "DISPONÍVEL ATÉ O FIM DO MÊS", "=vDisponivel", sub="Saldo atual + o que falta entrar − contas e parcelas pendentes do mês atual")
    card(w, 12, 2, "DÍVIDAS EM ABERTO", f"={falta_tot}", cor_valor=VERMELHO, sub=f'="Valor original somado: R$ "&FIXED(SUM({DIV["D"]}),2)')
    card(w, 12, 4, "JÁ PAGO EM DÍVIDAS", f"={pago_tot}", cor_valor=VERDE,
         sub=f'="Progresso de quitação: "&IF({pago_tot}+{falta_tot}>0,ROUND(100*{pago_tot}/({pago_tot}+{falta_tot}),0),0)&"%"')
    card(w, 12, 6, "RENDA COMPROMETIDA", '=IF(vRecMes>0,(vDespMes+vParcMes)/vRecMes,"—")', fmt=F_PCT,
         sub='=IF(vRecMes>0,"das receitas do mês vão para despesas e parcelas","Lance suas receitas do mês para calcular")')
    card(w, 12, 8, '="CONTAS A VENCER ("&nAlerta&" DIAS)"', "=Motor!$K$2", fmt='0" conta(s)"',
         sub='="R$ "&FIXED(Motor!$L$2,2)&IF(Motor!$I$2>0,"  ·  "&Motor!$I$2&" em atraso","  ·  nenhuma em atraso")')
    cf(w, "B8", "B8<0", VERMELHO); cf(w, "H8", "H8<0", VERMELHO)
    cf(w, "F13", "AND(ISNUMBER(F13),F13>$K$8)", VERMELHO)
    cf(w, "F13", "AND(ISNUMBER(F13),F13>$K$7,F13<=$K$8)", AMBAR)
    cf(w, "F13", "AND(ISNUMBER(F13),F13<=$K$7)", VERDE)
    cf(w, "H8", "H8>=0", VERDE)

    # ---- vencimentos
    secao(w, "B17", "Contas para ficar de olho")
    nota(w, "F17", '="Atrasadas e que vencem nos próximos "&nAlerta&" dias"', TEXTO_SUAVE, 8)
    cabecalho_tabela(w, 18, 2, ["Conta", "", "Vencimento", "", "Valor", "", "Situação"], 22)
    for col in "CEG":
        w[f"{col}18"].fill = fill(VERDE_ESCURO)
    for k in range(6):
        r = 19 + k
        w[f"K{r}"] = f'=IFERROR(SMALL(Motor!$E$2:$E${2 + (DES2 - DES1 + 1) + NDIV - 1},{k + 1}),"")'
        w[f"L{r}"] = f'=IF(K{r}="","",MATCH(K{r},Motor!$E$2:$E${2 + (DES2 - DES1 + 1) + NDIV - 1},0))'
        w[f"M{r}"] = f'=IF(L{r}="","",INDEX(Motor!$B$2:$B$2000,L{r}))'
        for col in "KLM":
            w[f"{col}{r}"].font = font(8, False, FUNDO)
        w[f"B{r}"] = f'=IF(L{r}="",IF({k}=0,"✔ Nada vencendo nos próximos dias. Tudo em dia!",""),INDEX(Motor!$A$2:$A$2000,L{r}))'
        w[f"D{r}"] = f'=IF(L{r}="","",M{r})'
        w[f"F{r}"] = f'=IF(L{r}="","",INDEX(Motor!$C$2:$C$2000,L{r}))'
        w[f"H{r}"] = (f'=IF(L{r}="","",IF(M{r}<dtHoje,"✖ Atrasada",IF(M{r}=dtHoje,"! Vence hoje","Vence em "&(M{r}-dtHoje)&" dia(s)"))'
                      f'&" · "&IF(INDEX(Motor!$D$2:$D$2000,L{r})="Despesa","conta","parcela"))')
        for col in "BCDEFGH":
            c = w[f"{col}{r}"]; c.fill = fill(BRANCO); c.border = BORDA_LINHA; c.font = font(10)
        w[f"D{r}"].number_format = F_DATA; w[f"F{r}"].number_format = F_MOEDA_TAB
        w.row_dimensions[r].height = 20
    cf(w, "B19:H24", 'LEFT($H19,1)="✖"', VERMELHO, VERMELHO_CLARO)
    cf(w, "B19:H24", 'LEFT($H19,1)="!"', AMBAR, AMBAR_CLARO)
    cf(w, "B19", 'LEFT($B19,1)="✔"', VERDE)
    nota(w, "B25", '=IF(Motor!$I$2>0,"✖ Total em atraso: "&Motor!$I$2&" conta(s), R$ "&FIXED(Motor!$J$2,2)&". Veja a lista acima e o Calendário.","✔ Nenhuma conta em atraso.")', TEXTO, 9)
    cf(w, "B25", 'LEFT($B25,1)="✖"', VERMELHO); cf(w, "B25", 'LEFT($B25,1)="✔"', VERDE)

    # ---- gráficos (dados na aba Relatórios, visível)
    secao(w, "B27", "Gráficos")
    rel = None
    wb = w.parent
    rel = wb["Relatórios"]
    c1 = BarChart(); c1.type = "col"; c1.grouping = "clustered"; c1.overlap = -10; c1.gapWidth = 70
    estilo_grafico(c1, "Receitas × Despesas (6 meses)")
    for col in ("C", "F"):
        c1.add_data(Reference(rel, min_col=ord(col) - 64, min_row=21, max_row=27), titles_from_data=False)
    from openpyxl.chart.series import SeriesLabel
    from openpyxl.chart.data_source import StrRef
    c1.series[0].tx = SeriesLabel(v="Receitas"); c1.series[1].tx = SeriesLabel(v="Despesas + parcelas")
    # títulos fixos: ajusta para começar na linha 22
    c1.series[0].val.numRef.f = "'Relatórios'!$C$22:$C$27"; c1.series[1].val.numRef.f = "'Relatórios'!$F$22:$F$27"
    cor_serie(c1.series[0], VERDE); cor_serie(c1.series[1], CORAL)
    c1.set_categories(Reference(rel, min_col=2, min_row=22, max_row=27))
    c1.width, c1.height = 10.6, 7.2
    w.add_chart(c1, "B28")

    c2 = BarChart(); c2.type = "bar"; c2.gapWidth = 50
    estilo_grafico(c2, "Gastos por categoria no mês", legenda=False)
    c2.add_data(Reference(rel, min_col=14, min_row=32, max_row=32 + len(CAT_DES) - 1), titles_from_data=False)
    cor_serie(c2.series[0], VERDE)
    c2.set_categories(Reference(rel, min_col=2, min_row=32, max_row=32 + len(CAT_DES) - 1))
    c2.x_axis.scaling.orientation = "maxMin"
    c2.y_axis.crosses = "max"
    c2.width, c2.height = 10.6, 7.2
    w.add_chart(c2, "F28")

    c3 = LineChart(); estilo_grafico(c3, "Saldo de cada mês (12 meses)", legenda=False)
    c3.add_data(Reference(rel, min_col=7, min_row=16, max_row=27), titles_from_data=False)
    cor_serie(c3.series[0], VERDE_ESCURO, linha=True)
    c3.series[0].marker.symbol = "circle"; c3.series[0].marker.size = 6
    c3.series[0].marker.graphicalProperties = GraphicalProperties(solidFill=VERDE_ESCURO)
    c3.series[0].marker.graphicalProperties.line.solidFill = VERDE_ESCURO
    c3.set_categories(Reference(rel, min_col=2, min_row=16, max_row=27))
    c3.width, c3.height = 10.6, 7.2
    w.add_chart(c3, "B44")

    c4 = LineChart(); estilo_grafico(c4, "Pagamento das dívidas parceladas")
    for col in (8, 9):
        c4.add_data(Reference(rel, min_col=col, min_row=16, max_row=27), titles_from_data=False)
    c4.series[0].tx = SeriesLabel(v="Já pago (acumulado)"); c4.series[1].tx = SeriesLabel(v="Falta pagar")
    cor_serie(c4.series[0], VERDE, linha=True); cor_serie(c4.series[1], CORAL, linha=True)
    c4.set_categories(Reference(rel, min_col=2, min_row=16, max_row=27))
    c4.width, c4.height = 10.6, 7.2
    w.add_chart(c4, "F44")
    for col in "KLM":
        w.column_dimensions[col].hidden = True
    w.print_area = "A1:I60"
    w.page_setup.orientation = "landscape"; w.page_setup.fitToWidth = 1; w.page_setup.fitToHeight = 0
    w.sheet_properties.pageSetUpPr.fitToPage = True


# =================================================================== CELULAR
def aba_celular(w):
    preparar_aba(w, [2, 44, 2], linhas=110, colunas=3)
    w.sheet_view.zoomScale = 100
    link(w, "B1", "‹ Início", "Início", size=10)
    c = w["B2"]; c.value = "Finanças no Controle"; c.font = font(18, True, VERDE_ESCURO)
    w.row_dimensions[2].height = 28
    nota(w, "B3", '=' + lab("dtRef") + '&" · hoje: "&' + ddmm("dtHoje"), TEXTO_SUAVE, 10)
    r = 5
    itens = [("SALDO ATUAL", "=vSaldoAtual", F_MOEDA, TEXTO, '="Desde "&' + ddmm("dtInicio")),
             ("DISPONÍVEL ATÉ O FIM DO MÊS", "=vDisponivel", F_MOEDA, TEXTO, "Já descontando contas pendentes"),
             ("RECEITAS DO MÊS", "=vRecMes", F_MOEDA, VERDE, None),
             ("DESPESAS + PARCELAS DO MÊS", "=vDespMes+vParcMes", F_MOEDA, VERMELHO, '="Parcelas: R$ "&FIXED(vParcMes,2)'),
             ("RENDA COMPROMETIDA", '=IF(vRecMes>0,(vDespMes+vParcMes)/vRecMes,"—")', F_PCT, TEXTO, None),
             ("DÍVIDAS EM ABERTO", f"=SUM({DIV['M']})", F_MOEDA, VERMELHO, f'="Já pago: R$ "&FIXED(SUM({DIV["N"]}),2)')]
    for rot, f, fmt, cor, sub in itens:
        card(w, r, 2, rot, f, fmt, sub, cor, tam=22)
        alturas_card(w, r, (18, 34, 18, 10))
        r += 5
    cf(w, "B6", "B6<0", VERMELHO); cf(w, "B11", "B11<0", VERMELHO)
    secao(w, f"B{r}", "Contas para ficar de olho"); r += 1
    for k in range(6):
        pr = 19 + k
        c = w[f"B{r}"]
        c.value = (f'=IF(Painel!$L${pr}="",IF({k}=0,"✔ Nada vencendo nos próximos dias",""),'
                   f'IF(Painel!$M${pr}<dtHoje,"✖ ","• ")&{ddmm(f"Painel!$M${pr}")}&"  "&Painel!$B${pr}&"  ·  R$ "&FIXED(Painel!$F${pr},2))')
        c.fill = fill(BRANCO); c.border = BORDA_LINHA; c.font = font(11)
        c.alignment = Alignment(indent=1, vertical="center", wrap_text=True)
        w.row_dimensions[r].height = 30
        cf(w, f"B{r}", f'LEFT($B{r},1)="✖"', VERMELHO)
        cf(w, f"B{r}", f'LEFT($B{r},1)="✔"', VERDE)
        r += 1
    r += 1
    secao(w, f"B{r}", "Lançar agora"); r += 1
    for txt, dest in (("+ Nova receita", "Receitas"), ("+ Nova despesa", "Despesas"), ("Minhas dívidas", "Dívidas"),
                      ("Minhas metas", "Metas"), ("Calendário do mês", "Calendário"), ("Diagnóstico", "Diagnóstico"),
                      ("Desafio 30 Dias", "Desafio 30 Dias")):
        link(w, f"B{r}", txt, dest, cor=BRANCO if txt.startswith("+") else VERDE_ESCURO, size=12, fundo=VERDE if txt.startswith("+") else VERDE_CLARO)
        w.row_dimensions[r].height = 36; w.row_dimensions[r + 1].height = 6
        r += 2
    secao(w, f"B{r}", "Desafio 30 Dias"); r += 1
    c = w[f"B{r}"]; c.value = "='Desafio 30 Dias'!$C$5"; c.font = font(12, True, VERDE); c.fill = fill(BRANCO)
    r += 2
    secao(w, f"B{r}", "Gráficos"); r += 1
    rel = w.parent["Relatórios"]
    from openpyxl.chart.series import SeriesLabel
    c1 = BarChart(); c1.type = "col"; c1.grouping = "clustered"; c1.gapWidth = 60
    estilo_grafico(c1, "Receitas × Despesas")
    c1.add_data(Reference(rel, min_col=3, min_row=24, max_row=27)); c1.add_data(Reference(rel, min_col=6, min_row=24, max_row=27))
    c1.series[0].tx = SeriesLabel(v="Receitas"); c1.series[1].tx = SeriesLabel(v="Despesas")
    cor_serie(c1.series[0], VERDE); cor_serie(c1.series[1], CORAL)
    c1.set_categories(Reference(rel, min_col=2, min_row=24, max_row=27))
    c1.width, c1.height = 8.6, 6.5
    w.add_chart(c1, f"B{r}")
    r += 15
    c2 = BarChart(); c2.type = "bar"; c2.gapWidth = 40
    estilo_grafico(c2, "Gastos por categoria", legenda=False)
    c2.add_data(Reference(rel, min_col=14, min_row=32, max_row=32 + len(CAT_DES) - 1))
    cor_serie(c2.series[0], VERDE)
    c2.set_categories(Reference(rel, min_col=2, min_row=32, max_row=32 + len(CAT_DES) - 1))
    c2.x_axis.scaling.orientation = "maxMin"
    c2.y_axis.crosses = "max"
    c2.width, c2.height = 8.6, 7
    w.add_chart(c2, f"B{r}")
    w.page_setup.orientation = "portrait"; w.page_setup.fitToWidth = 1; w.page_setup.fitToHeight = 0
    w.sheet_properties.pageSetUpPr.fitToPage = True


# =================================================================== DIAGNÓSTICO
def aba_diagnostico(w, resp):
    preparar_aba(w, [2, 50, 20, 20, 2], linhas=48, colunas=5)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Diagnóstico financeiro", "Responda com valores mensais aproximados. Em branco = a planilha usa o que você já lançou no mês.")
    cabecalho_tabela(w, 6, 2, ["Pergunta", "Sua resposta", "Valor considerado"], 26)
    perg = [
        (7, "Qual sua renda mensal fixa (salário, aposentadoria…)?", f'SUMIFS({REC_V},{REC_C},"Salário",{REC_D},">="&dtRef,{REC_D},"<="&dtRefFim,{REC_V},">0")', F_MOEDA_TAB),
        (8, "Possui renda extra? Quanto, em média, por mês?", f'MAX(0,vRecMes-SUMIFS({REC_V},{REC_C},"Salário",{REC_D},">="&dtRef,{REC_D},"<="&dtRefFim,{REC_V},">0"))', F_MOEDA_TAB),
        (9, "Quanto gasta por mês (sem contar parcelas de dívidas)?", "vDespMes", F_MOEDA_TAB),
        (10, "Quanto paga por mês em parcelas de dívidas?", "vParcMes", F_MOEDA_TAB),
        (11, "Quanto possui em dívidas, no total?", f"SUM({DIV['M']})", F_MOEDA_TAB),
        (12, "Quantas contas você paga por mês?", f'COUNTIFS({DES_D},">="&dtRef,{DES_D},"<="&dtRefFim,{DES_V},">0")+COUNTIF({DIV["S"]},">0")', F_INT),
        (13, "Quanto consegue guardar por mês?", f'SUMIFS({APO_V},{APO_D},">="&dtRef,{APO_D},"<="&dtRefFim)', F_MOEDA_TAB),
    ]
    chaves = ["renda", "extra", "gastos", "parcelas", "dividas", "contas", "economia"]
    for (r, q, fb, fmt), key in zip(perg, chaves):
        w[f"B{r}"] = q; w[f"B{r}"].font = font(10); w[f"B{r}"].fill = fill(BRANCO); w[f"B{r}"].border = BORDA_LINHA
        w[f"B{r}"].alignment = Alignment(wrap_text=True, vertical="center", indent=1)
        c = w[f"C{r}"]; entrada(c, fmt, "right")
        if resp.get(key) is not None:
            c.value = resp[key]
        d = w[f"D{r}"]; d.value = f"=IF(ISNUMBER(C{r}),C{r},{fb})"; d.number_format = fmt
        d.fill = fill(BRANCO); d.border = BORDA_LINHA; d.font = font(10, True)
        d.alignment = Alignment(horizontal="right", vertical="center")
        w.row_dimensions[r].height = 26
    dv_num(w, "C7:C11", 0, 100000000, msg="Digite um valor em reais (0 ou maior).")
    dv_num(w, "C12", 0, 1000, "whole", "Digite um número inteiro.")
    dv_num(w, "C13", 0, 100000000, msg="Digite um valor em reais (0 ou maior).")
    nota(w, "B14", "Dica: deixe em branco o que já está lançado. Para simular outro cenário, digite valores diferentes.", TEXTO_SUAVE, 8, True)

    secao(w, "B16", "Seu resultado")
    res = [(17, "Renda mensal total", "=D7+D8", F_MOEDA),
           (18, "Total de saídas por mês (gastos + parcelas)", "=D9+D10", F_MOEDA),
           (19, "Saldo mensal estimado", "=C17-C18", F_MOEDA),
           (20, "Renda comprometida", '=IF(C17>0,C18/C17,"—")', F_PCT),
           (21, "Parcelas de dívidas sobre a renda", '=IF(C17>0,D10/C17,"—")', F_PCT),
           (22, "Total de dívidas", "=D11", F_MOEDA),
           (23, "Dívidas equivalem a quantos meses de renda", '=IF(C17>0,D11/C17,"—")', '0.0" mês(es)"'),
           (24, "Quanto da renda você guarda", '=IF(C17>0,D13/C17,"—")', F_PCT)]
    for r, rot, f, fmt in res:
        w[f"B{r}"] = rot; w[f"B{r}"].font = font(10); w[f"B{r}"].alignment = Alignment(indent=1, vertical="center")
        w.merge_cells(f"C{r}:D{r}")
        c = w[f"C{r}"]; c.value = f; c.number_format = fmt; c.font = font(13, True); c.alignment = Alignment(horizontal="right", indent=1)
        for col in "BCD":
            w[f"{col}{r}"].fill = fill(BRANCO); w[f"{col}{r}"].border = BORDA_LINHA
        w.row_dimensions[r].height = 24
    cf(w, "C19", "C19<0", VERMELHO); cf(w, "C19", "C19>0", VERDE)

    secao(w, "B26", "Indicadores de atenção")
    nota(w, "C26", '=COUNTIF(C27:C31,"!*")+COUNTIF(C27:C31,"✖*")&" ponto(s) para cuidar com carinho"', TEXTO_SUAVE, 9)
    ind = [(27, "Quanto da renda já está comprometido",
            '=IF(C17<=0,"– Informe sua renda",IF(C20<=limComp1,"✔ Dentro da referência ("&ROUND(limComp1*100,0)&"%)",IF(C20<=limComp2,"! Pede atenção: acima de "&ROUND(limComp1*100,0)&"%","✖ Prioridade: reorganizar as saídas")))'),
           (28, "Peso das parcelas de dívidas",
            '=IF(C17<=0,"– Informe sua renda",IF(D10=0,"✔ Sem parcelas neste mês",IF(C21<=limParc,"✔ Dentro da referência ("&ROUND(limParc*100,0)&"%)","! Parcelas acima de "&ROUND(limParc*100,0)&"% da renda")))'),
           (29, "Equilíbrio entre entradas e saídas",
            '=IF(AND(C17<=0,C18<=0),"– Sem dados ainda",IF(C19>0,"✔ Sobra dinheiro no mês",IF(C19=0,"! Entradas e saídas empatadas","✖ Saídas maiores que as entradas")))'),
           (30, "Contas em atraso", '=IF(Motor!$I$2=0,"✔ Nenhuma conta em atraso","✖ "&Motor!$I$2&" conta(s) em atraso")'),
           (31, "Hábito de guardar dinheiro",
            '=IF(D13<=0,"! Ainda sem valor guardado por mês",IF(C17<=0,"✔ Guardando dinheiro",IF(C24>=limEcon,"✔ Guardando "&ROUND(C24*100,0)&"% da renda","! Guardando "&ROUND(C24*100,0)&"% (referência: "&ROUND(limEcon*100,0)&"%)")))')]
    for r, rot, f in ind:
        w[f"B{r}"] = rot; w[f"B{r}"].alignment = Alignment(indent=1, vertical="center")
        w.merge_cells(f"C{r}:D{r}")
        c = w[f"C{r}"]; c.value = f; c.font = font(10, True); c.alignment = Alignment(indent=1, vertical="center")
        for col in "BCD":
            w[f"{col}{r}"].fill = fill(BRANCO); w[f"{col}{r}"].border = BORDA_LINHA
        w.row_dimensions[r].height = 26
    cf(w, "C27:C31", 'LEFT($C27,1)="✔"', VERDE, VERDE_CLARO)
    cf(w, "C27:C31", 'LEFT($C27,1)="!"', AMBAR, AMBAR_CLARO)
    cf(w, "C27:C31", 'LEFT($C27,1)="✖"', VERMELHO, VERMELHO_CLARO)

    secao(w, "B33", "Sugestões práticas para você")
    for k in range(6):
        r = 34 + k
        w.merge_cells(f"B{r}:D{r}")
        c = w[f"B{r}"]
        c.value = f'=IFERROR("•  "&INDEX(Motor!$O$1:$O$20,SMALL(Motor!$P$2:$P$20,{k + 1})),"")'
        c.font = font(10); c.alignment = Alignment(wrap_text=True, vertical="center", indent=1)
        for col in "BCD":
            w[f"{col}{r}"].fill = fill(BRANCO)
        w.row_dimensions[r].height = 32
    w.merge_cells("B41:D41")
    nota(w, "B41", "Este diagnóstico é uma orientação de organização baseada nos números informados. Não é avaliação de crédito nem aconselhamento "
         "financeiro profissional. As referências percentuais são ajustáveis na aba Início.", TEXTO_SUAVE, 8, True, wrap=True)
    w.row_dimensions[41].height = 34


# =================================================================== SIMULADOR
def aba_simulador(w, cfg):
    preparar_aba(w, [2, 38, 19, 19, 19, 17, 17, 2], linhas=95, colunas=8)
    nav(w, 2, 1, ("Início", "Painel"))
    link(w, "D1", "Dívidas ›", "Dívidas", size=9)
    titulo(w, "Simulador de quitação", "Compare duas estratégias para pagar suas dívidas. Os dados vêm da aba Dívidas (até 15 dívidas em aberto).")
    nota(w, "B5", "Valor extra por mês para as dívidas (R$)", TEXTO, 10)
    w["B5"].font = font(10, True)
    c = w["C5"]; entrada(c, F_MOEDA, "right"); c.value = cfg.get("extra", 0)
    dv_num(w, "C5", 0, 100000000, msg="Digite um valor em reais (0 ou maior).", prompt="Valor além das parcelas que você já paga. Pode ser 0.")
    w.merge_cells("D5:G5")
    nota(w, "D5", "← Além das parcelas que você já paga. Pode ser zero.", TEXTO_SUAVE, 9)
    nota(w, "B6", "Soma das parcelas atuais", TEXTO, 10); w["C6"] = "=SUM(MotorSim!$C$7:$Q$7)"
    nota(w, "B7", "Valor destinado às dívidas por mês", TEXTO, 10); w["C7"] = "=MotorSim!$B$18"
    w["C7"].font = font(12, True, VERDE_ESCURO)
    nota(w, "B8", "O mês 1 da simulação é", TEXTO, 10)
    w["C8"] = "=" + lab("EDATE(DATE(YEAR(dtHoje),MONTH(dtHoje),1),1)", True)
    for r in (6, 7, 8):
        w[f"C{r}"].alignment = Alignment(horizontal="right")
    w["C6"].number_format = F_MOEDA; w["C7"].number_format = F_MOEDA
    secao(w, "B10", "Comparação dos métodos")
    cabecalho_tabela(w, 11, 2, ["", "Bola de neve\n(menor saldo primeiro)", "Avalanche\n(maior juros primeiro)", "Só as parcelas\n(sem estratégia)"], 40)
    meses = {"C": "MotorSim!$S$1", "D": "MotorSim!$T$1", "E": "MotorSim!$U$1"}
    juros = {"C": "MotorSim!$V$1", "D": "MotorSim!$W$1", "E": "MotorSim!$X$1"}
    prim = {"C": "MotorSim!$AA$1", "D": "MotorSim!$AB$1", "E": "MotorSim!$AC$1"}
    inicio = "DATE(YEAR(dtHoje),MONTH(dtHoje),1)"
    rows = [(12, "Meses até quitar tudo", lambda c: f'=IF(MotorSim!$B$19=0,"—",IF({meses[c]}>{SIM_MESES},"mais de 15 anos",{meses[c]}))', '0" meses"'),
            (13, "Previsão de quitação", lambda c: f'=IF(MotorSim!$B$19=0,"—",IF({meses[c]}>{SIM_MESES},"não quita em 15 anos",' + lab(f"EDATE({inicio},{meses[c]})", True) + "))", None),
            (14, "Juros estimados até quitar", lambda c: f'=IF(MotorSim!$B$19=0,"—",IF({meses[c]}>{SIM_MESES},"não se aplica",{juros[c]}))', F_MOEDA),
            (15, "Total pago (saldo + juros)", lambda c: f'=IF(MotorSim!$B$19=0,"—",IF({meses[c]}>{SIM_MESES},"não se aplica",MotorSim!$D$19+{juros[c]}))', F_MOEDA),
            (16, "Primeira dívida quitada em", lambda c: f'=IF(MotorSim!$B$19=0,"—",IF({prim[c]}>{SIM_MESES},"mais de 15 anos",{prim[c]}))', '0" meses"')]
    for r, rot, fn, fmt in rows:
        w[f"B{r}"] = rot; w[f"B{r}"].font = font(10, True); w[f"B{r}"].alignment = Alignment(indent=1)
        for col in "CDE":
            c = w[f"{col}{r}"]; c.value = fn(col); c.alignment = Alignment(horizontal="center")
            if fmt: c.number_format = fmt
            c.font = font(11, col != "E", TEXTO_SUAVE if col == "E" else TEXTO)
        for col in "BCDE":
            w[f"{col}{r}"].fill = fill(BRANCO); w[f"{col}{r}"].border = BORDA_LINHA
        w.row_dimensions[r].height = 22
    w.merge_cells("B17:G18")
    c = w["B17"]
    c.value = ('=IF(MotorSim!$B$19=0,"Cadastre suas dívidas na aba Dívidas para ver a simulação.",'
               'IF(AND(MotorSim!$S$1>' + str(SIM_MESES) + ',MotorSim!$T$1>' + str(SIM_MESES) + '),"⚠ Com o valor atual, as dívidas não são quitadas em 15 anos (os juros consomem os pagamentos ou há dívidas sem parcela). Aumente o valor extra ou negocie as condições.",'
               'IF(ABS(MotorSim!$V$1-MotorSim!$W$1)<1,"Os dois métodos têm resultado parecido com estes dados. A bola de neve costuma motivar mais, porque quita a primeira dívida antes.",'
               'IF(MotorSim!$W$1<MotorSim!$V$1,"Com estes dados, a avalanche gera cerca de R$ "&FIXED(MotorSim!$V$1-MotorSim!$W$1,2)&" a menos em juros. A bola de neve quita a primeira dívida em "&MotorSim!$AA$1&" mês(es) — escolha o que for mais fácil de manter.",'
               '"Com estes dados, a bola de neve gera cerca de R$ "&FIXED(MotorSim!$W$1-MotorSim!$V$1,2)&" a menos em juros."))))'
               '&IF(MotorSim!$Y$1>0,"  Atenção: "&MotorSim!$Y$1&" dívida(s) sem juros informados (consideradas 0%).","")'
               '&IF(MotorSim!$Z$1>0,"  "&MotorSim!$Z$1&" dívida(s) sem parcela: só recebem o valor extra.","")')
    c.font = font(10, True, VERDE_ESCURO); c.alignment = Alignment(wrap_text=True, vertical="center", indent=1)
    c.fill = fill(VERDE_CLARO)
    for rr in (17, 18):
        for col in "BCDEFG":
            w[f"{col}{rr}"].fill = fill(VERDE_CLARO)
        w.row_dimensions[rr].height = 24

    def ordem(r0, titulo_txt, rank_row, pay_row):
        secao(w, f"B{r0}", titulo_txt)
        cabecalho_tabela(w, r0 + 1, 2, ["Ordem · Credor", "Saldo atual", "Juros ao mês", "Parcela atual", "Quitada no mês", "Previsão"], 26)
        for k in range(NDIV):
            r = r0 + 2 + k
            m = f"MATCH({k + 1},MotorSim!$C${rank_row}:$Q${rank_row},0)"
            on = f"{k + 1}<=MotorSim!$B$19"
            w[f"B{r}"] = f'=IF({on},"{k + 1}º  "&INDEX(MotorSim!$C$3:$Q$3,{m}),"")'
            w[f"C{r}"] = f'=IF({on},INDEX(MotorSim!$C$5:$Q$5,{m}),"")'
            w[f"D{r}"] = f'=IF({on},INDEX(MotorSim!$C$6:$Q$6,{m}),"")'
            w[f"E{r}"] = f'=IF({on},INDEX(MotorSim!$C$7:$Q$7,{m}),"")'
            w[f"F{r}"] = f'=IF({on},IF(INDEX(MotorSim!$C${pay_row}:$Q${pay_row},{m})>{SIM_MESES},"+15 anos",INDEX(MotorSim!$C${pay_row}:$Q${pay_row},{m})),"")'
            w[f"G{r}"] = f'=IF({on},IF(ISNUMBER(F{r}),' + lab(f"EDATE({inicio},F{r})", True) + ',"—"),"")'
            for col, fmt in zip("BCDEFG", [None, F_MOEDA_TAB, F_PCT_ENTRADA, F_MOEDA_TAB, '"mês "0', None]):
                c = w[f"{col}{r}"]; c.fill = fill(BRANCO); c.border = BORDA_LINHA; c.font = font(10)
                if fmt: c.number_format = fmt
            w.row_dimensions[r].height = 18
        return r0 + 2 + NDIV

    nxt = ordem(20, "Ordem sugerida — Bola de neve (paga primeiro a de menor saldo)", 10, 12)
    nxt = ordem(nxt + 1, "Ordem sugerida — Avalanche (paga primeiro a de maior juros)", 11, 13)
    r = nxt + 1
    secao(w, f"B{r}", "Premissas da simulação (leia antes de decidir)")
    prem = ["• Usa somente os dados que você informou na aba Dívidas. Nenhuma taxa é inventada: sem juros informados, considera 0%.",
            "• Juros compostos mensais sobre o saldo, com taxa fixa. Não inclui multas, IOF, seguros, mudanças de taxa ou descontos de negociação.",
            "• Todo mês você paga a parcela atual de cada dívida + o valor extra. Quando uma dívida é quitada, o valor dela passa para a próxima da fila.",
            "• Dívidas sem parcela (ex.: cheque especial) recebem apenas o valor extra e as sobras, conforme a ordem do método.",
            "• É uma estimativa para comparar estratégias. Resultados reais dependem do contrato e dos pagamentos em dia.",
            "• Limite: 15 dívidas em aberto e 15 anos (180 meses) de simulação."]
    for i, t in enumerate(prem):
        w.merge_cells(f"B{r + 1 + i}:G{r + 1 + i}")
        nota(w, f"B{r + 1 + i}", t, TEXTO_SUAVE, 9, wrap=True)
        w.row_dimensions[r + 1 + i].height = 18
    r = r + len(prem) + 2
    secao(w, f"B{r}", "Saldo devedor previsto ao longo do tempo")
    cabecalho_tabela(w, r + 1, 2, ["Mês da simulação", "Bola de neve", "Avalanche", "Só as parcelas"], 26)
    t0 = r + 2
    marcos = list(range(0, 121, 6))
    for i, m in enumerate(marcos):
        rr = t0 + i
        w[f"B{rr}"] = "Hoje" if m == 0 else f"Mês {m}"
        w[f"C{rr}"] = f"=INDEX(MotorSim!$AJ$20:$AJ$200,{m + 1})"
        w[f"D{rr}"] = f"=INDEX(MotorSim!$BS$20:$BS$200,{m + 1})"
        w[f"E{rr}"] = f"=INDEX(MotorSim!$CK$20:$CK$200,{m + 1})"
        for col in "BCDE":
            c = w[f"{col}{rr}"]; c.fill = fill(BRANCO); c.border = BORDA_LINHA; c.font = font(9)
            if col != "B": c.number_format = F_MOEDA_TAB
    ch = LineChart(); estilo_grafico(ch, "Saldo devedor total (próximos 10 anos)")
    from openpyxl.chart.series import SeriesLabel
    for col in (3, 4, 5):
        ch.add_data(Reference(w, min_col=col, min_row=t0, max_row=t0 + len(marcos) - 1))
    for s, nome, cor in zip(ch.series, ["Bola de neve", "Avalanche", "Só as parcelas"], [VERDE, AZUL, CORAL]):
        s.tx = SeriesLabel(v=nome); cor_serie(s, cor, linha=True)
    ch.series[2].graphicalProperties.line.dashStyle = "dash"
    ch.set_categories(Reference(w, min_col=2, min_row=t0, max_row=t0 + len(marcos) - 1))
    ch.width, ch.height = 14, 8.5
    w.add_chart(ch, f"F{t0}")
    w.print_area = f"A1:H{t0 + len(marcos)}"
    w.page_setup.fitToWidth = 1; w.page_setup.fitToHeight = 0; w.sheet_properties.pageSetUpPr.fitToPage = True


# =================================================================== CALENDÁRIO
def aba_calendario(w):
    preparar_aba(w, [2] + [16] * 7 + [2], linhas=60, colunas=9)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Calendário financeiro", None)
    w["B3"] = '=' + lab("dtRef") + '&"  ·  troque o mês no Painel"'
    w["B3"].font = font(11, True, TEXTO_SUAVE)
    nota(w, "B4", "▲ recebimentos   ▼ contas   ● parcelas de dívidas     Fundo:  vermelho = atraso · âmbar = a pagar · verde = recebimento · branco = tudo pago", TEXTO_SUAVE, 8)
    for d, n in enumerate(["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"]):
        c = w.cell(row=5, column=2 + d, value=n)
        c.fill = fill(VERDE_ESCURO); c.font = font(9, True, BRANCO); c.alignment = Alignment(horizontal="center")
    hid = 11  # coluna K em diante: códigos auxiliares (mesma aba)

    def soma_dia(d):
        rec = f'SUMIFS({REC_V},{REC_D},{d},{REC_V},">0")'
        des = f'SUMIFS({DES_V},{DES_D},{d},{DES_V},">0")'
        par = f'SUMIFS({DIV["S"]},{DIV["T"]},{d})'
        atr = (f'(COUNTIFS({DES_D},{d},{DES_S},"<>Pago",{DES_V},">0")+COUNTIFS({DIV["T"]},{d},{DIV["U"]},0))*({d}<dtHoje)')
        pen = f'(COUNTIFS({DES_D},{d},{DES_S},"<>Pago",{DES_V},">0")+COUNTIFS({DIV["T"]},{d},{DIV["U"]},0))'
        return rec, des, par, atr, pen

    for wk in range(6):
        rd, rc = 6 + 2 * wk, 7 + 2 * wk
        w.row_dimensions[rd].height = 16; w.row_dimensions[rc].height = 46
        for d in range(7):
            col = L(2 + d); hcol = L(hid + d)
            dc = w[f"{col}{rd}"]
            dc.value = f"=dtRef-WEEKDAY(dtRef)+1+{wk * 7 + d}"
            dc.number_format = F_DIA; dc.font = font(9, True); dc.fill = fill(BRANCO)
            dc.alignment = Alignment(horizontal="left", indent=1)
            dc.border = Border(left=fino, right=fino, top=fino)
            cc = w[f"{col}{rc}"]
            dref = f"{col}{rd}"
            rec, des, par, atr, pen = soma_dia(dref)
            cc.value = (f'=IF(MONTH({dref})<>MONTH(dtRef),"",IF({rec}>0,"▲ "&FIXED({rec},0)&CHAR(10),"")'
                        f'&IF({des}>0,"▼ "&FIXED({des},0)&CHAR(10),"")&IF({par}>0,"● "&FIXED({par},0),""))')
            cc.font = font(8); cc.fill = fill(BRANCO)
            cc.alignment = Alignment(wrap_text=True, vertical="top", indent=1)
            cc.border = Border(left=fino, right=fino, bottom=fino)
            # códigos: dia (fora do mês / hoje) e conteúdo (3 atraso, 2 contas, 1 recebimento)
            w[f"{hcol}{rd}"] = f"=IF(MONTH({dref})<>MONTH(dtRef),1,IF({dref}=dtHoje,2,0))"
            w[f"{hcol}{rc}"] = (f"=IF(MONTH({dref})<>MONTH(dtRef),0,IF({atr}>0,3,IF({pen}>0,2,IF({rec}>0,1,0))))")
        rng_d, rng_c = f"B{rd}:H{rd}", f"B{rc}:H{rc}"
        cf(w, rng_d, f"K{rd}=1", "C4CCC8")
        cf(w, rng_d, f"K{rd}=2", BRANCO, VERDE_ESCURO, True)
        cf(w, rng_c, f"K{rc}=3", VERMELHO, VERMELHO_CLARO)
        cf(w, rng_c, f"K{rc}=2", AMBAR, AMBAR_CLARO)
        cf(w, rng_c, f"K{rc}=1", VERDE, VERDE_CLARO)
    for d in range(7):
        w.column_dimensions[L(hid + d)].hidden = True

    # ---- agenda do mês
    secao(w, "B19", "Agenda do mês")
    nota(w, "E19", "Somente os dias com movimento. Valores em R$.", TEXTO_SUAVE, 8)
    cabecalho_tabela(w, 20, 2, ["Dia", "Recebimentos", "Contas", "Parcelas", "Situação", "", ""], 22)
    # auxiliares por dia (colunas S..Z, linhas 21..51)
    for dd in range(31):
        r = 21 + dd
        w[f"S{r}"] = f'=IF(MONTH(dtRef+{dd})=MONTH(dtRef),dtRef+{dd},"")'
        dref = f"S{r}"
        rec, des, par, atr, pen = soma_dia(dref)
        w[f"T{r}"] = f'=IF({dref}="",0,{rec})'
        w[f"U{r}"] = f'=IF({dref}="",0,{des})'
        w[f"V{r}"] = f'=IF({dref}="",0,{par})'
        w[f"W{r}"] = f'=IF({dref}="",0,{atr})'
        w[f"X{r}"] = f'=IF({dref}="",0,{pen})'
        w[f"Y{r}"] = f'=IF({dref}="",0,COUNTIFS({DES_D},{dref},{DES_RC},"Mensal",{DES_V},">0")+COUNTIFS({REC_D},{dref},{REC_RC},"Mensal",{REC_V},">0"))'
        w[f"Z{r}"] = f'=IF({dref}="","",IF(T{r}+U{r}+V{r}>0,{dd + 1},""))'
    for col in "STUVWXYZ":
        w.column_dimensions[col].hidden = True
    for k in range(31):
        r = 21 + k
        idx = f"MATCH(SMALL($Z$21:$Z$51,{k + 1}),$Z$21:$Z$51,0)"
        w[f"J{r}"] = f'=IFERROR({idx},"")'
        w.column_dimensions["J"].hidden = True
        on = f'J{r}=""'
        w[f"B{r}"] = f'=IF({on},"",INDEX($S$21:$S$51,J{r}))'
        w[f"C{r}"] = f'=IF({on},"",INDEX($T$21:$T$51,J{r}))'
        w[f"D{r}"] = f'=IF({on},"",INDEX($U$21:$U$51,J{r}))'
        w[f"E{r}"] = f'=IF({on},"",INDEX($V$21:$V$51,J{r}))'
        w.merge_cells(f"F{r}:H{r}")
        w[f"F{r}"] = (f'=IF({on},IF({k}=0,"Nenhum lançamento neste mês.",""),IF(INDEX($W$21:$W$51,J{r})>0,"✖ "&INDEX($W$21:$W$51,J{r})&" em atraso",'
                      f'IF(INDEX($X$21:$X$51,J{r})>0,IF(AND(B{r}>=dtHoje,B{r}-dtHoje<=nAlerta),"! A vencer em breve","• A pagar"),'
                      f'IF(INDEX($U$21:$U$51,J{r})+INDEX($V$21:$V$51,J{r})>0,"✔ Pago","▲ Recebimento")))'
                      f'&IF(INDEX($Y$21:$Y$51,J{r})>0,"  ·  (fixa)",""))')
        for col, fmt in zip("BCDEFGH", ['dd/mm (ddd)', F_MOEDA_TAB, F_MOEDA_TAB, F_MOEDA_TAB, None, None, None]):
            c = w[f"{col}{r}"]; c.fill = fill(BRANCO); c.border = BORDA_LINHA; c.font = font(9)
            if fmt: c.number_format = fmt
    w["B21"].number_format = 'dd/mm (ddd)'
    cf(w, "F21:F51", 'LEFT($F21,1)="✖"', VERMELHO, VERMELHO_CLARO, True)
    cf(w, "F21:F51", 'LEFT($F21,1)="!"', AMBAR, AMBAR_CLARO, True)
    cf(w, "F21:F51", 'LEFT($F21,1)="✔"', VERDE)
    cf(w, "F21:F51", 'LEFT($F21,1)="▲"', VERDE)
    w.print_area = "A1:I51"
    w.page_setup.fitToWidth = 1; w.page_setup.fitToHeight = 0; w.sheet_properties.pageSetUpPr.fitToPage = True


# =================================================================== DESAFIO 30 DIAS
TAREFAS = [
    ("Semana 1 · Diagnóstico", [
        ("Dia 1", "Preencha sua configuração na aba Início (saldo e data de início).", "Início", "NOT(ISBLANK('Início'!$C$9))"),
        ("Dia 2", "Responda às perguntas do Diagnóstico.", "Diagnóstico", f"COUNT('Diagnóstico'!$C$7:$C$13)>=3"),
        ("Dia 3", "Cadastre todas as suas fontes de renda do mês.", "Receitas", f'COUNTIFS({REC_V},">0")>0'),
        ("Dia 4", "Liste todas as suas dívidas, mesmo as pequenas.", "Dívidas", f'COUNTIF({DIV["B"]},"?*")>0'),
        ("Dia 5-7", "Reúna extratos e faturas do último mês para não esquecer nenhum gasto.", "Despesas", None)]),
    ("Semana 2 · Organização das despesas", [
        ("Dia 8", "Registre as contas fixas do mês (aluguel, luz, internet…).", "Despesas", f'COUNTIFS({DES_RC},"Mensal",{DES_V},">0")>0'),
        ("Dia 9-12", "Anote todo gasto do dia a dia, mesmo os pequenos.", "Despesas", f'COUNTIFS({DES_V},">0")>=10'),
        ("Dia 13", "Confira se todas as despesas têm categoria.", "Despesas", f'AND(COUNTIFS({DES_V},">0")>0,COUNTIFS({DES_V},">0",{DES_C},"")=0)'),
        ("Dia 14", "Veja no Painel as 3 categorias que mais pesam.", "Painel", None),
        ("Dia 15", "Escolha 1 gasto para reduzir ou cortar neste mês.", "Despesas", None)]),
    ("Semana 3 · Plano para as dívidas", [
        ("Dia 16", "Informe juros e parcela de cada dívida (contrato ou fatura).", "Dívidas",
         f'AND(COUNTIF({DIV["B"]},"?*")>0,COUNTIFS({DIV["B"]},"?*",{DIV["F"]},"")=0)'),
        ("Dia 17", "Compare bola de neve × avalanche no Simulador.", "Simulador", None),
        ("Dia 18", "Defina quanto a mais vai destinar às dívidas por mês.", "Simulador", "N(Simulador!$C$5)>0"),
        ("Dia 19-20", "Entre em contato com o credor mais caro para negociar.", "Dívidas", None),
        ("Dia 21", "Confira no Calendário as datas de vencimento do mês.", "Calendário", None)]),
    ("Semana 4 · Acompanhamento e metas", [
        ("Dia 22", "Crie sua primeira meta.", "Metas", f'COUNTIF(Metas!$B${MET1}:$B${MET2},"?*")>0'),
        ("Dia 23", "Comece sua reserva de emergência (mesmo com pouco).", "Metas",
         f'SUMIFS(Metas!$G${MET1}:$G${MET2},Metas!$C${MET1}:$C${MET2},"Reserva de emergência")>0'),
        ("Dia 24-27", "Registre um aporte em uma meta.", "Metas", f'COUNT({APO_V})>0'),
        ("Dia 28", "Compare este mês com o anterior em Relatórios.", "Relatórios", None),
        ("Dia 29-30", "Planeje o próximo mês: renda, contas fixas e quanto guardar.", "Painel", None)]),
]


def aba_desafio(w, feitos):
    preparar_aba(w, [2, 11, 58, 16, 14, 18, 2], linhas=40, colunas=7)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Desafio 30 Dias", "Um passo por dia. Marque 'Feito' quando concluir — algumas tarefas são reconhecidas automaticamente.")
    w.merge_cells("C5:F5")
    w["B5"] = "Progresso"; w["B5"].font = font(10, True, VERDE_ESCURO)
    r = 7
    linhas_tarefa = []
    idx = 0
    for semana, tarefas in TAREFAS:
        w.merge_cells(f"B{r}:F{r}")
        c = w[f"B{r}"]; c.value = semana; c.font = font(11, True, BRANCO); c.fill = fill(VERDE_ESCURO)
        c.alignment = Alignment(indent=1, vertical="center")
        w.row_dimensions[r].height = 24
        r += 1
        for dia, txt, dest, auto in tarefas:
            w[f"B{r}"] = dia
            w[f"C{r}"] = txt
            link(w, f"D{r}", f"Ir para {dest} ›" if len(dest) < 12 else "Abrir ›", dest, size=9)
            e = w[f"E{r}"]; entrada(e, None, "center")
            if idx < len(feitos) and feitos[idx]:
                e.value = "✔ Feito"
            w[f"F{r}"] = f'=IF({auto},"✔ detectado","")' if auto else ""
            w[f"F{r}"].font = font(8, False, VERDE)
            for col in "BCDF":
                w[f"{col}{r}"].fill = fill(BRANCO); w[f"{col}{r}"].border = BORDA_LINHA
            w[f"B{r}"].font = font(9, True, TEXTO_SUAVE); w[f"C{r}"].font = font(10)
            w[f"B{r}"].alignment = Alignment(vertical="center", indent=1); w[f"F{r}"].alignment = Alignment(vertical="center")
            w[f"C{r}"].alignment = Alignment(wrap_text=True, vertical="center")
            w.row_dimensions[r].height = 24
            linhas_tarefa.append(r)
            r += 1; idx += 1
        r += 1
    cond = "+".join(f'OR(E{x}="✔ Feito",LEFT(F{x},1)="✔")*1' for x in linhas_tarefa)
    w["H5"] = f"=({cond})/{len(linhas_tarefa)}"
    w["H5"].font = font(8, False, FUNDO)
    w.column_dimensions["H"].hidden = True
    w["C5"] = '=REPT("■",ROUND(H5*20,0))&REPT("□",20-ROUND(H5*20,0))&"   "&ROUND(H5*100,0)&"% concluído"'
    w["C5"].font = font(13, True, VERDE)
    w.row_dimensions[5].height = 26
    dv_list(w, ["✔ Feito"], " ".join(f"E{x}" for x in linhas_tarefa), "Escolha '✔ Feito' quando concluir. Apague para desmarcar.", "Tarefa")
    cf(w, f"C{linhas_tarefa[0]}:C{linhas_tarefa[-1]}", f'OR($E{linhas_tarefa[0]}="✔ Feito",LEFT($F{linhas_tarefa[0]},1)="✔")', "7A8A82")
    nota(w, f"B{r}", "Meta do desafio: criar o hábito. Se pular um dia, siga do ponto onde parou — não precisa recomeçar.", TEXTO_SUAVE, 9, True)


# =================================================================== AJUDA
def aba_ajuda(w):
    preparar_aba(w, [2, 34, 80, 2], linhas=50, colunas=4)
    nav(w, 2, 1, ("Início", "Painel"))
    titulo(w, "Ajuda e perguntas frequentes", None)
    faq = [
        ("Por onde começo?", "Aba Início: preencha o saldo e a data de início. Depois lance Receitas, Despesas e Dívidas. O Painel se atualiza sozinho."),
        ("O que são as células amarelas?", "São os únicos campos que você preenche. As demais são calculadas e ficam protegidas para não serem apagadas por engano."),
        ("Como lanço uma conta fixa todo mês?", "Cada linha é um lançamento de um mês. Para contas fixas, escolha Recorrência = Mensal e, no início de cada mês, copie as linhas e troque a data."),
        ("Lanço as parcelas de dívidas em Despesas?", "Não. Cadastre a dívida uma vez na aba Dívidas: as parcelas entram sozinhas no Painel e no Calendário. Lançar nos dois lugares contaria em dobro."),
        ("Paguei uma parcela. O que faço?", "Na aba Dívidas, aumente em 1 o campo 'Parcelas pagas'. Se souber o saldo atualizado, atualize 'Valor atual'."),
        ("Paguei uma conta. O que faço?", "Na aba Despesas, mude o Status para Pago. O saldo atual e os alertas se atualizam."),
        ("Como vejo outro mês?", "No Painel, toque na célula amarela 'Mês de referência' e escolha o mês. Todas as abas acompanham. Volte para 'Automático' para ver sempre o mês atual."),
        ("O que é 'Saldo atual'?", "Saldo inicial informado + receitas já recebidas − despesas pagas − parcelas pagas, desde a data de início."),
        ("O que é 'Disponível até o fim do mês'?", "Saldo atual + o que ainda vai entrar no mês − contas e parcelas pendentes (inclusive atrasadas)."),
        ("Bola de neve ou avalanche?", "Avalanche costuma pagar menos juros. Bola de neve quita a primeira dívida mais rápido e ajuda na motivação. O Simulador mostra os dois com os seus números."),
        ("Não sei os juros da minha dívida.", "Procure no contrato, fatura ou app do banco (CET ou taxa mensal). Sem essa informação, o simulador considera 0% e avisa."),
        ("Posso apagar uma linha?", "Sim: selecione as células amarelas da linha e apague o conteúdo (tecla Delete). Não exclua linhas inteiras para manter as fórmulas intactas."),
        ("Preciso desproteger a planilha?", "Normalmente não. Se quiser personalizar: Excel › Revisão › Desproteger Planilha (sem senha). Google Sheets não aplica a proteção do Excel."),
        ("Como imprimo ou salvo em PDF?", "Aba Relatórios › Arquivo › Imprimir › Salvar como PDF. A página já está configurada em paisagem."),
        ("Uso no celular?", "Sim. Use a aba Celular para consultar e as abas Receitas/Despesas para lançar. Detalhes no Guia de instalação."),
        ("Meus dados ficam onde?", "Somente no seu arquivo (no seu computador, OneDrive ou Google Drive). A planilha não envia dados para lugar nenhum."),
    ]
    cabecalho_tabela(w, 5, 2, ["Pergunta", "Resposta"], 24)
    for i, (q, a) in enumerate(faq):
        r = 6 + i
        w[f"B{r}"] = q; w[f"C{r}"] = a
        w[f"B{r}"].font = font(10, True, VERDE_ESCURO); w[f"C{r}"].font = font(10)
        for col in "BC":
            w[f"{col}{r}"].fill = fill(BRANCO); w[f"{col}{r}"].border = BORDA_LINHA
            w[f"{col}{r}"].alignment = Alignment(wrap_text=True, vertical="center", indent=1)
        w.row_dimensions[r].height = 36
    r = 6 + len(faq) + 1
    secao(w, f"B{r}", "Legenda de símbolos")
    for i, (s, t) in enumerate([("✔", "Concluído / pago / dentro da referência"), ("!", "Atenção: vence em breve ou acima da referência"),
                                ("✖", "Atrasado ou prioridade"), ("⚠", "Dado faltando ou inválido"), ("▲ ▼ ●", "Recebimento · conta · parcela (Calendário)"),
                                ("■□", "Barra de progresso")]):
        w[f"B{r + 1 + i}"] = s; w[f"C{r + 1 + i}"] = t
        w[f"B{r + 1 + i}"].font = font(11, True, VERDE_ESCURO); w[f"B{r + 1 + i}"].alignment = Alignment(horizontal="center")


if __name__ == "__main__":
    import os, sys
    base = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(base, "..", "FINANCAS-NO-CONTROLE.xlsx")
    construir(out)
    print("ok", out)
