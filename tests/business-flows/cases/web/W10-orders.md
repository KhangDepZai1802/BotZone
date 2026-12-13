# W10 · Đơn hàng của tôi (`/vi/orders`, `/vi/orders/{id}`)

- **Spec:** `web/w09-w11-orders-payments-invoices.spec.ts`.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-ORD-001 | Khách mới | Mở `/vi/orders` | Hiện "Bạn chưa có đơn hàng" | w10 | ✅ |  |
| WEB-ORD-002 | Khách A, khách B | A mở danh sách đơn (1365 px và 390 px); A đọc đơn của B qua API | Danh sách có mã đơn của A, không có mã đơn của B. API trả 403 hoặc 404 | w10 | ✅ |  |
| WEB-ORD-003 | Khách | Bấm "Hủy đơn hàng" trên đơn đang chờ, đồng ý hộp xác nhận | Đơn `cancelled`, nút hủy biến mất, tồn khả dụng tăng lại 1 | w10 | ✅ |  |
| WEB-ORD-004 | Khách, D, K | Sau khi bàn giao: mở chi tiết, gọi `cancel_order`; sau đó giao hàng | Không có nút hủy, API trả 409. Sau khi giao có "Hành trình giao hàng" và nút "Yêu cầu trả hàng" | w10 | ✅ |  |
