import { sql } from 'drizzle-orm';
import { check, index, integer, jsonb, pgTable, text, timestamp, uuid, varchar } from 'drizzle-orm/pg-core';
import { transactionTypeEnum } from './enums.js';
import { users } from './users.js';

/**
 * Livro-razão imutável de pontos. Cada linha é uma movimentação (crédito > 0, débito < 0).
 * `idempotencyKey` é único: impede créditos/débitos duplicados (ex.: webhook reenviado,
 * missão concluída duas vezes, duplo clique).
 */
export const pointTransactions = pgTable(
  'point_transactions',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    userId: uuid('user_id').notNull().references(() => users.id, { onDelete: 'restrict' }),
    amount: integer('amount').notNull(),
    balanceAfter: integer('balance_after').notNull(),
    type: transactionTypeEnum('type').notNull(),
    description: text('description'),
    referenceType: varchar('reference_type', { length: 32 }),
    referenceId: varchar('reference_id', { length: 64 }),
    idempotencyKey: varchar('idempotency_key', { length: 160 }).notNull().unique(),
    metadata: jsonb('metadata').$type<Record<string, unknown>>(),
    createdBy: uuid('created_by').references(() => users.id),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [
    check('point_transactions_amount_non_zero', sql`${t.amount} <> 0`),
    check('point_transactions_balance_non_negative', sql`${t.balanceAfter} >= 0`),
    index('point_transactions_user_created_idx').on(t.userId, t.createdAt),
    index('point_transactions_reference_idx').on(t.referenceType, t.referenceId),
  ],
);
