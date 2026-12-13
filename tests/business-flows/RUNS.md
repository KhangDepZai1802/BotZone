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
