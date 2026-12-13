# W13 · BotZone Care / bảo hành (`/vi/care`, tab Bảo hành)

- **Spec:** `web/w12-w14-aftersales.spec.ts`.
- **Quy tắc:**
  - Bảo hành tiêu chuẩn xử lý tại cửa hàng, nên web không có nút yêu cầu bảo hành tiêu chuẩn; chỉ hiện hướng dẫn (quyết định của Khang ngày 13/12/2026).
  - Care là gói gia hạn: bắt đầu khi hết bảo hành tiêu chuẩn và kéo dài 12 tháng.
  - Chỉ nhận yêu cầu khi gói `active`, đang trong hạn và không có hồ sơ mở.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-CARE-001 | Khách mới | Mua sản phẩm kèm Care, đơn hoàn tất, mở `/vi/care` | Có 1 quyền lợi Care. Thẻ ghi "Chưa đến hạn" (không ghi "Có hiệu lực"). Nút yêu cầu bị khóa, có dòng "Care bắt đầu từ {ngày}". Ngày không kèm giờ. Trang Care và chi tiết đơn đã giao có dòng hướng dẫn bảo hành tiêu chuẩn (mang máy tới cửa hàng hoặc liên hệ BotZone; quyết định của Khang ngày 13/12) | w13 | ✅ | BUG-001, BUG-002 |
| WEB-CARE-002 | Khách mới | Mở `/vi/care` | Hiện "Chưa có gói Care" | w13 | ✅ |  |
| WEB-CARE-003 | Khách demo | Gói đang có hồ sơ: nút bị khóa. Gói trong hạn: gửi yêu cầu "Lỗi phần cứng" kèm mô tả | Gói có hồ sơ mở: nút khóa, có lý do. Gói trong hạn: hiện "Đã gửi yêu cầu bảo hành.", có 1 hồ sơ `requested` | w13 | ✅ | BUG-001 |
