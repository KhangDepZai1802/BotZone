// Helpers shared by the admin tier-A specs: role matrices and common reads.
import { expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import type { Actor, StaffRole } from './api';

export const STAFF_ROLES: StaffRole[] = ['owner', 'order', 'warehouse', 'content'];
export const ROLE_LETTER: Record<string, string> = { owner: 'O', order: 'D', order2: 'D2', warehouse: 'K', content: 'C', customer: 'Khách' };

type Call = (a: Actor) => Promise<{ status: number; body: any }>;

/**
 * Calls `call` as every staff role (and the customer if given). Roles in `allowed` must not get 401/403;
 * every other role must get 403. Collects all results before failing, so one run shows the whole matrix.
 */
export async function expectMatrix(label: string, as: (r: StaffRole) => Promise<Actor>, allowed: string[], call: Call, customer?: Actor) {
  const seen: Record<string, number> = {};
  const actors: [string, Actor][] = [];
  for (const role of STAFF_ROLES) actors.push([role, await as(role)]);
  if (customer) actors.push(['customer', customer]);
  for (const [role, actor] of actors) {
    const r = await call(actor);
    seen[ROLE_LETTER[role]] = r.status;
    if (allowed.includes(role)) expect.soft([401, 403], `${label}: ${ROLE_LETTER[role]} should be allowed, got ${r.status} ${JSON.stringify(r.body).slice(0, 160)}`).not.toContain(r.status);
    else expect.soft(r.status, `${label}: ${ROLE_LETTER[role]} should be refused`).toBe(403);
  }
  return seen;
}

/** A command matrix with a made-up target id, so allowed roles get a 4xx about the target, never a write. */
export function commandProbe(command: string, input: Record<string, unknown> = {}): Call {
  return a => a.tryCommand(command, { orderId: randomUUID(), attemptId: randomUUID(), ...input });
}

export const getProbe = (url: string): Call => a => a.raw('GET', url);
export const postProbe = (url: string, body: unknown): Call => a => a.raw('POST', url, body);

/** Vietnam calendar day of now, and the next day, as YYYY-MM-DD (report windows are VN days). */
export function vnToday(offsetDays = 0) {
  const d = new Date(Date.now() + 7 * 3600_000 + offsetDays * 86400_000);
  return d.toISOString().slice(0, 10);
}
