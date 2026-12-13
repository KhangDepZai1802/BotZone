// 04 Thanh toán mô phỏng, tầng A — see cases/admin/04-thanh-toan.md
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected, staff, type Actor } from '../fixtures/api';
import { newCustomer, placeOrder, variantBySku, attemptOf, confirmAndHandoff, adminRows, orderNo, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';

let c: Customer;
let variantId: string;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a04' }); variantId = (await variantBySku('AIRTAG1-DEMO')).v.id; });
test.afterAll(async () => { await c?.actor.dispose(); });

/** COD order confirmed, handed off and (optionally) delivered. */
async function codOrder(delivered = true) {
  const { orderId } = await placeOrder(c, [{ variantId, quantity: 1 }]);
  await confirmAndHandoff(orderId);
  if (delivered) {
    const d = await staff('order');
    try { for (const status of ['in_transit', 'delivered']) await d.command('shipment_event', { orderId, status }); } finally { await d.dispose(); }
  }
  return orderId;
}
const start = async (a: Actor, orderId: string) => attemptOf(await a.command('start_payment', { orderId }));
const receipts = async (a: Actor, orderId: string) => (await a.get('/api/orders/' + orderId)).receipts as any[];

test.describe('04 Thanh toán mô phỏng', () => {
  test('[ADM-04-A-001] ma trận quyền: danh sách thanh toán, tạo và ghi nhận lần thu', async ({ as }) => {
    await expectMatrix('GET admin/data/payments', as, ['owner', 'order'], getProbe('/api/admin/data/payments?pageSize=1'), c.actor);
    // With a made-up id the customer is allowed past the role check (own MoMo/Visa orders), so it gets 404, not 403.
    await expectMatrix('start_payment', as, ['owner', 'order', 'customer'], commandProbe('start_payment'), c.actor);
    await expectMatrix('record_payment', as, ['owner', 'order', 'customer'], commandProbe('record_payment', { outcome: 'success', amountVnd: '1' }), c.actor);
    // On a real COD order the customer may neither start nor record.
    const orderId = await codOrder();
    await expectRejected(c.actor.command('start_payment', { orderId }), 403);
    const attempt = await start(await as('order'), orderId);
    await expectRejected(c.actor.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd }), 403);
  });

  test('[ADM-04-A-002] COD chưa giao: tạo được lần thu nhưng ghi thành công bị 409, lần thu vẫn chờ', async ({ as }) => {
    const orderId = await codOrder(false);
    const d = await as('order');
    const attempt = await start(d, orderId);
    await expectRejected(d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd }), 409, 'STATE_CONFLICT');
    const detail = await d.get('/api/orders/' + orderId);
    expect(detail.attempts.find((a: any) => a.id === attempt.id).status).toBe('pending');
    expect(detail.receipts).toHaveLength(0);
  });

  test('[ADM-04-A-003] số tiền lệch với số yêu cầu bị 409, không có khoản thu', async ({ as }) => {
    const orderId = await codOrder();
    const d = await as('order');
    const attempt = await start(d, orderId);
    await expectRejected(d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: String(BigInt(attempt.amountVnd) - 1000n) }), 409, 'STATE_CONFLICT');
    expect(await receipts(d, orderId)).toHaveLength(0);
  });

  test('[ADM-04-A-004] thu COD thành công: một khoản thu đúng tổng, đơn hoàn tất; gửi lại cùng khóa không ghi thêm; khóa mới và lần thu mới bị 409', async ({ as }) => {
    const orderId = await codOrder();
    const d = await as('order');
    const attempt = await start(d, orderId);
    const input = { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd };
    const key = randomUUID();
    expect((await d.command('record_payment', input, { key })).status).toBe('success');
    expect((await d.command('record_payment', input, { key })).status).toBe('success');
    await expectRejected(d.command('record_payment', input), 409, 'STATE_CONFLICT');
    await expectRejected(d.command('start_payment', { orderId }), 409, 'STATE_CONFLICT');
    const detail = await d.get('/api/orders/' + orderId);
    expect(detail.receipts).toHaveLength(1);
    expect(String(detail.receipts[0].amount_vnd)).toBe(String(detail.order.total_vnd));
    expect(detail.order.order_status).toBe('completed');
  });

  test('[ADM-04-A-005] kết quả thất bại: không có khoản thu, đơn chưa hoàn tất; lần thu mới thành công thì hoàn tất', async ({ as }) => {
    const orderId = await codOrder();
    const d = await as('order');
    const first = await start(d, orderId);
    expect((await d.command('record_payment', { attemptId: first.id, outcome: 'failed', amountVnd: first.amountVnd })).status).toBe('failed');
    let detail = await d.get('/api/orders/' + orderId);
    expect([detail.receipts.length, detail.order.order_status]).toEqual([0, 'handed_off']);
    const second = await start(d, orderId);
    await d.command('record_payment', { attemptId: second.id, outcome: 'success', amountVnd: second.amountVnd });
    detail = await d.get('/api/orders/' + orderId);
    expect([detail.receipts.length, detail.order.order_status]).toEqual([1, 'completed']);
    expect(detail.attempts.map((a: any) => a.status).sort()).toEqual(['failed', 'success']);
  });

  test('[ADM-04-A-006] hai nhân viên ghi cùng một lần thu cùng lúc: một thành công, một 409, chỉ một khoản thu', async () => {
    const orderId = await codOrder();
    const d1 = await staff('order'), d2 = await staff('order2');
    try {
      const attempt = await start(d1, orderId);
      const input = { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd };
      const r = await Promise.all([d1.tryCommand('record_payment', input), d2.tryCommand('record_payment', input)]);
      expect(r.map(x => x.status).sort()).toEqual([200, 409]);
      expect(await receipts(d1, orderId)).toHaveLength(1);
    } finally { await d1.dispose(); await d2.dispose(); }
  });

  test('[ADM-04-A-007] danh sách Thanh toán có lần thu với trạng thái và số tiền đúng', async ({ as }) => {
    const orderId = await codOrder();
    const d = await as('order');
    const attempt = await start(d, orderId);
    const no = await orderNo(d, orderId);
    let row = (await adminRows(d, 'payments', no)).find(r => r.id === attempt.id);
    expect([row?.status, row?.method, row?.requested_amount_vnd]).toEqual(['pending', 'cod', attempt.amountVnd]);
    await d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd });
    row = (await adminRows(d, 'payments', no)).find(r => r.id === attempt.id);
    expect(row?.status).toBe('success');
  });

  test('[ADM-04-A-008] chuyển khoản trả trước: khách không tự ghi được; D ghi nhận đủ thì duyệt được, khoản thu trước bàn giao', async ({ as, orders }) => {
    const { orderId, quote } = await placeOrder(c, [{ variantId, quantity: 1 }], { method: 'banking' }); orders.push(orderId);
    const d = await as('order');
    const attempt = await start(d, orderId);
    expect(attempt.amountVnd).toBe(String(quote.cashDueVnd));
    await expectRejected(c.actor.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd }), 403);
    await d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd });
    const detail = await d.get('/api/orders/' + orderId);
    expect([detail.order.order_status, detail.receipts.length]).toEqual(['pending', 1]);
    expect((await d.command('confirm_order', { orderId })).status).toBe('confirmed');
  });

  test('[ADM-04-A-010] hai lần thu cùng chờ cho một đơn chuyển khoản: ghi lần thứ hai bị 409, chỉ có một khoản thu', async ({ as, orders }) => {
    const { orderId } = await placeOrder(c, [{ variantId, quantity: 1 }], { method: 'banking' }); orders.push(orderId);
    const d = await as('order');
    const a1 = await start(d, orderId), a2 = await start(d, orderId);
    await d.command('record_payment', { attemptId: a1.id, outcome: 'success', amountVnd: a1.amountVnd });
    await expectRejected(d.command('record_payment', { attemptId: a2.id, outcome: 'success', amountVnd: a2.amountVnd }), 409);
    const detail = await d.get('/api/orders/' + orderId);
    expect(detail.receipts.map((r: any) => String(r.amount_vnd))).toEqual([String(detail.order.total_vnd)]);
  });

  test('[ADM-04-A-011] hủy đơn đã trả trước: báo cần hoàn, đơn vào hàng Hoàn tiền với đúng số đã thu', async ({ as }) => {
    const { orderId } = await placeOrder(c, [{ variantId, quantity: 1 }], { method: 'banking' });
    const d = await as('order');
    const attempt = await start(d, orderId);
    await d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd });
    expect(await d.command('cancel_order', { orderId })).toEqual({ status: 'cancelled', refundRequired: true });
    const no = await orderNo(d, orderId);
    const kase = (await adminRows(await as('owner'), 'refund_cases', no)).find(r => r.order_id === orderId);
    expect([kase?.kind, String(kase?.paid_vnd), String(kase?.remaining_vnd)]).toEqual(['order', attempt.amountVnd, attempt.amountVnd]);
  });

  test('[ADM-04-A-009] đơn đã hủy không nhận ghi nhận thanh toán', async ({ as }) => {
    const { orderId } = await placeOrder(c, [{ variantId, quantity: 1 }], { method: 'banking' });
    const d = await as('order');
    const attempt = await start(d, orderId);
    await d.command('cancel_order', { orderId });
    await expectRejected(d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd }), 409, 'STATE_CONFLICT');
    expect(await receipts(d, orderId)).toHaveLength(0);
  });
});
