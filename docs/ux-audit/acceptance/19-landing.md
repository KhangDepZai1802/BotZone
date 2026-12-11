# 19 · Nội dung trang chủ: trang soạn có xem trước và so với trang khách xem · ĐÃ NGHIỆM THU

11/12/2026, đợt 2 của lượt rà các module giữ nguyên ([D107](../decisions.md)). Hồ sơ module: [modules/19.md](../modules/19.md). Bản rà trước khi sửa: [07-kept-review.md](../07-kept-review.md). Các đề xuất Claude tự chọn: [D116–D123](../decisions.md).

Không đổi API, đường đọc, lệnh ghi, quyền, thông báo lỗi hay cơ sở dữ liệu. Chỉ sửa client. Trang đọc thêm đường đọc công khai `/api/landing`, là đường storefront vẫn dùng, để so.

## Lỗi

- Tiêu đề trang là "Landing trang chủ".
- Chỉ soạn được một ngôn ngữ mỗi lần, đổi bằng ô chọn "Tiếng Việt / Tiếng Anh". Nửa dưới khung soạn để trống ở 1920.
- Không thấy khối sẽ trông ra sao trên trang. Muốn xem phải mở trình duyệt.
- Không biết bản nháp (r62) khác trang khách đang xem (phiên bản 6) ở đâu.
- "Lịch sử" nằm trong tab của từng khối, nhưng "Khôi phục phiên bản" thay cả trang.
- Với chủ cửa hàng (chỉ xem), nút Xuất bản có viền đậm, trông như bấm được.
- Ở 1000×720, khung soạn chỉ còn hai ô.

## Sửa

**Bố cục (D116).** Dưới tiêu đề "Nội dung trang chủ" là một dải hai nửa:

- **BẢN NHÁP:** số bản, số khối, giờ lưu và một nhãn trạng thái ("Có thay đổi chưa lưu", "Khác: 1 khối đổi nội dung", "Trùng trang khách đang xem").
- **KHÁCH ĐANG XEM:** phiên bản, giờ xuất bản, người xuất bản, và nút "Lịch sử xuất bản · 6" ở cuối dải.

Bên dưới dải, bố cục đổi theo chiều rộng:

- **Từ 1140 điểm:** ba cột. Cấu trúc trang (các khối, Lên/Xuống/Thêm/Xóa), khung soạn và khung xem trước.
- **Từ 840 điểm:** các khối vào một ô chọn kèm menu Khối.
- **Hẹp hơn:** hai tab Soạn / Xem trước.

**Khung soạn (D117).**

- Tiếng Việt và tiếng Anh nằm cạnh nhau.
- Ô nào khác trang khách đang xem thì ngay dưới có dòng "Khách đang xem: …".
- Hero và Duo có nhóm "Liên kết & hình ảnh". Các ô hiếm dùng (màu, camera, nghiêng, ánh sáng, tốc độ, góc mở) nằm trong "Thiết lập nâng cao" đóng sẵn.
- Khối Bộ sưu tập và Lợi ích không hiện ảnh, mô hình hay màu trên web. Vì vậy cả nhóm đó nằm trong một mục đóng, ghi "không hiện với khối …".
- Lỗi kiểm tra trỏ vào ô nằm trong mục đóng thì mục tự mở.

**Xem trước ngay trong app (D118).** Khung xem trước vẽ khối đang chọn theo mẫu của storefront: chữ cố định của mẫu, nút, ảnh, cỡ chữ laptop và điện thoại.

- Đổi được ba thứ: Bản nháp / Khách đang xem, Việt / Anh, Laptop / Điện thoại.
- Tiêu đề trống hiện chữ đỏ, ví dụ "Chưa có tiêu đề tiếng Anh".
- Bấm vào chữ hay ảnh trong khung thì con trỏ nhảy tới ô tương ứng.
- Đoạn ghi chú dưới khung nói phần nào soạn được, phần nào là chữ cố định của mẫu.
- Ảnh của storefront đi kèm trong admin (14 ảnh nhỏ, khoảng 650 KB), vì API không phục vụ thư mục `public/media` và `public/models`. Ảnh thư viện đọc qua `/api/media` như module 20.
- "Xem trên web ▾" vẫn mở phiên xem trước thật trên trình duyệt.

**So với trang khách xem (D119).** Trang so từng trường của từng khối, giữa bản nháp đang trên màn hình (kể cả phần chưa lưu) và `/api/landing`.

- Danh sách khối có nhãn Lỗi / Mới / Đã đổi / Đổi chỗ.
- Khối mà bản nháp đã bỏ nhưng khách vẫn thấy nằm ở nhóm riêng, có nút "Đưa lại vào bản nháp".
- Mục "Khác trang khách đang xem" dưới khung xem trước liệt kê từng trường: giá trị khách đang thấy gạch ngang, bản nháp ở dưới. Đường dẫn và mã sản phẩm đổi thành tên.
- Trên bản sao: bản nháp khác phiên bản 6 đúng một trường, mô hình 3D của khối Duo ("Duo — tương thích bản cũ" thành "Thư viện · duo-illustration.glb").

**Xuất bản (D120).**

- Nút chỉ bấm được khi có gì để xuất bản.
- Hộp xác nhận liệt kê những gì khách sẽ thấy đổi. Nút trong hộp ghi "Xuất bản phiên bản 7".

**Lịch sử cho cả trang (D121).** "Lịch sử xuất bản" là một hộp riêng, mở từ dải trên.

- Đầu hộp nói rõ khôi phục áp dụng cho cả trang và thay luôn bản nháp.
- Phiên bản khách đang xem có nhãn riêng.
- Nút khôi phục chỉ bật sau khi anh/chị tự chọn một phiên bản, và ghi "Khôi phục phiên bản 5 cho cả trang".
- Câu bên dưới nói phiên bản nào thay phiên bản nào, và khác biệt nào của bản nháp sẽ mất.
- Enter không khôi phục. Có thay đổi chưa lưu thì khóa khôi phục.

**Chủ cửa hàng chỉ xem (D122).**

- Không có nút ghi nào: Lưu nháp, Xuất bản, Lên/Xuống/Thêm/Xóa, Về mặc định, Khôi phục.
- Ô chữ chỉ đọc nhưng vẫn chép được.
- Vẫn xem trước, so với trang khách xem, mở "Xem trên web" và xem lịch sử.

**Lỗi tìm thấy khi soát ảnh và kiểm (D123).** Có mười lỗi, chín ở trang 19 và một ở phần kiểm của module 23. Lỗi đáng kể nhất: sau Thêm khối hay Lên/Xuống, lần lưu ô kế tiếp có thể ghi vào khối cũ ở vị trí đó. Lỗi thứ hai: hộp lịch sử cũ chọn sẵn phiên bản đang hiện, và Enter khôi phục ngay.

## Giữ nguyên

- Đường đọc `api/admin/landing`, `api/admin/lookups`, danh sách ảnh và mô hình của thư viện.
- Lệnh `save_landing`, `publish_landing`, `restore_landing`, `preview_landing` và khóa chống gửi trùng.
- Quy tắc kiểm tra trước khi lưu. Bản nháp không đổi trang khách xem cho tới khi xuất bản.
- Đường từ module 20 (Ảnh & tài nguyên) mở đúng khối và đúng ô ảnh/mô hình.
- Hộp hỏi khi rời trang có thay đổi chưa lưu, và phím Ctrl+S.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm: DLL B4FE4831, chính là bản đã publish vào `artifacts/admin/win-x64`.

**UxChecks `--landing` (mới, `LandingChecks.cs`): 98/98, chỉ đọc.** Kiểm tự đọc bản nháp và lịch sử từ `api/admin/landing`, đọc trang khách xem từ `/api/landing`, rồi tự so từng trường trên JSON. Kết quả được đối chiếu với những gì trang hiện.

- **Chủ cửa hàng, ở 1920×1000, 1366×768 và 1000×720:**
  - Số bản nháp, các khối và phiên bản khách xem khớp server.
  - Khác biệt trang hiện khớp phép so trên JSON. Nhãn ở dải trên đúng.
  - Không có nút ghi nào; ô chữ chỉ đọc.
  - Mỗi cỡ dùng đúng bố cục; các khung không đè nhau và không lọt ra ngoài; nút đầu trang nằm trên dải.
  - Xem trước đúng khối, đúng ngôn ngữ và đúng màn hình. Bên "Khách đang xem" là khối của `/api/landing`.
  - Các dòng "Khác trang khách đang xem" và nhãn "Đã đổi N mục" khớp số trường khác.
  - Hộp lịch sử: đủ mọi phiên bản theo thứ tự server, nhãn ở đúng phiên bản khách đang xem, không có nút khôi phục, danh sách đủ cao.
- **Nhân viên nội dung:**
  - Nút Xuất bản bật đúng khi có khác biệt. Giả lập ngay trên màn hình trường hợp bản nháp trùng trang khách xem: nút tắt, nhãn "Trùng trang khách đang xem", không ghi gì lên server.
  - Khôi phục khóa cho tới khi chọn phiên bản. Chọn rồi thì nút ghi đúng số phiên bản, và câu giải thích hiện đủ, không bị cắt.
  - Hai ngôn ngữ nằm cạnh nhau.
  - Gõ thử một tiêu đề: dải ghi "Có thay đổi chưa lưu", khối có nhãn Đã đổi, dòng "Khách đang xem: …" đúng chữ trên web, khung xem trước đổi theo. Xóa về như cũ thì hết thay đổi.
  - Mục đóng của khối Bộ sưu tập tự mở khi lỗi trỏ vào ô màu.
  - Ở 1000×720 chỉ hiện một khung mỗi lúc.
  - Cuối lượt, số bản nháp và số phiên bản trên server không đổi.

**Smoke:** `--redesign-only` 62 và `--roles-only` 16 đều qua. Hai smoke này đã sửa cho trang mới: chủ cửa hàng không thấy nút ghi, khôi phục chỉ có trong hộp lịch sử và chỉ bật sau khi chọn, không còn TabControl. `--roles-only` lưu nháp thật một lần trên bản sao, như trước.

**Lỗi giả, mỗi lỗi chạy `--landing` trên giao diện thật rồi khôi phục và build lại: 16/16 bị bắt.**

| Lỗi giả | Kiểm bắt được |
|---|---|
| Bỏ trường "Mô hình 3D" khỏi phép so | `landing-difference-matches-json-*`, `landing-change-rows-match-*`, `landing-strip-states-difference-*` và 6 kiểm khác |
| Lấy bản nháp làm trang khách xem | `landing-difference-matches-json-*`, `landing-preview-live-side-is-public-block-*` và 12 kiểm khác |
| Nút Xuất bản luôn bật | `landing-publish-off-when-same` |
| Chủ cửa hàng thấy Lưu nháp và Xuất bản | `landing-owner-no-write-buttons-*` |
| Khôi phục bật khi chưa chọn phiên bản | `landing-restore-locked-before-pick`, `landing-history-owner-cannot-restore-*` |
| Mất nhãn "Khách đang xem" trong lịch sử | `landing-history-every-version-*` |
| Lịch sử xếp cũ trước | `landing-history-every-version-*` |
| Xem trước luôn tiếng Việt | `landing-preview-english-phone-*` |
| Bên "Khách đang xem" vẽ bản nháp | `landing-preview-live-side-is-public-block-*` |
| Câu giải thích khôi phục không tính lại chiều cao | `landing-restore-impact-not-cut` |
| Dòng gợi ý đổi chữ khác "Khách đang xem: …" | `landing-edit-hint-names-live-text` |
| Lỗi trỏ vào ô trong mục đóng mà mục không mở | `landing-reveal-opens-fold` |
| Nhãn dải trên chỉ ghi "Khác" | `landing-strip-states-difference-*` |
| Ngưỡng ba cột 1400 thay 1140 | `landing-mode-wide` |
| Cửa sổ hẹp hiện cả hai khung | `landing-compact-preview-pane` |
| Dải trên lấy nền xám | `button-corners-landing-*` (8 ảnh) |

Lúc đầu, lỗi giả "nút Xuất bản luôn bật" không bị kiểm nào bắt. Trên bản sao, bản nháp đang khác trang khách xem, nên nút vốn đã bật; với dữ liệu này, lỗi giả đó là tương đương. Claude thêm kiểm giả lập trường hợp trùng nói trên, chạy lại thì bị bắt. Các lỗi giả chạy trên bản trước hai sửa cuối: câu trạng thái sau khi xóa về như cũ, và hàm kiểm của module 23. Cả hai sửa đều không đụng phần lỗi giả nhắm tới.

**Hồi quy trên DLL cuối B4FE4831:**

- UxChecks: `--landing` 98/98, bộ đầy đủ 334/334, `--kept` 132/132, `--media` 116/116 (đường từ module 20 sang đúng ô mô hình của trang 19), `--staff` 91/91, `--audit` 90/90, `--product-stats` 111/111, `--orders-only` 81/81, `--settings` 57/57, `--promotions` 96/96, `--reports` 87/87, `--trade-ins` 61/61, `--care` 56/56, `--refunds` 31/31, `--returns` 49/49, `--payments` 23/23.
- Smoke: mặc định 35, `--redesign-only` 62, `--roles-only` 16, `--inventory-only` 13, `--customers-only` 3, đều qua.

Trên bản trước đó (F64B4CB8) có hai kiểm hỏng:

- `--staff` đếm 4 phiên đăng nhập của nhân viên nội dung, server trả 5. Phiên của các lượt kiểm trước mở và đóng giữa hai lần đọc; chạy lại thì qua.
- `--audit` báo một mã phiếu nhập bị cắt. Đó là lệch 1 px trong hàm kiểm (D123 mục 10), không phải lỗi vẽ. Đã sửa hàm kiểm, publish lại và chạy lại toàn bộ trên B4FE4831.

## Ảnh

| | Ảnh |
|---|---|
| Trước: nhân viên nội dung 1920 · tab Hiển thị · tab Lịch sử | [ảnh](../evidence/screens/kept-before/19-content-1920.png) · [ảnh](../evidence/screens/kept-before/19-display.png) · [ảnh](../evidence/screens/kept-before/19-history.png) |
| Trước: chủ cửa hàng 1366 · nhân viên nội dung 1000×720 | [ảnh](../evidence/screens/kept-before/19-owner-1366.png) · [ảnh](../evidence/screens/kept-before/19-content-1000.png) |
| Sau: nhân viên nội dung 1920, đang sửa một tiêu đề | [ảnh](../evidence/screens/19-after-editing.png) |
| Sau: khối Bộ sưu tập, mục ảnh/màu mở ra | [ảnh](../evidence/screens/19-after-fold-open.png) |
| Sau: hộp lịch sử, đã chọn phiên bản 5 | [ảnh](../evidence/screens/19-after-history-picked.png) |
| Sau: chủ cửa hàng 1920 · khung xem bản khách đang xem · điện thoại tiếng Anh | [ảnh](../evidence/screens/19-after-owner.png) · [ảnh](../evidence/screens/19-after-owner-live.png) · [ảnh](../evidence/screens/19-after-owner-phone-en.png) |
| Sau: chủ cửa hàng, hộp lịch sử (không có nút khôi phục) | [ảnh](../evidence/screens/19-after-owner-history.png) |
| Sau: 1366×768 · 1000×720 | [ảnh](../evidence/screens/19-after-1366.png) · [ảnh](../evidence/screens/19-after-compact.png) |
| Sau: 1000×720, tab Xem trước (điện thoại) | [ảnh](../evidence/screens/19-after-compact-preview.png) |

## Khang cần xem

1. Trang soạn ba cột kèm xem trước và mục "Khác trang khách đang xem": đã đủ rõ và "xịn" chưa?
2. Hộp lịch sử hiện chỉ có số phiên bản, giờ và người xuất bản. Đường đọc admin không trả nội dung của từng phiên bản cũ, nên chưa xem trước được một phiên bản cũ trước khi khôi phục. Muốn xem được thì phải mở rộng đường đọc (chỉ đọc, chỉ cho chủ và nhân viên nội dung). Claude chưa làm, chờ Khang quyết.

## Kết quả nghiệm thu

11/12/2026, Khang trả lời qua hộp hỏi đáp ([D124](../decisions.md)):

1. Trang soạn ba cột kèm xem trước và so với trang khách xem: **đạt**.
2. Xem trước phiên bản cũ trong hộp lịch sử: Khang **cho mở rộng đường đọc** (chỉ đọc, chỉ cho chủ cửa hàng và nhân viên nội dung), **làm ngay**, trước đợt 3.

## Bổ sung sau nghiệm thu: xem phiên bản cũ (D125)

Khang cho mở rộng đường đọc ở câu hai ([D124](../decisions.md)). Phần này làm ngay sau nghiệm thu, trước đợt 3.

**Server.** Thêm một đường đọc, chỉ đọc: `GET /api/admin/landing/versions/{id}`.

- Chủ cửa hàng và nhân viên nội dung đọc được. Trả số phiên bản, giờ, người xuất bản và các khối của phiên bản đó.
- Không có phiên bản đó thì trả 404 `NOT_FOUND`, câu "Không tìm thấy phiên bản này của trang chủ."
- Không thêm lệnh ghi, không đổi quyền, không đổi cơ sở dữ liệu. Đã ghi vào [api-contract.md](../../api-contract.md).

**Hộp "Lịch sử xuất bản".** Danh sách phiên bản bên trái, phiên bản đang chọn bên phải.

- Đầu khung là một câu so với trang khách đang xem, ví dụ "1 khối đổi nội dung, bỏ 2 khối".
- Rồi đến từng khối: nhãn (Khác N mục / Đổi chỗ / Khách chưa thấy khối này / Như trang khách xem), các trường khác nhau, khung xem trước. Giá trị khách đang thấy gạch ngang, giá trị của phiên bản ở dưới.
- Cuối khung là các khối khách đang thấy mà phiên bản không có, ghi "Khôi phục sẽ bỏ nó khỏi trang".
- Đổi được Việt / Anh. Hộp hẹp thì danh sách nằm trên, phiên bản nằm dưới.
- API cũ chưa có đường đọc này thì khung ghi "API đang chạy chưa đọc được nội dung phiên bản cũ… khôi phục vẫn dùng được". Danh sách và nút khôi phục vẫn chạy như trước.

**Sửa kèm.**

- Với chủ cửa hàng, câu dưới cùng chỉ còn "Chủ cửa hàng chỉ xem lịch sử…". Trước đó câu này nói cả chuyện bản nháp sẽ mất, không đúng vai.
- Danh sách khác biệt đo chữ theo đúng DPI của nó. Trước đó đo ở 96 DPI, nên ở 125 % có thể thấp hơn chữ thật.

**Kiểm tra.** API thử 18572 chạy bản server mới (Infrastructure 8BCF6297), vẫn trên bản sao `botzone_baseline_test_claude_ux`. Bản admin: DLL 94FFD9E1, đã publish.

- **Đọc trực tiếp từ API:**
  - Chủ cửa hàng và nhân viên nội dung đọc được phiên bản 5 (4 khối).
  - Nhân viên đơn bị 403. Chưa đăng nhập bị 401.
  - Mã không có trả 404 `NOT_FOUND`. API cũ 18574 trả 404 không mã.
- **`--landing`: 119/119.** Thêm 21 kiểm so với lần trước:
  - Chọn phiên bản cũ nhất: các khối khớp đường đọc mới, khác biệt khớp phép so trên JSON, nhãn từng khối đúng, khối bị bỏ được liệt kê, mỗi khối có khung xem trước, đổi sang tiếng Anh đúng chữ.
  - Chủ cửa hàng vẫn không có nút khôi phục. Hộp rộng xếp hai cột, hộp hẹp xếp chồng.
  - Phiên bản khách đang xem, đọc qua đường mới, trùng hệt `/api/landing`.
  - Với API cũ 18574, khung giải thích vì sao chưa xem được.
- **Lỗi giả: 6/6 bị bắt.**

| Lỗi giả | Kiểm bắt được |
|---|---|
| Hiện bản nháp thay cho phiên bản đã chọn | `landing-version-read-matches-server-*` và 9 kiểm khác |
| So phiên bản với bản nháp thay vì trang khách xem | `landing-version-difference-matches-json-*`, `landing-version-block-pills-*`, `landing-version-live-equals-public` |
| Nhãn khối chỉ ghi "Đã đổi" | `landing-version-block-pills-*` |
| Không liệt kê khối bị bỏ | `landing-version-removed-blocks-listed-*` |
| API cũ báo lỗi chung chung | lượt kiểm dừng ở "The old API case was not explained" |
| Xem trước luôn tiếng Việt | `landing-version-english-*` |

- **Hồi quy trên admin 94FFD9E1 và API mới:**
  - UxChecks: `--landing` 119/119, bộ đầy đủ 334/334, `--kept` 132/132, `--media` 116/116, `--staff` 91/91, `--audit` 90/90, `--product-stats` 111/111, `--orders-only` 81/81, `--settings` 57/57, `--promotions` 96/96, `--reports` 87/87, `--trade-ins` 61/61, `--care` 56/56, `--refunds` 31/31, `--returns` 49/49, `--payments` 23/23.
  - Smoke: mặc định 35, `--redesign-only` 62, `--roles-only` 16, `--inventory-only` 13, `--customers-only` 3, đều qua.

| | Ảnh |
|---|---|
| Nhân viên nội dung, đã chọn phiên bản 5 | [ảnh](../evidence/screens/19-after-version-content.png) |
| Chủ cửa hàng, phiên bản 1 (bỏ 2 khối) | [ảnh](../evidence/screens/19-after-version-oldest.png) |
| Hộp hẹp, xếp chồng · API cũ | [ảnh](../evidence/screens/19-after-version-narrow.png) · [ảnh](../evidence/screens/19-after-version-old-api.png) |

Khi API thật (5080) chưa cập nhật, hộp lịch sử hiện câu giải thích của API cũ. Muốn xem trước được trên máy thật thì cần chạy API từ mã mới.

## Nghiệm thu phần xem phiên bản cũ

12/12/2026, Khang trả lời qua hộp hỏi đáp ([D136](../decisions.md)): phần xem phiên bản cũ trong hộp lịch sử (D125) **đạt**. Kiểm `--landing` chạy lại trên bản cuối B51DBE6C của đợt 3: 119/119.
