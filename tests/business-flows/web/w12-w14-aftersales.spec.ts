// W12 Trả hàng, W13 BotZone Care / bảo hành, W14 Thu cũ đổi mới — see cases/web/W12…W14
import path from 'node:path';
import { test, expect, goto, signIn } from '../fixtures/test';
import { stockedVariant, completedOrder, placeOrder, newCustomer, freshCatalogue, quote } from '../fixtures/data';
import { newActor, expectRejected } from '../fixtures/api';
import { projectRoot, staffPassword } from '../fixtures/env';

const photo = path.join(projectRoot, 'public', 'brand', 'botzone-icon.png');

async function openReturnForm(page: any, orderId: string) {
  await goto(page, '/vi/orders/' + orderId);
  await page.getByRole('button', { name: 'Yêu cầu trả hàng' }).click();
  return page.locator('form').filter({ has: page.getByRole('button', { name: 'Gửi yêu cầu', exact: true }) });
}

test.describe('W12 Trả hàng', () => {
  test('[WEB-RET-001] gửi yêu cầu trả hàng có ảnh bằng chứng; ảnh là riêng tư @mobile', async ({ page, customer }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await completedOrder(customer, [{ variantId: v.id, quantity: 1 }]);
    const form = await openReturnForm(page, orderId);
    await form.getByRole('checkbox').first().check();
    const upload = page.waitForResponse((r: any) => r.url().endsWith('/api/media') && r.request().method() === 'POST');
    await form.locator('input[type=file]').setInputFiles(photo);
    const uploaded = await (await upload).json();
    await form.getByRole('button', { name: 'Gửi yêu cầu', exact: true }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Đã gửi yêu cầu trả hàng.' })).toBeVisible();
    const ret = (await customer.actor.get('/api/account')).returns.find((r: any) => r.order_id === orderId);
    expect(ret?.state).toBe('requested');
    expect((await customer.actor.raw('GET', uploaded.previewUrl)).status).toBe(200);
    const other = await newCustomer({ tag: 'ret001b' });
    const anon = await newActor({ via: 'web' });
    try {
      expect([403, 404]).toContain((await other.actor.raw('GET', uploaded.previewUrl)).status);
      expect((await anon.raw('GET', uploaded.previewUrl)).status).toBe(401);
    } finally { await other.actor.dispose(); await anon.dispose(); }
  });

  test('[WEB-RET-002] không chọn món nào thì không gửi được', async ({ page, customer }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await completedOrder(customer, [{ variantId: v.id, quantity: 1 }]);
    const form = await openReturnForm(page, orderId);
    let sent = false;
    page.on('request', (r: any) => { if (r.url().endsWith('/api/commands') && r.postDataJSON()?.command === 'request_return') sent = true; });
    await form.getByRole('button', { name: 'Gửi yêu cầu', exact: true }).click({ force: true });
    await expect(page.locator('main')).toContainText('Chọn ít nhất một đơn vị hàng.');
    expect(sent).toBe(false);
  });

  test('[WEB-RET-003] một món đang trả không yêu cầu trả lần nữa được', async ({ customer }) => {
    const { v } = await stockedVariant(2);
    const { orderId, order } = await completedOrder(customer, [{ variantId: v.id, quantity: 1 }]);
    const unit = order.units[0];
    const input = { orderId, reason: 'defective', evidenceIds: [], items: [{ orderItemId: unit.order_item_id, unitIds: [unit.id] }] };
    await customer.actor.command('request_return', input);
    const again = await customer.actor.tryCommand('request_return', input);
    expect(again.status, JSON.stringify(again.body)).toBe(409);
  });

  test('[WEB-RET-004] đơn chưa giao không có nút trả hàng và API từ chối', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]); orders.push(orderId);
    await goto(page, '/vi/orders/' + orderId);
    await expect(page.getByRole('button', { name: 'Yêu cầu trả hàng' })).toHaveCount(0);
    const d = await customer.actor.get('/api/orders/' + orderId);
    const item = d.items.find((i: any) => i.line_type === 'product');
    const r = await customer.actor.tryCommand('request_return', { orderId, reason: 'defective', evidenceIds: [], items: [{ orderItemId: item.id, unitIds: [] }] });
    expect([400, 409]).toContain(r.status);
  });
});

test.describe('W13 BotZone Care / bảo hành', () => {
  test('[WEB-CARE-001] vừa mua kèm Care: thẻ ghi "Chưa đến hạn", nút yêu cầu khóa, ngày hiện không kèm giờ (BUG-001, BUG-002)', async ({ page, customer }) => {
    const { v } = await stockedVariant(1, (_p, x) => !!x.careFeeVnd && BigInt(x.careFeeVnd) > 0n);
    const { orderId } = await completedOrder(customer, [{ variantId: v.id, quantity: 1, care: true }]);
    const ent = (await customer.actor.get('/api/account')).entitlements;
    expect(ent.length, 'Care entitlement after the order is completed').toBe(1);
    expect(ent[0].starts_on > new Date().toISOString().slice(0, 10), 'Care starts after the standard warranty').toBe(true);
    await goto(page, '/vi/care');
    const card = page.locator('.order-card').filter({ has: page.getByRole('button', { name: 'Yêu cầu bảo hành' }) }).first();
    await expect(card).toContainText('Chưa đến hạn');
    await expect(card).not.toContainText('Có hiệu lực');
    await expect(card.getByRole('button', { name: 'Yêu cầu bảo hành' })).toBeDisabled();
    await expect(card).toContainText('Care bắt đầu từ');
    // BUG-002: calendar dates are shown as the day itself, without a "07:00" time
    const [y, m, d] = ent[0].starts_on.split('-').map(Number);
    await expect(card).toContainText(`${d} thg ${m}, ${y}`);
    await expect(card).not.toContainText('07:00');
    // Khang 13/12/2026: bảo hành tiêu chuẩn xử lý tại cửa hàng; trang Care và chi tiết đơn đã giao phải nói rõ điều đó.
    await expect(page.getByTestId('standard-warranty-note')).toContainText('Trong thời hạn bảo hành tiêu chuẩn, mang máy tới cửa hàng hoặc liên hệ BotZone.');
    await goto(page, `/vi/orders/${orderId}`);
    await expect(page.getByTestId('standard-warranty-note')).toContainText('Máy lỗi trong thời hạn bảo hành tiêu chuẩn: mang tới cửa hàng hoặc liên hệ BotZone.');
  });

  test('[WEB-CARE-003] gói Care đang trong hạn: gửi yêu cầu bảo hành thành công; gói đang có hồ sơ thì khóa nút', async ({ page, context }) => {
    const demo = await newActor({ via: 'web', email: 'customer@botzone.local', clientType: 'web' });
    try {
      await signIn(context, 'customer@botzone.local', staffPassword);
      const acc = await demo.get('/api/account');
      const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date());
      const open = (id: string) => acc.claims.some((c: any) => c.entitlement_id === id && !['closed', 'rejected', 'refunded'].includes(c.state));
      const idx = acc.entitlements.findIndex((e: any) => e.state === 'active' && e.starts_on <= today && today < e.ends_on && !open(e.id));
      const busyIdx = acc.entitlements.findIndex((e: any) => e.state === 'active' && e.starts_on <= today && today < e.ends_on && open(e.id));
      expect(idx, 'fixture: demo customer has an in-period plan without open claim').toBeGreaterThanOrEqual(0);
      await goto(page, '/vi/care');
      const cards = page.locator('.order-card').filter({ has: page.getByRole('button', { name: 'Yêu cầu bảo hành' }) });
      await expect(cards.nth(busyIdx).getByRole('button', { name: 'Yêu cầu bảo hành' })).toBeDisabled();
      await expect(cards.nth(busyIdx)).toContainText('đang có hồ sơ bảo hành chưa xong');
      await cards.nth(idx).getByRole('button', { name: 'Yêu cầu bảo hành' }).click();
      await page.getByRole('combobox', { name: 'Loại sự cố' }).click();
      await page.getByRole('option', { name: 'Lỗi phần cứng' }).click();
      await page.getByLabel('Mô tả chi tiết').fill('Máy tự tắt khi pin còn 40%, đã thử khởi động lại.');
      await page.getByRole('button', { name: 'Gửi yêu cầu', exact: true }).click();
      await expect(page.getByRole('status').filter({ hasText: 'Đã gửi yêu cầu bảo hành.' })).toBeVisible();
      const after = await demo.get('/api/account');
      expect(after.claims.filter((c: any) => c.entitlement_id === acc.entitlements[idx].id && c.state === 'requested')).toHaveLength(1);
    } finally { await demo.dispose(); }
  });

  test('[WEB-CARE-002] chưa mua Care: trang Care mời chọn sản phẩm có Care', async ({ page, customer }) => {
    await goto(page, '/vi/care');
    await expect(page.getByText('Chưa có gói Care')).toBeVisible();
    void customer;
  });
});

test.describe('W14 Thu cũ đổi mới', () => {
  async function submitTradeIn(page: any, product: any) {
    await goto(page, '/vi/trade-in');
    await page.getByRole('combobox', { name: 'Sản phẩm Apple', exact: true }).click();
    await page.getByRole('option', { name: product.name, exact: true }).click();
    await page.getByLabel('IMEI / Serial (nếu có)', { exact: true }).fill('E2E' + Date.now());
    const response = page.waitForResponse((r: any) => r.url().endsWith('/api/commands') && r.request().postDataJSON()?.command === 'request_trade_in');
    await page.getByRole('button', { name: 'Gửi yêu cầu thu cũ' }).click();
    const r = await response;
    expect(r.status(), await r.text()).toBe(200);
    await expect(page.getByRole('heading', { name: 'Đã gửi yêu cầu thu cũ' })).toBeVisible();
    return (await r.json()).requestId as string;
  }
  async function quoteIt(as: any, customer: any, requestId: string, offered = '500000') {
    const k = await as('warehouse'), o = await as('owner');
    const req = (await customer.actor.get('/api/account')).tradeIns.find((r: any) => r.id === requestId);
    const itemId = req.items[0].id;
    await k.command('receive_trade_in', { requestId, note: 'Nhận máy tại quầy (e2e)' });
    await k.command('inspect_trade_in', { itemId, condition: { powersOn: true, activationLock: false, identifierMatches: true, hardware: 'working', screen: 'used' } });
    const q = await o.command('quote_trade_in', { requestId, expiresAt: new Date(Date.now() + 86400_000).toISOString(), items: [{ itemId, offeredVnd: offered }] });
    return { itemId, quoteId: q.quoteId as string };
  }
  const p13 = async () => (await freshCatalogue()).products.find((p: any) => p.modelCode === 'P13' || p.slug === 'p13');

  test('[WEB-TRD-001] gửi yêu cầu thu cũ; yêu cầu hiện trong tài khoản', async ({ page, customer }) => {
    const requestId = await submitTradeIn(page, await p13());
    const req = (await customer.actor.get('/api/account')).tradeIns.find((r: any) => r.id === requestId);
    expect(req.state).toBe('requested');
    await goto(page, '/vi/account?tab=tradeIns');
    await expect(page.getByRole('heading', { name: 'Hành trình thu cũ' }).first()).toBeVisible();
  });

  test('[WEB-TRD-002] nhận báo giá → khách chấp nhận → chốt → số dư tăng đúng; dùng số dư khi mua', async ({ page, customer, orders, as }) => {
    const requestId = await submitTradeIn(page, await p13());
    const { itemId, quoteId } = await quoteIt(as, customer, requestId);
    const before = BigInt((await customer.actor.get('/api/account')).creditVnd);
    await goto(page, '/vi/account?tab=tradeIns');
    const decision = page.waitForResponse((r: any) => r.url().endsWith('/api/commands') && r.request().postDataJSON()?.command === 'decide_trade_in');
    await page.getByRole('button', { name: 'Chấp nhận', exact: true }).click();
    expect((await decision).status()).toBe(200);
    const accepted = (await customer.actor.get('/api/account')).tradeIns.find((r: any) => r.id === requestId).quotes.find((q: any) => q.id === quoteId).items[0];
    expect(accepted.decision).toBe('accepted');
    const fin = await (await as('owner')).command('finalize_trade_in', { itemId, quoteItemId: accepted.id });
    expect(String(fin.creditVnd)).toBe('500000');
    expect(BigInt((await customer.actor.get('/api/account')).creditVnd) - before).toBe(500_000n);
    // spend part of the credit on an order: cash due drops by the credit used
    const { v } = await stockedVariant(2, (_p, x) => BigInt(x.priceVnd) > 600_000n);
    const q = await quote(customer, [{ variantId: v.id, quantity: 1 }], { creditVnd: '300000' });
    expect(BigInt(q.creditVnd)).toBe(300_000n);
    expect(BigInt(q.cashDueVnd)).toBe(BigInt(q.totalVnd) - 300_000n);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }], { creditVnd: '300000' }); orders.push(orderId);
    // 300.000 is held by the pending order: asking for the full 500.000 again is refused, 200.000 is fine
    await expectRejected(quote(customer, [{ variantId: v.id, quantity: 1 }], { creditVnd: '500000' }), 409, 'BALANCE_INSUFFICIENT');
    expect(BigInt((await quote(customer, [{ variantId: v.id, quantity: 1 }], { creditVnd: '200000' })).creditVnd)).toBe(200_000n);
  });

  test('[WEB-TRD-003] khách từ chối báo giá, nhận lại máy', async ({ page, customer, as }) => {
    const requestId = await submitTradeIn(page, await p13());
    const { quoteId } = await quoteIt(as, customer, requestId);
    await goto(page, '/vi/account?tab=tradeIns');
    await page.getByRole('button', { name: 'Từ chối, nhận lại', exact: true }).click();
    await expect.poll(async () => (await customer.actor.get('/api/account')).tradeIns.find((r: any) => r.id === requestId).quotes.find((q: any) => q.id === quoteId).items[0].decision).toBe('rejected');
  });

  test('[WEB-TRD-004] chưa đăng nhập: trang thu cũ mời đăng nhập', async ({ page }) => {
    await goto(page, '/vi/trade-in');
    await expect(page.getByText('Đăng nhập để bắt đầu')).toBeVisible();
    void expectRejected;
  });
});
