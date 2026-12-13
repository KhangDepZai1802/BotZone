# W14 · Thu cũ đổi mới (`/vi/trade-in`, tab Thu cũ)

- **Spec:** `web/w12-w14-aftersales.spec.ts`.
- **Luồng:**
  1. Khách gửi yêu cầu.
  2. K nhận máy, rồi kiểm tra.
  3. O báo giá.
  4. Khách chấp nhận hoặc từ chối.
  5. Nếu khách chấp nhận, O chốt và số dư mua hàng của khách tăng.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-TRD-001 | Khách | Chọn iPhone 13, nhập IMEI, gửi yêu cầu | Hiện "Đã gửi yêu cầu thu cũ"; yêu cầu `requested` hiện trong tab Thu cũ | w14 | ✅ |  |
| WEB-TRD-002 | Khách, K, O | K nhận và kiểm, O báo giá 500.000 ₫, khách bấm "Chấp nhận", O chốt; khách dùng 300.000 ₫ số dư cho đơn mới, rồi xin dùng 500.000 ₫ cho đơn khác | Quyết định là `accepted`. Số dư tăng đúng 500.000. Số tiền phải trả = tổng − 300.000. Khi đơn đầu còn chờ: xin 500.000 bị 409 `BALANCE_INSUFFICIENT`, xin 200.000 thì được | w14 | ✅ |  |
| WEB-TRD-003 | Khách | Có báo giá, khách bấm "Từ chối, nhận lại" | Quyết định là `rejected` | w14 | ✅ |  |
| WEB-TRD-004 | Ẩn danh | Mở `/vi/trade-in` | Hiện "Đăng nhập để bắt đầu" | w14 | ✅ |  |
