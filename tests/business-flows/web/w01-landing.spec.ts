// W01 Trang chủ / landing và xem trước bản nháp — see cases/web/W01-landing.md
import { test, expect, goto, expectNoOverflow, signIn } from '../fixtures/test';
import { newActor, expectRejected } from '../fixtures/api';
import { readEnv } from '../fixtures/env';

async function published() {
  const anon = await newActor({ via: 'api' });
  try { return await anon.get('/api/landing'); } finally { await anon.dispose(); }
}

test.describe('W01 Trang chủ', () => {
  test('[WEB-LND-001] trang chủ hiện đúng nội dung đã xuất bản, CTA dẫn tới sản phẩm @mobile', async ({ page }) => {
    const landing = await published();
    const hero = landing.sections.find((x: any) => x.type === 'hero');
    await goto(page, '/vi');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(hero.title.vi);
    for (const section of landing.sections.filter((x: any) => x.type !== 'benefits'))
      await expect(page.getByRole('heading', { name: section.title.vi, exact: true })).toBeVisible();
    await expectNoOverflow(page, 'landing');
    await page.getByRole('link', { name: 'Khám phá ngay' }).first().click();
    await expect(page).toHaveURL(new RegExp(`/vi/products/${hero.productSlug}`));
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  });

  test('[WEB-LND-002] bản tiếng Anh dùng nội dung EN, đổi ngôn ngữ giữ trang', async ({ page }) => {
    const landing = await published();
    const hero = landing.sections.find((x: any) => x.type === 'hero');
    await goto(page, '/en');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(hero.title.en);
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
    await page.locator('header').getByRole('link', { name: 'VI', exact: true }).click();
    await expect(page).toHaveURL(/\/vi$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(hero.title.vi);
  });

  test('[WEB-LND-003] C xem trước bản nháp: chỉ người có link thấy, link dùng một lần, trang công khai không đổi', async ({ page, as, browser, customer }) => {
    const content = await as('content');
    const before = (await content.get('/api/admin/landing')).draft;
    const sections = JSON.parse(JSON.stringify(before.sections));
    const hero = sections.find((x: any) => x.type === 'hero');
    const publicTitle = (await published()).sections.find((x: any) => x.type === 'hero').title.vi;
    const draftTitle = `Bản nháp E2E ${Date.now().toString(36)}`;
    hero.title.vi = draftTitle;
    const saved = await content.command('save_landing', { pageSlug: 'home', revision: before.revision, sections });
    try {
      // Khách không được tạo link xem trước.
      await expectRejected(customer.actor.command('preview_landing', { pageSlug: 'home', revision: saved.revision, viewport: 'laptop' }), 403);
      const grant = await content.command('preview_landing', { pageSlug: 'home', revision: saved.revision, viewport: 'laptop' });
      expect(grant.url.startsWith(readEnv().webUrl + '/vi/preview?code=')).toBe(true);
      const viewer = await browser.newContext();
      try {
        const p = await viewer.newPage();
        await p.goto(grant.url, { waitUntil: 'networkidle' });
        await expect(p.getByText('Xem trước bản nháp')).toBeVisible();
        await expect(p).not.toHaveURL(/code=/);
        const frame = p.frameLocator('iframe[title="Xem trước landing"]');
        await expect(frame.getByRole('heading', { level: 1 })).toHaveText(draftTitle);
        // Trang công khai vẫn là bản đã xuất bản.
        await goto(page, '/vi');
        await expect(page.getByRole('heading', { level: 1 })).toHaveText(publicTitle);
        // Mở lại đúng link ở máy khác: mã đã dùng nên bị từ chối.
        const other = await browser.newContext();
        try {
          const q = await other.newPage();
          await q.goto(grant.url, { waitUntil: 'networkidle' });
          await expect(q.locator('.notice.error')).toBeVisible();
          await expect(q.locator('iframe')).toHaveCount(0);
        } finally { await other.close(); }
      } finally { await viewer.close(); }
    } finally {
      const now = (await content.get('/api/admin/landing')).draft;
      await content.command('save_landing', { pageSlug: 'home', revision: now.revision, sections: before.sections });
    }
  });

  test('[WEB-LND-004] mở /vi/preview không có mã thì báo lỗi, không lộ bản nháp', async ({ page }) => {
    await page.goto('/vi/preview', { waitUntil: 'networkidle' });
    await expect(page.locator('.notice.error')).toBeVisible();
    await expect(page.locator('iframe')).toHaveCount(0);
  });
});
