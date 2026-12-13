# W12 · Trả hàng (chi tiết đơn → "Yêu cầu trả hàng")

- **Spec:** `web/w12-w14-aftersales.spec.ts`.
- **Quy tắc:**
  - Chỉ trả được hàng lỗi (`defective`) hoặc giao sai (`wrong_item`), và chỉ với đơn đã giao hoặc đã hoàn tất.
  - Mỗi đơn vị hàng chỉ có một yêu cầu trả đang mở.
  - Ảnh bằng chứng là riêng tư.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-RET-001 | Khách | Đơn đã hoàn tất: chọn món, tải ảnh, gửi (1365 px và 390 px); người khác và ẩn danh mở link ảnh | Hiện "Đã gửi yêu cầu trả hàng." Yêu cầu ở trạng thái `requested`. Ảnh: chủ đơn mở được (200), khách khác bị 403/404, ẩn danh bị 401 | w12 | ✅ |  |
| WEB-RET-002 | Khách | Bấm gửi khi chưa chọn món nào | Hiện "Chọn ít nhất một đơn vị hàng.", không có request `request_return` | w12 | ✅ |  |
| WEB-RET-003 | Khách | Gửi `request_return` hai lần cho cùng một đơn vị hàng | Lần hai trả 409 | w12 | ✅ |  |
| WEB-RET-004 | Khách | Mở đơn đang chờ (chưa giao); gọi `request_return` qua API | Không có nút trả hàng; API trả 400 hoặc 409 | w12 | ✅ |  |
