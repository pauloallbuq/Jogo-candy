import { z } from 'zod';

const emptyToUndefined = (v: unknown) => (typeof v === 'string' && v.trim() === '' ? undefined : v);

const envSchema = z
  .object({
    NODE_ENV: z.enum(['development', 'test', 'production']).default('development'),
    PORT: z.coerce.number().int().default(3333),
    CORS_ORIGINS: z.string().default('http://localhost:5173'),
    DATABASE_URL: z.string().url(),
    SUPABASE_URL: z.preprocess(emptyToUndefined, z.string().url().optional()),
    SUPABASE_JWT_SECRET: z.preprocess(emptyToUndefined, z.string().min(16).optional()),
    ASAAS_API_URL: z.string().url().default('https://api-sandbox.asaas.com/v3'),
    ASAAS_API_KEY: z.preprocess(emptyToUndefined, z.string().optional()),
    ASAAS_WEBHOOK_TOKEN: z.preprocess(emptyToUndefined, z.string().min(16).optional()),
    ADMIN_EMAILS: z.string().default(''),
  })
  .refine((e) => e.SUPABASE_URL || e.SUPABASE_JWT_SECRET, {
    message: 'Defina SUPABASE_URL (JWKS) ou SUPABASE_JWT_SECRET para validar a autenticação',
  });

const parsed = envSchema.safeParse(process.env);
if (!parsed.success) {
  console.error('❌ Variáveis de ambiente inválidas:', z.treeifyError(parsed.error));
  process.exit(1);
}

export const env = {
  ...parsed.data,
  corsOrigins: parsed.data.CORS_ORIGINS.split(',').map((s) => s.trim()).filter(Boolean),
  adminEmails: new Set(
    parsed.data.ADMIN_EMAILS.split(',').map((s) => s.trim().toLowerCase()).filter(Boolean),
  ),
};
export type Env = typeof env;
