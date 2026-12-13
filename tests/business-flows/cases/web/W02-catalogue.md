# W02 · Danh mục sản phẩm (`/vi/products`, `/en/products`)

- **Vai trò:** khách (chưa đăng nhập cũng dùng được).
- **Spec:** `web/w02-catalogue.spec.ts`.
- **Dữ liệu so sánh:** `GET /api/catalogue?locale=vi`, đọc ngay lúc test chạy. Test không ghi cứng số sản phẩm.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-CAT-001 | Khách | Mở `/vi/products` ở 1365 px và 390 px | Dòng "Hiển thị 1–12 trong N" (mobile: 1–6). N = số sản phẩm từ API. Đúng số thẻ, đúng số trang, không tràn ngang | w02 | ✅ |  |
| WEB-CAT-002 | Khách | Bấm chip nhóm "iphone", sau đó bấm "Tất cả" | URL có `category=iphone`, số kết quả bằng số sản phẩm IPHONE từ API, mọi thẻ thuộc nhóm đó. "Tất cả" trả lại đủ N | w02 | ✅ |  |
| WEB-CAT-003 | Khách | Gõ "AirPods", sau đó gõ một từ không tồn tại, rồi bấm "Xóa bộ lọc" | Kết quả chỉ gồm sản phẩm khớp tên. Từ không tồn tại hiện "Chưa có sản phẩm phù hợp". Xóa bộ lọc trả lại đủ N và ô tìm rỗng | w02 | ✅ |  |
| WEB-CAT-004 | Khách | Sắp xếp "Giá tăng dần", sau đó "Giá giảm dần" | Giá phiên bản đầu của các thẻ tăng hoặc giảm đơn điệu. URL có `sort=` tương ứng | w02 | ✅ |  |
| WEB-CAT-005 | Khách | Chọn lọc "Còn hàng" | Số kết quả bằng số sản phẩm có ít nhất 1 phiên bản còn hàng. Sản phẩm hết hàng không hiện | w02 | ✅ |  |
| WEB-CAT-006 | Khách | Bấm "Trang sau", bấm Back của trình duyệt, rồi mở `?page=999` | Trang 2 hiện "13–24". Back về trang 1. Trang vượt giới hạn tự về trang cuối và URL được sửa | w02 | ✅ |  |
| WEB-CAT-007 | Khách | Bấm "Thêm vào giỏ hàng" trên thẻ AirPods (ap2), ở 1365 px và 390 px | Hiện popup "Đã thêm vào túi" có tên sản phẩm. `botzone.cart` có đúng phiên bản với số lượng 1 | w02 | ✅ |  |
| WEB-CAT-008 | Khách | Tìm một sản phẩm đã hết hàng | Thẻ ghi "Hết hàng", nút thêm vào giỏ bị khóa | w02 | ✅ |  |
| WEB-CAT-009 | Khách | Lọc iphone và sắp giá tăng, mở chi tiết một sản phẩm, rồi bấm "Tiếp tục khám phá" | Quay lại danh mục, vẫn giữ `category` và `sort` | w02 | ✅ |  |
