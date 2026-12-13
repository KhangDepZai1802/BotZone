// W07 Đăng ký / đăng nhập / mật khẩu — see cases/web/W07-auth.md
import { test, expect, goto } from '../fixtures/test';
import { uniqueEmail, newCustomer, CUSTOMER_PASSWORD, stockedVariant, quote, ADDRESS } from '../fixtures/data';
import { newActor, expectRejected } from '../fixtures/api';
import { readEnv, staffPassword } from '../fixtures/env';

const authStatus = (page: any) => page.locator('[data-auth-page]').getByRole('status');
const authAlert = (page: any) => page.locator('[data-auth-page]').getByRole('alert');
const submit = (page: any, name: string) => page.locator('form').getByRole('button', { name, exact: true }).click();

/** Waits for a Mailpit message to `email` whose link contains `kind`; returns the link.
 *  Mail goes through the outbox worker (10 events per 10 s), so under parallel suite load it can take ~70 s. */
const WORKER_WAIT_MS = 150_000;
async function mailLink(email: string, kind: string) {
  const mailpit = readEnv().mailpitUrl;
  test.setTimeout(WORKER_WAIT_MS + 60_000);
  for (let i = 0; i < WORKER_WAIT_MS / 1000; i++) {
    const list = await (await fetch(`${mailpit}/api/v1/search?query=${encodeURIComponent('to:' + email)}`)).json();
    for (const m of list.messages ?? []) {
      const detail = await (await fetch(`${mailpit}/api/v1/message/${m.ID}`)).json();
      const link = (detail.Text ?? '').match(/https?:\/\/\S+/)?.[0];
      if (link?.includes(kind)) return { url: new URL(link), subject: detail.Subject as string };
    }
    await new Promise(r => setTimeout(r, 1000));
  }
  throw new Error(`No ${kind} mail for ${email}`);
}
async function register(page: any, email: string, withAddress = false) {
  await goto(page, '/vi/register');
  await page.locator('#auth-name').fill('Khách Đăng Ký E2E');
  await page.locator('#auth-email').fill(email);
  await page.locator('#auth-phone').fill('0901234567');
  await page.locator('#auth-password').fill(CUSTOMER_PASSWORD);
  await page.locator('#auth-confirmPassword').fill(CUSTOMER_PASSWORD);
  if (withAddress) {
    await page.locator('[name="saveAddress"]').check();
    await page.locator('#auth-address-province').fill('Hồ Chí Minh');
    await page.locator('#auth-address-ward').fill('Bến Thành');
    await page.locator('#auth-address-addressLine').fill('12 Đường Đăng Ký');
  }
  await submit(page, 'Tạo tài khoản');
  await expect(authStatus(page)).toContainText('Tài khoản đã được tạo');
}
async function login(page: any, email: string, password: string) {
  await goto(page, '/vi/login');
  await page.locator('#auth-email').fill(email);
  await page.locator('#auth-password').fill(password);
  await submit(page, 'Đăng nhập');
}

test.describe('W07 Tài khoản: đăng ký, đăng nhập, mật khẩu', () => {
  test('[WEB-AUTH-001] đăng ký → thư xác minh tiếng Việt → xác minh → đăng nhập là khách đã xác minh @mobile', async ({ page }) => {
    const email = uniqueEmail('auth001');
    await register(page, email);
    const mail = await mailLink(email, 'verify-email');
    expect(mail.url.origin).toBe(readEnv().webUrl);
    expect(mail.url.pathname).toBe('/vi/verify-email');
    expect(mail.subject).toBe('Xác minh email BotZone');
    await goto(page, mail.url.pathname + mail.url.search);
    await submit(page, 'Xác minh email');
    await expect(authStatus(page)).toContainText('Email đã được xác minh');
    await login(page, email, CUSTOMER_PASSWORD);
    await page.waitForURL('**/vi/account');
    const session = await page.evaluate(async () => (await fetch('/api/session')).json());
    expect(session.actor.role).toBe('customer');
    expect(session.actor.verified).toBe(true);
  });

  test('[WEB-AUTH-002] đăng ký kèm địa chỉ lưu đúng 1 địa chỉ mặc định', async ({ page }) => {
    const email = uniqueEmail('auth002');
    await register(page, email, true);
    const c = await newActor({ via: 'web', email, password: CUSTOMER_PASSWORD, clientType: 'web' });
    try {
      const account = await c.get('/api/account');
      expect(account.addresses).toHaveLength(1);
      expect(account.addresses[0].address_line ?? account.addresses[0].addressLine).toBe('12 Đường Đăng Ký');
      expect(account.profile.phone).toBe('0901234567');
    } finally { await c.dispose(); }
  });

  test('[WEB-AUTH-003] biểu mẫu trống: báo lỗi tại chỗ, không gọi API', async ({ page }) => {
    await goto(page, '/vi/register');
    let posts = 0;
    page.on('request', (r: any) => { if (r.url().includes('/api/auth/') && r.method() === 'POST') posts++; });
    await submit(page, 'Tạo tài khoản');
    await expect(authAlert(page)).toBeFocused();
    expect(posts).toBe(0);
  });

  test('[WEB-AUTH-004] sai mật khẩu báo lỗi; sai 5 lần thì khóa tạm, kể cả mật khẩu đúng', async ({ page }) => {
    const c = await newCustomer({ tag: 'auth004' });
    await c.actor.dispose();
    await login(page, c.email, 'SaiMatKhau!1');
    await expect(authAlert(page)).toContainText('Email hoặc mật khẩu không đúng');
    const anon = await newActor({ via: 'web' });
    try {
      for (let i = 0; i < 4; i++) await expectRejected(anon.post('/api/auth/login', { email: c.email, password: 'SaiMatKhau!1', clientType: 'web' }), 401);
      await expectRejected(anon.post('/api/auth/login', { email: c.email, password: c.password, clientType: 'web' }), 401, 'LOGIN_FAILED');
    } finally { await anon.dispose(); }
  });

  test('[WEB-AUTH-005] đổi mật khẩu kết thúc mọi phiên; đăng nhập bằng mật khẩu mới', async ({ page, browser, customer }) => {
    const other = await newActor({ via: 'web', email: customer.email, password: customer.password, clientType: 'web' });
    await goto(page, '/vi/change-password');
    await page.locator('#auth-currentPassword').fill(customer.password);
    await page.locator('#auth-password').fill('MatKhauMoi!2026');
    await page.locator('#auth-confirmPassword').fill('MatKhauMoi!2026');
    await submit(page, 'Lưu mật khẩu mới');
    await expect(authStatus(page)).toContainText('kết thúc các phiên đăng nhập');
    expect((await other.get('/api/session')).actor).toBeNull();
    await other.dispose();
    await login(page, customer.email, 'MatKhauMoi!2026');
    await page.waitForURL('**/vi/account');
    void browser;
  });

  test('[WEB-AUTH-006] quên mật khẩu → thư → đặt lại; link dùng lại bị từ chối; phiên cũ kết thúc', async ({ page }) => {
    const c = await newCustomer({ tag: 'auth006' });
    await goto(page, '/vi/forgot-password');
    await page.locator('#auth-email').fill(c.email);
    await submit(page, 'Gửi liên kết đặt lại');
    await expect(authStatus(page)).toContainText('Nếu tài khoản tồn tại');
    const mail = await mailLink(c.email, 'reset-password');
    await goto(page, mail.url.pathname + mail.url.search);
    await page.locator('#auth-password').fill('DatLai!2026');
    await page.locator('#auth-confirmPassword').fill('DatLai!2026');
    await submit(page, 'Lưu mật khẩu mới');
    await expect(authStatus(page)).toContainText('Đã đặt lại mật khẩu');
    expect((await c.actor.get('/api/session')).actor).toBeNull();
    const anon = await newActor({ via: 'web' });
    try {
      await expectRejected(anon.post('/api/auth/reset-password', { userId: mail.url.searchParams.get('userId'), token: mail.url.searchParams.get('token'), password: 'LanNua!2026' }), 400);
    } finally { await anon.dispose(); await c.actor.dispose(); }
    await login(page, c.email, 'DatLai!2026');
    await page.waitForURL('**/vi/account');
  });

  test('[WEB-AUTH-007] tham số next trỏ ra ngoài bị bỏ qua (chống open redirect)', async ({ page }) => {
    const c = await newCustomer({ tag: 'auth007' });
    await c.actor.dispose();
    await goto(page, '/vi/login?next=' + encodeURIComponent('https://evil.example/steal'));
    await page.locator('#auth-email').fill(c.email);
    await page.locator('#auth-password').fill(c.password);
    await submit(page, 'Đăng nhập');
    await page.waitForURL('**/vi/account');
    expect(new URL(page.url()).origin).toBe(readEnv().webUrl);
  });

  test('[WEB-AUTH-008] đăng ký không tự gán quyền; khách không vào được app quản trị', async () => {
    const anon = await newActor({ via: 'web' });
    try {
      await expectRejected(anon.post('/api/auth/register', { name: 'Chèn quyền', email: uniqueEmail('auth008'), phone: '0901234567', password: CUSTOMER_PASSWORD, role: 'owner' }), 400, 'VALIDATION_ERROR');
      const c = await newCustomer({ tag: 'auth008b' });
      await c.actor.dispose();
      await expectRejected(anon.post('/api/auth/login', { email: c.email, password: c.password, clientType: 'winforms' }), 403, 'FORBIDDEN');
    } finally { await anon.dispose(); }
  });

  test('[WEB-AUTH-009] đăng xuất xóa phiên; trang tài khoản yêu cầu đăng nhập lại', async ({ page, customer }) => {
    await goto(page, '/vi/account');
    await page.getByRole('button', { name: 'Đăng xuất' }).first().click();
    await expect.poll(async () => (await page.evaluate(async () => (await fetch('/api/session')).json())).actor).toBeNull();
    await goto(page, '/vi/account');
    await expect(page.getByRole('link', { name: 'Đăng nhập' }).first()).toBeVisible();
    void customer;
  });

  test('[WEB-AUTH-010] nhân viên đăng nhập storefront không đặt được đơn như khách', async () => {
    const staffWeb = await newActor({ via: 'web', email: 'nv01@botzone.local', password: staffPassword, clientType: 'web' });
    try {
      const { v } = await stockedVariant(2);
      const q = await staffWeb.raw('POST', '/api/quote', { items: [{ variantId: v.id, quantity: 1, care: false }], points: 0, creditVnd: '0', promotionCode: '' });
      const placed = await staffWeb.tryCommand('place_order', { items: [{ variantId: v.id, quantity: 1, care: false }], points: 0, creditVnd: '0', promotionCode: '', quoteHash: q.body?.quoteHash ?? 'x', address: ADDRESS, method: 'cod', saveAddress: false });
      expect(placed.status, 'staff must not place customer orders: ' + JSON.stringify(placed.body)).toBe(403);
    } finally { await staffWeb.dispose(); }
    void quote;
  });
});
