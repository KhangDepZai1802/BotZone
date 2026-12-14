# ADM-13 · Trả hàng

- **Spec:** `admin-api/13-returns.spec.ts`; tầng U: `--flows-aftersales`.
- Mỗi test có đơn đã giao của sản phẩm nháp riêng (lô riêng), nên số tồn, cách ly và số tiền chứng từ so được chính xác.
- Quy trình: khách gửi → D duyệt tiếp nhận → K nhận hàng → K kiểm → O quyết định (lập chứng từ giảm, về tồn hay giữ cách ly; hoặc từ chối) → D gửi trả nếu từ chối.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-13-A-001 | A | O, D, K, C, khách | Gọi từng lệnh trả hàng; đọc `admin/data/returns` | `request_return`: khách. Tiếp nhận và gửi trả: D (O 403). Nhận, kiểm: K. Quyết định: O. Đọc: O, D, K | 13 | ✅ |  |
| ADM-13-A-002 | A | Khách, D | Khách gửi yêu cầu một món lỗi | Hồ sơ `requested` đúng món, lý do; khách có thông báo | 13 | ✅ |  |
| ADM-13-A-003 | A | D, K | D duyệt tiếp nhận; duyệt lần hai; hồ sơ khác D từ chối rồi K kiểm | Ghi người và ghi chú, khách thấy ghi chú; lần hai 409; hồ sơ bị từ chối thì K kiểm 409 | 13 | ✅ |  |
| ADM-13-A-004 | A | K, O, D | K nhận/kiểm hồ sơ chưa tiếp nhận; O quyết định khi chưa kiểm; D gửi trả hồ sơ đang xử lý | Đều 409, hồ sơ không đổi | 13 | ✅ |  |
| ADM-13-A-005 | A | D, K, O | Nhận → kiểm "mới, đủ điều kiện" → O duyệt về tồn | Chứng từ `CN-…` 990.000 ₫; lô về 2, cách ly 0; K đọc quyết định không thấy số tiền | 13 | ✅ |  |
| ADM-13-A-006 | A | K, O | Kiểm "đã mở hộp"; O cho về tồn; O giữ cách ly | Về tồn 409; giữ cách ly thì vẫn lập chứng từ, lô không cộng, cách ly 1 | 13 | ✅ |  |
| ADM-13-A-007 | A | K, O, D | Kiểm "không đủ điều kiện" → O xác nhận từ chối → D gửi trả kèm mã vận đơn; gửi lần hai | Hết cách ly; khách nhận mã vận đơn; lần hai 409 | 13 | ✅ |  |
| ADM-13-A-008 | A | D | Hồ sơ bị từ chối ngay khi tiếp nhận; D bấm gửi trả | 409 "hàng chưa về cửa hàng"; không ghi gửi trả (D142) | 13 | ✅ | BUG-011 |
| ADM-13-A-009 | A | Khách | Đơn giao 15 ngày trước gửi yêu cầu | 409 quá hạn 14 ngày | 13 | ✅ |  |
| ADM-13-A-010 | A | O | Trả cả đơn; trả một phần | Cả đơn: chứng từ 1.020.000 ₫ (gồm phí giao). Một phần: 990.000 ₫ | 13 | ✅ |  |
| ADM-13-A-011 | A | O | Trả máy có Care chưa dùng | Chứng từ 1.220.000 ₫ (gồm phí Care); gói Care `refunded` | 13 | ✅ |  |
| ADM-13-A-012 | A | K, O | Trả máy có serial: nhận; O duyệt về tồn | Đúng máy đó vào cách ly, rồi khả dụng lại | 13 | ✅ |  |
| ADM-13-A-013 | A | O | Gửi lại lệnh duyệt cùng khóa; khóa mới | Cùng chứng từ; khóa mới 409; chỉ một chứng từ | 13 | ✅ |  |
| ADM-13-A-014 | A | Khách, O | Lý do "giao sai món": thiếu món thực nhận; đủ; O cho về tồn | Thiếu: 400. O về tồn bị 409 kể cả hàng mới; giữ cách ly thì lập chứng từ 1.020.000 ₫ | 13 | ✅ |  |
| ADM-13-U-001 | U | D | Trang Trả hàng: mở hồ sơ mới, chọn "Duyệt gửi trả", ghi chú, bấm nút chính | Hồ sơ `approved`; trang báo "đã duyệt gửi trả" | `--flows-aftersales` | ✅ |  |
| ADM-13-U-002 | U | K | Mở hồ sơ, ghi hàng về kho; chọn "Mới nguyên", "Đủ điều kiện trả", ghi chú, ghi kết quả kiểm | Sau khi nhận: lô cách ly 1. Hồ sơ `inspected`; trang báo "đã ghi kết quả kiểm" | `--flows-aftersales` | ✅ |  |
| ADM-13-U-003 | U | O | Mở hồ sơ, chọn "Về tồn bán mới", ghi chú, lập chứng từ | Hồ sơ `credited`; chứng từ 1.020.000 ₫; lô về 3, cách ly 0; trang báo "đã lập chứng từ giảm CN-…" | `--flows-aftersales` | ✅ |  |
