# 17 · Thống kê hóa đơn: mở hóa đơn theo kỳ (F17) · ĐÃ NGHIỆM THU

10/12/2026, đợt "Báo cáo 17 + 18" ([D51](../decisions.md)). Hồ sơ module: [modules/17.md](../modules/17.md). Tab Theo sản phẩm đã nghiệm thu ở [17-product-stats.md](17-product-stats.md) và giữ nguyên. Phần 18 của đợt: [18-operational-reports.md](18-operational-reports.md). Đề xuất Claude tự chọn: [D58](../decisions.md).

## Lỗi

Ở tab Theo thời gian, nhân viên đơn bấm đúp một kỳ để mở hóa đơn của kỳ đó. Con số thống kê chỉ tính hóa đơn do người đó phụ trách (máy chủ lọc theo `responsible_staff_id`), nhưng danh sách Hóa đơn được đọc rộng hơn, nên danh sách mở ra không khớp con số vừa bấm.

Tái hiện trên bản sao, nhân viên 01, kỳ 10/2026:

| | Số hóa đơn | Tổng |
|---|---|---|
| Thống kê | 3 | 300.136 ₫ |
| Danh sách mở ra, trước khi sửa | 4 | 10.800.136 ₫ (thêm hóa đơn G08 của nhân viên 02) |
| Danh sách mở ra, sau khi sửa | 3 | 300.136 ₫ |

## Sửa

- Khi nhân viên đơn mở hóa đơn từ một kỳ (hoặc một sản phẩm), bộ lọc của danh sách có thêm điều kiện "Nhân viên phụ trách = tôi", ghép AND với bộ lọc đang dùng. Nhóm theo nhân viên đã có điều kiện riêng nên không ghép thêm. Chủ không đổi.
- Không đổi quyền: nhân viên đơn vẫn mở được danh sách Hóa đơn rộng như trước từ menu; chỉ đường mở từ thống kê mới mang điều kiện.
- **Nói trước khi bấm.** Cạnh nút Đường · Thanh · Bảng có một dòng chữ nhỏ:
  - "Bấm đúp một kỳ để mở hóa đơn của kỳ đó", với nhân viên đơn thêm "· chỉ hóa đơn do tôi phụ trách";
  - chỉ tiêu khác Giá trị hóa đơn: "Mở hóa đơn nguồn chỉ có ở chỉ tiêu Giá trị hóa đơn: chỉ tiêu này tính theo ngày chứng từ giảm hoặc ngày giao dịch.";
  - nhóm theo sản phẩm ở cấp mã phiên bản: "Chọn cấp Mẫu sản phẩm để mở hóa đơn nguồn."

  Trước đây người dùng chỉ biết sau khi bấm và đọc dòng trạng thái.
- Mới: từ 18, nút **Xem theo kỳ** mở tab Theo sản phẩm, chọn sẵn sản phẩm (xem biên bản 18).

## Kiểm tra

Chạy trong mode `--reports` (87/87), trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`:

- `reports-17-staff-periods-open-what-they-count`: với nhân viên 01, mọi kỳ có hóa đơn (7 kỳ) được mở lần lượt; danh sách mở ra, đọc lại qua `api/admin/invoices/search`, có đúng số hóa đơn và tổng tiền của kỳ trong thống kê. Lỗi giả bỏ điều kiện nhân viên làm kiểm tra này trượt ở kỳ 10/2026 (4 / 10.800.136 ₫ so với 3 / 300.136 ₫).
- `reports-17-drill-hint-says-scope`: dòng gợi ý của nhân viên đơn có "chỉ hóa đơn do tôi phụ trách".
- `reports-best-opens-17-product`: nút Xem theo kỳ của 18 mở đúng sản phẩm.
- `--product-stats` 111/111: tab Theo sản phẩm (đã nghiệm thu) không đổi, kể cả đường mở hóa đơn theo sản phẩm của nhân viên đơn. Bộ đầy đủ 343/343, smoke đều PASS.

## Ảnh

| | Ảnh |
|---|---|
| Trước: nhân viên 01, bảng theo kỳ | [ảnh](../evidence/screens/17-before-time-table.png) |
| Trước: mở kỳ 10/2026, 4 hóa đơn / 10.800.136 ₫ | [ảnh](../evidence/screens/17-before-drill.png) |
| Sau: bảng theo kỳ có dòng gợi ý | [ảnh](../evidence/screens/17-after-time-table.png) |
| Sau: mở kỳ 10/2026, 3 hóa đơn / 300.136 ₫ | [ảnh](../evidence/screens/17-after-drill.png) |
| Sau: từ 18, Xem theo kỳ cho iPhone 14 | [ảnh](../evidence/screens/18-after-open-17.png) |

## Khang cần xem

1. Danh sách mở từ thống kê của nhân viên đơn giờ chỉ gồm hóa đơn do người đó phụ trách. Đúng ý chưa?
2. Dòng gợi ý cạnh Đường · Thanh · Bảng đã đủ rõ chưa?

## Kết quả nghiệm thu

Khang, 10/12/2026 ([D59](../decisions.md)): Đạt. Không sửa code.
