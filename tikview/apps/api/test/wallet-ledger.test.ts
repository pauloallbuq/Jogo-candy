import request from 'supertest';
import { randomUUID } from 'node:crypto';
import { beforeEach, describe, expect, it } from 'vitest';
import { createApp } from '../src/app.js';
import { applyLedgerEntry, reconcileBalance } from '../src/modules/wallet/ledger.service.js';
import { makeToken, resetDb } from './helpers.js';

const app = createApp();

async function createUser(email?: string) {
  const u = await makeToken(email ? { email } : {});
  await request(app).get('/api/v1/me').set('Authorization', u.auth);
  return u;
}

describe('Ledger de pontos', () => {
  beforeEach(resetDb);

  it('credita, debita e mantém o saldo consistente com o histórico', async () => {
    const u = await createUser();
    await applyLedgerEntry({ userId: u.sub, amount: 100, type: 'mission_reward', idempotencyKey: `t:${randomUUID()}` });
    await applyLedgerEntry({ userId: u.sub, amount: -30, type: 'campaign_spend', idempotencyKey: `t:${randomUUID()}` });
    const w = await request(app).get('/api/v1/wallet').set('Authorization', u.auth);
    expect(w.body.data).toMatchObject({ balance: 70, totalEarned: 100, totalSpent: 30, transactionsCount: 2 });
    expect((await reconcileBalance(u.sub)).consistent).toBe(true);
  });

  it('não permite saldo negativo', async () => {
    const u = await createUser();
    await expect(
      applyLedgerEntry({ userId: u.sub, amount: -1, type: 'campaign_spend', idempotencyKey: `t:${randomUUID()}` }),
    ).rejects.toMatchObject({ code: 'insufficient_points' });
  });

  it('é idempotente: mesma chave não credita duas vezes, nem em paralelo', async () => {
    const u = await createUser();
    const key = `purchase:pay_${randomUUID()}`;
    const results = await Promise.all(
      Array.from({ length: 10 }, () => applyLedgerEntry({ userId: u.sub, amount: 500, type: 'purchase', idempotencyKey: key })),
    );
    expect(results.filter((r) => r.created)).toHaveLength(1);
    const w = await request(app).get('/api/v1/wallet').set('Authorization', u.auth);
    expect(w.body.data.balance).toBe(500);
  });

  it('rejeita reutilização da chave com valores diferentes', async () => {
    const u = await createUser();
    const key = `k:${randomUUID()}`;
    await applyLedgerEntry({ userId: u.sub, amount: 10, type: 'mission_reward', idempotencyKey: key });
    await expect(applyLedgerEntry({ userId: u.sub, amount: 99, type: 'mission_reward', idempotencyKey: key })).rejects.toMatchObject({
      code: 'idempotency_mismatch',
    });
  });

  it('débitos concorrentes não ultrapassam o saldo', async () => {
    const u = await createUser();
    await applyLedgerEntry({ userId: u.sub, amount: 50, type: 'purchase', idempotencyKey: `t:${randomUUID()}` });
    const attempts = await Promise.allSettled(
      Array.from({ length: 10 }, () =>
        applyLedgerEntry({ userId: u.sub, amount: -10, type: 'campaign_spend', idempotencyKey: `t:${randomUUID()}` }),
      ),
    );
    expect(attempts.filter((a) => a.status === 'fulfilled')).toHaveLength(5);
    const rec = await reconcileBalance(u.sub);
    expect(rec).toMatchObject({ cached: 0, computed: 0, consistent: true });
  });

  it('pagina o histórico de transações com cursor', async () => {
    const u = await createUser();
    for (let i = 1; i <= 7; i++) {
      await applyLedgerEntry({ userId: u.sub, amount: i, type: 'mission_reward', idempotencyKey: `t:${randomUUID()}` });
    }
    const p1 = await request(app).get('/api/v1/wallet/transactions?limit=5').set('Authorization', u.auth);
    expect(p1.body.data.items).toHaveLength(5);
    expect(p1.body.data.items[0].amount).toBe(7);
    const p2 = await request(app)
      .get(`/api/v1/wallet/transactions?limit=5&cursor=${p1.body.data.nextCursor}`)
      .set('Authorization', u.auth);
    expect(p2.body.data.items.map((t: { amount: number }) => t.amount)).toEqual([2, 1]);
    expect(p2.body.data.nextCursor).toBeNull();
  });

  it('não expõe transações de outro usuário', async () => {
    const a = await createUser();
    const b = await createUser();
    await applyLedgerEntry({ userId: a.sub, amount: 10, type: 'mission_reward', idempotencyKey: `t:${randomUUID()}` });
    const res = await request(app).get('/api/v1/wallet/transactions').set('Authorization', b.auth);
    expect(res.body.data.items).toHaveLength(0);
  });

  it('dashboard retorna saldo, transações e atividades reais', async () => {
    const u = await createUser();
    await applyLedgerEntry({ userId: u.sub, amount: 20, type: 'mission_reward', idempotencyKey: `t:${randomUUID()}` });
    const res = await request(app).get('/api/v1/dashboard').set('Authorization', u.auth);
    expect(res.status).toBe(200);
    expect(res.body.data.wallet.balance).toBe(20);
    expect(res.body.data.recentTransactions).toHaveLength(1);
    expect(res.body.data.activities[0].kind).toBe('account_created');
  });
});

describe('Admin', () => {
  beforeEach(resetDb);

  it('bloqueia usuários comuns', async () => {
    const u = await createUser();
    expect((await request(app).get('/api/v1/admin/users').set('Authorization', u.auth)).status).toBe(403);
  });

  it('ajusta pontos com auditoria e sem duplicar no reenvio', async () => {
    const admin = await createUser('admin@tikview.test');
    const u = await createUser();
    const requestId = randomUUID();
    const body = { amount: 250, reason: 'Correção de saldo', requestId };
    const r1 = await request(app).post(`/api/v1/admin/users/${u.sub}/points`).set('Authorization', admin.auth).send(body);
    const r2 = await request(app).post(`/api/v1/admin/users/${u.sub}/points`).set('Authorization', admin.auth).send(body);
    expect(r1.status).toBe(201);
    expect(r2.status).toBe(200);
    expect(r2.body.data.created).toBe(false);
    const detail = await request(app).get(`/api/v1/admin/users/${u.sub}`).set('Authorization', admin.auth);
    expect(detail.body.data.user.pointsBalance).toBe(250);
    expect(detail.body.data.ledger.consistent).toBe(true);
    const logs = await request(app).get('/api/v1/admin/audit-logs').set('Authorization', admin.auth);
    expect(logs.body.data.filter((l: { action: string }) => l.action === 'points.adjust')).toHaveLength(1);
  });

  it('suspende usuário, que passa a ser bloqueado na API', async () => {
    const admin = await createUser('admin@tikview.test');
    const u = await createUser();
    const r = await request(app).patch(`/api/v1/admin/users/${u.sub}`).set('Authorization', admin.auth).send({ status: 'banned' });
    expect(r.status).toBe(200);
    expect((await request(app).get('/api/v1/me').set('Authorization', u.auth)).status).toBe(403);
  });

  it('busca usuários por e-mail', async () => {
    const admin = await createUser('admin@tikview.test');
    await createUser('procura-me@tikview.test');
    const res = await request(app).get('/api/v1/admin/users?q=procura').set('Authorization', admin.auth);
    expect(res.body.data.total).toBe(1);
  });
});
