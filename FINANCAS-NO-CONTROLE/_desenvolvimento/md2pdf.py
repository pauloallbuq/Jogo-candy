"""Conversor simples Markdown → PDF com a identidade visual do produto (reportlab).
Suporta: # / ## / ### títulos, parágrafos, listas '- ' e '1. ', tabelas '|', imagens ![legenda](caminho), '---' quebra de página,
**negrito** e `código`."""
import os, re, sys
from reportlab.lib.colors import HexColor
from reportlab.lib.enums import TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import cm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (Image, KeepTogether, PageBreak, Paragraph, SimpleDocTemplate, Spacer, Table, TableStyle)

pdfmetrics.registerFont(TTFont("DV", "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"))
pdfmetrics.registerFont(TTFont("DVB", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"))
from reportlab.pdfbase.pdfmetrics import registerFontFamily
registerFontFamily("DV", normal="DV", bold="DVB", italic="DV", boldItalic="DVB")

VE, V, TX, TS, BD, FD = HexColor("#0F3D2E"), HexColor("#14724A"), HexColor("#1F2A24"), HexColor("#6B7A72"), HexColor("#DDE3E0"), HexColor("#F4F6F5")
st = {
    "h1": ParagraphStyle("h1", fontName="DVB", fontSize=20, leading=25, textColor=VE, spaceBefore=6, spaceAfter=10),
    "h2": ParagraphStyle("h2", fontName="DVB", fontSize=14, leading=18, textColor=VE, spaceBefore=14, spaceAfter=6),
    "h3": ParagraphStyle("h3", fontName="DVB", fontSize=11.5, leading=15, textColor=V, spaceBefore=10, spaceAfter=4),
    "p": ParagraphStyle("p", fontName="DV", fontSize=9.6, leading=14.2, textColor=TX, spaceAfter=6, alignment=TA_LEFT),
    "li": ParagraphStyle("li", fontName="DV", fontSize=9.6, leading=14, textColor=TX, leftIndent=14, bulletIndent=3, spaceAfter=2),
    "cap": ParagraphStyle("cap", fontName="DV", fontSize=8, leading=10, textColor=TS, spaceAfter=10),
    "td": ParagraphStyle("td", fontName="DV", fontSize=8.2, leading=10.6, textColor=TX),
    "th": ParagraphStyle("th", fontName="DVB", fontSize=8.2, leading=10.6, textColor=HexColor("#FFFFFF")),
}


def inline(t):
    t = t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    t = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", t)
    t = re.sub(r"(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])", r"<i>\1</i>", t)
    t = re.sub(r"`(.+?)`", r'<font color="#14724A">\1</font>', t)
    return t


def converter(md_path, pdf_path, titulo_doc):
    base = os.path.dirname(md_path)
    linhas = open(md_path, encoding="utf-8").read().split("\n")
    flow, i = [], 0
    largura = A4[0] - 4 * cm
    while i < len(linhas):
        l = linhas[i].rstrip()
        if not l:
            i += 1; continue
        if l.strip() == "---":
            flow.append(PageBreak()); i += 1; continue
        if l.startswith("### "):
            flow.append(Paragraph(inline(l[4:]), st["h3"]))
        elif l.startswith("## "):
            flow.append(Paragraph(inline(l[3:]), st["h2"]))
        elif l.startswith("# "):
            flow.append(Paragraph(inline(l[2:]), st["h1"]))
        elif l.startswith("!["):
            m = re.match(r"!\[(.*?)\]\((.*?)\)(?:\{(\d+)\})?", l)
            cap, src, pct = m.group(1), os.path.join(base, m.group(2)), int(m.group(3) or 100)
            from PIL import Image as PI
            w, h = PI.open(src).size
            W = largura * pct / 100; H = W * h / w
            if H > 23 * cm:
                H = 23 * cm; W = H * w / h
            img = Image(src, W, H); img.hAlign = "CENTER"
            flow.append(KeepTogether([img, Paragraph(inline(cap), st["cap"])]))
        elif l.startswith("|"):
            rows = []
            while i < len(linhas) and linhas[i].startswith("|"):
                cells = [c.strip() for c in linhas[i].strip().strip("|").split("|")]
                if not all(re.fullmatch(r":?-+:?", c) for c in cells):
                    rows.append(cells)
                i += 1
            data = [[Paragraph(inline(c), st["th" if r == 0 else "td"]) for c in row] for r, row in enumerate(rows)]
            n = len(rows[0])
            t = Table(data, colWidths=[largura / n] * n if n != 2 else [largura * .32, largura * .68], repeatRows=1)
            t.setStyle(TableStyle([("BACKGROUND", (0, 0), (-1, 0), VE), ("VALIGN", (0, 0), (-1, -1), "TOP"),
                                   ("LINEBELOW", (0, 1), (-1, -1), 0.4, BD), ("ROWBACKGROUNDS", (0, 1), (-1, -1), [HexColor("#FFFFFF"), FD]),
                                   ("TOPPADDING", (0, 0), (-1, -1), 4), ("BOTTOMPADDING", (0, 0), (-1, -1), 4)]))
            flow += [t, Spacer(1, 8)]
            continue
        elif re.match(r"^(\s*)[-*] ", l):
            flow.append(Paragraph(inline(re.sub(r"^\s*[-*] ", "", l)), st["li"], bulletText="•"))
        elif re.match(r"^\d+\. ", l):
            n, txt = l.split(". ", 1)
            flow.append(Paragraph(inline(txt), st["li"], bulletText=n + "."))
        else:
            par = [l]
            while i + 1 < len(linhas) and linhas[i + 1].strip() and not re.match(r"^(#|\||!\[|[-*] |\d+\. |---)", linhas[i + 1]):
                i += 1; par.append(linhas[i].strip())
            flow.append(Paragraph(inline(" ".join(par)), st["p"]))
        i += 1

    def rodape(c, d):
        c.saveState()
        c.setFillColor(VE); c.rect(0, A4[1] - 0.55 * cm, A4[0], 0.55 * cm, fill=1, stroke=0)
        c.setFont("DVB", 7.5); c.setFillColor(HexColor("#FFFFFF"))
        c.drawString(2 * cm, A4[1] - 0.38 * cm, "FINANÇAS NO CONTROLE")
        c.setFont("DV", 7.5); c.drawRightString(A4[0] - 2 * cm, A4[1] - 0.38 * cm, titulo_doc)
        c.setFillColor(TS); c.drawRightString(A4[0] - 2 * cm, 1.1 * cm, f"{d.page}")
        c.restoreState()

    doc = SimpleDocTemplate(pdf_path, pagesize=A4, leftMargin=2 * cm, rightMargin=2 * cm, topMargin=1.7 * cm, bottomMargin=1.7 * cm,
                            title=f"Finanças no Controle — {titulo_doc}", author="Finanças no Controle")
    doc.build(flow, onFirstPage=rodape, onLaterPages=rodape)


if __name__ == "__main__":
    converter(sys.argv[1], sys.argv[2], sys.argv[3])
