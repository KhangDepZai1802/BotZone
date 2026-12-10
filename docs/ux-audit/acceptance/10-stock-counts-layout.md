# 10 · Kiểm kê & điều chỉnh · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Hai quyết định Claude tự chọn là [D48 và D49](../decisions.md). Hành vi của module ở [10-stock-counts.md](10-stock-counts.md) giữ nguyên.

## Vì sao làm lại

Trang cũ dùng khung chung: ba ô số, bảng phiếu bên trái, panel phiếu bên phải. Câu hỏi chính ở Kiểm kê là **kho đếm lệch sổ bao nhiêu, và duyệt thì lô còn bao nhiêu**.

- Bảng chỉ ghi chênh lệch "−115". Phải chọn phiếu mới thấy sổ đang là bao nhiêu, nên không biết lệch đó lớn hay nhỏ so với lô.
- Mỗi ngày chỉ vài phiếu, nên bảng rộng mà gần trống.

## Hình thức mới: thẻ đối chiếu sổ ↔ đếm

```text
Kiểm kê & điều chỉnh                              [Kho & thiết bị] [Tìm sản phẩm, SKU, lô] [Làm mới]
 Chờ duyệt ● 3 · Đã duyệt 66 · Đã từ chối 35
┌ Chờ duyệt [3 phiếu · thiếu 232] ──────────────────────────┐ ┌ phiếu ───────────────────────┐
│ ┌ AirPods Pro (2nd generation)               Chờ 4 ngày ┐ │ │ AirPods Pro (2nd generation)  │
│ │ AP2-DEMO · Lô 8FAB916B                   Nhân viên kho │ │ │ Trong lô · Chênh lệch · Sau   │
│ │ Sổ   ██████████████████████████████████   116          │ │ │ Lý do của kho                 │
│ │ Đếm  ▌                                    1 · lệch −115│ │ │ [Đồng ý][Cần đếm lại][Sai lô] │
│ │ Lý do: Kiểm kê kho: kệ trống, không thấy hàng          │ │ │ Ghi chú quyết định            │
│ └────────────────────────────────────────────────────────┘ │ │ [Từ chối]      [Duyệt −115]   │
│ ┌ AirPods Pro (2nd generation) [Vướng hàng giữ cho đơn] ┐ │ └──────────────────────────────┘
```

- **Hàng nhóm** thay ba ô số. Mỗi nhóm ghi số phiếu. Chấm nhỏ đánh dấu Chờ duyệt khi chủ còn phiếu phải duyệt; kho không có chấm, vì kho chỉ chờ.
- **Mỗi phiếu chờ một thẻ**:
  - Dòng đầu: tên sản phẩm, nhãn "Vướng hàng giữ cho đơn" khi duyệt sẽ làm lô còn ít hơn số đang giữ cho đơn, và số ngày chờ ở bên phải.
  - Dòng hai: SKU, lô, số máy nếu có; bên phải là người gửi.
  - Hai thanh trên cùng một thang (số lớn hơn trong hai số): **Sổ** màu xanh là tồn của lô trên hệ thống, **Đếm** màu đỏ rượu là số kho đếm được. Cuối dòng Đếm ghi "1 · lệch −115", màu đỏ khi thiếu, xanh lục khi thừa.
  - Dòng cuối: lý do của kho.
- **Phiếu đã quyết định** (Đã duyệt, Đã từ chối) không có thanh: tồn của lô đã đổi từ lúc đó, nên so với sổ hôm nay không còn nghĩa. Thẻ ghi "Đã điều chỉnh +1" hoặc "Đề nghị, không áp −9.999", giờ quyết định và người quyết định ở góc phải, ghi chú quyết định ở dòng cuối.
- **Panel bên phải** giữ nguyên: ba số, bước, lý do của kho, ghi chú có sẵn, ô ghi chú bắt buộc, Từ chối / Duyệt, chọn số máy, lý do bị chặn, Xem lô trong Kho, Đếm lại lô này.
- **Ô tìm** lên hàng tiêu đề, vẫn chỉ tìm trong nhóm đang mở.
- **Thứ tự** như bảng cũ: Chờ duyệt xếp chờ lâu nhất ở trên; hai nhóm kia mới nhất ở trên. Sau khi duyệt hoặc từ chối, thẻ kế được chọn.
- **Bàn phím:** ↑ ↓ Home End PageUp PageDown chọn thẻ, Enter đưa tới ô ghi chú. Trình đọc màn hình đọc cả thẻ: sản phẩm, lô, sổ, đếm, lệch, lý do.

**Khác với dự kiến ở 05.** Bản rà dự kiến để chủ duyệt ngay trên thẻ. Claude để phần quyết định ở panel cạnh thẻ ([D48](../decisions.md)). Một quyết định cần ghi chú bắt buộc, ba ghi chú có sẵn, chọn số máy khi lô theo số máy, và lý do khi bị chặn. Đặt hết lên thẻ thì thẻ cao gấp đôi và lặp lại trên mọi thẻ, trái ý Khang "không quá loạn". Thẻ đang chọn luôn nằm cạnh panel, nên vẫn là duyệt "ngay tại đây". Khang xem câu 2 dưới.

## Bố cục theo kích thước cửa sổ

| Cỡ | Thẻ | Phiếu |
|---|---|---|
| 1920×1080, 125% | Thẻ rộng, thanh dài | Panel 460 điểm bên phải |
| 1366×768, 125% | Thẻ hẹp hơn: tên dài được rút, số và chữ cuối dòng vẫn đủ; ô tìm ghi "Tìm" | Panel 380 điểm; ba số gọn trên một dòng |
| Cửa sổ 1000×720 | Thẻ chiếm cả trang | Enter hoặc bấm thẻ thì phiếu mở đè lên thẻ; "← Phiếu kiểm kê" quay về đúng thẻ |

## Giữ nguyên

- Mọi hành vi ở [10-stock-counts.md](10-stock-counts.md):
  - chỉ chủ duyệt hoặc từ chối, ghi chú bắt buộc từ 5 ký tự;
  - lô theo số máy thì chọn đúng số máy;
  - bị chặn khi duyệt làm lô ít hơn số đang giữ cho đơn, và nói lý do;
  - kho gửi, theo dõi, đếm lại; thấy lý do khi bị từ chối;
  - phiếu đã quyết định chỉ đọc.
- Đường mở từ Tổng quan và Công việc kho (`FocusAsync`) mở đúng phiếu.
- Tên control giữ nguyên: `countQueues` (nay là hàng nhóm), `countRequests` (nay là thẻ), `countSearch`, `countPreview`, `countFigures`, `countDecision`, `countDecisionNote`, `decisionNote`, `decisionPicks`, `approveCount`, `rejectCount`, `recountLot`, `showCountLot`, `openInventory`, `countAnotherLot`. Mới: `countList`, `countSearchHost`.
- Không đổi API, quyền, database hay dependency.

Thẻ dùng lại `ProgressBoard` của 09, thêm ba điều: một dòng có thể tô màu riêng, đầu dòng có thể để trống thay "đặt N", và dòng cuối có thể là ghi chú. Khi thêm, cột tên được tính theo tên dài nhất trên trang, nên ở 09 các thanh thẳng hàng như trước. Bộ `--purchases` vẫn chạy (xem dưới).

## Kiểm tra

Bản kiểm: DLL Release `17B7317AC7293D5B`. Các lượt trước bản này chạy trên `B6AFA699E1427D8F`; hai bản chỉ khác một chữ (xem "Sửa sau bước thật"). Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--stock-counts` 35/35.** Mọi kiểm tra cũ giữ nguyên: chờ lâu nhất ở trên, panel theo phiếu đang chọn, ghi chú bắt buộc, hàng giữ cho đơn chặn duyệt, bấm thiếu thông tin không gửi lệnh, phiếu đã quyết định chỉ đọc, kho không duyệt được, kho đếm lại và thấy lý do bị từ chối, Tổng quan mở đúng phiếu, đọc không gửi lệnh.

Chỗ đổi: hàng nhóm thay ô số; duyệt thẻ thay duyệt dòng bảng; ghi chú quyết định và giờ quyết định đọc trên thẻ thay cột "Ghi chú duyệt" và "Duyệt lúc".

Kiểm tra mới, đều so với số liệu API:

| Kiểm tra | So với |
|---|---|
| `counts-queue-counts-match-server` | Số trên từng nhóm; chấm chỉ ở Chờ duyệt với chủ khi còn phiếu. Kho không có chấm (trong `counts-warehouse-same-workspace`). |
| `counts-cards-match-server` | Từng thẻ chờ: Sổ = tồn của lô, Đếm = tồn + chênh lệch, cùng thang là số lớn hơn; chữ "N · lệch ±d"; lý do của kho; nhãn "Vướng hàng giữ cho đơn" đúng khi duyệt làm lô ít hơn số đang giữ. |
| `counts-bars-match-server` | Mỗi thanh dài bằng giá trị / thang (lệch tối đa 1 px; ít nhất 3 px khi khác 0); thanh dài ít nhất 60 px. |
| `counts-approved-rows-show-decision`, `counts-rejected-rows-show-decision` | Dòng cuối thẻ là "Ghi chú: " + ghi chú quyết định của máy chủ; góc phải có giờ khi máy chủ có giờ quyết định. |
| `counts-cards-fit-small-screens` | Ở 1366×768 và 1000×720, mọi thẻ của cả ba nhóm: số, chữ cuối dòng, nhãn, góc phải đủ chữ; hàng nhóm và gợi ý ô tìm không bị cắt. |
| `counts-compact-opens-and-returns` | Ở 1000×720, bấm thẻ cuối thì phiếu đó mở đè lên thẻ; "← Phiếu kiểm kê" về đúng thẻ. |
| `stock_adjustments-compact-start-hint-fits` | Trang mở thẳng ở cửa sổ 1000×720, trong phiên riêng: gợi ý ô tìm vừa ô trước và sau khi mở phiếu. |

**Lỗi giả.** Bốn lượt, mỗi lượt một lỗi, đều bị bắt:

1. Thang chỉ theo số đếm, nên thanh Sổ tràn: 33/35 (thẻ và thanh).
2. Nhãn "Vướng hàng giữ cho đơn" khi lô còn bằng số giữ (≤ thay <): 34/35.
3. Chấm Chờ duyệt cho cả kho: 34/35.
4. Dòng ghi chú của phiếu đã quyết định lấy lý do của kho thay ghi chú quyết định: 33/35.

Sau đó khôi phục và build lại; mã DLL trùng bản kiểm.

**Bộ đầy đủ và các mode khác** (trên `B6AFA699`). Bộ đầy đủ đạt 343/343. Các mode khác:

| Mode | Kết quả |
|---|---|
| purchases | 58/58 (thẻ của 09 vẫn đúng sau khi `ProgressBoard` được mở rộng) |
| trade-ins | 61/61 |
| care | 56/56 |
| lot-selection | 39/39 khi chạy riêng (37/39 khi chạy nối: hai kiểm tra bấm tiêu đề cột ở danh mục, có từ trước) |
| returns | 49/49 |
| refunds | 31/31 |
| payments | 23/23 |
| stock-counts | 35/35 |
| order-queue | 68/68 |
| overview-dialogs | 31/31 |
| products | 73/73 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

**Trên giao diện thật** (bản sao, qua công cụ chụp). Kho gửi phiếu qua API thử; chủ quyết định trên giao diện.

1. Kho gửi +1 cho lô AirTag E5BDAA84 (sổ 3), lý do "tìm thấy thêm 1 hộp AirTag ở kệ dưới". Thẻ mới hiện cuối Chờ duyệt: Sổ 3, Đếm 4, "4 · lệch +1" màu xanh lục; dải nhóm ghi "4 phiếu · thiếu 232 · thừa 1".
   - Chủ bấm "Đồng ý" rồi "Duyệt +1".
   - DB: phiếu `approved`, ghi chú "Đã đối chiếu số đếm, đồng ý điều chỉnh.", có người duyệt và giờ duyệt; lô 3 → 4.
   - Hàng nhóm: Chờ duyệt 4 → 3, Đã duyệt 68 → 69. Thẻ AirTag còn lại nay ghi Sổ 4. Dòng trạng thái: "Đã duyệt +1 cho AirTag (1st generation) · Lô E5BDAA84. Tồn lô 3 → 4."
2. Kho gửi −2 cho cùng lô. Chủ ghi "Cần đếm lại cả lô trước khi điều chỉnh." rồi bấm "Từ chối".
   - DB: phiếu `rejected` với đúng ghi chú, có giờ quyết định; lô giữ 4.
   - Đã từ chối 36 → 37. Dòng trạng thái: "Đã từ chối −2 … Tồn giữ nguyên."

**Sửa sau bước thật.** Ở bước 1, thẻ vừa gửi ghi "Chờ vừa xong". Nay thẻ ghi "Vừa gửi"; bước 2 cho thấy chữ mới. Chạy lại trên bản `17B7317A`: `--stock-counts` 35/35, bộ đầy đủ 343/343. Chưa có kiểm tra tự động cho chữ này: dữ liệu thử không giữ phiếu nào vừa gửi dưới một phút.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/stock_adjustments-owner-1920.png) | [ảnh](../evidence/screens/layout-before/stock_adjustments-owner-1366.png) |
| Sau, chủ: Chờ duyệt | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-1920.png) | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-1366.png) |
| Sau, chủ: Đã duyệt | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-approved-1920.png) | |
| Sau, chủ: Đã từ chối | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-rejected-1920.png) | |
| Sau, chủ: phiếu thừa vừa gửi, trước khi duyệt | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-before-approve-1920.png) | |
| Sau, chủ: ngay sau khi duyệt | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-after-approve-1920.png) | |
| Sau, chủ: phiếu "Vừa gửi" | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-just-sent-1920.png) | |
| Sau, chủ: ngay sau khi từ chối | [ảnh](../evidence/screens/layout-after/stock_adjustments-owner-after-reject-1920.png) | |
| Trước, kho | [ảnh](../evidence/screens/layout-before/stock_adjustments-kho-1920.png) | — |
| Sau, kho | [ảnh](../evidence/screens/layout-after/stock_adjustments-kho-1920.png) | |
| Sau, cửa sổ 1000×720 | [thẻ](../evidence/screens/layout-after/stock_adjustments-owner-1000x720.png) | [phiếu mở đè](../evidence/screens/layout-after/stock_adjustments-owner-1000x720-case.png) |

## Khang cần xem

1. Hai thanh Sổ / Đếm có trả lời ngay "lệch bao nhiêu so với lô" không?
2. Phần quyết định nằm ở panel cạnh thẻ, không nằm trên thẻ như bản rà dự kiến (D48). Khang giữ như vậy, hay muốn nút Duyệt / Từ chối ngay trên thẻ dù thẻ cao hơn?
3. Phiếu đã quyết định không có thanh, vì tồn của lô đã đổi từ lúc đó. Khang có muốn thấy sổ lúc quyết định không? Muốn vậy thì máy chủ phải lưu thêm số đó (đổi API/DB, cần Khang duyệt).

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): Đạt, giữ phần duyệt ở panel cạnh thẻ (D48). Phiếu đã quyết định vẫn không có thanh; không đổi API hay DB để lưu sổ lúc quyết định. Không sửa code.
