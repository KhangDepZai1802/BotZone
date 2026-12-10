# Rà soát phần Codex đã làm · 04/12/2026

Đối chiếu Giai đoạn 1 đến nay với [gói skill](../../BotZone_Admin_UX_Skill_Pack/.agents/skills/botzone-admin-ux-audit/SKILL.md) và yêu cầu của Khang. Claude tiếp nhận từ ngày này.

**Kết luận.** Phần sửa lỗi của Codex đúng và được giữ. Phần giao diện và luồng thao tác của 01 và 07 chưa đạt ý Khang, nên đã làm lại ở vòng 2.

## Đúng, giữ nguyên

| Việc | Kiểm lại |
|---|---|
| 07 chọn đúng lô khi hai lô trùng SKU | Sai 2/20 xuống 0/20, vẫn đạt sau vòng 2 (`--lot-selection` 41/41) |
| 01 nhân viên đơn không còn lỗi 403 khi mở Tổng quan | Đạt (`--order-queue` 68/68) |
| Thấy cả đơn cũ ngoài 200 đơn gần nhất trong hàng đợi | Đạt, số trên ô khớp số dòng |
| Quyền bốn vai trò giữ nguyên | Thử lại qua API, không đổi |
| Audit đủ 23 module trước khi sửa, dừng chờ duyệt từng đợt | Đúng quy trình |

## Chưa đạt

| # | Vấn đề | Bằng chứng | Xử lý ở vòng 2 |
|---|---|---|---|
| 1 | 01 và 07 chỉ được vá lỗi. Bố cục, luồng thao tác và biểu đồ gần như không đổi, trong khi Khang đặt chúng ở ưu tiên 1–4 và 6 | [01 trước](evidence/screens/01b-owner-before.png) · [07 trước](evidence/screens/07b-before.png) | Làm lại cả hai |
| 2 | Không dùng bản thiết kế của chính Khang (BotZone_Admin_Redesign_v1) | Không có dòng nào trong hồ sơ nhắc tới | Dùng làm khung |
| 3 | 01 chỉ được cải thiện cho nhân viên đơn. Chủ, kho, nội dung giữ màn cũ | [Kho](evidence/screens/01b-warehouse-before.png) · [Nội dung](evidence/screens/01b-content-before.png) | Cả bốn vai trò |
| 4 | Biên bản nghiệm thu thiếu điểm rubric sau sửa và số thao tác trước/sau | [01 cũ](acceptance/01-overview.md) · [07 cũ](acceptance/07-pilot.md) | Có trong biên bản vòng 2 |
| 5 | Phỏng vấn Giai đoạn 3 được viết thành tài liệu để Khang tự đọc | [03-questions](03-questions.md) | Từ nay hỏi trực tiếp, kèm ảnh, đề xuất và ví dụ |
| 6 | Bộ UxChecks đầy đủ không chạy được (`InsightPoint`), RedesignSmoke sai với nhân viên đơn | Lỗi có từ HEAD hoặc từ đợt 01 | Đã sửa, [kết quả](evidence/round2-checks.json) |
| 7 | Chỉ mở 3 trang tham khảo, chỉ đo ở 125% | [00-discovery](00-discovery.md) | DPI khác vẫn **chưa kiểm**: máy chỉ có một màn hình 125% |

## Module 10 · 05/12/2026

Codex xếp 10 ở P2, effort S, chỉ đề xuất thêm lối sang chọn lô. Claude thay nhận định này: lỗi chính là hộp thoại duyệt của chủ (ô tích thay nút, ô lý do bắt buộc khuất, không thấy tồn của lô) và kho không đếm lại được đúng lô từ phiếu. Ba điều kiện nghiệm thu của Codex được giữ và đã chạy. [So sánh](modules/10.md#cập-nhật-05122026-claude-thay-nhận-định-của-codex) · [Biên bản](acceptance/10-stock-counts.md)

## Sơ suất trong lúc rà soát

Có một lượt chạy UxChecks dùng DLL cũ, vì dự án này nằm ngoài `BotZone.slnx`. Lượt đó bị loại. Kết quả công bố là của lượt chạy lại, mã băm DLL được đối chiếu trong [round2-checks.json](evidence/round2-checks.json).
