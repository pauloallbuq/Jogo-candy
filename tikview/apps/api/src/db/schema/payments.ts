import { index, integer, jsonb, pgTable, text, timestamp, uniqueIndex, uuid, varchar } from 'drizzle-orm/pg-core';
import { paymentStatusEnum } from './enums.js';
import { users } from './users.js';

/**
 * Cobranças no Asaas. Os pontos só são creditados quando o webhook confirma o pagamento;
 * `creditedTransactionId` + idempotência do ledger garantem crédito único.
 */
export const payments = pgTable(
  'payments',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    userId: uuid('user_id').notNull().references(() => users.id, { onDelete: 'restrict' }),
    provider: varchar('provider', { length: 16 }).notNull().default('asaas'),
    providerPaymentId: varchar('provider_payment_id', { length: 64 }),
    packageId: varchar('package_id', { length: 32 }).notNull(),
    points: integer('points').notNull(),
    amountCents: integer('amount_cents').notNull(),
    billingType: varchar('billing_type', { length: 16 }).notNull(),
    status: paymentStatusEnum('status').notNull().default('pending'),
    invoiceUrl: text('invoice_url'),
    pixQrCode: text('pix_qr_code'),
    pixPayload: text('pix_payload'),
    creditedTransactionId: uuid('credited_transaction_id'),
    confirmedAt: timestamp('confirmed_at', { withTimezone: true }),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
    updatedAt: timestamp('updated_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [
    uniqueIndex('payments_provider_payment_uq').on(t.provider, t.providerPaymentId),
    index('payments_user_created_idx').on(t.userId, t.createdAt),
  ],
);

/** Registro de todos os webhooks recebidos (auditoria + deduplicação por evento). */
export const webhookEvents = pgTable(
  'webhook_events',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    provider: varchar('provider', { length: 16 }).notNull(),
    eventId: varchar('event_id', { length: 128 }).notNull(),
    eventType: varchar('event_type', { length: 64 }).notNull(),
    payload: jsonb('payload').notNull(),
    processedAt: timestamp('processed_at', { withTimezone: true }),
    error: text('error'),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [uniqueIndex('webhook_events_provider_event_uq').on(t.provider, t.eventId)],
);
