import { eq, sql } from 'drizzle-orm';
import type { Me, PublicProfile, UpdateProfileInput } from '@tikview/shared';
import { env } from '../../config/env.js';
import { db, type DbOrTx } from '../../db/client.js';
import { activities, users } from '../../db/schema/index.js';
import { conflict, notFound } from '../../lib/errors.js';

type UserRow = typeof users.$inferSelect;

/**
 * Garante que o usuário autenticado no Supabase possua um perfil local.
 * Idempotente e seguro para chamadas concorrentes (ON CONFLICT DO NOTHING).
 */
export async function ensureUser(input: { id: string; email: string; metadata?: Record<string, unknown> }): Promise<UserRow> {
  const email = input.email.toLowerCase();
  const existing = await db.query.users.findFirst({ where: eq(users.id, input.id) });
  if (existing) {
    // Atualiza o "visto por último" no máximo a cada 5 minutos para evitar escrita a cada request.
    if (!existing.lastSeenAt || Date.now() - existing.lastSeenAt.getTime() > 5 * 60_000) {
      await db.update(users).set({ lastSeenAt: new Date() }).where(eq(users.id, existing.id));
    }
    return existing;
  }

  const displayName = typeof input.metadata?.display_name === 'string' ? input.metadata.display_name.slice(0, 60) : null;
  const inserted = await db
    .insert(users)
    .values({
      id: input.id,
      email,
      displayName,
      role: env.adminEmails.has(email) ? 'admin' : 'user',
      lastSeenAt: new Date(),
    })
    .onConflictDoNothing()
    .returning();

  if (inserted[0]) {
    await db.insert(activities).values({ userId: input.id, kind: 'account_created', message: 'Conta criada no Tikview' });
    return inserted[0];
  }
  const row = await db.query.users.findFirst({ where: eq(users.id, input.id) });
  if (!row) throw conflict('E-mail já vinculado a outra conta', 'email_taken');
  return row;
}

export function toPublicProfile(u: UserRow): PublicProfile {
  return {
    id: u.id,
    username: u.username,
    displayName: u.displayName,
    avatarUrl: u.avatarUrl,
    bio: u.bio,
    tiktokHandle: u.tiktokHandle,
    createdAt: u.createdAt.toISOString(),
  };
}

export function toMe(u: UserRow): Me {
  return {
    ...toPublicProfile(u),
    email: u.email,
    role: u.role,
    status: u.status,
    pointsBalance: u.pointsBalance,
    onboarded: Boolean(u.username),
  };
}

export async function getUserById(id: string, conn: DbOrTx = db): Promise<UserRow> {
  const u = await conn.query.users.findFirst({ where: eq(users.id, id) });
  if (!u) throw notFound('Usuário não encontrado');
  return u;
}

export async function updateProfile(userId: string, input: UpdateProfileInput): Promise<UserRow> {
  if (input.username) {
    const taken = await db.query.users.findFirst({
      where: sql`${users.username} = ${input.username} AND ${users.id} <> ${userId}`,
      columns: { id: true },
    });
    if (taken) throw conflict('Este nome de usuário já está em uso', 'username_taken');
  }
  try {
    const [row] = await db
      .update(users)
      .set({ ...input, updatedAt: new Date() })
      .where(eq(users.id, userId))
      .returning();
    if (!row) throw notFound('Usuário não encontrado');
    return row;
  } catch (err) {
    // Corrida entre dois cadastros com o mesmo username: o índice único decide.
    if ((err as { code?: string }).code === '23505') throw conflict('Este nome de usuário já está em uso', 'username_taken');
    throw err;
  }
}

export async function getPublicProfileByUsername(username: string): Promise<PublicProfile> {
  const u = await db.query.users.findFirst({ where: eq(users.username, username.toLowerCase()) });
  if (!u || u.status === 'banned') throw notFound('Perfil não encontrado');
  return toPublicProfile(u);
}

export async function isUsernameAvailable(username: string): Promise<boolean> {
  const u = await db.query.users.findFirst({ where: eq(users.username, username), columns: { id: true } });
  return !u;
}
