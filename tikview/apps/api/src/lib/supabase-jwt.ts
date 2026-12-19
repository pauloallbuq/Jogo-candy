import { createRemoteJWKSet, jwtVerify, type JWTPayload } from 'jose';
import { env } from '../config/env.js';
import { unauthorized } from './errors.js';

export interface SupabaseClaims extends JWTPayload {
  sub: string;
  email?: string;
  role?: string;
  user_metadata?: Record<string, unknown>;
}

const issuer = env.SUPABASE_URL ? `${env.SUPABASE_URL.replace(/\/$/, '')}/auth/v1` : undefined;
const hsSecret = env.SUPABASE_JWT_SECRET ? new TextEncoder().encode(env.SUPABASE_JWT_SECRET) : undefined;
const jwks = !hsSecret && issuer ? createRemoteJWKSet(new URL(`${issuer}/.well-known/jwks.json`)) : undefined;

/**
 * Valida o access token emitido pelo Supabase Auth.
 * - Com SUPABASE_JWT_SECRET: verificação HS256 (projetos com segredo legado).
 * - Sem ele: verificação via JWKS público do projeto (chaves assimétricas).
 */
export async function verifySupabaseToken(token: string): Promise<SupabaseClaims> {
  try {
    const options = { audience: 'authenticated', ...(issuer ? { issuer } : {}) };
    const { payload } = hsSecret
      ? await jwtVerify(token, hsSecret, { ...options, algorithms: ['HS256'] })
      : await jwtVerify(token, jwks!, options);
    if (!payload.sub) throw new Error('sub ausente');
    return payload as SupabaseClaims;
  } catch {
    throw unauthorized('Sessão inválida ou expirada');
  }
}
