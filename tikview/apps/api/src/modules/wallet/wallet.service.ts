import { and, desc, eq, lt, or, sql } from 'drizzle-orm';
import { type PointTransactionDTO, type TransactionType } from '@tikview/shared';
import { db } from '../../db/client.js';
import { pointTransactions } from '../../db/schema/index.js';
import { badRequest } from '../../lib/errors.js';
import type { PointTransaction } from './ledger.service.js';

export function toTransactionDTO(t: PointTransaction): PointTransactionDTO {
  return {
    id: t.id,
    amount: t.amount,
    balanceAfter: t.balanceAfter,
    type: t.type,
    description: t.description,
    createdAt: t.createdAt.toISOString(),
  };
}

/** Cursor opaco: base64url de "<createdAt ISO>|<id>" — paginação estável por (created_at, id). */
function decodeCursor(cursor: string) {
  try {
    const [iso, id] = Buffer.from(cursor, 'base64url').toString('utf8').split('|');
    const date = new Date(iso ?? '');
    if (!id || Number.isNaN(date.getTime())) throw new Error();
    return { date, id };
  } catch {
    throw badRequest('Cursor inválido');
  }
}
const encodeCursor = (t: PointTransaction) => Buffer.from(`${t.createdAt.toISOString()}|${t.id}`).toString('base64url');

export async function listTransactions(userId: string, opts: { limit: number; cursor?: string; type?: TransactionType }) {
  const conds = [eq(pointTransactions.userId, userId)];
  if (opts.type) conds.push(eq(pointTransactions.type, opts.type));
  if (opts.cursor) {
    const c = decodeCursor(opts.cursor);
    conds.push(
      or(
        lt(pointTransactions.createdAt, c.date),
        and(eq(pointTransactions.createdAt, c.date), lt(pointTransactions.id, c.id)),
      )!,
    );
  }
  const rows = await db
    .select()
    .from(pointTransactions)
    .where(and(...conds))
    .orderBy(desc(pointTransactions.createdAt), desc(pointTransactions.id))
    .limit(opts.limit + 1);
  const hasMore = rows.length > opts.limit;
  const page = rows.slice(0, opts.limit);
  return {
    items: page.map(toTransactionDTO),
    nextCursor: hasMore && page.length ? encodeCursor(page[page.length - 1]!) : null,
  };
}

export async function getWalletSummary(userId: string) {
  const result = await db.execute<{ earned: number; spent: number; count: number }>(sql`
    SELECT COALESCE(SUM(amount) FILTER (WHERE amount > 0), 0)::int AS earned,
           COALESCE(-SUM(amount) FILTER (WHERE amount < 0), 0)::int AS spent,
           COUNT(*)::int AS count
    FROM ${pointTransactions} WHERE user_id = ${userId}
  `);
  return result.rows[0] ?? { earned: 0, spent: 0, count: 0 };
}
