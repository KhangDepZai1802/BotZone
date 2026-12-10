# 09 · Nhập hàng · ĐÃ NGHIỆM THU (cùng [bố cục riêng](09-purchases-layout.md), [D50](../decisions.md))

07–08/12/2026. Đợt 09 theo roadmap dòng 7 (phần còn lại sau 10), finding F09 của Codex. Trang cũ chỉ cho xem đầu phiếu: mã, trạng thái, ngày tạo, nhà cung cấp. Chủ duyệt phiếu mà không thấy dòng hàng, số lượng hay giá nhập. Kho nhận hàng bằng biểu mẫu chung: chọn mặt hàng trong ô thả xuống, thấy số đặt nhưng không thấy đã nhận bao nhiêu và còn bao nhiêu, nên khi nhận nhiều lần phải tự nhớ. Codex chấm baseline 39/90 điểm có bằng chứng. Theo [D20](../decisions.md), Claude dùng đề xuất của mình cho các câu hỏi của đợt; mỗi đề xuất ghi một dòng: [D21, D22, D23](../decisions.md).

Không đổi quyền, schema database, lệnh hay dependency. Thay đổi máy chủ duy nhất là đường đọc: `PurchaseOrders.cs` (mới) và một dòng route `purchases` trong `ReadService.cs`.

## Thay đổi API (D21, theo đề xuất)

| Việc | Trước | Sau |
|---|---|---|
| Đường đọc phiếu nhập | `api/admin/data/purchases` trả đầu phiếu: mã, trạng thái, ngày tạo, nhà cung cấp. Không có dòng hàng, số đã nhận, lần nhận hay người duyệt | Vẫn chỉ đọc, cùng route và quyền (chủ và kho; nhân viên đơn, nội dung 403). Mỗi phiếu trả thêm từng dòng: sản phẩm, phiên bản, theo số máy hay số lượng, **đặt / đã nhận / còn** (đã nhận cộng từ các lần nhận của máy chủ, trang không tự tính). Trả thêm mọi lần nhận (số phiếu nhận, ai nhận, lúc nào, từng dòng: số lượng, lô tạo ra, số máy), người lập, người duyệt và giờ duyệt. **Giá nhập** từng dòng chỉ trả cho chủ, như đường đọc kho |

API thử chạy từ mã nguồn hiện tại. DLL máy chủ của nó trùng mã băm với bản build Release từ nguồn (39756130).

## Thay đổi giao diện

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView: mã, nhà cung cấp, trạng thái. Chi tiết là cửa sổ modal chỉ có đầu phiếu. [Trước, chủ](../evidence/screens/09-before-owner.png) · [chi tiết](../evidence/screens/09-before-detail.png) | Trang riêng **Nhập hàng** với ba hàng đợi: **Chờ duyệt / Chờ nhận hàng / Đã nhận đủ**. Ô Chờ nhận hàng ghi "19 chưa nhận · 3 nhận dở". Chủ mở thẳng Chờ duyệt, kho mở Chờ nhận hàng, chờ lâu nhất ở trên. Danh sách ghi mã phiếu, nhà cung cấp, hàng ("iPhone 17e và 1 mặt hàng khác · 5 máy · 10 phụ kiện · 2 dòng"), thanh tiến độ "13/15" và chờ bao lâu |
| Chủ duyệt mà không thấy phiếu có gì | Chi tiết phiếu chờ duyệt có ba số **Sản phẩm / Dòng hàng / Giá trị nhập**, bảng dòng hàng với **Thành tiền** và giá mỗi cái, câu "Duyệt xong kho mới nhận được hàng; tồn chỉ tăng khi kho nhận", và nút **Duyệt phiếu · 25 sản phẩm**. Duyệt xong, phiếu kế tiếp được chọn sẵn |
| Kho nhận bằng biểu mẫu chung: Thêm dòng, chọn mặt hàng trong ô thả xuống, chỉ thấy số đặt. [Trước](../evidence/screens/09-before-kho-receive.png) | **Phiếu nhận hàng** liệt kê các dòng còn thiếu với **Đặt / Đã nhận / Còn / Nhận lần này / Kết quả**. Dòng máy đứng trước. Ô quét nhận liên tục, mỗi mã một máy; dán cả danh sách bằng Ctrl+V. Mã đã quét hiện thành thẻ, bấm × để bỏ. Dòng phụ kiện gõ số hoặc bấm **Nhận đủ N**. Ba số **Nhận lần này / Còn thiếu sau lần này / Phiếu sau lần này** ("Vẫn mở" hay "Đủ hàng") và câu tóm tắt: "Lần này nhận 2 máy, 3 phụ kiện. Sau lần này còn thiếu 3: 20W USB-C Power Adapter 2, iPhone 17e 1; phiếu vẫn mở để nhận tiếp." |
| Số máy chỉ được máy chủ kiểm khi gửi | Mỗi mã được kiểm ngay khi quét, có tiếng báo khi bị từ chối: sai định dạng (IMEI 15 số, số máy 5–80 ký tự), quét hai lần, đã nhận ở lần trước của phiếu này, đã có trong kho, dòng đã đủ máy (tự chuyển sang dòng máy kế tiếp). Số vượt phần còn tô đỏ "Vượt phần còn 1" và khóa nút |
| Máy chủ từ chối số máy trùng mà không nói mã nào | Trang tự đọc lại (D22): mã trùng tô đỏ, câu báo "Chưa ghi gì: 352242016224431 vừa được nhận theo PO-…-C61202FC. Bấm × trên mã tô đỏ để bỏ…", nút ghi "Bỏ 1 mã trùng để xác nhận" và khóa đến khi bỏ mã |
| Lập phiếu bằng biểu mẫu chung | **Tạo phiếu nhập**: chọn nhà cung cấp, gõ tên hoặc SKU (không dấu cũng tìm được) rồi Enter để thêm dòng; mỗi dòng gõ số lượng và giá nhập mỗi cái, thấy thành tiền và **Tổng giá nhập**. Giá 0 ₫ có nhắc "lô sẽ có giá vốn 0". Chủ thấy "Lô gần nhất 14.500.000 ₫ · 07/12/2026" và nút **Dùng**; kho không thấy giá cũ |
| Không biết phiếu đã nhận những lần nào | **Diễn biến** mới nhất ở trên: lần nhận (ai, lúc nào, số lượng từng dòng, số máy), duyệt, lập phiếu, và bước đang chờ. Thanh bước **Lập phiếu → Chủ duyệt → Kho nhận (tiếp) → Đủ hàng**. Phiếu đã nhận có nút **Xem lô trong Kho** |
| Công việc kho mở biểu mẫu chung | Mục Nhập hàng của **Công việc kho** ghi "còn 2/15", từng dòng "Đủ 5" hay "Còn 2/10"; nút **Nhận tiếp ở Nhập hàng** mở đúng phiếu với nút nhận đã có focus. Tổng quan của chủ: "Duyệt phiếu nhập" mở đúng phiếu với nút Duyệt đã có focus |
| API chưa có D21 | Trang nhận ra đường đọc cũ, không hiện phiếu (để không gợi ý nhận sai số), các ô ghi "—", nút Tạo phiếu nhập tắt, và nói cần chạy lại API từ mã nguồn hiện tại. [Ảnh](../evidence/screens/09-old-api.png) |

**Ảnh sau, chụp trên DLL cuối DC7F014C** (1920×1080 ở 125%, trừ khi ghi khác): [chủ · Chờ duyệt, phiếu hai dòng](../evidence/screens/09-owner.png) · [chủ · 1366×768](../evidence/screens/09-owner-1366.png) · [chủ · phiếu nhận dở 13/15](../evidence/screens/09-owner-part.png) · [chủ · phiếu đã nhận đủ, diễn biến](../evidence/screens/09-owner-done.png) · [kho · Chờ nhận hàng](../evidence/screens/09-kho.png) · [kho · 1366×768](../evidence/screens/09-kho-1366.png) · [phiếu nhận hàng đang điền](../evidence/screens/09-receive-form.png) · [1000×700 · danh sách](../evidence/screens/09-1000-list.png) · [1000×700 · chi tiết](../evidence/screens/09-1000-detail.png) · [phiếu đủ hàng mà còn mở · kho](../evidence/screens/09-kho-unclosed.png) · [· chủ](../evidence/screens/09-owner-unclosed.png) · [Công việc kho](../evidence/screens/09-kho-home.png). Hàng đợi Chờ nhận hàng trong ảnh cuối có 27 phiếu, hơn lúc ghi thật một phiếu: smoke `--inventory-only` của chuỗi kiểm tạo PO-…-EF2E1C05 (đã duyệt, chưa nhận) và một phiếu nhận đủ.

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ. "Sau" là lượt chạy thật trên bản sao.

| Tác vụ | Trước | Sau |
|---|---|---|
| Chủ duyệt phiếu | Chọn dòng → mở chi tiết (chỉ có đầu phiếu, không thấy hàng) → đóng → chọn tác vụ duyệt → biểu mẫu chung → Xác nhận | Trang mở sẵn Chờ duyệt, phiếu chờ lâu nhất đã chọn, dòng hàng và giá ở bên phải → **Duyệt phiếu · 25 sản phẩm**: **1 lần bấm** |
| Kho nhận tiếp phiếu đã nhận một phần (3 máy, 3 phụ kiện) | Chọn dòng → tác vụ Nhận hàng → Thêm dòng → chọn mặt hàng → gõ số và số máy (không biết còn bao nhiêu) → Thêm dòng → chọn mặt hàng → gõ số → Xác nhận | Trang mở sẵn Chờ nhận hàng → chọn phiếu → **Nhận tiếp · còn 8** → quét 3 máy (Enter sau mỗi mã) → gõ 3 hoặc **Nhận đủ N** → **Xác nhận nhận 6 sản phẩm**: 3–4 lần bấm và 3 lần quét |
| Kho lập phiếu | Biểu mẫu chung: chọn nhà cung cấp, chọn từng phiên bản trong ô tra cứu, gõ số lượng và giá | **Tạo phiếu nhập** → gõ "iphone 17e" → Enter → gõ số lượng và giá → lặp cho dòng sau → **Tạo phiếu nháp · 14 sản phẩm** |
| Từ Công việc kho | Mở biểu mẫu chung | Chọn phiếu → **Nhận tiếp ở Nhập hàng** → Enter mở phiếu nhận: 2 lần bấm |

## Kiểm chứng

Mọi lượt ghi là lệnh thật bằng nút thật trên bản sao `botzone_baseline_test_claude_ux`, sau đó đọc lại database. Dữ liệu thử được tạo bằng lệnh thật qua API: kho lập phiếu, chủ duyệt, kho nhận một phần. Ảnh ghi thật chụp trên các bản build trong đợt; lỗi thấy ở các lượt đó ghi ở mục "Lỗi tìm thấy" và đã sửa trên DLL cuối.

Vai trò: O chủ cửa hàng, K kho, D nhân viên đơn, C nội dung.

| Ca | Vai trò | Kết quả |
|---|---|---|
| **Nhận từng phần 2/5 rồi 3/5.** PO-…-35228A90 (iPhone 17e ×5, sạc 20W ×10) đã nhận 2 máy và 5 sạc. Lần nhận thứ 2 trên trang: quét 3 IMEI mới, gõ 3 sạc → **Xác nhận nhận 6 sản phẩm**. Database: 2 phiếu nhận, iPhone 5/5, sạc 8/10, 3 IMEI có trong kho, 4 lô, phiếu vẫn `part_received`. Trang ghi "13/15", "Nhận tiếp · còn 2" | K | PASS · [phiếu nhận](../evidence/screens/09-w-receive-filled.png) · [sau](../evidence/screens/09-w-receive-after.png) |
| **Nhận đủ, phiếu rời hàng đợi.** PO-…-66162426 nhận lần cuối 1 máy và 1 sạc: phiếu `received`, trang chọn sẵn phiếu kế tiếp trong Chờ nhận hàng và báo "Phiếu đã đủ hàng, chuyển sang Đã nhận đủ" | K | PASS · [ảnh](../evidence/screens/09-w-conflict-done.png) |
| **Số máy đã có trong kho.** Quét 353233610513184 (đã nhận ở phiếu khác): "Chưa ghi mã. 353233610513184 đã có trong kho. Kiểm tra nguồn hàng trước khi nhận." Quét mã đã nhận ở lần trước của chính phiếu: "đã nhận ở lần nhận trước của phiếu này" | K | PASS · [ảnh](../evidence/screens/09-w-known-in-stock.png) |
| **Số máy trùng do phiên khác nhận cùng lúc.** PO-…-66162426: quét 352242016224431 và 352747979255004; trong lúc đó một phiên kho khác nhận 352242016224431 theo PO-…-C61202FC; bấm Xác nhận. Máy chủ từ chối, database không thêm phiếu nhận. Trang tô đỏ mã trùng, nêu phiếu đã nhận mã đó, nút "Bỏ 1 mã trùng để xác nhận" bị khóa. Bỏ mã, quét máy khác → **Xác nhận nhận 4 sản phẩm**: database có phiếu nhận GR-…-CFB9F634, 4/7 | K | PASS · [bị từ chối](../evidence/screens/09-w-dup-refused.png) · [sau khi bỏ mã](../evidence/screens/09-w-dup-fixed.png) · [sau](../evidence/screens/09-w-dup-after.png) |
| **Xung đột số lượng.** PO-…-66162426: gõ 2 sạc (còn 2) và quét 1 máy; phiên khác nhận 1 sạc; bấm Xác nhận. Máy chủ từ chối vượt phần còn, không ghi gì. Trang đọc lại phiếu, giữ mã đã quét, cột Đã nhận lên 3, dòng sạc "Vượt phần còn 1", câu báo "Phiếu vừa được nhận ở phiên khác…". Sửa thành 1 → **Xác nhận nhận 2 sản phẩm**: phiếu `received` | K | PASS · [ảnh](../evidence/screens/09-w-conflict.png) |
| **Mất phản hồi.** PO-…-09B5691A qua proxy cắt phản hồi: phiếu báo "Chưa rõ kết quả… Bấm Gửi lại: cùng nội dung nên máy chủ nhận ra lần gửi trước", nội dung khóa, nút **Gửi lại · nhận 5 sản phẩm**. Database lúc đó: 1 phiếu nhận. Bấm Gửi lại: vẫn 1 phiếu nhận, phiếu `received`. Ảnh chụp ở khung 1266×728, cỡ phiếu khi màn 1366×768 | K | PASS · [chưa rõ](../evidence/screens/09-w-lost.png) · [sau khi gửi lại](../evidence/screens/09-w-lost-retried.png) |
| **Chủ duyệt, bấm hai lần liền.** PO-…-33BF2979 (25 sản phẩm, 152.750.000 ₫): bấm đúp **Duyệt phiếu · 25 sản phẩm**. Database: `approved`, đúng 1 sự kiện `approve_purchase`. Trang chọn sẵn phiếu nháp kế tiếp | O | PASS · [trước](../evidence/screens/09-w-approve-before.png) · [sau](../evidence/screens/09-w-approve-after.png) |
| **Kho lập phiếu.** Tìm "iphone 17e" → thêm; tìm "power20" → thêm; 4 × 14.500.000 ₫ và 10 × 450.000 ₫ → **Tạo phiếu nháp · 14 sản phẩm**. Database: PO-…-2274F4CC `draft`, hai dòng đúng số lượng và giá. Trang chuyển sang Chờ duyệt, chọn phiếu mới; kho thấy số lượng, không thấy giá | K | PASS · [kết quả tìm](../evidence/screens/09-w-create-results.png) · [phiếu](../evidence/screens/09-w-create-filled.png) · [sau](../evidence/screens/09-w-create-after.png) |
| **Chủ lập rồi duyệt.** Chủ thêm iPhone 17e và cáp 60W, bấm **Dùng** giá lô gần nhất, tạo PO-…-97AC22B9 (7 sản phẩm, 16.840.000 ₫) rồi duyệt ngay | O | PASS · [gợi ý giá](../evidence/screens/09-w-create-owner.png) |
| **Quyền.** Qua API: kho duyệt phiếu 403; chủ nhận hàng 403; nhân viên đơn đọc `purchases` 403; trạng thái phiếu không đổi. Kho đọc không có `unitCostVnd`; trang kho không có ký hiệu ₫ (cũng có trong `--purchases`) | K, O, D | PASS |
| **Công việc kho → Nhập hàng.** Ô Nhập hàng, tìm 35228A90: "còn 2/15", "Đủ 5", "Còn 2/10"; **Nhận tiếp ở Nhập hàng** mở đúng phiếu, focus ở nút **Nhận tiếp · còn 2** | K | PASS · [Công việc kho](../evidence/screens/09-from-kho-home.png) · [trang mở ra](../evidence/screens/09-from-kho-home-opened.png) |
| **Tổng quan → Nhập hàng.** Chủ bấm "Duyệt phiếu nhập · PO-…-2274F4CC": trang mở đúng phiếu, focus ở **Duyệt phiếu · 14 sản phẩm** | O | PASS · [ảnh](../evidence/screens/09-from-overview.png) |
| **API cũ.** API chạy mã trước D21 (cổng 18574): "Cần cập nhật API cho Nhập hàng", không hiện phiếu, các ô "—", nút Tạo phiếu nhập tắt (cũng có trong `--purchases`) | K | PASS · [ảnh](../evidence/screens/09-old-api.png) |
| **1366×768 (125%).** Chủ và kho: mọi cột của danh sách hiện đủ, mã phiếu không bị cắt (`--purchases` kiểm cả hai vai trò). Chi tiết hiện ba số, đầu bảng dòng hàng và nút ở chân; các dòng sau phải cuộn trong chi tiết | O, K | PASS · [chủ](../evidence/screens/09-owner-1366.png) · [kho](../evidence/screens/09-kho-1366.png) |
| **1000×700.** Trang xếp chồng: danh sách chiếm hết bề ngang. Chọn phiếu thì mở chi tiết, có nút "← Danh sách" và nút **Nhận hàng · 1 sản phẩm** ở chân (`--purchases` cũng kiểm ở cỡ này) | K | PASS · [danh sách](../evidence/screens/09-1000-list.png) · [chi tiết](../evidence/screens/09-1000-detail.png) |
| **Phiếu nhận hàng ở cỡ mặc định.** PO-…-F39D3328: quét 1 IMEI cho iPhone 17e, gõ 2 sạc. Thẻ mã hiện dưới dòng máy, dòng sạc vẫn thấy trọn, ghi "Còn thiếu 2 sau lần này"; ba số 3 / 3 / Vẫn mở. Không gửi | K | PASS · [ảnh](../evidence/screens/09-receive-form.png) |
| **Phiếu đã nhận đủ mà còn mở (D23).** Trên bản sao: PO-…-0DFE09A5 (1/1, `approved`) và PO-…-6A73B279 (2/2, `part_received`). Hai phiếu nằm cuối hàng đợi, cột Chờ từ ghi "Đủ hàng · chưa đóng", nhãn "Đủ hàng, chưa đóng". Câu báo nói "Không cần nhận thêm", không có nút nhận. Lúc chụp ảnh cuối, ô ghi 27 phiếu, "23 chưa nhận · 2 nhận dở · 2 đủ, chưa đóng"; Công việc kho ghi 25 phiếu chờ nhận | O, K | PASS · [kho](../evidence/screens/09-kho-unclosed.png) · [chủ](../evidence/screens/09-owner-unclosed.png) · [Công việc kho](../evidence/screens/09-kho-home.png) |
| DPI 100/150/200%, tương phản cao, nhân viên kho thật dùng máy quét thật | | **CHƯA CHẠY** |

## Bộ kiểm tự động

Tất cả chạy trên DLL cuối DC7F014C, với API thử 18572 và bản sao. Kết quả đầy đủ ở [09-checks.json](../evidence/09-checks.json).

- **Build.** Cả solution Release `--no-incremental`: 0 lỗi, 0 cảnh báo. Bộ UxChecks build cùng DLL. `packages.lock.json` không đổi.
- **`--purchases` (mới): 50/50.** Bộ kiểm chỉ đọc cho chủ và kho, gồm:
  - mọi phiếu của mọi hàng đợi: hàng đợi, nút, từng dòng và số còn đều khớp máy chủ;
  - giá nhập chỉ chủ thấy;
  - phiếu đã nhận đủ mà còn mở được ghi riêng (D23);
  - ở 1366×768 các cột hiện đủ;
  - phiếu nhận và phiếu lập được điền nhưng không gửi;
  - phần tìm lại mã trùng (D22) chỉ đọc;
  - 1000×700 xếp chồng;
  - nhân viên đơn và nội dung không có trang;
  - API cũ hiện "Cần cập nhật API".
- **Bản build đột biến (cố ý gài lỗi để thử bộ kiểm).** Mỗi lỗi gài đều bị bắt:
  - Ngưỡng ẩn cột cũ và bỏ phần từ chối mã đã nhận ở lần trước: trượt 3 kiểm.
  - Bỏ phần nhận ra phiếu đủ hàng mà còn mở: trượt đúng 2 kiểm `received-but-open-flagged`.
  - Mã nguồn và DLL của bộ kiểm đã khôi phục sau mỗi lần thử.
- **Các bộ UxChecks khác:**

  | Bộ | Kết quả |
  |---|---|
  | trade-ins | 43/43 |
  | care | 43/43 |
  | lot-selection | 39/39 |
  | returns | 37/37 |
  | refunds | 21/21 |
  | payments | 17/17 |
  | stock-counts | 29/29 |
  | order-queue | 68/68 |
  | overview-dialogs | 31/31 |
  | products | 52/52 |
  | full | 343/343 |

  Lượt đầu, lot-selection trượt 6 kiểm bấm tiêu đề cột, còn overview-dialogs, products và full dừng vì cửa sổ thử mất foreground. Lúc đó Claude đang chạy lệnh song song. Chạy lại riêng các bộ đó khi máy rảnh thì đạt hết; bảng ghi kết quả lượt cuối.
- **Smoke.** Mặc định 35/35, redesign 60/60, vai trò 16/16, kho 13/13. Bản exe đã publish chạy smoke vai trò: 16/16.
- **RegressionChecks:** 6/6.

## Lỗi tìm thấy khi ghi thật và chụp ảnh, đã sửa

- **Máy chủ từ chối số máy trùng mà trang chỉ nói chung chung.** Câu báo của máy chủ không nêu mã, nên người nhận phải tự dò từng mã. Nay trang đọc lại, tô đỏ mã trùng, nêu phiếu đã nhận nó và khóa nút đến khi bỏ mã (D22). Bỏ mã trùng thì câu báo lỗi tự mất.
- **Ở 1366 (125%), cột "Chờ từ" của danh sách bị cắt.** Ngưỡng ẩn cột Hàng thấp hơn tổng độ rộng tối thiểu của các cột. Nay một cột chỉ hiện khi mọi cột đang hiện đủ chỗ; khi cột Hàng ẩn, dòng phụ dưới mã phiếu ghi hàng thay cho nhà cung cấp. `--purchases` kiểm điều này ở 1366 cho cả hai vai trò.
- **Ở 1920 và 1366, bảng dòng hàng của phiếu bị đẩy xuống dưới thanh bước và câu nhắc,** dòng thứ hai bị cắt nửa. Nay bảng dòng hàng đứng ngay sau ba số; thanh bước xuống dưới bảng. Kho bỏ câu nhắc "Đã nhận 13/15…" trùng với ba số và nút "Nhận tiếp · còn N".
- **Dòng phụ kiện đứng trước dòng máy** trong phiếu nhận, trong khi ô quét làm việc với dòng máy. Nay dòng máy đứng trước ở cả phiếu nhận và chi tiết phiếu.
- **Sau xung đột, câu báo lỗi vẫn còn khi người nhận đã sửa số.** Nay mọi chỉnh sửa xóa câu báo, trừ khi còn mã bị máy chủ từ chối.
- **Câu "Đã ghi … cho iPhone 17e" màu xanh vẫn còn sau khi gửi thất bại hay mất phản hồi.** Nay xóa khi bấm gửi.
- **Nhận đủ phiếu thì trang chuyển sang Đã nhận đủ,** kho phải quay lại hàng đợi để làm phiếu kế. Nay trang ở lại Chờ nhận hàng và chọn sẵn phiếu kế tiếp, như khi chủ duyệt.
- **Gợi ý "Lô gần nhất 14.500…" của chủ bị cắt.** Gợi ý nay chạy dưới ô số lượng và ô giá, nút Dùng đứng ngay sau chữ.
- **Với API cũ, nút Tạo phiếu nhập vẫn bấm được nhưng không làm gì.** Nay tắt.
- **Phiếu nhận hàng ở cỡ mặc định cắt dòng cuối sau mã quét đầu tiên.** Thẻ mã đã quét làm dòng máy cao thêm, dòng phụ kiện bị đẩy khuất, phải cuộn. Nay phiếu mở ra chừa sẵn chỗ cho một hàng thẻ mã dưới mỗi dòng máy (vẫn trong giới hạn màn hình).
- **Phiếu đã nhận đủ mà còn mở nằm trong việc của kho** ([D23](../decisions.md)). Trang xếp chúng gần đầu hàng đợi (thứ 2 và 3), vì lần nhận cuối của chúng đã cũ. Câu báo ghi "Phiếu đã đổi trạng thái. Bấm Làm mới.", mà làm mới không đổi được gì. Công việc kho đếm theo trạng thái nên tính cả hai là phiếu cần nhận, dù hai phiếu không còn gì để nhận. Nay trang ghi "Đủ hàng, chưa đóng" và xếp chúng cuối. Ô ghi riêng "2 đủ, chưa đóng". Câu báo nói "Không cần nhận thêm". Công việc kho không tính hai phiếu này. `--purchases` kiểm điều này cho cả hai vai trò.
- **Dữ liệu thử lệch trên bản sao, không phải lỗi giao diện hay máy chủ.** Hai phiếu nháp cũ (CONC-…) ghi "Đã nhận 1, Còn 0" khi đang chờ duyệt. Hai phiếu khác đã nhận đủ mà còn mở. Cả bốn phiếu do tệp fixture của một đợt trước sửa thẳng trạng thái trên bản sao; tệp đó có chốt chỉ chạy trên `botzone_baseline_test_claude_ux`. Biên bản trước ghi nhầm rằng bài kiểm đồng thời đã ghi thẳng: bài đó dùng lệnh thật, và các phiếu của nó đều đã nhận đủ.

## Chưa chạy

- DPI 100/150/200% và tương phản cao. Mới kiểm ở 125%.
- Nhân viên kho thật dùng máy quét mã vạch thật. Lượt chạy thật gửi mã như máy quét (gõ rồi Enter), không dùng thiết bị thật.
- Phiếu có hơn 1.000 thiết bị trong kho: phần kiểm "đã có trong kho" lúc quét dựa trên danh sách thiết bị của trang tra cứu (giới hạn 1.000). Máy chủ vẫn kiểm mọi mã khi gửi, và phần đọc lại (D22) tìm trong mọi phiếu nhập.
- Hủy phiếu nháp hoặc phiếu đã duyệt chưa nhận: máy chủ chưa có lệnh. Xem câu hỏi 3.
- Kiểm thử tích hợp (`IntegrationTests`) không chạy lại; đợt này không đổi lệnh nào.

## Điểm tự chấm

| Tiêu chí | Trọng số | Codex | Claude | Vì sao chưa 5 |
|---|---|---|---|---|
| Luồng và bàn giao | 30 | 2 | **5** | Chủ thấy dòng hàng và giá trước khi duyệt; kho biết đặt, đã nhận, còn của từng dòng; nhận nhiều lần, xung đột, trùng số máy và mất phản hồi đều có đường ra; Công việc kho và Tổng quan mở đúng phiếu. Chủ chưa từ chối hay hủy được phiếu (máy chủ không có lệnh), ngoài phạm vi dòng 7 |
| Dễ dùng | 25 | 2 | 4 | Chưa có nhân viên kho thật dùng máy quét thật. Ở 1366×768, bảng dòng hàng của chi tiết chỉ hiện dòng đầu, phải cuộn |
| Thông tin và quyền | 15 | 2 | **5** | Dòng, đã nhận, còn và lần nhận do máy chủ trả; quyền giữ nguyên; giá nhập chỉ chủ đọc |
| Thẩm mỹ | 15 | 3 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | chưa xác minh | 4 | Đã thử mất phản hồi, xung đột, trùng số máy, vượt số, ba lệnh bị từ chối quyền và API cũ. Có ↑↓, Ctrl+F, F5, Enter để ghi mã, Ctrl+V dán danh sách, Ctrl+Enter gửi, Esc đóng. Chỉ kiểm ở 125% |
| Trực quan hóa | 5 | 2 | 4 | Thanh tiến độ trong danh sách, thanh bước, ba số trước và sau lần nhận, diễn biến |

**89/100**, trên mốc PASS 85.

## Câu hỏi cho Khang

1. **09 có đạt không?** Nếu chưa, chỉ ra màn hình hoặc bước cần sửa.
2. **D21, D22, D23.** Claude đã dùng đề xuất của mình theo D20: mở rộng đường đọc `purchases`; để trang tự đọc lại khi máy chủ từ chối số máy trùng; và ghi riêng phiếu đã nhận đủ mà còn mở thay vì coi là việc của kho. Nếu Khang không đồng ý phần nào, Claude hoàn nguyên phần đó.
3. **Hai thay đổi máy chủ chưa làm, cần Khang duyệt.** Đây là đổi logic nghiệp vụ nên Claude không tự làm (lần thử thêm bị chặn quyền, không có gì được ghi):
   - Lệnh `cancel_purchase`: chủ từ chối phiếu nháp, hoặc hủy phiếu đã duyệt mà chưa nhận lần nào; lý do ghi vào nhật ký. Hiện phiếu nháp sai chỉ có thể để đó.
   - Câu báo `DUPLICATE_IDENTIFIER` nêu mã bị trùng. Trang đã tự tìm lại được (D22), nhưng câu báo của máy chủ vẫn chung chung với mọi nơi khác dùng nó.
4. **Đợt kế.** Claude đề xuất 17 Báo cáo (roadmap dòng 8), theo thứ tự bảng.
5. **D13, dữ liệu cũ trên `botzone`.** Vẫn chờ kết quả câu 1 trong [14-d13-stale-quarantine.sql](../evidence/14-d13-stale-quarantine.sql). Claude không chạy câu nào trên `botzone`.

## Để xem trên máy của Khang

Đã publish ra `artifacts/admin/win-x64`; lúc đó exe không chạy. DLL `BotZone.Admin.WinForms.dll` DC7F014C… trùng bản build đã kiểm; exe 485805A1…. Không lock file nào đổi. Nếu Khang đang mở exe cũ, đóng rồi mở lại.

Trang Nhập hàng cần API chạy từ mã nguồn hiện tại (D21). API ở cổng 5080 đang chạy mã cũ: trang sẽ báo "Cần cập nhật API cho Nhập hàng" và không hiện phiếu. Có hai cách:

- Dùng API thử `http://127.0.0.1:18572` (bản sao `botzone_baseline_test_claude_ux`): ở màn đăng nhập của bản exe, đổi ô địa chỉ API thành địa chỉ này. Nếu máy đã khởi động lại: mở Docker Desktop, rồi chạy `bash C:/Users/khang/AppData/Local/Temp/claude/s/489210945362/scratchpad/api.sh` bằng Git Bash. Bản sao có sẵn: PO-…-F39D3328 nhận dở 1/3 máy và 2/6 sạc; PO-…-35228A90 nhận dở 13/15; PO-…-33BF2979 đã duyệt, chưa nhận (25 sản phẩm); PO-…-2274F4CC và PO-…-5C229FEF chờ chủ duyệt.
- Build và chạy lại API của Khang từ mã nguồn hiện tại. Database `botzone` cần chạy `scripts/migrate-ef.ps1` trước, vì migration `StockAdjustmentDecisionNote` của đợt 10 ([D10](../decisions.md)). D21 không thêm migration.
