# Pilot 07 · Kho & thiết bị · vòng 1, Khang đã nghiệm thu

> Giao diện được làm lại ở [vòng 2, đang chờ nghiệm thu](07-inventory-v2.md).

**Ngày 02/12/2026.** Trên cùng 20 lô test, số lần chọn nhầm lô giảm từ **2 xuống 0**. Một lần mở phiếu đã hiển thị đầy đủ mã lô, SKU, số chênh và lý do. Khi kho gửi, số tồn giữ nguyên cho đến khi chủ cửa hàng duyệt. [Quyết định 07A](../decisions.md) · [Số liệu trước/sau](../evidence/07-pilot.json)

| Tác vụ | Trước sửa | Sau sửa trên Windows |
|---|---|---|
| Kho chọn lần lượt 20 dòng | 2/20 lần đối tượng chọn có mã khác dòng đang sáng | 0/20 sai. Hai lô trùng SKU mở đúng mã lô riêng. |
| Nhấp tiêu đề cột, sắp xếp, F5 | Phép thử sắp xếp và tải lại làm mất lô được chọn | Cả hai lô giữ đúng dòng sau nhấp tiêu đề cột và sau F5. Hủy cửa sổ con trở về đúng lô. |
| Đối chiếu và gửi ngay trong phiếu | Tiêu đề phiếu chỉ có SKU. Hai lô cùng SKU trông giống nhau. Nút ghi “Xác nhận” | Mã lô và SKU hiện ngay trong phiếu. Ô lý do nhìn thấy trọn ở 125%. Nút ghi “Gửi đề nghị”. Vẫn một lượt mở form, một lượt gửi. |
| Hai vai trò xử lý chênh lệch | Lượt baseline chỉ chọn dòng và hủy | Kho gửi −1 cho lô B đang có 1 máy, lô A cùng SKU có 2 máy. Trong lúc chờ, B vẫn là 1. Chủ duyệt thì B về 0, A vẫn là 2. Sau đó chủ từ chối một đề nghị +1 cho B, B vẫn là 0. |
| Quyền ở giao diện và API | Endpoint đọc trả 200 cho chủ/kho, 403 cho nhân viên đơn hàng/nội dung | Kiểm lại đủ bốn vai trò. Kho thấy nút đề nghị, chỉ chủ thấy nút duyệt. API từ chối chủ lập đề nghị và kho tự duyệt với HTTP 403. Trường giá vốn xuất hiện ở phản hồi của chủ và được ẩn ở phản hồi cho kho. |
| Màn dùng chung bảng chọn dòng | Sản phẩm chọn đúng 20/20 phiên bản nhưng có ca mất lựa chọn khi sắp xếp. Care có 1/2 hồ sơ cùng SKU bị chọn nhầm trên dữ liệu bổ sung | Sản phẩm đúng 20/20 và Care đúng 2/2. Cả hai giữ đúng hồ sơ qua sắp xếp và F5. |

**Form thực tế ở 120 DPI (125%).** Hai ảnh lấy từ cửa sổ con WinForms bằng `Form.DrawToBitmap`. Kiểm tra foreground ban đầu bị Windows từ chối, nên đây là ảnh của chính form đang mở. [Ảnh trước sửa](../evidence/screens/07-request-before.png) · [Ảnh sau sửa](../evidence/screens/07-request-after.png)

## Phạm vi mã

Danh sách và form đề nghị dùng cùng dòng dữ liệu thực. Khi tải lại, Kho khôi phục bằng mã lô, Care bằng mã hồ sơ và Sản phẩm bằng mã phiên bản. Bảng trong ModuleView giữ dòng khi sắp xếp. Form đề nghị tiếp tục mở trong cửa sổ có chủ. Các thay đổi ứng dụng của pilot nằm trong WinForms. [ModuleView](../../../src/BotZone.Admin.WinForms/ModuleView.cs) · [Bảng](../../../src/BotZone.Admin.WinForms/Motion.cs) · [Khởi tạo bảng](../../../src/BotZone.Admin.WinForms/Ui.cs) · [Kiểu bảng](../../../src/BotZone.Admin.WinForms/UiComponents.cs) · [Form đề nghị](../../../src/BotZone.Admin.WinForms/NativeCommandForm.cs)

## Kiểm chứng

- Build Release của `BotZone.slnx` và `BotZone.Admin.UxChecks` thành công, 0 lỗi và 0 cảnh báo.
- Bản trước sửa có 16/32 phép kiểm thất bại. Bản sau sửa qua cả **42/42**. Mười phép bổ sung kiểm nhấp tiêu đề cột ở ba module, nhãn lô trên danh sách và toàn bộ ô lý do trên form. Cả hai lượt chọn/sắp xếp/hủy đều chỉ đọc dữ liệu nghiệp vụ. [Ca hồi quy WinForms](../../../tests/BotZone.Admin.UxChecks/InventorySelectionChecks.cs) · [Kết quả chi tiết](../evidence/07-pilot.json)
- Lượt riêng gửi và duyệt qua nút thật ở module 07 và 10 đạt **16/16** phép kiểm. Đối chiếu PostgreSQL xác nhận phiếu duyệt tạo đúng 1 biến động cho lô B, phiếu từ chối tạo 0. Mỗi phiếu có 2 sự kiện nhật ký khớp hồ sơ và người thao tác. [Bằng chứng giao nhận](../evidence/07-pilot.json)
- Dùng bản sao riêng của database test, đã đối chiếu tên nguồn và checksum backup, với hai hồ sơ Care cùng SKU bổ sung làm dữ liệu thử. Phép kiểm ghi chỉ áp dụng cho lô quản lý theo số lượng. Các tình huống điều chỉnh thiết bị theo serial, DPI khác 125% và tốc độ thao tác của nhân viên thực tế chưa được đo trong pilot. Ma trận audit 23 module vẫn lưu kết quả gốc. [Baseline module 07](../modules/07.md)

**Khang đã nghiệm thu ngày 02/12/2026.** Đợt tiếp theo là 01 Tổng quan cho nhân viên xử lý đơn. Lối chọn lô từ Kiểm kê thuộc đợt 10. [Quyết định D07](../decisions.md) · [Roadmap](../04-roadmap.md)
