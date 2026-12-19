/**
 * Regras de negócio compartilhadas entre API e Web.
 * A API é sempre a fonte da verdade: o frontend usa estes valores apenas para exibição.
 */
export const POINTS_PACKAGE = {
  id: 'pack-500',
  points: 500,
  priceCents: 800,
  currency: 'BRL',
  label: '500 pontos',
} as const;

export const USER_ROLES = ['user', 'admin'] as const;
export type UserRole = (typeof USER_ROLES)[number];

export const USER_STATUSES = ['active', 'suspended', 'banned'] as const;
export type UserStatus = (typeof USER_STATUSES)[number];

/** Tipos de movimentação de pontos registrados no livro-razão (ledger). */
export const TRANSACTION_TYPES = [
  'mission_reward',
  'purchase',
  'campaign_spend',
  'campaign_refund',
  'achievement_reward',
  'admin_adjustment',
  'signup_bonus',
] as const;
export type TransactionType = (typeof TRANSACTION_TYPES)[number];

export const TRANSACTION_LABELS: Record<TransactionType, string> = {
  mission_reward: 'Recompensa de missão',
  purchase: 'Compra de pontos',
  campaign_spend: 'Investimento em campanha',
  campaign_refund: 'Reembolso de campanha',
  achievement_reward: 'Conquista desbloqueada',
  admin_adjustment: 'Ajuste administrativo',
  signup_bonus: 'Bônus de cadastro',
};

export const PAYMENT_STATUSES = ['pending', 'confirmed', 'received', 'overdue', 'refunded', 'canceled', 'failed'] as const;
export type PaymentStatus = (typeof PAYMENT_STATUSES)[number];

export const USERNAME_REGEX = /^[a-z0-9_.]{3,24}$/;
