# 04 · Thanh toán mô phỏng · ĐÃ NGHIỆM THU

Ngày 05/12/2026, Khang nghiệm thu vòng 2: "04 vòng 2 đạt chưa? đạt" ([D12](../decisions.md)).

05/12/2026. Làm sau khi Khang nghiệm thu 10 ([D10](../decisions.md)). Claude giữ kết luận của Codex về lỗi chính và bổ sung các lỗi tìm thấy khi ghi thật trên bản sao, lý do ở [hồ sơ 04](../modules/04.md).

## Vòng 2 · 05/12/2026

Khang trả lời bốn câu hỏi của vòng 1 bằng "cứ làm như đề xuất" ([D11](../decisions.md)). Vòng 2 làm hai việc còn mở, phương án 2A và 3A. Cả hai không đổi API, quyền hay database; trang chỉ gọi hai lệnh có sẵn `start_payment` và `record_payment`.

| Việc | Trước vòng 2 | Sau vòng 2 |
|---|---|---|
| Nút **Đối soát khoản thu** ở trang Đơn hàng (2A) | Mở biểu mẫu cũ, có ô số tiền sửa tay | Đóng chi tiết đơn, mở trang Thanh toán và chọn sẵn đúng đơn. Nút chỉ hiện khi đơn còn thu được: COD hoặc chuyển khoản, chưa hủy, chưa hoàn tất, COD đã giao, chưa có biên nhận. Đơn đã thu không có nút |
| Đơn thu được nhưng chưa có lần thanh toán nào (3A) | Không hiện ở trang này, vì trang chỉ liệt kê lần thanh toán | Hiện trong **Cần đối soát** với nhãn vàng **Chưa tạo lần thu**. Đơn có lần thu trước bị ghi thất bại thì mang nhãn **Thu lại**. Một lần bấm **Xác nhận thu …** tạo lần thu rồi ghi biên nhận |

**Claude đổi một chi tiết của đề xuất 2A.** Vòng 1 đề xuất "đơn chưa có lần nào thì tạo lần mới rồi chọn" ngay lúc bấm nút ở trang Đơn hàng. Bản làm thật không ghi gì khi chuyển trang. Đơn chưa có lần thu hiện thành dòng "Chưa tạo lần thu", và lần thu chỉ được tạo khi nhân viên bấm Xác nhận thu. Lý do: mở một trang không được ghi dữ liệu. Bấm nhầm hay chỉ mở để xem sẽ để lại một lần thu đang chờ mà không ai ghi. Gộp tạo và ghi vào một lần bấm thì số bước vẫn như đề xuất.

Hai lệnh chạy nối nhau. Trước khi ghi, trang so số tiền máy chủ trả về với số trên nút; lệch thì dừng, không ghi. Nếu lệnh thứ hai lỗi, trang làm mới, chọn đúng lần thu vừa tạo và giữ câu báo lỗi trên đó. Bấm đúp vẫn chỉ ra một lần thu nhờ khóa idempotency có sẵn.

Trang không tải hết mọi đơn để tìm đơn chưa tạo lần thu. Nó đọc chi tiết tối đa 120 đơn, ưu tiên đơn đã biết là giao xong, rồi chuyển khoản, rồi COD mới nhất. Dòng trạng thái báo "Đơn cũ hơn chưa được rà, mở từ trang Đơn hàng". Nút ở trang Đơn hàng vẫn mở được đơn nằm ngoài 120 đơn đó, vì trang đọc thẳng đơn ấy.

| Ca vòng 2, chạy bằng nút thật trên bản sao | Vai trò | Kết quả |
|---|---|---|
| COD đã giao chưa có lần thu (DEMO-PAG011), một lần bấm Xác nhận thu: 1 lần thu thành công, 1 sự kiện, biên nhận 100.011 ₫, đơn sang Hoàn tất | D | PASS · [trước](../evidence/screens/04c-unstarted.png) · [sau](../evidence/screens/04c-unstarted-paid.png) |
| "Không thu được" trên đơn chưa có lần thu (DEMO-PAG012), **bấm đúp**: đúng 1 lần thu thất bại, 1 sự kiện, 0 biên nhận. Đơn quay lại hàng đợi với nhãn **Thu lại** | D | PASS · [trước](../evidence/screens/04c-unstarted-failed.png) · [sau](../evidence/screens/04c-retry.png) |
| Trang Đơn hàng → **Đối soát khoản thu** trên DEMO-PAG013: tới trang Thanh toán, đơn đã chọn sẵn, 2 lần bấm từ danh sách đơn. Không có lệnh ghi nào trên đường đi | D | PASS · [đơn](../evidence/screens/04c-order-button.png) · [tới nơi](../evidence/screens/04c-order-landed.png) |
| Đơn chuyển khoản đã thu (DEMO-G03): không có nút | D | PASS · [ảnh](../evidence/screens/04c-paid-no-button.png) |
| Đơn chuyển khoản quá hạn còn lần chờ (EEFEE2): nút chọn đúng lần chờ đó, câu trên nút báo trước khoản sẽ sang Tiền về muộn | D | PASS · [đơn](../evidence/screens/04c-expired-order.png) · [tới nơi](../evidence/screens/04c-expired-landed.png) |
| Đơn nằm ngoài 120 đơn đã rà, mở từ trang Đơn hàng | | **CHƯA CHẠY.** Bản sao không có đơn như vậy còn thu được |

UxChecks `--payments` thêm bốn phép: đơn chưa tạo lần thu tự tính từ chi tiết từng đơn phải hiện đủ, đơn đã thu không có nút, nút trên đơn chưa thu mở đúng đơn, và đường đi không gửi lệnh nào. Kết quả 17/17 trên DLL cuối. [Hàng đợi sau vòng 2](../evidence/screens/04c-todo.png) · [Thu lại](../evidence/screens/04c-thu-lai.png) · [Số liệu](../evidence/13-checks.json)

Không đổi API, quyền, database hay quy tắc thanh toán. Trang mới chỉ gọi `record_payment` có sẵn, gửi đúng số tiền của lần thanh toán và khóa idempotency như trước.

## Trước và sau

| Trước | Sau |
|---|---|
| Bảng chung kiểu ModuleView, 20 dòng một trang, mọi trạng thái trộn lẫn, phương thức ghi mã thô (`visa`, `momo`) | Trang riêng "Thanh toán & đối soát" với năm hàng đợi: **Cần đối soát / Chờ điều kiện / Đã thu / Tiền về muộn / Không thành công**. Chờ lâu nhất ở trên. Mỗi dòng có mã đơn, khách, phương thức, số tiền và thời gian chờ |
| Nút "Xác nhận thanh toán mô phỏng" vẫn bật với lần thanh toán đã xong. Bấm thì mở biểu mẫu, gửi đi mới bị máy chủ từ chối | Nút ghi chỉ có ở lần đang chờ. Nút chỉ bật khi máy chủ sẽ nhận: đơn chưa hủy, chưa hoàn tất, COD đã giao xong. Lần bị chặn vẫn hiện nút nhưng tắt, kèm lý do, ví dụ: "COD chỉ đối soát sau khi giao xong. Đơn đang ở bước «Đã bàn giao»" |
| Biểu mẫu cho sửa tay "Số tiền đối soát". Gõ khác số yêu cầu thì máy chủ từ chối | Không có ô số tiền. Nút mang đúng số tiền: **Xác nhận thu 100.005 ₫** |
| Danh sách kết quả chung cho mọi phương thức, có cả "Đang chờ" | Kết quả theo phương thức. COD: Đã thu tiền / Không thu được. Chuyển khoản: Đã nhận tiền / Không nhận được / Quá hạn. Thẻ, ví: Thành công / Thất bại / Khách hủy / Hết hạn |
| Không biết bấm xong đơn sẽ ra sao | Câu ngay trên nút nói trước kết quả: ghi biên nhận vào đơn; đơn đã giao và thu đủ thì chuyển **Hoàn tất**; đơn quá hạn thì tiền chuyển **Tiền về muộn**; trả trước xong thì xác nhận đơn ở trang Đơn hàng |
| Không có dấu hiệu đây là mô phỏng | Nhãn "Mô phỏng · không thu tiền thật" ở đầu trang |

[Trước, danh sách](../evidence/screens/04b-before.png) · [Trước, biểu mẫu](../evidence/screens/04b-before-form.png) · [Sau, cần đối soát](../evidence/screens/04b-todo.png) · [Sau, chờ điều kiện](../evidence/screens/04b-blocked.png)

## Thao tác chính

"Trước" đếm theo đường đi trên màn hình cũ, không bấm giờ. "Sau" là lượt chạy thật trên bản sao.

| Tác vụ | Trước | Sau |
|---|---|---|
| Nhân viên xác nhận đã thu COD | Lật trang tìm dòng "Đang chờ" → chọn → Xác nhận thanh toán mô phỏng → kiểm số tiền → chọn kết quả → Xác nhận: 3 lần bấm, 2 cửa sổ | Lần chờ lâu nhất đã chọn sẵn → **Xác nhận thu …**: **1 lần bấm**, 1 màn hình. Xong tự sang lần kế |
| Ghi "không thu được" | Như trên, đổi danh sách thả xuống | **Không thu được** → **Ghi nhận không thu được**: 2 lần bấm |
| Biết vì sao chưa ghi được | Gửi đi, đọc lỗi máy chủ | Đọc ngay trên nút tắt, 0 lần bấm |
| Mở đơn của lần thanh toán | Mở chi tiết, tìm mã đơn, sang Đơn hàng tìm lại | **Mở đơn hàng**: 1 lần bấm |
| Chủ xử lý tiền về muộn | Tự lọc trạng thái, sang Hoàn tiền tìm đơn | Hàng đợi **Tiền về muộn** → **Mở Hoàn tiền** (chỉ hiện khi đơn còn chờ hoàn) |

## Kiểm chứng

Mọi lượt ghi là lệnh thật bằng nút thật trên bản sao `botzone_baseline_test_claude_ux`, sau đó đọc lại database. Đơn thẻ và chuyển khoản để thử được đặt bằng tài khoản khách demo qua API. Đơn COD được báo đã giao bằng lệnh giao hàng có sẵn của ứng dụng.

| Ca | Vai trò | Kết quả |
|---|---|---|
| COD đã giao, "Đã thu tiền": 1 sự kiện, biên nhận 100.003 ₫, đơn DEMO-PAG003 sang Hoàn tất. Dòng trạng thái báo "Đơn đã chuyển sang Hoàn tất". Lượt đầu trên DEMO-PAG005 cho cùng kết quả | D | PASS · [trước](../evidence/screens/04b-todo.png) · [sau](../evidence/screens/04b-paid.png) |
| "Không nhận được" với chuyển khoản, **bấm đúp**: đúng 1 sự kiện, không biên nhận, đơn vẫn chờ. Lượt COD "Không thu được" bấm đúp trên DEMO-PAG006 cũng đúng 1 sự kiện | D | PASS · [trước](../evidence/screens/04b-failed.png) · [sau](../evidence/screens/04b-failed-after.png) |
| COD chưa giao (DEMO-PAG002): nút tắt, nói lý do; bấm vẫn không gửi gì (0 sự kiện) | D | PASS · [ảnh](../evidence/screens/04b-blocked.png) |
| Thẻ Visa: bốn kết quả. "Khách hủy" đóng lần thanh toán, không biên nhận | D | PASS · [ảnh](../evidence/screens/04b-visa.png) |
| Chuyển khoản: ba kết quả. "Đã nhận tiền" ghi biên nhận 530.000 ₫, đơn còn chờ xác nhận, có câu nhắc xác nhận ở trang Đơn hàng | D | PASS · [ảnh](../evidence/screens/04b-banking.png) |
| **Tiền về sau khi đơn quá hạn**: lùi hạn giữ hàng của một đơn Visa trên bản sao để giả lập thời gian trôi. Câu trên nút báo trước khoản này sẽ sang Tiền về muộn. Bấm xong: lần thanh toán và đơn cùng sang đối soát, 1 biên nhận | D | PASS · [trước](../evidence/screens/04b-late-before.png) · [sau](../evidence/screens/04b-late-recorded.png) |
| Chủ xem Tiền về muộn: đơn còn chờ hoàn có nút **Mở Hoàn tiền** và ô thống kê "1 đơn chờ chủ cửa hàng hoàn". Đơn đã đi tiếp chỉ có câu giải thích, không giục hoàn | O | PASS · [chờ hoàn](../evidence/screens/04b-late-owner.png) · [đã đi tiếp](../evidence/screens/04b-late-moved-on.png) |
| **Xung đột**: nv02 ghi "Thất bại" qua API, rồi nv01 bấm "Xác nhận thu". Máy chủ từ chối, không ghi thêm. Trang chuyển sang Không thành công, chọn sẵn lần đó và báo lần này "vừa được ghi «Thất bại» ở phiên khác" | D | PASS · [ảnh](../evidence/screens/04b-conflict.png) |
| **Mất phản hồi sau khi máy chủ đã ghi**: proxy chuyển lệnh rồi cắt kết nối trước khi trả lời. Trang báo màu vàng "Chưa rõ kết quả… Bấm lại vẫn an toàn". Bấm lại dùng đúng khóa cũ, máy chủ trả kết quả cũ: vẫn 1 sự kiện, 1 biên nhận | D | PASS · [chưa rõ](../evidence/screens/04b-dropped.png) · [bấm lại](../evidence/screens/04b-retry.png) |
| 1366×768 và 1000×700 ở 125% | D | PASS · [1366](../evidence/screens/04b-1366.png) · [1000, có lịch sử và cảnh báo](../evidence/screens/04b-1000.png) |
| DPI 100/150/200%, tương phản cao, nhân viên thật dùng thử | | **CHƯA CHẠY** |

Các lỗi tìm thấy khi ghi thật và chụp ảnh, đã sửa trong đợt này:

- **Mất phản hồi mà trang im lặng.** Bản đầu hiện câu "Chưa rõ kết quả" rồi vẽ lại chân khung ngay, nên người dùng chỉ thấy câu dự đoán cũ. Giờ câu cảnh báo giữ trên lần thanh toán đó tới lần làm mới kế tiếp, màu vàng vì chưa phải thất bại.
- **Xung đột làm lần thanh toán biến mất khỏi hàng đợi** mà không nói ai đã ghi gì. Giờ trang mở đúng lần đó ở hàng đợi mới.
- **Lời nhắc hoàn tiền nói quá.** Bản đầu ghi "cần chủ cửa hàng hoàn" cho mọi khoản tiền về muộn, kể cả đơn đã hủy hay đã đi tiếp. Máy chủ chỉ cho đơn đang đối soát đi tới hoàn tiền hoặc hủy, nên giờ lời nhắc và nút Mở Hoàn tiền dựa vào trạng thái thật của đơn.
- **Khung phải bị cắt ở màn hình thấp.** Ở 1366×768, phần chọn kết quả bị đẩy vào vùng cuộn, ô số tiền và danh sách lịch sử bị cắt ngang dòng. Giờ phần chọn kết quả luôn nằm sát nút. Khi thiếu chỗ, các bước và thông tin đã có ở dòng danh sách nhường chỗ trước, rồi hai con số gộp thành một dòng. Lịch sử chỉ hiện trọn dòng và cuộn bên trong.
- `SegmentTabs` dùng chung nay thu đều khoảng đệm khi thiếu chỗ, thay vì cắt nút cuối. Thay đổi chỉ có tác dụng khi bị tràn.

Solution Release 0 lỗi 0 cảnh báo. UxChecks `--payments` 13/13 (mới) trên DLL cuối. `--stock-counts` 28/28, `--lot-selection` 41/41, `--order-queue` 68/68, `--overview-dialogs` 31/31 và **bộ đầy đủ 341/341** chạy trên bản ngay trước, chỉ khác DLL cuối ở cách xếp khung phải của trang Thanh toán. Ba lần chạy lại bộ đầy đủ trên DLL cuối đều dừng ở ảnh đầu: một cửa sổ của tiến trình khác hiện lên đúng lúc chụp rồi tắt ngay, trùng lúc Lenovo Vantage khởi động. Smoke 35/35, 62/62, 16/16, 13/13 trên DLL cuối. Smoke trên exe đã đóng gói 35/35 và 62/62. Hồi quy offline 6/6. [Chi tiết và mã băm DLL](../evidence/04-checks.json)

## Điểm tự chấm

| Tiêu chí | Trọng số | Điểm | Vì sao chưa 5 |
|---|---|---|---|
| Luồng và bàn giao | 30 | 4 → **5** (vòng 2) | Vòng 1: nút ở trang Đơn hàng mở biểu mẫu cũ, đơn chưa có lần thu không hiện. Vòng 2 đã sửa cả hai |
| Dễ dùng | 25 | 4 | Chưa có nhân viên thật thử |
| Thông tin và quyền | 15 | 4 | Trang không đọc khoản hoàn nên với đơn đã hủy chỉ nói "xem ở Hoàn tiền". Nút Mở Hoàn tiền mở trang Hoàn tiền nhưng chưa chọn sẵn đơn ([ảnh](../evidence/screens/04b-refunds.png)); trang đó thuộc module 14 |
| Thẩm mỹ | 15 | 4 | Chờ Khang đánh giá |
| Tiếp cận, lỗi, tốc độ | 10 | 4 | Chỉ kiểm 125%. Ở 1000×700 thông tin phụ phải cuộn mới thấy. Mở trang 225–274 ms |
| Trực quan hóa | 5 | 4 | Các bước và hai con số; chưa có dòng thời gian sự kiện thanh toán |

**Vòng 1: 80/100, dưới mốc PASS 85. Vòng 2: 86/100**, chỉ tiêu chí luồng tăng một bậc. Các tiêu chí khác giữ nguyên lý do. Codex chấm baseline 43/90 điểm có bằng chứng.

## Câu hỏi vòng 1, đã trả lời

1. Nút **Đối soát khoản thu** ở trang Đơn hàng: Khang chọn 2A, đã làm ở vòng 2, có đổi chi tiết "không ghi khi chuyển trang" như trên.
2. Đơn thu được nhưng chưa có lần thanh toán: Khang chọn 3A, đã làm ở vòng 2.

## Cần Khang quyết

1. **04 vòng 2 có đạt không?** Khuyến nghị: đạt. Cần Khang mở trang Đơn hàng, bấm Đối soát khoản thu trên DEMO-PAG013 hoặc DEMO-PAG014 rồi xem trang Thanh toán.
