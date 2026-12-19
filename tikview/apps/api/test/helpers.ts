import { SignJWT } from 'jose';
import { randomUUID } from 'node:crypto';
import { sql } from 'drizzle-orm';
import { db } from '../src/db/client.js';

const secret = new TextEncoder().encode(process.env.SUPABASE_JWT_SECRET!);

/** Emite um token no mesmo formato do Supabase Auth (apenas para testes automatizados). */
export async function makeToken(opts: { sub?: string; email?: string; expiresIn?: string; aud?: string } = {}) {
  const sub = opts.sub ?? randomUUID();
  const email = opts.email ?? `user-${sub.slice(0, 8)}@tikview.test`;
  const token = await new SignJWT({ email, role: 'authenticated' })
    .setProtectedHeader({ alg: 'HS256' })
    .setSubject(sub)
    .setAudience(opts.aud ?? 'authenticated')
    .setIssuer('https://test-project.supabase.co/auth/v1')
    .setIssuedAt()
    .setExpirationTime(opts.expiresIn ?? '1h')
    .sign(secret);
  return { token, sub, email, auth: `Bearer ${token}` };
}

export async function resetDb() {
  await db.execute(sql`TRUNCATE users, point_transactions, activities, audit_logs, videos, video_views, campaigns,
    missions, mission_completions, achievements, user_achievements, payments, webhook_events, ads RESTART IDENTITY CASCADE`);
}
