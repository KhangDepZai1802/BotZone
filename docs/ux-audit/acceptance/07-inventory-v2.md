# 07 · Kho & thiết bị · vòng 2 · ĐÃ NGHIỆM THU ([D09](../decisions.md))

04/12/2026. Khang đã nghiệm thu bản sửa lỗi ở [vòng 1](07-pilot.md), sau đó yêu cầu làm đẹp và dễ dùng hơn ([D08](../decisions.md)). Phép sửa chọn đúng lô được giữ.

## Trước và sau

| Trước | Sau |
|---|---|
| Tiêu đề "Tồn kho" khác tên menu | "Kho & thiết bị", trùng menu |
| Cột đầu là mã lô dài, không có tên sản phẩm | Mỗi dòng là một sản phẩm: tên, SKU, có thể bán, đang giữ, chờ kiểm tra, tình trạng |
| Không có tổng | 5 ô tổng, bấm để lọc: có thể bán, đang giữ, chờ kiểm tra, sắp hết, kiểm kê chờ duyệt |
| Không xem được theo serial | Tab "Thiết bị theo serial", ô quét/tìm serial, bước của máy và nút chép số máy |
| Xem lô phải mở hộp thoại | Lô, thanh chia tồn và lịch sử kiểm kê nằm bên phải |
| Phiếu bắt nhập số chênh có dấu, hiện mã lô 36 ký tự | Nhập **số đếm được**, máy tính chênh lệch, có lý do nhanh, nói rõ kết quả sau duyệt. Lô serial thì quét máy thấy được |

[Trước](../evidence/screens/07b-before.png) · [Sau, kho](../evidence/screens/07b-after.png) · [Sau, chủ](../evidence/screens/07b-owner-after.png) · [Serial](../evidence/screens/07b-devices.png) · [Phiếu trước](../evidence/screens/07b-count-before.png) · [Phiếu sau](../evidence/screens/07b-count-after.png)

## Thao tác chính

| Tác vụ | Trước | Sau |
|---|---|---|
| Gửi đề nghị kiểm kê một lô | Tìm theo SKU → chọn lô → mở phiếu → tự tính chênh → gõ lý do → gửi: 3 lần bấm, 2 ô nhập, tự tính nhẩm | Chọn sản phẩm → Đề nghị → gõ số đếm → lý do nhanh → gửi: 4 lần bấm, **1 ô số, không tính nhẩm** |
| Biết hàng sắp hết | Không có | 1 lần bấm ô "Sắp hết" |
| Tìm một máy theo serial | Không có | Quét vào ô tìm |
| Biết lô đang chờ duyệt | Sang module 10 | Thấy ngay trên dòng và trong chi tiết |

Số lần bấm khi gửi phiếu tăng từ 3 lên 4 vì lý do được chọn bằng nút thay cho gõ.

## Kiểm chứng

| Ca | Vai trò | Kết quả |
|---|---|---|
| Chọn lô, sắp xếp, F5, hủy: 0/20 sai, hai lô cùng SKU đúng | K | PASS |
| Gửi −1, hiện ở "Cần quyết định" của chủ; duyệt qua API thì lô 3→2 | K → O | PASS (bước duyệt chạy qua API) |
| Duyệt và từ chối bằng nút thật | O | Đã chạy ở [vòng 1](07-pilot.md), **chưa chạy lại** ở vòng 2 |
| K tự duyệt, O/D lập đề nghị: 403. C/D đọc kho: 403. K không nhận giá vốn | 4 vai trò | PASS |
| Lỗi tải hiện "—" và Thử lại | K | PASS · [ảnh](../evidence/screens/07b-error.png) |
| 1366×768, 1000×700 ở 125% | K/O | PASS · [1366](../evidence/screens/07b-compact.png) · [1000](../evidence/screens/07b-narrow.png) |
| Catalogue và Care dùng chung bảng | O/D | PASS |
| DPI khác, tương phản cao, đầu quét thật, nhân viên thật | | **CHƯA CHẠY** |

Build và kiểm thử chung với 01: [round2-checks.json](../evidence/round2-checks.json). Mở trang 110–192 ms (baseline 200–379 ms).

## Điểm tự chấm

| Tiêu chí | Trọng số | Điểm | Vì sao chưa 5 |
|---|---|---|---|
| Luồng và bàn giao | 30 | 4 | Form duyệt của chủ ở module 10 vẫn cũ |
| Dễ dùng | 25 | 4 | Chưa có nhân viên thật thử |
| Thông tin và quyền | 15 | 4 | Chưa có lịch sử nhập/xuất |
| Thẩm mỹ | 15 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | 4 | Chỉ kiểm 125% |
| Trực quan hóa | 5 | 4 | Thanh chia tồn và các bước; chưa có xu hướng vì thiếu dữ liệu |

**80/100, dưới mốc PASS 85.** Baseline có 31/90 điểm chứng minh được.

## Còn thiếu vì API chưa có

- Lịch sử nhập/xuất của lô: máy chủ có bảng biến động nhưng chưa có đường đọc.
- Tìm serial chỉ trong tối đa 1.000 máy đã tải.

## Ảnh hưởng sang module 10

Form "Duyệt điều chỉnh" của chủ hiện ô chọn máy cho cả lô phụ kiện, và ô lý do bắt buộc nằm dưới vùng nhìn thấy. [Ảnh](../evidence/screens/10-approve-form.png). Chưa sửa vì module 10 chưa tới lượt.
