# Rà bố cục chín module đã sửa · 09/12/2026

Theo [D25](decisions.md): Claude rà chín module đang dùng chung một bố cục, nêu module nào cần bố cục riêng và làm luôn, không chờ duyệt danh sách hay bố cục. Mỗi module làm lại có biên bản riêng và Khang nghiệm thu riêng.

## Cách rà

- Mở bản admin đang phát hành (DLL `AF8336D9`) trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.
- Chụp cả chín màn ở 1920×1080 và 1366×768, DPI 125%, cho chủ cửa hàng; chụp thêm theo vai trò chính của từng màn: kho, nhân viên đơn, nội dung. [Ảnh trước](evidence/screens/layout-before/) · [Chín màn của chủ cạnh nhau](evidence/screens/layout-before/_all-owner-1920.png)
- Với mỗi module, trả lời bốn câu: ai dùng chính, việc hằng ngày của họ, họ cần thấy gì đầu tiên, màn này trả lời câu hỏi nào. Rồi xét bố cục chung có phục vụ đúng câu hỏi đó không.
- Thước đo là tab Theo sản phẩm của 17 ([biên bản](acceptance/17-product-stats.md)): hình thức chính chọn theo việc, bảng và hình liên kết, control tự vẽ, số nào cũng ghi bằng chữ.

## Bố cục chung hiện tại

Cả chín màn đều là:

```text
Tiêu đề                                                    [nút]
[ ô số ][ ô số ][ ô số ][ ô số ][ ô số ]   ← vừa là số, vừa là tab lọc
┌ Hàng đợi của một ô ───────────┐ ┌ Hồ sơ đang chọn ─────┐
│ bảng 4 cột                    │ │ các bước, diễn biến  │
│                               │ │ nút quyết định       │
└───────────────────────────────┘ └──────────────────────┘
```

Bố cục này đến từ 07 vòng 2 và wireframe duy nhất trong gói skill. Claude dùng lại cho các module sau mà không hỏi. Nó hợp với việc "xử lý từng hồ sơ trong một hàng đợi", nhưng che mất câu hỏi chính của nhiều module: quy trình đang kẹt ở đâu, còn nợ khách bao nhiêu, mẫu nào còn thiếu gì để mở bán. Phần nhất quán Khang yêu cầu (component, màu, chữ, trạng thái, cách báo lỗi trong `WorkspaceKit.cs`) vẫn giữ.

## Kết quả rà

Mức lệch: bố cục chung che câu hỏi chính của việc nhiều hay ít (cao, vừa, thấp). Thứ tự làm theo mức lệch, rồi theo số vai trò dùng màn hằng ngày.

| Thứ tự | Module | Ai dùng chính · việc hằng ngày | Câu hỏi màn phải trả lời | Bố cục chung có hợp? | Kết luận · hình thức chính mới |
|---|---|---|---|---|---|
| 1 | **13 Trả hàng** | Ba vai trò nối nhau: nhân viên đơn tiếp nhận và gửi trả, kho kiểm, chủ quyết định. | Hồ sơ đang nằm ở bước nào, ai phải làm tiếp, chờ bao lâu; sau quyết định đi nhánh nào. | **Lệch cao.** Ô số là tab nên mỗi lần chỉ thấy một bước. Phải chọn từng hồ sơ mới thấy nó đang ở đâu trong quy trình. Nhánh sau quyết định (chứng từ rồi hoàn tiền, hay từ chối rồi gửi trả) không hiện ở đâu. | **Làm lại.** Bảng chuyền theo bước: mỗi cột một bước, ghi ai làm; hồ sơ là thẻ trong cột; cột cuối rẽ hai nhánh. |
| 2 | **06 Sản phẩm & nội dung** | Nhân viên nội dung soạn tiếng Việt, tiếng Anh; chủ đặt giá, mở bán. | Mẫu nào còn thiếu gì để mở bán: nội dung VI, EN, phiên bản, giá, tồn. | **Lệch cao.** Đây là danh mục, không phải hàng đợi: hàng đợi "Chờ mở bán" có 1 dòng, nửa màn trống. Trình soạn nằm trong khung hẹp bên phải, không đặt được hai ngôn ngữ cạnh nhau. | **Làm lại.** Bảng độ sẵn sàng (mẫu × các điều kiện mở bán) và trang soạn hai cột VI · EN. |
| 3 | **16 BotZone Care** | Kho kiểm và sửa máy; chủ duyệt đổi máy; nhân viên đơn nhận và trả máy. | Máy nào của khách đang nằm ở cửa hàng, ai đang giữ, đã bao lâu. | **Lệch cao.** Việc xoay quanh chiếc máy, nhưng màn chỉ là danh sách hồ sơ; kho có 14 hồ sơ trong một bảng, không thấy máy nào nằm lâu. | **Làm lại.** Kệ máy: mỗi máy một thẻ, xếp theo người đang giữ, thước số ngày máy ở cửa hàng. |
| 4 | **15 Thu cũ & số dư** | Kho kiểm định; nhân viên đơn báo giá; chủ duyệt giá vượt trần. | Máy thực tế khác lời khách khai ở đâu; báo giá cách giá trần bao xa. | **Lệch vừa.** Hàng đợi có ích, nhưng phần quyết định (so khai báo với kiểm định, so giá với trần) bị ép vào khung hẹp, phải cuộn. | **Làm lại.** Bàn báo giá: dải hồ sơ mỏng ở trên, giữa là bảng so sánh khai báo · kiểm định và thước giá. |
| 5 | **14 Hoàn tiền** | Chủ hoàn tiền; nhân viên đơn theo dõi. | Còn nợ khách bao nhiêu, từ nguồn nào, khoản nào chờ lâu. | **Lệch vừa.** Số tiền có trong bảng, nhưng không thấy tổng nợ chia theo nguồn; ba con số đã thu, đã hoàn, còn hoàn chỉ hiện khi chọn từng khoản. | **Làm lại.** Sổ tiền nợ khách: dải tổng theo nguồn, mỗi khoản một dòng sổ có thanh đã thu · đã hoàn · còn hoàn, chi tiết mở ngay dưới dòng. |
| 6 | **04 Thanh toán mô phỏng** | Chủ và nhân viên đơn ghi kết quả các khoản thu. | Tiền của ngày nào chưa khớp; khoản nào chờ lâu. | **Lệch vừa.** Đối soát là việc theo ngày và theo phương thức, màn lại xếp như hàng đợi hồ sơ. | **Làm lại.** Đối soát theo ngày: dải lịch 14 ngày, mỗi ngày ghi số khoản chờ và số tiền; chọn ngày để xem khoản của ngày đó, nhóm theo phương thức. |
| 7 | **09 Nhập hàng** | Kho nhận hàng; chủ duyệt phiếu. | Phiếu nào còn thiếu hàng, thiếu dòng nào, bao nhiêu. | **Lệch vừa.** Tiến độ từng dòng chỉ thấy sau khi chọn phiếu; danh sách không cho thấy phiếu nào gần đủ, phiếu nào chưa nhận gì. | **Làm lại.** Tiến độ nhận hàng: mỗi phiếu một thẻ có thanh tiến độ theo dòng (đặt, đã nhận, còn). |
| 8 | **10 Kiểm kê & điều chỉnh** | Chủ duyệt; kho gửi đề nghị và đếm lại. | Lệch bao nhiêu so với sổ; duyệt thì tồn còn bao nhiêu. | **Lệch thấp.** Khung bên phải đã có ba số đối chiếu; nhưng mỗi ngày chỉ vài phiếu, bảng hàng đợi rộng mà gần trống. | **Làm lại, sau cùng.** Thẻ đối chiếu: mỗi phiếu chờ một thẻ "sổ ↔ đếm" có thanh so sánh, chủ duyệt ngay trên thẻ. |
| — | **07 Kho & thiết bị** | Kho tra tồn, tìm máy theo số; chủ xem giá trị tồn. | Còn bao nhiêu, ở lô nào, cái gì sắp hết. | **Hợp.** Đây là việc tra cứu: bảng theo phiên bản, chọn để xem lô và số máy. Bảng có cột trạng thái tồn. Đây là bố cục gốc; khi tám module kia đổi thì nó không còn trùng với ai. | **Giữ.** |

Sau khi làm xong, không còn hai module nào cùng hình thức chính: cột theo bước (13), ma trận sẵn sàng (06), thẻ máy theo người giữ (16), bảng so sánh và thước giá (15), sổ tiền (14), lịch theo ngày (04), thẻ tiến độ (09), thẻ đối chiếu (10), bảng tra cứu (07).

## Phác bố cục mới

Chỉ là hướng đi. Mỗi module chốt chi tiết trong biên bản của mình, sau khi xem dữ liệu thật ở cả hai cỡ màn.

**13 Trả hàng · bảng chuyền theo bước**

```text
Trả hàng                                               [Tìm mã đơn, khách] [Làm mới]
 ① Tiếp nhận      →  ② Kho kiểm hàng  →  ③ Quyết định    →  ④ Kết quả                ┌ Hồ sơ ──────────┐
   Nhân viên đơn       Kho                  Chủ · việc bạn      [Chứng từ 14][Từ chối 8]│ BZ-…-4916F9     │
   1 · chờ 3 ngày      2 · đang gửi về       3 · lâu nhất 25 ng  2 chưa hoàn tiền        │ các bước        │
 ┌──────────────┐    ┌──────────────┐     ┌──────────────┐    ┌──────────────┐         │ hàng khách trả  │
 │DEMO-PAG005   │    │DEMO-PAG014   │     │BZ-…-4916F9   │    │BZ-…-608A74   │         │ diễn biến       │
 │Nguyễn Minh Anh│   │AirPods Pro ×1│     │Chưa có KQ    │    │còn 530.000 ₫ │         │                 │
 │Sản phẩm lỗi 3n│   │Khách đang gửi│     │25 ngày       │    │              │         │ [Lập chứng từ]  │
 └──────────────┘    └──────────────┘     └──────────────┘    └──────────────┘         └─────────────────┘
```

Màn hẹp: bảng dùng hết bề ngang, hồ sơ mở thành ngăn kéo đè bên phải, Esc đóng.

**06 Sản phẩm & nội dung · bảng độ sẵn sàng và trang soạn hai ngôn ngữ**

```text
Sản phẩm & phiên bản                           [Tìm] [Thêm mẫu] [Làm mới]
 Mẫu              Tiếng Việt   Tiếng Anh   Phiên bản·giá   Tồn    Bán
 iPhone 17 Pro    ● nháp       ○ chỉ tên   2 · có giá      0      chưa       ← thiếu gì: tô đỏ
 iPhone Air       ✓ đã xb      ✓ đã xb     1 · có giá      0      chờ mở bán
 iPhone 16        ✓            ✓           3               12     đang bán
Chọn một mẫu → trang con:
 ← Danh mục   iPhone Air                                  [Mở bán]
 ┌ Tiếng Việt ─────────────┐ ┌ Tiếng Anh ──────────────┐  Phiên bản & giá
 │ tên, mô tả, SEO         │ │ name, description, SEO  │  P17AIR-256-BLUE 31.990.000
 └─────────────────────────┘ └─────────────────────────┘
```

**16 BotZone Care · kệ máy theo người đang giữ**

```text
 Chờ khách gửi (1)   │ Ở kho: kiểm & sửa (14)                │ Chờ chủ (2) │ Chờ trả khách (5)
 ┌iPhone 13 ──┐      │ ┌iPhone 14 ──┐ ┌iPhone 13 ──┐ ┌…      │ ┌iPhone 13┐ │ ┌…
 │…0003       │      │ │…0001 G07   │ │…0024       │         │ │đổi máy  │ │
 │▓▓▓░░ 5 ngày│      │ │▓▓▓▓░ 5 ngày│ │▓▓░░ 3 ngày │         │ │3 ngày   │ │
 └────────────┘      │ └────────────┘ └────────────┘         │ └─────────┘ │
```

**15 Thu cũ & số dư · bàn báo giá**

```text
 [Nguyễn Minh Anh · iPhone 13 · chờ báo giá] [… iPhone 14] [… iPhone 15 · chờ chủ]   ← dải hồ sơ
 ┌ So sánh ─────────────────────────┐ ┌ Giá ───────────────────────────┐
 │            Khách khai  Kho kiểm  │ │ 0 ───────●──────────┃ trần 4,5 tr│
 │ Hoạt động  Bình thường Bình thường│ │      báo giá 3,2 tr            │
 │ Pin        79 %        ≥ 86 %   ⚠│ │ [Lập báo giá]                  │
 └──────────────────────────────────┘ └────────────────────────────────┘
```

**14 Hoàn tiền · sổ tiền nợ khách**

```text
 Còn phải hoàn 65.590.000 ₫   [▓▓▓ tiền về muộn …][▓▓▓▓ trả hàng …][▓▓▓▓▓▓▓▓ Care …]
 Khoản                        Đã thu ▕▓▓▓▓▓▓▓▓▓▓▏ Đã hoàn ▕░░░▏ Còn hoàn
 BZ-…-608A74 tiền về muộn     530.000      0              530.000   [Hoàn]
   └ mở ngay dưới dòng: nguồn hoàn, diễn biến, kết quả mô phỏng
```

**04 Thanh toán mô phỏng · đối soát theo ngày**

```text
 ┌T2 01┐┌T3 02┐┌T4 03┐┌T5 04┐┌T6 05┐┌T7 06┐┌CN 07┐ …   ← mỗi ô: số khoản chờ, tiền chờ
 │  –  ││  –  ││ 1   ││ 0   ││ 8 ● ││  –  ││  –  │
 Ngày 05/12 · 8 khoản · 69.790.043 ₫ chờ
  COD (6)            1.530.000  Chờ kết quả  [Đã thu] [Không thu được]
  Chuyển khoản (1)   530.000    …
```

**09 Nhập hàng · thẻ tiến độ nhận hàng**

```text
 ┌ PO-…0FBE5CD5 · Nhà cung cấp mô phỏng ──── chờ chủ duyệt ┐
 │ AirPods Pro 2     đặt 1   ▓▓▓▓▓▓▓▓▓▓ 0/1                │
 └──────────────────────────────────────────────────────────┘
 ┌ PO-…5C229EFF · nhận dở ──────────────────────────────────┐
 │ iPhone 17e        đặt 4   ▓▓▓▓▓░░░░░ 2/4 còn 2           │
 │ Ốp lưng           đặt 6   ▓▓▓▓▓▓▓▓▓▓ đủ                  │
 └──────────────────────────────────────────────────────────┘
```

**10 Kiểm kê & điều chỉnh · thẻ đối chiếu**

```text
 ┌ AirPods Pro 2 · lô 8FAB916B ──────────────── chờ 4 ngày ┐
 │ Sổ   ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ 116                          │
 │ Đếm  ▓ 1                        lệch −115                │
 │ Lý do: kệ trống, không thấy hàng · Nhân viên kho          │
 │ [Đồng ý][Cần đếm lại][Sai lô]  ghi chú…   [Từ chối][Duyệt]│
 └──────────────────────────────────────────────────────────┘
```

## Giữ nguyên ở mọi module

- Luồng, nút, quyền, dữ liệu, chữ báo lỗi, đường mở chứng từ đã nghiệm thu.
- Component, màu, chữ, nhãn trạng thái và cách báo lỗi trong `WorkspaceKit.cs`, `SidePanel.cs`, `CaseTimeline.cs`.
- Không đổi máy chủ, quyền, database hay dependency.
- Bộ UxChecks của module, bộ full và các smoke phải PASS. Chỉ sửa kiểm tra khi vị trí control đổi. Phần mới có kiểm tra mới so với số liệu API.

## Tiến độ

| Module | Trạng thái | Biên bản |
|---|---|---|
| 13 Trả hàng | Đã nghiệm thu ([D50](decisions.md)) | [13-returns-layout](acceptance/13-returns-layout.md) |
| 06 Sản phẩm & nội dung | Đã nghiệm thu ([D50](decisions.md)) | [06-products-layout](acceptance/06-products-layout.md) |
| 16 BotZone Care | Đã nghiệm thu ([D50](decisions.md)) | [16-care-layout](acceptance/16-care-layout.md) |
| 15 Thu cũ & số dư | Đã nghiệm thu ([D50](decisions.md)) | [15-trade-in-layout](acceptance/15-trade-in-layout.md) |
| 14 Hoàn tiền | Đã nghiệm thu ([D50](decisions.md)) | [14-refunds-layout](acceptance/14-refunds-layout.md) |
| 04 Thanh toán mô phỏng | Đã nghiệm thu ([D50](decisions.md)) | [04-payments-layout](acceptance/04-payments-layout.md) |
| 09 Nhập hàng | Đã nghiệm thu ([D50](decisions.md)) | [09-purchases-layout](acceptance/09-purchases-layout.md) |
| 10 Kiểm kê & điều chỉnh | Đã nghiệm thu ([D50](decisions.md)) | [10-stock-counts-layout](acceptance/10-stock-counts-layout.md) |
| 07 | Giữ | |
