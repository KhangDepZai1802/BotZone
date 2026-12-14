// 13 Trả hàng, tầng A — see cases/admin/13-tra-hang.md
// Every test sells its own product (for sale on /en only) to this file's customer, so lot counts are exact.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { deliveredDaysAgo } from '../fixtures/clock';
import { lotUnits, adminAvailable } from '../fixtures/goods';
import { sellable, deliveredOrder, requestReturn, returnRow, inspectedReturn, lotRow, notices } from '../fixtures/aftersales';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a13' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const step = (row: any, name: string) => row.history.find((h: any) => h.step === name);

test.describe('13 Trả hàng', () => {
  test('[ADM-13-A-001] ma trận quyền: D tiếp nhận và gửi trả, K nhận và kiểm, O quyết định; khách gửi yêu cầu; O/D/K đọc hồ sơ', async ({ as }) => {
    await expectMatrix('GET admin/data/returns', as, ['owner', 'order', 'warehouse'], getProbe('/api/admin/data/returns?pageSize=1'), c.actor);
    await expectMatrix('request_return', as, ['customer'], commandProbe('request_return', { reason: 'defective', items: [] }), c.actor);
    const rules: [string, string[]][] = [['approve_return_intake', ['order']], ['receive_return', ['warehouse']], ['inspect_return', ['warehouse']], ['approve_return', ['owner']], ['resolve_return', ['order']]];
    for (const [command, roles] of rules) await expectMatrix(command, as, roles, commandProbe(command, { returnId: randomUUID() }), c.actor);
  });

  test('[ADM-13-A-002] khách gửi yêu cầu: hồ sơ "requested" có đúng món, lý do; khách nhận thông báo', async ({ as }) => {
    const p = await sellable({ label: 'Trả 13' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    const { returnId } = await requestReturn(c, orderId);
    for (const role of ['order', 'warehouse'] as const) {
      const row = await returnRow(await as(role), returnId);
      expect(row).toMatchObject({ state: 'requested', reason: 'defective', order_id: orderId, history: [] });
      expect(row.items).toEqual([expect.objectContaining({ sku: p.sku, qty: 1 })]);
    }
    expect((await notices(c, 'return')).filter(n => n.entity_id === returnId)).toHaveLength(1);
  });

  test('[ADM-13-A-003] D tiếp nhận: duyệt ghi người và ghi chú, khách nhận ghi chú; duyệt lần hai 409; từ chối thì K không kiểm được', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse');
    const p = await sellable({ label: 'Tiếp nhận 13' });
    const { orderId, order } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 2 }]);
    const units = order.units.filter((u: any) => order.items.find((i: any) => i.id === u.order_item_id)?.line_type === 'product');
    const a = await requestReturn(c, orderId, { units: [units[0]] }), b = await requestReturn(c, orderId, { units: [units[1]] });
    expect(await d.command('approve_return_intake', { returnId: a.returnId, approve: true, reason: 'Hàng lỗi nguồn, mời gửi về.' })).toEqual({ returnId: a.returnId, state: 'approved' });
    expect(step(await returnRow(d, a.returnId), 'intake')).toMatchObject({ approved: true, note: 'Hàng lỗi nguồn, mời gửi về.', by: 'demo-nv01' });
    expect((await notices(c, 'return')).some(n => n.entity_id === a.returnId && n.message === 'Hàng lỗi nguồn, mời gửi về.')).toBe(true);
    await expectRejected(d.command('approve_return_intake', { returnId: a.returnId, approve: true, reason: 'Duyệt lần hai.' }), 409, 'STATE_CONFLICT');
    expect((await d.command('approve_return_intake', { returnId: b.returnId, approve: false, reason: 'Ảnh không cho thấy lỗi.' })).state).toBe('rejected');
    await expectRejected(k.command('inspect_return', { returnId: b.returnId, condition: 'new', eligible: true, note: 'Kiểm thử.' }), 409, 'STATE_CONFLICT');
    expect(step(await returnRow(d, b.returnId), 'intake').approved).toBe(false);
  });

  test('[ADM-13-A-004] sai bước bị 409 và không đổi gì: kho nhận/kiểm hồ sơ chưa tiếp nhận; O quyết định khi chưa kiểm; D gửi trả hồ sơ đang xử lý', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse'), o = await as('owner');
    const p = await sellable({ label: 'Sai bước 13' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    const { returnId } = await requestReturn(c, orderId);
    await expectRejected(k.command('receive_return', { returnId, note: 'Nhận thử.' }), 409, 'STATE_CONFLICT');
    await expectRejected(k.command('inspect_return', { returnId, condition: 'new', eligible: true, note: 'Kiểm thử.' }), 409, 'STATE_CONFLICT');
    await expectRejected(o.command('approve_return', { returnId, restock: false, reason: 'Duyệt thử.' }), 409, 'STATE_CONFLICT');
    await d.command('approve_return_intake', { returnId, approve: true, reason: 'Đồng ý nhận lại hàng.' });
    await expectRejected(o.command('approve_return', { returnId, restock: false, reason: 'Duyệt thử.' }), 409, 'STATE_CONFLICT');
    await expectRejected(d.command('resolve_return', { returnId, trackingNo: 'TRK-THU', note: 'Gửi thử.' }), 409, 'STATE_CONFLICT');
    expect((await returnRow(o, returnId)).state).toBe('approved');
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 0 });
  });

  test('[ADM-13-A-005] nhận → kiểm mới, đủ điều kiện → O duyệt về tồn: chứng từ giảm đúng giá món, lô cộng lại 1, hết cách ly', async ({ as }) => {
    const k = await as('warehouse'), o = await as('owner');
    const p = await sellable({ label: 'Về tồn 13' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 2 }]);
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 1, quarantine: 0 });
    const { returnId } = await requestReturn(c, orderId);
    await inspectedReturn(returnId, { condition: 'new', eligible: true });
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 1, quarantine: 1 });
    const row = await returnRow(k, returnId);
    expect(row.state).toBe('inspected');
    expect(step(row, 'receive')).toMatchObject({ by: 'demo-warehouse' });
    expect(step(row, 'inspect')).toMatchObject({ condition: 'new', eligible: true, by: 'demo-warehouse' });
    const r = await o.command('approve_return', { returnId, restock: true, reason: 'Hàng còn nguyên, nhập lại tồn.' });
    expect(r).toMatchObject({ creditNoteNo: expect.stringMatching(/^CN-\d{14}-[0-9A-F]{8}$/), totalVnd: '990000' });
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 0 });
    expect(await adminAvailable(k, p.sku)).toBe(2);
    const done = await returnRow(o, returnId);
    expect(done.state).toBe('credited');
    expect(step(done, 'decision')).toMatchObject({ decision: 'credited', restock: true, creditNoteNo: r.creditNoteNo, totalVnd: '990000' });
    // The warehouse reads the decision and the credit note, never its amount.
    const forK = step(await returnRow(k, returnId), 'decision');
    expect(forK.creditNoteNo).toBe(r.creditNoteNo);
    expect(forK.totalVnd).toBeUndefined();
  });

  test('[ADM-13-A-006] hàng đã mở hộp: về tồn bị 409; giữ cách ly thì vẫn lập chứng từ, lô không cộng, cách ly còn 1', async ({ as }) => {
    const k = await as('warehouse'), o = await as('owner');
    const p = await sellable({ label: 'Đã mở 13' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 2 }]);
    const { returnId } = await requestReturn(c, orderId);
    await inspectedReturn(returnId, { condition: 'opened', eligible: true });
    await expectRejected(o.command('approve_return', { returnId, restock: true, reason: 'Nhập lại tồn.' }), 409, 'STATE_CONFLICT');
    expect((await returnRow(o, returnId)).state).toBe('inspected');
    const r = await o.command('approve_return', { returnId, restock: false, reason: 'Hàng đã mở, giữ cách ly.' });
    expect(r.totalVnd).toBe('990000');
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 1, quarantine: 1 });
  });

  test('[ADM-13-A-007] không đủ điều kiện → O xác nhận từ chối → D gửi trả có mã vận đơn: hết cách ly, khách nhận mã; gửi lần hai 409', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse'), o = await as('owner');
    const p = await sellable({ label: 'Từ chối 13' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    const { returnId } = await requestReturn(c, orderId);
    await inspectedReturn(returnId, { condition: 'used', eligible: false });
    expect(await o.command('approve_return', { returnId, restock: false, reason: 'Máy có vết rơi, không thuộc diện trả.' })).toEqual({ returnId, state: 'rejected', requiresReturnDisposition: true });
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 1 });
    const tracking = 'TRK' + randomUUID().slice(0, 8).toUpperCase();
    expect(await d.command('resolve_return', { returnId, trackingNo: tracking, note: 'Gửi trả qua GHN.' })).toMatchObject({ state: 'rejected', trackingNo: tracking, leftQuarantine: 1 });
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 0 });
    expect(step(await returnRow(d, returnId), 'sendback')).toMatchObject({ trackingNo: tracking, by: 'demo-nv01' });
    expect((await notices(c, 'return')).some(n => n.entity_id === returnId && n.message.includes(tracking))).toBe(true);
    await expectRejected(d.command('resolve_return', { returnId, trackingNo: 'TRK-LAN2', note: 'Gửi lần hai.' }), 409, 'STATE_CONFLICT');
    // No credit note for a refused case.
    expect(step(await returnRow(o, returnId), 'decision')).toMatchObject({ decision: 'rejected' });
  });

  test('[ADM-13-A-008] hồ sơ bị từ chối ngay khi tiếp nhận (hàng chưa về cửa hàng) không ghi gửi trả được', async ({ as }) => {
    const d = await as('order');
    const p = await sellable({ label: 'Từ chối sớm 13' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    const { returnId } = await requestReturn(c, orderId);
    await d.command('approve_return_intake', { returnId, approve: false, reason: 'Ảnh không cho thấy lỗi.' });
    const r = await d.tryCommand('resolve_return', { returnId, trackingNo: 'TRK-KHONG-CO-HANG', note: 'Gửi trả hàng.' });
    expect(r.status, 'the store never received these goods: ' + JSON.stringify(r.body)).toBe(409);
    expect((await notices(c, 'return')).some(n => n.entity_id === returnId && n.message.includes('TRK-KHONG-CO-HANG'))).toBe(false);
  });

  test('[ADM-13-A-009] quá hạn trả hàng của đơn (14 ngày sau giao) thì khách không gửi được', async () => {
    const p = await sellable({ label: 'Quá hạn 13' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    deliveredDaysAgo(orderId, 15);
    const detail = await c.actor.get('/api/orders/' + orderId);
    const unit = detail.units.find((u: any) => detail.items.find((i: any) => i.id === u.order_item_id).line_type === 'product');
    await expectRejected(c.actor.command('request_return', { orderId, reason: 'defective', evidenceIds: [], items: [{ orderItemId: unit.order_item_id, unitIds: [unit.id] }] }), 409, 'STATE_CONFLICT');
  });

  test('[ADM-13-A-010] trả cả đơn: chứng từ giảm gồm cả phí giao; trả một phần thì không', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Cả đơn 13' });
    const whole = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    expect(String(whole.order.order.total_vnd)).toBe('1020000');
    const a = await requestReturn(c, whole.orderId);
    await inspectedReturn(a.returnId, { condition: 'faulty', eligible: true });
    expect((await o.command('approve_return', { returnId: a.returnId, restock: false, reason: 'Lỗi phần cứng, trả cả đơn.' })).totalVnd).toBe('1020000');
    const part = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 2 }]);
    const b = await requestReturn(c, part.orderId);
    await inspectedReturn(b.returnId, { condition: 'faulty', eligible: true });
    expect((await o.command('approve_return', { returnId: b.returnId, restock: false, reason: 'Lỗi một chiếc.' })).totalVnd).toBe('990000');
  });

  test('[ADM-13-A-011] trả máy có Care chưa dùng: chứng từ gồm phí Care, gói Care chuyển "refunded"', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Care 13', careFeeVnd: '200000' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1, care: true }]);
    const { returnId } = await requestReturn(c, orderId);
    await inspectedReturn(returnId, { condition: 'faulty', eligible: true });
    expect((await o.command('approve_return', { returnId, restock: false, reason: 'Lỗi, hoàn cả Care.' })).totalVnd).toBe('1220000');
    const ent = (await c.actor.get('/api/account')).entitlements.find((e: any) => e.order_id === orderId);
    expect(ent.state).toBe('refunded');
  });

  test('[ADM-13-A-012] máy có serial: nhận thì máy vào cách ly; duyệt về tồn thì đúng máy đó khả dụng lại', async ({ as }) => {
    const k = await as('warehouse'), o = await as('owner');
    const p = await sellable({ label: 'Máy 13', tracking: 'serialized', quantity: 2 });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    const { returnId, units } = await requestReturn(c, orderId);
    const unitId = units[0].inventory_unit_id;
    const custody = async () => (await lotUnits(k, p.lotId)).find(u => u.id === unitId)!;
    expect((await custody()).custody_status).toBe('shipped');
    await inspectedReturn(returnId, { condition: 'new', eligible: true });
    expect(await custody()).toMatchObject({ custody_status: 'quarantine', condition_status: 'new' });
    expect(await adminAvailable(k, p.sku)).toBe(1);
    await o.command('approve_return', { returnId, restock: true, reason: 'Máy còn nguyên seal.' });
    expect((await custody()).custody_status).toBe('available');
    expect(await adminAvailable(k, p.sku)).toBe(2);
  });

  test('[ADM-13-A-013] mất phản hồi khi duyệt: cùng khóa trả cùng chứng từ; khóa mới bị 409, chỉ một chứng từ', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Lặp 13' });
    const { orderId, invoiceId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    const { returnId } = await requestReturn(c, orderId);
    await inspectedReturn(returnId, { condition: 'faulty', eligible: true });
    const key = randomUUID(), input = { returnId, restock: false, reason: 'Duyệt trả hàng.' };
    const first = await o.command('approve_return', input, { key });
    expect(await o.command('approve_return', input, { key })).toEqual(first);
    await expectRejected(o.command('approve_return', input), 409, 'STATE_CONFLICT');
    const notes = (await o.get('/api/invoices/' + invoiceId)).creditNotes.filter((n: any) => n.return_request_id === returnId);
    expect(notes).toHaveLength(1);
  });

  test('[ADM-13-A-014] giao sai món: phải ghi món thực nhận; duyệt không được về tồn kể cả hàng mới', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Giao sai 13' });
    const { orderId, order } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }]);
    const unit = order.units.find((u: any) => order.items.find((i: any) => i.id === u.order_item_id).line_type === 'product');
    await expectRejected(c.actor.command('request_return', { orderId, reason: 'wrong_item', evidenceIds: [], items: [{ orderItemId: unit.order_item_id, unitIds: [unit.id] }] }), 400, 'VALIDATION_ERROR');
    const { returnId } = await requestReturn(c, orderId, { reason: 'wrong_item', actual: 'Nhận được ốp lưng màu xanh' });
    expect((await returnRow(o, returnId)).items[0].actual).toBe('Nhận được ốp lưng màu xanh');
    await inspectedReturn(returnId, { condition: 'new', eligible: true });
    await expectRejected(o.command('approve_return', { returnId, restock: true, reason: 'Nhập lại tồn.' }), 409, 'STATE_CONFLICT');
    expect((await o.command('approve_return', { returnId, restock: false, reason: 'Giao sai, lập chứng từ.' })).totalVnd).toBe('1020000');
  });
});
