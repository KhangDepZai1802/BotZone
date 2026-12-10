# Sổ bằng chứng · lần chạy 01/12/2026

| Tệp | Đơn vị quan sát | Cách đọc và giới hạn |
|---|---|---|
| [winforms.csv](winforms.csv) | 55 lần mở module trong MainForm thật, bốn tài khoản demo | navigation_ms kết thúc khi NavigateAsync hoàn tất, không tính khoảng chờ repaint; tác vụ preview nền có thể còn chạy. detail_ms gồm thời gian chờ ô điều khiển/modal. Cột trống nghĩa là không đo. |
| [api-reads.csv](api-reads.csv) | 92 tổ hợp role–module | Đọc theo route/method ghi trên dòng. 200 và 403 là status thật. returned_rows là số phần tử mảng đầu của kết quả đại diện, có thể là nhóm thống kê. Chỉ cột total_if_paged biểu thị count toàn tập của route có phân trang. |
| [selection-checks.json](selection-checks.json) | 3 phép kiểm tập trung trên clone | Đếm id lô khác dòng chọn, trường editor trống, nút đối soát ở trạng thái ngoài pending. Không lưu id, tên khách, token hoặc nội dung chứng từ. |
| [desktop-checks.json](desktop-checks.json) | 228 assertion đã ghi, 45 lần chụp có guard | Tệp tóm lược chỉ lưu tên/phán định, SHA, DPI, kích thước và thời điểm. passed=false do suite dừng bằng exception single-day; “0 failed assertions” không đồng nghĩa suite thành công. |
| [source-index.csv](source-index.csv) | 210 file của snapshot audit | Path, số dòng, SHA-256 và type. Mã phân tích chính có anchor dòng ở hồ sơ/module và bảng action. |

## Ảnh dùng trong báo cáo

23 ảnh **NN-main.png** lấy từ ảnh desktop rộng của O. Dùng phần nội dung, cắt sidebar/footer. Vùng địa chỉ/tên/liên hệ ở 02/03/11 được che đục; một số màn tài chính, nhật ký và nhân sự chỉ phát hành phần trên. Điều này giới hạn việc đánh giá nội dung từ **ảnh đã phát hành**; số hàng, chi tiết và trạng thái được đối chiếu riêng từ lượt chạy native. Ảnh ngày không hợp lệ là ảnh desktop của dialog O. Ảnh Tổng quan D, form dịch C và hai chi tiết PO/ưu đãi là DrawToBitmap của form native đang hiện trên Windows. Ảnh crop không phải mô phỏng thiết kế. Wireframe được đánh dấu riêng trong hồ sơ.

## Cách tái kiểm bằng fixture test

1. Dùng clone đã xác nhận, bốn tài khoản demo trong tài liệu integration. Chạy API riêng với connection chỉ tới clone, thư mục upload/key riêng, SMTP loopback tách biệt; chỉ chạy khi /health sẵn sàng. Ghi môi trường và hash DLL.
2. Chạy hai lệnh build ở discovery. Hướng BOTZONE_API_URL về cổng test và BOTZONE_AUDIT_ASSEMBLY tới DLL Release vừa build. Dùng UxChecks trên desktop Windows để chụp khung có guard. Dòng lệnh được ghi trong [discovery](../00-discovery.md).
3. Lượt đo bổ sung dùng STA WinForms và lớp ApiClient của chính ứng dụng. Với từng role, mở MainForm sau đăng nhập, lấy danh sách nút của menu, gọi NavigateAsync như handler, đọc HasLoadError, đo Stopwatch. Nếu nút “Mở chi tiết” hiển thị và enabled thì kích hoạt đúng một lần, ghi loại form và đóng. Từng dòng đo lưu ở CSV. Chỉ 33 trường hợp mở modal được đếm theo cách này; đơn nhúng/chi tiết hóa đơn có bằng chứng riêng.
4. **Kho**: ở trang đầu của K, duyệt các dòng đang bind, đặt CurrentCell vào cột hiển thị, so id dòng với id của Selected() mà form dùng. **Catalogue**: ở C chọn dòng đã có tên, mở Sửa nội dung sản phẩm, đọc ba TextBox name/description/seoTitle, đóng form. **Thanh toán**: ở D chọn lần lượt các dòng, đếm trường hợp status khác pending mà action_record_payment.Enabled vẫn đúng. Kết quả tập trung chỉ ghi thống kê.
5. Kiểm API bằng phiên hợp lệ và CSRF cho POST truy vấn; ghi status, thời gian, số hàng và tổng nếu endpoint có. Không tuần tự hóa row hay session. Kiểm thử đã thực hiện trên dữ liệu test; các phiên đọc có đăng nhập/đăng xuất. API audit đã dừng.

**Bằng chứng lịch sử** dùng để lập ca kiểm, không thay điểm runtime: [golden và kiểm nghiệp vụ](../../../tests/BotZone.IntegrationTests/last-result.json), [phát hành hóa đơn nguyên tử](../../../tests/BotZone.IntegrationTests/invoice-issue-result.json), [payment dispatch](../../../tests/BotZone.IntegrationTests/payment-dispatch-result.json), [snapshot export](../../../tests/BotZone.IntegrationTests/export-snapshot-result.json), [ghi chú UX vòng 5](../../admin-ux-round5.md).

### Vòng 2 của 01 và 07 · 04/12/2026

Ảnh `01b-*` và `07b-*` chụp cửa sổ WinForms thật bằng `PrintWindow` ở 125%, trên bản sao `botzone_baseline_test_claude_ux`. Tên và địa chỉ người nhận bị che bằng khối xám. Ảnh lỗi tạo bằng proxy trả HTTP 500 cho một số đường đọc. Kết quả kiểm thử và mã băm DLL: [round2-checks.json](round2-checks.json).

### Kiểm kê 10 · 05/12/2026

Ảnh `10b-*` chụp cửa sổ WinForms thật bằng `PrintWindow` ở 125%, trên bản sao `botzone_baseline_test_claude_ux`. Ảnh chỉ có tài khoản demo và sản phẩm thử. Các lượt duyệt, từ chối và đếm lại là lệnh thật trên bản sao. Ảnh lỗi tạo bằng proxy trả HTTP 500. Kết quả kiểm thử, mã băm DLL và bản exe đã cập nhật: [10-checks.json](10-checks.json).

### Thanh toán 04 · 05/12/2026

Ảnh `04b-*` chụp cửa sổ WinForms thật bằng `PrintWindow` ở 125%, trên bản sao `botzone_baseline_test_claude_ux`. Tên khách trong ảnh là khách demo của bộ dữ liệu mẫu. Mọi lượt ghi là lệnh `record_payment` thật trên bản sao. Đơn thẻ và chuyển khoản dùng để thử được đặt bằng tài khoản khách demo qua API. Ca "mất phản hồi" dùng proxy chuyển lệnh tới máy chủ rồi cắt kết nối trước khi trả lời. Ca "xung đột" cho nv02 ghi qua API ngay trước khi nv01 bấm. Kết quả, mã băm DLL và phần bổ sung lý do quyết định của 10 nằm trong [04-checks.json](04-checks.json). [Biên bản 04](../acceptance/04-payments.md)

### Thanh toán 04 vòng 2 và Trả hàng 13 · 05/12/2026

Ảnh `04c-*` và `13-*` chụp cửa sổ WinForms thật bằng `PrintWindow` ở 125%, trên bản sao `botzone_baseline_test_claude_ux`. Ảnh `13-before-*` chụp bằng bản exe trước đợt này. Tên khách trong ảnh là khách demo. Mọi lượt ghi là lệnh thật bằng nút thật. Yêu cầu trả hàng mới do khách demo gửi qua API; bước của vai trò khác, khi một ca cần, cũng là lệnh thật qua API. Kết quả kiểm thử, mã băm DLL, bản exe đã cập nhật và danh sách fixture đã tạo: [13-checks.json](13-checks.json).

### Trả hàng 13 vòng 2 · 05/12/2026

Ảnh `13b-*` chụp cửa sổ WinForms thật bằng `PrintWindow` ở 125%, trên bản sao `botzone_baseline_test_claude_ux`, với API thử chạy từ mã nguồn hiện tại. Ảnh khách gửi là ảnh mẫu khách demo tải lên. Ca "mất phản hồi" dùng proxy chuyển lệnh tới máy chủ rồi cắt kết nối trước khi trả lời. Ca "xung đột" cho nv02 ghi qua API ngay trước khi nv01 bấm. Ảnh `13b-conflict`, `13b-drop-*` và `13b-sendback-*` chụp trong lúc ghi thật, trên bản build trước vài sửa bố cục cuối; các ảnh còn lại chụp trên DLL cuối. Kết quả, mã băm DLL của ứng dụng và của API thử, kết quả integration hậu mãi: [13-checks.json](13-checks.json).

### Bổ sung offline và các test chưa chạy

[RegressionChecks](offline-regression.json) ghi 6 assertion đạt khi gọi DLL Release không kèm cờ mở ứng dụng thật, ở thư mục output riêng. Bốn kiểm tra liên quan DocumentLauncher dùng mã giả lập khởi chạy, không chứng minh Excel/PDF viewer thực tế. Hai suite GUI tách riêng orders-only và inventory-labels-only không vào được giai đoạn mở form vì clone 54329 ngừng lắng nghe ở lượt bổ sung. Số liệu trong bộ báo cáo giữ nguyên nguồn gốc lần kiểm tra chính.

### Pilot 07 · 02/12/2026

Kết quả so cùng 20 lô, hồi quy Care/Sản phẩm, quyền của bốn vai trò và hai quyết định kiểm kê nằm trong [07-pilot.json](07-pilot.json). Ảnh form test ở 125% có [bản trước](screens/07-request-before.png) và [bản sau](screens/07-request-after.png). [Biên bản nghiệm thu](../acceptance/07-pilot.md)

### Tổng quan 01 · 02/12/2026

Đối chiếu 4 vai trò, tập đơn nguồn, quyền UI/API, trường hợp 0 đơn và phục hồi phiên trong [01-overview.json](01-overview.json). Ảnh chụp vùng trang của WinForms ở mức hiển thị 125% có [bản trước](screens/01-queue-before.png), [bản sau](screens/01-queue-after.png) và [cửa sổ rộng](screens/01-queue-wide.png). [Biên bản nghiệm thu](../acceptance/01-overview.md)
