// 17 Thống kê hóa đơn, tầng A — see cases/admin/17-thong-ke.md
// Invoices of this file are confirmed by nv02 ("order2"); no other file makes nv02 the responsible staff of an invoice.
import { test, expect } from '../fixtures/test';
import { expectRejected, type Actor } from '../fixtures/api';
import { newCustomer, placeOrder, variantBySku, actorId, collect, type Customer } from '../fixtures/data';
import { expectMatrix, postProbe, vnToday } from '../fixtures/admin';

let c: Customer;
let variantId: string;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a17' }); variantId = (await variantBySku('AIRTAG1-DEMO')).v.id; });
test.afterAll(async () => { await c?.actor.dispose(); });

const window = () => ({ fromInclusive: vnToday(), toExclusive: vnToday(1) });
const report = (a: Actor, o: Record<string, unknown> = {}) =>
  a.post('/api/admin/reports/invoices', { query: window(), groupBy: 'period', granularity: 'month', metric: 'issued', ...o });

/** Order confirmed by nv02 and handed off by K: an invoice whose responsible staff is nv02. */
async function nv02Invoice(as: (r: any) => Promise<Actor>, qty = 1) {
  const { orderId } = await placeOrder(c, [{ variantId, quantity: qty }]);
  await (await as('order2')).command('confirm_order', { orderId });
  const h = await (await as('warehouse')).command('handoff', { orderId });
  return { orderId, invoiceId: h.invoiceId as string };
}

test.describe('17 Thống kê hóa đơn', () => {
  test('[ADM-17-A-001] ma trận quyền: thống kê chỉ O và D đọc được', async ({ as }) => {
    await expectMatrix('reports/invoices', as, ['owner', 'order'], postProbe('/api/admin/reports/invoices', { query: window() }), c.actor);
  });

  test('[ADM-17-A-002] D chỉ thấy hóa đơn mình phụ trách; O thấy tất cả', async ({ as }) => {
    const inv = await nv02Invoice(as);
    const ids = async (role: string) => (await report(await as(role as any))).invoiceIds as string[];
    expect(await ids('order2')).toContain(inv.invoiceId);
    expect(await ids('order')).not.toContain(inv.invoiceId);
    expect(await ids('owner')).toContain(inv.invoiceId);
    // nv01's report holds only nv01's invoices.
    const nv01 = await actorId(await as('order'));
    const list = await (await as('owner')).post('/api/admin/invoices/search', { pageSize: 100, fromInclusive: vnToday(), toExclusive: vnToday(1) });
    const foreign = list.items.filter((i: any) => i.responsibleStaffId !== nv01).map((i: any) => i.id);
    const mine = await ids('order');
    expect(mine.filter(id => foreign.includes(id))).toEqual([]);
  });

  test('[ADM-17-A-003] D không xem được thống kê theo nhân viên khác (403); theo chính mình thì được', async ({ as }) => {
    const d = await as('order');
    await expectRejected(report(d, { groupBy: 'staff', dimensionId: await actorId(await as('order2')) }), 403, 'FORBIDDEN');
    const own = await report(d, { groupBy: 'staff', dimensionId: await actorId(d) });
    expect(own.rows.every((r: any) => r.dimensionId === null || r.dimensionId === own.rows[0].dimensionId)).toBe(true);
  });

  test('[ADM-17-A-004] tổng thống kê bằng tổng các dòng và bằng tập hóa đơn nguồn mở từ thống kê (cùng kỳ, cùng nhân viên)', async ({ as }) => {
    await nv02Invoice(as, 2);
    const d2 = await as('order2');
    const id = await actorId(d2);
    const r = await report(d2);
    const sum = r.rows.reduce((n: bigint, x: any) => n + BigInt(x.totalVnd), 0n);
    expect(String(sum)).toBe(r.totalVnd);
    // Drill-down: the invoice list with the same window and the staff condition of the report.
    const source = await d2.post('/api/admin/invoices/search', { ...window(), pageSize: 100, filter: { kind: 'rule', field: 'responsibleStaffId', op: '=', value: id } });
    expect([source.matchedCount, source.matchedTotalVnd]).toEqual([r.invoiceIds.length, r.totalVnd]);
    expect(source.items.map((i: any) => i.id).sort()).toEqual([...r.invoiceIds].sort());
  });

  test('[ADM-17-A-005] chỉ tiêu "Đã thu": thu COD làm tăng đúng số tiền đã thu trong kỳ', async ({ as }) => {
    const d2 = await as('order2');
    const before = BigInt((await report(d2, { metric: 'receipts' })).totalVnd);
    const inv = await nv02Invoice(as);
    for (const status of ['in_transit', 'delivered']) await d2.command('shipment_event', { orderId: inv.orderId, status });
    const { attempt } = await collect(d2, inv.orderId);
    const after = await report(d2, { metric: 'receipts' });
    expect(BigInt(after.totalVnd) - before).toBe(BigInt(attempt.amountVnd));
    expect(after.invoiceIds).toContain(inv.invoiceId);
    expect(BigInt(after.rows.reduce((n: bigint, x: any) => n + BigInt(x.cashDemoVnd), 0n))).toBe(BigInt(after.totalVnd));
  });

  test('[ADM-17-A-006] theo SKU: số lượng và giá trị dòng tăng đúng theo hóa đơn mới', async ({ as }) => {
    const d2 = await as('order2');
    const q = { groupBy: 'product', productLevel: 'sku', dimensionId: variantId };
    const before = await report(d2, q);
    const qty = (r: any) => r.rows.reduce((n: number, x: any) => n + x.quantity, 0);
    await nv02Invoice(as, 3);
    const after = await report(d2, q);
    expect(qty(after) - qty(before)).toBe(3);
    expect(BigInt(after.totalVnd) - BigInt(before.totalVnd)).toBe(3n * 600_000n);
  });

  test('[ADM-17-A-007] tham số sai bị từ chối 400', async ({ as }) => {
    const o = await as('owner');
    await expectRejected(report(o, { groupBy: 'customer' }), 400);
    await expectRejected(report(o, { metric: 'profit' }), 400);
    await expectRejected(report(o, { query: { fromInclusive: vnToday(1), toExclusive: vnToday() } }), 400);
    await expectRejected(report(o, { groupBy: 'product', dimensionId: 'khong-phai-guid' }), 400);
  });
});
