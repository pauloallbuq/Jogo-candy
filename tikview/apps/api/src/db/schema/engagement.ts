import { sql } from 'drizzle-orm';
import { boolean, check, index, integer, jsonb, pgTable, text, timestamp, uniqueIndex, uuid, varchar } from 'drizzle-orm/pg-core';
import { missionRecurrenceEnum, missionTypeEnum } from './enums.js';
import { users } from './users.js';

/** Missões gratuitas configuradas pelo admin. */
export const missions = pgTable(
  'missions',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    slug: varchar('slug', { length: 64 }).notNull().unique(),
    title: varchar('title', { length: 120 }).notNull(),
    description: text('description'),
    type: missionTypeEnum('type').notNull(),
    recurrence: missionRecurrenceEnum('recurrence').notNull().default('daily'),
    rewardPoints: integer('reward_points').notNull(),
    /** Quantidade de ações necessárias (ex.: assistir 5 vídeos). */
    target: integer('target').notNull().default(1),
    active: boolean('active').notNull().default(true),
    sortOrder: integer('sort_order').notNull().default(0),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
    updatedAt: timestamp('updated_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [
    check('missions_reward_positive', sql`${t.rewardPoints} > 0`),
    check('missions_target_positive', sql`${t.target} > 0`),
  ],
);

/**
 * Conclusão de missão por período (`periodKey`: 'once', '2026-12-19', '2026-W51').
 * O índice único impede resgatar a mesma missão duas vezes no mesmo período.
 */
export const missionCompletions = pgTable(
  'mission_completions',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    userId: uuid('user_id').notNull().references(() => users.id, { onDelete: 'cascade' }),
    missionId: uuid('mission_id').notNull().references(() => missions.id, { onDelete: 'cascade' }),
    periodKey: varchar('period_key', { length: 16 }).notNull(),
    rewardPoints: integer('reward_points').notNull(),
    transactionId: uuid('transaction_id'),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [uniqueIndex('mission_completions_uq').on(t.userId, t.missionId, t.periodKey)],
);

/** Conquistas (badges) e as desbloqueadas por usuário. */
export const achievements = pgTable('achievements', {
  id: uuid('id').primaryKey().defaultRandom(),
  slug: varchar('slug', { length: 64 }).notNull().unique(),
  title: varchar('title', { length: 120 }).notNull(),
  description: text('description'),
  icon: varchar('icon', { length: 32 }),
  /** Regra avaliada no backend, ex.: { metric: 'missions_completed', gte: 10 } */
  criteria: jsonb('criteria').$type<{ metric: string; gte: number }>().notNull(),
  rewardPoints: integer('reward_points').notNull().default(0),
  active: boolean('active').notNull().default(true),
  createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
});

export const userAchievements = pgTable(
  'user_achievements',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    userId: uuid('user_id').notNull().references(() => users.id, { onDelete: 'cascade' }),
    achievementId: uuid('achievement_id').notNull().references(() => achievements.id, { onDelete: 'cascade' }),
    unlockedAt: timestamp('unlocked_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [uniqueIndex('user_achievements_uq').on(t.userId, t.achievementId)],
);

/** Feed de atividades do usuário (exibido no dashboard). */
export const activities = pgTable(
  'activities',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    userId: uuid('user_id').notNull().references(() => users.id, { onDelete: 'cascade' }),
    kind: varchar('kind', { length: 40 }).notNull(),
    message: text('message').notNull(),
    metadata: jsonb('metadata').$type<Record<string, unknown>>(),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [index('activities_user_created_idx').on(t.userId, t.createdAt)],
);
