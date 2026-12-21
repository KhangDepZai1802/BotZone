# ADM-02 · Đơn hàng (duyệt, bàn giao, vận đơn, hủy)

- **Spec:** `admin-api/02-orders.spec.ts`; tầng U: `--flows-sales`.
- Mỗi file spec dùng SKU riêng để không tranh tồn khi chạy song song (README, mục "Cô lập tồn kho").

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-02-A-001 | A | O, D, K, C, khách | Gọi `confirm_order`, `handoff`, `shipment_event`, `cancel_order` và đọc sổ đơn | Chỉ đúng vai trò được phép; vai trò khác 403. Khách được hủy đơn của chính mình; `handoff` cho O và K (D144) | 02 | ✅ |  |
| ADM-02-A-002 | A | D | Duyệt đơn COD | Đơn `confirmed`, D thành người phụ trách | 02 | ✅ |  |
| ADM-02-A-003 | A | D | Gửi lại lệnh duyệt | Cùng khóa: trả kết quả cũ. Khóa mới: 409 `STATE_CONFLICT`. Cùng khóa khác nội dung: 409 `IDEMPOTENCY_CONFLICT` | 02 | ✅ |  |
| ADM-02-A-004 | A | D (nv01, nv02) | Hai người duyệt cùng lúc | Đúng một 200, một 409 | 02 | ✅ |  |
| ADM-02-A-005 | A | D | Duyệt đơn chuyển khoản chưa thu | 409 | 02 | ✅ |  |
| ADM-02-A-006 | A | K | Bàn giao đơn chưa duyệt | 409 | 02 | ✅ |  |
| ADM-02-A-007 | A | K | Bàn giao đơn đã duyệt | Hóa đơn `BZ-HD-yyyymmdd…` phát hành; tồn thực giảm đúng số lượng; phần giữ được nhả; khả dụng không đổi | 02 | ✅ |  |
| ADM-02-A-008 | A | K | Đọc danh sách và chi tiết đơn | Không có tổng tiền, giá, phương thức thanh toán | 02 | ✅ |  |
| ADM-02-A-009 | A | K | Gửi lại lệnh bàn giao | Cùng khóa: cùng số hóa đơn, không trừ kho lần hai. Khóa mới: 409 | 02 | ✅ |  |
| ADM-02-A-010 | A | D, K | Cập nhật vận đơn sai thứ tự | Không nhảy thẳng sang đã giao, không lùi sau khi giao; K bị 403 | 02 | ✅ |  |
| ADM-02-A-011 | A | D | Giao thất bại → giao lại → đã giao → thu COD | Đơn hoàn tất | 02 | ✅ |  |
| ADM-02-A-012 | A | D | Hủy đơn đã duyệt; hủy đơn đã bàn giao | Hàng được nhả; đơn đã bàn giao bị 409 | 02 | ✅ |  |
| ADM-02-A-013 | A | Khách demo, D | Đặt đơn dùng điểm, duyệt, rồi hủy | Điểm bị giữ rồi trừ khi duyệt, trả lại đủ khi hủy | 02 | ✅ |  |
| ADM-02-A-014 | A | O, D, K | Tìm đơn DEMO-G01 (nằm ngoài 200 đơn mới nhất) theo mã | Cả ba vai trò đều tìm được | 02 | ✅ |  |
| ADM-02-A-015 | A | D | Duyệt đơn đã hết hạn | 409 | 02 | ✅ |  |
| ADM-02-A-016 | A | K, D | Bàn giao và hủy cùng lúc | Đúng một bên thắng; trạng thái cuối khớp với hóa đơn | 02 | ✅ |  |
| ADM-02-A-017 | A | Mọi vai trò | Lệnh đặt đơn giúp, thêm khách, tính giá cho khách | Chỉ O và D được | 02 | ✅ |  |
| ADM-02-A-018 | A | D | Thêm khách chỉ có tên và số điện thoại; thêm lại số đó viết kiểu +84; dữ liệu sai; email đã dùng | Khách mới có 0 đơn, email trống, không lộ địa chỉ nội bộ. Trùng số: 409 `CUSTOMER_EXISTS` kèm tên khách cũ. 400 với dữ liệu sai, 409 `EMAIL_IN_USE` | 02 | ✅ |  |
| ADM-02-A-019 | A | D, khách | Đặt giúp 2 chiếc, chuyển khoản, khi giỏ của khách đang có hàng; gửi lại cùng khóa | Đơn `pending` thuộc khách, ghi người đặt, giữ hàng 24 giờ; giỏ của khách còn nguyên; khách thấy đơn; không có đơn thứ hai | 02 | ✅ |  |
| ADM-02-A-020 | A | D, K | Đặt giúp cho khách không email rồi duyệt, bàn giao, giao, thu COD | Đơn `completed`; hóa đơn không in địa chỉ nội bộ | 02 | ✅ |  |
| ADM-02-A-021 | A | D | MoMo/Visa; giá đã đổi; khách không có; tài khoản nhân viên; thiếu phường; vượt tồn | 400, 409 `QUOTE_CHANGED`, 404, 404, 400, 409 `STOCK_CONFLICT` | 02 | ✅ |  |
| ADM-02-U-001 | U | D | Sổ đơn: gõ mã đơn, chọn đơn, bấm "Duyệt đơn" | Tìm ra đúng một đơn; đơn `confirmed`; trang báo "Đã duyệt …"; D là người phụ trách | `--flows-sales` | ✅ |  |
| ADM-02-U-002 | U | K | Mở chi tiết đơn đã duyệt, bấm "Bàn giao hàng", gửi hộp thoại | Tiêu đề không có số tiền; không có nút duyệt/hủy/vận đơn; đơn `handed_off`; hóa đơn phát hành | `--flows-sales` | ✅ |  |
| ADM-02-U-003 | U | D | Chi tiết đơn: "Bắt đầu giao" rồi "Giao thành công" (bấm là ghi, không hỏi) | Vận đơn cuối `delivered`; đơn vẫn `handed_off`; hiện nút "Mở trang Thanh toán" | `--flows-sales` | ✅ |  |
| ADM-02-U-004 | U | D | Chi tiết đơn đang chờ: "Hủy trước bàn giao" | Đơn `cancelled`; tồn khả dụng tăng 1; không còn nút duyệt hay hủy | `--flows-sales` | ✅ |  |
| ADM-02-U-005 | U | O | Chủ cửa hàng một mình chạy đơn COD (D144): "Duyệt đơn" và "Bàn giao hàng" ở khung xem nhanh, rồi trên chi tiết "Bắt đầu giao", "Giao thành công", "Thu …" | Đơn `confirmed` → `handed_off` → `completed`, không cần vai trò khác | `--flows-sales` | ✅ |  |
| ADM-02-U-006 | U | O | Đơn chuyển khoản chưa có tiền: khung xem nhanh (D145) | Nút là "Đã nhận tiền · Duyệt" (không có "Duyệt đơn" bị từ chối); hỏi trước, gửi thì có 1 khoản thu và đơn `confirmed`; trang báo đã duyệt | `--flows-sales` | ✅ |  |
| ADM-02-U-007 | U | D | Đơn hàng: "Tạo đơn mới", khách mới, chọn hàng, địa chỉ, đặt đơn | Số lượng vượt tồn bị chặn; tổng tiền khớp báo giá; đơn mở ra, ghi người đặt | `--flows-stafforder` | ✅ |  |
| ADM-02-U-008 | U | D | "Tạo đơn mới" cho khách đã có, dùng địa chỉ đã lưu | Đơn thuộc đúng khách đó | `--flows-stafforder` | ✅ |  |
