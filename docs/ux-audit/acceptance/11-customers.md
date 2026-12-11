# 11 · Khách hàng: danh sách kèm hồ sơ, một dòng thời gian · ĐÃ NGHIỆM THU

11/12/2026, đợt 1 của lượt rà các module giữ nguyên ([D107](../decisions.md)): viền tiêu điểm, dòng phân trang, 11 và 03. Hồ sơ module: [modules/11.md](../modules/11.md). Bản rà trước khi sửa: [07-kept-review.md](../07-kept-review.md). Các đề xuất Claude tự chọn: [D108–D111, D114](../decisions.md). Biên bản 03 cùng đợt: [03-invoices.md](03-invoices.md).

Không đổi API, đường đọc, lệnh ghi, quyền, thông báo lỗi hay cơ sở dữ liệu. Chỉ sửa client.

## Lỗi

**Chung cho mọi trang.**

- Mở trang bằng lệnh (nút trong trang khác, Nhật ký, Ctrl+K) thì tiêu điểm rơi về "Tổng quan" ở thanh bên. Có bàn phím đi kèm thì viền hiện ra, như trong ảnh đã nghiệm thu của 20 và 22.
- Dòng "Trang 1 · 1–10 / 10 kết quả" của bảng chung đứng cao hơn hai nút Trước/Tiếp.

**11 Khách hàng.**

- **Ngày bị đảo.** Hồ sơ khách định dạng ngày hai lần. Lần hai đọc "10/12/2026" theo kiểu Mỹ thành ngày 12/10. Ngày từ 13 trở đi không đọc được theo kiểu Mỹ nên vẫn đúng, vì vậy cùng một bảng có ngày đúng lẫn ngày sai.
- "Tham chiếu đơn" ở Lịch sử là GUID thô; mã đơn ở tab Đơn hàng bị cắt; hồ sơ là các ô nhập chỉ đọc.
- Đường đọc đã có số dư, điểm, hạng và tổng chi của từng khách, nhưng bảng không hiện. Email bị cắt.
- Đơn, số dư, điểm, trả hàng, thu cũ, Care nằm ở sáu tab riêng của một cửa sổ khác. Muốn biết khách gặp chuyện gì gần đây phải mở từng tab.

## Sửa

**Tiêu điểm (D108).** Mở trang bằng lệnh hay bằng chuột thì tiêu điểm vào ô đầu của trang mới, thường là ô tìm, nên gõ được ngay và không có viền nào ở thanh bên. Mở bằng bàn phím trên thanh bên (Enter, Space) thì tiêu điểm ở lại đúng mục vừa chọn, để đi tiếp bằng phím mũi tên. Trang nạp xong mà tiêu điểm vẫn không ở trong trang thì đặt lại lần nữa.

**Dòng phân trang (D109).** Canh giữa theo chiều cao hai nút. Bảng chung còn ở 05 và 08 cho tới đợt 3.

**Danh sách khách (D110).**

- Bên trái là danh sách khách xếp theo tổng chi tiêu. Mỗi dòng: tên, số điện thoại, số đơn, tổng chi; có số dư hay điểm thì hiện thêm.
- Lọc nhanh: Tất cả / Số dư / Điểm / Chưa mua, kèm số khách khi đủ chỗ.
- Ô tìm gửi từ khóa lên server như cũ. Danh sách đọc 1.000 khách đầu; có hơn thì ghi "đã tải 1.000 khách đầu · gõ để tìm thêm".
- Bên phải là hồ sơ của khách đang chọn, ngay trên trang, không mở cửa sổ riêng. Cửa sổ hẹp dưới 900 điểm thì danh sách và hồ sơ xếp chồng: Enter mở hồ sơ, Esc hoặc "← Khách hàng" quay về.
- Bỏ cửa sổ `CustomerDetailForm`.

**Hồ sơ (D111).**

- Đầu hồ sơ: tên, liên hệ, email đã/chưa xác minh, địa chỉ giao. Hạng hiện kèm thanh bậc Bạc 20 triệu, Vàng 50 triệu, Bạch kim 100 triệu (đúng ngưỡng server) và câu "còn … để lên …".
- Bốn ô số: Số dư mua hàng (kèm phần đang giữ cho đơn chờ), Điểm thưởng (kèm phần đang giữ), Đơn hàng (số đơn đang xử lý), Hậu mãi.
- Dưới là **một dòng thời gian** gộp đơn, số dư, điểm, trả hàng, thu cũ và Care, chia theo ngày, mới nhất trước. Tab lọc: Tất cả, Đơn hàng, Số dư mua hàng, Điểm thưởng, Hậu mãi. Mỗi việc có nút mở đúng trang của nó (Mở đơn, Mở hồ sơ trả hàng, Mở hồ sơ thu cũ, Mở hồ sơ Care) khi vai trò mở được trang đó.
- Ngày lấy thẳng từ giá trị ISO của server, không đọc lại chuỗi đã định dạng. Mã đơn là mã ngắn, không còn GUID.
- Nhân viên đơn mở trang như cũ và thấy cùng danh sách khách.

**Cỡ cửa sổ thấp (D114).** Đầu hồ sơ gọn lại khi cao dưới 700 điểm. Rất thấp thì ẩn bốn ô số, đưa số liệu vào dòng hạng. Ở chế độ xếp chồng, nút "← Khách hàng" nằm ở góc phải đầu hồ sơ. Dòng thời gian luôn thấy ít nhất hai việc (ba việc ở cửa sổ rộng).

## Giữ nguyên

- Đường đọc `customers` và các đường đọc hồ sơ khách. Danh sách vẫn tìm phía server.
- Quyền: chủ cửa hàng và nhân viên đơn mở được trang; vai trò khác không có mục này ở thanh bên.
- Trang chỉ đọc, như trước. Không thêm lệnh ghi.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm: DLL 8EEC5312.

**UxChecks `--kept` (mới, `KeptChecks.cs`), chung cho 11 và 03: 132/132 trên DLL 8EEC5312, chỉ đọc, không gửi lệnh ghi.** Phần của tiêu điểm và 11:

- **Tiêu điểm:** mở 11 bằng lệnh thì tiêu điểm ở ô tìm khách, "Tổng quan" không có tiêu điểm; bấm chuột vào Hóa đơn trên thanh bên thì tiêu điểm ở ô tìm hóa đơn; Enter trên mục Đơn hàng thì tiêu điểm ở lại mục đó; nút bo góc giữ viền khi đi bằng phím.
- **Dòng phân trang:** tâm chữ trùng tâm hai nút ở trang Nhà cung cấp.
- **11 ở 1920×1000, 1366×768 và 1000×720, đối chiếu server:** đủ mọi khách server trả; xếp theo chi tiêu; số đơn, tổng chi, số dư, điểm từng dòng khớp; lọc Số dư chỉ hiện khách có số dư; xếp chồng dưới 900 điểm, Enter mở và Esc quay về; dòng thời gian có đủ mọi việc server trả; không còn GUID; mọi ngày khớp giá trị ISO của server; hạng và thanh bậc khớp server; đầu hồ sơ gọn khi thấp; dòng thời gian đủ chỗ cho số việc tối thiểu.
- **Nhân viên đơn:** mở được trang, cùng danh sách khách với chủ.

**Smoke `--customers-only` (viết lại cho trang mới):** chủ cửa hàng và nhân viên đơn, mỗi tab của dòng thời gian, qua.

**Lỗi giả, mỗi lỗi chạy trên giao diện thật rồi khôi phục và build lại:**

| Lỗi giả | Kiểm bắt được |
|---|---|
| Bỏ hẳn việc đặt tiêu điểm cho trang mới | `focus-code-navigation-leaves-sidebar`, `focus-code-navigation-on-search`, `focus-click-navigation-leaves-sidebar` |
| Enter trên thanh bên không giữ tiêu điểm ở mục vừa chọn | `focus-keyboard-navigation-stays-on-item` |
| Dời giờ các đơn trong dòng thời gian 13 giờ | `customers-timeline-dates-from-server-*` ở cả ba cỡ |
| Lọc Số dư lấy cả khách số dư 0 | `customers-filter-balance-shows-holders` |
| Mở hồ sơ từ trang khác mà không bỏ lọc đang che khách đó | `customers-open-from-record-selects-*` ở hai cỡ |

Lỗi giả đầu tiên lúc đầu là "bỏ một lần đặt tiêu điểm", và không kiểm nào bắt được. Trang đặt tiêu điểm hai lần, sau khi gắn trang và sau khi nạp xong, nên bỏ một lần thì lần kia vẫn làm thay. Đó là lỗi giả tương đương; đã thay bằng hai lỗi giả trên. Kiểm mở hồ sơ khách từ trang khác được thêm trong đợt, vì trước đó đường này chưa có kiểm nào.

**Hồi quy:** Trên DLL cuối 8EEC5312 (bản đã publish vào `artifacts/admin/win-x64`): `--kept` 132/132, bộ đầy đủ 334/334, `--staff` 91/91, `--audit` 90/90, `--product-stats` 111/111 (mở hóa đơn từ sản phẩm), `--orders-only` 81/81, `--settings` 57/57, `--promotions` 96/96, `--reports` 87/87 (drill kỳ sang hóa đơn), `--media` 116/116, `--trade-ins` 61/61, `--care` 56/56, `--refunds` 31/31, `--returns` 49/49, `--payments` 23/23; smoke mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13, `--customers-only` 3, đều qua. Đường mở hồ sơ khách từ trang khác và hộp thoại hóa đơn được kiểm trong `--kept`; bộ đầy đủ và smoke mặc định cũng mở hộp thoại hóa đơn. `--promotions` lần đầu hỏng 2 kiểm vì hai lượt giữ mã của dữ liệu mẫu (TETSALE, FLASH200K, tạo 10/12) đã quá 24 giờ và được server nhả; tạo lại hai lượt giữ trên bản sao (scratchpad `reheld.py`) thì qua. Trang ưu đãi không đổi trong đợt.

## Ảnh

| | Ảnh |
|---|---|
| Trước: danh sách 1920 · tab Đơn hàng (ngày đảo) · Lịch sử (GUID) | [ảnh](../evidence/screens/kept-before/11-list-1920.png) · [ảnh](../evidence/screens/kept-before/11-orders.png) · [ảnh](../evidence/screens/kept-before/11-history.png) |
| Trước: viền ở "Tổng quan" | [ảnh](../evidence/screens/kept-before/19-owner-focus-ring.png) |
| Sau: 1920, danh sách và hồ sơ | [ảnh](../evidence/screens/11-after-main.png) |
| Sau: 1366×768 | [ảnh](../evidence/screens/11-after-1366.png) |
| Sau: cửa sổ 1000×720, danh sách · hồ sơ | [ảnh](../evidence/screens/11-after-compact.png) · [ảnh](../evidence/screens/11-after-compact-profile.png) |
| Sau: nhân viên đơn | [ảnh](../evidence/screens/11-after-order-staff.png) |
| Sau: mở bằng bàn phím, tiêu điểm ở lại mục vừa chọn | [ảnh](../evidence/screens/kept-after-focus-keyboard.png) |
| Sau: dòng phân trang (Nhà cung cấp) | [ảnh](../evidence/screens/kept-after-pager.png) |

## Khang cần xem

1. Danh sách xếp theo chi tiêu kèm hồ sơ và một dòng thời gian: đã đủ rõ và "xịn hơn" cửa sổ sáu tab chưa?
2. Tiêu điểm: mở bằng chuột hay lệnh thì vào ô tìm của trang; mở bằng bàn phím thì ở lại thanh bên. Giữ như vậy?

## Kết quả nghiệm thu

11/12/2026, Khang trả lời qua hộp hỏi đáp, chọn đề xuất của Claude ở cả ba câu ([D115](../decisions.md)):

1. Danh sách khách kèm hồ sơ và một dòng thời gian: **đạt**.
2. Tiêu điểm: **giữ như vậy**, chuột hay lệnh vào ô tìm của trang, bàn phím ở lại thanh bên.

Không sửa code sau nghiệm thu. Việc kế: đợt 2, 19 Nội dung trang chủ.
