# ADM-04 · Thanh toán & đối soát

- **Spec:** `admin-api/04-payments.spec.ts`; tầng U: `--flows-sales`.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-04-A-001 | A | O, D, K, C, khách | Đọc danh sách thanh toán, `start_payment`, `record_payment` | O, D được; K, C 403; khách không ghi được COD | 04 | ✅ | [''] |
| ADM-04-A-002 | A | D | Thu COD khi chưa giao | Tạo được lần thu; ghi thành công bị 409; lần thu vẫn chờ | 04 | ✅ | [''] |
| ADM-04-A-003 | A | D | Ghi số tiền lệch | 409, không có khoản thu | 04 | ✅ | [''] |
| ADM-04-A-004 | A | D | Thu COD đủ; gửi lại cùng khóa; khóa mới; tạo lần thu mới | Một khoản thu đúng tổng, đơn hoàn tất; cùng khóa không ghi thêm; khóa mới và lần thu mới 409 | 04 | ✅ | [''] |
| ADM-04-A-005 | A | D | Ghi thất bại rồi thu lại thành công | Lần đầu không có khoản thu; lần sau đơn hoàn tất | 04 | ✅ | [''] |
| ADM-04-A-006 | A | D (nv01, nv02) | Hai người ghi cùng một lần thu | Một 200, một 409, một khoản thu | 04 | ✅ | [''] |
| ADM-04-A-007 | A | D | Đọc danh sách thanh toán | Có lần thu với trạng thái và số tiền đúng | 04 | ✅ | [''] |
| ADM-04-A-008 | A | Khách, D | Chuyển khoản trả trước: khách tự ghi; D ghi đủ; duyệt | Khách bị chặn; D ghi được; duyệt được; khoản thu trước bàn giao | 04 | ✅ | [''] |
| ADM-04-A-009 | A | D | Ghi thanh toán cho đơn đã hủy | 409 | 04 | ✅ | [''] |
| ADM-04-A-010 | A | D | Hai lần thu cùng chờ cho một đơn chuyển khoản | Ghi lần thứ hai 409; chỉ một khoản thu | 04 | ✅ | [''] |
| ADM-04-A-011 | A | D, O | Hủy đơn đã trả trước | Báo cần hoàn; đơn vào Hoàn tiền với đúng số đã thu | 04 | ✅ | [''] |
| ADM-04-U-001 | U | D | Chi tiết đơn đã giao → "Đối soát khoản thu" → trang Thanh toán → "Xác nhận thu" | Trang Thanh toán mở đúng đơn, mặc định "thành công", số tiền 630.000 ₫; đơn hoàn tất; một khoản thu đúng số | `--flows-sales` | ✅ | [''] |
