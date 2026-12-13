// W09 Thanh toán mô phỏng, W10 Đơn hàng của tôi, W11 Hóa đơn — see cases/web/W09…W11
import { readFile } from 'node:fs/promises';
import { randomUUID } from 'node:crypto';
import { test, expect, goto } from '../fixtures/test';
import { attemptOf, stockedVariant, placeOrder, confirmAndHandoff, deliver, newCustomer, freshCatalogue } from '../fixtures/data';
import { expectRejected } from '../fixtures/api';

const digits = (t: string | null) => BigInt((t ?? '').replace(/\D/g, '') || '0');

test.describe('W09 Thanh toán mô phỏng', () => {
  test('[WEB-PAY-001] MoMo: khách mở trình mô phỏng, chọn Thành công → có khoản thu bằng tổng đơn', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId, quote } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }], { method: 'momo' }); orders.push(orderId);
    await goto(page, '/vi/orders/' + orderId);
    await page.getByRole('button', { name: 'Mở thanh toán mô phỏng' }).click();
    await expect(page.getByRole('heading', { name: 'Chọn kết quả demo' })).toBeVisible();
    await page.getByRole('button', { name: 'Thành công', exact: true }).click();
    await expect(page.locator('.summary-line').filter({ hasText: 'Đã thu demo' })).toBeVisible();
    const detail = await customer.actor.get('/api/orders/' + orderId);
    const paid = detail.receipts.reduce((n: bigint, r: any) => n + BigInt(r.amount_vnd), 0n);
    expect(paid).toBe(BigInt(quote.cashDueVnd ?? quote.totalVnd));
    expect(detail.attempts.at(-1).status).toBe('success');
  });

  test('[WEB-PAY-002] Visa: thất bại không ghi khoản thu, thử lại lần mới thì thành công', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }], { method: 'visa' }); orders.push(orderId);
    await goto(page, '/vi/orders/' + orderId);
    await page.getByRole('button', { name: 'Mở thanh toán mô phỏng' }).click();
    await page.getByRole('button', { name: 'Thất bại', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'Chọn kết quả demo' })).toHaveCount(0);
    expect((await customer.actor.get('/api/orders/' + orderId)).receipts).toHaveLength(0);
    await page.getByRole('button', { name: 'Mở thanh toán mô phỏng' }).click();
    await page.getByRole('button', { name: 'Thành công', exact: true }).click();
    await expect(page.locator('.summary-line').filter({ hasText: 'Đã thu demo' })).toBeVisible();
    const d = await customer.actor.get('/api/orders/' + orderId);
    expect(d.receipts).toHaveLength(1);
    expect(d.attempts.map((a: any) => a.status).sort()).toEqual(['failed', 'success']);
  });

  test('[WEB-PAY-003] chuyển khoản: khách thấy mã tham chiếu, không tự ghi nhận được; nhân viên ghi nhận thì khách thấy khoản thu', async ({ page, customer, orders, as }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }], { method: 'banking' }); orders.push(orderId);
    const order = (await customer.actor.get('/api/orders/' + orderId)).order;
    await goto(page, '/vi/orders/' + orderId);
    await expect(page.locator('main')).toContainText('Mã tham chiếu: ' + order.order_no);
    await expect(page.getByRole('button', { name: 'Mở thanh toán mô phỏng' })).toHaveCount(0);
    const d = await as('order');
    const started = await d.command('start_payment', { orderId });
    const attempt = attemptOf(started);
    await expectRejected(customer.actor.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd }), 403);
    await d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd });
    await page.reload({ waitUntil: 'networkidle' });
    await expect(page.locator('.summary-line').filter({ hasText: 'Đã thu demo' })).toBeVisible();
  });

  test('[WEB-PAY-004] ghi nhận trùng: gửi lại cùng khóa không tạo khoản thu thứ hai; khóa mới bị từ chối', async ({ customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }], { method: 'momo' }); orders.push(orderId);
    const started = await customer.actor.command('start_payment', { orderId });
    const attempt = attemptOf(started);
    const input = { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd };
    const key = randomUUID();
    await customer.actor.command('record_payment', input, { key });
    await customer.actor.command('record_payment', input, { key });
    await expectRejected(customer.actor.command('record_payment', input), 409);
    expect((await customer.actor.get('/api/orders/' + orderId)).receipts).toHaveLength(1);
  });

  test('[WEB-PAY-005] COD không đối soát được trước khi giao', async ({ customer, orders, as }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]); orders.push(orderId);
    const d = await as('order');
    await d.command('confirm_order', { orderId });
    const started = await d.command('start_payment', { orderId });
    const attempt = attemptOf(started);
    await expectRejected(d.command('record_payment', { attemptId: attempt.id, outcome: 'success', amountVnd: attempt.amountVnd }), 409);
  });
});

test.describe('W10 Đơn hàng của tôi', () => {
  test('[WEB-ORD-001] chưa có đơn: trạng thái trống', async ({ page, customer }) => {
    await goto(page, '/vi/orders');
    await expect(page.getByText('Bạn chưa có đơn hàng')).toBeVisible();
    void customer;
  });

  test('[WEB-ORD-002] danh sách chỉ có đơn của mình; đơn người khác bị chặn @mobile', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(3);
    const a = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]); orders.push(a.orderId);
    const other = await newCustomer({ tag: 'ord002b' });
    try {
      const b = await placeOrder(other, [{ variantId: v.id, quantity: 1 }]); orders.push(b.orderId);
      await goto(page, '/vi/orders');
      const no = (await customer.actor.get('/api/orders/' + a.orderId)).order.order_no;
      const otherNo = (await other.actor.get('/api/orders/' + b.orderId)).order.order_no;
      await expect(page.locator('main')).toContainText(no);
      await expect(page.locator('main')).not.toContainText(otherNo);
      const denied = await customer.actor.raw('GET', '/api/orders/' + b.orderId);
      expect([403, 404]).toContain(denied.status);
    } finally { await other.actor.dispose(); }
  });

  test('[WEB-ORD-003] khách tự hủy đơn đang chờ: đơn hủy, hàng được nhả', async ({ page, customer }) => {
    const { v } = await stockedVariant(2, () => true, 3);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]);
    const held = (await freshCatalogue()).products.flatMap((p: any) => p.variants).find((x: any) => x.id === v.id).available;
    await goto(page, '/vi/orders/' + orderId);
    page.once('dialog', d => d.accept());
    await page.getByRole('button', { name: 'Hủy đơn hàng' }).click();
    await expect.poll(async () => (await customer.actor.get('/api/orders/' + orderId)).order.order_status).toBe('cancelled');
    await expect(page.getByRole('button', { name: 'Hủy đơn hàng' })).toHaveCount(0);
    // BUG-005: a cancelled order never ships.
    await expect(page.locator('main')).toContainText('Đơn đã hủy nên sẽ không được giao.');
    await expect(page.locator('main')).not.toContainText('Đơn đang được chuẩn bị');
    const after = (await freshCatalogue()).products.flatMap((p: any) => p.variants).find((x: any) => x.id === v.id).available;
    expect(after).toBe(held + 1);
  });

  test('[WEB-ORD-004] sau khi bàn giao khách không hủy được; hành trình giao hàng hiện đủ bước', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]); orders.push(orderId);
    await confirmAndHandoff(orderId);
    await goto(page, '/vi/orders/' + orderId);
    await expect(page.getByRole('button', { name: 'Hủy đơn hàng' })).toHaveCount(0);
    await expectRejected(customer.actor.command('cancel_order', { orderId }), 409);
    await deliver(orderId);
    await page.reload({ waitUntil: 'networkidle' });
    await expect(page.getByRole('heading', { name: 'Hành trình giao hàng' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Yêu cầu trả hàng' })).toBeVisible();
  });
});

test.describe('W11 Hóa đơn', () => {
  test('[WEB-INV-001] trước khi bàn giao chưa có hóa đơn; sau bàn giao hóa đơn khớp đơn', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 2 }]); orders.push(orderId);
    await goto(page, '/vi/orders/' + orderId);
    await expect(page.locator('main')).toContainText('Hóa đơn sẽ có tại đây');
    const inv = await confirmAndHandoff(orderId);
    await goto(page, '/vi/account?tab=invoices');
    await page.getByRole('link').filter({ hasText: inv.invoiceNo }).click();
    await expect(page.locator('main')).toContainText(inv.invoiceNo);
    const order = (await customer.actor.get('/api/orders/' + orderId)).order;
    await expect(page.locator('main')).toContainText(order.order_no);
    const api = await customer.actor.get('/api/invoices/' + inv.invoiceId);
    expect(String(api.invoice.grandTotalVnd)).toBe(String(order.total_vnd));
    expect(api.invoice.lifecycle).toBe('issued');
  });

  test('[WEB-INV-002] tạo XLSX & PDF và tải được cả hai tệp hợp lệ', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]); orders.push(orderId);
    const inv = await confirmAndHandoff(orderId);
    await goto(page, '/vi/invoices/' + inv.invoiceId);
    await page.getByRole('button', { name: 'Tạo XLSX & PDF' }).click();
    for (const format of ['PDF', 'XLSX']) {
      const link = page.getByRole('link', { name: format, exact: true });
      await expect(link).toBeVisible({ timeout: 60_000 });
      const [download] = await Promise.all([page.waitForEvent('download'), link.click()]);
      const path = test.info().outputPath('invoice.' + format.toLowerCase());
      await download.saveAs(path);
      const bytes = await readFile(path);
      expect(bytes.subarray(0, format === 'PDF' ? 4 : 2).toString()).toBe(format === 'PDF' ? '%PDF' : 'PK');
    }
  });

  test('[WEB-INV-003] khách khác không xem được hóa đơn', async ({ customer, orders }) => {
    const { v } = await stockedVariant(2);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]); orders.push(orderId);
    const inv = await confirmAndHandoff(orderId);
    const other = await newCustomer({ tag: 'inv003b' });
    try {
      expect([403, 404]).toContain((await other.actor.raw('GET', '/api/invoices/' + inv.invoiceId)).status);
      expect((await other.actor.get('/api/account')).invoices.some((i: any) => i.id === inv.invoiceId)).toBe(false);
    } finally { await other.actor.dispose(); }
    void digits;
  });
});
