// Goods helpers for batch 3 (05–10, X06, X09), built only on real commands.
// Isolation: each test that counts stock works on a product it creates itself. Such a product stays a draft (hidden on
// the web) unless a test opens it for sale in English only: the storefront specs count the Vietnamese catalogue while
// they run in parallel, so a new Vietnamese product would shift their numbers.
import { randomUUID } from 'node:crypto';
import { expect } from '@playwright/test';
import { staff, type Actor } from './api';
import { readEnv } from './env';

/** A short unique tag (upper case letters and digits) for codes, SKUs and slugs. */
export const tag = () => randomUUID().replace(/-/g, '').slice(0, 8).toUpperCase();

export async function categoryId(owner: Actor, code = 'ACCESSORIES'): Promise<string> {
  const rows = (await owner.get(`/api/admin/data/categories?q=${encodeURIComponent(code)}&pageSize=100`)).rows;
  const row = rows.find((r: any) => r.code === code);
  if (!row) throw new Error('No category ' + code);
  return row.id;
}

export async function supplierId(actor: Actor, code = 'DEMO-SUPPLIER'): Promise<string> {
  const row = (await actor.get(`/api/admin/data/suppliers?q=${encodeURIComponent(code)}&pageSize=100`)).rows.find((r: any) => r.code === code);
  if (!row) throw new Error('No supplier ' + code);
  return row.id;
}

export type TestProduct = { productId: string; variantId: string; sku: string; slug: string; modelCode: string; nameVi: string; nameEn: string; tracking: 'quantity' | 'serialized' };

/** Owner creates a draft product with one active version. Nothing of it shows on the web until a test opens it. */
export async function newProduct(o: { tracking?: 'quantity' | 'serialized'; category?: string; priceVnd?: string; careFeeVnd?: string; months?: number; owner?: Actor; label?: string } = {}): Promise<TestProduct> {
  const owner = o.owner ?? await staff('owner');
  try {
    const t = tag();
    const tracking = o.tracking ?? 'quantity';
    const nameVi = `${o.label ?? 'Sản phẩm E2E'} ${t}`, nameEn = `${o.label ? 'E2E ' + o.label : 'E2E product'} ${t}`;
    const slug = 'e2e-' + t.toLowerCase();
    const product = await owner.command('create_product', {
      categoryId: o.category ?? await categoryId(owner), modelCode: 'E2E' + t, slug, nameVi, nameEn, sourceUrl: 'https://example.com/e2e/' + t,
    });
    const variant = await owner.command('create_variant', {
      productId: product.id, sku: 'E2E-' + t, options: { color: 'Đen' }, priceVnd: o.priceVnd ?? '990000', trackingMode: tracking,
      standardWarrantyMonths: o.months ?? 12, careFeeVnd: o.careFeeVnd ?? '',
    });
    return { productId: product.id, variantId: variant.id, sku: variant.sku, slug, modelCode: 'E2E' + t, nameVi, nameEn, tracking };
  } finally { if (!o.owner) await owner.dispose(); }
}

/** Content staff publishes the English text, then the owner opens the model for sale: it shows on /en only. */
export async function openInEnglish(p: TestProduct) {
  const c = await staff('content'), owner = await staff('owner');
  try {
    await c.command('update_translation', { productId: p.productId, locale: 'en', name: p.nameEn, description: 'English text written by the e2e suite.', seoTitle: p.nameEn, contentStatus: 'published' });
    await owner.command('update_product_status', { productId: p.productId, businessStatus: 'active' });
  } finally { await c.dispose(); await owner.dispose(); }
}

/** Unique serials for one receipt (serial format: 5–80 letters, digits, - or _). */
export const serials = (n: number, prefix = 'E2E') => { const t = tag(); return Array.from({ length: n }, (_, i) => `${prefix}-${t}-${i + 1}`); };

export type Purchase = { purchaseId: string; code: string; lines: any[] };

/** K drafts a purchase for the given lines (one per variant). */
export async function draftPurchase(k: Actor, lines: { variantId: string; quantity: number; unitCostVnd?: string }[], supplier?: string): Promise<Purchase> {
  const r = await k.command('create_purchase', { supplierId: supplier ?? await supplierId(k), items: lines.map(l => ({ variantId: l.variantId, quantity: l.quantity, unitCostVnd: l.unitCostVnd ?? '500000' })) });
  return { purchaseId: r.purchaseId, code: r.code, lines: (await purchaseRow(k, r.code)).lines };
}

export async function purchaseRow(a: Actor, code: string) {
  const rows = (await a.get(`/api/admin/data/purchases?q=${encodeURIComponent(code)}&pageSize=10`)).rows.filter((r: any) => r.code === code);
  expect(rows, 'purchase ' + code).toHaveLength(1);
  return rows[0];
}

/** Draft → owner approval → K receives everything. Returns the purchase, the receipt and the lot of the first line. */
export async function receivedLot(variantId: string, quantity: number, o: { serials?: string[]; unitCostVnd?: string } = {}) {
  const k = await staff('warehouse'), owner = await staff('owner');
  try {
    const p = await draftPurchase(k, [{ variantId, quantity, unitCostVnd: o.unitCostVnd }]);
    await owner.command('approve_purchase', { purchaseId: p.purchaseId });
    const r = await k.command('receive_goods', { purchaseId: p.purchaseId, items: [{ purchaseOrderItemId: p.lines[0].id, quantity, ...(o.serials ? { serials: o.serials } : {}) }] });
    return { ...p, receipt: r, lotId: r.lotIds[0] as string };
  } finally { await k.dispose(); await owner.dispose(); }
}

/** The stock screen row of one lot (07), as the given role reads it. */
export async function lotRow(a: Actor, lotId: string) {
  const rows = (await a.get(`/api/admin/data/inventory?q=${lotId}&pageSize=10`)).rows.filter((r: any) => r.id === lotId);
  expect(rows, 'lot ' + lotId).toHaveLength(1);
  return rows[0];
}

/** Units for sale of a version as the admin catalogue reads it (works for hidden draft products too). */
export async function adminAvailable(a: Actor, sku: string): Promise<number> {
  const row = (await a.get(`/api/admin/data/catalogue?q=${encodeURIComponent(sku)}&pageSize=10`)).rows.find((r: any) => r.sku === sku);
  if (!row) throw new Error('No catalogue row ' + sku);
  return Number(row.available);
}

/** The catalogue the storefront reads, through the storefront proxy. */
export async function publicCatalogue(locale: 'vi' | 'en') {
  return (await fetch(readEnv().webUrl + '/api/catalogue?locale=' + locale)).json();
}

/** A version as the public catalogue shows it, or null when the product is not on the web in that language. */
export async function webVariant(sku: string, locale: 'vi' | 'en') {
  const cat = await publicCatalogue(locale);
  for (const p of cat.products) for (const v of p.variants) if (v.sku === sku) return { p, v } as { p: any; v: any };
  return null;
}

export async function adjustmentRow(a: Actor, id: string) {
  const rows = (await a.get(`/api/admin/data/stock_adjustments?q=${id}&pageSize=10`)).rows.filter((r: any) => r.id === id);
  expect(rows, 'adjustment ' + id).toHaveLength(1);
  return rows[0];
}

/** Units of a lot (owner/K lookups), with their custody state. */
export async function lotUnits(a: Actor, lotId: string): Promise<{ id: string; name: string; custody_status: string; condition_status: string }[]> {
  return (await a.get('/api/admin/lookups')).inventoryUnits.filter((u: any) => u.lotId === lotId);
}
