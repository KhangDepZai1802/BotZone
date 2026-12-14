# ADM-09 · Nhập hàng

- **Spec:** `admin-api/09-purchases.spec.ts`; tầng U: `--flows-goods`.
- Mỗi test nhập cho sản phẩm nháp riêng, nên số tồn so được chính xác.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-09-A-001 | A | O, D, K, C, khách | Gọi `create_purchase`, `approve_purchase`, `receive_goods`; đọc `admin/data/purchases` | Lập: O, K. Duyệt: chỉ O. Nhận: chỉ K (O cũng 403). Đọc: O, K | 09 | ✅ |  |
| ADM-09-A-002 | A | K, O | K lập phiếu hai dòng (phụ kiện 5, thiết bị 3) | Nháp, mã `PO-…`, người lập là K; mỗi dòng có Đặt/Đã nhận/Còn; K không thấy giá nhập, O thấy | 09 | ✅ |  |
| ADM-09-A-003 | A | K | Hai dòng cùng SKU, số lượng 0, SKU ngừng bán, giá âm, giá dạng số, phiếu rỗng, NCC không có | 400 `DUPLICATE_SKU`/`VALIDATION_ERROR`, 409 `SKU_INACTIVE`, 404; không có phiếu nào được ghi | 09 | ✅ |  |
| ADM-09-A-004 | A | K, O | K nhận phiếu nháp; O duyệt; O duyệt lần hai | 409 `PURCHASE_STATE`; `approved`, ghi người và thời điểm duyệt; lần hai 409 | 09 | ✅ |  |
| ADM-09-A-005 | A | K | Nhận 2/5 rồi 3/5 dòng phụ kiện; nhận thêm 1 | Lần 1: `part_received`, lô 2, khả dụng 2, phiếu nhận ghi đúng dòng và lô. Lần 2: khả dụng 5, dòng còn 0. Thêm: 409 `RECEIPT_EXCEEDS_PURCHASE` | 09 | ✅ |  |
| ADM-09-A-006 | A | K | Nhận thiết bị: thiếu serial, serial trùng (khác hoa/thường), IMEI 13 số, serial 3 ký tự, serial cho phụ kiện; rồi 2 serial đúng; serial đã có trong kho; IMEI đúng | Các trường hợp sai bị 400/409 và chưa có phiếu nhận nào; 2 máy vào kho đúng mã; serial đã có bị 409; IMEI đúng nhận được | 09 | ✅ |  |
| ADM-09-A-007 | A | K | Gửi lại lần nhận cùng khóa; rồi khóa mới cùng nội dung | Cùng phiếu nhận, một lô; khóa mới bị 409 vì vượt phần còn | 09 | ✅ |  |
| ADM-09-A-008 | A | K (hai phiên) | Hai phiên cùng nhận 4/5 một lúc | Đúng một phiên được, phiên kia 409 `RECEIPT_EXCEEDS_PURCHASE`; tổng nhận 4 | 09 | ✅ |  |
| ADM-09-A-009 | A | K | Nhận dòng thuộc phiếu khác; một dòng gửi hai lần | 404; 400 `DUPLICATE_RECEIPT_LINE`; không có phiếu nhận | 09 | ✅ |  |
| ADM-09-A-010 | A | K, O | Nhận đủ cả hai dòng một lần; nhận thêm | `received`, hai lô đúng SKU, số lượng, giá nhập; nhận thêm 409 `PURCHASE_STATE` | 09 | ✅ |  |
| ADM-09-A-011 | A | K, O | K lập phiếu; O ngừng bán SKU đó; O duyệt phiếu | Duyệt bị từ chối như khi lập phiếu (409 `SKU_INACTIVE`), phiếu vẫn nháp | 09 | ✅ | BUG-010 |
| ADM-09-U-001 | U | K | Trang Nhập hàng: "Lập phiếu nhập", chọn nhà cung cấp, thêm SKU thử số lượng 3, gửi | Server có phiếu nháp đúng một dòng, 3 cái | `--flows-goods` | ✅ |  |
| ADM-09-U-002 | U | O | Mở phiếu vừa lập, bấm "Duyệt phiếu" | Phiếu `approved`, người duyệt là O | `--flows-goods` | ✅ |  |
| ADM-09-U-003 | U | K | Mở phiếu, "Nhận hàng", nhập 2/3, gửi | Phiếu `part_received`; lô mới 2 cái; dòng còn 1 | `--flows-goods` | ✅ |  |
| ADM-09-U-004 | U | O | Mở phiếu nháp có SKU đã ngừng bán sau khi lập | Thẻ phiếu gắn "Có SKU ngừng bán"; nút Duyệt khóa; dòng lý do nêu SKU và cách xử lý (D141); phiếu vẫn nháp | `--flows-goods` | ✅ | BUG-010 |
