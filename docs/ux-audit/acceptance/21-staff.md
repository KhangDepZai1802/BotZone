# 21 · Nhân viên & quyền: biết trước ai sẽ bị đăng xuất · ĐÃ NGHIỆM THU

11/12/2026, đợt "21 Nhân viên", phần còn lại của dòng 13 ([D96](../decisions.md)). Hồ sơ module: [modules/21.md](../modules/21.md). Khang duyệt mở rộng đường đọc `staff` (D96). Các đề xuất Claude tự chọn: [D97–D104](../decisions.md). Không đổi `update_staff`, quyền, thông báo lỗi của server hay cơ sở dữ liệu.

## Lỗi (F21)

Trang dùng bảng chung của ModuleView: mã, vai trò, trạng thái. Muốn sửa phải mở chi tiết rồi mở form lệnh có chủ. Form có ô vai trò, trạng thái và lý do, nhưng:

- không nói rằng lưu xong thì **mọi** phiên của người đó đăng xuất ngay;
- không biết người đó đang đăng nhập ở đâu, mấy phiên;
- không nói vai trò mới mở được trang nào, mất trang nào;
- không chặn trước luật "phải còn một chủ cửa hàng" hay mã nhân viên trùng: chỉ biết khi server từ chối;
- tự sửa tài khoản của mình thì bị đăng xuất mà không được báo trước;
- không có lịch sử ai đổi quyền ai, vì sao; phải sang Nhật ký lọc tay.

## Sửa

**Đường đọc (D96, Khang duyệt).** Vẫn là `api/admin/data/staff`, chỉ đọc, chỉ chủ cửa hàng. Mỗi người có thêm:

- phiên đang mở theo nơi đăng nhập (WinForms, web), mỗi phiên có giờ bắt đầu và giờ hết hạn;
- lần đăng nhập cuối và nơi đăng nhập;
- 12 lần đổi quyền gần nhất, lấy từ nhật ký `update_staff`: lúc nào, ai đổi, lý do, trước → sau (mã, vai trò, trạng thái), và số phiên thật sự bị đăng xuất lần đó (chỉ đếm phiên còn hạn lúc lưu).

Truy vấn ở `StaffRoster.cs`. Không thêm lệnh ghi.

**Trang: bốn làn theo vai trò (D97).**

- Mỗi vai trò là một làn: tên, số người, việc của vai trò, "Mở N trang". Số trang lấy từ đúng bảng quyền mở trang của ứng dụng.
- Mỗi người là một ô: chữ viết tắt, tên, mã · email, và một dòng trạng thái: "Đang đăng nhập · 2 phiên", "Đăng nhập hôm qua 20:48", "Chưa đăng nhập lần nào", hoặc "Đã khóa · không đăng nhập được". Nhãn "Bạn" cho tài khoản đang dùng, "Đã khóa" cho tài khoản khóa.
- Dưới các làn là lịch sử đổi quyền của mọi người, mới nhất trước.
- Bốn làn cạnh nhau khi rộng từ 1000 điểm, hai làn một hàng từ 520 điểm, hẹp hơn thì xếp chồng.
- Từ Nhật ký (23), mở một lần đổi quyền thì trang nhân viên mở đúng người đó.

**Đổi quyền ngay tại chỗ (D98).** Bấm một người (hoặc Enter) thì khung đổi quyền mở thay chỗ các làn, lịch sử đứng bên phải khi đủ rộng, và tô đậm các lần đổi của người đó.

- Bên trái: bốn vai trò, mỗi vai trò một dòng kèm việc của nó, "Đang dùng" ở vai trò hiện tại; trạng thái Hoạt động / Khóa; mã nhân viên.
- Bên phải, "Thay đổi khi lưu": từng dòng trước → sau; các trang sẽ mất (−) và sẽ thêm (+); khóa thì "không trang nào khi đã khóa".
- Một khung vàng nói rõ phiên nào sẽ đăng xuất: "Nhân viên 01 đang mở 2 phiên: 1 WinForms từ 07:37, 1 web từ 07:37. Lưu xong, cả 2 phiên đăng xuất ngay; việc đang làm dở chưa gửi trên đó sẽ mất."
- Lý do thay đổi (5–2000 ký tự, như server), rồi nút lưu nói đúng việc nó làm: "Lưu, đăng xuất 2 phiên", "Lưu thay đổi" khi không có phiên nào, "Lưu và đăng nhập lại" khi sửa chính mình.
- Ctrl+S lưu, Esc hủy. Đang sửa dở thì không chọn được người khác, và đóng trang thì được hỏi có bỏ thay đổi không.

**Chặn sớm theo đúng luật server (D99).** Server vẫn kiểm như cũ; trang chỉ báo trước.

- Chủ cửa hàng duy nhất còn hoạt động: hạ vai trò hay khóa thì hiện "Phải giữ ít nhất một chủ cửa hàng đang hoạt động…" và nút lưu tắt.
- Mã nhân viên đã có người dùng: báo dưới ô, nút lưu tắt.
- Thiếu lý do: nút lưu tắt, dòng nhắc dưới ô.

**Đọc lại trước khi gửi (D100).**

- Có người vừa đổi đúng người này ở phiên khác: trang dừng, cho xem bản mới, giữ lựa chọn, không ghi gì.
- Lần lưu trước mất phản hồi: trang báo "Chưa rõ kết quả…", giữ lựa chọn. Bấm Lưu lại thì trang đọc lại trước; nếu lần trước đã tới máy chủ thì đóng với câu "lần lưu trước đã tới máy chủ", không gửi thêm. Nếu có gửi lại thì dùng đúng khóa chống trùng cũ.
- Lưu xong: trang đọc lại, báo đúng số phiên server đã đăng xuất, và cuộn về làn của người vừa sửa.

**Sửa chính mình (D101).** Khung vàng báo trước "Lưu xong, mọi phiên của bạn đăng xuất, kể cả phiên đang dùng". Lưu xong, trang kiểm phiên và hiện băng "Đăng nhập lại" như khi hết phiên.

**Lịch sử (D102).** Mỗi lần đổi: mã · tên, giờ, các dòng trước → sau, "Đăng xuất N phiên đang mở" (màu cảnh báo) hoặc "Không có phiên nào đang mở", rồi người sửa và lý do trong ngoặc kép.

**API bản cũ (D103).** Băng "API đang chạy bản cũ…" trên trang. Ô người ghi "Chưa rõ phiên (API bản cũ)". Khung đổi quyền vẫn dùng được, câu cảnh báo phiên nói chung "Mọi phiên đang mở của … sẽ đăng xuất ngay". Lịch sử ghi "API bản cũ chưa trả lịch sử đổi quyền".

## Giữ nguyên

- `update_staff` giữ nguyên: chỉ chủ cửa hàng, cần lý do, giữ một chủ đang hoạt động, mã không trùng, thu hồi mọi phiên của người được sửa trong cùng giao dịch với nhật ký.
- Không đổi quyền mở trang, thông báo lỗi của server hay cơ sở dữ liệu. Nhân viên đơn, kho, nội dung vẫn bị từ chối đường đọc `staff` (403).

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. API được publish lại từ mã nguồn hiện tại. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm: DLL 1826561E.

**Dữ liệu thử trên bản sao (scratchpad `fx21.py`).** Nhân viên 02 đổi qua Kho rồi về Xử lý đơn; Nhân viên 03 bị khóa; Nhân viên 01 mở 2 phiên (1 WinForms, 1 web); Biên tập viên mở 1 phiên; Nhân viên kho đăng nhập lần cuối hôm trước.

**Ghi thật qua giao diện (scratchpad `s21ui.py`, công cụ chụp):**

| Kịch bản | Kết quả |
|---|---|
| Đổi Nhân viên 02 sang Kho khi đang mở phiên | Nút ghi "Lưu, đăng xuất N phiên". Sau khi lưu, các phiên cũ của nhân viên 02 bị từ chối; số phiên bị thu hồi trong DB khớp số trong lịch sử. |
| Hạ vai trò, khóa chủ cửa hàng duy nhất | Khung báo luật chủ cửa hàng, nút lưu tắt; không gửi. |
| Mã NV01 cho người khác | Báo trùng, nút lưu tắt. |
| Phiên khác đổi Nhân viên 02 trong lúc đang sửa | Trang báo có người vừa đổi, không gửi. Bấm lưu lần nữa thì ghi đúng một lần. |
| Mất phản hồi (proxy 18573 bỏ câu trả lời) | Báo chưa rõ kết quả. Bấm lại: đóng với "lần lưu trước đã tới máy chủ"; DB có đúng một lần `update_staff`. |
| Chủ cửa hàng đổi mã của chính mình | Nút "Lưu và đăng nhập lại"; lưu xong hiện băng "Đăng nhập lại". |
| API cũ 18574 | Băng API cũ, câu phiên chung, vẫn mở được khung đổi quyền. |

**UxChecks `--staff` (mới, `StaffChecks.cs`): 91/91 trên DLL 1826561E, chỉ đọc, không gửi lệnh ghi.**

- **Luật:** trang mở được theo từng vai trò khớp bảng quyền của ứng dụng; khóa thì không trang nào; luật chủ cửa hàng cuối; mã trùng; độ dài lý do; dòng trước → sau; câu phiên và nhãn nút lưu; mã "sau" của từng lần trong lịch sử; chữ viết tắt.
- **Trang ở 1920×1000, 1366×768 và 1000×720, đối chiếu server:** mỗi người đúng làn; dòng trạng thái khớp số phiên server trả; nhãn "Bạn" đúng người; số cột làn theo bề rộng; tên người và dòng trạng thái không bị cắt; độ rộng dành cho tiêu đề làn và giờ trong lịch sử đủ cho chữ như khi vẽ; lịch sử đủ mọi lần, mới nhất trước, đúng số phiên đăng xuất, đúng người sửa và lý do.
- **Khung đổi quyền ở ba cỡ:** mở đúng người; chưa đổi thì không lưu được; câu phiên lấy từ server; trước → sau và các trang mất/thêm; cần lý do; sẵn sàng lưu; mã trùng; khóa; giữ thay đổi chưa lưu khi bấm người khác; bố cục không chồng, không tràn; Hủy; sửa chính mình được báo; chủ cuối bị chặn.
- **Khác:** mở từ Nhật ký vào đúng người; cả lượt không gửi lệnh ghi nào; API cũ 18574 hiện đúng băng và câu chung.

**Lỗi giả, mỗi lỗi chạy trên giao diện thật rồi khôi phục và build lại:**

| Lỗi giả | Kiểm bắt được |
|---|---|
| Bỏ luật chủ cửa hàng cuối | `staff-last-owner-rule`, `staff-last-owner-blocks-*` ở cả ba cỡ |
| Chỉ đếm phiên web | `staff-session-impact`, `staff-save-label-names-sessions`, `staff-presence-matches-server-*`, `staff-editor-sessions-from-server-*` |
| Tài khoản khóa vẫn giữ trang | `staff-pages-per-role`, `staff-lock-closes-every-page` |
| Xếp người vào làn theo mã thay vì vai trò | `staff-lanes-hold-their-people-*`, `staff-names-not-cut-*` |
| Đo tiêu đề làn không tính lề chữ (tiêu đề bị cắt) | `staff-width-as-painted-*` ở cả ba cỡ |

Lỗi giả cuối lúc đầu không kiểm nào bắt được. Kiểm "không cắt chữ" khi đó chỉ đo tên người. Đã thêm `staff-width-as-painted`: gọi đúng hàm đo của trang rồi so với số đo theo cách `Kit.Draw` vẽ.

**Lỗi phát hiện khi soát ảnh, đã sửa ([D104](../decisions.md)).** Xem danh sách đầy đủ ở D104. Một lỗi máy chủ cũng được sửa trong đợt: số phiên bị đăng xuất trong lịch sử từng đếm cả phiên đã hết hạn (`update_staff` thu hồi mọi phiên chưa thu hồi, kể cả phiên hết hạn), nay chỉ đếm phiên còn hạn lúc lưu.

**Hồi quy:**

- Trên DLL cuối 1826561E (bản đã publish vào `artifacts/admin/win-x64`): `--staff` 91/91, `--audit` 90/90, bộ đầy đủ 334/334; smoke mặc định 35, `--redesign-only` 62, `--roles-only` 16, `--inventory-only` 13, đều qua.
- Trên DLL E596D358 (trước khi rút câu "Đăng nhập hôm qua…", chỉ đổi chữ trong `StaffView`): `--settings` 57/57, `--media` 116/116.
- `--audit` từng chỉ ra 78 kiểm thay vì 88. Các lần ghi của đợt này đẩy mọi sự kiện đơn hàng ra khỏi trang đầu của nhật ký, nên nhánh "mở đơn từ nhật ký" bị bỏ qua mà không báo. Nay kiểm lọc nhóm đơn hàng khi trang đầu không có, và báo lỗi `audit-order-event-found` nếu vẫn không thấy. Nhánh này chạy lại đủ, kể cả đường mở hồ sơ mà đợt này có sửa.
- Ghi nhận, không sửa trong đợt: sau khi mở trang bằng lệnh, mục đầu thanh bên ("Tổng quan") hiện viền tiêu điểm. Hành vi chung đã có, thấy cả trong ảnh đã nghiệm thu của 20 và 22.

## Ảnh

| | Ảnh |
|---|---|
| Trước: bảng nhân viên | [ảnh](../evidence/screens/21-before-list.png) |
| Trước: form đổi quyền, không nói gì về phiên | [ảnh](../evidence/screens/21-before-form.png) |
| Sau: bốn làn và lịch sử | [ảnh](../evidence/screens/21-after-main.png) |
| Sau: đổi quyền, khóa người đang mở 2 phiên | [ảnh](../evidence/screens/21-after-editor.png) |
| Sau: 1366×768, làn · khung đổi quyền | [ảnh](../evidence/screens/21-after-1366.png) · [ảnh](../evidence/screens/21-after-1366-editor.png) |
| Sau: cửa sổ 1000×720, làn · khung đổi quyền | [ảnh](../evidence/screens/21-after-compact.png) · [ảnh](../evidence/screens/21-after-compact-editor.png) |
| Sau: trước khi lưu · đã lưu | [ảnh](../evidence/screens/21-after-before-save.png) · [ảnh](../evidence/screens/21-after-saved.png) |
| Sau: chủ cửa hàng cuối | [ảnh](../evidence/screens/21-after-last-owner.png) |
| Sau: mã đã có người dùng | [ảnh](../evidence/screens/21-after-code-taken.png) |
| Sau: phiên khác vừa đổi | [ảnh](../evidence/screens/21-after-conflict.png) |
| Sau: mất phản hồi · bấm lại | [ảnh](../evidence/screens/21-after-lost.png) · [ảnh](../evidence/screens/21-after-lost-retry.png) |
| Sau: sửa chính mình · sau khi lưu | [ảnh](../evidence/screens/21-after-self.png) · [ảnh](../evidence/screens/21-after-self-saved.png) |
| Sau: API bản cũ | [ảnh](../evidence/screens/21-after-old-api.png) |

## Khang cần xem

1. Bốn làn theo vai trò, khung đổi quyền tại chỗ (trước → sau, trang mất/thêm, số phiên ghi trên nút lưu) đã đủ rõ và "xịn hơn" bảng cũ chưa?
2. Chủ cửa hàng duy nhất: trang tắt nút lưu và bảo cho người khác làm chủ trước. Giữ như vậy?
3. Sửa chính mình: cho lưu, báo trước, lưu xong phải đăng nhập lại. Giữ như vậy, hay chặn tự sửa?
4. API 5080 của Khang cần chạy mã nguồn mới. Nếu không, trang hiện băng API cũ: không biết ai đang đăng nhập, không có lịch sử.

## Kết quả nghiệm thu

11/12/2026, Khang trả lời qua hộp hỏi đáp, chọn đề xuất của Claude ở cả ba câu ([D105](../decisions.md)):

1. Bốn làn và khung đổi quyền tại chỗ: **đạt**.
2. Chủ cửa hàng duy nhất: **giữ chặn sớm**, nút lưu tắt và nhắc cho người khác làm chủ trước.
3. Sửa chính mình: **cho phép, báo trước**, lưu xong phải đăng nhập lại.

Không sửa code sau nghiệm thu. Việc kế: rà các module giữ nguyên ([D106](../decisions.md)).
