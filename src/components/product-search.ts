import type { Product } from "@/lib/contracts";

type Category = { code: string; nameVi: string; nameEn: string };

/** Lower case without Vietnamese marks, so "dien thoai" finds "điện thoại". */
export function foldText(value: string) {
  return value.normalize("NFD").replace(/[̀-ͯ]/g, "").replace(/đ/g, "d").replace(/Đ/g, "d").toLocaleLowerCase("vi");
}

/** The words of a search box, folded; empty when nothing was typed. */
export function searchWords(query: string) {
  return foldText(query).split(/\s+/).filter(Boolean);
}

/** Everything a customer may type to find a product: name, model, category, SKU and variant options. */
export function productSearchText(product: Product, categories: Category[] = []) {
  const category = categories.find(c => c.code.toLowerCase() === product.category.toLowerCase());
  return foldText([
    product.name, product.modelCode, product.slug, product.category, category?.nameVi, category?.nameEn,
    ...product.variants.flatMap(v => [v.sku, ...Object.values(v.options), ...Object.values(v.optionLabels ?? {})]),
  ].filter(Boolean).join(" "));
}

/** AND search: a product matches when every word typed appears somewhere in it, in any order. */
export function matchesSearch(product: Product, words: string[], categories: Category[] = []) {
  if (!words.length) return true;
  const text = productSearchText(product, categories);
  return words.every(word => text.includes(word));
}
