// X07 O tạo ưu đãi → khách dùng khi checkout — see cases/cross/X07-uu-dai-checkout.md
// O tạo mã giảm 100.000 ₫ cho một sản phẩm riêng, chỉ 1 lượt → D, C đọc được → web tự áp ưu đãi cho khách (/en, D150)
// → đơn giữ lượt → khách khác bị báo hết lượt → đơn hoàn tất thì lượt thành "đã dùng". Own product, code and customers.
import { randomUUID } from 'node:crypto';
import { test, expect, goto, signIn } from '../fixtures/test';
import { type Actor } from '../fixtures/api';
import { newCustomer, adminRows, ADDRESS, seedBrowserCart, confirmAndHandoff, deliver, quote, type Customer } from '../fixtures/data';
import { sellable, type Sellable } from '../fixtures/aftersales';
import { amountOf, noOffer, offerCard, pickOffer, placeFromReview, priced, reviewOrder, summaryBox } from '../fixtures/checkout';

test.describe.configure({ mode: 'serial' });
let c: Customer, other: Customer;
let p: Sellable;
const code = 'E2EX07' + randomUUID().replace(/-/g, '').slice(0, 8).toUpperCase();
const s = { orderId: '' };
test.beforeAll(async () => { c = await newCustomer({ tag: 'x07' }); other = await newCustomer({ tag: 'x07b' }); });
test.afterAll(async () => { await c?.actor.dispose(); await other?.actor.dispose(); });

async function promoRow(a: Actor) {
  const rows = (await adminRows(a, 'promotions', code, 100)).filter(r => r.code_normalized === code);
  expect(rows, 'promotion ' + code).toHaveLength(1);
  return rows[0];
}
const summary = summaryBox;
const digits = (t: string | null) => BigInt((t ?? '').replace(/\D/g, '') || '0');

test.describe('X07 Ưu đãi → checkout', () => {
  test('[X07-001] O tạo mã 100.000 ₫ cho một sản phẩm, đơn từ 500.000 ₫, 1 lượt; D và C đọc được; K không đọc', async ({ as }) => {
    p = await sellable({ label: 'Ưu đãi X07', quantity: 3 });
    const now = Date.now();
    const r = await (await as('owner')).command('create_promotion', { code, discountType: 'fixed', value: '100000', minPurchaseVnd: '500000', maxDiscountVnd: null,
      startsAt: new Date(now - 3600_000).toISOString(), endsAt: new Date(now + 7 * 86400_000).toISOString(), allProducts: false, targets: [{ productId: p.productId }],
      maxUses: 1, maxUsesPerCustomer: 1, active: true, reason: 'Ưu đãi mở bán sản phẩm mới.' });
    expect(r).toMatchObject({ version: 1 });
    for (const role of ['order', 'content'] as const)
      expect(await promoRow(await as(role))).toMatchObject({ active: true, max_uses: 1, used_count: 0, held_count: 0 });
    expect((await (await as('warehouse')).raw('GET', '/api/admin/data/promotions?pageSize=1')).status).toBe(403);
  });

  test('[X07-002] khách không nhập mã: chọn ưu đãi trong danh sách, giảm 100.000 ₫, tổng 920.000 ₫, sản phẩm ghi "Saves"; đặt đơn qua giao diện thì lượt bị giữ', async ({ page, context, as }) => {
    await signIn(context, c.email, c.password);
    await seedBrowserCart(page, [{ variantId: p.variantId, quantity: 1 }]);
    await goto(page, '/en/checkout');
    // Other specs run promotions for every product at the same time, so this one is picked by name rather than trusted
    // to be the best; it covers this product, so it is offered.
    await pickOffer(page, code);
    await expect(await offerCard(page, code)).toContainText('Covers your whole bag');
    await expect(amountOf(summary(page), 'Voucher')).toContainText('100,000');
    expect(digits(await summary(page).locator('.summary-total').textContent())).toBe(920_000n);
    await expect(page.locator('.cart-line').first()).toContainText('Saves');
    for (const [label, value] of [['Recipient', ADDRESS.recipient], ['Phone number', ADDRESS.phone], ['Province / City', ADDRESS.province], ['Ward', ADDRESS.ward], ['Street address', ADDRESS.addressLine]] as const)
      await page.getByLabel(label, { exact: true }).fill(value);
    await reviewOrder(page);
    const placed = page.waitForResponse((r: any) => r.url().endsWith('/api/commands') && r.request().postDataJSON()?.command === 'place_order');
    s.orderId = await placeFromReview(page);
    const body = (await placed).request().postDataJSON();
    expect(body.input.promotionCode).toBe(code);
    expect(await promoRow(await as('owner'))).toMatchObject({ used_count: 0, held_count: 1 });
  });

  test('[X07-003] khách khác khi lượt đang bị giữ: ưu đãi hiện "đã hết lượt", không chọn được, giá không giảm', async ({ page, context }) => {
    const q = await other.actor.raw('POST', '/api/quote', { items: [{ variantId: p.variantId, quantity: 1, care: false }], points: 0, creditVnd: '0', promotionCode: code });
    expect(q.status, JSON.stringify(q.body)).toBe(409);
    await signIn(context, other.email, other.password);
    await seedBrowserCart(page, [{ variantId: p.variantId, quantity: 1 }]);
    await goto(page, '/en/checkout');
    await noOffer(page);
    const offer = await offerCard(page, code);
    await expect(offer.locator('input')).toBeDisabled();
    await expect(offer).toContainText('This offer has run out');
    expect(digits(await summary(page).locator('.summary-total').textContent())).toBe(1_020_000n);
  });

  test('[X07-004] đơn có mã được duyệt, giao, thu COD 920.000 ₫: lượt chuyển sang "đã dùng"; mã vẫn hết lượt, khách khác mua không mã thì giá đủ', async ({ as }) => {
    await confirmAndHandoff(s.orderId);
    await deliver(s.orderId);
    const order = await c.actor.get('/api/orders/' + s.orderId);
    expect(order.order.order_status).toBe('completed');
    expect(order.receipts.map((r: any) => String(r.amount_vnd))).toEqual(['920000']);
    expect(await promoRow(await as('owner'))).toMatchObject({ used_count: 1, held_count: 0 });
    expect(String((await quote(other, [{ variantId: p.variantId, quantity: 1 }])).discountVnd)).toBe('0');
    const q = await other.actor.raw('POST', '/api/quote', { items: [{ variantId: p.variantId, quantity: 1, care: false }], points: 0, creditVnd: '0', promotionCode: code });
    expect(q.status).toBe(409);
  });
});
