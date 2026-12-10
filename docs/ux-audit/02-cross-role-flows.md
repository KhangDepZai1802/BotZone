# Bàn giao giữa vai trò và module

Đọc mũi tên theo người chịu trách nhiệm ghi trên nút. Đây là chuyển bước đối chiếu từ service. Các lần mở trang và đọc API đã chạy trên Windows; các giao dịch thay đổi tồn, tiền, điểm, phiên bản công khai dưới đây là phân tích source. Mỗi hồ sơ module còn có hai flowchart cho thao tác hiện tại và phương án UI.

## A · Đơn → thu tiền → xuất kho và hóa đơn

```mermaid
flowchart TD
A["Khách đặt đơn · pending"] --> B{"Thanh toán trước?"}
B -->|Có| C["Ghi khoản thu mô phỏng đủ phần tiền cần thu"]
B -->|COD| D["O/D xác nhận khi còn hạn"]
C --> D
A -->|Hết hạn| E["Worker giải phóng giữ hàng · expired hoặc reconciliation"]
C -->|Khoản đến muộn| E
D --> F["K bàn giao · trừ tồn và phát hành hóa đơn cùng transaction"]
F --> G["O/D cập nhật vận đơn"]
G -->|Giao thành công| H["COD thu sau giao · kiểm đủ điều kiện hoàn tất"]
G -->|Giao thất bại| I["Thử giao lại hoặc thu hồi, kiểm tra kiện"]
D -->|Hủy trước bàn giao| J["Giải phóng hàng, xử lý điểm; O xét hoàn khoản đã thu"]
```

Có thể có hóa đơn nháp từ trước. Service bàn giao phát hành chứng từ trong cùng giao dịch với kho. Stepper phải tách trạng thái đơn, attempt và vận đơn. Duyệt nhanh/chi tiết giữ bước xác nhận, K chỉ thấy thông tin đóng hàng. Đơn cũ cần được tìm theo mã trong toàn phạm vi được cấp (D03). [CommerceService](../../src/BotZone.Infrastructure/Services/CommerceService.cs) · [OrdersView](../../src/BotZone.Admin.WinForms/OrdersView.cs) · [Lịch sử kiểm tính nguyên tử hóa đơn](../../tests/BotZone.IntegrationTests/invoice-issue-result.json)

## B · Phiếu nhập → lô → thiết bị → đơn

```mermaid
flowchart LR
A["O/K tạo PO · draft"] --> B["O duyệt NCC và dòng hàng · approved"]
B --> C["K chọn dòng, nhập số thực nhận và serial nếu cần"]
C -->|Thừa hoặc trùng serial| X["Từ chối, chưa tạo receipt"]
C -->|Hợp lệ| D["Receipt + lô + unit + movement"]
D -->|Còn thiếu| C
D -->|Đủ| E["received → hàng khả dụng → phân bổ cho đơn"]
```

Bảng nhập nên đặt **Đặt · Đã nhận · Còn · Nhận lần này** cạnh nhau. Khóa dùng để ghi nhận là purchaseOrderItemId. Khóa lô dùng ở bước điều chỉnh tiếp theo là lotId. Các khóa này không thay thế cho SKU. [Nhập hàng](modules/09.md) · [Kho](modules/07.md) · [InventoryService](../../src/BotZone.Infrastructure/Services/InventoryService.cs)

## C · Kiểm kê → quyết định → sổ kho → báo cáo

```mermaid
flowchart LR
A["K chọn lô, gửi delta và lý do · requested"] --> B{"O khác người đề nghị quyết định"}
B -->|Từ chối| R["rejected; tồn giữ nguyên"]
B -->|Duyệt| C{"Sau điều chỉnh còn đủ hàng giữ? Serial đúng lô/tình trạng?"}
C -->|Không| X["Từ chối; xem lại lô và phân bổ"]
C -->|Có| D["approved + movement + số lượng lô → báo cáo tồn hiện tại"]
```

Lỗi lựa chọn ở 07 ảnh hưởng **trước** khi các guard này chạy. Lô nhầm nhưng tồn tại vẫn có thể là đầu vào hợp lệ. Đề xuất đối chiếu chính id của dòng từ bảng đến cửa sổ đề nghị, sau đó kiểm phiếu duyệt vẫn tham chiếu cùng lô. [Kiểm kê](modules/10.md) · [Quan sát chọn dòng](evidence/selection-checks.json)

## D · Trả hàng → chứng từ giảm → hoàn tiền

```mermaid
flowchart TD
A["Khách đề nghị trả"] --> B{"D tiếp nhận"}
B -->|Đồng ý| C["K kiểm từ approved hoặc nhận riêng rồi kiểm · inspected"]
B -->|Từ chối| X["rejected"]
C --> D{"O xét kết quả và điều kiện về tồn"}
D -->|Không đủ| X
X --> T["D ghi bàn giao trả hàng bị từ chối nếu có hàng cần trả"]
D -->|Đủ| E["Trả phân bổ; có thể về tồn hoặc cách ly; phát hành credit note · credited"]
E --> F["O xét khoản còn hoàn theo nguồn thu"]
F -->|Thất bại| G["Ghi failed; đối chiếu trước thử lại"]
F -->|Thành công| H["Phân bổ tiền/credit, đóng yêu cầu liên quan"]
F -->|Không còn tiền cần hoàn| Z["no_payment_to_refund"]
```

Hiện form duyệt đóng và tải lại danh sách. Module Hoàn tiền lấy nguồn từ các lần hoàn đã tồn tại. Đề xuất đưa chứng từ giảm đã duyệt vào đúng bước khởi tạo lần hoàn đầu và giữ mã chứng từ xuyên hai màn hình. Bảng nguồn phải tách **số đã ghi giảm**, **đã hoàn** và **còn hoàn được**. [Trả hàng](modules/13.md) · [Hoàn tiền](modules/14.md) · [AfterSalesFinance](../../src/BotZone.Infrastructure/Services/AfterSalesFinance.cs)

## E · Thu cũ → báo giá → quyết định theo món → số dư

```mermaid
flowchart TD
A["Khách tạo yêu cầu tại quầy / từ xa"] --> B["K nhận thiết bị"]
B --> C{"Gửi từ xa?"}
C -->|Có| P["Kiện đến + ảnh riêng theo hồ sơ"]
C -->|Tại quầy| I["K kiểm định từng món"]
P --> I
I --> Q["D/O lập báo giá phiên bản mới"]
Q -->|D lập và thiếu/vượt giá chính sách| O["O duyệt phiên bản còn hạn"]
Q -->|Đã được duyệt theo chính sách| V["Khách chọn theo từng món"]
O --> V
V -->|Đồng ý| F["D/O hoàn tất món → entry và số dư mua hàng"]
V -->|Hết hạn| W["contact_pending"]
V -->|Từ chối| R["Trả thiết bị tại quầy hoặc theo vận đơn trả"]
```

D có thể lập giá trong ngưỡng được hệ thống chấp nhận. API tự điền approved_by theo policy, nên stepper không được bắt người dùng xin duyệt thủ công cho mọi báo giá. Kho không thể hoàn tất kiểm định gửi từ xa bằng payload hiện tại của form. [Thu cũ](modules/15.md) · [Dịch vụ thu cũ](../../src/BotZone.Infrastructure/Services/AfterSalesTradeIn.cs) · [Phạm vi media riêng](../../src/BotZone.Infrastructure/Services/MediaService.cs)

## F · Care → sửa / thay / hoàn → đóng

```mermaid
flowchart TD
A["Khách gửi claim đủ điều kiện"] --> B["D nhận · received"]
B --> C["K kiểm · inspected hoặc rejected"]
C -->|Sửa được| R["repairing → repaired"]
C -->|Không sửa được| F["replace"]
F --> O["O duyệt thay · sự kiện replace_approved, state vẫn replace"]
O --> K["K xuất cùng SKU · replaced"]
F -->|Hết tồn cùng SKU, O duyệt| N["Lập CN · refund → 14 hoàn → refunded"]
R --> D["D trả máy / đóng · closed"]
K --> D
N --> D
C -->|Từ chối theo thẩm quyền| D
```

Stepper cần đọc cả sự kiện duyệt. Chỉ nhìn state=replace sẽ bật nút xuất sớm. Clone audit có 0 claim; đây là kết luận đối chiếu UI với guard, chưa chạy một claim hoàn chỉnh. [Care](modules/16.md) · [AfterSalesWarranty](../../src/BotZone.Infrastructure/Services/AfterSalesWarranty.cs)

## G · Media → nháp → xuất bản → khôi phục

```mermaid
flowchart LR
M["C tải tài nguyên công khai có nguồn/giấy phép"] --> E["C chỉnh khối VI/EN"]
E --> S["Lưu nháp theo revision"]
S -->|Revision cũ| X["Báo xung đột; đối chiếu bản mới"]
S --> P["C/O xem trước bản đã lưu"]
P --> V["C xác nhận xuất bản → version công khai"]
V --> H["Lịch sử → C khôi phục → tạo version công khai mới"]
```

Giữ preview của O và giới hạn quyền ghi CMS cho C. Ảnh kiểm định hậu mãi thuộc nguồn riêng, không xuất hiện trong thư viện công khai. [Trang chủ](modules/19.md) · [Tài nguyên](modules/20.md) · [LandingService](../../src/BotZone.Infrastructure/Services/LandingService.cs)

## H · Vai trò → phiên → API → nhật ký

```mermaid
flowchart LR
A["O đổi role/trạng thái, nhập lý do"] --> B{"Còn owner hoạt động?"}
B -->|Không| X["Từ chối thay đổi"]
B -->|Có| C["Lưu staff, thu hồi phiên của tài khoản mục tiêu, ghi audit"]
C --> D["WinForms phát hiện hết phiên → đăng nhập lại"]
D --> E["Actor/role đổi → dựng lại menu, bỏ page cache cũ"]
C --> F["O xem log toàn bộ; D/K/C xem nghiệp vụ được cấp"]
```

**Khi mạng đứt sau khi ghi.** Màn hình phải cho biết kết quả chưa xác định. Đối chiếu hồ sơ theo khóa nguồn, rồi dùng lại khóa idempotency cho cùng intent/payload. Tiền, tồn, điểm và cấp credit cần bằng chứng từ sổ tương ứng trước khi ghi thành công vào biên bản. Đăng xuất/hủy GUI không đảo giao dịch đã commit. [Nhân viên](modules/21.md) · [Nhật ký](modules/23.md) · [CommandService](../../src/BotZone.Infrastructure/Services/CommandService.cs) · [Phục hồi phiên](../../src/BotZone.Admin.WinForms/SessionRecoveryForm.cs)

