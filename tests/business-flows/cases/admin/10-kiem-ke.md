# ADM-10 · Kiểm kê / điều chỉnh

- **Spec:** `admin-api/10-stock-counts.spec.ts`; tầng U: `--flows-goods`.
- K đề nghị ở trang Kho (07), O quyết định ở trang Kiểm kê (10). Mỗi test dùng lô của sản phẩm riêng.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-10-A-001 | A | O, D, K, C, khách | Gọi `approve_stock_adjustment`; đọc `admin/data/stock_adjustments` | Quyết định: chỉ O. Đọc: O, K | 10 | ✅ |  |
| ADM-10-A-002 | A | K, O | K đề nghị −2 trên lô 6; O duyệt | Lô 4, khả dụng 4; phiếu `approved`, người duyệt, ghi chú, thời điểm | 10 | ✅ |  |
| ADM-10-A-003 | A | K, O | Đề nghị +1 (đếm dư); O duyệt | Lô tăng 1 | 10 | ✅ |  |
| ADM-10-A-004 | A | K, O | O từ chối; rồi duyệt lại | Tồn giữ nguyên; K đọc được ghi chú từ chối; lần hai 409 `ADJUSTMENT_STATE` | 10 | ✅ |  |
| ADM-10-A-005 | A | O | Lý do 2 ký tự; thiếu lựa chọn duyệt/từ chối; lựa chọn sai kiểu | 400; phiếu vẫn chờ | 10 | ✅ |  |
| ADM-10-A-006 | A | Khách, K, O | Lô 3, khách giữ 2; đề nghị −2 rồi −1 | −2: 409 `STOCK_RESERVED`, tồn không đổi. −1: duyệt được, lô 2 giữ 2 | 10 | ✅ |  |
| ADM-10-A-007 | A | K, O | Lô 2, không đơn nào giữ; đề nghị −3; O duyệt | Bị từ chối, tồn không đổi, lý do nói đúng là lô không đủ hàng (không nói "đang giữ cho đơn") | 10 | ✅ | BUG-007 |
| ADM-10-A-008 | A | K, O | Lô thiết bị 3 máy: −1 chọn 0 máy, 2 máy, rồi đúng 1 máy; +1 khôi phục máy chưa bị trừ, rồi đúng máy đó | 400 `SERIAL_QUANTITY_MISMATCH` ×2; máy sang cách ly, lô 2, cách ly 1; khôi phục sai máy 409 `UNIT_STATE`; đúng máy thì lô 3, cách ly 0 | 10 | ✅ |  |
| ADM-10-A-009 | A | K, O | Duyệt phiếu của lô A bằng máy của lô B | 404; lô B không đổi | 10 | ✅ |  |
| ADM-10-A-010 | A | O (hai phiên) | Hai phiên cùng lúc: một duyệt, một từ chối | Đúng một phiên được; tồn đổi đúng một lần theo phiên thắng | 10 | ✅ |  |
| ADM-10-A-011 | A | O | Gửi lại lệnh duyệt cùng khóa | Cùng kết quả; tồn chỉ giảm một lần | 10 | ✅ |  |
| ADM-10-U-001 | U | O | Trang Kiểm kê: chọn phiếu −1 của K (từ ADM-07-U-001), xem khung quyết định, duyệt kèm ghi chú | Khung ghi "lô từ N thành N−1"; server `approved`; lô giảm 1 | `--flows-goods` | ✅ |  |
| ADM-10-U-002 | U | O | Chọn phiếu trừ nhiều hơn số trong lô (không đơn nào giữ) | Nút duyệt khóa; câu giải thích nói lô không đủ hàng, không nói "đang giữ cho đơn", không hiện số âm | `--flows-goods` | ✅ | BUG-008 |
| ADM-10-U-003 | U | O | Từ chối phiếu đó kèm ghi chú | Server `rejected`, có ghi chú; tồn giữ nguyên | `--flows-goods` | ✅ |  |
