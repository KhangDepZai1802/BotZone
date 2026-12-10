# 12 · Ưu đãi: biết ngay mã còn dùng được không · ĐÃ NGHIỆM THU

10/12/2026, đợt "12 Ưu đãi" ([D71](../decisions.md)). Hồ sơ module: [modules/12.md](../modules/12.md). Khang duyệt mở rộng đường đọc (D71). Đề xuất Claude tự chọn: [D72–D75](../decisions.md). Không đổi công thức giảm, quyền, cơ sở dữ liệu hay lệnh ghi.

## Lỗi (F12)

Danh sách ưu đãi chỉ đọc bảng `promotions`: mã, bật hay tắt, giới hạn lượt. Mọi thứ khách thật sự nhận nằm ở `promotion_versions` thì không đọc: giảm bao nhiêu, cho hàng nào, từ ngày nào tới ngày nào, đơn tối thiểu. Cửa sổ chi tiết dựng lại từ cùng một dòng nên cũng không có.

Hệ quả:

- Nhân viên tư vấn không trả lời được câu "mã này giảm bao nhiêu, còn dùng được không".
- Cột "đang bật" dễ bị hiểu là "còn hiệu lực". Ví dụ BLACKFRIDAY vẫn bật nhưng đã hết hạn, còn FLASH200K vẫn bật nhưng lượt duy nhất đang bị một đơn COD giữ. Cả hai đều hiện như mã bình thường.
- Chủ không thấy lịch sử các bản: ai đổi mức giảm, lúc nào, vì sao.
- Hộp thoại lập bản không cho biết bản mới sẽ thay bản đang dùng ngay khi lưu. Nếu ngày bắt đầu ở tương lai thì khách mất mã cho tới ngày đó.

## Sửa

**Đường đọc (D72, Khang duyệt ở D71).** `api/admin/data/promotions` trả thêm, cho mỗi mã:

- lượt đã dùng, lượt đang giữ, số bản;
- tối đa 12 bản mới nhất, mỗi bản có mức giảm, trần, đơn tối thiểu, thời hạn, phạm vi kèm tên hàng, lượt dùng của riêng bản đó, người tạo, giờ tạo và lý do.

Cùng route, cùng ba vai trò đọc như trước. Lượt đã dùng và đang giữ được đếm giống hệt checkout. Ghi chú ở [api-contract](../../api-contract.md).

**Trang (D73).**

- Bàn phiếu giảm giá. Bên trái là danh sách mã dạng vé, có ô tra mã khách đưa hoặc tên sản phẩm.
- Tab theo trạng thái thật: Dùng được · Sắp tới · Hết lượt · Hết hạn · Đang tắt · Tất cả. Mặc định là Dùng được. Mã đang bật mà hết hạn hay hết lượt không còn nằm chung với mã dùng được.
- Bên phải là mặt phiếu của bản đang áp dụng, kèm một câu kết luận, ví dụ "Dùng được ngay nếu giỏ có hàng thuộc phạm vi" hoặc "Khách chưa dùng được: lượt cuối đang bị đơn chưa xong giữ".
- **Khi khách nhập mã**: từng điều kiện có dấu đạt hay không.
  - Thời hạn có thước với vạch Hôm nay.
  - Lượt cả mã có thanh đã dùng · đang giữ · còn lại.
  - Lượt mỗi khách, đơn tối thiểu, phạm vi.
- **Thử tính**: gõ tiền hàng trong phạm vi thì ra số tiền giảm, theo đúng công thức của checkout (phần trăm, trần, đơn tối thiểu).
- **Lịch sử bản**: mỗi bản ghi đã đổi gì so với bản trước, ai tạo, lúc nào, lý do và số lượt dùng.

**Lập bản mới ngay trên trang (D74).** Chỉ chủ cửa hàng thấy nút lập bản.

- Nút "Lập bản mới" mở sẵn giá trị bản đang áp dụng, giữ nguyên ngày của bản đó. Mặt phiếu xem trước theo từng phím gõ, kèm dòng cũ → mới.
- Trước khi lưu, trang cảnh báo các hệ quả có thật:
  - bản mới thay bản đang dùng ngay khi lưu;
  - ngày bắt đầu ở tương lai thì khách không dùng được mã cho tới ngày đó;
  - giới hạn lượt không lớn hơn số đã dùng hoặc đang giữ;
  - lưu sẽ bật lại mã đang tắt;
  - ngày kết thúc đã qua.
- Lý do bắt buộc, được ghi vào nhật ký và hiện trong lịch sử. Giới hạn từng ô giống server.
- Lệnh gửi kèm khóa idempotency. Nếu mất phản hồi, bấm Lưu lại không tạo thêm bản. Nếu phiên khác vừa lập bản trong lúc đang sửa, trang báo rõ số bản.

**Khổ nhỏ và màu (D75).** Hẹp hơn 1180 điểm thì tab xuống hàng riêng. Hẹp hơn 860 điểm thì danh sách và chi tiết dùng chung một chỗ, có nút "← Danh sách mã". Màu thanh lượt dùng đã chạy công cụ kiểm bảng màu (mù màu ΔE 22,7), và luôn đi kèm chữ số.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 (Infrastructure CB1DDF3D) với bản sao `botzone_baseline_test_claude_ux`. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm và đã publish vào `artifacts/admin/win-x64` là DLL 67D92C48.

**Dữ liệu thử, tạo bằng lệnh thật trên bản sao:**

- TETSALE: bản 1 giảm 500.000 ₫; bản 2 giảm 8%, trần 1.000.000 ₫, từ 5.000.000 ₫. Có một đơn đã dùng (checkout báo giảm 960.000 ₫ cho iPhone 14) và một đơn COD đang giữ.
- AIRPODS15: chỉ áp cho AirPods Pro 3, bắt đầu sau 5 ngày.
- FLASH200K: tối đa 1 lượt, lượt đó đang bị đơn COD giữ.
- PHUKIEN50K: nhóm Phụ kiện.
- BLACKFRIDAY: đang bật nhưng đã hết hạn.

**Server: 21/21.**

- Mỗi mã có đủ bản, mới nhất trước, số bản khớp DB.
- Bản cũ vẫn giữ nguyên.
- Người tạo và lý do lấy đúng từ nhật ký. Mã seed không có người tạo thì trả `null`.
- Lượt dùng và lượt giữ khớp cách checkout đếm, ở cả mức mã lẫn từng bản.
- Tên phạm vi đúng cho sản phẩm, nhóm và phiên bản (SKU · tên).
- Số tiền trả dạng chuỗi. Không lộ dữ liệu khách.
- Nhân viên đơn và nhân viên nội dung đọc giống hệt chủ. Nhân viên kho bị 403. Tìm theo mã vẫn chạy.
- Thời gian đọc 55 ms.

**Ghi thật trên trang** (công cụ chụp, chủ cửa hàng, mã NOEL300K):

- Tạo mã mới: bản 1 giảm 300.000 ₫ cho đơn từ 3 triệu, có lý do trong nhật ký.
- Lập bản 2 (350.000 ₫): ngày giữ như bản 1, lịch sử ghi "Mức giảm: 300.000 ₫ → 350.000 ₫" cùng lý do.
- Mất phản hồi (proxy 18573 bỏ câu trả lời):
  - Trang báo "Chưa rõ kết quả…" và giữ nguyên giá trị.
  - Bấm Lưu lại thì có đúng một bản 3, không ghi hai lần.
- Hai phiên:
  - Trong lúc đang sửa, phiên khác lập bản 4 (420.000 ₫).
  - Bấm Lưu thì bản của mình thành bản 5. Dòng trạng thái báo "Trong lúc bạn sửa, phiên khác đã lập bản 4; bản của bạn là bản 5 và đang áp dụng".
  - Cả năm bản đều có trong lịch sử.

**UxChecks `--promotions` (mới, `PromotionChecks.cs`): 96/96, chỉ đọc.**

- Quy tắc:
  - Trạng thái theo đúng thứ tự: tắt, hết hạn, sắp tới, hết lượt (tính cả lượt đang giữ), dùng được.
  - Công thức giảm: 12 triệu ra 960.000 ₫, đúng số checkout báo cho đơn thật; 20 triệu chạm trần 1.000.000 ₫; dưới 5 triệu báo thiếu bao nhiêu.
  - Đọc số, giới hạn từng ô, payload gửi lý do và giữ phạm vi.
- Trang ở 1920×1000 và 1000×720:
  - Số trên tab, tab mặc định, thứ tự danh sách, tab không chồng tiêu đề.
  - TETSALE: mặt phiếu, dòng bản, các điều kiện, lượt dùng, thử tính, lịch sử bản.
  - FLASH200K là Hết lượt, có giải thích lượt đang giữ. AIRPODS15 là Sắp tới.
  - Tra theo tên phạm vi, câu khi không thấy mã, xóa tìm kiếm.
- Trình lập bản:
  - Giá trị mở sẵn, xem trước, cảnh báo, số sai chặn Lưu.
  - Chọn sản phẩm, mọi control nằm trong cột, Hủy trả lại như cũ.
  - Tạo mã trùng tên bị chặn.
- Không gửi lệnh nào. Nhân viên đơn `nv01` chỉ xem.
- **Lỗi giả:** bỏ lượt đang giữ khi xét hết lượt, bỏ trần giảm, bỏ lý do khỏi lệnh gửi. Kết quả: 7 kiểm tra trượt, mỗi lỗi đều bị bắt.

**API bản cũ** (18574, trước D72), chụp bằng công cụ: trang hiện băng "API đang chạy bản cũ…". Mỗi vé ghi "Cần API mới để xem nội dung", và cả hai nút Tạo mã mới, Lập bản mới đều khóa.

**Nhân viên nội dung** (`content@botzone.local`): thấy đủ mặt phiếu, điều kiện và lịch sử bản, nhưng không có nút tạo mã hay lập bản.

**Hồi quy trên DLL 67D92C48:**

- Bộ đầy đủ 334/334.
- `--promotions` 96/96, `--orders-only` 81/81, `--order-queue` 68/68, `--overview-dialogs` 31/31.
- Smoke default 35, redesign 62 đều đạt.
- Trước hai bản sửa cuối (sổ đơn, khóa tạo mã khi API cũ), DLL 9CFF9610 đã chạy đủ các bộ còn lại, đều đạt: `--settings` 57/57, `--reports` 87/87, `--purchases` 58/58, `--trade-ins` 61/61, `--care` 56/56, `--returns` 49/49, `--refunds` 31/31, `--payments` 23/23, `--stock-counts` 36/36, `--products` 73/73, `--lot-selection` 39/39 (chạy riêng), smoke roles 16, inventory 13.
- **Lỗi phát hiện khi hồi quy, đã sửa ([D76](../decisions.md)).** `--orders-only` báo 0/200 dòng của sổ đơn có tổng tiền. Nguyên nhân: cột tổng tiền giữ cố định 116 điểm, chỉ dư khoảng 1 px ở 1920. Ba đơn thử mới có mã hơi rộng hơn đã đẩy tổng tiền khỏi mọi dòng. Nay cột này rộng theo số tiền dài nhất. [Ảnh sau khi sửa](../evidence/screens/02-after-journal-totals.png)

## Ảnh

| | Ảnh |
|---|---|
| Trước: bảng chỉ có mã và giới hạn lượt | [ảnh](../evidence/screens/12-main.png) |
| Sau: trang chính, tab Dùng được, 1920 | [ảnh](../evidence/screens/12-after-main.png) |
| Sau: TETSALE, điều kiện khi khách nhập mã | [ảnh](../evidence/screens/12-after-tetsale.png) |
| Sau: lịch sử bản của NOEL300K | [ảnh](../evidence/screens/12-after-history.png) |
| Sau: lập bản 3 cho TETSALE, có cảnh báo | [ảnh](../evidence/screens/12-after-editor.png) |
| Sau: tạo mã mới | [ảnh](../evidence/screens/12-after-new.png) |
| Sau: mất phản hồi khi lưu | [ảnh](../evidence/screens/12-after-lost-reply.png) |
| Sau: phiên khác vừa lập bản 4 | [ảnh](../evidence/screens/12-after-race.png) |
| Sau: 1366×768 | [ảnh](../evidence/screens/12-after-1366.png) |
| Sau: 1366×768, lịch sử bản | [ảnh](../evidence/screens/12-after-1366-history.png) |
| Sau: cửa sổ 1000×720, danh sách | [ảnh](../evidence/screens/12-after-compact.png) |
| Sau: cửa sổ 1000×720, chi tiết | [ảnh](../evidence/screens/12-after-compact-detail.png) |
| Sau: nhân viên đơn, chỉ xem | [ảnh](../evidence/screens/12-after-staff.png) |
| Sau: nhân viên nội dung, chỉ xem | [ảnh](../evidence/screens/12-after-content.png) |
| Sau: API bản cũ | [ảnh](../evidence/screens/12-after-old-api.png) |

## Khang cần xem

1. Bàn phiếu giảm giá (danh sách vé, điều kiện khi khách nhập mã, thử tính, lịch sử bản) đã rõ và "xịn hơn" bảng cũ chưa?
2. Lý do bắt buộc khi lập bản (D74). Server không bắt buộc; chỉ trang đòi. Giữ, hay cho để trống?
3. Khi phiên khác vừa lập bản trong lúc bạn sửa, trang vẫn lưu bản của bạn lên trên và báo lại, vì mọi bản đều còn trong lịch sử. Giữ cách này, hay muốn trang dừng lại hỏi trước?
4. Với API bản cũ, trang chỉ cho xem mã và giới hạn lượt, khóa cả tạo mã lẫn lập bản. Từ bản này, API 5080 của bạn cần chạy mã nguồn mới thì mới thấy mức giảm và lập bản được.
5. Ngoài phạm vi 12: cột tổng tiền của sổ đơn (02) đã sửa để không mất ở 1920 (D76).

## Kết quả nghiệm thu

Khang, 10/12/2026 ([D77](../decisions.md)): Đạt. Giữ lý do bắt buộc khi lập bản. Khi phiên khác vừa lập bản, giữ cách lưu bản của mình lên trên rồi báo lại. Giữ bản sửa cột tổng tiền của sổ đơn (D76). Không sửa code.
