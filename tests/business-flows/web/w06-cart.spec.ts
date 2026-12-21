// W06 Giỏ hàng — see cases/web/W06-cart.md
import { test, expect, goto, signIn } from '../fixtures/test';
import { stockedVariant, seedBrowserCart, quote, newCustomer, newPromotion, vnd, freshCatalogue } from '../fixtures/data';
import { sellable } from '../fixtures/aftersales';
import { amountOf, noOffer, offerCard, pickOffer, priced } from '../fixtures/checkout';

const lines = (page: any) => page.locator('.cart-line');
const summary = (page: any) => page.getByRole('complementary', { name: 'Tóm tắt đơn hàng' });
const digits = (t: string | null) => BigInt((t ?? '').replace(/\D/g, '') || '0');

test.describe('W06 Giỏ hàng', () => {
  test('[WEB-CART-001] giỏ trống mời khám phá sản phẩm @mobile', async ({ page }) => {
    await goto(page, '/vi/cart');
    await expect(page.getByText('Giỏ hàng đang trống')).toBeVisible();
    await page.getByRole('link', { name: 'Xem sản phẩm' }).first().click();
    await expect(page).toHaveURL(/\/vi\/products/);
  });

  test('[WEB-CART-002] tăng, giảm số lượng và tạm tính đúng giá @mobile', async ({ page }) => {
    const { p, v } = await stockedVariant(5);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/cart');
    const line = lines(page).filter({ hasText: p.name });
    await expect(line.getByRole('button', { name: 'Giảm số lượng' })).toBeDisabled();
    await line.getByRole('button', { name: 'Tăng số lượng' }).click();
    await line.getByRole('button', { name: 'Tăng số lượng' }).click();
    await expect(line.getByRole('textbox', { name: 'Số lượng' })).toHaveValue('3');
    expect(digits(await line.locator('.cart-price').textContent())).toBe(BigInt(v.priceVnd) * 3n);
    await expect(summary(page).locator('.summary-total strong')).toContainText(vnd(BigInt(v.priceVnd) * 3n));
    await line.getByRole('button', { name: 'Giảm số lượng' }).click();
    await expect(line.getByRole('textbox', { name: 'Số lượng' })).toHaveValue('2');
    const stored = await page.evaluate(() => JSON.parse(localStorage.getItem('botzone.cart') ?? '[]'));
    expect(stored).toEqual([expect.objectContaining({ variantId: v.id, quantity: 2 })]);
  });

  test('[WEB-CART-003] bật BotZone Care cộng phí Care vào dòng hàng', async ({ page }) => {
    const { p, v } = await stockedVariant(2, (_p, x) => !!x.careFeeVnd && BigInt(x.careFeeVnd) > 0n);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 2 }]);
    await goto(page, '/vi/cart');
    const line = lines(page).filter({ hasText: p.name });
    await line.getByRole('checkbox', { name: /BotZone Care/ }).check();
    await expect.poll(async () => digits(await line.locator('.cart-price').textContent())).toBe((BigInt(v.priceVnd) + BigInt(v.careFeeVnd)) * 2n);
    const stored = await page.evaluate(() => JSON.parse(localStorage.getItem('botzone.cart') ?? '[]'));
    expect(stored[0].care).toBe(true);
  });

  test('[WEB-CART-004] xóa sản phẩm khỏi giỏ', async ({ page }) => {
    const { v } = await stockedVariant(2);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/cart');
    await lines(page).first().getByRole('button', { name: 'Xóa sản phẩm' }).click();
    await expect(page.getByText('Giỏ hàng đang trống')).toBeVisible();
  });

  test('[WEB-CART-005] không tăng quá tồn kho; vượt tồn thì báo lỗi', async ({ page }) => {
    const cat = await freshCatalogue();
    const pick = cat.products.flatMap((p: any) => p.variants.map((v: any) => ({ p, v }))).find(({ v }: any) => v.active && v.available >= 2 && v.available <= 10);
    await seedBrowserCart(page, [{ variantId: pick.v.id, quantity: pick.v.available }]);
    await goto(page, '/vi/cart');
    const line = lines(page).filter({ hasText: pick.p.name });
    await expect(line.getByRole('button', { name: 'Tăng số lượng' })).toBeDisabled();
    await seedBrowserCart(page, [{ variantId: pick.v.id, quantity: pick.v.available + 1 }]);
    await goto(page, '/vi/cart');
    await expect(lines(page).first()).toContainText('không đủ số lượng');
  });

  test('[WEB-CART-006] khách chưa đăng nhập bấm thanh toán được đưa tới đăng nhập', async ({ page }) => {
    const { v } = await stockedVariant(2);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/cart');
    await page.getByRole('link', { name: 'Tiến hành thanh toán' }).click();
    await page.waitForURL('**/vi/login?next=*');
    expect(new URL(page.url()).searchParams.get('next')).toBe('/vi/checkout');
  });

  test('[WEB-CART-007] đăng nhập gộp giỏ khách với giỏ đã lưu, không nhân đôi', async ({ page, context }) => {
    const a = await stockedVariant(3);
    const b = await stockedVariant(3, (p) => p.id !== a.p.id);
    const c = await newCustomer({ tag: 'cart007' });
    try {
      await c.actor.command('save_cart', { items: [{ variantId: a.v.id, quantity: 2, care: false }], promotionCode: '' });
      await seedBrowserCart(page, [{ variantId: a.v.id, quantity: 1 }, { variantId: b.v.id, quantity: 1 }]);
      await goto(page, '/vi/login');
      await page.locator('#auth-email').fill(c.email);
      await page.locator('#auth-password').fill(c.password);
      await page.locator('form').getByRole('button', { name: 'Đăng nhập', exact: true }).click();
      await page.waitForURL('**/vi/account');
      await expect.poll(async () => (await c.actor.get('/api/cart')).items.length).toBe(2);
      const server = (await c.actor.get('/api/cart')).items;
      expect(server.find((x: any) => x.variantId === a.v.id).quantity).toBe(2);
      expect(server.find((x: any) => x.variantId === b.v.id).quantity).toBe(1);
      void context;
    } finally { await c.actor.dispose(); }
  });

  test('[WEB-CART-008] đã đăng nhập: báo giá khớp API, phí giao theo ngưỡng miễn phí', async ({ page, customer }) => {
    const cheap = await stockedVariant(2, (_p, v) => BigInt(v.priceVnd) < 2_000_000n);
    for (const [items, label] of [[[{ variantId: cheap.v.id, quantity: 1 }], 'dưới ngưỡng'], [[{ variantId: cheap.v.id, quantity: Number(2_000_000n / BigInt(cheap.v.priceVnd)) + 1 }], 'trên ngưỡng']] as const) {
      const expected = await quote(customer, items as any);
      await seedBrowserCart(page, items as any);
      await goto(page, '/vi/cart');
      await noOffer(page);
      const row = (name: string) => amountOf(summary(page), name);
      expect(digits(await row('Tiền hàng').textContent()), label).toBe(expected.items.reduce((n: bigint, i: any) => n + BigInt(i.grossVnd), 0n));
      expect(digits(await row('Phí giao hàng').textContent()), label).toBe(BigInt(expected.shippingVnd));
      expect(digits(await row('Tổng cộng').textContent()), label).toBe(BigInt(expected.totalVnd));
      expect(BigInt(expected.shippingVnd), label).toBe(BigInt(expected.subtotalVnd) >= 2_000_000n ? 0n : 30_000n);
    }
  });

  test('[WEB-CART-009] ưu đãi: không có ô nhập mã; tự áp ưu đãi tốt nhất, đổi được, sản phẩm ngoài phạm vi được báo rõ (D150)', async ({ page, customer }) => {
    const { v } = await stockedVariant(2, (_p, x) => BigInt(x.priceVnd) > 500_000n);
    const other = await stockedVariant(2, (p2, x) => x.id !== v.id && BigInt(x.priceVnd) > 500_000n && p2.variants.every((y: any) => y.id !== v.id));
    const small = await newPromotion({ value: '100000', name: 'Giảm 100K' });
    const big = await newPromotion({ value: '50000', name: 'Chỉ cho một máy', targets: [{ variantId: other.v.id }] });
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/cart');
    await priced(page);
    await expect(page.getByLabel('Mã ưu đãi')).toHaveCount(0);
    // the variant-only offer does not cover this bag: listed, cannot be chosen, and says why
    const outside = await offerCard(page, big.code);
    await expect(outside.locator('input')).toBeDisabled();
    await expect(outside).toContainText('Không áp dụng cho sản phẩm trong giỏ');
    await pickOffer(page, small.code);
    await expect(amountOf(summary(page), 'Mã giảm giá')).toContainText('100.000');
    await expect(page.locator('.cart-line').first()).toContainText('Được giảm');
    await noOffer(page);
    await expect(summary(page).locator('.summary-line').filter({ hasText: 'Mã giảm giá' })).toHaveCount(0);
    await expect(page.locator('.cart-line').first()).not.toContainText('Được giảm');
    // the quote names every running offer worked out on this bag
    const offers = (await quote(customer, [{ variantId: v.id, quantity: 1 }])).offers;
    expect(offers.find((o: any) => o.code === small.code)).toMatchObject({ eligible: true, discountVnd: '100000', variantIds: [v.id] });
    expect(offers.find((o: any) => o.code === big.code)).toMatchObject({ eligible: false, reason: 'scope', discountVnd: '0' });
  });

  test('[WEB-CART-010] giỏ của khách đã đăng nhập theo sang thiết bị khác', async ({ page, browser, customer }) => {
    const { p, v } = await stockedVariant(2, (x) => x.variants.length === 1);
    await goto(page, '/vi/products?q=' + encodeURIComponent(p.name));
    await page.locator('.product-card').filter({ has: page.locator(`h3 a[href*="/products/${p.slug}?"]`) }).getByTestId('add-to-bag').click();
    await expect(page.getByTestId('bag-confirmation')).toBeVisible();
    await expect.poll(async () => (await customer.actor.get('/api/cart')).items.length).toBe(1);
    const other = await browser.newContext();
    try {
      await signIn(other, customer.email, customer.password);
      const page2 = await other.newPage();
      await page2.goto('/vi/cart', { waitUntil: 'networkidle' });
      await expect(page2.locator('.cart-line').filter({ hasText: p.name })).toBeVisible();
    } finally { await other.close(); }
  });

  test('[WEB-CART-011] gõ tay số lượng: tổng tiền theo ngay; vượt tồn thì lấy mức tối đa và báo; để trống thì giữ số cũ (D158) @mobile', async ({ page }) => {
    const { p, v } = await stockedVariant(5, (_p, x) => x.available < 100);
    await seedBrowserCart(page, [{ variantId: v.id, quantity: 1 }]);
    await goto(page, '/vi/cart');
    const line = lines(page).filter({ hasText: p.name }), box = line.getByRole('textbox', { name: 'Số lượng' });
    const stored = () => page.evaluate(() => JSON.parse(localStorage.getItem('botzone.cart') ?? '[]')[0]?.quantity);
    await box.fill('4');
    await expect(summary(page).locator('.summary-total strong')).toContainText(vnd(BigInt(v.priceVnd) * 4n));
    expect(await stored()).toBe(4);
    // letters and signs are dropped, so "-3x" is 3
    await box.fill('-3x');
    await expect(box).toHaveValue('3');
    expect(await stored()).toBe(3);
    await box.fill(String(v.available + 1));
    await expect(line).toContainText(`Chỉ còn ${v.available} sản phẩm`);
    await box.press('Enter');
    await expect(box).toHaveValue(String(v.available));
    expect(await stored()).toBe(v.available);
    await expect(line.getByRole('button', { name: 'Tăng số lượng' })).toBeDisabled();
    for (const typed of ['', '0']) {
      await box.fill(typed);
      await box.blur();
      await expect(box, `"${typed}" giữ số cũ`).toHaveValue(String(v.available));
    }
    await box.press('ArrowDown');
    await expect(box).toHaveValue(String(v.available - 1));
  });

  test('[WEB-CART-012] khuyến mãi sản phẩm: trang sản phẩm và giỏ hiện giá đã giảm cạnh giá gốc, khách không nhập gì (D156)', async ({ page, customer }) => {
    const p = await sellable({ label: 'Giá sốc web', priceVnd: '1000000' });
    await newPromotion({ kind: 'product', name: 'Tuần lễ phụ kiện', discountType: 'percentage', value: '20', targets: [{ productId: p.productId }] });
    void customer;
    await goto(page, '/en/products/' + p.slug);
    await expect(page.locator('main')).toContainText('800,000');
    await expect(page.locator('main s').first()).toContainText('1,000,000');
    await expect(page.locator('main')).toContainText('−20%');
    await seedBrowserCart(page, [{ variantId: p.variantId, quantity: 2 }]);
    await goto(page, '/en/cart');
    await noOffer(page);
    await expect(lines(page).first().locator('.cart-price')).toContainText('1,600,000');
    await expect(amountOf(page.getByRole('complementary', { name: 'Order summary' }), 'Tuần lễ phụ kiện')).toContainText('400,000');
  });
});
