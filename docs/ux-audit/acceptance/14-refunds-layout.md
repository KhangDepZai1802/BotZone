# 14 · Hoàn tiền · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Hai quyết định Claude tự chọn là [D42 và D43](../decisions.md). Hành vi đã nghiệm thu của module ở [14-refunds.md](14-refunds.md) giữ nguyên.

## Vì sao làm lại

Trang cũ dùng khung chung: bốn ô số, bảng bên trái, panel hồ sơ bên phải. Nhưng câu hỏi chính ở Hoàn tiền là **còn nợ khách bao nhiêu, từ nguồn nào, khoản nào chờ lâu**.

- Tổng nợ nằm trong một dòng chữ nhỏ dưới ô số.
- Không thấy tiền chia theo nguồn: Care, trả hàng hay tiền về muộn.
- Ba con số đã thu · đã hoàn · còn hoàn chỉ hiện khi chọn từng khoản.

## Hình thức mới: sổ tiền nợ khách

```text
Hoàn tiền                       [Mô phỏng] [Tìm mã đơn, khách, chứng từ] [Làm mới]
 Chờ hoàn ● 6 · Hoàn lỗi ● 1 · Đã hoàn 29 · Không cần hoàn 5
┌ Còn phải hoàn      │ BotZone Care  │ Trả hàng      │ Tiền về muộn ┐ ┌ hồ sơ ──────────────┐
│ 65.590.000 ₫       │ 49.000.000 ₫  │ 15.000.000 ₫  │ 1.590.000 ₫  │ │ BZ-…-608A74 [Chờ hoàn]│
│ 6 khoản · lâu nhất │ ▬▬▬▬▬ 1 khoản │ ▬▬ 2 khoản    │ ▏ 3 khoản    │ │ Khách trả · Đã hoàn │
└────────────────────────────────────────────────────────────────────┘ │ · Còn hoàn          │
┌ Chờ hoàn                    ▬ Còn hoàn ▬ Đã hoàn · dài theo số khách đã trả ┐ │ Diễn biến           │
│ Đơn và khách        Nguồn          Còn hoàn          Trạng thái   Chờ từ │ │ Kết quả mô phỏng    │
│ BZ-…-1D0900         BotZone Care   49.000.000 ₫      [Chờ hoàn]   3 ngày │ │ [Hoàn 530.000 ₫]    │
│ Nguyễn Minh Anh     CN-…40A26565   ▬▬▬▬▬▬▬▬▬▬▬                    05/12  │ └─────────────────────┘
```

- **Hàng nhóm** thay bốn ô số.
  - Mỗi nhóm ghi số khoản.
  - Chấm nhỏ đánh dấu nhóm có việc của chủ: Chờ hoàn và Hoàn lỗi khi còn khoản.
  - Hàng này trải hết chiều ngang, vì nó dẫn cả sổ lẫn panel hồ sơ.
- **Dải tổng** của nhóm đang mở:
  - Ô đầu là tổng: "Còn phải hoàn" (Chờ hoàn), "Chờ thử lại" (Hoàn lỗi), "Đã trả khách" (Đã hoàn). Kèm số khoản và khoản chờ lâu nhất hoặc lần hoàn gần nhất.
  - Sau đó mỗi nguồn một ô: số tiền, số khoản và một thanh. Thanh của mọi ô dùng chung một thang, nên thấy ngay nguồn nào lớn.
  - Nguồn lớn nhất đứng đầu. Nguồn không vừa được gom thành "N nguồn khác".
- **Lọc theo nguồn:** bấm một ô nguồn thì sổ chỉ còn khoản của nguồn đó. Tiêu đề sổ ghi "Chờ hoàn · BotZone Care" kèm "1 / 6 khoản". Bấm lại thì xem tất cả. Bàn phím: Tab tới dải, ← → chọn ô, Enter hoặc Space để lọc, Esc để bỏ lọc.
- **Sổ:** mỗi khoản một dòng như trước, thêm một thanh dưới số tiền.
  - Thanh dài theo số khách đã trả: phần xanh là đã hoàn, phần đậm là còn hoàn.
  - Cả nhóm dùng chung một thang, nên khoản 49 triệu dài hết cột còn khoản 530 nghìn chỉ là một chấm.
  - Chú giải ở đầu sổ; số tiền luôn ghi bằng chữ.
- **Panel bên phải** giữ nguyên: ba số, bước, nơi tiền về, diễn biến, kết quả mô phỏng và nút hoàn đúng số máy chủ tính.
  - Bảng đánh giá từng gợi ý mở chi tiết ngay dưới dòng. Claude giữ panel vì phần quyết định cần chỗ cố định cạnh nút (D42).
- **Ô tìm** lên hàng tiêu đề, vẫn chỉ tìm trong nhóm đang mở.
- **Trang mở** trên Chờ hoàn, chờ lâu nhất ở trên, như trước. Sau một lần hoàn, sổ chọn khoản kế.

Theo ý Khang "không quá loạn, thông tin vừa đủ": dải chỉ có tổng và các nguồn; dòng sổ chỉ thêm một thanh. Mọi chi tiết khác nằm ở panel.

## Bố cục theo kích thước cửa sổ

| Cỡ | Dải và sổ | Hồ sơ |
|---|---|---|
| 1920×1080, 125% | Dải đủ ba nguồn; sổ đủ năm cột, mã đơn đủ chữ | Panel 470 điểm bên phải, dưới hàng nhóm |
| 1366×768, 125% | Dải đủ ba nguồn; sổ bỏ cột Nguồn và Chờ từ (đã có ở dải và panel) trước khi cột nào bị cắt | Panel 400 điểm bên phải (như cũ) |
| Cửa sổ 1000×720 | Dải và sổ chiếm cả trang, sổ bỏ cột Nguồn | Enter hoặc bấm dòng thì hồ sơ mở đè lên sổ; "← Sổ hoàn tiền" quay về đúng khoản |

Không chữ nào trên dải hay hàng nhóm bị cắt. Gợi ý ô tìm ghi đủ nếu vừa, không thì "Tìm khoản".

## Giữ nguyên

- Mọi hành vi đã nghiệm thu ở [14-refunds.md](14-refunds.md):
  - chủ hoàn đúng số máy chủ tính, về đúng nguồn;
  - kết quả mô phỏng Hoàn thành / Thất bại;
  - Xác nhận không cần hoàn, cảnh báo COD chưa đối soát và nút Mở Thanh toán;
  - câu báo khi phiên khác vừa hoàn, câu báo khi mất phản hồi.
- Nhân viên đơn xem, không có nút; kho không có trang và không đọc được.
- Đường mở từ Trả hàng, Care, Thanh toán và Tổng quan (`FocusAsync`) mở đúng khoản; nếu đang lọc nguồn thì bỏ lọc.
- Tên control cũ còn dùng được giữ nguyên: `refundQueues`, `refundCases`, `refundSearch`, `refundPreview`, `refundFigures`, `refundHistory`, `executeRefund`, `refundOutcome`, `openRefundCase`, `openRefundOrder`, `openRefundPayment`, `openRefundInvoice`.
- Không đổi API, quyền, database hay dependency.

Thành phần mới `RefundLedger.cs` gồm dải nguồn, chú giải và hai màu của sổ. `KitCell` (bảng dùng chung) có thêm thanh nhiều phần. Mặc định không có, nên các trang khác không đổi.

**Sửa sau, cùng đợt 09 ([D47](../decisions.md)).** Gợi ý ô tìm nay được tính lại mỗi lần xếp trang. Trước đó, trang mở thẳng ở cửa sổ 1000×720 có thể giữ gợi ý dài bị cắt. Kiểm tra `refunds-compact-start-hint-fits` và `payments-compact-start-hint-fits` nằm trong mode `--purchases`. Bản publish sau đợt 09 có sửa này.

## Kiểm tra

Bản kiểm: DLL Release `CC0DE4137DC6361A`, cũng là bản được publish. Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--refunds` 31/31.** Mọi kiểm tra cũ giữ nguyên: số trên nút, ba số của từng khoản, nhóm của từng khoản theo số liệu máy chủ, đọc không gửi lệnh, kho không có trang. Chỉ đổi chỗ tìm control: hàng nhóm thay ô số. Mỗi vai trò (chủ, nhân viên đơn) có thêm các kiểm tra sau, đều so với số liệu API:

| Kiểm tra | So với |
|---|---|
| `refunds-{vai trò}-queue-counts-match-server` | Số trên từng nhóm; chấm "việc của bạn" chỉ của chủ, ở Chờ hoàn và Hoàn lỗi khi còn khoản. |
| `refunds-{vai trò}-band-matches-server` | Từng nhóm: tên ô tổng, tổng tiền (hoặc số khoản ở Không cần hoàn); từng nguồn: tên, số tiền, số khoản, thứ tự; độ dài thanh theo thang chung (lệch tối đa 1 px); màu của nhóm. |
| `refunds-{vai trò}-ledger-bars-match-server` | Từng dòng sổ: số tiền ghi trên dòng, có thanh hay không, thang của cả nhóm (số khách đã trả lớn nhất), hai phần đã hoàn · còn hoàn đúng số và đúng màu. |
| `refunds-{vai trò}-source-filter` | Chọn từng nguồn: sổ chỉ còn đúng khoản của nguồn đó, tiêu đề ghi tên nguồn; chọn lại: đủ cả nhóm. |
| `refunds-{vai trò}-ledger-fits-small-screens` | Ở 1366×768 và 1000×720: tiêu đề và hàng nhóm đủ chữ; ô tổng và ô nguồn không cắt chữ; cột số tiền hiện và rộng ít nhất 150 điểm; không cột nào tràn ra ngoài sổ hay hẹp dưới mức tối thiểu; chú giải không đè tiêu đề. |
| `refunds-{vai trò}-compact-opens-and-returns` | Ở 1000×720, Enter mở hồ sơ đè lên sổ, "← Sổ hoàn tiền" về đúng khoản. |

Lượt đầu, hai kiểm tra màn nhỏ bắt được lỗi thật: ô nguồn bị cắt chữ ở 1366 và 1000, cột cuối của sổ tràn ra ngoài. Ảnh còn cho thấy mã đơn bị rút giữa ở 1920. Cả ba đã sửa: số khoản xuống cuối dòng thanh, cột nhường chỗ sớm hơn, cột mã đơn rộng hơn.

**Lỗi giả.** Cài cùng lúc tám lỗi:

- xếp nguồn ngược;
- đảo hai phần của thanh dòng sổ;
- thang theo số còn hoàn thay vì số khách đã trả;
- bỏ lọc nguồn;
- chấm "việc của bạn" cho cả nhân viên đơn;
- sai tên ô tổng ở Hoàn lỗi;
- hiện cột Nguồn quá sớm;
- dùng một màu cho mọi nhóm.

Kết quả 22/31; cả tám lỗi bị bắt. Sau khi khôi phục và build lại, mã DLL trùng bản kiểm.

**Bộ đầy đủ và các mode khác.** Bộ đầy đủ đạt 343/343. Các mode khác:

| Mode | Kết quả |
|---|---|
| purchases | 50/50 |
| trade-ins | 61/61 |
| care | 56/56 |
| lot-selection | 39/39 khi chạy riêng (37/39 khi chạy nối: hai kiểm tra bấm tiêu đề cột ở danh mục, có từ trước) |
| returns | 49/49 |
| payments | 17/17 |
| stock-counts | 29/29 |
| order-queue | 68/68 |
| overview-dialogs | 31/31 |
| products | 73/73 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

**Trên giao diện thật** (bản sao, qua công cụ chụp): chủ bấm "Hoàn 530.000 ₫" trên khoản BZ-…-608A74 (tiền về muộn, Thẻ Visa).

- DB ghi lần hoàn `completed` 530.000.
- Hàng nhóm đổi thành Chờ hoàn 5, Đã hoàn 30.
- Dải còn "65.060.000 ₫ · 5 khoản". Ô Tiền về muộn còn 1.060.000 ₫, 2 khoản.
- Sổ chọn khoản kế (…95F660), như bảng cũ.

**Màu.** Cặp màu `#963A5E` (còn hoàn) và `#2E78B0` (đã hoàn) đã chạy bộ kiểm của skill dataviz. Cặp này đạt cả năm kiểm tra: ΔE 21,4, với mù màu đỏ-lục 12,8; cả hai màu trên 3:1 trên nền trắng. Ba cặp thử trước bị loại:

- xám `#8C8C93`: quá xám;
- hồng nhạt `#D8B4C3`: 1,87:1;
- hồng xám `#B98A9D`: 2,92:1.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/refunds-owner-1920.png) | [ảnh](../evidence/screens/layout-before/refunds-owner-1366.png) |
| Sau, chủ | [ảnh](../evidence/screens/layout-after/refunds-owner-1920.png) | [ảnh](../evidence/screens/layout-after/refunds-owner-1366.png) |
| Sau, chủ: lọc nguồn BotZone Care | [ảnh](../evidence/screens/layout-after/refunds-owner-care-1920.png) | |
| Sau, chủ: nhóm Đã hoàn | [ảnh](../evidence/screens/layout-after/refunds-owner-done-1920.png) | |
| Sau, chủ: ngay sau một lần hoàn | [ảnh](../evidence/screens/layout-after/refunds-owner-after-refund-1920.png) | |
| Trước, nhân viên đơn | [ảnh](../evidence/screens/layout-before/refunds-nv-1920.png) | — |
| Sau, nhân viên đơn | [ảnh](../evidence/screens/layout-after/refunds-nv-1920.png) | [ảnh](../evidence/screens/layout-after/refunds-nv-1366.png) |
| Sau, cửa sổ 1000×720 | [sổ](../evidence/screens/layout-after/refunds-owner-1000x720.png) | [hồ sơ mở đè](../evidence/screens/layout-after/refunds-owner-1000x720-case.png) |

## Khang cần xem

1. Dải tổng có trả lời ngay "còn nợ khách bao nhiêu, từ nguồn nào" không?
2. Thanh trên dòng sổ dùng chung thang cả nhóm. Vì vậy khoản 530 nghìn cạnh khoản 49 triệu chỉ là một chấm. Khang muốn giữ (thấy ngay khoản lớn) hay mỗi dòng tự đầy thanh (chỉ thấy tỉ lệ đã hoàn)?
3. Bấm ô nguồn để lọc sổ: có cần không, hay dải chỉ nên để đọc?

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): Đạt, giữ thanh chung thang cả nhóm để thấy ngay khoản lớn. Ô nguồn vẫn bấm được để lọc sổ. Không sửa code.
