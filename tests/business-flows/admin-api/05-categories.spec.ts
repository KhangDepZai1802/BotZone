// 05 Nhóm sản phẩm, tầng A — see cases/admin/05-nhom-san-pham.md
// Every test makes its own categories (inactive unless the test needs the web), so nothing the storefront specs count changes.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { tag, newProduct, openInEnglish, webVariant, publicCatalogue } from '../fixtures/goods';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a05' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const input = (t: string, more: Record<string, unknown> = {}) => ({ code: 'e2e' + t, slug: 'e2e-cat-' + t.toLowerCase(), nameVi: 'Nhóm E2E ' + t, nameEn: 'E2E group ' + t, active: false, ...more });
const row = async (a: any, code: string) => (await a.get(`/api/admin/data/categories?q=${encodeURIComponent(code)}&pageSize=100`)).rows.filter((r: any) => r.code === code);

test.describe('05 Nhóm sản phẩm', () => {
  test('[ADM-05-A-001] ma trận quyền: chỉ O lưu và đọc nhóm sản phẩm', async ({ as }) => {
    await expectMatrix('save_category', as, ['owner'], commandProbe('save_category'), c.actor);
    await expectMatrix('GET admin/data/categories', as, ['owner'], getProbe('/api/admin/data/categories?pageSize=1'), c.actor);
  });

  test('[ADM-05-A-002] O tạo nhóm: mã viết hoa, slug giữ nguyên; nhóm ngừng không có trên web', async ({ as }) => {
    const o = await as('owner'), t = tag();
    const saved = await o.command('save_category', input(t));
    const rows = await row(o, 'E2E' + t);
    expect(rows).toEqual([{ id: saved.id, code: 'E2E' + t, slug: 'e2e-cat-' + t.toLowerCase(), name_vi: 'Nhóm E2E ' + t, name_en: 'E2E group ' + t, active: false }]);
    const cat = await publicCatalogue('vi');
    expect(cat.categories.map((x: any) => x.code)).not.toContain('E2E' + t);
  });

  test('[ADM-05-A-003] trùng mã hoặc trùng slug bị 409 và không ghi gì', async ({ as }) => {
    const o = await as('owner'), t = tag(), t2 = tag();
    await o.command('save_category', input(t));
    await expectRejected(o.command('save_category', input(t2, { code: 'E2E' + t })), 409, 'STATE_CONFLICT');
    await expectRejected(o.command('save_category', input(t2, { slug: 'e2e-cat-' + t.toLowerCase() })), 409, 'STATE_CONFLICT');
    expect(await row(o, 'E2E' + t2)).toEqual([]);
    expect(await row(o, 'E2E' + t)).toHaveLength(1);
  });

  test('[ADM-05-A-004] dữ liệu sai bị 400: slug có chữ hoa hoặc khoảng trắng, mã 1 ký tự, thiếu tên', async ({ as }) => {
    const o = await as('owner'), t = tag();
    for (const bad of [{ slug: 'E2E Cat ' + t }, { slug: 'e2e_cat_' + t.toLowerCase() }, { code: 'X' }, { nameVi: '' }, { nameEn: '' }]) {
      await expectRejected(o.command('save_category', input(t, bad)), 400, 'VALIDATION_ERROR');
    }
    expect(await row(o, 'E2E' + t)).toEqual([]);
  });

  test('[ADM-05-A-005] O sửa tên nhóm: giữ id, cùng khóa gửi lại trả kết quả cũ', async ({ as }) => {
    const o = await as('owner'), t = tag();
    const saved = await o.command('save_category', input(t));
    const key = randomUUID();
    const edit = input(t, { id: saved.id, nameVi: 'Nhóm E2E đã đổi ' + t, nameEn: 'Renamed E2E group ' + t });
    const first = await o.command('save_category', edit, { key });
    expect(first).toEqual({ id: saved.id });
    expect(await o.command('save_category', edit, { key })).toEqual(first);
    const rows = await row(o, 'E2E' + t);
    expect(rows).toHaveLength(1);
    expect(rows[0]).toMatchObject({ id: saved.id, name_vi: 'Nhóm E2E đã đổi ' + t, name_en: 'Renamed E2E group ' + t });
  });

  test('[ADM-05-A-006] bật nhóm thì web có nút lọc và sản phẩm; ngừng nhóm thì sản phẩm trong nhóm biến mất khỏi web', async ({ as }) => {
    const o = await as('owner'), t = tag();
    const saved = await o.command('save_category', input(t));
    const p = await newProduct({ category: saved.id, owner: o, label: 'Nhóm 05' });
    await openInEnglish(p);
    // The category is still stopped: the opened product stays off the web.
    expect(await webVariant(p.sku, 'en')).toBeNull();
    await o.command('save_category', input(t, { id: saved.id, active: true }));
    const cat = await publicCatalogue('en');
    expect(cat.categories).toContainEqual({ code: 'E2E' + t, nameVi: 'Nhóm E2E ' + t, nameEn: 'E2E group ' + t });
    expect((await webVariant(p.sku, 'en'))?.p.category).toBe('E2E' + t);
    await o.command('save_category', input(t, { id: saved.id, active: false }));
    expect(await webVariant(p.sku, 'en')).toBeNull();
    const after = await publicCatalogue('en');
    expect(after.categories.map((x: any) => x.code)).not.toContain('E2E' + t);
    // The admin still reads the model, now marked as being in a stopped group.
    const model = (await o.get(`/api/admin/data/products?q=${p.slug}`)).rows.find((r: any) => r.id === p.productId);
    expect(model).toMatchObject({ category_code: 'E2E' + t, category_active: false, business_status: 'active' });
  });
});
