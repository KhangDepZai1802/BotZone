// X04 Thu cũ: yêu cầu → nhận → kiểm → báo giá → khách quyết → chốt → số dư — see cases/cross/X04-thu-cu-so-du.md
// Khách gửi yêu cầu trên web (chỉ chọn mẫu, nên không có giá trần) → K nhận, kiểm → D báo giá (cần O duyệt) → O duyệt
// → khách chấp nhận trên web → D chốt → số dư tăng → khách dùng số dư khi đặt hàng trên web (/en, sản phẩm riêng).
import { test, expect, goto, signIn } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, freshCatalogue, ADDRESS, seedBrowserCart, quote, confirmAndHandoff, deliver, type Customer } from '../fixtures/data';
import { amountOf, digits as amount, noOffer, placeFromReview, priced, reviewOrder, summaryBox } from '../fixtures/checkout';
import { sellable, tradeRow, quoteItem, creditOf, notices, inspection } from '../fixtures/aftersales';

test.describe.configure({ mode: 'serial' });
let c: Customer;
const s = { requestId: '', itemId: '', quoteId: '', quoteItemId: '', orderId: '' };
test.beforeAll(async () => { c = await newCustomer({ tag: 'x04' }); });
test.afterAll(async () => { await c?.actor.dispose(); });
const tomorrow = () => new Date(Date.now() + 86400_000).toISOString();
const digits = (t: string | null) => BigInt((t ?? '').replace(/\D/g, '') || '0');

test.describe('X04 Thu cũ → số dư mua hàng', () => {
  test('[X04-001] khách gửi yêu cầu thu cũ tại cửa hàng trên web; K thấy yêu cầu "requested", không có giá trần vì khách chưa chọn phiên bản', async ({ page, context, as }) => {
    await signIn(context, c.email, c.password);
    const product = (await freshCatalogue()).products.find((p: any) => p.modelCode === 'P13' || p.slug === 'p13');
    await goto(page, '/vi/trade-in');
    await page.getByRole('combobox', { name: 'Sản phẩm Apple', exact: true }).click();
    await page.getByRole('option', { name: product.name, exact: true }).click();
    await page.getByLabel('IMEI / Serial (nếu có)', { exact: true }).fill('X04' + Date.now());
    const sent = page.waitForResponse((r: any) => r.url().endsWith('/api/commands') && r.request().postDataJSON()?.command === 'request_trade_in');
    await page.getByRole('button', { name: 'Gửi yêu cầu thu cũ' }).click();
    const response = await sent;
    expect(response.status(), await response.text()).toBe(200);
    s.requestId = (await response.json()).requestId;
    await expect(page.getByRole('heading', { name: 'Đã gửi yêu cầu thu cũ' })).toBeVisible();
    const row = await tradeRow(await as('warehouse'), s.requestId);
    expect(row).toMatchObject({ reception_method: 'store', state: 'requested' });
    s.itemId = row.items[0].id;
  });

  test('[X04-002] K nhận và kiểm; D báo giá 1.500.000 ₫ cần O duyệt: web hiện "Chờ duyệt báo giá", không có nút chấp nhận', async ({ page, context, as }) => {
    const k = await as('warehouse'), d = await as('order');
    await k.command('receive_trade_in', { requestId: s.requestId, note: 'Khách mang máy tới quầy.' });
    await k.command('inspect_trade_in', { itemId: s.itemId, condition: inspection });
    const row = await tradeRow(d, s.requestId);
    expect(row.state).toBe('inspected');
    expect(row.items[0].capVnd).toBeNull();
    const q = await d.command('quote_trade_in', { requestId: s.requestId, expiresAt: tomorrow(), items: [{ itemId: s.itemId, offeredVnd: '1500000' }] });
    expect(q).toMatchObject({ version: 1, requiresOwnerApproval: true });
    s.quoteId = q.quoteId;
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/account?tab=tradeIns');
    await expect(page.getByText('Chờ duyệt báo giá')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Chấp nhận', exact: true })).toHaveCount(0);
    const { item } = await quoteItem(c, s.requestId, s.itemId);
    const early = await c.actor.tryCommand('decide_trade_in', { quoteId: s.quoteId, quoteItemId: item.id, decision: 'accepted' });
    expect(early.status, JSON.stringify(early.body)).toBe(409);
  });

  test('[X04-003] O duyệt báo giá; khách chấp nhận trên web; D chốt: số dư tăng đúng 1.500.000 ₫ một lần, web hiện số dư', async ({ page, context, as }) => {
    const o = await as('owner'), d = await as('order');
    expect(await o.command('approve_trade_in_quote', { quoteId: s.quoteId, reason: 'Máy đẹp, giá hợp lý.' })).toMatchObject({ approved: true });
    expect((await tradeRow(d, s.requestId)).quotes[0]).toMatchObject({ quotedBy: 'demo-nv01', approvedBy: 'demo-owner' });
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/account?tab=tradeIns');
    const decision = page.waitForResponse((r: any) => r.url().endsWith('/api/commands') && r.request().postDataJSON()?.command === 'decide_trade_in');
    await page.getByRole('button', { name: 'Chấp nhận', exact: true }).click();
    expect((await decision).status()).toBe(200);
    const { item } = await quoteItem(c, s.requestId, s.itemId);
    expect(item.decision).toBe('accepted');
    s.quoteItemId = item.id;
    expect(await creditOf(c)).toBe(0n);
    expect(await d.command('finalize_trade_in', { itemId: s.itemId, quoteItemId: s.quoteItemId })).toMatchObject({ state: 'completed', creditVnd: '1500000' });
    expect(await d.command('finalize_trade_in', { itemId: s.itemId, quoteItemId: s.quoteItemId })).toMatchObject({ alreadyFinalized: true });
    expect(await creditOf(c)).toBe(1_500_000n);
    expect((await notices(c, 'trade_in')).filter(n => n.entity_id === s.requestId).length).toBeGreaterThanOrEqual(2);
    await goto(page, '/vi/account');
    await expect(page.locator('.kpi-card').filter({ hasText: 'Số dư mua hàng' })).toContainText('1.500.000');
  });

  test('[X04-004] khách bật "Use store credit" khi đặt hàng trên web: số dư trả hết 1.020.000 ₫, không còn tiền phải trả; đơn giữ số dư đến khi hoàn tất rồi ghi khoản số dư; số dư còn 480.000 ₫', async ({ page, context }) => {
    const p = await sellable({ label: 'Dùng số dư X04', quantity: 2 });
    await signIn(context, c.email, c.password);
    await seedBrowserCart(page, [{ variantId: p.variantId, quantity: 1 }]);
    await goto(page, '/en/checkout');
    await noOffer(page);
    await expect(page.getByRole('switch', { name: /Use store credit/ })).toBeEnabled();
    await page.getByRole('switch', { name: /Use store credit/ }).check();
    await priced(page);
    await noOffer(page); // a promotion started by a parallel spec since the first look would apply by itself
    const summary = summaryBox(page);
    expect(amount(await summary.locator('.summary-total').textContent())).toBe(1_020_000n);
    await expect(amountOf(summary, 'Store credit')).toContainText('1,020,000');
    await expect(amountOf(summary, 'To pay')).toContainText('0');
    for (const [label, value] of [['Recipient', ADDRESS.recipient], ['Phone number', ADDRESS.phone], ['Province / City', ADDRESS.province], ['Ward', ADDRESS.ward], ['Street address', ADDRESS.addressLine]] as const)
      await page.getByLabel(label, { exact: true }).fill(value);
    await reviewOrder(page);
    s.orderId = await placeFromReview(page);
    // The credit is held by the pending order: only the other 480.000 ₫ can still be used.
    await expectRejected(quote(c, [{ variantId: p.variantId, quantity: 1 }], { creditVnd: '500000' }), 409, 'BALANCE_INSUFFICIENT');
    expect(BigInt((await quote(c, [{ variantId: p.variantId, quantity: 1 }], { creditVnd: '480000' })).creditVnd)).toBe(480_000n);
    await confirmAndHandoff(s.orderId);
    await deliver(s.orderId, false); // nothing left to collect on delivery
    const order = await c.actor.get('/api/orders/' + s.orderId);
    expect(order.order.order_status).toBe('completed');
    expect(order.receipts.map((r: any) => [r.tender_kind, String(r.amount_vnd)])).toEqual([['store_credit', '1020000']]);
    expect(await creditOf(c)).toBe(480_000n);
    await goto(page, '/en/orders/' + s.orderId);
    await expect(page.locator('.summary-line').filter({ hasText: 'Store credit used' })).toContainText('1,020,000');
  });
});
