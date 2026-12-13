// W16 Khung chung: chính sách, 404, ngôn ngữ, tiền tệ, menu di động, bàn phím, responsive — see cases/web/W16-shell.md
import { test, expect, goto, expectNoOverflow } from '../fixtures/test';
import { freshCatalogue, seedBrowserCart, stockedVariant } from '../fixtures/data';

test.describe('W16 Khung chung', () => {
  test('[WEB-SHL-001] ba trang chính sách mở từ chân trang', async ({ page }) => {
    await goto(page, '/vi');
    const footer = page.locator('footer');
    for (const [link, title, url] of [
      ['Giao hàng', 'Giao hàng & thanh toán', '/vi/policy/shipping'],
      ['Trả hàng & hoàn tiền', 'Trả hàng & hoàn tiền', '/vi/policy/returns'],
      ['Quyền riêng tư', null, '/vi/policy/privacy'],
    ] as const) {
      await footer.getByRole('link', { name: link, exact: true }).click();
      await expect(page).toHaveURL(new RegExp(url + '$'));
      if (title) await expect(page.getByRole('heading', { level: 1 })).toHaveText(title);
      await expect(page.locator('main h2').first()).toBeVisible();
    }
    await goto(page, '/vi/policy/shipping');
    await expect(page.getByText('Phí giao 30.000 VND; miễn phí khi giá hàng sau ưu đãi đạt 2.000.000 VND', { exact: false })).toBeVisible();
  });

  test('[WEB-SHL-002] đường dẫn không tồn tại hiện trang 404 có đường về trang chủ', async ({ page }) => {
    const r = await page.goto('/vi/khong-co-trang-nay', { waitUntil: 'networkidle' });
    await expect(page.getByText('Không tìm thấy trang')).toBeVisible();
    await page.getByRole('main').getByRole('link', { name: 'Về trang chủ' }).click();
    await expect(page).toHaveURL(/\/vi$/);
    const root = await page.goto('/', { waitUntil: 'networkidle' });
    expect(root?.status()).toBeLessThan(400);
    await expect(page).toHaveURL(/\/vi$/);
    const bad = await page.goto('/fr/products', { waitUntil: 'networkidle' });
    expect(bad?.status(), 'unsupported locale').toBe(404);
    expect(r?.status()).toBeLessThan(500);
  });

  test('[WEB-SHL-003] đổi ngôn ngữ giữ đường dẫn và bộ lọc', async ({ page }) => {
    await goto(page, '/vi/products?category=mac&sort=price-asc');
    await page.locator('header').getByRole('link', { name: 'EN', exact: true }).click();
    await expect(page).toHaveURL(/\/en\/products\?category=mac&sort=price-asc$/);
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
    await expect(page.getByRole('textbox', { name: 'Search products' })).toBeVisible();
    await expect(page.locator('.result-count')).toContainText('Showing');
  });

  test('[WEB-SHL-004] tiền tệ USD đổi giá theo tỷ giá, nhớ sau khi tải lại', async ({ page }) => {
    const cat = await freshCatalogue();
    const { p, v } = await stockedVariant(1);
    const rate = BigInt(cat.exchangeRateVnd);
    const cents = (BigInt(v.priceVnd) * 100n + rate / 2n) / rate;
    const usd = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'USD' }).formatToParts(cents / 100n)
      .map(x => x.type === 'fraction' ? String(cents % 100n).padStart(2, '0') : x.value).join('');
    await goto(page, `/vi/products/${p.slug}?variant=${v.id}`);
    await page.getByRole('combobox', { name: 'Tiền tệ hiển thị' }).click();
    await page.getByRole('option', { name: 'USD', exact: true }).click();
    await expect(page.locator('.detail-copy > .price')).toHaveText(usd);
    await expect(page.getByText('Giá USD tham khảo. Thanh toán bằng VND.')).toBeVisible();
    await page.reload({ waitUntil: 'networkidle' });
    await expect(page.locator('.detail-copy > .price')).toHaveText(usd);
    expect(await page.evaluate(() => localStorage.getItem('botzone.currency'))).toBe('USD');
  });

  test('[WEB-SHL-005] menu di động mở, điều hướng và tự đóng @mobile-only', async ({ page }) => {
    await goto(page, '/vi');
    const trigger = page.getByRole('button', { name: 'Mở menu' });
    await trigger.click();
    await expect(trigger).toHaveAttribute('aria-expanded', 'true');
    const nav = page.getByRole('navigation', { name: 'Điều hướng di động' });
    await nav.getByRole('link', { name: 'So sánh' }).click();
    await expect(page).toHaveURL(/\/vi\/compare$/);
    await expect(nav).toBeHidden();
    await expect(page.getByRole('button', { name: 'Mở menu' })).toHaveAttribute('aria-expanded', 'false');
  });

  test('[WEB-SHL-006] phím Tab đầu tiên tới "Đến nội dung chính"', async ({ page }) => {
    await goto(page, '/vi/products');
    await page.keyboard.press('Tab');
    const skip = page.getByRole('link', { name: 'Đến nội dung chính' });
    await expect(skip).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/#main-content$/);
  });

  test('[WEB-SHL-007] số trên biểu tượng giỏ = tổng số lượng', async ({ page }) => {
    const a = await stockedVariant(3), b = await stockedVariant(3, (p) => p.id !== a.p.id);
    await seedBrowserCart(page, [{ variantId: a.v.id, quantity: 2 }, { variantId: b.v.id, quantity: 1 }]);
    await goto(page, '/vi');
    await expect(page.getByRole('link', { name: 'Giỏ hàng' }).locator('span')).toHaveText('3');
  });

  for (const width of [360, 390, 768, 1365]) {
    test(`[WEB-SHL-008] không tràn ngang ở ${width}px trên các trang chính`, async ({ page }) => {
      const { p } = await stockedVariant(1);
      await page.setViewportSize({ width, height: 900 });
      for (const path of ['/vi', '/vi/products', `/vi/products/${p.slug}`, '/vi/cart', '/vi/compare', '/vi/wishlist', '/vi/login', '/vi/register', '/vi/policy/returns', '/vi/trade-in', '/vi/care', '/en/products']) {
        await goto(page, path);
        await expectNoOverflow(page, path);
      }
    });
  }
});
