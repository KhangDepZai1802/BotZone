# X01 · Đơn COD xuyên vai trò (khách → D → K → D → O)

- **Spec:** `cross/x01-cod-order.spec.ts` (chạy tuần tự; mỗi bước kiểm cả web của khách lẫn API quản trị).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X01-001 | A + web | Khách, D | Khách đặt 2 × AirTag COD qua checkout | Tổng 1.230.000 ₫; đơn vào hàng chờ của D | x01 | ✅ | [''] |
| X01-002 | A + web | D, K, khách | D duyệt | Khách thấy "Đã xác nhận"; K thấy đơn cần bàn giao, không thấy tiền | x01 | ✅ | [''] |
| X01-003 | A + web | K, khách, D | K bàn giao | Hóa đơn phát hành; khách thấy hóa đơn trong tài khoản; D tra được, "chưa thu" | x01 | ✅ | [''] |
| X01-004 | A + web | D, khách | D cập nhật đang giao rồi đã giao | Khách thấy "Hành trình giao hàng"; đơn chưa hoàn tất vì chưa thu COD | x01 | ✅ | [''] |
| X01-005 | A + web | D, khách | D thu COD | Web "Hoàn tất"; hóa đơn đã thu đủ; khách tải được PDF hóa đơn | x01 | ✅ | [''] |
| X01-006 | A | O | Đọc nhật ký theo mã đơn | Đủ chuỗi đặt → duyệt → bàn giao → 2 lần vận đơn → thu, đúng người và đúng thứ tự | x01 | ✅ | [''] |
