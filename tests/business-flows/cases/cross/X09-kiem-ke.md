# X09 · Kiểm kê → O duyệt → tồn đổi (K → O → web, báo cáo, nhật ký)

- **Spec:** `cross/x09-stock-count.spec.ts` (chạy tuần tự). Sản phẩm của luồng chỉ mở bản tiếng Anh.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| X09-001 | A + web | K, O | Lô 5 hộp; K đếm được 4, gửi đề nghị −1 | O thấy phiếu chờ đúng SKU, lý do; lô, web, báo cáo tồn vẫn 5 | x09 | ✅ |  |
| X09-002 | A + web | O | O duyệt | Lô 4, web "In stock · 4 available", báo cáo 4; nhật ký có đề nghị của K và quyết định của O | x09 | ✅ |  |
| X09-003 | A | K, O | K đề nghị −1 nữa, O từ chối | Tồn và web giữ 4; K đọc được lý do từ chối | x09 | ✅ |  |
| X09-004 | A + web | K, O | Lô 2 máy; K báo thiếu một serial, O duyệt chọn đúng máy đó | Máy sang cách ly; web còn 1; báo cáo 1 khả dụng, 1 chờ kiểm tra | x09 | ✅ |  |
| X09-005 | A + web | K, O | K tìm thấy máy, đề nghị +1, O khôi phục đúng máy | Web và báo cáo về 2; không còn máy cách ly | x09 | ✅ |  |
