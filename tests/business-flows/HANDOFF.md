# Bàn giao giữa các session

Mỗi session cập nhật file này trước khi kết thúc. Session sau đọc file này, rồi đến `PROGRESS.md`, `BUGS.md`, `RUNS.md`, và cuối cùng là kế hoạch tại `C:\Users\khang\.claude\plans\c-ng-t-i-l-n-k-enchanted-starfish-of-4f5516ab-f82a-4105-8d45-bb5e580109c3.md`.

## Trạng thái (cập nhật 14/12/2026, 10:05)

- **Đợt 1 (môi trường e2e, khung, storefront W01–W16):** Khang nghiệm thu 13/12/2026. Commit `4b22bac`.
- **Đợt 2 (admin bán hàng: 01, 02, 03, 04, 11, 17, 18, X01, X02):** Khang nghiệm thu 14/12/2026. Commit `5284878`.
- **Đợt 3 (admin kho và nhập hàng: 05, 06, 07, 08, 09, 10, X06, X09):**
  - **Khang nghiệm thu ngày 14/12/2026.** Commit: xem `git log` (dòng "business-flow batch 3").
  - Tầng A: 51 case trong `admin-api/05…10-*.spec.ts`. Cross: 11 case (`cross/x06-*.spec.ts`, `cross/x09-*.spec.ts`). Tầng U: 15 case trong `tests/BotZone.Admin.UxChecks/FlowGoodsChecks.cs` (mode `--flows-goods`).
  - Fixture mới `fixtures/goods.ts`: mỗi test tự tạo sản phẩm nháp riêng (`newProduct`), chỉ mở bản EN khi cần lên web (`openInEnglish`), `receivedLot`, `draftPurchase`, `lotRow`, `adjustmentRow`, `lotUnits`.
  - Chạy cuối sau reset: Playwright 247/247, `--flows-sales` 10/10, `--flows-goods` 15/15. Tổng 255 case xanh.
- **Bug đợt 3** (đều đã sửa và xác minh, có lần fail và lần pass trong `RUNS.md`):
  - BUG-006 (server, D138): `update_variant` theo quy tắc Care lúc tạo; trang 06 chặn trong form.
  - BUG-007 (server, D139): trừ quá số trong lô trả `STOCK_SHORT`.
  - BUG-008 (WinForms, D139): trang 10 ghi "Lô không đủ hàng" thay vì "đang giữ cho đơn".
  - BUG-009 (server, D140): `save_supplier` kiểm mã, tên, liên hệ như trang 08.
  - BUG-010 (server, D141): `approve_purchase` chặn SKU ngừng bán (`SKU_INACTIVE`); trang 09 khóa Duyệt và ghi lý do.
- **Không còn câu hỏi nào đang chờ Khang.**

## Môi trường

- **DB:** `botzone_baseline_test_e2e`. **API:** 18580 (Infrastructure 8520728D, có D137–D141). **Web:** 3100. **Mailpit:** 8025.
- **Golden:** `backups/e2e-golden/` (13/12 22:24, migration `20261204180934_StockAdjustmentDecisionNote`).
- **Lệnh** (PowerShell, từ gốc repo): `tests\business-flows\env\stop-env.ps1` → `reset-clone.ps1` → `start-env.ps1` (thêm `-RebuildApi` / `-RebuildWeb` khi đổi code).
- **Chạy:** `npm.cmd run test:flows` (tất cả project, chạy chung một lần), rồi UxChecks `--flows-sales` và `--flows-goods`, rồi `node tests/business-flows/tools/summarize.mjs --note "..."`. Không truyền `--reporter`.
- **UxChecks tầng U:** xem README mục "Admin tầng U". Build `tests/BotZone.Admin.UxChecks` (ngoài slnx), đặt `BOTZONE_AUDIT_ASSEMBLY` là DLL admin trong `src/BotZone.Admin.WinForms/bin/Release/net10.0-windows`, `BOTZONE_REPO_ROOT` là gốc repo. Chỉ chạy khi idle ≥ 180 giây: đọc `GetLastInputInfo` (script `idle.ps1` / `goods-run.ps1` trong scratchpad của session; runner tự chờ idle rồi chạy lần lượt các mode).
- **Bằng chứng fail-trước cho bug WinForms:** chép thư mục `tests/BotZone.Admin.UxChecks/bin/Release/net10.0-windows` ra scratchpad TRƯỚC khi sửa client; sau khi sửa và build, chép đè riêng `BotZone.Admin.UxChecks.{exe,dll,pdb}` mới vào bản chép (giữ DLL WinForms cũ), chạy bản đó với `BOTZONE_AUDIT_ASSEMBLY` trỏ DLL cũ và `BOTZONE_FLOWS_JSON` ra file riêng.

## Bẫy đã gặp (đừng lặp lại)

- Đợt 1: `next build` viết lại `tsconfig.json`, `next-env.d.ts` (start-env tự khôi phục). File `.tsx`/`.cs` có CRLF: sửa bằng Python `newline=''`. Outbox 10 giây/10 sự kiện: chờ email/thông báo tới 150 giây. Mỗi khách mới sinh 2 email xác minh. Hộp lỗi app là `.notice.error`. Seed localStorage sau `networkidle`.
- **Thông báo không đi qua outbox** khi command ghi thẳng: chữ theo ngôn ngữ người thao tác. Actor API mặc định `lang: 'en'` (lỗi trả tiếng Anh); cần câu tiếng Việt thì đặt `actor.lang = 'vi'`.
- **Cô lập tồn kho:** 3 worker chạy song song. Đợt 2 dùng SKU demo riêng cho từng file (README). Đợt 3 tự tạo sản phẩm nháp riêng. Mở lên web thì chỉ mở bản EN: các test web đếm danh mục VI (W02, WEB-CAT-004) sẽ lệch nếu thêm sản phẩm VI. Web liệt kê mọi nhóm đang hiện, kể cả nhóm rỗng: nhóm test tạo ra phải để ẩn.
- **Trang sản phẩm của web là client page:** slug không có hoặc bị ẩn vẫn trả HTTP 200, chữ "Không tìm thấy sản phẩm". Kiểm bằng nội dung, không bằng mã HTTP.
- **Tìm theo trạng thái:** `q` của `/api/admin/data/{module}` khớp trên text JSON của dòng (cả id, lot_id, sku).
- **Lookups `inventoryUnits` giới hạn 1000 dòng, không sắp xếp:** khi clone lớn lên, máy của test có thể không nằm trong lookups; lọc theo `lotId`.
- **Hết hạn và cộng điểm:** dùng `fixtures/clock.ts`. Đây là ngoại lệ SQL duy nhất.
- **Quyền thật** (dễ đoán sai): khách được `cancel_order` đơn của mình; khách khác đọc hóa đơn người khác nhận 404; `handoff` chỉ kho; `execute_refund` chỉ O; `refund_cases`, `customers`, `invoices` chỉ O và D; `categories` chỉ O; `suppliers`, `purchases`, `inventory`, `stock_adjustments` chỉ O và K (K không thấy giá nhập); `update_translation` chỉ C; còn lại của danh mục chỉ O.
- **UxChecks:** exe phải build lại sau mỗi lần sửa `Flow*.cs`. `NativeCommandForm` không có `Name`: tìm theo tên kiểu (`GetType().Name`). Đóng hộp thoại đang có chữ nhập sẽ bật MessageBox "Bỏ …?" và treo cửa sổ: đặt field `dirty = false` rồi mới `Close()`. Một hộp thoại bị bỏ quên là modal, chặn mọi bước sau trên cùng cửa sổ. `SegmentTabs.Select` có hai overload: lấy bằng kiểu tham số. Mở bản ghi bằng `FocusAsync` có thể trượt khi trang đang đọc dở: thử lại sau `RefreshAsync`.
- **WinForms qua reflection:** đơn hàng: nút có `Name` = tên command; `NativeCommandForm` gửi bằng field `submit`, ô nhập ở field `inputs`, lỗi ô ở `fieldErrors`. Nhập hàng: field `create`, `approve`, `receive`, form `purchaseCreateForm` (`Find`, `Add`, `Type`, `supplier`, `submit`) và `purchaseReceiveForm` (`Type(lineId, n)`, `submit`). Kho: `Reveal(variantId, "all", lotId)`, nút `dPrimary`, form `stockCountForm` (`number`, `reason`, `submit`). Kiểm kê: `pNote`, `approve`, `reject`, lý do khóa ở `approve.AccessibleDescription`, nhãn thẻ qua method riêng `Card(record).Pill`.

## Việc tiếp theo (đợt 4: admin hậu mãi)

1. Phạm vi: module 12 Ưu đãi, 13 Trả hàng, 14 Hoàn tiền, 15 Thu cũ và số dư, 16 BotZone Care, cùng X03 (trả hàng → duyệt → nhận → kiểm → credit note → hoàn tiền), X04 (thu cũ: yêu cầu → nhận → kiểm → báo giá → khách quyết → chốt → số dư), X05 (Care: yêu cầu bảo hành → xử lý / đổi máy), X07 (O tạo ưu đãi → khách dùng khi checkout).
2. Đọc `docs/ux-audit/modules/12…16.md`, `docs/ux-audit/02-cross-role-flows.md`, các service hậu mãi (`AfterSales*`, trả hàng, thu cũ, Care, ưu đãi) và ma trận quyền.
3. Viết `cases/admin/12-*.md` … `16-*.md`, `cases/cross/X03`, `X04`, `X05`, `X07`.
4. Tầng A trong `admin-api/` (ma trận O/D/K/C, `expectMatrix`). Ưu đãi (X07) ảnh hưởng giá checkout: dùng mã riêng cho mỗi test, giới hạn lượt dùng nhỏ. Trả hàng cần đơn đã giao và còn hạn: dùng `fixtures/clock.ts` khi cần quá hạn. Tầng U: mode `--flows-aftersales` (file `FlowAfterSalesChecks.cs`), ghi cùng `ux-flows.json`.
5. Cuối đợt: stop-env, reset-clone, start-env, `npm.cmd run test:flows`, UxChecks `--flows-sales`, `--flows-goods`, `--flows-aftersales`, summarize, hỏi nghiệm thu, commit và push, cập nhật file này, viết prompt bàn giao.

## Quy tắc làm việc với Khang (nhắc lại)

- Bug phía client: tự sửa, rồi chạy lại để xác minh.
- Bug cần đổi server, quyền hoặc command, hoặc nghiệp vụ chưa rõ: hỏi ngay qua hộp thoại câu hỏi, kèm giải thích, ví dụ tái hiện và phương án sửa (phương án khuyên dùng đặt đầu).
- Ghi mọi bug vào `BUGS.md`; bug đã xác minh phải có cả lần fail và lần pass trong `RUNS.md`.
- Mỗi đợt xong và đã xác minh: tự commit và push. Không đưa vào commit: `.tmp/`, `test-results/`, `playwright-report/`, `backups/`, `role.md`, config local, các PDF và `BotZone_Admin_UX_Skill_Pack/` chưa theo dõi ở gốc repo. Không force-push.
- Không đụng DB `botzone`, clone UX, 5080, 3000. Không đọc `role.md`.
- Cuối mỗi session: cập nhật file này và viết prompt bàn giao bằng tiếng Việt.
