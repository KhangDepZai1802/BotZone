"use client";
// The checkout's choices and the order's payment step (D146–D150): vouchers the shop offers instead of codes typed by
// hand, points and store credit as switches, payment methods as cards, a draft invoice before placing, and paying the
// order by card, MoMo or bank transfer once it exists.
import styles from "./checkout.module.css";
import React, { useEffect, useRef, useState } from "react";
import { Check, Clock, Coins, Copy, CreditCard, Landmark, Lock, Smartphone, TicketPercent, Truck, Wallet } from "lucide-react";
import type { Address, Offer, PaymentMethod, Quote } from "@/lib/contracts";
import { bankAccount } from "@/lib/payment-account";
import { command, useStore } from "./client";
import { Button, Field, Input } from "./ui";
import { str, type Row } from "./records";

const sum = (values: Array<string | undefined>) => values.reduce((total, v) => total + BigInt(v || "0"), 0n).toString();
const shortDate = (iso: string) => { const d = new Date(iso); return Number.isNaN(d.getTime()) ? "" : d.toLocaleDateString("en-GB", { day: "2-digit", month: "2-digit", timeZone: "Asia/Ho_Chi_Minh" }); };
const clock = (iso: string) => { const d = new Date(iso); return Number.isNaN(d.getTime()) ? "" : d.toLocaleString("vi-VN", { hour: "2-digit", minute: "2-digit", day: "2-digit", month: "2-digit", timeZone: "Asia/Ho_Chi_Minh" }); };
function compact(vnd: string) {
  const n = Number(vnd);
  if (n >= 1_000_000) return `${+(n / 1_000_000).toFixed(1)}TR`;
  if (n >= 1_000) return `${Math.round(n / 1_000)}K`;
  return `${n}đ`;
}

/** Where a discount comes from. The code of an automatic promotion is the shop's own reference, so only its name shows. */
const promotionLabel = (p: { kind: string; code: string; name: string }, locale: string) => {
  const [vi, en] = p.kind === "product" ? ["Khuyến mãi sản phẩm", "Product offer"] : p.kind === "order" ? ["Khuyến mãi theo hóa đơn", "Order offer"] : ["Mã giảm giá", "Promo code"];
  return `${locale === "vi" ? vi : en} · ${p.kind === "voucher" ? p.code : p.name || p.code}`;
};

/** What each promotion took off a placed order. */
export function OrderPromotions({ promotions }: { promotions: Row[] }) {
  const s = useStore();
  if (!promotions.length) return null;
  return (
    <div style={{ marginTop: 18 }} data-testid="order-promotions">
      {promotions.map(p => (
        <div className="summary-line" key={str(p, "code")}>
          <span>{promotionLabel({ kind: str(p, "kind"), code: str(p, "code"), name: str(p, "name") }, s.locale)}</span>
          <span>−{s.money(str(p, "amountVnd", "amount_vnd"))}</span>
        </div>
      ))}
    </div>
  );
}

/** How much more to buy for the next discount by order size. */
export function OrderDiscountHint({ quote }: { quote: Quote }) {
  const s = useStore(), next = quote.nextOrderDiscount;
  if (!next) return null;
  const off = next.discountType === "percentage" ? `${next.value}%` : s.money(next.value);
  return (
    <p className={styles.hint} data-testid="order-discount-hint">
      <TicketPercent size={18} aria-hidden />
      <span>{s.tr(`Mua thêm ${s.money(next.shortfallVnd)} tiền hàng để được giảm ${off} (${next.name}).`, `Add ${s.money(next.shortfallVnd)} of products to get ${off} off (${next.name}).`)}</span>
    </p>
  );
}

/** The money in a quote, line by line: what the goods cost, what was taken off, and what is left to pay. */
export function QuoteBreakdown({ quote, className }: { quote: Quote; className?: string }) {
  const s = useStore();
  const goods = sum(quote.items.map(i => i.grossVnd)), care = sum(quote.items.map(i => i.careVnd));
  const points = sum(quote.items.map(i => i.pointsVnd));
  const line = (label: React.ReactNode, value: string, minus = false, key?: string) =>
    <div className="summary-line" key={key}><span>{label}</span><span>{minus ? "−" : ""}{s.money(value)}</span></div>;
  return (
    <div className={className}>
      {line(s.tr("Tiền hàng", "Products"), goods)}
      {BigInt(care) > 0n && line("BotZone Care", care)}
      {line(s.tr("Phí giao hàng", "Delivery"), quote.shippingVnd)}
      {quote.promotions.map(p => line(promotionLabel(p, s.locale), p.discountVnd, true, `${p.kind}:${p.code}`))}
      {BigInt(points) > 0n && line(s.tr(`Điểm thưởng (${quote.pointsUsed} điểm)`, `Reward points (${quote.pointsUsed})`), points, true)}
      <div className="summary-line summary-total"><span>{s.tr("Tổng cộng", "Total")}</span><strong>{s.money(quote.totalVnd)}</strong></div>
      {BigInt(quote.creditVnd) > 0n && line(s.tr("Trừ số dư mua hàng", "Store credit"), quote.creditVnd, true)}
      {BigInt(quote.creditVnd) > 0n && <div className="summary-line"><strong>{s.tr("Cần thanh toán", "To pay")}</strong><strong>{s.money(quote.cashDueVnd)}</strong></div>}
    </div>
  );
}

/**
 * The shop's promotion codes, worked out on this cart. One code per order: the best usable one is ticked on its own;
 * the customer can tick another, or untick it to order without a code. Codes the cart does not qualify for stay
 * listed, greyed, with what is missing.
 */
export function VoucherPicker({ quote, quoting, chosen, onChoose, names, disabled, notice }: {
  quote: Quote | null; quoting: boolean; chosen: string; onChoose: (code: string) => void;
  names: Map<string, string>; disabled: boolean; notice?: string;
}) {
  const s = useStore();
  const [showAll, setShowAll] = useState(false);
  const all = quote?.offers ?? [];
  const isUsable = (o: Offer) => o.eligible && BigInt(o.discountVnd) > 0n;
  const usable = all.filter(isUsable), other = all.filter(o => !isUsable(o));
  const selected = chosen === "none" ? "" : quote?.promotionCode ?? "";
  const otherShown = showAll ? other : other.slice(0, 3);
  const cartIds = new Set(quote?.items.map(i => i.variantId) ?? []);
  const covers = (o: Offer) => {
    const ids = o.variantIds.filter(id => cartIds.has(id));
    if (!ids.length || ids.length === cartIds.size) return "";
    return s.tr("Áp dụng cho: ", "Applies to: ") + ids.map(id => names.get(id) ?? "").filter(Boolean).join(", ");
  };
  const why = (o: Offer) => ({
    new: s.tr("Chỉ dành cho khách mua lần đầu", "First order only"),
    scope: s.tr("Không áp dụng cho sản phẩm trong giỏ", "Not valid for items in your cart"),
    min: s.tr(`Mua thêm ${s.money(o.shortfallVnd)} để dùng mã`, `Spend ${s.money(o.shortfallVnd)} more to use`),
    used: s.tr("Bạn đã dùng hết lượt của mã này", "You have used this code up"),
    exhausted: s.tr("Mã đã hết lượt sử dụng", "This code has run out"),
    "": s.tr("Chưa đủ điều kiện", "Not eligible"),
  })[o.reason] ?? s.tr("Chưa đủ điều kiện", "Not eligible");
  const card = (o: Offer) => {
    const on = isUsable(o), ticked = selected === o.code;
    return (
      <label key={o.code} className={`${styles.offer} ${on ? "" : styles.offerOff}`} data-testid={`offer-${o.code}`}>
        <input type="checkbox" name="voucher" value={o.code} checked={ticked} disabled={!on || disabled}
          onChange={e => onChoose(e.target.checked ? o.code : "none")} />
        <span className={styles.ticket} aria-hidden>{o.discountType === "percentage" ? `${o.value}%` : compact(o.value)}<small>{s.tr("GIẢM", "OFF")}</small></span>
        <span className={styles.offerBody}>
          <strong>{o.name || o.code}</strong>
          <span>
            <b className={styles.code}>{o.code}</b>
            {o.newCustomersOnly && <b className={styles.tag}>{s.tr("Khách hàng mới", "New customers")}</b>}
          </span>
          <span>
            {BigInt(o.minPurchaseVnd) > 0n ? s.tr(`Đơn từ ${s.money(o.minPurchaseVnd)}`, `Orders from ${s.money(o.minPurchaseVnd)}`) : s.tr("Không yêu cầu giá trị tối thiểu", "No minimum spend")}
            {o.discountType === "percentage" && o.maxDiscountVnd && <> · {s.tr("Giảm tối đa", "Up to")} {s.money(o.maxDiscountVnd)}</>}
            {" · "}{s.tr("HSD", "Valid until")} {shortDate(o.endsAt)}
          </span>
          {on && covers(o) && <span>{covers(o)}</span>}
        </span>
        <span className={styles.offerSide}>
          {on ? <><span className={styles.saving}>−{s.money(o.discountVnd)}</span><span className={styles.tick} aria-hidden><Check size={14} strokeWidth={3} /></span></> : <span className={styles.why}>{why(o)}</span>}
        </span>
      </label>
    );
  };
  return (
    <section className={styles.section} aria-labelledby="voucher-title">
      <header>
        <div>
          <h2 id="voucher-title">{s.tr("Mã khuyến mãi", "Promo codes")}</h2>
          <p>{usable.length
            ? s.tr("Mỗi đơn dùng được 1 mã. Mã giảm nhiều nhất đã được chọn sẵn, bạn có thể chọn mã khác hoặc bỏ chọn.", "One code per order. The code that saves the most is ticked; you can pick another or untick it.")
            : s.tr("Mỗi đơn dùng được 1 mã. Mã đủ điều kiện sẽ được chọn sẵn.", "One code per order. A code you qualify for is ticked for you.")}</p>
        </div>
        <TicketPercent aria-hidden size={26} color="var(--burgundy)" />
      </header>
      {notice && <p className={styles.swap} role="status">{notice}</p>}
      {!quote ? (
        <p className={styles.sectionNote} role="status">{quoting ? s.tr("Đang kiểm tra mã khuyến mãi…", "Checking promo codes…") : s.tr("Danh sách mã hiện sau khi tính giá.", "Codes appear once prices are calculated.")}</p>
      ) : !all.length ? (
        <div className={styles.empty}><TicketPercent aria-hidden size={20} /><div><strong>{s.tr("Hiện chưa có mã khuyến mãi", "No promo codes right now")}</strong>{s.tr("Đơn hàng được tính theo giá niêm yết.", "Your order is charged at list price.")}</div></div>
      ) : (
        <div className={styles.offers} role="group" aria-labelledby="voucher-title">
          {usable.length > 0 && <h3 className={styles.offerGroup}>{s.tr(`Dùng được cho đơn này (${usable.length})`, `Valid for this order (${usable.length})`)}</h3>}
          {usable.map(card)}
          {!usable.length && <div className={styles.empty}><TicketPercent aria-hidden size={20} /><div><strong>{s.tr("Giỏ hàng chưa đủ điều kiện dùng mã nào", "Your cart does not qualify for any code yet")}</strong>{s.tr("Xem điều kiện của từng mã bên dưới.", "See what each code needs below.")}</div></div>}
          {other.length > 0 && <h3 className={styles.offerGroup}>{s.tr(`Chưa đủ điều kiện (${other.length})`, `Not eligible yet (${other.length})`)}</h3>}
          {otherShown.map(card)}
          {other.length > 3 && <button type="button" className={styles.copy} onClick={() => setShowAll(!showAll)}>{showAll ? s.tr("Thu gọn", "Show fewer") : s.tr(`Xem thêm ${other.length - 3} mã`, `Show ${other.length - 3} more`)}</button>}
        </div>
      )}
    </section>
  );
}

/** Whether a cart line gets the chosen voucher, shown under the product. */
export function LineVoucher({ quote, variantId }: { quote: Quote | null; variantId: string }) {
  const s = useStore();
  if (!quote?.promotionCode) return null;
  const off = sum(quote.items.filter(i => i.variantId === variantId).map(i => i.voucherVnd));
  return BigInt(off) > 0n
    ? <span className={styles.applied}><Check size={13} aria-hidden />{s.tr("Được giảm", "Saves")} {s.money(off)}</span>
    : <span className={styles.notApplied}>{s.tr("Không áp dụng mã đang chọn", "Not covered by the selected code")}</span>;
}

/** Reward points and store credit, each a switch: on means use as much as the rules allow. */
export function BenefitSwitches({ quote, usePoints, useCredit, onPoints, onCredit, disabled }: {
  quote: Quote | null; usePoints: boolean; useCredit: boolean; onPoints: (v: boolean) => void; onCredit: (v: boolean) => void; disabled: boolean;
}) {
  const s = useStore();
  if (!quote) return null;
  const points = quote.availablePoints ?? 0, credit = quote.availableCreditVnd ?? "0";
  const pointsOff = sum(quote.items.map(i => i.pointsVnd));
  const row = (id: string, icon: React.ReactNode, title: string, text: string, on: boolean, can: boolean, set: (v: boolean) => void) => (
    <label className={styles.benefit} aria-disabled={!can} htmlFor={id}>
      <span className={styles.benefitIcon} aria-hidden>{icon}</span>
      <span><strong>{title}</strong><span>{text}</span></span>
      <input id={id} type="checkbox" role="switch" className={styles.switch} checked={on && can} disabled={!can || disabled} onChange={e => set(e.target.checked)} />
    </label>
  );
  return (
    <section className={styles.section} aria-labelledby="benefit-title">
      <header><div><h2 id="benefit-title">{s.tr("Điểm thưởng & số dư", "Points & store credit")}</h2></div></header>
      <div className={styles.benefits}>
        {row("use-points", <Coins size={20} />, s.tr("Dùng điểm thưởng", "Use reward points"),
          points <= 0 ? s.tr("Bạn chưa có điểm thưởng. Điểm được cộng sau mỗi đơn hàng hoàn tất.", "No points yet. You earn points on every completed order.")
            : usePoints && quote.pointsUsed > 0 ? s.tr(`Dùng ${quote.pointsUsed} / ${points} điểm, giảm ${s.money(pointsOff)}.`, `Using ${quote.pointsUsed} of ${points} points, ${s.money(pointsOff)} off.`)
              : s.tr(`Bạn có ${points} điểm (1 điểm = ${s.money(quote.pointValueVnd ?? "1000")}), dùng tối đa ${quote.maxPointsPercent ?? 5}% giá trị hàng.`, `You have ${points} points (1 point = ${s.money(quote.pointValueVnd ?? "1000")}), up to ${quote.maxPointsPercent ?? 5}% of the goods.`),
          usePoints, points > 0, onPoints)}
        {row("use-credit", <Wallet size={20} />, s.tr("Dùng số dư mua hàng", "Use store credit"),
          BigInt(credit) <= 0n ? s.tr("Bạn chưa có số dư mua hàng.", "You have no store credit.")
            : useCredit ? s.tr(`Trừ ${s.money(quote.creditVnd)} từ số dư ${s.money(credit)}.`, `${s.money(quote.creditVnd)} taken from your ${s.money(credit)} balance.`)
              : s.tr(`Số dư hiện có ${s.money(credit)}.`, `You have ${s.money(credit)}.`),
          useCredit, BigInt(credit) > 0n, onCredit)}
      </div>
    </section>
  );
}

const methodInfo: Record<PaymentMethod, { icon: React.ReactNode; vi: [string, string]; en: [string, string] }> = {
  cod: { icon: <Truck size={20} />, vi: ["Thanh toán khi nhận hàng", "Trả tiền mặt cho nhân viên giao hàng."], en: ["Cash on delivery", "Pay the courier in cash."] },
  banking: { icon: <Landmark size={20} />, vi: ["Chuyển khoản ngân hàng", "Nhận thông tin chuyển khoản sau khi đặt hàng. Vui lòng chuyển khoản trong 30 phút."], en: ["Bank transfer", "Transfer details appear once you order. Held for 30 minutes."] },
  momo: { icon: <Smartphone size={20} />, vi: ["Ví MoMo", "Thanh toán qua ví MoMo sau khi đặt hàng, trong vòng 15 phút."], en: ["MoMo wallet", "Pay from MoMo right after ordering. Held for 15 minutes."] },
  visa: { icon: <CreditCard size={20} />, vi: ["Thẻ Visa", "Nhập thông tin thẻ sau khi đặt hàng, trong vòng 15 phút."], en: ["Visa card", "Enter your card right after ordering. Held for 15 minutes."] },
};
export function methodName(method: string, locale: string) {
  const info = methodInfo[method as PaymentMethod];
  return info ? (locale === "vi" ? info.vi[0] : info.en[0]) : method;
}

export function PaymentMethods({ value, onChange, disabled }: { value: PaymentMethod; onChange: (m: PaymentMethod) => void; disabled: boolean }) {
  const s = useStore();
  return (
    <fieldset style={{ border: 0, padding: 0, margin: 0 }}>
      <legend style={{ fontWeight: 650, marginBottom: 12 }}>{s.tr("Phương thức thanh toán", "Payment method")}</legend>
      <div className={styles.methods}>
        {(Object.keys(methodInfo) as PaymentMethod[]).map(m => {
          const [title, text] = s.locale === "vi" ? methodInfo[m].vi : methodInfo[m].en;
          return (
            <label key={m} className={styles.method} data-testid={`method-${m}`}>
              <input type="radio" name="payment-method" value={m} checked={value === m} disabled={disabled} onChange={() => onChange(m)} />
              <span className={styles.benefitIcon} aria-hidden>{methodInfo[m].icon}</span>
              <span><strong>{title}</strong><span>{text}</span></span>
              <span className={styles.radio} aria-hidden />
            </label>
          );
        })}
      </div>
    </fieldset>
  );
}

/** Everything promotions take off a line. */
const lineOff = (item: Quote["items"][number]) => sum([item.saleVnd, item.orderDiscountVnd, item.voucherVnd]);

/** The whole order as it will be placed, laid out like the invoice it becomes. */
export function DraftInvoice({ quote, address, method, customer, busy, onEdit, onPlace }: {
  quote: Quote; address: Address; method: PaymentMethod; customer: string; busy: boolean; onEdit: () => void; onPlace: () => void;
}) {
  const s = useStore();
  return (
    <div className={styles.review}>
      <article className={styles.draft} aria-labelledby="draft-title">
        <header className={styles.draftHead}>
          <div>
            <h2 id="draft-title">{s.tr("Thông tin đơn hàng", "Order details")}</h2>
            <p>BotZone · {new Date().toLocaleDateString(s.locale === "vi" ? "vi-VN" : "en-GB", { day: "2-digit", month: "2-digit", year: "numeric", timeZone: "Asia/Ho_Chi_Minh" })}</p>
          </div>
          <span className={styles.stamp}>{s.tr("CHƯA ĐẶT HÀNG", "NOT PLACED YET")}</span>
        </header>
        <div className={styles.parties}>
          <div>
            <h3>{s.tr("GIAO ĐẾN", "DELIVER TO")}</h3>
            <p><strong>{address.recipient}</strong> · {address.phone}<br />{address.addressLine}, {address.ward}, {address.province}</p>
          </div>
          <div>
            <h3>{s.tr("THANH TOÁN", "PAYMENT")}</h3>
            <p><strong>{methodName(method, s.locale)}</strong><br />{s.tr("Khách hàng", "Customer")}: {customer}</p>
          </div>
        </div>
        <table className={styles.lines}>
          <thead><tr><th>{s.tr("SẢN PHẨM", "PRODUCT")}</th><th>{s.tr("SL", "QTY")}</th><th>{s.tr("ĐƠN GIÁ", "UNIT PRICE")}</th><th>{s.tr("THÀNH TIỀN", "AMOUNT")}</th></tr></thead>
          <tbody>
            {quote.items.map((item, i) => (
              <tr key={`${item.variantId}:${i}`}>
                <td>
                  {item.name}
                  {BigInt(item.careVnd) > 0n && <small>BotZone Care · +{s.money(item.careVnd)}</small>}
                  {BigInt(lineOff(item)) > 0n && <small className={styles.lineSaving}>{s.tr("Giảm giá", "Discount")} −{s.money(lineOff(item))}</small>}
                </td>
                <td>{item.quantity}</td>
                <td>{s.money((BigInt(item.grossVnd) / BigInt(Math.max(1, item.quantity))).toString())}</td>
                <td>{s.money(item.grossVnd)}</td>
              </tr>
            ))}
          </tbody>
        </table>
        <QuoteBreakdown quote={quote} className={styles.totals} />
        <div className={styles.reviewActions}>
          <p><Lock size={13} aria-hidden /> {s.tr("Giá, khuyến mãi và số lượng còn hàng sẽ được kiểm tra lại khi bạn bấm Đặt hàng.", "Prices, discounts and stock are checked again when you place the order.")}</p>
          <div>
            <Button variant="outline" disabled={busy} onClick={onEdit}>{s.tr("Sửa thông tin", "Edit details")}</Button>
            <Button disabled={busy} onClick={onPlace} data-testid="place-order">{busy ? s.tr("Đang đặt hàng…", "Placing order…") : s.tr(`Đặt hàng · ${s.money(quote.cashDueVnd)}`, `Place order · ${s.money(quote.cashDueVnd)}`)}</Button>
          </div>
        </div>
      </article>
    </div>
  );
}

const digits = (v: string) => v.replace(/\D/g, "");
export function luhn(number: string) {
  const d = digits(number);
  if (d.length < 13 || d.length > 19) return false;
  let total = 0;
  for (let i = 0; i < d.length; i++) {
    let n = Number(d[d.length - 1 - i]);
    if (i % 2) { n *= 2; if (n > 9) n -= 9; }
    total += n;
  }
  return total % 10 === 0;
}
/** The card the payment gateway declines, so a customer can see what a refusal looks like. */
export const declinedCard = "4000000000000002";

/**
 * Paying an order that waits for its money: a card form, a MoMo confirmation, or the shop's bank account. Card details
 * stay in the browser; only the outcome is recorded.
 */
export function OrderPayment({ orderId, orderNo, method, amountVnd, expiresAt, attempts, onPaid }: {
  orderId: string; orderNo: string; method: string; amountVnd: string; expiresAt: string; attempts: Row[]; onPaid: () => Promise<unknown>;
}) {
  const s = useStore();
  const [busy, setBusy] = useState(false), [error, setError] = useState(""), [declined, setDeclined] = useState(false);
  const [card, setCard] = useState({ number: "", name: "", expiry: "", cvv: "" });
  const [now, setNow] = useState(() => Date.now());
  const startKey = useRef(""), recordKey = useRef("");
  useEffect(() => { const t = setInterval(() => setNow(Date.now()), 30_000); return () => clearInterval(t); }, []);
  const left = expiresAt ? Math.max(0, Math.ceil((new Date(expiresAt).getTime() - now) / 60_000)) : null;
  async function pay(outcome: "success" | "failed") {
    setBusy(true); setError(""); setDeclined(false);
    try {
      let attempt = attempts.find(a => str(a, "status") === "pending" && str(a, "method") === method && str(a, "requestedAmountVnd", "requested_amount_vnd") === amountVnd);
      if (!attempt) {
        if (!startKey.current) startKey.current = crypto.randomUUID();
        attempt = await command<Row>("start_payment", { orderId }, startKey.current);
        startKey.current = "";
      }
      if (!recordKey.current) recordKey.current = crypto.randomUUID();
      await command("record_payment", { attemptId: str(attempt, "id", "attemptId"), outcome, amountVnd: str(attempt, "requestedAmountVnd", "requested_amount_vnd") || amountVnd }, recordKey.current);
      recordKey.current = "";
      // A refusal changes nothing on the order: the page stays, with the card filled in and the reason shown. A payment
      // reloads the order, which then no longer waits.
      if (outcome === "failed") { setDeclined(true); return; }
      s.notify(s.tr("Thanh toán thành công. Đơn hàng đang được chuẩn bị.", "Payment received. Your order is being prepared."));
      await onPaid();
    } catch (e) { setError((e as Error).message); } finally { setBusy(false); }
  }
  const expiry = /^(\d{2})\/(\d{2})$/.exec(card.expiry);
  const expiryOk = !!expiry && +expiry[1] >= 1 && +expiry[1] <= 12 && new Date(2000 + +expiry[2], +expiry[1], 1).getTime() > now;
  const cardProblem = !digits(card.number).startsWith("4") ? s.tr("Số thẻ Visa bắt đầu bằng 4.", "Visa card numbers start with 4.")
    : !luhn(card.number) ? s.tr("Số thẻ không hợp lệ, hãy kiểm tra lại.", "This card number is not valid.")
      : card.name.trim().length < 2 ? s.tr("Nhập tên in trên thẻ.", "Enter the name on the card.")
        : !expiryOk ? s.tr("Ngày hết hạn không hợp lệ (MM/YY).", "Enter a valid expiry date (MM/YY).")
          : !/^\d{3,4}$/.test(card.cvv) ? s.tr("CVV gồm 3 hoặc 4 chữ số.", "The CVV has 3 or 4 digits.") : "";
  const [touched, setTouched] = useState(false);
  return (
    <section className={styles.pay} aria-labelledby="pay-title" data-testid="order-payment">
      <header>
        <div>
          <h2 id="pay-title">{method === "banking" ? s.tr("Chuyển khoản để hoàn tất đơn", "Transfer to complete your order") : s.tr("Thanh toán đơn hàng", "Pay for your order")}</h2>
          <p>{methodName(method, s.locale)}</p>
          {left !== null && <span className={styles.deadline} style={{ marginTop: 10 }}><Clock size={14} aria-hidden />{left > 0 ? s.tr(`Giữ đơn đến ${clock(expiresAt)} · còn ${left} phút`, `Held until ${clock(expiresAt)} · ${left} min left`) : s.tr("Đã hết thời gian giữ đơn", "The hold has ended")}</span>}
        </div>
        <div className={styles.amount}>{s.money(amountVnd)}</div>
      </header>
      {method === "visa" && (
        <form noValidate onSubmit={e => { e.preventDefault(); setTouched(true); if (!cardProblem) void pay(digits(card.number) === declinedCard ? "failed" : "success"); }}>
          <p className={styles.cardBrand}><Lock size={14} aria-hidden />{s.tr("BotZone không lưu số thẻ hay CVV của bạn.", "BotZone never stores your card number or CVV.")}</p>
          <div className={styles.card}>
            <Field label={s.tr("Số thẻ", "Card number")}><Input inputMode="numeric" autoComplete="cc-number" placeholder="4xxx xxxx xxxx xxxx" value={card.number} disabled={busy} onChange={e => setCard({ ...card, number: digits(e.target.value).slice(0, 19).replace(/(\d{4})(?=\d)/g, "$1 ") })} /></Field>
            <Field label={s.tr("Tên in trên thẻ", "Name on card")}><Input autoComplete="cc-name" value={card.name} disabled={busy} onChange={e => setCard({ ...card, name: e.target.value.toUpperCase() })} /></Field>
            <Field label={s.tr("Hết hạn (MM/YY)", "Expiry (MM/YY)")}><Input inputMode="numeric" autoComplete="cc-exp" placeholder="MM/YY" value={card.expiry} disabled={busy} onChange={e => { const d = digits(e.target.value).slice(0, 4); setCard({ ...card, expiry: d.length > 2 ? `${d.slice(0, 2)}/${d.slice(2)}` : d }); }} /></Field>
            <Field label="CVV"><Input inputMode="numeric" autoComplete="cc-csc" type="password" value={card.cvv} disabled={busy} onChange={e => setCard({ ...card, cvv: digits(e.target.value).slice(0, 4) })} /></Field>
          </div>
          {touched && cardProblem && <p className={styles.declined} role="alert">{cardProblem}</p>}
          {declined && <p className={styles.declined} role="alert">{s.tr("Ngân hàng từ chối thẻ này. Hãy kiểm tra số dư hoặc dùng thẻ khác.", "Your bank declined this card. Check your balance or use another card.")}</p>}
          <div className={styles.payActions}><Button type="submit" disabled={busy || (left !== null && left <= 0)}>{busy ? s.tr("Đang xử lý…", "Processing…") : s.tr(`Thanh toán ${s.money(amountVnd)}`, `Pay ${s.money(amountVnd)}`)}</Button></div>
        </form>
      )}
      {method === "momo" && (
        <>
          <div className={styles.wallet}>
            <span className={styles.walletMark} aria-hidden>MoMo</span>
            <p>{s.tr(`Thanh toán ${s.money(amountVnd)} cho BotZone từ ví MoMo. Nội dung: ${orderNo}.`, `Pay ${s.money(amountVnd)} to BotZone from your MoMo wallet. Reference: ${orderNo}.`)}</p>
          </div>
          <div className={styles.payActions}><Button disabled={busy || (left !== null && left <= 0)} onClick={() => void pay("success")}>{busy ? s.tr("Đang xử lý…", "Processing…") : s.tr("Thanh toán bằng MoMo", "Pay with MoMo")}</Button></div>
        </>
      )}
      {method === "banking" && <BankTransfer orderNo={orderNo} amountVnd={amountVnd} />}
      {error && <p className={styles.declined} role="alert">{error}</p>}
    </section>
  );
}

function BankTransfer({ orderNo, amountVnd }: { orderNo: string; amountVnd: string }) {
  const s = useStore();
  const [copied, setCopied] = useState("");
  const copy = (key: string, text: string) => { void navigator.clipboard?.writeText(text).then(() => { setCopied(key); setTimeout(() => setCopied(""), 1600); }); };
  const rows: Array<[string, string, string, string?]> = [
    ["bank", s.tr("Ngân hàng", "Bank"), `${bankAccount.bank} · ${bankAccount.branch}`],
    ["number", s.tr("Số tài khoản", "Account number"), bankAccount.number, bankAccount.number.replace(/\s/g, "")],
    ["holder", s.tr("Chủ tài khoản", "Account holder"), bankAccount.holder],
    ["amount", s.tr("Số tiền", "Amount"), s.money(amountVnd), amountVnd],
    ["content", s.tr("Nội dung chuyển khoản", "Transfer reference"), orderNo, orderNo],
  ];
  return (
    <>
      <dl className={styles.transfer} style={{ margin: 0 }}>
        {rows.map(([key, label, value, raw]) => (
          <div key={key}>
            <dt>{label}</dt><dd>{value}</dd>
            {raw ? <button type="button" className={styles.copy} onClick={() => copy(key, raw)}>{copied === key ? <Check size={14} aria-hidden /> : <Copy size={14} aria-hidden />}{copied === key ? s.tr("Đã chép", "Copied") : s.tr("Chép", "Copy")}</button> : <span />}
          </div>
        ))}
      </dl>
      <p className={styles.sectionNote}>{s.tr("Vui lòng ghi đúng mã đơn hàng trong nội dung chuyển khoản. Đơn hàng sẽ được xác nhận khi BotZone nhận được tiền.", "Please use the order number as the transfer reference. Your order is confirmed once the payment arrives.")}</p>
    </>
  );
}
