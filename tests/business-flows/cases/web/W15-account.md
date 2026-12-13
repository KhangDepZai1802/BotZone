# W15 · Tài khoản khách (`/vi/account`)

- **Spec:** `web/w15-account.spec.ts`.
- **Quy tắc:**
  - Điểm chỉ được cộng 14 ngày sau khi giao (`LocalWorker.Earn`).
  - Thông báo được gửi qua outbox; worker chạy 10 giây một lần nên thông báo có thể đến trễ khoảng 15 giây.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-ACC-001 | Ẩn danh | Mở `/vi/account`, bấm "Đăng nhập" | Hiện "Chào mừng đến BotZone", link dẫn tới `/vi/login` | w15 | ✅ |  |
| WEB-ACC-002 | Khách mới | Mở tổng quan (1365 px và 390 px) | Hiện "Xin chào, {tên}.", số dư 0 ₫, điểm 0, "Yêu thích (0)", "So sánh (0)". Không tràn ngang | w15 | ✅ |  |
| WEB-ACC-003 | Khách | Sửa tên và điện thoại, lưu, tải lại; thử tên 1 ký tự | Hiện "Đã lưu thay đổi.", API `profile` khớp, giữ sau khi tải lại. Email chỉ đọc. Tên 1 ký tự: báo lỗi "Tên hoặc số điện thoại không hợp lệ.", server giữ tên cũ | w15 | ✅ |  |
| WEB-ACC-004 | Khách | Thêm 3 địa chỉ: mặc định, không mặc định, mặc định | Sổ địa chỉ có 3 dòng, chỉ dòng cuối là "Mặc định". API chỉ có 1 địa chỉ `is_default` | w15 | ✅ |  |
| WEB-ACC-005 | Khách | Đặt đơn, chờ worker, mở tab Thông báo, bấm "Đánh dấu đã đọc" | Có thông báo "Đã nhận đơn {mã đơn}". Sau khi bấm: nút biến mất, `read_at` có giá trị | w15 | ✅ |  |
| WEB-ACC-006 | Khách demo | Mở tab "Số dư & điểm" | Số dư và điểm khớp API. Số dòng sổ số dư và sổ điểm khớp API. Tổng phát sinh số dư = số dư hiện tại | w15 | ✅ |  |
| WEB-ACC-007 | Khách mới | Đơn ≥ 1 triệu đã giao xong, mở tab điểm | Điểm vẫn 0, sổ điểm ghi "Chưa có phát sinh." (đúng quy tắc 14 ngày) | w15 | ✅ |  |
| WEB-ACC-008 | Khách | Mở `?tab=returns`, bấm phím mũi tên phải, End, mũi tên phải; mở `?tab=` sai | Tab và URL đổi theo phím, quay vòng về Tổng quan. Tab sai thì mở Tổng quan | w15 | ✅ |  |
| WEB-ACC-009 | Khách | Bấm "Đăng xuất" | Hiện "Chào mừng đến BotZone", `/api/session` không còn người dùng | w15 | ✅ |  |
