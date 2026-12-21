# W06 · Giỏ hàng (`/vi/cart`)

- **Vai trò:** khách vãng lai và khách đã đăng nhập.
- **Spec:** `web/w06-cart.spec.ts`.
- **Quy tắc kiểm:** giá và tồn lấy từ `GET /api/catalogue`. Báo giá lấy từ `POST /api/quote` của chính khách đó. Phí giao 30.000 ₫, miễn phí từ 2.000.000 ₫ (cài đặt `commerce` trên golden).

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-CART-001 | Khách | Mở giỏ trống ở 1365 px và 390 px, bấm "Khám phá sản phẩm" | Hiện "Giỏ hàng đang trống", link dẫn về danh mục | w06 | ✅ |  |
| WEB-CART-002 | Khách | Bấm tăng 2 lần, sau đó giảm 1 lần | Nút giảm bị khóa khi số lượng là 1. Giá dòng = đơn giá × 3. Tạm tính khớp. localStorage lưu số lượng 2 | w06 | ✅ |  |
| WEB-CART-003 | Khách | Tick "BotZone Care" trên một dòng có phí Care | Giá dòng = (đơn giá + phí Care) × số lượng, dòng giỏ lưu `care: true` | w06 | ✅ |  |
| WEB-CART-004 | Khách | Bấm "Xóa sản phẩm" | Giỏ trở về trạng thái trống | w06 | ✅ |  |
| WEB-CART-005 | Khách | Mở giỏ có số lượng bằng tồn, rồi giỏ có số lượng bằng tồn + 1 | Số lượng bằng tồn: nút tăng bị khóa. Vượt tồn: hiện cảnh báo "Số lượng vượt tồn kho…" | w06 | ✅ |  |
| WEB-CART-006 | Khách vãng lai | Bấm "Tiến hành thanh toán" | Chuyển tới `/vi/login?next=/vi/checkout` | w06 | ✅ |  |
| WEB-CART-007 | Khách | Giỏ đã lưu có A×2; giỏ khách vãng lai có A×1 và B×1; đăng nhập | Giỏ trên server gồm A×2 (lấy số lớn hơn, không cộng dồn) và B×1 | w06 | ✅ |  |
| WEB-CART-008 | Khách đã đăng nhập | Mở giỏ dưới ngưỡng miễn phí giao, rồi giỏ trên ngưỡng | Panel báo "Đã tính giá…". Trước giảm, phí giao và tổng đơn khớp `/api/quote`. Phí giao 30.000 ₫ khi dưới 2 triệu, 0 ₫ khi từ 2 triệu | w06 | ✅ |  |
| WEB-CART-009 | Khách đã đăng nhập | Hai ưu đãi E2E: giảm 100.000 ₫ cho mọi sản phẩm, và một ưu đãi chỉ cho sản phẩm khác; chọn ưu đãi 100.000 ₫, rồi "Không dùng ưu đãi" (D150) | Không có ô nhập mã. Ưu đãi ngoài phạm vi không chọn được, ghi "Không áp dụng cho sản phẩm trong giỏ". Chọn ưu đãi: dòng "Ưu đãi" giảm 100.000 ₫, sản phẩm ghi "Được giảm". Không dùng: mất dòng ưu đãi. Báo giá trả `offers` với lý do `scope` | w06 | ✅ |  |
| WEB-CART-010 | Khách đã đăng nhập | Thêm vào giỏ bằng nút trên thẻ sản phẩm, rồi đăng nhập trên trình duyệt khác | Server lưu giỏ qua `save_cart`; trình duyệt thứ hai thấy cùng sản phẩm | w06 | ✅ |  |
| WEB-CART-011 | Khách vãng lai (cả mobile) | Gõ số lượng: 4; "-3x"; quá tồn; để trống; 0; phím mũi tên xuống (D158) | Tổng tiền đổi ngay khi gõ. Chỉ nhận chữ số. Quá tồn: lấy mức tối đa, ghi "Chỉ còn … sản phẩm". Trống hoặc 0: giữ số cũ | w06 | ✅ |  |
| WEB-CART-012 | Khách đã đăng nhập | Sản phẩm có khuyến mãi theo sản phẩm −20% (D156) | Trang sản phẩm và giỏ hiện giá đã giảm cạnh giá gốc; tóm tắt có dòng tên chương trình | w06 | ✅ |  |
