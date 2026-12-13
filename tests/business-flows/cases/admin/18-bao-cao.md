# ADM-18 · Báo cáo hoạt động

- **Spec:** `admin-api/18-operational-reports.spec.ts` (SKU riêng POWER20-DEMO); tầng U: `--flows-sales`.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-18-A-001 | A | O, D, K, C | Đọc sáu loại báo cáo | O sáu loại; D chỉ ưu đãi; K chỉ tồn kho; C không loại nào | 18 | ✅ | [''] |
| ADM-18-A-002 | A | K, O | Đọc tồn kho | K không có giá vốn, giá trị tồn; O có | 18 | ✅ | [''] |
| ADM-18-A-003 | A | O | Đọc tồn kho với hai khoảng ngày | Số lượng như nhau | 18 | ✅ | [''] |
| ADM-18-A-004 | A | Khách, K | Đặt đơn rồi bàn giao | Đặt: khả dụng giảm, đang giữ tăng. Bàn giao: hết giữ, khả dụng không đổi | 18 | ✅ | [''] |
| ADM-18-A-005 | A | O | Bán chạy, biên lợi nhuận sau bàn giao | Cộng đúng số lượng và doanh thu hôm nay; hôm qua không đổi | 18 | ✅ | [''] |
| ADM-18-A-006 | A | Khách, D, O | Đặt đơn dùng mã ưu đãi rồi duyệt | "Đang giữ" tăng; duyệt: "đã dùng" và số tiền giảm tăng 50.000 ₫; D và O thấy cùng số | 18 | ✅ | [''] |
| ADM-18-A-007 | A | O | Hỏi loại báo cáo không tồn tại | 400 | 18 | ✅ | [''] |
| ADM-18-U-001 | U | K | Trang Báo cáo hoạt động | Chỉ có loại tồn kho; số dòng bằng lần đọc API; không có giá vốn | `--flows-sales` | ✅ | [''] |
