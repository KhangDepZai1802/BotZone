# 03 · Hóa đơn: sổ theo ngày kèm tờ hóa đơn · ĐÃ NGHIỆM THU

11/12/2026, đợt 1 của lượt rà các module giữ nguyên ([D107](../decisions.md)), cùng với 11, viền tiêu điểm và dòng phân trang ([biên bản 11](11-customers.md)). Hồ sơ module: [modules/03.md](../modules/03.md). Bản rà trước khi sửa: [07-kept-review.md](../07-kept-review.md). Các đề xuất Claude tự chọn: [D112–D114](../decisions.md).

Không đổi API, đường đọc, lệnh ghi, quyền, thông báo lỗi hay cơ sở dữ liệu. Chỉ sửa client. Nhân viên đơn vẫn đọc được mọi hóa đơn của cửa hàng (D107, câu 2).

## Lỗi

- Chi tiết mở thành hộp thoại. Phần chữ chiếm hết chỗ, bảng mặt hàng bị đẩy xuống: thấy tiêu đề cột mà không thấy dòng hàng nào. Khoản thu, chứng từ giảm và khoản hoàn là các ô nhập chỉ đọc. Không có câu nào nói hóa đơn còn phải thu hay phải hoàn bao nhiêu.
- Với nhân viên đơn, tiêu đề phụ ghi "Dữ liệu của tôi", trong khi danh sách là của cả cửa hàng (125 hóa đơn, 660.342.850 ₫, bằng đúng của chủ).
- Bộ lọc là cây điều kiện AND/OR. Muốn xem "hôm nay" hay "tháng này" phải tự dựng điều kiện.
- Bảng chung 20 dòng một trang, dòng phân trang lệch.

## Sửa

**Sổ hóa đơn (D112).**

- Trên đầu trang là hàng kỳ nhanh: Tất cả, Hôm nay, 7 ngày, Tháng này, Chọn ngày… (chọn từ ngày, đến ngày). Bên phải là Đã phát hành / Bản nháp.
- Sổ chia theo ngày. Mỗi ngày có số hóa đơn và tổng giá trị. Mỗi dòng: giờ, số hóa đơn, khách, giá trị, "N món · người phụ trách · đã giảm …", nhãn thanh toán (Đã thu đủ, Thu một phần, Chưa thu, Đã hoàn, Hoàn một phần).
- Trên sổ: số hóa đơn và tổng giá trị khớp với server cho cả bộ lọc, không chỉ phần đã tải. Menu xếp: mới nhất, cũ nhất, giá trị lớn/nhỏ nhất, theo số hóa đơn.
- Đọc 50 hóa đơn mỗi lần; cuộn tới cuối thì đọc tiếp. Dòng cuối ghi "Đã hiện x/y · cuộn xuống để xem thêm" hoặc "Đã hiện cả N hóa đơn".
- Luôn gửi cách xếp rõ ràng, mặc định ngày phát hành mới nhất. Để trống thì server xếp theo id, sổ lặp tiêu đề ngày.
- Cây điều kiện AND/OR vẫn còn, ở menu "Thao tác" → "Bộ lọc nâng cao…". Đang lọc thì trên sổ có một dòng "Bộ lọc nâng cao: …" với Sửa / Bỏ lọc. Chế độ xem đã lưu vẫn giữ bộ lọc; phần ẩn/hiện cột bỏ vì không còn cột.
- Tiêu đề phụ cho mọi vai trò: "Hóa đơn của cả cửa hàng: các món, tiền đã thu, chứng từ giảm và hoàn tiền."
- Cửa sổ hẹp dưới 900 điểm thì sổ và tờ hóa đơn xếp chồng: Enter mở, Esc hoặc nút quay lại về sổ.

**Tờ hóa đơn (D113).** Bên phải sổ là tờ hóa đơn của dòng đang chọn, các món lên trước.

- Đầu tờ: số hóa đơn, nhãn thanh toán (hoặc "Bản nháp"), giá trị, "Phát hành HH:mm · ngày · đơn … · phụ trách …".
- Khách và nơi giao.
- Các món: SL, đơn giá, thành tiền; biến thể · SKU; serial; dòng bảo hành thụt vào dưới món chính; giảm theo mã, giảm bằng điểm, phần trả bằng số dư; "Đã lập chứng từ giảm cho n/q · mã chứng từ".
- Tổng: trước giảm, giảm giá · mã, tổng hóa đơn, chứng từ giảm, sau điều chỉnh.
- Thanh tiền: đã thu (xanh), đã hoàn (gạch chéo), chưa thu, vạch "sau điều chỉnh"; kèm một câu kết luận, ví dụ BZ-HD-00000066: "Còn phải hoàn 49.000.000 ₫".
- Cuối tờ là các lượt thanh toán, khoản thu, chứng từ giảm và khoản hoàn theo thời gian, rồi tỷ giá lúc mua và giờ đọc.
- Cuộn bằng chuột, PgUp/PgDn, mũi tên, Home/End.
- Nút "Mở đơn …" và "Xuất PDF / Excel" như cũ.
- Hộp thoại hóa đơn mở từ trang khác (Đơn hàng, Thanh toán, Báo cáo…) dùng chung tờ này.

## Giữ nguyên

- Đường đọc `invoices/search`, chi tiết hóa đơn, xuất PDF/Excel, chế độ xem đã lưu.
- Quyền: chủ cửa hàng và nhân viên đơn mở được trang; nhân viên đơn đọc mọi hóa đơn của cửa hàng.
- Trang chỉ đọc. Không thêm lệnh ghi.
- Drill từ Báo cáo (17) sang hóa đơn: kỳ và điều kiện mang theo vẫn áp vào sổ; hàng kỳ ghi đúng khoảng ngày được mở.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm: DLL 8EEC5312.

**UxChecks `--kept` (`KeptChecks.cs`), chung cho 11 và 03: 132/132.** Phần của 03:

- **Sổ ở 1920×1000, 1366×768 và 1000×720, đối chiếu server:** số hóa đơn và tổng giá trị khớp; 50 hóa đơn đầu đúng như server trả; mới nhất trước; mỗi ngày đúng một tiêu đề; hàng kỳ nằm trên trang; xếp chồng dưới 900 điểm, Enter mở và Esc quay về; tờ hóa đơn đúng thứ tự các phần; các món nằm trong màn hình đầu; sổ và tờ đứng cạnh nhau khi đủ rộng.
- **Đọc tiếp:** cuộn tới cuối đọc đủ cả 125 hóa đơn, không trùng.
- **Kỳ:** Hôm nay, 7 ngày, Tháng này khớp số và tổng server trả cho đúng khoảng ngày; Bản nháp chỉ hiện bản nháp.
- **Drill từ Báo cáo:** theo ngày ghi "01/12 – 05/12"; theo năm ghi "01/01 – 31/12".
- **Bộ lọc nâng cao:** có dòng "Bộ lọc nâng cao: …"; Bỏ lọc trả về sổ đầy đủ; đầu trang không còn nút bộ lọc riêng.
- **Tờ hóa đơn có chứng từ giảm và hoàn tiền (BZ-HD-00000066):** đủ các dòng thời gian, đủ các món, câu kết luận đúng số còn phải hoàn; cuộn bằng phím; hộp thoại dùng chung tờ.
- **Nhân viên đơn:** cùng số hóa đơn và tổng với chủ, tiêu đề phụ "của cả cửa hàng", không có nút ghi.

**Lỗi giả, mỗi lỗi chạy trên giao diện thật rồi khôi phục và build lại:**

| Lỗi giả | Kiểm bắt được |
|---|---|
| Tờ hóa đơn bỏ các lượt thanh toán | `invoices-sheet-is-the-invoice` |
| Số hóa đơn trên sổ đếm phần đã tải thay vì cả bộ lọc | `invoices-count-and-value-*` ở cả ba cỡ |
| "Tháng này" thành 30 ngày gần nhất | Lượt kiểm dừng ở "Period month did not apply": kiểm chờ kỳ đúng khoảng ngày rồi mới đối chiếu với server |

Hai lỗi giả không kiểm nào bắt, vì trên dữ liệu thử chúng cho đúng thứ tự như bản thật: xếp theo số hóa đơn thay vì ngày phát hành, và để trống cách xếp (server xếp theo id). Trên bản sao, số hóa đơn và id đều tăng theo giờ phát hành, và truy vấn đầu đã mang sẵn cách xếp mặc định của hợp đồng API. Đã thêm `invoices-sort-sent-explicitly`: kiểm truy vấn gửi đi có cách xếp theo ngày phát hành, mới nhất trước.

**Hồi quy:** Trên DLL cuối 8EEC5312 (bản đã publish vào `artifacts/admin/win-x64`): `--kept` 132/132, bộ đầy đủ 334/334, `--staff` 91/91, `--audit` 90/90, `--product-stats` 111/111 (mở hóa đơn từ sản phẩm), `--orders-only` 81/81, `--settings` 57/57, `--promotions` 96/96, `--reports` 87/87 (drill kỳ sang hóa đơn), `--media` 116/116, `--trade-ins` 61/61, `--care` 56/56, `--refunds` 31/31, `--returns` 49/49, `--payments` 23/23; smoke mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13, `--customers-only` 3, đều qua. Đường mở hồ sơ khách từ trang khác và hộp thoại hóa đơn được kiểm trong `--kept`; bộ đầy đủ và smoke mặc định cũng mở hộp thoại hóa đơn. `--promotions` lần đầu hỏng 2 kiểm vì hai lượt giữ mã của dữ liệu mẫu (TETSALE, FLASH200K, tạo 10/12) đã quá 24 giờ và được server nhả; tạo lại hai lượt giữ trên bản sao (scratchpad `reheld.py`) thì qua. Trang ưu đãi không đổi trong đợt.

## Ảnh

| | Ảnh |
|---|---|
| Trước: danh sách · hộp chi tiết · bộ lọc · nhân viên đơn | [ảnh](../evidence/screens/kept-before/03-list-1920.png) · [ảnh](../evidence/screens/kept-before/03-detail.png) · [ảnh](../evidence/screens/kept-before/03-filter.png) · [ảnh](../evidence/screens/kept-before/03-list-nv01.png) |
| Sau: 1920, sổ và tờ hóa đơn | [ảnh](../evidence/screens/03-after-main.png) |
| Sau: hóa đơn có chứng từ giảm và hoàn · cuối tờ | [ảnh](../evidence/screens/03-after-credit-note.png) · [ảnh](../evidence/screens/03-after-credit-note-end.png) |
| Sau: 1366×768 | [ảnh](../evidence/screens/03-after-1366.png) |
| Sau: cửa sổ 1000×720, sổ · tờ | [ảnh](../evidence/screens/03-after-compact.png) · [ảnh](../evidence/screens/03-after-compact-sheet.png) |
| Sau: Tháng này · bộ lọc nâng cao | [ảnh](../evidence/screens/03-after-month.png) · [ảnh](../evidence/screens/03-after-filtered.png) |
| Sau: nhân viên đơn | [ảnh](../evidence/screens/03-after-order-staff.png) |
| Sau: hộp thoại hóa đơn từ trang khác | [ảnh](../evidence/screens/03-after-dialog.png) |

## Khang cần xem

1. Sổ theo ngày với hàng kỳ nhanh, tờ hóa đơn có thanh tiền và câu kết luận: đã đủ rõ và "xịn hơn" bảng và hộp chi tiết cũ chưa?
2. Cây điều kiện AND/OR nằm trong menu "Thao tác". Giữ như vậy?

## Kết quả nghiệm thu

11/12/2026, Khang trả lời qua hộp hỏi đáp, chọn đề xuất của Claude ở cả ba câu ([D115](../decisions.md)):

1. Sổ theo ngày và tờ hóa đơn: **đạt**.
2. Cây điều kiện AND/OR: **giữ trong menu "Thao tác"**.

Không sửa code sau nghiệm thu. Việc kế: đợt 2, 19 Nội dung trang chủ.
