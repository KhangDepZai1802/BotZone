# 06 · Sản phẩm & nội dung · bố cục riêng · ĐÃ NGHIỆM THU

09/12/2026, đợt làm lại bố cục theo [D25](../decisions.md). Bảng đánh giá chung nằm ở [05-layout-review.md](../05-layout-review.md). Các quyết định Claude tự chọn: [D31–D35](../decisions.md).

## Vì sao làm lại

Trước đây trang Sản phẩm dùng khung chung của các trang xử lý hồ sơ: bốn ô số, danh sách của một hàng đợi và khung soạn hẹp bên phải. Nhưng đây là **danh mục**, không phải hàng đợi:

- hàng đợi "Cần nội dung" và "Chờ mở bán" mỗi cái chỉ có 1 dòng, nửa màn trống;
- muốn biết một mẫu còn thiếu gì thì phải chọn từng mẫu;
- trình soạn nằm trong khung hẹp, không đặt được tiếng Việt và tiếng Anh cạnh nhau. Nhân viên nội dung chỉ thấy bản kia qua một dòng "Tiếng Anh: …" bị cắt.

Câu hỏi đầu tiên khi mở trang là **"mẫu nào còn thiếu gì để mở bán"**.

## Hình thức mới

### Danh mục: bảng độ sẵn sàng

```text
Sản phẩm & phiên bản                         [Tìm tên, mã mẫu, SKU] [Thêm mẫu] [Làm mới]
[Tất cả 41] [Cần nội dung 1] [Chờ mở bán 1] [Đang bán 38] [Ngừng 1]    ✓ Đủ  ◉ Nháp  ✕ Thiếu
 Mẫu sản phẩm    Tiếng Việt 1 chưa xong  Tiếng Anh 1 chưa xong  Phiên bản · giá 1 thiếu  Còn bán 5 hết hàng  Trang bán
 Cần nội dung · 1 mẫu · Việc của bạn · 1 còn nháp
 iPhone 17 Pro   ◉ Nháp             ◉ Nháp              ✕ Chưa có              —            Chờ nội dung
                   chưa xuất bản      thiếu mô tả         cần thêm phiên bản                  việc của bạn
 Chờ mở bán · 1 mẫu
 iPhone Air      ✓ Đã xuất bản      ✓ Đã xuất bản       ✓ 1 phiên bản          ◉ 0          Chờ mở bán
 Đang bán · 38 mẫu · khách thấy cả hai ngôn ngữ
 …
```

- **Mỗi mẫu một dòng, mỗi điều kiện mở bán một cột.** Các dòng xếp theo nhóm, đúng thứ tự công việc (Cần nội dung → Chờ mở bán → Đang bán → Ngừng), trong nhóm xếp theo tên. Dải nhóm ghi số mẫu, nhãn "Việc của bạn" và một ghi chú ngắn.
- **Dấu trong ô.** Mỗi dấu luôn kèm chữ:

  | Dấu | Nghĩa | Ví dụ |
  |---|---|---|
  | ✕ đỏ, nền đỏ nhạt, có viền | Thiếu, chặn mở bán | Chưa có bản tiếng Anh; đã xuất bản nhưng thiếu mô tả; chưa có phiên bản; chưa mở bán phiên bản nào |
  | ◉ vàng, nền vàng nhạt | Đã soạn, chưa xuất bản | Nháp · thiếu mô tả |
  | ◉ vàng, không tô nền | Cần để ý, không chặn mở bán | Hết hàng |
  | ✓ xanh | Đủ | Đã xuất bản; 2 phiên bản · 31.990.000 ₫ |
  | — xám | Mẫu đã ngừng hoặc lưu trữ | Ô hiện xám, không đánh dấu thiếu |

  Cột Trang bán dùng nhãn trạng thái của bộ thành phần chung: Chờ nội dung, Chờ mở bán, Đang bán, Ngừng kinh doanh. Dòng dưới nhãn ghi ai làm tiếp, hoặc "việc của bạn".
- **Cạnh tiêu đề mỗi cột** có số mẫu đang bán hoặc sắp bán chưa đạt điều kiện đó: "1 chưa xong", "1 thiếu", "5 hết hàng". Có chú giải ba dấu ở bên phải dải chip.
- **Dải chip** thay cho bốn ô số: Tất cả và bốn nhóm, mỗi chip có số đếm, bấm để lọc. Trang mở trên Tất cả và chọn sẵn mẫu đầu tiên thuộc việc của người đăng nhập (D31).
- **Ô tìm** nằm ở hàng tiêu đề và tìm trên cả danh mục.
- **Bấm một dòng hoặc Enter** thì mở trang con của mẫu. ↑ ↓ Home End PageUp PageDown để chọn.

Theo ý Khang "không quá loạn, thông tin vừa đủ", mỗi ô chỉ có một chữ và một dòng phụ. Mã SKU, giá từng phiên bản và nội dung chỉ có ở trang con.

### Trang con của một mẫu

```text
[← Danh mục]
iPhone 17 Pro                                                           [Chưa mở bán]
P17PRO · iphone · chưa có phiên bản
Khách chưa thấy: mẫu chưa mở bán.
[ Tiếng Việt · nháp                    ]   Tiếng Anh · nháp
 Tên sản phẩm                   13/200      Tên sản phẩm
 [iPhone 17 Pro                      ]      iPhone 17 Pro                (nền xám)
 Mô tả                       119/10.000     Mô tả
 [iPhone 17 Pro dùng chip A19 Pro…   ]      Chưa có
 Tiêu đề trên công cụ tìm kiếm   34/200     Tiêu đề trên công cụ tìm kiếm
 [iPhone 17 Pro chính hãng | BotZone ]      iPhone 17 Pro
Bản nháp, khách chưa thấy. Xuất bản để hiện ở trang tiếng Việt khi chủ cửa hàng mở bán mẫu này.
[Lưu nháp] [Xuất bản]
```

- **Tiếng Việt và Tiếng Anh nằm cạnh nhau**, tiếng Việt luôn bên trái. Hai tab ngôn ngữ làm đầu cột và ghi trạng thái của từng bản.
- **Nhân viên nội dung sửa một ngôn ngữ mỗi lần.** Lưu, xuất bản, gỡ xuống và xung đột vẫn tính theo từng ngôn ngữ như D17. Cột kia hiện chữ của ngôn ngữ còn lại trên nền xám, không viền, nên không bị nhầm là ô nhập. Bấm vào chữ đó thì chuyển sang sửa ngôn ngữ ấy, đúng ô vừa bấm.
- **Chủ, nhân viên đơn và kho:** phiên bản bán và các nút Sửa giá, Xem tồn ở Kho nằm trên cùng; nội dung hai ngôn ngữ nằm cạnh nhau ở dưới, như khách đọc.
- **Nút chân trang** rộng tối đa 260 điểm, không kéo dãn hết bề ngang trang.
- **Đóng trang con:** nút ← Danh mục hoặc Esc về danh mục, đúng dòng vừa mở. Ctrl+F về danh mục và đặt con trỏ vào ô tìm. Phần đang sửa chưa lưu vẫn giữ, và dòng của mẫu trên bảng ghi "đang sửa, chưa lưu".

## Bố cục theo kích thước cửa sổ

| Cỡ | Danh mục | Trang con |
|---|---|---|
| 1920×1080, 125% | Sáu cột, chú giải bên phải dải chip | Hai ngôn ngữ cạnh nhau |
| 1366×768, 125% | Sáu cột, chú giải ẩn, số đếm cạnh tiêu đề còn đủ chữ hoặc chỉ còn con số | Người chỉ xem: hai ngôn ngữ cạnh nhau. Nhân viên nội dung: dạng một cột gọn đã nghiệm thu ở 06 (tên và tiêu đề tìm kiếm chung một hàng), vì ba ô và bốn dòng mô tả không vừa nếu đặt cạnh nhau (D34) |
| Cửa sổ 1000×720 | Bỏ cột Còn bán, tiêu đề cột viết tắt, ô dùng chữ ngắn "Đủ", "N bản". Dòng phụ không vừa thì bỏ, riêng giá rút thành "từ 35 triệu". Nút ghi "Thêm mẫu", ô tìm ghi "Tìm mẫu" để tiêu đề trang đủ chữ | Một cột; ô mô tả còn hai dòng và cuộn bên trong khi chật |

Không cỡ nào phải cuộn ngang. Không chữ nào trong ô bị cắt, kể cả dòng phụ; giá và dấu "đang sửa" không bao giờ bị bỏ; tiêu đề trang luôn đủ chữ; số đếm cạnh tiêu đề không đè sang cột bên.

## Giữ nguyên

- Toàn bộ luồng soạn D17:
  - mở đúng chữ đang lưu;
  - Lưu nháp / Cập nhật trang bán / Xuất bản / Gỡ xuống có bước xác nhận, Hoàn tác;
  - gộp khi phiên khác lưu khác ô; xung đột cùng ô với Lưu bản của tôi / Dùng bản mới;
  - mất phản hồi bấm lại an toàn, hộp hỏi khi đóng app còn bản chưa lưu;
  - con trỏ ở lại trong trang sau mỗi lệnh.
- Các nút của chủ: Thêm mẫu, Thêm phiên bản, Sửa giá (đúng SKU đang chọn), Mở bán mẫu này, Đổi trạng thái mẫu, Ghép phụ kiện; Xem tồn ở Kho.
- Quyền từng vai trò; câu báo lỗi; trạng thái API cũ; đường mở từ nơi khác (`FocusAsync`).
- Không đổi API, quyền, database hay dependency.

Thành phần mới `ProductReadiness.cs` gồm bảng độ sẵn sàng, chú giải và ô chữ tham chiếu. Chúng dùng màu, chữ, nhãn trạng thái của `WorkspaceKit`.

## Kiểm tra

Bản kiểm: DLL Release `CB60C6347A20C037`. Mọi lượt chạy đều trên API thử 18572, bản sao `botzone_baseline_test_claude_ux`.

**`--products` 73/73.** Mọi kiểm tra cũ về luồng soạn D17 đều giữ nguyên: mở đúng chữ đang lưu, lưu, xuất bản, gỡ xuống, xung đột, gộp, mất phản hồi, quyền từng vai trò. Chỉ thay chỗ tìm control: bảng thay cho danh sách, trang con thay cho khung phải. Mỗi vai trò có thêm các kiểm tra sau, đều so với số liệu API:

| Kiểm tra | So với |
|---|---|
| `products-{vai trò}-opens-on-work` | Trang mở trên Tất cả, dòng đang chọn là mẫu đầu tiên thuộc việc của vai trò, trang con đóng. |
| `products-{vai trò}-queue-counts` | Số trên từng chip. |
| `products-{vai trò}-matrix-matches-server` | Thứ tự dòng, nhóm của từng mẫu, nhãn "Việc của bạn". |
| `products-{vai trò}-cells-match-server` | Năm ô của từng mẫu (chữ, dấu, dòng phụ), tính lại từ API. |
| `products-{vai trò}-badges-match-server` | Số cạnh tiêu đề từng cột. |
| `products-{vai trò}-every-model-in-its-queue` | Bấm từng chip, mỗi mẫu nằm đúng một nhóm. |
| `products-{vai trò}-matrix-fits-small-screens` | Ở 1366×768 và 1000×720: các cột chính còn đủ, không chồng nhau, không hẹp hơn mức tối thiểu; không chữ nào trong ô bị cắt, kể cả dòng phụ; giá và dấu "đang sửa" không bị bỏ; số cạnh tiêu đề không mất; tiêu đề trang đủ chữ. |
| Hai cột VI·EN | Ô chữ tham chiếu đúng chữ của ngôn ngữ kia và thẳng hàng với ô nhập; người chỉ xem thấy đủ hai cột. |
| `opens-model-page` | Mở trang con rồi ← Danh mục về đúng mẫu vừa mở. |
| `fields-in-view-small-screens` | Ba ô nhập của người soạn nằm trong tầm nhìn ở cả hai cỡ. |

**Lỗi giả.**

- Lượt 1, sáu lỗi cài cùng lúc: tên xếp ngược; nháp bị đánh là thiếu; số hết hàng dư 1; "Việc của bạn" đảo ngược; cột Phiên bản ẩn dưới 1100; cột tham chiếu đè lên cột nhập. Kết quả 56/73, 17 kiểm tra bắt được cả sáu lỗi ở bốn vai trò.
- Lượt 2, hai lỗi: nút luôn ghi đủ "Thêm mẫu sản phẩm"; dòng phụ luôn vẽ dù không vừa. Kết quả 69/73. Kiểm tra màn nhỏ bắt được ở cả bốn vai trò: tiêu đề trang chỉ còn 276 trên 354 điểm cần; dòng phụ bị cắt ở 1366 và 1000.
- Khi viết thêm kiểm tra "giá không bị bỏ", chính nó bắt được một lỗi thật: ở 1000, khoảng giá "35.000.000 – 40.000.000 ₫" bị bỏ hẳn. Đã thêm dạng ngắn "từ 35 triệu".

Sau mỗi lượt, file được khôi phục và build lại; mã DLL trùng bản kiểm.

**Bộ đầy đủ và các mode khác.** Bộ đầy đủ đạt 343/343, có ảnh `wide-catalogue` và `compact-catalogue`. Các mode khác:

| Mode | Kết quả |
|---|---|
| purchases | 50/50 |
| trade-ins | 43/43 |
| care | 43/43 |
| lot-selection | 39/39 |
| returns | 49/49 |
| refunds | 21/21 |
| payments | 17/17 |
| stock-counts | 29/29 |
| order-queue | 68/68 |
| overview-dialogs | 31/31 |

Smoke đều PASS: mặc định 35, `--redesign-only` 60, `--roles-only` 16, `--inventory-only` 13. Kiểm tra số cột của smoke (`native-catalogue-essential-columns`) giờ đọc cột của bảng mới.

Một số lượt phải chạy lại, không mode nào bị nới:

- **lot-selection:** khi chạy nối sau các mode khác thì trượt sáu kiểm tra bấm tiêu đề cột; chạy riêng thì đạt 39/39. Hiện tượng này đã có từ bản 517650B7, trước khi làm 06.
- **Bộ đầy đủ:** ba lần bị cửa sổ nổi của Windows che hoặc mất tiêu điểm (Khang đang dùng máy); lần thứ tư đạt.

**Trên giao diện thật** (bản sao, qua công cụ chụp):

- Sửa bản tiếng Việt của P17PRO thì bảng ghi "đang sửa, chưa lưu". Lưu nháp ghi vào DB, sau đó lưu lại chữ gốc.
- Bấm chữ tiếng Anh ở cột phải thì trình soạn chuyển sang tiếng Anh, đúng ô vừa bấm.
- Xung đột: dùng SQL đổi mô tả tiếng Việt trên bản sao thì lần lưu nhận 409. Hiện báo xung đột với hai nút Lưu bản của tôi / Dùng bản mới; Dùng bản mới chạy đúng. Dữ liệu mẫu được trả lại bằng một lần lưu từ app.
- Esc và ← Danh mục về đúng dòng ở 1000×720.

Các lần sửa sau đó (nút, ô tìm, dòng phụ) chỉ đổi cách trình bày, đã chụp lại ở ba cỡ.

**Màu.** Bảng màu đã chạy qua bộ kiểm của skill dataviz (xem D32). Nâu (nháp) và đỏ (thiếu) gần trùng với người mù màu đỏ-lục, nên hình dấu, chữ và viền mới là thứ phân biệt; chữ trên mọi nền tô đạt từ 5,5:1.

## Ảnh

| | 1920×1080 | 1366×768 |
|---|---|---|
| Trước, chủ | [ảnh](../evidence/screens/layout-before/catalogue-owner-1920.png) | [ảnh](../evidence/screens/layout-before/catalogue-owner-1366.png) |
| Sau, chủ | [ảnh](../evidence/screens/layout-after/catalogue-owner-1920.png) | [ảnh](../evidence/screens/layout-after/catalogue-owner-1366.png) |
| Trước, nội dung | [ảnh](../evidence/screens/layout-before/catalogue-content-1920.png) | — |
| Sau, nội dung: danh mục | [ảnh](../evidence/screens/layout-after/catalogue-content-1920.png) | [ảnh](../evidence/screens/layout-after/catalogue-content-1366.png) |
| Sau, nội dung: trang con | [hai cột](../evidence/screens/layout-after/catalogue-content-twin-1920.png) | [một cột gọn](../evidence/screens/layout-after/catalogue-content-editor-1366.png) |
| Sau, cửa sổ 1000×720 | [ảnh](../evidence/screens/layout-after/catalogue-owner-1000x720.png) | |

## Khang cần xem

1. Bảng độ sẵn sàng có trả lời ngay "mẫu nào còn thiếu gì để mở bán" không?
2. Trang mở trên Tất cả (chọn sẵn việc của bạn) thay vì riêng hàng đợi của bạn: có ổn không (D31)?
3. Trang con hai cột: nhân viên nội dung sửa từng ngôn ngữ, bấm cột kia để chuyển. Có cần sửa cả hai cùng lúc không?

## Kết quả nghiệm thu

Khang, 09/12/2026 ([D50](../decisions.md)): Đạt, giữ trang mở trên Tất cả và chọn sẵn việc của vai trò (D31). Trang con hai cột vẫn sửa từng ngôn ngữ một. Không sửa code.
