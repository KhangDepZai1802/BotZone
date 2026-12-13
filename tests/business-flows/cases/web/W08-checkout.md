# W08 · Checkout (`/vi/checkout`)

- **Vai trò:** khách. Mỗi test dùng một khách mới đã xác minh email, trừ khi ghi khác.
- **Spec:** `web/w08-checkout.spec.ts`.
- **Dọn dẹp:** đơn còn chờ được tự hủy khi test xong (fixture `orders`), để không giữ hàng.
- **Quy tắc đã xác nhận từ code** (không phải bug):
  - Điểm chỉ được cộng 14 ngày sau khi giao (`LocalWorker.Earn`), nên khách mới có 0 điểm.
  - Khi đơn đang chờ, điểm và số dư chỉ bị giữ (`benefit_holds`), chưa bị trừ. Báo giá đơn khác đã trừ phần đang giữ.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-CHK-001 | Khách chưa đăng nhập | Mở thẳng `/vi/checkout`, rồi đăng nhập | Bị đưa tới đăng nhập; sau khi đăng nhập quay lại checkout | w08 | ✅ |  |
| WEB-CHK-002 | Khách chưa xác minh email | Rà soát đơn, gọi `place_order` qua API, gửi email xác minh, mở link demo | Nút "Xác minh email để đặt hàng". API trả 403. Sau khi xác minh, nút "Xác nhận đặt hàng" bật | w08 | ✅ |  |
| WEB-CHK-003 | Khách | Nhập địa chỉ, rà soát, xác nhận đơn COD 2 sản phẩm (1365 px và 390 px) | Đi tới `/vi/orders/{id}`, hiện "Đặt hàng thành công". Đơn `pending`/`cod`, `total_vnd` = tổng báo giá. Tồn khả dụng giảm 2. Giỏ được xóa | w08 | ✅ |  |
| WEB-CHK-004 | Khách | Nhập địa chỉ, chọn MoMo, tải lại trang | Địa chỉ và phương thức vẫn còn (nháp theo tài khoản) | w08 | ✅ |  |
| WEB-CHK-005 | Khách | Server ghi đơn nhưng phản hồi bị mất; tải lại và xác nhận lại | Lần thử lại dùng cùng khóa idempotency, trả về cùng đơn. Khách chỉ có 1 đơn | w08 | ✅ |  |
| WEB-CHK-006 | Khách | Đơn 1 tick "Lưu địa chỉ"; đơn 2 chọn "Nhập địa chỉ khác" và bỏ tick | Hồ sơ có đúng 1 địa chỉ của đơn 1. Đơn 2 hiện ô "Địa chỉ đã lưu". Địa chỉ của đơn 2 không bị lưu | w08 | ✅ |  |
| WEB-CHK-007 | Khách | Áp mã E2E giảm 150.000 ₫, giới hạn 1 lần/khách; đặt đơn; báo giá lại với mã đó | Tổng `voucher_discount_vnd` của đơn = 150.000. Báo giá lần sau không còn giảm | w08 | ✅ |  |
| WEB-CHK-008 | Khách demo (có 245 điểm) | Nhập toàn bộ điểm, đặt đơn ≥ 1 triệu, báo giá đơn khác, hủy đơn | Giảm = điểm dùng × 1.000 ₫, không quá 5%. Dòng `points_discount_vnd` khớp. Đơn đang chờ: số dư giữ nguyên, đơn khác chỉ dùng phần chưa giữ. Hủy đơn thì nhả điểm | w08 | ✅ |  |
| WEB-CHK-009 | Khách | Server từ chối `quoteHash` cũ khi xác nhận | Hiện lỗi, vẫn ở checkout, không có đơn nào được tạo | w08 | ✅ |  |
| WEB-CHK-010 | Khách | Giỏ vượt tồn, bấm "Rà soát đơn hàng" | Không tới được bước xác nhận, có thông báo tồn kho, không có đơn | w08 | ✅ |  |
| WEB-CHK-011 | Khách | Đặt đơn chuyển khoản, MoMo, Visa | Mỗi đơn ghi đúng `payment_method` | w08 | ✅ |  |
