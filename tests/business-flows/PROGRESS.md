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
| 2 | Admin bán hàng: 01, 02, 03, 04, 11, 17, 18, cùng X01, X02 | Tiếp theo | — |
| 3 | Admin kho và nhập hàng: 05, 06, 07, 08, 09, 10, cùng X06, X09 | ⬜ | — |
| 4 | Admin hậu mãi: 12, 13, 14, 15, 16, cùng X03, X04, X05, X07 | ⬜ | — |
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

### Luồng xuyên vai trò

| Mã | Luồng |
| --- | --- |
| X01 | Đơn COD: web → D duyệt → K bàn giao → hóa đơn → giao hàng → thu COD → khách thấy hóa đơn |
| X02 | Banking trả muộn → đối soát |
| X03 | Trả hàng → duyệt → nhận → kiểm → credit note → hoàn tiền |
| X04 | Thu cũ: yêu cầu → nhận → kiểm → báo giá → khách quyết → chốt → số dư |
| X05 | Care: yêu cầu bảo hành → xử lý / đổi máy |
| X06 | Nhập hàng → lô → có hàng trên web |
| X07 | O tạo ưu đãi → khách dùng khi checkout |
| X08 | C xuất bản landing → web hiển thị |
| X09 | Kiểm kê → O duyệt → tồn đổi |
| X10 | O khóa nhân viên → phiên bị thu hồi |

## 2. Kết quả lần chạy gần nhất

<!-- auto:start -->
Cập nhật tự động lúc 23:41:45 13/12/2026 từ lần chạy 23:38:27 13/12/2026.

**Tổng: 98 case · ✅ 98 · ❌ 0 · ⛔ 0 · 🟨 0 · ⬜ 0**

| File case | Tổng | ✅ | ❌ | ⛔ | 🟨 | ⬜ |
| --- | --- | --- | --- | --- | --- | --- |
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
