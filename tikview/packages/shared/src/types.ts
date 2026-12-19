import type { TransactionType, UserRole, UserStatus } from './constants.js';

export interface PublicProfile {
  id: string;
  username: string | null;
  displayName: string | null;
  avatarUrl: string | null;
  bio: string | null;
  tiktokHandle: string | null;
  createdAt: string;
}

export interface Me extends PublicProfile {
  email: string;
  role: UserRole;
  status: UserStatus;
  pointsBalance: number;
  onboarded: boolean;
}

export interface PointTransactionDTO {
  id: string;
  amount: number;
  balanceAfter: number;
  type: TransactionType;
  description: string | null;
  createdAt: string;
}

export interface ApiErrorBody {
  error: { code: string; message: string; details?: unknown };
}
