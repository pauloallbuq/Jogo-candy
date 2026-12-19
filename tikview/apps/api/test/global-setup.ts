import { execFileSync } from 'node:child_process';
import pg from 'pg';

/** Recria o schema do banco de testes e aplica as migrações reais do projeto. */
export default async function setup() {
  const url = process.env.TEST_DATABASE_URL ?? 'postgres://tikview:tikview@localhost:5432/tikview_test';
  const client = new pg.Client({ connectionString: url });
  await client.connect();
  await client.query('DROP SCHEMA IF EXISTS public CASCADE; DROP SCHEMA IF EXISTS drizzle CASCADE; CREATE SCHEMA public;');
  await client.end();
  execFileSync('npx', ['tsx', 'src/db/migrate.ts'], {
    stdio: 'inherit',
    env: { ...process.env, NODE_ENV: 'test', DATABASE_URL: url, SUPABASE_JWT_SECRET: 'test-secret-only-for-automated-tests-000' },
  });
}
