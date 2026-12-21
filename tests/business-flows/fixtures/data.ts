// Business data helpers built only on real API commands (never SQL), so fixtures follow server rules.
import { expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { Actor, newActor, staff } from './api';
import { readEnv } from './env';

export const CUSTOMER_PASSWORD = 'FlowTest!2026';
export const ADDRESS = {
  recipient: 'Khách E2E BotZone', phone: '0901234567', province: 'Hồ Chí Minh', ward: 'Bến Thành',
  addressLine: '123 Đường Kiểm Thử', country: 'VN',
};

export type Customer = { email: string; password: string; name: string; actor: Actor; userId: string };

let seq = 0;
export function uniqueEmail(tag: string) {
  return `e2e-${tag}-${Date.now().toString(36)}-${process.pid}-${++seq}@botzone.local`;
}

/** Registers a new customer through the storefront proxy; verifies the email unless verified=false. */
export async function newCustomer(opts: { tag?: string; verified?: boolean; lang?: 'vi' | 'en' } = {}): Promise<Customer> {
  const email = uniqueEmail(opts.tag ?? 'c');
  const name = 'Khách E2E ' + email.slice(4, 14);
  const anon = await newActor({ via: 'web', lang: opts.lang });
  await anon.post('/api/auth/register', { name, email, phone: '0901234567', password: CUSTOMER_PASSWORD });
  await anon.dispose();
  const actor = await newActor({ via: 'web', email, password: CUSTOMER_PASSWORD, clientType: 'web', lang: opts.lang });
  if (opts.verified !== false) await verifyEmail(actor);
  const session = await actor.get('/api/session');
  return { email, password: CUSTOMER_PASSWORD, name, actor, userId: session.actor.id };
}

/** Uses the local-demo verification link the API returns (DemoMode + Mailpit loopback). */
export async function verifyEmail(actor: Actor) {
  const sent = await actor.post('/api/auth/resend-verification', { next: '/vi/account' });
  expect(sent.deliveryMode, 'local demo verification link').toBe('local_demo');
  const href = new URL(sent.verificationHref, 'http://x');
  await actor.post('/api/auth/verify-email', { userId: href.searchParams.get('userId'), token: href.searchParams.get('token') });
}

let catalogueCache: any = null;
export async function catalogue(locale: 'vi' | 'en' = 'vi') {
  if (catalogueCache && locale === 'vi') return catalogueCache;
  const r = await fetch(readEnv().webUrl + '/api/catalogue?locale=' + locale);
  const body = await r.json();
  if (locale === 'vi') catalogueCache = body;
  return body;
}
export async function freshCatalogue(locale: 'vi' | 'en' = 'vi') {
  return (await fetch(readEnv().webUrl + '/api/catalogue?locale=' + locale)).json();
}

/** A purchasable variant with at least `min` units; prefers quantity-tracked accessories with deep stock. */
export async function stockedVariant(min = 3, filter: (p: any, v: any) => boolean = () => true, rank = 0) {
  const cat = await freshCatalogue();
  const options = cat.products.flatMap((p: any) => p.variants.map((v: any) => ({ p, v })))
    .filter(({ p, v }: any) => v.active !== false && v.available >= min && filter(p, v))
    .sort((a: any, b: any) => b.v.available - a.v.available);
  if (!options.length) throw new Error(`No variant with ${min}+ units in stock`);
  if (options.length <= rank) throw new Error(`Only ${options.length} variants with ${min}+ units`);
  return options[rank] as { p: any; v: any };
}

export type Line = { variantId: string; quantity: number; care?: boolean };
export type OrderOpts = { method?: 'cod' | 'banking' | 'visa' | 'momo'; promotionCode?: string; points?: number; creditVnd?: string; address?: typeof ADDRESS; saveAddress?: boolean; key?: string };

export async function quote(customer: Customer, items: Line[], o: OrderOpts = {}) {
  return customer.actor.post('/api/quote', {
    items: items.map(i => ({ care: false, ...i })), points: o.points ?? 0, creditVnd: o.creditVnd ?? '0', promotionCode: o.promotionCode ?? '',
  });
}

export async function placeOrder(customer: Customer, items: Line[], o: OrderOpts = {}) {
  const q = await quote(customer, items, o);
  const placed = await customer.actor.command('place_order', {
    items: items.map(i => ({ care: false, ...i })), points: o.points ?? 0, creditVnd: o.creditVnd ?? '0', promotionCode: o.promotionCode ?? '',
    quoteHash: q.quoteHash, address: o.address ?? ADDRESS, method: o.method ?? 'cod', saveAddress: o.saveAddress ?? false,
  }, { key: o.key ?? randomUUID() });
  return { orderId: placed.orderId as string, quote: q, placed };
}

/** O/D confirm → K handoff (invoice issued). Returns the handoff result (invoiceId, invoiceNo). */
export async function confirmAndHandoff(orderId: string) {
  const d = await staff('order'), k = await staff('warehouse');
  try {
    await d.command('confirm_order', { orderId });
    return await k.command('handoff', { orderId });
  } finally { await d.dispose(); await k.dispose(); }
}

/** Shipment in transit → delivered; for COD also starts and records the cash receipt. */
export async function deliver(orderId: string, collectCod = true) {
  const d = await staff('order');
  try {
    await d.command('shipment_event', { orderId, status: 'in_transit' });
    await d.command('shipment_event', { orderId, status: 'delivered' });
    if (collectCod) {
      const payment = attemptOf(await d.command('start_payment', { orderId }));
      await d.command('record_payment', { attemptId: payment.id, outcome: 'success', amountVnd: payment.amountVnd });
    }
  } finally { await d.dispose(); }
}

/** Places a COD order and runs it to completed; returns ids for after-sales tests. */
export async function completedOrder(customer: Customer, items: Line[]) {
  const { orderId } = await placeOrder(customer, items);
  const handoff = await confirmAndHandoff(orderId);
  await deliver(orderId);
  const order = await customer.actor.get('/api/orders/' + orderId);
  expect(order.order.order_status).toBe('completed');
  return { orderId, invoiceId: handoff.invoiceId as string, invoiceNo: handoff.invoiceNo as string, order };
}

export async function cancelIfPending(orderIds: string[]) {
  if (!orderIds.length) return;
  const d = await staff('order');
  try {
    for (const orderId of orderIds) {
      const r = await d.tryCommand('cancel_order', { orderId });
      void r; // already processed orders are rejected; that is fine for cleanup
    }
  } finally { await d.dispose(); }
}

/** Owner creates a promotion valid from one hour ago for `days` days; code is unique per call. */
export async function newPromotion(o: { discountType?: 'fixed' | 'percentage'; value: string; minPurchaseVnd?: string; maxDiscountVnd?: string | null; name?: string; allProducts?: boolean;
  maxUses?: number; maxUsesPerCustomer?: number; targets?: { productId?: string; categoryId?: string; variantId?: string; excluded?: boolean }[]; startsInHours?: number; days?: number;
  kind?: 'order' | 'product' | 'voucher'; tiers?: { minPurchaseVnd: string; value: string; maxDiscountVnd?: string | null }[] }) {
  const owner = await staff('owner');
  try {
    const code = 'E2E' + randomUUID().replace(/-/g, '').slice(0, 10).toUpperCase();
    const start = new Date(Date.now() + (o.startsInHours ?? -1) * 3600_000);
    const end = new Date(start.getTime() + (o.days ?? 7) * 86400_000);
    const r = await owner.command('create_promotion', {
      code, kind: o.kind ?? 'voucher', name: o.name ?? '', tiers: (o.tiers ?? []).map(t => ({ maxDiscountVnd: null, ...t })), discountType: o.discountType ?? 'fixed', value: o.value, minPurchaseVnd: o.minPurchaseVnd ?? '0', maxDiscountVnd: o.maxDiscountVnd ?? null,
      startsAt: start.toISOString(), endsAt: end.toISOString(), allProducts: o.allProducts ?? !o.targets?.some(t => !t.excluded), targets: o.targets ?? [],
      maxUses: o.maxUses ?? 0, maxUsesPerCustomer: o.maxUsesPerCustomer ?? 0, active: true,
    });
    return { code, ...r };
  } finally { await owner.dispose(); }
}

/** Puts items straight into the browser cart (localStorage) — the guest cart the storefront keeps. */
export async function seedBrowserCart(page: import('@playwright/test').Page, items: Line[]) {
  // Wait until the app has hydrated and written its own (empty) cart, or it would overwrite ours.
  if (!page.url().startsWith('http')) await page.goto('/vi/policy/shipping', { waitUntil: 'networkidle' });
  await page.evaluate(list => localStorage.setItem('botzone.cart', JSON.stringify(list)), items.map(i => ({ care: false, ...i })));
}

export const vnd = (n: bigint | string | number) => new Intl.NumberFormat('vi-VN').format(BigInt(n)) ;

/** A catalogue variant by SKU. Admin specs give each stock-sensitive file its own SKU so parallel files never share stock. */
export async function variantBySku(sku: string) {
  const cat = await freshCatalogue();
  for (const p of cat.products) for (const v of p.variants) if (v.sku === sku) return { p, v } as { p: any; v: any };
  throw new Error('No variant ' + sku);
}
export async function availableOf(variantId: string): Promise<number> {
  const cat = await freshCatalogue();
  return cat.products.flatMap((p: any) => p.variants).find((v: any) => v.id === variantId).available;
}

/** The user id behind a staff actor (e.g. demo-nv01). */
export async function actorId(actor: Actor): Promise<string> {
  return (await actor.get('/api/session')).actor.id;
}

/** Rows of an admin module list whose JSON contains `q` (the server's own search), all pages up to `max`. */
export async function adminRows(actor: Actor, module: string, q = '', max = 500) {
  const rows: any[] = [];
  for (let page = 1; rows.length < max; page++) {
    const r = await actor.get(`/api/admin/data/${module}?q=${encodeURIComponent(q)}&page=${page}&pageSize=100`);
    rows.push(...r.rows);
    if (rows.length >= r.totalCount || !r.rows.length) break;
  }
  return rows;
}

/** The server search matches the row's JSON text, so this finds rows with exactly that status. */
export const statusQuery = (status: string) => `"order_status": "${status}"`;

/** The demo customer with points and store credit (customer@botzone.local). Use only where history is needed. */
export async function demoCustomer(): Promise<Customer> {
  const email = 'customer@botzone.local';
  const actor = await newActor({ via: 'web', email, clientType: 'web' });
  const session = await actor.get('/api/session');
  return { email, password: '', name: session.actor.name, actor, userId: session.actor.id };
}

/** Starts a demo payment for the order and records it with the given outcome (staff actor for COD/banking). */
export async function collect(actor: Actor, orderId: string, outcome: 'success' | 'failed' = 'success') {
  const attempt = attemptOf(await actor.command('start_payment', { orderId }));
  const r = await actor.command('record_payment', { attemptId: attempt.id, outcome, amountVnd: attempt.amountVnd });
  return { attempt, result: r };
}

export async function orderNo(actor: Actor, orderId: string): Promise<string> {
  return (await actor.get('/api/orders/' + orderId)).order.order_no;
}

/** start_payment answers differ by caller (snake_case row or { attempt } camelCase): normalise. */
export function attemptOf(r: any): { id: string; amountVnd: string; raw: any } {
  const a = r?.attempt ?? r;
  return { id: a.attemptId ?? a.id, amountVnd: String(a.requestedAmountVnd ?? a.requested_amount_vnd ?? a.amountVnd), raw: a };
}
