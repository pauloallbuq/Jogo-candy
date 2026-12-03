"""Renderiza abas em PNG (LibreOffice → PDF → PNG) para revisão visual e imagens de apresentação."""
import os, subprocess, sys, shutil, glob
from openpyxl import load_workbook
SOFFICE_PY = glob.glob("/root/.claude/skills/synced/*/xlsx/scripts/office")[0]
sys.path.insert(0, os.path.dirname(SOFFICE_PY))

AREAS = {"Início": "A1:G38", "Painel": "A1:I61", "Celular": "A1:C78", "Diagnóstico": "A1:E41", "Receitas": "A1:H30",
         "Despesas": "A1:I40", "Dívidas": "A1:Q26", "Simulador": "A1:H54", "Calendário": "A1:I40", "Metas": "A1:M34",
         "Desafio 30 Dias": "A1:G36", "Relatórios": "A1:O86", "Ajuda": "A1:D30"}

def render(src, outdir, abas=None, dpi=110):
    """Converte a pasta inteira em um PDF (1 página por aba visível) e separa as páginas em PNG."""
    os.makedirs(outdir, exist_ok=True)
    tmp = os.path.join(outdir, "_tmp"); os.makedirs(tmp, exist_ok=True)
    wb = load_workbook(src)
    ordem = []
    for ws in wb.worksheets:
        if ws.sheet_state != "visible":
            continue
        ordem.append(ws.title)
        ws.print_area = AREAS[ws.title]
        ws.page_setup.fitToWidth = 1; ws.page_setup.fitToHeight = 1
        ws.sheet_properties.pageSetUpPr.fitToPage = True
        ws.page_setup.orientation = "portrait" if ws.title == "Celular" else "landscape"
        ws.page_margins.left = ws.page_margins.right = ws.page_margins.top = ws.page_margins.bottom = 0.2
        ws.print_options.horizontalCentered = False
    x = os.path.join(tmp, "todas.xlsx"); wb.save(x)
    subprocess.run(["soffice", "--headless", "--convert-to", "pdf", "--outdir", tmp, x], capture_output=True, timeout=300)
    pdf = os.path.join(tmp, "todas.pdf")
    for i, aba in enumerate(ordem, start=1):
        if abas and aba not in abas:
            continue
        subprocess.run(["pdftoppm", "-png", "-r", str(dpi), "-f", str(i), "-l", str(i), "-singlefile", pdf,
                        os.path.join(outdir, aba.replace(" ", "_"))])
    shutil.copy(pdf, os.path.join(outdir, "_todas.pdf"))
    shutil.rmtree(tmp)
    return ordem

if __name__ == "__main__":
    render(sys.argv[1], sys.argv[2], sys.argv[3:] or None)
