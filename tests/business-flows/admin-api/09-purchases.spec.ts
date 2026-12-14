// 09 Nhập hàng, tầng A — see cases/admin/09-nhap-hang.md
// Every test buys for its own hidden products, so counts are exact even with parallel files.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected, staff } from '../fixtures/api';
import { newCustomer, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { newProduct, draftPurchase, purchaseRow, lotRow, lotUnits, adminAvailable, serials, supplierId, type TestProduct } from '../fixtures/goods';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a09' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

/** One quantity product and one device product, with an approved two-line purchase (5 and 3). */
async function approvedTwoLines(o: any, k: any) {
  const acc = await newProduct({ label: 'Phụ kiện 09' });
  const dev = await newProduct({ label: 'Thiết bị 09', tracking: 'serialized' });
  const po = await draftPurchase(k, [{ variantId: acc.variantId, quantity: 5, unitCostVnd: '120000' }, { variantId: dev.variantId, quantity: 3, unitCostVnd: '4200000' }]);
  await o.command('approve_purchase', { purchaseId: po.purchaseId });
  const line = (p: TestProduct) => po.lines.find((l: any) => l.variantId === p.variantId).id as string;
  return { acc, dev, po, accLine: line(acc), devLine: line(dev) };
}

test.describe('09 Nhập hàng', () => {
  test('[ADM-09-A-001] ma trận quyền: O/K lập phiếu, chỉ O duyệt, chỉ K nhận hàng; O/K đọc phiếu', async ({ as }) => {
    await expectMatrix('create_purchase', as, ['owner', 'warehouse'], commandProbe('create_purchase'), c.actor);
    await expectMatrix('approve_purchase', as, ['owner'], commandProbe('approve_purchase', { purchaseId: randomUUID() }), c.actor);
    await expectMatrix('receive_goods', as, ['warehouse'], commandProbe('receive_goods', { purchaseId: randomUUID() }), c.actor);
    await expectMatrix('GET admin/data/purchases', as, ['owner', 'warehouse'], getProbe('/api/admin/data/purchases?pageSize=1'), c.actor);
  });

  test('[ADM-09-A-002] K lập phiếu hai dòng: nháp, mã PO-…, dòng có Đặt/Đã nhận/Còn; K không thấy giá nhập, O thấy', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const acc = await newProduct({ label: 'Phụ kiện 09' }), dev = await newProduct({ label: 'Thiết bị 09', tracking: 'serialized' });
    const r = await k.command('create_purchase', { supplierId: await supplierId(k), items: [{ variantId: acc.variantId, quantity: 5, unitCostVnd: '120000' }, { variantId: dev.variantId, quantity: 3, unitCostVnd: '4200000' }] });
    expect(r).toMatchObject({ status: 'draft', lineCount: 2 });
    expect(r.code).toMatch(/^PO-\d{12}-[0-9A-F]{8}$/);
    const kr = await purchaseRow(k, r.code), or = await purchaseRow(o, r.code);
    expect(kr).toMatchObject({ status: 'draft', supplier_code: 'DEMO-SUPPLIER', created_by: 'demo-warehouse', created_by_role: 'warehouse_staff', approved_by: null, receipts: [] });
    const lineOf = (row: any, p: TestProduct) => row.lines.find((l: any) => l.variantId === p.variantId);
    expect(lineOf(kr, acc)).toMatchObject({ sku: acc.sku, tracking: 'quantity', ordered: 5, received: 0, remaining: 5 });
    expect(lineOf(kr, dev)).toMatchObject({ sku: dev.sku, tracking: 'serialized', ordered: 3, received: 0, remaining: 3 });
    expect(JSON.stringify(kr)).not.toContain('unitCostVnd');
    expect(lineOf(or, acc).unitCostVnd).toBe('120000');
    expect(lineOf(or, dev).unitCostVnd).toBe('4200000');
  });

  test('[ADM-09-A-003] lập phiếu sai bị từ chối: hai dòng cùng SKU, số lượng 0, SKU ngừng bán, giá âm, phiếu rỗng, NCC không có', async ({ as }) => {
    const k = await as('warehouse'), o = await as('owner');
    const p = await newProduct({ label: 'Sai 09' }), stopped = await newProduct({ label: 'Ngừng 09' });
    await o.command('update_variant', { variantId: stopped.variantId, priceVnd: '990000', active: false, careFeeVnd: null, standardWarrantyMonths: 12 });
    const sup = await supplierId(k);
    const line = (more: Record<string, unknown> = {}) => ({ variantId: p.variantId, quantity: 1, unitCostVnd: '1000', ...more });
    await expectRejected(k.command('create_purchase', { supplierId: sup, items: [line(), line({ quantity: 2 })] }), 400, 'DUPLICATE_SKU');
    await expectRejected(k.command('create_purchase', { supplierId: sup, items: [line({ quantity: 0 })] }), 400, 'VALIDATION_ERROR');
    await expectRejected(k.command('create_purchase', { supplierId: sup, items: [line({ variantId: stopped.variantId })] }), 409, 'SKU_INACTIVE');
    await expectRejected(k.command('create_purchase', { supplierId: sup, items: [line({ unitCostVnd: '-5' })] }), 400, 'VALIDATION_ERROR');
    await expectRejected(k.command('create_purchase', { supplierId: sup, items: [line({ unitCostVnd: 1000 })] }), 400, 'VALIDATION_ERROR');
    await expectRejected(k.command('create_purchase', { supplierId: sup, items: [] }), 400, 'VALIDATION_ERROR');
    await expectRejected(k.command('create_purchase', { supplierId: randomUUID(), items: [line()] }), 404, 'NOT_FOUND');
    const mine = (await k.get(`/api/admin/data/purchases?q=${p.sku}&pageSize=20`)).rows;
    expect(mine, 'no purchase was written').toEqual([]);
  });

  test('[ADM-09-A-004] duyệt: K không nhận phiếu nháp; O duyệt ghi người duyệt; duyệt lần hai bị 409', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Duyệt 09' });
    const po = await draftPurchase(k, [{ variantId: p.variantId, quantity: 2 }]);
    await expectRejected(k.command('receive_goods', { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: po.lines[0].id, quantity: 1 }] }), 409, 'PURCHASE_STATE');
    expect(await o.command('approve_purchase', { purchaseId: po.purchaseId })).toEqual({ purchaseId: po.purchaseId, status: 'approved' });
    expect(await purchaseRow(k, po.code)).toMatchObject({ status: 'approved', approved_by: 'demo-owner', approved_by_role: 'owner', approved_at: expect.any(String) });
    await expectRejected(o.command('approve_purchase', { purchaseId: po.purchaseId }), 409, 'PURCHASE_STATE');
  });

  test('[ADM-09-A-005] nhận nhiều lần: 2/5 → nhận một phần, lô 2; 3/5 → đã nhận đủ; khả dụng tăng đúng; phiếu đủ không nhận thêm', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const { acc, po, accLine } = await approvedTwoLines(o, k);
    const first = await k.command('receive_goods', { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: accLine, quantity: 2 }] });
    expect(first).toMatchObject({ status: 'part_received', lotIds: [expect.any(String)] });
    expect(first.receiptNo).toMatch(/^GR-\d{12}-[0-9A-F]{8}$/);
    expect(await lotRow(k, first.lotIds[0])).toMatchObject({ sku: acc.sku, qty_on_hand: 2, qty_reserved: 0 });
    expect(await adminAvailable(k, acc.sku)).toBe(2);
    let row = await purchaseRow(k, po.code);
    expect(row.lines.find((l: any) => l.id === accLine)).toMatchObject({ ordered: 5, received: 2, remaining: 3 });
    expect(row.receipts).toEqual([expect.objectContaining({ no: first.receiptNo, by: 'demo-warehouse', lines: [expect.objectContaining({ itemId: accLine, qty: 2, lotId: first.lotIds[0], serials: [] })] })]);
    const second = await k.command('receive_goods', { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: accLine, quantity: 3 }] });
    expect(second.status).toBe('part_received'); // the device line is still open
    expect(await adminAvailable(k, acc.sku)).toBe(5);
    await expectRejected(k.command('receive_goods', { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: accLine, quantity: 1 }] }), 409, 'RECEIPT_EXCEEDS_PURCHASE');
    row = await purchaseRow(k, po.code);
    expect(row.lines.find((l: any) => l.id === accLine)).toMatchObject({ received: 5, remaining: 0 });
    expect(row.receipts).toHaveLength(2);
  });

  test('[ADM-09-A-006] nhận thiết bị: đủ serial thì tạo máy; thiếu serial, serial trùng, IMEI sai, serial cho phụ kiện đều bị từ chối và không ghi gì', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const { dev, po, devLine, accLine } = await approvedTwoLines(o, k);
    const codes = serials(3, 'S09');
    const send = (items: any[]) => k.command('receive_goods', { purchaseId: po.purchaseId, items });
    await expectRejected(send([{ purchaseOrderItemId: devLine, quantity: 2, serials: [codes[0]] }]), 400, 'SERIAL_QUANTITY_MISMATCH');
    await expectRejected(send([{ purchaseOrderItemId: devLine, quantity: 2, serials: [codes[0], codes[0].toLowerCase()] }]), 400, 'DUPLICATE_IDENTIFIER');
    await expectRejected(send([{ purchaseOrderItemId: devLine, quantity: 1, serials: ['IMEI:3500000000001'] }]), 400, 'INVALID_IDENTIFIER');
    await expectRejected(send([{ purchaseOrderItemId: devLine, quantity: 1, serials: ['AB1'] }]), 400, 'INVALID_IDENTIFIER');
    await expectRejected(send([{ purchaseOrderItemId: accLine, quantity: 1, serials: [codes[2]] }]), 400, 'SERIAL_QUANTITY_MISMATCH');
    expect((await purchaseRow(k, po.code)).receipts, 'nothing received yet').toEqual([]);
    const ok = await send([{ purchaseOrderItemId: devLine, quantity: 2, serials: codes.slice(0, 2) }]);
    expect((await lotUnits(k, ok.lotIds[0])).map(u => u.name).sort()).toEqual(codes.slice(0, 2).map(s => s.toUpperCase()).sort());
    expect(await adminAvailable(k, dev.sku)).toBe(2);
    // A serial already in stock cannot come in again, even on another line.
    await expectRejected(send([{ purchaseOrderItemId: devLine, quantity: 1, serials: [codes[0]] }]), 409, 'DUPLICATE_IDENTIFIER');
    const last = await send([{ purchaseOrderItemId: devLine, quantity: 1, serials: ['IMEI:' + String(Date.now()).padStart(15, '9').slice(-15)] }]);
    expect(last.status).toBe('part_received');
    expect(await adminAvailable(k, dev.sku)).toBe(3);
  });

  test('[ADM-09-A-007] mất phản hồi khi nhận: cùng khóa trả cùng phiếu nhận, không tạo lô thứ hai', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const { acc, po, accLine } = await approvedTwoLines(o, k);
    const key = randomUUID(), input = { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: accLine, quantity: 4 }] };
    const first = await k.command('receive_goods', input, { key });
    expect(await k.command('receive_goods', input, { key })).toEqual(first);
    expect((await purchaseRow(k, po.code)).receipts).toHaveLength(1);
    expect(await adminAvailable(k, acc.sku)).toBe(4);
    // A new key with the same content is a new receipt: only 1 is left, so 4 is refused.
    await expectRejected(k.command('receive_goods', input), 409, 'RECEIPT_EXCEEDS_PURCHASE');
  });

  test('[ADM-09-A-008] hai phiên kho nhận cùng lúc phần còn lại: đúng một phiên được, tổng nhận không vượt số đặt', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const { acc, po, accLine } = await approvedTwoLines(o, k);
    const k2 = await staff('warehouse');
    try {
      const input = { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: accLine, quantity: 4 }] };
      const results = await Promise.all([k.tryCommand('receive_goods', input), k2.tryCommand('receive_goods', input)]);
      expect(results.map(r => r.status).sort()).toEqual([200, 409]);
      expect(results.find(r => r.status === 409)!.body.error.code).toBe('RECEIPT_EXCEEDS_PURCHASE');
    } finally { await k2.dispose(); }
    expect((await purchaseRow(k, po.code)).lines.find((l: any) => l.id === accLine)).toMatchObject({ received: 4, remaining: 1 });
    expect(await adminAvailable(k, acc.sku)).toBe(4);
  });

  test('[ADM-09-A-009] dòng của phiếu khác, hoặc một dòng gửi hai lần trong cùng lần nhận, bị từ chối', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const a = await approvedTwoLines(o, k), b = await approvedTwoLines(o, k);
    await expectRejected(k.command('receive_goods', { purchaseId: a.po.purchaseId, items: [{ purchaseOrderItemId: b.accLine, quantity: 1 }] }), 404, 'NOT_FOUND');
    await expectRejected(k.command('receive_goods', { purchaseId: a.po.purchaseId, items: [{ purchaseOrderItemId: a.accLine, quantity: 1 }, { purchaseOrderItemId: a.accLine, quantity: 1 }] }), 400, 'DUPLICATE_RECEIPT_LINE');
    expect((await purchaseRow(k, a.po.code)).receipts).toEqual([]);
  });

  test('[ADM-09-A-010] nhận đủ cả hai dòng trong một lần: phiếu "đã nhận", mỗi dòng một lô với đúng giá nhập', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const { acc, dev, po, accLine, devLine } = await approvedTwoLines(o, k);
    const r = await k.command('receive_goods', { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: accLine, quantity: 5 }, { purchaseOrderItemId: devLine, quantity: 3, serials: serials(3, 'F09') }] });
    expect(r.status).toBe('received');
    expect(r.lotIds).toHaveLength(2);
    const lots = await Promise.all(r.lotIds.map((id: string) => lotRow(o, id)));
    expect(lots.map((l: any) => [l.sku, l.qty_on_hand, l.unit_cost_vnd]).sort()).toEqual([[acc.sku, 5, '120000'], [dev.sku, 3, '4200000']].sort());
    expect((await purchaseRow(o, po.code)).status).toBe('received');
    await expectRejected(k.command('receive_goods', { purchaseId: po.purchaseId, items: [{ purchaseOrderItemId: accLine, quantity: 1 }] }), 409, 'PURCHASE_STATE');
  });

  test('[ADM-09-A-011] duyệt phiếu chứa SKU đã ngừng bán sau khi lập', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Ngừng sau 09' });
    const po = await draftPurchase(k, [{ variantId: p.variantId, quantity: 2 }]);
    await o.command('update_variant', { variantId: p.variantId, priceVnd: '990000', active: false, careFeeVnd: null, standardWarrantyMonths: 12 });
    // Like create_purchase (SKU_INACTIVE) and like approve with a stopped supplier, approval re-checks the SKU.
    const r = await o.tryCommand('approve_purchase', { purchaseId: po.purchaseId });
    expect(r.status, JSON.stringify(r.body)).toBe(409);
    expect(r.body?.error?.code).toBe('SKU_INACTIVE');
    expect((await purchaseRow(o, po.code)).status).toBe('draft');
  });
});
