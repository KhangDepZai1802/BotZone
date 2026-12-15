// X03 Trả hàng → duyệt → nhận → kiểm → chứng từ giảm → hoàn tiền — see cases/cross/X03-tra-hang-hoan-tien.md
// Khách gửi yêu cầu trên web → D duyệt tiếp nhận → K nhận, kiểm → O duyệt, nhập lại kho, lập chứng từ giảm
// → O hoàn tiền (lần đầu thất bại, lần sau thành công) → khách thấy khoản hoàn trên trang đơn. Own product and customer.
import { test, expect, goto, signIn } from '../fixtures/test';
import { newCustomer, type Customer } from '../fixtures/data';
import { sellable, deliveredOrder, returnRow, refundCase, notices, lotRow, type Sellable } from '../fixtures/aftersales';

test.describe.configure({ mode: 'serial' });
let c: Customer;
let p: Sellable;
const s = { orderId: '', returnId: '', creditNoteId: '' };
test.beforeAll(async () => { c = await newCustomer({ tag: 'x03' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const returnsTab = async (page: any) => { await goto(page, '/vi/account?tab=returns'); return page.locator('.panel').filter({ hasText: s.returnId }); };

test.describe('X03 Trả hàng → hoàn tiền', () => {
  test('[X03-001] khách có đơn đã giao, gửi yêu cầu trả cả đơn trên trang đơn: hồ sơ "Đã gửi yêu cầu"; D thấy hồ sơ', async ({ page, context, as }) => {
    p = await sellable({ label: 'Trả hàng X03', quantity: 2 });
    s.orderId = (await deliveredOrder(c, [{ variantId: p.variantId, quantity: 1 }])).orderId;
    expect(await lotRow(await as('owner'), p.lotId)).toMatchObject({ qty_on_hand: 1 });
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/orders/' + s.orderId);
    await page.getByRole('button', { name: 'Yêu cầu trả hàng' }).click();
    const form = page.locator('form').filter({ has: page.getByRole('button', { name: 'Gửi yêu cầu', exact: true }) });
    await form.getByRole('checkbox').first().check();
    const sent = page.waitForResponse((r: any) => r.url().endsWith('/api/commands') && r.request().postDataJSON()?.command === 'request_return');
    await form.getByRole('button', { name: 'Gửi yêu cầu', exact: true }).click();
    const response = await sent;
    expect(response.status(), await response.text()).toBe(200);
    s.returnId = (await response.json()).returnId;
    await expect(page.getByRole('status').filter({ hasText: 'Đã gửi yêu cầu trả hàng.' })).toBeVisible();
    await expect(await returnsTab(page)).toContainText('Đã gửi yêu cầu');
    expect(await returnRow(await as('order'), s.returnId)).toMatchObject({ order_id: s.orderId, state: 'requested' });
  });

  test('[X03-002] D duyệt tiếp nhận → K nhận hàng → K kiểm "còn mới, đủ điều kiện": web "Đã kiểm định"', async ({ page, context, as }) => {
    const d = await as('order'), k = await as('warehouse');
    await d.command('approve_return_intake', { returnId: s.returnId, approve: true, reason: 'Khách gửi lại trong hạn 14 ngày.' });
    expect((await returnRow(k, s.returnId)).state).toBe('approved');
    await k.command('receive_return', { returnId: s.returnId, note: 'Hàng về kho, còn hộp.' });
    await k.command('inspect_return', { returnId: s.returnId, condition: 'new', eligible: true, note: 'Còn nguyên seal.' });
    expect((await returnRow(k, s.returnId)).state).toBe('inspected');
    await signIn(context, c.email, c.password);
    await expect(await returnsTab(page)).toContainText('Đã kiểm định');
  });

  test('[X03-003] O duyệt, nhập lại kho: chứng từ giảm 1.020.000 ₫ (gồm phí giao), lô về 2; web "Đã lập điều chỉnh"; hồ sơ vào hàng chờ hoàn; K đọc hồ sơ không thấy số tiền', async ({ page, context, as }) => {
    const o = await as('owner');
    const cn = await o.command('approve_return', { returnId: s.returnId, restock: true, reason: 'Hàng còn mới, nhập lại kho bán tiếp.' });
    expect(cn).toMatchObject({ totalVnd: '1020000', creditNoteNo: expect.any(String) });
    s.creditNoteId = cn.creditNoteId;
    expect(await lotRow(o, p.lotId)).toMatchObject({ qty_on_hand: 2, quarantine: 0 });
    const forK = (await returnRow(await as('warehouse'), s.returnId)).history.find((x: any) => x.step === 'decision');
    expect(forK).toMatchObject({ creditNoteNo: cn.creditNoteNo });
    expect(forK.totalVnd).toBeUndefined();
    expect(await refundCase(await as('order'), s.creditNoteId)).toMatchObject({ return_state: 'credited', remaining_vnd: '1020000', refunded_vnd: '0' });
    await signIn(context, c.email, c.password);
    await expect(await returnsTab(page)).toContainText('Đã lập điều chỉnh');
  });

  test('[X03-004] O hoàn tiền: lần đầu thất bại (chưa có khoản hoàn trên web), lần sau thành công: hồ sơ đóng, trang đơn "Đã hoàn demo 1.020.000 ₫", khách có thông báo', async ({ page, context, as }) => {
    const o = await as('owner');
    expect(await o.command('execute_refund', { creditNoteId: s.creditNoteId, outcome: 'failed' })).toMatchObject({ status: 'failed' });
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/orders/' + s.orderId);
    await expect(page.getByText('Đã hoàn demo')).toHaveCount(0);
    expect(await o.command('execute_refund', { creditNoteId: s.creditNoteId, outcome: 'success' })).toMatchObject({ status: 'completed', cashVnd: '1020000' });
    expect(await refundCase(o, s.creditNoteId)).toMatchObject({ return_state: 'closed', remaining_vnd: '0', refunded_vnd: '1020000', failed_count: 1 });
    expect((await returnRow(o, s.returnId)).state).toBe('closed');
    await goto(page, '/vi/orders/' + s.orderId);
    const line = page.locator('.summary-line').filter({ hasText: 'Đã hoàn tiền' });
    await expect(line).toHaveCount(1);
    await expect(line).toContainText('1.020.000');
    await expect(await returnsTab(page)).toContainText('Đã đóng');
    expect((await notices(c, 'refund')).some(n => n.entity_id === s.orderId)).toBe(true);
  });
});
