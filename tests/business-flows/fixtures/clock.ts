// Time travel for one order, so a test can reach "30 minutes later" or "15 days later" without waiting.
// This is the only place the suite writes SQL. It moves timestamps of an order the test itself created, on the e2e clone
// only; every business change still goes through real commands, and the API's own worker then reacts to the new time.
import { execFileSync } from 'node:child_process';
import { E2E_DATABASE, projectRoot, readEnv } from './env';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function psql(sql: string) {
  if (readEnv().database !== E2E_DATABASE) throw new Error('Time travel is allowed only on ' + E2E_DATABASE);
  return execFileSync('docker', ['compose', 'exec', '-T', 'db', 'psql', '-U', 'postgres', '-d', E2E_DATABASE, '-v', 'ON_ERROR_STOP=1', '-qAtc', sql],
    { cwd: projectRoot, encoding: 'utf8', env: { ...process.env, MSYS_NO_PATHCONV: '1' } }).trim();
}

/** Makes a pending order's payment window end a minute ago (the worker then expires it within ~10 s). */
export function expireOrderNow(orderId: string) {
  if (!UUID.test(orderId)) throw new Error('Bad order id');
  const n = psql(`UPDATE orders SET expires_at=now()-interval '1 minute' WHERE id='${orderId}' AND order_status='pending' RETURNING id`);
  if (!n) throw new Error('Order is not pending: ' + orderId);
}

/**
 * Moves a Care plan's whole window back so it began `days` days ago (Vietnam calendar), as if the device had been
 * bought long ago: Care starts only after the standard warranty, so a fresh purchase cannot claim yet.
 */
export function careStartedDaysAgo(entitlementId: string, days = 1) {
  if (!UUID.test(entitlementId) || !Number.isInteger(days) || days < 0 || days > 300) throw new Error('Bad arguments');
  const today = `((now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date - ${days})`;
  const n = psql(`UPDATE warranty_entitlements SET ends_on=ends_on-(starts_on-${today}),starts_on=${today} WHERE id='${entitlementId}' AND starts_on IS NOT NULL RETURNING id`);
  if (!n) throw new Error('Care plan has no dates yet: ' + entitlementId);
}

/**
 * Makes a trade-in quote's deadline a minute ago (the customer's decision then lands on contact_pending). A trigger keeps
 * quote history immutable; time travel is not an edit of history, so the trigger is set aside for this one statement.
 */
export function expireTradeInQuoteNow(quoteId: string) {
  if (!UUID.test(quoteId)) throw new Error('Bad quote id');
  const n = psql(`BEGIN; SET LOCAL session_replication_role=replica; UPDATE trade_in_quotes SET expires_at=now()-interval '1 minute' WHERE id='${quoteId}' RETURNING id; COMMIT;`);
  if (!n) throw new Error('No quote ' + quoteId);
}

/** Moves the delivery time of a delivered order `days` days back (return window passes; the worker settles points). */
export function deliveredDaysAgo(orderId: string, days: number) {
  if (!UUID.test(orderId) || !Number.isInteger(days) || days < 1 || days > 400) throw new Error('Bad arguments');
  const n = psql(`UPDATE orders SET delivered_at=delivered_at-interval '${days} days' WHERE id='${orderId}' AND delivered_at IS NOT NULL RETURNING id`);
  if (!n) throw new Error('Order is not delivered: ' + orderId);
}
