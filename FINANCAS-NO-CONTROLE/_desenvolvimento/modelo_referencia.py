"""Modelo de referência independente (Python puro) que calcula o que a planilha DEVE mostrar.
Não lê fórmulas da planilha: reimplementa as regras de negócio a partir da especificação."""
import calendar
from datetime import date, datetime, timedelta


def num(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool)


def isdate(x):
    return isinstance(x, (date, datetime))


def D(x):
    return x.date() if isinstance(x, datetime) else x


def edate(d0, k):
    y, m = divmod(d0.month - 1 + k, 12)
    y += d0.year; m += 1
    return date(y, m, min(d0.day, calendar.monthrange(y, m)[1]))


def eomonth(d0, k=0):
    e = edate(date(d0.year, d0.month, 1), k)
    return date(e.year, e.month, calendar.monthrange(e.year, e.month)[1])


def moff(a, b):  # meses de b até a
    return (a.year - b.year) * 12 + a.month - b.month


class Modelo:
    def __init__(self, dados, cfg):
        self.rec = dados.get("receitas", [])
        self.des = dados.get("despesas", [])
        self.div = dados.get("dividas", [])
        self.metas = dados.get("metas", [])
        self.aportes = dados.get("aportes", [])
        self.cfg = cfg
        self.hoje = cfg.get("data_calc") or date.today()
        self.alerta = cfg.get("dias", 5) if num(cfg.get("dias", 5)) else 5
        self.inicio = cfg.get("inicio") or date(self.hoje.year, self.hoje.month, 1)
        self.saldo_ini = cfg.get("saldo") or 0
        mr = cfg.get("mes_ref")
        self.ref = mr if isinstance(mr, date) else date(self.hoje.year, self.hoje.month, 1)
        self.ref_fim = eomonth(self.ref)
        self.lim = [cfg.get("lim1") or 0.7, cfg.get("lim2") or 0.9, cfg.get("lim3") or 0.3, cfg.get("lim4") or 0.1]

    # ---------- lançamentos válidos
    def rec_validas(self):
        return [r for r in self.rec if num(r[1]) and r[1] > 0 and isdate(r[2])]

    def des_validas(self):
        return [r for r in self.des if num(r[1]) and r[1] > 0 and isdate(r[2])]

    def rec_periodo(self, a, b, cat=None):
        return sum(r[1] for r in self.rec_validas() if a <= D(r[2]) <= b and (cat is None or r[3] == cat))

    def des_periodo(self, a, b, cat=None):
        return sum(r[1] for r in self.des_validas() if a <= D(r[2]) <= b and (cat is None or r[3] == cat))

    # ---------- dívidas
    def dv(self, row):
        nome, tipo, orig, atual, jur, parc, qtd, pagas, v1, st = (list(row) + [None] * 10)[:10]
        G = parc if num(parc) else 0
        H = qtd if num(qtd) else 0
        I = pagas if num(pagas) else 0
        quit = st == "Quitada" or (H > 0 and I >= H)
        return dict(nome=nome, orig=orig if num(orig) else 0, atual=atual, jur=jur, G=G, H=H, I=I, J=D(v1) if isdate(v1) else None, st=st, quit=quit)

    def div_calc(self, row):
        x = self.dv(row)
        if not x["nome"]:
            return None
        G, H, I, J = x["G"], x["H"], x["I"], x["J"]
        if J is None or x["quit"]:
            L = None
        else:
            L = edate(J, int(I)) if (G > 0 and H > 0) else J
        if x["quit"]:
            M = 0
        elif num(x["atual"]):
            M = max(0, x["atual"])
        elif G > 0 and H > 0:
            M = G * max(0, H - I)
        else:
            M = max(0, x["orig"])
        N = G * (min(I, H) if H > 0 else I) if G > 0 else 0
        if H > 0 and I > H:
            Y = 7
        elif x["quit"]:
            Y = 1
        elif L is None:
            Y = 6
        elif L < self.hoje:
            Y = 2
        elif (L - self.hoje).days <= self.alerta:
            Y = 3
        elif x["st"] == "Negociando":
            Y = 5
        else:
            Y = 4
        return dict(x, L=L, M=M, N=N, Y=Y)

    def parcela_mes(self, row, m_ini):
        x = self.dv(row)
        if not x["nome"] or x["J"] is None or x["G"] <= 0 or x["H"] <= 0:
            return 0
        off = moff(m_ini, x["J"])
        if 0 <= off < x["H"] and (x["st"] != "Quitada" or off < x["I"]):
            return x["G"]
        return 0

    def parcela_mes_info(self, row):
        """(valor, vencimento, paga?) da parcela no mês de referência."""
        v = self.parcela_mes(row, self.ref)
        if not v:
            return 0, None, False
        x = self.dv(row)
        off = moff(self.ref, x["J"])
        return v, edate(x["J"], off), off < x["I"]

    def pago_desde_inicio(self, row):
        x = self.dv(row)
        if x["J"] is None or x["G"] <= 0:
            return 0
        o = moff(self.inicio, x["J"])
        k = max(0, o + (1 if edate(x["J"], o) < self.inicio else 0))
        pagas = min(x["I"], x["H"]) if x["H"] > 0 else x["I"]
        return x["G"] * max(0, pagas - k)

    def pendente_ate_fim_mes(self, row):
        x = self.dv(row)
        if x["J"] is None or x["G"] <= 0 or x["H"] <= 0 or x["st"] == "Quitada":
            return 0
        o = moff(self.hoje, x["J"])
        return x["G"] * max(0, min(x["H"] - 1, o) - x["I"] + 1)

    # ---------- painel
    def painel(self):
        vrec = self.rec_periodo(self.ref, self.ref_fim)
        vdes = self.des_periodo(self.ref, self.ref_fim)
        vpar = sum(self.parcela_mes(r, self.ref) for r in self.div)
        saldo = (self.saldo_ini + self.rec_periodo(self.inicio, self.hoje)
                 - sum(r[1] for r in self.des_validas() if r[4] == "Pago" and D(r[2]) >= self.inicio)
                 - sum(self.pago_desde_inicio(r) for r in self.div if r[0]))
        fim = eomonth(self.hoje)
        disp = (saldo + sum(r[1] for r in self.rec_validas() if self.hoje < D(r[2]) <= fim)
                - sum(r[1] for r in self.des_validas() if r[4] != "Pago" and D(r[2]) <= fim)
                - sum(self.pendente_ate_fim_mes(r) for r in self.div if r[0]))
        dcs = [c for c in (self.div_calc(r) for r in self.div) if c]
        falta = sum(c["M"] for c in dcs); pago = sum(c["N"] for c in dcs)
        itens = self.itens_alerta()
        avencer = [i for i in itens if self.hoje <= i[1] <= self.hoje + timedelta(days=self.alerta)]
        atras = [i for i in itens if i[1] < self.hoje]
        return dict(saldo=saldo, rec=vrec, des=vdes + vpar, parc=vpar, disp=disp, falta=falta, pago=pago,
                    comp=(vdes + vpar) / vrec if vrec > 0 else "—", avencer_qtd=len(avencer),
                    avencer_val=sum(i[2] for i in avencer), atras_qtd=len(atras), atras_val=sum(i[2] for i in atras),
                    lista=[i for i in itens if i[1] <= self.hoje + timedelta(days=self.alerta)][:6])

    def itens_alerta(self):
        """Contas pendentes (despesas + próximas parcelas), ordenadas por data e ordem de linha."""
        it = []
        for k, r in enumerate(self.des):
            if num(r[1]) and r[1] > 0 and isdate(r[2]) and r[4] != "Pago":
                it.append((k, D(r[2]), r[1], r[0], "Despesa"))
        for k, r in enumerate(self.div):
            c = self.div_calc(r)
            if c and c["L"] is not None:
                it.append((10000 + k, c["L"], c["G"] if c["G"] > 0 else c["M"], c["nome"], "Parcela"))
        it.sort(key=lambda t: (t[1], t[0]))
        return [(t[3], t[1], t[2], t[4]) for t in it]

    # ---------- relatórios
    def mes(self, k):
        a = edate(self.ref, k)
        return a, eomonth(a)

    def relatorio_linha(self, k):
        a, b = self.mes(k)
        rec = self.rec_periodo(a, b); des = self.des_periodo(a, b)
        par = sum(self.parcela_mes(r, a) for r in self.div)
        pago = falta = 0
        for r in self.div:
            x = self.dv(r)
            if not x["nome"] or x["J"] is None or x["H"] <= 0:
                continue
            cl = max(0, min(moff(a, x["J"]) + 1, x["I"]))
            pago += x["G"] * cl
            if x["st"] != "Quitada":
                falta += x["G"] * (x["H"] - cl)
        metas = sum(m[3] or 0 for m in self.metas) + sum(ap[2] for ap in self.aportes if num(ap[2]) and isdate(ap[0]) and D(ap[0]) <= b)
        return dict(rec=rec, des=des, par=par, saidas=des + par, saldo=rec - des - par, pago=pago, falta=falta, metas=metas)

    # ---------- metas
    def meta_calc(self, m):
        nome, tipo, alvo, ini, dt_alvo = m
        alvo = alvo if num(alvo) else 0
        acum = (ini or 0) + sum(a[2] for a in self.aportes if a[1] == nome and num(a[2]))
        pct = min(1, max(0, acum / alvo)) if alvo > 0 else 0
        falta = max(0, alvo - acum)
        if isdate(dt_alvo):
            meses = 0 if D(dt_alvo) < self.hoje else max(1, moff(D(dt_alvo), self.hoje))
            por_mes = 0 if falta == 0 else (falta if meses == 0 else falta / meses)
        else:
            meses = por_mes = None
        return dict(acum=acum, pct=pct, falta=falta, meses=meses, por_mes=por_mes)

    # ---------- simulador
    def simulacao(self, extra):
        ds = []
        for idx, r in enumerate(self.div):
            c = self.div_calc(r)
            if c and c["M"] > 0:
                ds.append(dict(i=idx, nome=c["nome"], S=c["M"], r=max(0, c["jur"]) if num(c["jur"]) else 0, p=max(0, c["G"])))
        if not ds:
            return None
        T = sum(x["p"] for x in ds) + max(0, extra)
        snow = sorted(ds, key=lambda x: (x["S"], x["i"]))
        aval = sorted(ds, key=lambda x: (-x["r"], x["S"], x["i"]))
        out = {}
        for nome_m, ordem in (("bn", snow), ("av", aval), ("base", None)):
            E = {x["i"]: x["S"] for x in ds}
            juros = 0.0; tot_hist = []; quit = {x["i"]: 1 for x in ds}
            for t in range(1, 181):
                juros += sum(E[x["i"]] * x["r"] for x in ds)
                A = {x["i"]: E[x["i"]] * (1 + x["r"]) for x in ds}
                Rr = {x["i"]: max(0, A[x["i"]] - x["p"]) for x in ds}
                if ordem is None:
                    E = Rr
                else:
                    Lv = T - sum(A.values()) + sum(Rr.values())
                    acum = 0; novo = {}
                    for x in ordem:
                        ex = min(Rr[x["i"]], max(0, Lv - acum))
                        novo[x["i"]] = Rr[x["i"]] - ex
                        acum += Rr[x["i"]]
                    E = novo
                tot_hist.append(sum(E.values()))
                for x in ds:
                    if E[x["i"]] > 0.005:
                        quit[x["i"]] += 1
            meses = sum(1 for v in tot_hist if v > 0.005) + 1
            out[nome_m] = dict(meses=meses, juros=juros, total=sum(x["S"] for x in ds) + juros,
                               quit=quit,
                               ordem=[x["nome"] for x in ordem] if ordem else None, hist=tot_hist)
        out["T"] = T
        return out
