import test from "node:test";
import assert from "node:assert/strict";
import type { Product } from "../../src/lib/contracts";
import { matchesSearch, searchWords } from "../../src/components/product-search";

const variant = (sku: string, options: Record<string, string>) => ({ id: sku, sku, options, priceVnd: "1", available: 1, trackingMode: "quantity" as const, careFeeVnd: null, standardWarrantyMonths: 12, active: true });
const product = (name: string, category: string, variants: ReturnType<typeof variant>[]) =>
  ({ id: name, slug: name.toLowerCase().replace(/\s+/g, "-"), modelCode: "", category, name, description: "", sourceUrl: "", specs: {}, poster: "", variants }) as Product;
const categories = [{ code: "IPHONE", nameVi: "Điện thoại iPhone", nameEn: "iPhone" }, { code: "ACCESSORIES", nameVi: "Phụ kiện", nameEn: "Accessories" }];
const iphone = product("iPhone 15 Pro", "iphone", [variant("IP15P-256-BLK", { storage: "256GB", color: "Đen" })]);
const iphone13 = product("iPhone 13", "iphone", [variant("IP13-128-BLU", { storage: "128GB", color: "Xanh dương" })]);
const cable = product("Cáp USB-C 1m", "accessories", [variant("CABLE-USBC", {})]);
const find = (q: string) => [iphone, iphone13, cable].filter(p => matchesSearch(p, searchWords(q), categories)).map(p => p.name);

test("every word must match (AND), in any order", () => {
  assert.deepEqual(find("iphone pro"), ["iPhone 15 Pro"]);
  assert.deepEqual(find("pro iphone"), ["iPhone 15 Pro"]);
  assert.deepEqual(find("iphone 256gb"), ["iPhone 15 Pro"]);
  assert.deepEqual(find("iphone"), ["iPhone 15 Pro", "iPhone 13"]);
  assert.deepEqual(find("iphone cáp"), []);
});

test("ignores Vietnamese marks, case and extra spaces", () => {
  assert.deepEqual(find("  CAP   usb "), ["Cáp USB-C 1m"]);
  assert.deepEqual(find("xanh duong"), ["iPhone 13"]);
  assert.deepEqual(find("dien thoai 128"), ["iPhone 13"]);
  assert.deepEqual(find("phu kien"), ["Cáp USB-C 1m"]);
});

test("an empty box shows everything", () => {
  assert.equal(find("   ").length, 3);
});
