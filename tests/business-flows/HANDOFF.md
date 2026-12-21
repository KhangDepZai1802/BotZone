# Bàn giao giữa các session

Mỗi session cập nhật file này trước khi kết thúc. Session sau đọc file này, rồi đến `PROGRESS.md`, `BUGS.md`, `RUNS.md`, và cuối cùng là kế hoạch tại `C:\Users\khang\.claude\plans\c-ng-t-i-l-n-k-enchanted-starfish-of-4f5516ab-f82a-4105-8d45-bb5e580109c3.md`.

## Trạng thái (cập nhật 22/12/2026)

- **Ngoài đợt, 22/12/2026: D156–D158 (sếp của Khang nhận xét, Khang giao tự quyết).**
  - D156 khuyến mãi ba loại (theo sản phẩm, theo hóa đơn, voucher), trừ theo thứ tự sản phẩm → hóa đơn → voucher. Server `PromotionPricing.cs`, `PromotionCommands.cs`; bảng `promotion_tiers`; trang admin đổi tên "Khuyến mãi". D157 đặt đơn giúp khách: `place_order_for_customer`, `create_customer`, `POST /api/admin/quote`, `orders.placed_by_staff_id`; admin `OrderCreateForm.cs`. D158 gõ số lượng trong giỏ (`quantity-input.tsx`).
  - Migration `20261221180837_PromotionKindsAndStaffOrders` và `20261216031034_PromotionNewCustomersOnly` **chưa áp vào DB thật `botzone`**: cần Khang đồng ý, backup bằng `scripts/backup-local.ps1 -WritersStopped`, rồi chạy `scripts/migrate-ef.ps1`. API bản mới không chạy được trên DB cũ.
  - Test: 12 thêm A-016…A-020, 02 thêm A-017…A-021, W06 thêm CART-011/012; sửa chữ cũ trong W06, W08, X07 (lệch từ commit 35da4dc). UxChecks mode mới `--flows-stafforder` (ADM-12-U-002/003, ADM-02-U-007/008, ADM-11-U-002). Chạy 22/12 sau reset: Playwright 328/330 (X07-003 chữ cũ, đã sửa; chạy lại X07 4/4). `--flows-stafforder` 8/8 chạy trước khi reset. Các mode U khác chưa chạy lại trong session này (máy không rảnh).
  - Khuyến mãi theo hóa đơn áp cho mọi khách: test phải đặt mức rất cao (900 triệu) để không làm lệch các spec chạy song song.

- **Ngoài đợt, 16/12/2026 (chiều): D155 (Tổng quan liệt kê đơn hàng đang mở).** Khang: sổ đơn còn việc nhưng "Cần quyết định" ở Tổng quan trống.
  - `OverviewView`: thẻ và ô số đổi tên thành "Việc cần xử lý" (giữ tên control `decisionCard`, `decisionList`, `openDecisions`). Dòng đơn hàng lấy bước tiếp theo theo kiện hàng (`OrderFacts.Parcel`) qua `api/orders/{id}` cho mỗi đơn mở (tối đa 80).
  - Test: `WorkflowChecks` thêm `overview-lists-orders-waiting-handoff`; dòng đơn mở `OrdersView.ActiveDetail`. Chưa chạy bộ đầy đủ (cần máy rảnh); đã chụp `--snap` `BOTZONE_SNAP="overview"` trên API 5080: 11 việc = 1 chờ bàn giao + 10 đã bàn giao.
  - Còn mở: admin trong `artifacts/admin` chưa publish bản mới vì Khang đang mở app (PID không do Claude chạy). Migration `20261216031034_PromotionNewCustomersOnly` (từ commit 35da4dc của session khác) **chưa áp vào DB thật**; API đang chạy là bản cũ nên chưa lỗi, nhưng build API mới phải chạy `scripts/migrate-ef.ps1` trước (backup DB trước).

- **Ngoài đợt, 16/12/2026 (đêm): D151–D154 (lịch sử cửa hàng từ 2023, thống kê làm lại).** Khang cần shop trông thật để chấm đồ án ngày 16/12.
  - DB thật `botzone` đã nạp lịch sử 1/1/2023 → 16/12/2026 bằng `scripts/seed-history.py` (~3.780 đơn, ~2.880 khách, 58 trả hàng; mật khẩu khách `BotZoneDemo!2026`, email `…@botzone.local`). Backup trước khi nạp: `backups/botzone-20261216-014546-07857e19`; trước bước đổi số đơn mẫu: `backups/botzone-20261216-pre-finish`. DB thử `botzone_history_trial`, `botzone_history_trial2` giữ lại (không xóa). Đơn thử của Khang ngày 18/11 (`BZ-20261118…`) không đụng tới.
  - Hóa đơn và chứng từ giảm đã phát hành bị trigger khóa (`ISSUED_INVOICE_IMMUTABLE`, `ISSUED_CREDIT_NOTE_IMMUTABLE`): số `G01…G08`, `CN01/CN02`, `BZ-HD-0000000x` (app) và `BZ-HD-yyyy-nnnnn`, `BZ-GG-yyyy-nnnn` (lịch sử) cùng tồn tại; tên nhân viên trên hóa đơn là ảnh chụp lúc lập, nên tên "Nhân viên 01…" giữ nguyên ở mọi nơi. Không tắt trigger.
  - Admin: chi tiết đơn ghi đủ mã/tổng/giờ (D151); Thống kê hóa đơn có 4 tab: Theo thời gian (năm này cạnh năm trước), Theo nhân viên, Theo sản phẩm, Tùy chỉnh (báo cáo linh hoạt cũ) (D153); tab sản phẩm cuộn tới biểu đồ, báo cáo tồn đếm lô còn hàng (D154). Lớp chung `ProductStatsPanel` + `StatsSubject`.
  - Test: `--product-stats` 111/111, `--flows-sales` 16/16, `--reports` 90/90 (thêm `reports-17-time-months-open-what-they-count`). UxChecks `--snap` (DrawToBitmap, không cần idle): `BOTZONE_SNAP="reports:0,reports:2:month,record:orders:<id>"`.
  - Còn mở: mốc "Duyệt đơn" trên chi tiết đơn không có giờ (API không trả thời điểm duyệt); `src/lib/payment-account.ts` vẫn là số tài khoản giữ chỗ.

- **Ngoài đợt, 16/12/2026: D144–D150 (chủ cửa hàng làm trọn đơn, duyệt nhanh thật, checkout mới).** Khang yêu cầu sửa thẳng, không hỏi lại.
  - Server: `handoff` và `inspect_failed_shipment` cho O và K (D144). Đặt hàng không cần xác minh email (D148). Mã đơn `BZ{yyMMdd}-{số thứ tự trong ngày}` (D149). Báo giá trả danh sách ưu đãi (`offers`: đủ điều kiện hay lý do `scope`/`min`/`used`/`exhausted`, số tiền giảm, sản phẩm được giảm) và tự chọn ưu đãi tốt nhất khi `autoPromotion`; `usePoints`/`useCredit` để server tự tính mức tối đa. Bỏ chữ "demo/mô phỏng" ở thanh toán, hoàn tiền, hóa đơn.
  - Web: khách chọn ưu đãi trong danh sách (không gõ mã), hai công tắc điểm thưởng và số dư, "Xem lại đơn hàng" mở hóa đơn nháp cả trang rồi mới đặt, trang đơn có khung thanh toán (thẻ Visa có kiểm số thẻ, MoMo, chuyển khoản có nút chép). Thông tin tài khoản nhận chuyển khoản trong `src/lib/payment-account.ts` là giá trị mẫu, Khang phải thay bằng tài khoản thật. Thẻ `4000000000000002` luôn bị từ chối.
  - Admin: chip "Duyệt" trên sổ đơn chỉ hiện khi duyệt được ngay; đơn chuyển khoản chưa ghi tiền có "Nhận tiền & duyệt" (ghi tiền rồi duyệt trong một hộp thoại). Bảng hàng trong khung xem nhanh là chỉ đọc (`KitGrid.Passive`).
  - Test: fixture mới `fixtures/checkout.ts`; W06, W08, W09, X01–X04, X07 viết lại theo checkout mới; UxChecks thêm ADM-02-U-005 (O tự làm trọn đơn COD) và ADM-02-U-006 (O nhận tiền chuyển khoản và duyệt).

- **Ngoài đợt, 15/12/2026: D143 (ưu đãi có tên, dòng sản phẩm, loại trừ).** Khang hỏi khuyến mãi có đủ "3 lớp" không (tên gì, giảm bao nhiêu, áp cho dòng/sản phẩm nào, sản phẩm nào không) và chọn "Sửa cả 3". Migration `20261215154748_PromotionNameAndExclusions` (đã áp vào DB `botzone` sau backup `backups/botzone-20261215-224921-8d7a749a`, Khang duyệt đổi DB), server `create_promotion`/checkout/đọc, trang 12 có ô tên và hai danh sách chip. Test: 12 thêm A-012…A-015, A-002/A-003/U-001 sửa theo; `reset-clone.ps1` giờ tự áp migration còn thiếu sau khi restore golden. Chạy 15/12 23:08: admin-api + cross 202/202, `--flows-aftersales` 13/13. `--promotions` (chỉ đọc) 103/107: 4 check lệch do fixture cũ, xem mục Bẫy.

- **Đợt 1 (môi trường e2e, khung, storefront W01–W16):** Khang nghiệm thu 13/12/2026. Commit `4b22bac`.
- **Đợt 2 (admin bán hàng: 01, 02, 03, 04, 11, 17, 18, X01, X02):** Khang nghiệm thu 14/12/2026. Commit `5284878`.
- **Đợt 3 (admin kho và nhập hàng: 05, 06, 07, 08, 09, 10, X06, X09):** Khang nghiệm thu 14/12/2026. Commit `09a3365`.
- **Đợt 4 (admin hậu mãi: 12, 13, 14, 15, 16, X03, X04, X05, X07):**
  - **Khang nghiệm thu ngày 14/12/2026.** Commit `cb19ff9`.
  - Tầng A: 51 case trong `admin-api/12…16-*.spec.ts`. Cross: 15 case (`cross/x03-*`, `x04-*`, `x05-*`, `x07-*`, có kiểm trang web của khách). Tầng U: 13 case trong `tests/BotZone.Admin.UxChecks/FlowAfterSalesChecks.cs` (mode `--flows-aftersales`).
  - Fixture mới `fixtures/aftersales.ts` (`sellable`, `requestReturn`, `inspectedReturn`, `refundCase`, `requestTradeIn`, `inspectedTradeIn`, `grantCredit`, `evidence`, `activeCare`, `care`…). `fixtures/api.ts` thêm `upload()`. `fixtures/clock.ts` thêm `careStartedDaysAgo`, `expireTradeInQuoteNow`.
  - Chạy cuối sau reset (10:30 14/12/2026): Playwright 313/313, `--flows-sales` 10/10, `--flows-goods` 15/15, `--flows-aftersales` 13/13. Tổng 334 case xanh.
- **Bug đợt 4** (đều đã sửa và xác minh, có lần fail và lần pass trong `RUNS.md`):
  - BUG-011 (server, D142): `resolve_return` chặn gửi trả hồ sơ bị từ chối khi tiếp nhận (hàng chưa về cửa hàng).
  - BUG-012 (web): trạng thái Care `replace` ghi "Không sửa được · chờ phương án", không còn "Đã duyệt thay thế" khi O chưa duyệt.
- **Không còn câu hỏi nào đang chờ Khang.**

## Môi trường

- **DB:** `botzone_baseline_test_e2e`. **API:** 18580 (bản publish 15/12 có D137–D143). **Web:** 3100. **Mailpit:** 8025.
- **Golden:** `backups/e2e-golden/` (13/12 22:24, migration `20261204180934_StockAdjustmentDecisionNote`). `reset-clone.ps1` áp tiếp các migration mới hơn (log `.tmp/e2e/migrate.log`, migration cuối ghi trong `.tmp/e2e/clone.json`).
- **Lệnh** (PowerShell, từ gốc repo): `tests\business-flows\env\stop-env.ps1` → `reset-clone.ps1` → `start-env.ps1` (thêm `-RebuildApi` / `-RebuildWeb` khi đổi code).
- **Chạy:** `npm.cmd run test:flows` (tất cả project, chạy chung một lần), rồi UxChecks `--flows-sales`, `--flows-goods`, `--flows-aftersales`, rồi `node tests/business-flows/tools/summarize.mjs --note "..."`. Không truyền `--reporter`.
- **UxChecks tầng U:** xem README mục "Admin tầng U". Build `tests/BotZone.Admin.UxChecks` (ngoài slnx), đặt `BOTZONE_AUDIT_ASSEMBLY` là DLL admin trong `src/BotZone.Admin.WinForms/bin/Release/net10.0-windows`, `BOTZONE_REPO_ROOT` là gốc repo. Chỉ chạy khi idle ≥ 180 giây: đọc `GetLastInputInfo` (runner `ux-run.ps1` trong scratchpad của session tự chờ idle rồi chạy lần lượt các mode). Exe là app WinForms: gọi bằng `&` trong PowerShell thì lệnh trả về ngay; phải dùng `Start-Process -Wait -PassThru` để chờ và lấy mã thoát.
- **Bằng chứng fail-trước cho bug WinForms:** chép thư mục `tests/BotZone.Admin.UxChecks/bin/Release/net10.0-windows` ra scratchpad TRƯỚC khi sửa client; sau khi sửa và build, chép đè riêng `BotZone.Admin.UxChecks.{exe,dll,pdb}` mới vào bản chép (giữ DLL WinForms cũ), chạy bản đó với `BOTZONE_AUDIT_ASSEMBLY` trỏ DLL cũ và `BOTZONE_FLOWS_JSON` ra file riêng.

## Bẫy đã gặp (đừng lặp lại)

- Đợt 1: `next build` viết lại `tsconfig.json`, `next-env.d.ts` (start-env tự khôi phục). File `.tsx`/`.cs` có CRLF: sửa bằng Python `newline=''`. Outbox 10 giây/10 sự kiện: chờ email/thông báo tới 150 giây. Mỗi khách mới sinh 2 email xác minh. Hộp lỗi app là `.notice.error`. Seed localStorage sau `networkidle`.
- **Thông báo không đi qua outbox** khi command ghi thẳng: chữ theo ngôn ngữ người thao tác. Actor API mặc định `lang: 'en'` (lỗi trả tiếng Anh); cần câu tiếng Việt thì đặt `actor.lang = 'vi'`.
- **Cô lập tồn kho:** 3 worker chạy song song. Đợt 2 dùng SKU demo riêng cho từng file (README). Đợt 3 tự tạo sản phẩm nháp riêng. Mở lên web thì chỉ mở bản EN: các test web đếm danh mục VI (W02, WEB-CAT-004) sẽ lệch nếu thêm sản phẩm VI. Web liệt kê mọi nhóm đang hiện, kể cả nhóm rỗng: nhóm test tạo ra phải để ẩn.
- **Trang sản phẩm của web là client page:** slug không có hoặc bị ẩn vẫn trả HTTP 200, chữ "Không tìm thấy sản phẩm". Kiểm bằng nội dung, không bằng mã HTTP.
- **Tìm theo trạng thái:** `q` của `/api/admin/data/{module}` khớp trên text JSON của dòng (cả id, lot_id, sku).
- **Lookups `inventoryUnits` giới hạn 1000 dòng, không sắp xếp:** khi clone lớn lên, máy của test có thể không nằm trong lookups; lọc theo `lotId`.
- **Hết hạn và cộng điểm:** dùng `fixtures/clock.ts`. Đây là ngoại lệ SQL duy nhất.
- **Checkout mới (16/12):** clone e2e có hàng chục ưu đãi E2E còn sót, danh sách ưu đãi chỉ hiện 3 cái đầu (fixture `offerCard` tự bấm "Xem thêm"). Test chạy song song có thể tạo ưu đãi mới giữa chừng và web tự chọn ưu đãi tốt nhất: test cần tổng tiền cố định phải gọi `noOffer` ngay trước khi đọc số tiền, kể cả sau khi bật công tắc. `start-env.ps1` phải gọi từ công cụ PowerShell; gọi qua bash thì server con giữ pipe và lệnh treo.
- **Fixture `--promotions` đã cũ (15/12):** AIRPODS15 bắt đầu 15/12 nên không còn "Sắp tới"; FLASH200K không còn lượt giữ (đơn giữ lượt hết hạn 11–12/12). 4 check `promotions-held-use-explains-exhausted-*` và `promotions-upcoming-says-when-*` lệch vì dữ liệu, không vì code. Muốn xanh lại thì làm golden mới có fixture tương đối theo ngày chạy.
- **Quyền thật** (dễ đoán sai): khách được `cancel_order` đơn của mình; khách khác đọc hóa đơn người khác nhận 404; `handoff` và `inspect_failed_shipment` cho O và K (D144); `execute_refund` chỉ O; `refund_cases`, `customers`, `invoices` chỉ O và D; `categories` chỉ O; `suppliers`, `purchases`, `inventory`, `stock_adjustments` chỉ O và K (K không thấy giá nhập); `update_translation` chỉ C; còn lại của danh mục chỉ O.
- **UxChecks:** exe phải build lại sau mỗi lần sửa `Flow*.cs`. `NativeCommandForm` không có `Name`: tìm theo tên kiểu (`GetType().Name`). Đóng hộp thoại đang có chữ nhập sẽ bật MessageBox "Bỏ …?" và treo cửa sổ: đặt field `dirty = false` rồi mới `Close()`. Một hộp thoại bị bỏ quên là modal, chặn mọi bước sau trên cùng cửa sổ. `SegmentTabs.Select` có hai overload: lấy bằng kiểu tham số. Mở bản ghi bằng `FocusAsync` có thể trượt khi trang đang đọc dở: thử lại sau `RefreshAsync`.
- **Hậu mãi, dễ đoán sai:** `subtotalVnd` của báo giá đã gồm phí giao 30.000 ₫ (đơn dưới 2.000.000 ₫). Tiền trong `refund_cases` là chuỗi. Mẫu P13-DEMO có serial: yêu cầu thu cũ chọn phiên bản phải kèm mã máy. Bảng `trade_in_quotes` có trigger giữ lịch sử (`clock.ts` tạm tắt trong một giao dịch). Đơn dùng số dư chỉ giữ số dư (benefit hold) khi đặt; khoản `store_credit` trong `receipts` chỉ có khi đơn hoàn tất; tiền mặt COD là `cash_demo`. Lượt ưu đãi: đơn chờ giữ lượt (`held_count`), hoàn tất thì `used_count`. Care bắt đầu sau bảo hành tiêu chuẩn: dùng `careStartedDaysAgo`. O duyệt đổi máy không cần chỉ máy; K chọn máy khi xuất.
- **Quyền hậu mãi:** trả hàng: tiếp nhận và gửi trả chỉ D (O 403), nhận và kiểm chỉ K, quyết định chỉ O. Hoàn tiền chỉ O. Thu cũ: nhận, kiểm, trao trả chỉ K; báo giá và chốt O, D; duyệt giá và xử lý ngoại lệ chỉ O. Care: nhận và đóng D; kiểm, sửa, kết luận K; duyệt đổi, hoàn, từ chối O; xuất máy thay K (hoặc O). Ưu đãi: tạo chỉ O; đọc O, D, C (K 403).
- **WinForms hậu mãi qua reflection:** Trả hàng: `FocusAsync`, `Mode`, SegmentTabs `intakeChoice`/`conditionChoice`/`eligibleChoice`/`restockChoice`, `pNote`, nút `act` và `receive`. Hoàn tiền: `outcomes`, `act`. Ưu đãi (từ D143): `CreateButton`, `Field(key)` (`code`, `name`, `type`, `value`, `maxUses`, `perCustomer`, `scope` = `all`/`pick`, `reason`; không còn `target`), `IncludePicker`/`ExcludePicker` (`KindBox` = `category`/`product`/`variant`, `ItemBox`, `AddButton`, `Items`, `HintText`), `SaveButton`, `Editing`. Thu cũ: `act` mở `tradeInspectForm` (SegmentTabs `working`, `screen`, `locked`, `matches`, `grade`, ô `battery`, nút `submit`) hoặc `tradeQuoteForm` (TextBox tên `quoteAmount`, `submit`). Care: `damageChoice`, `repairChoice`, `decideChoice`, KitGrid `pUnits.SelectKey(unitId)`, `act`. Thông báo sau khi ghi nằm ở `StatusMessage`.
- **WinForms qua reflection:** đơn hàng: nút có `Name` = tên command; `NativeCommandForm` gửi bằng field `submit`, ô nhập ở field `inputs`, lỗi ô ở `fieldErrors`. Nhập hàng: field `create`, `approve`, `receive`, form `purchaseCreateForm` (`Find`, `Add`, `Type`, `supplier`, `submit`) và `purchaseReceiveForm` (`Type(lineId, n)`, `submit`). Kho: `Reveal(variantId, "all", lotId)`, nút `dPrimary`, form `stockCountForm` (`number`, `reason`, `submit`). Kiểm kê: `pNote`, `approve`, `reject`, lý do khóa ở `approve.AccessibleDescription`, nhãn thẻ qua method riêng `Card(record).Pill`.

## Việc tiếp theo (đợt 5: admin nội dung và hệ thống)

1. Phạm vi: module 19 Nội dung trang chủ, 20 Thư viện media, 21 Nhân viên/quyền, 22 Cài đặt cửa hàng, 23 Nhật ký, ma trận quyền tổng, cùng X08 (C xuất bản landing → web hiển thị) và X10 (O khóa nhân viên → phiên bị thu hồi).
2. Đọc `docs/ux-audit/modules/19…23.md`, `docs/ux-audit/02-cross-role-flows.md`, các service liên quan (landing, media, staff, settings, audit) và ma trận quyền.
3. Viết `cases/admin/19-*.md` … `23-*.md`, `cases/cross/X08`, `X10`.
4. Tầng A trong `admin-api/` (ma trận O/D/K/C, `expectMatrix`). Cẩn thận: cài đặt cửa hàng (22) và landing (19) ảnh hưởng mọi test web chạy song song; test phải khôi phục giá trị cũ, hoặc chỉ đổi phần riêng của mình. Khóa nhân viên (X10, 21) phải dùng nhân viên mới tạo riêng, không khóa tài khoản demo. Tầng U: mode `--flows-system` (file `FlowSystemChecks.cs`), ghi cùng `ux-flows.json`.
5. Cuối đợt: stop-env, reset-clone, start-env, `npm.cmd run test:flows`, UxChecks `--flows-sales`, `--flows-goods`, `--flows-aftersales`, `--flows-system`, summarize, hỏi nghiệm thu, commit và push, cập nhật file này, viết prompt bàn giao.

## Quy tắc làm việc với Khang (nhắc lại)

- Bug phía client: tự sửa, rồi chạy lại để xác minh.
- Bug cần đổi server, quyền hoặc command, hoặc nghiệp vụ chưa rõ: hỏi ngay qua hộp thoại câu hỏi, kèm giải thích, ví dụ tái hiện và phương án sửa (phương án khuyên dùng đặt đầu).
- Ghi mọi bug vào `BUGS.md`; bug đã xác minh phải có cả lần fail và lần pass trong `RUNS.md`.
- Mỗi đợt xong và đã xác minh: tự commit và push. Không đưa vào commit: `.tmp/`, `test-results/`, `playwright-report/`, `backups/`, `role.md`, config local, các PDF và `BotZone_Admin_UX_Skill_Pack/` chưa theo dõi ở gốc repo. Không force-push.
- Không đụng DB `botzone`, clone UX, 5080, 3000. Không đọc `role.md`.
- Cuối mỗi session: cập nhật file này và viết prompt bàn giao bằng tiếng Việt.
