# ADM-15 · Thu cũ và số dư

- **Spec:** `admin-api/15-trade-in.spec.ts`; tầng U: `--flows-aftersales`.
- Máy thu cũ dùng mẫu P13-DEMO (giá trần 4.500.000 ₫ trong bảng giá); mỗi yêu cầu có mã máy riêng. Test so số dư dùng khách riêng.
- Hạn báo giá được dời về quá khứ bằng `fixtures/clock.ts` (`expireTradeInQuoteNow`).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-15-A-001 | A | O, D, K, C, khách | Gọi từng lệnh thu cũ; đọc `admin/data/trade_ins` | Nhận, kiểm, trao trả: K. Báo giá, chốt: O, D. Duyệt giá, xử lý ngoại lệ: O. Vận đơn: D, K. Khách gửi và quyết định. Đọc: O, D, K | 15 | ✅ |  |
| ADM-15-A-002 | A | K, D, khách | Tại quầy: K nhận, kiểm → D báo 4.000.000 ₫ → khách đồng ý → D chốt; chốt lần hai | Báo giá trong trần tự duyệt; K đọc hồ sơ không thấy số tiền; số dư 4.000.000 ₫; chốt lần hai `alreadyFinalized`, số dư không đổi; 3 thông báo | 15 | ✅ |  |
| ADM-15-A-003 | A | D, O, khách | D báo 5.000.000 ₫ (vượt trần); O duyệt với lý do ngắn; O duyệt đúng | Chờ O duyệt, khách quyết 409; lý do dưới 5 ký tự 400; duyệt xong thì khách đồng ý và D chốt | 15 | ✅ |  |
| ADM-15-A-004 | A | D | Yêu cầu chỉ chọn mẫu (không phiên bản); D báo giá | Không có trần; báo giá cần O duyệt | 15 | ✅ |  |
| ADM-15-A-005 | A | D | Báo giá khi chưa kiểm; hạn đã qua; quá 30 ngày; giá 0; thiếu một món | 409; 400; 400; 400; 409 | 15 | ✅ |  |
| ADM-15-A-006 | A | D, O, khách | Báo bản 2; khách quyết bản 1; O duyệt bản 1; chốt theo bản 1 | Đều 409 | 15 | ✅ |  |
| ADM-15-A-007 | A | Khách, D | Báo giá hết hạn, khách quyết; D chốt; báo bản mới | Hồ sơ `contact_pending`, không chốt được; bản mới thì khách đồng ý được | 15 | ✅ |  |
| ADM-15-A-008 | A | Khách, K | Khách từ chối tại quầy; K trao trả; trao trả lần hai | Hồ sơ "đã trả lại", số dư không đổi; lần hai 409 | 15 | ✅ |  |
| ADM-15-A-009 | A | Khách, D, K | Gửi từ xa: K kiểm trước khi kiện đến; kiện đến; kiểm thiếu ảnh; ảnh của hồ sơ khác; ảnh đúng; khách từ chối; trả máy | Kiểm sớm 409; thiếu ảnh 400; ảnh hồ sơ khác 409; trả qua vận đơn chiều đi, không trao tại quầy | 15 | ✅ |  |
| ADM-15-A-010 | A | Khách | Gửi hồ sơ thứ hai cùng mã máy khi hồ sơ đầu còn mở | 409 | 15 | ✅ |  |
| ADM-15-U-001 | U | K | Trang Thu cũ: mở yêu cầu tại quầy, ghi đã nhận máy; mở form kiểm định, chọn tình trạng, pin 88, loại B, gửi | Yêu cầu `received` rồi `inspected`; kết quả kiểm lưu loại B | `--flows-aftersales` | ✅ |  |
| ADM-15-U-002 | U | D | Mở yêu cầu, form báo giá, nhập 4.000.000 ₫ (trần 4.500.000 ₫), gửi | Báo giá v1 tự duyệt (người duyệt là D); trang báo "đã lập báo giá v1 · 4.000.000 ₫" | `--flows-aftersales` | ✅ |  |
| ADM-15-U-003 | U | Khách, D | Khách đồng ý (API); D mở yêu cầu, ghi chú, chốt | Số dư khách 4.000.000 ₫; yêu cầu `completed`; trang báo "đã cấp 4.000.000 ₫ số dư" | `--flows-aftersales` | ✅ |  |
