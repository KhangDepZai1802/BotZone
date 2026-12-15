# W09 · Thanh toán mô phỏng (chi tiết đơn `/vi/orders/{id}`)

- **Spec:** `web/w09-w11-orders-payments-invoices.spec.ts`.
- **Quy tắc server** (`CommerceService.Payment`):
  - Khách chỉ tự chọn kết quả cho MoMo và Visa.
  - Chuyển khoản và COD do nhân viên ghi nhận.
  - COD chỉ đối soát được sau khi giao.
  - Mỗi lần thử thanh toán (attempt) chỉ được xử lý một lần.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-PAY-001 | Khách | Đơn MoMo: trang đơn hiện khung thanh toán, bấm "Thanh toán bằng MoMo" (D146) | Khung ghi "Ví MoMo" và "còn N phút"; trang không có chữ demo/mô phỏng; khung biến mất, có dòng "Đã thanh toán"; tổng khoản thu = số tiền phải trả; attempt `success` | w09 | ✅ |  |
| WEB-PAY-002 | Khách | Đơn Visa: nhập thẻ sai số, thẻ bị từ chối 4000 0000 0000 0002, rồi thẻ 4111 1111 1111 1111 | Thẻ sai số: báo "Số thẻ không hợp lệ", không gửi gì. Thẻ bị từ chối: báo bị từ chối, không có khoản thu. Thẻ đúng: có đúng 1 khoản thu; hai attempt `failed` và `success` | w09 | ✅ |  |
| WEB-PAY-003 | Khách, D | Đơn chuyển khoản: khách xem chi tiết, khách gọi `record_payment`, D ghi nhận | Khung chuyển khoản có số tài khoản, số tiền, nội dung là mã đơn; không có nút thanh toán. Khách gọi bị 403. D ghi nhận xong thì khung biến mất và có "Đã thanh toán" | w09 | ✅ |  |
| WEB-PAY-004 | Khách | Gửi `record_payment` 2 lần cùng khóa, sau đó 1 lần với khóa mới | Cùng khóa: chỉ 1 khoản thu. Khóa mới: bị từ chối 409 | w09 | ✅ |  |
| WEB-PAY-005 | D | Đơn COD đã duyệt, chưa giao: ghi nhận thu tiền | Bị từ chối 409 ("COD chỉ đối soát sau khi giao") | w09 | ✅ |  |
