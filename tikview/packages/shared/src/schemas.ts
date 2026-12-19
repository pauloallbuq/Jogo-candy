import { z } from 'zod';
import { USERNAME_REGEX } from './constants.js';

export const usernameSchema = z
  .string()
  .trim()
  .toLowerCase()
  .regex(USERNAME_REGEX, 'Use 3 a 24 caracteres: letras minúsculas, números, "_" ou "."');

export const tiktokHandleSchema = z
  .string()
  .trim()
  .transform((v) => v.replace(/^@/, ''))
  .pipe(z.string().regex(/^[A-Za-z0-9_.]{2,24}$/, 'Usuário do TikTok inválido'));

export const updateProfileSchema = z.object({
  username: usernameSchema.optional(),
  displayName: z.string().trim().min(1).max(60).optional(),
  bio: z.string().trim().max(280).optional(),
  tiktokHandle: tiktokHandleSchema.nullable().optional(),
  avatarUrl: z.string().trim().url().max(500).nullable().optional(),
});
export type UpdateProfileInput = z.infer<typeof updateProfileSchema>;

export const paginationSchema = z.object({
  limit: z.coerce.number().int().min(1).max(100).default(20),
  cursor: z.string().optional(),
});
