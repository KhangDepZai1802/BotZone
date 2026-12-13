# W05 · Yêu thích (`/vi/wishlist`)

- **Spec:** `web/w03-w05-product-compare-wishlist.spec.ts`.
- **Lưu trữ:**
  - Khách vãng lai: localStorage `botzone.wishlist`.
  - Đã đăng nhập: gộp với server và lưu bằng `sync_wishlist`.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-WSH-001 | Khách vãng lai | Bấm tim trên AirPods, mở trang yêu thích, bỏ tim (1365 px và 390 px) | Tim được đánh dấu, trang yêu thích có sản phẩm. Bỏ tim thì hiện "Chưa có sản phẩm yêu thích", không có nút "Xóa bộ lọc", link "Khám phá sản phẩm" dẫn về danh mục | w05 | ✅ | BUG-003 |
| WEB-WSH-002 | Khách | Server có A, máy có B, đăng nhập | Trang yêu thích có A và B; server lưu A và B | w05 | ✅ |  |
| WEB-WSH-003 | Khách | Bấm tim trên trang sản phẩm; đăng nhập máy 2; bỏ tim ở máy 2 | Server lưu ngay; máy 2 thấy sản phẩm; bỏ tim ở máy 2 thì server trống | w05 | ✅ |  |
| WEB-WSH-004 | Khách | Có yêu thích, mở `/vi/wishlist?q=` không khớp, bấm "Xóa bộ lọc" | Hiện "Chưa có sản phẩm phù hợp". Xóa bộ lọc thì sản phẩm hiện lại | w05 | ✅ | BUG-003 |
