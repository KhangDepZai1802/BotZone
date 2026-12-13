# W04 · So sánh (`/vi/compare`, thanh so sánh)

- **Spec:** `web/w03-w05-product-compare-wishlist.spec.ts`.
- **Quy tắc:**
  - Tối đa 3 sản phẩm, cùng một nhóm.
  - Danh sách lưu ở `botzone.compare`.

| ID | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- |
| WEB-CMP-001 | Khách | Bấm "So sánh" trên 2 Mac, bấm "Mở bảng so sánh" (1365 px và 390 px) | Thanh so sánh báo "Đã thêm …", hiện 2/3. Bảng có đúng 2 cột sản phẩm. Không tràn ngang | w04 | ✅ |  |
| WEB-CMP-002 | Khách | Chọn 3 iPhone rồi chọn chiếc thứ 4; bỏ một chiếc rồi chọn một Mac | Lần chọn thứ 4: "Đã đủ 3 sản phẩm…", không được thêm. Chọn Mac: "Hãy chọn sản phẩm cùng nhóm…". Còn lại 2 iPhone | w04 | ✅ |  |
| WEB-CMP-003 | Khách | Bật "Chỉ xem khác biệt", bỏ 1 sản phẩm, bấm "Xóa tất cả" | Số "{n} thông số khác nhau" = số dòng khác. Khi bật chỉ còn dòng khác. Còn 1 sản phẩm: "Thêm một sản phẩm nữa…", công tắc bị khóa. Xóa tất cả về trạng thái trống | w04 | ✅ |  |
| WEB-CMP-004 | Khách | localStorage có mã sản phẩm đã ngừng bán ở giữa; tải lại; danh sách trộn nhóm | Bỏ mã không còn, giữ thứ tự, giữ qua tải lại. Danh sách trộn nhóm chỉ giữ nhóm của sản phẩm đầu tiên | w04 | ✅ |  |
