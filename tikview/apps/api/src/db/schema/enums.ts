import { pgEnum } from 'drizzle-orm/pg-core';
import { PAYMENT_STATUSES, TRANSACTION_TYPES, USER_ROLES, USER_STATUSES } from '@tikview/shared';

export const userRoleEnum = pgEnum('user_role', USER_ROLES);
export const userStatusEnum = pgEnum('user_status', USER_STATUSES);
export const transactionTypeEnum = pgEnum('transaction_type', TRANSACTION_TYPES);
export const paymentStatusEnum = pgEnum('payment_status', PAYMENT_STATUSES);
export const videoStatusEnum = pgEnum('video_status', ['active', 'hidden', 'removed']);
export const missionTypeEnum = pgEnum('mission_type', ['daily_login', 'watch_video', 'submit_video', 'complete_profile', 'custom']);
export const missionRecurrenceEnum = pgEnum('mission_recurrence', ['once', 'daily', 'weekly']);
export const campaignStatusEnum = pgEnum('campaign_status', ['active', 'paused', 'completed', 'canceled']);
export const adPlacementEnum = pgEnum('ad_placement', ['feed', 'dashboard', 'sidebar', 'banner']);
