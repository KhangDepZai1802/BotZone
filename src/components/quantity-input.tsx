"use client";
import React, { useEffect, useId, useRef, useState } from "react";
import { Minus, Plus } from "lucide-react";
import { useStore } from "./client";

/** The most units of one item an order can hold; the server enforces the same number. */
export const maxPerItem = 100;

/**
 * Quantity of a cart line: − and + for small steps, or type the number. A typed number counts as soon as it is valid;
 * one above what is left becomes the most that can be bought, and an empty box goes back to the last quantity.
 */
export function QuantityInput({ value, available, disabled, name, onChange }: {
  value: number; available: number; disabled: boolean; name: string; onChange: (quantity: number) => void;
}) {
  const s = useStore(), noteId = useId();
  const [text, setText] = useState(String(value)), [note, setNote] = useState("");
  const typing = useRef(false);
  useEffect(() => { if (!typing.current) setText(String(value)); }, [value]);
  const max = Math.min(available, maxPerItem);
  const limit = available > maxPerItem
    ? s.tr(`Mỗi sản phẩm mua tối đa ${maxPerItem} chiếc.`, `At most ${maxPerItem} of each item.`)
    : s.tr(`Chỉ còn ${max} sản phẩm.`, `Only ${max} left.`);
  function type(raw: string) {
    const digits = raw.replace(/\D/g, "").replace(/^0+(?=\d)/, "").slice(0, 4), n = Number(digits);
    typing.current = true;
    setText(digits);
    setNote(n > max ? limit : "");
    if (n >= 1 && Math.min(n, max) !== value) onChange(Math.min(n, max));
  }
  function finish() {
    if (!typing.current) return;
    typing.current = false;
    // The cart already holds the last valid number; show that one.
    setText(String(Number(text) >= 1 ? Math.min(Number(text), max) : value));
  }
  function step(by: number) {
    typing.current = false;
    setNote("");
    onChange(value + by);
  }
  return (
    <>
      <div className="quantity" role="group" aria-label={s.tr(`Số lượng ${name}`, `Quantity of ${name}`)}>
        <button type="button" aria-label={s.tr("Giảm số lượng", "Decrease quantity")} disabled={disabled || value <= 1} onClick={() => step(-1)}><Minus size={12} /></button>
        <input
          type="text" inputMode="numeric" autoComplete="off" aria-label={s.tr("Số lượng", "Quantity")} aria-describedby={note ? noteId : undefined}
          value={text} disabled={disabled || max < 1}
          onFocus={e => e.target.select()} onChange={e => type(e.target.value)} onBlur={finish}
          onKeyDown={e => {
            if (e.key === "Enter") { e.preventDefault(); e.currentTarget.blur(); }
            else if (e.key === "ArrowUp" && value < max) { e.preventDefault(); step(1); }
            else if (e.key === "ArrowDown" && value > 1) { e.preventDefault(); step(-1); }
          }}
        />
        <button type="button" aria-label={s.tr("Tăng số lượng", "Increase quantity")} disabled={disabled || value >= max} onClick={() => step(1)}><Plus size={12} /></button>
      </div>
      <p id={noteId} className="quantity-note" role="status">{note}</p>
    </>
  );
}
