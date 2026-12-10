# 18 · Báo cáo hoạt động · ĐÃ NGHIỆM THU

10/12/2026, đợt "Báo cáo 17 + 18" ([D51](../decisions.md), [D52](../decisions.md)). Hồ sơ module: [modules/18.md](../modules/18.md). Các đề xuất Claude tự chọn trong đợt: [D53–D57](../decisions.md). Phần 17 của đợt: [17-time-drill.md](17-time-drill.md).

## Vì sao làm lại

Trang cũ cho cả sáu loại báo cáo chung một khuôn: ô chọn loại, hai ô ngày, một biểu đồ thanh một màu và bảng chi tiết.

- **Tồn kho (F18).** Tồn là số của lúc này, nhưng trang vẫn có hai ô ngày. Đổi ngày rồi Xem báo cáo vẫn ra cùng một ảnh tồn, người dùng tưởng đã lọc theo kỳ. Biểu đồ chỉ có số có thể bán, không thấy hàng đang giữ hay chờ kiểm tra.
- **Sản phẩm bán chạy.** Chỉ có số sau trả. iPhone 15 bán 6 trả 6 hiện "0 sản phẩm" giống hệt một máy chưa bán chiếc nào. Không thấy giá vốn, lãi gộp, không sang được kỳ nào bán.
- **Lãi gộp, Ưu đãi, Thu cũ, Bảo hành** đều thành một hàng thanh cùng màu. Câu hỏi riêng của từng báo cáo (lãi đi đâu, mã nào được dùng, hồ sơ đang kẹt ở bước nào, hồ sơ kết thúc ra sao) không có chỗ trả lời.

## Hình thức mới: mỗi báo cáo một bảng theo việc của nó

```text
Báo cáo hoạt động                     [Trực quan|Bảng chi tiết] [Tìm…] [Thao tác ▾] [Làm mới]
[Tồn kho] [Lãi gộp] [Sản phẩm bán chạy] [Hiệu quả ưu đãi] [Thu cũ] [Bảo hành]   Kỳ [01/01/2024]–[31/12/2026]
┌──────────────────────────────── bảng riêng của loại đang chọn ────────────────────────────────┐
```

- **Hàng loại báo cáo** thay ô chọn: thấy ngay sáu loại, mỗi tab là một lần bấm. Vai trò chỉ có một loại (kho: Tồn kho; nhân viên đơn: Hiệu quả ưu đãi) thì không hiện hàng tab.
- **Kỳ** nằm cùng dòng, chỉ hiện ở các báo cáo theo kỳ. Đổi ngày hay gõ từ khóa thì tự đọc lại sau 0,35 giây; không còn nút Xem báo cáo.
- **Trực quan / Bảng chi tiết** ở đầu trang. Bảng chi tiết giữ nguyên như trước (cột tùy chọn, có thêm Số bán, Số trả).

| Báo cáo | Trả lời câu hỏi | Hình thức |
|---|---|---|
| Tồn kho | Còn bao nhiêu hàng bán được, bao nhiêu đang giữ cho đơn, bao nhiêu chờ kiểm tra; mã nào hết hàng | Một thanh tổng ba phần; lọc Tất cả · Hết hàng có thể bán · Có hàng chờ kiểm tra (kèm số mã); mỗi mã phiên bản một dòng có thanh ba phần |
| Lãi gộp | Doanh thu đi đâu, lãi còn bao nhiêu, sản phẩm nào lỗ | Cầu doanh thu ròng − giá vốn = lãi gộp, chi phí đổi máy Care tách riêng (viền đứt, "chưa trừ"), biên lãi; danh sách sản phẩm có thanh lãi/lỗ hai phía trục 0 |
| Sản phẩm bán chạy | Sản phẩm nào bán được nhiều nhất sau khi trừ hàng trả, lãi ra sao | Bục ba hạng đầu; bảng xếp hạng với thanh bán · trả, doanh thu, giá vốn, lãi gộp; nút **Xem theo kỳ** |
| Hiệu quả ưu đãi | Mã nào được dùng, đang giữ, đã trả lại; giảm bao nhiêu | Mỗi mã một thẻ: số lượt dùng, số tiền giảm, vòng tỉ lệ dùng trên tổng lượt, chú giải đang giữ · đã trả lại |
| Thu cũ | Hồ sơ đang nằm ở bước nào; đã cấp bao nhiêu số dư | Hàng bước theo đúng thứ tự xử lý, lối ra (trả lại máy, cần kiểm tra thêm) tách sau vạch; bấm một bước để lọc; danh sách hồ sơ, bấm đúp mở hồ sơ ở 15 |
| Bảo hành (Care) | Hồ sơ kết thúc ra sao; mã nào tốn tiền cửa hàng | Vòng kết quả (Đang xử lý, Đã sửa xong, Đã đổi máy, Đã hoàn tiền, Từ chối, Đã đóng) kèm từng bước đang chờ và loại hư hỏng; chi phí theo mã phiên bản (đổi máy + chứng từ giảm) |

### Tồn kho không còn ô ngày (F18)

- Ô ngày ẩn hẳn; thay bằng câu "Tồn hiện tại, không theo ngày · đọc lúc 02:06 10/12/2026".
- Câu đọc tồn không gửi ngày. Đổi ngày (ở báo cáo khác rồi quay lại) không đọc lại tồn: kiểm tra `reports-stock-date-change-asks-nothing` đếm đúng 0 yêu cầu.
- Hàng chưa có tên hiện "Chưa có tên sản phẩm"; hai phiên bản trùng tên vẫn tách dòng; các lô của cùng một mã cộng lại.
- Kho không thấy tiền: không có cột Giá trị tồn, không có nhãn giá trị tồn; câu đọc của kho cũng không có cột giá.

### Sản phẩm bán chạy

- **Xếp hạng** theo số bán sau trả, rồi số bán, doanh thu ròng, tên. Chỉ xếp sản phẩm có bán hoặc có trả trong kỳ; sản phẩm chỉ có xuất kho (đổi máy Care) không vào bảng, ghi chú dẫn sang Lãi gộp.
- **Thanh bán · trả**: phần đậm là số còn lại sau trả, phần hồng là số bị trả. iPhone 15 giờ hiện "0 sau trả · bán 6 · trả 6" thay vì "0 sản phẩm".
- **Xem theo kỳ** (chỉ chủ): mở Thống kê hóa đơn, tab Theo sản phẩm, năm của ngày cuối kỳ, xếp theo Số lượng, bật Trừ hàng trả, chọn sẵn sản phẩm đó; nếu sản phẩm ngoài Top 5 thì mở rộng Top 10 hoặc Tất cả. Bấm đúp một dòng hay một thẻ trên bục cũng mở như vậy.

### Dữ liệu (D52)

- Câu đọc `margin` / `top_products` trong `OperationalReportsService` có thêm hai cột chỉ đọc: `sold_quantity` (số trên hóa đơn đã phát hành trong kỳ) và `returned_quantity` (số trên chứng từ giảm đã phát hành trong kỳ). `net_quantity` không đổi và bằng hiệu hai cột. Đã ghi vào [api-contract.md](../../api-contract.md).
- Đối chiếu trên bản sao: cả 8 dòng có `net = bán − trả` (ví dụ AirPods Pro 2: 87 − 9 = 78; iPhone 16: 2 − 1 = 1; iPhone Duo: 3 − 3 = 0).
- Không đổi quyền, database, công thức lãi hay dependency nào khác.

## Bố cục theo kích thước cửa sổ

| Cỡ | Đầu trang | Bảng |
|---|---|---|
| 1920×1080, 125% | Tên đầy đủ của sáu loại và kỳ trên một dòng | Lãi gộp và Bảo hành chia hai cột; các bảng khác xếp trên dưới, danh sách lấy hết phần còn lại |
| 1366×768, 125% | Tên loại rút gọn (Bán chạy, Ưu đãi), trình đọc màn hình vẫn đọc tên đủ; kỳ vẫn chung dòng | Không bảng nào phải cuộn cả trang: bục xếp hạng và hàng bước thu cũ thấp lại, bộ lọc tồn vào đầu thẻ danh sách |
| Cửa sổ 1000×720 | Trực quan / Bảng chi tiết xuống dòng kỳ để tiêu đề đủ chữ | Lãi gộp và Bảo hành xếp trên dưới; cả bảng cuộn dọc, không bao giờ cuộn ngang; cột phụ tự ẩn khi thiếu chỗ (Đang giữ, Chờ kiểm tra đã có trong thanh; Giá vốn; Tiếp nhận, Số món) |

## Giữ nguyên

- Sáu loại báo cáo, quyền từng vai trò, phạm vi đọc và giới hạn 10.000 dòng.
- Bảng chi tiết, chọn cột hiển thị, Thông tin báo cáo, tìm trong dữ liệu (Ctrl+F).

Thành phần mới `ReportBoards.cs`: sáu bảng, danh sách vẽ tay `PaintedList`, cầu lãi, bục xếp hạng, hàng bước, vòng kết quả. Một lỗi chung của bộ khung được sửa theo: thanh cuộn mảnh của danh sách được điền khi còn ẩn sẽ không tắt khi danh sách có đủ chỗ (`SlimBar` so `Visible` vốn đọc theo control cha).

## Kiểm tra

Mọi lượt chạy trên API thử 18572 (bản có D52), bản sao `botzone_baseline_test_claude_ux`. Bản kiểm cuối: DLL Release `DD1EFC29BC6FCEEA`.

**`--reports` 87/87** (mode mới, chỉ đọc). Mọi con số trên bảng được so với cùng câu đọc `api/admin/reports/operations` hỏi trực tiếp:

| Kiểm tra | So với |
|---|---|
| `reports-owner-six-kinds-in-order` | Sáu loại, đúng thứ tự; kho chỉ Tồn kho (không hàng tab); nhân viên đơn chỉ Hiệu quả ưu đãi |
| `reports-stock-has-no-period`, `reports-stock-date-change-asks-nothing` | F18: không ô ngày, có câu "không theo ngày"; đổi ngày không gửi yêu cầu nào |
| `reports-stock-one-line-per-sku`, `reports-stock-filter-counts` | Từng mã: có thể bán, đang giữ, chờ kiểm tra, giá trị, số lô; số mã của ba bộ lọc |
| `reports-stock-same-name-variants-apart`, `reports-stock-empty-group` | Hai phiên bản trùng tên tách dòng, các lô cộng lại; không dòng nào thì không có mã nào |
| `reports-warehouse-no-money`, `reports-warehouse-read-has-no-cost` | Kho không có cột, nhãn hay trường giá |
| `reports-margin-bridge-totals` | Doanh thu ròng, giá vốn, lãi gộp, chi phí Care của cầu bằng tổng các dòng |
| `reports-margin-d52-sold-minus-returned` | Mọi dòng: số bán − số trả = bán sau trả |
| `reports-best-ranking`, `reports-best-idle-count`, `reports-best-podium-first-three` | Thứ tự xếp hạng tính lại độc lập; số sản phẩm không vào bảng; bục là ba hạng đầu |
| `reports-best-opens-17-product` | Xem theo kỳ mở tab Theo sản phẩm, đúng năm, Số lượng, Trừ hàng trả, chọn đúng sản phẩm |
| `reports-promotions-codes` | Từng mã: lượt dùng, đang giữ, đã trả lại, số tiền giảm |
| `reports-trade-steps`, `reports-trade-cases` | Số hồ sơ ở từng bước; tổng các bước bằng số hồ sơ |
| `reports-care-outcomes` | Số hồ sơ từng nhóm kết quả; tổng bằng số hồ sơ |
| `reports-*-{wide,1366,compact}-no-sideways-scroll`, `reports-*-1366-fits` | Sáu bảng không cuộn ngang ở cả ba cỡ; ở 1366×768 không bảng nào phải cuộn cả trang |

**Lỗi giả.** Cài cùng lúc năm lỗi: tồn kho coi như báo cáo theo kỳ; xếp hạng theo số bán thay vì số sau trả; cầu lãi bỏ chi phí Care; nhóm Từ chối gộp cả hồ sơ đã đóng; bỏ điều kiện nhân viên khi mở hóa đơn ở 17. Kết quả 81/87, sáu kiểm tra trượt đúng chỗ, bắt cả năm lỗi (lỗi 17 cho lại đúng số của lỗi gốc: 4 hóa đơn / 10.800.136 ₫). Đã khôi phục và build lại.

**Các mode khác** (DLL `5CE66E7DB178BFEC`, trước khi đổi hai màu ở D57; lượt `--reports` sau khi đổi màu vẫn 87/87):

| Mode | Kết quả |
|---|---|
| inventory-labels-only (viết lại cho bảng tồn mới) | 19/19 |
| product-stats | 111/111 |
| overview-dialogs | 31/31 |
| Bộ đầy đủ | 343/343 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13.

**Màu** (bộ kiểm của skill dataviz, nền trắng):

- Lãi `#2E8B63` · lỗ `#C0392B`: đạt; mù màu đỏ-lục ΔE 7,3 nằm ở dải chỉ hợp lệ khi có mã hóa phụ, ở đây có: hai phía trục 0 và dấu +/− trên số.
- Hàng trả: màu đầu `#D98A9C` trượt sắc độ (0,099) và tương phản 2,6:1, thay bằng `#C9637E`: đạt tương phản và sắc độ, cách màu thương hiệu ΔE 23,8 (mù màu) và 25,2 (thường).
- Bục: bạc `#6E7781` và đồng `#9C5B2E` quá gần nhau ở mắt thường (ΔE 12,5, dưới 15), thay bằng `#5E7A99` và `#A0522D` (ΔE 17,5). Bạc vẫn dưới ngưỡng sắc độ vì vốn là màu xám; mỗi huy hiệu có số hạng.
- Giá vốn `#8C8F99` là màu trung tính có chủ ý cho phần bị trừ; trên cầu mỗi bước một dòng riêng có tên và số tiền, nên không cần phân biệt bằng màu. Màu thương hiệu `#6B263D` tối hơn dải sáng khuyến nghị, giữ như các module trước.

## Ảnh

| | Trước | Sau 1920 | Sau 1366 | Sau 1000×720 |
|---|---|---|---|---|
| Tồn kho, chủ | [ảnh](../evidence/screens/18-before-inventory.png) | [ảnh](../evidence/screens/18-after-inventory.png) | [ảnh](../evidence/screens/18-after-inventory-1366.png) | [ảnh](../evidence/screens/18-after-inventory-1000.png) |
| Lãi gộp | [ảnh](../evidence/screens/18-before-margin.png) | [ảnh](../evidence/screens/18-after-margin.png) | [ảnh](../evidence/screens/18-after-margin-1366.png) | [ảnh](../evidence/screens/18-after-margin-1000.png) |
| Sản phẩm bán chạy | [ảnh](../evidence/screens/18-before-top_products.png) | [ảnh](../evidence/screens/18-after-top_products.png) | [ảnh](../evidence/screens/18-after-top_products-1366.png) | [ảnh](../evidence/screens/18-after-top_products-1000.png) |
| Hiệu quả ưu đãi | [ảnh](../evidence/screens/18-before-promotions.png) | [ảnh](../evidence/screens/18-after-promotions.png) | [ảnh](../evidence/screens/18-after-promotions-1366.png) | [ảnh](../evidence/screens/18-after-promotions-1000.png) |
| Thu cũ | [ảnh](../evidence/screens/18-before-trade_in.png) | [ảnh](../evidence/screens/18-after-trade_in.png) | [ảnh](../evidence/screens/18-after-trade_in-1366.png) | [ảnh](../evidence/screens/18-after-trade_in-1000.png) |
| Bảo hành | [ảnh](../evidence/screens/18-before-warranty.png) | [ảnh](../evidence/screens/18-after-warranty.png) | [ảnh](../evidence/screens/18-after-warranty-1366.png) | [ảnh](../evidence/screens/18-after-warranty-1000.png) |
| Kho | [ảnh](../evidence/screens/18-before-kho.png) | [ảnh](../evidence/screens/18-after-kho.png) | | |
| Nhân viên đơn | [ảnh](../evidence/screens/18-before-nv.png) | [ảnh](../evidence/screens/18-after-nv.png) | | |
| Xem theo kỳ → 17 | | [ảnh](../evidence/screens/18-after-open-17.png) | | |

## Khang cần xem

1. Mỗi bảng có trả lời đúng câu hỏi của báo cáo đó không (bảng trên)?
2. Sản phẩm bán chạy: xếp theo số bán sau trả và bỏ sản phẩm không bán, không trả trong kỳ. Có cần thêm cách xếp theo doanh thu hay lãi gộp không (hiện xem được ở Lãi gộp)?
3. Lãi gộp: chi phí đổi máy Care đang để riêng, chưa trừ vào lãi (theo định nghĩa sẵn có của báo cáo). Giữ như vậy?

## Kết quả nghiệm thu

Khang, 10/12/2026 ([D59](../decisions.md)): Đạt. Giữ xếp hạng theo số bán sau trả; chi phí đổi máy Care trình bày riêng, chưa trừ vào lãi. Không sửa code.
