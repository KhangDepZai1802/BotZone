// X06 Nhập hàng → lô → có hàng trên web — see cases/cross/X06-nhap-hang-len-web.md
// O tạo mẫu và phiên bản → C xuất bản → O mở bán → K lập phiếu → O duyệt → K nhận một phần → web có hàng → khách đặt
// → K bàn giao trừ đúng lô → K nhận nốt. The product opens in English only (fixtures/goods.ts explains why).
import { test, expect, goto, signIn } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, placeOrder, type Customer } from '../fixtures/data';
import { vnToday } from '../fixtures/admin';
import { newProduct, openInEnglish, draftPurchase, purchaseRow, lotRow, adminAvailable, webVariant, type TestProduct } from '../fixtures/goods';

test.describe.configure({ mode: 'serial' });
let c: Customer;
let p: TestProduct;
const s = { purchaseId: '', code: '', lineId: '', lot1: '', orderId: '' };
test.beforeAll(async () => { c = await newCustomer({ tag: 'x06' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

async function productPage(page: any) {
  await goto(page, `/en/products/${p.slug}`);
  return { stock: page.locator('.stock-label'), add: page.getByTestId('add-to-bag') };
}

test.describe('X06 Nhập hàng → lô → có hàng trên web', () => {
  test('[X06-001] O tạo mẫu và phiên bản, C xuất bản bản EN, O mở bán: web có sản phẩm nhưng "hết hàng", nút thêm vào giỏ khóa', async ({ page }) => {
    p = await newProduct({ label: 'Nhập lên web', priceVnd: '1290000' });
    await openInEnglish(p);
    expect((await webVariant(p.sku, 'en'))?.v).toMatchObject({ priceVnd: '1290000', available: 0 });
    const ui = await productPage(page);
    await expect(page.locator('h1')).toHaveText(p.nameEn);
    await expect(ui.stock).toHaveText('Out of stock · No pre-orders');
    await expect(ui.add).toBeDisabled();
  });

  test('[X06-002] K lập phiếu 4 cái, O duyệt: phiếu "đã duyệt" nhưng web vẫn hết hàng (chưa nhận hàng thì chưa bán)', async ({ page, as }) => {
    const k = await as('warehouse');
    const po = await draftPurchase(k, [{ variantId: p.variantId, quantity: 4, unitCostVnd: '840000' }]);
    Object.assign(s, { purchaseId: po.purchaseId, code: po.code, lineId: po.lines[0].id });
    expect((await (await as('owner')).command('approve_purchase', { purchaseId: s.purchaseId })).status).toBe('approved');
    expect(await adminAvailable(k, p.sku)).toBe(0);
    const ui = await productPage(page);
    await expect(ui.stock).toHaveText('Out of stock · No pre-orders');
  });

  test('[X06-003] K nhận 3/4: lô 3 cái đúng giá nhập; web "In stock · 3 available"; khách thêm được vào giỏ', async ({ page, context, as }) => {
    const r = await (await as('warehouse')).command('receive_goods', { purchaseId: s.purchaseId, items: [{ purchaseOrderItemId: s.lineId, quantity: 3 }] });
    expect(r.status).toBe('part_received');
    s.lot1 = r.lotIds[0];
    expect(await lotRow(await as('owner'), s.lot1)).toMatchObject({ sku: p.sku, qty_on_hand: 3, qty_reserved: 0, unit_cost_vnd: '840000' });
    expect((await webVariant(p.sku, 'en'))?.v.available).toBe(3);
    await signIn(context, c.email, c.password);
    const ui = await productPage(page);
    await expect(ui.stock).toHaveText('In stock · 3 available');
    await expect(ui.add).toBeEnabled();
    await ui.add.click();
    await expect.poll(async () => (await c.actor.get('/api/cart')).items, { timeout: 15_000 })
      .toEqual([expect.objectContaining({ variantId: p.variantId, quantity: 1 })]);
  });

  test('[X06-004] khách không đặt quá số có (4 > 3); đặt 2 thì lô giữ 2, web còn 1', async ({ page }) => {
    const tooMany = [{ variantId: p.variantId, quantity: 4 }];
    const q = await c.actor.raw('POST', '/api/quote', { items: tooMany.map(i => ({ ...i, care: false })), points: 0, creditVnd: '0', promotionCode: '' });
    if (q.status === 200) await expectRejected(placeOrder(c, tooMany), 409);
    else expect(q.status, JSON.stringify(q.body)).toBe(409);
    const placed = await placeOrder(c, [{ variantId: p.variantId, quantity: 2 }]);
    s.orderId = placed.orderId;
    expect((await webVariant(p.sku, 'en'))?.v.available).toBe(1);
    const ui = await productPage(page);
    await expect(ui.stock).toHaveText('In stock · 1 available');
  });

  test('[X06-005] D duyệt, K bàn giao: trừ đúng lô (còn 1, không giữ); báo cáo tồn của K khớp', async ({ as }) => {
    await (await as('order')).command('confirm_order', { orderId: s.orderId });
    const k = await as('warehouse');
    const h = await k.command('handoff', { orderId: s.orderId });
    expect(h.invoiceNo).toMatch(/^BZ-HD-\d{8}$/);
    expect(await lotRow(k, s.lot1)).toMatchObject({ qty_on_hand: 1, qty_reserved: 0 });
    const report = await k.get(`/api/admin/reports/operations?kind=inventory&from=${vnToday()}&to=${vnToday(1)}&q=${encodeURIComponent(p.sku)}`);
    const rows = report.rows.filter((r: any) => r.sku === p.sku);
    expect(rows.map((r: any) => [r.id, r.available, r.reserved])).toEqual([[s.lot1, 1, 0]]);
    expect((await webVariant(p.sku, 'en'))?.v.available).toBe(1);
  });

  test('[X06-006] K nhận nốt 1: phiếu "đã nhận đủ", lô thứ hai; web còn 2', async ({ page, as }) => {
    const k = await as('warehouse');
    const r = await k.command('receive_goods', { purchaseId: s.purchaseId, items: [{ purchaseOrderItemId: s.lineId, quantity: 1 }] });
    expect(r.status).toBe('received');
    expect(r.lotIds[0]).not.toBe(s.lot1);
    const row = await purchaseRow(k, s.code);
    expect(row.lines[0]).toMatchObject({ ordered: 4, received: 4, remaining: 0 });
    expect(row.receipts).toHaveLength(2);
    expect(await adminAvailable(k, p.sku)).toBe(2);
    const ui = await productPage(page);
    await expect(ui.stock).toHaveText('In stock · 2 available');
  });
});
