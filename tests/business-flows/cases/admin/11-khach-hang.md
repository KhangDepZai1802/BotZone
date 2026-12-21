# ADM-11 · Khách hàng & điểm

- **Spec:** `admin-api/11-customers.spec.ts`; tầng U: `--flows-sales`.
- ADM-11-A-004 dùng `fixtures/clock.ts` để lùi ngày giao 15 ngày (xem README, mục "Ngoại lệ SQL").

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-11-A-001 | A | O, D, K, C, khách | Đọc danh sách và hồ sơ khách | Chỉ O, D đọc được | 11 | ✅ |  |
| ADM-11-A-002 | A | D | Tìm khách mới theo email; khách đặt đơn | Hạng Member, 0 đơn; sau khi đặt: 1 đơn, hồ sơ có đơn | 11 | ✅ |  |
| ADM-11-A-003 | A | O, khách demo | So số dư, điểm trên hồ sơ với tài khoản khách | Khớp; sổ điểm và sổ số dư cộng ra đúng số dư | 11 | ✅ |  |
| ADM-11-A-004 | A | D, worker | Đơn 2.400.000 ₫ hoàn tất, lùi ngày giao quá hạn trả hàng | Worker cộng đúng 24 điểm, một lần; chi tiêu ròng 2.400.000 ₫ | 11 | ✅ |  |
| ADM-11-A-005 | A | O | Đọc hồ sơ mã không tồn tại và mã nhân viên | 404 | 11 | ✅ |  |
| ADM-11-U-001 | U | D | Trang Khách hàng: tìm theo email, mở hồ sơ | Danh sách còn đúng khách đó; hồ sơ tải xong; dòng thời gian có mã đơn vừa mua | `--flows-sales` | ✅ |  |
| ADM-11-U-002 | U | D | Hồ sơ khách: bấm "Đặt hàng cho khách" | Mở phiếu tạo đơn với đúng khách đã chọn | `--flows-stafforder` | ✅ |  |
