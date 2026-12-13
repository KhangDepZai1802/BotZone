import { defineConfig } from '@playwright/test';
import { existsSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const here = path.dirname(fileURLToPath(import.meta.url));

// The e2e storefront URL comes from .tmp/e2e/env.json (written by env/start-env.ps1); global setup checks it is safe.
const envFile = path.resolve(here, '..', '..', '.tmp', 'e2e', 'env.json');
const webUrl = existsSync(envFile) ? JSON.parse(readFileSync(envFile, 'utf8').replace(/^﻿/, '')).webUrl : 'http://127.0.0.1:3100';
const out = path.resolve(here, '..', '..', 'test-results', 'business-flows');

export default defineConfig({
  testDir: '.',
  globalSetup: './fixtures/global-setup.ts',
  outputDir: path.join(out, 'artifacts'),
  timeout: 90_000,
  expect: { timeout: 15_000 },
  workers: 3,
  retries: 0,
  reporter: [
    ['list'],
    ['json', { outputFile: path.join(out, 'results.json') }],
    ['html', { outputFolder: path.resolve(here, '..', '..', 'playwright-report', 'business-flows'), open: 'never' }],
  ],
  use: {
    baseURL: webUrl,
    channel: 'msedge',
    headless: true,
    reducedMotion: 'reduce',
    viewport: { width: 1365, height: 900 },
    actionTimeout: 15_000,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'web', testDir: './web', grepInvert: /@mobile-only/ },
    // Tests tagged @mobile also run at 390×844 with touch.
    { name: 'web-mobile', testDir: './web', grep: /@mobile/, use: { viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: false } },
    { name: 'admin-api', testDir: './admin-api' },
    { name: 'cross', testDir: './cross' },
  ],
});
