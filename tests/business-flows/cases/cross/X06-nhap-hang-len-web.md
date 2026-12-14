# X06 · Nhập hàng → lô → có hàng trên web (O → C → O → K → O → K → khách → D → K)

- **Spec:** `cross/x06-purchase-to-web.spec.ts` (chạy tuần tự; mỗi bước kiểm cả API quản trị lẫn trang web của khách).
- Sản phẩm của luồng chỉ mở bản tiếng Anh, nên trang web kiểm là `/en/products/…` (lý do ở `fixtures/goods.ts`).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X06-001 | A + web | O, C | O tạo mẫu và phiên bản 1.290.000 ₫, C xuất bản bản EN, O mở bán | Web có sản phẩm, "Out of stock · No pre-orders", nút thêm vào giỏ khóa | x06 | ✅ |  |
| X06-002 | A + web | K, O | K lập phiếu 4 cái, O duyệt | Phiếu `approved`; web vẫn hết hàng | x06 | ✅ |  |
| X06-003 | A + web | K, O, khách | K nhận 3/4 | Lô 3 cái, giá nhập đúng; web "In stock · 3 available"; khách bấm thêm vào giỏ, giỏ có SKU | x06 | ✅ |  |
| X06-004 | A + web | Khách | Đặt 4 (quá số có); đặt 2 | Đặt 4 bị 409; đặt 2 thì web còn 1 | x06 | ✅ |  |
| X06-005 | A | D, K | D duyệt, K bàn giao | Hóa đơn phát hành; lô còn 1, không giữ; báo cáo tồn của K đúng lô đó, 1 khả dụng | x06 | ✅ |  |
| X06-006 | A + web | K | K nhận nốt 1 | Phiếu `received`, hai phiếu nhận, lô thứ hai; web còn 2 | x06 | ✅ |  |
