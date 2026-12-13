# W01 · Trang chủ / landing và xem trước bản nháp

- **Spec:** `web/w01-landing.spec.ts`.
- **Nguồn nội dung:** `GET /api/landing` (bản đã xuất bản).
- **Xem trước bản nháp:**
  - C hoặc O tạo link bằng `preview_landing`.
  - Link hết hạn sau 10 phút và chỉ dùng được một lần (mã đổi lấy cookie phiên).

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-LND-001 | Khách | Mở `/vi` (1365 px và 390 px), bấm "Khám phá ngay" | H1 = tiêu đề VI của hero đã xuất bản. Mọi section hero, duo, collection hiện đúng tiêu đề. Không tràn ngang. CTA dẫn tới `/vi/products/{productSlug}` | w01 | ✅ |  |
| WEB-LND-002 | Khách | Mở `/en`, bấm "VI" | Tiêu đề EN, `html lang=en`. Đổi sang `/vi` thì hiện tiêu đề VI | w01 | ✅ |  |
| WEB-LND-003 | C, khách | C lưu nháp hero mới (`save_landing`); khách gọi `preview_landing`; C gọi `preview_landing`; mở link ở máy A, rồi mở lại ở máy B | Khách bị 403. Máy A: thanh "Xem trước bản nháp", mã bị xóa khỏi URL, iframe hiện tiêu đề nháp. `/vi` công khai vẫn là bản cũ. Máy B: báo lỗi, không có iframe. Nháp được trả về như cũ | w01 | ✅ |  |
| WEB-LND-004 | Ẩn danh | Mở `/vi/preview` không có mã | Báo lỗi, không có iframe | w01 | ✅ |  |
