// 16 BotZone Care, tầng A — see cases/admin/16-care.md
// Each test buys its own product with Care; clock.ts moves the Care window so it began yesterday.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, placeOrder, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { lotUnits, adminAvailable } from '../fixtures/goods';
import { sellable, activeCare, deliveredOrder, requestCare, claimRow, care, lotRow, refundCase, notices } from '../fixtures/aftersales';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a16' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const withCare = (o: { tracking?: 'quantity' | 'serialized'; quantity?: number; label: string }) => sellable({ ...o, careFeeVnd: '200000' });
const events = (row: any) => row.history.map((h: any) => h.event);

test.describe('16 BotZone Care', () => {
  test('[ADM-16-A-001] ma trận quyền theo bước: D nhận và đóng, K kiểm/sửa/kết luận, O duyệt đổi/hoàn/từ chối, K hoặc O đổi máy; O/D/K đọc hồ sơ', async ({ as }) => {
    await expectMatrix('GET admin/data/warranty', as, ['owner', 'order', 'warehouse'], getProbe('/api/admin/data/warranty?pageSize=1'), c.actor);
    await expectMatrix('request_warranty', as, ['customer'], commandProbe('request_warranty', { entitlementId: randomUUID(), damageKind: 'hardware', description: 'Máy tự tắt nguồn.' }), c.actor);
    const steps: [string, string[]][] = [['receive', ['order']], ['close', ['order']], ['inspect', ['warehouse']], ['repair', ['warehouse']], ['repaired', ['warehouse']], ['unrepairable', ['warehouse']],
      ['replace', ['owner', 'warehouse']], ['approve_replace', ['owner']], ['refund', ['owner']], ['reject', ['owner']]];
    for (const [action, roles] of steps) await expectMatrix('process_warranty ' + action, as, roles, commandProbe('process_warranty', { claimId: randomUUID(), action, note: 'Bước thử.' }), c.actor);
  });

  test('[ADM-16-A-002] sửa được: D nhận (máy vào khu dịch vụ) → K kiểm → K sửa (gói Care đã dùng) → K sửa xong → D trả máy, đóng; khách nhận thông báo từng bước', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse');
    const p = await withCare({ label: 'Care sửa 16' });
    const { entitlementId } = await activeCare(c, p);
    const { claimId, state } = await requestCare(c, entitlementId);
    expect(state).toBe('requested');
    expect(await claimRow(d, claimId)).toMatchObject({ state: 'requested', sku: p.sku, used: false, approved: false });
    expect(await care(d, claimId, 'receive')).toEqual({ claimId, state: 'received' });
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 1 });
    expect((await care(k, claimId, 'inspect', { damageKind: 'hardware' })).state).toBe('inspected');
    expect((await care(k, claimId, 'repair')).state).toBe('repairing');
    expect((await claimRow(k, claimId)).used).toBe(true);
    expect((await care(k, claimId, 'repaired')).state).toBe('repaired');
    expect((await care(d, claimId, 'close')).state).toBe('closed');
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 0 });
    const row = await claimRow(d, claimId);
    expect(events(row)).toEqual(['request', 'receive', 'inspect', 'repair', 'repaired', 'close']);
    expect(row.history.find((h: any) => h.event === 'repair')).toMatchObject({ role: 'warehouse_staff', note: 'Bước repair (e2e).' });
    expect((await notices(c, 'warranty')).filter(n => n.entity_id === claimId)).toHaveLength(5);
  });

  test('[ADM-16-A-003] ngoài phạm vi: khách khai rơi vỡ thì bị từ chối ngay; K kiểm ra vào nước thì từ chối; D đóng hồ sơ', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse');
    const p = await withCare({ label: 'Care từ chối 16' });
    const { entitlementId } = await activeCare(c, p);
    const first = await requestCare(c, entitlementId, 'accidental');
    expect(first.state).toBe('rejected');
    expect((await claimRow(d, first.claimId)).inspection_result).toContain('không bảo vệ rơi vỡ/vào nước');
    const second = await requestCare(c, entitlementId, 'hardware');
    await care(d, second.claimId, 'receive');
    expect((await care(k, second.claimId, 'inspect', { damageKind: 'liquid' })).state).toBe('rejected');
    await expectRejected(care(k, second.claimId, 'repair'), 409, 'STATE_CONFLICT');
    expect((await care(d, second.claimId, 'close')).state).toBe('closed');
    expect(await lotRow(k, p.lotId)).toMatchObject({ quarantine: 0 });
  });

  test('[ADM-16-A-004] đổi máy có serial: K chưa đổi được khi O chưa duyệt; O duyệt kèm máy thay → K đổi đúng máy: máy cũ cách ly lỗi, máy mới giao khách; D đóng', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse'), o = await as('owner');
    const p = await withCare({ label: 'Care đổi máy 16', tracking: 'serialized', quantity: 3 });
    const { entitlementId, order } = await activeCare(c, p);
    const oldUnit = order.units.find((u: any) => u.inventory_unit_id).inventory_unit_id;
    const { claimId } = await requestCare(c, entitlementId);
    await care(d, claimId, 'receive');
    expect((await lotUnits(k, p.lotId)).find(u => u.id === oldUnit)!.custody_status).toBe('service');
    await care(k, claimId, 'inspect', { damageKind: 'hardware' });
    expect((await care(k, claimId, 'unrepairable')).state).toBe('replace');
    const forK = await claimRow(k, claimId);
    expect(forK.approved).toBe(false);
    expect(forK.candidates).toHaveLength(2);
    expect((await claimRow(d, claimId)).candidates).toBeUndefined();
    const replacement = forK.candidates[0];
    await expectRejected(care(k, claimId, 'replace', { replacementUnitId: replacement.id }), 409, 'STATE_CONFLICT');
    expect(await care(o, claimId, 'approve_replace', { replacementUnitId: replacement.id })).toEqual({ claimId, state: 'replace', requiresWarehouseHandoff: true });
    const approved = await claimRow(k, claimId);
    expect(approved.approved).toBe(true);
    expect(approved.history.find((h: any) => h.event === 'replace_approved')).toMatchObject({ role: 'owner', unitId: replacement.id, serial: replacement.serial });
    expect((await care(k, claimId, 'replace', { replacementUnitId: replacement.id })).state).toBe('replaced');
    const units = await lotUnits(k, p.lotId);
    expect(units.find(u => u.id === oldUnit)).toMatchObject({ custody_status: 'quarantine', condition_status: 'faulty' });
    expect(units.find(u => u.id === replacement.id)!.custody_status).toBe('shipped');
    expect(await adminAvailable(k, p.sku)).toBe(1);
    expect((await claimRow(d, claimId)).replacement).toMatchObject({ newSerial: replacement.serial });
    expect((await care(d, claimId, 'close')).state).toBe('closed');
  });

  test('[ADM-16-A-005] đổi phụ kiện (theo số lượng): lấy 1 từ lô còn hàng, món cũ vào cách ly', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse'), o = await as('owner');
    const p = await withCare({ label: 'Care đổi phụ kiện 16', quantity: 3 });
    const { entitlementId } = await activeCare(c, p);
    const { claimId } = await requestCare(c, entitlementId);
    await care(d, claimId, 'receive');
    await care(k, claimId, 'inspect', { damageKind: 'hardware' });
    await care(k, claimId, 'unrepairable');
    await care(o, claimId, 'approve_replace', { replacementLotId: p.lotId });
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 1 });
    expect((await care(k, claimId, 'replace', { replacementLotId: p.lotId })).state).toBe('replaced');
    expect(await lotRow(k, p.lotId)).toMatchObject({ qty_on_hand: 1, quarantine: 1 });
    expect((await claimRow(d, claimId)).replacement).toMatchObject({ oldLotId: p.lotId, newLotId: p.lotId });
    expect((await care(d, claimId, 'close')).state).toBe('closed');
  });

  test('[ADM-16-A-006] hoàn tiền thay đổi máy: còn cùng SKU thì 409; hết hàng thì O lập chứng từ giảm, hoàn xong hồ sơ "đã hoàn"', async ({ as, orders }) => {
    const d = await as('order'), k = await as('warehouse'), o = await as('owner');
    const p = await withCare({ label: 'Care hoàn 16', quantity: 2 });
    const { entitlementId, orderId } = await activeCare(c, p);
    const { claimId } = await requestCare(c, entitlementId);
    await care(d, claimId, 'receive');
    await care(k, claimId, 'inspect', { damageKind: 'hardware' });
    await care(k, claimId, 'unrepairable');
    await expectRejected(care(o, claimId, 'refund'), 409, 'STATE_CONFLICT');
    // The last unit goes to another order, so none of this version is left to swap.
    const hold = await placeOrder(c, [{ variantId: p.variantId, quantity: 1 }]); orders.push(hold.orderId);
    expect(await adminAvailable(k, p.sku)).toBe(0);
    const cn = await care(o, claimId, 'refund');
    expect(cn).toMatchObject({ creditNoteNo: expect.stringMatching(/^CN-/), totalVnd: '990000' });
    const row = await claimRow(d, claimId);
    expect(row).toMatchObject({ state: 'refund', entitlement_state: 'refunded', credit_note_no: cn.creditNoteNo });
    expect(await refundCase(o, cn.creditNoteId)).toMatchObject({ warranty_claim_id: claimId, claim_state: 'refund', remaining_vnd: '990000' });
    expect(await o.command('execute_refund', { creditNoteId: cn.creditNoteId, outcome: 'success' })).toMatchObject({ status: 'completed', totalVnd: '990000' });
    expect((await claimRow(d, claimId)).state).toBe('refunded');
    expect((await c.actor.get('/api/orders/' + orderId)).refunds.map((r: any) => String(r.amount_vnd))).toEqual(['990000']);
    expect((await care(d, claimId, 'close')).state).toBe('closed');
  });

  test('[ADM-16-A-007] sai bước bị 409: D đóng hồ sơ chưa xử lý, K kiểm/sửa khi chưa nhận máy, O từ chối khi chưa kiểm; khách không mở hồ sơ thứ hai khi đang có hồ sơ', async ({ as }) => {
    const d = await as('order'), k = await as('warehouse'), o = await as('owner');
    const p = await withCare({ label: 'Care sai bước 16' });
    const { entitlementId } = await activeCare(c, p);
    const { claimId } = await requestCare(c, entitlementId);
    await expectRejected(care(d, claimId, 'close'), 409, 'STATE_CONFLICT');
    await expectRejected(care(k, claimId, 'inspect', { damageKind: 'hardware' }), 409, 'STATE_CONFLICT');
    await expectRejected(o.command('process_warranty', { claimId, action: 'reject', note: 'Từ chối thử.' }), 409, 'STATE_CONFLICT');
    await expectRejected(requestCare(c, entitlementId), 409, 'STATE_CONFLICT');
    await care(d, claimId, 'receive');
    await expectRejected(care(k, claimId, 'repair'), 409, 'STATE_CONFLICT');
    await expectRejected(care(d, claimId, 'receive'), 409, 'STATE_CONFLICT');
    expect((await claimRow(o, claimId)).state).toBe('received');
  });

  test('[ADM-16-A-008] gói Care chưa đến hạn (vừa mua) thì khách chưa gửi yêu cầu được', async () => {
    const p = await withCare({ label: 'Care chưa hạn 16' });
    const { orderId } = await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1, care: true }]);
    const ent = (await c.actor.get('/api/account')).entitlements.find((e: any) => e.order_id === orderId);
    await expectRejected(requestCare(c, ent.id), 409, 'STATE_CONFLICT');
  });
});
