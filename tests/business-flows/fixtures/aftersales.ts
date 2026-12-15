// After-sales helpers for batch 4 (12–16, X03, X04, X05, X07), built only on real commands; clock.ts moves time.
// Isolation: every test that counts stock, money or a promotion's uses works on its own product (open in English
// only, see goods.ts), its own customer and its own promotion code, so parallel files never share a number.
import { readFileSync } from 'node:fs';
import { randomUUID } from 'node:crypto';
import path from 'node:path';
import { expect } from '@playwright/test';
import { staff, type Actor } from './api';
import { projectRoot } from './env';
import { newProduct, openInEnglish, receivedLot, serials, lotRow, type TestProduct } from './goods';
import { completedOrder, adminRows, freshCatalogue, type Customer, type Line } from './data';
import { careStartedDaysAgo } from './clock';

export type Sellable = TestProduct & { lotId: string; serials: string[] };

/** A product of its own, for sale on /en only, with `quantity` units (serials for a device) in one lot. */
export async function sellable(o: { tracking?: 'quantity' | 'serialized'; quantity?: number; priceVnd?: string; careFeeVnd?: string; months?: number; label?: string; category?: string } = {}): Promise<Sellable> {
  const p = await newProduct({ tracking: o.tracking, priceVnd: o.priceVnd, careFeeVnd: o.careFeeVnd, months: o.months, label: o.label, category: o.category });
  await openInEnglish(p);
  const quantity = o.quantity ?? 3;
  const codes = p.tracking === 'serialized' ? serials(quantity, 'AS') : undefined;
  const lot = await receivedLot(p.variantId, quantity, codes ? { serials: codes } : {});
  return { ...p, lotId: lot.lotId, serials: (codes ?? []).map(s => s.toUpperCase()) };
}

/** Units on product lines of an order detail (care and shipping lines left out). */
export function productUnits(detail: any): any[] {
  const products = new Set(detail.items.filter((i: any) => i.line_type === 'product').map((i: any) => i.id));
  return detail.units.filter((u: any) => products.has(u.order_item_id));
}

/** A COD order of the given lines, delivered and paid (completed). */
export async function deliveredOrder(c: Customer, lines: Line[]) {
  return completedOrder(c, lines);
}

/** The customer asks to return `count` product units (or the given ones) of a delivered order. */
export async function requestReturn(c: Customer, orderId: string, o: { count?: number; units?: any[]; reason?: 'defective' | 'wrong_item'; actual?: string; evidenceIds?: string[] } = {}) {
  const detail = await c.actor.get('/api/orders/' + orderId);
  const units = o.units ?? productUnits(detail).slice(0, o.count ?? 1);
  const byItem = new Map<string, string[]>();
  for (const u of units) byItem.set(u.order_item_id, [...(byItem.get(u.order_item_id) ?? []), u.id]);
  const reason = o.reason ?? 'defective';
  const r = await c.actor.command('request_return', {
    orderId, reason, evidenceIds: o.evidenceIds ?? [],
    items: [...byItem].map(([orderItemId, unitIds]) => ({ orderItemId, unitIds, ...(reason === 'wrong_item' ? { actualReceivedIdentifier: o.actual ?? 'Món khác mẫu' } : {}) })),
  });
  return { returnId: r.returnId as string, units, detail };
}

/** One return case as the given staff role reads it on page 13. */
export async function returnRow(a: Actor, id: string) {
  const rows = (await adminRows(a, 'returns', id, 100)).filter(r => r.id === id);
  expect(rows, 'return ' + id).toHaveLength(1);
  return rows[0];
}

/** D approves the intake, K receives (unless receive=false) and inspects. */
export async function inspectedReturn(returnId: string, o: { condition?: 'new' | 'opened' | 'used' | 'faulty'; eligible?: boolean; receive?: boolean } = {}) {
  const d = await staff('order'), k = await staff('warehouse');
  try {
    await d.command('approve_return_intake', { returnId, approve: true, reason: 'Đồng ý nhận lại hàng (e2e).' });
    if (o.receive !== false) await k.command('receive_return', { returnId, note: 'Hàng đã về kho (e2e).' });
    await k.command('inspect_return', { returnId, condition: o.condition ?? 'new', eligible: o.eligible ?? true, note: 'Kiểm xong (e2e).' });
  } finally { await d.dispose(); await k.dispose(); }
}

/** The refund case of a credit note (or of a cancelled order: key 'order:<id>') on page 14. */
export async function refundCase(a: Actor, id: string) {
  const rows = (await adminRows(a, 'refund_cases', id.replace(/^order:/, ''), 100)).filter(r => r.id === id);
  expect(rows, 'refund case ' + id).toHaveLength(1);
  return rows[0];
}

export async function creditOf(c: Customer): Promise<bigint> {
  return BigInt((await c.actor.get('/api/account')).creditVnd);
}

/** Notifications the customer has received of one type, newest first (they are written in the command, no outbox). */
export async function notices(c: Customer, type: string): Promise<any[]> {
  return (await c.actor.get('/api/account')).notifications.filter((n: any) => n.type === type);
}

// ── Trade-in ──

/** The demo iPhone model the trade-in price list names (P13-DEMO, cap 4.500.000 ₫ for the version). */
export async function tradeModel() {
  const cat = await freshCatalogue();
  for (const p of cat.products) for (const v of p.variants) if (v.sku === 'P13-DEMO') return { productId: p.id as string, variantId: v.id as string };
  throw new Error('No P13-DEMO in the catalogue');
}

export const goodCondition = { condition: 'working', battery: '90', screen: 'good' };
export const inspection = { powersOn: true, activationLock: false, identifierMatches: true, hardware: 'working', screen: 'used' };

/** The customer asks to trade in one device (or `items`), at the store unless remote. */
export async function requestTradeIn(c: Customer, o: { remote?: boolean; identifier?: string; items?: any[]; variant?: boolean } = {}) {
  const m = await tradeModel();
  // P13-DEMO is a serialised device: a version needs the device's own code; a new one per call keeps requests apart.
  const identifier = o.identifier ?? (o.variant === false ? undefined : 'TI' + randomUUID().replace(/-/g, '').slice(0, 12).toUpperCase());
  const items = o.items ?? [{ productId: m.productId, ...(o.variant === false ? {} : { variantId: m.variantId }), quantity: 1, ...(identifier ? { identifier } : {}), condition: goodCondition }];
  const r = await c.actor.command('request_trade_in', { receptionMethod: o.remote ? 'remote' : 'store', items });
  return { requestId: r.requestId as string, model: m };
}

/** One trade-in request as the given staff role reads it on page 15. */
export async function tradeRow(a: Actor, id: string) {
  const rows = (await adminRows(a, 'trade_ins', id, 100)).filter(r => r.id === id);
  expect(rows, 'trade-in ' + id).toHaveLength(1);
  return rows[0];
}

/** K receives the request at the store and inspects each item. Returns the item ids. */
export async function inspectedTradeIn(requestId: string): Promise<string[]> {
  const k = await staff('warehouse');
  try {
    await k.command('receive_trade_in', { requestId, note: 'Nhận máy tại quầy (e2e).' });
    const items = (await tradeRow(k, requestId)).items.map((i: any) => i.id as string);
    for (const itemId of items) await k.command('inspect_trade_in', { itemId, condition: inspection });
    return items;
  } finally { await k.dispose(); }
}

/** The quote item of an item in the newest quote version, as the customer reads it. */
export async function quoteItem(c: Customer, requestId: string, itemId: string) {
  const req = (await c.actor.get('/api/account')).tradeIns.find((r: any) => r.id === requestId);
  const quote = req.quotes[0];
  return { quote, item: quote.items.find((i: any) => i.item_id === itemId) };
}

/** Gives a customer store credit the only way it is earned: a store trade-in, quoted by the owner, accepted, finalised. */
export async function grantCredit(c: Customer, amountVnd: string) {
  const { requestId } = await requestTradeIn(c);
  const [itemId] = await inspectedTradeIn(requestId);
  const o = await staff('owner');
  try {
    const q = await o.command('quote_trade_in', { requestId, expiresAt: new Date(Date.now() + 86400_000).toISOString(), items: [{ itemId, offeredVnd: amountVnd }] });
    const { item } = await quoteItem(c, requestId, itemId);
    await c.actor.command('decide_trade_in', { quoteId: q.quoteId, quoteItemId: item.id, decision: 'accepted' });
    await o.command('finalize_trade_in', { itemId, quoteItemId: item.id });
  } finally { await o.dispose(); }
}

const photo = { name: 'evidence.png', mimeType: 'image/png', buffer: readFileSync(path.join(projectRoot, 'public', 'brand', 'botzone-icon.png')) };
/** Uploads a private evidence photo for a case (referenceType order, trade_in, entitlement…). */
export async function evidence(a: Actor, referenceType: string, referenceId: string): Promise<string> {
  const r = await a.upload(photo, { visibility: 'private', referenceType, referenceId });
  expect(r.status, JSON.stringify(r.body)).toBe(200);
  return r.body.id;
}

// ── Care ──

/** A delivered order with Care on one unit, whose Care window has been moved to have started yesterday. */
export async function activeCare(c: Customer, p: Sellable) {
  const order = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1, care: true }]);
  const ent = (await c.actor.get('/api/account')).entitlements.find((e: any) => e.order_id === order.orderId);
  expect(ent, 'Care plan after delivery').toBeTruthy();
  careStartedDaysAgo(ent.id, 1);
  return { ...order, entitlementId: ent.id as string };
}

export async function requestCare(c: Customer, entitlementId: string, damageKind: 'hardware' | 'accidental' | 'liquid' = 'hardware') {
  const r = await c.actor.command('request_warranty', { entitlementId, damageKind, description: 'Máy tự tắt khi còn 40% pin (e2e).' });
  return r as { claimId: string; state: string };
}

/** One Care claim as the given staff role reads it on page 16. */
export async function claimRow(a: Actor, id: string) {
  const rows = (await adminRows(a, 'warranty', id, 100)).filter(r => r.id === id);
  expect(rows, 'claim ' + id).toHaveLength(1);
  return rows[0];
}

export async function care(a: Actor, claimId: string, action: string, more: Record<string, unknown> = {}) {
  return a.command('process_warranty', { claimId, action, note: `Bước ${action} (e2e).`, ...more });
}

export { lotRow };
