# X07 · O tạo ưu đãi → khách dùng khi checkout (O → D, C → khách → khách khác → D → K)

- **Spec:** `cross/x07-promotion-checkout.spec.ts` (chạy tuần tự).
- Mã riêng `E2EX07…`, 1 lượt, chỉ cho sản phẩm thử riêng. Trang thanh toán dùng `/en` vì sản phẩm chỉ mở bản tiếng Anh.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X07-001 | A | O, D, C, K | O tạo mã giảm 100.000 ₫, đơn từ 500.000 ₫, 1 lượt, 1 lượt mỗi khách | D, C đọc được, chưa dùng, chưa giữ lượt; K 403 | x07 | ✅ |  |
| X07-002 | A + web | Khách, O | Khách vào `/en/checkout` (tổng 1.020.000 ₫), gõ mã chữ thường, "Apply and recalculate", điền địa chỉ, "Review order", "Confirm order" | "Promotion confirmed"; giảm 100.000 ₫; tổng 920.000 ₫; lệnh đặt gửi mã chữ hoa; mã đang giữ 1 lượt | x07 | ✅ |  |
| X07-003 | A + web | Khách khác | Tính giá với cùng mã; nhập mã trên trang thanh toán | API 409; web "This promotion has reached its redemption limit.", không có "Promotion confirmed" | x07 | ✅ |  |
| X07-004 | A | D, K, khách khác | D duyệt, K bàn giao, giao và thu COD | Đơn hoàn tất, thu 920.000 ₫; lượt chuyển sang "đã dùng" (1 dùng, 0 giữ); mã vẫn hết lượt; khách khác mua không mã thì không giảm | x07 | ✅ |  |
