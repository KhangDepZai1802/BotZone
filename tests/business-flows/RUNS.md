# Nhật ký chạy

Mỗi lần chạy, `tools/summarize.mjs` thêm một dòng vào bảng dưới. Cột "API" là 8 ký tự đầu SHA-256 của `BotZone.Infrastructure.dll` trong bản API e2e đang chạy. Lần chạy toàn bộ phải reset clone `botzone_baseline_test_e2e` từ bản golden trước khi chạy.

| Thời điểm | Project | Pass | Fail | Flaky | Bỏ qua | Thời gian | API | Ghi chú |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 22:33:37 13/12/2026 | web, web-mobile | 11 | 0 | 0 | 0 | 16 s | API 1D2D0E4B | Chạy thử khung với W02 |
| 22:52:55 13/12/2026 | web, web-mobile | 12 | 0 | 0 | 0 | 31 s | API 1D2D0E4B | Xác minh BUG-001, BUG-002 (W12–W14 trên bản storefront đã sửa) |
| 23:06:17 13/12/2026 | web, web-mobile | 113 | 2 | 0 | 0 | 139 s | API 1D2D0E4B | Đợt 1 lần 1 sau reset: 2 fail do outbox chậm khi chạy song song (test chờ quá ngắn), đã nới thời gian chờ |
| 23:09:32 13/12/2026 | web, web-mobile | 115 | 0 | 0 | 0 | 173 s | API 1D2D0E4B | Đợt 1 lần 2 sau reset: toàn bộ storefront xanh |
| 23:12:32 13/12/2026 | web, web-mobile | 115 | 0 | 0 | 0 | 168 s | API 1D2D0E4B | Đợt 1 lần 3, chạy lại không reset: vẫn xanh (test không phụ thuộc dữ liệu sạch) |
| 23:38:27 13/12/2026 | web, web-mobile | 115 | 0 | 0 | 0 | 197 s | API 1D2D0E4B | Sau nghiệm thu đợt 1: thêm hướng dẫn bảo hành tiêu chuẩn (trang Care, chi tiết đơn), toàn bộ storefront chạy lại |
| ~02:19 14/12/2026 | cross | — | 1 | 0 | 0 | — | API 75E874D3 | Ghi tay. Trước khi sửa BUG-005: X02-001 fail trên bản storefront cũ (khung giao hàng vẫn "Đơn đang được chuẩn bị", đơn chuyển khoản bị nhắc COD). BUG-004 thấy trước đó bằng probe: đơn đã hoàn đủ vẫn `reconciliation` |
| ~02:25 14/12/2026 | cross, web | 8 | 0 | 0 | 0 | — | API 75E874D3 | Ghi tay. Xác minh BUG-004, BUG-005 sau khi rebuild API và web: X02-001…007 và WEB-ORD-003 pass. Ngay sau đó `test:flows:admin` 70/70 (42,5 s) |
| 02:33:17 14/12/2026 | web, web-mobile, admin-api, cross, winforms | 185 | 0 | 0 | 0 | 193 s | API 75E874D3 | Đợt 2 (admin bán hàng): reset clone, API 75E874D3 + web build 14/12 02:21 có sửa BUG-004/005; Playwright 185/185; UxChecks --flows-sales 10/10 |
| ~09:20 14/12/2026 | admin-api, cross | 57 | 5 | 0 | 0 | 34 s | API 75E874D3 | Ghi tay. Đợt 3 lần đầu (chỉ 05–10, X06, X09, chưa reset): ADM-06-A-008, ADM-08-A-006, ADM-09-A-011, ADM-10-A-007 fail do BUG-006/009/010/007 (server, chờ Khang); ADM-06-A-006 fail do test kiểm mã HTTP của trang client, đã sửa test |
| ~09:31 14/12/2026 | admin-api | 39 | 0 | 0 | 0 | 27 s | API 8520728D | Ghi tay. Xác minh BUG-006, BUG-007, BUG-009, BUG-010 sau khi rebuild API với D138–D141: 06, 08, 09, 10 pass 39/39 |
| ~09:48 14/12/2026 | winforms | 12 | 3 | 0 | 0 | 37 s | API 8520728D | Ghi tay. `--flows-goods` trên bản WinForms cũ (DLL F9763A69, chưa sửa): ADM-06-U-003 fail (form gửi Care + 0 tháng lên server, chỉ nhận lỗi server), ADM-09-U-004 fail (nút Duyệt vẫn bật, không nhãn, không lý do), ADM-10-U-002 fail (BUG-008: "Vướng hàng giữ cho đơn", "lô sẽ còn -1, ít hơn 0 đang giữ cho đơn"). Hai lần chạy trước đó (09:40, 09:43) hỏng do lỗi của chính harness (tìm hộp thoại theo Name), không tính |
| ~09:51 14/12/2026 | winforms | 15 | 0 | 0 | 0 | 36 s | API 8520728D | Ghi tay. `--flows-goods` trên bản WinForms đã sửa (DLL E3973019): 15/15, gồm ADM-06-U-003, ADM-09-U-004, ADM-10-U-002 |
| 09:52:32 14/12/2026 | web, web-mobile, admin-api, cross, winforms | 247 | 0 | 0 | 0 | 209 s | API 8520728D | Đợt 3 (admin kho và nhập hàng): reset clone, API 8520728D có D138–D141, WinForms có D138/D141/BUG-008; Playwright 247/247; UxChecks --flows-sales 10/10, --flows-goods 15/15 |
| ~10:05 14/12/2026 | admin-api | 13 | 1 | 0 | 0 | — | API 8520728D | Ghi tay. Đợt 4, file 13 lần đầu: ADM-13-A-008 fail (BUG-011: gửi trả hồ sơ bị từ chối khi tiếp nhận trả 200, không phải 409). Các file 12, 14, 15, 16 sau khi sửa test (tiền trong `refund_cases` là chuỗi, mẫu P13-DEMO cần mã máy, trigger lịch sử báo giá, nhãn thông báo) pass 11/11, 8/8, 10/10, 8/8 |
| ~10:20 14/12/2026 | cross | 2 | 1 | 0 | 0 | — | API 8520728D | Ghi tay. X03 4/4, X04 4/4, X07 4/4 pass. X05-002 fail trên bản web cũ (BUG-012: tab Bảo hành ghi "Đã duyệt thay thế" khi O chưa duyệt) |
| ~10:22 14/12/2026 | admin-api, cross | 17 | 0 | 0 | 0 | 31 s | API 812FEAD6 | Ghi tay. Xác minh BUG-011 (D142) và BUG-012 sau khi rebuild API và web: 13 pass 14/14, X05 pass 3/3 |
| ~10:30 14/12/2026 | winforms | 13 | 0 | 0 | 0 | 56 s | API 812FEAD6 | Ghi tay. `--flows-aftersales` lần đầu (chưa reset): 13/13 |
| 10:30:54 14/12/2026 | web, web-mobile, admin-api, cross, winforms | 313 | 0 | 0 | 0 | 266 s | API 812FEAD6 | Đợt 4 (admin hậu mãi): reset clone, API 812FEAD6 có D142, web có sửa BUG-012; Playwright 313/313; UxChecks --flows-sales 10/10, --flows-goods 15/15, --flows-aftersales 13/13 |
