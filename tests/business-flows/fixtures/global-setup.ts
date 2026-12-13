import { readEnv, assertSafeEnv } from './env';

export default async function globalSetup() {
  const env = readEnv();
  assertSafeEnv(env);
  const health = await fetch(env.apiUrl + '/health').then(r => r.json()).catch(() => null);
  if (health?.status !== 'ready') throw new Error(`e2e API is not ready: ${JSON.stringify(health)}`);
  if (env.webPid !== null) {
    const r = await fetch(env.webUrl + '/api/catalogue?locale=vi');
    if (!r.ok) throw new Error(`Storefront proxy to the e2e API failed: ${r.status}`);
  }
}
