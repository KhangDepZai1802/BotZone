# X03 · Trả hàng → duyệt → nhận → kiểm → chứng từ giảm → hoàn tiền (khách → D → K → O)

- **Spec:** `cross/x03-return-refund.spec.ts` (chạy tuần tự; mỗi bước kiểm cả API quản trị lẫn trang web của khách).
- Sản phẩm và khách riêng; đơn 1 món 990.000 ₫ + giao 30.000 ₫, giao xong và đã thu COD. Trang đơn, trang tài khoản dùng `/vi`.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X03-001 | A + web | Khách, D | Khách mở trang đơn, "Yêu cầu trả hàng", chọn món, "Gửi yêu cầu" | "Đã gửi yêu cầu trả hàng."; tab Trả hàng của tài khoản "Đã gửi yêu cầu"; D thấy hồ sơ `requested` đúng đơn | x03 | ✅ |  |
| X03-002 | A + web | D, K | D duyệt tiếp nhận; K nhận hàng; K kiểm "mới, đủ điều kiện" | Hồ sơ `approved` rồi `inspected`; web "Đã kiểm định" | x03 | ✅ |  |
| X03-003 | A + web | O, K, D | O duyệt, nhập lại kho | Chứng từ giảm 1.020.000 ₫ (gồm phí giao); lô về 2, cách ly 0; K đọc quyết định không thấy số tiền; D thấy hồ sơ trong hàng hoàn, còn 1.020.000 ₫; web "Đã lập điều chỉnh" | x03 | ✅ |  |
| X03-004 | A + web | O, khách | O hoàn thất bại; O hoàn thành công | Sau lần thất bại trang đơn chưa có khoản hoàn; sau lần thành công: hồ sơ trả `closed`, còn hoàn 0, 1 lần lỗi; trang đơn "Đã hoàn demo 1.020.000 ₫"; web "Đã đóng"; khách có thông báo hoàn tiền | x03 | ✅ |  |
