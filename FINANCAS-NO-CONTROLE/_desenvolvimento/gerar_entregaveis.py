"""Gera os arquivos finais: planilha vazia, demonstração (com valores recalculados) e telas em PNG."""
import glob, json, os, shutil, subprocess, sys
from build import construir
from dados_demo import dados_demo
from render import render
B = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.dirname(B)
RECALC = glob.glob("/root/.claude/skills/synced/*/xlsx/scripts/recalc.py")[0]
def recalc(p):
    r = json.loads(subprocess.run([sys.executable, RECALC, p, "300"], capture_output=True, text=True).stdout)
    assert r.get("status") == "success" and r["total_errors"] == 0, r
    return r
main = os.path.join(RAIZ, "FINANCAS-NO-CONTROLE.xlsx")
demo = os.path.join(RAIZ, "demonstracao", "FINANCAS-NO-CONTROLE-DEMO.xlsx")
construir(main); print("vazia", recalc(main))
d, c = dados_demo(); construir(demo, d, c); print("demo", recalc(demo))
telas = os.path.join(RAIZ, "imagens", "telas")
shutil.rmtree(telas, ignore_errors=True)
render(demo, telas, dpi=150)
os.remove(os.path.join(telas, "_todas.pdf"))
# dados fictícios também em CSV
import csv
for nome, cab, linhas in [("receitas", ["Descrição", "Valor", "Data", "Categoria", "Recorrência", "Observações"], d["receitas"]),
                          ("despesas", ["Descrição", "Valor", "Data", "Categoria", "Status", "Forma de pagamento", "Recorrência"], d["despesas"]),
                          ("dividas", ["Credor", "Tipo", "Valor original", "Valor atual", "Juros a.m.", "Parcela", "Qtd parcelas", "Parcelas pagas", "1º vencimento", "Status"], d["dividas"]),
                          ("metas", ["Meta", "Tipo", "Valor desejado", "Já guardado", "Data-alvo"], d["metas"]),
                          ("aportes", ["Data", "Meta", "Valor", "Observação"], d["aportes"])]:
    with open(os.path.join(RAIZ, "demonstracao", f"dados-ficticios-{nome}.csv"), "w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f, delimiter=";"); w.writerow(cab)
        for l in linhas:
            w.writerow(["" if v is None else (v.strftime("%d/%m/%Y") if hasattr(v, "strftime") else (str(v).replace(".", ",") if isinstance(v, float) else v)) for v in l])
print("ok")
