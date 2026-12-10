# 22 · Cài đặt cửa hàng: không ghi đè khi hai người cùng sửa · ĐÃ NGHIỆM THU

10/12/2026, đợt "22 Cài đặt cửa hàng" ([D66](../decisions.md)). Hồ sơ module: [modules/22.md](../modules/22.md). Khang duyệt đổi API ghi (D66). Đề xuất Claude tự chọn: [D67–D69](../decisions.md). Không đổi quyền, cơ sở dữ liệu hay công thức của chính sách.

## Lỗi

Hai chủ cửa hàng có thể cùng mở nhóm Chính sách đơn hàng. Khi đó người lưu sau ghi đè lên người lưu trước mà không hề hay biết.

Cách lỗi xảy ra: ba thẻ Giao hàng, Trả hàng và Điểm thưởng dùng chung một khóa `commerce`. Hộp thoại sửa gửi lại cả khóa, kể cả các trường người sửa không đụng tới, lấy từ bản đã đọc lúc mở hộp thoại. Server tăng version nhưng không so với version người sửa đã đọc.

Tái hiện trên bản sao `botzone_baseline_test_claude_ux`: phiên A đổi phí giao, rồi phiên B (đã mở từ trước) lưu giá trị 1 điểm. Kết quả là phí giao trở về giá cũ. Ngoài ra, trang không cho biết chính sách đang ở bản nào, ai đổi lần cuối và vì sao.

## Sửa

**API ghi (D66, Khang duyệt).**

- `update_settings` nhận thêm `expectedVersion`. Server chỉ ghi khi bản hiện tại đúng số đó.
- Lệch thì trả `409 SETTINGS_CONFLICT` "… vừa được lưu ở phiên khác nên chưa ghi gì", không tạo bản mới, không ghi nhật ký.
- Lệnh không gửi `expectedVersion` (smoke cũ, công cụ khác) vẫn ghi như trước.
- Không đổi quyền: vẫn chỉ chủ cửa hàng được ghi. Không đổi schema: cột `version` đã có sẵn.
- Ghi chú ở [api-contract](../../api-contract.md).

**Đường đọc lịch sử (D67).** `api/admin/data/settings` trả thêm 12 bản gần nhất của mỗi khóa, gồm giá trị, giờ, tên người sửa, lý do và giá trị trước khi sửa. Chỉ đọc, chỉ chủ đọc được, như trước.

**Trang (D68).**

- Giữ bốn sơ đồ chính sách. Mỗi thẻ thêm số bản và dòng "Đổi lần cuối" của riêng chính sách đó, ví dụ "Đổi 10/12/2026 · Chủ cửa hàng BotZone" hoặc "Không đổi từ 13/11/2026".
- Bấm Sửa thì thẻ mở rộng ngay tại chỗ, không mở hộp thoại:
  - Bên trái là sơ đồ "Khách sẽ thấy", cập nhật theo từng phím gõ, kèm dòng cũ → mới.
  - Bên phải là ô nhập (gõ được "35.000"), dưới mỗi ô ghi giá trị đang áp dụng, rồi đến lý do.
  - Nút "Lưu bản mới" chỉ bật khi có thay đổi hợp lệ và có lý do. Chưa bật thì bên cạnh ghi lý do ("Cần lý do để lưu.", "Sửa số chưa hợp lệ để lưu."). Giới hạn của từng ô giống hệt giới hạn của server.
- Mỗi lần chỉ sửa một thẻ; các thẻ khác khóa nút Sửa. Esc đóng trình sửa nếu chưa gõ gì, Ctrl+S để lưu. Rời trang thì bản nháp vẫn giữ; đóng ứng dụng thì hỏi trước.
- Cột **Lịch sử thay đổi** là dòng thời gian, mỗi mục ghi chính sách nào, bản nào, cũ → mới, ai lưu và lý do. Ở cửa sổ hẹp, cột này xuống dưới các thẻ.
- Lưu xong, dòng trạng thái nói rõ: đơn đặt từ bây giờ theo chính sách mới, đơn đã đặt giữ chính sách lúc đặt.
- API bản cũ (chưa có D66) thì trang chỉ cho xem, nút Sửa bị khóa, kèm hướng dẫn cập nhật API.

**Hai phiên cùng sửa (D69).**

- Phiên kia đổi đúng ô bạn đang sửa sang giá trị khác: trang không ghi gì. Trang hiện cả hai giá trị và hai lựa chọn:
  - **Lưu bản của tôi**: lưu đè lên bản mới, có chủ ý.
  - **Lấy theo bản N**: chỉ thay các ô xung đột, phần khác bạn sửa vẫn giữ để lưu.
- Phiên kia chỉ đổi chính sách khác (ví dụ Điểm thưởng khi bạn sửa Giao hàng): trang tự chuyển sang bản mới rồi lưu, giữ thay đổi của người kia, và báo trong dòng trạng thái.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 (Infrastructure 7BF1A7CD) với bản sao `botzone_baseline_test_claude_ux`. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm và đã publish là DLL 166E593D.

**Tái hiện lỗi cũ và kiểm bản mới.** Cùng các bước, chạy trên API cũ (18574) rồi API mới (18572):

- Hai phiên chủ cùng đọc bản đang có. A đổi phí giao thành 35.000 ₫, sau đó B lưu giá trị 1 điểm.
- API cũ: cả hai lệnh đều được nhận. Kết quả cuối là phí giao 30.000 ₫, tức thay đổi của A mất mà không ai hay.
- API mới: lệnh của B nhận `409 SETTINGS_CONFLICT` "Chính sách đơn hàng vừa được lưu ở phiên khác nên chưa ghi gì". Phí giao 35.000 ₫ của A được giữ.

**Server (17/17 và ghi đồng thời).**

- Bản khớp thì ghi. Bản cũ thì 409, không tạo bản hay nhật ký nào. Ghi lại trên bản mới thì giữ cả hai thay đổi.
- Lịch sử trả đúng lý do, giá trị trước và tên người sửa.
- `expectedVersion` âm hoặc là chữ thì trả 400. Gửi bản 0 cho khóa đã có thì trả 409. Lệnh cũ không gửi `expectedVersion` vẫn ghi như trước.
- Nhân viên đơn bị 403 cả khi ghi lẫn khi đọc.
- Gửi hai lệnh cùng lúc trên cùng một bản, lặp ba lần: lần nào cũng đúng một lệnh ghi, lệnh kia 409.

**Trên trang, ghi thật trên bản sao** (công cụ chụp; phiên kia gửi lệnh bằng API giữa lúc đang sửa):

- Giữ bản của tôi: phiên kia lưu phí giao 33.000 ₫ trong lúc bạn gõ 35.000 ₫. Trang không ghi, hiện xung đột. Bấm "Lưu bản của tôi" thì ra bản mới 35.000 ₫.
- Lấy theo bản mới: bạn sửa phí giao 36.000 ₫ và ngưỡng 2.500.000 ₫, phiên kia lưu phí giao 34.000 ₫. Bấm "Lấy theo bản 17" thì chỉ phí giao đổi theo phiên kia, ngưỡng của bạn vẫn giữ. Lưu ra 34.000 ₫ / 2.500.000 ₫.
- Tự gộp: bạn sửa Giao hàng, phiên kia đổi giá trị 1 điểm thành 1.200 ₫. Trang tự lưu lên bản mới, giữ 1.200 ₫, và dòng trạng thái báo "… vừa lưu bản 19 (đổi Điểm thưởng); phần đó được giữ".
- Mất phản hồi (proxy 18573 bỏ câu trả lời): trang báo "Chưa rõ kết quả…" và giữ giá trị. Bấm Lưu lại thì chỉ có đúng một bản mới, không ghi hai lần.
- API cũ: trang chỉ cho xem, nút Sửa bị khóa, có hướng dẫn.

**UxChecks `--settings` (mới, `SettingsChecks.cs`): 57/57, chỉ đọc.**

- Mỗi thẻ (con số trên sơ đồ, số bản, dòng "Đổi lần cuối") khớp với server.
- Lịch sử có đủ mọi bản, mới nhất ở trên, mỗi mục đúng các thay đổi, đúng người, đúng lý do.
- Trình sửa: mở trên giá trị đã lưu, chỉ có ô của chính nó, khóa các thẻ khác. Xem trước theo phím gõ. Nút Lưu chỉ bật khi có thay đổi và có lý do. Số sai chặn Lưu. Mọi control nằm trong thẻ. Hủy trả lại như cũ.
- Giới hạn từng ô khớp server (18 trường hợp biên). Quy tắc xung đột (4 trường hợp). Payload giữ các chính sách khác và đúng kiểu số.
- Chạy ở hai khổ 1920×1000 và 1000×720. Không gửi lệnh ghi nào.
- **Lỗi giả:** bỏ quyết định xung đột, bỏ việc giữ chính sách khác trong payload, và làm sai dòng "Đổi lần cuối". Kết quả: 6 kiểm tra trượt.

**Hồi quy trên DLL 166E593D:** bộ đầy đủ 334/334, `--overview-dialogs` 31/31, smoke default 35, redesign 60, roles 16, inventory 13 đều đạt.

- Bộ đầy đủ trước đây là 343 vì phần Cài đặt cũ có thêm các kiểm tra của hộp thoại sửa. Phần này nay chỉ còn 4 kiểm tra trình sửa tại chỗ.
- Không chạy lại `--reports`, `--orders-only` và các bộ khác: đợt này không đổi các trang đó.

## Ảnh

| | Ảnh |
|---|---|
| Trước: bốn thẻ, sửa bằng hộp thoại, không có số bản hay lịch sử | [ảnh](../evidence/screens/22-main.png) |
| Sau: trang chính, 1920 | [ảnh](../evidence/screens/22-after-main.png) |
| Sau: sửa phí giao tại chỗ, xem trước | [ảnh](../evidence/screens/22-after-editor.png) |
| Sau: xung đột, phiên khác vừa lưu bản 29 | [ảnh](../evidence/screens/22-after-conflict.png) |
| Sau: Lấy theo bản 17, ngưỡng bạn sửa vẫn giữ | [ảnh](../evidence/screens/22-after-take.png) |
| Sau: tự gộp với thay đổi Điểm thưởng của phiên khác | [ảnh](../evidence/screens/22-after-merged.png) |
| Sau: mất phản hồi khi lưu | [ảnh](../evidence/screens/22-after-lost-reply.png) |
| Sau: 1366×768 | [ảnh](../evidence/screens/22-after-1366.png) |
| Sau: 1366×768, sửa Điểm thưởng | [ảnh](../evidence/screens/22-after-1366-editor.png) |
| Sau: cửa sổ 1000×720 | [ảnh](../evidence/screens/22-after-compact-editor.png) |
| Sau: API bản cũ, chỉ cho xem | [ảnh](../evidence/screens/22-after-old-api.png) |

## Khang cần xem

1. Bố cục mới (sửa tại chỗ có xem trước, cột lịch sử bên phải) đã rõ và "xịn hơn" bản cũ chưa?
2. Khi phiên khác chỉ sửa chính sách khác, trang tự lưu lên bản mới và báo lại (D69). Giữ cách này, hay muốn trang dừng lại để bạn bấm Lưu lần nữa?
3. Với API bản cũ, trang chỉ cho xem cài đặt. Từ bản này, API 5080 của bạn cần chạy mã nguồn mới thì mới sửa được cài đặt.

## Kết quả nghiệm thu

Khang, 10/12/2026 ([D70](../decisions.md)): Đạt. Giữ bố cục mới, giữ tự gộp khi phiên kia chỉ đổi chính sách khác, giữ khóa trang khi API còn bản cũ. Không sửa code.
