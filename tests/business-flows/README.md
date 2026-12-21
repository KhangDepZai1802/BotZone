# Bộ test luồng nghiệp vụ BotZone

Bộ test chạy toàn bộ luồng thao tác của khách hàng trên storefront và của nhân viên trong trang quản trị WinForms. Test chạy trên một clone database riêng, nên không đụng dữ liệu thật.

## Các file theo dõi

- [PROGRESS.md](PROGRESS.md): phạm vi theo đợt, kèm bảng kết quả tự sinh.
- [BUGS.md](BUGS.md): sổ bug, gồm mức độ S1–S4, trạng thái và commit sửa.
- [RUNS.md](RUNS.md): nhật ký từng lần chạy.
- [HANDOFF.md](HANDOFF.md): prompt bàn giao cho session sau, cập nhật cuối mỗi session.
- `cases/`: test case theo khu vực. Mỗi dòng có một ID ổn định, và tiêu đề test trong code bắt đầu bằng `[ID]`.

## Môi trường

| Thành phần | Giá trị |
| --- | --- |
| Database | `botzone_baseline_test_e2e`, restore từ golden `backups/e2e-golden` (lấy từ clone UX ở migration 20261204) |
| API | `http://127.0.0.1:18580`: bản publish của `src/BotZone.Api` trong `.tmp/e2e/api` |
| Storefront | `http://127.0.0.1:3100`: Next standalone build vào `.tmp/e2e/next` (dùng `BOTZONE_NEXT_DIST_DIR`) |
| Mail | Mailpit `http://127.0.0.1:8025` (DemoMode). Link xác minh demo trả thẳng qua API |

Không đụng tới: database `botzone`, clone `botzone_baseline_test_claude_ux`, API 5080 và web 3000 của Khang.

Yêu cầu: Docker Desktop đang chạy (Postgres 54329 và Mailpit).

```powershell
# một lần, hoặc khi cần đổi dữ liệu gốc
.\tests\business-flows\env\new-golden.ps1 -SourceUploads <thư mục uploads của clone nguồn>
# trước mỗi lần chạy toàn bộ
.\tests\business-flows\env\reset-clone.ps1
.\tests\business-flows\env\start-env.ps1             # thêm -RebuildApi / -RebuildWeb sau khi sửa code
npm.cmd run test:flows:web                           # hoặc test:flows (tất cả), test:flows:admin
npm.cmd run test:flows:report                        # cập nhật PROGRESS/cases/RUNS
.\tests\business-flows\env\stop-env.ps1
```

Lưu ý khi chạy:

- **Guard:** `fixtures/global-setup.ts` từ chối chạy nếu `.tmp/e2e/env.json` không trỏ tới clone e2e, nếu URL là 5080 hoặc 3000, hoặc nếu PID đang giữ cổng không phải PID mà `start-env` đã khởi động.
- **Reporter:** đừng thêm `--reporter=...` khi chạy. Cờ này ghi đè reporter JSON, và summarize sẽ không đọc được kết quả.
- **Mobile:** test có tag `@mobile` chạy thêm ở 390×844 (project `web-mobile`).
- **Mật khẩu nhân viên:** lấy từ `BOTZONE_SMOKE_PASSWORD`. Nếu biến không được đặt, dùng mật khẩu demo trong README dự án.
- **Cô lập tồn kho:** các file admin chạy song song (3 worker). File nào kiểm số tồn thì dùng SKU riêng: AP2-DEMO (02-A-007), CABLE60-DEMO (02-A-012), POWER20-DEMO (chỉ 18), CASE18MAX-DEMO (chỉ X02), AP3-DEMO (máy serial, 03-A-003). AIRTAG1-DEMO dùng chung cho các test không so số tồn. Từ đợt 3, test kho và nhập hàng tự tạo sản phẩm nháp riêng (`fixtures/goods.ts`, `newProduct`), không đụng SKU demo. Khi cần sản phẩm hiện trên web, test chỉ mở bản tiếng Anh (`openInEnglish`), để các test web đếm danh mục tiếng Việt chạy song song không bị lệch. Nhóm sản phẩm test tạo ra luôn để ẩn. Khách demo `customer@botzone.local` chỉ dùng ở 02-A-013 và 11-A-003.
- **Ngoại lệ SQL:** `fixtures/clock.ts` là chỗ duy nhất của bộ test ghi thẳng DB (qua `docker compose exec db psql`, chỉ trên `botzone_baseline_test_e2e`). Nó chỉ dời thời gian: `expireOrderNow` đặt `expires_at` của đơn đang chờ về quá khứ (X02-001), `deliveredDaysAgo` lùi ngày giao để qua hạn trả hàng (11-A-004, 13-A-009), `careStartedDaysAgo` dời cả kỳ Care để nó bắt đầu từ hôm qua (16, X05), `expireTradeInQuoteNow` đặt hạn báo giá thu cũ về quá khứ (15-A-007; bảng báo giá có trigger giữ lịch sử, lệnh này tạm tắt trigger trong đúng một giao dịch). Việc còn lại, kể cả hết hạn và cộng điểm, do worker thật làm.

### Admin tầng U (WinForms)

Mode `--flows-sales` của `tests/BotZone.Admin.UxChecks` **ghi dữ liệu** (khác các mode chỉ đọc). Nó tạo một khách mới và hai đơn COD qua storefront 3100, rồi cho nv01 và kho thao tác trên trang WinForms thật: duyệt, bàn giao, vận đơn, thu, hủy, tra hóa đơn, hồ sơ khách, thống kê 17, báo cáo 18. Kết quả ghi vào `test-results/business-flows/ux-flows.json`, summarize đọc file này. Mode này tự từ chối nếu `.tmp/e2e/env.json` không trỏ tới clone e2e.

Chỉ chạy khi Khang không dùng máy: các cửa sổ WinForms sẽ hiện lên màn hình.

```powershell
dotnet build tests\BotZone.Admin.UxChecks\BotZone.Admin.UxChecks.csproj -c Release
$env:BOTZONE_API_URL = "http://127.0.0.1:18580"
$env:BOTZONE_AUDIT_ASSEMBLY = "src\BotZone.Admin.WinForms\bin\Release\net10.0-windows\BotZone.Admin.WinForms.dll"
$env:BOTZONE_SMOKE_PASSWORD = "<mật khẩu nhân viên demo>"
.\tests\BotZone.Admin.UxChecks\bin\Release\net10.0-windows\BotZone.Admin.UxChecks.exe test-results\business-flows\ux --flows-sales
```

Mode `--flows-goods` (đợt 3, `FlowGoodsChecks.cs`) cũng ghi dữ liệu và gộp kết quả vào cùng `ux-flows.json`. Nó tạo qua API hai sản phẩm phụ kiện nháp riêng và một lô 5 cái, rồi cho O, kho và nội dung thao tác trên trang thật: thêm và đổi tên nhóm (để ẩn), sửa giá, chặn Care khi bảo hành 0 tháng, soạn nội dung EN, thêm nhà cung cấp và chặn mã trùng, lập, duyệt, nhận một phần phiếu nhập, khóa duyệt phiếu có SKU ngừng, đề nghị kiểm kê đúng lô, duyệt và từ chối kiểm kê. Chạy như trên, thay `--flows-sales` bằng `--flows-goods`.

Mode `--flows-aftersales` (đợt 4, `FlowAfterSalesChecks.cs`) cũng ghi dữ liệu và gộp vào cùng `ux-flows.json`. Nó tạo qua API một khách mới, hai sản phẩm nháp riêng mở bản EN (phụ kiện 3 cái; máy có serial 3 cái kèm Care), hai đơn đã giao, một yêu cầu trả hàng, một yêu cầu thu cũ P13-DEMO và một hồ sơ Care (dời kỳ Care về hôm qua bằng `docker compose exec db psql`, cùng câu lệnh với `fixtures/clock.ts`). Sau đó O, D, K thao tác trên trang thật: tạo mã ưu đãi; tiếp nhận, nhận, kiểm, lập chứng từ trả hàng; hoàn tiền; nhận, kiểm định, báo giá, chốt thu cũ; tiếp nhận, kiểm, kết luận, duyệt đổi, xuất máy thay, đóng hồ sơ Care. Chạy như trên với `--flows-aftersales`.

Mode `--flows-stafforder` (D156, D157, `FlowStaffOrderChecks.cs`) cũng ghi dữ liệu và gộp vào cùng `ux-flows.json`. Nó tạo một khuyến mãi theo hóa đơn và một khuyến mãi theo sản phẩm, rồi đặt đơn giúp một khách mới và một khách đã có. Reset clone trước khi chạy lại Playwright.

Ảnh từng bước nằm trong `test-results/business-flows/ux/flow-*.png`. Kết quả từng check của harness nằm trong `result.json` cùng thư mục.

## Cấu trúc

| Thư mục | Nội dung |
| --- | --- |
| `fixtures/env.ts` | Đọc và kiểm tra môi trường |
| `fixtures/api.ts` | Actor API: CSRF, login, `command` có khóa idempotency |
| `fixtures/data.ts` | Tạo khách mới đã xác minh email, đặt đơn, đưa đơn tới hoàn tất, đọc sổ admin theo trang. Chỉ dùng command thật, không dùng SQL |
| `fixtures/admin.ts` | Ma trận quyền O/D/K/C (`expectMatrix`), lệnh thăm dò quyền, ngày theo giờ Việt Nam |
| `fixtures/clock.ts` | Ngoại lệ SQL duy nhất: dời thời gian của một đơn, một gói Care, một báo giá thu cũ (xem mục Môi trường) |
| `fixtures/goods.ts` | Sản phẩm nháp riêng mở bản EN, phiếu nhập, lô, đọc tồn (đợt 3) |
| `fixtures/aftersales.ts` | Hậu mãi (đợt 4): sản phẩm riêng có lô (`sellable`), đơn đã giao, yêu cầu trả hàng, hồ sơ hoàn tiền, thu cũ (`requestTradeIn`, `inspectedTradeIn`, `grantCredit`), ảnh bằng chứng (`evidence`), gói Care đang hiệu lực (`activeCare`) |
| `fixtures/test.ts` | Fixture Playwright: `customer` (khách mới đã đăng nhập vào trình duyệt), `as(role)` (actor nhân viên), `orders` (tự hủy đơn còn chờ khi test xong), `pageErrors` (fail nếu có lỗi JS chưa bắt) |
| `web/` | Spec storefront |
| `admin-api/` | Spec admin tầng A |
| `cross/` | Spec luồng xuyên vai trò |
| `tests/BotZone.Admin.UxChecks/Flow*.cs` | Admin tầng U (từ đợt 2): `FlowSalesChecks.cs` mode `--flows-sales`; `FlowGoodsChecks.cs` mode `--flows-goods` (đợt 3); `FlowAfterSalesChecks.cs` mode `--flows-aftersales` (đợt 4) |

## Quy tắc khi gặp bug

1. Xác định lỗi nằm ở test hay ở sản phẩm. Lỗi sản phẩm thì ghi vào `BUGS.md`.
2. Bug client (web hoặc WinForms): Claude sửa, rồi chạy lại để xác minh.
3. Bug server, quyền, command hoặc nghiệp vụ chưa rõ: hỏi Khang ngay qua hộp thoại. Câu hỏi phải có giải thích, ví dụ tái hiện và phương án sửa đề xuất.
