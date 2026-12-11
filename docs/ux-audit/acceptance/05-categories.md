# 05 · Nhóm sản phẩm: nút lọc khách thấy trên web, chỗ chưa đặt tên lộ ra · ĐÃ NGHIỆM THU

12/12/2026, đợt 3 của lượt rà các module giữ nguyên ([D107](../decisions.md)): 05 và 08. Hồ sơ module: [modules/05.md](../modules/05.md). Bản rà trước khi sửa: [07-kept-review.md](../07-kept-review.md). Các đề xuất Claude tự chọn: [D126–D129, D134, D135](../decisions.md).

Không đổi API, đường đọc, lệnh ghi, quyền, thông báo lỗi hay cơ sở dữ liệu. Chỉ sửa client. Trang đọc thêm danh sách sản phẩm (đường đọc `products` đã có, cùng quyền chủ cửa hàng) để đếm sản phẩm của từng nhóm.

## Lỗi

- Bảng chung ba cột: mã, tên tiếng Việt, trạng thái, xếp không theo thứ tự nào. Không thấy tên tiếng Anh, đường dẫn, số sản phẩm. Ở 1366×768 chỉ thấy bốn nhóm.
- Sáu nhóm có tên tiếng Việt viết thường, trùng đường dẫn: airpods, ipad, iphone, mac, vision, watch. Tên tiếng Anh của cả chín nhóm đang hiện cũng vậy. Khách thấy đúng chữ đó trên nút lọc, nhưng trang không cho biết.
- Không nói ngừng nhóm thì sao. Theo server, nhóm ngừng biến khỏi web cùng mọi sản phẩm trong nhóm, và không chọn được khi thêm sản phẩm.
- Ở 1366 và 1000, ô tìm không hiện chữ gợi ý. Cửa sổ sửa là form chung, không xem trước được nút sẽ trông ra sao.

## Sửa

**Bố cục (D126).** Từ trên xuống:

- **Khách thấy trên web.** Các nút lọc vẽ như trên web (trắng, viền xám, bo tròn; "Tất cả" tô đen), theo thứ tự mã nhóm như web xếp. Đổi được Tiếng Việt / Tiếng Anh. Bấm một nút thì mở nhóm đó. Dưới các nút là các dòng ghi chú: bao nhiêu nút chưa có tên và đó là nút nào, nhóm nào đang ngừng nên không hiện, nhóm nào chưa có sản phẩm nào trên web, và thay đổi đang gõ.
- **Lọc:** Tất cả / Cần đặt tên / Đang hiện / Đã ngừng, kèm số nhóm.
- **Mỗi nhóm một hàng:** mã, trạng thái, đường lọc trên web (`/products?category=iphone`), nhãn "Menu web" cho ba nhóm mà menu đầu trang web trỏ thẳng tới (iPhone, Mac, iPad); tên tiếng Việt; tên tiếng Anh; số sản phẩm trên web kèm thanh màu (trên web, đang bán chưa đăng, nháp, lưu trữ).
- Cửa sổ dưới 860 điểm thì mỗi hàng xếp hai dòng. Cửa sổ thấp (dưới 600 điểm) thì khung nút lọc gọn lại, để thấy được các hàng đầu.
- Dòng trạng thái: "10 nhóm · 9 đang hiện · 6 nút trên web chưa có tên tiếng Việt".

**Chỗ chưa đặt tên (D127).** Một tên được coi là chưa đặt khi nó rỗng, hoặc đúng y đường dẫn, hoặc đúng y mã nhóm. So đúng từng chữ, phân biệt hoa thường, nên "iPhone" là tên đã đặt, còn "iphone" thì chưa.

- Trên khung nút lọc: viền đỏ nét đứt, chữ đỏ.
- Trong hàng: tên màu đỏ kèm nhãn "Chưa đặt tên".
- Mục lọc "Cần đặt tên" giữ các nhóm thiếu tên ở ít nhất một ngôn ngữ. Trên bản sao có 9 nhóm như vậy (thiếu tên tiếng Anh), trong đó 6 nhóm thiếu cả tên tiếng Việt.

**Sửa ngay dưới hàng (D128).** Chọn một hàng thì phần sửa mở ngay bên dưới hàng đó. Tạo nhóm mới thì phần sửa mở ở đầu danh sách.

- **Tên khách thấy:** hai ô Việt và Anh. Dưới mỗi ô là một câu nhắc khi tên còn trùng đường dẫn, rồi hai nút lọc xem trước. Nút lọc trên khung đầu trang đổi ngay khi gõ, có chấm đỏ để báo là chưa lưu.
- **Mã và trạng thái:** mã tự viết hoa, bên dưới ghi đường lọc trên web. Đường dẫn chỉ nhận chữ thường không dấu, số và gạch ngang. Với nhóm mới, đường dẫn tự điền theo mã cho tới khi người dùng tự sửa nó. Hai lựa chọn "Hiện trên web" và "Ngừng".
- **Câu ảnh hưởng, hiện trước khi lưu.** Ngừng nhóm iPhone, ví dụ: "nút 'iphone' biến khỏi web ở cả hai ngôn ngữ. 11 sản phẩm đang bán trong nhóm (11 đang có trên web) cũng ẩn khỏi web, kể cả trang chi tiết. Menu đầu trang web trỏ thẳng tới nhóm này, nên mục đó sẽ ra trang trống. Thêm sản phẩm mới không chọn được nhóm này…". Đổi mã thì báo đường lọc cũ sẽ ra trang trống. Hiện lại một nhóm, hoặc tạo nhóm mới, cũng có câu riêng.
- **Sản phẩm trong nhóm:** mỗi sản phẩm kèm trạng thái trên web (Trên web, Chưa đăng nội dung, Nháp, Lưu trữ, hoặc "Ẩn vì nhóm ngừng" khi đang chọn Ngừng). Bấm một sản phẩm thì mở nó ở trang Sản phẩm.
- **Cuối khung:** dòng "Khi lưu: …" liệt kê từng thay đổi. Nút lưu ghi đúng việc nó làm: "Tạo nhóm", "Lưu và ngừng nhóm", "Lưu và hiện lại" hoặc "Lưu thay đổi".
- **Phím:** Ctrl+S lưu, Ctrl+N tạo nhóm, Esc đóng khi chưa đổi gì, mũi tên lên/xuống đi giữa các hàng, Enter mở hàng.

**Kiểm trước khi lưu, đọc lại, chống gửi trùng (D129).**

- Mỗi ô báo đỏ ngay dưới nó theo đúng luật của server: tên 1–100 ký tự, mã 2–40 ký tự và không trùng nhóm khác, đường dẫn đúng mẫu và không trùng. Còn ô đỏ thì nút lưu tắt.
- Lệnh `save_category` không kiểm phiên bản, nên ngay trước khi gửi, trang đọc lại danh sách nhóm. Nếu phiên khác vừa đổi nhóm này, trang báo đổi gì, giữ phần đang soạn, và chưa ghi gì. Nếu phiên khác đã lưu đúng thay đổi đang soạn, trang báo không cần lưu thêm.
- Mỗi lần lưu có khóa chống gửi trùng. Mất phản hồi thì trang báo "Bấm Lưu lại vẫn an toàn". Trùng mã hay đường dẫn ở server (409) thì báo rõ rồi đọc lại.
- Đọc sản phẩm lỗi thì trang báo, và không bao giờ hiện số 0 thay cho "chưa biết".

## Giữ nguyên

- Đường đọc `categories`, lệnh `save_category`, quyền (chỉ chủ cửa hàng).
- Đường từ Nhật ký mở đúng nhóm.
- Hộp hỏi khi rời trang có thay đổi chưa lưu.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm: DLL B51DBE6C, chính là bản đã publish vào `artifacts/admin/win-x64`. Build lại UxChecks sau khi publish cho ra DLL khác hash, nên bản trong thư mục chạy kiểm được thay bằng đúng tệp đã publish; kiểm `exact-published-assembly` xác nhận hai hash trùng.

**UxChecks `--kept3` (mới, `KeptGroupsChecks.cs`), phần 05, chỉ đọc.** Kiểm tự đọc lại `categories` và `products` từ API, tự tính, rồi so với trang:

- Danh sách nhóm, tên, đường dẫn, trạng thái khớp server.
- Quy tắc chưa đặt tên: hàm của trang đúng với "iPhone", "iphone", " IPHONE ", chuỗi trắng, "Iphone".
- Dòng trạng thái đếm đúng số nút trên web chưa có tên tiếng Việt. Số ở từng mục lọc đúng, và mỗi mục giữ đúng các nhóm.
- Khung nút lọc, cả tiếng Việt lẫn tiếng Anh: đúng các nhóm đang hiện, đúng thứ tự mã, đúng chữ, đúng nút nào bị đánh dấu; dòng ghi chú đếm đúng.
- Số sản phẩm trên web, chưa đăng, nháp, lưu trữ của từng nhóm khớp phép tính từ `products`. Trên năm sản phẩm dựng sẵn, cách đếm đúng cả khi sản phẩm chưa đăng nội dung hay nhóm đang ngừng.
- Ở 1920×1000, 1366×768 và 1000×720:
  - Hàng rộng hay hai dòng đúng ngưỡng 860; các hàng không đè nhau; khung nút lọc gọn lại đúng khi cửa sổ thấp.
  - Phần sửa mở ngay dưới hàng iPhone, mang đúng dữ liệu đã lưu, nút lưu tắt khi chưa đổi gì, câu nhắc tên trùng đường dẫn màu đỏ.
  - Danh sách sản phẩm trong nhóm đủ số sản phẩm.
  - Chọn Ngừng: câu ảnh hưởng đếm đúng sản phẩm đang bán và sản phẩm đang có trên web, có câu về menu web, nút ghi "Lưu và ngừng nhóm".
  - Gõ "iPhone thử": nút lọc của nhóm đổi theo, có dấu chưa lưu, hết bị đánh dấu chưa đặt tên.
  - Tên trống, mã trùng (gõ chữ thường), đường dẫn sai mẫu, đường dẫn trùng: mỗi ô báo đúng câu, nút lưu tắt, kể cả khi chỉ có một ô sai.
  - Nhóm mới mở ở đầu danh sách; gõ mã "audio tv" thì đường dẫn thành "audio-tv"; nút ghi "Tạo nhóm".
  - Không nhãn nào trong phần sửa bị cắt chữ.
- Không gửi lệnh nào; mọi phần sửa đều đóng bằng Hủy.

**Lỗi giả, mỗi lỗi chạy `--kept3` trên giao diện thật rồi khôi phục: 16/16 bị bắt.**

| Lỗi giả | Kiểm bắt được |
|---|---|
| Tên trùng mã không bị coi là chưa đặt | `groups-unnamed-helper` |
| So tên với đường dẫn không phân biệt hoa thường ("Iphone" thành chưa đặt) | `groups-unnamed-helper` |
| Nút lọc xếp theo tên thay vì theo mã | `groups-shelf-chips-vi` |
| Nhóm đã ngừng vẫn hiện trên khung nút lọc | `groups-shelf-chips-vi`, `groups-shelf-chips-en` |
| Mục lọc "Cần đặt tên" chỉ xét tiếng Việt | `groups-filter-rows` |
| Số ở mục "Cần đặt tên" chỉ đếm tiếng Việt | `groups-filter-counts` |
| Đếm sản phẩm trên web không xét đã đăng nội dung chưa | `groups-mix-helper` (thêm sau, xem dưới) |
| Bỏ IPHONE khỏi danh sách nhóm có trên menu web | `groups-stop-impact-*` (3 cỡ) |
| Câu ảnh hưởng đếm cả sản phẩm nháp và lưu trữ | `groups-stop-impact-*` |
| Nút lưu khi ngừng chỉ ghi "Lưu thay đổi" | `groups-stop-impact-*` |
| Đường dẫn không tự điền theo mã | `groups-new-category-*` |
| Ngưỡng hàng rộng 1300 thay 860 | `groups-layout-wide`, `groups-layout-mid` |
| Phần sửa mở cách hàng 40 điểm | `groups-editor-under-row-*` |
| Dòng gợi ý sản phẩm luôn nằm một dòng | `groups-no-label-clipped-editor-compact` |
| Nút lưu bỏ qua đường dẫn trùng | `groups-slug-taken-*` |
| Khung nút lọc không bao giờ gọn lại | `groups-shelf-compact-*` |

Lượt đầu bỏ lọt một lỗi giả của 05: đếm sản phẩm trên web mà không xét đã đăng nội dung. Trên bản sao, mọi sản phẩm đang bán đều đã đăng tiếng Việt, nên với dữ liệu này lỗi đó là tương đương. Claude thêm `groups-mix-helper`, đếm trên năm sản phẩm dựng sẵn (đã đăng, chưa đăng, nháp, lưu trữ, nhóm khác). Chạy lại thì lỗi bị bắt.

**Hồi quy trên DLL cuối B51DBE6C:**

- UxChecks: `--kept3` 138/138, bộ đầy đủ 334/334, `--kept` 131/131, `--landing` 119/119 (gồm phần xem phiên bản cũ của D125), `--audit` 90/90, `--purchases` 58/58.
- Smoke: mặc định 35, `--redesign-only` 62, `--roles-only` 16, `--inventory-only` 13, đều qua.
- `--kept` còn 131 kiểm thay vì 132: kiểm dòng phân trang giờ chụp bảng chung trong cửa sổ tạm (D134), nên kiểm lề điểm ảnh `child-inset-pixels-kept-pager`, vốn chỉ chạy trên ảnh cửa sổ chính, không còn chạy. Kiểm dòng phân trang canh giữa vẫn chạy và qua.
- Smoke `--redesign-only` giờ kiểm chọn cột trên bảng chung dựng riêng (D134), và qua.
- `--roles-only` lưu nháp trang chủ thật một lần trên bản sao, như các đợt trước. Ngoài lượt đó, không lượt kiểm nào của đợt này ghi gì lên server.

## Ảnh

| | Ảnh |
|---|---|
| Trước: 1920 · cửa sổ sửa | [ảnh](../evidence/screens/kept-before/05-list-1920.png) · [ảnh](../evidence/screens/kept-before/05-edit.png) |
| Trước: 1366×768 · 1000×720 | [ảnh](../evidence/screens/05-before-1366.png) · [ảnh](../evidence/screens/05-before-1000.png) |
| Sau: 1920, tiếng Việt · tiếng Anh | [ảnh](../evidence/screens/05-after-1920.png) · [ảnh](../evidence/screens/05-after-english.png) |
| Sau: đang đặt tên cho iPhone | [ảnh](../evidence/screens/05-after-naming.png) |
| Sau: chọn Ngừng, 1366×768 | [ảnh](../evidence/screens/05-after-stop.png) |
| Sau: nhóm mới | [ảnh](../evidence/screens/05-after-new.png) |
| Sau: 1366×768 · 1000×720 · 1000×720 đang sửa | [ảnh](../evidence/screens/05-after-1366.png) · [ảnh](../evidence/screens/05-after-1000.png) · [ảnh](../evidence/screens/05-after-1000-edit.png) |

## Khang cần xem

1. Khung "Khách thấy trên web" với nút chưa đặt tên viền đỏ, và phần sửa mở ngay dưới hàng: đã đủ rõ và "xịn" chưa?
2. Trang chỉ làm lộ chỗ chưa đặt tên, không tự đặt tên. Tên thật (ví dụ "Tai nghe", "Đồng hồ") do Khang chọn và lưu trên DB thật; Claude không ghi gì vào DB `botzone`.

## Kết quả nghiệm thu

12/12/2026, Khang trả lời qua hộp hỏi đáp ([D136](../decisions.md)):

1. Khung "Khách thấy trên web" và phần sửa ngay dưới hàng: **đạt**.
