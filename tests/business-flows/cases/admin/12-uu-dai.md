# ADM-12 · Ưu đãi

- **Spec:** `admin-api/12-promotions.spec.ts`; tầng U: `--flows-aftersales`.
- Mỗi test tạo mã riêng (`E2E…`) và bán sản phẩm nháp riêng (`fixtures/aftersales.ts` → `sellable`), nên số lượt dùng và số tiền giảm so được chính xác.
- Tiền trong báo giá: "Trước giảm" (`subtotalVnd`) đã gồm phí giao 30.000 ₫ khi đơn dưới 2.000.000 ₫.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-12-A-001 | A | O, D, K, C, khách | Gọi `create_promotion`; đọc `admin/data/promotions` | Tạo: chỉ O. Đọc: O, D, C; K và khách 403 | 12 | ✅ |  |
| ADM-12-A-002 | A | O, D, C | O tạo mã gõ chữ thường, có khoảng trắng, tên chương trình có khoảng trắng hai đầu, đích một sản phẩm, 5 lượt, 1 lượt mỗi khách | Tên lưu đã cắt khoảng trắng; đích đọc ra có `excluded: false`; Mã lưu chữ hoa; phiên bản 1 đủ giá trị, tối thiểu, phạm vi, lý do; D và C đọc cùng nội dung | 12 | ✅ |  |
| ADM-12-A-003 | A | O | Mã 1 ký tự, % trên 100, giá trị 0, kết thúc trước bắt đầu, phạm vi không nhất quán, đích hai loại, tên 121 ký tự, chỉ có mục loại trừ mà không chọn mọi sản phẩm, một mục vừa áp dụng vừa loại trừ | 400 `VALIDATION_ERROR`; không có mã nào được ghi | 12 | ✅ |  |
| ADM-12-A-004 | A | Khách | Mã giảm 100.000 ₫, tối thiểu 1.500.000 ₫: giỏ 1 món, giỏ 2 món; mã 10% trần 150.000 ₫: giỏ 2 món, giỏ 1 món | 1 món: 409 `PROMO_INVALID`. 2 món: 1.980.000 ₫ − 100.000 ₫ + giao 30.000 ₫ = 1.910.000 ₫. Mã %: 150.000 ₫ (chặn trần), 99.000 ₫ | 12 | ✅ |  |
| ADM-12-A-005 | A | Khách | Mã 20% cho sản phẩm A: giỏ chỉ có B; giỏ A + B | Giỏ B: 409 `PROMO_INVALID`. Giỏ A + B: chỉ dòng A giảm 198.000 ₫ | 12 | ✅ |  |
| ADM-12-A-006 | A | Khách | Dùng mã đang tắt, mã chưa tới ngày, mã đã qua ngày | Cả ba 409, giá không giảm | 12 | ✅ |  |
| ADM-12-A-007 | A | O, khách | Khách đặt đơn với bản 1 (50.000 ₫); O lập bản 2 cùng mã (80.000 ₫) | Danh sách có hai phiên bản, mới ở trên; giá mới theo bản 2; đơn đã đặt giữ 50.000 ₫ | 12 | ✅ |  |
| ADM-12-A-008 | A | Khách, D | Mã 1 lượt: khách đặt đơn; hủy; đặt lại; D xác nhận | Đơn chờ giữ lượt (`held_count` 1); hủy trả lượt; xác nhận thì `used_count` 1 | 12 | ✅ |  |
| ADM-12-A-009 | A | Hai khách | Mã 1 lượt mỗi khách: khách 1 dùng hai lần; khách 2 dùng | Lần hai của khách 1 bị 409; khách 2 dùng được | 12 | ✅ |  |
| ADM-12-A-010 | A | Hai khách | Hai khách đặt cùng lúc với mã còn 1 lượt | Một đơn 200, đơn kia 409 `PROMO_LIMIT`; lượt không vượt giới hạn | 12 | ✅ |  |
| ADM-12-A-011 | A | Khách | Đặt đơn với mã chữ thường có khoảng trắng | Mã được áp dụng như chữ hoa | 12 | ✅ |  |
| ADM-12-A-012 | A | O, D, C | O tạo mã có tên; lập bản 2 không gửi tên; lập bản 3 gửi tên mới | O, D, C đọc được tên. Bản 2 giữ tên cũ, bản 3 đổi tên; số bản 2 rồi 3 | 12 | ✅ |  |
| ADM-12-A-013 | A | O, khách | O tạo dòng sản phẩm riêng và một sản phẩm trong dòng đó; mã 10% áp cho dòng: giỏ chỉ có sản phẩm dòng khác; giỏ hai sản phẩm | Đích đọc ra `kind: category` với tên dòng. Giỏ dòng khác: 409 `PROMO_INVALID`. Giỏ hai sản phẩm: chỉ dòng trong phạm vi giảm 99.000 ₫ | 12 | ✅ |  |
| ADM-12-A-014 | A | D, khách | Mã 20% mọi sản phẩm, trừ mẫu B: giỏ chỉ có B; giỏ A + B | Đọc ra `all_products: true`, một đích `excluded: true`. Giỏ B: 409 `PROMO_INVALID`. Giỏ A + B: chỉ A giảm 198.000 ₫ | 12 | ✅ |  |
| ADM-12-A-015 | A | O, khách | Mã 50.000 ₫ cho mẫu A và mẫu B, trừ phiên bản bán của B (gửi mục loại trừ trước) | Danh sách đọc trả mục áp dụng trước, loại trừ sau. Giỏ A giảm 50.000 ₫; giỏ chỉ có phiên bản bị trừ: 409 | 12 | ✅ |  |
| ADM-12-U-001 | U | O | Trang Ưu đãi: "Tạo mã mới", mã, tên chương trình, giảm 50.000 ₫, 1 lượt, 1 lượt mỗi khách, phạm vi "Chỉ một số dòng, mẫu hoặc phiên bản", thêm một mẫu sản phẩm vào "Được giảm", lý do, "Tạo mã" | Trang báo "Đã tạo mã …"; server có tên và bản 1 đúng giá trị, giới hạn, phạm vi (mục áp dụng, không loại trừ); khách tính giá sản phẩm đó với mã (chữ thường) được giảm 50.000 ₫ | `--flows-aftersales` | ✅ |  |
