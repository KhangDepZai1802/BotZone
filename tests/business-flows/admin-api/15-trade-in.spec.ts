// 15 Thu cũ và số dư, tầng A — see cases/admin/15-thu-cu.md
// Trade-ins touch no stock (the devices are new serials); balances are compared on customers made for the test.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { expireTradeInQuoteNow } from '../fixtures/clock';
import { requestTradeIn, tradeRow, inspectedTradeIn, quoteItem, creditOf, evidence, inspection, goodCondition, tradeModel, notices } from '../fixtures/aftersales';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a15' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const tomorrow = () => new Date(Date.now() + 86400_000).toISOString();

/** A fresh customer for a test that compares the store-credit balance. */
async function withCustomer(tagName: string, body: (x: Customer) => Promise<void>) {
  const x = await newCustomer({ tag: tagName });
  try { await body(x); } finally { await x.actor.dispose(); }
}

test.describe('15 Thu cũ và số dư', () => {
  test('[ADM-15-A-001] ma trận quyền: K nhận/kiểm/trao trả, O/D báo giá và chốt, chỉ O duyệt giá; khách gửi và quyết định; O/D/K đọc hồ sơ', async ({ as }) => {
    await expectMatrix('GET admin/data/trade_ins', as, ['owner', 'order', 'warehouse'], getProbe('/api/admin/data/trade_ins?pageSize=1'), c.actor);
    await expectMatrix('request_trade_in', as, ['customer'], commandProbe('request_trade_in', { receptionMethod: 'store', items: [] }), c.actor);
    const id = randomUUID();
    const rules: [string, string[], Record<string, unknown>][] = [
      ['receive_trade_in', ['warehouse'], { requestId: id, note: 'Nhận thử.' }],
      ['inspect_trade_in', ['warehouse'], { itemId: id, condition: inspection }],
      ['quote_trade_in', ['owner', 'order'], { requestId: id }],
      ['approve_trade_in_quote', ['owner'], { quoteId: id, reason: 'Duyệt thử.' }],
      ['decide_trade_in', ['customer'], { quoteId: id, quoteItemId: id, decision: 'accepted' }],
      ['finalize_trade_in', ['owner', 'order'], { itemId: id, quoteItemId: id }],
      ['trade_in_shipment', ['order', 'warehouse'], { shipmentId: id, status: 'in_transit', note: 'Vận đơn thử.' }],
      ['return_trade_in', ['warehouse'], { itemId: id, note: 'Trao trả thử.' }],
      ['resolve_trade_in_exception', ['owner'], { requestId: id, note: 'Xử lý thử.' }],
    ];
    for (const [command, roles, input] of rules) await expectMatrix(command, as, roles, commandProbe(command, input), c.actor);
  });

  test('[ADM-15-A-002] tại quầy: K nhận, kiểm → D báo giá trong trần (tự duyệt) → khách đồng ý → D chốt: số dư tăng đúng một lần; chốt lại không cộng thêm', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse');
    await withCustomer('a15b', async x => {
      const { requestId } = await requestTradeIn(x);
      expect(await tradeRow(k, requestId)).toMatchObject({ reception_method: 'store', state: 'requested' });
      await k.command('receive_trade_in', { requestId, note: 'Khách mang máy tới quầy.' });
      let row = await tradeRow(k, requestId);
      expect(row.state).toBe('received');
      expect(row.history.find((h: any) => h.action === 'receive_trade_in')).toMatchObject({ note: 'Khách mang máy tới quầy.', role: 'warehouse_staff' });
      const itemId = row.items[0].id;
      expect(await k.command('inspect_trade_in', { itemId, condition: inspection })).toMatchObject({ itemId, state: 'inspected' });
      row = await tradeRow(d, requestId);
      expect(row.state).toBe('inspected');
      expect(row.items[0]).toMatchObject({ capVnd: '4500000', inspection: expect.objectContaining({ condition: expect.objectContaining({ hardware: 'working' }) }) });
      const q = await d.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '4000000' }] });
      expect(q).toMatchObject({ version: 1, requiresOwnerApproval: false });
      row = await tradeRow(d, requestId);
      expect(row.quotes[0]).toMatchObject({ version: 1, quotedBy: 'demo-nv01', approvedBy: 'demo-nv01' });
      expect(row.items[0].offer).toMatchObject({ offeredVnd: '4000000', decision: 'pending' });
      // The warehouse reads the same request without any amount.
      const forK = await tradeRow(k, requestId);
      expect(JSON.stringify(forK)).not.toMatch(/offeredVnd|capVnd|"vnd"/);
      const { item } = await quoteItem(x, requestId, itemId);
      expect(await x.actor.command('decide_trade_in', { quoteId: q.quoteId, quoteItemId: item.id, decision: 'accepted' })).toMatchObject({ decision: 'accepted' });
      const fin = await d.command('finalize_trade_in', { itemId, quoteItemId: item.id });
      expect(fin).toMatchObject({ itemId, state: 'completed', creditVnd: '4000000' });
      expect(await creditOf(x)).toBe(4_000_000n);
      expect(await d.command('finalize_trade_in', { itemId, quoteItemId: item.id })).toMatchObject({ alreadyFinalized: true, creditVnd: '4000000' });
      expect(await creditOf(x)).toBe(4_000_000n);
      const entries = (await x.actor.get('/api/account')).creditEntries.filter((e: any) => e.kind === 'trade_in');
      expect(entries.map((e: any) => String(e.delta_vnd))).toEqual(['4000000']);
      expect((await tradeRow(d, requestId)).state).toBe('completed');
      // Received, quoted, credited: one notice each (written in the command, in the customer's language).
      expect((await notices(x, 'trade_in')).filter(n => n.entity_id === requestId)).toHaveLength(3);
    });
  });

  test('[ADM-15-A-003] D báo giá vượt trần: chờ O duyệt, khách chưa quyết được; O duyệt thì khách đồng ý và D chốt được', async ({ as }) => {
    const d = await as('order'), o = await as('owner');
    await withCustomer('a15c', async x => {
      const { requestId } = await requestTradeIn(x);
      const [itemId] = await inspectedTradeIn(requestId);
      const q = await d.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '5000000' }] });
      expect(q.requiresOwnerApproval).toBe(true);
      expect((await tradeRow(o, requestId)).quotes[0].approvedBy).toBeNull();
      const { item } = await quoteItem(x, requestId, itemId);
      await expectRejected(x.actor.command('decide_trade_in', { quoteId: q.quoteId, quoteItemId: item.id, decision: 'accepted' }), 409, 'STATE_CONFLICT');
      await expectRejected(o.command('approve_trade_in_quote', { quoteId: q.quoteId, reason: 'ok' }), 400, 'VALIDATION_ERROR');
      expect(await o.command('approve_trade_in_quote', { quoteId: q.quoteId, reason: 'Máy đẹp, đồng ý giá cao hơn trần.' })).toEqual({ quoteId: q.quoteId, approved: true });
      expect((await tradeRow(d, requestId)).quotes[0]).toMatchObject({ approvedBy: 'demo-owner', approvedAt: expect.any(String) });
      await x.actor.command('decide_trade_in', { quoteId: q.quoteId, quoteItemId: item.id, decision: 'accepted' });
      expect((await d.command('finalize_trade_in', { itemId, quoteItemId: item.id })).creditVnd).toBe('5000000');
      expect(await creditOf(x)).toBe(5_000_000n);
    });
  });

  test('[ADM-15-A-004] món không có giá trần trong bảng giá (chỉ chọn mẫu, không chọn phiên bản): mọi báo giá của D đều cần O duyệt', async ({ as }) => {
    const d = await as('order');
    const { requestId } = await requestTradeIn(c, { variant: false });
    const [itemId] = await inspectedTradeIn(requestId);
    expect((await tradeRow(d, requestId)).items[0].capVnd).toBeNull();
    const q = await d.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '100000' }] });
    expect(q.requiresOwnerApproval).toBe(true);
  });

  test('[ADM-15-A-005] báo giá sai bị từ chối: chưa kiểm định, hạn đã qua hoặc quá 30 ngày, giá 0, thiếu món', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse');
    const m = await tradeModel();
    const two = (id: string) => ({ productId: m.productId, variantId: m.variantId, quantity: 1, identifier: 'TI' + id + randomUUID().slice(0, 8).toUpperCase(), condition: goodCondition });
    const { requestId } = await requestTradeIn(c, { items: [two('A'), two('B')] });
    await k.command('receive_trade_in', { requestId, note: 'Nhận hai máy tại quầy.' });
    const [first, second] = (await tradeRow(k, requestId)).items.map((i: any) => i.id);
    const both = [{ itemId: first, offeredVnd: '1000000' }, { itemId: second, offeredVnd: '1000000' }];
    await expectRejected(d.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: both }), 409, 'STATE_CONFLICT');
    await k.command('inspect_trade_in', { itemId: first, condition: inspection });
    await k.command('inspect_trade_in', { itemId: second, condition: inspection });
    await expectRejected(d.command('quote_trade_in', { requestId, expiresAt: new Date(Date.now() - 60_000).toISOString(), items: both }), 400, 'VALIDATION_ERROR');
    await expectRejected(d.command('quote_trade_in', { requestId, expiresAt: new Date(Date.now() + 31 * 86400_000).toISOString(), items: both }), 400, 'VALIDATION_ERROR');
    await expectRejected(d.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [both[0], { itemId: second, offeredVnd: '0' }] }), 400, 'VALIDATION_ERROR');
    await expectRejected(d.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [both[0]] }), 409, 'STATE_CONFLICT');
    expect((await tradeRow(d, requestId)).quotes).toEqual([]);
  });

  test('[ADM-15-A-006] báo giá phiên bản mới thay bản cũ: khách không quyết bản cũ, O không duyệt bản cũ, chốt theo bản cũ bị 409', async ({ as }) => {
    const o = await as('owner'), d = await as('order');
    await withCustomer('a15f', async x => {
      const { requestId } = await requestTradeIn(x);
      const [itemId] = await inspectedTradeIn(requestId);
      const v1 = await o.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '3000000' }] });
      const oldItem = (await quoteItem(x, requestId, itemId)).item;
      const v2 = await o.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '3200000' }] });
      expect(v2.version).toBe(2);
      await expectRejected(x.actor.command('decide_trade_in', { quoteId: v1.quoteId, quoteItemId: oldItem.id, decision: 'accepted' }), 409, 'STATE_CONFLICT');
      await expectRejected(o.command('approve_trade_in_quote', { quoteId: v1.quoteId, reason: 'Duyệt bản cũ.' }), 409, 'STATE_CONFLICT');
      const newItem = (await quoteItem(x, requestId, itemId)).item;
      await x.actor.command('decide_trade_in', { quoteId: v2.quoteId, quoteItemId: newItem.id, decision: 'accepted' });
      await expectRejected(d.command('finalize_trade_in', { itemId, quoteItemId: oldItem.id }), 409, 'STATE_CONFLICT');
      expect((await d.command('finalize_trade_in', { itemId, quoteItemId: newItem.id })).creditVnd).toBe('3200000');
      expect(await creditOf(x)).toBe(3_200_000n);
    });
  });

  test('[ADM-15-A-007] báo giá hết hạn: khách quyết thì hồ sơ sang "chờ liên hệ", không chốt được; báo giá mới thì khách đồng ý được', async ({ as }) => {
    const o = await as('owner'), d = await as('order');
    await withCustomer('a15g', async x => {
      const { requestId } = await requestTradeIn(x);
      const [itemId] = await inspectedTradeIn(requestId);
      const q = await o.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '2000000' }] });
      expireTradeInQuoteNow(q.quoteId);
      const { item } = await quoteItem(x, requestId, itemId);
      expect(await x.actor.command('decide_trade_in', { quoteId: q.quoteId, quoteItemId: item.id, decision: 'accepted' })).toMatchObject({ state: 'contact_pending', expired: true });
      expect((await tradeRow(o, requestId)).state).toBe('contact_pending');
      await expectRejected(d.command('finalize_trade_in', { itemId, quoteItemId: item.id }), 409, 'STATE_CONFLICT');
      const again = await o.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '2000000' }] });
      expect((await tradeRow(o, requestId)).state).toBe('quoted');
      const fresh = (await quoteItem(x, requestId, itemId)).item;
      await x.actor.command('decide_trade_in', { quoteId: again.quoteId, quoteItemId: fresh.id, decision: 'accepted' });
      expect((await d.command('finalize_trade_in', { itemId, quoteItemId: fresh.id })).creditVnd).toBe('2000000');
      expect(await creditOf(x)).toBe(2_000_000n);
    });
  });

  test('[ADM-15-A-008] khách từ chối tại quầy: K trao trả máy, hồ sơ "đã trả lại", số dư không đổi; trao trả lần hai 409', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    await withCustomer('a15h', async x => {
      const { requestId } = await requestTradeIn(x);
      const [itemId] = await inspectedTradeIn(requestId);
      const q = await o.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '1500000' }] });
      const { item } = await quoteItem(x, requestId, itemId);
      await x.actor.command('decide_trade_in', { quoteId: q.quoteId, quoteItemId: item.id, decision: 'rejected' });
      expect((await tradeRow(k, requestId)).items[0].state).toBe('rejected');
      expect(await k.command('return_trade_in', { itemId, note: 'Đã trao trả máy cho khách tại quầy.' })).toEqual({ itemId, state: 'returned' });
      expect((await tradeRow(k, requestId)).state).toBe('returned');
      await expectRejected(k.command('return_trade_in', { itemId, note: 'Trao trả lần hai.' }), 409, 'STATE_CONFLICT');
      expect(await creditOf(x)).toBe(0n);
    });
  });

  test('[ADM-15-A-009] gửi từ xa: kiểm trước khi kiện đến 409; kiện đến thì cần ảnh đúng hồ sơ; khách từ chối thì trả qua vận đơn, không trao tại quầy', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse');
    const { requestId } = await requestTradeIn(c, { remote: true });
    let row = await tradeRow(k, requestId);
    expect(row.shipments).toEqual([expect.objectContaining({ direction: 'inbound', state: 'created' })]);
    const itemId = row.items[0].id;
    await expectRejected(k.command('inspect_trade_in', { itemId, condition: inspection, evidenceIds: [] }), 409, 'STATE_CONFLICT');
    await k.command('receive_trade_in', { requestId, note: 'Kiện tới, đã mở kiểm.' });
    expect((await tradeRow(k, requestId)).shipments[0].state).toBe('delivered');
    await expectRejected(k.command('inspect_trade_in', { itemId, condition: inspection, evidenceIds: [] }), 400, 'VALIDATION_ERROR');
    const other = (await requestTradeIn(c, { remote: true })).requestId;
    const wrong = await evidence(k, 'trade_in', other);
    await expectRejected(k.command('inspect_trade_in', { itemId, condition: inspection, evidenceIds: [wrong] }), 409, 'STATE_CONFLICT');
    const right = await evidence(k, 'trade_in', requestId);
    await k.command('inspect_trade_in', { itemId, condition: inspection, evidenceIds: [right] });
    row = await tradeRow(d, requestId);
    expect(row.items[0].photos.map((p: any) => p.id)).toEqual([right]);
    const q = await d.command('quote_trade_in', { requestId, expiresAt: tomorrow(), items: [{ itemId, offeredVnd: '1000000' }] });
    const { item } = await quoteItem(c, requestId, itemId);
    await c.actor.command('decide_trade_in', { quoteId: q.quoteId, quoteItemId: item.id, decision: 'rejected' });
    row = await tradeRow(d, requestId);
    const back = row.shipments.find((s: any) => s.direction === 'outbound');
    expect(back).toMatchObject({ state: 'created' });
    await expectRejected(k.command('return_trade_in', { itemId, note: 'Trao tại quầy.' }), 409, 'STATE_CONFLICT');
    await d.command('trade_in_shipment', { shipmentId: back.id, status: 'in_transit', note: 'Đã gửi trả máy.' });
    await d.command('trade_in_shipment', { shipmentId: back.id, status: 'delivered', note: 'Khách đã nhận lại máy.' });
    row = await tradeRow(d, requestId);
    expect([row.state, row.items[0].state]).toEqual(['returned', 'returned']);
  });

  test('[ADM-15-A-010] một máy đang có hồ sơ thu cũ thì không gửi hồ sơ thứ hai cùng mã máy', async () => {
    const identifier = 'TIDUP' + randomUUID().replace(/-/g, '').slice(0, 10).toUpperCase();
    await requestTradeIn(c, { identifier });
    await expectRejected(requestTradeIn(c, { identifier }), 409, 'STATE_CONFLICT');
  });
});
