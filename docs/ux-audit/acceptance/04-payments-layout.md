# 04 · Thanh toán mô phỏng · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Hai quyết định Claude tự chọn là [D44 và D45](../decisions.md). Hành vi đã nghiệm thu của module ở [04-payments.md](04-payments.md) giữ nguyên.

## Vì sao làm lại

Trang cũ dùng khung chung: năm ô số, hàng đợi bên trái, panel hồ sơ bên phải. Nhưng đối soát là việc **theo ngày và theo phương thức**: hôm nay còn bao nhiêu khoản chưa khớp, tiền của ngày nào đang treo, COD hay chuyển khoản.

- Ô số chỉ cho tổng, không cho biết tiền nằm ở ngày nào.
- Khoản COD, chuyển khoản, ví và thẻ xen lẫn nhau, phải đọc từng dòng mới biết phương thức.

## Hình thức mới: đối soát theo ngày

```text
Thanh toán & đối soát           [Mô phỏng · không thu tiền thật] [Tìm mã đơn, khách, số tiền] [Làm mới]
 Cần đối soát ● 9 · Chờ điều kiện 3 · Đã thu 72 · Tiền về muộn 4 · Không thành công 31
┌ Cũ hơn │ T5 26/11 │ … │ T7 05/12 │ CN 06/12 │ … │ Hôm nay ┐
│   1    │    –     │   │    8     │    –     │   │    –    │
│ 1,5 tr │          │   │ 68,3 tr  │          │   │         │
│  ▂     │          │   │   █      │          │   │         │
└────────────────────────────────────────────────────────────┘
┌ Cần đối soát [9 khoản · 69.790.043 ₫] ──────────────────────┐ ┌ hồ sơ ─────────────────┐
│ Phương thức        Đơn và khách     Số tiền  Kết quả  Chờ từ │ │ BZ-…-C72E9E   [Đang chờ]│
│ COD                BZ-…-C72E9E  1.530.000 ₫  Chờ kết quả 25 ngày│ │ Cần thu · Đơn đã thu    │
│ 8 khoản · 69,3 tr  Nguyễn Minh Anh                           │ │ Kết quả mô phỏng        │
│ COD                DEMO-PAG004    100.004 ₫  Chờ kết quả      │ │ [Xác nhận thu 1.530.000]│
│ Chuyển khoản       BZ-…-608A74    530.000 ₫  …                │ └─────────────────────────┘
│ 1 khoản · 530 ng                                              │
```

- **Hàng nhóm** thay năm ô số.
  - Mỗi nhóm ghi số khoản. Chấm nhỏ đánh dấu Cần đối soát khi còn khoản: đây là việc của cả chủ và nhân viên đơn.
  - Hàng này trải hết chiều ngang, vì nó dẫn cả dải ngày, danh sách và panel.
- **Dải ngày** của nhóm đang mở:
  - 14 ngày gần nhất, tính đến hôm nay, cộng một ô "Cũ hơn" gom mọi ngày trước đó.
  - Mỗi ô ghi thứ và ngày, số khoản, số tiền gọn ("68,3 tr") và một cột. Cột cao theo số tiền, mọi ô chung một thang, nên thấy ngay ngày nào tiền treo nhiều.
  - Ngày không có khoản ghi "–". Một vạch đứng tách các tuần, đặt trước mỗi thứ Hai. Ô hôm nay ghi "Hôm nay" bằng chữ đậm.
- **Lọc theo ngày:** bấm một ô thì danh sách chỉ còn khoản của ngày đó. Tiêu đề ghi "Đã thu · T7 05/12", dòng trạng thái ghi ngày đang xem. Bấm lại thì xem tất cả. Bàn phím: Tab tới dải, ← → Home End chọn ô, Enter hoặc Space để lọc, Esc để bỏ lọc.
- **Danh sách nhóm theo phương thức:** COD, Chuyển khoản, Ví, Thẻ.
  - Dòng đầu mỗi phương thức ghi tên đậm và "8 khoản · 69,3 tr" (ở nhóm đã xong: "57 lần · 566 tr"). Các dòng sau chỉ ghi tên phương thức, màu nhạt.
  - Trong mỗi phương thức: nhóm còn mở xếp chờ lâu nhất ở trên, nhóm đã xong xếp mới nhất ở trên.
  - Cột cuối ghi "Chờ từ" (số ngày và ngày) ở nhóm còn mở, "Tạo lúc" ở nhóm đã xong.
- **Panel bên phải** giữ nguyên: số cần thu và đơn đã thu, bước, đơn, biên nhận, diễn biến, kết quả mô phỏng và nút "Xác nhận thu" đúng số máy chủ tính.
- **Ô tìm** ở hàng tiêu đề, vẫn tìm trong nhóm đang mở.
- **Trang mở** trên Cần đối soát, chờ lâu nhất ở trên, như trước. Sau một lần ghi, danh sách chọn khoản kế.

Theo ý Khang "không quá loạn, thông tin vừa đủ": dải ngày chỉ có số khoản, số tiền và một cột; danh sách chỉ thêm một dòng tổng ở đầu mỗi phương thức. Mọi chi tiết khác nằm ở panel.

## Bố cục theo kích thước cửa sổ

| Cỡ | Dải ngày và danh sách | Hồ sơ |
|---|---|---|
| 1920×1080, 125% | 14 ngày và ô Cũ hơn, đầu ô ghi cả thứ ("T5 26/11"); danh sách đủ năm cột | Panel bên phải, dưới hàng nhóm |
| 1366×768, 125% | Vẫn 14 ngày, đầu ô chỉ ghi ngày ("26/11"); danh sách bỏ cột Chờ từ (đã có ở panel) trước khi cột nào bị cắt | Panel bên phải; ô chọn kết quả vào phần cuộn khi panel thấp |
| Cửa sổ 1000×720 | 10 ngày và ô Cũ hơn; hàng nhóm dùng tên ngắn (Chờ, Về muộn, Không thu), trình đọc màn hình vẫn đọc tên đủ; huy hiệu chỉ ghi "Mô phỏng", ô tìm ghi "Tìm" | Enter hoặc bấm dòng thì hồ sơ mở đè lên danh sách; "← Đối soát" quay về đúng khoản |

Không chữ nào trên hàng nhóm, dải ngày, tiêu đề trang hay dòng tổng phương thức bị cắt.

## Giữ nguyên

- Mọi hành vi đã nghiệm thu ở [04-payments.md](04-payments.md):
  - số tiền lấy từ yêu cầu thanh toán, không nhập tay;
  - kết quả mô phỏng Đã thu tiền / Không thu được;
  - câu báo trước khi ghi ("Ghi biên nhận … Đơn đã giao và thu đủ nên sẽ chuyển sang Hoàn tất");
  - nút Mở đơn hàng, Mở Hoàn tiền (chủ, khi tiền về muộn);
  - câu báo khi phiên khác vừa ghi, khi mất phản hồi.
- Chủ và nhân viên đơn ghi được; kho không có trang.
- Đường mở từ Đơn hàng (`FocusOrderAsync`) và từ các trang khác (`FocusAsync`) mở đúng khoản; nếu đang lọc ngày thì bỏ lọc.
- Tên control cũ còn dùng được giữ nguyên: `paymentQueues`, `paymentAttempts`, `paymentSearch`, `paymentPreview`, `paymentFigures`, `paymentHistory`, `paymentScenarios`, `recordPayment`, `openPaymentOrder`, `openRefunds`. Mới: `paymentDays`, `paymentList`, `paymentSearchHost`.
- Không đổi API, quyền, database hay dependency.

Thành phần mới `PaymentDays.cs` (dải ngày). Không thành phần dùng chung nào đổi.

Sửa thêm một lỗi có từ trước: khi chỉ đổi cỡ cửa sổ (không đổi nhóm hay khoản), ô chọn kết quả chuyển vào phần cuộn nhưng chân panel vẫn giữ chỗ cũ, nên phần số liệu chỉ còn một khe hẹp. Nay panel xếp lại ngay khi ô chọn đổi chỗ.

**Sửa sau, cùng đợt 09 ([D47](../decisions.md)).** Gợi ý ô tìm nay được tính lại mỗi lần xếp trang. Trước đó, trang mở thẳng ở cửa sổ 1000×720 có thể giữ gợi ý dài bị cắt. Kiểm tra `refunds-compact-start-hint-fits` và `payments-compact-start-hint-fits` nằm trong mode `--purchases`. Bản publish sau đợt 09 có sửa này.

## Kiểm tra

Bản kiểm: DLL Release `54C0A73AC2EF0156`, cũng là bản được publish. Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--payments` 23/23** (17 kiểm tra cũ, 6 mới). Mọi kiểm tra cũ giữ nguyên: số trên nút, câu báo trước khi ghi, nhóm của từng khoản theo số liệu máy chủ, đọc không gửi lệnh, kho không có trang. Chỉ đổi chỗ tìm control: hàng nhóm thay ô số. Kiểm tra mới, đều so với số liệu API:

| Kiểm tra | So với |
|---|---|
| `payments-queue-counts-match-server` | Số trên từng nhóm; chấm chỉ ở Cần đối soát khi còn khoản. |
| `payments-days-match-server` | Từng nhóm: ngày đầu và cuối của dải, số khoản và số tiền từng ngày và ô Cũ hơn (theo giờ Việt Nam), chiều cao cột theo thang chung (lệch tối đa 1 px). |
| `payments-list-grouped-by-method` | Thứ tự phương thức; trong mỗi phương thức theo thời gian (cũ trước khi còn mở, mới trước khi đã xong); dòng tổng "n khoản · tổng" chỉ ở dòng đầu và đúng số; đủ mọi khoản. |
| `payments-day-filter` | Chọn ngày bận nhất, ô Cũ hơn và ngày khác: danh sách chỉ còn khoản của ngày đó; chọn lại: đủ cả nhóm. |
| `payments-fits-small-screens` | Ở 1366×768 và 1000×720: tiêu đề trang và hàng nhóm đủ chữ; không ô ngày nào cắt chữ; ít nhất bảy ngày; không cột nào tràn hay hẹp dưới mức tối thiểu; cột Phương thức và Số tiền luôn hiện; dòng tổng phương thức đủ chữ. |
| `payments-compact-opens-and-returns` | Ở 1000×720, Enter mở hồ sơ đè lên danh sách, "← Đối soát" về đúng khoản. |

Lượt đầu và ảnh chụp bắt được bốn lỗi thật, đều đã sửa:

- đầu ô ngày bị cắt ở 1366: thêm dạng ngắn "26/11";
- tiêu đề trang bị cắt ở 1000×720: huy hiệu và ô tìm nhường chỗ;
- dòng tổng "8 khoản · 69.260.043 ₫" bị cắt cả ở 1920: đổi sang dạng gọn "69,3 tr" như dải ngày (số đủ vẫn ở tiêu đề danh sách);
- lỗi panel khi đổi cỡ cửa sổ nói ở trên.

**Lỗi giả.** Ba lượt:

1. Cài cùng lúc tám lỗi: lệch một ngày; cột cao theo số khoản thay vì số tiền; dải chỉ năm ngày; bỏ lọc ngày; xếp phương thức ngược; dòng tổng trên mọi dòng; bỏ chấm; huy hiệu không rút gọn. Kết quả 18/23; bảy lỗi bị bắt. Lỗi thang cột bị lỗi lệch ngày che.
2. Chỉ cài lỗi thang cột: bị bắt (22/23).
3. Dòng tổng ghi số đủ: bị bắt ở hai kiểm tra (21/23).

Sau mỗi lượt, khôi phục và build lại; mã DLL trùng bản kiểm.

**Bộ đầy đủ và các mode khác.** Bộ đầy đủ đạt 343/343. Các mode khác:

| Mode | Kết quả |
|---|---|
| purchases | 50/50 |
| trade-ins | 61/61 |
| care | 56/56 |
| lot-selection | 39/39 khi chạy riêng (37/39 khi chạy nối: hai kiểm tra bấm tiêu đề cột ở danh mục, có từ trước) |
| returns | 49/49 |
| refunds | 31/31 |
| stock-counts | 29/29 |
| order-queue | 68/68 |
| overview-dialogs | 31/31 |
| products | 73/73 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

**Trên giao diện thật** (bản sao, qua công cụ chụp): chủ bấm "Xác nhận thu 1.530.000 ₫" trên khoản BZ-20261113083921-C72E9E (COD, chờ 25 ngày, nằm ở ô Cũ hơn).

- DB: lần thu `success`, biên nhận `cash_demo` 1.530.000 ₫, đơn sang `completed`.
- Hàng nhóm đổi thành Cần đối soát 8, Đã thu 73.
- Ô Cũ hơn về "–". Dòng tổng COD còn "7 khoản · 67,7 tr", tiêu đề "8 khoản · 68.260.043 ₫".
- Danh sách chọn khoản kế (DEMO-PAG004), dòng trạng thái báo "Đã ghi nhận thu 1.530.000 ₫ … Đơn đã chuyển sang Hoàn tất."

**Màu.** Cột ngày dùng màu thước của 16 (`#963A5E`), đã chạy bộ kiểm của skill dataviz ở module 16 và 14. Dải chỉ có một loại số liệu, nên không cần chú giải; số tiền luôn ghi bằng chữ trên cột.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/payments-owner-1920.png) | [ảnh](../evidence/screens/layout-before/payments-owner-1366.png) |
| Sau, chủ | [ảnh](../evidence/screens/layout-after/payments-owner-1920.png) | [ảnh](../evidence/screens/layout-after/payments-owner-1366.png) |
| Sau, chủ: nhóm Đã thu | [ảnh](../evidence/screens/layout-after/payments-owner-paid-1920.png) | |
| Sau, chủ: Đã thu, lọc ngày 05/12 | [ảnh](../evidence/screens/layout-after/payments-owner-paid-day-1920.png) | |
| Sau, chủ: ngay sau một lần ghi thu | [ảnh](../evidence/screens/layout-after/payments-owner-after-record-1920.png) | |
| Trước, nhân viên đơn | [ảnh](../evidence/screens/layout-before/payments-nv-1920.png) | — |
| Sau, nhân viên đơn | [ảnh](../evidence/screens/layout-after/payments-nv-1920.png) | [ảnh](../evidence/screens/layout-after/payments-nv-1366.png) |
| Sau, cửa sổ 1000×720 | [danh sách](../evidence/screens/layout-after/payments-owner-1000x720.png) | [hồ sơ mở đè](../evidence/screens/layout-after/payments-owner-1000x720-case.png) |

## Khang cần xem

1. Dải 14 ngày có trả lời ngay "tiền của ngày nào còn treo" không? Hay Khang muốn 7 ngày, ô to hơn?
2. Dòng tổng phương thức ghi số gọn ("69,3 tr"), số đủ ở tiêu đề danh sách. Được không?
3. Dữ liệu thử hầu hết rơi vào 05/12, nên dải ở ảnh khá trống. Với cửa hàng thật, khoản rải đều nhiều ngày hơn.

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): Đạt, giữ dải 14 ngày. Dòng tổng phương thức vẫn ghi số gọn, số đủ ở tiêu đề danh sách. Không sửa code.
