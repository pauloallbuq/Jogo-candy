import request from 'supertest';
import { beforeEach, describe, expect, it } from 'vitest';
import { createApp } from '../src/app.js';
import { makeToken, resetDb } from './helpers.js';

const app = createApp();

describe('Autenticação e perfil', () => {
  beforeEach(resetDb);

  it('health check responde com banco ativo', async () => {
    const res = await request(app).get('/api/v1/health');
    expect(res.status).toBe(200);
    expect(res.body.db).toBe('up');
  });

  it('rejeita requisição sem token', async () => {
    const res = await request(app).get('/api/v1/me');
    expect(res.status).toBe(401);
  });

  it('rejeita token assinado com outro segredo, expirado ou com audience errada', async () => {
    const forged = 'Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.invalid';
    expect((await request(app).get('/api/v1/me').set('Authorization', forged)).status).toBe(401);
    const expired = await makeToken({ expiresIn: '-1m' });
    expect((await request(app).get('/api/v1/me').set('Authorization', expired.auth)).status).toBe(401);
    const wrongAud = await makeToken({ aud: 'anon' });
    expect((await request(app).get('/api/v1/me').set('Authorization', wrongAud.auth)).status).toBe(401);
  });

  it('cria o perfil local no primeiro acesso, sem saldo inicial', async () => {
    const u = await makeToken();
    const res = await request(app).get('/api/v1/me').set('Authorization', u.auth);
    expect(res.status).toBe(200);
    expect(res.body.data).toMatchObject({ id: u.sub, email: u.email, role: 'user', pointsBalance: 0, onboarded: false });
  });

  it('é idempotente em acessos concorrentes', async () => {
    const u = await makeToken();
    const results = await Promise.all(Array.from({ length: 8 }, () => request(app).get('/api/v1/me').set('Authorization', u.auth)));
    expect(results.every((r) => r.status === 200)).toBe(true);
  });

  it('promove a admin os e-mails configurados', async () => {
    const a = await makeToken({ email: 'admin@tikview.test' });
    const res = await request(app).get('/api/v1/me').set('Authorization', a.auth);
    expect(res.body.data.role).toBe('admin');
  });

  it('atualiza o perfil e valida os campos', async () => {
    const u = await makeToken();
    const ok = await request(app)
      .patch('/api/v1/me')
      .set('Authorization', u.auth)
      .send({ username: 'Criador_01', displayName: 'Criador', tiktokHandle: '@criador.01', bio: 'Oi!' });
    expect(ok.status).toBe(200);
    expect(ok.body.data).toMatchObject({ username: 'criador_01', tiktokHandle: 'criador.01', onboarded: true });

    const bad = await request(app).patch('/api/v1/me').set('Authorization', u.auth).send({ username: 'a b' });
    expect(bad.status).toBe(400);

    // Campos protegidos são ignorados (não fazem parte do schema)
    await request(app).patch('/api/v1/me').set('Authorization', u.auth).send({ pointsBalance: 999999, role: 'admin' });
    const me = await request(app).get('/api/v1/me').set('Authorization', u.auth);
    expect(me.body.data.pointsBalance).toBe(0);
    expect(me.body.data.role).toBe('user');
  });

  it('impede username duplicado e informa disponibilidade', async () => {
    const a = await makeToken();
    const b = await makeToken();
    await request(app).patch('/api/v1/me').set('Authorization', a.auth).send({ username: 'unico' });
    const dup = await request(app).patch('/api/v1/me').set('Authorization', b.auth).send({ username: 'unico' });
    expect(dup.status).toBe(409);
    const avail = await request(app).get('/api/v1/usernames/unico/availability').set('Authorization', b.auth);
    expect(avail.body.data.available).toBe(false);
  });

  it('expõe perfil público por username', async () => {
    const a = await makeToken();
    await request(app).patch('/api/v1/me').set('Authorization', a.auth).send({ username: 'publico' });
    const res = await request(app).get('/api/v1/profiles/publico');
    expect(res.status).toBe(200);
    expect(res.body.data.email).toBeUndefined();
    expect((await request(app).get('/api/v1/profiles/naoexiste')).status).toBe(404);
  });
});
