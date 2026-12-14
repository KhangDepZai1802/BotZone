// 07 Kho và thiết bị, tầng A — see cases/admin/07-kho.md
// Stock numbers are compared on lots this file receives for its own hidden products.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, placeOrder, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { newProduct, openInEnglish, receivedLot, lotRow, lotUnits, adminAvailable, adjustmentRow, serials } from '../fixtures/goods';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a07' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

test.describe('07 Kho và thiết bị', () => {
  test('[ADM-07-A-001] ma trận quyền: O và K đọc lô; chỉ K đề nghị điều chỉnh; D và C không có lô trong danh mục tra cứu', async ({ as }) => {
    await expectMatrix('GET admin/data/inventory', as, ['owner', 'warehouse'], getProbe('/api/admin/data/inventory?pageSize=1'), c.actor);
    await expectMatrix('request_stock_adjustment', as, ['warehouse'], commandProbe('request_stock_adjustment', { lotId: randomUUID(), quantityDelta: 1, reason: 'Kiểm tra quyền' }), c.actor);
    for (const role of ['order', 'content'] as const) {
      const l = await (await as(role)).get('/api/admin/lookups');
      expect.soft(l.lots, role + ' lots').toEqual([]);
      expect.soft(l.inventoryUnits, role + ' units').toEqual([]);
    }
  });

  test('[ADM-07-A-002] lô mới nhận: K thấy số lượng nhưng không thấy giá vốn; O thấy giá vốn', async ({ as }) => {
    const p = await newProduct({ label: 'Lô 07' });
    const { lotId } = await receivedLot(p.variantId, 4, { unitCostVnd: '612000' });
    const k = await lotRow(await as('warehouse'), lotId), o = await lotRow(await as('owner'), lotId);
    expect(k).toMatchObject({ sku: p.sku, variant_id: p.variantId, qty_on_hand: 4, qty_reserved: 0, quarantine: 0 });
    expect(k).not.toHaveProperty('unit_cost_vnd');
    expect(o).toMatchObject({ qty_on_hand: 4, unit_cost_vnd: '612000' });
    expect(await adminAvailable(await as('warehouse'), p.sku)).toBe(4);
  });

  test('[ADM-07-A-003] đơn đặt giữ hàng trên đúng lô: đang giữ tăng, khả dụng giảm; hủy đơn thì trả lại', async ({ as }) => {
    const p = await newProduct({ label: 'Giữ hàng 07' });
    const { lotId } = await receivedLot(p.variantId, 3);
    await openInEnglish(p);
    const k = await as('warehouse');
    const { orderId } = await placeOrder(c, [{ variantId: p.variantId, quantity: 2 }]);
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3, qty_reserved: 2 });
    expect(await adminAvailable(k, p.sku)).toBe(1);
    await (await as('order')).command('cancel_order', { orderId });
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3, qty_reserved: 0 });
    expect(await adminAvailable(k, p.sku)).toBe(3);
  });

  test('[ADM-07-A-004] lô thiết bị: đếm theo serial; mỗi máy có mã riêng trong tra cứu', async ({ as }) => {
    const p = await newProduct({ label: 'Thiết bị 07', tracking: 'serialized' });
    const codes = serials(3, 'S07');
    const { lotId } = await receivedLot(p.variantId, 3, { serials: codes });
    const k = await as('warehouse');
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3, qty_reserved: 0, quarantine: 0 });
    const units = await lotUnits(k, lotId);
    expect(units.map(u => u.name).sort()).toEqual(codes.map(s => s.toUpperCase()).sort());
    expect(units.every(u => u.custody_status === 'available' && u.condition_status === 'new')).toBe(true);
    expect(await adminAvailable(k, p.sku)).toBe(3);
  });

  test('[ADM-07-A-005] K đề nghị điều chỉnh: phiếu chờ O, tồn chưa đổi; sai lý do, chênh 0, lô không có đều bị từ chối', async ({ as }) => {
    const p = await newProduct({ label: 'Đề nghị 07' });
    const { lotId } = await receivedLot(p.variantId, 5);
    const k = await as('warehouse');
    const r = await k.command('request_stock_adjustment', { lotId, quantityDelta: -2, reason: 'Đếm thực tế còn 3 cái' });
    expect(r).toEqual({ adjustmentId: expect.any(String), status: 'requested' });
    expect(await adjustmentRow(k, r.adjustmentId)).toMatchObject({ lot_id: lotId, quantity_delta: -2, status: 'requested', requested_by: 'demo-warehouse', approved_by: null, sku: p.sku });
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 5 });
    expect(await adminAvailable(k, p.sku)).toBe(5);
    await expectRejected(k.command('request_stock_adjustment', { lotId, quantityDelta: 1, reason: 'abc' }), 400, 'VALIDATION_ERROR');
    await expectRejected(k.command('request_stock_adjustment', { lotId, quantityDelta: 0, reason: 'Không chênh lệch' }), 400, 'VALIDATION_ERROR');
    await expectRejected(k.command('request_stock_adjustment', { lotId, quantityDelta: 10001, reason: 'Quá giới hạn' }), 400, 'VALIDATION_ERROR');
    await expectRejected(k.command('request_stock_adjustment', { lotId: randomUUID(), quantityDelta: 1, reason: 'Lô không có thật' }), 404, 'NOT_FOUND');
    const pending = (await k.get(`/api/admin/data/stock_adjustments?q=${lotId}&pageSize=20`)).rows;
    expect(pending.map((x: any) => x.id)).toEqual([r.adjustmentId]);
  });

  test('[ADM-07-A-006] K gửi lại đề nghị sau khi mất phản hồi: cùng khóa không tạo phiếu thứ hai', async ({ as }) => {
    const p = await newProduct({ label: 'Gửi lại 07' });
    const { lotId } = await receivedLot(p.variantId, 2);
    const k = await as('warehouse'), key = randomUUID();
    const input = { lotId, quantityDelta: -1, reason: 'Hộp móp, tách ra kiểm' };
    const first = await k.command('request_stock_adjustment', input, { key });
    expect(await k.command('request_stock_adjustment', input, { key })).toEqual(first);
    expect((await k.get(`/api/admin/data/stock_adjustments?q=${lotId}&pageSize=20`)).totalCount).toBe(1);
  });
});
