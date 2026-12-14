// 08 Nhà cung cấp, tầng A — see cases/admin/08-nha-cung-cap.md
// Each test makes its own supplier; DEMO-SUPPLIER is never changed here.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected } from '../fixtures/api';
import { newCustomer, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { tag, newProduct, draftPurchase, purchaseRow } from '../fixtures/goods';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a08' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

const supplier = (t: string, more: Record<string, unknown> = {}) => ({ code: 'E2E-NCC-' + t, name: 'Nhà cung cấp E2E ' + t, contact: '0909 000 111 · e2e@ncc.local', active: true, ...more });
const rows = async (a: any, code: string) => (await a.get(`/api/admin/data/suppliers?q=${encodeURIComponent(code)}&pageSize=100`)).rows.filter((r: any) => r.code === code);
const picker = async (a: any) => (await a.get('/api/admin/lookups')).suppliers as { id: string; name: string }[];

test.describe('08 Nhà cung cấp', () => {
  test('[ADM-08-A-001] ma trận quyền: O và K lưu và đọc nhà cung cấp; D, C, khách bị 403', async ({ as }) => {
    await expectMatrix('save_supplier', as, ['owner', 'warehouse'], commandProbe('save_supplier'), c.actor);
    await expectMatrix('GET admin/data/suppliers', as, ['owner', 'warehouse'], getProbe('/api/admin/data/suppliers?pageSize=1'), c.actor);
    for (const role of ['order', 'content'] as const) expect.soft(await picker(await as(role)), role).toEqual([]);
  });

  test('[ADM-08-A-002] K thêm nhà cung cấp: có trong danh bạ và trong bộ chọn khi lập phiếu nhập', async ({ as }) => {
    const k = await as('warehouse'), t = tag();
    const saved = await k.command('save_supplier', supplier(t));
    expect(await rows(k, 'E2E-NCC-' + t)).toEqual([{ id: saved.id, code: 'E2E-NCC-' + t, name: 'Nhà cung cấp E2E ' + t, contact: '0909 000 111 · e2e@ncc.local', active: true }]);
    expect(await picker(k)).toContainEqual({ id: saved.id, name: 'Nhà cung cấp E2E ' + t });
    expect(await picker(await as('owner'))).toContainEqual({ id: saved.id, name: 'Nhà cung cấp E2E ' + t });
  });

  test('[ADM-08-A-003] trùng mã bị 409 và không ghi gì', async ({ as }) => {
    const o = await as('owner'), t = tag();
    await o.command('save_supplier', supplier(t));
    await expectRejected(o.command('save_supplier', supplier(t, { name: 'Tên khác ' + t })), 409, 'STATE_CONFLICT');
    expect((await rows(o, 'E2E-NCC-' + t)).map((r: any) => r.name)).toEqual(['Nhà cung cấp E2E ' + t]);
  });

  test('[ADM-08-A-004] ngừng giao dịch: biến mất khỏi bộ chọn; không lập và không duyệt được phiếu mới; phiếu đã duyệt vẫn nhận hàng', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse'), t = tag();
    const s = await o.command('save_supplier', supplier(t));
    const p = await newProduct({ label: 'NCC 08' });
    const draft = await draftPurchase(k, [{ variantId: p.variantId, quantity: 2 }], s.id);
    const approved = await draftPurchase(k, [{ variantId: p.variantId, quantity: 1 }], s.id);
    await o.command('approve_purchase', { purchaseId: approved.purchaseId });
    await o.command('save_supplier', { id: s.id, ...supplier(t, { active: false }) });
    expect((await picker(k)).map(x => x.id)).not.toContain(s.id);
    await expectRejected(k.command('create_purchase', { supplierId: s.id, items: [{ variantId: p.variantId, quantity: 1, unitCostVnd: '1000' }] }), 409, 'SUPPLIER_INACTIVE');
    await expectRejected(o.command('approve_purchase', { purchaseId: draft.purchaseId }), 409, 'SUPPLIER_INACTIVE');
    expect((await purchaseRow(o, draft.code)).status).toBe('draft');
    const got = await k.command('receive_goods', { purchaseId: approved.purchaseId, items: [{ purchaseOrderItemId: approved.lines[0].id, quantity: 1 }] });
    expect(got.status).toBe('received');
    // Back in business: the draft can be approved again.
    await o.command('save_supplier', { id: s.id, ...supplier(t) });
    expect((await o.command('approve_purchase', { purchaseId: draft.purchaseId })).status).toBe('approved');
  });

  test('[ADM-08-A-005] đổi tên nhà cung cấp: phiếu nhập cũ hiện tên mới, giữ cùng mã', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse'), t = tag();
    const s = await k.command('save_supplier', supplier(t));
    const p = await newProduct({ label: 'Đổi tên 08' });
    const po = await draftPurchase(k, [{ variantId: p.variantId, quantity: 1 }], s.id);
    await o.command('save_supplier', { id: s.id, ...supplier(t, { name: 'NCC E2E đổi tên ' + t, contact: '' }) });
    expect(await purchaseRow(k, po.code)).toMatchObject({ supplier: 'NCC E2E đổi tên ' + t, supplier_code: 'E2E-NCC-' + t, supplier_active: true });
    expect((await rows(o, 'E2E-NCC-' + t))[0]).toMatchObject({ id: s.id, contact: '' });
  });

  test('[ADM-08-A-006] server từ chối nhà cung cấp không có mã hoặc tên (giống kiểm tra của trang 08)', async ({ as }) => {
    const o = await as('owner'), t = tag();
    for (const bad of [{ code: '' }, { code: 'X' }, { name: '' }, { name: '   ' }]) {
      const r = await o.tryCommand('save_supplier', supplier(t, bad));
      expect.soft(r.status, `save_supplier ${JSON.stringify(bad)} → ${JSON.stringify(r.body)}`).toBe(400);
    }
    expect.soft((await o.get('/api/admin/data/suppliers?pageSize=100&q=' + encodeURIComponent('E2E ' + t))).rows, 'nothing saved').toEqual([]);
    // D140: the code is stored trimmed and upper case, the name trimmed, as page 08 sends them.
    const saved = await o.command('save_supplier', supplier(t, { code: '  e2e-ncc-' + t.toLowerCase() + ' ', name: '  Nhà cung cấp E2E ' + t + '  ' }));
    expect(await rows(o, 'E2E-NCC-' + t)).toEqual([expect.objectContaining({ id: saved.id, code: 'E2E-NCC-' + t, name: 'Nhà cung cấp E2E ' + t })]);
  });

  test('[ADM-08-A-007] gửi lại sau khi mất phản hồi: cùng khóa trả cùng id, không thêm dòng', async ({ as }) => {
    const k = await as('warehouse'), t = tag(), key = randomUUID();
    const first = await k.command('save_supplier', supplier(t), { key });
    expect(await k.command('save_supplier', supplier(t), { key })).toEqual(first);
    expect(await rows(k, 'E2E-NCC-' + t)).toHaveLength(1);
  });
});
