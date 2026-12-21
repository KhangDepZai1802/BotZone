// 18 Báo cáo hoạt động, tầng A — see cases/admin/18-bao-cao.md
// POWER20 (bộ sạc 20W) is used only by this file, so its stock and sales numbers are exact.
import { test, expect } from '../fixtures/test';
import { expectRejected, type Actor } from '../fixtures/api';
import { newCustomer, placeOrder, variantBySku, newPromotion, confirmAndHandoff, type Customer } from '../fixtures/data';
import { expectMatrix, getProbe, vnToday } from '../fixtures/admin';

const SKU = 'POWER20-DEMO';
let c: Customer;
let power: { p: any; v: any };
test.beforeAll(async () => { c = await newCustomer({ tag: 'a18' }); power = await variantBySku(SKU); });
test.afterAll(async () => { await c?.actor.dispose(); });

const ops = (a: Actor, kind: string, from = vnToday(), to = vnToday(1), q = '') =>
  a.get(`/api/admin/reports/operations?kind=${kind}&from=${from}&to=${to}&q=${encodeURIComponent(q)}`);
const sum = (rows: any[], f: string) => rows.reduce((n, r) => n + Number(r[f]), 0);
const stock = async (a: Actor) => { const r = await ops(a, 'inventory', vnToday(), vnToday(1), SKU); return { available: sum(r.rows, 'available'), reserved: sum(r.rows, 'reserved') }; };

test.describe('18 Báo cáo hoạt động', () => {
  test('[ADM-18-A-001] ma trận quyền: O sáu loại, D chỉ ưu đãi, K chỉ tồn kho, C không loại nào', async ({ as }) => {
    const allowed: Record<string, string[]> = {
      inventory: ['owner', 'warehouse'], promotions: ['owner', 'order'], margin: ['owner'], top_products: ['owner'], trade_in: ['owner'], warranty: ['owner'],
    };
    for (const [kind, roles] of Object.entries(allowed)) await expectMatrix('operations ' + kind, as, roles, getProbe(`/api/admin/reports/operations?kind=${kind}`), c.actor);
  });

  test('[ADM-18-A-002] K xem tồn kho không thấy giá vốn và giá trị tồn; O thấy', async ({ as }) => {
    const warehouse = await as('warehouse'), owner = await as('owner');
    let k: any, o: any;
    // Specs running in parallel receive new stock, so the two reads can fall on either side of one.
    await expect(async () => {
      k = await ops(warehouse, 'inventory');
      o = await ops(owner, 'inventory');
      expect(k.rows.length).toBe(o.rows.length);
    }).toPass({ timeout: 20_000 });
    expect(k.rows.length).toBeGreaterThan(0);
    for (const f of ['unit_cost_vnd', 'stock_value_vnd']) {
      expect.soft(k.rows.some((r: any) => f in r), 'K ' + f).toBe(false);
      expect.soft(o.rows.every((r: any) => f in r), 'O ' + f).toBe(true);
    }
  });

  test('[ADM-18-A-003] tồn kho là ảnh hiện tại: đổi khoảng ngày không đổi số lượng', async ({ as }) => {
    const k = await as('warehouse');
    const strip = (r: any) => JSON.stringify(r.rows);
    const a = await ops(k, 'inventory', '2024-01-01', '2024-02-01', SKU);
    const b = await ops(k, 'inventory', vnToday(), vnToday(1), SKU);
    expect(a.rows.length).toBeGreaterThan(0);
    expect(strip(a)).toBe(strip(b));
  });

  test('[ADM-18-A-004] tồn sau đặt và bàn giao: đặt thì khả dụng giảm, đang giữ tăng; bàn giao thì hết giữ, khả dụng không đổi', async ({ as, orders }) => {
    const k = await as('warehouse');
    const before = await stock(k);
    const { orderId } = await placeOrder(c, [{ variantId: power.v.id, quantity: 1 }]); orders.push(orderId);
    expect(await stock(k)).toEqual({ available: before.available - 1, reserved: before.reserved + 1 });
    await confirmAndHandoff(orderId);
    expect(await stock(k)).toEqual({ available: before.available - 1, reserved: before.reserved });
  });

  test('[ADM-18-A-005] bán chạy và biên lợi nhuận: bàn giao cộng đúng số lượng và doanh thu sản phẩm trong kỳ, kỳ trước không đổi', async ({ as }) => {
    const o = await as('owner');
    const row = async (kind: string, from = vnToday(), to = vnToday(1)) => (await ops(o, kind, from, to)).rows.find((r: any) => r.id === power.p.id) ?? { sold_quantity: 0, product_net_vnd: '0', cost_vnd: '0' };
    const before = await row('top_products'), beforeMargin = await row('margin'), yesterday = await row('top_products', vnToday(-1), vnToday());
    const { orderId } = await placeOrder(c, [{ variantId: power.v.id, quantity: 2 }]);
    await confirmAndHandoff(orderId);
    const after = await row('top_products'), afterMargin = await row('margin');
    expect(after.sold_quantity - before.sold_quantity).toBe(2);
    expect(BigInt(after.product_net_vnd) - BigInt(before.product_net_vnd)).toBe(2n * BigInt(power.v.priceVnd));
    expect(BigInt(afterMargin.cost_vnd) - BigInt(beforeMargin.cost_vnd)).toBeGreaterThan(0n);
    expect(await row('top_products', vnToday(-1), vnToday())).toEqual(yesterday);
  });

  test('[ADM-18-A-006] ưu đãi: đặt đơn dùng mã thì "đang giữ" tăng; duyệt thì "đã dùng" và số tiền giảm tăng; D và O thấy cùng số', async ({ as, orders }) => {
    const promo = await newPromotion({ value: '50000' });
    const row = async (a: Actor) => (await ops(a, 'promotions', '2024-01-01', vnToday(1))).rows.find((r: any) => r.code_normalized === promo.code);
    const { orderId, quote } = await placeOrder(c, [{ variantId: power.v.id, quantity: 1 }], { promotionCode: promo.code }); orders.push(orderId);
    expect(quote.discountVnd).toBe('50000');
    let r = await row(await as('order'));
    expect([r?.reserved, r?.consumed]).toEqual([1, 0]);
    await (await as('order')).command('confirm_order', { orderId });
    r = await row(await as('order'));
    expect([r?.reserved, r?.consumed, r?.consumed_discount_vnd]).toEqual([0, 1, '50000']);
    expect(await row(await as('owner'))).toEqual(r);
  });

  test('[ADM-18-A-007] loại báo cáo không tồn tại bị từ chối 400', async ({ as }) => {
    await expectRejected((await as('owner')).get('/api/admin/reports/operations?kind=sales'), 400);
  });
});
