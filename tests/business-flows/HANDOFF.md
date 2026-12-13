# Bàn giao giữa các session

Mỗi session cập nhật file này trước khi kết thúc. Session sau đọc file này, rồi đến `PROGRESS.md`, `BUGS.md`, `RUNS.md`, và cuối cùng là kế hoạch tại `C:\Users\khang\.claude\plans\c-ng-t-i-l-n-k-enchanted-starfish-of-4f5516ab-f82a-4105-8d45-bb5e580109c3.md`.

## Trạng thái (cập nhật 14/12/2026, 02:45)

- **Đợt 1 (môi trường e2e, khung, storefront W01–W16):** Khang nghiệm thu 13/12/2026. Commit `4b22bac`.
- **Đợt 2 (admin bán hàng: 01, 02, 03, 04, 11, 17, 18, X01, X02):**
  - **Khang nghiệm thu ngày 14/12/2026.** Commit `5284878`.
  - Tầng A: 57 case trong `admin-api/`. Cross: 13 case trong `cross/`. Tầng U: 10 case trong `tests/BotZone.Admin.UxChecks/FlowSalesChecks.cs` (mode `--flows-sales`).
  - Chạy cuối sau reset: Playwright 185/185 (toàn bộ project), `--flows-sales` 10/10. Tổng 178 case xanh.
- **Bug đợt 2:**
  - BUG-004 (server): đơn tiền về muộn đã hoàn đủ không bao giờ đóng. Khang chọn phương án A (D137): hoàn đủ thì đơn chuyển `cancelled`, API đơn trả `refunds`.
  - BUG-005 (web): chi tiết đơn nói sai với đơn hết hạn, đối soát, đã hủy. Câu chữ Khang duyệt.
  - Cả hai đã sửa và xác minh.
- **Quyết định của Khang ngày 14/12/2026:** 5 đơn cũ đã hoàn đủ trên DB (301137, 1E5D58, 608A74, BC6264, E33438) để nguyên, không viết script dữ liệu.
- **Không còn câu hỏi nào đang chờ Khang.**

## Môi trường

- **DB:** `botzone_baseline_test_e2e`. **API:** 18580 (Infrastructure 75E874D3, có sửa BUG-004). **Web:** 3100. **Mailpit:** 8025.
- **Golden:** `backups/e2e-golden/` (13/12 22:24, migration `20261204180934_StockAdjustmentDecisionNote`).
- **Lệnh** (PowerShell, từ gốc repo): `tests\business-flows\env\stop-env.ps1` → `reset-clone.ps1` → `start-env.ps1` (thêm `-RebuildApi` / `-RebuildWeb` khi đổi code).
- **Chạy:** `npm.cmd run test:flows` (tất cả project; summarize chỉ đọc `results.json` của lần chạy cuối, nên chạy chung một lần thay vì web rồi admin), rồi UxChecks, rồi `node tests/business-flows/tools/summarize.mjs --note "..."`. Không truyền `--reporter`.
- **UxChecks tầng U:** xem README mục "Admin tầng U". Build `tests/BotZone.Admin.UxChecks` (nằm ngoài slnx), đặt `BOTZONE_AUDIT_ASSEMBLY` là DLL admin trong `src/BotZone.Admin.WinForms/bin/Release/net10.0-windows`. Kiểm idle trước khi chạy: `idle.ps1` / `waitidle.sh` trong scratchpad của session (đọc `GetLastInputInfo` và cửa sổ foreground; chờ idle ≥ 180 giây).

## Bẫy đã gặp (đừng lặp lại)

- Đợt 1: `next build` viết lại `tsconfig.json`, `next-env.d.ts` (start-env tự khôi phục). File `.tsx`/`.cs` có CRLF: sửa bằng Python `newline=''`. Outbox 10 giây/10 sự kiện: chờ email/thông báo tới 150 giây. Mỗi khách mới sinh 2 email xác minh. Hộp lỗi app là `.notice.error`. Seed localStorage sau `networkidle`.
- **Thông báo không đi qua outbox** khi command ghi thẳng (ví dụ hoàn tiền): chữ theo ngôn ngữ của người thao tác. Actor API mặc định `lang: 'en'`, nên thông báo hoàn tiền là tiếng Anh.
- **Cô lập tồn kho:** 3 worker chạy song song. File nào so số tồn thì dùng SKU riêng (README). Đợt 3 sẽ đụng kho nhiều: chọn SKU riêng cho mỗi file, hoặc chạy file đó `test.describe.configure({ mode: 'serial' })` và so chênh lệch thay vì số tuyệt đối.
- **Tìm theo trạng thái:** `q` của `/api/admin/data/{module}` khớp trên text JSON của dòng, nên `statusQuery('pending')` (`"order_status": "pending"`) lọc đúng trạng thái.
- **Hết hạn và cộng điểm:** dùng `fixtures/clock.ts` để dời thời gian, rồi để worker thật làm (poll tới 30 giây). Đây là ngoại lệ SQL duy nhất.
- **Quyền thật** (dễ đoán sai): khách được `cancel_order` đơn của mình; khách khác đọc hóa đơn người khác nhận 404 (không phải 403); `handoff` chỉ kho; `execute_refund` chỉ O; `refund_cases`, `customers`, `invoices` chỉ O và D.
- **UxChecks:** exe phải build lại sau mỗi lần sửa `FlowSalesChecks.cs` (lần đầu chạy nhầm bản cũ). Các mode cũ kiểm "không ghi"; mode `--flows-*` thì ghi, nên bỏ qua kiểm đó.
- **WinForms qua reflection:** hành động trên chi tiết đơn là nút có `Name` = tên command (hai nút `shipment_event` phân biệt bằng chữ), hộp thoại `NativeCommandForm` gửi bằng field `submit`; trang Thanh toán mở từ nút `reconcileOrderPayment`, ghi bằng field `record`.

## Việc tiếp theo (đợt 3: admin kho và nhập hàng)

1. Phạm vi: module 05 Nhóm sản phẩm, 06 Sản phẩm và phiên bản, 07 Kho và thiết bị, 08 Nhà cung cấp, 09 Nhập hàng, 10 Kiểm kê/điều chỉnh, cùng X06 (nhập hàng → lô → có hàng trên web) và X09 (kiểm kê → O duyệt → tồn đổi).
2. Đọc `docs/ux-audit/modules/05…10.md`, `docs/ux-audit/02-cross-role-flows.md`, và các service command liên quan (`CatalogueCommands.cs` có ma trận quyền; nhập hàng, kiểm kê).
3. Viết `cases/admin/05-*.md` … `10-*.md`, `cases/cross/X06-*.md`, `X09-*.md` (cột: ID | Tầng | Vai trò | Bước | Mong đợi | Spec | Trạng thái | Bug).
4. Tầng A trong `admin-api/` (ma trận O/D/K/C cho mỗi module, dùng `expectMatrix` trong `fixtures/admin.ts`). Tầng U: thêm mode `--flows-goods` (file `FlowGoodsChecks.cs`), ghi cùng `ux-flows.json` (file tự gộp, chỉ thay id của mình).
5. Cuối đợt: reset, chạy, summarize, hỏi nghiệm thu, commit và push, cập nhật file này, viết prompt bàn giao.

## Quy tắc làm việc với Khang (nhắc lại)

- Bug phía client: tự sửa, rồi chạy lại để xác minh.
- Bug cần đổi server, quyền hoặc command, hoặc nghiệp vụ chưa rõ: hỏi ngay qua hộp thoại câu hỏi, kèm giải thích, ví dụ tái hiện và phương án sửa (phương án khuyên dùng đặt đầu).
- Ghi mọi bug vào `BUGS.md`; bug đã xác minh phải có cả lần fail và lần pass trong `RUNS.md`.
- Mỗi đợt xong và đã xác minh: tự commit và push. Không đưa vào commit: `.tmp/`, `test-results/`, `playwright-report/`, `backups/`, `role.md`, config local, các PDF và `BotZone_Admin_UX_Skill_Pack/` chưa theo dõi ở gốc repo. Không force-push.
- Không đụng DB `botzone`, clone UX, 5080, 3000. Không đọc `role.md`.
- Cuối mỗi session: cập nhật file này và viết prompt bàn giao bằng tiếng Việt.
