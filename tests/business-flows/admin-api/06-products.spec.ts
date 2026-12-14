// 06 Sản phẩm và phiên bản, tầng A — see cases/admin/06-san-pham.md
// Products made here are drafts or open in English only (fixtures/goods.ts explains why).
import { randomUUID } from 'node:crypto';
import { test, expect, goto } from '../fixtures/test';
import { expectRejected, staff } from '../fixtures/api';
import { newCustomer, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { tag, categoryId, newProduct, openInEnglish, webVariant, publicCatalogue } from '../fixtures/goods';
import { readEnv } from '../fixtures/env';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a06' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const model = async (a: any, id: string) => (await a.get(`/api/admin/data/products?q=${id}&pageSize=10`)).rows.find((r: any) => r.id === id);
const productInput = async (o: any, t: string, more: Record<string, unknown> = {}) => ({
  categoryId: await categoryId(o), modelCode: 'E2E' + t, slug: 'e2e-' + t.toLowerCase(), nameVi: 'Mẫu E2E ' + t, nameEn: 'E2E model ' + t, sourceUrl: 'https://example.com/' + t, ...more,
});
const variantInput = (productId: string, t: string, more: Record<string, unknown> = {}) => ({
  productId, sku: 'e2e-' + t.toLowerCase(), options: { color: 'Xanh', storage: '128GB' }, priceVnd: '1500000', trackingMode: 'quantity', standardWarrantyMonths: 12, careFeeVnd: '', ...more,
});
const page = (path: string) => fetch(readEnv().webUrl + path);

test.describe('06 Sản phẩm và phiên bản', () => {
  test('[ADM-06-A-001] ma trận quyền: O tạo/sửa mẫu, phiên bản, giá; chỉ C sửa nội dung; cả bốn vai trò đọc', async ({ as }) => {
    for (const command of ['create_product', 'create_variant', 'update_variant', 'update_product_status', 'set_compatibility']) {
      await expectMatrix(command, as, ['owner'], commandProbe(command), c.actor);
    }
    // update_translation is content work: the owner is refused too.
    await expectMatrix('update_translation', as, ['content'], commandProbe('update_translation'), c.actor);
    for (const module of ['products', 'catalogue']) {
      await expectMatrix('GET admin/data/' + module, as, ['owner', 'order', 'warehouse', 'content'], getProbe(`/api/admin/data/${module}?pageSize=1`), c.actor);
    }
  });

  test('[ADM-06-A-002] O tạo mẫu: nháp, có bản VI và EN nháp; chưa có trên web', async ({ as }) => {
    const o = await as('owner'), t = tag();
    const made = await o.command('create_product', await productInput(o, t));
    expect(made).toEqual({ id: expect.any(String), businessStatus: 'draft' });
    const m = await model(await as('content'), made.id);
    expect(m).toMatchObject({ model_code: 'E2E' + t, slug: 'e2e-' + t.toLowerCase(), business_status: 'draft', category_code: 'ACCESSORIES',
      vi: { name: 'Mẫu E2E ' + t, status: 'draft' }, en: { name: 'E2E model ' + t, status: 'draft' }, variants: [] });
    expect((await page(`/api/catalogue/e2e-${t.toLowerCase()}?locale=en`)).status).toBe(404);
  });

  test('[ADM-06-A-003] tạo mẫu sai bị từ chối và không để lại mẫu dở: URL http, slug sai, thiếu tên EN, trùng slug, trùng mã mẫu', async ({ as }) => {
    const o = await as('owner'), t = tag(), t2 = tag();
    await o.command('create_product', await productInput(o, t));
    for (const [bad, status] of [[{ sourceUrl: 'http://example.com/x' }, 400], [{ slug: 'E2E ' + t2 }, 400], [{ nameEn: '' }, 400],
      [{ slug: 'e2e-' + t.toLowerCase() }, 409], [{ modelCode: 'E2E' + t }, 409]] as const) {
      await expectRejected(o.command('create_product', await productInput(o, t2, bad)), status);
    }
    const rows = (await o.get(`/api/admin/data/products?q=E2E${t2}&pageSize=10`)).rows;
    expect(rows, 'no half-made model').toEqual([]);
  });

  test('[ADM-06-A-004] O thêm phiên bản: SKU viết hoa; trùng SKU, trùng thuộc tính, Care không có bảo hành, chế độ sai đều bị từ chối', async ({ as }) => {
    const o = await as('owner'), t = tag();
    const p = await o.command('create_product', await productInput(o, t));
    const v = await o.command('create_variant', variantInput(p.id, t, { careFeeVnd: '300000' }));
    expect(v).toEqual({ id: expect.any(String), sku: 'E2E-' + t });
    await expectRejected(o.command('create_variant', variantInput(p.id, t, { options: { color: 'Đỏ' } })), 409, 'STATE_CONFLICT');
    await expectRejected(o.command('create_variant', variantInput(p.id, t + 'B', { options: { storage: '128GB', color: 'Xanh' } })), 409, 'STATE_CONFLICT');
    await expectRejected(o.command('create_variant', variantInput(p.id, t + 'C', { options: { color: 'Tím' }, standardWarrantyMonths: 0, careFeeVnd: '100000' })), 400, 'VALIDATION_ERROR');
    await expectRejected(o.command('create_variant', variantInput(p.id, t + 'D', { options: { color: 'Vàng' }, trackingMode: 'imei' })), 400, 'VALIDATION_ERROR');
    await expectRejected(o.command('create_variant', variantInput(p.id, t + 'E', { options: { color: 'Hồng' }, priceVnd: '-1' })), 400, 'VALIDATION_ERROR');
    const m = await model(o, p.id);
    expect(m.variants).toEqual([expect.objectContaining({ sku: 'E2E-' + t, careFeeVnd: '300000', standardWarrantyMonths: 12, trackingMode: 'quantity', active: true, available: 0 })]);
  });

  test('[ADM-06-A-005] C soạn nội dung: lưu nháp, xuất bản; hai phiên cùng sửa thì phiên sau bị 409 CONTENT_CONFLICT và không ghi đè', async ({ as }) => {
    const p = await newProduct({ label: 'Nội dung 06' });
    const c1 = await as('content'), c2 = await staff('content');
    try {
      const opened = { name: p.nameEn, description: '', seoTitle: p.nameEn, contentStatus: 'draft' };
      const mine = { productId: p.productId, locale: 'en', name: p.nameEn, description: 'First session text.', seoTitle: p.nameEn, contentStatus: 'draft', expected: opened };
      const theirs = { ...mine, description: 'Second session text.' };
      expect(await c1.command('update_translation', mine)).toMatchObject({ locale: 'en', content_status: 'draft' });
      await expectRejected(c2.command('update_translation', theirs), 409, 'CONTENT_CONFLICT');
      expect((await model(c1, p.productId)).en).toMatchObject({ description: 'First session text.', status: 'draft' });
      // Publishing from what was read now succeeds; VI stays a draft.
      const now = { name: p.nameEn, description: 'First session text.', seoTitle: p.nameEn, contentStatus: 'draft' };
      await c2.command('update_translation', { ...mine, description: 'Published text.', contentStatus: 'published', expected: now });
      expect(await model(c1, p.productId)).toMatchObject({ en: { description: 'Published text.', status: 'published' }, vi: { status: 'draft' } });
      // Content limits: empty description is refused.
      await expectRejected(c1.command('update_translation', { ...mine, description: '', expected: undefined }), 400, 'VALIDATION_ERROR');
    } finally { await c2.dispose(); }
  });

  test('[ADM-06-A-006] mở bán: mẫu đang bán + bản EN xuất bản thì có trên /en, hết hàng; bản VI còn nháp nên /vi chưa có', async ({ as, page: browser }) => {
    const p = await newProduct({ label: 'Mở bán 06', priceVnd: '1250000' });
    expect(await webVariant(p.sku, 'en')).toBeNull();
    await openInEnglish(p);
    const en = await webVariant(p.sku, 'en');
    expect(en?.p).toMatchObject({ slug: p.slug, name: p.nameEn, category: 'ACCESSORIES' });
    expect(en?.v).toMatchObject({ priceVnd: '1250000', available: 0, trackingMode: 'quantity' });
    expect(await webVariant(p.sku, 'vi')).toBeNull();
    await goto(browser, `/en/products/${p.slug}`);
    await expect(browser.locator('h1')).toHaveText(p.nameEn);
    await expect(browser.locator('.stock-label')).toHaveText('Out of stock · No pre-orders');
    // The product page is a client page: a model not on the Vietnamese catalogue shows the not-found state.
    await goto(browser, `/vi/products/${p.slug}`);
    await expect(browser.getByText('Không tìm thấy sản phẩm')).toBeVisible();
    // Back to draft: gone from /en again.
    await (await as('owner')).command('update_product_status', { productId: p.productId, businessStatus: 'discontinued' });
    expect(await webVariant(p.sku, 'en')).toBeNull();
  });

  test('[ADM-06-A-007] O sửa giá và ngừng bán phiên bản: web đổi giá ngay; phiên bản ngừng biến mất khỏi web', async ({ as }) => {
    const o = await as('owner');
    const p = await newProduct({ label: 'Giá 06', priceVnd: '800000' });
    await openInEnglish(p);
    const r = await o.command('update_variant', { variantId: p.variantId, priceVnd: '750000', active: true, careFeeVnd: null, standardWarrantyMonths: 12 });
    expect(r).toMatchObject({ sku: p.sku, price_vnd: '750000', active: true, care_fee_vnd: null, standard_warranty_months: 12 });
    expect((await webVariant(p.sku, 'en'))?.v.priceVnd).toBe('750000');
    await o.command('update_variant', { variantId: p.variantId, priceVnd: '750000', active: false, careFeeVnd: null, standardWarrantyMonths: 12 });
    expect(await webVariant(p.sku, 'en')).toBeNull();
    expect((await model(o, p.productId)).variants[0]).toMatchObject({ active: false });
  });

  test('[ADM-06-A-008] sửa phiên bản giữ cùng quy tắc Care như lúc tạo: Care cần bảo hành tiêu chuẩn; thiếu trường phí Care không tự thành Care 0 ₫', async ({ as }) => {
    const o = await as('owner');
    const p = await newProduct({ label: 'Care 06', careFeeVnd: '' });
    // Same rule as create_variant (ADM-06-A-004): Care without standard warranty is refused.
    await expectRejected(o.command('update_variant', { variantId: p.variantId, priceVnd: '990000', active: true, careFeeVnd: '200000', standardWarrantyMonths: 0 }), 400, 'VALIDATION_ERROR');
    // D138: a save that leaves the Care fee out keeps the saved fee (never "Care 0 ₫"); an empty fee means no Care.
    expect((await o.command('update_variant', { variantId: p.variantId, priceVnd: '990000', active: true, standardWarrantyMonths: 12 })).care_fee_vnd).toBeNull();
    await o.command('update_variant', { variantId: p.variantId, priceVnd: '990000', active: true, careFeeVnd: '200000', standardWarrantyMonths: 12 });
    expect((await o.command('update_variant', { variantId: p.variantId, priceVnd: '950000', active: true, standardWarrantyMonths: 12 })).care_fee_vnd).toBe('200000');
    // With Care saved, dropping the warranty to 0 is refused too.
    await expectRejected(o.command('update_variant', { variantId: p.variantId, priceVnd: '950000', active: true, standardWarrantyMonths: 0 }), 400, 'VALIDATION_ERROR');
    expect((await o.command('update_variant', { variantId: p.variantId, priceVnd: '950000', active: true, careFeeVnd: '', standardWarrantyMonths: 0 })).care_fee_vnd).toBeNull();
    expect((await model(o, p.productId)).variants[0]).toMatchObject({ careFeeVnd: null, standardWarrantyMonths: 0, priceVnd: '950000' });
  });

  test('[ADM-06-A-009] đổi trạng thái mẫu: trạng thái lạ bị 400, mẫu không tồn tại bị 404', async ({ as }) => {
    const o = await as('owner');
    const p = await newProduct({ label: 'Trạng thái 06' });
    await expectRejected(o.command('update_product_status', { productId: p.productId, businessStatus: 'selling' }), 400, 'VALIDATION_ERROR');
    await expectRejected(o.command('update_product_status', { productId: randomUUID(), businessStatus: 'active' }), 404, 'NOT_FOUND');
    for (const s of ['active', 'discontinued', 'archived', 'draft']) {
      expect(await o.command('update_product_status', { productId: p.productId, businessStatus: s })).toMatchObject({ business_status: s });
    }
  });

  test('[ADM-06-A-010] ghép phụ kiện: lưu danh sách máy tương thích, web hiện slug máy; không tự ghép với chính nó', async ({ as }) => {
    const o = await as('owner');
    const p = await newProduct({ label: 'Phụ kiện 06' });
    const cat = await publicCatalogue('vi');
    const targets = cat.products.filter((x: any) => x.category === 'IPHONE').slice(0, 2);
    const saved = await o.command('set_compatibility', { accessoryProductId: p.productId, targetProductIds: targets.map((x: any) => x.id) });
    expect(saved).toEqual({ saved: true, count: 2 });
    expect([...(await model(o, p.productId)).compatible].sort()).toEqual(targets.map((x: any) => x.id).sort());
    await openInEnglish(p);
    expect([...(await webVariant(p.sku, 'en'))!.p.compatibleProducts].sort()).toEqual(targets.map((x: any) => x.slug).sort());
    await expectRejected(o.command('set_compatibility', { accessoryProductId: p.productId, targetProductIds: [p.productId] }), 400, 'VALIDATION_ERROR');
    // Saving an empty list clears it.
    expect(await o.command('set_compatibility', { accessoryProductId: p.productId, targetProductIds: [] })).toEqual({ saved: true, count: 0 });
    expect((await model(o, p.productId)).compatible).toEqual([]);
  });
});
