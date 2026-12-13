export type Row = Record<string, unknown>;
export const row = (value: unknown): Row =>
  value && typeof value === "object" && !Array.isArray(value)
    ? (value as Row)
    : {};
export const rows = (value: unknown): Row[] =>
  Array.isArray(value) ? value.map(row) : [];
export function str(value: Row | undefined, ...keys: string[]): string {
  for (const key of keys) {
    const v = value?.[key];
    if (v !== null && v !== undefined) return String(v);
  }
  return "";
}
export function date(value: string, locale = "vi") {
  if (!value) return "—";
  // A calendar date (e.g. Care starts_on) has no time: show the day itself, not UTC midnight in Vietnam time.
  if (/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    const day = new Date(value + "T00:00:00Z");
    if (!Number.isNaN(day.getTime()))
      return new Intl.DateTimeFormat(locale === "vi" ? "vi-VN" : "en-GB", { timeZone: "UTC", dateStyle: "medium" }).format(day);
  }
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return value;
  return new Intl.DateTimeFormat(locale === "vi" ? "vi-VN" : "en-GB", {
    timeZone: "Asia/Ho_Chi_Minh",
    dateStyle: "medium",
    timeStyle: "short",
  }).format(d);
}
export function moneyValue(value: Row | undefined, ...keys: string[]): string {
  return str(value, ...keys) || "0";
}
