// 12 Ưu đãi, tầng A — see cases/admin/12-uu-dai.md
// Every test makes its own codes (newPromotion) and sells its own product, so use counts and discounts are exact.
import { randomUUID } from 'node:crypto';
import { test, expect } from '../fixtures/test';
import { expectRejected, staff, type Actor } from '../fixtures/api';
import { newCustomer, newPromotion, freshCatalogue, quote, placeOrder, adminRows, type Customer } from '../fixtures/data';
import { expectMatrix, commandProbe, getProbe } from '../fixtures/admin';
import { sellable } from '../fixtures/aftersales';
import { tag } from '../fixtures/goods';

let c: Customer;
test.beforeAll(async () => { c = await newCustomer({ tag: 'a12' }); });
test.afterAll(async () => { await c?.actor.dispose(); });

async function promoRow(a: Actor, code: string) {
  const rows = (await adminRows(a, 'promotions', code, 100)).filter(r => r.code_normalized === code);
  expect(rows, 'promotion ' + code).toHaveLength(1);
  return rows[0];
}
const code = () => 'E2E' + randomUUID().replace(/-/g, '').slice(0, 10).toUpperCase();
const window = () => ({ startsAt: new Date(Date.now() - 3600_000).toISOString(), endsAt: new Date(Date.now() + 7 * 86400_000).toISOString() });
async function customers(n: number, tagName: string) { return Promise.all(Array.from({ length: n }, (_, i) => newCustomer({ tag: tagName + i }))); }

test.describe('12 Ưu đãi', () => {
  test('[ADM-12-A-001] ma trận quyền: chỉ O tạo ưu đãi; O/D/C đọc, K không đọc', async ({ as }) => {
    await expectMatrix('create_promotion', as, ['owner'], commandProbe('create_promotion'), c.actor);
    await expectMatrix('GET admin/data/promotions', as, ['owner', 'order', 'content'], getProbe('/api/admin/data/promotions?pageSize=1'), c.actor);
  });

  test('[ADM-12-A-002] O tạo mã (gõ chữ thường, có khoảng trắng): lưu chữ hoa, phiên bản 1 đủ điều kiện; D và C đọc được giá trị và thời hạn', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Ưu đãi 12' });
    const want = code();
    const r = await o.command('create_promotion', { code: '  ' + want.toLowerCase() + ' ', name: '  Ưu đãi phụ kiện mới  ', discountType: 'fixed', value: '100000', minPurchaseVnd: '500000', maxDiscountVnd: null,
      ...window(), allProducts: false, targets: [{ productId: p.productId }], maxUses: 5, maxUsesPerCustomer: 1, active: true, reason: 'Ưu đãi thử cho phụ kiện mới.' });
    expect(r).toMatchObject({ version: 1, promotionId: expect.any(String), versionId: expect.any(String) });
    for (const role of ['owner', 'order', 'content'] as const) {
      const row = await promoRow(await as(role), want);
      expect(row).toMatchObject({ name: 'Ưu đãi phụ kiện mới', active: true, max_uses: 5, max_uses_per_customer: 1, used_count: 0, held_count: 0, version_count: 1 });
      expect(row.versions).toHaveLength(1);
      expect(row.versions[0]).toMatchObject({ version_no: 1, discount_type: 'fixed', value: '100000', min_purchase_vnd: '500000', max_discount_vnd: null, all_products: false, reason: 'Ưu đãi thử cho phụ kiện mới.' });
      expect(row.versions[0].targets).toEqual([{ kind: 'product', id: p.productId, name: p.nameVi, excluded: false }]);
      expect(row.versions[0].created_by).toBeTruthy();
    }
  });

  test('[ADM-12-A-003] dữ liệu sai bị 400 và không ghi gì: mã 1 ký tự, % trên 100, giá trị 0, kết thúc trước bắt đầu, phạm vi không nhất quán, đích hai loại', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Sai 12' });
    const base = (more: Record<string, unknown>) => ({ code: code(), discountType: 'fixed', value: '50000', minPurchaseVnd: '0', maxDiscountVnd: null, ...window(), allProducts: true, targets: [], maxUses: 0, maxUsesPerCustomer: 0, active: true, ...more });
    const bad = [
      base({ code: 'A' }),
      base({ discountType: 'percentage', value: '101' }),
      base({ value: '0' }),
      base({ startsAt: new Date(Date.now() + 86400_000).toISOString(), endsAt: new Date().toISOString() }),
      base({ allProducts: false, targets: [] }),
      base({ allProducts: true, targets: [{ productId: p.productId }] }),
      base({ allProducts: false, targets: [{ productId: p.productId, variantId: p.variantId }] }),
      base({ name: 'x'.repeat(121) }),
      base({ allProducts: false, targets: [{ productId: p.productId, excluded: true }] }),
      base({ allProducts: false, targets: [{ productId: p.productId }, { productId: p.productId, excluded: true }] }),
    ];
    for (const input of bad) {
      await expectRejected(o.command('create_promotion', input), 400, 'VALIDATION_ERROR');
      expect((await adminRows(o, 'promotions', String(input.code).toUpperCase())).filter(r => r.code_normalized === String(input.code).toUpperCase()), 'nothing written for ' + input.code).toEqual([]);
    }
  });

  test('[ADM-12-A-004] áp dụng khi tính giá: chưa đạt tối thiểu thì 409; giảm cố định chia theo dòng; giảm % bị chặn trần', async () => {
    const p = await sellable({ label: 'Giá 12' });
    const line = (quantity: number) => [{ variantId: p.variantId, quantity }];
    const fixed = await newPromotion({ value: '100000', minPurchaseVnd: '1500000', targets: [{ productId: p.productId }] });
    await expectRejected(quote(c, line(1), { promotionCode: fixed.code }), 409, 'PROMO_INVALID');
    const two = await quote(c, line(2), { promotionCode: fixed.code });
    // 1.880.000 after the discount is under the free-shipping line, so 30.000 shipping is added (subtotal counts it too).
    expect([two.items[0].grossVnd, two.discountVnd, two.items[0].voucherVnd, two.shippingVnd, two.totalVnd]).toEqual(['1980000', '100000', '100000', '30000', '1910000']);
    const percent = await newPromotion({ discountType: 'percentage', value: '10', maxDiscountVnd: '150000', targets: [{ variantId: p.variantId }] });
    expect((await quote(c, line(2), { promotionCode: percent.code })).discountVnd).toBe('150000');
    expect((await quote(c, line(1), { promotionCode: percent.code })).discountVnd).toBe('99000');
  });

  test('[ADM-12-A-005] phạm vi: mã cho sản phẩm A không dùng được cho giỏ chỉ có B; giỏ A + B chỉ giảm dòng A', async () => {
    const a = await sellable({ label: 'Phạm vi A 12' }), b = await sellable({ label: 'Phạm vi B 12', priceVnd: '500000' });
    const promo = await newPromotion({ discountType: 'percentage', value: '20', targets: [{ productId: a.productId }] });
    await expectRejected(quote(c, [{ variantId: b.variantId, quantity: 1 }], { promotionCode: promo.code }), 409, 'PROMO_INVALID');
    const q = await quote(c, [{ variantId: a.variantId, quantity: 1 }, { variantId: b.variantId, quantity: 1 }], { promotionCode: promo.code });
    const by = (id: string) => q.items.find((i: any) => i.variantId === id);
    expect([by(a.variantId).voucherVnd, by(b.variantId).voucherVnd, q.discountVnd]).toEqual(['198000', '0', '198000']);
  });

  test('[ADM-12-A-006] mã đang tắt, chưa tới ngày, đã qua ngày đều không dùng được', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Hiệu lực 12' });
    const off = code();
    await o.command('create_promotion', { code: off, discountType: 'fixed', value: '50000', minPurchaseVnd: '0', maxDiscountVnd: null, ...window(), allProducts: true, targets: [], maxUses: 0, maxUsesPerCustomer: 0, active: false });
    const later = await newPromotion({ value: '50000', startsInHours: 2 });
    const past = await newPromotion({ value: '50000', startsInHours: -72, days: 2 });
    for (const promotionCode of [off, later.code, past.code]) await expectRejected(quote(c, [{ variantId: p.variantId, quantity: 1 }], { promotionCode }), 409, 'PROMO_INVALID');
    expect((await promoRow(o, off)).active).toBe(false);
  });

  test('[ADM-12-A-007] lập phiên bản 2 cùng mã: danh sách có hai phiên bản, mới ở trên; giá tính theo bản mới; đơn đã đặt giữ mức giảm cũ', async ({ as, orders }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Phiên bản 12' });
    const v1 = await newPromotion({ value: '50000', targets: [{ productId: p.productId }] });
    const { orderId } = await placeOrder(c, [{ variantId: p.variantId, quantity: 1 }], { promotionCode: v1.code }); orders.push(orderId);
    const v2 = await o.command('create_promotion', { code: v1.code, discountType: 'fixed', value: '80000', minPurchaseVnd: '0', maxDiscountVnd: null, ...window(), allProducts: false, targets: [{ productId: p.productId }], maxUses: 0, maxUsesPerCustomer: 0, active: true });
    expect(v2).toMatchObject({ promotionId: v1.promotionId, version: 2 });
    const row = await promoRow(await as('order'), v1.code);
    expect(row.version_count).toBe(2);
    expect(row.versions.map((v: any) => [v.version_no, v.value])).toEqual([[2, '80000'], [1, '50000']]);
    expect((await quote(c, [{ variantId: p.variantId, quantity: 1 }], { promotionCode: v1.code })).discountVnd).toBe('80000');
    const placed = await c.actor.get('/api/orders/' + orderId);
    expect(placed.items.reduce((n: bigint, i: any) => n + BigInt(i.voucher_discount_vnd), 0n)).toBe(50_000n);
  });

  test('[ADM-12-A-008] giới hạn 1 lượt toàn chương trình: đơn chờ giữ lượt; hủy đơn trả lượt; xác nhận đơn thì lượt đã dùng', async ({ as }) => {
    const o = await as('owner'), d = await as('order');
    const p = await sellable({ label: 'Lượt 12' });
    const promo = await newPromotion({ value: '50000', maxUses: 1 });
    const [a, b] = await customers(2, 'a12l');
    try {
      const line = [{ variantId: p.variantId, quantity: 1 }];
      const first = await placeOrder(a, line, { promotionCode: promo.code });
      expect(await promoRow(o, promo.code)).toMatchObject({ held_count: 1, used_count: 0 });
      await expectRejected(quote(b, line, { promotionCode: promo.code }), 409, 'PROMO_LIMIT');
      await d.command('cancel_order', { orderId: first.orderId });
      expect(await promoRow(o, promo.code)).toMatchObject({ held_count: 0, used_count: 0 });
      const second = await placeOrder(b, line, { promotionCode: promo.code });
      await d.command('confirm_order', { orderId: second.orderId });
      expect(await promoRow(o, promo.code)).toMatchObject({ held_count: 0, used_count: 1 });
      await expectRejected(quote(a, line, { promotionCode: promo.code }), 409, 'PROMO_LIMIT');
      await d.command('cancel_order', { orderId: second.orderId });
    } finally { await a.actor.dispose(); await b.actor.dispose(); }
  });

  test('[ADM-12-A-009] giới hạn 1 lượt mỗi khách: khách đã dùng bị 409, khách khác vẫn dùng được', async ({ as, orders }) => {
    const p = await sellable({ label: 'Mỗi khách 12' });
    const promo = await newPromotion({ value: '50000', maxUsesPerCustomer: 1 });
    const [a, b] = await customers(2, 'a12k');
    try {
      const line = [{ variantId: p.variantId, quantity: 1 }];
      orders.push((await placeOrder(a, line, { promotionCode: promo.code })).orderId);
      await expectRejected(quote(a, line, { promotionCode: promo.code }), 409, 'PROMO_LIMIT');
      expect((await quote(b, line, { promotionCode: promo.code })).discountVnd).toBe('50000');
      void as;
    } finally { await a.actor.dispose(); await b.actor.dispose(); }
  });

  test('[ADM-12-A-010] hai khách đặt cùng lúc với mã còn 1 lượt: đúng một đơn được, đơn kia 409 PROMO_LIMIT', async ({ as, orders }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Đồng thời 12' });
    const promo = await newPromotion({ value: '50000', maxUses: 1 });
    const [a, b] = await customers(2, 'a12d');
    try {
      const line = [{ variantId: p.variantId, quantity: 1, care: false }];
      const send = async (x: Customer) => {
        const q = await quote(x, line, { promotionCode: promo.code });
        return x.actor.tryCommand('place_order', { items: line, points: 0, creditVnd: '0', promotionCode: promo.code, quoteHash: q.quoteHash, address: (await import('../fixtures/data')).ADDRESS, method: 'cod', saveAddress: false });
      };
      const r = await Promise.all([send(a), send(b)]);
      expect(r.map(x => x.status).sort()).toEqual([200, 409]);
      expect(r.find(x => x.status === 409)!.body.error.code).toBe('PROMO_LIMIT');
      for (const x of r) if (x.status === 200) orders.push(x.body.orderId);
      expect((await promoRow(o, promo.code)).held_count).toBe(1);
    } finally { await a.actor.dispose(); await b.actor.dispose(); }
  });

  test('[ADM-12-A-011] khách gõ mã chữ thường kèm khoảng trắng khi thanh toán vẫn được áp dụng', async () => {
    const p = await sellable({ label: 'Chữ thường 12' });
    const promo = await newPromotion({ value: '70000' });
    expect((await quote(c, [{ variantId: p.variantId, quantity: 1 }], { promotionCode: '  ' + promo.code.toLowerCase() + ' ' })).discountVnd).toBe('70000');
  });

  test('[ADM-12-A-012] tên chương trình: lưu trong database, D và C đọc được; bản mới không gửi tên thì giữ tên cũ, gửi tên mới thì đổi', async ({ as }) => {
    const o = await as('owner');
    const promo = await newPromotion({ value: '60000', name: 'Tết giảm 60.000 ₫' });
    for (const role of ['owner', 'order', 'content'] as const) expect((await promoRow(await as(role), promo.code)).name).toBe('Tết giảm 60.000 ₫');
    const again = (name?: string) => o.command('create_promotion', { code: promo.code, ...(name === undefined ? {} : { name }), discountType: 'fixed', value: '60000', minPurchaseVnd: '0', maxDiscountVnd: null, ...window(), allProducts: true, targets: [], maxUses: 0, maxUsesPerCustomer: 0, active: true });
    await again();
    expect(await promoRow(o, promo.code)).toMatchObject({ name: 'Tết giảm 60.000 ₫', version_count: 2 });
    await again('Tết giảm sâu');
    expect(await promoRow(o, promo.code)).toMatchObject({ name: 'Tết giảm sâu', version_count: 3 });
  });

  test('[ADM-12-A-013] áp cho một dòng sản phẩm: sản phẩm thuộc dòng được giảm, sản phẩm dòng khác không', async ({ as }) => {
    const o = await as('owner'), t = tag();
    const line = await o.command('save_category', { code: 'E2EL' + t, slug: 'e2e-line-' + t.toLowerCase(), nameVi: 'Dòng E2E ' + t, nameEn: 'E2E line ' + t, active: false });
    const inLine = await sellable({ label: 'Trong dòng 12', category: line.id }), other = await sellable({ label: 'Ngoài dòng 12', priceVnd: '500000' });
    const promo = await newPromotion({ discountType: 'percentage', value: '10', targets: [{ categoryId: line.id }] });
    expect((await promoRow(o, promo.code)).versions[0].targets).toEqual([{ kind: 'category', id: line.id, name: 'Dòng E2E ' + t, excluded: false }]);
    await expectRejected(quote(c, [{ variantId: other.variantId, quantity: 1 }], { promotionCode: promo.code }), 409, 'PROMO_INVALID');
    const q = await quote(c, [{ variantId: inLine.variantId, quantity: 1 }, { variantId: other.variantId, quantity: 1 }], { promotionCode: promo.code });
    const by = (id: string) => q.items.find((i: any) => i.variantId === id);
    expect([by(inLine.variantId).voucherVnd, by(other.variantId).voucherVnd, q.discountVnd]).toEqual(['99000', '0', '99000']);
  });

  test('[ADM-12-A-014] mọi sản phẩm trừ một mẫu: mẫu bị loại trừ không được giảm; giỏ chỉ có mẫu đó thì 409', async ({ as }) => {
    const a = await sellable({ label: 'Được giảm 12' }), b = await sellable({ label: 'Bị trừ 12', priceVnd: '500000' });
    const promo = await newPromotion({ discountType: 'percentage', value: '20', allProducts: true, targets: [{ productId: b.productId, excluded: true }] });
    const row = await promoRow(await as('order'), promo.code);
    expect(row.versions[0]).toMatchObject({ all_products: true, targets: [{ kind: 'product', id: b.productId, name: b.nameVi, excluded: true }] });
    await expectRejected(quote(c, [{ variantId: b.variantId, quantity: 1 }], { promotionCode: promo.code }), 409, 'PROMO_INVALID');
    const q = await quote(c, [{ variantId: a.variantId, quantity: 1 }, { variantId: b.variantId, quantity: 1 }], { promotionCode: promo.code });
    const by = (id: string) => q.items.find((i: any) => i.variantId === id);
    expect([by(a.variantId).voucherVnd, by(b.variantId).voucherVnd, q.discountVnd]).toEqual(['198000', '0', '198000']);
  });

  test('[ADM-12-A-015] áp cho hai mẫu nhưng trừ một phiên bản: chỉ phiên bản bị trừ không giảm; danh sách đọc trả mục áp dụng trước, mục loại trừ sau', async ({ as }) => {
    const a = await sellable({ label: 'Mẫu A 12' }), b = await sellable({ label: 'Mẫu B 12', priceVnd: '500000' });
    const promo = await newPromotion({ value: '50000', targets: [{ variantId: b.variantId, excluded: true }, { productId: a.productId }, { productId: b.productId }] });
    const targets = (await promoRow(await as('owner'), promo.code)).versions[0].targets;
    expect(targets.map((x: any) => [x.kind, x.excluded])).toEqual([['product', false], ['product', false], ['variant', true]]);
    expect((await quote(c, [{ variantId: a.variantId, quantity: 1 }], { promotionCode: promo.code })).discountVnd).toBe('50000');
    await expectRejected(quote(c, [{ variantId: b.variantId, quantity: 1 }], { promotionCode: promo.code }), 409, 'PROMO_INVALID');
  });

  // ── Three kinds (D156). An order promotion reaches every customer, so these start at 900 million: no other spec sells that much. ──
  const line = (v: { variantId: string }, quantity = 1, care = false) => [{ variantId: v.variantId, quantity, care }];
  const kinds = (q: any) => q.promotions.map((x: any) => [x.kind, x.code, x.discountVnd]);

  test('[ADM-12-A-016] theo sản phẩm: catalogue trả giá đã giảm; mỗi chiếc giảm một mức; hai chương trình thì lấy mức giảm nhiều hơn; mã nội bộ không dùng làm voucher', async () => {
    const p = await sellable({ label: 'Theo SP 12', priceVnd: '1000000' }), other = await sellable({ label: 'Ngoài SP 12', priceVnd: '1000000' });
    const ten = await newPromotion({ kind: 'product', name: 'Giảm 10%', discountType: 'percentage', value: '10', maxDiscountVnd: '80000', targets: [{ productId: p.productId }] });
    const q = await quote(c, [...line(p, 2), ...line(other)]);
    expect(kinds(q)).toEqual([['product', ten.code, '160000']]);
    const by = (id: string) => q.items.find((i: any) => i.variantId === id);
    expect([by(p.variantId).saleVnd, by(p.variantId).voucherVnd, by(other.variantId).saleVnd]).toEqual(['160000', '0', '0']);
    const best = await newPromotion({ kind: 'product', name: 'Giảm thẳng', value: '150000', targets: [{ variantId: p.variantId }] });
    expect(kinds(await quote(c, line(p, 2)))).toEqual([['product', best.code, '300000']]);
    const shown = (await freshCatalogue('en')).products.flatMap((x: any) => x.variants).find((v: any) => v.id === p.variantId);
    expect(shown).toMatchObject({ priceVnd: '1000000', salePriceVnd: '850000', saleName: 'Giảm thẳng' });
    await expectRejected(quote(c, line(p), { promotionCode: best.code }), 409, 'PROMO_INVALID');
  });

  test('[ADM-12-A-017] theo hóa đơn: đúng mức cao nhất đạt được, Care không tính vào mức, báo còn thiếu bao nhiêu để lên mức sau', async () => {
    const p = await sellable({ label: 'Theo HĐ 12', priceVnd: '300000000', careFeeVnd: '500000', months: 12, quantity: 5 });
    const promo = await newPromotion({ kind: 'order', name: 'Mua nhiều giảm sâu', value: '1000000', minPurchaseVnd: '900000000', tiers: [{ minPurchaseVnd: '1200000000', value: '5000000' }] });
    const two = await quote(c, line(p, 2, true));
    expect([two.promotions, two.nextOrderDiscount.shortfallVnd, two.nextOrderDiscount.discountVnd]).toEqual([[], '300000000', '1000000']);
    const three = await quote(c, line(p, 3));
    expect([kinds(three), three.nextOrderDiscount.shortfallVnd]).toEqual([[['order', promo.code, '1000000']], '300000000']);
    const four = await quote(c, line(p, 4));
    expect([kinds(four), four.nextOrderDiscount, four.totalVnd]).toEqual([[['order', promo.code, '5000000']], null, '1195000000']);
  });

  test('[ADM-12-A-018] đủ ba loại trong một đơn: sản phẩm → hóa đơn → voucher; giữ một lượt mỗi chương trình, hủy đơn trả đủ; nhân viên đọc được từng khoản', async ({ as }) => {
    const o = await as('owner'), d = await as('order');
    const p = await sellable({ label: 'Ba loại 12', priceVnd: '320000000', quantity: 3 });
    const product = await newPromotion({ kind: 'product', name: 'Giá tốt', value: '20000000', targets: [{ productId: p.productId }] });
    // Below the other order promotion's first step, so only this one can apply: 3 × 300 million = 900 million.
    const order = await newPromotion({ kind: 'order', name: 'Hóa đơn lớn', discountType: 'percentage', value: '10', maxDiscountVnd: '60000000', minPurchaseVnd: '900000000' });
    const voucher = await newPromotion({ value: '10', discountType: 'percentage', maxDiscountVnd: null, targets: [{ productId: p.productId }] });
    const placed = await placeOrder(c, line(p, 3), { promotionCode: voucher.code });
    expect(kinds(placed.quote)).toEqual([['product', product.code, '60000000'], ['order', order.code, '60000000'], ['voucher', voucher.code, '90000000']]);
    expect([placed.quote.discountVnd, placed.quote.totalVnd]).toEqual(['210000000', '750000000']);
    const detail = await d.get('/api/orders/' + placed.orderId);
    expect(detail.promotions.map((x: any) => [x.kind, x.code, String(x.amount_vnd)])).toEqual(kinds(placed.quote));
    expect(detail.items.filter((i: any) => i.line_type === 'product').map((i: any) => String(i.voucher_discount_vnd))).toEqual(['210000000']);
    for (const x of [product, order, voucher]) expect(await promoRow(o, x.code)).toMatchObject({ held_count: 1, used_count: 0 });
    await d.command('cancel_order', { orderId: placed.orderId });
    for (const x of [product, order, voucher]) expect(await promoRow(o, x.code)).toMatchObject({ held_count: 0, used_count: 0 });
  });

  test('[ADM-12-A-019] dữ liệu sai theo loại bị 400; một mã không đổi loại (409)', async ({ as }) => {
    const o = await as('owner');
    const p = await sellable({ label: 'Sai loại 12' });
    const base = (more: Record<string, unknown>) => ({ code: code(), name: 'Chương trình thử', discountType: 'fixed', value: '50000', minPurchaseVnd: '0', maxDiscountVnd: null, ...window(), allProducts: true, targets: [], maxUses: 0, maxUsesPerCustomer: 0, active: true, ...more });
    const picked = { allProducts: false, targets: [{ productId: p.productId }] };
    const tier = (minPurchaseVnd: string, value: string) => ({ minPurchaseVnd, value, maxDiscountVnd: null });
    const bad = [
      base({ kind: 'combo' }),
      base({ kind: 'product' }), // must pick goods
      base({ kind: 'product', ...picked, minPurchaseVnd: '100000' }),
      base({ kind: 'product', ...picked, maxUsesPerCustomer: 1 }),
      base({ kind: 'product', ...picked, name: '' }), // customers see the name instead of a code
      base({ kind: 'order' }), // no bill size
      base({ kind: 'order', minPurchaseVnd: '900000000', ...picked }),
      base({ kind: 'order', minPurchaseVnd: '900000000', tiers: [tier('900000000', '60000')] }),
      base({ kind: 'order', minPurchaseVnd: '900000000', tiers: [tier('950000000', '50000')] }),
      base({ kind: 'order', minPurchaseVnd: '900000000', newCustomersOnly: true }),
      base({ kind: 'voucher', tiers: [tier('900000000', '60000')] }),
    ];
    for (const input of bad) await expectRejected(o.command('create_promotion', input), 400, 'VALIDATION_ERROR');
    const saved = await newPromotion({ kind: 'product', name: 'Giữ loại', value: '10000', targets: [{ productId: p.productId }] });
    await expectRejected(o.command('create_promotion', base({ code: saved.code, kind: 'voucher' })), 409, 'STATE_CONFLICT');
    // A new version that does not name the kind keeps it.
    expect(await o.command('create_promotion', { ...base({ code: saved.code, ...picked }), name: '' })).toMatchObject({ version: 2, kind: 'product' });
  });

  test('[ADM-12-A-020] chương trình sản phẩm giới hạn 1 đơn: đơn đầu giữ lượt thì giá trở lại như cũ cho người sau', async ({ orders }) => {
    const p = await sellable({ label: 'Một lượt 12', priceVnd: '1000000' });
    await newPromotion({ kind: 'product', name: 'Một đơn duy nhất', value: '100000', maxUses: 1, targets: [{ productId: p.productId }] });
    const first = await placeOrder(c, line(p, 2)); orders.push(first.orderId);
    expect(first.quote.discountVnd).toBe('200000');
    expect((await quote(c, line(p))).discountVnd).toBe('0');
    const shown = (await freshCatalogue('en')).products.flatMap((x: any) => x.variants).find((v: any) => v.id === p.variantId);
    expect(shown.salePriceVnd).toBeUndefined();
  });
});
