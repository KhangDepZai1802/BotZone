// 10 Kiểm kê / điều chỉnh, tầng A — see cases/admin/10-kiem-ke.md
// Each test counts on its own hidden product's lots.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected, staff } from '../fixtures/api';
import { newCustomer, placeOrder, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { newProduct, openInEnglish, receivedLot, lotRow, lotUnits, adminAvailable, adjustmentRow, serials } from '../fixtures/goods';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a10' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const request = async (k: any, lotId: string, quantityDelta: number, reason = 'Kiểm kê cuối ngày lệch số') =>
  (await k.command('request_stock_adjustment', { lotId, quantityDelta, reason })).adjustmentId as string;
const decide = (o: any, adjustmentId: string, approve: boolean, more: Record<string, unknown> = {}) =>
  o.command('approve_stock_adjustment', { adjustmentId, approve, reason: approve ? 'Đã đếm lại, đúng như kho báo' : 'Đếm lại thấy đủ, không điều chỉnh', ...more });

test.describe('10 Kiểm kê / điều chỉnh', () => {
  test('[ADM-10-A-001] ma trận quyền: chỉ O quyết định; O và K đọc danh sách đề nghị', async ({ as }) => {
    await expectMatrix('approve_stock_adjustment', as, ['owner'], commandProbe('approve_stock_adjustment', { adjustmentId: randomUUID(), approve: false, reason: 'Kiểm tra quyền' }), c.actor);
    await expectMatrix('GET admin/data/stock_adjustments', as, ['owner', 'warehouse'], getProbe('/api/admin/data/stock_adjustments?pageSize=1'), c.actor);
  });

  test('[ADM-10-A-002] O duyệt giảm 2 trên lô phụ kiện: tồn lô và khả dụng giảm 2; phiếu ghi người duyệt, ghi chú, thời điểm', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Giảm 10' });
    const { lotId } = await receivedLot(p.variantId, 6);
    const id = await request(k, lotId, -2);
    expect(await decide(o, id, true)).toEqual({ adjustmentId: id, status: 'approved', quantityDelta: -2 });
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 4, qty_reserved: 0 });
    expect(await adminAvailable(k, p.sku)).toBe(4);
    expect(await adjustmentRow(k, id)).toMatchObject({ status: 'approved', approved_by: 'demo-owner', decision_note: 'Đã đếm lại, đúng như kho báo', decided_at: expect.any(String) });
  });

  test('[ADM-10-A-003] O duyệt tăng 1 (đếm thấy dư): tồn tăng 1', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Tăng 10' });
    const { lotId } = await receivedLot(p.variantId, 2);
    await decide(o, await request(k, lotId, 1, 'Đếm lại thấy dư một hộp'), true);
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3 });
    expect(await adminAvailable(k, p.sku)).toBe(3);
  });

  test('[ADM-10-A-004] O từ chối: tồn giữ nguyên, K đọc được lý do; quyết định lần hai bị 409', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Từ chối 10' });
    const { lotId } = await receivedLot(p.variantId, 3);
    const id = await request(k, lotId, -1);
    expect(await decide(o, id, false)).toEqual({ adjustmentId: id, status: 'rejected' });
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3 });
    expect(await adjustmentRow(k, id)).toMatchObject({ status: 'rejected', decision_note: 'Đếm lại thấy đủ, không điều chỉnh', approved_by: 'demo-owner' });
    await expectRejected(decide(o, id, true), 409, 'ADJUSTMENT_STATE');
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3 });
  });

  test('[ADM-10-A-005] thiếu lý do quyết định hoặc thiếu lựa chọn duyệt/từ chối bị 400, phiếu vẫn chờ', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Thiếu 10' });
    const { lotId } = await receivedLot(p.variantId, 2);
    const id = await request(k, lotId, -1);
    await expectRejected(decide(o, id, true, { reason: 'ok' }), 400, 'VALIDATION_ERROR');
    await expectRejected(o.command('approve_stock_adjustment', { adjustmentId: id, reason: 'Thiếu lựa chọn' }), 400, 'VALIDATION_ERROR');
    await expectRejected(o.command('approve_stock_adjustment', { adjustmentId: id, approve: 'yes', reason: 'Lựa chọn sai kiểu' }), 400, 'VALIDATION_ERROR');
    expect(await adjustmentRow(k, id)).toMatchObject({ status: 'requested' });
  });

  test('[ADM-10-A-006] không duyệt được nếu lô còn ít hơn phần đang giữ cho đơn (409 STOCK_RESERVED), tồn không đổi', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Đang giữ 10' });
    const { lotId } = await receivedLot(p.variantId, 3);
    await openInEnglish(p);
    const { orderId } = await placeOrder(c, [{ variantId: p.variantId, quantity: 2 }]);
    try {
      const id = await request(k, lotId, -2);
      await expectRejected(decide(o, id, true), 409, 'STOCK_RESERVED');
      expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3, qty_reserved: 2 });
      expect(await adjustmentRow(k, id)).toMatchObject({ status: 'requested' });
      // −1 keeps the two held units: allowed.
      await decide(o, await request(k, lotId, -1), true);
      expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 2, qty_reserved: 2 });
    } finally { await (await as('order')).tryCommand('cancel_order', { orderId }); }
  });

  test('[ADM-10-A-007] giảm quá số đang có trong lô (không có đơn giữ) bị từ chối với lý do nói đúng chuyện thiếu hàng', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Âm 10' });
    const { lotId } = await receivedLot(p.variantId, 2);
    const id = await request(k, lotId, -3);
    // D139: nothing is held for orders here, so the reason is STOCK_SHORT, not STOCK_RESERVED ("phần đang giữ cho đơn").
    const vi = await staff('owner');
    try {
      vi.lang = 'vi';
      const body = await expectRejected(decide(vi, id, true), 409, 'STOCK_SHORT');
      expect(body.error.message).toBe('Lô chỉ còn 2, không trừ được 3. Đếm lại hoặc từ chối.');
    } finally { await vi.dispose(); }
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 2 });
    expect(await adjustmentRow(k, id)).toMatchObject({ status: 'requested' });
    void o;
  });

  test('[ADM-10-A-008] lô thiết bị: giảm 1 phải chọn đúng 1 máy, máy sang cách ly; khôi phục đúng máy đó thì có lại hàng', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Máy 10', tracking: 'serialized' });
    const { lotId } = await receivedLot(p.variantId, 3, { serials: serials(3, 'S10') });
    const units = await lotUnits(k, lotId);
    const down = await request(k, lotId, -1, 'Thiếu một máy khi đếm');
    await expectRejected(decide(o, down, true, { inventoryUnitIds: [] }), 400, 'SERIAL_QUANTITY_MISMATCH');
    await expectRejected(decide(o, down, true, { inventoryUnitIds: [units[0].id, units[1].id] }), 400, 'SERIAL_QUANTITY_MISMATCH');
    await decide(o, down, true, { inventoryUnitIds: [units[0].id] });
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 1 });
    expect(await adminAvailable(k, p.sku)).toBe(2);
    expect((await lotUnits(k, lotId)).find(u => u.id === units[0].id)?.custody_status).toBe('quarantine');
    // Restoring a unit that was never taken out is refused; restoring the counted one works.
    const up = await request(k, lotId, 1, 'Tìm thấy máy ở kệ trưng bày');
    await expectRejected(decide(o, up, true, { inventoryUnitIds: [units[1].id] }), 409, 'UNIT_STATE');
    await decide(o, up, true, { inventoryUnitIds: [units[0].id] });
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3, quarantine: 0 });
    expect(await adminAvailable(k, p.sku)).toBe(3);
  });

  test('[ADM-10-A-009] máy của lô khác không dùng được cho phiếu này', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Lô khác 10', tracking: 'serialized' });
    const a = await receivedLot(p.variantId, 1, { serials: serials(1, 'A10') });
    const b = await receivedLot(p.variantId, 1, { serials: serials(1, 'B10') });
    const other = (await lotUnits(k, b.lotId))[0];
    const id = await request(k, a.lotId, -1);
    await expectRejected(decide(o, id, true, { inventoryUnitIds: [other.id] }), 404, 'NOT_FOUND');
    expect(await lotRow(k, b.lotId)).toMatchObject({ qty_on_hand: 1, quarantine: 0 });
  });

  test('[ADM-10-A-010] hai phiên O quyết định cùng lúc: đúng một phiên được, tồn chỉ đổi một lần', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Đồng thời 10' });
    const { lotId } = await receivedLot(p.variantId, 5);
    const id = await request(k, lotId, -2);
    const o2 = await staff('owner');
    try {
      const results = await Promise.all([o.tryCommand('approve_stock_adjustment', { adjustmentId: id, approve: true, reason: 'Phiên thứ nhất duyệt' }),
        o2.tryCommand('approve_stock_adjustment', { adjustmentId: id, approve: false, reason: 'Phiên thứ hai từ chối' })]);
      expect(results.map(r => r.status).sort()).toEqual([200, 409]);
      const won = results[0].status === 200 ? 'approved' : 'rejected';
      expect((await adjustmentRow(k, id)).status).toBe(won);
      expect((await lotRow(k, lotId)).qty_on_hand).toBe(won === 'approved' ? 3 : 5);
    } finally { await o2.dispose(); }
  });

  test('[ADM-10-A-011] mất phản hồi khi duyệt: cùng khóa trả cùng kết quả, tồn chỉ giảm một lần', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const p = await newProduct({ label: 'Gửi lại 10' });
    const { lotId } = await receivedLot(p.variantId, 4);
    const id = await request(k, lotId, -1), key = randomUUID();
    const input = { adjustmentId: id, approve: true, reason: 'Duyệt, gửi lại vì mất mạng' };
    const first = await o.command('approve_stock_adjustment', input, { key });
    expect(await o.command('approve_stock_adjustment', input, { key })).toEqual(first);
    expect(await lotRow(k, lotId)).toMatchObject({ qty_on_hand: 3 });
  });
});
