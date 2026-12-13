# ADM-17 · Thống kê hóa đơn

- **Spec:** `admin-api/17-invoice-stats.spec.ts` (dùng nv02 để phạm vi "của tôi" không lẫn với các file khác); tầng U: `--flows-sales`.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-17-A-001 | A | O, D, K, C, khách | Đọc thống kê | Chỉ O, D | 17 | ✅ | [''] |
| ADM-17-A-002 | A | D, O | So tập hóa đơn trong thống kê | D chỉ hóa đơn mình phụ trách; O thấy tất cả | 17 | ✅ | [''] |
| ADM-17-A-003 | A | D | Thống kê theo nhân viên khác / theo chính mình | Nhân viên khác 403; chính mình được | 17 | ✅ | [''] |
| ADM-17-A-004 | A | D | So tổng, các dòng, và tập hóa đơn mở từ thống kê | Ba số bằng nhau (cùng kỳ, cùng nhân viên) | 17 | ✅ | [''] |
| ADM-17-A-005 | A | D | Thu COD rồi đọc chỉ tiêu "Đã thu" | Tăng đúng số đã thu | 17 | ✅ | [''] |
| ADM-17-A-006 | A | D | Thống kê theo SKU sau một hóa đơn 3 món | Số lượng +3, giá trị +1.800.000 ₫ | 17 | ✅ | [''] |
| ADM-17-A-007 | A | D | Gửi tham số sai | 400 | 17 | ✅ | [''] |
| ADM-17-U-001 | U | D | Trang Thống kê hóa đơn | Có hóa đơn D vừa xử lý; tổng và số hóa đơn bằng đúng lần đọc API cùng tham số | `--flows-sales` | ✅ | [''] |
