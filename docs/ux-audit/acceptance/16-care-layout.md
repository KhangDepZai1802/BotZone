# 16 · BotZone Care · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Các quyết định Claude tự chọn: [D36–D38](../decisions.md). Hành vi của module đã nghiệm thu ở [16-care.md](16-care.md) giữ nguyên.

## Vì sao làm lại

Trang cũ dùng khung chung của các trang xử lý hồ sơ: năm ô số, danh sách một hàng đợi, panel hồ sơ bên phải. Nhưng việc ở Care xoay quanh **chiếc máy của khách**:

- kho có 14 hồ sơ trong một bảng, không thấy máy nào đã nằm lâu;
- muốn biết máy đang ở tay ai thì phải bấm qua từng ô số;
- mỗi hàng đợi là một trang riêng, nên không thấy cả cửa hàng đang giữ bao nhiêu máy của khách.

Câu hỏi đầu tiên khi mở trang là **"máy nào của khách đang nằm ở cửa hàng, ai đang giữ, đã bao lâu"**.

## Hình thức mới: kệ máy

```text
BotZone Care                                       [Tìm đơn, máy, số máy, khách] [Làm mới]
[Đang xử lý 22] [Đã xong 9]                        ▬▬── số ngày máy ở cửa hàng · đầy thước = 7 ngày
 Chờ khách mang tới │ ┌iPhone 14      5 ngày┐
 1 máy              │ │…0006 · Nguyễn Minh Anh│
 Việc của bạn       │ │[Chờ tiếp nhận]        │
 khách còn giữ máy  │ └───────────────────────┘
────────────────────┼──────────────────────────────────────────────────────────
 Kho                │ ┌iPhone 14   5 ngày┐ ┌AirPods Pro 3 3 ngày┐ ┌iPhone 14   3 ngày┐
 12 máy             │ │…0001 · DEMO-G07  │ │…0005 · …1F1038     │ │…0019 · …0139B2   │
 kiểm định, sửa,    │ │[Chờ kiểm định]   │ │[Đang sửa]          │ │[Đủ điều kiện Care]│
 xuất máy thay      │ │▓▓▓▓▓▓▓▓▓▓▓░░░░░  │ │▓▓▓▓▓▓░░░░░░░░░░    │ │▓▓▓▓▓▓░░░░░░░░░░  │
 2 kiểm định · 8 sửa│ └──────────────────┘ └────────────────────┘ └──────────────────┘
────────────────────┼──────────────────────────────────────────────────────────
 Chủ cửa hàng       │ …
 Quầy trả máy       │ …
```

- **Mỗi tầng là một người đang giữ máy**, xếp theo thứ tự máy đi qua: Chờ khách mang tới → Kho → Chủ cửa hàng → Quầy trả máy. Tên tầng ở bên trái, kèm:
  - số máy trên tầng;
  - nhãn "Việc của bạn" nếu người đăng nhập làm bước của tầng đó;
  - một dòng việc của tầng;
  - cách chia theo bước, ví dụ "2 kiểm định · 8 sửa · 2 xuất máy".

  Bấm tên tầng thì chọn máy đầu tầng.
- **Mỗi máy một thẻ**, chỉ giữ đủ để biết làm gì tiếp:
  - tên máy và số ngày ở cửa hàng;
  - 4 ký tự cuối của số máy cùng tên khách (kho thấy mã đơn, vì máy chủ không gửi tên khách cho kho);
  - bước hiện tại, cùng nhãn trạng thái như trang cũ;
  - thước số ngày ở chân thẻ.

  Số máy đầy đủ, ảnh khách gửi, diễn biến và các nút nằm ở panel hồ sơ bên phải như trước.
- **Thước ngày ở cửa hàng** (D37):
  - tính từ lúc quầy nhận máy;
  - cả kệ chung một thang, chú giải ghi "đầy thước = N ngày";
  - máy còn ở nhà khách thì không có thước;
  - không có ngưỡng trễ hạn, vì cửa hàng chưa đặt quy định số ngày.
- **Thứ tự:** trên mỗi tầng, máy ở lâu nhất đứng đầu. Ở phần Đã xong, hồ sơ mới xong đứng đầu và thẻ ghi cách kết thúc (Đã trả máy đã sửa, Đã trao máy thay, Đã hoàn tiền, Đã trả lại máy, Từ chối khi yêu cầu).
- **"Đang xử lý" và "Đã xong"** là hai phần của kệ, mỗi phần có số đếm. Ô tìm tìm trên cả kệ, kể cả hồ sơ đã xong. Xoá từ khóa thì về lại phần đang xem.
- **Trang mở** trên máy ở lâu nhất của tầng mình và cuộn tầng đó lên đầu:
  - nhân viên đơn: Chờ khách mang tới;
  - kho: Kho;
  - chủ: Chủ cửa hàng.
- **Phím:** ← → theo thứ tự trên kệ, ↑ ↓ sang thẻ ở hàng trên hoặc dưới (qua cả tầng), Home End PageUp PageDown, Enter mở hồ sơ. Trình đọc màn hình đọc cả thẻ và vị trí, ví dụ "Kệ Kho, máy 3 trên 12".
- **Sau một bước** (D38):
  - máy còn ở tầng đó (ví dụ Bắt đầu sửa) thì vẫn chọn máy đó;
  - máy sang tầng khác thì chọn máy kế trên tầng cũ, như danh sách cũ;
  - tầng cũ hết máy thì đi theo máy.

Theo ý Khang "không quá loạn, thông tin vừa đủ": thẻ có bốn thứ, tên tầng có năm. Phần còn lại nằm ở panel hồ sơ.

## Bố cục theo kích thước cửa sổ

| Cỡ | Kệ | Hồ sơ |
|---|---|---|
| 1920×1080, 125% | Tên tầng bên trái, ba thẻ một hàng, chú giải thước ở bên phải hàng phần kệ | Panel 480 điểm bên phải, cao hết trang |
| 1366×768, 125% | Kệ hẹp dưới 600 điểm: tên tầng chuyển lên trên tầng, thành một dòng; hai thẻ một hàng | Panel 410 điểm bên phải |
| Cửa sổ 1000×720 | Kệ chiếm cả trang, tên tầng bên trái, hai thẻ một hàng; ô tìm co lại để tiêu đề đủ chữ | Bấm hoặc Enter thì hồ sơ mở đè lên kệ; nút "← Kệ máy" quay về đúng máy. Hồ sơ đọc từ đầu; phần quyết định ghim ở chân nếu diễn biến còn đủ chỗ |

Không chữ nào trên thẻ hay tên tầng bị cắt. Dòng thứ hai của thẻ hiện đủ tên khách nếu vừa, không thì mã đơn, rồi chỉ số máy. Gợi ý ô tìm ghi đủ nếu vừa, không thì "Tìm máy".

## Giữ nguyên

- Mọi bước Care đã nghiệm thu, đúng như máy chủ cho phép từng vai trò:
  - nhân viên đơn: tiếp nhận, trả máy;
  - kho: kiểm định, sửa, xuất máy thay sau khi chủ duyệt;
  - chủ: duyệt đổi máy, hoàn tiền khi hết máy, từ chối.
- Ghi chú bắt buộc, ghi chú nhanh, chọn máy thay theo lô cũ nhất, cảnh báo máy chủ đã chọn không còn trong kho.
- Câu báo khi phiên khác vừa đổi hồ sơ, câu báo khi mất phản hồi.
- Nhận ra API cũ chưa có D16; ảnh khách gửi; nút Mở Hoàn tiền, Mở đơn hàng.
- Kho không thấy tiền hay tên khách. Đường mở từ nơi khác (`FocusAsync`) mở đúng máy trên kệ.
- Không đổi API, quyền, database hay dependency.

Thành phần mới `CareShelf.cs` gồm kệ máy và chú giải thước, dùng màu, chữ, nhãn và kiểu chọn của `WorkspaceKit` và `CaseBoard`. `ShelfPaint.Ruler` là màu duy nhất thêm vào.

## Kiểm tra

Bản kiểm: DLL Release `6B2A1693CDA64189`. Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--care` 56/56.** Mọi kiểm tra cũ về các bước Care, ghi chú, chọn máy thay, xung đột và quyền từng vai trò giữ nguyên. Chỉ đổi chỗ tìm control: kệ thay cho danh sách, phần kệ thay cho ô số. Mỗi vai trò có thêm các kiểm tra sau, đều so với số liệu API:

| Kiểm tra | So với |
|---|---|
| `care-{vai trò}-opens-on-work` | Trang mở trên phần Đang xử lý, máy đang chọn là máy ở lâu nhất của tầng mình, tầng đó nằm ở nửa trên kệ. |
| `care-{vai trò}-queue-counts-match-server` | Số trên hai phần kệ. |
| `care-{vai trò}-shelf-matches-server` | Các tầng, thứ tự máy trên từng tầng, nhãn "Việc của bạn". |
| `care-{vai trò}-tiles-match-server` | Từng thẻ: tên máy, nhãn bước, số ngày, độ dài thước (lệch tối đa 3 px), thang của kệ, 4 ký tự cuối số máy; kho không thấy tên khách. |
| `care-{vai trò}-shelf-fits-small-screens` | Ở 1366×768 và 1000×720: không thẻ nào ra ngoài kệ, chồng nhau hay hẹp dưới 172 điểm; không chữ nào trên thẻ hay tên tầng bị cắt; tiêu đề trang đủ chữ. |
| `care-{vai trò}-compact-opens-and-returns` | Ở 1000×720, Enter mở hồ sơ đè lên kệ, "← Kệ máy" về đúng máy. |
| `care-warehouse_staff-no-names-on-shelf` | Không thẻ nào của kho chứa tên khách nào trong dữ liệu. |
| `warranty-*` (lot-selection) | Duyệt từng thẻ của cả hai phần; hai máy cùng phiên bản trên một tầng; lựa chọn sau khi tìm, xoá từ khóa và F5. |

**Lỗi giả.** Cài cùng lúc các lỗi: xếp máy ngược thứ tự; đảo nhãn "Việc của bạn"; sai nhãn bước; thang thước bỏ mức tối thiểu 7 ngày; thẻ hẹp hơn mức tối thiểu. Kết quả 44/55, các kiểm tra mới bắt được cả năm lỗi. Lỗi giả "kho thấy tên khách" không bị bắt, vì máy chủ không gửi tên khách cho kho (đã xem lại qua API: tra khách trả về 0 người). Kiểm tra `no-names-on-shelf` được giữ làm hàng rào nếu sau này máy chủ đổi. Sau khi khôi phục và build lại, mã DLL trùng bản kiểm lúc đó.

**Bộ đầy đủ và các mode khác.** Bộ đầy đủ đạt 343/343. Các mode khác:

| Mode | Kết quả |
|---|---|
| purchases | 50/50 |
| trade-ins | 43/43 |
| lot-selection | 39/39 |
| returns | 49/49 |
| refunds | 21/21 |
| payments | 17/17 |
| stock-counts | 29/29 |
| order-queue | 68/68 |
| overview-dialogs | 31/31 |
| products | 73/73 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

Một số lượt phải chạy lại, không mode nào bị nới:

- **lot-selection:** khi chạy nối sau các mode khác thì trượt hai kiểm tra bấm tiêu đề cột ở danh mục (đã ghi ở 06, có từ trước); chạy riêng thì đạt 39/39.
- **Bộ đầy đủ:** lần đầu bị thông báo Zalo che ở ảnh `overview-decision-record`; chạy lại đạt.

**Trên giao diện thật** (bản sao, qua công cụ chụp):

- Kho: hai máy (DEMO-G08 và BZ-…2EFFB8) đi qua Bắt đầu sửa → Sửa xong. DB ghi `repaired` kèm ghi chú. Sau Sửa xong, kệ chọn máy kế trên tầng Kho (…0139B2, trình đọc màn hình đọc "máy 3 trên 12"), đúng như danh sách cũ.
- Một lỗi thật được sửa nhờ lượt này: trước đó lựa chọn đi theo máy vừa sửa sang Quầy trả máy thay vì ở lại tầng Kho.
- Ở 1000×720, hồ sơ mở đè lúc đầu chỉ còn một khe diễn biến vì phần quyết định đã ghim từ lúc panel còn ẩn. Đã sửa: hồ sơ đọc từ đầu, chỉ ghim khi diễn biến còn ít nhất 170 điểm.

**Màu.** Thước dùng một màu mới `#963A5E` (cùng họ với màu thương hiệu), đã chạy qua bộ kiểm của skill dataviz: đạt ngưỡng sắc độ; tương phản 6,85:1 trên nền trắng, 5,35:1 trên đường ray, 5,88:1 trên nền nhạt. Màu đầu tiên thử (`#6E5A66`) bị loại vì quá xám (sắc độ 0,032, dưới ngưỡng 0,10). Thước chỉ có một màu và luôn đi kèm số ngày bằng chữ, nên không phụ thuộc vào việc phân biệt màu.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/warranty-owner-1920.png) | [ảnh](../evidence/screens/layout-before/warranty-owner-1366.png) |
| Sau, chủ | [ảnh](../evidence/screens/layout-after/warranty-owner-1920.png) | [ảnh](../evidence/screens/layout-after/warranty-owner-1366.png) |
| Sau, chủ: phần Đã xong | [ảnh](../evidence/screens/layout-after/warranty-owner-done-1920.png) | |
| Trước, kho | [ảnh](../evidence/screens/layout-before/warranty-kho-1920.png) | — |
| Sau, kho | [ảnh](../evidence/screens/layout-after/warranty-kho-1920.png) | [ảnh](../evidence/screens/layout-after/warranty-kho-1366.png) |
| Trước, nhân viên đơn | [ảnh](../evidence/screens/layout-before/warranty-nv-1920.png) | — |
| Sau, nhân viên đơn | [ảnh](../evidence/screens/layout-after/warranty-nv-1920.png) | [ảnh](../evidence/screens/layout-after/warranty-nv-1366.png) |
| Sau, cửa sổ 1000×720 | [kệ](../evidence/screens/layout-after/warranty-owner-1000x720.png) | [hồ sơ mở đè](../evidence/screens/layout-after/warranty-owner-1000x720-case.png) |

## Khang cần xem

1. Kệ có trả lời ngay "máy nào đang ở cửa hàng, ai giữ, bao lâu" không?
2. Thước chỉ đo độ lâu, không có ngưỡng trễ hạn. Cửa hàng có muốn đặt một mốc (ví dụ 7 ngày) để thẻ quá mốc nổi lên không? Nếu có thì đó là quy định mới, cần Khang chốt số ngày.
3. Trên thẻ, nhân viên đơn và chủ thấy tên khách; kho thấy mã đơn. Như vậy đã đủ để tìm máy trên kệ thật chưa?

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): Đạt, chưa đặt mốc trễ hạn. Thước chỉ đo độ lâu; khi cửa hàng có quy định số ngày thì Khang chốt số đó trước khi thêm mốc. Không sửa code.
