// Shared Playwright fixtures: page error capture, signed-in customer, staff actors.
import { test as base, expect, type Page, type BrowserContext } from '@playwright/test';
import { newCustomer, type Customer, cancelIfPending } from './data';
import { staff, type StaffRole, type Actor } from './api';
import { readEnv } from './env';

type Fixtures = {
  pageErrors: string[];
  /** A brand-new verified customer, already signed in to the browser context. */
  customer: Customer;
  /** Lazily logged-in staff actors (API tier), disposed after the test. */
  as: (role: StaffRole) => Promise<Actor>;
  /** Order ids to cancel after the test if still pending (keeps stock free between tests). */
  orders: string[];
};

export async function signIn(context: BrowserContext, email: string, password: string) {
  const web = readEnv().webUrl;
  const token = (await (await context.request.get(web + '/api/auth/csrf')).json()).token;
  const r = await context.request.post(web + '/api/auth/login', { data: { email, password, clientType: 'web' }, headers: { 'X-CSRF-TOKEN': token } });
  expect(r.status(), await r.text()).toBe(200);
}

export const test = base.extend<Fixtures>({
  pageErrors: [async ({ page }, use) => {
    const errors: string[] = [];
    page.on('pageerror', e => errors.push(e.message));
    await use(errors);
    expect(errors, 'uncaught browser exceptions').toEqual([]);
  }, { auto: true }],
  customer: async ({ context }, use, info) => {
    const c = await newCustomer({ tag: info.titlePath.at(-1)?.match(/\[([A-Z0-9-]+)\]/)?.[1]?.toLowerCase() ?? 'c' });
    await signIn(context, c.email, c.password);
    await use(c);
    await c.actor.dispose();
  },
  as: async ({}, use) => {
    const made = new Map<StaffRole, Actor>();
    await use(async role => {
      if (!made.has(role)) made.set(role, await staff(role));
      return made.get(role)!;
    });
    for (const a of made.values()) await a.dispose();
  },
  orders: async ({}, use) => {
    const ids: string[] = [];
    await use(ids);
    await cancelIfPending(ids);
  },
});
export { expect };

export async function expectNoOverflow(page: Page, label = '') {
  const d = await page.evaluate(() => ({ w: innerWidth, s: document.documentElement.scrollWidth }));
  expect(d.s, `horizontal overflow ${label} at ${d.w}px`).toBeLessThanOrEqual(d.w + 1);
}

export async function goto(page: Page, path: string) {
  const r = await page.goto(path, { waitUntil: 'networkidle' });
  expect(r?.status(), path).toBeLessThan(400);
  await page.locator('main').first().waitFor();
}
