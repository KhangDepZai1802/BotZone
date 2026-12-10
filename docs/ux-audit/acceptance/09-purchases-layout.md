# 09 · Nhập hàng · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Hai quyết định Claude tự chọn là [D46 và D47](../decisions.md). Hành vi của module ở [09-purchases.md](09-purchases.md) giữ nguyên; bản đó vẫn chờ Khang nghiệm thu.

## Vì sao làm lại

Trang cũ dùng khung chung: ba ô số, bảng phiếu bên trái, panel phiếu bên phải. Câu hỏi chính ở Nhập hàng là **phiếu nào còn thiếu hàng, thiếu dòng nào, bao nhiêu**.

- Bảng chỉ ghi tổng "2/4" của cả phiếu. Muốn biết dòng nào thiếu phải chọn từng phiếu.
- Không thấy ngay phiếu nào gần đủ, phiếu nào chưa nhận gì.

## Hình thức mới: thẻ tiến độ nhận hàng

```text
Nhập hàng                          [Tạo phiếu nhập] [Tìm mã phiếu, sản phẩm, SKU, số máy] [Làm mới]
 Chờ duyệt 4 · Chờ nhận hàng ● 36 · Đã nhận đủ 51
┌ Chờ nhận hàng [6 phiếu · còn 42 sản phẩm] ─────────────────┐ ┌ phiếu ─────────────────┐
│ ┌ PO-261207144200-35228A90 [Nhận dở]             1 ngày ┐ │ │ PO-…35228A90 [Nhận dở] │
│ │ Nhà cung cấp mô phỏng BotZone       từ lần nhận cuối │ │ │ Đặt · Đã nhận · Còn    │
│ │ iPhone 17e           đặt 5  ██████████████   Đủ      │ │ │ Hàng trong phiếu       │
│ │ 20W USB-C Adapter    đặt 10 ███████████░░░  8/10 · còn 2│ │ │ Diễn biến              │
│ └─────────────────────────────────────────────────────┘ │ │ [Nhận tiếp · còn 2]    │
│ ┌ PO-…33BF2979                                   1 ngày ┐ │ └────────────────────────┘
│ │ iPhone 17 Pro Max    đặt 5  ░░░░░░░░░░░░░░  0/5 · còn 5 │ │
```

- **Hàng nhóm** thay ba ô số.
  - Mỗi nhóm ghi số phiếu.
  - Chấm nhỏ đánh dấu nhóm có việc của người đang dùng: Chờ duyệt với chủ, Chờ nhận hàng với kho khi còn phiếu nhận được.
  - Hàng này trải hết chiều ngang.
- **Mỗi phiếu một thẻ**:
  - Dòng đầu: mã phiếu, nhãn trạng thái khi nhãn có ích, và số ngày chờ ở bên phải. Nhãn là "Nhận dở" hay "Đủ hàng, chưa đóng" ở Chờ nhận hàng (phiếu chưa nhận gì không có nhãn, theo D50); "Nhà cung cấp ngừng" ở Chờ duyệt; "Đã hủy" ở Đã nhận đủ.
  - Dòng hai: nhà cung cấp; bên phải là người lập (Chờ duyệt), "từ lúc duyệt / từ lần nhận cuối" (Chờ nhận hàng) hoặc số lần nhận (Đã nhận đủ). Ở Chờ duyệt, chủ thấy thêm tổng giá nhập ở đầu dòng: "Tổng 62.500.000 ₫ · …".
  - Sau đó tới ba dòng hàng đầu; máy theo số máy đứng trước, như phiếu nhận. Phiếu nhiều dòng hơn ghi "+ N dòng khác · còn M sản phẩm".
- **Mỗi dòng hàng** ghi tên, số đặt và chữ ở cuối dòng. Chữ cuối dòng tùy nhóm:
  - **Chờ nhận hàng:** thêm một thanh từ 0 tới số đặt, tô xanh tới số đã nhận. Cuối dòng ghi "8/10 · còn 2" màu hổ phách, hoặc "Đủ" màu xanh lục.
  - **Chờ duyệt:** chủ thấy thành tiền của dòng; kho không thấy giá.
  - **Đã nhận đủ:** ghi "Đủ".
  - Chỉ nhóm Chờ nhận hàng có thanh. Ở hai nhóm kia, thanh sẽ trống hoặc đầy hết, nên không thêm thông tin.
- **Panel bên phải** giữ nguyên: ba số, bảng dòng hàng, bước, diễn biến và các nút Duyệt phiếu, Nhận hàng / Nhận tiếp, Xem lô trong Kho.
- **Ô tìm** lên hàng tiêu đề, vẫn chỉ tìm trong nhóm đang mở.
- **Thứ tự** như bảng cũ:
  - Chờ duyệt và Chờ nhận hàng xếp chờ lâu nhất ở trên.
  - Phiếu đủ hàng mà chưa đóng xuống cuối.
  - Đã nhận đủ xếp mới nhất ở trên.
  - Sau khi duyệt hoặc nhận đủ, thẻ kế được chọn.
- **Bàn phím:** ↑ ↓ Home End PageUp PageDown chọn thẻ, Enter đưa tới nút làm việc. Trình đọc màn hình đọc cả thẻ: mã, trạng thái, từng dòng hàng.

Theo ý Khang "không quá loạn, thông tin vừa đủ": thẻ chỉ có ba dòng hàng đầu và một thanh mỗi dòng ở nhóm cần nhận; mọi chi tiết khác nằm ở panel.

## Bố cục theo kích thước cửa sổ

| Cỡ | Thẻ | Phiếu |
|---|---|---|
| 1920×1080, 125% | Thẻ rộng, tên hàng đủ chữ, thanh dài | Panel 560 điểm bên phải, dưới hàng nhóm |
| 1366×768, 125% | Thẻ hẹp hơn: tên hàng dài được rút, mã, nhãn, số và chữ cuối dòng vẫn đủ | Panel 410 điểm bên phải; cột Thành tiền nhường chỗ như trước |
| Cửa sổ 1000×720 | Thẻ chiếm cả trang; ô tìm ghi "Tìm" | Enter hoặc bấm thẻ thì phiếu mở đè lên thẻ; "← Phiếu nhập" quay về đúng thẻ |

## Giữ nguyên

- Mọi hành vi ở [09-purchases.md](09-purchases.md):
  - chủ duyệt, kho nhận một lần hay nhiều lần, quét số máy;
  - mỗi lần nhận tạo lô; nút Xem lô trong Kho;
  - phiếu đủ hàng mà chưa đóng được báo riêng;
  - API bản cũ thì trang không hiện phiếu và nói lý do;
  - biểu mẫu tạo phiếu và nhận hàng không đổi.
- Nhân viên đơn và nhân viên nội dung không có trang, không đọc được. Kho không thấy giá nhập.
- Đường mở từ Tổng quan và Công việc kho (`FocusAsync`) mở đúng phiếu.
- Tên control giữ nguyên: `purchaseQueues` (nay là hàng nhóm), `purchaseOrders` (nay là thẻ), `purchaseSearch`, `purchaseEmpty`, `purchasePreview`, `purchaseLines`, `purchaseFigures`, `purchaseHistory`, `purchaseState`, `approvePurchase`, `receivePurchase`, `showPurchaseLot`, `createPurchase`. Mới: `purchaseList`, `purchaseSearchHost`.
- Không đổi API, quyền, database hay dependency.

Thành phần mới `PurchaseBoard.cs` gồm thẻ tiến độ và màu "đã nhận". Không thành phần dùng chung nào đổi.

**Sửa kèm ở 14 và 04.** Khi trang mở thẳng ở cửa sổ 1000×720, gợi ý ô tìm tính theo bề rộng lúc đầu của ô, rồi không tính lại. Vì vậy Hoàn tiền hiện "Tìm mã đơ…" bị cắt. Thanh toán không bị, vì trang xếp lại thêm một lần. Nay cả ba trang tính lại gợi ý mỗi lần xếp trang. Có thêm kiểm tra riêng (xem dưới).

## Kiểm tra

Bản kiểm: DLL Release `A2B749EA74AF729B`. Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--purchases` 58/58.** Mọi kiểm tra cũ giữ nguyên:

- mỗi phiếu ở đúng nhóm và đúng nút theo số liệu máy chủ;
- dòng hàng và số còn của panel;
- phiếu đủ mà chưa đóng được báo và xếp cuối;
- kho không thấy giá;
- đọc không gửi lệnh;
- biểu mẫu nhận và tạo phiếu;
- tìm số máy trùng;
- API bản cũ.

Chỗ đổi: hàng nhóm thay ô số; duyệt thẻ thay duyệt dòng bảng; nhãn "Đủ hàng, chưa đóng" nằm trên thẻ thay cột Chờ từ. Hai kiểm tra "cột vừa ở 1366" của bảng cũ được thay bằng kiểm tra thẻ ở màn nhỏ.

Kiểm tra mới, đều so với số liệu API:

| Kiểm tra | So với |
|---|---|
| `purchase-{vai trò}-queue-counts-match-server` (thêm chấm) | Số trên từng nhóm; chấm chỉ ở Chờ duyệt với chủ, ở Chờ nhận hàng với kho khi còn phiếu nhận được. |
| `purchase-{vai trò}-cards-match-server` | Từng thẻ ở cả ba nhóm: mã, nhãn, dòng hai (tổng giá nhập chỉ với chủ), ba dòng hàng đầu đúng thứ tự máy trước, số đặt, số đã nhận, có thanh hay không, chữ cuối dòng, dòng "+ N dòng khác · còn M". |
| `purchase-{vai trò}-bars-match-server` | Mỗi thanh ở Chờ nhận hàng dài bằng đã nhận / đặt của dòng (lệch tối đa 1 px; ít nhất 3 px khi đã nhận). |
| `purchase-{vai trò}-cards-fit-small-screens` | Ở 1366×768 và 1000×720, mọi thẻ của cả ba nhóm: mã, nhãn, số ngày, dòng hai, số đặt và chữ cuối dòng đủ chữ; tên hàng còn ít nhất 72 điểm; thanh ít nhất 48 điểm; hàng nhóm và gợi ý ô tìm không bị cắt. |
| `purchase-stacked-back-returns` | Ở 1000×720, "← Phiếu nhập" về đúng thẻ vừa mở. Kiểm tra cũ `purchase-stacked-list-then-detail` nay bấm thẻ thứ hai và đòi gợi ý ô tìm vừa ô. |
| `purchases-` / `refunds-` / `payments-compact-start-hint-fits` | Trang mở thẳng ở cửa sổ 1000×720, trong phiên riêng: gợi ý ô tìm vừa ô trước và sau khi mở hồ sơ. |

**Lỗi giả.** Sáu lượt:

1. Cài cùng lúc chín lỗi:
   - dòng hàng xếp theo tên thay vì máy trước;
   - chấm Chờ nhận hàng cho cả chủ;
   - ngưỡng nhãn "Chưa nhận" thành ≤ 1;
   - bỏ chữ "Tổng";
   - bỏ chữ "← Phiếu nhập";
   - bấm thẻ ở cửa sổ hẹp không mở phiếu;
   - thanh tô theo số còn thay vì số đã nhận;
   - cột chữ cuối dòng hẹp đi một phần ba;
   - thẻ chỉ hiện hai dòng.

   Kết quả 46/55; bảy lỗi bị bắt ngay.
2. Chỉ hai lỗi còn lại. Lỗi hai dòng bị bắt (53/55). Lỗi ngưỡng ≤ 1 lọt, vì dữ liệu thử không có phiếu đang chờ nhận nào đã nhận đúng 1 sản phẩm.
3. Đảo hẳn nhãn Chưa nhận / Nhận dở: bị bắt (53/55).
4. Bỏ lệnh tính lại gợi ý ô tìm ở Nhập hàng: lọt, vì kiểm tra cũ chỉ thu nhỏ cửa sổ đang mở. Claude thêm kiểm tra mở thẳng ở 1000×720; chạy lại thì bị bắt (55/56).
5. Bỏ lệnh đó ở Hoàn tiền: bị bắt.
6. Lượt 5 cho thấy đóng cửa sổ phụ làm đăng xuất phiên dùng chung. Claude sửa kiểm tra mới cho đăng nhập phiên riêng.

Sau mỗi lượt, khôi phục và build lại; mã DLL trùng bản kiểm.

**Bộ đầy đủ và các mode khác.** Bộ đầy đủ đạt 343/343. Các mode khác:

| Mode | Kết quả |
|---|---|
| trade-ins | 61/61 |
| care | 56/56 |
| lot-selection | 39/39 khi chạy riêng (37/39 khi chạy nối: hai kiểm tra bấm tiêu đề cột ở danh mục, có từ trước) |
| returns | 49/49 |
| refunds | 31/31 |
| payments | 23/23 |
| stock-counts | 29/29 |
| order-queue | 68/68 |
| overview-dialogs | 31/31 |
| products | 73/73 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

**Trên giao diện thật** (bản sao, qua công cụ chụp): chủ bấm "Duyệt phiếu · 1 sản phẩm" trên PO-261113084410-0FBE5CD5 (AirPods Pro, 10.000 ₫).

- DB: phiếu sang `approved`, có người duyệt.
- Hàng nhóm đổi thành Chờ duyệt 3, Chờ nhận hàng 37.
- Thẻ kế (…C09759A6) được chọn. Dòng trạng thái báo "Đã duyệt … Phiếu chuyển sang Chờ nhận hàng của kho."

**Màu.** Phần đã nhận dùng màu xanh `#2E78B0`, cùng màu "đã hoàn" của Hoàn tiền (D43): cùng nghĩa "phần đã xong". Rãnh là màu đường kẻ `#E3E3E5` như thước của 15 và 16. Theo bộ kiểm của skill dataviz, màu xanh đạt độ sáng, độ đậm và tương phản. Tương phản là 4,74:1 trên nền trắng, 4,07:1 trên nền thẻ đang chọn, 3,7:1 so với rãnh. Thanh không phải nơi duy nhất mang số liệu: chữ "8/10 · còn 2" luôn ghi cạnh thanh.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/purchases-owner-1920.png) | [ảnh](../evidence/screens/layout-before/purchases-owner-1366.png) |
| Sau, chủ: Chờ duyệt | [ảnh](../evidence/screens/layout-after/purchases-owner-1920.png) | |
| Sau, chủ: Chờ nhận hàng | [ảnh](../evidence/screens/layout-after/purchases-owner-receive-1920.png) | [ảnh](../evidence/screens/layout-after/purchases-owner-1366.png) |
| Sau, chủ: ngay sau khi duyệt | [ảnh](../evidence/screens/layout-after/purchases-owner-after-approve-1920.png) | |
| Trước, kho | [ảnh](../evidence/screens/layout-before/purchases-kho-1920.png) | — |
| Sau, kho | [ảnh](../evidence/screens/layout-after/purchases-kho-1920.png) | [ảnh](../evidence/screens/layout-after/purchases-kho-1366.png) |
| Sau, kho: phiếu nhận dở (tìm "2612071") | [ảnh](../evidence/screens/layout-after/purchases-kho-part-received-1920.png) | |
| Sau, kho: cuối nhóm, phiếu đủ mà chưa đóng | [ảnh](../evidence/screens/layout-after/purchases-kho-unclosed-1920.png) | |
| Sau, cửa sổ 1000×720 | [thẻ](../evidence/screens/layout-after/purchases-kho-1000x720.png) | [phiếu mở đè](../evidence/screens/layout-after/purchases-kho-1000x720-case.png) |

## Khang cần xem

1. Thẻ có trả lời ngay "phiếu nào còn thiếu, thiếu dòng nào, bao nhiêu" không?
2. Thẻ hiện ba dòng hàng đầu. Khang muốn nhiều hơn, hay ít hơn để thấy nhiều phiếu một lúc?
3. Nhãn "Chưa nhận" hiện trên mọi phiếu chưa nhận. Hầu hết phiếu thử đều chưa nhận nên nhãn lặp nhiều. Giữ, hay chỉ ghi nhãn cho phiếu nhận dở và phiếu đủ mà chưa đóng?

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): "Đạt, bỏ nhãn lặp". Giữ ba dòng hàng trên thẻ.

Đã sửa: thẻ phiếu chờ nhận mà chưa nhận gì không còn nhãn "Chưa nhận". Thanh trống, "0/N · còn N" và góc thẻ "từ lúc duyệt" đã cho biết điều đó. Nhãn chỉ còn ở phiếu nhận dở ("Nhận dở") và phiếu đủ mà chưa đóng ("Đủ hàng, chưa đóng"). File: `PurchasesView.cs` (hàm `Card`) và kiểm tra `purchase-{vai trò}-cards-match-server` trong `PurchaseChecks.cs`, nay đòi nhãn rỗng cho phiếu chưa nhận.

Kiểm lại trên DLL Release `E32C01A7B05EA279`, API thử 18572, bản sao `botzone_baseline_test_claude_ux`:

- `--purchases` 58/58. Dữ liệu thử có 35 phiếu đã duyệt chưa nhận gì và 3 phiếu nhận dở, nên kiểm tra thẻ đã so cả hai trường hợp với máy chủ, cho chủ và kho.
- Bộ đầy đủ 343/343.
- Smoke: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13, đều đạt.

Ảnh chụp lại sau khi sửa: [kho 1920](../evidence/screens/layout-after/purchases-kho-1920.png), [kho 1366](../evidence/screens/layout-after/purchases-kho-1366.png), [chủ Chờ nhận hàng 1920](../evidence/screens/layout-after/purchases-owner-receive-1920.png), [chủ Chờ nhận hàng 1366](../evidence/screens/layout-after/purchases-owner-1366.png), [kho phiếu nhận dở](../evidence/screens/layout-after/purchases-kho-part-received-1920.png), [kho cuối nhóm](../evidence/screens/layout-after/purchases-kho-unclosed-1920.png), [kho 1000×720](../evidence/screens/layout-after/purchases-kho-1000x720.png). Ảnh Chờ duyệt, ngay sau khi duyệt và phiếu mở đè ở 1000×720 không có thẻ chờ nhận nên giữ nguyên.
