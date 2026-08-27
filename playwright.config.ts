import { defineConfig, devices } from '@playwright/test'

export default defineConfig({
  testDir: './tests/e2e',
  timeout: 30_000,
  fullyParallel: false,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? 'github' : 'list',
  use: { baseURL: 'http://127.0.0.1:4173', trace: 'retain-on-failure', ...devices['Desktop Edge'] },
  webServer: {
    command: 'pnpm --filter @civil-site/web build && pnpm --filter @civil-site/web preview --host 127.0.0.1 --port 4173',
    env: { ...process.env, VITE_AZURE_MAPS_CLIENT_ID: 'maps-client' },
    url: 'http://127.0.0.1:4173/app',
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
})
