# X05 · BotZone Care: yêu cầu bảo hành → xử lý → đổi máy (khách → D → K → O → K → D)

- **Spec:** `cross/x05-care.spec.ts` (chạy tuần tự).
- Máy có serial, mua riêng kèm Care; `fixtures/clock.ts` dời kỳ Care để nó bắt đầu từ hôm qua.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X05-001 | A + web | Khách, D | Khách vào `/vi/care`, "Yêu cầu bảo hành", chọn "Lỗi phần cứng", mô tả, "Gửi yêu cầu" | Thẻ gói "Có hiệu lực"; "Đã gửi yêu cầu bảo hành."; nút khóa, ghi "đang có hồ sơ bảo hành chưa xong"; D thấy hồ sơ `requested` | x05 | ✅ |  |
| X05-002 | A + web | D, K, khách | D nhận máy; K kiểm; K kết luận không sửa được; K đổi máy khi O chưa duyệt | Máy cũ vào khu dịch vụ; hồ sơ `replace`, chưa duyệt, K thấy 2 máy thay; K đổi sớm 409; web ghi "Không sửa được · chờ phương án", không ghi "Đã duyệt thay thế" | x05 | ✅ | BUG-012 |
| X05-003 | A + web | O, K, D | O duyệt đổi; K giao máy thay; D đóng | Máy cũ cách ly lỗi, máy mới giao khách, lô còn 1; hồ sơ ghi serial mới; `closed`; khách có thông báo từng bước; web "Đã đóng" | x05 | ✅ |  |
