# ADM-16 · BotZone Care

- **Spec:** `admin-api/16-care.spec.ts`; tầng U: `--flows-aftersales`.
- Mỗi test mua sản phẩm nháp riêng kèm Care (phí 200.000 ₫). Care bắt đầu sau bảo hành tiêu chuẩn; `fixtures/clock.ts` (`careStartedDaysAgo`) dời cả kỳ Care để nó bắt đầu từ hôm qua.
- O duyệt đổi máy không cần chỉ đích danh máy; K chọn máy thay khi giao (trang 16).

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-16-A-001 | A | O, D, K, C, khách | Gọi `process_warranty` với từng bước; đọc `admin/data/warranty` | Nhận, đóng: D. Kiểm, sửa, kết luận: K. Duyệt đổi, hoàn, từ chối: O. Đổi máy: O hoặc K. Đọc: O, D, K | 16 | ✅ |  |
| ADM-16-A-002 | A | D, K, khách | D nhận → K kiểm → K sửa → K sửa xong → D đóng | Lô cách ly 1 khi máy ở khu dịch vụ, về 0 khi trả; gói Care đã dùng; 6 sự kiện; khách 5 thông báo | 16 | ✅ |  |
| ADM-16-A-003 | A | Khách, K, D | Khách khai rơi vỡ; hồ sơ khác K kiểm ra vào nước; D đóng | Rơi vỡ: từ chối ngay. Vào nước: từ chối khi kiểm, D đóng được | 16 | ✅ |  |
| ADM-16-A-004 | A | D, K, O | Máy có serial: kết luận không sửa được; K đổi khi O chưa duyệt; O duyệt; K đổi | K đổi sớm 409; chỉ K thấy máy thay; máy cũ cách ly lỗi, máy mới giao khách; D đóng | 16 | ✅ |  |
| ADM-16-A-005 | A | K, O | Phụ kiện theo số lượng: không sửa được → O duyệt → K đổi | Lô 2 → 1, cách ly 1 | 16 | ✅ |  |
| ADM-16-A-006 | A | O | O hoàn tiền khi còn cùng SKU; khi đã hết hàng | Còn hàng 409; hết hàng thì chứng từ 990.000 ₫, hồ sơ `refunded` sau khi hoàn | 16 | ✅ |  |
| ADM-16-A-007 | A | D, K, O, khách | D đóng hồ sơ chưa xử lý; K kiểm/sửa khi chưa nhận máy; O từ chối khi chưa kiểm; khách mở hồ sơ thứ hai | Đều 409 | 16 | ✅ |  |
| ADM-16-A-008 | A | Khách | Gói Care vừa mua (chưa đến hạn) gửi yêu cầu | 409 | 16 | ✅ |  |
| ADM-16-U-001 | U | D | Trang Care: mở hồ sơ mới, ghi chú, tiếp nhận máy | Hồ sơ `received` | `--flows-aftersales` | ✅ |  |
| ADM-16-U-002 | U | K | Chọn "Lỗi phần cứng", ghi kiểm định; chọn "Không sửa được", ghi | Hồ sơ `replace`, chưa duyệt, K thấy 2 máy thay | `--flows-aftersales` | ✅ |  |
| ADM-16-U-003 | U | O | Chọn "Đổi máy cùng phiên bản", ghi chú, ghi | Hồ sơ đã duyệt đổi, chờ kho; trang báo "đã duyệt đổi máy" | `--flows-aftersales` | ✅ |  |
| ADM-16-U-004 | U | K | Chọn máy thay trong danh sách, ghi chú, xuất máy | Hồ sơ `replaced`; máy cũ cách ly lỗi, máy mới giao khách | `--flows-aftersales` | ✅ |  |
| ADM-16-U-005 | U | D | Mở hồ sơ, ghi chú, đóng | Hồ sơ `closed` | `--flows-aftersales` | ✅ |  |
