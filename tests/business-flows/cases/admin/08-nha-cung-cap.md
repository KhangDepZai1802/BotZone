# ADM-08 · Nhà cung cấp

- **Spec:** `admin-api/08-suppliers.spec.ts`; tầng U: `--flows-goods`.
- Mỗi test tạo nhà cung cấp riêng (`E2E-NCC-…`). Không sửa `DEMO-SUPPLIER`.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-08-A-001 | A | O, D, K, C, khách | Gọi `save_supplier`, đọc `admin/data/suppliers`, đọc bộ chọn | O và K được; D, C, khách 403; D và C không có nhà cung cấp trong bộ chọn | 08 | ✅ |  |
| ADM-08-A-002 | A | K, O | K thêm nhà cung cấp | Có trong danh bạ đúng bốn trường; có trong bộ chọn của K và O | 08 | ✅ |  |
| ADM-08-A-003 | A | O | Thêm nhà cung cấp trùng mã | 409; tên cũ giữ nguyên | 08 | ✅ |  |
| ADM-08-A-004 | A | O, K | Ngừng giao dịch khi có một phiếu nháp và một phiếu đã duyệt | Mất khỏi bộ chọn; lập phiếu mới và duyệt phiếu nháp bị 409 `SUPPLIER_INACTIVE`; phiếu đã duyệt vẫn nhận hàng; mở lại thì duyệt được | 08 | ✅ |  |
| ADM-08-A-005 | A | O, K | Đổi tên và xóa liên hệ | Phiếu nhập cũ hiện tên mới, cùng mã | 08 | ✅ |  |
| ADM-08-A-006 | A | O | Gọi thẳng API với mã trống, mã 1 ký tự, tên trống, tên toàn khoảng trắng | Server từ chối 400 như trang 08 kiểm | 08 | ✅ | BUG-009 |
| ADM-08-A-007 | A | K | Gửi lại cùng khóa (mất phản hồi) | Cùng id, không thêm dòng | 08 | ✅ |  |
| ADM-08-U-001 | U | K | Trang Nhà cung cấp: "Thêm nhà cung cấp", gõ mã chữ thường, tên, liên hệ, lưu | Server có nhà cung cấp, mã viết hoa | `--flows-goods` | ✅ |  |
| ADM-08-U-002 | U | K | Thêm nhà cung cấp trùng mã với nhà cung cấp vừa tạo | Trang chặn trước khi gửi, nêu tên nhà cung cấp đang giữ mã; server không có dòng mới | `--flows-goods` | ✅ |  |
