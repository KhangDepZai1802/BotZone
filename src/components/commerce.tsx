"use client";
import { productPhoto, productPhotoStyle } from "./product-photo";
import commerceStyles from "./commerce.module.css";
import React, { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  ArrowRight,
  Check,
  Download,
  Minus,
  Plus,
  RefreshCw,
  ShieldCheck,
  ShoppingBag,
  Trash2,
  Truck,
} from "lucide-react";
import type { Address, Locale, PaymentMethod, Quote } from "@/lib/contracts";
import { api, command, useResource, useStore } from "./client";
import {
  Badge,
  Busy,
  Button,
  Empty,
  ErrorState,
  Field,
  Input,
  Money,
  Select,
  Textarea,
} from "./ui";
import { date, moneyValue, row, rows, str, type Row } from "./records";
import { EvidenceUploader } from "./evidence-uploader";
import { checkoutDraftKey, checkoutLoginHref, checkoutRequestKey, emptyAddress, pendingCheckout, readCheckoutDraft, savedAddress } from "./checkout-state";
import { BenefitSwitches, DraftInvoice, LineVoucher, OrderPayment, PaymentMethods, QuoteBreakdown, VoucherPicker, methodName } from "./checkout-parts";

function paymentLabel(value: string, locale: Locale) {
  const labels: Record<string, [string, string]> = {
    cod: ["Thanh toán khi nhận hàng", "Cash on delivery"],
    banking: ["Chuyển khoản", "Bank transfer"], momo: ["MoMo", "MoMo"], visa: ["Visa", "Visa"],
    cash_demo: ["Đã thanh toán", "Paid"], store_credit: ["Số dư cửa hàng", "Store credit"],
  };
  return labels[value]?.[locale === "vi" ? 0 : 1] ?? value;
}
function lineTypeLabel(value: string, locale: Locale) {
  const labels: Record<string, [string, string]> = {
    product: ["Sản phẩm", "Product"], warranty: ["Gói bảo hành", "Warranty plan"], shipping: ["Phí giao hàng", "Shipping"],
  };
  return labels[value]?.[locale === "vi" ? 0 : 1] ?? value;
}

export function RequireAccount({ children }: { children: React.ReactNode }) {
  const s = useStore();
  if (s.sessionLoading)
    return (
      <Busy
        text={s.tr("Đang kiểm tra phiên đăng nhập…", "Checking your session…")}
      />
    );
  if (!s.actor)
    return (
      <div className="page-wrap">
        <Empty
          title={s.tr("Chào mừng đến BotZone", "Welcome to BotZone")}
          description={s.tr(
            "Đăng nhập để tiếp tục mua sắm và theo dõi những kết nối của bạn.",
            "Sign in to continue shopping and manage your orders.",
          )}
        >
          <Link className="button button-primary" href={`/${s.locale}/login`}>
            {s.tr("Đăng nhập", "Sign in")}
            <ArrowRight />
          </Link>
        </Empty>
      </div>
    );
  return <>{children}</>;
}
export function OrderStatus({ value }: { value: string }) {
  const s = useStore();
  const map: Record<string, [string, string]> = {
    pending: ["Chờ xử lý", "Pending"],
    placed: ["Đã đặt hàng", "Placed"],
    confirmed: ["Đã xác nhận", "Confirmed"],
    shipped: ["Đã bàn giao", "Shipped"],
    delivered: ["Đã giao", "Delivered"],
    completed: ["Hoàn tất", "Completed"],
    cancelled: ["Đã hủy", "Cancelled"],
    expired: ["Hết hạn", "Expired"],
    paid: ["Đã thanh toán", "Paid"],
    unpaid: ["Chưa thu đủ", "Unpaid"],
    success: ["Thành công", "Success"],
    failed: ["Thất bại", "Failed"],
    reserved: ["Đang giữ hàng", "Reserved"],
    returned: ["Đã thu hồi", "Returned"],
    in_transit: ["Đang giao", "In transit"],
    issued: ["Đã phát hành", "Issued"],
    draft: ["Bản nháp", "Draft"],
    inspected: ["Đã kiểm định", "Inspected"],
    quoted: ["Có báo giá", "Quoted"],
    accepted: ["Đã chấp nhận", "Accepted"],
    rejected: ["Đã từ chối", "Rejected"],
    received: ["Đã tiếp nhận", "Received"],
    submitted: ["Đã gửi yêu cầu", "Submitted"],
    active: ["Có hiệu lực", "Active"],
    partially_paid: ["Đã thu một phần", "Partially paid"],
    reconciliation: ["Chờ đối soát", "Reconciliation"],
    requested: ["Đã gửi yêu cầu", "Requested"],
    approved: ["Đã duyệt", "Approved"],
    credited: ["Đã lập điều chỉnh", "Credit note issued"],
    refunded: ["Đã hoàn tiền", "Refunded"],
    contact_pending: ["Chờ liên hệ", "Awaiting contact"],
    exception: ["Cần xử lý ngoại lệ", "Exception needs review"],
    awaiting_payment: ["Chờ thanh toán", "Awaiting payment"],
    used: ["Đã sử dụng", "Used"],
    building: ["Đang tạo", "Preparing"],
    handed_off: ["Đã bàn giao vận chuyển", "Handed to carrier"],
    closed: ["Đã đóng", "Closed"],
    created: ["Đã tạo", "Created"],
    awaiting_inspection: ["Chờ kiểm định", "Awaiting inspection"],
    awaiting_owner_approval: ["Chờ chủ cửa hàng duyệt", "Awaiting owner approval"],
    finalized: ["Đã hoàn tất", "Finalized"],
    stored: ["Đã nhập kho", "Stored"],
    repairing: ["Đang sửa chữa", "Under repair"],
    repaired: ["Đã sửa chữa", "Repaired"],
    // BUG-012: "replace" starts when the warehouse finds the device cannot be repaired; the owner may still approve a
    // swap, refund or reject, and the customer read carries no approval, so this must not say "approved".
    replace: ["Không sửa được · chờ phương án", "Not repairable · awaiting resolution"],
    replaced: ["Đã thay thế", "Replaced"],
    refund: ["Đã duyệt hoàn tiền", "Refund approved"],
    consumed: ["Đã sử dụng", "Consumed"],
    released: ["Đã giải phóng", "Released"],
    part_received: ["Đã nhận một phần", "Partially received"],
    available: ["Có sẵn", "Available"],
    quarantine: ["Chờ xử lý tại kho", "Quarantined"],
    service: ["Đang bảo hành", "In service"],
    inactive: ["Không hoạt động", "Inactive"],
    processing: ["Đang xử lý", "Processing"],
    ready: ["Sẵn sàng", "Ready"],
  };
  return (
    <Badge
      tone={
        [
          "completed",
          "success",
          "paid",
          "delivered",
          "issued",
          "active",
        ].includes(value)
          ? "success"
          : ["failed", "cancelled", "rejected"].includes(value)
            ? "danger"
            : "neutral"
      }
    >
      {map[value] ? map[value][s.locale === "vi" ? 0 : 1] : value || "—"}
    </Badge>
  );
}

export function Cart({ checkout = false }: { checkout?: boolean }) {
  const s = useStore(),
    router = useRouter(),
    [quote, setQuote] = useState<Quote | null>(null),
    [usePoints, setUsePoints] = useState(false),
    [useCredit, setUseCredit] = useState(false),
    [noVoucher, setNoVoucher] = useState(false),
    [voucherNotice, setVoucherNotice] = useState(""),
    [busy, setBusy] = useState(false),
    [error, setError] = useState(""),
    [method, setMethod] = useState<PaymentMethod>("cod"),
    [address, setAddress] = useState<Address>(emptyAddress),
    [saveAddress, setSaveAddress] = useState(true),
    [draftOwner, setDraftOwner] = useState(""),
    [quoting, setQuoting] = useState(false),
    [review, setReview] = useState(false);
  const account = useResource<{ profile?: Row; addresses: Row[] }>(checkout && s.actor?.role === "customer" ? "/api/account" : null);
  const submitting = useRef(false), completed = useRef(false);
  const quoteGeneration = useRef(0), top = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (checkout && !s.sessionLoading && !s.actor) router.replace(checkoutLoginHref(s.locale));
  }, [checkout, s.sessionLoading, s.actor, s.locale, router]);
  useEffect(() => {
    if (!checkout || !s.actor || draftOwner === s.actor.id || (!account.data && !account.error)) return;
    let draft = null;
    try { draft = readCheckoutDraft(localStorage.getItem(checkoutDraftKey(s.actor.id))); } catch {}
    const initial = account.data?.addresses[0];
    setAddress(draft?.address ?? (initial ? savedAddress(initial) : { ...emptyAddress(), recipient: s.actor.name, phone: str(account.data?.profile, "phone") }));
    setMethod(draft?.method ?? "cod"); setUsePoints(!!draft?.points && draft.points !== "0"); setUseCredit(!!draft?.credit && draft.credit !== "0");
    setSaveAddress(draft?.saveAddress ?? true); setDraftOwner(s.actor.id);
  }, [checkout, s.actor, account.data, account.error, draftOwner]);
  useEffect(() => {
    if (!checkout || !s.actor || draftOwner !== s.actor.id || completed.current) return;
    try { localStorage.setItem(checkoutDraftKey(s.actor.id), JSON.stringify({ address, method, points: usePoints ? "1" : "", credit: useCredit ? "1" : "", saveAddress })); } catch {}
  }, [checkout, s.actor?.id, draftOwner, address, method, usePoints, useCredit, saveAddress]);
  useEffect(() => { setError(""); }, [s.locale]);
  // No code is typed (D150): the server applies the best running offer unless the customer picked one, or none.
  const chosenCode = noVoucher ? "" : s.promotionCode;
  const request = { items: s.cart, promotionCode: chosenCode, autoPromotion: !noVoucher && !chosenCode, usePoints: checkout && usePoints, useCredit: checkout && useCredit };
  const currentInput = `${s.actor?.id}:${s.locale}:${JSON.stringify(request)}`;
  const latestInput = useRef(currentInput);
  latestInput.current = currentInput;
  function quoteFailed(e: unknown) {
    const failure = e as Error & { code?: string };
    if (chosenCode && (failure.code === "PROMO_INVALID" || failure.code === "PROMO_LIMIT")) {
      setVoucherNotice(s.tr(`Mã ${chosenCode} không còn dùng được cho giỏ hàng này. Hệ thống đã chọn mã phù hợp khác.`, `Code ${chosenCode} no longer applies to this cart, so another code was picked.`));
      s.setPromotionCode("");
      return;
    }
    setError(failure.message);
  }
  useEffect(() => {
    setQuote(null);
    setReview(false);
    setError("");
    const generation = ++quoteGeneration.current;
    if (s.actor?.role !== "customer" || !s.cart.length || (checkout && draftOwner !== s.actor.id)) { setQuoting(false); return; }
    setQuoting(true);
    const timer = setTimeout(async () => {
      try {
        const data = await api<Quote>("/api/quote", request);
        if (generation === quoteGeneration.current && latestInput.current === currentInput) setQuote(data);
      } catch (e) {
        if (generation === quoteGeneration.current && latestInput.current === currentInput) quoteFailed(e);
      } finally {
        if (generation === quoteGeneration.current && latestInput.current === currentInput) setQuoting(false);
      }
    }, 350);
    return () => { clearTimeout(timer); ++quoteGeneration.current; };
  }, [currentInput, checkout, draftOwner]);
  useEffect(() => {
    setReview(false);
  }, [address, method, saveAddress]);
  useEffect(() => {
    top.current?.scrollIntoView({ behavior: "instant", block: "start" });
  }, [review]);
  const find = (id: string) => {
    for (const p of s.products) {
      const v = p.variants.find((x) => x.id === id);
      if (v) return { p, v };
    }
    return null;
  };
  const names = new Map(s.cart.map(item => [item.variantId, find(item.variantId)?.p.name ?? ""]));
  const estimated = s.cart.reduce((total, item) => {
    const info = find(item.variantId);
    return info ? total + (BigInt(info.v.priceVnd) + (item.care ? BigInt(info.v.careFeeVnd ?? "0") : 0n)) * BigInt(item.quantity) : total;
  }, 0n).toString();
  const completeEstimate = s.cart.every(item => !!find(item.variantId));
  function chooseVoucher(code: string) {
    setVoucherNotice("");
    if (code === "none") { setNoVoucher(true); return; }
    setNoVoucher(false);
    s.setPromotionCode(code);
  }
  async function price() {
    if (!s.actor) { router.push(checkoutLoginHref(s.locale)); return null; }
    setBusy(true);
    setError("");
    const generation = ++quoteGeneration.current;
    setQuoting(false);
    try {
      const data = await api<Quote>("/api/quote", request);
      if (generation !== quoteGeneration.current || currentInput !== latestInput.current) return null;
      setQuote(data);
      await command("save_cart", { items: s.cart, promotionCode: chosenCode });
      return data;
    } catch (e) {
      quoteFailed(e);
      return null;
    } finally {
      setBusy(false);
    }
  }
  async function place() {
    if (!quote || !s.actor || !review || submitting.current) return;
    submitting.current = true;
    setBusy(true);
    setError("");
    try {
      // The quote's own figures, so the server rebuilds exactly the invoice the customer just read.
      const input = {
        items: s.cart, promotionCode: quote.promotionCode ?? "", points: quote.pointsUsed,
        creditVnd: quote.creditVnd, quoteHash: quote.quoteHash, address, method, saveAddress,
      };
      let pending = null;
      try { pending = pendingCheckout(localStorage.getItem(checkoutRequestKey(s.actor.id)), input); } catch {}
      const request = pending ?? { key: crypto.randomUUID(), input };
      try { localStorage.setItem(checkoutRequestKey(s.actor.id), JSON.stringify(request)); } catch {}
      const result = await command<{ orderId: string; orderNo: string }>("place_order", request.input, request.key);
      completed.current = true;
      try { localStorage.removeItem(checkoutDraftKey(s.actor.id)); localStorage.removeItem(checkoutRequestKey(s.actor.id)); } catch {}
      s.setCart([]);
      s.setPromotionCode("");
      router.push(`/${s.locale}/orders/${result.orderId}`);
    } catch (e) {
      setError((e as Error).message);
      const failure = e as Error & { code?: string; status?: number };
      if (failure.code === "QUOTE_CHANGED" || failure.code === "STOCK_CONFLICT" || failure.code?.startsWith("PROMO_")) { setQuote(null); setReview(false); if (failure.code?.startsWith("PROMO_")) s.setPromotionCode(""); }
      if (failure.status === 401) { await s.refreshSession(); router.replace(checkoutLoginHref(s.locale)); }
    } finally {
      submitting.current = false;
      setBusy(false);
    }
  }
  if (s.catalogueLoading || (checkout && (s.sessionLoading || !s.actor || (s.actor.role === "customer" && draftOwner !== s.actor.id))))
    return <Busy text={s.tr("Đang tải giỏ hàng…", "Loading your bag…")} />;
  const steps = (
    <nav className={commerceStyles.steps} aria-label={s.tr("Tiến trình mua hàng", "Shopping progress")}>
      <Link href={`/${s.locale}/cart`} aria-current={!checkout ? "step" : undefined}><ShoppingBag size={18} />{s.tr("Giỏ hàng", "Shopping bag")}</Link>
      <span aria-current={checkout && !review ? "step" : undefined}><Truck size={18} />{s.tr("Giao hàng & thanh toán", "Delivery & payment")}</span>
      <span aria-current={review ? "step" : undefined}><Check size={18} />{s.tr("Xem lại & đặt hàng", "Review & place order")}</span>
    </nav>
  );
  if (checkout && review && quote && s.actor)
    return (
      <div ref={top} className={`page-wrap ${commerceStyles.shoppingPage}`} style={{ scrollMarginTop: 100 }}>
        <div className="page-heading">
          <div>
            <span className="eyebrow">{s.tr("XEM LẠI ĐƠN HÀNG", "REVIEW YOUR ORDER")}</span>
            <h1>{s.tr("Xác nhận đơn hàng", "Confirm your order")}</h1>
            <p>{s.tr("Vui lòng kiểm tra lại thông tin. Đơn hàng chỉ được tạo khi bạn bấm Đặt hàng.", "Please check the details. Your order is only placed when you press Place order.")}</p>
          </div>
        </div>
        {steps}
        <DraftInvoice quote={quote} address={address} method={method} customer={s.actor.name} busy={busy || quoting}
          onEdit={() => setReview(false)} onPlace={() => void place()} />
        {error && <div style={{ maxWidth: 980, margin: "20px auto 0" }}><ErrorState message={error} /></div>}
      </div>
    );
  return (
    <div ref={top} className={`page-wrap ${commerceStyles.shoppingPage}`} style={{ scrollMarginTop: 100 }}>
      <div className="page-heading">
        <div>
          <span className="eyebrow">
            {checkout ? s.tr("THANH TOÁN", "CHECKOUT") : s.tr("GIỎ HÀNG", "CART")}
          </span>
          <h1>
            {checkout
              ? s.tr("Hoàn tất đơn hàng", "Complete your order")
              : s.tr("Giỏ hàng của bạn", "Your cart")}
          </h1>
          <p>
            {s.tr(
              "Giá, khuyến mãi và phí giao hàng được cập nhật theo giỏ hàng.",
              "Prices, promo codes and delivery fees update with your cart.",
            )}
          </p>
        </div>
        <Link className="text-link" href={`/${s.locale}/products`}>
          {s.tr("Tiếp tục mua sắm", "Continue shopping")}
          <ArrowRight size={15} />
        </Link>
      </div>
      {steps}
      {!s.cart.length ? (
        <Empty
          title={s.tr("Giỏ hàng đang trống", "Your cart is empty")}
          description={s.tr(
            "Bạn chưa thêm sản phẩm nào vào giỏ hàng.",
            "You have not added anything to your cart yet.",
          )}
        >
          <Link
            className="button button-primary"
            href={`/${s.locale}/products`}
          >
            {s.tr("Xem sản phẩm", "Browse products")}
          </Link>
        </Empty>
      ) : (
        <div className={`two-column ${commerceStyles.shoppingColumns}`}>
          <div className="stack">
            <section className={commerceStyles.bagItems}>
              <h2>{s.tr("Sản phẩm đã chọn", "Selected products")} <span>({s.cart.reduce((n, x) => n + x.quantity, 0)})</span></h2>
              {s.cart.map((item, index) => {
                const info = find(item.variantId);
                const photo = info ? productPhoto(info.p, info.v) : undefined;
                return (
                  <div
                    className="cart-line"
                    key={`${item.variantId}:${item.care}`}
                  >
                    <div className="cart-image">
                    {photo?.path ? <img
                      src={photo.path}
                      alt={photo.alt}
                      style={productPhotoStyle(photo)}
                      loading="lazy" decoding="async" width={100} height={100}
                    /> : null}
                    </div>
                    <div>
                      <h3>
                        {info?.p.name ??
                          s.tr(
                            "Sản phẩm không còn hiển thị",
                            "Product no longer available",
                          )}
                      </h3>
                      <p>
                        {info
                          ? Object.values(info.v.optionLabels ?? info.v.options).join(" · ")
                          : item.variantId}
                      </p>
                      <LineVoucher quote={quote} variantId={item.variantId} />
                      {info?.v.careFeeVnd && <label className={commerceStyles.careChoice}>
                        <input type="checkbox" checked={item.care} disabled={busy} onChange={e => {
                          const care = e.target.checked;
                          const other = s.cart.findIndex((x, i) => i !== index && x.variantId === item.variantId && x.care === care);
                          s.setCart(other < 0 ? s.cart.map((x, i) => i === index ? { ...x, care } : x) : s.cart.filter((_, i) => i !== index).map(x => x.variantId === item.variantId && x.care === care ? { ...x, quantity: x.quantity + item.quantity } : x));
                        }} />BotZone Care · +{s.money(info.v.careFeeVnd)}{s.tr(" / sản phẩm", " / item")}
                      </label>}
                      {(!info || !info.v.active || s.cart.filter(x => x.variantId === item.variantId).reduce((n, x) => n + x.quantity, 0) > info.v.available) && <p className={commerceStyles.stockError}>{s.tr("Sản phẩm đã hết hàng hoặc không đủ số lượng. Vui lòng giảm số lượng hoặc xóa khỏi giỏ.", "This item is out of stock or not enough is left. Lower the quantity or remove it.")}</p>}
                      <div className="quantity">
                        <button
                          aria-label={s.tr("Giảm số lượng", "Decrease quantity")}
                          disabled={item.quantity <= 1 || busy}
                          onClick={() => s.setCart(s.cart.map((x, i) => i === index ? { ...x, quantity: x.quantity - 1 } : x))}
                        >
                          <Minus size={12} />
                        </button>
                        <span>{item.quantity}</span>
                        <button
                          aria-label={s.tr("Tăng số lượng", "Increase quantity")}
                          disabled={
                            busy || !info?.v.active || s.cart.filter(x => x.variantId === item.variantId).reduce((n, x) => n + x.quantity, 0) >= (info?.v.available ?? 0)
                          }
                          onClick={() => s.setCart(s.cart.map((x, i) => i === index ? { ...x, quantity: x.quantity + 1 } : x))}
                        >
                          <Plus size={12} />
                        </button>
                      </div>
                      <Button
                        size="icon"
                        variant="ghost"
                        disabled={busy}
                        aria-label={s.tr("Xóa sản phẩm", "Remove item")}
                        onClick={() => s.setCart(s.cart.filter((_, i) => i !== index))}
                      >
                        <Trash2 size={14} />
                      </Button>
                    </div>
                    <div className="cart-price">
                      {info
                        ? s.money(((BigInt(info.v.priceVnd) + (item.care ? BigInt(info.v.careFeeVnd ?? "0") : 0n)) * BigInt(item.quantity)).toString())
                        : "—"}
                    </div>
                  </div>
                );
              })}
            </section>
            {s.actor?.role === "customer" && (
              <VoucherPicker quote={quote} quoting={quoting} chosen={noVoucher ? "none" : chosenCode} onChoose={chooseVoucher}
                names={names} disabled={busy} notice={voucherNotice} />
            )}
            {checkout && <BenefitSwitches quote={quote} usePoints={usePoints} useCredit={useCredit} onPoints={setUsePoints} onCredit={setUseCredit} disabled={busy} />}
            {checkout && account.error && <ErrorState message={account.error} retry={account.refresh} />}
            {checkout && s.actor && (
              <form
                id="checkout-form"
                className="panel form-stack"
                onSubmit={async (e) => {
                  e.preventDefault();
                  const result = await price();
                  if (result) setReview(true);
                }}
              >
                <h3>{s.tr("Thông tin giao hàng", "Delivery details")}</h3>
                {!!account.data?.addresses.length && <Field label={s.tr("Địa chỉ đã lưu", "Saved address")}>
                  <Select disabled={busy} value={str(account.data.addresses.find(item => JSON.stringify(savedAddress(item)) === JSON.stringify(address)), "id")} onChange={e => {
                    const item = account.data?.addresses.find(item => str(item, "id") === e.target.value);
                    setAddress(item ? savedAddress(item) : { ...emptyAddress(), recipient: s.actor?.name ?? "", phone: str(account.data?.profile, "phone") });
                  }}>
                    <option value="">{s.tr("Nhập địa chỉ khác", "Use another address")}</option>
                    {account.data.addresses.map(item => <option key={str(item, "id")} value={str(item, "id")}>{str(item, "recipient")} · {str(item, "addressLine", "address_line")}</option>)}
                  </Select>
                </Field>}
                <div className="form-grid">
                  {(
                    [
                      ["recipient", "Người nhận", "Recipient"],
                      ["phone", "Số điện thoại", "Phone number"],
                      ["province", "Tỉnh / Thành phố", "Province / City"],
                      ["ward", "Phường / Xã", "Ward"],
                      ["addressLine", "Số nhà, tên đường", "Street address"],
                    ] as const
                  ).map(([key, vi, en]) => (
                    <Field key={key} label={s.tr(vi, en)}>
                      <Input
                        required
                        disabled={busy}
                        minLength={2}
                        maxLength={key === "phone" ? 20 : 300}
                        pattern={key === "phone" ? "\\+?[0-9][0-9 .\\(\\)\\-]{8,19}" : undefined}
                        type={key === "phone" ? "tel" : "text"}
                        autoComplete={key === "recipient" ? "name" : key === "phone" ? "tel" : key === "addressLine" ? "street-address" : "off"}
                        value={address[key]}
                        onChange={(e) => setAddress({ ...address, [key]: e.target.value })}
                      />
                    </Field>
                  ))}
                  <Field label={s.tr("Quốc gia", "Country")}>
                    <Input value={s.tr("Việt Nam", "Vietnam")} readOnly tabIndex={-1} />
                  </Field>
                </div>
                <label className="checkbox-row"><input type="checkbox" checked={saveAddress} disabled={busy} onChange={e => setSaveAddress(e.target.checked)} />{s.tr("Lưu địa chỉ này cho lần mua sau", "Save this address for next time")}</label>
                <PaymentMethods value={method} onChange={setMethod} disabled={busy} />
              </form>
            )}
            {error && <ErrorState message={error} />}
          </div>
          <aside aria-label={s.tr("Tóm tắt đơn hàng", "Order summary")} className={`panel summary-panel ${commerceStyles.orderSummary}`}>
            <h2>{s.tr("Tóm tắt đơn hàng", "Order summary")}</h2>
            <p className="help-text" role="status">{quoting ? s.tr("Đang cập nhật giá…", "Updating prices…") : quote ? s.tr("Đã cập nhật giá, khuyến mãi và phí giao hàng", "Prices, discounts and delivery updated") : s.tr("Tạm tính", "Estimate")}</p>
            {quote ? (
              <QuoteBreakdown quote={quote} />
            ) : (
              <><div className="summary-line summary-total"><span>{s.tr("Tạm tính", "Subtotal")}</span><strong>{completeEstimate ? s.money(estimated) : "—"}</strong></div><p className="help-text">
                {s.actor ? s.tr("Đã gồm gói BotZone Care (nếu có). Khuyến mãi và phí giao hàng hiển thị sau khi tính giá.", "Includes BotZone Care if chosen. Discounts and delivery show once prices are calculated.") : s.tr(
                  "Đã gồm gói BotZone Care (nếu có). Đăng nhập để xem mã khuyến mãi và tổng tiền cần thanh toán.",
                  "Includes BotZone Care if chosen. Sign in to see promo codes and your total.",
                )}
              </p></>
            )}
            {checkout ? (
              <Button type="submit" form="checkout-form" disabled={busy || quoting || !quote} data-testid="review-order">
                {busy ? s.tr("Đang kiểm tra…", "Checking…") : s.tr("Xem lại đơn hàng", "Review order")}
                <ArrowRight />
              </Button>
            ) : (
              <Link
                className="button button-primary"
                href={s.actor ? `/${s.locale}/checkout` : checkoutLoginHref(s.locale)}
              >
                {s.tr("Tiến hành thanh toán", "Proceed to checkout")}
                <ArrowRight />
              </Link>
            )}
            <p className="help-text" style={{ marginTop: 18 }}>
              {checkout
                ? s.tr("Bạn sẽ được xem lại toàn bộ đơn hàng trước khi đặt.", "You can review the whole order before placing it.")
                : s.tr("Giá và số lượng còn hàng sẽ được kiểm tra lại khi đặt hàng.", "Prices and stock are checked again when you order.")}
            </p>
          </aside>
        </div>
      )}
    </div>
  );
}

export { AuthPage } from "./auth-page";

export function Orders() {
  const s = useStore(),
    data = useResource<{ orders: Row[] }>(s.actor ? "/api/orders" : null);
  return (
    <RequireAccount>
      <div className="page-wrap">
        <div className="page-heading">
          <div>
            <span className="eyebrow">{s.tr("ĐƠN HÀNG CỦA BẠN", "YOUR ORDERS")}</span>
            <h1>{s.tr("Những lựa chọn của bạn.", "Your next chapters.")}</h1>
          </div>
          <Button variant="outline" onClick={() => void data.refresh()}>
            <RefreshCw />
            {s.tr("Làm mới", "Refresh")}
          </Button>
        </div>
        {data.error ? (
          <ErrorState message={data.error} retry={data.refresh} />
        ) : data.loading ? (
          <Busy />
        ) : data.data?.orders.length ? (
          data.data.orders.map((o) => (
            <Link
              className="order-card"
              key={str(o, "id")}
              href={`/${s.locale}/orders/${str(o, "id")}`}
            >
              <div>
                <h3>{str(o, "orderNo", "order_no")}</h3>
                <p>{date(str(o, "createdAt", "created_at"), s.locale)}</p>
              </div>
              <div className="actions">
                <OrderStatus value={str(o, "orderStatus", "order_status")} />
                <strong>
                  <Money value={moneyValue(o, "totalVnd", "total_vnd")} />
                </strong>
                <ArrowRight size={17} />
              </div>
            </Link>
          ))
        ) : (
          <Empty title={s.tr("Bạn chưa có đơn hàng", "No orders yet")}>
            <Link
              className="button button-primary"
              href={`/${s.locale}/products`}
            >
              {s.tr("Khám phá sản phẩm", "Explore products")}
            </Link>
          </Empty>
        )}
      </div>
    </RequireAccount>
  );
}

type OrderData = {
  order: Row;
  items: Row[];
  units: Row[];
  attempts: Row[];
  receipts: Row[];
  shipments: Row[];
  invoice: Row | null;
  events?: Row[];
  refunds?: Row[];
};
export function OrderDetail({ id }: { id: string }) {
  const s = useStore(),
    data = useResource<OrderData>(s.actor ? `/api/orders/${id}` : null),
    [busy, setBusy] = useState(false),
    [error, setError] = useState(""),
    [returning, setReturning] = useState(false),
    [returnSent, setReturnSent] = useState(false),
    [reason, setReason] = useState("defective"),
    [unitIds, setUnitIds] = useState<string[]>([]),
    [evidenceIds, setEvidenceIds] = useState<string[]>([]),
    [uploadingEvidence, setUploadingEvidence] = useState(false),
    [actual, setActual] = useState("");
  useEffect(() => { setError(""); }, [s.locale, id]);
  const cancelKey = useRef(""),
    returnKey = useRef("");
  const d = data.data,
    o = d?.order,
    method = str(o, "paymentMethod", "payment_method"),
    status = str(o, "orderStatus", "order_status");
  const cashPaid = (d?.receipts ?? []).some(x => str(x, "tenderKind", "tender_kind") === "cash_demo");
  const cashDue = (d?.units ?? []).reduce((n, u) => n + BigInt(moneyValue(u, "cashPlannedVnd", "cash_planned_vnd")), 0n).toString();
  // A prepaid order waits for its money before the shop confirms it: show how to pay first (D146).
  const awaitingPayment = !!d && status === "pending" && method !== "cod" && !cashPaid && BigInt(cashDue) > 0n;
  // Delivered means the parcel reached the customer: a cash-on-delivery order stays "handed off" until the courier's
  // cash is recorded, yet the customer may already return it. The window follows the order's own policy (server rule).
  const deliveredAt = str(o, "deliveredAt", "delivered_at");
  const returnDays = Math.min(60, Math.max(1, Number(row(o?.policySnapshot ?? o?.policy_snapshot)?.returnDays ?? 14) || 14));
  const returnUntil = deliveredAt ? new Date(new Date(deliveredAt).getTime() + returnDays * 86_400_000) : null;
  const delivered = !!deliveredAt && !["cancelled", "expired"].includes(status);
  const canReturn = delivered && !!returnUntil && returnUntil.getTime() > Date.now();
  async function act(name: string, input: unknown, key?: string) {
    setBusy(true);
    setError("");
    try {
      const result = await command<Row>(name, input, key);
      await data.refresh();
      return result;
    } catch (e) {
      setError((e as Error).message);
      return null;
    } finally {
      setBusy(false);
    }
  }
  async function requestReturn(e: React.FormEvent) {
    e.preventDefault();
    if (uploadingEvidence) return;
    const grouped = new Map<string, string[]>();
    for (const u of d?.units ?? []) {
      if (unitIds.includes(str(u, "id"))) {
        const key = str(u, "orderItemId", "order_item_id");
        grouped.set(key, [...(grouped.get(key) ?? []), str(u, "id")]);
      }
    }
    if (!grouped.size) {
      setError(
        s.tr("Chọn ít nhất một đơn vị hàng.", "Select at least one item."),
      );
      return;
    }
    if (!returnKey.current) returnKey.current = crypto.randomUUID();
    const result = await act(
      "request_return",
      {
        orderId: id,
        reason,
        evidenceIds,
        items: [...grouped].map(([orderItemId, ids]) => ({
          orderItemId,
          unitIds: ids,
          actualReceivedIdentifier:
            reason === "wrong_item" ? actual : undefined,
        })),
      },
      returnKey.current,
    );
    if (result) {
      setReturning(false);
      setReturnSent(true);
      setUnitIds([]);
      s.notify(s.tr("Đã gửi yêu cầu trả hàng.", "Return request submitted."));
    }
  }
  return (
    <RequireAccount>
      <div className={`page-wrap ${commerceStyles.detailPage}`}>
        <div className="breadcrumb">
          <Link href={`/${s.locale}/orders`}>{s.tr("Đơn hàng", "Orders")}</Link>
          <span>/</span>
          <span>{str(o, "orderNo", "order_no") || id}</span>
        </div>
        {data.loading ? (
          <Busy />
        ) : data.error ? (
          <ErrorState message={data.error} retry={data.refresh} />
        ) : (
          d && (
            <>
              <div className="page-heading">
                <div>
                  <span className="eyebrow">{s.tr("ĐƠN HÀNG CỦA BẠN", "YOUR ORDER")}</span>
                  <h1 style={{ fontSize: 38 }}>
                    {str(o, "orderNo", "order_no")}
                  </h1>
                  <p>{date(str(o, "createdAt", "created_at"), s.locale)}</p>
                </div>
                <div className="actions">
                  <OrderStatus value={status === "handed_off" && deliveredAt ? "delivered" : status} />
                  <Button variant="outline" onClick={() => void data.refresh()}>
                    <RefreshCw />
                    {s.tr("Làm mới", "Refresh")}
                  </Button>
                </div>
              </div>
              {status === "pending" && <div className="notice success" role="status" style={{ marginBottom: 24 }}><Check aria-hidden /><p>{awaitingPayment ? s.tr("Đặt hàng thành công. Hoàn tất thanh toán bên dưới để BotZone chuẩn bị đơn cho bạn.", "Order placed. Finish paying below so we can prepare it.") : s.tr("Đặt hàng thành công. BotZone đã tiếp nhận đơn của bạn. Bạn có thể theo dõi trạng thái tại đây.", "Order placed successfully. BotZone has received your order. Track its progress here.")}</p></div>}
              <div className={`two-column ${commerceStyles.detailColumns}`}>
                <div className="stack">
                  {awaitingPayment && (
                    <OrderPayment orderId={id} orderNo={str(o, "orderNo", "order_no")} method={method} amountVnd={cashDue}
                      expiresAt={str(o, "expiresAt", "expires_at")} attempts={d.attempts} onPaid={data.refresh} />
                  )}
                  <div className="panel">
                    <h3>{s.tr("Trong đơn hàng của bạn", "In your order")}</h3>
                    <LineItems items={d.items} />
                  </div>
                  <div className="panel">
                    <h3>{s.tr("Hành trình giao hàng", "Delivery journey")}</h3>
                    {d.shipments.length ? (
                      <div className="timeline">
                        {d.shipments.map((x) => (
                          <div className="timeline-item" key={str(x, "id")}>
                            <strong>
                              {str(x, "trackingNo", "tracking_no")}
                            </strong>
                            <div>
                              <OrderStatus value={str(x, "status")} />
                            </div>
                            <p>
                              {date(
                                str(
                                  x,
                                  "updatedAt",
                                  "updated_at",
                                  "createdAt",
                                  "created_at",
                                ),
                                s.locale,
                              )}
                            </p>
                          </div>
                        ))}
                      </div>
                    ) : (
                      <p>
                        {status === "cancelled"
                          ? s.tr("Đơn đã hủy nên sẽ không được giao.", "This order was cancelled, so it will not be shipped.")
                          : status === "expired"
                            ? s.tr("Đơn đã hết hạn thanh toán nên sẽ không được giao.", "The payment window for this order has ended, so it will not be shipped.")
                            : status === "reconciliation"
                              ? s.tr(
                                  "Khoản thanh toán đến sau khi đơn hết hạn. BotZone đang đối soát để hoàn lại cho bạn; đơn sẽ không được giao.",
                                  "Your payment arrived after the order expired. BotZone is reconciling it to refund you; this order will not be shipped.",
                                )
                              : s.tr(
                                  "Đơn đang được chuẩn bị. Vận đơn sẽ xuất hiện sau khi bàn giao.",
                                  "Your order is being prepared. Tracking appears after handoff.",
                                )}
                      </p>
                    )}
                  </div>
                  {!d.invoice && !["cancelled", "expired", "reconciliation"].includes(status) && <div className="panel"><h3>{s.tr("Hóa đơn của bạn", "Your invoice")}</h3><p>{s.tr("Hóa đơn sẽ có tại đây khi đơn hàng được bàn giao vận chuyển. Khi phát hành, bạn có thể xem và tải PDF hoặc Excel.", "Your invoice will appear here after the order is handed to the carrier. Once issued, you can view it and download PDF or Excel.")}</p></div>}
                  {d.invoice && (
                    <div className="panel row">
                      <div>
                        <h3 style={{ marginBottom: 8 }}>
                          {s.tr("Hóa đơn của bạn", "Your invoice")}
                        </h3>
                        <p>{str(d.invoice, "invoiceNo", "invoice_no")}</p>
                      </div>
                      <Link
                        className="button button-outline"
                        href={`/${s.locale}/invoices/${str(d.invoice, "id")}`}
                      >
                        {s.tr("Xem hóa đơn", "View invoice")}
                        <ArrowRight size={16} />
                      </Link>
                    </div>
                  )}
                  {returning && (
                    <form className="panel form-stack" onSubmit={requestReturn}>
                      <h3>{s.tr("Yêu cầu trả hàng", "Request a return")}</h3>
                      <p className="help-text">
                        {s.tr(
                          "Trong 14 ngày từ khi giao thành công, chỉ hàng lỗi hoặc giao sai. Hoàn theo giá trị và nguồn thanh toán đã phân bổ.",
                          "Within 14 days of delivery, for faulty or incorrect items. Refunds follow the original amounts and payment sources.",
                        )}
                      </p>
                      <Field label={s.tr("Lý do", "Reason")}>
                        <Select
                          value={reason}
                          onChange={(e) => {
                            setReason(e.target.value);
                            returnKey.current = "";
                          }}
                        >
                          <option value="defective">
                            {s.tr("Hàng lỗi", "Faulty item")}
                          </option>
                          <option value="wrong_item">
                            {s.tr("Giao sai hàng", "Incorrect item")}
                          </option>
                        </Select>
                      </Field>
                      {d.units
                        .filter((u) =>
                          d.items.some(
                            (i) =>
                              str(i, "id") ===
                                str(u, "orderItemId", "order_item_id") &&
                              str(i, "lineType", "line_type") === "product",
                          ),
                        )
                        .map((u) => (
                          <label className="checkbox-row" key={str(u, "id")}>
                            <input
                              type="checkbox"
                              checked={unitIds.includes(str(u, "id"))}
                              onChange={(e) => {
                                setUnitIds(
                                  e.target.checked
                                    ? [...unitIds, str(u, "id")]
                                    : unitIds.filter((x) => x !== str(u, "id")),
                                );
                                returnKey.current = "";
                              }}
                            />
                            {str(
                              row(
                                d.items.find(
                                  (item) =>
                                    str(item, "id") ===
                                    str(u, "orderItemId", "order_item_id"),
                                )?.snapshot,
                              ),
                              "name",
                              "productName",
                              "sku",
                            ) ||
                              str(u, "name", "sku") ||
                              s.tr("Sản phẩm", "Product")}{" "}
                            · #{str(u, "unitOrdinal", "unit_ordinal")} ·{" "}
                            <Money
                              value={moneyValue(
                                u,
                                "netAmountVnd",
                                "net_amount_vnd",
                              )}
                            />
                          </label>
                        ))}
                      {reason === "wrong_item" && (
                        <Field
                          label={s.tr(
                            "Mã / mô tả món thực nhận",
                            "Identifier / description of the item received",
                          )}
                        >
                          <Input
                            value={actual}
                            onChange={(e) => {
                              setActual(e.target.value);
                              returnKey.current = "";
                            }}
                          />
                        </Field>
                      )}
                      <EvidenceUploader
                        referenceType="order"
                        referenceId={id}
                        onBusyChange={setUploadingEvidence}
                        onChange={(ids) => {
                          setEvidenceIds(ids);
                          returnKey.current = "";
                        }}
                      />
                      <Button
                        type="submit"
                        disabled={busy || uploadingEvidence}
                      >
                        {s.tr("Gửi yêu cầu", "Submit request")}
                      </Button>
                    </form>
                  )}
                </div>
                <aside className="stack">
                  <div className="panel summary-panel">
                    <h3>{s.tr("Thanh toán", "Payment")}</h3>
                    <div className="summary-line">
                      <span>{s.tr("Phương thức", "Method")}</span>
                      <strong>{methodName(method, s.locale)}</strong>
                    </div>
                    <div className="summary-line summary-total">
                      <span>{s.tr("Tổng đơn", "Order total")}</span>
                      <Money value={moneyValue(o, "totalVnd", "total_vnd")} />
                    </div>
                    {d.receipts.map((x) => (
                      <div className="summary-line" key={str(x, "id")}>
                        <span>
                          {str(x, "tenderKind", "tender_kind") === "store_credit"
                            ? s.tr("Đã dùng số dư", "Store credit used")
                            : method === "cod" ? s.tr("Đã thu khi giao", "Collected on delivery") : s.tr("Đã thanh toán", "Paid")}
                        </span>
                        <Money value={moneyValue(x, "amountVnd", "amount_vnd")} />
                      </div>
                    ))}
                    {!cashPaid && BigInt(cashDue) > 0n && !["cancelled", "expired"].includes(status) && (
                      <div className="summary-line">
                        <strong>{method === "cod" ? s.tr("Trả khi nhận hàng", "Due on delivery") : s.tr("Chưa thanh toán", "Not paid yet")}</strong>
                        <strong><Money value={cashDue} /></strong>
                      </div>
                    )}
                    {(d.refunds ?? [])
                      .filter((x) => str(x, "status") === "completed")
                      .map((x) => (
                        <div className="summary-line" key={str(x, "id")}>
                          <span>{s.tr("Đã hoàn tiền", "Refunded")}</span>
                          <Money value={moneyValue(x, "amountVnd", "amount_vnd")} />
                        </div>
                      ))}
                  </div>
                  <div className="panel">
                    <h3>{s.tr("Địa chỉ giao hàng", "Delivery address")}</h3>
                    <AddressDisplay
                      address={row(o?.addressSnapshot ?? o?.address_snapshot)}
                    />
                  </div>
                  <div className="actions">
                    {[
                      "placed",
                      "pending",
                      "confirmed",
                      "awaiting_payment",
                    ].includes(status) && (
                      <Button
                        variant="outline"
                        disabled={busy}
                        onClick={() => {
                          if (
                            confirm(
                              s.tr("Hủy đơn hàng này?", "Cancel this order?"),
                            )
                          ) {
                            if (!cancelKey.current)
                              cancelKey.current = crypto.randomUUID();
                            void act(
                              "cancel_order",
                              { orderId: id },
                              cancelKey.current,
                            );
                          }
                        }}
                      >
                        {s.tr("Hủy đơn hàng", "Cancel order")}
                      </Button>
                    )}
                    {canReturn && (
                      <Button
                        variant="outline"
                        onClick={() => setReturning(!returning)}
                      >
                        {s.tr("Yêu cầu trả hàng", "Request return")}
                      </Button>
                    )}
                  </div>
                  {returnSent && (
                    <p className="help-text" role="status">
                      {s.tr("Yêu cầu trả hàng đã được gửi. Theo dõi tiến độ tại ", "Your return request was sent. Follow it in ")}
                      <Link className="text-link" href={`/${s.locale}/account?tab=returns`}>{s.tr("Tài khoản › Trả hàng", "Account › Returns")}</Link>.
                    </p>
                  )}
                  {canReturn && returnUntil && (
                    <p className="help-text">
                      {s.tr(`Có thể yêu cầu trả hàng lỗi hoặc giao sai đến hết ngày ${returnUntil.toLocaleDateString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })}.`, `Faulty or incorrect items can be returned until ${returnUntil.toLocaleDateString("en-GB", { timeZone: "Asia/Ho_Chi_Minh" })}.`)}
                    </p>
                  )}
                  {delivered && (
                    <p className="help-text" data-testid="standard-warranty-note">
                      {s.tr(
                        "Máy lỗi trong thời hạn bảo hành tiêu chuẩn: mang tới cửa hàng hoặc liên hệ BotZone. Gói Care (nếu có) bắt đầu sau thời hạn đó, gửi yêu cầu tại trang BotZone Care.",
                        "A fault during the standard warranty: bring the device to the store or contact BotZone. Care, if added, starts after that period; start Care claims on the BotZone Care page.",
                      )}
                    </p>
                  )}
                </aside>
              </div>
              {error && (
                <div style={{ marginTop: 20 }}>
                  <ErrorState message={error} />
                </div>
              )}
            </>
          )
        )}
      </div>
    </RequireAccount>
  );
}
export function AddressDisplay({ address: a }: { address: Row }) {
  return (
    <p className="help-text">
      {str(a, "recipient")} · {str(a, "phone")}
      <br />
      {str(a, "addressLine", "address_line")}, {str(a, "ward")},{" "}
      {str(a, "province")}
    </p>
  );
}
export function LineItems({ items }: { items: Row[] }) {
  const s = useStore();
  return (
    <div className={`table-scroll ${commerceStyles.lineItems}`} role="region" aria-label={s.tr("Chi tiết sản phẩm và dịch vụ", "Product and service line items")} tabIndex={0}>
      <table>
        <thead>
          <tr>
            <th>{s.tr("Sản phẩm / dịch vụ", "Product / service")}</th>
            <th>{s.tr("SL", "Qty")}</th>
            <th>{s.tr("Đơn giá", "Unit price")}</th>
            <th>{s.tr("Giảm", "Discount")}</th>
            <th>{s.tr("Thành tiền", "Amount")}</th>
          </tr>
        </thead>
        <tbody>
          {items.map((i, index) => {
            const snapshot = row(i.snapshot);
            const kind = str(i, "lineType", "line_type");
            const savedName = str(i, "nameSnapshot", "name_snapshot", "name") ||
              str(snapshot, s.locale === "vi" ? "nameVi" : "nameEn", "name", "nameVi");
            // System service labels follow the interface locale; immutable product snapshots remain verbatim.
            const displayName = kind === "shipping" ? s.tr("Giao hàng Việt Nam", "Delivery in Vietnam") :
              kind === "warranty" && !savedName ? "BotZone Care" : savedName || lineTypeLabel(kind, s.locale);
            return (
              <tr key={str(i, "id") || index} data-line-kind={kind}>
                <td>
                  <strong>
                    {displayName}
                  </strong>
                  <br />
                  <span className="muted">
                    {kind === "shipping" ? s.tr("Dịch vụ vận chuyển", "Delivery service") :
                      str(i, "skuSnapshot", "sku_snapshot", "sku") || str(snapshot, "sku")}
                  </span>
                </td>
                <td>{str(i, "quantity")}</td>
                <td className="table-money">
                  <Money
                    value={moneyValue(i, "unitPriceVnd", "unit_price_vnd")}
                  />
                </td>
                <td className="table-money">
                  <Money
                    value={(
                      BigInt(
                        moneyValue(
                          i,
                          "voucherDiscountVnd",
                          "voucher_discount_vnd",
                        ),
                      ) +
                      BigInt(
                        moneyValue(
                          i,
                          "pointsDiscountVnd",
                          "points_discount_vnd",
                        ),
                      )
                    ).toString()}
                  />
                </td>
                <td className="table-money">
                  <Money
                    value={moneyValue(i, "netAmountVnd", "net_amount_vnd")}
                  />
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

export function InvoiceDetail({ id }: { id: string }) {
  const s = useStore(),
    data = useResource<{
      invoice: Row;
      items: Row[];
      receipts: Row[];
      creditNotes: Row[];
      refunds: Row[];
    }>(s.actor ? `/api/invoices/${id}` : null),
    [busy, setBusy] = useState(false),
    [error, setError] = useState(""),
    [exported, setExported] = useState<{
      links: Record<string, string>;
      readAt: string;
    } | null>(null);
  useEffect(() => { setError(""); setExported(null); }, [s.locale, id]);
  async function createExport() {
    setBusy(true);
    setError("");
    try {
      setExported(
        await api("/api/invoices/exports", {
          invoiceId: id,
          kind: "detail",
          formats: ["xlsx", "pdf"],
          locale: s.locale,
        }),
      );
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const inv = data.data?.invoice;
  return (
    <RequireAccount>
      <div className="page-wrap">
        <div className="page-heading">
          <div>
            <span className="eyebrow">
              BOTZONE · {s.tr("HÓA ĐƠN BÁN HÀNG", "SALES INVOICE")}
            </span>
            <h1 className="invoice-title">
              {str(inv, "invoiceNo", "invoice_no") ||
                s.tr("Hóa đơn", "Invoice")}
            </h1>
            <p>
              {s.tr(
                "Chứng từ bán hàng của BotZone, không thay thế hóa đơn điện tử theo quy định.",
                "BotZone sales document; it does not replace a statutory e-invoice.",
              )}
            </p>
          </div>
          <Button disabled={busy || !inv} onClick={() => void createExport()}>
            <Download />
            {busy ? s.tr("Đang tạo tệp…", "Preparing files…") : s.tr("Tạo XLSX & PDF", "Create XLSX & PDF")}
          </Button>
        </div>
        {data.error ? (
          <ErrorState message={data.error} retry={data.refresh} />
        ) : data.loading ? (
          <Busy />
        ) : (
          data.data && (
            <div className={`panel stack ${commerceStyles.receipt}`}>
              <div className={commerceStyles.receiptHeader}>
                <div><span className="eyebrow">BOTZONE</span><h2>{s.tr("HÓA ĐƠN BÁN LẺ", "RETAIL INVOICE")}</h2><p>{s.tr("Đơn vị bán hàng: BotZone", "Seller: BotZone")}</p></div>
                <div><p>{s.tr("Số hóa đơn:", "Invoice no:")} <strong>{str(inv, "invoiceNo", "invoice_no")}</strong></p><p>{s.tr("Mã đơn hàng:", "Order no:")} <strong>{str(inv, "orderNo", "order_no")}</strong></p><p>{date(str(inv, "issuedAt", "issued_at"), s.locale)}</p></div>
              </div>
              <div className="invoice-head">
                <div>
                  <h3>{s.tr("Khách hàng", "Customer")}</h3>
                  <p>
                    {str(
                      row(inv?.customerSnapshot ?? inv?.customer_snapshot),
                      "name",
                      "displayName",
                      "email",
                    )}
                  </p>
                  <p>{str(row(inv?.customerSnapshot ?? inv?.customer_snapshot), "email")}</p>
                  <p>{s.tr("Người nhận:", "Recipient:")} {str(row(inv?.addressSnapshot ?? inv?.address_snapshot), "recipient")} · {str(row(inv?.addressSnapshot ?? inv?.address_snapshot), "phone")}</p>
                  <p>{["addressLine", "ward", "province"].map(key => str(row(inv?.addressSnapshot ?? inv?.address_snapshot), key)).filter(Boolean).join(", ")}</p>
                </div>
                <div>
                  <h3>{s.tr("Phát hành", "Issued")}</h3>
                  <p>{date(str(inv, "issuedAt", "issued_at"), s.locale)}</p>
                  <p>
                    {s.tr("Nhân viên phụ trách:", "Responsible staff:")}{" "}
                    {str(
                      row(inv?.staffSnapshot ?? inv?.staff_snapshot),
                      "name",
                      "staffCode",
                    )}
                  </p>
                </div>
              </div>
              <LineItems items={data.data.items} />
              <Link className="text-link" href={`/${s.locale}/orders/${str(inv, "orderId", "order_id")}`}>{s.tr("Xem chi tiết đơn hàng", "View order details")}</Link>
              <div style={{ alignSelf: "flex-end", minWidth: 260 }}>
                <div className="summary-line">
                  <span>{s.tr("Trước giảm", "Subtotal")}</span>
                  <Money
                    value={moneyValue(inv, "subtotalVnd", "subtotal_vnd")}
                  />
                </div>
                <div className="summary-line">
                  <span>{s.tr("Giảm giá", "Discount")}</span>
                  <Money
                    value={moneyValue(
                      inv,
                      "discountTotalVnd",
                      "discount_total_vnd",
                    )}
                  />
                </div>
                <div className="summary-line summary-total">
                  <span>
                    {s.tr("Tổng hóa đơn gốc", "Original invoice total")}
                  </span>
                  <Money
                    value={moneyValue(inv, "grandTotalVnd", "grand_total_vnd")}
                  />
                </div>
              </div>
              <div>
                <h3>{s.tr("Khoản thu", "Payment receipts")}</h3>
                {data.data.receipts.length ? (
                  data.data.receipts.map((x) => (
                    <div className="summary-line" key={str(x, "id")}>
                      <span>
                        {paymentLabel(str(x, "tenderKind", "tender_kind"), s.locale)} ·{" "}
                        {date(str(x, "receivedAt", "received_at"), s.locale)}
                      </span>
                      <Money value={moneyValue(x, "amountVnd", "amount_vnd")} />
                    </div>
                  ))
                ) : (
                  <p>
                    {s.tr("Chưa ghi nhận khoản thu.", "No receipts recorded.")}
                  </p>
                )}
              </div>
              <div>
                <h3>
                  {s.tr("Điều chỉnh giảm & hoàn tiền", "Adjustments & refunds")}
                </h3>
                {[...data.data.creditNotes, ...data.data.refunds].length ? (
                  [...data.data.creditNotes, ...data.data.refunds].map((x) => (
                    <div className="summary-line" key={str(x, "id")}>
                      <span>
                        {str(x, "creditNoteNo", "credit_note_no", "id")} ·{" "}
                        <OrderStatus value={str(x, "status")} />
                      </span>
                      <Money
                        value={moneyValue(
                          x,
                          "totalVnd",
                          "total_vnd",
                          "amountVnd",
                          "amount_vnd",
                        )}
                      />
                    </div>
                  ))
                ) : (
                  <p>
                    {s.tr(
                      "Chưa có điều chỉnh hoặc khoản hoàn.",
                      "No adjustments or refunds.",
                    )}
                  </p>
                )}
              </div>
            </div>
          )
        )}
        {error && <ErrorState message={error} />}{" "}
        {exported && (
          <div className="notice success" style={{ marginTop: 20 }}>
            <Check />
            <div>
              <p>
                {s.tr(
                  "Hai tệp cùng thời điểm dữ liệu:",
                  "Both files use the same dataset timestamp:",
                )}{" "}
                {date(exported.readAt, s.locale)}
              </p>
              <div className="actions" style={{ marginTop: 10 }}>
                {Object.entries(exported.links).map(([format, url]) => (
                  <a
                    key={format}
                    className="button button-outline button-sm"
                    href={url}
                    download
                  >
                    <Download size={14} />
                    {format.toUpperCase()}
                  </a>
                ))}
              </div>
            </div>
          </div>
        )}
      </div>
    </RequireAccount>
  );
}
