// X02 Chuyển khoản trả muộn → đối soát → hoàn tiền — see cases/cross/X02-banking-tra-muon.md
// The 30-minute payment window is passed with fixtures/clock.ts (time travel on this order only); the API's own worker expires it.
// CASE18MAX (ốp lưng) is used only by this file, so its stock count is exact.
import { test, expect, goto, signIn } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, placeOrder, variantBySku, availableOf, attemptOf, adminRows, orderNo, statusQuery, vnd, type Customer } from '../fixtures/data';
import { expireOrderNow } from '../fixtures/clock';
import { expectMatrix, getProbe, commandProbe } from '../fixtures/admin';

test.describe.configure({ mode: 'serial' });
let c: Customer;
const s = { orderId: '', no: '', variantId: '', before: 0, attemptId: '', amount: '' };
test.beforeAll(async () => { c = await newCustomer({ tag: 'x02' }); s.variantId = (await variantBySku('CASE18MAX-DEMO')).v.id; });
test.afterAll(async () => { await c?.actor.dispose(); });

const kase = async (a: any) => (await adminRows(a, 'refund_cases', s.no)).find((r: any) => r.order_id === s.orderId);

test.describe('X02 Chuyển khoản trả muộn → đối soát', () => {
  test('[X02-001] đơn chuyển khoản quá hạn chưa có tiền: hệ thống tự chuyển "Hết hạn" và nhả hàng; khách thấy "Hết hạn"', async ({ page, context, as }) => {
    s.before = await availableOf(s.variantId);
    const { orderId } = await placeOrder(c, [{ variantId: s.variantId, quantity: 1 }], { method: 'banking' });
    s.orderId = orderId; s.no = await orderNo(c.actor, orderId);
    expect(await availableOf(s.variantId)).toBe(s.before - 1);
    const attempt = attemptOf(await (await as('order')).command('start_payment', { orderId }));
    s.attemptId = attempt.id; s.amount = attempt.amountVnd;
    expireOrderNow(orderId);
    await expect.poll(async () => (await c.actor.get('/api/orders/' + orderId)).order.order_status, { timeout: 40_000, intervals: [2000] }).toBe('expired');
    expect(await availableOf(s.variantId)).toBe(s.before);
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/orders/' + orderId);
    await expect(page.locator('main')).toContainText('Hết hạn');
    // BUG-005: the order will never ship, so the delivery panel says so instead of "being prepared".
    await expect(page.locator('main')).toContainText('Đơn đã hết hạn thanh toán nên sẽ không được giao.');
    await expect(page.locator('main')).not.toContainText('Đơn đang được chuẩn bị');
  });

  test('[X02-002] tiền về muộn: D ghi nhận thì đơn sang "Chờ đối soát", có đúng một khoản thu, hàng không bị giữ lại; không duyệt được', async ({ page, context, as }) => {
    const d = await as('order');
    expect(await d.command('record_payment', { attemptId: s.attemptId, outcome: 'success', amountVnd: s.amount })).toEqual({ status: 'reconciliation' });
    const detail = await d.get('/api/orders/' + s.orderId);
    expect(detail.order.order_status).toBe('reconciliation');
    expect(detail.attempts.find((a: any) => a.id === s.attemptId).status).toBe('reconciliation');
    expect(detail.receipts.map((r: any) => String(r.amount_vnd))).toEqual([s.amount]);
    expect(await availableOf(s.variantId)).toBe(s.before);
    await expectRejected(d.command('confirm_order', { orderId: s.orderId }), 409, 'STATE_CONFLICT');
    await expectRejected((await as('warehouse')).command('handoff', { orderId: s.orderId }), 409);
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/orders/' + s.orderId);
    await expect(page.locator('main')).toContainText('Chờ đối soát');
    await expect(page.locator('main')).toContainText('Khoản thanh toán đến sau khi đơn hết hạn. BotZone đang đối soát để hoàn lại cho bạn; đơn sẽ không được giao.');
    for (const stale of ['Đơn đang được chuẩn bị', 'Hóa đơn sẽ có tại đây']) await expect(page.locator('main')).not.toContainText(stale);
  });

  test('[X02-003] hồ sơ hoàn tiền mở cho đơn đối soát với đúng số đã thu; O và D thấy, K và C bị chặn', async ({ as }) => {
    for (const role of ['owner', 'order'] as const) {
      const row = await kase(await as(role));
      expect.soft([row?.kind, row?.order_status, String(row?.paid_vnd), String(row?.remaining_vnd), String(row?.refunded_vnd)], role)
        .toEqual(['order', 'reconciliation', s.amount, s.amount, '0']);
    }
    await expectMatrix('GET admin/data/refund_cases', as, ['owner', 'order'], getProbe('/api/admin/data/refund_cases?pageSize=1'), c.actor);
  });

  test('[X02-004] chỉ O hoàn được; lần hoàn thất bại không đóng hồ sơ: đơn vẫn chờ đối soát, còn nguyên số phải hoàn', async ({ as }) => {
    await expectMatrix('execute_refund', as, ['owner'], commandProbe('execute_refund', { outcome: 'success' }), c.actor);
    const o = await as('owner');
    const r = await o.command('execute_refund', { orderId: s.orderId, outcome: 'failed' });
    expect(r.status).toBe('failed');
    const row = await kase(o);
    expect([row?.order_status, String(row?.remaining_vnd), String(row?.refunded_vnd), row?.failed_count]).toEqual(['reconciliation', s.amount, '0', 1]);
  });

  test('[X02-005] O hoàn thành công: hồ sơ hết số còn hoàn, đơn đóng thành "Đã hủy", khách nhận thông báo và thấy lần hoàn trong đơn', async ({ as }) => {
    const o = await as('owner');
    const r = await o.command('execute_refund', { orderId: s.orderId, outcome: 'success' });
    expect([r.status, r.totalVnd, r.cashVnd, r.creditVnd]).toEqual(['completed', s.amount, s.amount, '0']);
    const row = await kase(o);
    expect([String(row?.remaining_vnd), String(row?.refunded_vnd), row?.refunds?.length]).toEqual(['0', s.amount, 2]);
    // BUG-004 (Khang 14/12/2026, phương án A): a fully refunded late-payment order is closed as cancelled.
    const detail = await c.actor.get('/api/orders/' + s.orderId);
    expect(detail.order.order_status).toBe('cancelled');
    expect((detail.refunds ?? []).map((x: any) => `${x.status}:${x.amount_vnd}`).sort()).toEqual([`completed:${s.amount}`, `failed:${s.amount}`]);
    expect((await adminRows(await as('order'), 'orders', statusQuery('reconciliation'))).some(x => x.id === s.orderId)).toBe(false);
    // Written in the same transaction as the refund (not through the outbox).
    const n = (await c.actor.get('/api/account')).notifications.find((x: any) => x.entity_id === s.orderId && x.type === 'refund');
    expect(n?.message).toContain('original demo payment source');
  });

  test('[X02-006] bấm hoàn lần nữa: không có tiền để hoàn, không phát sinh lần hoàn mới, đơn vẫn đã hủy', async ({ as }) => {
    const o = await as('owner');
    const r = await o.command('execute_refund', { orderId: s.orderId, outcome: 'success' });
    expect(r.status).toBe('no_payment_to_refund');
    const row = await kase(o);
    expect([row?.refunds?.length, String(row?.refunded_vnd)]).toEqual([2, s.amount]);
    expect((await c.actor.get('/api/account')).creditVnd).toBe('0');
    expect((await c.actor.get('/api/orders/' + s.orderId)).order.order_status).toBe('cancelled');
  });

  test('[X02-007] khách mở đơn sau khi hoàn: thấy "Đã hủy", đơn không được giao và số tiền đã hoàn', async ({ page, context }) => {
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/orders/' + s.orderId);
    const main = page.locator('main');
    await expect(main).toContainText('Đã hủy');
    await expect(main).toContainText('Đơn đã hủy nên sẽ không được giao.');
    await expect(page.locator('.summary-line').filter({ hasText: 'Đã hoàn demo' })).toContainText(vnd(s.amount));
    for (const stale of ['Chờ đối soát', 'Đơn đang được chuẩn bị', 'Hóa đơn sẽ có tại đây']) await expect(main).not.toContainText(stale);
  });
});
