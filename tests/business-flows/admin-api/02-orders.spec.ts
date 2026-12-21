// 02 Đơn hàng, tầng A — see cases/admin/02-don-hang.md
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected, staff, type Actor } from '../fixtures/api';
import { sellable } from '../fixtures/aftersales';
import { newCustomer, placeOrder, confirmAndHandoff, deliver, ADDRESS, variantBySku, availableOf, actorId, adminRows, statusQuery, demoCustomer, collect, orderNo, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe, postProbe } from '../fixtures/admin';

// AIRTAG1 for ordinary orders; AP2 is used only by the stock test of this file.
const SKU = 'AIRTAG1-DEMO';
let c: Customer;
let variantId: string;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a02' }); variantId = (await variantBySku(SKU)).v.id; });
test.afterAll(async () => { await c?.actor.dispose(); });
const order = (qty = 1, method: 'cod' | 'banking' = 'cod') => placeOrder(c, [{ variantId, quantity: qty }], { method });
const sumBy = (rows: any[], f: string) => rows.reduce((n, r) => n + Number(r[f]), 0);

test.describe('02 Đơn hàng', () => {
  test('[ADM-02-A-001] ma trận quyền: lệnh đơn hàng và sổ đơn theo vai trò', async ({ as }) => {
    const m = {
      confirm_order: ['owner', 'order'], create_invoice_draft: ['owner', 'order'], shipment_event: ['owner', 'order'],
      // The customer may cancel its own order (W10): with a made-up id it gets 404, not 403.
      // The owner runs a whole order alone, handoff included (D144).
      cancel_order: ['owner', 'order', 'customer'], handoff: ['owner', 'warehouse'],
    };
    for (const [command, allowed] of Object.entries(m)) await expectMatrix(command, as, allowed, commandProbe(command, { status: 'in_transit' }), c.actor);
    await expectMatrix('GET admin/data/orders', as, ['owner', 'order', 'warehouse'], getProbe('/api/admin/data/orders?pageSize=1'), c.actor);
  });

  test('[ADM-02-A-002] D duyệt đơn COD: đơn chuyển "confirmed" và D thành người phụ trách', async ({ as, orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    const d = await as('order');
    expect((await d.command('confirm_order', { orderId })).status).toBe('confirmed');
    const detail = await d.get('/api/orders/' + orderId);
    expect(detail.order.order_status).toBe('confirmed');
    expect(detail.order.responsible_staff_id).toBe(await actorId(d));
    // The confirmed order is in D's list filtered by status.
    const no = detail.order.order_no;
    expect((await adminRows(d, 'orders', no)).map(r => r.order_status)).toEqual(['confirmed']);
  });

  test('[ADM-02-A-003] duyệt lặp: cùng khóa trả lại kết quả cũ, khóa mới bị 409, cùng khóa khác nội dung bị 409', async ({ as, orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    const other = await order(); orders.push(other.orderId);
    const d = await as('order');
    const key = randomUUID();
    const first = await d.command('confirm_order', { orderId }, { key });
    expect(await d.command('confirm_order', { orderId }, { key })).toEqual(first);
    await expectRejected(d.command('confirm_order', { orderId }), 409, 'STATE_CONFLICT');
    await expectRejected(d.command('confirm_order', { orderId: other.orderId }, { key }), 409, 'IDEMPOTENCY_CONFLICT');
    expect((await d.get('/api/orders/' + other.orderId)).order.order_status).toBe('pending');
  });

  test('[ADM-02-A-004] hai nhân viên duyệt cùng lúc: đúng một người thành công, người kia nhận 409', async ({ orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    const d1 = await staff('order'), d2 = await staff('order2');
    try {
      const results = await Promise.all([d1.tryCommand('confirm_order', { orderId }), d2.tryCommand('confirm_order', { orderId })]);
      expect(results.map(r => r.status).sort()).toEqual([200, 409]);
      const winner = results[0].status === 200 ? d1 : d2;
      expect((await d1.get('/api/orders/' + orderId)).order.responsible_staff_id).toBe(await actorId(winner));
    } finally { await d1.dispose(); await d2.dispose(); }
  });

  test('[ADM-02-A-005] đơn chuyển khoản chưa thu đủ không duyệt được', async ({ as, orders }) => {
    const { orderId } = await order(1, 'banking'); orders.push(orderId);
    await expectRejected((await as('order')).command('confirm_order', { orderId }), 409, 'STATE_CONFLICT');
  });

  test('[ADM-02-A-006] K không bàn giao đơn chưa duyệt (409)', async ({ as, orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    await expectRejected((await as('warehouse')).command('handoff', { orderId }), 409, 'STATE_CONFLICT');
  });

  test('[ADM-02-A-007] K bàn giao: phát hành hóa đơn, trừ tồn thực đúng số lượng, giải phóng phần giữ', async ({ as, orders }) => {
    const ap2 = (await variantBySku('AP2-DEMO')).v.id;
    const k = await as('warehouse'), d = await as('order');
    const lots = async () => { const rows = await adminRows(k, 'inventory', 'AP2-DEMO'); return { onHand: sumBy(rows, 'qty_on_hand'), reserved: sumBy(rows, 'qty_reserved') }; };
    const before = await lots(), availBefore = await availableOf(ap2);
    const { orderId } = await placeOrder(c, [{ variantId: ap2, quantity: 2 }]); orders.push(orderId);
    expect(await availableOf(ap2)).toBe(availBefore - 2);
    expect(await lots()).toEqual({ onHand: before.onHand, reserved: before.reserved + 2 });
    await d.command('confirm_order', { orderId });
    const h = await k.command('handoff', { orderId });
    expect(h.invoiceNo).toMatch(/^BZ-HD-\d{8}$/);
    expect(await lots()).toEqual({ onHand: before.onHand - 2, reserved: before.reserved });
    expect(await availableOf(ap2)).toBe(availBefore - 2);
    const detail = await d.get('/api/orders/' + orderId);
    expect(detail.order.order_status).toBe('handed_off');
    const inv = await d.get('/api/invoices/' + h.invoiceId);
    expect(inv.invoice.invoiceNo).toBe(h.invoiceNo);
    expect(inv.invoice.responsibleStaffId).toBe(await actorId(d));
    expect(inv.invoice.issuedByUserId).toBe(await actorId(k));
  });

  test('[ADM-02-A-008] K đọc đơn không thấy tiền: danh sách và chi tiết không có tổng tiền, giá, phương thức', async ({ as, orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    const k = await as('warehouse');
    const no = await orderNo(k, orderId);
    const row = (await adminRows(k, 'orders', no))[0];
    expect(Object.keys(row).sort()).toEqual(['created_at', 'id', 'order_no', 'order_status', 'responsible_staff_id']);
    const list = (await k.get('/api/orders')).orders.find((o: any) => o.id === orderId);
    expect(list).toBeTruthy();
    expect(list).not.toHaveProperty('total_vnd');
    expect(list).not.toHaveProperty('payment_method');
    const detail = await k.get('/api/orders/' + orderId);
    const text = JSON.stringify(detail);
    for (const money of ['total_vnd', 'unit_price_vnd', 'net_amount_vnd', 'cash_planned_vnd', 'payment_method', 'amount_vnd']) expect.soft(text, money).not.toContain(money);
    expect(detail.items.length).toBeGreaterThan(0);
  });

  test('[ADM-02-A-009] bàn giao lặp: cùng khóa trả cùng số hóa đơn và không trừ kho lần hai; khóa mới bị 409', async ({ as, orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    const k = await as('warehouse');
    await (await as('order')).command('confirm_order', { orderId });
    const key = randomUUID();
    const first = await k.command('handoff', { orderId }, { key });
    const again = await k.command('handoff', { orderId }, { key });
    expect(again).toEqual(first);
    await expectRejected(k.command('handoff', { orderId }), 409, 'STATE_CONFLICT');
    const o = await as('owner');
    const found = await o.post('/api/admin/invoices/search', { quickSearch: first.invoiceNo, lifecycle: null });
    expect(found.matchedCount).toBe(1);
  });

  test('[ADM-02-A-010] vận đơn đi đúng thứ tự: không nhảy thẳng sang đã giao, không lùi sau khi giao; K không cập nhật được', async ({ as, orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    const d = await as('order');
    await d.command('confirm_order', { orderId });
    await (await as('warehouse')).command('handoff', { orderId });
    await expectRejected(d.command('shipment_event', { orderId, status: 'delivered' }), 409, 'STATE_CONFLICT');
    await expectRejected((await as('warehouse')).command('shipment_event', { orderId, status: 'in_transit' }), 403);
    await d.command('shipment_event', { orderId, status: 'in_transit' });
    await d.command('shipment_event', { orderId, status: 'delivered' });
    const detail = await d.get('/api/orders/' + orderId);
    expect(detail.order.delivered_at).toBeTruthy();
    expect(detail.order.order_status).toBe('handed_off'); // COD not collected yet
    await expectRejected(d.command('shipment_event', { orderId, status: 'in_transit' }), 409, 'STATE_CONFLICT');
    await expectRejected(d.command('shipment_event', { orderId, status: 'failed' }), 409, 'STATE_CONFLICT');
  });

  test('[ADM-02-A-011] giao thất bại rồi giao lại thành công; thu COD thì đơn hoàn tất', async ({ as, orders }) => {
    const { orderId } = await order(); orders.push(orderId);
    const d = await as('order');
    await d.command('confirm_order', { orderId });
    await (await as('warehouse')).command('handoff', { orderId });
    for (const status of ['in_transit', 'failed', 'in_transit', 'delivered']) await d.command('shipment_event', { orderId, status });
    await collect(d, orderId);
    expect((await d.get('/api/orders/' + orderId)).order.order_status).toBe('completed');
  });

  test('[ADM-02-A-012] hủy: D hủy đơn đã duyệt thì hàng được nhả; đơn đã bàn giao không hủy được', async ({ as }) => {
    const d = await as('order');
    // CABLE60 is used only here, so its stock count is exact.
    const cable = (await variantBySku('CABLE60-DEMO')).v.id;
    const before = await availableOf(cable);
    const a = await placeOrder(c, [{ variantId: cable, quantity: 1 }]);
    await d.command('confirm_order', { orderId: a.orderId });
    expect(await availableOf(cable)).toBe(before - 1);
    const r = await d.command('cancel_order', { orderId: a.orderId });
    expect(r).toEqual({ status: 'cancelled', refundRequired: false });
    expect((await d.get('/api/orders/' + a.orderId)).order.order_status).toBe('cancelled');
    expect(await availableOf(cable)).toBe(before);
    const b = await order();
    await d.command('confirm_order', { orderId: b.orderId });
    await (await as('warehouse')).command('handoff', { orderId: b.orderId });
    await expectRejected(d.command('cancel_order', { orderId: b.orderId }), 409, 'STATE_CONFLICT');
  });

  test('[ADM-02-A-013] hủy đơn đã duyệt có dùng điểm: điểm bị trừ khi duyệt và được trả lại đủ khi hủy', async ({ as }) => {
    const demo = await demoCustomer();
    try {
      const d = await as('order');
      const start = (await demo.actor.get('/api/account')).points;
      const { orderId } = await placeOrder(demo, [{ variantId, quantity: 1 }], { points: 10 });
      const held = await d.get('/api/admin/customers/' + demo.userId);
      expect(held.balances.held_points).toBe(10);
      await d.command('confirm_order', { orderId });
      expect((await demo.actor.get('/api/account')).points).toBe(start - 10);
      await d.command('cancel_order', { orderId });
      expect((await demo.actor.get('/api/account')).points).toBe(start);
      const entries = (await d.get('/api/admin/customers/' + demo.userId)).loyaltyEntries.filter((e: any) => e.order_id === orderId);
      expect(entries.map((e: any) => `${e.kind}:${e.delta}`).sort()).toEqual(['redeem:-10', 'restore:10']);
    } finally { await demo.actor.dispose(); }
  });

  test('[ADM-02-A-014] tìm đơn cũ ngoài 200 đơn mới nhất theo mã; O, D và K đều tìm được', async ({ as }) => {
    for (const role of ['owner', 'order', 'warehouse'] as const) {
      const a = await as(role);
      expect.soft((await a.get('/api/orders')).orders.some((o: any) => o.order_no === 'DEMO-G01'), role + ' recent').toBe(false);
      const rows = (await adminRows(a, 'orders', 'DEMO-G01')).filter(r => r.order_no === 'DEMO-G01');
      expect.soft(rows, role).toHaveLength(1);
    }
  });

  test('[ADM-02-A-016] K bàn giao và D hủy cùng lúc: đúng một bên thắng, trạng thái cuối nhất quán với hóa đơn', async ({ as }) => {
    const d = await as('order');
    const { orderId } = await order();
    await d.command('confirm_order', { orderId });
    const k = await staff('warehouse'), d2 = await staff('order');
    try {
      const [h, x] = await Promise.all([k.tryCommand('handoff', { orderId }), d2.tryCommand('cancel_order', { orderId })]);
      expect([h.status, x.status].sort()).toEqual([200, 409]);
      const status = (await d.get('/api/orders/' + orderId)).order.order_status;
      const invoices = await d.post('/api/admin/invoices/search', { filter: { kind: 'rule', field: 'customerId', op: '=', value: c.userId }, pageSize: 100 });
      const issued = invoices.items.some((i: any) => i.orderId === orderId);
      if (h.status === 200) expect([status, issued]).toEqual(['handed_off', true]);
      else expect([status, issued]).toEqual(['cancelled', false]);
    } finally { await k.dispose(); await d2.dispose(); }
  });

  test('[ADM-02-A-015] đơn đã hết hạn không duyệt được', async ({ as }) => {
    const d = await as('order');
    const expired = await adminRows(d, 'orders', statusQuery('expired'), 5);
    expect(expired.length).toBeGreaterThan(0);
    await expectRejected(d.command('confirm_order', { orderId: expired[0].id }), 409, 'STATE_CONFLICT');
  });

  // ── Orders an employee places for a customer (D157) ──
  let phones = 0;
  const phone = () => '09' + String(Date.now() + ++phones).slice(-8);
  const forCustomer = async (d: Actor, customerId: string, o: { quantity?: number; method?: string; promotionCode?: string } = {}) => {
    const items = [{ variantId, quantity: o.quantity ?? 1, care: false }], promotionCode = o.promotionCode ?? '';
    const q = await d.post('/api/admin/quote', { customerId, items, points: 0, creditVnd: '0', promotionCode });
    return { quote: q, input: { customerId, items, points: 0, creditVnd: '0', promotionCode, quoteHash: q.quoteHash, address: ADDRESS, method: o.method ?? 'cod', saveAddress: false } };
  };

  test('[ADM-02-A-017] ma trận quyền đặt đơn giúp: chỉ O và D tính giá, thêm khách, đặt đơn', async ({ as }) => {
    for (const command of ['place_order_for_customer', 'create_customer']) await expectMatrix(command, as, ['owner', 'order'], commandProbe(command), c.actor);
    await expectMatrix('POST admin/quote', as, ['owner', 'order'], postProbe('/api/admin/quote', { customerId: c.userId, items: [{ variantId, quantity: 1, care: false }], points: 0, creditVnd: '0', promotionCode: '' }), c.actor);
  });

  test('[ADM-02-A-018] thêm khách tại quầy: chỉ cần tên và số điện thoại; trùng số (viết kiểu +84) thì báo tên khách cũ; địa chỉ email nội bộ không lộ ra', async ({ as }) => {
    const d = await as('order'), number = phone();
    const made = await d.command('create_customer', { name: 'Khách Quầy E2E', phone: number, email: '' });
    expect(made).toMatchObject({ customerId: expect.any(String), name: 'Khách Quầy E2E', phone: number, email: '' });
    const [row] = (await adminRows(d, 'customers', number, 10)).filter(r => r.id === made.customerId);
    expect(row).toMatchObject({ display_name: 'Khách Quầy E2E', phone: number, email: '', order_count: 0 });
    expect(JSON.stringify([row, await d.get('/api/admin/customers/' + made.customerId)])).not.toContain('khach.botzone.local');
    d.lang = 'vi'; // the English message is general; the counter reads the Vietnamese one
    const again = await expectRejected(d.command('create_customer', { name: 'Người Khác', phone: '+84 ' + number.slice(1, 4) + ' ' + number.slice(4), email: '' }), 409, 'CUSTOMER_EXISTS');
    expect(again.error.message).toContain('Khách Quầy E2E');
    for (const bad of [{ name: 'A', phone: phone() }, { name: 'Thiếu Số', phone: '12345' }, { name: 'Email Sai', phone: phone(), email: 'khong-phai-email' }]) await expectRejected(d.command('create_customer', { email: '', ...bad }), 400, 'VALIDATION_ERROR');
    await expectRejected(d.command('create_customer', { name: 'Trùng Email', phone: phone(), email: c.email.toUpperCase() }), 409, 'EMAIL_IN_USE');
  });

  test('[ADM-02-A-019] D đặt giúp: đơn thuộc khách, ghi ai đặt, giữ hàng 24 giờ, giỏ của khách còn nguyên, khách thấy đơn và thông báo; gửi lại cùng khóa không tạo đơn thứ hai', async ({ as, orders }) => {
    const d = await as('order');
    await c.actor.command('save_cart', { items: [{ variantId, quantity: 2, care: false }], promotionCode: '' });
    const before = await availableOf(variantId);
    const { quote: q, input } = await forCustomer(d, c.userId, { quantity: 2, method: 'banking' });
    const key = randomUUID();
    const placed = await d.command('place_order_for_customer', input, { key }); orders.push(placed.orderId);
    expect(await d.command('place_order_for_customer', input, { key })).toEqual(placed);
    const detail = await d.get('/api/orders/' + placed.orderId);
    expect(detail.order).toMatchObject({ customer_id: c.userId, order_status: 'pending', payment_method: 'banking', total_vnd: q.totalVnd });
    expect(detail.placedBy).toBeTruthy();
    const hours = (Date.parse(detail.order.expires_at) - Date.now()) / 3600_000;
    expect(hours).toBeGreaterThan(23.9); expect(hours).toBeLessThanOrEqual(24.01);
    expect(await availableOf(variantId)).toBeLessThanOrEqual(before - 2);
    expect((await c.actor.get('/api/cart')).items).toEqual([expect.objectContaining({ variantId, quantity: 2 })]);
    expect((await c.actor.get('/api/orders')).orders.map((x: any) => x.id)).toContain(placed.orderId);
    await c.actor.command('save_cart', { items: [], promotionCode: '' });
  });

  test('[ADM-02-A-020] đặt giúp cho khách không email rồi chạy hết: duyệt, bàn giao, giao, thu COD; hóa đơn không in địa chỉ nội bộ', async ({ as }) => {
    const d = await as('order');
    const made = await d.command('create_customer', { name: 'Khách Không Mail', phone: phone(), email: '' });
    const { input } = await forCustomer(d, made.customerId);
    const { orderId } = await d.command('place_order_for_customer', input);
    const { invoiceId } = await confirmAndHandoff(orderId);
    await deliver(orderId);
    expect((await d.get('/api/orders/' + orderId)).order.order_status).toBe('completed');
    expect(JSON.stringify(await d.get('/api/invoices/' + invoiceId))).not.toContain('khach.botzone.local');
  });

  test('[ADM-02-A-021] đặt giúp bị từ chối: MoMo/Visa, giá đã đổi, khách không tồn tại, tài khoản nhân viên, địa chỉ thiếu, vượt tồn', async ({ as }) => {
    const d = await as('order');
    const { input } = await forCustomer(d, c.userId);
    const place = (more: Record<string, unknown>) => d.command('place_order_for_customer', { ...input, ...more });
    for (const method of ['momo', 'visa']) await expectRejected(place({ method }), 400, 'VALIDATION_ERROR');
    await expectRejected(place({ quoteHash: '0'.repeat(64) }), 409, 'QUOTE_CHANGED');
    await expectRejected(place({ customerId: randomUUID() }), 404, 'NOT_FOUND');
    await expectRejected(place({ customerId: await actorId(d) }), 404, 'NOT_FOUND');
    await expectRejected(place({ address: { ...ADDRESS, ward: '' } }), 400, 'VALIDATION_ERROR');
    const scarce = await sellable({ label: 'Hiếm 02', quantity: 1 });
    await expectRejected(d.post('/api/admin/quote', { customerId: c.userId, items: [{ variantId: scarce.variantId, quantity: 2, care: false }], points: 0, creditVnd: '0', promotionCode: '' }), 409, 'STOCK_CONFLICT');
  });
});
