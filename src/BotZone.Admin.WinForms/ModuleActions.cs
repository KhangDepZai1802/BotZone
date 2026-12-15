using System.Text.Json;

namespace BotZone.Admin.WinForms;

internal static class ModuleActions
{
    private static readonly Lazy<Dictionary<string,string>> CommandLabels=new(()=>new[]{"categories","suppliers","catalogue","inventory","stock_adjustments","purchases","payments","returns","refunds","trade_ins","warranty","promotions","staff","settings"}.SelectMany(Raw).GroupBy(x=>x.Command).ToDictionary(g=>g.Key,g=>g.First().Label));
    internal static string CommandLabel(string command)=>command switch
    {
        "process_warranty"=>"Xử lý bảo hành","update_settings" or "save_settings"=>"Cập nhật cài đặt cửa hàng","save_category"=>"Cập nhật nhóm sản phẩm","save_supplier"=>"Cập nhật nhà cung cấp","confirm_order"=>"Xác nhận đơn hàng","cancel_order"=>"Hủy đơn hàng","handoff"=>"Bàn giao đơn hàng","shipment_event"=>"Cập nhật giao nhận","save_profile"=>"Cập nhật hồ sơ khách","save_address"=>"Cập nhật địa chỉ","read_notification"=>"Đánh dấu đã đọc thông báo","checkout"=>"Đặt hàng",_=>CommandLabels.Value.GetValueOrDefault(command,command)
    };
    internal static bool RequiresSelection(ActionSpec action) => action.Command switch
    {
        "create_product" or "create_variant" or "create_purchase" or "create_promotion" or "update_settings" => false,
        "save_category" => action.Label.StartsWith("Sửa",StringComparison.Ordinal),
        "save_supplier" => action.Label.StartsWith("Sửa",StringComparison.Ordinal),
        _ => true
    };
    private static string V(JsonElement row, params string[] fields) => Ui.Text(row, fields);
    private static Dictionary<string, object?> Context(string name, JsonElement row, params string[] aliases) => new() { [name] = V(row, aliases.Length == 0 ? ["id"] : aliases) };
    private static FieldSpec F(string key, string label, FieldKind kind = FieldKind.Text, bool required = true, string? lookup = null, Choice[]? choices = null, object? value = null) => new(key, label, kind, required, lookup, choices, value);
    private static readonly Choice[] Conditions = [new("new", "Nguyên trạng đủ chuẩn mới"), new("opened", "Đã mở hộp"), new("used", "Đã sử dụng"), new("faulty", "Lỗi")];
    public static List<ActionSpec> For(string module) => Raw(module).SelectMany(action=>
    {
        var step=action.Command=="process_warranty"?action.Fields.FirstOrDefault(f=>f.Key=="action"&&f.Choices is not null):null;
        if(step?.Choices is null)return new[]{action};
        return step.Choices.Select(choice=>action with{Label=choice.Label,Context=row=>{var context=action.Context(row);context["action"]=choice.Value;return context;},Fields=action.Fields.Where(f=>f.Key!="action"&&(choice.Value=="replace"||f.Key is not ("replacementUnitId" or "replacementLotId"))).ToArray()});
    }).ToList();
    internal static bool Available(ActionSpec action,JsonElement row)
    {
        if(!RequiresSelection(action))return true;
        var state=Ui.Text(row,"state","status");
        return action.Command switch
        {
            "approve_purchase"=>state=="draft",
            "receive_goods"=>state is "approved" or "part_received" or "partially_received",
            "approve_stock_adjustment"=>state=="requested",
            "process_warranty"=>action.Context(row).GetValueOrDefault("action")?.ToString() switch
            {
                "receive"=>state=="requested","inspect"=>state=="received","repair"=>state=="inspected","repaired"=>state=="repairing","unrepairable"=>state is "inspected" or "repairing","replace" or "approve_replace" or "refund"=>state=="replace","reject"=>state is "received" or "inspected" or "replace","close"=>state is "repaired" or "replaced" or "rejected" or "refunded",_=>true
            },
            _=>true
        };
    }
    private static List<ActionSpec> Raw(string module) => module switch
    {
        "categories"=>[
            new("Tạo nhóm sản phẩm","save_category",["owner"],_=>[],CategoryFields()),
            new("Sửa nhóm đã chọn","save_category",["owner"],r=>new(){["id"]=V(r,"id"),["code"]=V(r,"code"),["slug"]=V(r,"slug"),["nameVi"]=V(r,"nameVi","name_vi"),["nameEn"]=V(r,"nameEn","name_en"),["active"]=!string.Equals(V(r,"active"),"false",StringComparison.OrdinalIgnoreCase)},CategoryFields())],
        "suppliers"=>[
            new("Thêm nhà cung cấp","save_supplier",["owner","warehouse_staff"],_=>[],SupplierFields()),
            new("Sửa nhà cung cấp","save_supplier",["owner","warehouse_staff"],r=>new(){["id"]=V(r,"id"),["code"]=V(r,"code"),["name"]=V(r,"name"),["contact"]=V(r,"contact"),["active"]=!string.Equals(V(r,"active"),"false",StringComparison.OrdinalIgnoreCase)},SupplierFields())],
        "catalogue" => [
            new("Thêm mẫu sản phẩm","create_product",["owner"],_=>new(){["businessStatus"]="draft"},[F("categoryId","Nhóm sản phẩm",FieldKind.Lookup,lookup:"categories"),F("modelCode","Mã mẫu sản phẩm"),F("slug","Đường dẫn (chữ thường và gạch ngang)"),F("nameVi","Tên sản phẩm tiếng Việt"),F("nameEn","Tên sản phẩm tiếng Anh"),F("generation","Thế hệ",required:false),F("sourceUrl","Nguồn thông số chính hãng"),F("poster","Ảnh đại diện ban đầu",FieldKind.Choice,choices:[new("/media/phone-burgundy.svg","Điện thoại"),new("/media/duo.svg","Điện thoại Duo"),new("/media/ipad.svg","iPad"),new("/media/mac.svg","Mac"),new("/media/watch.svg","Watch"),new("/media/accessories.svg","Phụ kiện")])]),
            new("Thêm phiên bản bán","create_variant",["owner"],r=>new(){["productId"]=V(r,"productId","product_id","id")},[F("productId","Mẫu sản phẩm",FieldKind.Lookup,lookup:"products"),F("sku","Mã phiên bản bán"),F("priceVnd","Giá bán VND",FieldKind.Money),F("trackingMode","Theo dõi tồn",FieldKind.Choice,choices:[new("serialized","Theo từng thiết bị (số máy / IMEI)"),new("quantity","Phụ kiện theo số lượng/lô")]),F("color","Màu",required:false),F("storage","Dung lượng",required:false),F("ram","RAM",required:false),F("size","Kích thước",required:false),F("connectivity","Kết nối",required:false),F("standardWarrantyMonths","Bảo hành tiêu chuẩn (tháng)",FieldKind.Integer,value:12),F("careFeeVnd","Phí Care VND (trống: không có)",FieldKind.Money,false),F("active","Cho phép kinh doanh",FieldKind.Boolean,value:true)],Variant),
            new("Ghép phụ kiện","set_compatibility",["owner"],r=>new(){["accessoryProductId"]=V(r,"productId","product_id","id")},[F("accessoryProductId","Mẫu phụ kiện",FieldKind.Lookup,lookup:"products"),F("targetProductIds","Các mẫu máy dùng được phụ kiện (thay danh sách hiện tại)",FieldKind.MultiLookup,false,"products")]),
            new("Đổi trạng thái mẫu","update_product_status",["owner"],r=>new(){["productId"]=V(r,"productId","product_id","id"),["businessStatus"]=V(r,"businessStatus","business_status")},[F("businessStatus","Trạng thái kinh doanh mẫu sản phẩm",FieldKind.Choice,choices:[new("draft","Nháp"),new("active","Kinh doanh"),new("discontinued","Ngừng kinh doanh"),new("archived","Lưu trữ")]),F("reason","Lý do thay đổi",FieldKind.Note)]),
            new("Sửa giá / mở bán", "update_variant", ["owner"], r => new() { ["variantId"] = V(r, "variantId", "variant_id", "id"), ["priceVnd"] = V(r, "priceVnd", "price_vnd"), ["active"] = !string.Equals(V(r,"active"),"false",StringComparison.OrdinalIgnoreCase), ["careFeeVnd"] = V(r, "careFeeVnd", "care_fee_vnd"), ["standardWarrantyMonths"] = V(r, "standardWarrantyMonths", "standard_warranty_months") }, [F("priceVnd", "Giá bán VND", FieldKind.Money), F("active", "Cho phép kinh doanh", FieldKind.Boolean), F("careFeeVnd", "Phí Care VND (trống: không có)", FieldKind.Money, false), F("standardWarrantyMonths", "Bảo hành tiêu chuẩn (tháng)", FieldKind.Integer, value:12)]),
            new("Sửa nội dung sản phẩm", "update_translation", ["content_staff"], r => Context("productId", r, "productId", "product_id", "id"), [F("locale", "Ngôn ngữ", FieldKind.Choice, choices:[new("vi", "Tiếng Việt"), new("en", "Tiếng Anh")]), F("name", "Tên sản phẩm"), F("description", "Mô tả", FieldKind.Note), F("seoTitle", "Tiêu đề trên công cụ tìm kiếm"), F("contentStatus", "Nội dung", FieldKind.Choice, choices:[new("draft", "Lưu nháp"), new("published", "Xuất bản")])])],
        "inventory" => [new("Đề nghị điều chỉnh tồn", "request_stock_adjustment", ["warehouse_staff"], r => Context("lotId", r, "lotId", "lot_id", "id"), [F("quantityDelta", "Chênh lệch số lượng (+/-)", FieldKind.Integer), F("reason", "Lý do kiểm kê", FieldKind.Note)])],
        "stock_adjustments" => [new("Duyệt điều chỉnh", "approve_stock_adjustment", ["owner"], r => new(){["adjustmentId"]=V(r,"id"),["lotId"]=V(r,"lotId","lot_id")}, [F("approve", "Chấp thuận", FieldKind.Boolean, value:true),F("inventoryUnitIds","Thiết bị đúng lô (số máy được chọn phải khớp số lượng điều chỉnh)",FieldKind.MultiLookup,false,"inventoryUnits"), F("reason", "Lý do quyết định", FieldKind.Note)])],
        "purchases" => [
            new("Tạo đơn nhập", "create_purchase", ["owner", "warehouse_staff"], _ => [], [F("supplierId", "Nhà cung cấp", FieldKind.Lookup, lookup:"suppliers"), F("items", "Các dòng hàng", FieldKind.PurchaseLines)]),
            new("Duyệt đơn nhập", "approve_purchase", ["owner"], r => Context("purchaseId", r), []),
            new("Nhận hàng / một phần", "receive_goods", ["warehouse_staff"], r => Context("purchaseId", r), [F("items", "Số lượng thực nhận và số máy", FieldKind.ReceiptLines)])],
        "payments" => [new("Xác nhận thanh toán mô phỏng", "record_payment", ["owner", "order_staff"], r => new() { ["attemptId"] = V(r, "attemptId", "id"), ["amountVnd"] = V(r, "requestedAmountVnd", "requested_amount_vnd") }, [F("amountVnd", "Số tiền đối soát VND", FieldKind.Money), F("outcome", "Kết quả mô phỏng", FieldKind.Choice, choices:[new("success", "Thành công"), new("failed", "Thất bại"), new("pending", "Chờ xử lý"), new("expired", "Hết hạn")])])],
        "returns" => [
            new("Tiếp nhận yêu cầu trả", "approve_return_intake", ["order_staff"], r => Context("returnId", r), [F("approve", "Duyệt gửi trả", FieldKind.Boolean, value:true), F("reason", "Ghi chú tiếp nhận", FieldKind.Note)]),
            new("Nhận và kiểm tra hàng trả", "inspect_return", ["warehouse_staff"], r => Context("returnId", r), [F("condition", "Tình trạng thực nhận", FieldKind.Choice, choices:Conditions), F("eligible", "Đủ điều kiện lỗi / giao sai", FieldKind.Boolean, value:true), F("note", "Kết quả kiểm tra", FieldKind.Note)]),
            new("Duyệt chứng từ giảm", "approve_return", ["owner"], r => Context("returnId", r), [F("restock", "Duyệt về tồn mới nếu kiểm tra đủ chuẩn", FieldKind.Boolean), F("reason", "Lý do quyết định", FieldKind.Note)]),
            new("Trả lại hàng không đủ điều kiện", "resolve_return", ["order_staff"],r=>Context("returnId",r),[F("trackingNo","Mã vận đơn trả lại mô phỏng"),F("note","Ghi chú bàn giao lại",FieldKind.Note)])],
        "refunds" => [new("Hoàn tiền mô phỏng", "execute_refund", ["owner"], r => new() { ["creditNoteId"] = V(r, "creditNoteId", "credit_note_id", "id"), ["orderId"] = V(r, "orderId", "order_id") }, [F("outcome", "Kết quả hoàn tiền mô phỏng", FieldKind.Choice, choices:[new("success", "Hoàn thành"), new("failed", "Thất bại, cho thử lại")])])],
        "trade_ins" => [
            new("Nhận thiết bị thu cũ", "receive_trade_in", ["warehouse_staff"],r=>Context("requestId",r),[F("note","Ghi chú tiếp nhận",FieldKind.Note)]),
            new("Kiểm định món thu cũ", "inspect_trade_in", ["warehouse_staff"], r => Context("requestId", r,"requestId","request_id","id"), [F("itemId","Món trong yêu cầu",FieldKind.Lookup,lookup:"tradeInItems"),F("condition", "Tình trạng", FieldKind.Choice, choices:Conditions), F("note", "Kết quả kiểm định", FieldKind.Note)], d => new { itemId=d["itemId"],condition=new{condition=d["condition"],note=d["note"]},evidenceIds=Array.Empty<string>() }),
            new("Lập báo giá phiên bản mới", "quote_trade_in", ["owner", "order_staff"], r => Context("requestId", r, "requestId", "request_id", "id"), [F("items", "Báo giá từng món", FieldKind.QuoteLines), F("expiresAt", "Hạn phản hồi", FieldKind.Date)]),
            new("Duyệt báo giá thu cũ", "approve_trade_in_quote", ["owner"],r=>Context("requestId",r,"requestId","request_id","id"),[F("quoteId","Phiên bản báo giá",FieldKind.Lookup,lookup:"tradeInQuotes"),F("reason","Lý do duyệt giá",FieldKind.Note)]),
            new("Hoàn tất thu cũ / cấp số dư", "finalize_trade_in", ["owner", "order_staff"], r => Context("requestId", r, "requestId", "request_id", "id"), [F("itemId","Món trong yêu cầu",FieldKind.Lookup,lookup:"tradeInItems"),F("quoteItemId", "Báo giá đúng món khách đã chấp nhận", FieldKind.Lookup, lookup:"quoteItems")])],
        "warranty" => [
            new("Tiếp nhận máy bảo hành", "process_warranty", ["order_staff"], r => new() { ["claimId"] = V(r,"id"),["action"]="receive" }, [F("note", "Ghi chú tiếp nhận", FieldKind.Note)]),
            new("Xử lý kỹ thuật", "process_warranty", ["warehouse_staff"], r => new(){["claimId"]=V(r,"id"),["variantId"]=V(r,"variantId","variant_id")}, [F("action", "Bước xử lý", FieldKind.Choice, choices:[new("inspect", "Kiểm định"),new("repair", "Bắt đầu sửa"),new("repaired", "Sửa xong"),new("unrepairable", "Không sửa được"),new("replace","Xuất máy cùng phiên bản đã duyệt")]),F("replacementUnitId","Số máy thay thế (khi đổi thiết bị)",FieldKind.Lookup,false,"inventoryUnits"),F("replacementLotId","Lô thay thế (khi đổi phụ kiện số lượng)",FieldKind.Lookup,false,"lots"),F("note", "Kết quả kỹ thuật", FieldKind.Note)]),
            new("Duyệt đổi máy / hoàn tiền", "process_warranty", ["owner"], r => Context("claimId",r), [F("action", "Phương án", FieldKind.Choice, choices:[new("approve_replace","Duyệt đổi cùng phiên bản, chờ kho xuất"),new("refund","Hoàn về phương thức đã thanh toán"),new("reject","Từ chối ngoài phạm vi")]),F("note","Lý do quyết định",FieldKind.Note)]),
            new("Đóng hồ sơ / trả máy", "process_warranty",["order_staff"],r=>new(){["claimId"]=V(r,"id"),["action"]="close"},[F("note","Kết quả trả máy / đóng hồ sơ",FieldKind.Note)])],
        "promotions" => [new("Tạo mã / phiên bản ưu đãi", "create_promotion", ["owner"], _ => [], [F("code", "Mã ưu đãi"), F("name", "Tên chương trình"), F("discountType", "Loại giảm", FieldKind.Choice, choices:[new("fixed","Số tiền cố định"),new("percentage","Phần trăm")]),F("value","Giá trị giảm (VND hoặc %)",FieldKind.Money),F("maxDiscountVnd","Trần giảm VND",FieldKind.Money,false),F("minPurchaseVnd","Giá trị hàng tối thiểu VND",FieldKind.Money,value:"0"),F("startsAt","Bắt đầu",FieldKind.Date,value:DateTime.Now),F("endsAt","Kết thúc",FieldKind.Date),F("maxUses","Giới hạn lượt toàn mã (0: không giới hạn)",FieldKind.Integer,value:0),F("maxUsesPerCustomer","Giới hạn mỗi khách (0: không giới hạn)",FieldKind.Integer,value:0),F("targetKind","Phạm vi",FieldKind.Choice,choices:[new("all","Tất cả hàng"),new("category","Một dòng sản phẩm"),new("product","Một mẫu sản phẩm"),new("variant","Một phiên bản bán")]),F("categoryId","Dòng sản phẩm",FieldKind.Lookup,false,"categories"),F("productId","Mẫu sản phẩm",FieldKind.Lookup,false,"products"),F("variantId","Mã phiên bản",FieldKind.Lookup,false,"variants")],Promotion)],
        "staff" => [new("Cập nhật quyền / khóa nhân viên", "update_staff", ["owner"], r => new() { ["userId"]=V(r,"userId","user_id","id"),["staffCode"]=V(r,"staffCode","staff_code"),["role"]=V(r,"role"),["active"]=!string.Equals(V(r,"active"),"false",StringComparison.OrdinalIgnoreCase) }, [F("staffCode","Mã nhân viên"),F("role","Vai trò",FieldKind.Choice,choices:[new("owner","Chủ cửa hàng"),new("order_staff","Xử lý đơn"),new("warehouse_staff","Kho"),new("content_staff","Nội dung")]),F("active","Tài khoản hoạt động",FieldKind.Boolean),F("reason","Lý do thay đổi",FieldKind.Note)])],
        "settings" => [
            new("Cập nhật tỷ giá hiển thị", "update_settings", ["owner"],r=>SettingsContext(r,"exchangeRateVnd"), [F("exchangeRateVnd","Số đồng Việt Nam cho 1 đô la Mỹ",FieldKind.Money,value:"25000"),F("reason","Lý do thay đổi",FieldKind.Note)], d=>new{key="exchangeRateVnd",value=d["exchangeRateVnd"],reason=d["reason"]}),
            new("Chính sách đơn hàng", "update_settings", ["owner"],r=>SettingsContext(r,"commerce"), [F("shippingVnd","Phí giao VND",FieldKind.Money,value:"30000"),F("freeShippingVnd","Ngưỡng miễn phí giao VND",FieldKind.Money,value:"2000000"),F("pointsPerVnd","VND để tích 1 điểm",FieldKind.Money,value:"100000"),F("pointValueVnd","Giá trị 1 điểm VND",FieldKind.Money,value:"1000"),F("maxPointsPercent","Trần đổi điểm %",FieldKind.Integer,value:5),F("returnDays","Thời hạn trả hàng (ngày)",FieldKind.Integer,value:14),F("reason","Lý do thay đổi",FieldKind.Note)],Settings)],
        _ => []
    };
    private static FieldSpec[] CategoryFields()=>[F("code","Mã nhóm"),F("slug","Đường dẫn nhóm"),F("nameVi","Tên tiếng Việt"),F("nameEn","Tên tiếng Anh"),F("active","Đang hoạt động",FieldKind.Boolean,value:true)];
    private static FieldSpec[] SupplierFields()=>[F("code","Mã nhà cung cấp"),F("name","Tên nhà cung cấp"),F("contact","Thông tin liên hệ",FieldKind.Note),F("active","Đang hoạt động",FieldKind.Boolean,value:true)];
    private static object Variant(Dictionary<string,object?> data){var result=new Dictionary<string,object?>(data);var options=new Dictionary<string,object?>();foreach(var key in new[]{"color","storage","ram","size","connectivity"}){if(data[key] is string text&&!string.IsNullOrWhiteSpace(text))options[key]=text;result.Remove(key);}result["options"]=options;return result;}
    private static object Settings(Dictionary<string,object?> data){var value=new Dictionary<string,object?>(data);value.Remove("reason");return new{key="commerce",value,reason=data["reason"]};}
    private static Dictionary<string,object?> SettingsContext(JsonElement row,string key)
    {
        var result=new Dictionary<string,object?>();if(row.ValueKind!=JsonValueKind.Object||!row.TryGetProperty("value",out var value))return result;if(key=="exchangeRateVnd"){result[key]=value.ToString();return result;}
        if(value.ValueKind==JsonValueKind.Object)foreach(var property in value.EnumerateObject())result[property.Name]=property.Value.ValueKind switch{JsonValueKind.True=>true,JsonValueKind.False=>false,JsonValueKind.Number=>property.Value.GetInt64(),JsonValueKind.String=>property.Value.GetString(),_=>property.Value.Clone()};return result;
    }
    private static object Promotion(Dictionary<string,object?> data)
    {
        var d=new Dictionary<string,object?>(data);var kind=d["targetKind"]?.ToString();d["allProducts"]=kind=="all";d["targets"]=kind=="category"?new[]{new Dictionary<string,object?>{{"categoryId",d["categoryId"]}}}:kind=="product"?new[]{new Dictionary<string,object?>{{"productId",d["productId"]}}}:kind=="variant"?new[]{new Dictionary<string,object?>{{"variantId",d["variantId"]}}}:Array.Empty<Dictionary<string,object?>>();d.Remove("targetKind");d.Remove("categoryId");d.Remove("productId");d.Remove("variantId");if(Convert.ToInt32(d["maxUses"])==0)d["maxUses"]=null;if(Convert.ToInt32(d["maxUsesPerCustomer"])==0)d["maxUsesPerCustomer"]=null;d["active"]=true;return d;
    }
}
