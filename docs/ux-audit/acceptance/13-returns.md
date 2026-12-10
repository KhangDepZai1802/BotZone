# 13 · Trả hàng · ĐÃ NGHIỆM THU VÒNG 2

## Vòng 2 · 05/12/2026

Vòng 1 chấm 80/100, dưới mốc 85, phần thiếu nằm ở API đọc. Khang trả lời: "điểm thiếu đều do giới hạn của API thì bạn làm lại api cho đạt đi … cái gì chưa đủ/thiếu thì bạn thêm vào cho nó tốt hơn đi" và "Có duyệt đổi API cho 3 khoảng trống" ([D12](../decisions.md)). Vòng 2 làm cả ba khoảng trống A, B, C. Claude sửa thêm các lỗi tìm thấy khi ghi thật.

Không đổi quyền, không đổi schema database, không thêm thư viện. Mọi thay đổi máy chủ nằm trong `AfterSalesService`, `ReadService` và tệp mới `ReturnRecord.cs`.

### Thay đổi API đã duyệt

| Khoảng trống | Trước | Sau |
|---|---|---|
| A. Món trong hồ sơ | Đường đọc hồ sơ chỉ trả dòng `return_requests`. Trang hiện cả đơn gốc và nhắc đối chiếu | `api/admin/data/returns` trả thêm `items`: tên, SKU, tùy chọn, số lượng, số máy, và món khách báo đã nhận khi giao sai. Trả thêm `evidence`: ảnh khách gửi và ảnh kho chụp. Ảnh riêng tư đọc qua đường `api/media/{id}` có sẵn, quyền giữ nguyên |
| B. Gửi trả lại hàng | Chỉ ghi vào nhật ký. Nhân viên đơn không đọc được, hai máy có thể ghi hai lần | `resolve_return` lưu mã vận đơn, ghi chú, người gửi và giờ gửi lên chính hồ sơ. Lần ghi thứ hai bị từ chối: "Hồ sơ này đã ghi gửi trả lại hàng, mã vận đơn X. Không ghi lần hai". Máy chủ kiểm cả hồ sơ lẫn nhật ký của các hồ sơ cũ. Gửi lại cùng một lệnh khi mất phản hồi vẫn chỉ ghi một lần |
| C. Ghi chú từng bước | Mỗi bước ghi đè `inspection_result`, nên ghi chú tiếp nhận mất khi kho kiểm | Mỗi bước thêm phần của mình vào `inspection_result`: tiếp nhận, nhận hàng, kiểm hàng, quyết định của chủ, gửi trả. Mỗi phần có ghi chú, người làm và giờ làm. Đường đọc trả `history` theo thứ tự thời gian. Hồ sơ cũ được dựng lại từ nhật ký, và hồ sơ đã lập chứng từ có số chứng từ. Kho không nhận số tiền |

Thêm một sửa nhỏ: duyệt hồ sơ chờ quyết định mà không có kết quả kiểm từng trả HTTP 500. Nay máy chủ trả 409 "Hồ sơ chưa có kết quả kiểm hàng nên chưa duyệt được" và không ghi gì.

`inspection_result` vẫn là cột text như cũ. Dữ liệu cũ dạng chữ được giữ thành `legacyNote` khi bước sau ghi thêm.

### Thay đổi giao diện

| Trước vòng 2 | Sau vòng 2 |
|---|---|
| Ba thẻ ghi chú rời, chỉ có ghi chú còn sót lại | **Diễn biến hồ sơ**, mới nhất ở trên: khách gửi yêu cầu, duyệt gửi trả, hàng về kho, kho kiểm, lập chứng từ hoặc từ chối, gửi trả lại, hoàn tiền. Mỗi dòng có người làm, giờ làm và ghi chú. Bước còn chờ người khác nằm đầu dòng với chấm rỗng, ví dụ "Chờ khách gửi hàng về kho" |
| Không biết khách trả món nào | **Hàng khách trả**: tên, SKU, số máy, số lượng. Giao sai món thì có thêm câu "Khách báo đã nhận: «…»". Trả một phần thì có câu "Đơn gốc có N sản phẩm, khách trả M" |
| Không thấy ảnh khách gửi | Ảnh thu nhỏ. Bấm hoặc Enter để xem lớn; phím ← → chuyển ảnh, Esc đóng. Ảnh không còn trong thư viện hoặc không có quyền xem thì ô ảnh nói ngắn gọn, dòng trên ảnh nói đủ lý do |
| Trang nhớ lần gửi trả chỉ trên máy vừa ghi | Mã vận đơn hiện cho mọi vai trò, trên mọi máy. Đã gửi rồi thì không còn nút gửi trả |
| Hồ sơ đã hoàn tiền nằm lẫn với hồ sơ chờ hoàn | Ô Đã lập chứng từ ghi "N chưa hoàn tiền". Hồ sơ đã hoàn có nhãn **Đã hoàn tiền** và dòng hoàn tiền trong diễn biến |
| Nhân viên đơn mở trang vào hàng đợi trống | Không có hồ sơ chờ tiếp nhận mà còn hàng chờ gửi trả thì trang mở thẳng hàng đợi Đã từ chối. Ô này ghi "N chờ gửi trả lại hàng, việc của bạn" |
| Thông tin hồ sơ cùng một thứ tự cho mọi bước | Ở bước tiếp nhận và kiểm hàng, hàng và ảnh lên đầu. Ở bước quyết định, gửi trả và hồ sơ đã đóng, diễn biến lên đầu, nên chủ thấy kết quả kiểm ngay khi mở |

[Tiếp nhận, có ảnh](../evidence/screens/13b-intake.png) · [Xem ảnh lớn](../evidence/screens/13b-photo-viewer.png) · [Kho kiểm](../evidence/screens/13b-inspect.png) · [Chủ quyết định](../evidence/screens/13b-decide.png) · [Đã lập chứng từ](../evidence/screens/13b-credited.png) · [Kho xem hồ sơ đã lập, không có tiền](../evidence/screens/13b-warehouse-credited.png) · [Đã hoàn tiền](../evidence/screens/13b-closed.png) · [Gửi trả từ máy khác](../evidence/screens/13b-sentback-other-machine.png)

### Kiểm chứng vòng 2

Mọi lượt ghi là lệnh thật trên bản sao `botzone_baseline_test_claude_ux`. API thử chạy từ mã nguồn hiện tại: DLL máy chủ trùng mã băm với bản build từ nguồn. Mỗi lượt ghi đều đọc lại database. Khách demo gửi yêu cầu và ảnh qua API. Bước của vai trò khác, khi một ca cần, cũng là lệnh thật qua API.

| Ca | Vai trò | Kết quả |
|---|---|---|
| Đi hết một hồ sơ trên DEMO-PAG006, có 2 ảnh. Nhân viên đơn duyệt bằng ghi chú soạn sẵn. Kho bấm **Nhận hàng, kiểm sau**, rồi ghi Mới nguyên, đủ điều kiện. Chủ lập chứng từ, giữ cách ly: CN-20261205042142-E9FFCDD7, 100.006 ₫. Database giữ đủ ghi chú của cả bốn bước | D, K, O | PASS · [kho xem lại](../evidence/screens/13b-warehouse-credited.png) · [chủ xem lại](../evidence/screens/13b-credited.png) |
| Gửi trả PAG005 bằng nút, mã GHN-PAG005-02. Sau đó nv02 gửi trùng qua API: máy chủ từ chối. Database có đúng 1 dòng nhật ký, mã vận đơn nằm trên hồ sơ | D | PASS · [đang nhập](../evidence/screens/13b-sendback-filled.png) · [đã gửi](../evidence/screens/13b-sendback-done.png) |
| **Xung đột gửi trả**: nv02 gửi VTP-PAG005-88 qua API trước, rồi nv01 bấm gửi. Máy chủ từ chối lượt của nv01. Trang hiện dòng gửi trả của nv02 và bỏ ô nhập | D | PASS · [ảnh](../evidence/screens/13b-conflict.png) |
| **Mất phản hồi** khi duyệt PAG001: proxy chuyển lệnh tới máy chủ rồi cắt kết nối. Trang báo chưa rõ kết quả và giữ nguyên ghi chú. Bấm lại thì hồ sơ đã duyệt: database có 1 dòng nhật ký, khách nhận đúng 2 thông báo (gửi yêu cầu và duyệt) | D | PASS · [chưa rõ kết quả](../evidence/screens/13b-drop-unknown.png) · [sau khi bấm lại](../evidence/screens/13b-drop-retry.png) |
| Hoàn tiền PAG011 xong thì hồ sơ đóng. Trang để hồ sơ ở Đã lập chứng từ, nhãn Đã hoàn tiền, có dòng hoàn tiền trong diễn biến | D | PASS · [ảnh](../evidence/screens/13b-closed.png) |
| Ảnh: bấm ảnh thu nhỏ thì mở ảnh lớn, ← → chuyển ảnh, Esc đóng. Ảnh có trong hồ sơ nhưng không còn trong thư viện hiện "Không còn ảnh", dòng trên ghi "1 ảnh không còn trong thư viện" | D, O | PASS · [xem lớn](../evidence/screens/13b-photo-viewer.png) · [ảnh mất](../evidence/screens/13b-photo-missing.png) |
| Hồ sơ cũ 4BA8200C (thiếu kết quả kiểm). Chủ gửi lệnh duyệt qua API: 409 kèm câu giải thích. Database không đổi: 0 dòng nhật ký mới, 0 chứng từ mới | O | PASS |
| Kho không thấy số tiền nào trong diễn biến. Tên khách hiện "Khách", vì kho không được đọc danh sách khách | K | PASS · [ảnh](../evidence/screens/13b-warehouse-credited.png) |
| 1000×700: danh sách và chi tiết tách hai màn, có nút "← Danh sách" | D | PASS · [ảnh](../evidence/screens/13b-intake-1000.png) |
| 1366×768: lựa chọn và nút luôn ở chân khung | K, O | PASS · [kho](../evidence/screens/13b-inspect-1366.png) · [chủ](../evidence/screens/13b-decide-1366.png) · [sau khi thu nhỏ cửa sổ](../evidence/screens/13b-intake-1366-resized.png) |
| Đường đọc hồ sơ với 17 hồ sơ, 5 lần mỗi vai trò | O, D, K | 7–9 ms mỗi lần |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

UxChecks `--returns` tăng từ 28 lên 37 phép, chạy trên DLL cuối và đạt 37/37. Phép mới:

- Món và ảnh trên trang phải khớp `items` và `evidence` máy chủ trả cho từng hồ sơ.
- Mã vận đơn phải hiện ở các hồ sơ đã gửi trả.
- Cả kho cũng thấy số chứng từ đọc từ hóa đơn.
- Diễn biến của kho không có số tiền.
- Hồ sơ đã gửi trả, ghi trên hồ sơ hoặc trong nhật ký, không còn nút gửi trả.

Phép kiểm tính đã gửi trả từ nhật ký và hồ sơ, không dùng dữ liệu của trang. [Số liệu, mã băm và fixture](../evidence/13-checks.json)

Kiểm thử tích hợp hậu mãi (`tests/BotZone.IntegrationTests/AfterSalesChecks.cs`) gọi thẳng dịch vụ C# trên bản sao, mỗi kịch bản tự hoàn tác. Kết quả **13/14**. Ca trượt thuộc Care, không thuộc trả hàng: bản sao còn một hồ sơ Care mở trên thiết bị G07, tạo ngày 03/12 lúc rà module 16. Mã Care không đổi so với commit gần nhất. Claude chưa chạy cả bộ trên một bản sao sạch, vì tạo database mới cần quyền superuser của Postgres. Quyền đó bị chặn khi Claude thử.

Lỗi tìm thấy trong vòng 2, đã sửa:

- **Gửi trả bị máy khác ghi trước** thì nút và ô nhập vẫn còn, vì trạng thái hồ sơ không đổi. Nay trang so cả bước của người đang xem.
- **Ở 1920×1080, phần quyết định ghim ở chân khung che mất ảnh và diễn biến.** Đầu khung gọn lại: mã đơn và nhãn bước chung một dòng. Thứ tự nội dung đổi theo bước.
- **Thu nhỏ cửa sổ từ 1920 về 1366** thì giữa ô ghi chú và nút còn một khoảng trống lớn. Khung được xếp lại sau khi bỏ chú thích và ghi chú soạn sẵn. [Ảnh sau sửa](../evidence/screens/13b-intake-1366-resized.png)
- **Ô ảnh bị mất cắt chữ** thành "Ảnh không còn". Ô ảnh nay ghi ngắn, dòng trên ảnh nói đủ lý do.
- **Lệnh duyệt trên hồ sơ thiếu kết quả kiểm trả HTTP 500.** Nay trả 409 kèm lý do.

Vòng 1 để trang tự nhớ lần gửi trả trên máy vừa ghi. Vòng 2 bỏ cách đó, dùng bản ghi trên hồ sơ (khoảng trống B).

### Điểm tự chấm

| Tiêu chí | Trọng số | Điểm | Vì sao chưa 5 |
|---|---|---|---|
| Luồng và bàn giao | 30 | 4 → **5** | Trang đủ mọi bước. Mỗi người thấy bước trước đã ghi gì, và biết bước kế thuộc về ai. Ngoài trang này còn một lỗi máy chủ: hàng đã gửi trả vẫn tính trong khu cách ly ở trang Kho (câu 2) |
| Dễ dùng | 25 | 4 | Chưa có nhân viên thật thử. Ở 1366×768, khi phần quyết định ghim ở chân khung, thông tin hồ sơ còn khoảng hai dòng; hàng, ảnh và diễn biến phải cuộn |
| Thông tin và quyền | 15 | 4 → **5** | Đủ món, ảnh, ghi chú từng bước, mã vận đơn; kho không thấy tiền |
| Thẩm mỹ | 15 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | 4 | Đã thử mất phản hồi, xung đột, phím cho ảnh. Mới chỉ kiểm ở 125%, chưa thử tương phản cao |
| Trực quan hóa | 5 | 4 → **5** | Có diễn biến hồ sơ theo thời gian và thanh bước |

**Vòng 1: 80/100. Vòng 2: 90/100**, trên mốc PASS 85. Codex chấm baseline 42/90 điểm có bằng chứng.

### Cần Khang quyết

1. **13 vòng 2 có đạt không?** Khuyến nghị: đạt.
2. **Hàng đã gửi trả lại khách vẫn tính là hàng cách ly ở trang Kho.** Đây là lỗi máy chủ có từ trước, Claude chưa sửa vì nó là quy tắc nghiệp vụ. Trên bản sao, 2/5 dòng cách ly là hàng đã gửi trả: PAG001 và PAG005 (GHN-PAG005-02). Khuyến nghị A: khi nhân viên đơn ghi gửi trả, máy chủ chuyển các dòng cách ly của hồ sơ sang trạng thái có sẵn `disposed`, ghi kèm mã vận đơn; máy có số serial trở về `shipped`. Không đổi schema, không đổi quyền. Phương án B: giữ nguyên, kho tự đối chiếu. Có thể làm cùng đợt 14.
3. **Hồ sơ cũ thiếu kết quả kiểm.** Trên bản sao, 4BA8200C ở bước chờ quyết định mà không có kết quả kiểm. Máy chủ nay từ chối rõ ràng, trang khóa nút và giải thích. Khang có thể tự kiểm database thật bằng câu chỉ đọc sau. Claude không chạy câu này trên database `botzone`.

   ```sql
   SELECT id, created_at FROM return_requests
   WHERE state = 'inspected' AND (inspection_result IS NULL OR inspection_result NOT LIKE '%"eligible"%');
   ```

### Để xem trên máy của Khang

Bản exe trong `artifacts/admin/win-x64` đã cập nhật. Trang Trả hàng vòng 2 cần API chạy từ mã nguồn hiện tại. API đang chạy ở cổng 5080 là bản cũ. Với bản cũ, trang vẫn mở được nhưng không có món, ảnh hay diễn biến, và máy chủ chưa chặn gửi trả trùng. Có hai cách:

- Đăng nhập vào API thử `http://127.0.0.1:18571` (bản sao `botzone_baseline_test_claude_ux`), như cửa sổ Claude đã mở sẵn.
- Build và chạy lại API của Khang từ mã nguồn hiện tại. Database `botzone` cần chạy `scripts/migrate-ef.ps1` trước, vì migration `StockAdjustmentDecisionNote` của đợt 10 ([D10](../decisions.md)).

## Vòng 1 · 05/12/2026

Giữ nguyên để đối chiếu. Ba khoảng trống API, cách nhớ lần gửi trả và điểm 80/100 dưới đây đã được vòng 2 thay.

05/12/2026. Làm cùng đợt với 04 vòng 2, theo lời Khang "chốt đợt kế 13" và "trong đợt này bạn làm luôn 13" ([D11](../decisions.md)). Claude giữ kết luận F13 của Codex: trang cũ cho mọi nút hiện trên mọi dòng. Trước khi sửa, ảnh chụp lại cho thấy nút "Trả lại hàng không đủ điều kiện" trên một hồ sơ khách vừa gửi. Claude bổ sung các lỗi tìm thấy khi ghi thật trên bản sao, ghi ở cuối biên bản.

Không đổi API, quyền, database hay quy tắc trả hàng. Trang mới chỉ gọi năm lệnh có sẵn: `approve_return_intake`, `receive_return`, `inspect_return`, `approve_return`, `resolve_return`. Phần đọc thêm dùng các đường đọc hiện có: chi tiết đơn gốc, hóa đơn (để lấy số chứng từ giảm), danh sách hoàn tiền, và nhật ký `return_rejected_goods` với chủ cửa hàng.

### Trước và sau

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView. Dòng chỉ có mã hồ sơ dạng GUID, không có mã đơn, tên khách hay bước hiện tại dễ đọc | Trang riêng "Trả hàng" với năm hàng đợi: **Chờ tiếp nhận / Chờ kiểm hàng / Chờ quyết định / Đã lập chứng từ / Đã từ chối**. Mỗi vai trò mở thẳng hàng đợi của mình. Dòng có mã đơn, tên khách, lý do, bước hiện tại và thời gian chờ, chờ lâu nhất ở trên |
| Mọi nút hiện trên mọi dòng, kể cả bước đã qua. Bấm rồi mới bị máy chủ từ chối | Chỉ hiện bước mà vai trò được làm ở trạng thái đó. Nhân viên đơn tiếp nhận hồ sơ khách vừa gửi. Kho ghi kết quả kiểm khi hồ sơ đã duyệt hoặc hàng đã về, và có thêm **Nhận hàng, kiểm sau** khi hàng mới về. Chủ cửa hàng lập chứng từ giảm hoặc xác nhận từ chối sau khi kho kiểm. Nhân viên đơn gửi trả lại hàng bị từ chối sau kiểm. Ở mọi trường hợp khác trang chỉ hiện thông tin, kèm câu nói ai đang giữ hồ sơ |
| Biểu mẫu chung, chọn tình trạng trong danh sách thả xuống | Lựa chọn nằm ngay cạnh nút: tình trạng thực nhận (Mới nguyên, Đã mở hộp, Đã dùng, Lỗi), kết luận đủ điều kiện, hàng về đâu. Có ghi chú soạn sẵn cho từng bước. Câu trên nút nói trước kết quả, ví dụ "Hàng vào khu cách ly. Chủ cửa hàng lập chứng từ giảm và có thể cho hàng về tồn bán mới" |
| Chọn "về tồn" được với cả hàng đã dùng, gửi đi mới bị từ chối | **Về tồn bán mới** chỉ bật khi kho ghi Mới nguyên và lý do không phải giao sai món. Khi bị khóa, lựa chọn mờ đi và câu trên nút nói lý do |
| Không thấy ghi chú của các bước trước | Thẻ ghi chú của từng bước: ai tiếp nhận và nói gì với khách, ai kiểm và kết luận gì, lúc nào. Hồ sơ đã lập chứng từ hiện số chứng từ, số tiền, lý do và các lần hoàn tiền. Hồ sơ đã gửi trả lại hiện người gửi và ghi chú |
| Không thấy hạn trả | Ba mốc: ngày giao, ngày khách yêu cầu, hạn trả theo chính sách của đơn |

[Trước, nhân viên đơn](../evidence/screens/13-before-order-staff.png) · [Trước, kho](../evidence/screens/13-before-warehouse.png) · [Trước, chủ](../evidence/screens/13-before-owner.png) · [Sau, tiếp nhận](../evidence/screens/13-intake.png) · [Sau, kiểm hàng](../evidence/screens/13-inspect-filled.png) · [Sau, quyết định](../evidence/screens/13-credit.png)

### Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ, không bấm giờ. "Sau" là lượt chạy thật trên bản sao.

| Tác vụ | Trước | Sau |
|---|---|---|
| Nhân viên đơn tiếp nhận hồ sơ | Tìm dòng theo GUID → mở chi tiết → chọn tác vụ → biểu mẫu → chọn duyệt hay từ chối → gõ ghi chú → gửi: 2 cửa sổ | Hồ sơ chờ lâu nhất đã chọn sẵn → bấm ghi chú soạn sẵn → **Duyệt gửi trả**: **2 lần bấm**, 1 màn hình. Xong tự sang hồ sơ kế |
| Kho ghi kết quả kiểm | Như trên, thêm hai danh sách thả xuống | Chọn tình trạng → chọn kết luận → ghi chú soạn sẵn → **Ghi kết quả kiểm**: 4 lần bấm |
| Chủ lập chứng từ giảm | Như trên, gõ thêm lựa chọn về tồn | (Về tồn bán mới) → ghi chú soạn sẵn → **Lập chứng từ giảm**: 2–3 lần bấm |
| Biết hồ sơ đang chờ ai | Đọc mã trạng thái | Nhãn bước trên dòng và câu ở chân khung, 0 lần bấm |
| Xem chứng từ giảm của hồ sơ | Sang Hóa đơn, tìm đơn, mở hóa đơn | Số chứng từ nằm ngay trên thẻ. **Xem chứng từ trong hóa đơn**: 1 lần bấm |

### Kiểm chứng

Mọi lượt ghi là lệnh thật bằng nút thật trên bản sao `botzone_baseline_test_claude_ux`, sau đó đọc lại database. Hồ sơ trả hàng mới được tạo bằng tài khoản khách demo qua API. Bước của vai trò khác, khi cần cho một ca, cũng chạy bằng lệnh thật qua API.

| Ca | Vai trò | Kết quả |
|---|---|---|
| Bấm Duyệt gửi trả khi chưa có ghi chú: trang báo "Nhập ghi chú từ 5 ký tự…", không gửi gì | D | PASS · [ảnh](../evidence/screens/13-intake-no-note.png) |
| Duyệt DEMO-PAG001 bằng **bấm đúp**: 1 lần ghi, khách nhận đúng 1 thông báo cho bước này. Duyệt thêm PAG003, PAG005, PAG011; từ chối PAG006. Database lưu đúng ghi chú và kết quả | D | PASS · [trước](../evidence/screens/13-intake.png) · [đã duyệt](../evidence/screens/13-intake-approved.png) · [từ chối](../evidence/screens/13-intake-reject.png) · [sau từ chối](../evidence/screens/13-intake-rejected.png) |
| Nút Ghi kết quả kiểm tắt tới khi chọn đủ tình trạng và kết luận | K | PASS · [ảnh](../evidence/screens/13-inspect-empty.png) |
| PAG003 Mới nguyên, đủ điều kiện. PAG005 **Nhận hàng, kiểm sau** rồi Đã dùng, không đủ điều kiện. PAG011 Đã mở hộp, đủ điều kiện. Database ghi người kiểm là kho | K | PASS · [đã chọn](../evidence/screens/13-inspect-filled.png) · [hàng đã về](../evidence/screens/13-inspect-received.png) · [sau](../evidence/screens/13-inspect-after.png) |
| Chủ lập chứng từ PAG003 với **Về tồn bán mới**: chứng từ CN-20261205022737-176ACFE3, 100.003 ₫. Kho có một dòng nhập lại +1 từ trả hàng. Bấm trước khi có ghi chú thì bị chặn, không gửi gì | O | PASS · [ảnh](../evidence/screens/13-credit-done.png) |
| Chủ lập chứng từ PAG011 (giao sai món, đã mở hộp): Về tồn bán mới bị khóa. Chứng từ CN-20261205022742-26D7254B, 100.011 ₫. Dòng kho ghi 0, hàng ở lại cách ly | O | PASS · [lựa chọn bị khóa](../evidence/screens/13-credit-locked.png) |
| Chủ xác nhận từ chối PAG005 (kho kết luận không đủ điều kiện): hồ sơ sang Đã từ chối, chờ gửi trả hàng | O | PASS · [trước](../evidence/screens/13-refuse.png) · [sau](../evidence/screens/13-refuse-done.png) |
| Hồ sơ cũ 4BA8200C ở bước chờ quyết định nhưng không có kết quả kiểm: nút khóa, giải thích máy chủ không duyệt được. Mở từ Tổng quan cũng tới đúng hồ sơ này | O | PASS · [ảnh](../evidence/screens/13-legacy.png) · [từ Tổng quan](../evidence/screens/13-from-overview.png) |
| Hồ sơ đã lập chứng từ hiện số chứng từ, số tiền, lúc lập, lý do và hoàn tiền. Nhân viên đơn cũng thấy | O, D | PASS · [chưa hoàn](../evidence/screens/13-credited.png) · [đã hoàn](../evidence/screens/13-credited-refunded.png) · [nhân viên đơn](../evidence/screens/13-credited-staff.png) |
| Gửi trả lại PAG005 khi chưa có mã vận đơn: bị chặn, không gửi gì. Có mã GHN-PAG005-01 thì nhật ký ghi đúng mã và ghi chú | D | PASS · [ảnh](../evidence/screens/13-sendback.png) |
| Gửi trả lại PAG001: xong thì nút biến mất, thẻ hiện mã vận đơn. Rời trang rồi quay lại vẫn vậy. Database có đúng 1 bản ghi | D | PASS · [ảnh](../evidence/screens/13-sendback-done.png) |
| Chủ thấy "Nhân viên 01 đã gửi trả lại hàng" kèm ghi chú | O | PASS · [ảnh](../evidence/screens/13-sendback-owner.png) |
| **Xung đột**: nv02 duyệt hồ sơ qua API, rồi nv01 bấm Duyệt gửi trả. Máy chủ từ chối, không ghi thêm. Trang báo hồ sơ "vừa chuyển sang «Khách đang gửi hàng» ở phiên khác" và mở hồ sơ ở hàng đợi mới | D | PASS · [ảnh](../evidence/screens/13-conflict.png) |
| Công việc kho → hàng Kiểm định → Mở hồ sơ trên một hồ sơ trả hàng: tới đúng hồ sơ ở Trả hàng | K | PASS · [ảnh](../evidence/screens/13-from-warehouse-home.png) |
| 1366×768 ở 125%: lựa chọn và ghi chú luôn nằm cạnh nút, phần thông tin hồ sơ cuộn | K, O | PASS · [kho](../evidence/screens/13-inspect-1366.png) · [chủ](../evidence/screens/13-credit-1366.png) · [lựa chọn khóa](../evidence/screens/13-credit-locked-1366.png) · [đã lập](../evidence/screens/13-credited-1366.png) |
| Mất phản hồi khi đang ghi, DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

UxChecks `--returns` mới, 28/28: đăng nhập ba vai trò, mở mọi hồ sơ ở mọi hàng đợi. Với mỗi hồ sơ, bước mà trang cho làm phải khớp quy tắc máy chủ, tính độc lập từ trạng thái và kết quả kiểm. Mỗi nút được bấm khi chưa chọn gì và chưa có ghi chú, và trang phải tự chặn, nói lý do, không gửi lệnh. Về tồn bán mới chỉ bật khi được phép. Số chứng từ đọc từ chính hóa đơn phải hiện cho chủ và nhân viên đơn. [Số liệu và mã băm DLL](../evidence/13-checks.json)

Lỗi tìm thấy khi ghi thật và chụp ảnh, đã sửa trong đợt này:

- **Ở 1366×768, lựa chọn của kho bị đẩy vào vùng cuộn.** Giờ chú thích nhường chỗ trước, rồi ghi chú soạn sẵn, rồi phần thông tin hồ sơ. Lựa chọn chỉ rời nút khi khung quá thấp.
- **Vị trí lựa chọn được tính lại sau mỗi lần chọn**, nên khi câu giải thích dài thêm một dòng thì lựa chọn có thể nhảy chỗ. Giờ vị trí cố định theo hồ sơ, bước và kích thước khung.
- **"Về tồn bán mới" bị khóa nhưng trông như còn chọn được.** `SegmentTabs` dùng chung nay vẽ lựa chọn bị khóa bằng màu mờ. Thay đổi chỉ có tác dụng với lựa chọn bị khóa, gồm cả lựa chọn kết quả ở trang Thanh toán trong lúc đang ghi.
- **Hồ sơ đã lập chứng từ không cho biết chứng từ nào.** Giờ đọc từ hóa đơn mà vai trò đó vốn mở được.
- **Danh sách hồ sơ đã đóng ghi "Cập nhật" nhưng thật ra là giờ kho kiểm.** Đổi thành giờ khách yêu cầu, mốc duy nhất đúng với mọi hồ sơ đã đóng.
- **Gửi trả lại xong vẫn còn nút gửi trả**, vì máy chủ giữ hồ sơ ở trạng thái từ chối và nhân viên đơn không đọc được nhật ký. Giờ trang nhớ các lần gửi từ máy này kể từ lúc mở ứng dụng. Khi mở lại ứng dụng, câu trên nút vẫn nhắc: "nếu đã gửi hồ sơ này rồi thì không cần ghi lại".
- **Câu giải thích của chủ dài năm dòng ở 1366**, đẩy lựa chọn vào vùng cuộn. Rút còn ba dòng. Lời nhắc hoàn tiền vẫn ở tiêu đề trang và ô Đã lập chứng từ.

### Điểm tự chấm

| Tiêu chí | Trọng số | Điểm | Vì sao chưa 5 |
|---|---|---|---|
| Luồng và bàn giao | 30 | 4 | Trang không biết hồ sơ gồm món nào, vì API không trả `return_items` cho nhân viên; trang hiện cả đơn gốc kèm lời nhắc đối chiếu. Nhân viên đơn chỉ biết lần gửi trả ghi từ máy mình |
| Dễ dùng | 25 | 4 | Chưa có nhân viên thật thử |
| Thông tin và quyền | 15 | 4 | Máy chủ ghi đè kết quả mỗi bước nên ghi chú tiếp nhận mất sau khi kho kiểm. Chủ không thấy mã vận đơn gửi trả, vì đường đọc nhật ký không trả phần dữ liệu đó |
| Thẩm mỹ | 15 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | 4 | Chỉ kiểm 125%. Ca mất phản hồi chưa thử trên trang này. Mở trang 170–210 ms |
| Trực quan hóa | 5 | 4 | Các bước và ba mốc ngày; chưa có dòng thời gian của hồ sơ |

**80/100, dưới mốc PASS 85.** Phần thiếu chủ yếu nằm ở API đọc, cần Khang duyệt. Codex chấm baseline 42/90 điểm có bằng chứng.

### Câu hỏi vòng 1, Khang đã trả lời ở D12

1. **13 có đạt không?** Khuyến nghị: đạt, ghi ba khoảng trống API dưới đây thành việc sau.
2. **Khoảng trống API.** Mỗi việc là đổi API nên cần Khang duyệt riêng; không đổi quyền.
   - A. Trả danh sách món của hồ sơ (`return_items`, số lượng, serial) trong đường đọc hồ sơ hiện có. Kho biết chính xác phải kiểm món nào. Khuyến nghị làm trước.
   - B. Lưu mã vận đơn gửi trả lên hồ sơ, hoặc cho nhân viên đơn đọc nhật ký `return_rejected_goods`. Như vậy hai máy không gửi trùng, và chủ thấy được mã vận đơn.
   - C. Giữ ghi chú của từng bước thay vì ghi đè kết quả.
3. **Hồ sơ cũ 4BA8200C** trên bản sao có trạng thái chờ quyết định nhưng không có kết quả kiểm. Trang khóa nút và giải thích. Nếu database thật cũng có hồ sơ như vậy thì cần sửa dữ liệu; Claude không tự làm.
