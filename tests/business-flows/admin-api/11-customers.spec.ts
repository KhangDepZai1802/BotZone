// 11 Khách hàng / điểm, tầng A — see cases/admin/11-khach-hang.md
import { test, expect } from '../fixtures/test';
import { newCustomer, placeOrder, variantBySku, adminRows, demoCustomer, completedOrder, type Customer } from '../fixtures/data';
import { deliveredDaysAgo } from '../fixtures/clock';
import { expectMatrix, getProbe } from '../fixtures/admin';

let variantId: string;
test.beforeAll(async () => { variantId = (await variantBySku('AIRTAG1-DEMO')).v.id; });

async function withCustomer(tag: string, body: (c: Customer) => Promise<void>) {
  const c = await newCustomer({ tag });
  try { await body(c); } finally { await c.actor.dispose(); }
}

test.describe('11 Khách hàng / điểm', () => {
  test('[ADM-11-A-001] ma trận quyền: danh sách và hồ sơ khách chỉ O và D đọc được', async ({ as }) => {
    await withCustomer('a11m', async c => {
      await expectMatrix('GET admin/data/customers', as, ['owner', 'order'], getProbe('/api/admin/data/customers?pageSize=1'), c.actor);
      await expectMatrix('GET admin/customers/{id}', as, ['owner', 'order'], getProbe('/api/admin/customers/' + c.userId), c.actor);
    });
  });

  test('[ADM-11-A-002] khách mới tìm được theo email, hạng Member, chưa có đơn; đặt đơn thì số đơn và hồ sơ cập nhật', async ({ as, orders }) => {
    await withCustomer('a11n', async c => {
      const d = await as('order');
      const find = async () => (await adminRows(d, 'customers', c.email)).filter(r => r.id === c.userId);
      let rows = await find();
      expect(rows).toHaveLength(1);
      expect([rows[0].tier, rows[0].order_count, rows[0].balance_points, rows[0].credit_vnd, rows[0].email_verified]).toEqual(['Member', 0, 0, '0', true]);
      const { orderId } = await placeOrder(c, [{ variantId, quantity: 1 }]); orders.push(orderId);
      rows = await find();
      expect(rows[0].order_count).toBe(1);
      const detail = await d.get('/api/admin/customers/' + c.userId);
      expect(detail.customer.email).toBe(c.email);
      const o = detail.orders.find((x: any) => x.id === orderId);
      expect([o?.order_status, o?.payment_method]).toEqual(['pending', 'cod']);
      expect(detail.balances.order_count).toBe(1);
    });
  });

  test('[ADM-11-A-003] số dư và điểm trên hồ sơ khớp đúng những gì khách thấy trong tài khoản', async ({ as }) => {
    const demo = await demoCustomer();
    try {
      const account = await demo.actor.get('/api/account');
      for (const role of ['owner', 'order'] as const) {
        const detail = await (await as(role)).get('/api/admin/customers/' + demo.userId);
        expect.soft([detail.balances.credit_vnd, detail.balances.balance_points, detail.balances.tier], role).toEqual([String(account.creditVnd), account.points, account.tier]);
        const row = (await adminRows(await as(role), 'customers', demo.email)).find(r => r.id === demo.userId);
        expect.soft([row?.credit_vnd, row?.balance_points, row?.tier], role + ' list').toEqual([String(account.creditVnd), account.points, account.tier]);
      }
      // Sum of the ledgers equals the balance (history is capped at 200 rows; the demo customer has fewer).
      const detail = await (await as('owner')).get('/api/admin/customers/' + demo.userId);
      if (detail.loyaltyEntries.length < detail.historyLimit) expect(detail.loyaltyEntries.reduce((n: number, e: any) => n + e.delta, 0)).toBe(account.points);
      if (detail.creditEntries.length < detail.historyLimit) expect(String(detail.creditEntries.reduce((n: bigint, e: any) => n + BigInt(e.delta_vnd), 0n))).toBe(String(account.creditVnd));
    } finally { await demo.actor.dispose(); }
  });

  test('[ADM-11-A-004] điểm chỉ được cộng sau khi hết hạn trả hàng: đúng 1 điểm mỗi 100.000 ₫ chi tiêu ròng, hạng và chi tiêu cập nhật', async ({ as }) => {
    test.setTimeout(150_000);
    await withCustomer('a11p', async c => {
      const d = await as('order');
      // 4 × 600.000 ₫ = 2.400.000 ₫, over the free-shipping threshold: 24 points.
      const { orderId } = await completedOrder(c, [{ variantId, quantity: 4 }]);
      let detail = await d.get('/api/admin/customers/' + c.userId);
      expect([detail.balances.balance_points, detail.balances.net_spend_vnd]).toEqual([0, '0']);
      deliveredDaysAgo(orderId, 15);
      await expect.poll(async () => (await d.get('/api/admin/customers/' + c.userId)).balances.balance_points, { timeout: 60_000, intervals: [2000] }).toBe(24);
      detail = await d.get('/api/admin/customers/' + c.userId);
      expect(detail.balances.net_spend_vnd).toBe('2400000');
      expect(detail.loyaltyEntries.filter((e: any) => e.order_id === orderId).map((e: any) => `${e.kind}:${e.delta}`)).toEqual(['earn:24']);
      expect((await c.actor.get('/api/account')).points).toBe(24);
      // The worker settles an order once: another cycle adds nothing.
      await new Promise(r => setTimeout(r, 12_000));
      expect((await d.get('/api/admin/customers/' + c.userId)).balances.balance_points).toBe(24);
    });
  });

  test('[ADM-11-A-005] mã khách không tồn tại trả 404, mã nhân viên không phải khách cũng 404', async ({ as }) => {
    const d = await as('order');
    expect((await d.raw('GET', '/api/admin/customers/khong-ton-tai')).status).toBe(404);
    expect((await d.raw('GET', '/api/admin/customers/demo-nv01')).status).toBe(404);
  });
});
