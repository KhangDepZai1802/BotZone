# 15 · Thu cũ & số dư · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Các quyết định Claude tự chọn: [D39–D41](../decisions.md). Hành vi của module đã nghiệm thu ở [15-trade-in.md](15-trade-in.md) giữ nguyên.

## Vì sao làm lại

Trang cũ dùng khung chung: sáu ô số, danh sách hồ sơ bên trái, panel hồ sơ bên phải. Nhưng việc chính ở Thu cũ là **so sánh**:

- kho kiểm thấy gì khác lời khách khai;
- giá báo cách giá trần bao xa.

Cả hai bị ép xuống đáy panel hẹp bên phải, phải cuộn mới thấy. Ở 1920, bảng khách khai · kho kiểm chỉ hiện một dòng. Giá trần là một con số trong ô, không đặt cạnh giá báo.

## Hình thức mới: bàn thu cũ

```text
Thu cũ & số dư                                          [Tìm khách, máy, số máy] [Làm mới]
 Nhận máy 2 · Kiểm định 1 · Báo giá ● 5 · Khách chọn 4 · Hoàn tất 0 · Đã xong 5
┌Nguyễn Minh Anh  1 ngày┐┌Nguyễn Minh Anh 1 ngày┐┌…   ›     ┌ Báo giá v3 · Giá trần · Hạn ┐
│iPhone 13 · Tại cửa hàng││iPhone 14 · Gửi từ xa ││          │ Ảnh kho chụp (3)            │
│[Chờ báo giá]          ││[Chờ báo giá]         ││          │ Diễn biến                   │
└───────────────────────┘└──────────────────────┘└          │                             │
┌ Nguyễn Minh Anh                      [Chờ chủ duyệt giá] ┐ │                             │
│ Gửi từ xa · vận đơn … · hồ sơ F04A1477 · khách gửi …      │ │                             │
│ ┌ iPhone 15 · P15-DEMO                          [Loại A] ┐│ │ Báo giá v3 vượt giá trần,   │
│ │ Báo giá v3 9.400.000 ₫          Giá trần 9.000.000 ₫   ││ │ chờ chủ cửa hàng duyệt.     │
│ │ ▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬▬┃▬▬──                         ││ │ [Báo giá lại] [Mở hồ sơ khách]│
│ │ Vượt trần 400.000 ₫ · chờ chủ duyệt                    ││ └─────────────────────────────┘
│ │          Khách khai     Kho kiểm                       ││
│ │ Pin      79%            ≠ 86%                          ││
│ └────────────────────────────────────────────────────────┘│
```

- **Hàng bước** thay dãy sáu ô số. Mỗi bước ghi số hồ sơ. Một chấm nhỏ đánh dấu bước có việc của người đăng nhập. Hàng này trải hết chiều ngang, vì nó dẫn cả bàn lẫn panel hồ sơ.
- **Dải hồ sơ mỏng** thay danh sách. Mỗi hồ sơ một thẻ, ghi bốn thứ:
  - tên khách; kho không thấy tên khách nên thẻ ghi tên máy;
  - máy và cách nhận;
  - bước hiện tại, cùng nhãn như trang cũ;
  - số ngày chờ.

  Việc của bạn và hồ sơ chờ lâu nhất đứng đầu; ở Đã xong, hồ sơ mới xong đứng đầu. Khi không đủ chỗ, dải cuộn ngang và có mũi tên ở hai đầu.
- **Bàn** ở giữa hiện hồ sơ đang chọn, **mỗi máy một tờ**. Mỗi tờ có:
  - tên máy, số máy, loại kho phân;
  - thước giá (D40), chỉ cho chủ và nhân viên đơn, sau khi máy đã kiểm định;
  - bảng **khách khai · kho kiểm**, chỗ lệch có dấu ≠;
  - ghi chú của khách và của kho.

  Bấm một tờ thì ảnh kho chụp của máy đó hiện ở panel bên phải.
- **Thước giá** (D40):
  - **Thang:** từ 0 tới số lớn nhất của hồ sơ cộng thêm 10%. Các máy trong hồ sơ dùng chung thang nên so được với nhau.
  - **Hình:** phần tô dài tới giá báo; vạch đen đứng tại giá trần; phần vượt trần màu hổ phách.
  - **Chữ:** dưới thước luôn có câu, ví dụ "Trong giá trần · thấp hơn 500.000 ₫" hay "Vượt trần 400.000 ₫ · chờ chủ duyệt", nên không phải nhìn màu mới hiểu.
- **Panel bên phải** giữ ba số của cả hồ sơ, ảnh, diễn biến và nút làm việc như trước. Thanh bước trong hồ sơ cũ được bỏ, vì hàng bước và nhãn trên thẻ đã cho biết hồ sơ đang ở đâu.
- **Ô tìm** nằm ở hàng tiêu đề và tìm trên mọi bước (trước đây chỉ tìm trong bước đang mở). Xoá từ khóa thì về bước đang mở.
- **Trang mở** trên bước đầu tiên có việc của bạn, như trước, và chọn sẵn hồ sơ đầu dải.
- **Phím:** ← → chọn trên dải, Enter mở hồ sơ, Tab sang từng tờ máy, Ctrl+F tìm, F5 làm mới.
- **Sau một bước** (D41): hồ sơ còn ở bước đó thì giữ nguyên lựa chọn; hồ sơ sang bước khác thì chọn hồ sơ kế trên dải, như danh sách cũ.

Theo ý Khang "không quá loạn, thông tin vừa đủ": thẻ có bốn thứ, tờ máy có ba phần (giá, so sánh, ghi chú). Số liệu cả hồ sơ và diễn biến nằm ở panel.

## Bố cục theo kích thước cửa sổ

| Cỡ | Bàn | Hồ sơ |
|---|---|---|
| 1920×1080, 125% | Hàng bước đủ chữ; dải hiện ba thẻ rưỡi; thước giá và cả bảng so sánh trong tầm nhìn | Panel 490 điểm bên phải, dưới hàng bước (như cũ) |
| 1366×768, 125% | Hàng bước đủ chữ; dải hai thẻ rưỡi; tờ máy hiện thước giá ngay, bảng so sánh cuộn | Panel 420 điểm bên phải (như cũ). Ô số kiện ghi "Đang về" thay "Đang vận chuyển" để không bị cắt |
| Cửa sổ 1000×720 | Hàng bước chữ ngắn khi cần; bàn chiếm cả trang. Tên và nhãn bước (đã có trên thẻ ngay trên) nhường chỗ cho dòng nhận diện và nút ghi đúng việc kế, ví dụ "Lập báo giá ›"; thước giá vẫn trong tầm nhìn | Bấm nút hoặc Enter thì hồ sơ mở đè lên bàn; "← Bàn thu cũ" quay về đúng hồ sơ |

Không chữ nào trên thẻ, hàng bước hay thước bị cắt. Thẻ của kho với hồ sơ nhiều máy rút tên thành "iPhone 13 + 1 máy" khi không vừa.

## Giữ nguyên

- Mọi bước đã nghiệm thu, đúng như máy chủ cho phép từng vai trò:
  - kho: nhận máy, kiểm định có ảnh, trả máy;
  - nhân viên đơn: báo giá, cấp số dư, cập nhật kiện gửi trả;
  - chủ: duyệt giá vượt trần, báo giá, cấp số dư, đóng ngoại lệ.
- Phiếu kiểm định và phiếu báo giá, ghi chú bắt buộc và ghi chú nhanh, sự cố vận đơn.
- Câu báo khi phiên khác vừa đổi hồ sơ, câu báo khi mất phản hồi.
- Nhận ra API cũ chưa có D19.
- Kho không thấy tiền hay tên khách. Đường mở từ nơi khác (`FocusAsync`) mở đúng hồ sơ trên dải.
- Tên các control cũ còn dùng được giữ nguyên: `tradeAct`, `tradeNote`, `tradePhotos`, `tradeHistory`, `tradeFigures`, `tradeEmpty`, `tradePreview`, `tradeCases`, `tradeQueues`.
- Không đổi API, quyền, database hay dependency.

Thành phần mới `TradeDesk.cs` gồm dải hồ sơ, tờ máy và thước giá. Chúng dùng màu, chữ, nhãn và kiểu chọn của `WorkspaceKit`, `CaseBoard` và kệ máy của 16. `SegmentTabs` có thêm chấm "việc của bạn" và tên đọc to riêng; mặc định tắt nên các trang khác không đổi. Màu duy nhất thêm vào là `DeskPaint.OverCap`.

## Kiểm tra

Bản kiểm: DLL Release `3732501A800E9558`. Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--trade-ins` 61/61.** Mọi kiểm tra cũ về các bước, nút bị chặn, ảnh, ghi chú, xung đột và quyền từng vai trò giữ nguyên. Chỉ đổi chỗ tìm control: dải hồ sơ thay danh sách, hàng bước thay ô số. Mỗi vai trò có thêm các kiểm tra sau, đều so với số liệu API:

| Kiểm tra | So với |
|---|---|
| `trade-{vai trò}-opens-on-work` | Trang mở trên bước đầu tiên có việc của người đăng nhập, thẻ đang chọn là thẻ đầu dải. |
| `trade-{vai trò}-queue-counts-match-server` | Số trên từng bước và chấm "việc của bạn". |
| `trade-{vai trò}-strip-matches-server` | Thứ tự thẻ, tên (kho: tên máy), nhãn bước, số ngày chờ, dòng máy và cách nhận; kho không thấy tên khách, kể cả trong tên đọc to. |
| `trade-{vai trò}-devices-listed` | Mỗi máy của hồ sơ một tờ, đúng thứ tự. |
| `trade-{vai trò}-sheets-compare-match-server` | Bảng khách khai · kho kiểm, dấu ≠ ở chỗ lệch (ví dụ pin). |
| `trade-{vai trò}-prices-match-server` | Thước chỉ hiện khi được thấy tiền và máy đã kiểm định; giá báo, giá trần, thang; vị trí vạch lệch tối đa 2 px; câu dưới thước. |
| `trade-{vai trò}-desk-fits-small-screens` | Ở 1366×768 và 1000×720: tiêu đề đủ chữ, hàng bước không bị cắt, không thẻ hay thước nào bị cắt chữ, tờ máy nằm trong bàn, thước của tờ đầu trong tầm nhìn. |
| `trade-{vai trò}-compact-opens-and-returns` | Ở 1000×720, Enter mở hồ sơ đè lên bàn, "← Bàn thu cũ" về đúng hồ sơ. |

**Lỗi giả.** Ba lượt:

- Lượt một cài cùng lúc bảy lỗi: xếp thẻ ngược; đảo chấm "việc của bạn"; tờ máy ngược thứ tự; đổi hai cột so sánh của pin; hiện thước cho người không được thấy tiền; thẻ hẹp 150 điểm; hàng bước không rút chữ. Kết quả 45/61, cả bảy lỗi bị bắt.
- Lượt hai: bỏ khoảng 10% trên thang. Bị bắt.
- Lượt ba: sai câu "Vượt trần". Bị bắt.

Sau khi khôi phục và build lại, mã DLL trùng bản kiểm lúc đó (`7253BC84`). Bản kiểm cuối `3732501A` chỉ thêm hai sửa sau đó (độ rộng panel về 490/420 và "Đang về") và chạy lại toàn bộ.

**Bộ đầy đủ và các mode khác.**

| Mode | Kết quả |
|---|---|
| purchases | 50/50 |
| care | 56/56 |
| returns | 49/49 |
| refunds | 21/21 |
| payments | 17/17 |
| stock-counts | 29/29 |
| order-queue | 68/68 |
| lot-selection | 39/39 |
| overview-dialogs | 31/31 |
| products | 73/73 |
| Bộ đầy đủ | 343/343 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

Một số lượt phải chạy lại hoặc chạy trên bản sau, không mode nào bị nới:

- **Bộ đầy đủ, overview-dialogs, products:** trên bản `3732501A`, ba mode này dừng vì cửa sổ thử không được nằm trên cùng: Khang đang dùng máy, và Claude không chen vào. Cả ba chạy lại đạt trên bản kế `CC0DE413`. Bản này chỉ thêm module 14 Hoàn tiền; Thu cũ không đổi dòng nào. Trên bản đó, `--trade-ins` vẫn đạt 61/61, và đó cũng là bản được publish.
- **lot-selection:** khi chạy nối sau các mode khác thì trượt hai kiểm tra bấm tiêu đề cột ở danh mục (có từ trước, đã ghi ở 06); chạy riêng thì đạt 39/39.

**Trên giao diện thật** (bản sao, qua công cụ chụp):

- Kho: "Nhận 1 máy" trên hồ sơ 8C42EB5B. DB ghi `received`. Dải chọn hồ sơ kế EF7F9A03; số trên bước đổi thành Nhận máy 1, Kiểm định 2.
- Nhân viên đơn: "Lập báo giá" → "Theo giá trần" → "Gửi báo giá 4.500.000 ₫" trên hồ sơ E466283A. DB ghi báo giá v1 4.500.000. Hồ sơ sang Khách chọn, dải chọn hồ sơ kế 5327D1FE.
- Lỗi thật được sửa nhờ lượt chụp: ở 1366 ô số kiện ghi "Đang vận chu…" (có từ trước); giờ ghi "Đang về" hoặc "Đang gửi".

**Màu.** Phần vượt trần dùng một màu mới `#A66A00` (hổ phách). Đã chạy bộ kiểm của skill dataviz cùng màu thước `#963A5E` của 16: đạt mọi ngưỡng, cách nhau ΔE 17,4. Tương phản 4,48:1 trên nền trắng, 3,50:1 trên đường ray. Phần vượt trần luôn đi kèm vạch đen ở giá trần và câu "Vượt trần … ₫", nên không phụ thuộc vào việc phân biệt màu.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/trade_ins-owner-1920.png) | [ảnh](../evidence/screens/layout-before/trade_ins-owner-1366.png) |
| Sau, chủ | [ảnh](../evidence/screens/layout-after/trade_ins-owner-1920.png) | [ảnh](../evidence/screens/layout-after/trade_ins-owner-1366.png) |
| Sau, chủ: bước Khách chọn | [ảnh](../evidence/screens/layout-after/trade_ins-owner-customer-1920.png) | |
| Trước, kho | [ảnh](../evidence/screens/layout-before/trade_ins-kho-1920.png) | — |
| Sau, kho | [ảnh](../evidence/screens/layout-after/trade_ins-kho-1920.png) | [ảnh](../evidence/screens/layout-after/trade_ins-kho-1366.png) |
| Trước, nhân viên đơn | [ảnh](../evidence/screens/layout-before/trade_ins-nv-1920.png) | — |
| Sau, nhân viên đơn | [ảnh](../evidence/screens/layout-after/trade_ins-nv-1920.png) | [ảnh](../evidence/screens/layout-after/trade_ins-nv-1366.png) |
| Sau, nhân viên đơn: giá vượt trần | [ảnh](../evidence/screens/layout-after/trade_ins-nv-overcap-1920.png) | |
| Sau, cửa sổ 1000×720 | [bàn](../evidence/screens/layout-after/trade_ins-nv-1000x720.png) | [hồ sơ mở đè](../evidence/screens/layout-after/trade_ins-nv-1000x720-case.png) |

## Khang cần xem

1. Bàn có trả lời ngay "máy khác lời khách ở đâu, giá báo cách giá trần bao xa" không?
2. Thước tính từ 0, nên khi giá báo sát giá trần (thường thấy) thì phần vượt trần chỉ là một đoạn ngắn; con số nằm trong câu dưới thước. Khang có muốn thước chỉ phóng to quanh giá trần không? Cách đó làm phần chênh to hơn nhưng khó so giữa các máy.
3. Ô tìm giờ tìm trên mọi bước. Như vậy có tiện hơn tìm trong bước đang mở không?

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): Đạt, giữ thước tính từ 0 để so được giữa các máy; phần vượt trần đọc ở câu dưới thước. Ô tìm vẫn tìm trên mọi bước. Không sửa code.
