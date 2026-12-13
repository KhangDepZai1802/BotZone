# ADM-01 · Tổng quan (`/api/admin/overview`, trang Tổng quan WinForms)

- **Spec:** `admin-api/01-overview.spec.ts`; tầng U: `tests/BotZone.Admin.UxChecks` mode `--flows-sales`.
- O = chủ cửa hàng, D = nhân viên đơn, K = kho, C = nội dung.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-01-A-001 | A | O, D, K, C, khách, chưa đăng nhập | Đọc `/api/admin/overview` | O/D/K/C đọc được; khách 403; chưa đăng nhập 401 | 01 | ✅ | [''] |
| ADM-01-A-002 | A | O, D, K, C | Đọc tổng quan theo từng vai trò | O có đơn, tồn thấp, nháp; D chỉ đơn; K chỉ tồn thấp; C chỉ nháp nội dung | 01 | ✅ | [''] |
| ADM-01-A-003 | A | O, D | So số đơn theo trạng thái với sổ đơn lọc đúng trạng thái | Mỗi trạng thái: số trên tổng quan bằng tổng dòng của sổ đơn | 01 | ✅ | [''] |
| ADM-01-A-004 | A | K | Đọc tồn thấp | Chỉ SKU còn dưới 5, xếp tăng dần, khớp số khả dụng trên catalogue | 01 | ✅ | [''] |
| ADM-01-U-001 | U | O, D, K, C | Mở WinForms theo từng vai trò, vào Tổng quan | O: OverviewView; D: OrderQueueView; K: WarehouseHomeView; C: ContentHomeView; không lỗi tải; ô "Chờ xác nhận" của D bằng số đơn chờ từ API; trang của K không có số tiền | `--flows-sales` | ✅ | [''] |
