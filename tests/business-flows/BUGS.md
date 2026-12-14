# Sổ bug — bộ test luồng nghiệp vụ

Ghi mọi bug mà test phát hiện, kể cả bug đã sửa. Một bug giữ nguyên ID từ lúc ghi đến khi đóng.

## Mức độ

| Mức | Khi nào |
| --- | --- |
| **S1 Nghiêm trọng** | Sai tiền, tồn, điểm hoặc số dư; mất hay ghi trùng dữ liệu; vượt quyền; khách không đặt hàng hoặc không thanh toán được |
| **S2 Cao** | Chặn một luồng của một vai trò, không có cách vòng |
| **S3 Trung bình** | Sai trạng thái hoặc sai hiển thị, nhưng có cách vòng |
| **S4 Nhẹ** | Chữ, bố cục, thẩm mỹ |

## Trạng thái

| Trạng thái | Nghĩa |
| --- | --- |
| Mới | Vừa ghi |
| Chờ Khang quyết | Cần đổi server, quyền, command hoặc nghiệp vụ chưa rõ. Đã hỏi Khang qua hộp thoại, kèm ví dụ và đề xuất sửa |
| Đang sửa | Đang sửa |
| Đã sửa | Đã sửa, chờ chạy lại |
| Đã xác minh | Test fail trước khi sửa và pass sau khi sửa; ghi cả hai lần chạy trong RUNS.md |
| Không sửa | Khang quyết không sửa; ghi lý do |

**Phía lỗi:**

- **client:** web hoặc WinForms. Claude tự sửa.
- **server:** API, service, quyền, command. Phải hỏi Khang trước khi sửa.

## Tổng hợp

| Mức | Mới | Chờ Khang quyết | Đang sửa / Đã sửa | Đã xác minh | Không sửa |
| --- | --- | --- | --- | --- | --- |
| S1 | 0 | 0 | 0 | 0 | 0 |
| S2 | 0 | 0 | 0 | 0 | 0 |
| S3 | 0 | 0 | 0 | 6 | 0 |
| S4 | 0 | 0 | 0 | 6 | 0 |

## Danh sách

| ID | Mức | Phía | Module / khu vực | Mô tả ngắn | Test case | Trạng thái | Commit sửa | Ghi chú |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| BUG-001 | S3 | client | W13 Care (`/vi/care`, tab Bảo hành) | Gói Care chưa đến hạn, hết hạn, chưa kích hoạt hoặc đang có hồ sơ vẫn ghi "Có hiệu lực" và bật nút "Yêu cầu bảo hành"; khách điền xong mới bị server từ chối | WEB-CARE-001, WEB-CARE-003 | Đã xác minh | 4b22bac | Sửa trong `WarrantyArea` (account-services.tsx) |
| BUG-002 | S4 | client | Toàn storefront (`records.date`) | Ngày thuần (ví dụ ngày bắt đầu Care) hiện kèm giờ "07:00" | WEB-CARE-001 | Đã xác minh | 4b22bac | Sửa `date()` trong records.ts |
| BUG-003 | S4 | client | W05 Yêu thích (`/vi/wishlist`) | Trang yêu thích trống hiện "Chưa có sản phẩm phù hợp – Thử từ khóa khác hoặc xóa bộ lọc" kèm nút "Xóa bộ lọc" vô tác dụng | WEB-WSH-001, WEB-WSH-004 | Đã xác minh | 4b22bac | Sửa `Catalogue` (storefront.tsx) |
| BUG-004 | S3 | server | Hoàn tiền / đơn đối soát (`AfterSalesFinance.Refund`, `ReadService.OrderDetail`) | Đơn tiền về muộn đã hoàn đủ vẫn ở "Chờ đối soát" mãi; API đơn của khách không trả các lần hoàn | X02-005, X02-006 | Đã xác minh | 5284878 | Khang chọn phương án A ngày 14/12/2026 (D137) |
| BUG-005 | S3 | client | W10 chi tiết đơn (`commerce.tsx`) | Đơn hết hạn, chờ đối soát hoặc đã hủy vẫn ghi "Đơn đang được chuẩn bị…", "Hóa đơn sẽ có tại đây…"; đơn chuyển khoản bị nhắc "chưa thu COD"; không hiện số đã hoàn | X02-001, X02-002, X02-007, WEB-ORD-003 | Đã xác minh | 5284878 | Câu chữ Khang duyệt ngày 14/12/2026 |
| BUG-006 | S3 | server | 06 Sản phẩm (`update_variant`) | Sửa phiên bản không theo quy tắc Care của lúc tạo: lưu được Care khi bảo hành tiêu chuẩn 0 tháng; lưu không kèm trường phí Care thì phí thành 0 ₫ (web mời "BotZone Care + 0 ₫") | ADM-06-A-008 | Đã xác minh | 09a3365 | D138: cùng quy tắc lúc tạo; trang 06 chặn trong form |
| BUG-007 | S4 | server | 10 Kiểm kê (`approve_stock_adjustment`) | Duyệt phiếu trừ nhiều hơn số trong lô (không đơn nào giữ) bị từ chối với mã `STOCK_RESERVED` "không được làm thiếu phần đang giữ cho đơn", trong khi chẳng có đơn nào giữ | ADM-10-A-007 | Đã xác minh | 09a3365 | D139: mã riêng STOCK_SHORT. Tồn không sai, chỉ lý do sai |
| BUG-008 | S4 | client | 10 Kiểm kê (`StockCountsView`) | Cùng trường hợp BUG-007, trang ghi "Vướng hàng giữ cho đơn" và "lô sẽ còn -1, ít hơn 0 đang giữ cho đơn. Xử lý đơn trước" | ADM-10-U-002 | Đã xác minh | 09a3365 | Claude tự sửa theo D139 |
| BUG-009 | S4 | server | 08 Nhà cung cấp (`save_supplier`) | Server không kiểm gì: lưu được nhà cung cấp mã trống, tên trống, mã chữ thường. Trang 08 có chặn, nhưng API thì không | ADM-08-A-006 | Đã xác minh | 09a3365 | D140: server kiểm như trang 08 |
| BUG-010 | S4 | server | 09 Nhập hàng (`approve_purchase`) | Duyệt được phiếu có SKU đã ngừng bán sau khi lập (lúc lập thì bị chặn `SKU_INACTIVE`; nhà cung cấp ngừng thì duyệt bị chặn) | ADM-09-A-011 | Đã xác minh | 09a3365 | D141: duyệt cũng chặn SKU ngừng |
| BUG-011 | S3 | server | 13 Trả hàng (`resolve_return`) | D ghi "gửi trả hàng" kèm mã vận đơn được cho hồ sơ bị từ chối ngay khi tiếp nhận, dù hàng chưa bao giờ về cửa hàng; khách nhận thông báo có mã vận đơn của một kiện không tồn tại | ADM-13-A-008 | Đã xác minh | cb19ff9 | D142: server chặn |
| BUG-012 | S3 | client | W13 / tab Bảo hành (`OrderStatus`, commerce.tsx) | Khi K vừa kết luận "không sửa được", web báo khách "Đã duyệt thay thế" dù O chưa duyệt gì (O còn có thể hoàn tiền hoặc từ chối) | X05-002 | Đã xác minh | cb19ff9 | Claude tự sửa nhãn |

## Chi tiết từng bug

Mỗi bug có một mục `### BUG-NNN — tiêu đề`, gồm:

- bước tái hiện
- kết quả thực tế và kết quả mong đợi
- bằng chứng (ảnh, trace, đường dẫn đến `test-results/…`)
- phương án sửa đề xuất
- quyết định của Khang, nếu có
- lần chạy xác minh

### BUG-001 — Thẻ Care cho gửi yêu cầu khi gói chưa đến hạn

- **Tái hiện:**
  1. Khách mới mua một sản phẩm có Care. Đơn được duyệt, bàn giao và giao.
  2. Khách mở `/vi/care`.
  3. Thẻ ghi "Có hiệu lực", thời hạn "13/12/2027 → 13/12/2028", nút "Yêu cầu bảo hành" đang bật.
  4. Khách bấm nút, điền mô tả, bấm "Gửi yêu cầu".
  5. Hiện lỗi "Gói Care chưa đến hạn, đã hết hạn hoặc đã bị hủy."
- **Nguyên nhân:**
  - UI chỉ hiện `state` của gói và luôn bật nút.
  - Server (`AfterSalesWarranty.RequestWarranty`) chỉ nhận yêu cầu khi gói `active`, hôm nay (giờ Việt Nam) nằm trong `[starts_on, ends_on)`, và gói không có hồ sơ chưa đóng.
  - Care là gói gia hạn, nên luôn bắt đầu sau thời hạn bảo hành tiêu chuẩn.
- **Sửa (client):** `WarrantyArea.coverage()` áp dụng cùng quy tắc với server.
  - Gói chưa đến hạn: badge "Chưa đến hạn" kèm dòng "Care bắt đầu từ {ngày}, sau thời hạn bảo hành tiêu chuẩn."
  - Gói hết hạn: badge "Đã hết hạn".
  - Gói đang có hồ sơ: "Thiết bị đang có hồ sơ bảo hành chưa xong."
  - Mọi trường hợp trên đều khóa nút, và lý do gắn với nút qua `aria-describedby`.
- **Xác minh:** WEB-CARE-001 và WEB-CARE-003 fail trên bản storefront cũ lúc 13/12/2026 22:5x (thẻ ghi "Có hiệu lực", nút bật), và pass sau khi rebuild (RUNS.md, dòng "Xác minh BUG-001, BUG-002").
- **Quyết định của Khang (13/12/2026)** cho câu hỏi "khách không có đường yêu cầu bảo hành tiêu chuẩn trên web": đây là thiết kế đúng, vì bảo hành tiêu chuẩn xử lý tại cửa hàng. Chỉ thêm dòng hướng dẫn trên trang Care và trên chi tiết đơn đã giao (client). WEB-CARE-001 kiểm tra cả hai dòng.

### BUG-002 — Ngày thuần hiện kèm "07:00"

- **Tái hiện:** thẻ Care ghi "Gia hạn từ 07:00 13 thg 12, 2027 đến 07:00 13 thg 12, 2028".
- **Nguyên nhân:** `records.date()` hiểu `YYYY-MM-DD` là nửa đêm UTC, rồi định dạng theo giờ Việt Nam và có in giờ.
- **Sửa (client):** chuỗi `YYYY-MM-DD` chỉ in ngày (định dạng theo UTC, `dateStyle: medium`).
- **Xác minh:** WEB-CARE-001 kiểm thẻ có "13 thg 12, 2027" và không có "07:00". Pass sau khi rebuild.

### BUG-003 — Trang yêu thích trống nói về bộ lọc

- **Tái hiện:**
  1. Khách lưu một sản phẩm yêu thích, sau đó bỏ yêu thích sản phẩm đó.
  2. Khách mở `/vi/wishlist`.
  3. Trang hiện "Hiển thị 0 trong 0 sản phẩm", "Chưa có sản phẩm phù hợp", "Thử một từ khóa khác hoặc xóa bộ lọc." và nút "Xóa bộ lọc".
  4. Khách chưa dùng bộ lọc nào, nên bấm nút không có tác dụng.
- **Mong đợi:** trang nói rõ chưa có sản phẩm yêu thích và có đường đi khám phá sản phẩm.
- **Sửa (client):** `Catalogue` khi ở chế độ yêu thích và danh sách không có sản phẩm nào trong danh mục:
  - Hiện "Chưa có sản phẩm yêu thích".
  - Hiện "Nhấn biểu tượng trái tim trên sản phẩm để lưu lại và xem tiếp khi cần."
  - Hiện link "Khám phá sản phẩm".
  - Nếu có yêu thích nhưng bộ lọc loại hết thì vẫn giữ thông báo bộ lọc (WEB-WSH-004).
- **Xác minh:**
  - WEB-WSH-001 fail trên bản cũ (13/12/2026 22:58, ảnh `test-failed-1.png` của web-mobile).
  - Pass sau khi rebuild storefront lúc 23:04 (W03–W05: 18/18).

### BUG-004 — Đơn đối soát đã hoàn đủ không bao giờ đóng

- **Tái hiện:**
  1. Khách đặt đơn chuyển khoản, đơn quá hạn nên sang `expired`.
  2. Tiền về muộn: D ghi nhận, đơn sang `reconciliation` (đúng).
  3. O hoàn tiền thành công (`execute_refund`, outcome `success`). Hồ sơ hoàn tiền hết số phải hoàn.
  4. Đơn vẫn `reconciliation`. Web của khách vẫn "Chờ đối soát"; WinForms vẫn xếp đơn vào "Cần kiểm tra thanh toán" của D.
  5. API `/api/orders/{id}` của khách không có danh sách lần hoàn, nên web không thể cho khách biết đã được hoàn.
- **Bằng chứng:** probe ngày 14/12/2026 trên clone e2e. Golden có 8 đơn `reconciliation`, 5 đơn trong đó đã hoàn đủ từ trước (301137, 1E5D58, 608A74, BC6264, E33438).
- **Mong đợi:** hoàn đủ thì đơn đóng lại; khách thấy số đã hoàn.
- **Quyết định của Khang (14/12/2026, phương án A, D137):** hoàn xong thì đóng đơn.
- **Sửa (server):**
  - `AfterSalesFinance.Refund`: sau lần hoàn `success` của hồ sơ đơn (không phải chứng từ giảm), `CloseRefundedOrder` chuyển đơn `reconciliation`/`expired` có khoản thu sang `cancelled` khi không còn quỹ nào phải hoàn. Cả nhánh "không còn gì để hoàn" cũng đóng. Kết quả trả thêm `orderClosed`.
  - `ReadService.OrderDetail` (không phải kho): thêm `refunds` (id, credit_note_id, status, amount_vnd, completed_at).
  - 5 đơn cũ trong DB để nguyên, không viết script (Khang chọn khi nghiệm thu đợt 2, 14/12/2026). O bấm hoàn lại trên đơn đó cũng sẽ đóng đơn (nhánh không còn gì để hoàn).
- **Xác minh:** X02-005, X02-006 pass trên API rebuild (Infrastructure 75E874D3, 14/12/2026 02:21); trước khi sửa probe cho thấy đơn vẫn `reconciliation` (bước 4).

### BUG-005 — Web nói sai trạng thái đơn hết hạn, đối soát, đã hủy

- **Tái hiện:**
  1. Mở chi tiết đơn ở `/vi/orders/{id}` khi đơn `expired`, `reconciliation` hoặc `cancelled`.
  2. Khung giao hàng ghi "Đơn đang được chuẩn bị…".
  3. Khung hóa đơn ghi "Hóa đơn sẽ có tại đây…" (cả khi đơn đối soát, sẽ không bao giờ có hóa đơn).
  4. Đơn chuyển khoản chưa có khoản thu bị nhắc "Đã giao không đồng nghĩa đã thu COD".
  5. Đơn đối soát vẫn hiện nút mô phỏng MoMo/Visa.
  6. Đơn đã hoàn không có dòng nào về số đã hoàn.
- **Sửa (client, `src/components/commerce.tsx`; câu chữ Khang duyệt 14/12/2026):**
  - Khung giao hàng theo trạng thái:
    - `cancelled`: "Đơn đã hủy nên sẽ không được giao."
    - `expired`: "Đơn đã hết hạn thanh toán nên sẽ không được giao."
    - `reconciliation`: "Khoản thanh toán đến sau khi đơn hết hạn. BotZone đang đối soát để hoàn lại cho bạn; đơn sẽ không được giao."
    - Có bản tiếng Anh tương ứng.
  - Ẩn khung chờ hóa đơn khi đơn đối soát.
  - Câu nhắc COD chỉ cho đơn COD; đơn khác ghi "Chưa ghi nhận khoản thu."
  - Ẩn nút mô phỏng khi đối soát.
  - Mỗi lần hoàn `completed` hiện một dòng "Đã hoàn demo" kèm số tiền.
- **Xác minh:** X02-001 fail trên bản storefront cũ (14/12/2026 khoảng 02:19: khung giao hàng vẫn "Đơn đang được chuẩn bị", đơn chuyển khoản bị nhắc COD). Sau khi rebuild lúc 02:21: X02-001…007 và WEB-ORD-003 pass (8/8).

### BUG-006 — Sửa phiên bản không theo quy tắc Care của lúc tạo

- **Tái hiện (trên clone e2e, 14/12/2026):**
  1. O tạo phiên bản có bảo hành 12 tháng, không có Care.
  2. O sửa phiên bản (`update_variant`, trang 06 "Sửa giá / mở bán"): bảo hành tiêu chuẩn 0 tháng, phí Care 200.000 ₫. Server trả 200.
  3. Lúc tạo (`create_variant`) cùng dữ liệu này bị 400 "Care cần thời hạn bảo hành tiêu chuẩn."
  4. Web mời "BotZone Care + 200.000 ₫ · 12 months of hardware coverage after the 0-month standard warranty".
  5. Gọi `update_variant` không có trường `careFeeVnd`: server ghi phí Care = 0 (trước đó là không có Care). Web coi "0" là có Care và hiện "BotZone Care + 0 ₫".
- **Nguyên nhân:** `CommandService.Profile` nhánh `update_variant` không có kiểm `fee is null || months > 0`; `p.Money("careFeeVnd")` trả 0 khi thiếu trường.
- **Trang 06:** form gửi đủ trường (ô phí Care trống thì gửi null), nên bước 5 chỉ xảy ra khi gọi API trực tiếp. Bước 2 thì làm được trên trang.
- **Quyết định (Khang, 14/12/2026, D138):** `update_variant` theo đúng quy tắc của `create_variant`.
- **Sửa (server, `CommandService.cs`):** thiếu trường `careFeeVnd` thì giữ phí Care đã lưu; `""` hoặc null nghĩa là không có Care; có Care mà bảo hành tiêu chuẩn 0 tháng → 400 `VALIDATION_ERROR` "Care cần thời hạn bảo hành tiêu chuẩn." Trang 06 báo lỗi ngay trong form trước khi gửi (`NativeCommandForm.cs`, ô bảo hành: "Care cần thời hạn bảo hành tiêu chuẩn: đặt bảo hành trên 0 tháng, hoặc để trống phí Care.").
- **Xác minh:** ADM-06-U-003 fail trên bản WinForms cũ (~09:48), pass trên bản đã sửa (~09:51). ADM-06-A-008 fail trên API 75E874D3 (~09:20 14/12/2026), pass trên API 8520728D (09:31).

### BUG-007 — Trừ quá số trong lô bị từ chối với lý do "đang giữ cho đơn"

- **Tái hiện:** lô phụ kiện 2 cái, không có đơn nào giữ. K đề nghị −3. O duyệt → 409 `STOCK_RESERVED` "Điều chỉnh không được làm thiếu phần đang giữ cho đơn."
- **Thực tế:** tồn không đổi (đúng), nhưng lý do làm O đi tìm một đơn không tồn tại.
- **Nguyên nhân:** `InventoryService.ApproveAdjustment` dùng một điều kiện `qty_on_hand + delta >= qty_reserved` cho cả hai trường hợp.
- **Quyết định (Khang, 14/12/2026, D139):** mã riêng `STOCK_SHORT`.
- **Sửa (server, `InventoryService.cs`):** kiểm `qty_on_hand + delta >= 0` trước, trả 409 `STOCK_SHORT` "Lô chỉ còn 2, không trừ được 3. Đếm lại hoặc từ chối." (có bản tiếng Anh). `STOCK_RESERVED` chỉ còn cho trường hợp vướng đơn thật.
- **Xác minh:** ADM-10-A-007 fail trên API 75E874D3, pass trên API 8520728D (09:31 14/12/2026). ADM-10-A-006 (vướng đơn thật) vẫn `STOCK_RESERVED`.

### BUG-008 — Trang Kiểm kê nói "đang giữ cho đơn" và hiện số âm khi phiếu trừ quá số trong lô

- **Tái hiện:** cùng dữ liệu BUG-007. Thẻ phiếu gắn nhãn "Vướng hàng giữ cho đơn"; khung quyết định ghi "Chưa duyệt được: lô sẽ còn -1, ít hơn 0 đang giữ cho đơn. Xử lý đơn trước, hoặc từ chối."
- **Nguyên nhân:** `StockCountsView.Readiness` và thẻ phiếu chỉ có một nhánh `OnHand + Delta < Reserved`.
- **Sửa (client, `StockCountsView.cs`, D139):** tách nhánh lô không đủ hàng. Thẻ phiếu gắn "Lô không đủ hàng"; khung quyết định ghi "Chưa duyệt được: lô chỉ còn 2, không trừ được 3. Đếm lại hoặc từ chối." Nhánh "Vướng hàng giữ cho đơn" chỉ còn cho trường hợp lô đủ hàng nhưng vướng đơn.
- **Xác minh:** ADM-10-U-002 fail trên bản WinForms cũ (~09:48 14/12/2026), pass trên bản đã sửa (~09:51).

### BUG-009 — Server lưu nhà cung cấp không có mã hoặc tên

- **Tái hiện:** gọi `save_supplier` với `name: ""` → 200, có nhà cung cấp không tên trong bộ chọn lập phiếu nhập. Mã trống, mã 1 ký tự cũng lưu được (chỉ bị 409 khi trùng một mã trống đã có).
- **Trang 08:** đã chặn trước khi gửi (mã 2–40 ký tự, viết hoa, không trùng; tên bắt buộc). Server thì không kiểm gì (`CommandService.Profile`, nhánh `save_supplier`).
- **Quyết định (Khang, 14/12/2026, D140):** server kiểm như trang 08.
- **Sửa (server, `CommandService.cs`):** mã cắt khoảng trắng, viết hoa, 2–40 ký tự; tên 1–200 ký tự; liên hệ tối đa 500 ký tự; sai thì 400 `VALIDATION_ERROR`. Server lưu giá trị đã chuẩn hóa.
- **Xác minh:** ADM-08-A-006 fail trên API 75E874D3, pass trên API 8520728D (09:31 14/12/2026).

### BUG-010 — Duyệt được phiếu nhập có SKU đã ngừng bán

- **Tái hiện:** K lập phiếu 2 cái cho SKU X. O ngừng bán X (`update_variant active=false`). O duyệt phiếu → 200 `approved`; K nhận hàng thì kho có thêm hàng của SKU đã ngừng.
- **So sánh:** lập phiếu với SKU ngừng bị 409 `SKU_INACTIVE`; duyệt phiếu của nhà cung cấp ngừng bị 409 `SUPPLIER_INACTIVE`. Trang 09 chỉ ghi "· ngừng bán" cạnh dòng, nút duyệt vẫn bật.
- **Quyết định (Khang, 14/12/2026, D141):** duyệt cũng chặn SKU ngừng bán.
- **Sửa (server, `InventoryService.cs`):** `approve_purchase` trả 409 `SKU_INACTIVE` "Phiếu có SKU đã ngừng bán: X. Mở bán lại SKU hoặc lập phiếu mới.", phiếu vẫn nháp. Trang 09 (`PurchasesView.cs`) gắn nhãn "Có SKU ngừng bán" cho phiếu nháp, khóa nút Duyệt và ghi "Phiếu có SKU đã ngừng bán: …. Mở bán lại SKU ở trang Sản phẩm, hoặc lập phiếu mới."
- **Xác minh:** ADM-09-U-004 fail trên bản WinForms cũ (~09:48), pass trên bản đã sửa (~09:51). ADM-09-A-011 fail trên API 75E874D3, pass trên API 8520728D (09:31 14/12/2026).

### BUG-011 — Gửi trả được hồ sơ trả hàng bị từ chối khi tiếp nhận

- **Tái hiện:** khách gửi yêu cầu trả hàng. D từ chối tiếp nhận (`approve_return_intake approve=false`), nên hàng không được gửi về cửa hàng. D gọi `resolve_return` kèm mã vận đơn → 200; hồ sơ ghi bước gửi trả, khách nhận thông báo có mã vận đơn của một kiện không tồn tại.
- **Nguyên nhân:** `AfterSalesService.ResolveReturn` chỉ kiểm hồ sơ đã bị từ chối và chưa gửi trả lần nào, không kiểm hàng đã về kho hay chưa.
- **Quyết định (Khang, 14/12/2026, D142):** server chặn.
- **Sửa (server, `AfterSalesService.cs`):** gửi trả chỉ được khi kho đã nhận và kiểm hàng của hồ sơ; nếu chưa, 409 "Hồ sơ bị từ chối khi tiếp nhận, hàng chưa về cửa hàng nên không có gì để gửi trả." Hồ sơ cũ (trước khi hồ sơ lưu từng bước) chỉ có tình trạng hàng cũng được tính là đã kiểm.
- **Xác minh:** ADM-13-A-008 fail trên API 8520728D (~10:05 14/12/2026, 200 thay vì 409), pass trên API 812FEAD6 (10:22).

### BUG-012 — Web báo "Đã duyệt thay thế" khi O chưa duyệt

- **Tái hiện:** hồ sơ Care, D nhận máy, K kiểm, K kết luận không sửa được (`unrepairable`). Hồ sơ sang trạng thái `replace`, đang chờ O chọn: đổi máy, hoàn tiền hay từ chối. Tab Bảo hành của khách ghi "Đã duyệt thay thế" (EN "Replacement approved").
- **Nguyên nhân:** bảng nhãn `OrderStatus` (commerce.tsx) đặt tên trạng thái `replace` là "đã duyệt". Dữ liệu khách nhận không có thông tin O đã duyệt hay chưa.
- **Sửa (client, `commerce.tsx`):** nhãn của `replace` thành "Không sửa được · chờ phương án" / "Not repairable · awaiting resolution", đúng cả trước và sau khi O duyệt, cho tới khi K giao máy thay ("Đã thay thế") hoặc O duyệt hoàn tiền ("Đã duyệt hoàn tiền").
- **Xác minh:** X05-002 fail trên bản web cũ (10:20 14/12/2026), pass trên bản web build lại (10:22).

## Giới hạn đã biết (không phải bug)

| Mã | Khu vực | Mô tả | Quyết định |
| --- | --- | --- | --- |
| KL-001 | Worker outbox (`LocalWorker`) | Mỗi vòng 10 giây xử lý tối đa 10 sự kiện, tức khoảng 1 email hoặc thông báo mỗi giây. Khi bộ test chạy song song (khoảng 109 sự kiện/phút), độ trễ trung vị 46 giây, cao nhất 69 giây. Một khách dùng bình thường thì trễ không quá khoảng 10 giây | Khang 13/12/2026: giữ nguyên. Test chờ email hoặc thông báo tối đa 150 giây |
