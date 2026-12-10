# 14 · Hoàn tiền · ĐÃ NGHIỆM THU

Khang nghiệm thu ngày 05/12/2026: "tất cả làm như bạn đề xuất" ([D15](../decisions.md)).

05/12/2026. Đợt 14 theo roadmap dòng 6, finding F14 của Codex: chứng từ giảm vừa duyệt không có đường tới lần hoàn đầu, vì trang cũ chỉ liệt kê các dòng `refunds` đã có. Codex chấm baseline 33/90 điểm có bằng chứng. Khang duyệt hai thay đổi API ([D14](../decisions.md)) và một sửa máy chủ còn lại từ 13 ([D13](../decisions.md)).

Không đổi quyền, không đổi schema database, không thêm thư viện. Thay đổi máy chủ nằm trong `RefundCases.cs` (mới), `AfterSalesFinance.cs`, `AfterSalesService.cs`, `ReadService.cs` và một câu dịch thông báo trong `CustomerNotificationPresentation.cs`.

## Thay đổi API đã duyệt

| Việc | Trước | Sau |
|---|---|---|
| D14 câu 1. Đường đọc hồ sơ hoàn tiền | Trang chỉ đọc bảng `refunds`. Chứng từ giảm chưa hoàn lần nào không có dòng để chọn, và không nơi nào cho biết còn phải hoàn bao nhiêu | Đường đọc mới `api/admin/data/refund_cases`, chỉ đọc. Mỗi dòng là một chứng từ giảm đã phát hành, hoặc một đơn hủy, hết hạn hay tiền về muộn đã có khoản thu mà chưa phát hành hóa đơn. Dòng trả số khách đã trả, đã hoàn, còn hoàn (tách phần về số dư), mọi lần hoàn kể cả lần lỗi, người duyệt và hồ sơ gốc (trả hàng, Care, đơn). Số còn hoàn tính bằng cùng câu SQL `RefundCases.Funds` mà `execute_refund` dùng, nên số trên nút là số máy chủ sẽ hoàn. Chủ và nhân viên đơn đọc được; kho và nội dung nhận 403 |
| D14 câu 2. Chứng từ còn hoàn 0 ₫ | `execute_refund` trả `no_payment_to_refund` và không làm gì. Hồ sơ trả hàng nằm mãi ở bước Đã lập chứng từ | Chứng từ gắn hồ sơ trả hàng hoặc Care, còn hoàn 0 ₫ và chưa hoàn lần nào: chủ bấm **Xác nhận không cần hoàn**. Lệnh vẫn là `execute_refund`. Máy chủ đóng hồ sơ trả hàng (`closed`, ghi người và giờ xác nhận vào hồ sơ) hoặc chuyển Care sang `refunded`, rồi báo cho khách. Không tạo dòng `refunds`, không chuyển tiền. Nhật ký ghi `closedReturnId` hoặc `closedClaimId` |
| D13. Hàng đã gửi trả vẫn tính cách ly | `resolve_return` chỉ ghi lần gửi trả; dòng cách ly ở Kho vẫn còn | Khi nhân viên đơn ghi gửi trả, máy chủ chuyển các dòng `inventory_quarantine` của hồ sơ sang `disposed`, lý do ghi kèm mã vận đơn. Máy có số serial chuyển về `shipped`. Nếu một hồ sơ trả hàng sau đã nhận lại đúng món đó (đã nhận, đã kiểm, đã lập chứng từ hoặc đã đóng) thì giữ nguyên. Nhật ký ghi `leftQuarantine` |

Hàng gửi trả trước quy tắc D13 không tự sửa. Trên bản sao có 2 dòng như vậy (PAG001, PAG005); Claude dọn bằng câu SQL trong [14-d13-stale-quarantine.sql](../evidence/14-d13-stale-quarantine.sql). Database `botzone` chưa chạy, xem câu hỏi 2.

## Thay đổi giao diện

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView, mỗi dòng là một lần hoàn đã có. Chứng từ giảm chưa hoàn không xuất hiện | Trang riêng **Hoàn tiền** với bốn hàng đợi: **Chờ hoàn / Hoàn lỗi / Đã hoàn / Không cần hoàn**. Mỗi ô ghi số khoản và số tiền. Chủ mở thẳng Chờ hoàn, chờ lâu nhất ở trên. Mỗi chứng từ giảm và mỗi đơn hủy đã thu tiền là một dòng, kể cả khi chưa hoàn lần nào |
| Không biết còn phải hoàn bao nhiêu | Ba số do máy chủ tính: **Khách đã trả / Đã hoàn / Còn hoàn**. Nút ghi đúng số tiền, ví dụ "Hoàn 15.000.000 ₫". Câu trên nút nói tiền về đâu: phương thức gốc, hoặc phần về số dư |
| Biểu mẫu chung, chọn kết quả trong cửa sổ khác | Kết quả mô phỏng **Hoàn thành / Thất bại, cho thử lại** nằm ngay cạnh nút |
| Chứng từ 0 ₫ không có lối ra | **Xác nhận không cần hoàn**. Với đơn COD chưa đối soát, trang cảnh báo bưu tá có thể đã thu tiền và có nút **Mở Thanh toán** để ghi khoản thu trước |
| Không thấy các lần hoàn trước | **Diễn biến** của hồ sơ: khách trả, lập chứng từ, từng lần hoàn kể cả lần lỗi, xác nhận không cần hoàn. Mỗi dòng có người làm và giờ |
| Nhân viên đơn đọc bảng `refunds` | Nhân viên đơn mở cùng trang, không có nút. Câu ở chân khung giúp trả lời khách, ví dụ "Chủ cửa hàng hoàn 530.000 ₫ cho khách" |
| Nút mở Hoàn tiền ở Trả hàng (13) và Thanh toán (04) chỉ mở trang | **Hoàn tiền cho khách** hoặc **Xác nhận ở Hoàn tiền** ở Trả hàng, **Mở Hoàn tiền** ở Thanh toán và mục hoàn tiền lỗi ở Tổng quan đều mở đúng hồ sơ |

[Trước, chủ](../evidence/screens/14-before-owner.png) · [Trước, nhân viên đơn](../evidence/screens/14-before-staff.png) · [Sau, chủ 1920](../evidence/screens/14-owner.png) · [Sau, nhân viên đơn](../evidence/screens/14-staff.png) · [Chứng từ 0 ₫, COD chưa đối soát](../evidence/screens/14-zero-cod.png)

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ. "Sau" là lượt chạy thật trên bản sao.

| Tác vụ | Trước | Sau |
|---|---|---|
| Chủ hoàn lần đầu cho chứng từ vừa lập ở Trả hàng | Trang Hoàn tiền không có dòng nào để chọn (F14) | Ở Trả hàng bấm **Hoàn tiền cho khách** → trang Hoàn tiền mở đúng hồ sơ → **Hoàn 15.000.000 ₫**: **2 lần bấm** |
| Chủ thử lại một lần hoàn lỗi | Tìm dòng lỗi → mở chi tiết → chọn tác vụ → biểu mẫu → gửi | Ô Hoàn lỗi → **Hoàn**: 2 lần bấm |
| Chủ đóng hồ sơ không có gì để hoàn | Không làm được | Dòng "Chờ xác nhận" → **Xác nhận không cần hoàn**: 1–2 lần bấm |
| Nhân viên đơn trả lời khách "đã hoàn chưa" | Đọc bảng `refunds`, không có chứng từ chưa hoàn | Tìm mã đơn → đọc ba số và diễn biến: không mở cửa sổ nào |

## Kiểm chứng

Mọi lượt ghi là lệnh thật bằng nút thật trên bản sao `botzone_baseline_test_claude_ux`, sau đó đọc lại database. API thử chạy từ mã nguồn hiện tại, DLL máy chủ trùng mã băm với bản build từ nguồn. Dữ liệu thử được tạo bằng lệnh thật qua API: khách demo đặt đơn và gửi yêu cầu trả, nhân viên đơn, kho và chủ đi các bước tới chứng từ giảm. Ảnh Hoàn tiền chụp bằng DLL 3F590870. Bản cuối 06054F18 chỉ thêm cách xếp số khi một dòng không đủ chỗ; trường hợp này không xảy ra trên các ảnh Hoàn tiền. Ảnh trang Thanh toán chụp bằng bản cuối.

| Ca | Vai trò | Kết quả |
|---|---|---|
| **Chứng từ có khoản thu: hoàn lỗi rồi hoàn thành.** B40A35, CN-20261205132137-76B1B8DA, 15.000.000 ₫. Chọn **Thất bại, cho thử lại** rồi bấm **Ghi hoàn thất bại**: database có 1 dòng `failed`, chưa chuyển tiền. Hồ sơ sang ô Hoàn lỗi, trang tự sang hồ sơ kế và nói khoản vừa ghi nằm ở Hoàn lỗi. Mở lại hồ sơ, bấm **Hoàn 15.000.000 ₫**: thêm 1 dòng `completed` với khóa idempotency khác, hồ sơ trả hàng `closed`, khách nhận 1 thông báo hoàn. Hồ sơ sang Đã hoàn, dòng đang chọn ở đầu danh sách | O | PASS · [chọn Thất bại](../evidence/screens/14-fail-chosen.png) · [sau lần lỗi](../evidence/screens/14-failed.png) · [ô Hoàn lỗi](../evidence/screens/14-failed-queue.png) · [đã hoàn](../evidence/screens/14-done.png) |
| **Chứng từ giá trị 0: COD chưa đối soát.** 830AD3, CN-20261205130659-49090755. Trang ghi "Chờ xác nhận", cảnh báo bưu tá có thể đã thu tiền, có nút **Mở Thanh toán**. Bấm nút thì trang Thanh toán mở đúng đơn với "Xác nhận thu 15.000.000 ₫". Quay lại bấm **Xác nhận không cần hoàn**: hồ sơ trả hàng `closed`, ghi người và giờ xác nhận, 0 dòng `refunds`. Khách nhận "Hồ sơ đã xử lý xong; không có khoản thanh toán nào cần hoàn.", nhật ký có `closedReturnId`. Hồ sơ sang Không cần hoàn | O | PASS · [trước](../evidence/screens/14-zero-cod.png) · [Mở Thanh toán](../evidence/screens/14-zero-payments.png) · [sau](../evidence/screens/14-zero-confirmed.png) |
| **Chứng từ đã hoàn đủ.** Ở Đã hoàn, không có nút, ba số 15.000.000 / 15.000.000 / 0 ₫. Gửi lại lệnh thì máy chủ trả `no_payment_to_refund`, không tạo dòng mới (ca xung đột dưới) | O | PASS · [ảnh](../evidence/screens/14-done.png) |
| **Xung đột.** 0A16A6, CN-20261205132145-EF974168, 19.000.000 ₫. Một phiên khác của chủ hoàn qua API trước, rồi trên trang bấm **Hoàn 19.000.000 ₫**. Máy chủ không hoàn thêm: database có đúng 1 dòng hoàn, của phiên kia. Trang báo "không còn gì để hoàn. Khoản này vừa được hoàn ở phiên khác nên không hoàn thêm" và đưa hồ sơ sang Đã hoàn | O | PASS · [trước](../evidence/screens/14-conflict-before.png) · [sau](../evidence/screens/14-conflict.png) |
| **Mất phản hồi.** 0DB573, CN-20261205130658-6D55D99E. Proxy chuyển lệnh tới máy chủ rồi cắt kết nối. Trang báo chưa rõ kết quả, nói bấm lại vẫn an toàn. Bấm lại: máy chủ trả kết quả đã lưu theo cùng khóa. Database có đúng 1 dòng hoàn 15.000.000 ₫, hồ sơ trả hàng đóng, khách nhận đúng 1 thông báo hoàn | O | PASS · [chưa rõ kết quả](../evidence/screens/14-lost.png) · [sau khi bấm lại](../evidence/screens/14-lost-retried.png) |
| Nhân viên đơn mở được trang và mọi hồ sơ, không có nút; câu ở chân khung nói ai hoàn. Gửi `execute_refund` qua API: 403, không ghi gì | D | PASS · [chờ hoàn](../evidence/screens/14-staff.png) · [đã hoàn](../evidence/screens/14-staff-done.png) |
| Kho không có mục Hoàn tiền; đọc `refund_cases` qua API nhận 403. Tài khoản nội dung cũng 403 | K, C | PASS |
| Trả hàng → **Hoàn tiền cho khách** trên B465D8 (còn 15.000.000 ₫) và **Xác nhận ở Hoàn tiền** trên 031A18 (0 ₫): trang Hoàn tiền mở đúng hồ sơ | O | PASS · [Trả hàng](../evidence/screens/14-from-13-returns.png) · [hoàn tiền](../evidence/screens/14-from-13.png) · [xác nhận](../evidence/screens/14-from-13-confirm.png) |
| Thanh toán → **Mở Hoàn tiền** trên đơn tiền về muộn 608A74: mở đúng hồ sơ, nút "Hoàn 530.000 ₫" | O | PASS · [Thanh toán](../evidence/screens/14-from-04-payments.png) · [Hoàn tiền](../evidence/screens/14-from-04.png) |
| Tổng quan → mục hoàn tiền lỗi của 7C7C95: mở ô Hoàn lỗi, đúng hồ sơ. Sau khi một hồ sơ được hoàn lại thành công, mục lỗi của nó rời Tổng quan | O | PASS · [Tổng quan](../evidence/screens/14-from-overview-list.png) · [Hoàn lỗi](../evidence/screens/14-from-overview.png) |
| **D13, gửi trả.** nv01 ghi gửi trả F14896 (VD-TRA-14001): dòng cách ly của iPhone 16 từ 1 về 0, máy về `shipped`, nhật ký ghi `leftQuarantine` 1. Gửi trả 65DC4F (AirTag, VD-TRA-14002): dòng cách ly chuyển `disposed`, lý do kèm mã vận đơn. Trang Kho: iPhone 16 Chờ kiểm tra 0 | D, K | PASS · [Kho](../evidence/screens/14-d13-kho-p16.png) |
| **D13, dữ liệu cũ trên bản sao.** Câu 1 tìm ra 2 dòng (PAG001, PAG005), câu 2 gỡ cả hai, chạy lại câu 1 không còn dòng nào. AirPods Pro 2 vẫn Chờ kiểm tra 5 vì đợt này có thêm 2 hồ sơ trả hàng về kho (031A18, C72E9E) | | PASS · [Kho sau](../evidence/screens/14-d13-kho-after.png) · [Kho trước](../evidence/screens/13b-kho-quarantine-before.png) |
| 1366×768: ba số gọn một dòng; lựa chọn kết quả và nút luôn ở chân khung | O | PASS · [ảnh](../evidence/screens/14-1366.png) |
| 1000×700: danh sách và chi tiết tách hai màn, có "← Danh sách" | O | PASS · [danh sách](../evidence/screens/14-1000-list.png) · [chi tiết](../evidence/screens/14-1000-detail.png) |
| Đường đọc `refund_cases`, 36 hồ sơ, 5 lần mỗi vai trò | O, D | 9–20 ms mỗi lần |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

Trước các lượt trên, các ca cùng loại đã chạy một lần trên bản build trước: PAG003 hoàn lỗi rồi thành công, PAG006 và đơn BC6264 xung đột, 1E5D58 mất phản hồi, C72E9E xác nhận 0 ₫. Kết quả database giống lượt cuối. Lỗi giao diện thấy ở lượt đó ghi ở mục dưới.

UxChecks `--refunds` mới, đạt **21/21** trên DLL cuối, với 38 hồ sơ: Chờ hoàn 5 (1 chờ xác nhận), Hoàn lỗi 1, Đã hoàn 28, Không cần hoàn 4. Bộ kiểm chỉ đọc, dùng tài khoản chủ và nhân viên đơn, mở mọi hồ sơ ở mọi hàng đợi:

- Hàng đợi của mỗi hồ sơ được tính độc lập từ số liệu máy chủ, không lấy từ trang.
- Ba số trên trang phải khớp `refund_cases`. Số đã hoàn phải khớp tổng các dòng `refunds` thành công của chính chứng từ đó.
- Còn hoàn không âm và không vượt số khách đã trả.
- Chỉ chủ có nút, và chỉ khi còn tiền để hoàn hoặc hồ sơ chờ xác nhận. Nút ghi "Hoàn {số còn hoàn}" hoặc "Xác nhận không cần hoàn".
- Số trên các ô hàng đợi khớp máy chủ. Đọc trang không gửi lệnh nào.
- Kho không có trang và nhận 403 khi đọc.

Các bộ kiểm khác chạy lại trên DLL cuối: `--returns` 37/37, `--payments` 17/17, `--stock-counts` 29/29, `--lot-selection` 41/41, `--order-queue` 68/68, `--overview-dialogs` 31/31. Bộ đầy đủ trên DLL cuối: 341/341. Hai lần chạy trước đó dừng ở bước chụp màn hình vì một thông báo Windows che góc dưới phải, chưa phép nào trượt; chạy lại khi thông báo đã tắt thì đạt trọn. Smoke trên DLL cuối: mặc định 35/35, `--redesign-only` 60/60, `--roles-only` 16/16, `--inventory-only` 13/13. RegressionChecks ngoại tuyến 6/6. Build solution Release 0 lỗi, 0 cảnh báo. [Số liệu, mã băm và dữ liệu thử](../evidence/14-checks.json)

Kiểm thử tích hợp hậu mãi (`AfterSalesChecks.cs` cùng một kịch bản Care mới, chạy bằng runner tạm trên bản sao, mỗi kịch bản tự hoàn tác): **14/16**.

- Care hoàn tiền: phải hoàn 7.000.000 ₫, đúng bằng khoản thu. Lần lỗi rồi lần thành công; hồ sơ Care sang `refunded`; bấm lần nữa trả `no_payment_to_refund`. PASS.
- Ca trượt thứ nhất giống đợt 13: bản sao còn hồ sơ Care mở trên thiết bị G07.
- Ca trượt thứ hai, "Care không có khoản thu", không dựng được: trigger IMMUTABLE trên `order_tender_allocations` chặn xóa khoản thu trong giao dịch thử. Phần xác nhận 0 ₫ của Care vì vậy mới chỉ kiểm bằng đọc mã, chưa ghi thật.

Tốc độ: đường đọc `refund_cases` 9–20 ms mỗi lần qua API với 36 hồ sơ, đo cho chủ và nhân viên đơn. Câu đọc ban đầu quét nhật ký `audit_events` một lần cho mỗi hồ sơ, vì bảng không có chỉ mục theo `action`. Claude viết lại bằng CTE `MATERIALIZED` để nhật ký chỉ đọc một lần. Kết quả trùng từng byte với câu cũ (cùng md5, 32 dòng). EXPLAIN giảm từ 6,0 ms xuống 2,3 ms. Khi thêm 100.000 dòng nhật ký trong một giao dịch rồi hoàn tác, thời gian giảm từ 289 ms xuống 59 ms.

## Lỗi tìm thấy khi ghi thật và chụp ảnh, đã sửa

- **Ba số bị cắt nửa ở 1366 và 1000.** Khi khung thấp, ba số nằm gọn một dòng. Sau đó lại thấy số tiền 8 chữ số tràn qua vạch chia ở 1366: các ô chia đều nên ô "0 ₫" thừa chỗ trong khi ô "15.000.000 ₫" thiếu. Giờ mỗi ô nhận đúng chỗ nội dung cần, phần dư chia đều. `CountFigures` dùng chung với 04, 10 và 13; thay đổi chỉ có tác dụng ở chế độ một dòng.
- **Trang Thanh toán (04) chồng chữ ở 1366**, lỗi có từ trước đợt này: "Đã thu lần này 530.000 ₫" chạm vạch chia và số cuối mất chữ ₫, vì nhãn "Đơn đã thu / 530.000 ₫" quá dài để đứng cạnh số. Khi một dòng không đủ chỗ ngay cả với cỡ chữ nhỏ nhất, mỗi ô giờ xếp nhãn trên, số dưới. [Trước](../evidence/screens/14-04-figures-before.png) · [Sau](../evidence/screens/14-from-04-payments.png)
- **Chuyển hồ sơ sang hàng đợi khác thì dòng đang chọn nằm khuất.** Danh sách giữ vị trí cuộn của hàng đợi cũ. `KitGrid` dùng chung nay cuộn tới dòng đang chọn sau mỗi lần nạp.
- **Chân khung cắt ngang dòng chữ cuối của phần thông tin**, trông như lỗi vẽ. Giờ có một vạch mảnh ở đầu chân khung khi phần trên còn nội dung để cuộn. Thay đổi trong `SidePanel` dùng chung, chỉ hiện khi khung bị tràn.
- **Nút thứ ba đẩy lựa chọn kết quả ra khỏi khung ở 1366.** Khi chủ đang quyết định, nút Xem trong hóa đơn ẩn đi; hóa đơn vẫn mở được từ hồ sơ gốc hoặc đơn.
- **Câu báo mất phản hồi dài bốn dòng.** Rút còn ba dòng, vẫn nói bấm lại an toàn.
- **Xung đột: trang báo đúng nhưng ở lại hàng đợi cũ.** Giờ trang đi theo hồ sơ sang hàng đợi mới và nói hồ sơ vừa được hoàn ở phiên khác.
- **Tổng quan vẫn báo lần hoàn lỗi là việc cần làm sau khi đã hoàn lại thành công.** Giờ so theo hồ sơ (đơn và chứng từ), không theo từng lần hoàn.
- **Máy chủ, quy tắc D13 bản đầu:** một hồ sơ trả hàng mới chỉ ở bước yêu cầu hoặc đã duyệt tiếp nhận cũng được coi là hàng đã về kho, nên gửi trả không gỡ cách ly. Giờ chỉ hồ sơ đã nhận hàng trở đi mới giữ dòng cách ly.

## Chưa chạy

- DPI 100/150/200% và tương phản cao. Mới kiểm ở 125%.
- Nhân viên thật dùng thử.
- Xác nhận 0 ₫ cho Care bằng lệnh thật (không dựng được dữ liệu, xem trên).
- Trang BotZone Care (16) chưa có nút mở Hoàn tiền chọn sẵn hồ sơ. Chứng từ Care đã có trong Hoàn tiền với nút **Mở hồ sơ Care**. 16 là đợt riêng (roadmap dòng 10).

## Điểm tự chấm

| Tiêu chí | Trọng số | Codex | Claude | Vì sao chưa 5 |
|---|---|---|---|---|
| Luồng và bàn giao | 30 | 1 | **5** | Đi từ chứng từ tới lần hoàn đầu trong 2 lần bấm. Chứng từ 0 ₫ có lối ra. 13, 04 và Tổng quan mở đúng hồ sơ |
| Dễ dùng | 25 | 2 | 4 | Chưa có nhân viên thật thử. Ở 1366×768 phần thông tin còn khoảng hai dòng trên chân khung, diễn biến phải cuộn |
| Thông tin và quyền | 15 | 2 | **5** | Số do máy chủ tính, đủ nguồn tiền và các lần hoàn; quyền giữ nguyên, kho không đọc được |
| Thẩm mỹ | 15 | 3 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | chưa xác minh | 4 | Đã thử hoàn lỗi, xung đột, mất phản hồi; có phím ↑↓, Ctrl+F, F5. Chỉ kiểm ở 125%, chưa thử tương phản cao |
| Trực quan hóa | 5 | 2 | 4 | Ba số và diễn biến; chưa có thanh tiến độ cho hồ sơ hoàn nhiều lần |

**89/100**, trên mốc PASS 85.

## Khang đã quyết (D15)

1. **14 có đạt không?** Đạt.
2. **Dữ liệu cũ của D13 trên database thật.** Khang chạy câu 1 trên `botzone` và gửi kết quả; câu 2 chỉ chạy sau khi đối chiếu danh sách. Chưa có kết quả. Hàng gửi trả trước bản này vẫn tính cách ly ở trang Kho; câu 1 trong [14-d13-stale-quarantine.sql](../evidence/14-d13-stale-quarantine.sql) chỉ đọc, câu 2 gỡ đúng các dòng câu 1 liệt kê trong một giao dịch. Claude không chạy câu nào trên `botzone`.
3. **Đợt kế.** 16 BotZone Care (dòng 10) làm trước 06.

## Để xem trên máy của Khang

Bản exe trong `artifacts/admin/win-x64` đã cập nhật. Trang Hoàn tiền cần API chạy từ mã nguồn hiện tại. API ở cổng 5080 là bản cũ, chưa có đường đọc `refund_cases` (máy chủ cũ trả "Module không tồn tại"), nên trang không tải được. Có hai cách:

- Đăng nhập vào API thử `http://127.0.0.1:18571` (bản sao `botzone_baseline_test_claude_ux`). Bản sao có sẵn: B465D8 chờ hoàn 15.000.000 ₫, 031A18 chờ xác nhận không cần hoàn (COD chưa đối soát), 7C7C95 hoàn lỗi, ba đơn tiền về muộn 608A74, 95F660, D5A241.
- Build và chạy lại API của Khang từ mã nguồn hiện tại. Database `botzone` cần chạy `scripts/migrate-ef.ps1` trước, vì migration `StockAdjustmentDecisionNote` của đợt 10 ([D10](../decisions.md)).
