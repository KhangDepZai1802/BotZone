// Time travel for one order, so a test can reach "30 minutes later" or "15 days later" without waiting.
// This is the only place the suite writes SQL. It moves timestamps of an order the test itself created, on the e2e clone
// only; every business change still goes through real commands, and the API's own worker then reacts to the new time.
import { execFileSync } from 'node:child_process';
import { E2E_DATABASE, projectRoot, readEnv } from './env';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function psql(sql: string) {
  if (readEnv().database !== E2E_DATABASE) throw new Error('Time travel is allowed only on ' + E2E_DATABASE);
  return execFileSync('docker', ['compose', 'exec', '-T', 'db', 'psql', '-U', 'postgres', '-d', E2E_DATABASE, '-v', 'ON_ERROR_STOP=1', '-Atc', sql],
    { cwd: projectRoot, encoding: 'utf8', env: { ...process.env, MSYS_NO_PATHCONV: '1' } }).trim();
}

/** Makes a pending order's payment window end a minute ago (the worker then expires it within ~10 s). */
export function expireOrderNow(orderId: string) {
  if (!UUID.test(orderId)) throw new Error('Bad order id');
  const n = psql(`UPDATE orders SET expires_at=now()-interval '1 minute' WHERE id='${orderId}' AND order_status='pending' RETURNING id`);
  if (!n) throw new Error('Order is not pending: ' + orderId);
}

/** Moves the delivery time of a delivered order `days` days back (return window passes; the worker settles points). */
export function deliveredDaysAgo(orderId: string, days: number) {
  if (!UUID.test(orderId) || !Number.isInteger(days) || days < 1 || days > 400) throw new Error('Bad arguments');
  const n = psql(`UPDATE orders SET delivered_at=delivered_at-interval '${days} days' WHERE id='${orderId}' AND delivered_at IS NOT NULL RETURNING id`);
  if (!n) throw new Error('Order is not delivered: ' + orderId);
}
