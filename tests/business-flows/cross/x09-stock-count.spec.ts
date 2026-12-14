// X09 Kiểm kê → O duyệt → tồn đổi — see cases/cross/X09-kiem-ke.md
// K đếm lệch → đề nghị (tồn chưa đổi) → O duyệt (tồn và web đổi, báo cáo khớp, nhật ký ghi) / O từ chối (giữ nguyên, K đọc lý do);
// máy serial: tách máy thiếu ra cách ly rồi khôi phục khi tìm thấy. Products open in English only (fixtures/goods.ts).
import { test, expect, goto } from '../fixtures/test';
import { vnToday } from '../fixtures/admin';
import { newProduct, openInEnglish, receivedLot, lotRow, lotUnits, adjustmentRow, webVariant, serials, type TestProduct } from '../fixtures/goods';

test.describe.configure({ mode: 'serial' });
let acc: TestProduct, dev: TestProduct;
const s = { accLot: '', devLot: '', devSerials: [] as string[], first: '', second: '', missingUnit: '' };

const report = async (k: any, sku: string) =>
  (await k.get(`/api/admin/reports/operations?kind=inventory&from=${vnToday()}&to=${vnToday(1)}&q=${encodeURIComponent(sku)}`)).rows.filter((r: any) => r.sku === sku);

test.describe('X09 Kiểm kê → O duyệt → tồn đổi', () => {
  test('[X09-001] K đếm thấy thiếu 1 hộp, gửi đề nghị: O thấy phiếu chờ; tồn, web và báo cáo chưa đổi', async ({ page, as }) => {
    acc = await newProduct({ label: 'Kiểm kê' });
    s.accLot = (await receivedLot(acc.variantId, 5)).lotId;
    await openInEnglish(acc);
    const k = await as('warehouse'), o = await as('owner');
    s.first = (await k.command('request_stock_adjustment', { lotId: s.accLot, quantityDelta: -1, reason: 'Kiểm kê tối 14/12: đếm được 4 hộp' })).adjustmentId;
    const waiting = (await o.get(`/api/admin/data/stock_adjustments?q=${s.accLot}&pageSize=20`)).rows;
    expect(waiting).toEqual([expect.objectContaining({ id: s.first, status: 'requested', quantity_delta: -1, sku: acc.sku, reason: 'Kiểm kê tối 14/12: đếm được 4 hộp' })]);
    expect(await lotRow(k, s.accLot)).toMatchObject({ qty_on_hand: 5 });
    expect((await webVariant(acc.sku, 'en'))?.v.available).toBe(5);
    expect((await report(k, acc.sku)).map((r: any) => r.available)).toEqual([5]);
    await goto(page, `/en/products/${acc.slug}`);
    await expect(page.locator('.stock-label')).toHaveText('In stock · 5 available');
  });

  test('[X09-002] O duyệt: lô còn 4, web còn 4, báo cáo tồn còn 4; nhật ký có đề nghị của K và quyết định của O', async ({ page, as }) => {
    const o = await as('owner'), k = await as('warehouse');
    await o.command('approve_stock_adjustment', { adjustmentId: s.first, approve: true, reason: 'Đếm lại cùng kho, thiếu đúng 1 hộp' });
    expect(await lotRow(k, s.accLot)).toMatchObject({ qty_on_hand: 4 });
    expect((await webVariant(acc.sku, 'en'))?.v.available).toBe(4);
    expect((await report(k, acc.sku)).map((r: any) => r.available)).toEqual([4]);
    await goto(page, `/en/products/${acc.slug}`);
    await expect(page.locator('.stock-label')).toHaveText('In stock · 4 available');
    const log = (await o.get(`/api/admin/data/audit?q=${s.first}&pageSize=20`)).rows.map((r: any) => `${r.action}:${r.actor_role}`);
    expect(log).toEqual(expect.arrayContaining(['request_stock_adjustment:warehouse_staff', 'approve_stock_adjustment:owner']));
  });

  test('[X09-003] K đề nghị thêm −1, O từ chối: tồn và web giữ 4; K đọc được lý do từ chối', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    s.second = (await k.command('request_stock_adjustment', { lotId: s.accLot, quantityDelta: -1, reason: 'Đếm lần hai chỉ thấy 3 hộp' })).adjustmentId;
    await o.command('approve_stock_adjustment', { adjustmentId: s.second, approve: false, reason: 'Hộp thứ tư ở kệ trưng bày, không thiếu' });
    expect(await adjustmentRow(k, s.second)).toMatchObject({ status: 'rejected', decision_note: 'Hộp thứ tư ở kệ trưng bày, không thiếu' });
    expect(await lotRow(k, s.accLot)).toMatchObject({ qty_on_hand: 4 });
    expect((await webVariant(acc.sku, 'en'))?.v.available).toBe(4);
  });

  test('[X09-004] máy serial thiếu khi đếm: O duyệt tách đúng máy đó ra cách ly; web và báo cáo bớt 1, báo cáo ghi 1 máy chờ kiểm tra', async ({ as }) => {
    dev = await newProduct({ label: 'Kiểm kê máy', tracking: 'serialized' });
    s.devSerials = serials(2, 'X09');
    s.devLot = (await receivedLot(dev.variantId, 2, { serials: s.devSerials })).lotId;
    await openInEnglish(dev);
    const o = await as('owner'), k = await as('warehouse');
    const missing = (await lotUnits(k, s.devLot)).find(u => u.name === s.devSerials[1].toUpperCase())!;
    s.missingUnit = missing.id;
    const id = (await k.command('request_stock_adjustment', { lotId: s.devLot, quantityDelta: -1, reason: `Không thấy máy ${s.devSerials[1]} khi đếm` })).adjustmentId;
    await o.command('approve_stock_adjustment', { adjustmentId: id, approve: true, inventoryUnitIds: [s.missingUnit], reason: 'Tách máy thiếu ra chờ tìm' });
    expect(await lotRow(k, s.devLot)).toMatchObject({ qty_on_hand: 1, quarantine: 1 });
    expect((await webVariant(dev.sku, 'en'))?.v.available).toBe(1);
    expect((await report(k, dev.sku)).map((r: any) => [r.available, r.quarantine])).toEqual([[1, 1]]);
  });

  test('[X09-005] tìm thấy máy: K đề nghị +1, O khôi phục đúng máy: web và báo cáo về 2, không còn máy cách ly', async ({ as }) => {
    const o = await as('owner'), k = await as('warehouse');
    const id = (await k.command('request_stock_adjustment', { lotId: s.devLot, quantityDelta: 1, reason: `Tìm thấy máy ${s.devSerials[1]} ở quầy` })).adjustmentId;
    await o.command('approve_stock_adjustment', { adjustmentId: id, approve: true, inventoryUnitIds: [s.missingUnit], reason: 'Đã thấy máy, đưa lại vào bán' });
    expect(await lotRow(k, s.devLot)).toMatchObject({ qty_on_hand: 2, quarantine: 0 });
    expect((await lotUnits(k, s.devLot)).every(u => u.custody_status === 'available')).toBe(true);
    expect((await webVariant(dev.sku, 'en'))?.v.available).toBe(2);
    expect((await report(k, dev.sku)).map((r: any) => [r.available, r.quarantine])).toEqual([[2, 0]]);
  });
});
