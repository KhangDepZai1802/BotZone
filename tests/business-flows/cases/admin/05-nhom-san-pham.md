# ADM-05 · Nhóm sản phẩm

- **Spec:** `admin-api/05-categories.spec.ts`; tầng U: `--flows-goods`.
- Mỗi test tạo nhóm riêng (mã `E2E…`), để ở trạng thái ngừng trừ khi cần kiểm web. Sản phẩm thử chỉ mở bản tiếng Anh, vì các test web đếm catalogue tiếng Việt khi chạy song song.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-05-A-001 | A | O, D, K, C, khách | Gọi `save_category` và đọc `admin/data/categories` | Chỉ O được; D, K, C, khách nhận 403 | 05 | ✅ |  |
| ADM-05-A-002 | A | O | Tạo nhóm mới (mã gõ chữ thường), để ngừng | Mã lưu viết hoa, slug giữ nguyên; nhóm ngừng không có trong danh sách nhóm của web | 05 | ✅ |  |
| ADM-05-A-003 | A | O | Tạo nhóm trùng mã, rồi trùng slug | 409 `STATE_CONFLICT`; không có nhóm mới nào | 05 | ✅ |  |
| ADM-05-A-004 | A | O | Slug có chữ hoa/khoảng trắng/gạch dưới, mã 1 ký tự, thiếu tên VI hoặc EN | 400 `VALIDATION_ERROR`; không ghi gì | 05 | ✅ |  |
| ADM-05-A-005 | A | O | Đổi tên VI/EN của nhóm; gửi lại cùng khóa | Giữ id; cùng khóa trả kết quả cũ; một dòng duy nhất mang tên mới | 05 | ✅ |  |
| ADM-05-A-006 | A + web | O, C | Sản phẩm đã mở bán nằm trong nhóm đang ngừng → bật nhóm → ngừng lại | Nhóm ngừng: sản phẩm không lên web. Bật: web có nút lọc (tên VI/EN) và sản phẩm. Ngừng lại: cả hai biến mất; trang quản trị vẫn đọc được mẫu, ghi rõ nhóm đang ngừng | 05 | ✅ |  |
| ADM-05-U-001 | U | O | Trang Nhóm sản phẩm: "Thêm nhóm", gõ mã/slug/tên, lưu | Nhóm mới có trong danh sách của trang và trên server; trang báo đã lưu | `--flows-goods` | ✅ |  |
| ADM-05-U-002 | U | O | Sửa tên VI của nhóm vừa tạo trong khung sửa dưới hàng, lưu | Server có tên mới, cùng id | `--flows-goods` | ✅ |  |
