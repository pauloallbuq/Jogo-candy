import { and, count, desc, eq, ilike, or, type SQL } from 'drizzle-orm';
import { randomUUID } from 'node:crypto';
import type { UserRole, UserStatus } from '@tikview/shared';
import { db } from '../../db/client.js';
import { auditLogs, users } from '../../db/schema/index.js';
import { forbidden, notFound } from '../../lib/errors.js';
import { recordActivity } from '../activities/activities.service.js';
import { toMe } from '../users/users.service.js';
import { applyLedgerEntry, reconcileBalance } from '../wallet/ledger.service.js';
import { toTransactionDTO } from '../wallet/wallet.service.js';

export async function listUsers(opts: { q?: string; page: number; pageSize: number; status?: UserStatus }) {
  const conds: SQL[] = [];
  if (opts.q) {
    const term = `%${opts.q.replace(/[%_]/g, '\\$&')}%`;
    conds.push(or(ilike(users.email, term), ilike(users.username, term), ilike(users.displayName, term))!);
  }
  if (opts.status) conds.push(eq(users.status, opts.status));
  const where = conds.length ? and(...conds) : undefined;
  const [rows, [total]] = await Promise.all([
    db.select().from(users).where(where).orderBy(desc(users.createdAt)).limit(opts.pageSize).offset((opts.page - 1) * opts.pageSize),
    db.select({ value: count() }).from(users).where(where),
  ]);
  return { items: rows.map(toMe), total: total?.value ?? 0, page: opts.page, pageSize: opts.pageSize };
}

export async function getUserDetail(userId: string) {
  const u = await db.query.users.findFirst({ where: eq(users.id, userId) });
  if (!u) throw notFound('Usuário não encontrado');
  return { user: toMe(u), ledger: await reconcileBalance(userId) };
}

export async function updateUserAccess(actorId: string, userId: string, patch: { role?: UserRole; status?: UserStatus }) {
  if (actorId === userId) throw forbidden('Você não pode alterar o próprio papel ou status');
  return db.transaction(async (tx) => {
    const [row] = await tx.update(users).set({ ...patch, updatedAt: new Date() }).where(eq(users.id, userId)).returning();
    if (!row) throw notFound('Usuário não encontrado');
    await tx.insert(auditLogs).values({ actorId, action: 'user.update_access', targetType: 'user', targetId: userId, data: patch });
    return toMe(row);
  });
}

/**
 * Ajuste manual de pontos pelo admin. Exige motivo, é registrado no ledger como
 * `admin_adjustment` e na trilha de auditoria. `requestId` (gerado pelo cliente)
 * evita ajustes duplicados por duplo clique ou reenvio.
 */
export async function adjustPoints(actorId: string, userId: string, input: { amount: number; reason: string; requestId?: string }) {
  const requestId = input.requestId ?? randomUUID();
  return db.transaction(async (tx) => {
    const result = await applyLedgerEntry(
      {
        userId,
        amount: input.amount,
        type: 'admin_adjustment',
        idempotencyKey: `admin:${actorId}:${requestId}`,
        description: input.reason,
        referenceType: 'admin',
        referenceId: actorId,
        createdBy: actorId,
      },
      tx,
    );
    if (result.created) {
      await tx.insert(auditLogs).values({
        actorId,
        action: 'points.adjust',
        targetType: 'user',
        targetId: userId,
        data: { amount: input.amount, reason: input.reason, transactionId: result.transaction.id },
      });
      await recordActivity(
        {
          userId,
          kind: 'points_adjusted',
          message: `${input.amount > 0 ? 'Crédito' : 'Débito'} administrativo de ${Math.abs(input.amount)} pontos: ${input.reason}`,
        },
        tx,
      );
    }
    return { transaction: toTransactionDTO(result.transaction), created: result.created };
  });
}

export async function listAuditLogs(limit = 50) {
  return db.select().from(auditLogs).orderBy(desc(auditLogs.createdAt)).limit(limit);
}
