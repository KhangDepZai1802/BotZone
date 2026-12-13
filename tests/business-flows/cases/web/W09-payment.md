# W09 · Thanh toán mô phỏng (chi tiết đơn `/vi/orders/{id}`)

- **Spec:** `web/w09-w11-orders-payments-invoices.spec.ts`.
- **Quy tắc server** (`CommerceService.Payment`):
  - Khách chỉ tự chọn kết quả cho MoMo và Visa.
  - Chuyển khoản và COD do nhân viên ghi nhận.
  - COD chỉ đối soát được sau khi giao.
  - Mỗi lần thử thanh toán (attempt) chỉ được xử lý một lần.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-PAY-001 | Khách | Đơn MoMo: mở trình mô phỏng, chọn "Thành công" | Có dòng "Đã thu demo"; tổng khoản thu = số tiền phải trả; attempt ở trạng thái `success` | w09 | ✅ |  |
| WEB-PAY-002 | Khách | Đơn Visa: chọn "Thất bại", mở lại trình mô phỏng, chọn "Thành công" | Lần thất bại không tạo khoản thu. Lần thử mới thành công. Có đúng 1 khoản thu; hai attempt: `failed` và `success` | w09 | ✅ |  |
| WEB-PAY-003 | Khách, D | Đơn chuyển khoản: khách xem chi tiết, khách gọi `record_payment`, D ghi nhận | Hiện "Mã tham chiếu: {mã đơn}", không có nút mô phỏng. Khách gọi bị 403. D ghi nhận xong thì khách thấy "Đã thu demo" | w09 | ✅ |  |
| WEB-PAY-004 | Khách | Gửi `record_payment` 2 lần cùng khóa, sau đó 1 lần với khóa mới | Cùng khóa: chỉ 1 khoản thu. Khóa mới: bị từ chối 409 | w09 | ✅ |  |
| WEB-PAY-005 | D | Đơn COD đã duyệt, chưa giao: ghi nhận thu tiền | Bị từ chối 409 ("COD chỉ đối soát sau khi giao") | w09 | ✅ |  |
