# W16 · Khung chung (header, footer, chính sách, 404, ngôn ngữ, tiền tệ, responsive)

- **Spec:** `web/w16-shell.spec.ts`.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-SHL-001 | Khách | Từ chân trang mở Giao hàng, Trả hàng & hoàn tiền, Quyền riêng tư | Đúng URL, đúng tiêu đề, có nội dung. Trang giao hàng ghi phí 30.000 và miễn phí từ 2.000.000 | w16 | ✅ |  |
| WEB-SHL-002 | Khách | Mở `/vi/khong-co-trang-nay`, `/` và `/fr/products` | Trang không có: "Không tìm thấy trang" và "Về trang chủ" dẫn về `/vi`. `/` chuyển tới `/vi`. Ngôn ngữ không hỗ trợ trả 404 | w16 | ✅ |  |
| WEB-SHL-003 | Khách | Ở `/vi/products?category=mac&sort=price-asc` bấm "EN" | Sang `/en/products?category=mac&sort=price-asc`, chữ tiếng Anh, `lang=en` | w16 | ✅ |  |
| WEB-SHL-004 | Khách | Chọn USD trên trang sản phẩm, tải lại | Giá = VND chia tỷ giá, làm tròn tới cent. Có ghi chú "Giá USD tham khảo…". Giữ USD sau khi tải lại | w16 | ✅ |  |
| WEB-SHL-005 | Khách (390 px) | Mở menu, bấm "So sánh" | `aria-expanded` đổi, đi tới `/vi/compare`, menu tự đóng | w16 | ✅ |  |
| WEB-SHL-006 | Khách (bàn phím) | Nhấn Tab đầu tiên, rồi Enter | Tiêu điểm vào "Đến nội dung chính", nhảy tới `#main-content` | w16 | ✅ |  |
| WEB-SHL-007 | Khách | Giỏ có 2 + 1 sản phẩm | Biểu tượng giỏ hiện 3 | w16 | ✅ |  |
| WEB-SHL-008 | Khách | 12 trang chính ở 360, 390, 768 và 1365 px | Không trang nào tràn ngang | w16 | ✅ |  |
