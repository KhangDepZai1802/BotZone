// W15 Tài khoản khách: tổng quan, hồ sơ, địa chỉ, thông báo, số dư & điểm — see cases/web/W15-account.md
import { test, expect, goto, expectNoOverflow, signIn } from '../fixtures/test';
import { newActor } from '../fixtures/api';
import { staffPassword } from '../fixtures/env';
import { placeOrder, completedOrder, stockedVariant, vnd } from '../fixtures/data';

const tab = (page: any, name: string) => page.getByRole('tab', { name, exact: true });

test.describe('W15 Tài khoản', () => {
  test('[WEB-ACC-001] khách chưa đăng nhập được mời đăng nhập', async ({ page }) => {
    await goto(page, '/vi/account');
    await expect(page.getByText('Chào mừng đến BotZone')).toBeVisible();
    await page.getByRole('main').getByRole('link', { name: 'Đăng nhập' }).click();
    await expect(page).toHaveURL(/\/vi\/login/);
  });

  test('[WEB-ACC-002] tổng quan của khách mới: lời chào, số dư 0, điểm 0 @mobile', async ({ page, customer }) => {
    await goto(page, '/vi/account');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(`Xin chào, ${customer.name.split(' ').pop()}.`);
    const kpi = (label: string) => page.locator('.kpi-card').filter({ hasText: label }).locator('strong');
    await expect(kpi('Số dư mua hàng')).toHaveText('0 ₫');
    await expect(kpi('Điểm của bạn')).toHaveText('0');
    await expect(page.getByRole('link', { name: 'Yêu thích (0)' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'So sánh (0)' })).toBeVisible();
    await expectNoOverflow(page, 'account');
  });

  test('[WEB-ACC-003] sửa hồ sơ (save_profile) và giữ sau khi tải lại', async ({ page, customer }) => {
    await goto(page, '/vi/account?tab=profile');
    await expect(page.getByLabel('Email')).toHaveAttribute('readonly', '');
    await page.getByLabel('Họ và tên').fill('Nguyễn Văn Hồ Sơ');
    await page.getByLabel('Điện thoại', { exact: true }).first().fill('0912345678');
    await page.getByRole('button', { name: 'Lưu hồ sơ' }).click();
    await expect(page.getByText('Đã lưu thay đổi.')).toBeVisible();
    const profile = (await customer.actor.get('/api/account')).profile;
    expect([profile.display_name, profile.phone]).toEqual(['Nguyễn Văn Hồ Sơ', '0912345678']);
    await page.reload({ waitUntil: 'networkidle' });
    await expect(page.getByLabel('Họ và tên')).toHaveValue('Nguyễn Văn Hồ Sơ');
    // Tên quá ngắn bị server từ chối, giá trị cũ giữ nguyên.
    await page.getByLabel('Họ và tên').fill('A');
    await page.getByRole('button', { name: 'Lưu hồ sơ' }).click();
    await expect(page.locator('.notice.error')).toContainText('Tên hoặc số điện thoại không hợp lệ.');
    expect((await customer.actor.get('/api/account')).profile.display_name).toBe('Nguyễn Văn Hồ Sơ');
  });

  test('[WEB-ACC-004] thêm địa chỉ (save_address), chỉ một địa chỉ mặc định', async ({ page, customer }) => {
    await goto(page, '/vi/account?tab=profile');
    await expect(page.getByText('Chưa lưu địa chỉ.')).toBeVisible();
    const form = page.locator('form').filter({ has: page.getByRole('heading', { name: 'Thêm địa chỉ' }) });
    const fill = async (line: string, isDefault: boolean) => {
      await form.getByLabel('Người nhận').fill('Người Nhận E2E');
      await form.getByLabel('Điện thoại').fill('0901234567');
      await form.getByLabel('Tỉnh / Thành phố').fill('Hồ Chí Minh');
      await form.getByLabel('Phường / Xã').fill('Bến Thành');
      await form.getByLabel('Số nhà, tên đường').fill(line);
      await form.getByLabel('Đặt làm mặc định').setChecked(isDefault);
      await form.getByRole('button', { name: 'Lưu địa chỉ' }).click();
      await expect(page.locator('.order-card').filter({ hasText: line })).toBeVisible();
    };
    await fill('1 Đường Một', true);
    await fill('2 Đường Hai', false);
    await fill('3 Đường Ba', true);
    const book = page.locator('.panel').filter({ has: page.getByRole('heading', { name: 'Sổ địa chỉ' }) });
    await expect(book.locator('.order-card')).toHaveCount(3);
    await expect(book.locator('.order-card').filter({ hasText: 'Mặc định' })).toHaveCount(1);
    await expect(book.locator('.order-card').filter({ hasText: 'Mặc định' })).toContainText('3 Đường Ba');
    const addresses = (await customer.actor.get('/api/account')).addresses;
    expect(addresses.filter((x: any) => x.is_default ?? x.isDefault).map((x: any) => x.address_line)).toEqual(['3 Đường Ba']);
  });

  test('[WEB-ACC-005] thông báo đặt đơn và đánh dấu đã đọc', async ({ page, customer, orders }) => {
    const { v } = await stockedVariant(3);
    const { orderId } = await placeOrder(customer, [{ variantId: v.id, quantity: 1 }]);
    orders.push(orderId);
    const order = (await customer.actor.get(`/api/orders/${orderId}`)).order;
    // Thông báo đi qua outbox: worker xử lý 10 sự kiện mỗi 10 giây, khi cả bộ test chạy song song có thể trễ ~70 giây.
    test.setTimeout(210_000);
    await expect.poll(async () => (await customer.actor.get('/api/account')).notifications.some((x: any) => x.entity_id === orderId), { timeout: 150_000, intervals: [2_000] }).toBe(true);
    await goto(page, '/vi/account?tab=notifications');
    const item = page.locator('.panel.row').filter({ hasText: `Đã nhận đơn ${order.order_no}` });
    await expect(item).toBeVisible();
    await item.getByRole('button', { name: 'Đánh dấu đã đọc' }).click();
    await expect(page.getByText('Đã lưu thay đổi.')).toBeVisible();
    await expect(item.getByRole('button', { name: 'Đánh dấu đã đọc' })).toHaveCount(0);
    const n = (await customer.actor.get('/api/account')).notifications.find((x: any) => x.entity_id === orderId);
    expect(n.read_at).toBeTruthy();
  });

  test('[WEB-ACC-006] số dư & điểm khớp sổ cái của khách demo', async ({ page, context }) => {
    const demo = await newActor({ via: 'web', email: 'customer@botzone.local', clientType: 'web' });
    try {
      const a = await demo.get('/api/account');
      await signIn(context, 'customer@botzone.local', staffPassword);
      await goto(page, '/vi/account?tab=credit');
      const kpi = (label: string) => page.locator('.kpi-card').filter({ hasText: label }).locator('strong');
      await expect(kpi('Số dư mua hàng')).toHaveText(`${vnd(a.creditVnd)} ₫`);
      await expect(kpi('Điểm của bạn')).toHaveText(new Intl.NumberFormat('vi-VN').format(a.points));
      const ledger = (title: string) => page.locator('section.panel').filter({ has: page.getByRole('heading', { name: title }) }).locator('tbody tr');
      await expect(ledger('Lịch sử số dư mua hàng')).toHaveCount(a.creditEntries.length);
      await expect(ledger('Lịch sử điểm')).toHaveCount(a.loyaltyEntries.length);
      // Số dư hiện tại bằng tổng các phát sinh trong sổ cái.
      const sum = a.creditEntries.reduce((n: bigint, x: any) => n + BigInt(x.delta_vnd ?? x.deltaVnd), 0n);
      expect(sum).toBe(BigInt(a.creditVnd));
    } finally { await demo.dispose(); }
  });

  test('[WEB-ACC-007] đơn mới giao chưa cộng điểm ngay (cộng sau 14 ngày)', async ({ page, customer }) => {
    const { v } = await stockedVariant(3, (_, x) => BigInt(x.priceVnd) >= 1_000_000n);
    await completedOrder(customer, [{ variantId: v.id, quantity: 1 }]);
    const a = await customer.actor.get('/api/account');
    expect([a.points, a.loyaltyEntries.length]).toEqual([0, 0]);
    await goto(page, '/vi/account?tab=credit');
    await expect(page.locator('section.panel').filter({ has: page.getByRole('heading', { name: 'Lịch sử điểm' }) })).toContainText('Chưa có phát sinh.');
  });

  test('[WEB-ACC-008] tab tài khoản: link sâu ?tab= và phím mũi tên, Home, End', async ({ page, customer }) => {
    await goto(page, '/vi/account?tab=returns');
    await expect(tab(page, 'Trả hàng')).toHaveAttribute('aria-selected', 'true');
    await tab(page, 'Trả hàng').focus();
    await page.keyboard.press('ArrowRight');
    await expect(tab(page, 'Bảo hành')).toBeFocused();
    await expect(page).toHaveURL(/tab=warranty/);
    await page.keyboard.press('End');
    await expect(tab(page, 'Thông báo')).toHaveAttribute('aria-selected', 'true');
    await page.keyboard.press('ArrowRight');
    await expect(tab(page, 'Tổng quan')).toBeFocused();
    await expect(page).toHaveURL(/\/vi\/account$/);
    await page.goto('/vi/account?tab=khong-co', { waitUntil: 'networkidle' });
    await expect(tab(page, 'Tổng quan')).toHaveAttribute('aria-selected', 'true');
  });

  test('[WEB-ACC-009] đăng xuất kết thúc phiên', async ({ page, context, customer }) => {
    await goto(page, '/vi/account');
    await page.getByRole('button', { name: 'Đăng xuất' }).click();
    await expect(page.getByText('Chào mừng đến BotZone')).toBeVisible();
    const session = await (await context.request.get('/api/session')).json();
    expect(session.actor ?? null).toBeNull();
  });
});
