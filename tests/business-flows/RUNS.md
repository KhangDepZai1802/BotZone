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
