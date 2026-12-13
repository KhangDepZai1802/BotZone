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

## Cấu trúc

| Thư mục | Nội dung |
| --- | --- |
| `fixtures/env.ts` | Đọc và kiểm tra môi trường |
| `fixtures/api.ts` | Actor API: CSRF, login, `command` có khóa idempotency |
| `fixtures/data.ts` | Tạo khách mới đã xác minh email, đặt đơn, đưa đơn tới hoàn tất. Chỉ dùng command thật, không dùng SQL |
| `fixtures/test.ts` | Fixture Playwright: `customer` (khách mới đã đăng nhập vào trình duyệt), `as(role)` (actor nhân viên), `orders` (tự hủy đơn còn chờ khi test xong), `pageErrors` (fail nếu có lỗi JS chưa bắt) |
| `web/` | Spec storefront |
| `admin-api/` | Spec admin tầng A |
| `cross/` | Spec luồng xuyên vai trò |
| `tests/BotZone.Admin.UxChecks/Flow*.cs` | Admin tầng U (từ đợt 2) |

## Quy tắc khi gặp bug

1. Xác định lỗi nằm ở test hay ở sản phẩm. Lỗi sản phẩm thì ghi vào `BUGS.md`.
2. Bug client (web hoặc WinForms): Claude sửa, rồi chạy lại để xác minh.
3. Bug server, quyền, command hoặc nghiệp vụ chưa rõ: hỏi Khang ngay qua hộp thoại. Câu hỏi phải có giải thích, ví dụ tái hiện và phương án sửa đề xuất.
