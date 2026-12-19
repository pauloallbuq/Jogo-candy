import { eq, sql } from 'drizzle-orm';
import type { TransactionType } from '@tikview/shared';
import { db, type Tx } from '../../db/client.js';
import { pointTransactions, users } from '../../db/schema/index.js';
import { notFound, unprocessable } from '../../lib/errors.js';

export type PointTransaction = typeof pointTransactions.$inferSelect;

export interface LedgerEntryInput {
  userId: string;
  /** Positivo = crédito, negativo = débito. Nunca zero. */
  amount: number;
  type: TransactionType;
  /**
   * Chave única da operação. Reenvios com a mesma chave NÃO geram nova movimentação:
   * a transação original é devolvida. Ex.: `purchase:pay_123`, `mission:<id>:<user>:2026-12-19`.
   */
  idempotencyKey: string;
  description?: string;
  referenceType?: string;
  referenceId?: string;
  metadata?: Record<string, unknown>;
  createdBy?: string;
}

export interface LedgerResult {
  transaction: PointTransaction;
  /** false quando a chave de idempotência já havia sido processada. */
  created: boolean;
}

/**
 * ÚNICO ponto do sistema autorizado a alterar saldo de pontos.
 *
 * Garantias:
 *  - Atomicidade: movimentação e saldo são gravados na mesma transação.
 *  - Serialização por usuário: `SELECT ... FOR UPDATE` na linha do usuário evita condição de corrida
 *    (dois débitos simultâneos não conseguem deixar o saldo negativo).
 *  - Idempotência: `idempotency_key` único, verificado após a trava.
 *  - Saldo nunca negativo: checado aqui e reforçado por CHECK constraints no banco.
 *
 * Pode receber uma transação externa (`tx`) para compor com outras escritas
 * (ex.: marcar pagamento como creditado na mesma transação).
 */
export async function applyLedgerEntry(input: LedgerEntryInput, tx?: Tx): Promise<LedgerResult> {
  if (!Number.isInteger(input.amount) || input.amount === 0) {
    throw unprocessable('Valor de pontos inválido', 'invalid_amount');
  }
  if (Math.abs(input.amount) > 10_000_000) {
    throw unprocessable('Valor de pontos acima do limite permitido', 'amount_too_large');
  }

  const run = async (t: Tx): Promise<LedgerResult> => {
    const locked = await t.execute<{ points_balance: number }>(
      sql`SELECT points_balance FROM ${users} WHERE ${users.id} = ${input.userId} FOR UPDATE`,
    );
    const row = locked.rows[0];
    if (!row) throw notFound('Usuário não encontrado');

    const existing = await t.query.pointTransactions.findFirst({
      where: eq(pointTransactions.idempotencyKey, input.idempotencyKey),
    });
    if (existing) {
      if (existing.userId !== input.userId || existing.amount !== input.amount || existing.type !== input.type) {
        throw unprocessable('Chave de idempotência reutilizada com dados diferentes', 'idempotency_mismatch');
      }
      return { transaction: existing, created: false };
    }

    const newBalance = row.points_balance + input.amount;
    if (newBalance < 0) throw unprocessable('Saldo de pontos insuficiente', 'insufficient_points');

    const [transaction] = await t
      .insert(pointTransactions)
      .values({
        userId: input.userId,
        amount: input.amount,
        balanceAfter: newBalance,
        type: input.type,
        description: input.description,
        referenceType: input.referenceType,
        referenceId: input.referenceId,
        idempotencyKey: input.idempotencyKey,
        metadata: input.metadata,
        createdBy: input.createdBy,
      })
      .returning();

    await t.update(users).set({ pointsBalance: newBalance, updatedAt: new Date() }).where(eq(users.id, input.userId));
    return { transaction: transaction!, created: true };
  };

  return tx ? run(tx) : db.transaction(run);
}

/**
 * Recalcula o saldo a partir do ledger e compara com o cache em `users.points_balance`.
 * Usado pela auditoria administrativa para detectar inconsistências.
 */
export async function reconcileBalance(userId: string) {
  const result = await db.execute<{ cached: number; computed: number }>(sql`
    SELECT u.points_balance AS cached,
           COALESCE((SELECT SUM(amount) FROM ${pointTransactions} pt WHERE pt.user_id = u.id), 0)::int AS computed
    FROM ${users} u WHERE u.id = ${userId}
  `);
  const row = result.rows[0];
  if (!row) throw notFound('Usuário não encontrado');
  return { cached: row.cached, computed: row.computed, consistent: row.cached === row.computed };
}
