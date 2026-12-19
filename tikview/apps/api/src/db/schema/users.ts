import { sql } from 'drizzle-orm';
import { check, index, integer, pgTable, text, timestamp, uuid, varchar } from 'drizzle-orm/pg-core';
import { userRoleEnum, userStatusEnum } from './enums.js';

/**
 * Perfil do usuário. O `id` é o mesmo UUID do usuário no Supabase Auth (claim `sub`).
 * `pointsBalance` é um cache do livro-razão, atualizado SOMENTE dentro de transações
 * do serviço de ledger, com trava de linha (SELECT ... FOR UPDATE).
 */
export const users = pgTable(
  'users',
  {
    id: uuid('id').primaryKey(),
    email: varchar('email', { length: 320 }).notNull().unique(),
    username: varchar('username', { length: 24 }).unique(),
    displayName: varchar('display_name', { length: 60 }),
    avatarUrl: text('avatar_url'),
    bio: varchar('bio', { length: 280 }),
    tiktokHandle: varchar('tiktok_handle', { length: 24 }),
    role: userRoleEnum('role').notNull().default('user'),
    status: userStatusEnum('status').notNull().default('active'),
    pointsBalance: integer('points_balance').notNull().default(0),
    asaasCustomerId: varchar('asaas_customer_id', { length: 64 }),
    lastSeenAt: timestamp('last_seen_at', { withTimezone: true }),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
    updatedAt: timestamp('updated_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [
    check('users_points_balance_non_negative', sql`${t.pointsBalance} >= 0`),
    index('users_points_balance_idx').on(t.pointsBalance),
  ],
);
