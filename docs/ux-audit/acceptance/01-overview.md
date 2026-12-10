# 01 · Tổng quan · vòng 1 (Codex)

> Đã thay bằng [vòng 2, đang chờ nghiệm thu](01-overview-v2.md).

Ngày 02/12/2026. Sau khi Khang nghiệm thu pilot 07, đợt 01 xử lý đường đi từ Tổng quan đến danh sách đơn của nhân viên xử lý đơn. Cả bốn vai trò đã mở được Tổng quan trên Windows. [Quyết định D07](../decisions.md) · [Kết quả chạy](../evidence/01-overview.json)

| Tác vụ | Trước sửa | Sau sửa |
|---|---|---|
| Nhân viên xử lý đơn mở Tổng quan | Hiện “Công việc kho”, có nút “Mở tồn kho”, gọi API phiếu nhập và nhận 403. | Hiện “Công việc đơn hàng”. Trạng thái Chờ xác nhận đứng đầu, rồi đến Cần kiểm tra thanh toán, Chờ kho bàn giao và Đã bàn giao. Mỗi dòng có số đơn hiện tại. |
| Mở việc theo trạng thái | Trang lỗi nên không có đường mở danh sách đơn theo trạng thái. | Bấm **Mở danh sách** một lần để vào đúng trạng thái. Từ khóa ở lần làm việc trước được xóa. **Tải thêm đơn** nạp tiếp tối đa 50 ứng viên mỗi trang. Mở chi tiết rồi quay lại giữ trạng thái, các trang đã nạp và đơn đang chọn. |
| Phân biệt danh sách gần đây với công việc còn chờ | Màn Đơn hàng mặc định tra trong tối đa 200 đơn mới nhất. | **Đơn hàng gần đây** vẫn mở danh sách đó. Từ một trạng thái trên Tổng quan, nhân viên xem được cả đơn cũ còn ở trạng thái đã chọn. |
| Kho xem tình hình nhập | Nhãn “20 phiếu nhập gần đây” trong khi nguồn sắp theo mã. | Ghi “Trạng thái các phiếu nhập đã tải” và “Trang đầu, tối đa 20 phiếu”. |
| Dữ liệu bằng 0 hoặc lỗi tải | Với nhân viên đơn hàng, lỗi tải phiếu kho đi cùng biểu đồ chưa có dữ liệu. | Trạng thái có 0 đơn hiện số 0 và khóa nút mở. Khi tải lại lỗi do phiên hết hạn, trang báo lỗi và giữ số lần đọc thành công gần nhất. Đăng nhập lại rồi làm mới khôi phục được hàng đợi. |

Hai ảnh cùng lấy từ cửa sổ WinForms thật ở mức hiển thị 125% bằng `DrawToBitmap`. [Ảnh trước sửa](../evidence/screens/01-queue-before.png) · [Ảnh sau sửa](../evidence/screens/01-queue-after.png) · [Ảnh cửa sổ rộng](../evidence/screens/01-queue-wide.png)

## Kiểm tra bốn vai trò

| Vai trò | Kết quả trên bản sau sửa | Thời gian mở trước / sau |
|---|---|---|
| Chủ cửa hàng | Tải được ba chỉ số hóa đơn theo kỳ và biểu đồ tổng quan. | 250 / 230 ms |
| Nhân viên xử lý đơn | Chỉ gọi phiên và API tổng quan khi mở trang. API phiếu nhập vẫn trả 403 khi kiểm quyền riêng. | 95 ms đến lỗi / 84 ms đến trang có dữ liệu |
| Nhân viên kho | Mở được phiếu nhập và tồn kho theo quyền. Phản hồi đọc đơn cho kho ẩn tổng tiền. | 133 / 138 ms |
| Nhân viên nội dung | Mở được bảng công việc nội dung. API danh sách đơn và phiếu nhập đều trả 403. | 220 / 207 ms |

Mỗi thời gian là một lượt kích hoạt từ menu đến khi tải xong trên bản sao PostgreSQL cục bộ. Kết quả dùng để đối chiếu luồng ở máy test. [Thời gian và các đường API](../evidence/01-overview.json)

## Đối chiếu đơn nguồn

Database test riêng có 387 đơn, gồm 273 đơn mẫu bổ sung. Bộ kiểm thử lấy độc lập tất cả các trang danh sách được phép xem rồi so tập mã, trạng thái và số dòng trên lưới. Một mã đơn đã hủy chứa chữ “PENDING” để kiểm trường hợp tìm văn bản trùng tên trạng thái.

| Trạng thái trong lượt cuối | Số trên Tổng quan | Số mã khớp trên lưới | Số trang đã nạp |
|---|---:|---:|---:|
| Chờ xác nhận | 59 | 59 | 2 |
| Cần kiểm tra thanh toán | 2 | 2 | 1 |
| Chờ kho bàn giao | 1 | 1 | 1 |
| Đã bàn giao | 81 | 81 | 2 |

Cả 59 đơn chờ xác nhận đều nằm ngoài 200 đơn gần nhất. Lưới loại đúng đơn đã hủy có chữ “PENDING” trong mã. Trong lượt kiểm trước đó, Chờ xác nhận có 60 đơn và Chờ kho có 0. Sau khi chuẩn bị một đơn mẫu ở trạng thái đã xác nhận, trang hiển thị lần lượt 59 và 1. Số trên Tổng quan và dữ liệu lưới phản ánh thời điểm đọc của từng màn. [Bằng chứng theo từng lượt](../evidence/01-overview.json)

## Phạm vi và kết quả

- WinForms dùng API tổng quan hiện có để đếm, API danh sách đơn đã cấp quyền để đọc theo trang và đối chiếu chính xác trường trạng thái ở từng dòng. Phạm vi sửa gồm trang hàng đợi, điều hướng MainForm, đường vào danh sách Đơn hàng và nhãn phiếu nhập trên Tổng quan kho. [Hàng đợi](../../../src/BotZone.Admin.WinForms/OrderQueueView.cs) · [Điều hướng](../../../src/BotZone.Admin.WinForms/MainForm.cs) · [Danh sách đơn](../../../src/BotZone.Admin.WinForms/OrdersView.cs) · [Tổng quan kho](../../../src/BotZone.Admin.WinForms/OverviewView.cs)
- Solution và bộ UxChecks build Release với 0 lỗi, 0 cảnh báo. Bản trước sửa có 5/22 phép kiểm trượt. Bản sau đạt 42/42 ở lượt có đủ bốn hàng đợi, 36/36 ở lượt có hàng đợi trống. Hồi quy module 07 đạt 42/42. Bộ kiểm UI chỉ đọc dữ liệu nghiệp vụ. Chuẩn bị dữ liệu mẫu thực hiện riêng trên bản sao test. [Ca kiểm Tổng quan](../../../tests/BotZone.Admin.UxChecks/OrderQueueChecks.cs)
- Đã đo bố cục rộng và gọn ở 125%. DPI khác, nhiều nhân viên đồng thời làm thay đổi trạng thái giữa hai lần tải trang và độ trễ mạng thực tế chưa được đo ở đợt này.

**Điểm nghiệm thu.** Khang xác nhận luồng “Tổng quan → trạng thái → đúng danh sách đơn”. Đợt tiếp theo theo roadmap là 04 Thanh toán mô phỏng. [Roadmap](../04-roadmap.md)
