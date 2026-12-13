# W07 · Đăng ký, đăng nhập, mật khẩu (`/vi/register`, `/vi/login`, `/vi/forgot-password`, `/vi/reset-password`, `/vi/change-password`, `/vi/verify-email`)

- **Spec:** `web/w07-auth.spec.ts`.
- **Thư từ hệ thống:** đọc qua Mailpit (`/api/v1/search?query=to:…`). Link trong thư phải trỏ tới storefront e2e (3100).

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-AUTH-001 | Khách mới | Đăng ký (1365 px và 390 px), mở thư "Xác minh email BotZone", xác minh, đăng nhập | Hiện "Tài khoản đã được tạo…". Link trong thư là `/vi/verify-email` trên storefront. Sau xác minh hiện "Email đã được xác minh…". Phiên có `role` = customer, `verified` = true | w07 | ✅ |  |
| WEB-AUTH-002 | Khách mới | Đăng ký kèm địa chỉ giao hàng | Hồ sơ có đúng 1 địa chỉ và số điện thoại đã nhập | w07 | ✅ |  |
| WEB-AUTH-003 | Khách | Bấm "Tạo tài khoản" với biểu mẫu trống | Ô tóm tắt lỗi nhận focus; không có request nào tới `/api/auth/*` | w07 | ✅ |  |
| WEB-AUTH-004 | Khách | Sai mật khẩu 1 lần trên UI, sai thêm 4 lần qua API, rồi đăng nhập bằng mật khẩu đúng | Hiện "Email hoặc mật khẩu không đúng…". Sau 5 lần sai, mật khẩu đúng cũng bị từ chối `LOGIN_FAILED` (khóa 15 phút) | w07 | ✅ |  |
| WEB-AUTH-005 | Khách | Đổi mật khẩu khi đang có thêm một phiên khác | Hiện "…kết thúc các phiên đăng nhập…". Phiên kia mất. Đăng nhập được bằng mật khẩu mới | w07 | ✅ |  |
| WEB-AUTH-006 | Khách | Quên mật khẩu, mở thư, đặt lại; dùng lại link đó lần nữa | Hiện "Nếu tài khoản tồn tại…", rồi "Đã đặt lại mật khẩu". Phiên cũ mất. Link dùng lần hai trả 400. Đăng nhập được bằng mật khẩu mới | w07 | ✅ |  |
| WEB-AUTH-007 | Khách | Đăng nhập với `next=https://evil.example/...` | Về `/vi/account` trên đúng storefront, không đi ra ngoài | w07 | ✅ |  |
| WEB-AUTH-008 | Ẩn danh, khách | Đăng ký có gửi kèm `role: owner`; khách đăng nhập với `clientType` = winforms | Đăng ký trả 400 `VALIDATION_ERROR`. Đăng nhập WinForms trả 403 `FORBIDDEN` | w07 | ✅ |  |
| WEB-AUTH-009 | Khách | Bấm "Đăng xuất" | `/api/session` trả `actor` = null; trang tài khoản mời đăng nhập | w07 | ✅ |  |
| WEB-AUTH-010 | Nhân viên D | Đăng nhập storefront (`clientType` = web), rồi gọi `place_order` | Bị từ chối 403. Nhân viên không đặt đơn như khách | w07 | ✅ |  |
