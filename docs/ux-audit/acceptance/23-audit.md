# 23 · Nhật ký: ai làm gì, trên hồ sơ nào, lúc nào, đổi gì · ĐÃ NGHIỆM THU

10/12/2026, đợt "23 Nhật ký" ([D78](../decisions.md)). Hồ sơ module: [modules/23.md](../modules/23.md). Khang duyệt mở rộng đường đọc `audit` (D78). Đề xuất Claude tự chọn: [D79–D84](../decisions.md). Không đổi lệnh ghi, quyền mở trang hay cơ sở dữ liệu.

## Lỗi (F23)

Trang Nhật ký dùng bảng chung của ModuleView. Câu đọc sắp theo `id` rồi mới phân trang. Vì id là UUID, trang đầu không phải các sự kiện mới nhất: người cần truy một thao tác vừa xong phải lật nhiều trang.

Mỗi dòng chỉ có id người làm, tên lệnh và id đối tượng. Không có tên người, không có mã đơn hay mã phiếu, và không thấy dữ liệu trước hay sau. Muốn biết gì thêm thì phải mở một cửa sổ chi tiết riêng.

Nhân viên chỉ đọc được danh sách lệnh của D02, kể cả khi chính mình làm lệnh khác. Ví dụ, trên bản sao, kho không thấy 105 lần lập phiếu nhập của chính mình.

## Sửa

**Đường đọc (D78, Khang duyệt).** Vẫn là `api/admin/data/audit`, chỉ đọc, cùng route.

- **Thứ tự:** sắp `occurred_at` mới nhất trước, `id` làm khóa phụ, rồi mới phân trang. Con trỏ `before` (id sự kiện cuối đã nhận) đọc tiếp mà không trùng, không sót, kể cả khi có sự kiện mới chen vào.
- **Mỗi sự kiện có thêm:**
  - tên, vai trò và mã người làm;
  - ảnh chụp dữ liệu trước và sau (khối lớn như nội dung trang chủ hay thông số sản phẩm được rút thành số mục);
  - mã lượt thao tác;
  - nhóm việc;
  - hồ sơ liên quan, gồm loại, id để mở đúng trang và mã người ta gọi, ví dụ mã đơn, mã phiếu nhập, SKU, mã ưu đãi.
- **Lọc trên server:**
  - kỳ `from`/`to` theo giờ Việt Nam;
  - người: `staff`, `customer`, `system` hoặc một người;
  - nhóm việc;
  - `q` tìm cả theo mã của hồ sơ mà sự kiện chỉ ghi id.
- **Số đếm cạnh bộ lọc:** server trả số sự kiện của từng nhóm, từng người và từng ngày, đếm trên toàn bộ dữ liệu khớp bộ lọc, không chỉ trang đang xem.
- **Phạm vi nhân viên:** danh sách lệnh của D02, cộng mọi sự kiện do chính tài khoản đó làm. Chủ đọc toàn bộ.
- **Tìm theo mã nhanh hơn (D83):** server tra các mã khớp một lần, rồi mới lọc sự kiện. Kết quả giữ nguyên, thời gian từ 3,1–3,8 giây còn 50–470 ms.

Ghi chú ở [api-contract](../../api-contract.md).

**Trang: sổ nhật ký (D79), theo khuôn sổ đơn của 02.**

- **Cột trái: nhóm việc, có số sự kiện.** Gồm Mọi hoạt động · Đơn & giao hàng · Thanh toán · Hậu mãi · Kho & nhập hàng · Sản phẩm & ưu đãi · Nội dung · Cài đặt & nhân viên · Khách trên web. Nhân viên chỉ thấy các nhóm có việc trong phạm vi của mình.
- **Trên sổ:**
  - kỳ: Tất cả · Hôm nay · 7 ngày · 30 ngày · Chọn ngày…;
  - người: Mọi người · Chỉ nhân viên · Khách trên web · Hệ thống · từng nhân viên kèm số sự kiện;
  - ô tìm nhận mã đơn, mã phiếu, SKU, mã ưu đãi, tên người hay lý do.
- **Chọn ngày… (D82):** mở một dòng "Từ … đến …" ngay dưới hàng kỳ. Hai ô ngày dùng lịch tiếng Việt của ứng dụng.
- **Sổ chia theo ngày, mới nhất ở trên.** Đầu mỗi ngày ghi tổng sự kiện của cả ngày theo bộ lọc. Mỗi sự kiện có hai dòng:
  - giờ tới giây · việc đã làm · hồ sơ, kèm kết quả ở bên phải (Đã duyệt, Từ chối, Thành công…);
  - người làm · vai trò · lý do.
- **Tải thêm:** mỗi lần 100 sự kiện; cuộn tới cuối thì tải tiếp theo con trỏ. Rời trang rồi quay lại vẫn giữ bộ lọc.

**Chi tiết một sự kiện (D80), ở cột phải.**

- Việc đã làm, giờ đầy đủ và bao lâu trước, kết quả.
- Hồ sơ, người thực hiện (kèm mã nhân viên), lý do.
- Phần **Thay đổi**: trường đã đổi (cũ → mới), kết quả lệnh ghi lại, rồi tình trạng lúc trước. Ví dụ "Trạng thái: Chờ xử lý → Đã xác nhận", "Bản 34 → 35" kèm phí giao, thời hạn trả hàng lúc trước.
- Nút chính mở đúng hồ sơ trên trang của nó: Mở đơn, Mở đề nghị điều chỉnh, Mở cài đặt cửa hàng… Nút chỉ hiện khi vai trò được mở trang đó.
- Nút "Mọi sự kiện của …" lọc cả nhật ký theo hồ sơ đó.
- Cuối cột ghi mã sự kiện và nhắc rằng nhật ký chỉ ghi thêm, không sửa hay xóa được.

**Khổ nhỏ (D81).**

- **1366×768:** mã hồ sơ được dùng hết chỗ trống. Dòng chật thì chỉ giữ mã, vì tên việc đã nói loại hồ sơ. Ghi chú và giờ không còn bị cắt.
- **Cửa sổ hẹp hơn 860 điểm:**
  - cột nhóm gập thành một nút;
  - chi tiết mở đè lên sổ, có nút "← Nhật ký";
  - Enter mở chi tiết trước, giống sổ đơn 02.

**API bản cũ:** trang hiện băng "API đang chạy bản cũ…" trọn dòng, chỉ sắp theo thời gian trong trang đang xem và khóa bộ lọc.

## Giữ nguyên

- Không có lệnh ghi mới. Trang chỉ đọc, và nhật ký vẫn chỉ ghi thêm.
- Quyền mở trang giữ nguyên: bốn vai trò như trước. Danh sách lệnh D02 của từng vai trò giữ nguyên; chỉ thêm sự kiện do chính người đó làm (D78).
- Không đổi cơ sở dữ liệu, migration hay cách các lệnh ghi nhật ký.

## Kiểm tra

Mọi kiểm tra chạy trên API thử 18572 với bản sao `botzone_baseline_test_claude_ux`. API này được publish từ mã nguồn hiện tại, Infrastructure 93016039, khớp bản Release. Không đụng DB `botzone` hay API 5080. Bản admin đã kiểm là DLL 1C2F64F3.

**Server (scratchpad `a23.py`, `a23b.py`, `srch.py`).**

- **Thứ tự:** 4 vai trò đều đọc mới nhất trước.
- **Đi hết dữ liệu (2256 sự kiện lúc đó):** đi bằng con trỏ (trang 37 sự kiện) và đi theo trang cho cùng một danh sách. Danh sách này không trùng, không sót, và giống hệt thứ tự `ORDER BY occurred_at DESC, id DESC` của SQL.
- **Sự kiện cùng thời điểm:** bản sao có 48 nhóm. Nhóm lớn nhất có 35 sự kiện cùng một micro giây, nằm ở hàng 1764–1798, vắt qua ranh giới trang ở hàng 1776. Thứ tự vẫn đúng, đúng điều kiện nghiệm thu trong hồ sơ module.
- **Phạm vi:**
  - nhân viên đơn chỉ thấy lệnh D02 của mình và việc của chính mình;
  - kho thấy cả lần lập phiếu nhập của mình;
  - nhân viên nội dung chỉ thấy nhóm Nội dung.
- **Bộ lọc:** kỳ, nhóm, người, tìm theo mã đơn, mã phiếu và SKU đều đúng. Tham số lạ (`actor` sai, `before` không có, `q=%`, `pageSize=0` hay `500`, kỳ ngược) đều trả kết quả rỗng hoặc bị bỏ qua, không có lỗi 500.
- **Tìm theo mã (D83):** kết quả trước và sau khi sửa giống hệt nhau ở 52/52 cặp (4 vai trò × 13 từ khóa).
- **Thời gian một lần đọc:** 15–135 ms.

**UxChecks `--audit` (mới, `AuditChecks.cs`): 88/88, chỉ đọc.**

- **Chữ:** trạng thái trước của đơn và trạng thái sau của lệnh ghép thành một dòng. Id và mã đã nêu được ẩn. Quyết định ghi rõ chiều (Từ chối, Đã duyệt). Cài đặt ghi tên trường bằng chữ.
- **Server:** đọc mới nhất trước, các nhóm cộng đủ tổng, đi 300 sự kiện bằng con trỏ, các bộ lọc, phạm vi của 3 vai trò nhân viên.
- **Trang ở 1920×1000 và 1000×720:**
  - 100 sự kiện đầu và thứ tự của chúng;
  - dòng không bị cắt, kể cả mã hồ sơ khi dòng còn chỗ;
  - tổng của cả ngày ở đầu ngày, số trên cột nhóm;
  - chi tiết và nút mở trên một sự kiện đơn;
  - nhóm Kho, tìm theo mã đơn, tải thêm 100 không trùng, Hôm nay;
  - dòng chọn ngày: nằm trong cửa sổ, chặn ngày đầu sau ngày cuối, tổng 7 ngày khớp server;
  - dòng trạng thái;
  - ở cửa sổ hẹp: Enter mở chi tiết, "← Nhật ký" trở về, nút nhóm gập hiện trọn nhãn (đo trên thiết bị của chính nút).
- **Kho:** trang khớp phạm vi server. Cột nhóm hiện đúng các nhóm có việc, và đủ cao để thấy hết.
- **API cũ 18574:** băng cảnh báo trọn dòng, bộ lọc bị khóa, sự kiện vẫn mới nhất ở trên.
- Không gửi lệnh nào.

**Lỗi giả, mỗi lỗi chạy trên giao diện thật rồi khôi phục và build lại:**

1. Ba lỗi cùng lúc: đảo thứ tự ngày, lệch số đếm nhóm Kho, đổi chữ "Đã xác nhận". 9 kiểm tra trượt, mỗi lỗi đều bị bắt.
2. Mã hồ sơ quay về cách rút cũ: `audit-lines-not-cut-wide` trượt ở 5 dòng.
3. Bỏ bước xếp lại cột nhóm sau lần tải đầu: `audit-staff-rail-only-own-lines` trượt (cột cao 57 điểm, cần 257).
4. Đo nhãn nút gập theo cách cũ (D84): `audit-rail-button-whole-compact` trượt.
5. Bỏ bước xếp lại khi đổi nhóm bằng code: lần đầu không bị bắt, vì kiểm lúc đó dùng chính số đo bị sai của trang. Lần chạy này dẫn tới việc tìm ra D84. Sau khi bộ kiểm tự đo chữ trên thiết bị của nút, chạy lại thì `audit-rail-button-whole-compact` trượt.

**Lỗi phát hiện khi soát ảnh, đã sửa ([D81–D84](../decisions.md)):**

- mã hồ sơ bị cắt dù dòng còn chỗ;
- kho chỉ thấy "Mọi hoạt động" ở cột nhóm;
- băng API cũ chỉ hiện "API đan…";
- lịch chọn ngày của Windows hiện tiếng Anh, ngày kiểu Mỹ;
- ở 1366, nhãn, ghi chú và giờ bị cắt;
- nút nhóm gập bị cắt ở 125%, kể cả ở sổ đơn 02.

Kiểm của trang cũ chưa bắt được hai lỗi trong số này: cột nhóm của kho và nút gập. Nay đã có kiểm cho cả hai, và lỗi giả 3 và 4 chứng minh các kiểm đó bắt được.

**Hồi quy trên DLL 1C2F64F3:** 

- Bộ đầy đủ 334/334.
- `--audit` 88/88.
- Các module khác:
  - `--purchases` 58/58, `--trade-ins` 61/61, `--care` 56/56, `--returns` 49/49, `--refunds` 31/31;
  - `--payments` 23/23, `--stock-counts` 36/36, `--order-queue` 68/68, `--overview-dialogs` 31/31;
  - `--products` 73/73, `--product-stats` 111/111, `--reports` 87/87, `--inventory-labels-only` 19/19;
  - `--settings` 57/57, `--promotions` 96/96, `--orders-only` 81/81 (sổ đơn 02 sau D84);
  - `--lot-selection` 39/39 khi chạy riêng. Chạy nối chuỗi thì 2 kiểm bấm tiêu đề cột trượt; hiện tượng này đã có từ trước và không liên quan đợt này.
- Smoke: default 35, redesign 62, roles 16, inventory 13, đều đạt.

## Ảnh

| | Ảnh |
|---|---|
| Trước: bảng sắp theo id, chỉ có id | [ảnh](../evidence/screens/23-main.png) |
| Sau: chủ cửa hàng, 1920 | [ảnh](../evidence/screens/23-after-main.png) |
| Sau: tìm một mã đơn, dòng thay đổi trạng thái | [ảnh](../evidence/screens/23-after-order.png) |
| Sau: nhóm Cài đặt, bản 34 → 35 | [ảnh](../evidence/screens/23-after-settings.png) |
| Sau: lọc theo người | [ảnh](../evidence/screens/23-after-people.png) |
| Sau: Hôm nay | [ảnh](../evidence/screens/23-after-today.png) |
| Sau: Chọn ngày… (D82) | [ảnh](../evidence/screens/23-after-range.png) |
| Sau: 1366×768 | [ảnh](../evidence/screens/23-after-1366.png) |
| Sau: 1366×768, tìm mã đơn | [ảnh](../evidence/screens/23-after-1366-order.png) |
| Sau: cửa sổ 1000×720, sổ | [ảnh](../evidence/screens/23-after-compact.png) |
| Sau: cửa sổ 1000×720, chi tiết | [ảnh](../evidence/screens/23-after-compact-detail.png) |
| Sau: nhân viên đơn, 1920 · 1366 | [ảnh](../evidence/screens/23-after-nv01.png) · [ảnh](../evidence/screens/23-after-nv01-1366.png) |
| Sau: kho, 1920 · 1366 | [ảnh](../evidence/screens/23-after-warehouse.png) · [ảnh](../evidence/screens/23-after-warehouse-1366.png) |
| Sau: nhân viên nội dung, 1920 · 1366 | [ảnh](../evidence/screens/23-after-content.png) · [ảnh](../evidence/screens/23-after-content-1366.png) |
| Sau: API bản cũ | [ảnh](../evidence/screens/23-after-old-api.png) |
| 02 sau D84: nút trạng thái gập, 1000×720 | [ảnh](../evidence/screens/02-after-compact-rail.png) |

## Khang cần xem

1. Sổ nhật ký (nhóm việc, kỳ, người, tìm mã, chi tiết trước → sau, nút mở hồ sơ) đã rõ và "xịn hơn" bảng cũ chưa?
2. "Mọi hoạt động" gồm cả 420 sự kiện của khách trên web (lưu giỏ, yêu thích, địa chỉ). Giữ như vậy cho nhật ký đầy đủ, hay mặc định chỉ hiện việc của nhân viên?
3. D84 sửa thành phần dùng chung với sổ đơn 02 (nút trạng thái gập ở cửa sổ hẹp). Giữ bản sửa này?
4. API 5080 của Khang cần chạy mã nguồn mới. Nếu không, trang Nhật ký chỉ sắp trong trang đang xem và khóa bộ lọc.

## Kết quả nghiệm thu

Khang, 10/12/2026 ([D85](../decisions.md)): Đạt. Giữ "Mọi hoạt động" đầy đủ, gồm cả việc của khách trên web. Giữ bản sửa D84 trong sổ đơn 02. Không sửa code. Đợt kế: 20 Thư viện media ([D86](../decisions.md)).
