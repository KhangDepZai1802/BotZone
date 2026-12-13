// X01 Đơn COD xuyên vai trò — see cases/cross/X01-don-cod.md
// web (khách đặt qua checkout) → D duyệt → K bàn giao, hóa đơn → D giao hàng → D thu COD → khách thấy hóa đơn; O đọc nhật ký.
import { test, expect, goto, signIn } from '../fixtures/test';
import { newCustomer, variantBySku, seedBrowserCart, adminRows, statusQuery, orderNo, collect, ADDRESS, type Customer } from '../fixtures/data';

test.describe.configure({ mode: 'serial' });
let c: Customer;
const s: { orderId: string; no: string; total: string; invoiceId: string; invoiceNo: string } = { orderId: '', no: '', total: '', invoiceId: '', invoiceNo: '' };
test.beforeAll(async () => { c = await newCustomer({ tag: 'x01' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

async function openOrder(page: any, context: any) {
  await signIn(context, c.email, c.password);
  await goto(page, '/vi/orders/' + s.orderId);
}

test.describe('X01 Đơn COD xuyên vai trò', () => {
  test('[X01-001] khách đặt đơn COD qua checkout; đơn vào hàng chờ xử lý của D với đúng tổng tiền', async ({ page, context, as }) => {
    await signIn(context, c.email, c.password);
    const { v } = await variantBySku('AIRTAG1-DEMO');
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 2 }]);
    await goto(page, '/vi/checkout');
    for (const [label, value] of [['Người nhận', ADDRESS.recipient], ['Số điện thoại', ADDRESS.phone], ['Tỉnh / Thành phố', ADDRESS.province], ['Phường / Xã', ADDRESS.ward], ['Số nhà, tên đường', ADDRESS.addressLine]] as const)
      await page.getByLabel(label, { exact: true }).fill(value);
    await page.getByRole('button', { name: 'Rà soát đơn hàng', exact: true }).click();
    await page.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true }).click();
    await page.waitForURL(/\/vi\/orders\/[0-9a-f-]+$/);
    s.orderId = page.url().split('/').at(-1)!;
    s.no = await orderNo(c.actor, s.orderId);
    await expect(page.locator('main')).toContainText('Chờ xử lý');
    const d = await as('order');
    const row = (await adminRows(d, 'orders', s.no))[0];
    expect([row.order_status, row.payment_method, row.customer_id]).toEqual(['pending', 'cod', c.userId]);
    expect(row.total_vnd).toBe('1230000'); // 2 × 600.000 ₫ + 30.000 ₫ giao hàng
    s.total = row.total_vnd;
    expect((await adminRows(d, 'orders', statusQuery('pending'))).some(r => r.id === s.orderId)).toBe(true);
  });

  test('[X01-002] D duyệt: khách thấy "Đã xác nhận"; K thấy đơn cần bàn giao nhưng không thấy tiền', async ({ page, context, as }) => {
    await (await as('order')).command('confirm_order', { orderId: s.orderId });
    await openOrder(page, context);
    await expect(page.locator('main')).toContainText('Đã xác nhận');
    const k = await as('warehouse');
    const row = (await adminRows(k, 'orders', s.no))[0];
    expect(row.order_status).toBe('confirmed');
    expect(row).not.toHaveProperty('total_vnd');
  });

  test('[X01-003] K bàn giao: hóa đơn phát hành; khách thấy hóa đơn trong tài khoản; D tra được hóa đơn', async ({ page, context, as }) => {
    const h = await (await as('warehouse')).command('handoff', { orderId: s.orderId });
    s.invoiceId = h.invoiceId; s.invoiceNo = h.invoiceNo;
    await openOrder(page, context);
    await expect(page.locator('main')).toContainText('Đã bàn giao vận chuyển');
    await goto(page, '/vi/account?tab=invoices');
    await expect(page.getByRole('link').filter({ hasText: s.invoiceNo })).toBeVisible();
    const found = await (await as('order')).post('/api/admin/invoices/search', { quickSearch: s.invoiceNo });
    expect([found.matchedCount, found.items[0]?.grandTotalVnd, found.items[0]?.paymentStatus]).toEqual([1, s.total, 'unpaid']);
  });

  test('[X01-004] D cập nhật đang giao rồi đã giao: khách thấy hành trình; COD chưa thu nên đơn chưa hoàn tất', async ({ page, context, as }) => {
    const d = await as('order');
    for (const status of ['in_transit', 'delivered']) await d.command('shipment_event', { orderId: s.orderId, status });
    await openOrder(page, context);
    await expect(page.getByRole('heading', { name: 'Hành trình giao hàng' })).toBeVisible();
    expect((await c.actor.get('/api/orders/' + s.orderId)).order.order_status).toBe('handed_off');
  });

  test('[X01-005] D thu COD: đơn hoàn tất trên web; hóa đơn đã thu đủ; khách tải được PDF hóa đơn của mình', async ({ page, context, as }) => {
    const { attempt } = await collect(await as('order'), s.orderId);
    expect(attempt.amountVnd).toBe(s.total);
    await openOrder(page, context);
    await expect(page.locator('main')).toContainText('Hoàn tất');
    const inv = await c.actor.get('/api/invoices/' + s.invoiceId);
    expect([inv.invoice.receivedVnd, inv.invoice.paymentStatus]).toEqual([s.total, 'paid']);
    const ex = await c.actor.post('/api/invoices/exports', { kind: 'detail', invoiceId: s.invoiceId, formats: ['pdf'] });
    const pdf = await c.actor.http.get(ex.links.pdf);
    expect(pdf.status()).toBe(200);
    expect((await pdf.body()).subarray(0, 4).toString()).toBe('%PDF');
  });

  test('[X01-006] O đọc nhật ký đơn: đủ chuỗi đặt → duyệt → bàn giao → giao → thu, đúng người làm từng bước', async ({ as }) => {
    const o = await as('owner');
    const log = await o.get(`/api/admin/data/audit?q=${encodeURIComponent(s.no)}&pageSize=50`);
    const chain = [...log.rows].reverse().map((r: any) => `${r.action}:${r.actor_role}`);
    expect(chain).toEqual(expect.arrayContaining(['place_order:customer', 'confirm_order:order_staff', 'handoff:warehouse_staff', 'record_payment:order_staff']));
    expect(chain.filter(x => x.startsWith('shipment_event'))).toEqual(['shipment_event:order_staff', 'shipment_event:order_staff']);
    const order = (x: string) => chain.findIndex(c => c.startsWith(x));
    expect(order('place_order')).toBeLessThan(order('confirm_order'));
    expect(order('confirm_order')).toBeLessThan(order('handoff'));
    expect(order('handoff')).toBeLessThan(order('record_payment'));
  });
});
