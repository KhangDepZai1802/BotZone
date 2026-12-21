"use client";
import React from "react";
import type { Variant } from "@/lib/contracts";
import { useStore } from "./client";
import { sellingPrice } from "./product-labels";

/** The price to pay for one unit; while a product promotion runs, the list price is struck through beside it. */
export function Price({ variant, showName = false }: { variant: Variant; showName?: boolean }) {
  const s = useStore();
  if (!variant.salePriceVnd) return <>{s.money(variant.priceVnd)}</>;
  const percent = Math.round(Number((BigInt(variant.priceVnd) - BigInt(variant.salePriceVnd)) * 1000n / BigInt(variant.priceVnd)) / 10);
  return (
    <>
      <span className="sr-only">{s.tr("Giá khuyến mãi ", "Sale price ")}</span>{s.money(sellingPrice(variant))}{" "}
      <span className="sr-only">{s.tr("Giá gốc ", "Was ")}</span><s className="list-price">{s.money(variant.priceVnd)}</s>
      {percent > 0 && <span className="sale-badge">−{percent}%</span>}
      {showName && variant.saleName && <span className="sale-name">{variant.saleName}{variant.saleEndsAt && s.tr(` · đến ${until(variant.saleEndsAt)}`, ` · until ${until(variant.saleEndsAt)}`)}</span>}
    </>
  );
}
// British order gives 21/01; the Vietnamese locale writes 21-01.
const until = (iso: string) => new Date(iso).toLocaleDateString("en-GB", { day: "2-digit", month: "2-digit", timeZone: "Asia/Ho_Chi_Minh" });
