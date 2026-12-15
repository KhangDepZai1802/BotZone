# X04 · Thu cũ: yêu cầu → nhận → kiểm → báo giá → khách quyết → chốt → số dư (khách → K → D → O → khách → D → khách)

- **Spec:** `cross/x04-trade-in.spec.ts` (chạy tuần tự).
- Khách gửi yêu cầu trên web chỉ chọn mẫu, không chọn phiên bản, nên món không có giá trần và mọi báo giá của D cần O duyệt.
- Bước cuối đặt hàng trên `/en` vì sản phẩm thử chỉ mở bản tiếng Anh (`fixtures/goods.ts`).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X04-001 | A + web | Khách, K | Khách vào `/vi/trade-in`, chọn mẫu, nhập IMEI, "Gửi yêu cầu thu cũ" | "Đã gửi yêu cầu thu cũ"; K thấy hồ sơ tại quầy, `requested` | x04 | ✅ |  |
| X04-002 | A + web | K, D, khách | K nhận, kiểm; D báo 1.500.000 ₫ | Không có trần, báo giá cần O duyệt; web "Chờ duyệt báo giá", không có nút "Chấp nhận"; khách gọi thẳng API cũng 409 | x04 | ✅ |  |
| X04-003 | A + web | O, khách, D | O duyệt; khách bấm "Chấp nhận" trên web; D chốt; D chốt lần hai | Người báo là D, người duyệt là O; số dư chỉ tăng khi chốt, đúng 1.500.000 ₫ một lần; thẻ "Số dư mua hàng" trên tài khoản 1.500.000 ₫; khách có thông báo | x04 | ✅ |  |
| X04-004 | A + web | Khách, D, K | Khách đặt 1 món (1.020.000 ₫) trên `/en/checkout`, không dùng ưu đãi, bật "Use store credit" (D150); D, K xử lý, giao (không còn tiền phải thu) | Số dư trả 1.020.000 ₫, "To pay" 0; đơn chờ giữ số dư (xin dùng 500.000 ₫ nữa bị 409, 480.000 ₫ được); đơn hoàn tất chỉ có khoản số dư 1.020.000 ₫; số dư còn 480.000 ₫; trang đơn "Store credit used 1,020,000" | x04 | ✅ |  |
