# 06 · Sản phẩm & nội dung · ĐÃ NGHIỆM THU 07/12/2026 ([D18](../decisions.md))

07/12/2026. Đợt 06 theo roadmap dòng 4, finding F06 của Codex: mở "Sửa nội dung sản phẩm" từ một dòng đã có tên thì cả ba ô tên, mô tả, tiêu đề SEO đều trống. Codex chấm baseline 34/90 điểm có bằng chứng. Khi khảo sát, Claude tìm thêm hai lỗi:

- **Lưu nháp** là nút chính, kể cả với bản đang bán. Bấm Lưu nháp ở bản tiếng Việt của iPhone 16 trên bản sao thì trang sản phẩm tiếng Việt trả 404. Claude đã xuất bản lại ngay.
- Hai người cùng sửa một bản thì người lưu sau ghi đè, không ai được báo.

Khang duyệt [D17](../decisions.md): 2A, 3A, 4A.

Không đổi quyền, không đổi schema database, không thêm thư viện. Thay đổi máy chủ gồm `ProductContent.cs` (mới), một dòng route trong `ReadService.cs` và nhánh `expected` của `update_translation` trong `CommandService.cs`. Lệnh không kèm `expected` chạy như cũ.

## Thay đổi API đã duyệt

| Việc | Trước | Sau |
|---|---|---|
| D17 2A. Đường đọc nội dung sản phẩm | Trang chỉ có `api/admin/data/catalogue`: mỗi dòng một SKU, chỉ có tên tiếng Việt. Không có bản tiếng Anh, mô tả hay tiêu đề SEO, cũng không biết bản nào nháp, bản nào đã xuất bản. Mẫu chưa có phiên bản không có dòng nào | Thêm `api/admin/data/products`, chỉ đọc, cùng bốn vai trò đang đọc `catalogue` (chủ, nhân viên đơn, kho, nội dung). Mỗi dòng một mẫu, kể cả mẫu chưa có phiên bản: mã mẫu, slug, nhóm và nhóm có đang bật không, trạng thái kinh doanh. Kèm bản tiếng Việt và tiếng Anh như đang lưu: tên, mô tả, tiêu đề SEO, nháp hay đã xuất bản. Kèm các phiên bản: SKU, tùy chọn, giá, phí Care, tháng bảo hành, cách theo dõi tồn, đang bán hay tạm ngừng, số còn bán. Với phụ kiện, có thêm các mẫu nó lắp vừa. Tài khoản khách nhận 403 |
| D17 4A. Kiểm xung đột khi lưu nội dung | Người lưu sau ghi đè phần sửa của người lưu trước | `update_translation` nhận thêm trường tùy chọn `expected`: tên, mô tả, tiêu đề SEO và trạng thái lúc mở. Máy chủ chỉ ghi khi bản đang lưu vẫn đúng như vậy; phép so nằm ngay trong câu `UPDATE`. Nếu khác, máy chủ trả 409 `CONTENT_CONFLICT` và không ghi gì. Ngôn ngữ chưa có bản nào thì được tạo khi trình sửa mở nó rỗng |

D17 3A (nút theo trạng thái xuất bản) chỉ đổi giao diện, vẫn dùng lệnh `update_translation`.

API thử chạy từ mã nguồn hiện tại. DLL máy chủ của nó trùng mã băm với bản build Release từ nguồn (29882DE6).

## Thay đổi giao diện

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView, mỗi dòng một SKU, chỉ có tên tiếng Việt. AirPods Pro 2 chiếm 10 dòng. Chi tiết mở trong cửa sổ modal | Trang riêng **Sản phẩm & phiên bản**, mỗi dòng một mẫu. Bốn ô hàng chờ: **Cần nội dung / Chờ mở bán / Đang bán / Ngừng / lưu trữ**. Mỗi vai trò mở thẳng hàng chờ của mình: nhân viên nội dung mở Cần nội dung, chủ mở Chờ mở bán, nhân viên đơn và kho mở Đang bán. Mỗi dòng ghi việc còn thiếu và ai làm tiếp, ví dụ "Cả hai nháp · việc của bạn" |
| Mở "Sửa nội dung sản phẩm" thì ba ô trống, phải chọn ngôn ngữ trong ô kéo. Muốn đổi mỗi tiêu đề SEO cũng phải gõ lại tên và cả đoạn mô tả (F06) | Nhân viên nội dung sửa ngay trong trang. Thẻ ngôn ngữ ghi trạng thái từng bản, ví dụ **Tiếng Việt · đã xuất bản**, **Tiếng Anh · nháp**. Ba ô có sẵn chữ đang lưu, kèm số ký tự. Chữ của ngôn ngữ kia hiện mờ dưới từng ô để đối chiếu khi dịch. Sửa một ô thì có **Hoàn tác** |
| **Lưu nháp** là nút chính, kể cả với bản đang bán. Bấm vào thì bản đó về nháp và khách không còn thấy sản phẩm ở trang tiếng Việt | Nút theo trạng thái của ngôn ngữ đang sửa (D17 3A). Bản đang bán: nút chính **Cập nhật trang bán**, lưu mà vẫn giữ trên trang bán. **Gỡ xuống thành nháp** phải xác nhận, kèm câu "Khách sẽ không thấy iPhone 17e ở trang tiếng Việt cho tới khi xuất bản lại". Bản nháp: **Lưu nháp** và **Xuất bản** |
| Hai người cùng sửa một bản thì người lưu sau ghi đè | Nếu phiên kia sửa ô khác, trang không ghi gì mà gộp phần của phiên kia vào chữ đang sửa, và nói đã lấy ô nào. Bấm lưu lần nữa thì giữ cả hai phần. Nếu phiên kia sửa đúng ô đang sửa, trang không ghi gì và hiện chữ của phiên kia ở ô đó. Có hai nút: **Lưu bản của tôi** và **Dùng bản mới**. Lưu bản của tôi giữ trạng thái phiên kia vừa đặt: bản phiên kia vừa xuất bản thì vẫn ở trên trang bán |
| Không biết khách có thấy mẫu hay chưa | Dòng trang bán và câu ở chân khung cho biết bản đang hiện ở trang nào, hoặc vì sao chưa hiện: bản nháp, mẫu chưa mở bán, nhóm đang tắt |
| Chủ phải tìm đúng dòng SKU. Biểu mẫu thêm phiên bản, sửa giá mở ra trống | Ở chi tiết mẫu, chủ có **Thêm phiên bản**, **Sửa giá** (ghi SKU của phiên bản đang chọn), **Đổi trạng thái mẫu** và **Mở bán mẫu này**. Mở bán chỉ hiện khi đã đủ nội dung hai ngôn ngữ và có phiên bản đang bán. Phụ kiện có thêm **Ghép phụ kiện**. Mỗi biểu mẫu mở với mẫu và phiên bản đã chọn sẵn. Ở Ghép phụ kiện, các mẫu đang ghép nằm đầu danh sách, đã tick |
| Phiên bản lẫn trong bảng SKU chung | Bảng **Phiên bản bán** của mẫu: SKU và tùy chọn, giá bán và phí Care, số còn bán, mở bán hay tạm ngừng. Chủ và kho có **Xem tồn ở Kho**, mở trang Kho đúng phiên bản. Nhân viên đơn, kho và nội dung chỉ xem giá |
| Tab "Thông số & ảnh" của biểu mẫu chung hiện thành "Thông số ảnh", chữ "ả" gạch dưới, vì WinForms coi `&` là phím tắt | Hiện đúng "Thông số & ảnh", "Phiên bản & giá" |

[Trước, nhân viên nội dung](../evidence/screens/06-before-content.png) · [Trước, trình sửa tiếng Việt](../evidence/screens/06-before-editor-vi.png) · [Trước, tiếng Anh](../evidence/screens/06-before-editor-en.png) · [Trước, chủ](../evidence/screens/06-before-owner.png) · [Sau, nội dung](../evidence/screens/06-content.png) · [Sau, viết bản tiếng Anh](../evidence/screens/06-content-en.png) · [Sau, bản đang bán](../evidence/screens/06-content-selling.png) · [Sau, chủ](../evidence/screens/06-owner.png) · [Sau, nhân viên đơn](../evidence/screens/06-staff.png) · [Sau, kho](../evidence/screens/06-kho.png)

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ. "Sau" là lượt chạy thật trên bản sao.

| Tác vụ | Trước | Sau |
|---|---|---|
| Nhân viên nội dung chỉ đổi tiêu đề SEO của bản đang bán | Chọn dòng SKU → Sửa nội dung → chọn ngôn ngữ → gõ lại tên, cả đoạn mô tả và tiêu đề → chọn trạng thái → Xác nhận. Chọn nhầm "draft" là sản phẩm biến khỏi trang bán | Chọn mẫu → sửa ô tiêu đề → **Cập nhật trang bán**: **2 lần bấm**, chỉ gõ phần cần đổi |
| Viết bản tiếng Anh cho mẫu mới | Như trên, không thấy bản tiếng Việt để dịch | Cần nội dung mở sẵn → chọn mẫu → thẻ **Tiếng Anh** → gõ, bản tiếng Việt hiện mờ dưới từng ô → **Xuất bản**: 3 lần bấm. Đủ hai bản thì mẫu chuyển sang Chờ mở bán |
| Chủ mở bán mẫu đã đủ nội dung | Không biết mẫu nào đã đủ nội dung. Tìm dòng SKU, mở biểu mẫu đổi trạng thái | Chờ mở bán mở sẵn, mẫu đầu đã chọn → **Mở bán mẫu này** (trạng thái Kinh doanh chọn sẵn) → ghi lý do → **Lưu thay đổi**: 2 lần bấm |
| Chủ thêm phiên bản bán | Biểu mẫu chung, chọn mẫu trong danh sách | Chọn mẫu → **Thêm phiên bản** (mẫu đã chọn sẵn) → điền SKU, giá, màu, dung lượng, phí Care → **Xác nhận** |
| Hai người cùng sửa | Người lưu sau ghi đè, không ai biết | Khác ô: bấm lưu, trang gộp, bấm lưu lần nữa. Cùng ô: chọn **Lưu bản của tôi** hoặc **Dùng bản mới** |

## Kiểm chứng

Mọi lượt ghi là lệnh thật bằng nút thật trên bản sao `botzone_baseline_test_claude_ux`, sau đó đọc lại database. "Phiên khác" là một lệnh `update_translation` gửi thẳng qua API bằng tài khoản nội dung, giữa lúc trang đang sửa. DLL cuối là 755A2E41. Mọi ảnh và lượt ghi trong bảng chạy trên DLL này, trừ ảnh API cũ: ảnh đó chụp lúc 09:44 trên một bản build trước trong đợt, và phần nhận ra API cũ không đổi từ đó. Lượt tạo iPhone 17e, iPhone 17 Pro Max và lượt gỡ xuống đầu tiên chạy trên các bản build trong đợt; lỗi thấy ở các lượt đó ghi ở mục "Lỗi tìm thấy".

Vai trò: O chủ cửa hàng, D nhân viên đơn, K kho, C nội dung.

| Ca | Vai trò | Kết quả |
|---|---|---|
| **Từ mẫu mới tới mở bán.** iPhone 16e (P16E). Chủ bấm **Thêm mẫu sản phẩm** và điền mẫu: database có mẫu `draft` với hai bản nháp, tiêu đề tạm bằng tên. Mẫu nằm ở Cần nội dung, câu báo nói bước tiếp theo. Nhân viên nội dung tìm "iPhone 16e" (dòng ghi "Cả hai nháp · việc của bạn"), gõ mô tả và tiêu đề tiếng Việt → **Lưu nháp**: bản VI `draft` có chữ, mẫu vẫn ở Cần nội dung. → **Xuất bản**: VI `published`. Thẻ **Tiếng Anh**: dưới mỗi ô hiện chữ tiếng Việt để dịch → gõ → **Xuất bản**: EN `published`, dòng đổi thành "Chờ mở bán · chờ chủ cửa hàng", ô Chờ mở bán tăng lên 2. Chủ: **Thêm phiên bản** P16E-128-WHITE, 15.990.000 ₫, phí Care 500.000 ₫ → **Mở bán mẫu này** → **Lưu thay đổi**: mẫu `active`. Trang bán `iphone-16e` tiếng Việt và tiếng Anh đều trả 200 | O, C | PASS · [đã tạo](../evidence/screens/06-w-created.png) · [lưu nháp VI](../evidence/screens/06-w-vi-draft.png) · [xuất bản EN](../evidence/screens/06-w-en-published.png) · [thêm phiên bản](../evidence/screens/06-w-version-form.png) · [mở bán](../evidence/screens/06-w-launched.png) |
| **Trình sửa mở đúng chữ đang lưu (F06).** iPhone 17 Pro: bản VI nháp có mô tả, bản EN nháp chỉ có tên; mỗi thẻ mở đúng chữ của mình. iPhone 17e: hai bản đã xuất bản với mô tả khác nhau. `--products` mở 41/41 mẫu ở cả hai ngôn ngữ: tên, mô tả và tiêu đề trong ô khớp máy chủ | C | PASS · [VI](../evidence/screens/06-content.png) · [EN](../evidence/screens/06-content-en.png) |
| **Chỉ sửa tiêu đề SEO.** iPhone 17e (VI đang bán): đổi tiêu đề thành "iPhone 17e chính hãng \| BotZone" → **Cập nhật trang bán**. Database: chỉ `seo_title` đổi; tên, mô tả, trạng thái VI và cả bản EN giữ nguyên. **Hoàn tác** ở iPhone 17 Pro trả ô về chữ đang lưu, không gửi lệnh | C | PASS · [đã lưu](../evidence/screens/06-lost-retried.png) |
| **Gỡ xuống thành nháp.** iPhone 17e: **Gỡ xuống thành nháp** → câu hỏi kèm hệ quả → **Thôi**: không gửi lệnh, con trỏ về nút Gỡ xuống. Gỡ thật: **Gỡ xuống thành nháp** → xác nhận. Database: VI `draft`, EN vẫn `published`. Trang bán tiếng Việt 404, tiếng Anh 200. Con trỏ ở ô tên. **Xuất bản** lại: VI `published`, cả hai trang 200 | C | PASS · [câu hỏi](../evidence/screens/06-unpublish-confirm.png) · [đã gỡ](../evidence/screens/06-w-unpublished.png) · [xuất bản lại](../evidence/screens/06-w-republished.png) |
| **Phiên khác sửa ô khác: gộp.** Trang đang sửa tiêu đề VI của iPhone 17e; phiên khác lưu mô tả mới. Bấm **Cập nhật trang bán**: máy chủ trả 409, không ghi gì. Trang lấy mô tả mới vào, giữ tiêu đề đang sửa, báo "Phiên khác vừa lưu bản tiếng Việt: mô tả mới…". Bấm lần nữa: database có mô tả của phiên kia và tiêu đề của trang, vẫn `published` | C | PASS · [gộp](../evidence/screens/06-merge.png) · [đã lưu](../evidence/screens/06-merge-saved.png) |
| **Phiên khác sửa cùng ô: Dùng bản mới.** Hai phiên cùng sửa mô tả. Bấm lưu: 409, không ghi gì. Trang hiện mô tả của phiên kia ngay trên các ô, chữ đang nhập vẫn giữ. **Dùng bản mới** đưa ô về bản của phiên kia, không gửi lệnh; database vẫn là bản của phiên kia | C | PASS · [xung đột](../evidence/screens/06-clash.png) · [dùng bản mới](../evidence/screens/06-clash-theirs.png) |
| **Phiên khác vừa xuất bản: Lưu bản của tôi.** Trang mở bản VI đang nháp và sửa mô tả; phiên khác sửa mô tả rồi xuất bản. Bấm **Lưu nháp**: 409. **Lưu bản của tôi**: database có mô tả của trang và bản VI vẫn `published`, không bị gỡ xuống | C | PASS · [xung đột](../evidence/screens/06-keep-clash.png) · [đã lưu](../evidence/screens/06-keep-saved.png) |
| **Mất phản hồi.** Gửi qua proxy cắt phản hồi: trang báo chưa rõ kết quả, chữ vẫn giữ, bấm lại vẫn an toàn; con trỏ ở nút Cập nhật trang bán. Bấm lại: máy chủ trả kết quả đã lưu theo cùng khóa. Database có đúng 1 sự kiện `update_translation` cho lượt này | C | PASS · [chưa rõ kết quả](../evidence/screens/06-lost.png) · [sau khi bấm lại](../evidence/screens/06-lost-retried.png) |
| **Xuất bản bản nháp.** iPhone 17e VI đang nháp → **Xuất bản**: `published`, câu báo "Khách thấy ở trang tiếng Việt". Con trỏ bàn phím ở ô tên, không nhảy ra menu | C | PASS · [ảnh](../evidence/screens/06-w-publish.png) |
| **Trường `expected` qua API.** iPhone 16, bản VI: gửi đúng nội dung đang lưu thì ghi; gửi nội dung cũ thì 409 `CONTENT_CONFLICT` "Bản tiếng Việt vừa được lưu ở phiên khác nên chưa ghi gì"; không gửi `expected` thì ghi như trước | C | PASS |
| **Quyền.** Gửi lệnh qua API: chủ, nhân viên đơn và kho sửa nội dung; nhân viên đơn, kho và nội dung sửa giá, thêm phiên bản, đổi trạng thái mẫu. Cả 12 lệnh nhận 403, database không đổi. Tài khoản khách đọc `products`: 403. Trên trang, chỉ nội dung có ô sửa, chỉ chủ có nút bán hàng (`--products`) | O, D, K, C | PASS |
| **Biểu mẫu của chủ mở đúng mẫu.** **Thêm phiên bản** ở iPhone Air: mẫu iPhone Air chọn sẵn. **Sửa giá P17E-128-BLACK**: đúng SKU và giá 16.990.000. **Mở bán mẫu này**: Kinh doanh chọn sẵn. **Ghép phụ kiện** ở ốp iPhone 18 Pro Max: iPhone 18 Pro Max đứng đầu, đã tick | O | PASS · [thêm phiên bản](../evidence/screens/06-owner-add-version.png) · [sửa giá](../evidence/screens/06-owner-price-form.png) · [mở bán](../evidence/screens/06-owner-launch-form.png) · [ghép phụ kiện](../evidence/screens/06-compat.png) |
| **Đóng cửa sổ khi đang sửa dở.** Sửa tiêu đề iPhone 17 Pro rồi đóng cửa sổ: hộp "Nội dung chưa lưu" nêu mẫu và ngôn ngữ, nút mặc định là No. Enter giữ cửa sổ và chữ đang sửa; Hoàn tác trả về chữ đang lưu | C | PASS · [hộp hỏi](../evidence/screens/06-close-ask.png) · [sau Hoàn tác](../evidence/screens/06-close-reverted.png) |
| **API cũ (chưa có D17).** Trang báo "Cần cập nhật API cho trang Sản phẩm", các ô ghi "—", không mở trình sửa rỗng để khỏi lưu đè | C | PASS · [ảnh](../evidence/screens/06-old-api.png) |
| 1366×768: nội dung thấy ba ô và hai nút; bấm vào mô tả thì ô được cuộn vào tầm nhìn. Chủ thấy bảng phiên bản và ba nút ở chân khung | C, O | PASS · [nội dung](../evidence/screens/06-content-1366.png) · [bấm mô tả](../evidence/screens/06-content-1366-focus.png) · [chủ](../evidence/screens/06-owner-1366.png) |
| 1000×700: danh sách và chi tiết tách hai màn, có "← Danh sách" | C | PASS · [danh sách](../evidence/screens/06-1000-list.png) · [chi tiết](../evidence/screens/06-1000-detail.png) |
| Đường đọc `products`, 41 mẫu, 5 lần mỗi vai trò | O, D, K, C | PASS · mỗi lần 9–36 ms: chủ 10–13, nhân viên đơn 9–17, kho 13–36, nội dung 13–25. Tài khoản khách: 403 |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

UxChecks `--products` mới, đạt **52/52** trên DLL cuối, với 41 mẫu (sau lượt iPhone 16e): Cần nội dung 1, Chờ mở bán 1, Đang bán 38, Ngừng / lưu trữ 1; 3 mẫu có từ hai phiên bản. Bộ kiểm đăng nhập lần lượt bằng chủ, nội dung, nhân viên đơn và kho:

- Hàng chờ của mỗi mẫu được tính độc lập từ số liệu máy chủ (trạng thái kinh doanh, trạng thái và chữ của từng ngôn ngữ, phiên bản đang bán, nhóm), không lấy từ trang. Mỗi vai trò mở đúng hàng chờ của mình. Số trên các ô khớp máy chủ. Mọi mẫu có mặt đúng một lần, đúng hàng chờ (41/41).
- Mỗi vai trò mở mọi mẫu ở cả hai ngôn ngữ. Trình sửa của nhân viên nội dung mở đúng tên, mô tả và tiêu đề đang lưu, không trống khi máy chủ có chữ (F06). Nút theo trạng thái của ngôn ngữ đó (D17 3A), và nút lưu tắt cho tới khi sửa một ô.
- Ba vai trò còn lại đọc chữ đang lưu, không có ô sửa hay nút nội dung. Chỉ chủ có nút bán hàng: **Mở bán mẫu này** chỉ khi đủ hai bản đã xuất bản và có phiên bản đang bán, **Thêm phiên bản** trừ khi mẫu đã ngừng, **Sửa giá** khi mẫu có phiên bản. **Xem tồn ở Kho** chỉ chủ và kho thấy.
- Cả lượt chạy không gửi lệnh nghiệp vụ nào.

Cố ý làm hỏng mã, rồi khôi phục: cho trình sửa mở tên trống khi không có chữ đang sửa dở, và cho nút chính luôn là "Lưu nháp". Hai phép kiểm `products-content_staff-editor-opens-on-saved-text` và `products-content_staff-buttons-follow-state` trượt, đúng như mong đợi.

Các bộ kiểm khác chạy lại trên DLL cuối: `--care` 43/43; `--lot-selection` 39/39 (ở trang Sản phẩm, nay chọn lần lượt từng phiên bản của một mẫu có từ hai phiên bản, sắp theo cột Giá bán rồi F5; trước là 41 vì có các phép kiểm riêng cho bảng SKU chung, nay gộp vào phép kiểm phiên bản); `--returns` 37/37; `--refunds` 21/21; `--payments` 17/17; `--stock-counts` 29/29; `--order-queue` 68/68; `--overview-dialogs` 31/31. Bộ đầy đủ 343/343, chạy hai lần: trước và sau khi thêm iPhone 16e. Smoke: mặc định 35/35, `--redesign-only` 60/60, `--roles-only` 16/16, `--inventory-only` 13/13. RegressionChecks ngoại tuyến 6/6. Build lại solution Release từ đầu: 0 lỗi, 0 cảnh báo, DLL vẫn là 755A2E41. [Số liệu, mã băm và dữ liệu thử](../evidence/06-checks.json)

## Lỗi tìm thấy khi ghi thật và chụp ảnh, đã sửa

- **Ô mô tả chỉ còn 3 dòng ở 1920×1080 và bị cắt ở 1366×768,** vì tên, tiêu đề và ghi chú xếp chồng. Giờ tên và tiêu đề tìm kiếm đứng cạnh nhau. Khi khung thấp, câu ghi chú lúc chưa sửa và dòng mã mẫu nhường chỗ. Bấm vào ô nào thì trang cuộn ô đó vào tầm nhìn.
- **Ở 1920, khi viết bản tiếng Anh cho iPhone 17 Pro, đoạn mô tả tiếng Việt để đối chiếu bị ẩn.** Thứ tự nhường chỗ cũ ẩn chữ ngôn ngữ kia trước. Giờ dòng mã mẫu và dòng trang bán nhường trước, vì danh sách và chân khung đã có các thông tin đó. [Sau](../evidence/screens/06-content-en.png)
- **Lưu bản của tôi có thể làm mất phần phiên kia vừa sửa.** Bản đầu đè tên phiên kia vừa đổi, và gỡ trang mà phiên kia vừa xuất bản. Giờ trang gộp theo từng ô: ô chỉ phiên kia sửa thì lấy theo phiên kia. Trạng thái xuất bản phiên kia vừa đặt được giữ, chỉ nút Gỡ xuống thành nháp mới gỡ.
- **Sau Xuất bản hoặc Mở bán, con trỏ bàn phím nhảy ra menu bên trái,** vì nút vừa bấm bị khóa trong lúc gửi rồi ẩn đi. Giờ con trỏ về ô tên, đặt ở cuối chữ và không bôi đen, nên gõ nhầm không thay mất tên. Khi chưa lưu được, ví dụ mất phản hồi, con trỏ về đúng nút vừa bấm để bấm lại bằng Enter. Bấm Thôi ở bước gỡ xuống thì con trỏ về nút Gỡ xuống thành nháp.
- **Ghép phụ kiện không cho thấy mẫu đang ghép:** iPhone 18 Pro Max nằm giữa danh sách 40 mẫu, phải tick "Chỉ mục đã chọn" mới thấy. Giờ mẫu đang ghép nằm đầu danh sách. [Sau](../evidence/screens/06-compat.png)
- **Tiêu đề cột Còn bán bị cắt** trong bảng phiên bản. Đã đặt độ rộng tối thiểu.
- **Ở 1366, chân khung che bảng phiên bản của chủ.** Câu ở chân khung lúc chưa làm gì nay ẩn khi khung thấp, cho cả người chỉ xem.
- **Nhân viên nội dung lưu xong mà mẫu đã sang hàng chờ khác thì trang vẫn đứng ở mẫu đó.** Giờ trang chọn mẫu kế tiếp trong hàng chờ và báo "Mẫu chuyển sang «Chờ mở bán»". Khi đang tìm kiếm, trang giữ mẫu vừa lưu. Sau lệnh của chủ (thêm phiên bản, mở bán), trang đi theo mẫu để chủ thấy kết quả: mở bán xong thì chuyển sang Đang bán, mẫu vẫn được chọn.
- **Tab "Thông số & ảnh" hiện sai chữ** trong biểu mẫu chung. Ký tự `&` nay được giữ.
- **Bộ kiểm cũ không theo kịp trang mới.** `--lot-selection`, bộ đầy đủ và Smoke vẫn tìm bảng SKU chung ở trang Sản phẩm; nay chúng đọc theo trang mới. Khi chuyển phép kiểm "giữ cột đã chọn" của Smoke khỏi trang Sản phẩm, Claude đặt nó ở trang Nhà cung cấp. Bảng đó không có cột ẩn nào, nên phép kiểm bị bỏ qua mà không báo, và Smoke redesign còn 59 phép kiểm thay vì 60. Phép kiểm nay chạy ở trang Nhóm sản phẩm và báo lỗi nếu thiếu điều kiện.

## Chưa chạy

- DPI 100/150/200% và tương phản cao. Mới kiểm ở 125%.
- Nhân viên thật dùng thử.
- Hộp hỏi khi đóng cửa sổ dùng `MessageBox` của Windows, nên chữ nút (Yes/No) theo ngôn ngữ Windows của máy, không theo ứng dụng.
- Ảnh, ảnh 3D và thông số kỹ thuật vẫn sửa ở biểu mẫu chung trong nhóm Nội dung. Phần này không thuộc đợt này.

## Điểm tự chấm

| Tiêu chí | Trọng số | Codex | Claude | Vì sao chưa 5 |
|---|---|---|---|---|
| Luồng và bàn giao | 30 | 1 | **5** | Trình sửa mở đúng chữ đang lưu của từng ngôn ngữ. Mỗi vai trò mở thẳng hàng chờ của mình. Đủ hai bản thì mẫu sang Chờ mở bán và chủ mở bán ngay trong trang. Bản đang bán không còn bị gỡ nhầm |
| Dễ dùng | 25 | 2 | 4 | Chưa có nhân viên thật thử. Ở 1366×768, ô mô tả còn 3 dòng và chữ ngôn ngữ kia bị ẩn. Bảng phiên bản phải cuộn mới thấy |
| Thông tin và quyền | 15 | 2 | **5** | Nội dung, trạng thái xuất bản, phiên bản và số còn bán đều do máy chủ trả. Quyền giữ nguyên: chỉ nhân viên nội dung sửa chữ, chỉ chủ sửa giá và mở bán |
| Thẩm mỹ | 15 | 3 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | chưa xác minh | 4 | Đã thử gộp, xung đột cùng ô, giữ trạng thái, mất phản hồi, API cũ, hộp hỏi khi đóng và 12 lệnh bị từ chối quyền. Con trỏ bàn phím ở lại trong trang sau mỗi lệnh. Chỉ kiểm ở 125%, chưa thử tương phản cao |
| Trực quan hóa | 5 | 3 | 4 | Thẻ ngôn ngữ có trạng thái, dòng trang bán, số ký tự. Chưa có xem trước trang bán |

**89/100**, trên mốc PASS 85.

## Câu hỏi cho Khang

1. **06 có đạt không?** Nếu chưa, chỉ ra màn hình hoặc bước cần sửa.
2. **Đợt kế.** Theo thứ tự bảng là 15 (dòng 5): gắn ảnh riêng vào hồ sơ ở bước kiểm định từ xa. Claude đề xuất làm 15.
3. **D13, dữ liệu cũ trên `botzone`.** Vẫn chờ kết quả câu 1 trong [14-d13-stale-quarantine.sql](../evidence/14-d13-stale-quarantine.sql). Claude không chạy câu nào trên `botzone`.

## Để xem trên máy của Khang

Bản exe trong `artifacts/admin/win-x64` đã cập nhật (DLL 755A2E41). Nếu exe đang mở, đóng rồi mở lại để thấy bản mới.

Trang Sản phẩm & phiên bản cần API chạy từ mã nguồn hiện tại (D17). API ở cổng 5080 đang chạy mã cũ: trang sẽ báo "Cần cập nhật API cho trang Sản phẩm", các ô ghi "—" và không mở trình sửa. Có hai cách:

- Dùng API thử `http://127.0.0.1:18572` (bản sao `botzone_baseline_test_claude_ux`). Ở màn đăng nhập của bản exe, đổi ô địa chỉ API thành `http://127.0.0.1:18572`. Nếu API thử đã tắt (ví dụ máy khởi động lại): mở Docker Desktop, rồi chạy trong Git Bash `bash C:/Users/khang/AppData/Local/Temp/claude/s/489210945362/scratchpad/api.sh`. Bản sao có sẵn:
  - iPhone 17 Pro ở Cần nội dung: bản tiếng Việt nháp đã có mô tả, bản tiếng Anh mới có tên. Đăng nhập `content@botzone.local` để thử viết và xuất bản.
  - iPhone Air ở Chờ mở bán. Đăng nhập `owner@botzone.local` để thử Thêm phiên bản và Mở bán.
  - iPhone 17e, iPhone 17 Pro Max và iPhone 16e đang bán. iPhone 16e là mẫu Claude tạo trong lượt kiểm chính.
  - Ốp iPhone 18 Pro Max để thử Ghép phụ kiện.
- Build và chạy lại API của Khang từ mã nguồn hiện tại. Database `botzone` cần chạy `scripts/migrate-ef.ps1` trước, vì migration `StockAdjustmentDecisionNote` của đợt 10 ([D10](../decisions.md)). D17 không thêm migration.
