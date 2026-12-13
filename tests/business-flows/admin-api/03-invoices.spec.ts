// 03 Hóa đơn, tầng A — see cases/admin/03-hoa-don.md
import { test, expect } from '../fixtures/test';
import { expectRejected, type Actor } from '../fixtures/api';
import { newCustomer, placeOrder, variantBySku, collect, confirmAndHandoff, type Customer } from '../fixtures/data';
import { expectMatrix, getProbe, postProbe } from '../fixtures/admin';

let c: Customer;
let airtag: string, ap3: string;
test.beforeAll(async () => {
  c = await newCustomer({ tag: 'a03' });
  airtag = (await variantBySku('AIRTAG1-DEMO')).v.id;
  ap3 = (await variantBySku('AP3-DEMO')).v.id;
});
test.afterAll(async () => { await c?.actor.dispose(); });

async function issued(items = [{ variantId: airtag, quantity: 1 }]) {
  const { orderId } = await placeOrder(c, items);
  const h = await confirmAndHandoff(orderId);
  return { orderId, invoiceId: h.invoiceId as string, invoiceNo: h.invoiceNo as string };
}
const search = (a: Actor, query: any) => a.post('/api/admin/invoices/search', query);

async function download(a: Actor, link: string) {
  const r = await a.http.get(link);
  return { status: r.status(), type: r.headers()['content-type'] ?? '', bytes: await r.body() };
}

test.describe('03 Hóa đơn', () => {
  test('[ADM-03-A-001] ma trận quyền: tra cứu, chi tiết, xuất tệp hóa đơn', async ({ as }) => {
    const inv = await issued();
    const other = await newCustomer({ tag: 'a03b' });
    try {
      await expectMatrix('invoices/search', as, ['owner', 'order'], postProbe('/api/admin/invoices/search', { pageSize: 1 }), other.actor);
      await expectMatrix('invoices/{id}', as, ['owner', 'order'], getProbe('/api/invoices/' + inv.invoiceId));
      // Another customer gets "not found in your scope" (404) or 403: either way nothing leaks.
      expect([403, 404]).toContain((await other.actor.raw('GET', '/api/invoices/' + inv.invoiceId)).status);
      await expectMatrix('invoices/exports list', as, ['owner', 'order'], postProbe('/api/invoices/exports', { kind: 'list', formats: ['xlsx'], query: { quickSearch: inv.invoiceNo } }), other.actor);
      // The buyer reads its own invoice.
      expect((await c.actor.get('/api/invoices/' + inv.invoiceId)).invoice.invoiceNo).toBe(inv.invoiceNo);
    } finally { await other.actor.dispose(); }
  });

  test('[ADM-03-A-002] hóa đơn mới tra được theo số; tổng bằng tổng đơn; chưa thu rồi đã thu sau khi thu COD', async ({ as }) => {
    const inv = await issued();
    const d = await as('order');
    const order = (await d.get('/api/orders/' + inv.orderId)).order;
    for (const role of ['owner', 'order'] as const) {
      const r = await search(await as(role), { quickSearch: inv.invoiceNo });
      expect.soft(r.matchedCount, role).toBe(1);
      expect.soft(r.matchedTotalVnd, role).toBe(String(order.total_vnd));
      const row = r.items[0];
      expect.soft(row.grandTotalVnd).toBe(String(order.total_vnd));
      expect.soft(row.staffName).toBe('Nhân viên 01');
      expect.soft(row.paymentStatus).toBe('unpaid');
      expect.soft(row.customerName).toBe(c.name);
    }
    await d.command('shipment_event', { orderId: inv.orderId, status: 'in_transit' });
    await d.command('shipment_event', { orderId: inv.orderId, status: 'delivered' });
    await collect(d, inv.orderId);
    const after = await search(d, { quickSearch: inv.invoiceNo });
    expect(after.items[0].paymentStatus).toBe('paid');
    const detail = await d.get('/api/invoices/' + inv.invoiceId);
    expect(detail.invoice.receivedVnd).toBe(String(order.total_vnd));
    expect(detail.receipts).toHaveLength(1);
  });

  test('[ADM-03-A-003] chi tiết hóa đơn khớp từng dòng của đơn; máy có serial ghi đúng serial đã xuất', async ({ as }) => {
    const inv = await issued([{ variantId: ap3, quantity: 1 }, { variantId: airtag, quantity: 2 }]);
    const o = await as('owner');
    const order = await o.get('/api/orders/' + inv.orderId);
    const detail = await o.get('/api/invoices/' + inv.invoiceId);
    expect(detail.items).toHaveLength(order.items.length);
    for (const item of order.items) {
      const line = detail.items.find((x: any) => x.orderItemId === item.id);
      expect.soft(line, item.line_no).toBeTruthy();
      if (!line) continue;
      expect.soft([line.lineType, line.quantity, line.unitPriceVnd, line.netAmountVnd]).toEqual([item.line_type, item.quantity, String(item.unit_price_vnd), String(item.net_amount_vnd)]);
    }
    const serials = order.units.filter((u: any) => u.inventory_unit_id).flatMap((u: any) => u.identifiers.map((i: any) => i.value));
    expect(serials.length).toBeGreaterThan(0);
    const apLine = detail.items.find((x: any) => x.variantId === ap3);
    for (const s of apLine.serials) expect(serials.map((x: string) => x.toUpperCase())).toContain(s.toUpperCase());
    expect(apLine.serials.length).toBe(1);
    const sum = detail.items.reduce((n: bigint, x: any) => n + BigInt(x.netAmountVnd), 0n);
    expect(String(sum)).toBe(detail.invoice.grandTotalVnd);
  });

  test('[ADM-03-A-004] hóa đơn nháp: không có số, không lẫn vào sổ đã phát hành; bàn giao phát hành chính bản nháp đó', async ({ as, orders }) => {
    const { orderId } = await placeOrder(c, [{ variantId: airtag, quantity: 1 }]); orders.push(orderId);
    const d = await as('order');
    await d.command('confirm_order', { orderId });
    const draft = await d.command('create_invoice_draft', { orderId });
    expect(draft.lifecycle).toBe('draft');
    expect(draft.invoice_no ?? null).toBeNull();
    const filter = { kind: 'rule', field: 'customerId', op: '=', value: c.userId };
    const issuedList = await search(d, { filter });
    expect(issuedList.items.some((i: any) => i.id === draft.id)).toBe(false);
    const drafts = await search(d, { filter, lifecycle: 'draft' });
    expect(drafts.items.map((i: any) => i.id)).toContain(draft.id);
    const h = await (await as('warehouse')).command('handoff', { orderId });
    expect(h.invoiceId).toBe(draft.id);
    expect((await d.get('/api/invoices/' + draft.id)).invoice.lifecycle).toBe('issued');
  });

  test('[ADM-03-A-005] xuất chi tiết một hóa đơn ra XLSX và PDF; nhân viên khác không tải được tệp của người khác', async ({ as }) => {
    const inv = await issued();
    const o = await as('owner'), d = await as('order');
    const ex = await o.post('/api/invoices/exports', { kind: 'detail', invoiceId: inv.invoiceId, formats: ['xlsx', 'pdf'] });
    expect(ex.rowCount).toBe(1);
    const detail = await o.get('/api/invoices/' + inv.invoiceId);
    expect(ex.totalVnd).toBe(detail.invoice.grandTotalVnd);
    const pdf = await download(o, ex.links.pdf), xlsx = await download(o, ex.links.xlsx);
    expect([pdf.status, xlsx.status]).toEqual([200, 200]);
    expect(pdf.bytes.subarray(0, 4).toString()).toBe('%PDF');
    expect(xlsx.bytes.subarray(0, 2).toString()).toBe('PK');
    expect((await download(d, ex.links.pdf)).status).toBe(404);
  });

  test('[ADM-03-A-006] xuất danh sách theo bộ lọc: số dòng và tổng khớp tra cứu', async ({ as }) => {
    const a = await issued(), b = await issued();
    const d = await as('order');
    const query = { filter: { kind: 'rule', field: 'customerId', op: '=', value: c.userId } };
    const list = await search(d, { ...query, pageSize: 100 });
    expect(list.items.map((i: any) => i.id)).toEqual(expect.arrayContaining([a.invoiceId, b.invoiceId]));
    const ex = await d.post('/api/invoices/exports', { kind: 'list', query, formats: ['xlsx'] });
    expect([ex.rowCount, ex.totalVnd]).toEqual([list.matchedCount, list.matchedTotalVnd]);
    const file = await download(d, ex.links.xlsx);
    expect(file.status).toBe(200);
    expect(file.bytes.subarray(0, 2).toString()).toBe('PK');
  });

  test('[ADM-03-A-007] điều kiện tra cứu sai bị từ chối 400', async ({ as }) => {
    const d = await as('order');
    for (const bad of [
      { filter: { kind: 'rule', field: 'orderStatus', op: '=', value: 'x' } },
      { lifecycle: 'void' },
      { quickSearch: 'x'.repeat(301) },
      { filter: { kind: 'rule', field: 'paymentStatus', op: '=', value: 'lost' } },
    ]) await expectRejected(search(d, bad), 400);
  });
});
