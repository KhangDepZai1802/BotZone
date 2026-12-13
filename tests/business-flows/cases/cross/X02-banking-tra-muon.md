# X02 · Chuyển khoản trả muộn → đối soát → hoàn tiền

- **Spec:** `cross/x02-late-banking.spec.ts` (chạy tuần tự, SKU riêng CASE18MAX-DEMO).
- **Ngoại lệ:** X02-001 dùng `fixtures/clock.ts` để đặt `expires_at` về quá khứ thay vì chờ hết hạn thật; phần còn lại đi qua command thật và worker.
- **Bug:** BUG-004 (đơn đã hoàn đủ vẫn "Chờ đối soát"), BUG-005 (web nói sai trạng thái đơn hết hạn / đối soát / đã hủy).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X02-001 | A + web | Worker, khách | Đơn chuyển khoản quá hạn, chưa có tiền | Đơn `expired`, hàng được nhả; web "Hết hạn" và "Đơn đã hết hạn thanh toán nên sẽ không được giao." | x02 | ✅ | ['BUG-005'] |
| X02-002 | A + web | D, K, khách | Tiền về muộn: D ghi nhận | Đơn `reconciliation`, một khoản thu, không giữ hàng; duyệt và bàn giao 409; web "Chờ đối soát" với câu giải thích hoàn tiền | x02 | ✅ | ['BUG-005'] |
| X02-003 | A | O, D, K, C | Đọc hồ sơ hoàn tiền | Có dòng đơn đối soát với đúng số đã thu; O, D thấy; K, C 403 | x02 | ✅ | [''] |
| X02-004 | A | O, D | Hoàn thất bại | Chỉ O được hoàn; thất bại không đóng hồ sơ, đơn vẫn đối soát, còn nguyên số phải hoàn | x02 | ✅ | [''] |
| X02-005 | A | O, khách | Hoàn thành công | Hồ sơ hết số phải hoàn; đơn thành `cancelled`; khách có thông báo hoàn tiền và thấy lần hoàn trong đơn | x02 | ✅ | ['BUG-004'] |
| X02-006 | A | O | Bấm hoàn lần nữa | `no_payment_to_refund`; không có lần hoàn mới; đơn vẫn đã hủy | x02 | ✅ | ['BUG-004'] |
| X02-007 | web | Khách | Mở đơn sau khi hoàn | "Đã hủy", "Đơn đã hủy nên sẽ không được giao.", dòng "Đã hoàn demo" đúng số tiền; không còn chữ cũ | x02 | ✅ | ['BUG-005'] |
