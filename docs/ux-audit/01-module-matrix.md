# Ma trận 23 module · 01/12/2026

**18 FIX · 5 UNVERIFIED · 0 PASS · 0 BLOCKED.** Có 11 module P1 và 7 module P2. Hồ sơ từng module phân biệt lỗi quan sát trên Windows với khoảng trống chứng minh bằng đường đi từ UI tới service.

O = chủ cửa hàng, D = nhân viên xử lý đơn, K = nhân viên kho, C = nhân viên nội dung. Chọn tên module để xem ảnh, bước đã chạy, thời gian, điểm từng tiêu chí, luồng hiện tại/đề xuất, wireframe và ca nghiệm thu.

| ID | Module | Vai trò | Kết luận | Điểm phần đã chấm | Ưu tiên | Phát hiện hoặc khoảng trống | Bước sau audit |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 01 | [Tổng quan](modules/01.md) | O/D/K/C | FIX | 18/65* | P1 | D vẫn được vào menu, nhưng màn hình dùng nhánh kho và lần tải thất bại. | Duyệt batch |
| 02 | [Đơn hàng](modules/02.md) | O/D/K | FIX | 49/90* | P1 | Khang xác nhận cần tra mã đơn cũ. | Duyệt batch |
| 03 | [Hóa đơn](modules/03.md) | O/D | UNVERIFIED | 48/60* | — | Danh sách và chi tiết có bằng chứng hiển thị. | Đo bổ sung |
| 04 | [Thanh toán mô phỏng](modules/04.md) | O/D | FIX | 43/90* | P2 | Trên trang test của D, cả 18/18 lần thanh toán ngoài pending vẫn bật nút đối soát. | Duyệt batch |
| 05 | [Nhóm sản phẩm](modules/05.md) | O | UNVERIFIED | 48/60* | — | Ảnh và chi tiết có đủ mã, tên, trạng thái. | Đo bổ sung |
| 06 | [Sản phẩm & phiên bản](modules/06.md) | O/D/K/C | FIX | 34/90* | P1 | Form thực mở từ dòng đã có tên nhưng tên, mô tả và SEO đều trống. | Duyệt batch |
| 07 | [Kho & thiết bị](modules/07.md) | O/K | FIX | 31/90* | P1 | Trên 20 dòng thật, 2 lần id lô từ hàm chọn khác id lô đang sáng. | Duyệt batch |
| 08 | [Nhà cung cấp](modules/08.md) | O/K | UNVERIFIED | 48/60* | — | Hai hồ sơ test mở được bằng O và K. | Đo bổ sung |
| 09 | [Nhập hàng](modules/09.md) | O/K | FIX | 39/90* | P1 | Chi tiết chỉ hiển thị đầu phiếu. | Duyệt batch |
| 10 | [Kiểm kê / điều chỉnh](modules/10.md) | O/K | FIX | 53/90* | P2 | Quyền đã tách đúng. | Duyệt batch |
| 11 | [Khách hàng / điểm](modules/11.md) | O/D | UNVERIFIED | 48/60* | — | Cả hai vai trò mở được hồ sơ có tab và lịch sử. | Đo bổ sung |
| 12 | [Ưu đãi](modules/12.md) | O/D/C | FIX | 44/90* | P2 | Projection danh sách không lấy promotion_versions. | Duyệt batch |
| 13 | [Trả hàng](modules/13.md) | O/D/K | FIX | 42/90* | P1 | Các action trả hàng qua nhánh mặc định Available=true khi có dòng, gồm tiếp nhận trên hồ sơ đã qua bước. | Duyệt batch |
| 14 | [Hoàn tiền](modules/14.md) | O/D | FIX | 33/90* | P1 | Hành động execute_refund phụ thuộc một dòng refunds. | Duyệt batch |
| 15 | [Thu cũ & số dư](modules/15.md) | O/D/K | FIX | 33/90* | P1 | Mapping inspect_trade_in luôn gửi mảng rỗng. | Duyệt batch |
| 16 | [BotZone Care](modules/16.md) | O/D/K | FIX | 17/35* | P1 | UI bật replace dựa vào state; server còn kiểm sự kiện replace_approved. | Duyệt batch |
| 17 | [Thống kê hóa đơn](modules/17.md) | O/D | FIX | 49/90* | P1 | Ở nhóm thời gian, Drill dựng khoảng ngày mà không mang điều kiện responsible_staff_id ngầm của D. | Duyệt batch |
| 18 | [Báo cáo hoạt động](modules/18.md) | O/D/K | FIX | 61/90* | P2 | Bộ chọn ngày dùng chung kể cả báo cáo tồn snapshot. | Duyệt batch |
| 19 | [Nội dung trang chủ](modules/19.md) | O/C | UNVERIFIED | 48/60* | — | Đã mở bằng O/C. | Đo bổ sung |
| 20 | [Ảnh & tài nguyên](modules/20.md) | O/C | FIX | 32/60* | P2 | Nguồn dữ liệu và cửa sổ chi tiết chỉ cung cấp trường metadata. | Duyệt batch |
| 21 | [Nhân viên / quyền](modules/21.md) | O | FIX | 51/90* | P2 | Form có role, active, lý do nhưng không báo rõ tất cả phiên của người bị chỉnh sẽ bị thu hồi. | Duyệt batch |
| 22 | [Cài đặt cửa hàng](modules/22.md) | O | FIX | 40/60* | P1 | Hai owner có thể cùng mở commerce và sửa hai nhóm khác nhau. | Duyệt batch |
| 23 | [Nhật ký](modules/23.md) | O/D/K/C | FIX | 56/90* | P2 | Câu SQL sắp id cho tất cả module. | Duyệt batch |

\* Tử số là điểm đạt có trọng số, mẫu số là tổng trọng số đã chấm. Mẫu số khác nhau không dùng để xếp hạng. Mỗi module còn ít nhất một tiêu chí chưa được kiểm đủ, nên chưa có điểm toàn phần /100. Một lỗi chặn tác vụ của một vai trò vẫn là FIX.

**Giữ nguyên trong đợt đề xuất.** 03 Hóa đơn, 05 Nhóm sản phẩm, 08 Nhà cung cấp, 11 Khách hàng/điểm và 19 Nội dung trang chủ. Các module này cần bổ sung kiểm thử trước nghiệm thu.

**Cần sửa.** 01 Tổng quan, 02 Đơn hàng, 04 Thanh toán mô phỏng, 06 Sản phẩm & phiên bản, 07 Kho & thiết bị, 09 Nhập hàng, 10 Kiểm kê / điều chỉnh, 12 Ưu đãi, 13 Trả hàng, 14 Hoàn tiền, 15 Thu cũ & số dư, 16 BotZone Care, 17 Thống kê hóa đơn, 18 Báo cáo hoạt động, 20 Ảnh & tài nguyên, 21 Nhân viên / quyền, 22 Cài đặt cửa hàng, 23 Nhật ký. Thứ tự, phạm vi và điểm chờ phê duyệt nằm trong [roadmap](04-roadmap.md).
