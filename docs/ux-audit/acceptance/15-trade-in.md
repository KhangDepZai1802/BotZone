# 15 · Thu cũ & số dư · ĐÃ NGHIỆM THU 07/12/2026 ([D20](../decisions.md))

07/12/2026. Đợt 15 theo roadmap dòng 5, finding F15 của Codex. Biểu mẫu kiểm định cũ luôn gửi danh sách ảnh rỗng, nhưng máy chủ đòi ít nhất một ảnh cho kiện gửi từ xa. Vì vậy kho không thể kiểm định máy khách gửi từ xa, và hồ sơ không bao giờ tới bước báo giá. Thư viện nội dung chỉ tải ảnh công khai, không dùng được cho ảnh bằng chứng. Codex chấm baseline 33/90 điểm có bằng chứng. Theo [D18](../decisions.md), Claude dùng đề xuất của mình cho các câu hỏi của đợt; các đề xuất đã dùng ghi ở [D19](../decisions.md).

Không đổi quyền, không đổi schema database, không đổi lệnh, không thêm thư viện. Ảnh tải lên qua đường `api/media` (ảnh riêng) có sẵn. Thay đổi máy chủ nằm trong `TradeInCases.cs` (mới), route `trade_ins` của `ReadService.cs` (câu đọc mới và gắn giá trần) và một dòng của `AfterSalesTradeIn.cs`. Trong `AfterSalesTradeIn.cs`, lệnh báo giá dùng chung hàm tính giá trần với đường đọc.

## Thay đổi API (D19, theo đề xuất)

| Việc | Trước | Sau |
|---|---|---|
| Đường đọc hồ sơ thu cũ | `api/admin/data/trade_ins` trả cột của `trade_in_requests`. Không có máy, lời khách khai, kết quả kiểm định, ảnh, báo giá, vận đơn hay diễn biến. Trang không biết hồ sơ đang chờ ai | Vẫn chỉ đọc, cùng route và cùng quyền (chủ, nhân viên đơn, kho; nội dung 403). Mỗi hồ sơ trả thêm từng máy: tên, phiên bản, số máy khách khai, tình trạng khách khai, lần kiểm định mới nhất (ai, lúc nào, kết quả), số lần kiểm định, ảnh của từng lần, giá đề nghị mới nhất và khách đã chọn gì, số dư đã cấp. Trả thêm mọi phiên bản báo giá (ai lập, ai duyệt, lúc nào, hạn), vận đơn hai chiều và diễn biến từ nhật ký kèm ghi chú. Riêng chủ và nhân viên đơn nhận số tiền và **giá trần** của từng máy. Kho không nhận số tiền và không thấy lý do chủ duyệt giá |
| Giá trần khi báo giá | `quote_trade_in` tự đọc bảng giá trong lệnh | Lệnh và đường đọc gọi chung `TradeInCases.Cap`: cùng quy tắc (giá theo phiên bản, nếu không có thì theo mẫu, nhân số lượng). Nhờ vậy trang biết trước khi gửi rằng báo giá có cần chủ duyệt không. Kết quả chỉ khác khi cài đặt `tradeIn` không phải một đối tượng JSON: trước đây lệnh lỗi 500, nay coi như chưa có giá trần và báo giá chờ chủ duyệt |

API thử chạy từ mã nguồn hiện tại. DLL máy chủ của nó trùng mã băm với bản build Release từ nguồn (3EF8A99F).

## Thay đổi giao diện

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView: một dòng mỗi hồ sơ với id khách, cách nhận, trạng thái. Mỗi bước mở chi tiết dạng modal, rồi biểu mẫu lệnh chung. [Trước, chủ](../evidence/screens/15-before-owner.png) · [chi tiết](../evidence/screens/15-before-detail.png) · [kho](../evidence/screens/15-before-kho.png) | Trang riêng **Thu cũ & số dư** với sáu hàng đợi: **Chờ nhận máy / Chờ kiểm định / Báo giá / Chờ khách chọn / Chờ hoàn tất / Đã xong**. Mỗi ô ghi số hồ sơ và chi tiết, ví dụ "1 tại quầy · 1 từ xa" hay "3 cần báo giá · 1 chờ duyệt". Mỗi vai trò mở thẳng hàng đợi có việc của mình, chờ lâu nhất ở trên. Danh sách ghi tên khách, máy, số máy và bước |
| Kiểm định kiện từ xa không làm được: biểu mẫu không có chỗ thêm ảnh, bấm Xác nhận thì báo "Kiện gửi từ xa cần ảnh tình trạng khi nhận." [Ảnh](../evidence/screens/15-before-inspect-error.png) | **Phiếu kiểm định** đặt lời khách khai cạnh kết quả kho (hoạt động, pin, màn hình, số máy). Khung **Ảnh tình trạng khi nhận** có nút Thêm ảnh và nhận kéo thả. Ảnh tải lên ngay dưới dạng ảnh riêng gắn hồ sơ, mỗi ảnh ghi trạng thái. Ảnh lỗi hoặc quá 5 MB bị chặn trước khi gửi; ảnh tải hỏng bấm để thử lại, bấm × để bỏ. Kết quả chọn bằng nút: hoạt động, màn hình, iCloud, số máy, loại A–D. Kiện từ xa chưa có ảnh thì không ghi được và câu nhắc nói lý do. Máy nhận tại quầy không bắt buộc ảnh, như trước |
| Báo giá: biểu mẫu chung, gõ giá từng món và ngày hết hạn; không biết giá trần, không biết báo giá có cần chủ duyệt | **Phiếu báo giá** một dòng mỗi máy: tình trạng kho kiểm, giá trần, nút **Theo giá trần**, trạng thái "Trong giá trần / Vượt trần X ₫ / Chưa có giá trần". Hạn trả lời 3/7/14/30 ngày, ghi giờ hết hạn và điều xảy ra khi quá hạn. Nút ghi đúng việc: "Gửi báo giá 6.500.000 ₫" hay "Gửi chủ duyệt 7.000.000 ₫" |
| Chủ duyệt: chọn "Báo giá vN" trong danh sách tra cứu, không thấy giá và giá trần | Hồ sơ chờ chủ duyệt nằm trong hàng đợi Báo giá với nhãn **Chờ chủ duyệt giá**; ô Báo giá ghi số hồ sơ chờ duyệt. Ba số **Báo giá v1 / Giá trần / Hạn trả lời**, câu nói khách sẽ thấy gì, ghi chú soạn sẵn và **Duyệt báo giá v1** |
| Cấp số dư: chọn từng món và dòng báo giá trong tra cứu, mỗi món một lần | **Cấp số dư 6.300.000 ₫** cấp một lần cho mọi máy khách đồng ý. Máy khách từ chối hiện "Trả lại khách", kho trả tại quầy hoặc nhân viên đơn gửi kiện trả |
| Không thấy ảnh, kết quả kiểm định hay các phiên bản báo giá | **Thanh bước** (Nhận máy → Kiểm định → Báo giá → Khách chọn → Cấp số dư hoặc Trả lại), bảng **khách khai / kho kiểm**, **ảnh kho chụp** (bấm xem lớn, ←/→, Esc) và **Diễn biến**, mới nhất ở trên, mỗi bước có người làm, giờ và ghi chú |
| Kiện gửi về và gửi trả không có trạng thái riêng | Trạng thái kiện trong hồ sơ. Kiện gửi trả ghi **Đã gửi / Khách đã nhận / Sự cố**; sự cố đưa hồ sơ sang ngoại lệ, kiện có tin lại thì tiếp tục, chủ đóng ngoại lệ |
| Công việc kho mở biểu mẫu chung cho hồ sơ thu cũ, với biểu mẫu kiểm định gửi ảnh rỗng | Mục Thu cũ ở **Công việc kho** ghi máy, cách nhận, vận đơn và bước; nút mở đúng hồ sơ ở trang Thu cũ, ví dụ "Kiểm định ở Thu cũ" |
| API chưa có D19 | Trang nhận ra đường đọc cũ, không hiện hồ sơ, các ô ghi "—" và nói cần chạy lại API từ mã nguồn hiện tại. [Ảnh](../evidence/screens/15-old-api.png) |

[Sau, chủ 1920](../evidence/screens/15-owner.png) · [chủ 1366](../evidence/screens/15-owner-1366.png) · [nhân viên đơn báo giá](../evidence/screens/15-staff-quote.png) · [sau khi báo giá](../evidence/screens/15-staff-after-quote.png) · [kho 1366](../evidence/screens/15-kho-1366.png) · [phiếu kiểm định trống](../evidence/screens/15-kho-inspect-empty.png) · [phiếu kiểm định có ảnh](../evidence/screens/15-kho-inspect.png) · [sau khi ghi](../evidence/screens/15-kho-after.png) · [ảnh kho chụp](../evidence/screens/15-photos.png) · [diễn biến](../evidence/screens/15-history.png) · [xem ảnh lớn](../evidence/screens/15-photo-viewer.png) · [Công việc kho](../evidence/screens/15-from-kho-home.png) · [Công việc kho 1366](../evidence/screens/15-from-kho-home-1366.png) · [1000×700](../evidence/screens/15-1000-detail.png)

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ. "Sau" là lượt chạy thật trên bản sao.

| Tác vụ | Trước | Sau |
|---|---|---|
| Kho nhận máy tại quầy hoặc xác nhận kiện tới | Chọn dòng → mở chi tiết → chọn tác vụ → biểu mẫu chung, gõ ghi chú → Xác nhận | Trang mở sẵn Chờ nhận máy, hồ sơ đầu đã chọn → ghi chú soạn sẵn → **Nhận 1 máy** hoặc **Xác nhận kiện đã đến**: **2 lần bấm** |
| Kho kiểm định kiện gửi từ xa | **Không làm được**: máy chủ từ chối vì không có ảnh | Chờ kiểm định → chọn hồ sơ → **Kiểm định iPhone 14** → **Thêm ảnh** (chọn nhiều ảnh một lần) → 5 lựa chọn, gõ % pin → **Ghi kết quả kiểm định**: 10 lần bấm, chọn tệp và gõ pin |
| Nhân viên đơn báo giá trong giá trần | Biểu mẫu chung, gõ giá từng món, gõ ngày hết hạn; không biết có cần chủ duyệt | Báo giá mở sẵn → chọn hồ sơ → **Lập báo giá** → **Theo giá trần** → **Gửi báo giá 6.500.000 ₫** (hạn 7 ngày chọn sẵn): 4 lần bấm |
| Chủ duyệt giá vượt trần | Chọn phiên bản trong tra cứu, gõ lý do; không thấy giá | Báo giá mở sẵn → chọn hồ sơ có nhãn Chờ chủ duyệt giá (đã chọn sẵn nếu chờ lâu nhất) → ghi chú soạn sẵn → **Duyệt báo giá v1**: 2–3 lần bấm |
| Nhân viên đơn cấp số dư | Mỗi món: chọn món, chọn dòng báo giá, xác nhận | Chờ hoàn tất → chọn hồ sơ → **Cấp số dư 6.300.000 ₫**: 2 lần bấm cho mọi máy khách đồng ý |
| Trả máy khách từ chối | Biểu mẫu chung | Tại quầy, kho: chọn hồ sơ → ghi chú → **Trả máy cho khách**: 3 lần bấm. Từ xa, nhân viên đơn: chọn hồ sơ → trạng thái kiện → ghi chú → nút theo trạng thái: 3–4 lần bấm |

## Kiểm chứng

Mọi lượt ghi là lệnh thật bằng nút thật trên bản sao `botzone_baseline_test_claude_ux`, sau đó đọc lại database. Dữ liệu thử được tạo bằng lệnh thật qua API: khách demo gửi yêu cầu thu cũ và chọn đồng ý/từ chối từ phía web; kho, nhân viên đơn và chủ đi các bước tới điểm cần thử; chủ lưu bảng giá trần (iPhone 13 4,5 triệu, iPhone 14 6,5 triệu, iPhone 15 9 triệu, AirPods Pro 3 2,5 triệu). DLL cuối là CDE5F64D. Xung đột, mất phản hồi khi kiểm định, ảnh và cửa sổ ảnh, khung 1000×700 và trang mở từ Công việc kho chạy trên DLL cuối. Kiểm định E3437457 kèm 3 ảnh và báo giá 6.500.000 ₫ chạy trên hai bản ngay trước (5A357D79 và bản kế tiếp). Hai bản này chỉ khác bản cuối ở chữ: dòng phụ của ô hàng đợi, Công việc kho, chú thích ảnh và câu báo xung đột. Các lượt ghi khác chạy trên các bản build trong đợt; lỗi thấy ở các lượt đó ghi ở mục "Lỗi tìm thấy".

Vai trò: O chủ cửa hàng, D nhân viên đơn, K kho, C nội dung.

| Ca | Vai trò | Kết quả |
|---|---|---|
| **Kiểm định kiện từ xa.** E3437457: Thêm 3 ảnh → mỗi ảnh "Đã tải lên" → chọn kết quả → **Ghi kết quả kiểm định**. Database: 1 lần kiểm định (trầy xước, pin 87%, loại B, iCloud đã gỡ, số máy khớp), 3 ảnh riêng gắn lần kiểm định, hồ sơ `inspected`, sang Báo giá | K | PASS · [phiếu](../evidence/screens/15-kho-inspect.png) · [sau](../evidence/screens/15-kho-after.png) |
| **Kiểm định kiện từ xa, hai máy.** 6D482767 (iPhone 15 và AirPods Pro 3): 4 ảnh cho máy đầu, 1 ảnh cho máy sau. Hồ sơ `inspected` khi đủ hai máy, ảnh hiện đúng máy | K | PASS |
| **Ảnh không hợp lệ.** Tệp không phải ảnh ("Không phải ảnh JPG, PNG") và ảnh 10 MB ("quá 5 MB") bị chặn trước khi gửi; nút Ghi tắt, câu nhắc "2 ảnh chưa tải lên được. Bấm vào ảnh để thử lại, hoặc bấm × để bỏ." Bỏ hai ảnh thì ghi được | K | PASS · [ảnh](../evidence/screens/15-w-photo-errors.png) |
| **Kiện từ xa chưa có ảnh.** Nút Ghi tắt, câu nhắc nói cần ít nhất một ảnh tình trạng khi nhận (cũng có trong `--trade-ins`) | K | PASS · [ảnh](../evidence/screens/15-w-photo-missing.png) |
| **Máy chủ chặn ảnh sai hồ sơ.** Gửi `inspect_trade_in` qua API với ảnh riêng gắn hồ sơ khác: 409 "Ảnh bằng chứng không thuộc hồ sơ nguồn."; không có ảnh: 400 "Kiện gửi từ xa cần ảnh tình trạng khi nhận." Số lần kiểm định và trạng thái hồ sơ không đổi | K | PASS |
| **Tại quầy giữ hành vi cũ.** E466283A: kiểm định không ảnh, hồ sơ `inspected` | K | PASS · [ảnh](../evidence/screens/15-w-store-inspect.png) |
| **Nhận máy.** 5327D1FE tại quầy: ghi chú soạn sẵn → **Nhận 1 máy**, hồ sơ `received`. 9400A086 từ xa: **Xác nhận kiện đã đến**, hồ sơ `received`, vận đơn gửi về `delivered` | K | PASS · [tại quầy](../evidence/screens/15-w-receive.png) · [từ xa](../evidence/screens/15-w-remote-receive.png) |
| **Báo giá trong giá trần.** 6D482767: 8.500.000 + 2.000.000 ₫, v1 do nhân viên đơn lập và có hiệu lực ngay (`approved_by` là nhân viên đơn). Trên bản gần cuối, E3437457: **Theo giá trần** → **Gửi báo giá 6.500.000 ₫**: v1, có hiệu lực ngay, hạn 14/12, hồ sơ sang Chờ khách chọn | D | PASS · [6D482767](../evidence/screens/15-w-quote-within.png) · [E3437457](../evidence/screens/15-staff-quote.png) |
| **Báo giá vượt trần.** 76011264: 7.000.000 ₫, trần 6.500.000 ₫; phiếu ghi "Vượt trần 500.000 ₫", nút **Gửi chủ duyệt 7.000.000 ₫**. Database: v1, chưa duyệt. Hồ sơ nằm ở Báo giá với nhãn Chờ chủ duyệt giá | D | PASS · [ảnh](../evidence/screens/15-w-quote-above.png) |
| **Chủ duyệt.** 76011264: bấm Duyệt khi chưa có ghi chú → trang chặn, nói lý do, không gửi lệnh. Chọn ghi chú soạn sẵn → **Duyệt báo giá v1**: `approved_by` là chủ, hồ sơ sang Chờ khách chọn | O | PASS · [chưa ghi chú](../evidence/screens/15-w-approve-no-note.png) · [trước](../evidence/screens/15-w-approve.png) |
| **Báo giá hết hạn, báo giá lại.** FF9C5824: v1 hết hạn nằm ở Báo giá với "Báo giá hết hạn". Chủ **Lập báo giá mới**, chọn 30 ngày: v2, hạn 06/01/2027 (30 ngày trừ 15 phút, trong giới hạn 30 ngày của máy chủ) | O | PASS · [hết hạn](../evidence/screens/15-w-expired.png) · [phiếu](../evidence/screens/15-w-requote.png) |
| **Cấp số dư, bấm hai lần liền.** 8870E6D9 (khách đồng ý iPhone 13, từ chối iPhone 14): **Cấp số dư 6.300.000 ₫** bấm hai lần liền. Database: đúng 1 dòng `store_credit_entries` 6.300.000 ₫. Máy từ chối chờ trả | D | PASS · [trước](../evidence/screens/15-w-finalize.png) · [sau](../evidence/screens/15-w-finalize-after.png) |
| **Kho trả máy tại quầy.** 8870E6D9: **Trả máy cho khách** → máy `returned`, hồ sơ `completed` | K | PASS · [trước](../evidence/screens/15-w-return.png) · [sau](../evidence/screens/15-w-returned.png) |
| **Gửi trả kiện từ xa.** 91E5DC0E (khách từ chối): **Ghi đã gửi kiện** → vận đơn `in_transit`; **Ghi khách đã nhận kiện** → `delivered`, hồ sơ `returned` | D | PASS · [đang gửi](../evidence/screens/15-w-ship.png) · [đã nhận](../evidence/screens/15-w-shipped.png) |
| **Ngoại lệ vận đơn.** EF7F9A03: kiện báo sự cố → nhân viên đơn **Kiện tiếp tục vận chuyển** → chủ **Đóng ngoại lệ**, hồ sơ về `requested` | D, O | PASS · [trước](../evidence/screens/15-w-resolve.png) · [sau](../evidence/screens/15-w-resolved.png) |
| **Mất phản hồi khi cấp số dư.** 7951B009 qua proxy cắt phản hồi: trang báo chưa rõ kết quả và bấm lại vẫn an toàn. Bấm lại: máy chủ trả kết quả đã lưu. Database: đúng 1 dòng số dư 5.200.000 ₫ | D | PASS · [chưa rõ](../evidence/screens/15-lost.png) · [sau khi bấm lại](../evidence/screens/15-lost-retried.png) |
| **Mất phản hồi khi ghi kiểm định, DLL cuối.** B7771AA7 kèm 2 ảnh, qua proxy cắt phản hồi: phiếu báo "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Bấm ghi lần nữa với cùng nội dung vẫn an toàn…", các lựa chọn giữ nguyên. Bấm lại: database có đúng 1 lần kiểm định, "trầy xước", pin 85%, 2 ảnh | K | PASS · [chưa rõ](../evidence/screens/15-lost-inspect.png) · [sau khi bấm lại](../evidence/screens/15-lost-inspect-retried.png) |
| **Xung đột, DLL cuối.** F04A1477: chủ chọn ghi chú để duyệt báo giá v2; trong lúc đó nhân viên đơn lập v3 ở phiên khác; chủ bấm **Duyệt báo giá v2**. Máy chủ chỉ cho duyệt phiên bản mới nhất nên không ghi gì: database có v1–v3, chưa bản nào được duyệt, 0 sự kiện duyệt. Trang hiện v3 (9.400.000 ₫) và báo ngay cạnh nút: "Báo giá vừa đổi sang v3 ở phiên khác nên chưa ghi gì thêm. Xem giá mới trước khi làm tiếp." | O, D | PASS · [trước](../evidence/screens/15-conflict-before.png) · [sau](../evidence/screens/15-conflict.png) |
| **Quyền.** Qua API: kho báo giá và cấp số dư, nhân viên đơn duyệt giá, kiểm định và nhận máy: cả năm 403, không ghi gì. Tài khoản nội dung đọc `trade_ins`: 403, không có trang Thu cũ. Kho đọc không có số tiền (`offeredVnd`, `capVnd`, số dư) | K, D, C | PASS |
| **Bấm khi chưa đủ.** Mỗi vai trò bấm mọi nút ghi ngay trên trang với ghi chú trống: trang chặn, nói lý do, không gửi lệnh (bộ kiểm `--trade-ins`) | O, D, K | PASS |
| **Ảnh và diễn biến.** E3437457: "Ảnh kho chụp khi kiểm định (3) · bấm để xem lớn"; bấm ảnh mở cửa sổ lớn, ←/→ chuyển ảnh, Esc đóng. Diễn biến ghi nhận kiện, kiểm định, báo giá với người làm và giờ | O | PASS · [ảnh](../evidence/screens/15-photos.png) · [xem lớn](../evidence/screens/15-photo-viewer.png) · [diễn biến](../evidence/screens/15-history.png) |
| **Công việc kho → Thu cũ.** Ô Kiểm định của Công việc kho có mục "iPhone 14 · Gửi từ xa · vận đơn … · 1 máy", bước "Chờ kiểm định"; nút **Kiểm định ở Thu cũ** mở đúng hồ sơ ở hàng đợi Chờ kiểm định với nút **Kiểm định iPhone 14** | K | PASS · [Công việc kho](../evidence/screens/15-from-kho-home.png) · [1366](../evidence/screens/15-from-kho-home-1366.png) · [trang mở ra](../evidence/screens/15-from-kho-home-opened.png) |
| **API cũ.** API chạy mã trước D19 (cổng 18574): trang báo "Cần cập nhật API cho Thu cũ", không hiện hồ sơ, các ô ghi "—" (cũng có trong `--trade-ins`) | O | PASS · [ảnh](../evidence/screens/15-old-api.png) |
| 1366×768: chủ thấy tên khách, trạng thái, câu nói khách sẽ thấy gì, ô ghi chú và nút ở chân khung; ba số và diễn biến phải cuộn | O | PASS · [ảnh](../evidence/screens/15-owner-1366.png) |
| 1000×700: danh sách và chi tiết tách hai màn, có "← Danh sách"; chân khung giữ câu nhắc và nút | O | PASS · [danh sách](../evidence/screens/15-1000-list.png) · [chi tiết](../evidence/screens/15-1000-detail.png) |
| Đường đọc `trade_ins`, 15 hồ sơ, 5 lần mỗi vai trò | O, D, K | 13–31 ms mỗi lần |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

UxChecks `--trade-ins` mới, đạt **43/43** trên DLL cuối. Bộ kiểm đăng nhập lần lượt bằng chủ, nhân viên đơn, kho và nội dung. Với ba vai trò đầu, nó mở mọi hồ sơ ở mọi hàng đợi:

- Hàng đợi và bước kế của mỗi vai trò được tính độc lập từ số liệu máy chủ (trạng thái, cách nhận, máy, báo giá, duyệt, hạn, vận đơn), không lấy từ trang. Số trên các ô khớp máy chủ. Mọi hồ sơ đều có trong danh sách; ba vai trò đọc cùng số hồ sơ.
- Mỗi máy của hồ sơ đang xem đều có trong danh sách máy, và số ảnh hiện ra bằng số ảnh máy chủ trả cho máy đó.
- Chỉ chủ và nhân viên đơn nhận số tiền. Trang kho không có số tiền hay tên khách.
- Mỗi bước ghi ngay trên trang được bấm với ghi chú trống: trang chặn, nói lý do, không gửi lệnh.
- Ở kho, phiếu kiểm định mở trên một hồ sơ đã nhận. Đưa focus lần lượt vào 14 lựa chọn không chọn lựa chọn nào. Kiện từ xa chưa có ảnh thì không ghi được. Không có lệnh hay ảnh nào được gửi khi chưa bấm.
- Tài khoản nội dung không có trang Thu cũ và nhận 403 khi đọc. Với `BOTZONE_OLD_API_URL`, trang của API cũ không hiện hồ sơ và nói cần cập nhật.

Một lần cố ý làm hỏng mã, rồi khôi phục: bỏ phần chặn tự chọn khi nhận focus trong `SegmentTabs` thì `trade-inspect-focus-does-not-choose` trượt. Mỗi nhóm tự nhảy sang lựa chọn cuối (Không lên nguồn, Nứt vỡ, Còn khóa, Không khớp, Loại D), đúng kiểu lỗi đã ghi trùng kiểm định.

Các bộ kiểm khác chạy lại trên DLL cuối: `--care` 43/43, `--returns` 37/37, `--payments` 17/17 (ba trang này cùng dùng `SegmentTabs` vừa sửa), `--refunds` 21/21, `--stock-counts` 29/29, `--order-queue` 68/68, `--lot-selection` 39/39, `--overview-dialogs` 31/31. Lần chạy đầu, `--lot-selection` trượt 6 phép bấm tiêu đề cột và `--overview-dialogs` dừng vì cửa sổ thử mất focus: Khang đang dùng máy. Chạy lại khi máy rảnh thì cả hai đạt. `--products` 52/52 và bộ đầy đủ 343/343 cũng dừng lần đầu vì lý do trên; chạy lại khi máy rảnh thì đạt trên DLL cuối. Smoke trên DLL cuối: mặc định 35/35, `--redesign-only` 60/60, `--roles-only` 16/16, `--inventory-only` 13/13. RegressionChecks ngoại tuyến 6/6. Build lại solution Release từ đầu: 0 lỗi, 0 cảnh báo, DLL vẫn là CDE5F64D. [Số liệu, mã băm và dữ liệu thử](../evidence/15-checks.json)

## Lỗi tìm thấy khi ghi thật và chụp ảnh, đã sửa

- **Bấm ghi lại sau khi mất phản hồi đã ghi kiểm định lần hai với kết quả khác.** 5327D1FE trên bản sao còn hai lần kiểm định cách nhau 4 giây: lần đầu "trầy xước" như người dùng chọn, lần sau "nguyên vẹn". Nguyên nhân: khi nút Ghi bị khóa lúc gửi, focus chuyển sang lựa chọn kế tiếp; `RadioButton` của WinForms coi việc nhận focus như một cú bấm và tự chọn lựa chọn đó. Kết quả đổi mà không ai bấm, nên lần gửi lại có nội dung khác, khóa chống trùng khác, và máy chủ ghi thêm một lần. Bộ `SegmentTabs` dùng chung nay chỉ nhận cú bấm thật hoặc phím mũi tên; phiếu kiểm định, phiếu báo giá và trang chuyển focus về nút Hủy trước khi khóa. Lỗi này cũng tiềm ẩn ở BotZone Care, Thanh toán và Trả hàng (cùng dùng `SegmentTabs`); `--care`, `--payments`, `--returns` đạt sau khi sửa. Chạy lại trên 9400A086: 1 lần kiểm định, giữ "trầy xước". [Trước khi sửa](../evidence/screens/15-lost-inspect-before-fix.png)
- **Máy chủ từ chối báo giá:** "offeredVnd phải là chuỗi số VND không âm". Phiếu gửi giá dạng số; nay gửi dạng chuỗi như máy chủ yêu cầu.
- **Ở 1366 (125%), cột Số máy bị ẩn nên danh sách mất tên máy.** Tên máy nay nằm ở dòng phụ dưới tên khách.
- **Ở 1366, ô ghi chú và nút Duyệt của chủ bị đẩy khỏi khung.** Phần quyết định nay ghim ở chân khung như BotZone Care: chữ giải thích ẩn trước, rồi ghi chú soạn sẵn.
- **Ở bước gửi kiện trả, ghi chú soạn sẵn bị ẩn ở 125% nên ô ghi chú trống và nút bị chặn.** Khi bước chỉ có một ghi chú tự nhiên, ghi chú đó điền sẵn.
- **Diễn biến ghi báo giá trong giá trần của nhân viên đơn như báo giá của chủ.** Nay ghi "có hiệu lực ngay"; báo giá vượt trần ghi "vượt giá trần, cần chủ duyệt".
- **Với API cũ, nhãn và khung chi tiết của lần đọc trước còn đọng lại.** Nay xóa và ghi "Chưa đọc được hồ sơ".
- **Ở 1920 (125%), dòng phụ của ô Báo giá bị cắt** ("1 chờ chủ du…"). Nay là "3 cần báo giá · 1 chờ duyệt"; ô Chờ nhận máy ghi "từ xa" thay "gửi từ xa". Các ảnh ghi thật chụp trước lần sửa này vẫn thấy chữ bị cắt.
- **Công việc kho ghi trạng thái máy "Chờ kiểm đị…"** và bước cuối "Trả máy" trong khi trang Thu cũ ghi "Trả lại". Nay là "Chưa kiểm" và "Trả lại".
- **Câu báo xung đột chỉ nêu tên bước.** Khi nhân viên đơn lập báo giá mới trong lúc chủ đang duyệt bản cũ, hồ sơ vẫn ở "Chờ chủ duyệt giá", nên câu "vừa chuyển sang «Chờ chủ duyệt giá»" đọc như không có gì đổi. Nay câu báo nói phiên bản mới và nhắc xem giá trước khi làm tiếp.
- **Chú thích ảnh "Ảnh kiểm định iPhone 14 2"** dễ đọc thành tên máy. Nay là "2/3 · iPhone 14, chụp 16:53 07/12".
- **Bộ kiểm mới tự báo sai:** dữ liệu kèm phép kiểm focus được đọc sau khi đã chọn kết quả nên liệt kê các lựa chọn bấm sau đó. Nay chụp đúng lúc kiểm.

## Chưa chạy

- DPI 100/150/200% và tương phản cao. Mới kiểm ở 125%.
- Nhân viên thật dùng thử.
- Kiểm thử tích hợp hậu mãi (`AfterSalesChecks.cs`) không chạy lại. Dòng đổi trong lệnh báo giá (gọi chung hàm giá trần) đã thử bằng lệnh thật: trong trần có hiệu lực ngay, vượt trần chờ chủ duyệt.
- Báo giá cho máy không có giá trần trong bảng giá: phiếu ghi "Chưa có giá trần" và chờ chủ duyệt, nhưng chưa ghi thật.
- Phía khách trên web (đồng ý, từ chối từng máy) ngoài phạm vi admin; dữ liệu thử dùng lệnh của khách qua API.
- Máy theo số lượng (không có số máy): trang có nhánh này nhưng bản sao chưa có yêu cầu nào như vậy.

## Điểm tự chấm

| Tiêu chí | Trọng số | Codex | Claude | Vì sao chưa 5 |
|---|---|---|---|---|
| Luồng và bàn giao | 30 | 1 | **5** | Kiện từ xa kiểm định được kèm ảnh riêng, đúng hồ sơ. Mỗi vai trò mở thẳng việc của mình; báo giá biết trước có cần chủ duyệt; cấp số dư một lần cho mọi máy; trả máy tại quầy hoặc gửi kiện; ngoại lệ vận đơn có đường ra. Công việc kho mở đúng hồ sơ |
| Dễ dùng | 25 | 2 | 4 | Chưa có nhân viên thật thử. Phiếu kiểm định cần 5 lựa chọn mỗi máy. Ở 1366×768 chân khung giữ ghi chú và nút, nhưng ba số và diễn biến phải cuộn |
| Thông tin và quyền | 15 | 2 | **5** | Máy, ảnh, báo giá, giá trần, vận đơn và diễn biến do máy chủ trả; quyền giữ nguyên; kho không thấy tiền hay tên khách |
| Thẩm mỹ | 15 | 3 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | chưa xác minh | 4 | Đã thử mất phản hồi hai lần, xung đột khi báo giá đổi phiên bản, năm lệnh bị từ chối quyền, ảnh lỗi và API cũ. Có ↑↓, Ctrl+F, F5, Delete/Enter trên ảnh, ←/→ và Esc ở cửa sổ ảnh. Chỉ kiểm ở 125%, chưa thử tương phản cao |
| Trực quan hóa | 5 | 2 | 4 | Thanh bước, bảng khách khai / kho kiểm, ảnh, diễn biến, thời gian còn tới hạn báo giá |

**89/100**, trên mốc PASS 85.

## Câu hỏi cho Khang

1. **15 có đạt không?** Nếu chưa, chỉ ra màn hình hoặc bước cần sửa.
2. **D19.** Claude đã dùng đề xuất của mình theo D18: mở rộng đường đọc `trade_ins` và cho lệnh báo giá dùng chung hàm giá trần. Nếu Khang không đồng ý phần nào, Claude hoàn nguyên phần đó.
3. **Đợt kế.** Claude đề xuất 09 Nhập hàng (dòng 7, phần còn lại sau 10), theo thứ tự bảng.
4. **D13, dữ liệu cũ trên `botzone`.** Vẫn chờ kết quả câu 1 trong [14-d13-stale-quarantine.sql](../evidence/14-d13-stale-quarantine.sql). Claude không chạy câu nào trên `botzone`.

## Để xem trên máy của Khang

Bản exe trong `artifacts/admin/win-x64` đã cập nhật (DLL CDE5F64D). Nếu exe đang mở, đóng rồi mở lại để thấy bản mới.

Trang Thu cũ cần API chạy từ mã nguồn hiện tại (D19). API ở cổng 5080 đang chạy mã cũ: trang sẽ báo "Cần cập nhật API cho Thu cũ" và không hiện hồ sơ. Có hai cách:

- Dùng API thử `http://127.0.0.1:18572` (bản sao `botzone_baseline_test_claude_ux`): ở màn đăng nhập của bản exe, đổi ô địa chỉ API thành địa chỉ này. Nếu máy đã khởi động lại: mở Docker Desktop, rồi chạy `bash C:/Users/khang/AppData/Local/Temp/claude/s/489210945362/scratchpad/api.sh` bằng Git Bash. Bản sao có sẵn: F04A1477 có báo giá v3 9.400.000 ₫ vượt trần 9.000.000 ₫ chờ chủ duyệt; 45584B65 kiện từ xa đã tới, chờ kho kiểm định (cần ảnh); 8C42EB5B và EF7F9A03 chờ nhận máy; 5327D1FE, E466283A, 9400A086, B7771AA7 chờ báo giá (5327D1FE còn hai lần kiểm định do lỗi đã sửa); E3437457 có 3 ảnh kho chụp, báo giá 6.500.000 ₫ chờ khách chọn; 8870E6D9 đã cấp số dư một máy và trả lại máy kia; 91E5DC0E đã gửi trả kiện.
- Build và chạy lại API của Khang từ mã nguồn hiện tại. Database `botzone` cần chạy `scripts/migrate-ef.ps1` trước, vì migration `StockAdjustmentDecisionNote` của đợt 10 ([D10](../decisions.md)). D19 không thêm migration.
