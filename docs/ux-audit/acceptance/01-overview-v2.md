# 01 · Tổng quan · vòng 2 · ĐÃ NGHIỆM THU ([D09](../decisions.md))

04/12/2026. Thay biên bản [vòng 1](01-overview.md). Quyết định [D08](../decisions.md).

## Trước và sau

| Vai trò | Trước | Sau | Ảnh |
|---|---|---|---|
| Chủ | 3 ô tiền, biểu đồ tròn bị đơn đã giao lấn át, sắp hết hàng chỉ hiện SKU, không có việc cần duyệt | Danh sách **Cần quyết định** (kiểm kê, phiếu nhập, trả hàng, thu cũ, bảo hành, hoàn tiền lỗi), cột hóa đơn theo ngày, các bước đơn hàng, sắp hết hàng theo tên | [trước](../evidence/screens/01b-owner-before.png) · [sau](../evidence/screens/01b-owner-after.png) |
| Nhân viên đơn | 4 nút "Mở danh sách" giống nhau | Chọn nhóm việc, xem đơn và **xác nhận ngay tại trang**, xong tự sang đơn kế | [trước](../evidence/screens/01b-order-before.png) · [sau](../evidence/screens/01b-order-after.png) · [sau khi xác nhận](../evidence/screens/01b-order-confirmed.png) |
| Kho | 3 số thống kê, 2 biểu đồ phiếu nhập | 5 hàng đợi (xuất, nhập, kiểm định, kiểm kê, sắp hết), bước hiện tại và nút bước kế tiếp | [trước](../evidence/screens/01b-warehouse-before.png) · [sau](../evidence/screens/01b-warehouse-after.png) |
| Nội dung | 3 ô số và bảng | Tình trạng Việt/Anh từng khối, bản công khai so với bản nháp, xem nội dung rồi biên tập đúng khối | [trước](../evidence/screens/01b-content-before.png) · [sau](../evidence/screens/01b-content-after.png) |

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình của bản trước, không bấm giờ. "Sau" là lượt chạy thật trên bản sao dữ liệu.

| Tác vụ | Trước | Sau |
|---|---|---|
| Nhân viên đơn xác nhận một đơn chờ | Mở danh sách → chọn đơn → duyệt: 3 lần bấm, 2 màn hình | **1 lần bấm**, 1 màn hình (đơn chờ lâu nhất đã chọn sẵn; không hỏi lại, giống màn Đơn hàng) |
| Kho bàn giao một đơn | Mở nhóm menu → Đơn hàng → lọc (2) → chi tiết → bàn giao → xác nhận: khoảng 7 lần, 3 màn hình | **1 lần bấm + Enter**, 1 màn hình và 1 hộp xác nhận |
| Chủ mở hồ sơ cần duyệt | Vào từng module, tự tìm trạng thái chờ | **1 lần bấm** vào dòng, mở đúng hồ sơ |
| Nội dung tới khối cần sửa | Chọn dòng → Sửa khối | Chọn dòng → Biên tập khối (không đổi), xem trước được cả hai ngôn ngữ |

## Kiểm chứng

| Ca | Vai trò | Kết quả |
|---|---|---|
| Xác nhận đơn: chờ 6→5, đã xác nhận 5→6, đơn kế được chọn | D | PASS |
| Bàn giao: 6→5, đã bàn giao 84→85, lô 116→115 | K | PASS |
| Lỗi nghiệp vụ từ máy chủ ("Phân bổ tồn không khớp", "Đơn chưa có nhân viên phụ trách") hiện ngay trong hộp thoại | K | PASS |
| Số trên từng ô khớp danh sách đích, gồm đơn ngoài 200 đơn gần nhất | D | PASS |
| Bấm việc cần duyệt, bước đơn, ô tiền, sắp hết: mở đúng nơi và đúng bộ lọc | O | PASS |
| K không nhận tiền; C bị 403 ở đơn và kho; D bị 403 ở kho | K/C/D | PASS |
| Nguồn lỗi một phần hiện "—" hoặc "2+", không hiện 0 giả; có Thử lại | 4 vai trò | PASS · [chủ](../evidence/screens/01b-error-o-partial.png) · [toàn phần](../evidence/screens/01b-error-o-full.png) · [đơn](../evidence/screens/01b-error-d-full.png) · [kho](../evidence/screens/01b-error-k-partial.png) |
| 1366×768 và cửa sổ nhỏ nhất 1000×700 ở 125% | 4 vai trò | PASS · [chủ](../evidence/screens/01b-owner-compact.png) · [đơn](../evidence/screens/01b-order-compact.png) · [kho](../evidence/screens/01b-warehouse-compact.png) · [nội dung](../evidence/screens/01b-content-compact.png) |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

Solution Release 0 lỗi 0 cảnh báo. UxChecks 341/341 và năm bộ riêng, smoke 126/126 (mặc định 35, redesign 62, vai trò 16, kho 13), hồi quy 6/6. [Chi tiết](../evidence/round2-checks.json). Trong ảnh, tên và địa chỉ người nhận bị che.

Mở trang: O 244–269 ms, D 107–136 ms, K 133–157 ms, C 145–195 ms (dải của nhiều lượt trên bản sao cục bộ).

## Điểm tự chấm

Lấy mức thấp nhất giữa các vai trò.

| Tiêu chí | Trọng số | Điểm | Vì sao chưa 5 |
|---|---|---|---|
| Luồng và bàn giao | 30 | 4 | Chủ phải sang màn của module kia để duyệt |
| Dễ dùng | 25 | 4 | Chưa có nhân viên thật thử |
| Thông tin và quyền | 15 | 4 | Xem phần thiếu bên dưới |
| Thẩm mỹ | 15 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | 4 | Chỉ kiểm 125% |
| Trực quan hóa | 5 | 4 | Biểu đồ ngày chuyển sang tháng khi quá 62 ngày hoặc 500 hóa đơn |

**80/100, dưới mốc PASS 85.** Vòng 1 không chấm sau sửa; baseline có 18/65 điểm chứng minh được.

## Còn thiếu vì API chưa có

- Chủ chưa thấy giao hàng thất bại, và chứng từ giảm chưa hoàn lần đầu.
- Nội dung chưa thấy sản phẩm nào thiếu bản Việt/Anh.

Không thêm API vì ngoài phạm vi Khang duyệt.
