// Cloudflare Pages: precisa do banco D1 ligado como DB e do segredo SENHA.
const json = (data, status = 200, headers = {}) =>
  Response.json(data, { status, headers: { 'Cache-Control': 'no-store', ...headers } });
const enc = new TextEncoder();
const MAX = 10, JANELA = 15 * 60 * 1000;

async function hmac(key, text) {
  const k = await crypto.subtle.importKey('raw', enc.encode(key), { name: 'HMAC', hash: 'SHA-256' }, false, ['sign']);
  const b = await crypto.subtle.sign('HMAC', k, enc.encode(text));
  return [...new Uint8Array(b)].map(x => x.toString(16).padStart(2, '0')).join('');
}
// Compara os HMACs, para o tempo de resposta não revelar nada da senha.
const same = async (key, a, b) => (await hmac(key, a)) === (await hmac(key, b));

function validDate(s) {
  if (typeof s !== 'string' || !/^\d{4}-\d\d-\d\d$/.test(s)) return false;
  const d = new Date(s + 'T00:00:00Z');
  return !isNaN(d) && d.toISOString().slice(0, 10) === s;
}

async function api(req, env, path) {
  if (!env.DB) return json({ erro: 'Falta ligar o banco D1 com o nome DB no Cloudflare.' }, 500);
  if (!env.SENHA) return json({ erro: 'Falta criar o segredo SENHA no Cloudflare.' }, 500);
  await env.DB.batch([
    env.DB.prepare('CREATE TABLE IF NOT EXISTS parcelas (n INTEGER PRIMARY KEY, pago INTEGER NOT NULL, em TEXT NOT NULL)'),
    env.DB.prepare('CREATE TABLE IF NOT EXISTS tentativas (ip TEXT PRIMARY KEY, erros INTEGER NOT NULL, desde INTEGER NOT NULL)'),
  ]);
  const token = await hmac(env.SENHA, 'sessao-pagamento-casa');

  if (path === '/api/entrar' && req.method === 'POST') {
    const ip = req.headers.get('CF-Connecting-IP') || 'local', now = Date.now();
    await env.DB.prepare('DELETE FROM tentativas WHERE desde < ?').bind(now - JANELA).run();
    // Conta antes de conferir, para pedidos simultâneos não furarem o limite.
    const t = await env.DB.prepare('INSERT INTO tentativas (ip, erros, desde) VALUES (?, 1, ?) ON CONFLICT(ip) DO UPDATE SET erros = erros + 1 RETURNING erros').bind(ip, now).first();
    if (t.erros > MAX) return json({ erro: 'Muitas tentativas. Espere 15 minutos.' }, 429);
    const body = await req.json().catch(() => null);
    if (typeof body?.senha !== 'string' || !(await same(env.SENHA, body.senha, env.SENHA))) return json({ erro: 'Senha errada.' }, 403);
    await env.DB.prepare('DELETE FROM tentativas WHERE ip = ?').bind(ip).run();
    return json({ ok: true }, 200, { 'Set-Cookie': `sessao=${token}; Path=/; Max-Age=34560000; HttpOnly; Secure; SameSite=Strict` });
  }

  const cookie = (req.headers.get('Cookie') || '').match(/(?:^|;\s*)sessao=([0-9a-f]{64})/)?.[1] || '';
  if (!(await same(env.SENHA, cookie, token))) return json({ erro: 'Entre com a senha.' }, 401);

  if (path === '/api/parcelas' && req.method === 'GET') {
    const { results } = await env.DB.prepare('SELECT n, pago, em FROM parcelas').all();
    return json(results.map(r => ({ n: r.n, pago: !!r.pago, em: r.em })));
  }
  const n = Number(path.match(/^\/api\/parcelas\/(\d{1,2})$/)?.[1]);
  if (n >= 1 && n <= 35 && req.method === 'PUT') {
    const b = await req.json().catch(() => null);
    if (typeof b?.pago !== 'boolean' || (b.pago && !validDate(b.em))) return json({ erro: 'Dados inválidos.' }, 400);
    await env.DB.prepare('INSERT INTO parcelas (n, pago, em) VALUES (?, ?, ?) ON CONFLICT(n) DO UPDATE SET pago = excluded.pago, em = excluded.em')
      .bind(n, b.pago ? 1 : 0, b.pago ? b.em : '').run();
    return json({ ok: true });
  }
  return json({ erro: 'Não encontrado.' }, 404);
}

export default {
  async fetch(req, env) {
    const path = new URL(req.url).pathname;
    if (!path.startsWith('/api/')) return env.ASSETS.fetch(req);
    try { return await api(req, env, path); }
    catch (e) { console.error(e); return json({ erro: 'Erro no banco de dados. Tente de novo.' }, 500); }
  },
};
