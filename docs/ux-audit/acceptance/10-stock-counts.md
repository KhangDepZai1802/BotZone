# 10 · Kiểm kê & điều chỉnh · ĐÃ NGHIỆM THU 05/12/2026

05/12/2026. Khang chọn làm 10 trước 04 ([D09](../decisions.md)). Khang nghiệm thu vòng 1 và chọn lưu lý do, thời điểm quyết định vào phiếu ([D10](../decisions.md)). Phần bổ sung ở [cuối biên bản](#bổ-sung-sau-nghiệm-thu-lý-do-và-thời-điểm-quyết-định). Claude thay nhận định của Codex về module này, lý do ở [hồ sơ 10](../modules/10.md#cập-nhật-05122026-claude-thay-nhận-định-của-codex).

## Trước và sau

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView: mã hồ sơ, mã phiên bản, mọi trạng thái trộn lẫn, xếp theo mã | Trang riêng "Kiểm kê & điều chỉnh": ba hàng đợi **Chờ duyệt / Đã duyệt / Đã từ chối**, phiếu chờ lâu nhất ở trên, mỗi dòng là tên sản phẩm, SKU và lô |
| Duyệt trong hộp thoại riêng: ô tích "Chấp thuận" thay cho nút duyệt/từ chối, ô chọn máy hiện cả với lô phụ kiện, ô lý do bắt buộc nằm dưới vùng nhìn thấy | Quyết định ngay ở khung bên phải: hai nút **Từ chối** và **Duyệt −1**, ghi chú nhanh một chạm, ô ghi chú luôn nhìn thấy |
| Không thấy tồn của lô khi duyệt | Ba con số: **trong lô hiện tại → chênh lệch → sau khi duyệt**, kèm số đang giữ cho đơn và chờ kiểm tra |
| Duyệt sai không được báo trước, máy chủ mới từ chối | Nếu duyệt làm lô còn ít hơn hàng đang giữ cho đơn, nút Duyệt tắt và nói lý do. Lô serial thì máy kho báo được chọn sẵn, số máy phải khớp |
| Kho chỉ xem danh sách, muốn đếm lại phải sang Kho và tìm lại lô | Kho theo dõi cùng danh sách, có **Đếm lại lô này** (mở phiếu đúng lô) và **Kiểm kê lô khác** |

[Chủ, trước](../evidence/screens/10b-owner-before.png) · [Hộp thoại duyệt cũ](../evidence/screens/10b-approve-before.png) · [Kho, trước](../evidence/screens/10b-warehouse-before.png) · [Chủ, sau](../evidence/screens/10b-owner-after.png) · [Kho, sau](../evidence/screens/10b-warehouse-after.png) · [Lô serial](../evidence/screens/10b-serial.png)

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ, không bấm giờ. "Sau" là lượt chạy thật trên bản sao dữ liệu.

| Tác vụ | Trước | Sau |
|---|---|---|
| Chủ duyệt một phiếu chờ | Tìm dòng "Đã đề nghị" giữa các phiếu đã xong → chọn → Duyệt điều chỉnh → kéo xuống ô lý do → gõ → Xác nhận: 3 lần bấm, gõ tay, 2 cửa sổ | Phiếu chờ lâu nhất đã chọn sẵn → ghi chú nhanh → **Duyệt**: **2 lần bấm**, không gõ, 1 màn hình. Xong tự sang phiếu kế |
| Chủ từ chối | Như trên, thêm bỏ tích "Chấp thuận" | "Cần đếm lại" → **Từ chối**: 2 lần bấm |
| Chủ biết duyệt xong lô còn bao nhiêu | Sang Kho, tìm lô: khoảng 4 lần bấm và một màn hình khác | Thấy ngay, 0 lần bấm |
| Kho đếm lại lô vừa bị từ chối | Sang Kho → tìm SKU → chọn đúng lô → Đề nghị: khoảng 4 lần bấm, 2 màn hình | **Đếm lại lô này**: 1 lần bấm, phiếu mới được chọn sẵn sau khi gửi |
| Chủ mở phiếu từ Tổng quan | Mở module, tự tìm | 1 lần bấm, đúng phiếu |

## Kiểm chứng

| Ca | Vai trò | Kết quả |
|---|---|---|
| Duyệt phiếu −1 của lô serial bằng nút thật: máy kho báo được chọn sẵn, lô 1→0, máy sang chờ kiểm tra, 1 biến động kho có lý do | O | PASS · [ảnh](../evidence/screens/10b-approved.png) |
| Từ chối phiếu +2 bằng nút thật: tồn giữ 6 | O | PASS · [ảnh](../evidence/screens/10b-rejected.png) |
| Thiếu ghi chú: không gửi, báo ngay phía trên hai nút | O | PASS · [ảnh](../evidence/screens/10b-no-note.png) |
| Phiếu −115 trong khi lô đang giữ 1 cho đơn: nút Duyệt tắt, nói lý do | O | PASS · [ảnh](../evidence/screens/10b-held.png) |
| Phiếu đã được quyết định ở nơi khác: báo chưa áp lại, làm mới danh sách | O | PASS · [ảnh](../evidence/screens/10b-stale.png) |
| Đếm lại từ phiếu đã duyệt: mở đúng lô, gửi xong chọn phiếu mới | K | PASS · [phiếu](../evidence/screens/10b-recount.png) · [sau khi gửi](../evidence/screens/10b-recount-sent.png) |
| Kho không có nút duyệt và ô ghi chú quyết định. Quyền máy chủ không đổi | K | PASS · [ảnh](../evidence/screens/10b-warehouse-approved.png) |
| Từ Tổng quan mở đúng phiếu chờ | O | PASS |
| Lỗi tải hiện "—" và Thử lại | O | PASS · [ảnh](../evidence/screens/10b-error.png) |
| 1366×768 và 1000×700 ở 125% | O | PASS · [1366](../evidence/screens/10b-compact.png) · [1000](../evidence/screens/10b-narrow.png). Ở 1000×700, khi có thông báo chặn dài thì phải cuộn mới thấy ba con số |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

Solution Release 0 lỗi 0 cảnh báo. UxChecks: `--stock-counts` 22/22 (mới), `--lot-selection` 41/41, `--order-queue` 68/68, `--overview-dialogs` 31/31. Smoke 126/126, hồi quy 6/6. **Bộ UxChecks đầy đủ chưa chạy hết**: hai lần đều dừng ở ảnh đầu vì một popup của Windows Explorer che màn hình. [Chi tiết và mã băm DLL](../evidence/10-checks.json)

Bản exe trong `artifacts/admin/win-x64` đã cập nhật, cùng DLL đã kiểm. Smoke chạy ngay trên exe đó: 35/35 và 62/62.

## Điểm tự chấm

Lấy mức thấp nhất giữa chủ và kho.

| Tiêu chí | Trọng số | Điểm | Vì sao chưa 5 |
|---|---|---|---|
| Luồng và bàn giao | 30 | 4 | Kho chưa thấy lý do chủ từ chối (xem bên dưới) |
| Dễ dùng | 25 | 4 | Chưa có nhân viên thật thử |
| Thông tin và quyền | 15 | 4 | Không có thời điểm quyết định; hàng đợi đã xong hiện thời điểm gửi |
| Thẩm mỹ | 15 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | 4 | Chỉ kiểm 125%; phải cuộn ở 1000×700 khi có thông báo chặn |
| Trực quan hóa | 5 | 4 | Ba con số trước/sau và các bước; chưa có lịch sử của lô |

**80/100, dưới mốc PASS 85.** Codex chấm baseline 53/90 điểm có bằng chứng.

## Còn thiếu vì API chưa có

- **Lý do chủ từ chối** chỉ được ghi vào nhật ký hệ thống, không nằm trên phiếu và không có đường đọc theo phiếu. Kho thấy phiếu bị từ chối nhưng không biết vì sao.
- **Thời điểm quyết định** không được lưu trên phiếu.

Cả hai cần thêm trường vào phiếu kiểm kê và trả qua API đọc hiện có. Đã làm sau khi Khang chọn phương án A, xem phần dưới.

## Bổ sung sau nghiệm thu: lý do và thời điểm quyết định

05/12/2026, phương án A trong [D10](../decisions.md).

| Phần | Thay đổi |
|---|---|
| Database | Migration EF `20261204180934_StockAdjustmentDecisionNote`: thêm `decision_note text NULL` và `decided_at timestamptz NULL` vào `stock_adjustments`. Phiếu cũ để trống. Quyền của `botzone_app` cấp theo bảng nên tự áp cho hai cột. **Mới áp vào bản sao.** Database thật `botzone` vẫn ở `20261113080440`, Khang chạy `scripts/migrate-ef.ps1` khi muốn đưa vào |
| Máy chủ | `approve_stock_adjustment` ghi ghi chú quyết định và `now()` ở cả nhánh duyệt lẫn từ chối ([InventoryService.cs](../../../src/BotZone.Infrastructure/Services/InventoryService.cs)). Quy tắc, quyền và đầu vào giữ nguyên. API đọc phiếu đã trả `a.*` cho chủ và kho nên không phải sửa |
| Danh sách | Hàng đợi Đã duyệt / Đã từ chối: cột thứ ba là **Ghi chú duyệt / Lý do từ chối** (dòng phụ là lý do của kho), cột cuối là **Duyệt lúc / Từ chối lúc** và người quyết định. Quyết định mới nhất ở trên. Phiếu cũ hiện “—”. Ô tìm kiếm tìm cả ghi chú quyết định |
| Khung chi tiết | Khối màu theo kết quả ngay dưới tên phiếu: “Chủ cửa hàng đã từ chối · 01:14 05/12/2026” và ghi chú. Phiếu cũ: “Phiếu cũ, quyết định trước khi hệ thống lưu ghi chú.” Bỏ dòng thông báo trùng ý ở chân khung; kho vẫn có câu hướng dẫn và nút **Đếm lại và gửi lại** khi phiếu bị từ chối |

| Ca | Vai trò | Kết quả |
|---|---|---|
| Từ chối phiếu −1 bằng nút thật (“Cần đếm lại” → Từ chối): phiếu lưu ghi chú và giờ, tồn giữ 7 | O | PASS · [ảnh](../evidence/screens/10c-owner-rejected.png) |
| Duyệt phiếu +1 bằng nút thật (“Đồng ý” → Duyệt +1): phiếu lưu ghi chú và giờ, lô 3 → 4 | O | PASS · [ảnh](../evidence/screens/10c-owner-approved.png) |
| Kho mở phiếu bị từ chối: thấy ai từ chối, lúc nào, vì sao; có Đếm lại và gửi lại | K | PASS · [ảnh](../evidence/screens/10c-warehouse-rejected.png) |
| Phiếu quyết định trước khi có hai cột: nói rõ là phiếu cũ, không hiện giờ giả | K | PASS · [ảnh](../evidence/screens/10c-warehouse-old.png) |
| 1366×768 và 1000×700 ở 125% | K | PASS · [1366](../evidence/screens/10c-warehouse-1366.png) · [1000](../evidence/screens/10c-warehouse-1000.png) |

`--stock-counts` 28/28: 22 phép cũ và 6 phép mới so ghi chú, giờ quyết định trên từng dòng và trong khung chi tiết với dữ liệu API, cho chủ và kho. Kết quả đầy đủ của đợt này ghi cùng 04 trong [04-checks.json](../evidence/04-checks.json).

Điểm “Luồng và bàn giao” và “Thông tin và quyền” không còn bị trừ vì thiếu lý do và thời điểm quyết định. Trang chủ của kho (Công việc kho) chưa báo phiếu vừa bị từ chối; nếu cần sẽ là một đề xuất riêng.
