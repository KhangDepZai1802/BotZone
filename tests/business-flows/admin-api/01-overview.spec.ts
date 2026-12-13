// 01 Tổng quan, tầng A — see cases/admin/01-tong-quan.md
import { test, expect } from '../fixtures/test';
import { newActor } from '../fixtures/api';
import { newCustomer, adminRows, statusQuery } from '../fixtures/data';
import { expectMatrix, getProbe } from '../fixtures/admin';

const total = (rows: any[]) => rows.reduce((n, r) => n + r.count, 0);

test.describe('01 Tổng quan', () => {
  test('[ADM-01-A-001] ma trận quyền: bốn vai trò nhân viên đọc được, khách bị chặn, chưa đăng nhập bị 401', async ({ as }) => {
    const c = await newCustomer({ tag: 'a01' });
    try {
      await expectMatrix('overview', as, ['owner', 'order', 'warehouse', 'content'], getProbe('/api/admin/overview'), c.actor);
    } finally { await c.actor.dispose(); }
    const anon = await newActor();
    try { expect((await anon.raw('GET', '/api/admin/overview')).status).toBe(401); } finally { await anon.dispose(); }
  });

  test('[ADM-01-A-002] mỗi vai trò chỉ nhận khối của mình: O ba khối, D đơn, K tồn thấp, C nháp nội dung', async ({ as }) => {
    const expected: Record<string, string[]> = { owner: ['orders', 'lowStock', 'drafts'], order: ['orders'], warehouse: ['lowStock'], content: ['drafts'] };
    for (const [role, blocks] of Object.entries(expected)) {
      const ov = await (await as(role as any)).get('/api/admin/overview');
      const got = ['orders', 'lowStock', 'drafts'].filter(k => k in ov);
      expect.soft(got, role).toEqual(blocks);
    }
  });

  test('[ADM-01-A-003] số đơn theo trạng thái của O và D khớp sổ đơn lọc đúng trạng thái đó', async ({ as }) => {
    for (const role of ['owner', 'order'] as const) {
      const a = await as(role);
      // Other specs write orders in parallel: retry until two consecutive reads agree.
      await expect.poll(async () => {
        const ov = await a.get('/api/admin/overview');
        const all = await a.get('/api/admin/data/orders?pageSize=1');
        const diffs: string[] = [];
        if (total(ov.orders) !== all.totalCount) diffs.push(`sum ${total(ov.orders)} ≠ ${all.totalCount}`);
        for (const row of ov.orders) {
          const list = await a.get(`/api/admin/data/orders?pageSize=1&q=${encodeURIComponent(statusQuery(row.order_status))}`);
          if (list.totalCount !== row.count) diffs.push(`${row.order_status} ${row.count} ≠ ${list.totalCount}`);
        }
        return diffs;
      }, { timeout: 30_000, message: role }).toEqual([]);
    }
  });

  test('[ADM-01-A-004] tồn thấp của K: chỉ SKU còn dưới 5, xếp từ ít đến nhiều, khớp số khả dụng trên catalogue', async ({ as }) => {
    const k = await as('warehouse');
    const ov = await k.get('/api/admin/overview');
    expect(ov.lowStock.length).toBeGreaterThan(0);
    const avail = ov.lowStock.map((r: any) => Number(r.available));
    expect(avail.every((n: number) => n < 5)).toBe(true);
    expect(avail).toEqual([...avail].sort((a, b) => a - b));
    const catalogue = await adminRows(k, 'catalogue');
    for (const row of ov.lowStock) {
      const v = catalogue.find((c: any) => c.variant_id === row.id);
      expect.soft(Number(v?.available), row.sku).toBe(Number(row.available));
    }
    // Every SKU under 5 in the catalogue list is on the board.
    const under = catalogue.filter((c: any) => Number(c.available) < 5).map((c: any) => c.variant_id).sort();
    expect([...new Set(under)]).toEqual(ov.lowStock.map((r: any) => r.id).sort());
  });
});
