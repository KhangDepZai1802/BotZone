# Audit quản trị BotZone · 01/12/2026

**18 module cần sửa, 5 module giữ nguyên để kiểm thêm.** Ưu tiên đầu tiên là lỗi chọn nhầm lô trong Kho & thiết bị: trên trang 20 dòng của nhân viên kho, có 2 lần khóa lô mà form chuẩn bị sử dụng khác khóa lô của dòng đang sáng. Lượt kiểm chỉ chọn dòng và đối chiếu khóa.

| Phát hiện có ảnh hưởng lớn | Bằng chứng | Tác động |
|---|---|---|
| 07 Kho chọn sai lô khi hai lô cùng biến thể | Thực chạy 2/20 lần khác id; kiểm handler lấy lotId | Có nguy cơ lập đề nghị kiểm kê cho lô khác |
| 01 Tổng quan của D mở trang kho | Trang có lỗi tải; overview trả 200, purchases trả 403 cho D | Nhân viên xử lý đơn không dùng được Tổng quan từ menu, dù đăng nhập vẫn vào Đơn hàng |
| 06 Sửa bản dịch mở form trống | Chọn dòng có tên, mở editor thật: tên/mô tả/SEO trống | Người biên tập phải nhập lại khi chỉ cần sửa một trường |
| 15 Kiểm định máy thu cũ từ xa thiếu ảnh | Form luôn gửi danh sách ảnh rỗng, service yêu cầu ảnh riêng của hồ sơ | Nhánh từ xa không tới được bước báo giá qua form này |
| 14 Chứng từ giảm mới chưa có điểm vào lần hoàn đầu trong module Hoàn tiền | Projection đọc refunds, form yêu cầu dòng được chọn; lệnh phát hành CN chưa tạo refund | Owner phải tìm điểm vào khác để tiếp tục công việc |

[Ma trận đủ 23 module và điểm](01-module-matrix.md) · [Tám luồng liên module](02-cross-role-flows.md) · [Quyết định của Khang](decisions.md) · [Phương án theo batch](04-roadmap.md) · [Inventory action và DTO](05-actions.md)

## Phạm vi và bản đã kiểm tra

Cây làm việc của nhánh main tại `ab96df9986c7e9f19216ea10b24ee7dea216054d`. Trước khi audit đã có thay đổi ở role.md, InvoicesView.cs, SqlStore.cs cùng DocumentLauncher.cs, bộ RegressionChecks, hai PDF và gói skill chưa track. Kết quả phản ánh bản build từ cây này. FileVersion 1.0.0.0, SHA-256 assembly WinForms `84D07FDA392D2E3FE1398695235794582D94D0E65662373B9E52034A0D68546A`.

Thư mục gốc không có bản cài trực tiếp ở .agents/skills. Audit dùng bản đầy đủ trong BotZone_Admin_UX_Skill_Pack/.agents/skills/botzone-admin-ux-audit, gồm 23 hồ sơ benchmark, project contract, protocol, rubric, module-index và 5 template. Hồ sơ dùng đúng mã module của skill. [Skill gốc](../../BotZone_Admin_UX_Skill_Pack/.agents/skills/botzone-admin-ux-audit/SKILL.md)

Inventory nguồn gồm 210 file .cs/.csproj/.sql liên quan trong 4 project ứng dụng và 4 project kiểm thử, gồm cả entities, migration SQL, EF mapping, Designer do EF sinh và 46 file C# của WinForms. Các màn hình native được dựng bằng code. Project WinForms không có cặp Form.Designer.cs/.resx riêng cho các màn được audit. CSS, Next.js và storefront không thuộc phạm vi chỉnh màn hình; các điểm khách đặt hàng, quyết định thu cũ, redeem preview được đối chiếu ở biên API. Mỗi file có SHA-256 để nhận diện đúng snapshot. [Danh mục nguồn](evidence/source-index.csv) · [Contracts](../../src/BotZone.Contracts/Invoices.cs) · [BA WinForms](../../BotZone_BA_v1.1_WinForms.md)

| Nhóm theo MainForm | Module trong skill |
|---|---|
| Tổng quan | 01 |
| Đơn & thanh toán | 02–04 |
| Hàng hóa | 05–10 |
| Khách & hậu mãi | 11–16 |
| Báo cáo | 17–18 |
| Nội dung | 19–20 |
| Cửa hàng | 21–23 |

| Vai trò | Menu thực và lượt mở | Tải trang | Điểm cần giữ |
|---|---:|---:|---|
| O · owner | 23 | 23/23 | Quản trị và duyệt theo nghiệp vụ, hai module nội dung chỉ xem nội dung |
| D · order_staff | 14 | 13/14 | Mở đầu ở Đơn hàng; thống kê cá nhân, báo cáo hoạt động ưu đãi, hoàn tiền chỉ xem |
| K · warehouse_staff | 12 | 12/12 | Đơn đóng gói giới hạn trường, tồn báo cáo theo số lượng, đề nghị và nhận hàng tách khỏi duyệt |
| C · content_staff | 6 | 6/6 | Nội dung VI/EN, CMS và media công khai, giá/phiên bản/tồn ở chế độ xem |

## Main–Sub thực tế

MainForm giữ một panel chứa PageView kế thừa UserControl. Điều hướng kiểm lại session/role và cache trang. Đơn hàng nhúng OrderDetailForm không viền vào OrdersView; cũng chính OrderDetailForm được mở modal khi đi từ hồ sơ khách. Hóa đơn và Khách hàng mở form có chủ. Tác vụ nhập liệu dùng NativeCommandForm, chi tiết bản ghi chung dùng RecordDetailForm. Báo cáo đổi chart/bảng trong page, CMS dùng cây và tab. Chưa thấy MDI hay yêu cầu tạo riêng một cửa sổ cho mỗi module. Khang đã giao quyền đề xuất pattern ưu tiên luồng gọn. Phương án giữ các điểm mở hiện tại và sửa ngữ cảnh ở nơi nó bị mất. [MainForm](../../src/BotZone.Admin.WinForms/MainForm.cs) · [OrdersView](../../src/BotZone.Admin.WinForms/OrdersView.cs) · [Khách hàng](../../src/BotZone.Admin.WinForms/CustomerDetailForm.cs) · [Quyết định D01](decisions.md)

## Kiểm thử mới trên Windows

Windows NT 10.0.26300, .NET SDK 10.0.203, Release x64, DPI thực 120 (125%). API test riêng trên loopback cổng 18571. PostgreSQL test clone trên 54329, tên `botzone_baseline_test_20261113135743_c0d401c6` theo tài liệu integration, đã kiểm marker golden và đủ bốn vai trò trước đăng nhập. Dùng thư mục tệp/khóa tạm riêng. API mặc định cổng 5080 và ứng dụng đang mở của người dùng không được dùng để thực hiện tác vụ. API audit đã dừng sau kiểm tra. [Cấu hình test clone của repo](../../tests/BotZone.IntegrationTests/README.md)

| Phép kiểm và lệnh | Kết quả |
|---|---|
| `dotnet build BotZone.slnx -c Release --no-restore --nologo -m:1` | Exit 0; 0 warning, 0 error |
| `dotnet build tests/BotZone.Admin.UxChecks/BotZone.Admin.UxChecks.csproj -c Release --no-restore --nologo` | Exit 0; 0 warning, 0 error |
| 4 phiên API demo, mỗi vai trò đọc một endpoint đại diện cho từng module | 92 cặp: 55 HTTP 200, 37 HTTP 403. Phép đọc danh sách HĐ và thống kê dùng POST truy vấn với CSRF. Tổng quan C đọc CMS. Không suy kết quả cho mọi sub-request |
| Điều hướng thật qua MainForm.NavigateAsync và mở native detail nếu có nút trực tiếp | 55 cặp, 54 tải thành công. Kích hoạt nút mở 31 RecordDetailForm và 2 CustomerDetailForm. Mỗi lần đo từ trang đã có dòng chọn sẵn. Một lần mở trang 67–544 ms; đây là mẫu đơn, không phải p95 hay thời gian thao tác người dùng |
| `BotZone.Admin.UxChecks.exe .tmp/ux-audit-20261201/desktop` với assembly build hiện tại | Exit 2. 228 assertion đã ghi đều đạt, 45 ảnh desktop hợp lệ. Sau đó suite dừng ở phép kiểm chọn một ngày; toàn suite chưa đạt |
| Lượt tập trung chọn lô / mở bản dịch / đối soát | 2/20 lần chọn sai lô, 3 trường bản dịch trống, 18/18 attempt ngoài pending vẫn bật nút đối soát. Đã hủy/đóng các form, không bấm lưu |
| Lần khởi động thử đầu trong sandbox | /health trả ready nhưng tạo CSRF bị ngắt do Windows Event Log không được phép ghi. Đã chạy lại với API test cùng phiên Windows, đăng nhập thành công |

Đồng hồ ở lần chạy desktop tương ứng 00:40–00:42 ngày 01/12 tại Việt Nam. Ngày đầu tháng, kỳ mặc định của Tổng quan đã là đúng một ngày. Test yêu cầu áp cùng ngày **và** nhãn kỳ phải đổi so với trước; điều kiện thứ hai không thể phân biệt thao tác thành công trong trường hợp này. Không quy lỗi đó cho DatePicker hoặc coi các phần suite chưa chạy là đạt. Harness dùng hash DLL so với build hiện tại; đối chiếu này không xác nhận bản publish trước đó. [Assertion theo ngày](../../tests/BotZone.Admin.UxChecks/OverviewDialogChecks.cs) · [Kết quả desktop đã lược dữ liệu hồ sơ](evidence/desktop-checks.json)

Ảnh Main trong từng hồ sơ trích từ CopyFromScreen có bảo vệ foreground/occlusion. Khung rộng thực chụp 1904×992, khung gọn 984×712. Ảnh bổ sung từ Surface dùng DrawToBitmap trên form đang chạy 1366×768, ghi rõ nguồn trong danh mục. Ảnh có dữ liệu liên hệ được che vùng giá trị hoặc cắt lấy vùng tiêu đề/thao tác. Raw response, nội dung trường khách, token, cookie và mật khẩu không đưa vào bộ báo cáo. Tập kiểm thử chỉ đọc dữ liệu nghiệp vụ, có ghi phiên đăng nhập/đăng xuất trên clone; LocalWorker của ứng dụng chạy theo hành vi thông thường trên **clone**. Không có lệnh nghiệp vụ từ công cụ audit. [Sổ bằng chứng](evidence/README.md)

## Chấm điểm và benchmark

Dùng trọng số 30/25/15/15/10/5 theo thứ tự luồng, dễ dùng, thông tin/quyền, thị giác, tiếp cận/phục hồi/hiệu năng, trực quan hóa. Từng điểm chỉ phản ánh tác vụ và bằng chứng nêu trong hồ sơ; lỗi của một vai trò được giữ trong đánh giá module. Thiếu phép thử dùng UNVERIFIED, không cộng 0. Điểm toàn phần chỉ công nhận khi đủ tiêu chí: PASS cần ≥85/100, mỗi tiêu chí ≥4/5 và vượt hard gate. Đề xuất ưu tiên P1 cho lỗi sai đối tượng, luồng chính bị chặn hoặc rủi ro ghi đè có cơ sở; chưa thấy bằng chứng cần kết luận P0 về hậu quả đã ghi.

Dùng tài liệu benchmark của gói để so sánh theo tác vụ ở đủ 23 module. Đối chiếu thêm ba tài liệu công khai: hàng đợi phân loại việc, nhật ký gắn người/thời điểm/đối tượng, và khả năng mở rộng DataGridView. Các mẫu này giúp chọn thông tin, cách sắp xếp hoặc ca đo. KPI, thứ tự duyệt và quyền lấy từ BotZone và quyết định của Khang. [Atlassian – Queues](https://support.atlassian.com/jira-service-management-cloud/docs/what-are-queues/) · [Shopify – Activity logs](https://help.shopify.com/en/manual/shopify-admin/activity-logs) · [Microsoft – DataGridView scaling](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/controls/best-practices-for-scaling-the-windows-forms-datagridview-control)

**Giới hạn nghiệm thu.** Chưa đo toàn bộ tác vụ bằng người dùng thật, retry sau khi server commit, hai phiên ghi đồng thời, DPI 100/150/200%, Narrator, high contrast và mạng chậm. Care và Media thiếu bản ghi trong clone; mới kiểm được giao diện rỗng cùng quyền đọc. Các kết quả integration lịch sử được dẫn riêng ở hồ sơ luồng, không thay cho lần chạy hiện hành. Chưa có sửa ứng dụng, so sánh sau sửa hoặc nghiệm thu batch.

### Kiểm bổ sung sau khi hoàn tất ma trận

Chạy RegressionChecks từ thư mục tạm riêng, không mở Office hay xuất chứng từ: 6/6 ca offline đạt (quota ưu đãi null/không có, số nguyên sai và các nhánh mở tài liệu). Project phụ build Release exit 0, có một cảnh báo NU1900 do máy không truy cập được nguồn thông tin kiểm tra package. Solution build chính phía trên vẫn 0 cảnh báo. Khi chạy riêng hai suite GUI orders-only và inventory-labels-only, clone cổng 54329 đã ngừng lắng nghe và Docker Desktop Linux Engine không sẵn sàng; cả hai suite bổ sung chưa khởi chạy. Các số liệu 55 lượt WinForms và 92 lượt HTTP đã lưu từ lần clone còn hoạt động. [Kết quả offline](evidence/offline-regression.json)
