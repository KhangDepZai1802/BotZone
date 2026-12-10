# 13 · Trả hàng · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Các quyết định Claude tự chọn: [D26–D30](../decisions.md).

## Vì sao làm lại

Trước đây Trả hàng dùng khung chung của các trang xử lý hồ sơ: một dãy năm ô số, một danh sách cho một hàng đợi, và khung hồ sơ bên phải. Muốn biết hồ sơ đang ở bước nào thì phải bấm qua từng ô.

Trả hàng là việc **ba vai trò làm nối nhau**: nhân viên đơn tiếp nhận, kho kiểm hàng, chủ cửa hàng quyết định. Câu hỏi đầu tiên khi mở trang là "hồ sơ đang nằm ở bước nào, ai phải làm tiếp, đã chờ bao lâu". Khung danh sách không trả lời được câu hỏi này trong một lần nhìn.

## Hình thức mới: bảng chuyền theo bước

```text
Trả hàng                                         [Tìm mã đơn, khách, món, lý do] [Làm mới]
 ① Tiếp nhận   1 → ② Kiểm hàng   2 → ③ Quyết định  3 → ④ Kết quả                 ┌ Hồ sơ ─────────┐
   Việc của bạn      Kho               Chủ cửa hàng     [Chứng từ 14] Từ chối 8  │ các bước       │
 ┌────────────┐    ┌────────────┐    ┌────────────┐    ┌────────────┐            │ hàng khách trả │
 │DEMO-PAG005 │    │DEMO-PAG014 │    │BZ-…-4916F9 │    │BZ-…-031A18 │            │ diễn biến      │
 │Nguyễn… 3 ng│    │Nguyễn… 3 ng│    │Nguyễn… 25ng│    │Nguyễn… 05/12│           │                │
 │[2 ảnh khách]│   │[Khách đang…]│   │[Thiếu KQ…] │    │[Chưa hoàn…]│            │ [nút bước này] │
 └────────────┘    └────────────┘    └────────────┘    └────────────┘            └────────────────┘
```

- **Bốn cột.** Ba cột cho ba bước. Cột thứ tư là Kết quả, có hai nhánh Chứng từ và Từ chối, chọn bằng hai nút viên ở đầu cột.
- **Đầu cột** ghi số hồ sơ và người làm bước đó. Cột của người đang đăng nhập có nhãn "Việc của bạn" và vạch màu dưới đầu cột. Với nhân viên đơn, nút Từ chối được đánh dấu khi còn hàng chờ gửi trả lại khách.
- **Mỗi thẻ chỉ có:**
  - mã đơn;
  - tên khách. Kho không có tên khách nên thẻ ghi số hồ sơ;
  - thời gian đã chờ. Ở cột Kết quả là ngày khách yêu cầu;
  - một nhãn cho biết việc tiếp theo:

    | Cột | Nhãn |
    |---|---|
    | Tiếp nhận | số ảnh khách gửi, hoặc "Khách chưa gửi ảnh" |
    | Kiểm hàng | "Khách đang gửi hàng" / "Hàng đã về kho" |
    | Quyết định | "Đủ điều kiện" / "Không đủ điều kiện" / "Thiếu kết quả kiểm" |
    | Kết quả | "Chưa hoàn tiền" / "Đã hoàn tiền" / "Không có tiền để hoàn" / "Không cần hoàn tiền" / "Hàng chờ gửi trả lại" / "Đã gửi trả lại" / "Từ chối khi tiếp nhận" |

  Theo ý Khang "không quá loạn, thông tin vừa đủ", lý do trả và món hàng chỉ hiện ở khung hồ sơ. Trình đọc màn hình vẫn đọc được hai thông tin này.
- **Thứ tự thẻ.** Ở ba cột bước, hồ sơ chờ lâu nhất nằm trên cùng. Ở cột Kết quả, việc còn treo đứng trước (chưa hoàn tiền, hàng chờ gửi trả), sau đó đến hồ sơ mới nhất.
- **Ô tìm** nằm ở hàng tiêu đề và lọc cả bảng cùng lúc. Dòng trạng thái ghi "Tìm «…» trên cả bảng: N hồ sơ".
- **Bàn phím:**
  - ← → đổi cột, ↑ ↓ chọn thẻ, Home/End/PageUp/PageDown;
  - Enter mở hồ sơ (màn hẹp), Ctrl+F tìm, F5 làm mới.

## Bố cục theo kích thước cửa sổ

| Cỡ | Bố cục |
|---|---|
| 1920×1080, 125% | Bốn cột một hàng, cột Kết quả rộng hơn để hai nút nhánh không bị cắt. Khung hồ sơ bên phải. Thẻ ba dòng. |
| 1366×768, 125% | Bảng 2×2. Thẻ rút còn mã đơn và nhãn, kèm thời gian chờ hoặc ngày. Khung hồ sơ bên phải. |
| Hẹp hơn 860 điểm, ví dụ cửa sổ 1000×720 | Bảng 2×2 chiếm hết bề ngang. Bấm thẻ hoặc Enter thì khung hồ sơ mở chồng lên, có nút quay lại. |

Không cỡ nào phải cuộn ngang. Trong cột, cuộn bằng bánh xe hoặc thanh cuộn mảnh.

## Giữ nguyên

- Khung hồ sơ bên phải: các bước, hàng khách trả, ảnh, diễn biến hồ sơ, câu báo và các nút của từng bước.
- Quyền từng vai trò. Mỗi vai trò chỉ làm bước của mình. Kho không thấy số tiền.
- Đường mở hồ sơ từ Tổng quan, Trang kho và Hoàn tiền (`FocusAsync`), nút Mở đơn hàng và nút Mở Hoàn tiền.
- Mọi câu báo lỗi và câu chặn khi thiếu lựa chọn hay ghi chú.
- Không đổi API, quyền, database hay dependency.

Thành phần mới `CaseBoard.cs` gồm bảng, cột, đầu cột, nút nhánh và ô tìm trong hàng tiêu đề. Thành phần này dùng màu, chữ và trạng thái của `WorkspaceKit`, để các module sau có thể dùng lại.

## Kiểm tra

Bản kiểm: DLL Release `517650B7B4DB1BA4`. Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--returns` 49/49.** Bộ kiểm đi qua từng thẻ trên bảng thay vì từng dòng danh sách. Mọi kiểm tra cũ về nút theo bước, bấm bị chặn không gửi gì, chứng từ, mã vận đơn, hàng và ảnh, kho không thấy tiền đều giữ nguyên. Mỗi vai trò có thêm bốn kiểm tra mới, tất cả so với số liệu API chứ không so với trang:

| Kiểm tra | So với |
|---|---|
| `returns-{vai trò}-board-columns-match-server` | Hồ sơ trong từng cột đúng bằng hồ sơ máy chủ có ở bước đó. Thứ tự: cột bước theo thời gian chờ, cột Kết quả việc còn treo trước rồi đến mới nhất. Phần còn treo lấy từ `refund_cases`, nhật ký gửi trả và `inspection_result`. |
| `returns-{vai trò}-heads-match-server` | Số ở đầu cột, nhãn "Việc của bạn" và dòng "N chưa hoàn tiền" của nhánh Chứng từ. |
| `returns-{vai trò}-card-badges-match-server` | Nhãn trên từng thẻ, tính từ ảnh khách gửi, kết quả kiểm, khoản hoàn và lần gửi trả. |
| `returns-{vai trò}-board-fits-small-screens` | Ở 1366×768 và 1000×720: bốn ô của bảng nằm trong bảng, không chồng nhau; hai nút nhánh đủ rộng cho chữ và số; cột không hẹp hơn 140 điểm. |

**Lỗi giả.** Ba lỗi được cài cùng lúc vào trang:

- cột Kết quả xếp ngược;
- nhãn "Không có tiền để hoàn" đổi điều kiện;
- đầu cột Kiểm hàng đếm dư 1.

Kết quả 42/49. Bảy kiểm tra mới bắt được cả ba lỗi, ở cả ba vai trò; nhãn và thứ tự không áp dụng cho kho. Sau đó trang được khôi phục và build lại; mã DLL trùng bản trên.

**Bộ đầy đủ và các mode khác.** Bộ đầy đủ đạt 343/343, có ảnh `wide-returns` và `compact-returns`. Các mode khác:

| Mode | Kết quả |
|---|---|
| care | 43/43 |
| refunds | 21/21 |
| payments | 17/17 |
| stock-counts | 29/29 |
| order-queue | 68/68 |
| purchases | 50/50 |
| trade-ins | 43/43 |
| products | 52/52 |
| lot-selection | 39/39 |
| overview-dialogs | 31/31 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

**Sửa bộ kiểm, không nới kiểm tra.** Máy hiện đặt `ForegroundLockTimeout` ở mức tối đa, nên cửa sổ thử chạy từ nền không lấy được tiêu điểm. Lỗi này làm hỏng mọi mode có chụp ảnh. Đã sửa:

- `Foreground` của bộ kiểm nhấn Alt một lần từ chính tiến trình rồi thử lại;
- `--products` gọi `Foreground` trước khi chụp.

Kiểm tra "cửa sổ phải ở trên cùng khi chụp" vẫn giữ nguyên.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/returns-owner-1920.png) | [ảnh](../evidence/screens/layout-before/returns-owner-1366.png) |
| Sau, chủ | [ảnh](../evidence/screens/layout-after/returns-owner-1920.png) | [ảnh](../evidence/screens/layout-after/returns-owner-1366.png) |
| Trước, nhân viên đơn | [ảnh](../evidence/screens/layout-before/returns-nv-1920.png) | — |
| Sau, nhân viên đơn | [ảnh](../evidence/screens/layout-after/returns-nv-1920.png) | [ảnh](../evidence/screens/layout-after/returns-nv-1366.png) |
| Trước, kho | [ảnh](../evidence/screens/layout-before/returns-kho-1920.png) | — |
| Sau, kho | [ảnh](../evidence/screens/layout-after/returns-kho-1920.png) | [ảnh](../evidence/screens/layout-after/returns-kho-1366.png) |
| Sau, cửa sổ 1000×720 | [ảnh](../evidence/screens/layout-after/returns-owner-1000x720.png) | |

## Khang cần xem

1. Bảng chuyền có trả lời ngay "hồ sơ ở đâu, ai làm tiếp" không?
2. Thẻ ba dòng có vừa đủ không? Có cần thêm lý do trả hay món hàng lên thẻ không?
3. Ở 1366, bảng 2×2 với thẻ rút gọn có dùng được không?

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): Đạt, giữ thẻ ba dòng. Lý do trả và món hàng vẫn chỉ nằm trong panel khi chọn thẻ. Không sửa code.
