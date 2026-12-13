// W08 Checkout — see cases/web/W08-checkout.md
import { test, expect, goto, signIn } from '../fixtures/test';
import { stockedVariant, seedBrowserCart, quote, newCustomer, newPromotion, placeOrder, completedOrder, ADDRESS, freshCatalogue } from '../fixtures/data';
import { expectRejected, newActor, staff } from '../fixtures/api';
import { staffPassword } from '../fixtures/env';

const digits = (t: string | null) => BigInt((t ?? '').replace(/\D/g, '') || '0');
const summary = (page: any) => page.getByRole('complementary', { name: 'Tổng tiền đơn hàng' });

async function fillAddress(page: any, a = ADDRESS) {
  for (const [label, value] of [['Người nhận', a.recipient], ['Số điện thoại', a.phone], ['Tỉnh / Thành phố', a.province], ['Phường / Xã', a.ward], ['Số nhà, tên đường', a.addressLine]] as const)
    await page.getByLabel(label, { exact: true }).fill(value);
}
async function chooseMethod(page: any, name: string) {
  await page.getByRole('combobox', { name: 'Phương thức thanh toán demo' }).click();
  await page.getByRole('option', { name, exact: true }).click();
}
async function review(page: any) {
  await page.getByRole('button', { name: 'Rà soát đơn hàng', exact: true }).click();
  await expect(page.getByText('Kiểm tra thông tin bên dưới trước khi xác nhận.')).toBeVisible();
}
async function confirmOrder(page: any) {
  await page.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true }).click();
  await page.waitForURL(/\/vi\/orders\/[0-9a-f-]+$/);
  return page.url().split('/').at(-1) as string;
}

test.describe('W08 Checkout', () => {
  test('[WEB-CHK-001] vào thẳng checkout khi chưa đăng nhập phải qua đăng nhập rồi quay lại', async ({ page }) => {
    const c = await newCustomer({ tag: 'chk001' });
    try {
      const { v } = await stockedVariant(2);
      await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
      await goto(page, '/vi/checkout');
      await page.waitForURL('**/vi/login?next=*');
      await page.locator('#auth-email').fill(c.email);
      await page.locator('#auth-password').fill(c.password);
      await page.locator('form').getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await page.waitForURL('**/vi/checkout');
      await expect(page.getByRole('heading', { name: 'Thông tin giao hàng' })).toBeVisible();
    } finally { await c.actor.dispose(); }
  });

  test('[WEB-CHK-002] email chưa xác minh không đặt được; xác minh bằng link demo thì mở khóa', async ({ page, context }) => {
    const c = await newCustomer({ tag: 'chk002', verified: false });
    try {
      await signIn(context, c.email, c.password);
      const { v } = await stockedVariant(2);
      await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
      await goto(page, '/vi/checkout');
      await fillAddress(page);
      await review(page);
      await expect(page.getByRole('button', { name: 'Xác minh email để đặt hàng' })).toBeVisible();
      const q = await quote(c, [{ variantId: v.id, quantity: 1 }]);
      await expectRejected(c.actor.command('place_order', { items: [{ variantId: v.id, quantity: 1, care: false }], points: 0, creditVnd: '0', promotionCode: '', quoteHash: q.quoteHash, address: ADDRESS, method: 'cod', saveAddress: false }), 403);
      await page.getByRole('button', { name: 'Gửi email xác minh', exact: true }).click();
      const link = page.getByRole('link', { name: 'Mở liên kết xác minh demo' });
      const href = await link.getAttribute('href');
      const verify = await context.newPage();
      await verify.goto(href!, { waitUntil: 'networkidle' });
      await verify.getByRole('button', { name: 'Xác minh email', exact: true }).click();
      await expect(verify.locator('[data-auth-page]').getByRole('status')).toBeVisible();
      await verify.close();
      const check = page.getByRole('button', { name: 'Tôi đã xác minh — kiểm tra lại' });
      if (await check.isVisible()) await check.click();
      await expect(page.getByRole('button', { name: 'Xác nhận đặt hàng' })).toBeEnabled();
    } finally { await c.actor.dispose(); }
  });

  test('[WEB-CHK-003] đặt đơn COD qua giao diện: tổng tiền khớp báo giá, giữ hàng @mobile', async ({ page, customer, orders }, info) => {
    // own variant per project: other tests reserve the most-stocked one in parallel
    const { v } = await stockedVariant(3, () => true, info.project.name === 'web-mobile' ? 2 : 1);
    const before = v.available;
    const expected = await quote(customer, [{ variantId: v.id, quantity: 2 }]);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 2 }]);
    await goto(page, '/vi/checkout');
    await fillAddress(page);
    await review(page);
    await expect(summary(page)).toContainText(ADDRESS.addressLine);
    expect(digits(await summary(page).locator('.summary-total').textContent())).toBe(BigInt(expected.totalVnd));
    const orderId = await confirmOrder(page); orders.push(orderId);
    await expect(page.getByRole('status').filter({ hasText: 'Đặt hàng thành công' })).toBeVisible();
    const order = (await customer.actor.get('/api/orders/' + orderId)).order;
    expect(order.order_status).toBe('pending');
    expect(order.payment_method).toBe('cod');
    expect(String(order.total_vnd)).toBe(String(expected.totalVnd));
    const after = (await freshCatalogue()).products.flatMap((p: any) => p.variants).find((x: any) => x.id === v.id).available;
    expect(after, 'hàng được giữ cho đơn').toBe(before - 2);
    expect(await page.evaluate(() => JSON.parse(localStorage.getItem('botzone.cart') ?? '[]'))).toEqual([]);
  });

  test('[WEB-CHK-004] tải lại trang giữ thông tin giao hàng và phương thức thanh toán', async ({ page, customer }) => {
    const { v } = await stockedVariant(2);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/checkout');
    await fillAddress(page);
    await chooseMethod(page, 'MoMo · Mô phỏng');
    await page.reload({ waitUntil: 'networkidle' });
    await expect(page.getByLabel('Số nhà, tên đường', { exact: true })).toHaveValue(ADDRESS.addressLine);
    await expect(page.getByRole('combobox', { name: 'Phương thức thanh toán demo' })).toContainText('MoMo');
    void customer;
  });

  test('[WEB-CHK-005] mất phản hồi khi xác nhận: thử lại không tạo đơn trùng', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(2);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/checkout');
    await fillAddress(page);
    await review(page);
    let firstKey = '';
    await page.route('**/api/commands', async route => {
      const body = route.request().postDataJSON();
      if (body.command !== 'place_order') return route.continue();
      firstKey = body.key;
      const response = await route.fetch();
      expect(response.status()).toBe(200);
      orders.push((await response.json()).orderId);
      await route.abort('failed');
    });
    await page.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true }).click();
    await expect(page.locator('main').getByRole('alert')).toBeVisible();
    await page.unroute('**/api/commands');
    let retryKey = '';
    page.on('request', r => { if (r.url().endsWith('/api/commands') && r.postDataJSON()?.command === 'place_order') retryKey = r.postDataJSON().key; });
    await page.reload({ waitUntil: 'networkidle' });
    await review(page);
    const orderId = await confirmOrder(page);
    expect(orderId).toBe(orders[0]);
    expect(retryKey).toBe(firstKey);
    const mine = (await customer.actor.get('/api/orders')).orders;
    expect(mine.length, 'chỉ một đơn').toBe(1);
  });

  test('[WEB-CHK-006] lưu địa chỉ vào hồ sơ; lần sau chọn lại từ "Địa chỉ đã lưu"; bỏ tick thì không lưu', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(3);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/checkout');
    await fillAddress(page);
    const save = page.getByRole('checkbox', { name: 'Lưu địa chỉ giao hàng vào hồ sơ khách hàng' });
    await save.check();
    await review(page);
    orders.push(await confirmOrder(page));
    const account = await customer.actor.get('/api/account');
    expect(account.addresses.filter((a: any) => a.address_line === ADDRESS.addressLine)).toHaveLength(1);
    // second order: saved address is offered; another address with the box unticked is not stored
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/checkout');
    await expect(page.getByRole('combobox', { name: 'Địa chỉ đã lưu' })).toBeVisible();
    await page.getByRole('combobox', { name: 'Địa chỉ đã lưu' }).click();
    await page.getByRole('option', { name: 'Nhập địa chỉ khác' }).click();
    await fillAddress(page, { ...ADDRESS, addressLine: '456 Không Lưu Địa Chỉ' });
    await page.getByRole('checkbox', { name: 'Lưu địa chỉ giao hàng vào hồ sơ khách hàng' }).uncheck();
    await review(page);
    orders.push(await confirmOrder(page));
    const after = await customer.actor.get('/api/account');
    expect(after.addresses.some((a: any) => a.address_line === '456 Không Lưu Địa Chỉ')).toBe(false);
  });

  test('[WEB-CHK-007] mã ưu đãi giới hạn 1 lần/khách: đơn đầu được giảm, đơn sau bị từ chối', async ({ page, customer, orders }) => {
    const promo = await newPromotion({ value: '150000', maxUsesPerCustomer: 1 });
    const { v } = await stockedVariant(3, (_p, x) => BigInt(x.priceVnd) > 500_000n);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/checkout');
    await page.getByLabel('Mã ưu đãi').fill(promo.code);
    await page.getByRole('button', { name: 'Áp dụng và tính lại' }).click();
    await expect(page.getByText('Đã xác nhận ưu đãi')).toBeVisible();
    await fillAddress(page);
    await review(page);
    const orderId = await confirmOrder(page); orders.push(orderId);
    const detail = await customer.actor.get('/api/orders/' + orderId);
    expect(detail.items.reduce((n: bigint, i: any) => n + BigInt(i.voucher_discount_vnd), 0n)).toBe(150_000n);
    const second = await customer.actor.raw('POST', '/api/quote', { items: [{ variantId: v.id, quantity: 1, care: false }], points: 0, creditVnd: '0', promotionCode: promo.code });
    expect(second.status === 200 ? BigInt(second.body.discountVnd) : 0n, 'mã đã dùng hết lượt không được giảm nữa').toBe(0n);
  });

  test('[WEB-CHK-008] dùng điểm tích lũy: giảm đúng giá trị điểm, tối đa 5% hàng sau voucher', async ({ page, context, orders }) => {
    // New customers have no points (points are earned 14 days after delivery, see WEB-ACC-006), so this uses the demo customer.
    const demo = await newActor({ via: 'web', email: 'customer@botzone.local', clientType: 'web' });
    const c = { actor: demo } as any;
    try {
      await signIn(context, 'customer@botzone.local', staffPassword);
      const before = (await demo.get('/api/account')).points as number;
      expect(before, 'fixture: demo customer has points').toBeGreaterThan(10);
      const { v } = await stockedVariant(2, (_p, x) => BigInt(x.priceVnd) >= 1_000_000n);
      await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
      await goto(page, '/vi/checkout');
      await page.getByLabel('Mã ưu đãi').fill(''); // the demo customer's saved bag carries an unrelated code
      await page.getByLabel('Điểm muốn sử dụng').fill(String(before));
      await page.getByRole('button', { name: 'Áp dụng và tính lại' }).click();
      const q = await quote(c, [{ variantId: v.id, quantity: 1 }], { points: before });
      expect(q.pointsUsed).toBeLessThanOrEqual(before);
      expect(BigInt(q.discountVnd)).toBe(BigInt(q.pointsUsed) * 1000n);
      expect(BigInt(q.discountVnd) <= BigInt(v.priceVnd) * 5n / 100n, 'tối đa 5%').toBe(true);
      const discount = summary(page).locator('.summary-line').filter({ hasText: 'Ưu đãi & điểm' });
      await expect.poll(async () => digits(await discount.textContent())).toBe(BigInt(q.discountVnd));
      if (q.pointsUsed < before) await expect(page.getByText(`Số điểm đủ điều kiện: ${q.pointsUsed}.`)).toBeVisible();
      await fillAddress(page);
      await review(page);
      const orderId = await confirmOrder(page); orders.push(orderId);
      const items = (await demo.get('/api/orders/' + orderId)).items;
      expect(items.reduce((n: bigint, i: any) => n + BigInt(i.points_discount_vnd), 0n)).toBe(BigInt(q.discountVnd));
      // points are held (not yet deducted) while the order is pending: the balance stays, but a second
      // order can only use what is not held — no double spending
      expect((await demo.get('/api/account')).points).toBe(before);
      const huge = await stockedVariant(1, (_p, x) => BigInt(x.priceVnd) >= 20_000_000n);
      const again = await quote(c, [{ variantId: huge.v.id, quantity: 1 }], { points: before });
      expect(again.pointsUsed).toBeLessThanOrEqual(before - q.pointsUsed);
      // cancelling releases the hold
      const d = await staff('order');
      try { await d.command('cancel_order', { orderId }); } finally { await d.dispose(); }
      const released = await quote(c, [{ variantId: huge.v.id, quantity: 1 }], { points: before });
      expect(released.pointsUsed).toBe(Math.min(before, Number(BigInt(huge.v.priceVnd) * 5n / 100n / 1000n)));
    } finally { await demo.dispose(); }
  });

  test('[WEB-CHK-009] báo giá cũ bị server từ chối thì không tạo đơn và báo lỗi', async ({ page, customer }) => {
    const { v } = await stockedVariant(2);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/checkout');
    await fillAddress(page);
    await review(page);
    await page.route('**/api/commands', async route => {
      const body = route.request().postDataJSON();
      if (body.command !== 'place_order') return route.continue();
      await route.continue({ postData: JSON.stringify({ ...body, input: { ...body.input, quoteHash: 'outdated' } }) });
    });
    await page.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true }).click();
    await expect(page.locator('main').getByRole('alert')).toBeVisible();
    await expect(page).toHaveURL(/\/vi\/checkout/);
    expect((await customer.actor.get('/api/orders')).orders).toHaveLength(0);
  });

  test('[WEB-CHK-010] đặt quá tồn kho bị chặn ở bước rà soát', async ({ page, customer }) => {
    const cat = await freshCatalogue();
    const pick = cat.products.flatMap((p: any) => p.variants.map((v: any) => ({ p, v }))).find(({ v }: any) => v.active && v.available >= 1 && v.available <= 10);
    await seedBrowserCart(page, [{ variantId: pick.v.id, quantity: pick.v.available + 1 }]);
    await goto(page, '/vi/checkout');
    await fillAddress(page);
    await page.getByRole('button', { name: 'Rà soát đơn hàng', exact: true }).click();
    await expect(page.getByRole('button', { name: 'Xác nhận đặt hàng' })).toHaveCount(0);
    await expect(page.locator('main')).toContainText(/tồn|kho|không đủ/i);
    expect((await customer.actor.get('/api/orders')).orders).toHaveLength(0);
  });

  test('[WEB-CHK-011] chọn chuyển khoản / MoMo / Visa: đơn ghi đúng phương thức', async ({ customer, orders }) => {
    const { v } = await stockedVariant(4);
    for (const method of ['banking', 'momo', 'visa'] as const) {
      const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }], { method });
      orders.push(orderId);
      expect((await customer.actor.get('/api/orders/' + orderId)).order.payment_method).toBe(method);
    }
  });
});
