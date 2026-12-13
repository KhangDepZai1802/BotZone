# Bàn giao giữa các session

Mỗi session cập nhật file này trước khi kết thúc. Session sau đọc file này, rồi đến `PROGRESS.md`, `BUGS.md`, `RUNS.md`, và cuối cùng là kế hoạch tại `C:\Users\khang\.claude\plans\c-ng-t-i-l-n-k-enchanted-starfish-of-4f5516ab-f82a-4105-8d45-bb5e580109c3.md`.

## Trạng thái (cập nhật 13/12/2026, 23:20)

- **Đợt 1 (môi trường e2e, khung, storefront W01–W16):**
  - **Khang đã nghiệm thu ngày 13/12/2026.**
  - 98 case, 115 test (tính cả mobile).
  - Xanh 4 lần: 2 lần sau reset, 1 lần không reset, 1 lần sau khi thêm hướng dẫn bảo hành.
  - Commit: `4b22bac` (bộ test và 3 bug), cùng commit ghi nhận nghiệm thu.
- **Bug đã tìm:** BUG-001 (S3), BUG-002 (S4), BUG-003 (S4). Cả ba đều ở phía client, đã sửa và đã xác minh. Chi tiết trong `BUGS.md`.
- **Quyết định của Khang ngày 13/12/2026:**
  1. Bảo hành tiêu chuẩn xử lý tại cửa hàng; web không thêm luồng yêu cầu. Đã thêm dòng hướng dẫn trên trang Care và chi tiết đơn đã giao (`data-testid="standard-warranty-note"`).
  2. Worker outbox giữ nguyên tốc độ (KL-001 trong `BUGS.md`). Test chờ email hoặc thông báo tối đa 150 giây.
- **Không còn câu hỏi nào đang chờ Khang.**

## Môi trường

- **DB:** `botzone_baseline_test_e2e`.
- **API:** 18580. **Web:** 3100 (bản standalone trong `.tmp/e2e/next`). **Mailpit:** 8025.
- **Golden:** `backups/e2e-golden/` (dump của clone UX lúc 13/12 22:24, migration `20261204180934_StockAdjustmentDecisionNote`).
- **Lệnh** (PowerShell, chạy từ gốc repo):
  - `tests\business-flows\env\stop-env.ps1` → `reset-clone.ps1` → `start-env.ps1`.
  - Thêm `-RebuildWeb` khi đổi code storefront, `-RebuildApi` khi đổi code API.
- **Chạy test:** `npm run test:flows:web`, sau đó `node tests/business-flows/tools/summarize.mjs --note "..."`.
  - Không truyền `--reporter`, vì cờ này ghi đè reporter JSON.
- **Guard** (`fixtures/env.ts`) từ chối chạy khi:
  - cổng là 5080 hoặc 3000,
  - DB không phải clone e2e,
  - PID đang giữ cổng không khớp với PID trong `env.json`.
  - Đã kiểm chứng ngày 13/12.

## Bẫy đã gặp (đừng lặp lại)

- `next build` với `BOTZONE_NEXT_DIST_DIR` sẽ viết lại `tsconfig.json` và `next-env.d.ts`. `start-env.ps1` đã tự khôi phục; sau build kiểm tra `git status`.
- Sửa file `.tsx` dùng CRLF: giữ nguyên CRLF.
- Thông báo và email đi qua outbox. Worker chạy 10 giây một lần, mỗi lần tối đa 10 sự kiện. Test chờ email hoặc thông báo phải có thời gian chờ khoảng 150 giây (`w07-auth` `mailLink`, `w15` ACC-005).
- Mỗi khách mới tạo bằng `newCustomer` sinh ra 2 email xác minh, vì link xác minh chỉ lấy được qua `resend-verification`.
- Trang có thêm một `role=alert` khác (ô thông báo chuyển trang của Next). Hộp lỗi của app thì dùng `.notice.error`.
- `placeOrder` trả `{orderId, quote, placed}`. Mã đơn lấy từ `GET /api/orders/{id}` → `order.order_no`.
- Seed localStorage: mở `/vi/policy/shipping` và chờ `networkidle` trước, nếu không app hydrate xong sẽ ghi đè.
- Khách demo `customer@botzone.local` (mật khẩu: `staffPassword`) có 245 điểm, số dư khoảng 12,45 triệu, nhiều gói Care trong hạn. Chỉ dùng cho case cần lịch sử.
- Nhóm sản phẩm trên clone chưa đặt tên (`airpods`, `iphone`…). Đây là dữ liệu, không phải bug.

## Việc tiếp theo (đợt 2: admin bán hàng)

1. Bắt đầu đợt 2. Đợt 2 gồm module 01 Tổng quan, 02 Đơn hàng, 03 Hóa đơn, 04 Thanh toán, 11 Khách hàng/điểm, 17 Thống kê, 18 Báo cáo, cùng X01 và X02.
   - Đọc `docs/ux-audit/modules/NN.md` (luồng và ca nghiệm thu) và `docs/ux-audit/02-cross-role-flows.md`.
   - Đọc danh sách command trong `src/BotZone.Infrastructure/Services/CommandService.cs`, `CommerceService.cs`, `AfterSalesService.cs`.
   - Viết `cases/admin/NN-*.md`, mỗi case có cột Tầng (A/U).
3. **Tầng A:**
   - Spec đặt trong `tests/business-flows/admin-api/`, project `admin-api` đã có trong config.
   - Dùng `staff(role)` trong `fixtures/api.ts` (`clientType: winforms`), cùng các helper `placeOrder`, `confirmAndHandoff`, `deliver`, `completedOrder` trong `fixtures/data.ts`.
   - Mỗi module phải có ma trận quyền O/D/K/C: vai trò không được phép thì bị 403.
4. **Tầng U:**
   - Thêm mode `--flows-sales` vào `tests/BotZone.Admin.UxChecks`, chạy với `BOTZONE_API_URL=http://127.0.0.1:18580`.
   - Ghi kết quả ra `test-results/business-flows/ux-flows.json` dạng `[{id, passed, detail}]` để `summarize.mjs` đọc.
   - Chỉ chạy khi Khang không dùng máy: kiểm tra foreground và idle trước (xem memory `botzone-admin-test-gotchas`).
5. Cuối đợt:
   - Reset, chạy, summarize.
   - Hỏi nghiệm thu.
   - Commit và push.
   - Cập nhật file này và gửi prompt bàn giao.

## Quy tắc làm việc với Khang (nhắc lại)

- Bug phía client: tự sửa, rồi chạy lại để xác minh.
- Bug cần đổi server, quyền hoặc command: hỏi ngay qua hộp thoại câu hỏi. Mỗi câu hỏi phải có giải thích, ví dụ tái hiện và phương án sửa (đặt phương án khuyên dùng đầu tiên).
- Mỗi đợt xong và đã xác minh: tự commit và push. Không đưa vào commit: `.tmp/`, `test-results/`, `playwright-report/`, `backups/`, `role.md`, config local. Không force-push.
- Cuối mỗi session: cập nhật file này và viết prompt bàn giao bằng tiếng Việt.
