# W11 · Hóa đơn (`/vi/account?tab=invoices`, `/vi/invoices/{id}`)

- **Spec:** `web/w09-w11-orders-payments-invoices.spec.ts`.
- **Quy tắc:** hóa đơn được phát hành khi K bàn giao đơn.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-INV-001 | Khách, D, K | Xem đơn trước khi bàn giao; sau khi bàn giao mở tab Hóa đơn, rồi mở hóa đơn | Trước bàn giao: "Hóa đơn sẽ có tại đây…". Sau bàn giao: hóa đơn có số HĐ và mã đơn, `lifecycle` = issued, `grandTotalVnd` = tổng đơn | w11 | ✅ |  |
| WEB-INV-002 | Khách | Bấm "Tạo XLSX & PDF", tải cả hai tệp | Tải được 2 tệp; PDF bắt đầu bằng `%PDF`, XLSX bắt đầu bằng `PK` | w11 | ✅ |  |
| WEB-INV-003 | Khách khác | Đọc hóa đơn của người khác qua API và tab Hóa đơn | API trả 403 hoặc 404; danh sách của mình không có hóa đơn đó | w11 | ✅ |  |
