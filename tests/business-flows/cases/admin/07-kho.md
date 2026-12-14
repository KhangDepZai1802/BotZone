# ADM-07 · Kho và thiết bị

- **Spec:** `admin-api/07-inventory.spec.ts`; tầng U: `--flows-goods`.
- So số tồn trên lô của sản phẩm riêng mà test tự nhập, nên không tranh tồn với file khác.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-07-A-001 | A | O, D, K, C, khách | Đọc `admin/data/inventory`; gọi `request_stock_adjustment`; đọc danh mục tra cứu | Đọc lô: O, K. Đề nghị: chỉ K. D và C không nhận danh sách lô hay máy | 07 | ✅ |  |
| ADM-07-A-002 | A | K, O | Đọc lô vừa nhận 4 cái, giá nhập 612.000 ₫ | K thấy 4/0/0, không có giá vốn; O thấy giá vốn; khả dụng 4 | 07 | ✅ |  |
| ADM-07-A-003 | A | Khách, K, D | Khách đặt 2 trên lô 3; D hủy đơn | Lô giữ 2, khả dụng 1; hủy xong giữ 0, khả dụng 3 | 07 | ✅ |  |
| ADM-07-A-004 | A | K | Lô thiết bị 3 serial | Lô đếm 3 theo máy; tra cứu có đúng 3 mã, đều khả dụng, máy mới | 07 | ✅ |  |
| ADM-07-A-005 | A | K | Đề nghị −2; rồi lý do 3 ký tự, chênh 0, chênh 10.001, lô không có | Phiếu `requested`, tồn chưa đổi; các trường hợp sai bị 400/404; chỉ có một phiếu | 07 | ✅ |  |
| ADM-07-A-006 | A | K | Gửi lại đề nghị cùng khóa (mất phản hồi) | Trả kết quả cũ, không có phiếu thứ hai | 07 | ✅ |  |
| ADM-07-U-001 | U | K | Trang Kho: tìm SKU thử, chọn đúng lô, mở "Đề nghị điều chỉnh", gửi −1 kèm lý do | Server có phiếu `requested` trên đúng lô vừa chọn (không phải lô khác cùng SKU); tồn chưa đổi | `--flows-goods` | ✅ |  |
