# 08 · Nhà cung cấp: danh bạ kèm hồ sơ phiếu nhập, sửa thấy đủ mọi ô · ĐÃ NGHIỆM THU

12/12/2026, đợt 3 của lượt rà các module giữ nguyên ([D107](../decisions.md)): 05 và 08. Hồ sơ module: [modules/08.md](../modules/08.md). Bản rà trước khi sửa: [07-kept-review.md](../07-kept-review.md). Các đề xuất Claude tự chọn: [D130–D135](../decisions.md).

Không đổi API, đường đọc, lệnh ghi, quyền, thông báo lỗi hay cơ sở dữ liệu. Chỉ sửa client. Trang đọc thêm danh sách phiếu nhập (đường đọc `purchases` đã có, cùng quyền chủ cửa hàng và nhân viên kho) để biết nhà cung cấp đang có phiếu nào.

## Lỗi

- Cửa sổ "Sửa nhà cung cấp" mở ra chỉ thấy Mã và Tên. Thông tin liên hệ và Đang hoạt động bị khuất bên dưới.
- Trang không nối với Nhập hàng. Không thấy phiếu nhập nào của nhà cung cấp, và khi ngừng một nhà cung cấp thì không biết còn phiếu nào chưa nhận xong. Theo server, nhà cung cấp ngừng biến khỏi ô chọn khi lập phiếu, phiếu nháp của họ không duyệt được, còn phiếu đã duyệt vẫn nhận hàng.
- Bảng chung bốn cột: mã, tên, liên hệ, trạng thái, mỗi nhà cung cấp một dòng. Không biết ai đang giao hàng, phiếu nào còn chờ. Ở 1366 và 1000, ô tìm không hiện chữ gợi ý.

## Sửa

**Bố cục (D130).** Bên trái là danh bạ, bên phải là hồ sơ của nhà cung cấp đang chọn.

- **Danh bạ:** ô tìm (tên, mã, liên hệ; gõ không dấu vẫn tìm được), lọc Đang giao dịch / Đã ngừng / Tất cả. Mỗi thẻ: chữ viết tắt, tên, mã, liên hệ đầu tiên, và một dòng "59 phiếu đang mở · nhận gần nhất 11/12/2026". Nhà cung cấp có việc đang mở đứng trước.
- Cửa sổ dưới 900 điểm thì danh bạ và hồ sơ xếp chồng: Enter mở hồ sơ, Esc hoặc "← Nhà cung cấp" quay về.

**Hồ sơ (D131).**

- **Đầu hồ sơ:** tên, mã, trạng thái, "Nhập từ 01/01/2024". Liên hệ tách thành từng dòng Email / Điện thoại / Web / Ghi chú, kèm nút "Chép liên hệ". Hai nút "Sửa thông tin" và "Lập phiếu nhập".
- **Bốn ô số:**
  - Phiếu nhập: tổng số phiếu.
  - Đang mở: chia ra chờ duyệt, chờ nhận, và đủ hàng nhưng chưa đóng.
  - Nhận trong 12 tháng: số sản phẩm, kèm ngày nhận gần nhất.
  - Ô thứ tư: chủ cửa hàng thấy giá trị đã nhận và giá trị còn chờ nhận, tính theo giá nhập. Nhân viên kho không xem được giá nhập, nên thấy ngày nhận gần nhất.
- **Hàng nhận theo tháng:** 12 cột, tính theo giờ cửa hàng (+7).
- **Phiếu đang mở** (phiếu chờ duyệt đứng đầu) và **Phiếu đã xong gần đây** (8 phiếu mới nhất). Mỗi phiếu ghi mã, sản phẩm chính, trạng thái và tiến độ ("còn 3/5", hoặc "đủ 5/5" khi đã nhận đủ mà chưa đóng). Bấm một phiếu thì mở nó ở trang Nhập hàng.
- Nhà cung cấp đã ngừng thì nút "Lập phiếu nhập" tắt. Khung báo nói phiếu nháp không duyệt được, phiếu đã duyệt vẫn nhận hàng, và muốn lập phiếu mới thì chọn Sửa thông tin, đổi sang Đang giao dịch.

**Sửa thấy đủ mọi ô (D132).** Khung sửa thay chỗ đầu hồ sơ, ngay trên trang, không mở cửa sổ riêng.

- Mã và Tên nằm cạnh nhau. Dưới là ô Thông tin liên hệ nhiều dòng, kèm dòng "Trang hiểu là: Email …". Rồi hai lựa chọn "Đang giao dịch" và "Ngừng giao dịch".
- Ở 1000×720 vẫn thấy đủ cả bốn ô.
- Mã tự viết hoa. Trang kiểm mã 2–40 ký tự và không trùng nhà cung cấp khác (server chỉ báo 409 chung chung), tên 1–200 ký tự, liên hệ tối đa 500. Trùng tên với nhà cung cấp khác thì chỉ nhắc, không chặn.
- **Câu ảnh hưởng, hiện trước khi lưu.** Ngừng nhà cung cấp mô phỏng, ví dụ: "biến khỏi ô chọn khi lập phiếu nhập. 3 phiếu nháp (PO-…, PO-…, PO-…) sẽ không duyệt được cho tới khi giao dịch lại. 53 phiếu đã duyệt (PO-…, PO-…, PO-… và 50 phiếu khác) vẫn nhận hàng bình thường. Phiếu và lô đã nhận không đổi." Giao dịch lại, hoặc đổi tên hay mã, cũng có câu riêng.
- Dòng "Khi lưu: …". Nút lưu ghi đúng việc nó làm: "Thêm nhà cung cấp", "Lưu và ngừng giao dịch", "Lưu và giao dịch lại" hoặc "Lưu thay đổi".
- Như ở 05: đọc lại ngay trước khi gửi `save_supplier`, giữ phần đang soạn khi phiên khác vừa đổi, có khóa chống gửi trùng, và báo "Bấm Lưu lại vẫn an toàn" khi mất phản hồi.

**"Lập phiếu nhập" từ hồ sơ (D133).** Nút mở trang Nhập hàng, mở luôn biểu mẫu tạo phiếu, chọn sẵn nhà cung cấp này. Đây là sửa nhỏ ở trang 09 (đã nghiệm thu): biểu mẫu nhận thêm mã nhà cung cấp để chọn sẵn. Mở từ trang 09 như cũ thì không đổi gì.

## Giữ nguyên

- Đường đọc `suppliers` và `purchases`, lệnh `save_supplier`, quyền (chủ cửa hàng và nhân viên kho).
- Đường từ Nhật ký mở đúng nhà cung cấp.
- Hộp hỏi khi rời trang có thay đổi chưa lưu.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm: DLL B51DBE6C, chính là bản đã publish vào `artifacts/admin/win-x64`. Build lại UxChecks sau khi publish cho ra DLL khác hash, nên bản trong thư mục chạy kiểm được thay bằng đúng tệp đã publish; kiểm `exact-published-assembly` xác nhận hai hash trùng.

**UxChecks `--kept3` (mới, `KeptGroupsChecks.cs`), phần 08, chỉ đọc.** Kiểm tự đọc lại `suppliers` và `purchases` từ API, tự tính, rồi so với hồ sơ của nhà cung cấp có nhiều phiếu nhất:

- Danh sách nhà cung cấp khớp server. Hàm tách liên hệ nhận đúng Email, Điện thoại, Web, Ghi chú. Mã ngắn hơn 2 ký tự bị chặn; mã được viết hoa.
- Trên dữ liệu dựng sẵn: biểu đồ tháng đặt lần nhận lúc nửa đêm đầu tháng vào đúng tháng theo giờ cửa hàng; biểu mẫu phiếu nhập chọn đúng nhà cung cấp được truyền vào, không chỉ người đầu danh sách.
- Ở 1920×1000, 1366×768 và 1000×720:
  - Danh bạ và hồ sơ nằm cạnh nhau ở 1920 và 1366, xếp chồng ở 1000.
  - Tab Đang giao dịch chỉ giữ nhà cung cấp đang giao dịch. Tìm không dấu vẫn ra.
  - Bốn ô số khớp phép tính từ `purchases`: 129 phiếu; 59 đang mở = 3 chờ duyệt, 53 chờ nhận, 3 đủ hàng chưa đóng; số sản phẩm nhận trong 12 tháng. Mười hai cột tháng cộng lại đúng số đó.
  - Danh sách phiếu đang mở đúng 59 phiếu, phiếu chờ duyệt đứng đầu. Danh sách đã xong đúng 8 phiếu.
  - Khung sửa: cả bảy phần (Mã, Tên, Liên hệ, hai lựa chọn, Lưu, Hủy) đều hiện, nằm trong khung, không đè nhau, mang đúng dữ liệu đã lưu.
  - Chọn Ngừng giao dịch: câu ảnh hưởng đếm đúng 3 phiếu nháp và 53 phiếu đã duyệt, nút ghi "Lưu và ngừng giao dịch".
  - Mã trùng (gõ chữ thường) và tên trống báo đúng câu, nút lưu tắt. Gõ mã chữ thường thì dòng "Khi lưu" ghi mã viết hoa.
  - Nhà cung cấp đã ngừng: nút Lập phiếu nhập tắt, khung báo đúng câu. Ở 1000, "← Nhà cung cấp" quay về danh bạ.
  - Thêm nhà cung cấp: con trỏ ở ô Mã, nút ghi "Thêm nhà cung cấp".
  - Không nhãn nào trong hồ sơ và khung sửa bị cắt chữ.
- "Lập phiếu nhập" mở trang Nhập hàng, biểu mẫu chọn sẵn đúng nhà cung cấp. Biểu mẫu đóng bằng Hủy, không gửi gì.
- Nhân viên kho: ô thứ tư là "Lần nhận gần nhất" đúng ngày, không có số tiền nào; nút Lập phiếu nhập bật.
- Quyền của 05 và 08 không đổi. Không gửi lệnh nào.

**Lỗi giả, mỗi lỗi chạy `--kept3` trên giao diện thật rồi khôi phục: 11/11 bị bắt.**

| Lỗi giả | Kiểm bắt được |
|---|---|
| "Đang mở" chỉ đếm phiếu chờ nhận | `vendors-figures-*`, `vendors-open-list-*` |
| Biểu đồ 12 tháng bắt đầu muộn một tháng | `vendors-months-helper` (thêm sau, xem dưới) |
| Tháng tính theo giờ UTC thay vì giờ cửa hàng | `vendors-months-helper` (thêm sau) |
| Ngưỡng xếp chồng 1300 thay 900 | `vendors-layout-*`, `vendors-head-actions-*` |
| Câu ảnh hưởng bỏ phần phiếu nháp | `vendors-stop-impact-*` |
| Nhà cung cấp đã ngừng vẫn bấm được Lập phiếu nhập | `vendors-stopped-file-*` |
| Nhân viên kho thấy giá trị đã nhận | `vendors-warehouse-no-money` |
| Tìm kiếm phải gõ có dấu | `vendors-search-plain-*` |
| Mã không viết hoa | `vendors-code-rule` |
| Danh sách đã xong hiện hết thay vì 8 phiếu | `vendors-done-list-*` |
| Biểu mẫu phiếu nhập bỏ qua nhà cung cấp chọn sẵn | `vendors-purchase-form-preselect-helper` (thêm sau) |

Lượt đầu bỏ lọt ba lỗi giả. Với dữ liệu bản sao, cả ba là tương đương:
- Tháng bắt đầu muộn, và tháng tính theo UTC: phiếu nhận trên bản sao chỉ rơi vào tháng 11 và 12/2026, không phiếu nào nhận trước 7 giờ sáng ngày mùng 1.
- Biểu mẫu bỏ qua nhà cung cấp chọn sẵn: bản sao chỉ có một nhà cung cấp đang giao dịch, nên biểu mẫu vốn đã chọn nó.

Claude thêm kiểm trên dữ liệu dựng sẵn:
- `vendors-months-helper`: một phiếu có lần nhận lúc 00:30 ngày 01/01, lúc 01:00 ngày 01/12 và lúc 23:30 ngày 31/12 năm trước, tính với giờ UTC như trang.
- `vendors-purchase-form-preselect-helper`: biểu mẫu dựng với hai nhà cung cấp, chọn sẵn người thứ hai.

Chạy lại thì cả ba bị bắt. Lỗi giả về UTC lúc đầu vẫn lọt, vì kiểm truyền giờ +7 trong khi trang truyền UTC; sửa kiểm cho truyền UTC thì bị bắt.

**Hồi quy trên DLL cuối B51DBE6C:** xem [biên bản 05](05-categories.md#kiểm-tra).

## Ảnh

| | Ảnh |
|---|---|
| Trước: 1920 · cửa sổ sửa (chỉ thấy Mã và Tên) | [ảnh](../evidence/screens/kept-before/08-list-1920.png) · [ảnh](../evidence/screens/kept-before/08-edit.png) |
| Trước: 1366×768 · 1000×720 · nhân viên kho | [ảnh](../evidence/screens/08-before-1366.png) · [ảnh](../evidence/screens/08-before-1000.png) · [ảnh](../evidence/screens/08-before-warehouse.png) |
| Sau: 1920 · 1366×768 | [ảnh](../evidence/screens/08-after-1920.png) · [ảnh](../evidence/screens/08-after-1366.png) |
| Sau: đang sửa, chọn Ngừng giao dịch | [ảnh](../evidence/screens/08-after-stop.png) |
| Sau: nhà cung cấp đã ngừng | [ảnh](../evidence/screens/08-after-stopped.png) |
| Sau: 1000×720 danh bạ · hồ sơ · khung sửa | [ảnh](../evidence/screens/08-after-1000-list.png) · [ảnh](../evidence/screens/08-after-1000-file.png) · [ảnh](../evidence/screens/08-after-1000-edit.png) |
| Sau: nhân viên kho | [ảnh](../evidence/screens/08-after-warehouse.png) |
| Sau: Lập phiếu nhập, biểu mẫu chọn sẵn nhà cung cấp | [ảnh](../evidence/screens/08-after-purchase.png) |

## Khang cần xem

1. Danh bạ kèm hồ sơ phiếu nhập, khung sửa thấy đủ bốn ô, câu ảnh hưởng khi ngừng giao dịch: đã đủ rõ và "xịn" chưa?

## Kết quả nghiệm thu

12/12/2026, Khang trả lời qua hộp hỏi đáp ([D136](../decisions.md)):

1. Danh bạ kèm hồ sơ phiếu nhập, khung sửa thấy đủ bốn ô, câu ảnh hưởng khi ngừng giao dịch: **đạt**, kèm sửa nhỏ chọn sẵn nhà cung cấp trong biểu mẫu của 09.
