# 20 · Ảnh & tài nguyên: xem đúng tệp trước khi dùng · ĐÃ NGHIỆM THU

10/12/2026, đợt "20 Thư viện media" ([D86](../decisions.md)). Hồ sơ module: [modules/20.md](../modules/20.md). Khang duyệt đường đọc, việc lưu tên tệp gốc và lối nối sang trình soạn trang chủ ([D87](../decisions.md)). Đề xuất Claude tự chọn: [D88–D94](../decisions.md). Không thêm lệnh ghi, không đổi quyền, thông báo lỗi hay cơ sở dữ liệu, không thêm thư viện.

## Lỗi (F20)

Trang dùng bảng chung của ModuleView. Mỗi dòng chỉ có id, MIME, số byte và trạng thái kiểm. Mở chi tiết chỉ thấy metadata, không thấy ảnh. Khi nhiều tệp cùng loại, cùng cỡ, nhân viên nội dung không biết tệp nào là ảnh nào, và không biết trang chủ đang dùng tệp nào.

Danh sách sắp theo `id` (UUID) rồi mới phân trang, nên tệp vừa tải lên không nằm ở đầu. Tên tệp gốc không được lưu. Chọn tệp để tải lên thì chỉ biết lỗi sau khi server từ chối.

Trình soạn trang chủ (19) hiện tệp thư viện thành chuỗi `/api/media/…`.

## Sửa

**Đường đọc (D87, Khang duyệt).** Vẫn là `api/admin/data/media`, chỉ đọc, cùng route, cùng hai vai trò.

- **Thứ tự:** mới nhất trước, `id` làm khóa phụ, rồi mới phân trang.
- **Mỗi tệp có thêm:**
  - tên tệp gốc (tệp tải trước D87 không có);
  - người tải: tên, vai trò, mã nhân viên;
  - cỡ điểm ảnh, hoặc với GLB: có bản lề Hinge không, đổi màu được không, vật liệu, điểm nhấn, có vượt ngân sách điện thoại/máy tính không;
  - nơi trang chủ dùng: bản khách đang xem, bản nháp, khối số mấy, ô nào; và các bản cũ từng dùng.
- **Lọc trên server:** loại (ảnh, mô hình 3D), nơi dùng (đang dùng, chưa dùng), tìm theo tên, nguồn, điều kiện sử dụng, người tải, hoặc đúng SHA-256 của tệp.
- **Số đếm cạnh bộ lọc:** đếm trên toàn thư viện, không chỉ trang đang xem.
- **Tên tệp gốc:** khi tải tệp công khai, server lưu tên vào metadata. Nhật ký 23 dùng tên này làm nhãn.

Ghi chú ở [api-contract](../../api-contract.md).

**Trang: bàn xem ảnh (D88).**

- **Lưới ảnh thật**, chia theo ngày tải, mới nhất ở trên. Ảnh hiện thu nhỏ trên nền ô caro, mô hình 3D hiện hình đã dựng. Mỗi ô có tên tệp, cỡ, dung lượng, nhãn 3D, "Trang chủ" hoặc "Bản nháp".
- **Hai hàng lọc có số:** Tất cả · Ảnh · Mô hình 3D, và Mọi nơi · Đang dùng · Chưa dùng. Ô tìm nhận tên tệp, nguồn, người tải.
- **Khung xem lớn bên phải:**
  - ảnh: Vừa khung hoặc 100 % (kéo để xem phần khác), nhấp đúp để đổi; ảnh nhỏ không bị phóng mờ;
  - mô hình: kéo để xoay, lăn để phóng, nhấp đúp về góc đầu, bốn góc Trước · Nghiêng · Cạnh · Sau, phím mũi tên;
  - nền trắng, tối, hoặc ô caro (chỉ với ảnh) chọn bằng ba chấm ở góc khung, phím B;
  - "Xem lớn" mở cửa sổ riêng, Esc đóng.
- **Thông tin:** tên, loại và cỡ, trạng thái dùng, từng chỗ dùng (bấm để mở), các bản cũ, thông tin mô hình, nguồn (mở được liên kết), điều kiện sử dụng, người tải và lúc tải, cảnh báo tệp nặng, liên kết "Lưu bản gốc về máy…".
- **Cửa sổ hẹp hơn 860 điểm:** lưới đứng riêng, Enter mở chi tiết, "← Thư viện" trở về. Chi tiết rộng và thấp thì khung xem bên trái, thông tin bên phải.

**Xem ảnh và GLB không thêm thư viện (D89).** Ảnh giải mã bằng thành phần có sẵn của Windows. GLB được đọc và vẽ bằng bộ dựng hình viết trong ứng dụng: lưới, vật liệu, ảnh vân, ánh sáng, bóng đổ. Mô hình 120 nghìn tam giác vẽ một khung trong khoảng 155 ms.

**Thêm tệp (D90), chỉ nhân viên nội dung.** Nút Thêm tệp, Ctrl+O hoặc kéo thả tệp vào trang.

- Trang kiểm ngay trên máy theo đúng quy tắc của server: loại tệp theo nội dung, dung lượng, số điểm ảnh, WebP động, đọc được không, và tệp đã có trong thư viện chưa.
- Tệp không đạt: lý do đứng đầu danh sách, không hỏi gì thêm. Nút "Chọn tệp khác…", hoặc "Mở tệp đã có" nếu trùng.
- Tệp đạt: xem trước như khách sẽ thấy, rồi nhập nguồn và điều kiện sử dụng. Lỗi hiện ngay dưới ô, theo đúng luật server.
- Tải lên có thanh tiến độ. Xong thì tệp mới đứng đầu thư viện, được chọn sẵn, dòng trạng thái báo "Đã tải lên «tên»".
- Mất phản hồi giữa chừng: trang tìm tệp theo SHA-256 rồi báo đã lên hay chưa, không tự gửi lại.

**Nơi dùng và lối sang trình soạn (D91, D92).**

- Nhân viên nội dung: "Mở trình soạn trang chủ" khi tệp đang dùng, "Dùng trên trang chủ" khi chưa. Trình soạn mở đúng khối, đúng tab Hiển thị, đúng ô ảnh đại diện hay mô hình. Không tự đổi gì trên trang chủ.
- Trong trình soạn, ô ảnh đại diện và ô mô hình liệt kê tệp thư viện theo tên ("Thư viện · p18max.png · 940×1112", "Thư viện · duo-illustration.glb · mở/gập · đổi màu"). Trình soạn chặn sớm hai luật server đã có: mở/gập cần bản lề, nhiều màu cần vật liệu đổi màu.
- Chủ cửa hàng chỉ xem, có nút "Mở trang chủ".

**API bản cũ (D93):** băng "API đang chạy bản cũ…" trên lưới, khóa lọc nơi dùng, vẫn xếp mới nhất trước trong trang đang xem.

## Giữ nguyên

- Không có lệnh ghi mới. Tải lên vẫn là `POST /api/media` như cũ, cùng quy tắc nhận tệp và thông báo lỗi; chỉ thêm việc lưu tên tệp (D87).
- Quyền giữ nguyên: chủ cửa hàng và nhân viên nội dung đọc; chỉ nhân viên nội dung tải lên. Nhân viên đơn, kho vẫn bị từ chối (403).
- Không đổi cơ sở dữ liệu, migration, luật xuất bản trang chủ.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. API được publish lại từ mã nguồn hiện tại. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm: DLL 430E296E.

**Dữ liệu thử trên bản sao.** 3 tệp tải trước D87 (không tên) và 9 tệp có tên: 6 ảnh (PNG, JPEG, WebP, có ảnh 5120×3280) và 3 GLB (một có bản lề, một 4,7 MB không bản lề). Bản trang chủ khách đang xem (v6) dùng p18max.png ở khối 1; bản nháp r58 dùng duo-illustration.glb ở khối 2. Thêm hai tệp tải lên qua giao diện thật trong đợt này (pro-max-mat-sau.png, duo-mo-nghieng.png), thư viện còn 14 tệp.

**Server (scratchpad `fx20*.py`):** tổng 12 rồi 13 tệp, số đếm khớp, lọc loại và nơi dùng, tìm theo tên và SHA-256, nhân viên đơn bị 403. Tải lên qua giao diện: metadata có `fileName`, nhật ký `upload_media` ghi tên tệp.

**Trên giao diện thật (công cụ chụp):** tải lên thật một PNG; nhập nguồn sai bị chặn ngay dưới ô; tệp giả `.png` (thực ra là chữ), SVG, PNG 5,3 MB và tệp trùng đều bị từ chối đúng lý do; GLB mới hiện bản lề và số tam giác; cửa sổ Xem lớn; cầu nối sang trình soạn cho tệp đang dùng và tệp mới; tài khoản chủ; API cũ 18574; 1920, 1366×768, 1000×720.

**UxChecks `--media` (mới, `MediaChecks.cs`): 115/115 trên DLL 430E296E, chỉ đọc, không tải lên.**

- **Server:** mới nhất trước; số đếm cộng đủ; lọc loại, nơi dùng; tìm theo tên và SHA-256; chỗ dùng trong bản nháp khớp từng khối, từng ô của trang chủ; nhân viên đơn bị từ chối.
- **Bộ giải mã đối chiếu server:** tệp tải về khớp SHA-256; cỡ của mọi ảnh giải mã được khớp cỡ server ghi; bản lề của mọi GLB khớp `supportsFold` của server.
- **Trang ở 1920×1000, 1366×768 và 1000×720:**
  - đủ tệp (tối đa 60 một lần) đúng thứ tự server, tổng và số trên hai hàng lọc;
  - tên trên ô không bị cắt, tên dài giữ phần cuối;
  - ảnh thu nhỏ đang hiện trong lưới là ảnh thật (không trống, không một màu);
  - hàng lọc không chạy dưới khung xem; phần thông tin còn ít nhất 140 điểm, khung xem ít nhất 120 điểm;
  - mô hình được vẽ (dưới 2 giây), xoay được, nền tối, chấm nền nằm trong khung;
  - lọc mô hình, lọc đang dùng; tệp đang hiện trên trang chủ liệt kê đủ chỗ dùng;
  - chủ cửa hàng: không có Thêm tệp, không có "Dùng trên trang chủ";
  - cửa sổ hẹp: chỉ xếp chồng khi hẹp, Enter mở chi tiết, "← Thư viện" trở về.
- **Nhân viên nội dung:** SVG bị từ chối, lý do đứng đầu, không hỏi nguồn; tệp trùng có "Mở tệp đã có" và nút mở đúng tệp; ảnh mới tạo trong lúc chạy qua mọi kiểm và hỏi nguồn; nguồn "apple.com" bị chặn, dòng lỗi không bị chân khung che; không gửi tệp nào.
- **Cầu nối:** mở trình soạn đúng khối, ô mô hình hiện "Thư viện · …"; ô ảnh đại diện liệt kê đủ ảnh thư viện.
- **API cũ 18574:** băng cảnh báo vừa chỗ, khóa lọc nơi dùng, tệp vẫn mới nhất trước.

**Lỗi giả, mỗi lỗi chạy trên giao diện thật rồi khôi phục và build lại:**

| Lỗi giả | Kiểm bắt được |
|---|---|
| Đo tên ô không tính lề chữ (tên bị cắt hai lần) | `media-tile-names-fit` ở cả ba cỡ |
| Bỏ thứ tự lý do, lỗi không đứng đầu | `media-duplicate-found` |
| Bỏ cách xếp hai cột cho chi tiết thấp | `media-facts-keep-room-compact` |
| Hàng lọc dùng cả bề ngang, chạy dưới khung xem | `media-filters-clear-of-inspector-mid` |
| Tệp bị từ chối vẫn hiện ô nguồn và nút tải lên | `media-svg-refused`, `media-duplicate-found` |

**Lỗi phát hiện khi soát ảnh, đã sửa ([D94](../decisions.md)):** tên trên ô bị cắt hai lần; hàng lọc chạy dưới khung xem ở 1366; hàng nút Vừa khung / 100 % mất sau khi đổi cỡ cửa sổ; Xem lớn đứng ở "Đang dựng mô hình…"; phần thông tin giữ vị trí cuộn của tệp trước; lỗi nguồn bị chân khung che. Ngoài ra, ở 1366 và 1000×720 phần thông tin từng chỉ còn một dòng: nay chọn nền bằng chấm trên khung xem và chi tiết thấp xếp hai cột (D88).

**Hồi quy:**

- Trên DLL cuối 430E296E: `--media` 115/115, bộ đầy đủ 334/334, smoke mặc định 35, `--redesign-only` 62, `--roles-only` 16, `--inventory-only` 13, đều qua.
- Trên DLL 933826B5 (trước lần chỉnh bố cục cuối, chỉ đổi trong `MediaView`/`MediaWall`): `--audit` 88/88, `--settings` 57/57, `--promotions` 96/96, `--reports` 87/87, `--orders-only` 81/81, `--products` 73/73.

Nhật ký bản sao có những lần "lưu nháp trang chủ" mà nội dung không đổi, đã có từ 09/12. Đó là smoke có sẵn lưu thử, không phải mã của đợt này. Nội dung trang chủ trên bản sao giữ nguyên.

## Ảnh

| | Ảnh |
|---|---|
| Trước: bảng id, MIME, số byte | [ảnh](../evidence/screens/20-before-content.png) |
| Trước: chi tiết chỉ có metadata | [ảnh](../evidence/screens/20-before-detail.png) |
| Sau: nhân viên nội dung, ảnh đang hiện trên trang chủ | [ảnh](../evidence/screens/20-after-main.png) |
| Sau: mô hình 3D có bản lề, chỉ trong bản nháp | [ảnh](../evidence/screens/20-after-model.png) |
| Sau: mô hình trên nền tối | [ảnh](../evidence/screens/20-after-dark.png) |
| Sau: Xem lớn | [ảnh](../evidence/screens/20-after-viewer.png) |
| Sau: chủ cửa hàng | [ảnh](../evidence/screens/20-after-owner.png) |
| Sau: 1366×768, ảnh · mô hình | [ảnh](../evidence/screens/20-after-1366-image.png) · [ảnh](../evidence/screens/20-after-1366-model.png) |
| Sau: cửa sổ 1000×720, lưới · chi tiết | [ảnh](../evidence/screens/20-after-compact.png) · [ảnh](../evidence/screens/20-after-compact-detail.png) |
| Sau: tệp bị từ chối (SVG) | [ảnh](../evidence/screens/20-after-refused.png) |
| Sau: tệp đã có trong thư viện | [ảnh](../evidence/screens/20-after-duplicate.png) |
| Sau: GLB mới, kiểm trên máy | [ảnh](../evidence/screens/20-after-glb-staged.png) |
| Sau: ảnh mới, nguồn sai | [ảnh](../evidence/screens/20-after-new-file.png) |
| Sau: vừa tải lên | [ảnh](../evidence/screens/20-after-uploaded.png) |
| Sau: sang trình soạn, ô mô hình · ô ảnh đại diện | [ảnh](../evidence/screens/20-after-bridge-model.png) · [ảnh](../evidence/screens/20-after-bridge-image.png) |
| Sau: API bản cũ | [ảnh](../evidence/screens/20-after-old-api.png) |

## Khang cần xem

1. Bàn xem ảnh (lưới ảnh thật, khung xem lớn, xoay mô hình, nơi dùng) đã đủ để chọn đúng tệp và "xịn hơn" bảng cũ chưa?
2. Kiểm trên máy trước khi tải lên: tệp không đạt thì không hỏi nguồn, không có nút tải lên; tệp trùng thì chỉ cho mở tệp đã có. Giữ như vậy, hay vẫn cho tải lại tệp trùng?
3. Nút "Dùng trên trang chủ" chỉ mở trình soạn đúng ô, không tự gán tệp vào khối. Giữ như vậy?
4. API 5080 của Khang cần chạy mã nguồn mới. Nếu không, trang hiện băng API cũ: tệp không có tên, không biết nơi dùng.

## Kết quả nghiệm thu

Khang, 10/12/2026 ([D95](../decisions.md)): Đạt. Giữ chặn tệp trùng, chỉ cho mở tệp đã có. Giữ "Dùng trên trang chủ" chỉ mở đúng ô trong trình soạn, không tự gán tệp. Không sửa code. Bản exe trong `artifacts/admin/win-x64` có DLL 430E296E.
