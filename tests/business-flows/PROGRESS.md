# Tiến độ bộ test luồng nghiệp vụ BotZone

Bộ test chia theo đợt, giống cách làm module trước đây. Khang nghiệm thu từng đợt.

- **Phần 1** do Claude cập nhật tay mỗi khi đổi phạm vi.
- **Phần 2** do `tools/summarize.mjs` sinh tự động sau mỗi lần chạy. Không sửa tay phần 2.

Ký hiệu trạng thái:

| Ký hiệu | Nghĩa |
| --- | --- |
| ⬜ | chưa viết |
| 🟨 | đã viết, chưa chạy |
| ✅ | pass |
| ❌ | fail (xem BUGS.md) |
| ⛔ | blocked |
| ⚠️ | flaky |

## 1. Phạm vi theo đợt

| Đợt | Nội dung | Trạng thái | Nghiệm thu |
| --- | --- | --- | --- |
| 1 | Môi trường e2e, khung, storefront W01–W16 | ✅ 98/98 case, 3 lần chạy liên tiếp (13/12/2026). Bug: BUG-001, BUG-002, BUG-003, đều đã sửa và xác minh | ✅ Khang nghiệm thu 13/12/2026 |
| 2 | Admin bán hàng: 01, 02, 03, 04, 11, 17, 18, cùng X01, X02 | ✅ (14/12/2026): 57 case tầng A, 10 case tầng U (`--flows-sales`), 13 case X01/X02. Bug: BUG-004 (server, Khang chọn phương án A, D137), BUG-005 (web), đều đã sửa và xác minh. Chạy cuối sau reset: Playwright 185/185, `--flows-sales` 10/10 | ✅ Khang nghiệm thu 14/12/2026 |
| 3 | Admin kho và nhập hàng: 05, 06, 07, 08, 09, 10, cùng X06, X09 | ✅ (14/12/2026): 51 case tầng A, 15 case tầng U (`--flows-goods`), 11 case X06/X09. Bug: BUG-006, 007, 009, 010 (server, Khang chọn phương án khuyên dùng, D138–D141), BUG-008 (WinForms), đều đã sửa và xác minh. Chạy cuối sau reset: Playwright 247/247, `--flows-sales` 10/10, `--flows-goods` 15/15 | ✅ Khang nghiệm thu 14/12/2026 |
| 4 | Admin hậu mãi: 12, 13, 14, 15, 16, cùng X03, X04, X05, X07 | ✅ (14/12/2026): 51 case tầng A, 13 case tầng U (`--flows-aftersales`), 15 case X03/X04/X05/X07. Bug: BUG-011 (server, Khang chọn phương án khuyên dùng, D142), BUG-012 (web), đều đã sửa và xác minh. Chạy cuối sau reset: Playwright 313/313, `--flows-sales` 10/10, `--flows-goods` 15/15, `--flows-aftersales` 13/13 | ✅ Khang nghiệm thu 14/12/2026 |
| 5 | Admin nội dung và hệ thống: 19, 20, 21, 22, 23, ma trận quyền, cùng X08, X10 | ⬜ | — |

### Storefront (đợt 1)

| Khu vực | File case | Spec |
| --- | --- | --- |
| W01 Trang chủ / landing | [W01](cases/web/W01-landing.md) | `web/w01-landing.spec.ts` |
| W02 Danh mục | [W02](cases/web/W02-catalogue.md) | `web/w02-catalogue.spec.ts` |
| W03 Chi tiết sản phẩm | [W03](cases/web/W03-product.md) | `web/w03-w05-product-compare-wishlist.spec.ts` |
| W04 So sánh | [W04](cases/web/W04-compare.md) | `web/w03-w05-product-compare-wishlist.spec.ts` |
| W05 Yêu thích | [W05](cases/web/W05-wishlist.md) | `web/w03-w05-product-compare-wishlist.spec.ts` |
| W06 Giỏ hàng | [W06](cases/web/W06-cart.md) | `web/w06-cart.spec.ts` |
| W07 Đăng ký / đăng nhập / mật khẩu | [W07](cases/web/W07-auth.md) | `web/w07-auth.spec.ts` |
| W08 Checkout | [W08](cases/web/W08-checkout.md) | `web/w08-checkout.spec.ts` |
| W09 Thanh toán mô phỏng | [W09](cases/web/W09-payment.md) | `web/w09-w11-orders-payments-invoices.spec.ts` |
| W10 Đơn hàng của tôi | [W10](cases/web/W10-orders.md) | `web/w09-w11-orders-payments-invoices.spec.ts` |
| W11 Hóa đơn | [W11](cases/web/W11-invoices.md) | `web/w09-w11-orders-payments-invoices.spec.ts` |
| W12 Trả hàng | [W12](cases/web/W12-returns.md) | `web/w12-w14-aftersales.spec.ts` |
| W13 BotZone Care / bảo hành | [W13](cases/web/W13-care.md) | `web/w12-w14-aftersales.spec.ts` |
| W14 Thu cũ đổi mới | [W14](cases/web/W14-trade-in.md) | `web/w12-w14-aftersales.spec.ts` |
| W15 Hồ sơ, địa chỉ, thông báo, điểm | [W15](cases/web/W15-account.md) | `web/w15-account.spec.ts` |
| W16 Khung chung: chính sách, 404, ngôn ngữ, tiền tệ, responsive | [W16](cases/web/W16-shell.md) | `web/w16-shell.spec.ts` |

### Admin (đợt 2–5)

Mỗi module có một file `cases/admin/NN-*.md`, gồm hai tầng:

- **A:** test qua API/command, chạy bằng Playwright request (`admin-api/`).
- **U:** bấm thật trên cửa sổ WinForms, chạy bằng UxChecks `--flows-<nhóm>`.

| Nhóm | Module |
| --- | --- |
| Bán hàng | 01 Tổng quan, 02 Đơn hàng, 03 Hóa đơn, 04 Thanh toán, 11 Khách hàng/điểm, 17 Thống kê hóa đơn, 18 Báo cáo hoạt động |
| Kho và nhập hàng | 05 Nhóm sản phẩm, 06 Sản phẩm và phiên bản, 07 Kho và thiết bị, 08 Nhà cung cấp, 09 Nhập hàng, 10 Kiểm kê/điều chỉnh |
| Hậu mãi | 12 Ưu đãi, 13 Trả hàng, 14 Hoàn tiền, 15 Thu cũ và số dư, 16 BotZone Care |
| Nội dung và hệ thống | 19 Nội dung trang chủ, 20 Thư viện media, 21 Nhân viên/quyền, 22 Cài đặt cửa hàng, 23 Nhật ký |

File case của đợt 2:

| Module | File case | Spec tầng A |
| --- | --- | --- |
| 01 Tổng quan | [01](cases/admin/01-tong-quan.md) | `admin-api/01-overview.spec.ts` |
| 02 Đơn hàng | [02](cases/admin/02-don-hang.md) | `admin-api/02-orders.spec.ts` |
| 03 Hóa đơn | [03](cases/admin/03-hoa-don.md) | `admin-api/03-invoices.spec.ts` |
| 04 Thanh toán | [04](cases/admin/04-thanh-toan.md) | `admin-api/04-payments.spec.ts` |
| 11 Khách hàng/điểm | [11](cases/admin/11-khach-hang.md) | `admin-api/11-customers.spec.ts` |
| 17 Thống kê hóa đơn | [17](cases/admin/17-thong-ke.md) | `admin-api/17-invoice-stats.spec.ts` |
| 18 Báo cáo hoạt động | [18](cases/admin/18-bao-cao.md) | `admin-api/18-operational-reports.spec.ts` |

Tầng U của cả nhóm nằm trong `tests/BotZone.Admin.UxChecks/FlowSalesChecks.cs`.

File case của đợt 3:

| Module | File case | Spec tầng A |
| --- | --- | --- |
| 05 Nhóm sản phẩm | [05](cases/admin/05-nhom-san-pham.md) | `admin-api/05-categories.spec.ts` |
| 06 Sản phẩm và phiên bản | [06](cases/admin/06-san-pham.md) | `admin-api/06-products.spec.ts` |
| 07 Kho và thiết bị | [07](cases/admin/07-kho.md) | `admin-api/07-inventory.spec.ts` |
| 08 Nhà cung cấp | [08](cases/admin/08-nha-cung-cap.md) | `admin-api/08-suppliers.spec.ts` |
| 09 Nhập hàng | [09](cases/admin/09-nhap-hang.md) | `admin-api/09-purchases.spec.ts` |
| 10 Kiểm kê/điều chỉnh | [10](cases/admin/10-kiem-ke.md) | `admin-api/10-stock-counts.spec.ts` |

Tầng U của nhóm này nằm trong `tests/BotZone.Admin.UxChecks/FlowGoodsChecks.cs`.

File case của đợt 4:

| Module | File case | Spec tầng A |
| --- | --- | --- |
| 12 Ưu đãi | [12](cases/admin/12-uu-dai.md) | `admin-api/12-promotions.spec.ts` |
| 13 Trả hàng | [13](cases/admin/13-tra-hang.md) | `admin-api/13-returns.spec.ts` |
| 14 Hoàn tiền | [14](cases/admin/14-hoan-tien.md) | `admin-api/14-refunds.spec.ts` |
| 15 Thu cũ và số dư | [15](cases/admin/15-thu-cu.md) | `admin-api/15-trade-in.spec.ts` |
| 16 BotZone Care | [16](cases/admin/16-care.md) | `admin-api/16-care.spec.ts` |

Tầng U của nhóm này nằm trong `tests/BotZone.Admin.UxChecks/FlowAfterSalesChecks.cs`. Hàm dựng dữ liệu hậu mãi ở `fixtures/aftersales.ts`.

### Luồng xuyên vai trò

| Mã | Luồng |
| --- | --- |
| X01 | Đơn COD: web → D duyệt → K bàn giao → hóa đơn → giao hàng → thu COD → khách thấy hóa đơn. [Case](cases/cross/X01-don-cod.md) |
| X02 | Banking trả muộn → đối soát → hoàn tiền → đóng đơn. [Case](cases/cross/X02-banking-tra-muon.md) |
| X03 | Trả hàng → duyệt → nhận → kiểm → credit note → hoàn tiền. [Case](cases/cross/X03-tra-hang-hoan-tien.md) |
| X04 | Thu cũ: yêu cầu → nhận → kiểm → báo giá → khách quyết → chốt → số dư. [Case](cases/cross/X04-thu-cu-so-du.md) |
| X05 | Care: yêu cầu bảo hành → xử lý / đổi máy. [Case](cases/cross/X05-care-doi-may.md) |
| X06 | Nhập hàng → lô → có hàng trên web. [Case](cases/cross/X06-nhap-hang-len-web.md) |
| X07 | O tạo ưu đãi → khách dùng khi checkout. [Case](cases/cross/X07-uu-dai-checkout.md) |
| X08 | C xuất bản landing → web hiển thị |
| X09 | Kiểm kê → O duyệt → tồn đổi. [Case](cases/cross/X09-kiem-ke.md) |
| X10 | O khóa nhân viên → phiên bị thu hồi |

## 2. Kết quả lần chạy gần nhất

<!-- auto:start -->
Cập nhật tự động lúc 10:37:35 14/12/2026 từ lần chạy 10:30:54 14/12/2026.

**Tổng: 334 case · ✅ 334 · ❌ 0 · ⛔ 0 · 🟨 0 · ⬜ 0**

| File case | Tổng | ✅ | ❌ | ⛔ | 🟨 | ⬜ |
| --- | --- | --- | --- | --- | --- | --- |
| [cases/admin/01-tong-quan.md](cases/admin/01-tong-quan.md) | 5 | 5 | 0 | 0 | 0 | 0 |
| [cases/admin/02-don-hang.md](cases/admin/02-don-hang.md) | 20 | 20 | 0 | 0 | 0 | 0 |
| [cases/admin/03-hoa-don.md](cases/admin/03-hoa-don.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [cases/admin/04-thanh-toan.md](cases/admin/04-thanh-toan.md) | 12 | 12 | 0 | 0 | 0 | 0 |
| [cases/admin/05-nhom-san-pham.md](cases/admin/05-nhom-san-pham.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [cases/admin/06-san-pham.md](cases/admin/06-san-pham.md) | 13 | 13 | 0 | 0 | 0 | 0 |
| [cases/admin/07-kho.md](cases/admin/07-kho.md) | 7 | 7 | 0 | 0 | 0 | 0 |
| [cases/admin/08-nha-cung-cap.md](cases/admin/08-nha-cung-cap.md) | 9 | 9 | 0 | 0 | 0 | 0 |
| [cases/admin/09-nhap-hang.md](cases/admin/09-nhap-hang.md) | 15 | 15 | 0 | 0 | 0 | 0 |
| [cases/admin/10-kiem-ke.md](cases/admin/10-kiem-ke.md) | 14 | 14 | 0 | 0 | 0 | 0 |
| [cases/admin/11-khach-hang.md](cases/admin/11-khach-hang.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [cases/admin/12-uu-dai.md](cases/admin/12-uu-dai.md) | 12 | 12 | 0 | 0 | 0 | 0 |
| [cases/admin/13-tra-hang.md](cases/admin/13-tra-hang.md) | 17 | 17 | 0 | 0 | 0 | 0 |
| [cases/admin/14-hoan-tien.md](cases/admin/14-hoan-tien.md) | 9 | 9 | 0 | 0 | 0 | 0 |
| [cases/admin/15-thu-cu.md](cases/admin/15-thu-cu.md) | 13 | 13 | 0 | 0 | 0 | 0 |
| [cases/admin/16-care.md](cases/admin/16-care.md) | 13 | 13 | 0 | 0 | 0 | 0 |
| [cases/admin/17-thong-ke.md](cases/admin/17-thong-ke.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [cases/admin/18-bao-cao.md](cases/admin/18-bao-cao.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [cases/cross/X01-don-cod.md](cases/cross/X01-don-cod.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [cases/cross/X02-banking-tra-muon.md](cases/cross/X02-banking-tra-muon.md) | 7 | 7 | 0 | 0 | 0 | 0 |
| [cases/cross/X03-tra-hang-hoan-tien.md](cases/cross/X03-tra-hang-hoan-tien.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/cross/X04-thu-cu-so-du.md](cases/cross/X04-thu-cu-so-du.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/cross/X05-care-doi-may.md](cases/cross/X05-care-doi-may.md) | 3 | 3 | 0 | 0 | 0 | 0 |
| [cases/cross/X06-nhap-hang-len-web.md](cases/cross/X06-nhap-hang-len-web.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [cases/cross/X07-uu-dai-checkout.md](cases/cross/X07-uu-dai-checkout.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/cross/X09-kiem-ke.md](cases/cross/X09-kiem-ke.md) | 5 | 5 | 0 | 0 | 0 | 0 |
| [cases/web/W01-landing.md](cases/web/W01-landing.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/web/W02-catalogue.md](cases/web/W02-catalogue.md) | 9 | 9 | 0 | 0 | 0 | 0 |
| [cases/web/W03-product.md](cases/web/W03-product.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [cases/web/W04-compare.md](cases/web/W04-compare.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/web/W05-wishlist.md](cases/web/W05-wishlist.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/web/W06-cart.md](cases/web/W06-cart.md) | 10 | 10 | 0 | 0 | 0 | 0 |
| [cases/web/W07-auth.md](cases/web/W07-auth.md) | 10 | 10 | 0 | 0 | 0 | 0 |
| [cases/web/W08-checkout.md](cases/web/W08-checkout.md) | 11 | 11 | 0 | 0 | 0 | 0 |
| [cases/web/W09-payment.md](cases/web/W09-payment.md) | 5 | 5 | 0 | 0 | 0 | 0 |
| [cases/web/W10-orders.md](cases/web/W10-orders.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/web/W11-invoices.md](cases/web/W11-invoices.md) | 3 | 3 | 0 | 0 | 0 | 0 |
| [cases/web/W12-returns.md](cases/web/W12-returns.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/web/W13-care.md](cases/web/W13-care.md) | 3 | 3 | 0 | 0 | 0 | 0 |
| [cases/web/W14-trade-in.md](cases/web/W14-trade-in.md) | 4 | 4 | 0 | 0 | 0 | 0 |
| [cases/web/W15-account.md](cases/web/W15-account.md) | 9 | 9 | 0 | 0 | 0 | 0 |
| [cases/web/W16-shell.md](cases/web/W16-shell.md) | 8 | 8 | 0 | 0 | 0 | 0 |

**Không có case fail trong lần chạy gần nhất.**
<!-- auto:end -->
