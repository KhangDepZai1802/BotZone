# W03 · Chi tiết sản phẩm (`/vi/products/{slug}`)

- **Spec:** `web/w03-w05-product-compare-wishlist.spec.ts`.
- **Đối chiếu:** `GET /api/catalogue`.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-PDP-001 | Khách | Từ danh mục Mac bấm "Khám phá" trên MacBook Air M4 (1365 px và 390 px) | URL có `?variant=` của bản còn hàng. Tên, giá, mô tả và số phiên bản khớp API. Có dòng "{n} sản phẩm sẵn sàng giao". Không tràn ngang | w03 | ✅ |  |
| WEB-PDP-002 | Khách | Chọn phiên bản hết hàng | URL đổi `variant`, nút được đánh dấu chọn, giá đổi. Hiện "Tạm hết hàng · Không nhận đặt trước", nút thêm vào giỏ bị khóa | w03 | ✅ |  |
| WEB-PDP-003 | Khách | Tick BotZone Care, bấm "Thêm vào giỏ hàng" (1365 px và 390 px) | Ô Care ghi phí và "12 tháng sau {n} tháng bảo hành tiêu chuẩn". Nút đổi thành "Đã thêm vào túi", giỏ có số 1, localStorage lưu `care: true` | w03 | ✅ |  |
| WEB-PDP-004 | Khách | Danh mục `sort=price-desc&stock=available&page=2`, mở một sản phẩm, bấm "Tiếp tục khám phá" | Quay về đúng URL cũ, vẫn ở trang 2 | w03 | ✅ |  |
| WEB-PDP-005 | Khách | Mở Apple Pencil Pro | Các nhóm thông số khớp `technicalSpecs`. "Kết nối hoàn hảo." liệt kê đúng `compatibleProducts` | w03 | ✅ |  |
| WEB-PDP-006 | Khách | Mở slug không tồn tại | Hiện "Không tìm thấy sản phẩm.", header vẫn hiện | w03 | ✅ |  |
