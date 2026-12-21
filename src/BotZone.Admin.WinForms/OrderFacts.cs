using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>
/// One order as the detail page tells it (D147): the read of <c>api/orders/{id}</c> turned into the words and sums the
/// page shows. Fields a role does not receive (money for the warehouse) stay empty and are simply not drawn.
/// </summary>
internal sealed class OrderFacts
{
    internal sealed record Line(string Name, string Sub, int Quantity, long Unit, long Net, IReadOnlyList<string> Serials, bool Care);
    internal sealed record Event(string Title, DateTimeOffset? At, Tone Tone);

    internal JsonElement Data { get; private init; }
    internal JsonElement Order { get; private init; }
    internal string Id { get; private init; } = "";
    internal string Code { get; private init; } = "";
    internal string State { get; private init; } = "";
    internal string Method { get; private init; } = "";
    internal bool Money { get; private init; }
    internal long Total { get; private init; }
    internal long CashDue { get; private init; }
    internal long CashPaid { get; private init; }
    internal long CreditUsed { get; private init; }
    internal long Refunded { get; private init; }
    internal long Subtotal { get; private init; }
    internal long Voucher { get; private init; }
    /// <summary>What each promotion took off, named as the customer sees it; part of <see cref="Voucher"/>.</summary>
    internal IReadOnlyList<(string Label, long Amount)> Promotions { get; private init; } = [];
    /// <summary>The employee who placed the order for the customer; empty when the customer ordered.</summary>
    internal string PlacedBy { get; private init; } = "";
    internal long Points { get; private init; }
    internal long Shipping { get; private init; }
    internal DateTimeOffset? Created { get; private init; }
    internal DateTimeOffset? Expires { get; private init; }
    internal DateTimeOffset? Delivered { get; private init; }
    internal DateTimeOffset? HandedOff { get; private init; }
    internal DateTimeOffset? Collected { get; private init; }
    internal string Responsible { get; private init; } = "";
    /// <summary>The newest parcel of the order and its state; empty before the handoff.</summary>
    internal string ShipmentId { get; private init; } = "";
    internal string Tracking { get; private init; } = "";
    internal string Parcel { get; private init; } = "";
    internal DateTimeOffset? Inspected { get; private init; }
    internal string InspectedCondition { get; private init; } = "";
    internal string InvoiceId { get; private init; } = "";
    internal string InvoiceNo { get; private init; } = "";
    internal string InvoiceLifecycle { get; private init; } = "";
    internal DateTimeOffset? InvoiceIssued { get; private init; }
    internal int ReturnDays { get; private init; }
    internal IReadOnlyList<Line> Goods { get; private init; } = [];
    internal IReadOnlyList<Event> Delivery { get; private init; } = [];
    internal IReadOnlyList<(string Text, string Amount, Tone Tone, DateTimeOffset? At)> Payments { get; private init; } = [];
    internal JsonElement Address { get; private init; }

    internal bool Prepaid => Method != "cod";
    internal bool Paid => CashDue <= 0 || CashPaid >= CashDue;
    internal bool HoldExpired => State == "pending" && Expires is { } at && at <= DateTimeOffset.UtcNow;
    internal long ToRefund => Math.Max(0, CashPaid - Refunded);

    private static long Amount(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : decimal.TryParse(Ui.Text(row, key), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? (long)d : 0;

    internal static OrderFacts From(JsonElement data, string? role)
    {
        var order = data.GetProperty("order");
        var money = role != "warehouse_staff";
        var units = Ui.Rows(data, "units");
        var serials = units.GroupBy(u => Ui.Text(u, "order_item_id")).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.SelectMany(u => u.TryGetProperty("identifiers", out var ids) && ids.ValueKind == JsonValueKind.Array ? ids.EnumerateArray().Select(x => Ui.Text(x, "value")) : []).Where(x => x.Length > 0).ToList());
        var items = Ui.Rows(data, "items");
        var goods = new List<Line>();
        long subtotal = 0, voucher = 0, points = 0, shipping = 0;
        foreach (var item in items)
        {
            var snapshot = item.TryGetProperty("snapshot", out var s) && s.ValueKind == JsonValueKind.Object ? s : item;
            var sku = Ui.Text(snapshot, "sku");
            var name = Ui.Text(snapshot, "name", "product_name");
            var quantity = Math.Max(1, Kit.Int(item, "quantity"));
            var unit = Amount(item, "unit_price_vnd");
            var net = Amount(item, "net_amount_vnd");
            if (sku == "shipping" || Ui.Text(item, "line_type") == "shipping") { shipping += net; continue; }
            subtotal += unit * quantity; voucher += Amount(item, "voucher_discount_vnd"); points += Amount(item, "points_discount_vnd");
            var options = snapshot.TryGetProperty("options", out var o) && o.ValueKind == JsonValueKind.Object
                ? string.Join(" · ", o.EnumerateObject().Where(p => p.Name != "demo" && p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number).Select(p => p.Value.ToString()).Where(x => x.Length > 0))
                : "";
            var care = Ui.Text(item, "line_type") == "warranty";
            goods.Add(new Line(name.Length > 0 ? name : sku, string.Join(" · ", new[] { care ? "Gói bảo hành" : sku, options }.Where(x => x.Length > 0)), quantity, unit, net, serials.GetValueOrDefault(Ui.Text(item, "id")) ?? [], care));
        }
        var receipts = Ui.Rows(data, "receipts");
        var cashPaid = receipts.Where(r => Ui.Text(r, "tender_kind") == "cash_demo").Sum(r => Amount(r, "amount_vnd"));
        var refunds = Ui.Rows(data, "refunds");
        var refunded = refunds.Where(r => Ui.Text(r, "status") is "success" or "completed" or "succeeded").Sum(r => Amount(r, "amount_vnd"));
        var shipments = Ui.Rows(data, "shipments");
        var last = shipments.LastOrDefault();
        var events = shipments.SelectMany(x => x.TryGetProperty("events", out var e) && e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(v => v.Clone()) : []).ToList();
        var delivery = events.Select(e => (status: Ui.Text(e, "status"), at: Kit.When(e, "occurred_at") ?? Kit.When(e, "created_at")))
            .Select(e => new Event(e.status switch { "handed_off" => "Kho bàn giao cho vận chuyển", "in_transit" => "Đang giao hàng", "delivered" => "Giao thành công", "failed" => "Giao không thành công", "returned" => "Hàng đã thu hồi về cửa hàng", "closed" => "Đã chốt giao không thành", _ => OrdersView.StateLabel(e.status) }, e.at,
                e.status switch { "delivered" => Tone.Good, "failed" => Tone.Bad, "returned" or "closed" => Tone.Warn, _ => Tone.Accent })).ToList();
        if (last.ValueKind == JsonValueKind.Object && Kit.When(last, "inspected_at") is { } inspectedAt)
            delivery.Add(new Event("Kho kiểm kiện thu hồi · " + Condition(Ui.Text(last, "inspected_condition")), inspectedAt, Tone.Warn));
        delivery = delivery.OrderBy(e => e.At ?? DateTimeOffset.MaxValue).ToList();
        var payments = new List<(string, string, Tone, DateTimeOffset?)>();
        if (money)
        {
            foreach (var a in Ui.Rows(data, "attempts"))
            {
                var status = Ui.Text(a, "status");
                payments.Add(($"{OrderPreview.Payment(Ui.Text(a, "method"))} · {AttemptLabel(status)}", Ui.Money(Ui.Text(a, "requested_amount_vnd")), status switch { "success" => Tone.Good, "pending" => Tone.Warn, "reconciliation" => Tone.Bad, _ => Tone.Neutral }, Kit.When(a, "created_at")));
            }
            foreach (var r in refunds) payments.Add(($"Hoàn tiền · {AttemptLabel(Ui.Text(r, "status"))}", Ui.Money(Ui.Text(r, "amount_vnd")), Tone.Info, Kit.When(r, "completed_at")));
        }
        var invoice = data.TryGetProperty("invoice", out var inv) && inv.ValueKind == JsonValueKind.Object ? inv : default;
        var policy = order.TryGetProperty("policy_snapshot", out var p) && p.ValueKind == JsonValueKind.Object ? p : default;
        return new OrderFacts
        {
            Data = data,
            Order = order,
            Id = Ui.Text(order, "id"),
            Code = Ui.Text(order, "order_no"),
            State = Ui.Text(order, "order_status"),
            Method = Ui.Text(order, "payment_method"),
            Money = money,
            Total = Amount(order, "total_vnd"),
            CashDue = units.Sum(u => Amount(u, "cash_planned_vnd")),
            CreditUsed = units.Sum(u => Amount(u, "credit_planned_vnd")),
            CashPaid = cashPaid,
            Refunded = refunded,
            Subtotal = subtotal,
            Voucher = voucher,
            Promotions = money ? Ui.Rows(data, "promotions").Select(p => (OrderSums.PromotionLabel(p), Amount(p, "amount_vnd"))).Where(p => p.Item2 > 0).ToList() : [],
            PlacedBy = Ui.Text(data, "placedBy"),
            Points = points,
            Shipping = shipping,
            Created = Kit.When(order, "created_at"),
            Expires = Kit.When(order, "expires_at"),
            Delivered = Kit.When(order, "delivered_at"),
            HandedOff = shipments.Count > 0 ? Kit.When(shipments[0], "created_at") : null,
            Collected = receipts.Where(r => Ui.Text(r, "tender_kind") == "cash_demo").Select(r => Kit.When(r, "received_at")).LastOrDefault(),
            Responsible = Ui.Text(order, "responsible_staff_id"),
            ShipmentId = Ui.Text(last, "id"),
            Tracking = Ui.Text(last, "tracking_no"),
            Parcel = Ui.Text(last, "status"),
            Inspected = last.ValueKind == JsonValueKind.Object ? Kit.When(last, "inspected_at") : null,
            InspectedCondition = Ui.Text(last, "inspected_condition"),
            InvoiceId = Ui.Text(invoice, "id"),
            InvoiceNo = Ui.Text(invoice, "invoice_no"),
            InvoiceLifecycle = Ui.Text(invoice, "lifecycle"),
            InvoiceIssued = invoice.ValueKind == JsonValueKind.Object ? Kit.When(invoice, "issued_at") : null,
            ReturnDays = int.TryParse(Ui.Text(policy, "returnDays"), out var days) ? days : 0,
            Goods = goods,
            Delivery = delivery,
            Payments = payments,
            Address = order.TryGetProperty("address_snapshot", out var address) ? address.Clone() : default
        };
    }
    internal static string Condition(string value) => value switch { "new" => "còn nguyên, bán lại được", "opened" => "đã mở hộp", "used" => "đã qua sử dụng", "faulty" => "bị lỗi", _ => "chưa ghi tình trạng" };
    internal static string AttemptLabel(string status) => status switch { "success" or "succeeded" or "completed" => "thành công", "failed" => "thất bại", "pending" => "đang chờ", "cancelled" => "đã hủy", "expired" => "hết hạn", "reconciliation" => "tiền về muộn", _ => status };
    /// <summary>The headline state: a delivered order still collecting its COD money reads "Đã giao", not "Đã bàn giao".</summary>
    internal string StateText => State switch
    {
        "pending" when HoldExpired => "Quá hạn giữ hàng",
        "pending" when Prepaid && !Paid => "Chờ khách thanh toán",
        "pending" => "Chờ duyệt",
        "confirmed" => "Chờ bàn giao",
        "handed_off" => Parcel switch { "in_transit" => "Đang giao", "delivered" => Paid ? "Đã giao" : "Đã giao · chờ thu tiền", "failed" => "Giao không thành", "returned" => "Hàng đã thu hồi", "closed" => "Đã chốt giao không thành", _ => "Đã bàn giao" },
        "reconciliation" => "Tiền về muộn",
        _ => OrdersView.StateLabel(State)
    };
    internal Tone StateTone => State switch
    {
        "pending" when HoldExpired => Tone.Bad,
        "handed_off" when Parcel is "failed" or "returned" => Tone.Bad,
        "handed_off" when Parcel == "delivered" => Tone.Good,
        _ => OrderPreview.ToneOf(State)
    };
    /// <summary>The five steps of an order (placed, approved, handed over, delivered, completed): how many are done, and whether it left the flow.</summary>
    internal (int Done, bool Left) Progress => State switch
    {
        "pending" => (1, false),
        "confirmed" => (2, false),
        "handed_off" => (Delivered is null ? 3 : 4, false),
        "completed" => (5, false),
        _ => (HandedOff is null ? 1 : 3, true)
    };
    internal string Recipient => string.Join(" · ", new[] { Ui.Text(Address, "recipient", "name"), Ui.Text(Address, "phone") }.Where(x => x.Length > 0));
    internal string Street => string.Join(", ", new[] { Ui.Text(Address, "addressLine", "address_line", "address"), Ui.Text(Address, "ward"), Ui.Text(Address, "province", "city") }.Where(x => x.Length > 0));
    internal static string Left(DateTimeOffset? until)
    {
        if (until is null) return "";
        var left = until.Value - DateTimeOffset.UtcNow;
        return left <= TimeSpan.Zero ? "đã quá hạn" : left.TotalMinutes < 60 ? $"còn {Math.Max(1, (int)left.TotalMinutes)} phút" : left.TotalHours < 24 ? $"còn {(int)left.TotalHours} giờ {left.Minutes} phút" : "tới " + Kit.Moment(until);
    }
}
