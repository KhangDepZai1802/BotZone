// X05 BotZone Care: yêu cầu bảo hành → xử lý → đổi máy — see cases/cross/X05-care-doi-may.md
// Khách có gói Care đang hiệu lực gửi yêu cầu trên web → D nhận máy → K kiểm, kết luận không sửa được → O duyệt đổi
// → K giao máy thay (serial khác) → D đóng hồ sơ. Own serialised product and customer; clock.ts starts Care yesterday.
import { test, expect, goto, signIn } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, type Customer } from '../fixtures/data';
import { lotUnits, adminAvailable } from '../fixtures/goods';
import { sellable, activeCare, claimRow, care, notices, type Sellable } from '../fixtures/aftersales';

test.describe.configure({ mode: 'serial' });
let c: Customer;
let p: Sellable;
const s = { entitlementId: '', claimId: '', oldUnit: '', newUnit: '', newSerial: '' };
test.beforeAll(async () => { c = await newCustomer({ tag: 'x05' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const claimsTab = async (page: any) => { await goto(page, '/vi/account?tab=warranty'); return page.locator('.panel').filter({ hasText: s.claimId }); };

test.describe('X05 Care → đổi máy', () => {
  test('[X05-001] khách có gói Care đang hiệu lực gửi yêu cầu bảo hành trên trang Care; nút khóa khi đã có hồ sơ; D thấy hồ sơ', async ({ page, context, as }) => {
    p = await sellable({ label: 'Care X05', tracking: 'serialized', quantity: 3, careFeeVnd: '200000' });
    const bought = await activeCare(c, p);
    s.entitlementId = bought.entitlementId;
    s.oldUnit = bought.order.units.find((u: any) => u.inventory_unit_id).inventory_unit_id;
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/care');
    const card = page.locator('.order-card').filter({ has: page.getByRole('button', { name: 'Yêu cầu bảo hành' }) });
    await expect(card).toHaveCount(1);
    await expect(card).toContainText('Có hiệu lực');
    await card.getByRole('button', { name: 'Yêu cầu bảo hành' }).click();
    await page.getByRole('combobox', { name: 'Loại sự cố' }).click();
    await page.getByRole('option', { name: 'Lỗi phần cứng' }).click();
    await page.getByLabel('Mô tả chi tiết').fill('Máy tự tắt khi pin còn 40%, đã thử khởi động lại.');
    const sent = page.waitForResponse((r: any) => r.url().endsWith('/api/commands') && r.request().postDataJSON()?.command === 'request_warranty');
    await page.getByRole('button', { name: 'Gửi yêu cầu', exact: true }).click();
    const response = await sent;
    expect(response.status(), await response.text()).toBe(200);
    s.claimId = (await response.json()).claimId;
    await expect(page.getByRole('status').filter({ hasText: 'Đã gửi yêu cầu bảo hành.' })).toBeVisible();
    await goto(page, '/vi/care');
    await expect(card.getByRole('button', { name: 'Yêu cầu bảo hành' })).toBeDisabled();
    await expect(card).toContainText('đang có hồ sơ bảo hành chưa xong');
    expect(await claimRow(await as('order'), s.claimId)).toMatchObject({ state: 'requested', entitlement_id: s.entitlementId });
  });

  test('[X05-002] D nhận máy (máy vào khu dịch vụ) → K kiểm lỗi phần cứng → K kết luận không sửa được: chờ O duyệt đổi, K chưa đổi được; web không báo "đã duyệt" (BUG-012)', async ({ page, context, as }) => {
    const d = await as('order'), k = await as('warehouse');
    await care(d, s.claimId, 'receive');
    expect((await lotUnits(k, p.lotId)).find(u => u.id === s.oldUnit)!.custody_status).toBe('service');
    await care(k, s.claimId, 'inspect', { damageKind: 'hardware' });
    expect((await care(k, s.claimId, 'unrepairable')).state).toBe('replace');
    const forK = await claimRow(k, s.claimId);
    expect(forK.approved).toBe(false);
    expect(forK.candidates).toHaveLength(2);
    s.newUnit = forK.candidates[0].id;
    s.newSerial = forK.candidates[0].serial;
    await expectRejected(care(k, s.claimId, 'replace', { replacementUnitId: s.newUnit }), 409, 'STATE_CONFLICT');
    await signIn(context, c.email, c.password);
    // BUG-012: O has not approved anything yet (O may still refund or reject), so the customer must not read "approved".
    const row = await claimsTab(page);
    await expect(row).toContainText('Không sửa được · chờ phương án');
    await expect(row).not.toContainText('Đã duyệt thay thế');
  });

  test('[X05-003] O duyệt đổi → K giao máy thay: máy cũ cách ly lỗi, máy mới giao khách, lô còn 1; D đóng; web "Đã đóng"', async ({ page, context, as }) => {
    const d = await as('order'), k = await as('warehouse'), o = await as('owner');
    expect(await care(o, s.claimId, 'approve_replace', { replacementUnitId: s.newUnit })).toMatchObject({ state: 'replace', requiresWarehouseHandoff: true });
    expect((await care(k, s.claimId, 'replace', { replacementUnitId: s.newUnit })).state).toBe('replaced');
    const units = await lotUnits(k, p.lotId);
    expect(units.find(u => u.id === s.oldUnit)).toMatchObject({ custody_status: 'quarantine', condition_status: 'faulty' });
    expect(units.find(u => u.id === s.newUnit)!.custody_status).toBe('shipped');
    expect(await adminAvailable(k, p.sku)).toBe(1);
    expect((await claimRow(d, s.claimId)).replacement).toMatchObject({ newSerial: s.newSerial });
    expect((await care(d, s.claimId, 'close')).state).toBe('closed');
    expect((await notices(c, 'warranty')).filter(n => n.entity_id === s.claimId).length).toBeGreaterThanOrEqual(4);
    await signIn(context, c.email, c.password);
    await expect(await claimsTab(page)).toContainText('Đã đóng');
  });
});
