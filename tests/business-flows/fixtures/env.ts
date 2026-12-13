// Reads the e2e runtime description written by env/start-env.ps1 and refuses anything else.
import { readFileSync, existsSync } from 'node:fs';
import { execSync } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const here = path.dirname(fileURLToPath(import.meta.url));

export const projectRoot = path.resolve(here, '..', '..', '..');
export const E2E_DATABASE = 'botzone_baseline_test_e2e';
const envFile = path.join(projectRoot, '.tmp', 'e2e', 'env.json');

export type E2eEnv = {
  database: string; apiUrl: string; apiPid: number; apiInfrastructureSha: string;
  webUrl: string; webPid: number | null; mailpitUrl: string; startedAt: string;
};

export function readEnv(): E2eEnv {
  if (!existsSync(envFile)) throw new Error('No e2e environment. Run tests/business-flows/env/reset-clone.ps1 then start-env.ps1.');
  const raw = readFileSync(envFile, 'utf8').replace(/^﻿/, '');
  return JSON.parse(raw) as E2eEnv;
}

function listener(port: number): number | null {
  const out = execSync('netstat -ano -p TCP', { encoding: 'utf8' });
  const m = out.split(/\r?\n/).map(l => l.trim().split(/\s+/)).find(p => p[0] === 'TCP' && p[1] === `127.0.0.1:${port}` && p[3] === 'LISTENING');
  return m ? Number(m[4]) : null;
}

/** Throws unless the API and storefront under test are the ones start-env.ps1 launched on the e2e clone. */
export function assertSafeEnv(env: E2eEnv) {
  if (env.database !== E2E_DATABASE) throw new Error(`Refusing to run: database is ${env.database}, expected ${E2E_DATABASE}.`);
  for (const [name, url] of [['API', env.apiUrl], ['web', env.webUrl]] as const) {
    const u = new URL(url);
    if (!['127.0.0.1', 'localhost'].includes(u.hostname)) throw new Error(`${name} must be loopback: ${url}`);
    if (['5080', '3000'].includes(u.port)) throw new Error(`Refusing to run against ${name} ${url}: that is the regular local service, not the e2e one.`);
  }
  const apiPort = Number(new URL(env.apiUrl).port);
  if (listener(apiPort) !== env.apiPid) throw new Error(`Port ${apiPort} is not held by the e2e API (PID ${env.apiPid}). Restart with env/start-env.ps1.`);
  if (env.webPid !== null) {
    const webPort = Number(new URL(env.webUrl).port);
    if (listener(webPort) !== env.webPid) throw new Error(`Port ${webPort} is not held by the e2e storefront (PID ${env.webPid}).`);
  }
}

export const staffPassword = process.env.BOTZONE_SMOKE_PASSWORD ?? 'BotZoneDemo!2026';
