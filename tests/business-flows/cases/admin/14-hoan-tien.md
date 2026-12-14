# ADM-14 · Hoàn tiền

- **Spec:** `admin-api/14-refunds.spec.ts`; tầng U: `--flows-aftersales`.
- Mỗi test có đơn và chứng từ giảm riêng; test so số dư dùng khách riêng. Tiền trong `refund_cases` là chuỗi số (bigint).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-14-A-001 | A | O, D, K, C, khách | Gọi `execute_refund`; đọc `admin/data/refunds`, `admin/data/refund_cases` | Hoàn: chỉ O. Đọc: O, D | 14 | ✅ |  |
| ADM-14-A-002 | A | O, D, khách | Chứng từ 1.020.000 ₫; O hoàn thất bại; O hoàn thành công | Hồ sơ vào hàng hoàn đủ số liệu; thất bại không đổi số còn hoàn, đếm 1 lần lỗi; thành công: còn 0, hồ sơ trả `closed`, khách thấy khoản hoàn và thông báo | 14 | ✅ |  |
| ADM-14-A-003 | A | O | Gửi lại cùng khóa; khóa mới | Cùng lần hoàn; khóa mới `no_payment_to_refund`, không ghi thêm | 14 | ✅ |  |
| ADM-14-A-004 | A | O, khách | Đơn 1.020.000 ₫ trả 500.000 ₫ bằng số dư, trả cả đơn | Hoàn số dư 500.000 ₫ về số dư, 520.000 ₫ hoàn tiền mô phỏng | 14 | ✅ |  |
| ADM-14-A-005 | A | O | Đơn chuyển khoản đã thu rồi hủy; hoàn theo đơn; hoàn lần hai | Hoàn đúng số đã thu; lần hai không còn gì | 14 | ✅ |  |
| ADM-14-A-006 | A | O | Chứng từ giảm của đơn chưa thu đồng nào | `no_payment_to_refund`, đóng hồ sơ trả, không ghi lần hoàn | 14 | ✅ |  |
| ADM-14-A-007 | A | O (hai phiên) | Hai phiên hoàn cùng chứng từ cùng lúc | Một `completed`, một `no_payment_to_refund`; tổng hoàn bằng chứng từ | 14 | ✅ |  |
| ADM-14-A-008 | A | O | Hoàn theo đơn đang chờ; đơn đã hoàn tất | Cả hai 409 | 14 | ✅ |  |
| ADM-14-U-001 | U | O | Trang Hoàn tiền: mở khoản của chứng từ vừa lập, chọn "Hoàn thành", bấm "Hoàn tiền" | Đã hoàn 1.020.000 ₫, còn 0; hồ sơ trả `closed`; trang báo "đã hoàn 1.020.000 ₫" | `--flows-aftersales` | ✅ |  |
