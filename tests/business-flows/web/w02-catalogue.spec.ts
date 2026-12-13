// W02 Danh mục sản phẩm — see cases/web/W02-catalogue.md
import { test, expect, goto, expectNoOverflow } from '../fixtures/test';
import { freshCatalogue } from '../fixtures/data';

const cards = (page: any) => page.locator('.catalogue-grid .product-card');
const status = (page: any) => page.locator('.result-count');

test.describe('W02 Danh mục', () => {
  test('[WEB-CAT-001] danh sách hiện đủ sản phẩm, 12/trang trên laptop @mobile', async ({ page }, info) => {
    const cat = await freshCatalogue();
    await goto(page, '/vi/products');
    const size = info.project.name === 'web-mobile' ? 6 : 12;
    await expect(status(page)).toHaveText(`Hiển thị 1–${size} trong ${cat.products.length} sản phẩm`);
    await expect(cards(page)).toHaveCount(size);
    await expect(page.locator('.page-count')).toHaveText(`Trang 1 / ${Math.ceil(cat.products.length / size)}`);
    await expectNoOverflow(page, '/vi/products');
  });

  test('[WEB-CAT-002] lọc theo nhóm sản phẩm khớp dữ liệu API', async ({ page }) => {
    const cat = await freshCatalogue();
    const code = 'IPHONE';
    const expected = cat.products.filter((p: any) => p.category === code).length;
    const name = cat.categories.find((c: any) => c.code === code).nameVi;
    await goto(page, '/vi/products');
    await page.getByRole('group', { name: 'Nhóm sản phẩm' }).getByRole('button', { name, exact: true }).click();
    await expect(page).toHaveURL(/category=iphone/);
    await expect(status(page)).toContainText(`trong ${expected} sản phẩm`);
    for (const label of await page.locator('.catalogue-grid .category-label').allTextContents()) expect(label.toLowerCase()).toContain('iphone');
    await page.getByRole('button', { name: 'Tất cả', exact: true }).click();
    await expect(status(page)).toContainText(`trong ${cat.products.length} sản phẩm`);
  });

  test('[WEB-CAT-003] tìm kiếm, không có kết quả và xóa bộ lọc', async ({ page }) => {
    const cat = await freshCatalogue();
    const expected = cat.products.filter((p: any) => `${p.name} ${p.modelCode}`.toLowerCase().includes('airpods')).length;
    await goto(page, '/vi/products');
    await page.getByRole('textbox', { name: 'Tìm sản phẩm' }).fill('AirPods');
    await expect(status(page)).toContainText(`trong ${expected} sản phẩm`);
    for (const t of await page.locator('.catalogue-grid h3').allTextContents()) expect(t.toLowerCase()).toContain('airpods');
    await page.getByRole('textbox', { name: 'Tìm sản phẩm' }).fill('khong-co-san-pham-nay');
    await expect(page.getByText('Chưa có sản phẩm phù hợp')).toBeVisible();
    await page.getByRole('button', { name: 'Xóa bộ lọc', exact: true }).click();
    await expect(status(page)).toContainText(`trong ${cat.products.length} sản phẩm`);
    await expect(page.getByRole('textbox', { name: 'Tìm sản phẩm' })).toHaveValue('');
  });

  test('[WEB-CAT-004] sắp xếp theo giá tăng và giảm', async ({ page }) => {
    const cat = await freshCatalogue();
    const price = (p: any) => BigInt(p.variants[0]?.priceVnd ?? '0');
    for (const [label, dir] of [['Giá tăng dần', 1n], ['Giá giảm dần', -1n]] as const) {
      await goto(page, '/vi/products');
      await page.getByRole('combobox', { name: 'Sắp xếp' }).click();
      await page.getByRole('option', { name: label, exact: true }).click();
      await expect(page).toHaveURL(new RegExp(`sort=price-${dir === 1n ? 'asc' : 'desc'}`));
      const names = await page.locator('.catalogue-grid h3').allTextContents();
      const prices = names.map(n => price(cat.products.find((p: any) => p.name === n.trim())));
      for (let i = 1; i < prices.length; i++) expect((prices[i] - prices[i - 1]) * dir >= 0n, `${names[i - 1]} → ${names[i]}`).toBe(true);
    }
  });

  test('[WEB-CAT-005] lọc còn hàng loại sản phẩm hết hàng', async ({ page }) => {
    const cat = await freshCatalogue();
    const inStock = cat.products.filter((p: any) => p.variants.some((v: any) => v.active && v.available > 0));
    const soldOut = cat.products.filter((p: any) => !inStock.includes(p));
    expect(soldOut.length, 'fixture: golden data has sold-out products').toBeGreaterThan(0);
    await goto(page, '/vi/products?stock=available');
    await expect(status(page)).toContainText(`trong ${inStock.length} sản phẩm`);
    await page.getByRole('textbox', { name: 'Tìm sản phẩm' }).fill(soldOut[0].name);
    await expect(page.getByText('Chưa có sản phẩm phù hợp')).toBeVisible();
  });

  test('[WEB-CAT-006] phân trang, nút Back và trang vượt giới hạn', async ({ page }) => {
    const cat = await freshCatalogue();
    const pages = Math.ceil(cat.products.length / 12);
    await goto(page, '/vi/products');
    const first = await page.locator('.catalogue-grid h3').first().textContent();
    await page.getByRole('link', { name: 'Trang sau' }).click();
    await expect(page).toHaveURL(/page=2/);
    await expect(status(page)).toHaveText(`Hiển thị 13–24 trong ${cat.products.length} sản phẩm`);
    expect(await page.locator('.catalogue-grid h3').first().textContent()).not.toBe(first);
    await page.goBack();
    await expect(status(page)).toHaveText(`Hiển thị 1–12 trong ${cat.products.length} sản phẩm`);
    await goto(page, '/vi/products?page=999');
    await expect(page.locator('.page-count')).toHaveText(`Trang ${pages} / ${pages}`);
    await expect(page).toHaveURL(new RegExp(`page=${pages}`));
  });

  test('[WEB-CAT-007] thêm vào giỏ ngay từ thẻ sản phẩm @mobile', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.slug === 'ap2');
    await goto(page, '/vi/products?q=' + encodeURIComponent(p.name));
    const card = cards(page).filter({ has: page.locator(`h3 a[href*="/products/${p.slug}"]`) });
    await card.getByTestId('add-to-bag').click();
    await expect(page.getByTestId('bag-confirmation')).toBeVisible();
    await expect(page.getByTestId('bag-confirmation').getByRole('status')).toContainText(p.name);
    const cart = await page.evaluate(() => JSON.parse(localStorage.getItem('botzone.cart') ?? '[]'));
    expect(cart).toEqual([expect.objectContaining({ variantId: p.variants[0].id, quantity: 1 })]);
  });

  test('[WEB-CAT-008] sản phẩm hết hàng không thêm được vào giỏ', async ({ page }) => {
    const cat = await freshCatalogue();
    const p = cat.products.find((x: any) => x.variants.every((v: any) => v.available < 1));
    await goto(page, '/vi/products?q=' + encodeURIComponent(p.name));
    const card = cards(page).filter({ has: page.locator(`h3 a[href*="/products/${p.slug}"]`) });
    await expect(card.locator('.variant-note')).toContainText('Hết hàng');
    await expect(card.getByTestId('add-to-bag')).toBeDisabled();
  });

  test('[WEB-CAT-009] mở chi tiết và quay lại giữ bộ lọc', async ({ page }) => {
    await goto(page, '/vi/products?category=iphone&sort=price-asc');
    await page.locator('.catalogue-grid h3 a').first().click();
    await expect(page).toHaveURL(/\/vi\/products\/[^?]+\?/);
    await page.getByRole('link', { name: /Tiếp tục khám phá/ }).click();
    await expect(page).toHaveURL(/\/vi\/products\?.*category=iphone/);
    await expect(page).toHaveURL(/sort=price-asc/);
  });
});
