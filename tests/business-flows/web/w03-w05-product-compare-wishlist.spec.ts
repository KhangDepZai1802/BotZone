// W03 Chi tiết sản phẩm · W04 So sánh · W05 Yêu thích — see cases/web/W03-product.md, W04-compare.md, W05-wishlist.md
import { test, expect, goto, expectNoOverflow, signIn } from '../fixtures/test';
import { freshCatalogue, newCustomer, vnd } from '../fixtures/data';
import type { Page } from '@playwright/test';

const card = (page: Page, name: string) =>
  page.locator('.product-card').filter({ has: page.getByRole('heading', { name, exact: true }) });
const bagCount = (page: Page) => page.getByRole('link', { name: 'Giỏ hàng' }).locator('span');
const stored = (page: Page, key: string) => page.evaluate(k => JSON.parse(localStorage.getItem(k) ?? '[]'), key);
const digits = (t: string | null) => BigInt((t ?? '').replace(/\D/g, '') || '0');

test.describe('W03 Chi tiết sản phẩm', () => {
  test('[WEB-PDP-001] mở từ danh mục, hiện đúng tên, giá, mô tả, phiên bản @mobile', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.slug === 'macbook-air-m4');
    const v = p.variants.find((x: any) => x.active && x.available > 0) ?? p.variants[0];
    await goto(page, '/vi/products?category=mac');
    await card(page, p.name).getByRole('link', { name: 'Khám phá' }).click();
    await expect(page).toHaveURL(new RegExp(`/vi/products/${p.slug}\\?variant=${v.id}`));
    await expect(page.getByRole('heading', { level: 1, name: p.name })).toBeVisible();
    expect(digits(await page.locator('.detail-copy > .price').textContent())).toBe(BigInt(v.priceVnd));
    await expect(page.locator('.product-description')).toHaveText(p.description);
    await expect(page.locator('.variant-grid .variant-option')).toHaveCount(p.variants.length);
    await expect(page.locator('.stock-label')).toHaveText(`${v.available} sản phẩm sẵn sàng giao`);
    await expectNoOverflow(page, 'product detail');
  });

  test('[WEB-PDP-002] đổi phiên bản cập nhật URL, giá, tồn; phiên bản hết hàng khóa nút mua', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.variants.some((v: any) => v.available > 0) && x.variants.some((v: any) => v.available < 1));
    expect(p, 'fixture: a product with both stocked and sold-out variants').toBeTruthy();
    const soldOut = p.variants.find((v: any) => v.available < 1), stocked = p.variants.find((v: any) => v.available > 0);
    await goto(page, `/vi/products/${p.slug}?variant=${stocked.id}`);
    await expect(page.getByTestId('add-to-bag')).toBeEnabled();
    const option = page.locator('.variant-grid .variant-option').nth(p.variants.indexOf(soldOut));
    await option.click();
    await expect(page).toHaveURL(new RegExp(`variant=${soldOut.id}`));
    await expect(option).toHaveAttribute('aria-pressed', 'true');
    expect(digits(await page.locator('.detail-copy > .price').textContent())).toBe(BigInt(soldOut.priceVnd));
    await expect(page.locator('.stock-label')).toHaveText('Tạm hết hàng · Không nhận đặt trước');
    await expect(page.getByTestId('add-to-bag')).toBeDisabled();
  });

  test('[WEB-PDP-003] chọn BotZone Care và thêm vào giỏ @mobile', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.category === 'IPHONE' && x.variants.some((v: any) => v.available > 2 && v.careFeeVnd));
    const v = p.variants.find((x: any) => x.available > 2 && x.careFeeVnd);
    await goto(page, `/vi/products/${p.slug}?variant=${v.id}`);
    const care = page.locator('.care-choice');
    await expect(care).toContainText(`BotZone Care + ${vnd(v.careFeeVnd)} ₫`);
    await expect(care).toContainText(`12 tháng sau ${v.standardWarrantyMonths} tháng bảo hành tiêu chuẩn`);
    await care.getByRole('checkbox').check();
    await page.getByTestId('add-to-bag').click();
    await expect(page.getByTestId('add-to-bag')).toHaveText('Đã thêm vào túi');
    await expect(bagCount(page)).toHaveText('1');
    expect(await stored(page, 'botzone.cart')).toEqual([{ variantId: v.id, quantity: 1, care: true }]);
  });

  test('[WEB-PDP-004] "Tiếp tục khám phá" quay về đúng bộ lọc trước đó', async ({ page }) => {
    await goto(page, '/vi/products?sort=price-desc&stock=available&page=2');
    await expect(page.locator('.page-count')).toContainText('Trang 2 /');
    const name = (await page.locator('.catalogue-grid h3').first().textContent())!.trim();
    await card(page, name).locator('h3 a').click();
    await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
    await page.getByRole('link', { name: 'Tiếp tục khám phá' }).click();
    await expect(page).toHaveURL(/\/vi\/products\?sort=price-desc&stock=available&page=2$/);
    await expect(page.locator('.page-count')).toContainText('Trang 2 /');
  });

  test('[WEB-PDP-005] thông số kỹ thuật theo nhóm và "Kết nối hoàn hảo"', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.slug === 'apple-pencil-pro');
    await goto(page, `/vi/products/${p.slug}`);
    const specs = page.getByRole('region', { name: 'Hiểu rõ lựa chọn của bạn.' });
    const groups = p.technicalSpecs?.groups ?? [];
    if (groups.length) await expect(specs.locator('details summary')).toHaveText(groups.map((g: any) => g.label));
    else await expect(specs).toContainText('đang được cập nhật');
    const compatible = cat.products.filter((x: any) => p.compatibleProducts.includes(x.slug) || p.compatibleProducts.includes(x.id));
    expect(compatible.length).toBeGreaterThan(0);
    const together = page.locator('section.specs').filter({ has: page.getByRole('heading', { name: 'Kết nối hoàn hảo.' }) });
    await expect(together.locator('.product-card h3')).toHaveText(compatible.map((x: any) => x.name));
  });

  test('[WEB-PDP-006] đường dẫn sản phẩm không tồn tại báo lỗi, không vỡ trang', async ({ page }) => {
    await page.goto('/vi/products/khong-co-san-pham-nay', { waitUntil: 'networkidle' });
    await expect(page.getByText('Không tìm thấy sản phẩm.')).toBeVisible();
    await expect(page.locator('header').first()).toBeVisible();
  });
});

test.describe('W04 So sánh', () => {
  test('[WEB-CMP-001] chọn 2 sản phẩm cùng nhóm, mở bảng so sánh @mobile', async ({ page }) => {
    const cat = await freshCatalogue();
    const macs = cat.products.filter((x: any) => x.category === 'MAC').slice(0, 2);
    await goto(page, '/vi/products?category=mac');
    for (const p of macs) {
      await card(page, p.name).getByRole('button', { name: 'So sánh' }).click();
      await expect(page.getByTestId('compare-dock')).toContainText(`Đã thêm ${p.name} vào so sánh.`);
    }
    await expect(page.getByTestId('compare-dock')).toContainText('2/3');
    await page.getByRole('link', { name: 'Mở bảng so sánh' }).click();
    await expect(page).toHaveURL(/\/vi\/compare$/);
    const table = page.getByRole('region', { name: 'Bảng so sánh sản phẩm' });
    await expect(table.locator('thead h2')).toHaveText(macs.map((p: any) => p.name));
    await expect(page.getByText('2/3', { exact: true })).toBeVisible();
    await expectNoOverflow(page, 'compare');
  });

  test('[WEB-CMP-002] tối đa 3 sản phẩm, không cho trộn nhóm', async ({ page }) => {
    const cat = await freshCatalogue();
    const phones = cat.products.filter((x: any) => x.category === 'IPHONE').slice(0, 4);
    await goto(page, '/vi/products?category=iphone');
    for (const p of phones.slice(0, 3)) await card(page, p.name).getByRole('button', { name: 'So sánh' }).click();
    await card(page, phones[3].name).getByRole('button', { name: 'So sánh' }).click();
    await expect(page.getByTestId('compare-dock')).toContainText('Đã đủ 3 sản phẩm. Bỏ một lựa chọn để thêm sản phẩm khác.');
    await expect(card(page, phones[3].name).getByRole('button', { name: 'So sánh' })).toHaveAttribute('aria-pressed', 'false');
    // Bỏ một chiếc rồi thử thêm sản phẩm khác nhóm.
    await page.getByTestId('compare-dock').getByRole('button', { name: `Bỏ ${phones[0].name} khỏi so sánh` }).click();
    const mac = cat.products.find((x: any) => x.category === 'MAC');
    await goto(page, '/vi/products?category=mac');
    await card(page, mac.name).getByRole('button', { name: 'So sánh' }).click();
    await expect(page.getByTestId('compare-dock')).toContainText('Hãy chọn sản phẩm cùng nhóm để so sánh công bằng.');
    expect(await stored(page, 'botzone.compare')).toEqual(phones.slice(1, 3).map((p: any) => p.id));
  });

  test('[WEB-CMP-003] "Chỉ xem khác biệt", bỏ từng sản phẩm, xóa tất cả', async ({ page }) => {
    const cat = await freshCatalogue();
    const macs = cat.products.filter((x: any) => x.category === 'MAC').slice(0, 2);
    await page.goto('/vi/policy/shipping', { waitUntil: 'networkidle' });
    await page.evaluate(ids => localStorage.setItem('botzone.compare', JSON.stringify(ids)), macs.map((p: any) => p.id));
    await goto(page, '/vi/compare');
    const rows = page.locator('tbody tr[data-spec-id]');
    const differing = await page.locator('tbody tr[data-different="true"]').count();
    await expect(page.getByText(`${differing} thông số khác nhau`)).toBeVisible();
    await page.getByRole('switch', { name: 'Chỉ xem khác biệt' }).click();
    await expect(page.getByRole('switch', { name: 'Chỉ xem khác biệt' })).toHaveAttribute('aria-checked', 'true');
    await expect(rows).toHaveCount(differing);
    await expect(page.locator('tbody tr[data-different="false"]')).toHaveCount(0);
    await page.getByRole('button', { name: `Bỏ ${macs[1].name} khỏi so sánh` }).click();
    await expect(page.getByText('Thêm một sản phẩm nữa để bắt đầu đối chiếu.')).toBeVisible();
    await expect(page.getByRole('switch', { name: 'Chỉ xem khác biệt' })).toBeDisabled();
    await page.getByRole('button', { name: 'Xóa tất cả' }).click();
    await expect(page.getByText('Bắt đầu với những lựa chọn bạn thích.')).toBeVisible();
    expect(await stored(page, 'botzone.compare')).toEqual([]);
  });

  test('[WEB-CMP-004] danh sách so sánh lưu qua tải lại, tự bỏ sản phẩm đã ngừng bán hoặc khác nhóm', async ({ page }) => {
    const cat = await freshCatalogue();
    const [a, b] = cat.products.filter((x: any) => x.category === 'IPAD');
    const other = cat.products.find((x: any) => x.category === 'WATCH');
    const seed = (ids: string[]) => page.evaluate(v => localStorage.setItem('botzone.compare', JSON.stringify(v)), ids);
    await page.goto('/vi/policy/shipping', { waitUntil: 'networkidle' });
    // Một mã không còn trong danh mục (sản phẩm đã ngừng bán) nằm giữa danh sách.
    await seed([a.id, '00000000-0000-0000-0000-000000000000', b.id]);
    await goto(page, '/vi/compare');
    await expect(page.locator('thead h2')).toHaveText([a.name, b.name]);
    await page.reload({ waitUntil: 'networkidle' });
    await expect(page.locator('thead h2')).toHaveText([a.name, b.name]);
    expect(await stored(page, 'botzone.compare')).toEqual([a.id, b.id]);
    // Danh sách trộn nhóm: giữ nhóm của sản phẩm đầu tiên.
    await seed([a.id, other.id]);
    await goto(page, '/vi/compare');
    await expect(page.locator('thead h2')).toHaveText([a.name]);
    expect(await stored(page, 'botzone.compare')).toEqual([a.id]);
  });
});

test.describe('W05 Yêu thích', () => {
  test('[WEB-WSH-001] khách vãng lai lưu và bỏ yêu thích @mobile', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.category === 'AIRPODS');
    await goto(page, '/vi/products?category=airpods');
    const heart = card(page, p.name).getByRole('button', { name: `Lưu yêu thích ${p.name}` });
    await heart.click();
    await expect(heart).toHaveAttribute('aria-pressed', 'true');
    expect(await stored(page, 'botzone.wishlist')).toEqual([p.id]);
    await goto(page, '/vi/wishlist');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Những điều bạn yêu.');
    await expect(page.locator('.catalogue-grid h3')).toHaveText([p.name]);
    await card(page, p.name).getByRole('button', { name: `Lưu yêu thích ${p.name}` }).click();
    await expect(page.locator('.catalogue-grid h3')).toHaveCount(0);
    await expect(page.getByText('Chưa có sản phẩm yêu thích')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Xóa bộ lọc' })).toHaveCount(0);
    await page.getByRole('main').getByRole('link', { name: 'Khám phá sản phẩm' }).click();
    await expect(page).toHaveURL(/\/vi\/products$/);
  });

  test('[WEB-WSH-004] yêu thích có sản phẩm nhưng bộ lọc loại hết thì gợi ý xóa bộ lọc', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.category === 'AIRPODS');
    await page.goto('/vi/policy/shipping', { waitUntil: 'networkidle' });
    await page.evaluate(id => localStorage.setItem('botzone.wishlist', JSON.stringify([id])), p.id);
    await goto(page, '/vi/wishlist?q=khong-co-san-pham-nay');
    await expect(page.getByText('Chưa có sản phẩm phù hợp')).toBeVisible();
    await page.getByRole('button', { name: 'Xóa bộ lọc' }).click();
    await expect(page.locator('.catalogue-grid h3')).toHaveText([p.name]);
  });

  test('[WEB-WSH-002] đăng nhập gộp yêu thích trên máy với danh sách đã lưu', async ({ page, context }) => {
    const cat = await freshCatalogue();
    const [a, b] = cat.products.filter((x: any) => x.category === 'IPAD');
    const c = await newCustomer({ tag: 'wsh2' });
    await c.actor.command('sync_wishlist', { productIds: [a.id] });
    await page.goto('/vi/policy/shipping', { waitUntil: 'networkidle' });
    await page.evaluate(ids => localStorage.setItem('botzone.wishlist', JSON.stringify(ids)), [b.id]);
    await signIn(context, c.email, c.password);
    await goto(page, '/vi/wishlist');
    await expect.poll(async () => (await page.locator('.catalogue-grid h3').allTextContents()).sort()).toEqual([a.name, b.name].sort());
    await expect.poll(async () => ((await c.actor.get('/api/account')).wishlist as string[]).sort()).toEqual([a.id, b.id].sort());
    await c.actor.dispose();
  });

  test('[WEB-WSH-003] yêu thích trên trang sản phẩm đồng bộ sang máy khác', async ({ page, customer, browser }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.category === 'WATCH');
    await goto(page, `/vi/products/${p.slug}`);
    const heart = page.getByRole('button', { name: 'Yêu thích', exact: true });
    await expect(heart).toHaveAttribute('aria-pressed', 'false');
    await heart.click();
    await expect(heart).toHaveAttribute('aria-pressed', 'true');
    await expect.poll(async () => (await customer.actor.get('/api/account')).wishlist).toEqual([p.id]);
    const other = await browser.newContext();
    try {
      await signIn(other, customer.email, customer.password);
      const page2 = await other.newPage();
      await goto(page2, '/vi/wishlist');
      await expect(page2.locator('.catalogue-grid h3')).toHaveText([p.name]);
      // Bỏ yêu thích ở máy thứ hai thì server cũng bỏ.
      await card(page2, p.name).getByRole('button', { name: `Lưu yêu thích ${p.name}` }).click();
      await expect.poll(async () => (await customer.actor.get('/api/account')).wishlist).toEqual([]);
    } finally { await other.close(); }
  });
});
