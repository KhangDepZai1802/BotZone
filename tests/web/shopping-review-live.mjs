import { chromium, expect } from '@playwright/test';
import assert from 'node:assert/strict';
import { mkdir, writeFile } from 'node:fs/promises';
import { client, base } from './live-api.mjs';

// Catalogue, account and pricing use the real API. Cart writes are intercepted;
// this check never places an order or alters the demo customer's stored cart.
const browser = await chromium.launch({ channel: 'msedge', headless: true });
const errors = [], results = [];
await mkdir('artifacts/web', { recursive: true });
const guest = await browser.newContext({ viewport: { width: 1440, height: 1000 }, reducedMotion: 'reduce' });
const page = await guest.newPage();
page.on('pageerror', error => errors.push(error.message));
let customer;
try {
  await page.goto(base + '/vi/products?category=iphone&sort=price-asc', { waitUntil: 'networkidle' });
  const card = page.locator('.product-card').filter({ has: page.locator('[data-testid="add-to-bag"]:enabled') }).first();
  await expect(card).toBeVisible();
  await page.screenshot({ path: 'artifacts/web/shopping-catalogue-desktop.png', fullPage: true });
  await card.locator('.product-bottom a').click();
  await page.getByRole('link', { name: 'Tiếp tục khám phá', exact: true }).click();
  await page.waitForURL(url => url.pathname === '/vi/products');
  assert.equal(new URL(page.url()).searchParams.get('category'), 'iphone');
  assert.equal(new URL(page.url()).searchParams.get('sort'), 'price-asc');
  await card.getByTestId('add-to-bag').click();
  await expect(page.getByTestId('bag-confirmation')).toBeVisible();
  await page.goto(base + '/vi/cart', { waitUntil: 'networkidle' });
  await expect(page.locator('.summary-total')).not.toContainText('—');
  const before = await page.locator('.summary-total').innerText();
  const care = page.getByRole('checkbox', { name: /BotZone Care/ });
  if (await care.count()) { await care.check(); assert.notEqual(await page.locator('.summary-total').innerText(), before); }
  await page.screenshot({ path: 'artifacts/web/shopping-cart-desktop.png', fullPage: true });
  for (const width of [360, 390, 430, 768, 1024, 1366, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
    await page.screenshot({ path: `artifacts/web/shopping-cart-${width}.png`, fullPage: true });
    const overflow = await page.evaluate(() => [...document.querySelectorAll('main *')].filter(el => el.getBoundingClientRect().right > innerWidth + 1).map(el => ({ tag: el.tagName, cls: el.className, width: el.getBoundingClientRect().width })).slice(0, 12));
    if (overflow.length) console.log({ width, overflow });
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), `Cart overflows at ${width}`);
  }
  await page.setViewportSize({ width: 390, height: 844 });
  await page.screenshot({ path: 'artifacts/web/shopping-cart-mobile.png', fullPage: true });
  await page.getByRole('button', { name: 'Xóa sản phẩm', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Giỏ hàng đang trống' })).toBeVisible();
  for (const locale of ['vi', 'en']) {
    await page.goto(`${base}/${locale}/products?category=iphone`, { waitUntil: 'networkidle' });
    for (const width of [360, 390, 430, 768, 1024, 1366, 1440]) {
      await page.setViewportSize({ width, height: 900 });
      await page.screenshot({ path: 'artifacts/web/catalogue-responsive-check.png', fullPage: true });
      if (!await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)) console.log(locale, width, await page.evaluate(() => [...document.querySelectorAll('main *')].filter(el => el.getBoundingClientRect().right > innerWidth + 1).map(el => ({ tag: el.tagName, cls: el.className, width: el.getBoundingClientRect().width })).slice(0, 15)));
      await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
    }
    await page.setViewportSize({ width: 390, height: 844 });
    await page.screenshot({ path: `artifacts/web/shopping-catalogue-${locale}-mobile.png`, fullPage: true });
  }
  results.push('Guest add, catalogue return filters, Care subtotal, remove and seven responsive widths');

  customer = await client('customer@botzone.local');
  const catalogue = await customer.get('/api/catalogue?locale=vi');
  const product = catalogue.products.find(p => p.variants.some(v => v.active && v.available >= 3 && v.careFeeVnd));
  assert.ok(product, 'An in-stock Care product is required');
  const variant = product.variants.find(v => v.active && v.available >= 3 && v.careFeeVnd);
  const items = [{ variantId: variant.id, quantity: 1, care: true }];
  const context = await browser.newContext({ storageState: await customer.http.storageState(), viewport: { width: 390, height: 844 }, reducedMotion: 'reduce' });
  const writes = [];
  await context.route('**/api/cart', route => route.fulfill({ json: { items, promotionCode: '' } }));
  await context.route('**/api/commands', route => {
    const input = route.request().postDataJSON(); writes.push(input.command);
    assert.ok(['save_cart', 'sync_wishlist'].includes(input.command), 'No business mutations are permitted');
    return route.fulfill({ json: { ok: true } });
  });
  const checkout = await context.newPage();
  checkout.on('pageerror', error => errors.push(error.message));
  await checkout.goto(base + '/vi/checkout', { waitUntil: 'networkidle' });
  await expect(checkout.locator('.summary-total')).toContainText('Tổng đơn');
  const expected = await customer.post('/api/quote', { items, points: 0, creditVnd: '0', promotionCode: '' });
  const digits = text => text.replace(/\D/g, '');
  assert.equal(digits(await checkout.locator('.summary-total').innerText()), expected.totalVnd);
  for (const [label, value] of [['Người nhận','Khách kiểm tra giao diện'],['Số điện thoại','0901234567'],['Tỉnh / Thành phố','Hồ Chí Minh'],['Phường / Xã','Bến Nghé'],['Số nhà, tên đường','12 Nguyễn Huệ']]) {
    await checkout.getByLabel(label, { exact: true }).fill(value);
  }
  await checkout.getByRole('button', { name: 'Rà soát đơn hàng', exact: true }).click();
  const summary = checkout.getByRole('complementary', { name: 'Tổng tiền đơn hàng' });
  await expect(summary.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true })).toBeEnabled();
  await expect(summary).toBeFocused();
  assert.equal(digits(await summary.locator('.summary-total').innerText()), expected.totalVnd);
  await expect.poll(() => summary.evaluate(el => el.getBoundingClientRect().top)).toBeLessThan(300);
  await checkout.screenshot({ path: 'artifacts/web/shopping-review-mobile.png', fullPage: true });
  await checkout.getByRole('button', { name: 'Sửa thông tin giao hàng' }).click();
  await expect(checkout.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true })).toHaveCount(0);
  await checkout.getByRole('button', { name: 'Tăng số lượng', exact: true }).click();
  const updated = await customer.post('/api/quote', { items: [{ ...items[0], quantity: 2 }], points: 0, creditVnd: '0', promotionCode: '' });
  await expect.poll(async () => digits(await checkout.locator('.summary-total').innerText())).toBe(updated.totalVnd);
  await checkout.getByRole('button', { name: 'Rà soát đơn hàng', exact: true }).click();
  await expect(checkout.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true })).toBeEnabled();
  await checkout.route('**/api/quote', route => route.fulfill({ status: 503, json: { error: { code: 'UNAVAILABLE', message: 'Pricing temporarily unavailable' } } }));
  await checkout.getByRole('button', { name: 'Áp dụng và tính lại' }).click();
  await expect(checkout.getByRole('button', { name: 'Xác nhận đặt hàng', exact: true })).toHaveCount(0);
  await expect(checkout.locator('.summary-total')).toContainText('Tạm tính');
  await checkout.unroute('**/api/quote');
  let releaseOld, markArrived, markServed;
  const held = new Promise(resolve => { releaseOld = resolve; });
  const arrived = new Promise(resolve => { markArrived = resolve; });
  const served = new Promise(resolve => { markServed = resolve; });
  let delayFirst = true;
  await checkout.route('**/api/quote', async route => {
    if (!delayFirst) { await route.continue(); return; }
    delayFirst = false;
    const response = await route.fetch(); markArrived();
    await held; await route.fulfill({ response }); markServed();
  });
  await checkout.getByRole('button', { name: 'Giảm số lượng', exact: true }).click();
  await arrived;
  await checkout.getByRole('button', { name: 'Tăng số lượng', exact: true }).click();
  await expect.poll(async () => digits(await checkout.locator('.summary-total').innerText())).toBe(updated.totalVnd);
  releaseOld(); await served;
  await expect(checkout.locator('.summary-total')).toContainText('Tổng đơn');
  assert.equal(digits(await checkout.locator('.summary-total').innerText()), updated.totalVnd);
  results.push('Failed recalculation clears confirmation; delayed old quote cannot replace the latest total');
  results.push('Real authenticated API quote, Care total, mobile review focus, edit invalidation and automatic quantity repricing');
  await context.close();
  assert.deepEqual(errors, []);
  await writeFile('artifacts/web/shopping-review-results.json', JSON.stringify({ results, errors, interceptedWrites: writes, businessWrites: 0 }, null, 2));
  console.log(results.join('\n'));
} finally { await customer?.dispose(); await browser.close(); }
