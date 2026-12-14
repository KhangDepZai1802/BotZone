# ADM-06 · Sản phẩm và phiên bản

- **Spec:** `admin-api/06-products.spec.ts`; tầng U: `--flows-goods`.
- Sản phẩm thử là nháp, hoặc chỉ mở bản tiếng Anh (lý do ở `fixtures/goods.ts`).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-06-A-001 | A | O, D, K, C, khách | Gọi `create_product`, `create_variant`, `update_variant`, `update_product_status`, `set_compatibility`, `update_translation`; đọc `products`, `catalogue` | Lệnh mẫu/phiên bản/giá chỉ O; `update_translation` chỉ C (O cũng 403); cả bốn vai trò đọc được; khách 403 | 06 | ✅ |  |
| ADM-06-A-002 | A | O, C | O tạo mẫu | Mẫu `draft`, có bản VI và EN nháp mang tên, chưa có phiên bản; web chưa có | 06 | ✅ |  |
| ADM-06-A-003 | A | O | Tạo mẫu với URL nguồn http, slug sai, thiếu tên EN, trùng slug, trùng mã mẫu | 400 hoặc 409; không để lại mẫu dở | 06 | ✅ |  |
| ADM-06-A-004 | A | O | Thêm phiên bản; rồi trùng SKU, trùng bộ thuộc tính (khác thứ tự), Care khi bảo hành 0 tháng, chế độ theo dõi lạ, giá âm | SKU lưu viết hoa; các trường hợp sai bị 409/400; mẫu chỉ có một phiên bản | 06 | ✅ |  |
| ADM-06-A-005 | A | C (hai phiên) | Hai phiên cùng mở bản EN rồi lưu; sau đó xuất bản từ bản mới | Phiên sau 409 `CONTENT_CONFLICT`, không ghi đè; xuất bản từ bản mới được; bản VI vẫn nháp; mô tả trống bị 400 | 06 | ✅ |  |
| ADM-06-A-006 | A + web | O, C | Mở bán mẫu có bản EN đã xuất bản, rồi chuyển "ngừng kinh doanh" | `/en` có sản phẩm, "Out of stock"; `/vi` hiện "Không tìm thấy sản phẩm" vì bản VI còn nháp; ngừng thì mất khỏi `/en` | 06 | ✅ |  |
| ADM-06-A-007 | A + web | O | Sửa giá; ngừng bán phiên bản | Web đổi giá ngay; phiên bản ngừng biến mất khỏi web | 06 | ✅ |  |
| ADM-06-A-008 | A | O | Sửa phiên bản: Care 200.000 ₫ với bảo hành 0 tháng; lưu mà không gửi trường phí Care | Cùng quy tắc như lúc tạo: 400. Thiếu trường phí Care không biến thành "Care 0 ₫" | 06 | ✅ | BUG-006 |
| ADM-06-A-009 | A | O | Đổi trạng thái mẫu sang giá trị lạ; mẫu không tồn tại; lần lượt bốn trạng thái hợp lệ | 400; 404; cả bốn trạng thái lưu được | 06 | ✅ |  |
| ADM-06-A-010 | A + web | O | Ghép phụ kiện với hai iPhone; ghép với chính nó; xóa danh sách | Lưu đúng hai máy, web hiện slug hai máy; tự ghép bị 400; danh sách rỗng xóa hết | 06 | ✅ |  |
| ADM-06-U-001 | U | O | Trang Sản phẩm: chọn mẫu thử, "Sửa giá / mở bán", đổi giá, lưu | Server có giá mới; phí Care để trống vẫn là "không có Care" | `--flows-goods` | ✅ |  |
| ADM-06-U-002 | U | C | Trang Sản phẩm: mở nội dung EN của mẫu thử, sửa mô tả, "Lưu nháp" | Server có mô tả mới, bản EN vẫn nháp; bản VI không đổi | `--flows-goods` | ✅ |  |
| ADM-06-U-003 | U | O | "Sửa giá / mở bán": gõ phí Care 200.000 ₫, bảo hành tiêu chuẩn 0 tháng, bấm lưu | Form chặn trước khi gửi, báo ngay ở ô bảo hành "Care cần thời hạn bảo hành tiêu chuẩn…" (D138); server giữ nguyên | `--flows-goods` | ✅ | BUG-006 |
