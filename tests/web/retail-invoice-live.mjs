import assert from 'node:assert/strict';
import { chromium, expect } from '@playwright/test';
import { mkdir, writeFile } from 'node:fs/promises';
import { client, base } from './live-api.mjs';

const customer = await client('customer@botzone.local');
const browser = await chromium.launch({ channel: 'msedge', headless: true });
await mkdir('artifacts/retail-invoice', { recursive: true });
try {
  const account = await customer.get('/api/account');
  assert.ok(account.invoices.length, 'The existing customer needs an issued invoice');
  const id = account.invoices[0].id;
  const data = await customer.get('/api/invoices/' + id);
  const context = await browser.newContext({ storageState: await customer.http.storageState(), viewport: { width: 1440, height: 1000 }, reducedMotion: 'reduce' });
  await context.route('**/api/commands', route => route.fulfill({ json: { ok: true } }));
  const page = await context.newPage();
  const errors = []; page.on('pageerror', error => errors.push(error.message));
  const exports = [];
  for (const locale of ['vi', 'en']) {
    await page.goto(`${base}/${locale}/invoices/${id}`, { waitUntil: 'networkidle' });
    await expect(page.getByRole('heading', { name: locale === 'vi' ? 'HÓA ĐƠN BÁN LẺ' : 'RETAIL INVOICE' })).toBeVisible();
    await expect(page.locator('main')).toContainText(data.invoice.orderNo);
    const orderLink = page.getByRole('link', { name: locale === 'vi' ? 'Xem chi tiết đơn hàng' : 'View order details' });
    await expect(orderLink).toHaveAttribute('href', `/${locale}/orders/${data.invoice.orderId}`);
    await page.setViewportSize({ width: 1440, height: 1000 });
    await page.screenshot({ path: `artifacts/retail-invoice/${locale}-desktop.png`, fullPage: true });
    await page.setViewportSize({ width: 360, height: 800 });
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
    await page.screenshot({ path: `artifacts/retail-invoice/${locale}-mobile.png`, fullPage: true });
    const file = await customer.post('/api/invoices/exports', { kind: 'detail', invoiceId: id, formats: ['pdf', 'xlsx'], locale });
    assert.equal(file.totalVnd, data.invoice.grandTotalVnd);
    for (const format of ['pdf', 'xlsx']) {
      const response = await customer.http.get(file.links[format]); assert.ok(response.ok());
      const bytes = await response.body();
      assert.ok(format === 'pdf' ? bytes.subarray(0, 4).toString() === '%PDF' : bytes[0] === 0x50 && bytes[1] === 0x4b);
      await writeFile(`artifacts/retail-invoice/${locale}.${format}`, bytes);
    }
    exports.push({ locale, totalVnd: file.totalVnd, rowCount: file.rowCount });
  }
  assert.deepEqual(errors, []);
  await writeFile('artifacts/retail-invoice/result.json', JSON.stringify({ passed: true, invoiceNo: data.invoice.invoiceNo, orderNo: data.invoice.orderNo, customerName: data.invoice.customerName, exports, errors }, null, 2));
  console.log('Retail invoice: VI/EN, desktop/mobile, separate order link, real PDF/XLSX downloads and matching totals passed.');
} finally { await browser.close(); await customer.dispose(); }
