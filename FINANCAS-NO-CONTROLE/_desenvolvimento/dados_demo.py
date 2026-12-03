"""Dados 100% fictícios para a demonstração (pessoa, credores e valores inventados para exemplo)."""
from datetime import date as d


def dados_demo():
    rec = []
    for m in range(1, 13):
        rec.append(("Salário (exemplo)", 3450.00, d(2026, m, 5), "Salário", "Mensal", "Empresa fictícia"))
    rec += [("Freelance de design", 450.00, d(2026, 9, 18), "Freelance", "Única", ""),
            ("Freelance de design", 520.00, d(2026, 11, 22), "Freelance", "Única", ""),
            ("Venda de doces", 280.00, d(2026, 12, 20), "Renda extra", "Única", "A receber"),
            ("Comissão de indicação", 150.00, d(2026, 10, 12), "Comissão", "Única", ""),
            ("13º salário (1ª parcela)", 1725.00, d(2026, 11, 30), "Outras entradas", "Única", ""),
            ("Freelance de design", 380.00, d(2026, 4, 14), "Freelance", "Única", "")]
    des = []
    fixas = [("Aluguel", 1100.00, 10, "Moradia", "Boleto"), ("Energia elétrica", 168.40, 12, "Moradia", "Boleto"),
             ("Internet", 99.90, 15, "Moradia", "Débito automático"), ("Água", 72.30, 18, "Moradia", "Boleto"),
             ("Plano de celular", 59.99, 8, "Assinaturas", "Cartão de crédito"), ("Streaming", 39.90, 22, "Assinaturas", "Cartão de crédito"),
             ("Curso online", 89.00, 20, "Educação", "Pix")]
    variaveis = [("Supermercado", 412.35, 3, "Alimentação", "Cartão de débito"), ("Supermercado", 286.10, 17, "Alimentação", "Cartão de débito"),
                 ("Transporte por app", 96.00, 9, "Transporte", "Pix"), ("Combustível", 150.00, 14, "Transporte", "Cartão de débito"),
                 ("Farmácia", 64.50, 11, "Saúde", "Pix"), ("Lanches", 88.00, 13, "Alimentação", "Pix"),
                 ("Cinema", 60.00, 7, "Lazer", "Cartão de crédito"), ("Roupas", 180.00, 6, "Compras", "Cartão de crédito")]
    ajuste = {1: 1.12, 2: 0.95, 3: 1.04, 4: 0.98, 5: 1.07, 6: 1.15, 7: 1.05, 8: 0.97, 9: 1.10, 10: 0.92, 11: 1.03}
    for m in range(1, 12):
        for desc, v, dia, cat, forma in fixas:
            des.append((desc, v, d(2026, m, dia), cat, "Pago", forma, "Mensal"))
        for desc, v, dia, cat, forma in variaveis:
            des.append((desc, round(v * ajuste[m], 2), d(2026, m, dia), cat, "Pago", forma, "Única"))
    hoje = d(2026, 12, 15)
    for desc, v, dia, cat, forma in fixas:
        st = "Pago" if dia in (10, 12) else "Pendente"
        des.append((desc, v, d(2026, 12, dia), cat, st, forma, "Mensal"))
    for desc, v, dia, cat, forma in variaveis:
        if dia <= 15:
            des.append((desc, v, d(2026, 12, dia), cat, "Pago", forma, "Única"))
    des.append(("Presente de fim de ano", 150.00, d(2026, 12, 23), "Compras", "Pendente", "Pix", "Única"))
    div = [
        ("Cartão Banco Alfa (fictício)", "Cartão de crédito", 4200.00, None, 0.045, 350.00, 12, 3, d(2026, 9, 10), "Ativa"),
        ("Financeira Beta (fictícia)", "Empréstimo pessoal", 6000.00, 5200.00, 0.032, 420.00, 24, 5, d(2026, 7, 20), "Ativa"),
        ("Loja Gama (fictícia)", "Crediário / loja", 1200.00, None, None, 100.00, 12, 6, d(2026, 6, 5), "Ativa"),
        ("Cheque especial Banco Alfa", "Cheque especial", 850.00, 850.00, 0.079, None, None, None, d(2026, 12, 28), "Ativa"),
        ("Empréstimo do tio (fictício)", "Família ou amigos", 1000.00, 600.00, 0.0, 100.00, 10, 4, d(2026, 8, 15), "Ativa"),
        ("Celular parcelado (fictício)", "Crediário / loja", 1800.00, 0, 0.0, 150.00, 12, 12, d(2025, 12, 1), "Quitada"),
    ]
    metas = [("Reserva de emergência", "Reserva de emergência", 6000.00, 400.00, d(2027, 12, 31)),
             ("Viagem para a praia", "Fazer uma viagem", 2500.00, 0, d(2027, 7, 30)),
             ("Notebook novo", "Comprar algo", 3500.00, 150.00, d(2027, 6, 30))]
    aportes = []
    for m in range(8, 13):
        aportes.append((d(2026, m, 6), "Reserva de emergência", 100.00, "Guardado no dia do salário"))
    aportes += [(d(2026, 11, 25), "Viagem para a praia", 50.00, ""), (d(2026, 12, 6), "Viagem para a praia", 50.00, ""),
                (d(2026, 12, 10), "Notebook novo", 80.00, "")]
    cfg = {"nome": "Ana (exemplo)", "saldo": 850.00, "inicio": d(2026, 12, 1), "dias": 5, "data_calc": hoje, "extra": 200.00,
           "desafio": [True] * 8}
    return {"receitas": rec, "despesas": des, "dividas": div, "metas": metas, "aportes": aportes}, cfg
