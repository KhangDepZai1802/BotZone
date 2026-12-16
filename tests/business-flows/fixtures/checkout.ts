// Checkout steps on the storefront (D146–D150): offers are picked from a list instead of typed, points and store credit
// are switches, the payment method is a set of cards, and the order is reviewed as a full-page draft invoice.
import { expect, type Locator, type Page } from '@playwright/test';

/** The order summary beside the bag and the checkout form. */
export const summaryBox = (page: Page) => page.getByRole('complementary', { name: /^(Tóm tắt đơn hàng|Order summary)$/ });
/** The draft invoice shown on the review step. */
export const draftInvoice = (page: Page) => page.getByRole('article', { name: /^(Thông tin đơn hàng|Order details)$/ });
export const digits = (t: string | null) => BigInt((t ?? '').replace(/\D/g, '') || '0');

/** Waits until the shop has priced the bag (prices, offers and delivery). */
export async function priced(page: Page) {
  await expect(summaryBox(page).getByRole('status')).toHaveText(/^(Đã cập nhật giá, khuyến mãi và phí giao hàng|Prices, discounts and delivery updated)$/);
}
/** The card of one promo code; codes the bag does not qualify for show three at a time until the list is opened. */
export async function offerCard(page: Page, code: string) {
  const more = page.getByRole('button', { name: /^(Xem thêm \d+ mã|Show \d+ more)$/ });
  if (await more.count()) await more.click();
  return page.getByTestId('offer-' + code.toUpperCase());
}
/** Picks one running offer for the bag, by its code. */
export async function pickOffer(page: Page, code: string) {
  await priced(page);
  const offer = await offerCard(page, code);
  // Clicking a ticked code unticks it, so only click when it is not the one already chosen.
  if (!(await offer.locator('input').isChecked())) await offer.click();
  await expect(offer.locator('input')).toBeChecked();
  await priced(page);
}
/**
 * Uses no offer. Other specs create running promotions in parallel and the shop applies the best one by itself, so a
 * spec that compares totals with a quote made without a code says so here.
 */
export async function noOffer(page: Page) {
  await priced(page);
  // One code per order; unticking the ticked one orders without a code.
  const ticked = page.locator('[data-testid^="offer-"]').filter({ has: page.locator('input:checked') });
  if (await ticked.count() === 0) return;
  await ticked.first().click();
  await expect(ticked).toHaveCount(0);
  await priced(page);
}
export async function chooseMethod(page: Page, method: 'cod' | 'banking' | 'momo' | 'visa') {
  await page.getByTestId('method-' + method).click();
  await expect(page.getByTestId('method-' + method).locator('input')).toBeChecked();
}
/** Goes from the checkout form to the draft invoice. */
export async function reviewOrder(page: Page) {
  await page.getByTestId('review-order').click();
  await expect(draftInvoice(page)).toBeVisible();
}
/** Places the order from the draft invoice and returns its id. */
export async function placeFromReview(page: Page) {
  await page.getByTestId('place-order').click();
  await page.waitForURL(/\/(vi|en)\/orders\/[0-9a-f-]+$/);
  return page.url().split('/').at(-1) as string;
}
/** The amount on a line of a price breakdown (the summary or the draft invoice), by its label. */
export const amountOf = (scope: Locator, label: string | RegExp) =>
  scope.locator('.summary-line').filter({ hasText: label }).locator(':scope > :last-child');
