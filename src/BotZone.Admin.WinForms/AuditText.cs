using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>One audit event as the journal shows it (D78). Fields an older API does not send stay empty.</summary>
internal sealed record AuditEvent(string Id, JsonElement Source, string Action, string Group, DateTimeOffset? At, string ActorId, string ActorName, string ActorRole,
    string ActorCode, string Reason, string SubjectKind, string SubjectId, string SubjectLabel, JsonElement Before, JsonElement After, string Correlation)
{
    internal static AuditEvent From(JsonElement row)
    {
        static JsonElement Json(JsonElement row, string key) => row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;
        var action = Ui.Text(row, "action");
        return new(Ui.Text(row, "id"), row, action, Ui.Text(row, "group") is { Length: > 0 } g ? g : "", Kit.When(row, "occurred_at"), Ui.Text(row, "actor_user_id"),
            Ui.Text(row, "actor_name"), Ui.Text(row, "actor_role"), Ui.Text(row, "actor_code"), Ui.Text(row, "reason"), Ui.Text(row, "subject_kind"), Ui.Text(row, "subject_id"),
            Ui.Text(row, "subject_label"), Json(row, "before_data"), Json(row, "after_data"), Ui.Text(row, "correlation_id"));
    }
    /// <summary>The calendar day in the shop's time zone (UTC+7).</summary>
    internal DateTime Day => At is { } at ? at.ToOffset(TimeSpan.FromHours(7)).Date : DateTime.MinValue;
}

/// <summary>A line of the "what changed" list: a field, its value before and after. Kind: changed, result (after only) or context (before only).</summary>
internal sealed record AuditChange(string Kind, string Field, string Old, string New);

/// <summary>The words of module 23: actions, people, lines of business, records and the values the commands stored.</summary>
internal static class AuditText
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly TimeSpan Vn = TimeSpan.FromHours(7);

    internal sealed record GroupInfo(string Key, string Title, string Short, Tone Tone);
    internal static readonly GroupInfo[] Groups =
    [
        new("orders", "Đơn & giao hàng", "Đơn hàng", Tone.Info),
        new("payments", "Thanh toán & hoàn tiền", "Thanh toán", Tone.Good),
        new("after_sales", "Trả hàng, Care, thu cũ", "Hậu mãi", Tone.Warn),
        new("stock", "Kho & nhập hàng", "Kho", Tone.Accent),
        new("catalog", "Sản phẩm & ưu đãi", "Sản phẩm", Tone.Info),
        new("content", "Nội dung", "Nội dung", Tone.Accent),
        new("store", "Cài đặt & nhân viên", "Cài đặt", Tone.Bad),
        new("customer", "Khách trên web", "Khách web", Tone.Neutral),
        new("other", "Khác", "Khác", Tone.Neutral),
    ];
    internal static string GroupTitle(string key) => key.Length == 0 ? "Mọi hoạt động" : Groups.FirstOrDefault(g => g.Key == key)?.Title ?? key;

    internal static string Role(string role) => role switch
    {
        "owner" => "Chủ cửa hàng", "order_staff" => "Nhân viên đơn", "warehouse_staff" => "Nhân viên kho", "content_staff" => "Nhân viên nội dung",
        "customer" => "Khách hàng", "system" => "Hệ thống", "" => "", _ => role
    };

    /// <summary>What the person did, in a few words; a decision says which way it went.</summary>
    internal static string Action(AuditEvent e)
    {
        var outcome = Field(e.After, "status");
        return e.Action switch
        {
            "approve_stock_adjustment" => outcome == "rejected" ? "Từ chối điều chỉnh tồn" : "Duyệt điều chỉnh tồn",
            "approve_trade_in_quote" => Bool(e.After, "approved") == false ? "Từ chối báo giá thu cũ" : "Duyệt báo giá thu cũ",
            "process_warranty" when Field(e.After, "state") is { Length: > 0 } s => "Care: " + Value("state", s).ToLowerInvariant(),
            "shipment_event" when outcome.Length > 0 => "Giao hàng: " + Value("status", outcome).ToLowerInvariant(),
            _ => Action(e.Action)
        };
    }
    internal static string Action(string action) => action switch
    {
        "place_order" or "checkout" => "Khách đặt đơn", "place_order_for_customer" => "Đặt đơn giúp khách", "create_customer" => "Thêm khách hàng", "confirm_order" => "Xác nhận đơn", "cancel_order" => "Hủy đơn", "shipment_event" => "Cập nhật giao hàng",
        "handoff" => "Bàn giao đơn, phát hành hóa đơn", "inspect_failed_shipment" => "Kiểm hàng giao không thành", "finalize_failed_delivery" => "Chốt đơn giao không thành",
        "create_invoice_draft" => "Lập hóa đơn nháp", "start_payment" => "Bắt đầu thanh toán", "record_payment" => "Ghi nhận thanh toán", "execute_refund" => "Hoàn tiền",
        "request_return" => "Khách yêu cầu trả hàng", "approve_return_intake" => "Duyệt nhận hàng trả", "receive_return" => "Kho nhận hàng trả", "inspect_return" => "Kiểm hàng trả",
        "approve_return" => "Duyệt trả hàng", "resolve_return" => "Xử lý xong hàng trả", "return_rejected_goods" => "Gửi lại hàng trả bị từ chối",
        "request_warranty" => "Khách yêu cầu Care", "process_warranty" => "Xử lý ca Care", "request_trade_in" => "Khách gửi yêu cầu thu cũ", "quote_trade_in" => "Báo giá thu cũ",
        "approve_trade_in_quote" => "Duyệt báo giá thu cũ", "decide_trade_in" => "Khách chọn phương án thu cũ", "receive_trade_in" => "Nhận máy thu cũ",
        "inspect_trade_in" => "Kiểm định máy thu cũ", "trade_in_shipment" => "Vận chuyển máy thu cũ", "finalize_trade_in" => "Chốt thu cũ, cấp số dư",
        "return_trade_in" => "Gửi trả máy thu cũ", "resolve_trade_in_exception" => "Xử lý ngoại lệ thu cũ",
        "create_purchase" => "Lập phiếu nhập", "approve_purchase" => "Duyệt phiếu nhập", "receive_goods" => "Nhận hàng nhập", "request_stock_adjustment" => "Đề nghị điều chỉnh tồn",
        "approve_stock_adjustment" => "Quyết định điều chỉnh tồn", "save_supplier" => "Lưu nhà cung cấp",
        "create_product" => "Tạo sản phẩm", "update_product_status" => "Đổi trạng thái sản phẩm", "create_variant" => "Tạo phiên bản bán", "update_variant" => "Sửa phiên bản bán",
        "save_category" => "Lưu nhóm sản phẩm", "set_compatibility" => "Đặt phụ kiện tương thích", "import_product_specifications" => "Nhập thông số sản phẩm", "create_promotion" => "Lập bản khuyến mãi",
        "save_landing" => "Lưu nháp trang chủ", "publish_landing" => "Xuất bản trang chủ", "restore_landing" => "Khôi phục trang chủ", "preview_landing" => "Mở link xem trước trang chủ",
        "revoke_landing_preview" => "Thu hồi link xem trước", "upload_media" => "Tải lên ảnh, tệp", "update_translation" => "Sửa nội dung sản phẩm",
        "update_settings" or "save_settings" => "Đổi cài đặt cửa hàng", "update_staff" => "Đổi quyền nhân viên",
        "save_cart" => "Khách lưu giỏ hàng", "sync_wishlist" => "Khách cập nhật yêu thích", "save_address" => "Khách lưu địa chỉ", "save_profile" => "Khách sửa hồ sơ", "read_notification" => "Khách đọc thông báo",
        _ => ModuleActions.CommandLabel(action) is { Length: > 0 } label && label != action ? label : action.Replace('_', ' ')
    };

    // ------------------------------------------------------------------ the record an event is about

    internal sealed record SubjectInfo(string Noun, string Module, string OpenText);
    internal static SubjectInfo? Subject(string kind) => kind switch
    {
        "order" => new("Đơn", "orders", "Mở đơn"),
        "customer" => new("Khách hàng", "customers", "Mở khách hàng"),
        "payment" => new("Thanh toán đơn", "payments", "Mở thanh toán"),
        "refund" => new("Hoàn tiền", "refunds", "Mở hoàn tiền"),
        "return" => new("Trả hàng đơn", "returns", "Mở hồ sơ trả hàng"),
        "warranty" => new("Ca Care", "warranty", "Mở ca Care"),
        "trade_in" => new("Thu cũ", "trade_ins", "Mở hồ sơ thu cũ"),
        "purchase" => new("Phiếu nhập", "purchases", "Mở phiếu nhập"),
        "stock_adjustment" => new("Điều chỉnh tồn", "stock_adjustments", "Mở đề nghị điều chỉnh"),
        "promotion" => new("Khuyến mãi", "promotions", "Mở khuyến mãi"),
        "setting" => new("Cài đặt", "settings", "Mở cài đặt cửa hàng"),
        "staff" => new("Nhân viên", "staff", "Mở nhân viên"),
        "product" => new("Sản phẩm", "catalogue", "Mở sản phẩm"),
        "landing" => new("Trang chủ", "landing", "Mở trang chủ"),
        "media" => new("Tệp", "media", "Mở ảnh & tài nguyên"),
        "category" => new("Nhóm sản phẩm", "categories", "Mở nhóm sản phẩm"),
        "supplier" => new("Nhà cung cấp", "suppliers", "Mở nhà cung cấp"),
        _ => null
    };
    /// <summary>The code a person would name ("BZ-…", "PO-…", a SKU), else the short form of the record id; empty when the event names no record.</summary>
    internal static string SubjectCode(AuditEvent e) => e.SubjectKind switch
    {
        "landing" => "",
        "setting" => AdminVocabulary.Value("key", e.SubjectLabel.Length > 0 ? e.SubjectLabel : e.SubjectId),
        _ => e.SubjectLabel.Length > 0 ? e.SubjectLabel : e.SubjectId.Length > 0 ? Kit.ShortId(e.SubjectId) : ""
    };
    /// <summary>"Đơn BZ-…", "Trang chủ", "Cài đặt · Giao hàng, trả hàng và điểm thưởng"; empty when the event names nothing.</summary>
    internal static string SubjectText(AuditEvent e)
    {
        if (Subject(e.SubjectKind) is not { } s) return "";
        var code = SubjectCode(e);
        return e.SubjectKind == "setting" ? s.Noun + " · " + code : code.Length == 0 ? s.Noun : s.Noun + " " + code;
    }

    // ------------------------------------------------------------------ outcome

    /// <summary>What the event ended in, when it says (a state, a decision); empty otherwise.</summary>
    internal static (string Text, Tone Tone) Outcome(AuditEvent e)
    {
        var raw = Field(e.After, "status") is { Length: > 0 } s ? s : Field(e.After, "state");
        if (raw.Length == 0 && Bool(e.After, "approved") is { } ok) return ok ? ("Đã duyệt", Tone.Good) : ("Từ chối", Tone.Bad);
        if (raw.Length == 0 && Bool(e.After, "revoked") == true) return ("Đã thu hồi", Tone.Neutral);
        if (raw.Length == 0) return ("", Tone.Neutral);
        if (e.Action == "process_warranty" || e.Action == "shipment_event") return ("", Tone.Neutral);
        var tone = raw switch
        {
            "success" or "approved" or "completed" or "received" or "repaired" or "replaced" or "refunded" or "credited" or "delivered" or "confirmed" or "closed" or "inspected" => Tone.Good,
            "failed" or "rejected" or "cancelled" or "expired" or "exception" or "unrepairable" => Tone.Bad,
            "pending" or "requested" or "draft" or "replace" or "reconciliation" or "part_received" => Tone.Warn,
            _ => Tone.Neutral
        };
        return (Value("status", raw), tone);
    }

    // ------------------------------------------------------------------ values

    private static readonly Dictionary<string, string> States = new(StringComparer.OrdinalIgnoreCase)
    {
        ["success"] = "Thành công", ["failed"] = "Không thành công", ["received"] = "Đã nhận", ["approved"] = "Đã duyệt", ["rejected"] = "Từ chối", ["requested"] = "Đã đề nghị",
        ["inspected"] = "Đã kiểm", ["credited"] = "Đã lập phiếu giảm", ["closed"] = "Đã đóng", ["repairing"] = "Đang sửa", ["repaired"] = "Đã sửa xong", ["replace"] = "Chờ đổi máy",
        ["replaced"] = "Đã đổi máy", ["refunded"] = "Đã hoàn tiền", ["returned"] = "Đã gửi trả", ["in_transit"] = "Đang vận chuyển", ["delivered"] = "Đã giao",
        ["exception"] = "Có ngoại lệ", ["no_payment_to_refund"] = "Không có khoản cần hoàn", ["pending"] = "Chờ xử lý", ["confirmed"] = "Đã xác nhận",
        ["cancelled"] = "Đã hủy", ["expired"] = "Hết hạn", ["handed_off"] = "Đã bàn giao", ["completed"] = "Hoàn tất", ["reconciliation"] = "Cần kiểm tra thanh toán",
        ["draft"] = "Bản nháp", ["part_received"] = "Đã nhận một phần", ["published"] = "Đã xuất bản", ["archived"] = "Ngừng bán", ["accepted"] = "Khách đồng ý",
        ["quoted"] = "Đã báo giá", ["finalized"] = "Đã chốt", ["hardware"] = "Phần cứng", ["software"] = "Phần mềm", ["liquid"] = "Vào nước", ["physical"] = "Va đập",
        ["banking"] = "Chuyển khoản", ["cod"] = "Thanh toán khi nhận", ["accept"] = "Đồng ý", ["decline"] = "Từ chối", ["vi"] = "Tiếng Việt", ["en"] = "Tiếng Anh",
        ["trade_in"] = "Thu cũ", ["return"] = "Trả hàng", ["product"] = "Sản phẩm", ["warranty"] = "Care",
    };
    /// <summary>A stored value in words: states, methods and kinds translated, ids shortened, money and dates formatted.</summary>
    internal static string Value(string key, string raw)
    {
        if (raw.Length == 0) return "";
        if (Guid.TryParse(raw, out _)) return Kit.ShortId(raw);
        if (Money(key) && long.TryParse(raw, NumberStyles.Integer, Inv, out var vnd)) return Ui.Money(vnd.ToString(Inv));
        if (raw.Length >= 19 && raw[4] == '-' && raw[10] == 'T' && DateTimeOffset.TryParse(raw, Inv, DateTimeStyles.AssumeUniversal, out var at)) return Kit.Moment(at);
        var k = key.Contains('.') ? key[(key.LastIndexOf('.') + 1)..] : key;
        if (k is "method" or "payment_method") return OrderPreview.Payment(raw);
        if (k is "sizeBytes" or "size_bytes" && long.TryParse(raw, out var bytes)) return bytes >= 1 << 20 ? (bytes / 1048576d).ToString("0.0", Inv) + " MB" : Math.Max(1, bytes / 1024) + " KB";
        if (States.TryGetValue(raw, out var word)) return word;
        var vocabulary = AdminVocabulary.Value(k, raw);
        return vocabulary != raw ? vocabulary : AdminVocabulary.Value("status", raw);
    }
    private static bool Money(string key) => key.Contains("vnd", StringComparison.OrdinalIgnoreCase) && !key.Contains("per", StringComparison.OrdinalIgnoreCase) || key.EndsWith("Vnd", StringComparison.Ordinal);
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["status"] = "Trạng thái", ["method"] = "Phương thức", ["payment_method"] = "Cách thanh toán", ["requested_amount_vnd"] = "Số tiền", ["totalVnd"] = "Tổng tiền",
        ["cashVnd"] = "Hoàn về tài khoản", ["creditVnd"] = "Cấp số dư mua hàng", ["invoiceNo"] = "Số hóa đơn", ["invoice_no"] = "Số hóa đơn", ["receiptNo"] = "Số phiếu nhận",
        ["creditNoteNo"] = "Số phiếu giảm", ["code"] = "Mã", ["lineCount"] = "Số dòng hàng", ["quantityDelta"] = "Chênh lệch số lượng", ["version"] = "Bản", ["revision"] = "Lần sửa",
        ["order_no"] = "Mã đơn", ["orderNo"] = "Mã đơn", ["delivered_at"] = "Giao lúc", ["sku"] = "SKU", ["price_vnd"] = "Giá bán", ["care_fee_vnd"] = "Phí Care",
        ["standard_warranty_months"] = "Bảo hành chuẩn (tháng)", ["active"] = "Đang bật", ["business_status"] = "Trạng thái bán", ["businessStatus"] = "Trạng thái bán",
        ["model_code"] = "Mã mẫu", ["content_status"] = "Trạng thái nội dung", ["locale"] = "Ngôn ngữ", ["sections"] = "Khối nội dung", ["specs"] = "Thông số", ["mime"] = "Loại tệp",
        ["sizeBytes"] = "Dung lượng", ["visibility"] = "Hiển thị", ["referenceType"] = "Gắn với", ["trackingNo"] = "Mã vận đơn", ["note"] = "Ghi chú", ["refundRequired"] = "Cần hoàn tiền",
        ["decision"] = "Lựa chọn", ["damage_kind"] = "Loại hư hỏng", ["inspection_result"] = "Kết quả kiểm", ["grand_total_vnd"] = "Tổng hóa đơn", ["subtotal_vnd"] = "Tiền hàng",
        ["discount_total_vnd"] = "Giảm giá", ["customer_snapshot"] = "Khách", ["staff_snapshot"] = "Nhân viên lập", ["issued_at"] = "Phát hành lúc", ["lifecycle"] = "Trạng thái hóa đơn",
        ["currency"] = "Tiền tệ", ["condition"] = "Tình trạng", ["leftQuarantine"] = "Đã rời khu chờ kiểm", ["requiresOwnerApproval"] = "Cần chủ duyệt", ["requiresWarehouseHandoff"] = "Cần kho bàn giao",
        ["requiresReturnDisposition"] = "Cần xử lý hàng trả", ["previewGranted"] = "Đã cấp link xem trước", ["approved"] = "Đã duyệt", ["revoked"] = "Đã thu hồi", ["count"] = "Số mục",
        ["inspected"] = "Đã kiểm", ["units"] = "Số thiết bị", ["resolved"] = "Đã xử lý", ["role"] = "Vai trò", ["staff_code"] = "Mã nhân viên", ["key"] = "Mục cài đặt",
        ["created_at"] = "Tạo lúc", ["quantity"] = "Số lượng",
    };
    internal static string Name(string key)
    {
        if (key.StartsWith("value.", StringComparison.Ordinal)) { var sub = key[6..]; var name = SettingsView.FieldName(sub); return name != sub ? name : AdminVocabulary.Field(sub); }
        if (Names.TryGetValue(key, out var label)) return label;
        var field = AdminVocabulary.Field(key);
        return field != key ? field : key.Replace('_', ' ');
    }

    // ------------------------------------------------------------------ what changed

    /// <summary>Keys that are plumbing (ids, request keys) or repeat the record already named above.</summary>
    private static bool Hidden(string key)
    {
        var k = key.Contains('.') ? key[(key.LastIndexOf('.') + 1)..] : key;
        return k is "id" or "request_key" or "responsible_staff_id" or "page_id" or "entitlement_id" or "saved" or "order_no" or "orderNo" or "customer_id" or "order_id" or "user_id" or "issued_by_user_id"
            || k.EndsWith("Id", StringComparison.Ordinal) || k.EndsWith("Ids", StringComparison.Ordinal) || k.EndsWith("_id", StringComparison.Ordinal);
    }
    /// <summary>Same field, whatever the command called it: an order's state before, the result's status after.</summary>
    private static string Canonical(string key) => key is "order_status" or "state" ? "status" : key == "business_status" ? "businessStatus" : key;
    private static Dictionary<string, JsonElement> Flat(JsonElement json)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (json.ValueKind != JsonValueKind.Object) return map;
        foreach (var p in json.EnumerateObject())
        {
            if (p.Value.ValueKind == JsonValueKind.Object && p.Value.EnumerateObject().Count() <= 12)
                foreach (var q in p.Value.EnumerateObject()) map[p.Name + "." + q.Name] = q.Value;
            else map[Canonical(p.Name)] = p.Value;
        }
        return map;
    }
    private static string Show(string key, JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => Value(key, v.GetString() ?? ""),
        JsonValueKind.Number => Money(key) ? Ui.Money(v.GetRawText()) : v.TryGetInt64(out var n) ? Kit.N(n) : v.GetRawText(),
        JsonValueKind.True => "Có",
        JsonValueKind.False => "Không",
        JsonValueKind.Array => v.GetArrayLength() == 0 ? "không có" : v.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String && !Guid.TryParse(x.GetString(), out _)) && v.GetArrayLength() <= 3
            ? string.Join(", ", v.EnumerateArray().Select(x => Value(key, x.GetString() ?? ""))) : $"{v.GetArrayLength()} mục",
        JsonValueKind.Object => $"{v.EnumerateObject().Count()} mục",
        _ => ""
    };
    /// <summary>
    /// What the snapshots say: fields that changed (old → new) first, then what the command produced, then how things stood
    /// before. Ids and repeats of the record's own code are left out; values are in words.
    /// </summary>
    internal static List<AuditChange> Changes(AuditEvent e)
    {
        var before = Flat(e.Before); var after = Flat(e.After);
        var changed = new List<AuditChange>(); var result = new List<AuditChange>(); var context = new List<AuditChange>();
        foreach (var (key, value) in after)
        {
            if (Hidden(key)) continue;
            var now = Show(key, value);
            if (before.TryGetValue(key, out var was))
            {
                var old = Show(key, was);
                if (old != now) changed.Add(new("changed", Name(key), old.Length == 0 ? "trống" : old, now.Length == 0 ? "trống" : now));
            }
            else if (now.Length > 0) result.Add(new("result", Name(key), "", now));
        }
        foreach (var (key, value) in before)
        {
            if (Hidden(key) || after.ContainsKey(key)) continue;
            var old = Show(key, value);
            if (old.Length > 0) context.Add(new("context", Name(key), old, ""));
        }
        return [.. changed, .. result, .. context];
    }

    // ------------------------------------------------------------------ small readers

    internal static string Field(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    internal static bool? Bool(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
    internal static string Clock(DateTimeOffset? at) => at is { } t ? t.ToOffset(Vn).ToString("HH:mm:ss", Inv) : "—";
    internal static string Ago(DateTimeOffset? at)
    {
        if (at is not { } t) return "";
        var span = DateTimeOffset.UtcNow - t;
        return span.TotalSeconds < 60 ? "vừa xong" : span.TotalMinutes < 60 ? $"{(int)span.TotalMinutes} phút trước" : span.TotalHours < 24 ? $"{(int)span.TotalHours} giờ trước" : span.TotalDays < 60 ? $"{(int)span.TotalDays} ngày trước" : "";
    }
    /// <summary>"Nhân viên 01 · Nhân viên đơn"; a customer is "Khách …", an event with no actor is the system.</summary>
    internal static string Actor(AuditEvent e) => e.ActorRole switch
    {
        "system" => "Hệ thống",
        "customer" => "Khách " + (e.ActorName.Length > 0 ? e.ActorName : Kit.ShortId(e.ActorId)),
        _ => (e.ActorName.Length > 0 ? e.ActorName : e.ActorId.Length > 0 ? Kit.ShortId(e.ActorId) : "Không rõ") + (e.ActorRole.Length > 0 ? " · " + Role(e.ActorRole) : "")
    };
}
