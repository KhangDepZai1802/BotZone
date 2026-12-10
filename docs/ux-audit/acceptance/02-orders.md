# 02 · Đơn hàng: sổ đơn và tra mã trong toàn bộ đơn (F02) · ĐÃ NGHIỆM THU

10/12/2026, đợt "02 Đơn hàng" ([D60](../decisions.md)). Hồ sơ module: [modules/02.md](../modules/02.md). Đề xuất Claude tự chọn: [D61–D64](../decisions.md). Không đổi API, quyền, cơ sở dữ liệu hay logic nghiệp vụ.

## Lỗi (F02)

Ô tìm của trang Đơn hàng chỉ lọc trong 200 đơn mới nhất đã tải. Một đơn cũ hơn thì không tìm ra, dù người xem có quyền xem đơn đó.

Tái hiện trên bản sao `botzone_baseline_test_claude_ux`, có 408 đơn. Chủ cửa hàng gõ `DEMO-G01` (đơn 15/01/2024): trang báo "0 / 200 đơn đã tải", không có cách nào mở đơn này từ trang Đơn hàng. Ô lọc trạng thái cũng chỉ lọc trong 200 đơn đó, trừ lối mở từ Tổng quan.

## Sửa

**Tra mã (D62).** Ô "Tra mã đơn trong toàn bộ đơn" ở góc trên:

- Từ 3 ký tự, trang tra trong toàn bộ đơn bạn được xem, qua đường đọc có sẵn `api/admin/data/orders`. Kho vẫn không nhận cột tiền.
- Trang chỉ giữ đơn có **mã** chứa chuỗi đã gõ: máy chủ khớp chữ ở mọi trường, nên gõ "handed" không ra 81 đơn đã bàn giao.
- Kết quả xếp theo ngày, mới nhất ở trên, mọi trạng thái.
- Dưới 3 ký tự thì chỉ lọc 200 đơn gần đây, và tiêu đề ghi rõ điều đó.
- Không ra đơn nào thì báo đã tra trong toàn bộ đơn.

**Sổ đơn (D61).** Trang đổi tên "Sổ đơn hàng" (kho: "Phiếu xuất hàng"):

- Bên trái là cột trạng thái, có số đơn của từng trạng thái trên toàn bộ đơn.
- Ở giữa là sổ chia theo ngày, tiêu đề ngày ghim khi cuộn. Mỗi đơn một dòng: giờ, mã đầy đủ, đường bốn bước Xác nhận · Chuẩn bị · Giao hàng · Hoàn tất, trạng thái, tổng tiền.
- Đơn chờ xác nhận có dòng thứ hai: nút **Duyệt nhanh** và thời gian giữ hàng còn lại.
- Bên phải là panel đơn, dùng chung với trang Công việc đơn hàng.
- Kho mở sẵn ở nhóm **Chờ bàn giao**.
- Chi tiết đơn giữ nguyên. Quay lại thì về đúng từ khóa và đúng đơn.

**Nhóm trạng thái đọc đủ (D63).** Chọn một trạng thái thì sổ hiện mọi đơn của trạng thái đó, không chỉ những đơn nằm trong 200 đơn gần đây. Số trên cột bằng số đơn trong sổ.

**Màn nhỏ (D64).**

- Ở 1366: mã dài được rút phần giữa (giữ phần đuôi), tổng tiền nằm ở panel.
- Ở cửa sổ 1000×720: cột trạng thái gập thành một nút, đơn mở đè lên sổ.

## Kiểm tra

Mode mới `--orders-only` (viết lại `OrderWorkspaceChecks.cs`) đạt 81/81. Chạy trên API thử 18572 và bản sao `botzone_baseline_test_claude_ux` (408 đơn), ở cửa sổ 1920×1000 và 1000×720, với chủ, nhân viên 01 và kho. Không có lệnh ghi nào được gửi.

- `f02-finds-order-outside-newest-200`: gõ `DEMO-G01` (đơn 15/01/2024, ngoài 200 đơn mới nhất) thì sổ có đơn này. Tập mã hiện ra bằng đúng tập đơn có mã chứa chuỗi gõ khi đọc lại toàn bộ đơn từ API. Một phần mã (`-G01`) cũng vậy. Gõ "handed" không ra đơn nào chỉ vì trạng thái của nó. Dưới 3 ký tự thì không gửi yêu cầu tra. Mã không có thì báo "Không có đơn mang mã này".
- Mở đơn cũ từ kết quả tra, quay lại hay rời trang rồi trở lại: vẫn đúng từ khóa và đúng đơn.
- `state-count-*`, `state-lists-every-order-*`: số trên cột trạng thái bằng `api/admin/overview`, và sổ của mỗi trạng thái có đúng mọi đơn của trạng thái đó.
- Đơn chờ xác nhận có nút Duyệt nhanh trên dòng thứ hai. Ở khổ rộng, dòng nào cũng có tổng tiền. Không dòng nào bị cắt mã, giờ, trạng thái hay tiền, ở cả hai khổ.
- Nhân viên 01: số đếm và kết quả tra giống chủ. Kho: mở sẵn ở Chờ bàn giao, không có tiền ở dòng hay panel, không có nút Duyệt nhanh, số đếm bằng tổng đọc theo từng trạng thái, tra mã được đơn cũ.
- **Lỗi giả.** Cho tra mã chỉ tìm trong 200 đơn gần đây: 3 kiểm tra F02 trượt và lượt chạy dừng ở "Old order did not open". Cho nhóm trạng thái chỉ lọc trong 200 đơn gần đây: 8 kiểm tra trượt. Ví dụ nhóm Đã bàn giao: cách cũ chỉ thấy 2/81 đơn, Đã hủy 153/262, Chờ kho bàn giao 0/6.
- Các bộ khác chạy lại trên cùng bản (DLL BD57DECE): `--order-queue` 68/68 (sửa phần kiểm tra lối mở từ Công việc đơn hàng sang sổ mới), `--overview-dialogs` 31/31, bộ đầy đủ 343/343, smoke default 35, redesign 60, roles 16, inventory 13 đều PASS. Trước lần chỉnh cuối, trên bản DCB4A03F: `--reports` 87/87, `--inventory-labels-only` 19/19, `--product-stats` 111/111. Lần chỉnh cuối chỉ đổi OrdersView và OrderJournal.

## Ảnh

| | Ảnh |
|---|---|
| Trước: danh sách 200 đơn, mã bị cắt, cột Duyệt nhanh gần như toàn "—" | [ảnh](../evidence/screens/02-before-list.png) |
| Trước: gõ DEMO-G01 → 0 / 200 đơn | [ảnh](../evidence/screens/02-before-search-old.png) |
| Sau: sổ đơn gần đây, 1920 | [ảnh](../evidence/screens/02-after-journal.png) |
| Sau: tra DEMO-G01, đơn 2024 ngoài 200 đơn gần đây | [ảnh](../evidence/screens/02-after-search-old.png) |
| Sau: mở đơn cũ từ kết quả tra | [ảnh](../evidence/screens/02-after-old-order-detail.png) |
| Sau: tra mã không có | [ảnh](../evidence/screens/02-after-search-nothing.png) |
| Sau: Chờ xác nhận, nút Duyệt nhanh trên dòng | [ảnh](../evidence/screens/02-after-pending.png) |
| Sau: Đã bàn giao, đủ 81 đơn | [ảnh](../evidence/screens/02-after-handed-off.png) |
| Sau: cửa sổ 1000×720, cột trạng thái gập lại | [ảnh](../evidence/screens/02-after-compact.png) |
| Sau: cửa sổ 1000×720, đơn mở đè lên sổ | [ảnh](../evidence/screens/02-after-compact-order.png) |
| Sau: nhân viên 01 | [ảnh](../evidence/screens/02-after-nv01.png) |
| Sau: kho, Chờ bàn giao, không có tiền | [ảnh](../evidence/screens/02-after-warehouse.png) |
| Sau: kho tra đơn cũ | [ảnh](../evidence/screens/02-after-warehouse-search.png) |

## Khang cần xem

1. Bố cục sổ đơn (cột trạng thái, sổ theo ngày, đường bốn bước, panel) đã đủ rõ và "xịn hơn" chưa?
2. Tra mã từ 3 ký tự trong toàn bộ đơn, dưới 3 ký tự chỉ lọc 200 đơn gần đây. Đúng ý chưa?
3. Kho mở sẵn ở Chờ bàn giao. Có giữ không?

## Kết quả nghiệm thu

Khang, 10/12/2026 ([D65](../decisions.md)): Đạt. Giữ ngưỡng tra từ 3 ký tự và giữ trang kho mở ở Chờ bàn giao. Không sửa code.

## Sửa sau nghiệm thu

10/12/2026, trong đợt 12 ([D76](../decisions.md)): cột tổng tiền của sổ đơn nay rộng theo số tiền dài nhất đang có. Trước đó cột này giữ cố định 116 điểm, nên ở 1920 (125%) có lúc tổng tiền biến mất khỏi mọi dòng chỉ vì một mã đơn hơi rộng. `--orders-only` 81/81 sau khi sửa.