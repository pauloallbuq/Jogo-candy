import type { RequestHandler } from 'express';
import type { UserRole } from '@tikview/shared';
import { forbidden, unauthorized } from '../lib/errors.js';
import { verifySupabaseToken } from '../lib/supabase-jwt.js';
import { ensureUser } from '../modules/users/users.service.js';
import type { users } from '../db/schema/index.js';

export type AuthUser = typeof users.$inferSelect;

declare global {
  // eslint-disable-next-line @typescript-eslint/no-namespace
  namespace Express {
    interface Request {
      user?: AuthUser;
    }
  }
}

/** Exige um Bearer token válido do Supabase e carrega (ou cria) o perfil local. */
export const requireAuth: RequestHandler = async (req, _res, next) => {
  const header = req.headers.authorization;
  if (!header?.startsWith('Bearer ')) return next(unauthorized());
  try {
    const claims = await verifySupabaseToken(header.slice(7));
    if (!claims.email) throw unauthorized('Token sem e-mail');
    const user = await ensureUser({ id: claims.sub, email: claims.email, metadata: claims.user_metadata });
    if (user.status === 'banned') throw forbidden('Conta banida');
    if (user.status === 'suspended') throw forbidden('Conta suspensa temporariamente');
    req.user = user;
    next();
  } catch (err) {
    next(err);
  }
};

export const requireRole =
  (...roles: UserRole[]): RequestHandler =>
  (req, _res, next) => {
    if (!req.user) return next(unauthorized());
    if (!roles.includes(req.user.role)) return next(forbidden());
    next();
  };

/** Atalho para obter o usuário autenticado dentro de um handler protegido. */
export function currentUser(req: Express.Request): AuthUser {
  if (!req.user) throw unauthorized();
  return req.user;
}
