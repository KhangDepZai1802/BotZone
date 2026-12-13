# ADM-03 · Hóa đơn (tra cứu, chi tiết, xuất tệp)

- **Spec:** `admin-api/03-invoices.spec.ts`; tầng U: `--flows-sales`.

| ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ADM-03-A-001 | A | O, D, K, C, khách A, khách B | Tra cứu, đọc chi tiết, xuất tệp | O, D được; K, C 403. Khách chỉ đọc hóa đơn của mình; hóa đơn người khác trả 403 hoặc 404 | 03 | ✅ | [''] |
| ADM-03-A-002 | A | D | Tra hóa đơn mới theo số; thu COD | Tìm được; tổng bằng tổng đơn; "chưa thu" rồi "đã thu" | 03 | ✅ | [''] |
| ADM-03-A-003 | A | D, K | Đọc chi tiết hóa đơn của đơn có máy serial (AP3) | Từng dòng khớp đơn; serial đúng máy đã xuất | 03 | ✅ | [''] |
| ADM-03-A-004 | A | D, K | Tạo hóa đơn nháp rồi bàn giao | Nháp không có số, không lẫn vào sổ đã phát hành; bàn giao phát hành chính bản nháp đó | 03 | ✅ | [''] |
| ADM-03-A-005 | A | D, nhân viên khác | Xuất chi tiết ra XLSX và PDF, người khác tải tệp | Tệp đúng định dạng; người khác 404 | 03 | ✅ | [''] |
| ADM-03-A-006 | A | D | Xuất danh sách theo bộ lọc | Số dòng và tổng khớp tra cứu | 03 | ✅ | [''] |
| ADM-03-A-007 | A | D | Gửi điều kiện tra cứu sai | 400 | 03 | ✅ | [''] |
| ADM-03-U-001 | U | D | Trang Hóa đơn: tra theo số hóa đơn vừa phát hành | Đúng một hóa đơn, đã thu, tổng 630.000 ₫, đúng đơn; phiếu hóa đơn mở bên cạnh | `--flows-sales` | ✅ | [''] |
