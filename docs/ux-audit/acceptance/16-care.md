# 16 · BotZone Care · ĐÃ NGHIỆM THU 07/12/2026 ([D17](../decisions.md))

05/12/2026. Đợt 16 theo roadmap dòng 10, finding F16 của Codex: trang cũ bật nút xuất máy thay chỉ theo trạng thái `replace`, trong khi máy chủ còn đòi chủ cửa hàng đã duyệt. Kho không biết hồ sơ nào đã được duyệt. Codex chấm baseline 17/35 điểm có bằng chứng; phần còn lại chưa xác minh vì bản sao lúc đó không có hồ sơ Care. Khang duyệt mở rộng đường đọc ([D16](../decisions.md)).

Không đổi quyền, không đổi schema database, không đổi lệnh, không thêm thư viện. Thay đổi máy chủ nằm trong `WarrantyCases.cs` (mới), `ReadService.cs` và một dòng của `AfterSalesWarranty.cs`: bước xuất máy thay dùng chung câu SQL kiểm duyệt với đường đọc, kết quả không đổi.

## Thay đổi API đã duyệt

| Việc | Trước | Sau |
|---|---|---|
| D16. Đường đọc hồ sơ Care | `api/admin/data/warranty` trả cột của `warranty_claims` và `variant_id`. Không có đơn, máy, ngày Care, các bước đã làm, sự kiện duyệt hay ảnh. Trang không phân biệt được "chờ chủ duyệt" với "chờ kho xuất máy" | Vẫn chỉ đọc, cùng route và cùng quyền. Mỗi hồ sơ trả thêm: mã đơn, tên máy, phiên bản, số máy, ngày hiệu lực Care, gói Care đã dùng chưa, diễn biến từng bước (ai, vai trò, lúc nào, ghi chú khách nhận), chủ đã duyệt đổi máy chưa, ảnh (của khách hay của kho), máy cũ và máy thay, mã chứng từ giảm, số máy cùng phiên bản còn bán. "Đã duyệt" tính bằng đúng câu SQL `WarrantyCases.Approved` mà `process_warranty` kiểm trước khi cho kho xuất máy. Riêng chủ và kho nhận thêm danh sách máy thay, chỉ khi hồ sơ đang ở bước đổi máy: máy mới cùng phiên bản còn trong kho, lô cũ nhất trước rồi theo số máy, tối đa 30. Không có số tiền, không có tên khách. Tài khoản nội dung vẫn nhận 403 |

API thử chạy từ mã nguồn hiện tại. DLL máy chủ của nó trùng mã băm với bản build Release từ nguồn (F9D3653D).

## Thay đổi giao diện

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView. Mỗi bước mở chi tiết dạng modal, rồi một biểu mẫu lệnh chung: chọn `action`, gõ ghi chú, dán id máy thay | Trang riêng **BotZone Care** với năm hàng đợi: **Chờ tiếp nhận / Kho xử lý / Chờ chủ quyết định / Chờ trao trả / Đã xong**. Mỗi ô ghi số hồ sơ và chi tiết, ví dụ "2 kiểm định · 5 sửa · 1 xuất máy". Mỗi vai trò mở thẳng hàng đợi của mình, chờ lâu nhất ở trên |
| Kho thấy bước xuất máy ngay khi hồ sơ ở `replace`, kể cả khi chủ chưa duyệt; máy chủ từ chối khi bấm (F16) | Hồ sơ chủ đã duyệt nằm ở Kho xử lý với nhãn **Chủ đã duyệt đổi máy**. Hồ sơ chưa duyệt nằm ở Chờ chủ quyết định; kho chỉ đọc, câu ở chân khung nói đang chờ chủ |
| Kho phải dán id máy thay | Danh sách **Máy thay thế**: máy mới cùng phiên bản theo thứ tự máy chủ (lô cũ nhất trước, rồi theo số máy). Máy chủ cửa hàng đã chọn nằm trên cùng, đã chọn sẵn, ghi "chủ cửa hàng đã chọn". Câu trên nút nói máy nào rời kho, máy cũ vào khu cách ly |
| Không biết hồ sơ đã qua những bước nào | **Thanh bước** (Khách yêu cầu → Tiếp nhận → Kiểm định → Sửa / đổi → Trao trả) và **Diễn biến, mới nhất ở trên**: mỗi bước có người làm, giờ và ghi chú khách nhận được |
| Không xem được ảnh khách gửi | **Ảnh bằng chứng** ghi số ảnh của khách và của kho. Bấm ảnh mở cửa sổ xem lớn, ←/→ chuyển ảnh, Esc đóng |
| Chủ chọn `approve_replace` hay `refund` mà không biết còn máy | Ba số trên đầu: **Care hiệu lực / Khách yêu cầu / Cùng phiên bản còn**. Phương án **Đổi máy cùng phiên bản / Hoàn tiền / Từ chối**: còn máy thì không cho hoàn, hết máy thì không cho đổi, như máy chủ quy định. Phương án mặc định theo tồn kho |
| Ghi chú gõ tay ở mọi bước | Mỗi bước có ghi chú soạn sẵn; bấm một ghi chú thì chọn luôn kết quả tương ứng. Ô ghi chú nói rõ khách có nhận ghi chú không: duyệt đổi máy và lập chứng từ hoàn tiền lưu trong hồ sơ, khách nhận tin ở bước sau |
| Sau khi lập chứng từ không có đường sang Hoàn tiền (ghi ở "Chưa chạy" của 14) | **Hoàn tiền cho khách** mở trang Hoàn tiền đúng hồ sơ. Ở lượt của chủ đây là nút chính |
| Trang chủ của kho mở biểu mẫu chung cho hồ sơ Care | Mục Care ở **Công việc kho** ghi máy, số máy và bước, nút mở đúng hồ sơ ở BotZone Care, ví dụ "Chọn máy thay ở BotZone Care" |
| Tổng quan đếm mọi hồ sơ `replace` là việc của chủ | Tổng quan chỉ liệt kê hồ sơ chủ còn phải quyết: chưa duyệt, hoặc đã duyệt mà hết máy. Mục ghi "Duyệt đổi máy · mã đơn · máy · Còn 18 máy" và mở đúng hồ sơ |

[Trước, chủ](../evidence/screens/16-before-owner.png) · [Trước, nhân viên đơn](../evidence/screens/16-before-staff.png) · [Trước, kho](../evidence/screens/16-before-kho.png) · [Sau, chủ 1920](../evidence/screens/16-owner.png) · [Sau, nhân viên đơn](../evidence/screens/16-staff.png) · [Sau, kho](../evidence/screens/16-kho.png) · [Xuất máy thay](../evidence/screens/16-kho-swap.png) · [Ảnh khách gửi](../evidence/screens/16-kho-photos.png) · [Xem ảnh lớn](../evidence/screens/16-photo-viewer.png)

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ. "Sau" là lượt chạy thật trên bản sao.

| Tác vụ | Trước | Sau |
|---|---|---|
| Nhân viên đơn tiếp nhận máy khách mang tới | Chọn dòng → mở chi tiết → chọn tác vụ → biểu mẫu chung: chọn `receive`, gõ ghi chú → gửi | Trang mở sẵn Chờ tiếp nhận, hồ sơ đầu đã chọn → bấm ghi chú soạn sẵn → **Tiếp nhận máy**: **2 lần bấm** |
| Kho kiểm định | Như trên, gõ `damageKind` và ghi chú | Kho xử lý mở sẵn → chọn hồ sơ → kết quả **Lỗi phần cứng** đã chọn sẵn, bấm ghi chú soạn sẵn → **Ghi kết quả kiểm định**: 3 lần bấm |
| Chủ duyệt đổi máy | Không biết còn máy hay không; chọn `approve_replace` trong biểu mẫu chung | Chờ chủ quyết định mở sẵn → phương án đã chọn theo tồn kho → ghi chú soạn sẵn → **Duyệt đổi máy**: 2 lần bấm |
| Kho xuất máy thay | Không biết chủ duyệt chưa; dán id máy | Chọn hồ sơ có nhãn Chủ đã duyệt → máy chủ chọn đã chọn sẵn → ghi chú → **Xuất máy thay**: 3 lần bấm |
| Chủ hoàn tiền khi hết máy | Không có đường từ chứng từ sang lần hoàn | **Hoàn tiền** đã chọn sẵn → ghi chú → **Lập chứng từ hoàn tiền** → **Hoàn tiền cho khách** → **Hoàn 49.000.000 ₫** ở trang Hoàn tiền: 4 lần bấm |
| Nhân viên đơn trả máy, đóng hồ sơ | Như các bước trên | Chờ trao trả → chọn hồ sơ → ghi chú theo kết quả (nhận tại cửa hàng hoặc gửi vận chuyển) → **Trả máy, đóng hồ sơ**: 3 lần bấm |

## Kiểm chứng

Mọi lượt ghi là lệnh thật bằng nút thật trên bản sao `botzone_baseline_test_claude_ux`, sau đó đọc lại database. Dữ liệu thử được tạo bằng lệnh thật qua API: khách demo đặt đơn có gói Care và gửi yêu cầu, nhân viên đơn, kho và chủ đi các bước tới điểm cần thử. Chỉ ngày hiệu lực Care được dời bằng SQL vào hôm nay, vì Care bắt đầu sau 12 tháng bảo hành thường, giống cách `AfterSalesChecks.cs` làm. DLL cuối là B9A82554. Nó chỉ khác 5E14DE14 ở phần nhận ra API cũ (mục dưới), phần này không hiện khi API đã có D16. Ảnh bố cục, Tổng quan và Công việc kho chụp trên 5E14DE14; ảnh với API cũ chụp trên DLL cuối. Ảnh xung đột và mất phản hồi chụp trên bản 53DDD458, ảnh bấm thiếu ghi chú ở 1366 trên bản 1B563E07; hai bản này chỉ khác bản cuối ở những chỗ không có trên các ảnh đó (cuộn tới ô ghi chú, chữ trong danh sách máy thay, nhãn ở Công việc kho). Lượt lập chứng từ hoàn tiền cuối chạy trên bản FC802E02. Các lượt ghi còn lại chạy trên các bản build trong đợt; lỗi giao diện thấy ở các lượt đó ghi ở mục "Lỗi tìm thấy". Kết quả database ghi trong bảng là đọc lại sau mỗi lượt.

Vai trò: O chủ cửa hàng, D nhân viên đơn, K kho, C nội dung.

| Ca | Vai trò | Kết quả |
|---|---|---|
| **Tiếp nhận.** 7B605D: chọn ghi chú soạn sẵn → **Tiếp nhận máy**. Database: sự kiện `receive` của nhân viên đơn, hồ sơ `received`, khách nhận 1 thông báo có đúng ghi chú. Hồ sơ sang Kho xử lý | D | PASS · [ảnh](../evidence/screens/16-w-receive.png) |
| **Kiểm định lỗi phần cứng.** 3ECF31: hồ sơ `inspected`, khách nhận ghi chú kiểm định. **Rơi vỡ** trên 2BCD4C: hồ sơ `rejected` và nằm ở Chờ trao trả vì máy đang ở cửa hàng; nhân viên đơn trả lại máy và đóng, máy về `shipped` | K, D | PASS · [ảnh](../evidence/screens/16-w-inspect.png) |
| **Sửa máy.** Bắt đầu sửa 1F1038: hồ sơ `repairing`, gói Care chuyển sang đã dùng. Sửa xong CF43E4: `repaired`, nhân viên đơn trả máy và đóng, máy về `shipped`. Không sửa được 3ECF31: `replace`, hồ sơ sang Chờ chủ quyết định | K, D | PASS |
| **Chủ duyệt đổi máy.** C8DA93: sự kiện `replace_approved` của chủ, hồ sơ vẫn `replace` và chuyển sang Kho xử lý với nhãn Chủ đã duyệt đổi máy. Khách không nhận tin ở bước này (máy chủ chỉ báo khi kho xuất máy); số thông báo của hồ sơ là 4, không có thông báo duyệt | O | PASS · [ảnh](../evidence/screens/16-w-approve.png) |
| **Kho xuất máy thay.** F8BDAC: máy 0014 → 0020; C8DA93 với máy thứ hai trong danh sách: 0011 → 0004; 56B433 (chủ đã chọn máy 0015): máy chọn sẵn đúng 0015, xuất 0030 → 0015. Mỗi lần: máy mới `shipped`, máy cũ vào cách ly và ghi `faulty`, hạn Care giữ nguyên, khách nhận 1 thông báo | K | PASS · [ảnh](../evidence/screens/16-w-swap.png) · [máy chủ chọn ở trên cùng](../evidence/screens/16-kho-swap.png) |
| **Máy chủ chọn đã rời kho.** 6B3110: chủ chọn máy 0007, sau đó máy này được giao cho một đơn khác. Chân khung báo "Máy chủ đã chọn (000P14000000000007) không còn trong kho", nêu máy sẽ xuất thay, kể cả ở 1366 khi danh sách máy nằm trong phần cuộn | K | PASS · [1920](../evidence/screens/16-kho-swap-gone.png) · [1366](../evidence/screens/16-kho-swap-1366.png) |
| **Hết máy: chủ hoàn tiền.** 1D0900 (đơn 2 máy iPhone Duo, đã trả): **Hoàn tiền** chọn sẵn vì hết máy → **Lập chứng từ hoàn tiền**: CN-20261205151029-681F0E87, 49.000.000 ₫, hồ sơ `refund`. **Hoàn tiền cho khách** mở trang Hoàn tiền đúng hồ sơ → **Hoàn 49.000.000 ₫**: 1 dòng `refunds` completed 49.000.000, hồ sơ `refunded`, khách nhận thông báo hoàn. Nhân viên đơn đóng hồ sơ | O, D | PASS · [trang Hoàn tiền sau khi hoàn](../evidence/screens/16-w-refund-done.png) |
| **Hết máy, máy thứ hai của cùng đơn, trên bản gần cuối.** Lập CN-20261205155008-40A26565, 49.000.000 ₫; nút chính đổi thành **Hoàn tiền cho khách**; trang Hoàn tiền mở đúng hồ sơ với "Hoàn 49.000.000 ₫". Không bấm hoàn, để Khang xem | O | PASS · [trước](../evidence/screens/16-refund-ready.png) · [sau](../evidence/screens/16-refund-after.png) · [Hoàn tiền](../evidence/screens/16-refund-14.png) |
| **Hết máy, khách chưa trả tiền (COD).** E59627: chứng từ CN-20261205151039-58FF53FE. **Xác nhận ở Hoàn tiền** → **Xác nhận không cần hoàn**: sự kiện `refund_not_needed`, 0 dòng `refunds`, khách nhận "Hồ sơ đã xử lý xong; không có khoản thanh toán nào cần hoàn." Đây là ca "Care không có khoản thu" mà đợt 14 chưa dựng được | O | PASS · [ảnh](../evidence/screens/16-w-cod-confirm.png) |
| **Chủ từ chối.** Hồ sơ mới tiếp nhận 877B4F: **Từ chối hồ sơ** → hồ sơ `rejected`, nằm ở Chờ trao trả. Phương án **Từ chối** ở bước quyết định trên 3ECF31: `rejected`. Khách nhận lý do | O | PASS · [ảnh](../evidence/screens/16-w-reject.png) |
| **Đóng hồ sơ.** Đã sửa, đã đổi máy, đã hoàn tiền, bị từ chối: ghi chú soạn sẵn theo kết quả, nút ghi đúng việc ("Trả máy, đóng hồ sơ", "Trao máy thay, đóng hồ sơ"…). Hồ sơ `closed`, máy sửa xong và máy bị từ chối về `shipped` | D | PASS · [ảnh](../evidence/screens/16-w-close.png) · [trước khi đóng](../evidence/screens/16-staff-close.png) |
| **Xung đột.** 933C2F: kho chọn kết quả trên trang; một phiên kho khác kiểm định qua API trước; bấm **Ghi kết quả kiểm định**. Database có đúng 1 sự kiện kiểm định, của phiên kia. Trang hiện hồ sơ ở bước mới và báo ngay cạnh nút: "Hồ sơ vừa chuyển sang «Đủ điều kiện Care» ở phiên khác nên chưa ghi gì thêm" | K | PASS · [trước](../evidence/screens/16-conflict-before.png) · [sau](../evidence/screens/16-conflict.png) |
| **Mất phản hồi.** A142EA qua proxy cắt phản hồi: trang báo chưa rõ kết quả và bấm lại vẫn an toàn. Bấm lại: máy chủ trả kết quả đã lưu theo cùng khóa. Database có đúng 1 sự kiện kiểm định và 1 thông báo cho bước này | K | PASS · [chưa rõ kết quả](../evidence/screens/16-lost.png) · [sau khi bấm lại](../evidence/screens/16-lost-retried.png) |
| **Quyền.** Gửi lệnh qua API: nhân viên đơn bắt đầu sửa và báo không sửa được, chủ bắt đầu sửa, kho từ chối hồ sơ: cả bốn 403, không có sự kiện nào được ghi. Tài khoản nội dung đọc `warranty`: 403, không có mục BotZone Care. Dòng nhân viên đơn đọc không có danh sách máy thay | D, O, K, C | PASS |
| **Bấm khi chưa đủ.** Mỗi vai trò bấm mọi nút được cho thấy mà không chọn kết quả, không ghi chú: trang chặn, nói lý do, không gửi lệnh (bộ kiểm `--care`). Ở 1366, phần quyết định nằm trong vùng cuộn: trang cuộn tới ô ghi chú và đặt con trỏ vào đó | O, D, K | PASS · [1366](../evidence/screens/16-kho-swap-1366-no-note.png) |
| **Công việc kho → Care.** Mục Care ở trang kho ghi máy, số máy, kết luận và bước; nút **Chọn máy thay ở BotZone Care** mở đúng hồ sơ 1F813A, máy chủ chọn đã chọn sẵn | K | PASS · [Công việc kho](../evidence/screens/16-from-kho-home.png) · [Care](../evidence/screens/16-from-kho-home-care.png) |
| **Tổng quan → Care.** Mục "Duyệt đổi máy · A7DAA4 · iPhone 13 · Còn 16 máy" mở đúng hồ sơ ở Chờ chủ quyết định. Hồ sơ chủ đã duyệt không còn nằm ở Tổng quan | O | PASS · [Tổng quan](../evidence/screens/16-from-overview.png) · [Care](../evidence/screens/16-from-overview-care.png) |
| **Ảnh.** 4D5D92 có 2 ảnh khách gửi và 1 ảnh kho: tiêu đề "Ảnh bằng chứng (2 của khách, 1 của kho)"; bấm ảnh mở cửa sổ lớn "2/3 · Ảnh khách gửi 2 … ← → xem ảnh khác · Esc đóng" | K | PASS · [ảnh nhỏ](../evidence/screens/16-kho-photos.png) · [xem lớn](../evidence/screens/16-photo-viewer.png) |
| 1366×768: chủ thấy tên hồ sơ, máy, phương án, ghi chú và nút ở chân khung; diễn biến phải cuộn | O | PASS · [ảnh](../evidence/screens/16-1366.png) |
| 1000×700: danh sách và chi tiết tách hai màn, có "← Danh sách" | O | PASS · [danh sách](../evidence/screens/16-1000-list.png) · [chi tiết](../evidence/screens/16-1000-detail.png) |
| **Máy chủ chặn xuất máy khi chủ chưa duyệt.** Kho gửi lệnh xuất máy thay cho A7DAA4 qua API: 409 "Cần owner duyệt phương án thay thế.", không có sự kiện hay lần đổi máy nào được ghi. Đây là dòng duy nhất đổi trong lệnh, nay dùng chung câu SQL với đường đọc | K | PASS |
| Đường đọc `warranty`, 31 hồ sơ, 5 lần mỗi vai trò | O, D, K | 14–34 ms mỗi lần |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

UxChecks `--care` mới, đạt **43/43** trên DLL cuối, với 31 hồ sơ: Chờ tiếp nhận 1, Kho xử lý 14, Chờ chủ quyết định 2, Chờ trao trả 5, Đã xong 9. Bộ kiểm đăng nhập lần lượt bằng chủ, nhân viên đơn, kho và nội dung. Với ba vai trò đầu, nó mở mọi hồ sơ ở mọi hàng đợi:

- Hàng đợi và bước của mỗi hồ sơ được tính độc lập từ số liệu máy chủ (trạng thái, sự kiện duyệt, số máy còn), không lấy từ trang. Số trên các ô hàng đợi khớp máy chủ. Mọi hồ sơ đều có trong danh sách (31/31).
- Bước mới nhất, ghi chú khách nhận và số ảnh của khách và của kho khớp diễn biến máy chủ trả.
- Phương án của chủ theo tồn kho và duyệt: còn máy thì không cho hoàn, hết máy thì không cho đổi.
- Danh sách máy thay của kho khớp máy chủ: máy chủ cửa hàng chọn nằm trên cùng và đã chọn sẵn. Máy đó đã rời kho thì chân khung báo đúng câu. Trang kho không có số tiền hay tên khách.
- Hồ sơ đã có chứng từ hoàn: **Hoàn tiền cho khách** mở đúng hồ sơ ở trang Hoàn tiền.
- Mỗi vai trò bấm mọi nút được cho thấy khi chưa chọn kết quả, chưa ghi chú: trang chặn, nói lý do, không gửi lệnh. Cả lượt chạy không gửi lệnh nghiệp vụ nào.
- Tài khoản nội dung không có trang BotZone Care và nhận 403 khi đọc.

Hai lần cố ý làm hỏng mã, rồi khôi phục: cho phương án Hoàn tiền luôn bật thì `care-owner-decision-follows-stock-and-approval` trượt; coi máy chủ chọn luôn còn trong kho thì `care-warehouse_staff-swap-units-match-server` trượt với 6B3110.

Các bộ kiểm khác chạy lại trên DLL cuối: `--lot-selection` 41/41 (ở trang Care, nay chọn hai hồ sơ cùng phiên bản trong một hàng đợi và giữ lựa chọn khi sắp xếp và F5), `--returns` 37/37, `--refunds` 21/21, `--payments` 17/17, `--stock-counts` 29/29, `--order-queue` 68/68, `--overview-dialogs` 31/31. Bộ đầy đủ trên DLL cuối: 341/341. Smoke trên DLL cuối: mặc định 35/35, `--redesign-only` 60/60, `--roles-only` 16/16, `--inventory-only` 13/13. Ngày 07/12, sau khi máy khởi động lại, Claude build lại solution Release (0 lỗi, 0 cảnh báo; DLL vẫn là B9A82554), chạy RegressionChecks ngoại tuyến (6/6) và xuất bản bản exe. [Số liệu, mã băm và dữ liệu thử](../evidence/16-checks.json)

## Lỗi tìm thấy khi ghi thật và chụp ảnh, đã sửa

- **Kho vẫn xuất được máy thay từ trang Công việc kho bằng biểu mẫu chung,** không qua danh sách máy và không thấy chủ đã chọn máy nào. Mục Care ở trang kho giờ mở đúng hồ sơ ở BotZone Care.
- **Ghi chú soạn sẵn bị đẩy ra khỏi khung ở 1536×864.** Bấm vào nút bị khuất thì không có gì xảy ra, và câu nhắc lại bảo chọn ghi chú không nhìn thấy. Thanh bước nhường chỗ trước, ô ghi chú thu còn một dòng khi khung thấp, câu nhắc chỉ nói tới ghi chú soạn sẵn khi chúng đang hiện.
- **Ô ghi chú cắt ngang dòng chữ.** Chiều cao giờ tính theo số dòng nguyên.
- **Bấm ghi chú soạn sẵn không đổi kết quả,** nên có thể ghi "Không sửa được" với kết quả "Bắt đầu sửa". Mỗi ghi chú giờ chọn luôn kết quả của nó. "Sửa xong" chỉ có sau khi đã bắt đầu sửa.
- **Câu "Khách nhận ghi chú này" sai ở bước duyệt đổi máy và lập chứng từ hoàn tiền.** Máy chủ không gửi ghi chú ở hai bước này; khách nhận tin khi kho xuất máy hoặc khi hoàn tiền. Ô ghi chú và câu nhắc giờ nói đúng.
- **Ghi chú đóng hồ sơ không hợp với kết quả.** Hồ sơ đã hoàn tiền từng được gợi ý "Khách đã nhận máy"; giờ là "Đã hoàn tiền cho khách, máy lỗi được giữ lại cửa hàng". Hồ sơ bị từ chối không còn đánh dấu bước "Sửa / đổi" trên thanh bước.
- **Câu "Hoàn tiền cho khách ở trang Hoàn tiền" còn đọng lại** khi quay về trang sau khi đã hoàn. Câu báo của lần ghi trước xóa khi rời trang (Care và Trả hàng).
- **Nút Hoàn tiền cho khách là nút phụ ở lượt của chủ.** Giờ là nút chính.
- **Nhãn màu của dòng đang chọn biến mất** vì trùng màu nền dòng chọn. `KitGrid` dùng chung nay vẽ nền trắng cho nhãn trên dòng chọn.
- **Cột Máy bị cắt chữ** sau khi nới cột Đơn; chia lại cột.
- **Mở hồ sơ từ Tổng quan thì phần thông tin đã cuộn xuống giữa.** Giờ luôn mở từ đầu.
- **Máy thay trong cùng một lô xếp theo id ngẫu nhiên.** Máy chủ giờ xếp theo số máy, như kệ hàng.
- **Chữ số máy dính sát vạch chọn** trong danh sách máy thay. Danh sách này giờ có lề như các danh sách chọn khác.
- **Câu báo xung đột chỉ nằm ở dòng trạng thái cuối trang,** xa nút vừa bấm, trong khi chân khung hiện câu nhắc của bước kế. Giờ câu báo nằm ngay cạnh nút, cho tới khi người dùng chọn ghi chú cho bước mới.
- **Ở 1920 (125%), chủ không thấy kết luận của kho khi quyết định:** khung chỉ còn chỗ cho tiêu đề Diễn biến. Từ bước sửa trở đi, diễn biến đứng trước ba số; số máy còn đã có trong câu ở chân khung.
- **Máy chủ đã chọn bị bán cho đơn khác thì trang lặng lẽ chọn máy cũ nhất.** Giờ chân khung nói máy đó không còn trong kho và máy nào sẽ xuất thay. Câu chỉ hiện khi danh sách máy chủ trả là đầy đủ (dưới 30 máy), để luôn đúng. `--care` có phép kiểm cho cả hai trường hợp; khi Claude cố ý làm hỏng câu báo, phép kiểm trượt như mong đợi.
- **Ở 1366, bấm Xuất máy thay khi chưa có ghi chú thì ô ghi chú vẫn bị chân khung che.** `ScrollArea` dùng chung nay đưa đúng phần tử lồng bên trong vào tầm nhìn; trước đây chỉ phần tử con trực tiếp, nên các trang khác không đổi. Số máy và ngày nhập trong danh sách máy thay không còn bị cắt.
- **Công việc kho ghi "Chờ xử lý"** cho hồ sơ đã kiểm định. Giờ là "Chờ sửa", khớp trang Care.
- **Với API chưa có D16, trang gợi ý sai bước.** API cũ chỉ trả cột của hồ sơ, nên tồn kho bị hiểu là 0 và chủ được gợi ý Hoàn tiền dù kho còn 16 máy; kho không bao giờ thấy bước xuất máy. Giờ trang nhận ra đường đọc cũ, không hiện hồ sơ, các ô ghi "—" và nói cần chạy lại API từ mã nguồn hiện tại. Mục Care ở Tổng quan ghi "—" thay vì "Hết máy để đổi". [Trước](../evidence/screens/16-old-api-before-guard.png) · [Sau](../evidence/screens/16-old-api-owner.png) · [Tổng quan](../evidence/screens/16-old-api-overview.png)
- **Bộ kiểm cũ không theo kịp trang mới:** `--lot-selection` vẫn tìm bảng chung ở trang Care, và bộ đầy đủ đếm mọi hồ sơ `replace` là việc của chủ. Cả hai nay đọc theo trang Care và quy tắc duyệt của máy chủ.

## Chưa chạy

- DPI 100/150/200% và tương phản cao. Mới kiểm ở 125%.
- Nhân viên thật dùng thử.
- Kiểm thử tích hợp hậu mãi (`AfterSalesChecks.cs`) không chạy lại. Dòng duy nhất đổi trong lệnh (kiểm chủ đã duyệt) đã thử bằng lệnh thật, cả khi được phép lẫn khi bị chặn.
- Hồ sơ Care của máy theo số lượng (không có số máy): máy chủ cho chọn lô thay vì máy. Trang có nhánh này nhưng bản sao không có sản phẩm Care theo số lượng nên chưa ghi thật.

## Điểm tự chấm

| Tiêu chí | Trọng số | Codex | Claude | Vì sao chưa 5 |
|---|---|---|---|---|
| Luồng và bàn giao | 30 | chưa xác minh | **5** | Mỗi vai trò mở thẳng việc của mình. Kho chỉ thấy bước xuất máy khi chủ đã duyệt, đúng như máy chủ. Hết máy có đường sang Hoàn tiền. Công việc kho và Tổng quan mở đúng hồ sơ |
| Dễ dùng | 25 | chưa xác minh | 4 | Chưa có nhân viên thật thử. Ở 1366×768 chân khung giữ phương án, ghi chú và nút, nhưng diễn biến phải cuộn và ghi chú soạn sẵn ẩn đi; kho phải cuộn tới danh sách máy thay |
| Thông tin và quyền | 15 | 2 | **5** | Diễn biến, ảnh, máy thay và tồn kho do máy chủ trả; quyền giữ nguyên; kho không thấy tiền hay tên khách |
| Thẩm mỹ | 15 | 3 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | chưa xác minh | 4 | Đã thử xung đột, mất phản hồi và bốn lệnh bị từ chối quyền; có ↑↓, Ctrl+F, F5, ←/→ và Esc ở cửa sổ ảnh. Chỉ kiểm ở 125%, chưa thử tương phản cao |
| Trực quan hóa | 5 | 2 | 4 | Thanh bước, diễn biến và ảnh; chưa có thời gian xử lý so với hạn |

**89/100**, trên mốc PASS 85.

## Câu hỏi cho Khang

1. **16 có đạt không?** Nếu chưa, chỉ ra màn hình hoặc bước cần sửa.
2. **Đợt kế.** Claude đề xuất 06 (dòng 4, bản dịch khi mở trình sửa sản phẩm), theo thứ tự bảng.
3. **D13, dữ liệu cũ trên `botzone`.** Vẫn chờ kết quả câu 1 trong [14-d13-stale-quarantine.sql](../evidence/14-d13-stale-quarantine.sql). Claude không chạy câu nào trên `botzone`.

## Để xem trên máy của Khang

Bản exe trong `artifacts/admin/win-x64` đã cập nhật (DLL B9A82554). Nếu exe đang mở, đóng rồi mở lại để thấy bản mới.

Trang BotZone Care cần API chạy từ mã nguồn hiện tại (D16). API ở cổng 5080 đang chạy mã cũ: trang sẽ báo "Cần cập nhật API cho BotZone Care" và không hiện hồ sơ. Có hai cách:

- Dùng API thử `http://127.0.0.1:18572` (bản sao `botzone_baseline_test_claude_ux`). Máy đã khởi động lại ngày 07/12 nên Postgres trong Docker và API thử đang tắt: mở Docker Desktop (container của `compose.yaml`), rồi chạy API thử bằng Git Bash: `bash C:/Users/khang/AppData/Local/Temp/claude/s/489210945362/scratchpad/api.sh`. Ở màn đăng nhập của bản exe, đổi ô địa chỉ API thành `http://127.0.0.1:18572`. Bản sao có sẵn: A7DAA4 chờ chủ duyệt đổi máy; 1D0900 có chứng từ 49.000.000 ₫ chờ hoàn ở trang Hoàn tiền; 1F813A chủ đã duyệt, máy chủ chọn còn trong kho; 6B3110 chủ đã duyệt nhưng máy chủ chọn đã bán, kho thấy cảnh báo; 4D5D92 có ảnh khách gửi; 48BA96 đã sửa, chờ nhân viên đơn trả máy. API 18571 của đợt 14 chạy mã cũ, chưa có D16: đừng dùng nó để xem Care.
- Build và chạy lại API của Khang từ mã nguồn hiện tại. Database `botzone` cần chạy `scripts/migrate-ef.ps1` trước, vì migration `StockAdjustmentDecisionNote` của đợt 10 ([D10](../decisions.md)). D16 không thêm migration.
