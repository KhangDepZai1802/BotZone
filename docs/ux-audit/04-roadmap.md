# Roadmap · Khang đã duyệt hướng triển khai

Ngày 01/12/2026, Khang chọn các phương án khuyến nghị. Bắt đầu với pilot 07. Mỗi batch có biên bản nghiệm thu riêng. [Quyết định D06](decisions.md) · [Nghiệm thu 07](acceptance/07-pilot.md)

Ngày 02/12/2026, Khang đã nghiệm thu 07. Đợt 01 đã kiểm xong trên Windows và đang chờ nghiệm thu. [Quyết định D07](decisions.md) · [Nghiệm thu 01](acceptance/01-overview.md)

Ngày 04/12/2026, Khang mở lại 01 và 07 để làm giao diện và luồng. Cả hai đang chờ nghiệm thu vòng 2: [01](acceptance/01-overview-v2.md) · [07](acceptance/07-inventory-v2.md). Đợt kế theo thứ tự cũ là 04. Claude đề xuất đưa 10 lên trước 04, vì form duyệt của chủ là bước cuối của luồng kiểm kê ở 07. [Ảnh](evidence/screens/10-approve-form.png) · [Rà soát phần Codex](06-review-codex.md)

Ngày 04/12/2026, Khang nghiệm thu 01 và 07 vòng 2, chọn làm 10 trước 04 ([D09](decisions.md)). Ngày 05/12/2026, 10 đã làm xong và đang chờ nghiệm thu: [biên bản 10](acceptance/10-stock-counts.md). Đợt kế là 04, sau khi Khang nghiệm thu 10. Dòng 7 của bảng dưới (09 rồi 10) nay chỉ còn 09.

Ngày 05/12/2026, Khang nghiệm thu 10 và chọn lưu lý do, thời điểm quyết định vào phiếu ([D10](decisions.md)). Phần bổ sung đã làm. Dòng 3 của bảng dưới, phần 04, đã làm xong và đang chờ nghiệm thu: [biên bản 04](acceptance/04-payments.md). Phần 13 của dòng 3 vẫn là một đợt riêng.

Ngày 05/12/2026, Khang chọn làm 04 vòng 2 theo 2A, 3A và làm 13 ngay trong cùng đợt ([D11](decisions.md)). Dòng 3 đã làm xong cả hai phần và đang chờ nghiệm thu: [04 vòng 2](acceptance/04-payments.md) · [13](acceptance/13-returns.md). 13 để lại ba khoảng trống API cần Khang duyệt riêng. Đợt kế Claude đề xuất là 14 Hoàn tiền (dòng 6), vì cả 04 lẫn 13 đều kết thúc bằng nút Mở Hoàn tiền mà trang đó chưa chọn sẵn đơn hay chứng từ. Theo thứ tự bảng thì đợt kế là 06 (dòng 4).

Ngày 05/12/2026, Khang nghiệm thu 04 vòng 2. Khang duyệt đổi API cho ba khoảng trống của 13 và yêu cầu làm lại cho đạt ([D12](decisions.md)). 13 vòng 2 đã làm xong và đang chờ nghiệm thu, Claude tự chấm 90/100: [biên bản 13](acceptance/13-returns.md). Đợt kế do Khang chọn là **14 Hoàn tiền** (dòng 6). 13 còn một lỗi máy chủ chờ Khang quyết: hàng đã gửi trả vẫn tính trong khu cách ly. Lỗi này có thể làm cùng đợt 14.

Ngày 05/12/2026, Khang nghiệm thu 13 vòng 2 và duyệt [D13, D14](decisions.md). Dòng 6 (14 Hoàn tiền) đã làm xong và đang chờ nghiệm thu, Claude tự chấm 89/100: [biên bản 14](acceptance/14-refunds.md). Sửa máy chủ D13 làm cùng đợt. Đợt kế theo thứ tự bảng là 06 (dòng 4). Claude đề xuất 16 Care (dòng 10) trước, vì Care là nguồn chứng từ giảm duy nhất còn chưa có đường sang Hoàn tiền.

Ngày 05/12/2026, Khang nghiệm thu 14 và chọn làm **16 BotZone Care** (dòng 10) trước 06 ([D15](decisions.md)). Khang duyệt mở rộng đường đọc hồ sơ Care ([D16](decisions.md)). Dòng 10 đã làm xong và đang chờ nghiệm thu, Claude tự chấm 89/100: [biên bản 16](acceptance/16-care.md). Đợt kế theo thứ tự bảng là 06 (dòng 4). Dọn dữ liệu cũ của D13 trên `botzone` vẫn chờ Khang gửi kết quả câu 1.

Ngày 07/12/2026, Khang nghiệm thu 16 và duyệt [D17](decisions.md) cho dòng 4 (06 Sản phẩm & nội dung): đường đọc nội dung sản phẩm, nút lưu theo trạng thái xuất bản, và kiểm xung đột khi hai người cùng sửa. Dòng 4 đã làm xong và đang chờ nghiệm thu, Claude tự chấm 89/100: [biên bản 06](acceptance/06-products.md). Đợt kế theo thứ tự bảng là 15 (dòng 5). Dọn dữ liệu cũ của D13 trên `botzone` vẫn chờ Khang gửi kết quả câu 1.

Ngày 07/12/2026, Khang nghiệm thu 06 và chọn làm **15 Thu cũ & số dư** (dòng 5), theo đề xuất ([D18](decisions.md)). Dòng 5 đã làm xong và đang chờ nghiệm thu, Claude tự chấm 89/100: [biên bản 15](acceptance/15-trade-in.md). Ba đề xuất Claude dùng trong đợt ghi ở [D19](decisions.md). Đợt kế theo thứ tự bảng là 09 Nhập hàng (dòng 7, phần còn lại sau 10). Dọn dữ liệu cũ của D13 trên `botzone`: lệnh đọc của Claude bị chặn quyền nên vẫn chờ Khang chạy câu 1.

Ngày 07/12/2026, Khang nghiệm thu 15 và giao Claude làm theo đề xuất, khỏi hỏi ([D20](decisions.md)). Dòng 7 đã làm xong phần 09 Nhập hàng và đang chờ nghiệm thu, Claude tự chấm 89/100: [biên bản 09](acceptance/09-purchases.md). Ba đề xuất Claude dùng trong đợt ghi ở [D21, D22, D23](decisions.md). Hai thay đổi máy chủ chưa làm, chờ Khang duyệt: lệnh hủy phiếu nhập và câu báo số máy trùng nêu mã. Đợt kế theo thứ tự bảng là 17 Báo cáo (dòng 8). Dọn dữ liệu cũ của D13 trên `botzone` vẫn chờ Khang chạy câu 1.

Ngày 08/12/2026, Khang yêu cầu thống kê sản phẩm trực quan theo hai ảnh mẫu ([D24](decisions.md)). Claude làm trước một phần của dòng 8: tab Theo sản phẩm của 17, chỉ đọc, không đổi máy chủ. Phần này đang chờ nghiệm thu: [biên bản 17 · Theo sản phẩm](acceptance/17-product-stats.md). F17 của dòng 8 vẫn mở. 09 vẫn chờ nghiệm thu.

Ngày 08/12/2026, Khang nghiệm thu tab Theo sản phẩm của 17 và quyết định làm lại bố cục các module đã sửa cho có nét riêng ([D25](decisions.md)). Chín module 07, 10, 04, 13, 14, 16, 06, 15, 09 đang dùng chung một bố cục: hàng ô số, hàng đợi bên trái, panel hồ sơ bên phải. Session sau Claude rà cả chín, nêu module nào cần bố cục riêng và làm luôn, từng module một, mỗi module một biên bản. Hành vi đã nghiệm thu giữ nguyên. Module 18 chưa có quyết định. 09 vẫn chờ nghiệm thu. Ngày 09/12/2026 Claude rà xong ([05-layout-review.md](05-layout-review.md)): tám module cần bố cục riêng, 07 giữ nguyên. Thứ tự làm: 13, 06, 16, 15, 14, 04, 09, 10. 13 đã làm xong bảng chuyền theo bước và chờ nghiệm thu ([biên bản](acceptance/13-returns-layout.md)). Cũng ngày 09/12, 06 đã làm xong bảng độ sẵn sàng và trang soạn hai cột Tiếng Việt · Tiếng Anh, chờ nghiệm thu ([biên bản](acceptance/06-products-layout.md), [D31–D35](decisions.md)). 16 BotZone Care đã làm xong kệ máy theo người đang giữ, có thước số ngày máy ở cửa hàng, chờ nghiệm thu ([biên bản](acceptance/16-care-layout.md), [D36–D38](decisions.md)). 15 Thu cũ & số dư đã làm xong bàn thu cũ: dải hồ sơ mỏng, mỗi máy một tờ so khách khai với kho kiểm, kèm thước báo giá so với giá trần; chờ nghiệm thu ([biên bản](acceptance/15-trade-in-layout.md), [D39–D41](decisions.md)). 14 Hoàn tiền đã làm xong sổ tiền nợ khách: dải tổng theo nguồn, mỗi khoản một dòng sổ có thanh đã hoàn · còn hoàn; chờ nghiệm thu ([biên bản](acceptance/14-refunds-layout.md), [D42–D43](decisions.md)). 04 Thanh toán mô phỏng đã làm xong đối soát theo ngày: dải 14 ngày có số khoản và số tiền, danh sách nhóm theo phương thức; chờ nghiệm thu ([biên bản](acceptance/04-payments-layout.md), [D44–D45](decisions.md)). 09 Nhập hàng đã làm xong thẻ tiến độ nhận hàng: mỗi phiếu một thẻ, mỗi dòng hàng một thanh đã nhận trên số đặt; chờ nghiệm thu ([biên bản](acceptance/09-purchases-layout.md), [D46–D47](decisions.md)). 10 Kiểm kê & điều chỉnh đã làm xong thẻ đối chiếu: mỗi phiếu chờ một thẻ có hai thanh Sổ và Đếm cùng thang; phần quyết định ở panel cạnh thẻ, khác bản rà, chờ Khang xem; chờ nghiệm thu ([biên bản](acceptance/10-stock-counts-layout.md), [D48–D49](decisions.md)). Đợt làm lại bố cục D25 đã xong cả tám module; 07 giữ nguyên.

Ngày 09/12/2026, Khang nghiệm thu cả tám module ([D50](decisions.md)). Ngày 10/12/2026, Khang chọn đợt kế là **Báo cáo 17 + 18**: dòng 8 (F17) và phần 18 của dòng 12 (F18). Mục Sản phẩm bán chạy của 18 có bố cục riêng và nút sang tab Theo sản phẩm của 17 ([D51](decisions.md)). Phần 12 của dòng 12 vẫn là đợt riêng. Cùng ngày, đợt đã làm xong và Khang nghiệm thu ([D59](decisions.md)): F17 ([biên bản 17](acceptance/17-time-drill.md)), F18 và sáu bảng báo cáo riêng của 18 ([biên bản 18](acceptance/18-operational-reports.md)); hai cột số bán, số trả của D52; đề xuất Claude tự chọn ở [D53–D58](decisions.md).

**Pilot đề xuất là 07 Kho & thiết bị.** Một phép thử chỉ đọc đã tái hiện sai khóa lô. Sửa khóa và giữ ngữ cảnh có phạm vi nhỏ hơn thiết kế lại bố cục, giá trị nghiệm thu rõ hơn. Duyệt và nghiệm thu từng dòng riêng; các dòng ghi nhiều module thể hiện phụ thuộc, có thể tách nhỏ.

Ngày 10/12/2026, Khang chọn đợt kế là 02 Đơn hàng, dòng 9 của bảng dưới ([D60](decisions.md)). Đợt này đã làm xong, và Khang nghiệm thu cùng ngày ([D65](decisions.md)): [biên bản 02](acceptance/02-orders.md). F02 được sửa mà không đổi API. Trang làm lại thành sổ đơn theo ngày ([D61–D64](decisions.md)). Cùng ngày, Khang chọn đợt kế là 22 Cài đặt cửa hàng, dòng 11, và duyệt đổi API ghi ([D66](decisions.md)). Đợt này đã làm xong, và Khang nghiệm thu cùng ngày ([D70](decisions.md)): [biên bản 22](acceptance/22-settings.md). Lệnh ghi cài đặt nay kiểm version, có lịch sử thay đổi, và trang sửa ngay tại chỗ, có xem trước ([D67–D69](decisions.md)). Cùng ngày, Khang chọn đợt kế là **12 Ưu đãi**, phần còn lại của dòng 12, và duyệt mở rộng đường đọc ưu đãi ([D71](decisions.md)). Đợt này đã làm xong, và Khang nghiệm thu cùng ngày ([D77](decisions.md)): [biên bản 12](acceptance/12-promotions.md). Đường đọc nay trả các bản của mỗi mã, lượt đã dùng và đang giữ. Trang làm lại thành bàn phiếu giảm giá: tab theo trạng thái thật, điều kiện khi khách nhập mã, ô thử tính và lịch sử bản. Bản mới được lập ngay trên trang ([D72–D75](decisions.md)). Không đổi công thức giảm, quyền hay lệnh ghi. Các module 20, 21, 23 chưa xếp lịch.

Ngày 10/12/2026, Khang chọn đợt kế là **23 Nhật ký**, phần 23 của dòng 13, và duyệt mở rộng đường đọc `audit` ([D78](decisions.md)). Đợt này đã làm xong, và Khang nghiệm thu cùng ngày ([D85](decisions.md)): [biên bản 23](acceptance/23-audit.md). Đường đọc nay sắp theo thời gian trước khi phân trang, đọc tiếp bằng con trỏ, và trả tên người làm, ảnh chụp trước/sau, hồ sơ liên quan. Server lọc theo kỳ, người, nhóm việc và mã. Nhân viên thấy thêm việc của chính mình. Trang làm lại thành sổ nhật ký theo ngày, có chi tiết trước → sau và nút mở hồ sơ ([D79–D83](decisions.md)). D84 sửa nút trạng thái gập của sổ đơn 02 ở cửa sổ hẹp. Không đổi lệnh ghi hay quyền mở trang. Đợt kế Khang chọn là **20 Thư viện media** ([D86](decisions.md)). 21 chưa xếp lịch.

Ngày 10/12/2026, Khang duyệt cho 20: mở rộng đường đọc `media`, lưu tên tệp gốc khi tải tệp công khai, và nối ô chọn ảnh, mô hình của trình soạn trang chủ với thư viện ([D87](decisions.md)). Đợt này đã làm xong, và Khang nghiệm thu cùng ngày ([D95](decisions.md)): [biên bản 20](acceptance/20-media.md). Trang làm lại thành bàn xem ảnh: lưới ảnh thật theo ngày, khung xem lớn cho ảnh và GLB (dựng trong ứng dụng, không thêm thư viện), kiểm tệp trên máy theo đúng luật server trước khi tải lên, nơi trang chủ dùng từng tệp và nút mở đúng ô trong trình soạn ([D88–D94](decisions.md)). Không đổi lệnh ghi, quyền hay thông báo lỗi. Còn lại của dòng 13: 21.

Ngày 11/12/2026, Khang chọn đợt kế là **21 Nhân viên**, phần còn lại của dòng 13, và duyệt mở rộng đường đọc `staff` ([D96](decisions.md)). Đợt này đã làm xong, và Khang nghiệm thu cùng ngày ([D105](decisions.md)): [biên bản 21](acceptance/21-staff.md). Đường đọc nay trả phiên đang mở theo nơi đăng nhập, lần đăng nhập cuối và 12 lần đổi quyền gần nhất của mỗi người. Trang làm lại thành bốn làn theo vai trò, có khung đổi quyền tại chỗ. Khung này nói trước người đó mất/thêm trang nào và bao nhiêu phiên sẽ đăng xuất, chặn sớm luật chủ cửa hàng cuối và mã trùng, đọc lại trước khi gửi ([D97–D104](decisions.md)). Không đổi `update_staff`, quyền hay thông báo lỗi. Dòng 13 đã làm hết, cả bảng dưới đã xong. Việc kế Khang chọn: rà các module giữ nguyên 03, 05, 08, 11, 19 và viền tiêu điểm ở thanh bên ([D106](decisions.md)).

Ngày 11/12/2026, Khang chọn làm cả năm trang giữ nguyên, mỗi trang một bố cục riêng, chia ba đợt ([D107](decisions.md), [bản rà](07-kept-review.md)). Đợt 1 đã làm xong và Khang nghiệm thu cùng ngày ([D115](decisions.md)): viền tiêu điểm, dòng phân trang, [11 Khách hàng](acceptance/11-customers.md) và [03 Hóa đơn](acceptance/03-invoices.md) ([D108–D114](decisions.md)). Không đổi API, quyền hay lệnh ghi. Đợt 2, [19 Nội dung trang chủ](acceptance/19-landing.md), Khang nghiệm thu cùng ngày ([D116–D124](decisions.md)); Khang cho mở rộng đường đọc để hộp lịch sử xem được phiên bản cũ; đã làm cùng ngày ([D125](decisions.md)). Đợt 3 là 05 và 08.

| Thứ tự | Module, finding | Thay đổi đề xuất | Chỉ số nghiệm thu / hồi quy | Phạm vi và rủi ro |
|---|---|---|---|---|
| 1 | 07 · F07 | ID theo thực thể khi chọn/khôi phục dòng, giữ SKU làm trường hiển thị | 0 lô sai trên cùng bộ 20 dòng; thêm hai lô cùng SKU sau sort và F5, hủy form | S. ModuleView dùng chung. Kiểm riêng catalogue nhiều variant một mẫu và Care nhiều claim một variant |
| 2 | 01 · F01 | Đưa D tới hàng đợi đơn, bỏ đường gọi phiếu nhập trong nhánh D | 4/4 role mở Tổng quan thành công; D bấm trạng thái tới đơn được phép | S. MainForm/OverviewView. Không cấp thêm quyền kho |
| 3 | 04 và 13 · F04, F13 | Tách batch cho từng module: phản ánh guard trạng thái ở nút và hướng dẫn | 0/18 attempt ngoài pending bật ghi. Trả hàng cho phép đúng hai đường tới inspected | S mỗi module. ModuleActions dùng chung; kiểm lại nút liền kề |
| 4 | 06 · F06 | Đọc bản dịch theo locale trước khi mở editor | Tên/mô tả/SEO ban đầu đúng VI/EN; sửa một trường, bảo toàn trường còn lại | M. NativeCommandForm, ModuleActions và nguồn dữ liệu nháp; cần duyệt nếu thiếu API |
| 5 | 15 · F15 | Ảnh riêng gắn hồ sơ tại bước kiểm định từ xa | K hoàn thành kiểm định khi ảnh hợp lệ; ảnh sai tham chiếu bị chặn; tại quầy giữ hành vi | M. Kiểm đường upload private hiện có, hoàn/hủy form, không đưa file riêng ra thư viện C |
| 6 | 14 · F14 | Đi từ CN đã duyệt tới lần hoàn đầu | Một CN có khoản thu hoàn được, CN đã hoàn đủ và CN giá trị 0 cho đúng kết quả | M. Xét nguồn số còn hoàn, idempotency, quyền O/D. Kiểm 13 và 16 |
| 7 | 09 rồi 10 · F09, F10 | O thấy dòng trước duyệt, K biết còn nhận; thêm đường từ Kiểm kê tới đúng lô | Nhận từng phần 2/5 rồi 3/5, serial trùng bị chặn; từ 10 tới bước chọn lô trong một lần kích hoạt | M/S. Nguồn số đã nhận cần xác nhận, không thay thứ tự duyệt |
| 8 | 17 · F17 | Bảo toàn điều kiện D khi drill theo kỳ, chỉ dẫn trường hợp không hỗ trợ | Hai nhân viên cùng kỳ, tập nguồn của người đang xem khớp với thống kê; giữ chart/bảng | S. ReportsView, InvoicesView; giữ nguyên quyền list rộng hơn của module 03 |
| 9 | 02 · F02 | Tra mã đơn trong toàn phạm vi quyền; giữ danh sách 200 đơn gần đây cho việc thường ngày | Tìm ra fixture nằm ngoài 200 đơn, K không nhận trường tài chính | M. Ưu tiên chứng minh query hiện có đáp ứng; duyệt riêng nếu cần thay hợp đồng |
| 10 | 16 · F16 | Đúng id claim, phân biệt chờ O duyệt và chờ K xuất | Hai claim cùng SKU + hai hồ sơ state replace khác sự kiện duyệt; chỉ đúng hồ sơ đủ điều kiện bật xuất | M. Cần fixture Care và dữ liệu quyết định trên hồ sơ |
| 11 | 22 · F22 | Version khi ghi, giữ bản nhập và so sánh khi xung đột | Hai owner sửa khác nhóm trong commerce, không mất thay đổi của người lưu trước | M. Nguyên tử phía API cần duyệt riêng, kiểm các giao dịch giữ snapshot cũ |
| 12 | 12, 18 · F12, F18 | Hai batch riêng: điều kiện phiên bản ưu đãi; bộ lọc kỳ theo loại báo cáo | D/C đọc đúng hiệu lực mã; K nhận biết tồn snapshot, D vẫn lọc kỳ ưu đãi | M/S. Không thay công thức ưu đãi, KPI hoặc quyền tiền |
| 13 | 20, 21, 23 · F20, F21, F23 | Lần lượt preview media, giải thích thu hồi phiên, sắp nhật ký theo thời gian trước phân trang (23 đã làm, [biên bản](acceptance/23-audit.md); 20 đã làm, [biên bản](acceptance/20-media.md); 21 đã làm, [biên bản](acceptance/21-staff.md)) | Mỗi thay đổi kiểm riêng: ảnh thật/GLB, hai phiên, nhiều sự kiện trùng timestamp | S mỗi module. Sắp nguồn nhật ký có thể cần thay truy vấn đọc, giữ scope D02 |

**Module giữ nguyên.** 03, 05, 08, 11, 19. Chúng vẫn phải được smoke nếu dùng chung thành phần bị sửa hoặc nhận bàn giao từ module trong batch. Mỗi ảnh trong hồ sơ là baseline trước sửa. [Ma trận ưu tiên](01-module-matrix.md)

## Bố cục pilot để Khang duyệt

**Trước.** Kho đang hiển thị lô, SKU, các lượng và nút đề nghị. Dòng hiển thị đúng không bảo đảm đối tượng mở form đúng khi các lô trùng variant. [Ảnh trước sửa](evidence/screens/07-main.png)

```text
Kho & thiết bị                     [Tìm SKU hoặc mã lô]   [Làm mới]

Lô          SKU         Trong lô       Đang giữ      Cách ly
Lô A        SKU X           …              …             …
Lô B   ◀    SKU X           …              …             …

Lô được chọn: Lô B · SKU X                  [Đề nghị điều chỉnh]

Form có chủ — Đề nghị điều chỉnh
Lô B · SKU X       Chênh lệch [      ]      Lý do [                ]
                                             [Hủy]  [Gửi đề nghị]
```

Chữ “Lô A/B” minh họa hai định danh khác nhau. Form thật dùng dữ liệu dòng chọn. Hủy trả về dòng B, sort/refresh giữ cùng id lô. Cột giá vốn giữ scope theo role hiện có. Pilot không cần schema, API hoặc package mới. Lựa chọn khóa trong ModuleView ảnh hưởng nhiều module, nên phạm vi mã và test đi kèm phải được duyệt cùng nhau.

## Nghiệm thu từng batch

1. Chốt wireframe, đường mở/đóng, role, file dự kiến và các module chịu ảnh hưởng trong biên bản duyệt.
2. Build solution Release, chạy test hiện có phù hợp và smoke Windows trên đúng dữ liệu test.
3. So số bước, số lần nhập lại, thời gian cùng kịch bản, DPI, sai lệch khóa và scope. Kiểm cả hủy, lỗi API, xung đột và retry khi có ghi.
4. Ghi ảnh sau sửa, điểm và rủi ro còn lại. Khang nghiệm thu trước batch kế tiếp. Nếu cần thu hồi thay đổi, hoàn nguyên đúng diff của batch đã duyệt và giữ nguyên công việc cục bộ khác.

[Mẫu nghiệm thu pilot đã điền baseline](acceptance/07-pilot.md) · [Các quyết định trước triển khai](03-questions.md)

