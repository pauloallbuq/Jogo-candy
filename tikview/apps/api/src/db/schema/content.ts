import { sql } from 'drizzle-orm';
import { boolean, check, index, integer, pgTable, text, timestamp, uniqueIndex, uuid, varchar } from 'drizzle-orm/pg-core';
import { adPlacementEnum, campaignStatusEnum, videoStatusEnum } from './enums.js';
import { users } from './users.js';

/** Vídeos do TikTok cadastrados pelos usuários (link + metadados públicos via oEmbed). */
export const videos = pgTable(
  'videos',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    userId: uuid('user_id').notNull().references(() => users.id, { onDelete: 'cascade' }),
    url: text('url').notNull(),
    tiktokVideoId: varchar('tiktok_video_id', { length: 32 }).notNull(),
    authorHandle: varchar('author_handle', { length: 64 }),
    authorName: varchar('author_name', { length: 120 }),
    title: text('title'),
    thumbnailUrl: text('thumbnail_url'),
    status: videoStatusEnum('status').notNull().default('active'),
    viewsCount: integer('views_count').notNull().default(0),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
    updatedAt: timestamp('updated_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [
    uniqueIndex('videos_tiktok_video_id_uq').on(t.tiktokVideoId),
    index('videos_user_idx').on(t.userId),
    index('videos_status_created_idx').on(t.status, t.createdAt),
  ],
);

/** Visualizações registradas dentro do Tikview (uma por usuário por vídeo). */
export const videoViews = pgTable(
  'video_views',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    videoId: uuid('video_id').notNull().references(() => videos.id, { onDelete: 'cascade' }),
    viewerId: uuid('viewer_id').notNull().references(() => users.id, { onDelete: 'cascade' }),
    campaignId: uuid('campaign_id').references(() => campaigns.id, { onDelete: 'set null' }),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [uniqueIndex('video_views_video_viewer_uq').on(t.videoId, t.viewerId)],
);

/**
 * Campanha de descoberta: o criador investe pontos para destacar um vídeo no feed.
 * O orçamento é debitado na criação (ledger) e o saldo não usado é reembolsado ao encerrar.
 */
export const campaigns = pgTable(
  'campaigns',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    userId: uuid('user_id').notNull().references(() => users.id, { onDelete: 'cascade' }),
    videoId: uuid('video_id').notNull().references(() => videos.id, { onDelete: 'cascade' }),
    budgetPoints: integer('budget_points').notNull(),
    spentPoints: integer('spent_points').notNull().default(0),
    costPerView: integer('cost_per_view').notNull().default(1),
    status: campaignStatusEnum('status').notNull().default('active'),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
    endedAt: timestamp('ended_at', { withTimezone: true }),
  },
  (t) => [
    check('campaigns_budget_positive', sql`${t.budgetPoints} > 0`),
    check('campaigns_spent_within_budget', sql`${t.spentPoints} >= 0 AND ${t.spentPoints} <= ${t.budgetPoints}`),
    check('campaigns_cost_positive', sql`${t.costPerView} > 0`),
    index('campaigns_status_idx').on(t.status, t.createdAt),
    index('campaigns_user_idx').on(t.userId),
  ],
);

/** Publicidade (independente das missões e das campanhas de pontos). */
export const ads = pgTable(
  'ads',
  {
    id: uuid('id').primaryKey().defaultRandom(),
    title: varchar('title', { length: 120 }).notNull(),
    body: text('body'),
    imageUrl: text('image_url'),
    targetUrl: text('target_url').notNull(),
    advertiser: varchar('advertiser', { length: 120 }),
    placement: adPlacementEnum('placement').notNull().default('feed'),
    active: boolean('active').notNull().default(true),
    startsAt: timestamp('starts_at', { withTimezone: true }),
    endsAt: timestamp('ends_at', { withTimezone: true }),
    impressions: integer('impressions').notNull().default(0),
    clicks: integer('clicks').notNull().default(0),
    createdAt: timestamp('created_at', { withTimezone: true }).notNull().defaultNow(),
  },
  (t) => [index('ads_active_placement_idx').on(t.active, t.placement)],
);
