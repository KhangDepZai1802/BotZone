# Rà các module giữ nguyên: 03, 05, 08, 11, 19 và viền tiêu điểm

Ngày 11/12/2026, theo [D106](decisions.md). Bản Release 1826561E (bản đã publish), API thử 18572 trên bản sao `botzone_baseline_test_claude_ux`, cửa sổ 1920×1080 và 1366×768 ở 125 %. Chụp bằng chủ cửa hàng, nhân viên đơn (nv01), nhân viên kho và nhân viên nội dung. [Ảnh trước](evidence/screens/kept-before/)

Hồ sơ module 03, 05, 08, 11, 19 là của lượt audit 01/12. Từ đó tới nay chưa trang nào trong năm trang này được làm lại. Cả năm vẫn là bảng chung (ModuleView) hoặc hộp thoại cũ, trong khi 18 module còn lại đã có bố cục riêng.

## Lỗi chung

**Viền tiêu điểm ở "Tổng quan".** Khi trang được mở bằng lệnh (nút trong trang khác, Nhật ký, ô chuyển trang Ctrl+K), nút vừa bấm nằm trong trang cũ. Trang cũ bị gỡ khỏi khung, Windows chuyển tiêu điểm về điều khiển đầu tiên của cửa sổ, tức "Tổng quan" ở thanh bên. Đo bằng công cụ chụp: sau khi mở 03, 11 và 19 bằng lệnh, tiêu điểm đều ở `navModule_overview`. Có bàn phím đi kèm thì viền hiện ra, như trong ảnh đã nghiệm thu của 20 và 22. [Ảnh](evidence/screens/kept-before/19-owner-focus-ring.png)

**Dòng phân trang lệch.** "Trang 1 · 1–10 / 10 kết quả" đứng cao hơn hai nút Trước/Tiếp. Gặp ở 05, 08, 11, và ở 03 ("1–20 / 125 · Trang 1").

## 03 Hóa đơn

- Chi tiết mở thành hộp thoại. Phần chữ của hóa đơn chiếm hết chỗ, bảng mặt hàng bị đẩy xuống: thấy tiêu đề cột nhưng không thấy dòng hàng nào. Khoản thu, chứng từ giảm và khoản hoàn là các ô nhập chỉ đọc. [Ảnh](evidence/screens/kept-before/03-detail.png)
- Với nhân viên đơn, tiêu đề phụ ghi "Dữ liệu của tôi". Thật ra danh sách là của cả cửa hàng: nv01 thấy 125 hóa đơn, tổng 660.342.850 ₫, đúng bằng của chủ. Quyền đọc rộng này đã được giữ có chủ ý (roadmap dòng 8), nên câu chữ sai, không phải quyền sai. [Ảnh](evidence/screens/kept-before/03-list-nv01.png)
- Bộ lọc là cây điều kiện AND/OR. Muốn xem "tuần này" phải dựng một điều kiện. [Ảnh](evidence/screens/kept-before/03-filter.png)

## 05 Nhóm sản phẩm

- Bảng chung ba cột. Trang không cho biết nhóm có bao nhiêu sản phẩm, cũng không nói ngừng nhóm thì sao. Theo server: nhóm ngừng biến khỏi danh mục trên web và khỏi ô chọn nhóm khi soạn sản phẩm.
- Tên tiếng Việt của sáu nhóm trùng đường dẫn, viết thường ("vision", "airpods", "watch"). Đây là dữ liệu, không phải lỗi giao diện. Trang nên làm lộ chỗ chưa đặt tên này ra. [Ảnh](evidence/screens/kept-before/05-list-1920.png)

## 08 Nhà cung cấp

- Cửa sổ "Sửa nhà cung cấp" mở ra chỉ thấy Mã và Tên. Hai ô còn lại, Thông tin liên hệ và Đang hoạt động, bị khuất bên dưới. [Ảnh](evidence/screens/kept-before/08-edit.png)
- Trang không nối với Nhập hàng: không thấy phiếu nhập nào của nhà cung cấp, không biết còn phiếu chưa nhận xong khi ngừng nhà cung cấp. Theo server, nhà cung cấp ngừng biến khỏi ô chọn khi lập phiếu nhập.

## 11 Khách hàng / điểm

- **Ngày bị đảo.** Trong hồ sơ khách, tab Đơn hàng và Lịch sử định dạng ngày hai lần. Lần đầu bảng chung đổi `2026-12-10T05:28Z` thành "10/12/2026 12:28". Sau đó form đọc lại chuỗi này theo kiểu Mỹ của Windows (en-US) thành ngày 12/10, nên đơn đặt hôm qua hiện "12/10/2026 12:28". Ngày từ 13 trở đi không đọc được theo kiểu Mỹ, nên vẫn đúng ("13/11/2026"). Vì vậy cùng một bảng có ngày đúng lẫn ngày sai. Server trả đúng ISO. [Ảnh](evidence/screens/kept-before/11-orders.png)
- "Tham chiếu đơn" ở Lịch sử là GUID thô. Mã đơn trong tab Đơn hàng bị cắt. Hồ sơ là các ô nhập chỉ đọc. [Ảnh](evidence/screens/kept-before/11-history.png)
- Đường đọc danh sách đã có số dư mua hàng, điểm, hạng và tổng chi của từng khách, nhưng bảng không hiện các cột này. Email bị cắt. [Ảnh](evidence/screens/kept-before/11-list-1920.png)

## 19 Nội dung trang chủ

- Tiêu đề trang là "Landing trang chủ". Chỉ soạn được một ngôn ngữ mỗi lần, đổi bằng ô chọn. Nửa dưới khung soạn để trống. [Ảnh](evidence/screens/kept-before/19-content-1920.png)
- Không thấy khối sẽ trông ra sao. Cũng không biết bản nháp (r62) khác bản khách đang xem (phiên bản 6) ở đâu. Đường đọc công khai `/api/landing` đã trả bản đang hiện, nên client có thể so mà không cần đổi API.
- "Lịch sử" nằm trong tab của từng khối, nhưng "Khôi phục phiên bản" thay cả trang. [Ảnh](evidence/screens/kept-before/19-history.png)
- Với chủ cửa hàng (chỉ xem), nút Xuất bản có viền đậm, trông như bấm được. [Ảnh](evidence/screens/kept-before/19-owner-1366.png)

## Đề xuất

Cả năm trang đều cần bố cục riêng, không chỉ sửa lỗi. Lỗi ngày đảo (11), câu "Dữ liệu của tôi" (03) và form bị khuất (08) là lỗi thật, sửa trong mọi phương án. Thứ tự đề xuất theo mức dùng hằng ngày và mức sai: lỗi chung, 11, 03, rồi 19, cuối cùng 05 và 08. Hướng bố cục từng trang và câu hỏi cho Khang ở [D107](decisions.md).

## Tiến độ

- Đợt 1, viền tiêu điểm, dòng phân trang, 11 và 03: Khang đã nghiệm thu ([D115](decisions.md)). [Biên bản 11](acceptance/11-customers.md) · [Biên bản 03](acceptance/03-invoices.md)
- Đợt 2, 19: Khang đã nghiệm thu ([D124](decisions.md)), cho mở rộng đường đọc để xem phiên bản cũ, đã làm ([D116–D125](decisions.md)). [Biên bản 19](acceptance/19-landing.md)
- Đợt 3, 05 và 08: Khang đã nghiệm thu ([D136](decisions.md)), cùng phần xem phiên bản cũ của 19 (D125). Các đề xuất: [D126–D135](decisions.md). Lượt rà xong. [Biên bản 05](acceptance/05-categories.md) · [Biên bản 08](acceptance/08-suppliers.md)
