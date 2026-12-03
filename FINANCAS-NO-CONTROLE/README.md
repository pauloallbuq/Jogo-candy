# FINANÇAS NO CONTROLE

Sistema de organização financeira pessoal em planilha (Excel e Google Sheets), sem macros e com versão para celular.

## Comece por aqui

1. Abra **`FINANCAS-NO-CONTROLE.xlsx`**. Ele começa vazio, pronto para os seus dados.
2. Leia o **Guia de instalação** (`documentacao/02-GUIA-DE-INSTALACAO-E-PRIMEIRO-ACESSO.pdf`).
3. Quer ver um exemplo? Abra `demonstracao/FINANCAS-NO-CONTROLE-DEMO.xlsx` (dados fictícios).

## Conteúdo da pasta

| Entregável | Arquivo |
|---|---|
| 1. Planilha Excel funcional | `FINANCAS-NO-CONTROLE.xlsx` |
| 2. Versão Google Sheets e instruções | `google-sheets/COMO-USAR-NO-GOOGLE-SHEETS.pdf` (o .xlsx é universal) |
| 3. Manual de utilização | `documentacao/01-MANUAL-DE-UTILIZACAO.pdf` |
| 4. Guia de instalação e primeiro acesso | `documentacao/02-GUIA-DE-INSTALACAO-E-PRIMEIRO-ACESSO.pdf` |
| 5. Dados fictícios para demonstração | `demonstracao/` (.xlsx preenchido + CSVs) |
| 6. Relatório de testes | `testes/03-RELATORIO-DE-TESTES.pdf` + `testes/resultados-detalhados.csv` |
| 7. Identidade visual | `documentacao/04-IDENTIDADE-VISUAL.pdf` |
| 8. Imagens de apresentação | `imagens/apresentacao/` (6 artes) e `imagens/telas/` (13 telas) |
| Planejamento técnico | `documentacao/00-PLANEJAMENTO.pdf` |
| Código-fonte do gerador e dos testes | `_desenvolvimento/` |

Cada PDF tem a versão em Markdown (.md) ao lado, para edição.

## Módulos

Início (configuração guiada) · Painel · Celular · Diagnóstico · Receitas · Despesas · Dívidas · Simulador (bola de neve × avalanche) · Calendário · Metas · Desafio 30 Dias · Relatórios · Ajuda.

## Para regerar tudo (desenvolvedor)

```bash
cd _desenvolvimento
python3 gerar_entregaveis.py        # planilhas, telas e CSVs
python3 testes.py                   # 9 cenários, 1.456 verificações
python3 gerar_relatorio_testes.py   # relatório de testes (.md)
```
Requer Python 3 com openpyxl, reportlab e Pillow, além do LibreOffice e do poppler. As imagens de apresentação usam Node + Playwright (`marketing/shoot.js`).
