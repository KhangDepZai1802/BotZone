# 17 · Thống kê theo sản phẩm · ĐÃ NGHIỆM THU 08/12/2026 ([D25](../decisions.md))

08/12/2026. Khang gửi hai ảnh mẫu thống kê sản phẩm theo quý ([D24](../decisions.md)). Yêu cầu của Khang:

- nếu chưa có thì lên kế hoạch;
- nếu đã có mà chưa trực quan, chưa đẹp bằng mẫu thì sửa lại;
- không làm y hệt mẫu; trang quản trị phải giữ cái hay riêng.

**Trước khi sửa đã có hai chỗ gần nhu cầu này, nhưng cả hai chưa đạt:**

- **Module 17 · Thống kê hóa đơn, tab Theo sản phẩm.**
  - Bảng là một danh sách phẳng, mỗi dòng một cặp "sản phẩm · kỳ".
  - Biểu đồ chỉ có một màu, mỗi thanh cũng là một cặp như vậy.
  - Không xếp hạng, không có tổng theo kỳ, không so sánh các sản phẩm trong cùng một kỳ.
- **Module 18 · Báo cáo hoạt động, mục Sản phẩm bán chạy.** Chỉ có tổng của cả khoảng ngày, không chia theo kỳ.

Claude làm lại tab Theo sản phẩm của module 17, còn module 18 giữ nguyên. Đây là phần bổ sung trong module 17, chưa phải đợt 17 đầy đủ: lỗi F17 vẫn mở. Lỗi đó nằm ở tab Theo thời gian: khi mở hóa đơn nguồn theo kỳ, danh sách mất điều kiện nhân viên.

[Trước](../evidence/screens/17p-before.png) · [Sau, chủ](../evidence/screens/17p-owner.png) · [Chọn một sản phẩm](../evidence/screens/17p-owner-picked.png) · [Theo tháng](../evidence/screens/17p-owner-month.png) · [Theo năm](../evidence/screens/17p-owner-year.png) · [Nhân viên đơn](../evidence/screens/17p-staff.png) · [1366](../evidence/screens/17p-owner-1366.png) · [1000×700](../evidence/screens/17p-owner-1000.png)

## Dữ liệu

**Không đổi API, quyền, database hay dependency.**

- **Nguồn số liệu.** Tab đọc đường thống kê hóa đơn có sẵn, `api/admin/reports/invoices`, nhóm theo mẫu sản phẩm. Nút Xuất báo cáo đã dùng đúng đường này.
- **Ai thấy gì.**
  - Chủ thấy mọi hóa đơn.
  - Nhân viên đơn chỉ thấy hóa đơn do mình phụ trách; máy chủ lọc việc này. Trang ghi rõ "Chỉ hóa đơn do tôi phụ trách".
  - Kho và nội dung không có trang này.
- **Doanh thu.** Giá trị dòng sản phẩm sau giảm giá, trên hóa đơn đã phát hành, tính theo ngày hóa đơn giờ Việt Nam. Không gồm phí giao hàng.
- **Số lượng.** Số sản phẩm trên các dòng đó.
- **Trừ hàng trả.** Dùng chỉ tiêu "sau điều chỉnh" có sẵn: chứng từ giảm trừ vào kỳ của ngày lập chứng từ, nên một kỳ có thể âm.
- **So sánh với năm trước.** Trang đọc thêm năm trước một lần, cũng qua đường này.

## Giống mẫu ở đâu, khác ở đâu

| Trong mẫu | Ở BotZone |
|---|---|
| Bảng theo quý có cột tổng, biểu đồ cột nhóm top 5, ô số tổng | Có đủ. |
| Bảng chỉ có số | **Ô được tô đậm nhạt theo giá trị**, bằng màu hồng của thương hiệu. Nhìn là thấy kỳ nào bán mạnh, trước khi đọc số. Dưới mỗi số ở cột Tổng có một thanh ngắn cho biết sản phẩm đó cách sản phẩm dẫn đầu bao xa. |
| Màu ở biểu đồ không gắn với bảng | Mỗi sản phẩm có **một màu dùng chung** ở bốn chỗ: chấm cạnh tên trong bảng, thanh dưới cột Tổng, cột biểu đồ và chú thích. |
| Hai ô số | **Dải bốn số:**<br>• doanh thu năm, có ▲/▼ so với năm trước;<br>• số lượng năm, có ▲/▼ so với năm trước;<br>• "Top 5 chiếm" bao nhiêu phần trăm;<br>• sản phẩm dẫn đầu và kỳ mạnh nhất của nó. |
| Bảng và biểu đồ tách rời | **Bảng và biểu đồ liên kết với nhau:**<br>• Bấm một dòng: biểu đồ làm nổi sản phẩm đó, các sản phẩm khác nhạt đi, số hiện trên đầu cột.<br>• Bấm cột hoặc tên ở chú thích: dòng tương ứng trong bảng được chọn.<br>• Chọn một sản phẩm ngoài top 5 (khi xem Top 10 hay Tất cả): sản phẩm đó được thêm vào biểu đồ, màu xám xanh riêng. |
| Không có | **Bấm đúp một ô hay một cột** để mở danh sách hóa đơn có sản phẩm đó trong kỳ đó. Nhân viên đơn chỉ mở được hóa đơn của mình. |
| Chọn năm và kiểu kỳ | Năm chuyển bằng nút ‹ ›. Thêm các nút chọn:<br>• Tháng / Quý / Năm;<br>• Doanh thu / Số lượng;<br>• Top 5 / Top 10 / Tất cả;<br>• Trừ hàng trả. |
| Không có | **Dùng được bằng bàn phím:**<br>• Trên biểu đồ: mũi tên trái/phải đổi kỳ, lên/xuống đổi sản phẩm, Enter mở hóa đơn.<br>• Trình đọc màn hình đọc giá trị đang chọn. |
| Xuất Excel | Dùng nút Xuất báo cáo có sẵn: xuất mọi sản phẩm trong kỳ, dạng xlsx và pdf. |

**Bảng màu.** Năm màu được kiểm bằng công cụ kiểm bảng màu: hai màu cạnh nhau vẫn phân biệt được với người mù màu (ΔE ≥ 11,5). Màu đầu tiên là hồng của thương hiệu. Màu vàng đạt dưới 3:1 trên nền trắng, nên số nào cũng được ghi bằng chữ, trong bảng và trong khung chú thích hiện khi trỏ chuột vào cột.

**Bố cục giữ cách làm riêng của trang quản trị:**

- thẻ trắng bo góc;
- nút chọn dạng viên;
- chữ Segoe UI;
- trang không cuộn ngang.

Trang không dùng khung "ô số, hàng đợi, khung chi tiết" của các trang xử lý hồ sơ, vì đây là trang để xem số chứ không phải hàng đợi việc.

## Bố cục theo kích thước cửa sổ

| Cửa sổ | Bố cục |
|---|---|
| 1536×864, máy của Khang ở 125% | Theo quý hoặc theo năm: bảng và biểu đồ nằm cạnh nhau. Top 5 có đủ hai dòng tổng, không phải cuộn. |
| Theo tháng | Bảng 12 cột ở trên, biểu đồ ở dưới; trang cuộn dọc. |
| 1366×768 | Bảng và biểu đồ chồng lên nhau, trang cuộn dọc, không cuộn ngang. |
| 1000×700 | Như 1366×768. Thêm: thanh chọn xuống hai dòng, dải số xếp 2×2. |

## Kiểm chứng

Mọi kiểm đều chạy trên bản sao `botzone_baseline_test_claude_ux`, qua API thử ở cổng 18572.

**Build.** Cả solution 0 lỗi, 0 cảnh báo.

**Bộ kiểm mới `--product-stats`: 111/111.** Chạy trên DLL cuối với cả chủ và nhân viên đơn nv01. Mọi con số trên tab được so với kết quả đọc thẳng từ máy chủ, cùng tham số:

- **So từng dòng với máy chủ, ở các cách xem sau:**
  - Quý: Doanh thu và Số lượng; Top 5, Top 10 và Tất cả;
  - Tháng (12 cột), Năm (3 cột);
  - Trừ hàng trả;
  - năm trước.
- **Những gì được so:**
  - thứ tự xếp hạng;
  - từng ô;
  - hai dòng tổng;
  - dòng "Tất cả" bằng tổng của máy chủ;
  - năm sản phẩm trên biểu đồ.
- **Dải số:**
  - doanh thu và số lượng năm khớp với máy chủ;
  - phần trăm "Top 5 chiếm" khớp với máy chủ.
- **Liên kết bảng và biểu đồ:**
  - chọn dòng thì biểu đồ làm nổi đúng sản phẩm;
  - phím lên/xuống trên biểu đồ chọn lại dòng trong bảng;
  - chọn sản phẩm thứ 6 thì nó vào biểu đồ với màu riêng;
  - màu trong bảng trùng màu trên biểu đồ;
  - trình đọc màn hình đọc đúng tên sản phẩm đang chọn.
- **Nút năm.** Không bước được tới năm sau năm nay. Lùi một năm thì đọc đúng số năm đó.
- **Mở hóa đơn.** Danh sách hóa đơn mở với đúng sản phẩm và đúng khoảng ngày. Với nhân viên đơn, danh sách có thêm điều kiện nhân viên.
- **Cửa sổ 1366×768.** Không có thanh cuộn ngang và không phần nào nằm quá mép phải.
- **Chỉ đọc.** Không có lệnh ghi nào được gửi.

**Hai bản build cố ý lỗi:**

| Lỗi cài vào | Kết quả |
|---|---|
| Biểu đồ chỉ vẽ 4 sản phẩm | 16 kiểm trượt |
| "Top 5 chiếm" chia cho tổng của top 5 | 2 kiểm trượt; kiểm này được thêm sau khi lần chạy đầu không bắt được |

Sau mỗi lần thử, mã nguồn được trả lại; DLL trùng bản đã đạt (AF8336D9).

**Hồi quy trên cùng DLL:**

| Bộ kiểm | Kết quả |
|---|---|
| Bộ full, gồm các kiểm cũ của tab Theo thời gian | 343/343 |
| `--overview-dialogs` | 31/31 |
| Smoke mặc định | 35/35 |
| Smoke giao diện mới | 60/60 |
| Smoke vai trò | 16/16 |

Lượt đầu, `--overview-dialogs` dừng vì cửa sổ thử mất focus (máy đang được dùng). Chạy lại riêng thì đạt. Bản exe đã thay trong `artifacts/admin/win-x64` có DLL trùng bản đã kiểm (AF8336D9) và chạy smoke vai trò 16/16. Không tệp `packages.lock.json` nào đổi.

**Ảnh chụp trên DLL cuối.** Xem các liên kết ở đầu biên bản. Ảnh "Trước" chụp từ bản exe cũ, trên cùng dữ liệu.

## Lỗi tìm thấy khi chụp ảnh, đã sửa

| Lỗi | Đã sửa |
|---|---|
| Số tiền ở ô theo kỳ bị cắt ("168.00…"). | Ô theo kỳ ghi dạng ngắn ("168 tr"). Số đầy đủ nằm ở cột Tổng, khung chú thích khi trỏ chuột và bản xuất. |
| Hai dòng tổng bị che ở 1536×864. | Bảng cao vừa đủ các dòng; trang cuộn thêm một chút nếu cần. |
| Cửa sổ hẹp hiện thanh cuộn ngang: thanh cuộn dọc xuất hiện giữa lúc xếp và làm trang hẹp lại. | Trang xếp lại theo bề rộng mới và tắt cuộn ngang. |
| Phím lên/xuống trên biểu đồ không đổi sản phẩm đang chọn. | Sửa cách so trước và sau khi bấm. |
| Cột "#" ghi "2…". | Cột rộng hơn và số dùng hết ô. |
| Khung viền bàn phím hiện ở cột trống sau khi bấm chuột. | Khung viền chỉ hiện khi đang dùng phím. |

## Chưa làm, giới hạn

- **F17 vẫn mở.** Ở tab Theo thời gian, mở hóa đơn nguồn theo kỳ chưa mang điều kiện nhân viên. Việc này thuộc đợt 17 đầy đủ. Tab mới thì đã mang điều kiện này.
- **Số liệu trên bản sao.** Hóa đơn năm 2026 dồn chủ yếu vào quý 4, còn năm 2025 có rất ít. Vì vậy dải số ghi "▲ 1193% so với 2025". Đây là số thật của bản sao, không phải lỗi.
- **Module 18 chưa đổi.** Mục "Sản phẩm bán chạy" vẫn như cũ.
- **Điểm.** Chưa chấm theo thang 100: đây mới là một tab của module 17.

## Câu hỏi cho Khang

1. Tab Theo sản phẩm mới có đạt không? Khang trả lời 08/12/2026: "Tab Theo sản phẩm đã đạt".
2. Có muốn mục "Sản phẩm bán chạy" của module 18 cũng trình bày như vậy không? Chưa có trả lời.

## Để xem trên máy của Khang

- Mở lại `artifacts/admin/win-x64/BotZone.Admin.WinForms.exe`. Nếu bản cũ đang mở, hãy đóng rồi mở lại.
- Vào Báo cáo → Thống kê hóa đơn → tab Theo sản phẩm.
- Tab này chỉ dùng đường đọc có sẵn, nên chạy được cả với API 5080 của anh.
