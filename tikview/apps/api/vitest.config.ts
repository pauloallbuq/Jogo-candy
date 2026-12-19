import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    include: ['test/**/*.test.ts'],
    globalSetup: ['test/global-setup.ts'],
    fileParallelism: false,
    testTimeout: 20_000,
    env: {
      NODE_ENV: 'test',
      DATABASE_URL: process.env.TEST_DATABASE_URL ?? 'postgres://tikview:tikview@localhost:5432/tikview_test',
      SUPABASE_URL: 'https://test-project.supabase.co',
      SUPABASE_JWT_SECRET: 'test-secret-only-for-automated-tests-000',
      ASAAS_WEBHOOK_TOKEN: 'test-webhook-token-000000',
      ADMIN_EMAILS: 'admin@tikview.test',
    },
  },
});
