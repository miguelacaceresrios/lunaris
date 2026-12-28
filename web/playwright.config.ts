import { defineConfig, devices } from '@playwright/test'

// Needs the API and `npm run dev` running; see the "e2e" job in .github/workflows/ci.yml.
export default defineConfig({
  testDir: 'e2e',
  timeout: 90_000,
  forbidOnly: !!process.env.CI,
  reporter: process.env.CI ? 'github' : 'list',
  use: { ...devices['Desktop Chrome'], baseURL: 'http://localhost:5173', locale: 'es-CO', trace: 'retain-on-failure' },
})
