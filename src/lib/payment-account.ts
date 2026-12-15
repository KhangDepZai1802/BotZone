// The account customers transfer to when they pay by bank transfer. The shop owner replaces these values with the
// shop's real account before going live; nothing else reads them. The transfer content is always the order number,
// which is how staff match an incoming transfer to its order.
export const bankAccount = {
  bank: "Vietcombank",
  branch: "Chi nhánh TP. Hồ Chí Minh",
  number: "1031 2026 1802",
  holder: "CONG TY TNHH BOTZONE",
} as const;
