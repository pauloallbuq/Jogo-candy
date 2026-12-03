"""Identidade visual e utilitários de formatação — FINANÇAS NO CONTROLE."""
from openpyxl.styles import Alignment, Border, Font, PatternFill, Protection, Side
from openpyxl.utils import get_column_letter

# ---------------------------------------------------------------- paleta
VERDE_ESCURO = "0F3D2E"   # cor principal da marca
VERDE = "14724A"          # positivo / receitas (validado p/ daltonismo)
VERDE_CLARO = "E7F5EC"    # fundo de destaque positivo
CORAL = "E8875F"          # despesas em gráficos
AZUL = "2F6BA8"           # 3ª série de gráficos
VERMELHO = "B42318"       # alertas (texto)
VERMELHO_CLARO = "FDECEA" # fundo de alerta
AMBAR = "8A5A00"          # atenção (texto)
AMBAR_CLARO = "FFF4E0"    # fundo de atenção
FUNDO = "F4F6F5"          # fundo das abas
BRANCO = "FFFFFF"
BORDA = "DDE3E0"
TEXTO = "1F2A24"
TEXTO_SUAVE = "6B7A72"
ENTRADA = "FFF8DC"        # campos que o usuário preenche
ENTRADA_BORDA = "E3C766"

FONTE = "Arial"

# ---------------------------------------------------------------- formatos
F_MOEDA = '"R$" #,##0.00;-"R$" #,##0.00;"R$" 0.00'
F_MOEDA_TAB = '"R$" #,##0.00;-"R$" #,##0.00;"–"'
F_MOEDA0 = '"R$" #,##0;-"R$" #,##0;"R$" 0'
F_PCT = '0.0%'
F_PCT_ENTRADA = '0.00%'
F_DATA = 'dd/mm/yyyy'
F_DIA = 'd'
F_INT = '0'

fino = Side(style="thin", color=BORDA)
fino_entrada = Side(style="thin", color=ENTRADA_BORDA)
BORDA_CARD = Border(left=fino, right=fino, top=fino, bottom=fino)
BORDA_LINHA = Border(bottom=fino)
BORDA_ENTRADA = Border(left=fino_entrada, right=fino_entrada, top=fino_entrada, bottom=fino_entrada)


def fill(c):
    return PatternFill("solid", start_color=c, end_color=c)


def font(size=10, bold=False, color=TEXTO, italic=False):
    return Font(name=FONTE, size=size, bold=bold, color=color, italic=italic)


DESBLOQ = Protection(locked=False)
BLOQ = Protection(locked=True)


def preparar_aba(ws, larguras, linhas=60, colunas=None, cor_aba=VERDE_ESCURO, zoom=100):
    """Esconde grade, aplica fundo suave e define larguras."""
    ws.sheet_view.showGridLines = False
    ws.sheet_view.zoomScale = zoom
    ws.sheet_properties.tabColor = cor_aba
    for i, w in enumerate(larguras, start=1):
        ws.column_dimensions[get_column_letter(i)].width = w
    ncol = colunas or len(larguras) + 1
    for r in range(1, linhas + 1):
        for c in range(1, ncol + 1):
            cell = ws.cell(row=r, column=c)
            cell.fill = fill(FUNDO)
            cell.font = font()


def titulo(ws, texto, subtitulo=None, col=2, linha=2):
    c = ws.cell(row=linha, column=col, value=texto)
    c.font = font(20, True, VERDE_ESCURO)
    ws.row_dimensions[linha].height = 30
    if subtitulo:
        s = ws.cell(row=linha + 1, column=col, value=subtitulo)
        s.font = font(10, False, TEXTO_SUAVE)
        ws.row_dimensions[linha + 1].height = 18


def link(ws, ref, texto, destino, cor=VERDE, size=9, bold=True, fundo=None):
    c = ws[ref]
    c.value = texto
    from openpyxl.worksheet.hyperlink import Hyperlink
    c.hyperlink = Hyperlink(ref=c.coordinate, location=f"'{destino}'!A1", display=texto)
    c.font = Font(name=FONTE, size=size, bold=bold, color=cor, underline=None)
    if fundo:
        c.fill = fill(fundo)
    c.alignment = Alignment(horizontal="center" if fundo else "left", vertical="center")
    return c


def entrada(cell, fmt=None, align="left"):
    cell.fill = fill(ENTRADA)
    cell.border = BORDA_ENTRADA
    cell.protection = DESBLOQ
    cell.font = font(11, False, TEXTO)
    cell.alignment = Alignment(horizontal=align, vertical="center")
    if fmt:
        cell.number_format = fmt


def card(ws, linha, col, rotulo, valor, fmt=F_MOEDA, sub=None, cor_valor=TEXTO, tam=18):
    """Card de indicador ocupando 4 linhas de uma coluna larga."""
    cells = [ws.cell(row=linha + i, column=col) for i in range(4)]
    for i, c in enumerate(cells):
        c.fill = fill(BRANCO)
        c.border = Border(left=fino, right=fino, top=fino if i == 0 else None, bottom=fino if i == 3 else None)
    cells[0].value = rotulo
    cells[0].font = font(9, True, TEXTO_SUAVE)
    cells[0].alignment = Alignment(indent=1, vertical="bottom")
    cells[1].value = valor
    cells[1].font = font(tam, True, cor_valor)
    cells[1].number_format = fmt
    cells[1].alignment = Alignment(indent=1, vertical="center", horizontal="left")
    if sub is not None:
        cells[2].value = sub
        cells[2].font = font(8, False, TEXTO_SUAVE)
        cells[2].alignment = Alignment(indent=1, vertical="top", wrap_text=True)
    return cells[1]


def alturas_card(ws, linha, h=(18, 30, 26, 8)):
    for i, v in enumerate(h):
        ws.row_dimensions[linha + i].height = v


def cabecalho_tabela(ws, linha, col_ini, nomes, altura=30):
    for i, n in enumerate(nomes):
        c = ws.cell(row=linha, column=col_ini + i, value=n)
        c.fill = fill(VERDE_ESCURO)
        c.font = font(9, True, BRANCO)
        c.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
        c.border = Border(left=Side(style="thin", color=VERDE_ESCURO), right=Side(style="thin", color=VERDE_ESCURO))
    ws.row_dimensions[linha].height = altura


def secao(ws, ref, texto, size=12):
    c = ws[ref]
    c.value = texto
    c.font = font(size, True, VERDE_ESCURO)
    c.alignment = Alignment(vertical="bottom")


def nota(ws, ref, texto, cor=TEXTO_SUAVE, size=9, italic=False, wrap=False):
    c = ws[ref]
    c.value = texto
    c.font = font(size, False, cor, italic)
    c.alignment = Alignment(vertical="center", wrap_text=wrap)
    return c
