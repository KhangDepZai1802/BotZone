// 14 Hoàn tiền, tầng A — see cases/admin/14-hoan-tien.md
// Money checks use the test's own order (and its own customer where a balance is compared).
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected, staff } from '../fixtures/api';
import { newCustomer, placeOrder, confirmAndHandoff, deliver, collect, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { sellable, deliveredOrder, requestReturn, inspectedReturn, returnRow, refundCase, creditOf, notices, grantCredit } from '../fixtures/aftersales';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a14' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

/** A delivered COD order of one unit (1.020.000 ₫ with shipping), returned whole and credited. */
async function creditedReturn(customer: Customer, o: { collectCod?: boolean } = {}) {
  const p = await sellable({ label: 'Hoàn 14' });
  let orderId: string;
  if (o.collectCod === false) {
    orderId = (await placeOrder(customer, [{ variantId: p.variantId, quantity: 1 }])).orderId;
    await confirmAndHandoff(orderId);
    await deliver(orderId, false);
  } else orderId = (await deliveredOrder(customer, [{ variantId: p.variantId, quantity: 1 }])).orderId;
  const { returnId } = await requestReturn(customer, orderId);
  await inspectedReturn(returnId, { condition: 'faulty', eligible: true });
  const owner = await staff('owner');
  try {
    const cn = await owner.command('approve_return', { returnId, restock: false, reason: 'Lỗi phần cứng, lập chứng từ giảm.' });
    return { orderId, returnId, creditNoteId: cn.creditNoteId as string, creditNoteNo: cn.creditNoteNo as string, totalVnd: cn.totalVnd as string };
  } finally { await owner.dispose(); }
}

test.describe('14 Hoàn tiền', () => {
  test('[ADM-14-A-001] ma trận quyền: chỉ O hoàn tiền; O/D đọc lịch sử hoàn và hồ sơ cần hoàn', async ({ as }) => {
    await expectMatrix('execute_refund', as, ['owner'], commandProbe('execute_refund', { creditNoteId: randomUUID() }), c.actor);
    await expectMatrix('GET admin/data/refunds', as, ['owner', 'order'], getProbe('/api/admin/data/refunds?pageSize=1'), c.actor);
    await expectMatrix('GET admin/data/refund_cases', as, ['owner', 'order'], getProbe('/api/admin/data/refund_cases?pageSize=1'), c.actor);
  });

  test('[ADM-14-A-002] chứng từ giảm mới vào hàng hoàn; lần hoàn thất bại không đổi số còn hoàn; lần thành công trả đủ, đóng hồ sơ trả, khách thấy khoản hoàn', async ({ as }) => {
    const o = await as('owner'), d = await as('order');
    const cr = await creditedReturn(c);
    expect(cr.totalVnd).toBe('1020000');
    for (const reader of [o, d]) {
      expect(await refundCase(reader, cr.creditNoteId)).toMatchObject({ kind: 'credit_note', credit_note_no: cr.creditNoteNo, order_id: cr.orderId, return_state: 'credited',
        credit_vnd: '1020000', paid_vnd: '1020000', remaining_vnd: '1020000', remaining_credit_vnd: '0', refunded_vnd: '0', failed_count: 0, refunds: [] });
    }
    const failed = await o.command('execute_refund', { creditNoteId: cr.creditNoteId, outcome: 'failed' });
    expect(failed).toMatchObject({ status: 'failed', totalVnd: '1020000' });
    let kase = await refundCase(o, cr.creditNoteId);
    expect(kase).toMatchObject({ remaining_vnd: '1020000', refunded_vnd: '0', failed_count: 1 });
    expect(kase.refunds).toEqual([expect.objectContaining({ status: 'failed', amountVnd: '1020000', by: 'demo-owner' })]);
    expect((await returnRow(o, cr.returnId)).state).toBe('credited');
    const done = await o.command('execute_refund', { creditNoteId: cr.creditNoteId, outcome: 'success' });
    expect(done).toMatchObject({ status: 'completed', totalVnd: '1020000', cashVnd: '1020000', creditVnd: '0' });
    kase = await refundCase(d, cr.creditNoteId);
    expect(kase).toMatchObject({ remaining_vnd: '0', refunded_vnd: '1020000', failed_count: 1, return_state: 'closed' });
    expect((await returnRow(o, cr.returnId)).state).toBe('closed');
    expect((await notices(c, 'refund')).some(n => n.entity_id === cr.orderId)).toBe(true);
    const mine = await c.actor.get('/api/orders/' + cr.orderId);
    expect(mine.refunds.filter((r: any) => r.status === 'completed').map((r: any) => String(r.amount_vnd))).toEqual(['1020000']);
  });

  test('[ADM-14-A-003] mất phản hồi khi hoàn: cùng khóa trả cùng lần hoàn; khóa mới thì "không còn khoản cần hoàn", không ghi thêm', async ({ as }) => {
    const o = await as('owner');
    const cr = await creditedReturn(c);
    const key = randomUUID(), input = { creditNoteId: cr.creditNoteId, outcome: 'success' };
    const first = await o.command('execute_refund', input, { key });
    expect(await o.command('execute_refund', input, { key })).toEqual(first);
    expect(await o.command('execute_refund', input)).toMatchObject({ refundId: null, status: 'no_payment_to_refund', totalVnd: '0' });
    const kase = await refundCase(o, cr.creditNoteId);
    expect(kase.refunds.map((r: any) => r.status)).toEqual(['completed']);
    expect(kase.refunded_vnd).toBe('1020000');
  });

  test('[ADM-14-A-004] đơn trả một phần bằng số dư: hoàn số dư về đúng số dư, phần còn lại hoàn tiền mô phỏng', async () => {
    const buyer = await newCustomer({ tag: 'a14c' });
    try {
      await grantCredit(buyer, '500000');
      expect(await creditOf(buyer)).toBe(500_000n);
      const p = await sellable({ label: 'Số dư 14' });
      const { orderId, quote } = await placeOrder(buyer, [{ variantId: p.variantId, quantity: 1 }], { creditVnd: '500000' });
      expect([quote.creditVnd, quote.cashDueVnd]).toEqual(['500000', '520000']);
      await confirmAndHandoff(orderId);
      await deliver(orderId);
      expect(await creditOf(buyer)).toBe(0n);
      const { returnId } = await requestReturn(buyer, orderId);
      await inspectedReturn(returnId, { condition: 'faulty', eligible: true });
      const o = await staff('owner');
      try {
        const cn = await o.command('approve_return', { returnId, restock: false, reason: 'Lỗi, hoàn cả đơn.' });
        expect(await refundCase(o, cn.creditNoteId)).toMatchObject({ paid_vnd: '1020000', remaining_vnd: '1020000', remaining_credit_vnd: '500000' });
        expect(await o.command('execute_refund', { creditNoteId: cn.creditNoteId, outcome: 'success' })).toMatchObject({ status: 'completed', totalVnd: '1020000', creditVnd: '500000', cashVnd: '520000' });
      } finally { await o.dispose(); }
      expect(await creditOf(buyer)).toBe(500_000n);
      const entries = (await buyer.actor.get('/api/account')).creditEntries.filter((e: any) => e.kind === 'refund');
      expect(entries.map((e: any) => String(e.delta_vnd))).toEqual(['500000']);
    } finally { await buyer.actor.dispose(); }
  });

  test('[ADM-14-A-005] đơn chuyển khoản đã thu rồi hủy: hoàn theo đơn trả đúng số đã thu; hoàn lần hai thì không còn gì', async ({ as }) => {
    const o = await as('owner'), d = await as('order');
    const p = await sellable({ label: 'Hủy 14' });
    const { orderId } = await placeOrder(c, [{ variantId: p.variantId, quantity: 1 }], { method: 'banking' });
    const { attempt } = await collect(d, orderId);
    await d.command('cancel_order', { orderId });
    expect(await refundCase(o, 'order:' + orderId)).toMatchObject({ kind: 'order', order_status: 'cancelled', paid_vnd: attempt.amountVnd, remaining_vnd: attempt.amountVnd });
    expect(await o.command('execute_refund', { orderId, outcome: 'success' })).toMatchObject({ status: 'completed', totalVnd: attempt.amountVnd, cashVnd: attempt.amountVnd });
    expect(await o.command('execute_refund', { orderId, outcome: 'success' })).toMatchObject({ status: 'no_payment_to_refund', totalVnd: '0' });
    expect(await refundCase(o, 'order:' + orderId)).toMatchObject({ remaining_vnd: '0', refunded_vnd: attempt.amountVnd });
    expect((await d.get('/api/orders/' + orderId)).order.order_status).toBe('cancelled');
  });

  test('[ADM-14-A-006] chứng từ giảm của đơn chưa thu đồng nào: O xác nhận "không có khoản cần hoàn" đóng hồ sơ trả, không ghi lần hoàn', async ({ as }) => {
    const o = await as('owner');
    const cr = await creditedReturn(c, { collectCod: false });
    expect(await refundCase(o, cr.creditNoteId)).toMatchObject({ paid_vnd: '0', remaining_vnd: '0', no_refund: null });
    expect(await o.command('execute_refund', { creditNoteId: cr.creditNoteId, outcome: 'success' })).toMatchObject({ refundId: null, status: 'no_payment_to_refund', closedReturnId: cr.returnId });
    expect((await returnRow(o, cr.returnId)).state).toBe('closed');
    const kase = await refundCase(o, cr.creditNoteId);
    expect(kase.refunds).toEqual([]);
    expect(kase.no_refund).toMatchObject({ by: 'demo-owner' });
  });

  test('[ADM-14-A-007] hai phiên O hoàn cùng một chứng từ cùng lúc: chỉ một lần hoàn thành công, tổng hoàn không vượt chứng từ', async () => {
    const cr = await creditedReturn(c);
    const o1 = await staff('owner'), o2 = await staff('owner');
    try {
      const input = { creditNoteId: cr.creditNoteId, outcome: 'success' };
      const r = await Promise.all([o1.tryCommand('execute_refund', input), o2.tryCommand('execute_refund', input)]);
      expect(r.map(x => x.status)).toEqual([200, 200]);
      expect(r.map(x => x.body.status).sort()).toEqual(['completed', 'no_payment_to_refund']);
      const kase = await refundCase(o1, cr.creditNoteId);
      expect(kase.refunds.filter((x: any) => x.status === 'completed')).toHaveLength(1);
      expect(kase.refunded_vnd).toBe('1020000');
    } finally { await o1.dispose(); await o2.dispose(); }
  });

  test('[ADM-14-A-008] hoàn theo đơn chỉ cho đơn đã hủy/hết hạn/đối soát chưa có hóa đơn: đơn đang chờ hoặc đã hoàn tất bị 409', async ({ as, orders }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Sai đơn 14' });
    const { orderId: pending } = await placeOrder(c, [{ variantId: p.variantId, quantity: 1 }]); orders.push(pending);
    await expectRejected(o.command('execute_refund', { orderId: pending, outcome: 'success' }), 409, 'STATE_CONFLICT');
    const { orderId: done } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    await expectRejected(o.command('execute_refund', { orderId: done, outcome: 'success' }), 409, 'STATE_CONFLICT');
    expect((await o.get('/api/orders/' + done)).refunds).toEqual([]);
  });
});
