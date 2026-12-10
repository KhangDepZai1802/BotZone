using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>One device of a trade-in request as the server reads it (D19): what the customer declared, the latest
/// inspection and its photos, the latest offer and the customer's choice, and the credit once granted. Amounts and the
/// price cap are there for the owner and the order staff only.</summary>
internal sealed class TradeItem(JsonElement row)
{
    internal JsonElement Row { get; } = row;
    internal string Id => Ui.Text(Row, "id");
    internal string Code => Ui.Text(Row, "code");
    internal string Product => Ui.Text(Row, "product") is { Length: > 0 } name ? name : Sku.Length > 0 ? Sku : "Thiết bị";
    internal string Sku => Ui.Text(Row, "sku");
    internal string Options => TradeCase.Obj(Row, "options") is { ValueKind: JsonValueKind.Object } o ? string.Join(" · ", o.EnumerateObject().Select(x => x.Value.ToString()).Where(x => x.Length > 0)) : "";
    internal int Qty => Math.Max(1, Kit.Int(Row, "qty"));
    internal string Identifier => Ui.Text(Row, "identifier");
    internal bool SoldHere => TradeCase.Flag(Row, "soldHere");
    internal string State => Ui.Text(Row, "state");
    internal JsonElement Declared => TradeCase.Obj(Row, "declared");
    internal JsonElement Inspection => TradeCase.Obj(Row, "inspection");
    internal JsonElement Checked => TradeCase.Obj(Inspection, "condition");
    internal bool Inspected => Inspection.ValueKind == JsonValueKind.Object;
    internal int Inspections => Kit.Int(Row, "inspections");
    internal IReadOnlyList<JsonElement> Photos => photos ??= Ui.Rows(Row, "photos");
    private List<JsonElement>? photos;
    internal JsonElement Offer => TradeCase.Obj(Row, "offer");
    internal long? OfferVnd => TradeCase.Money(Offer, "offeredVnd");
    internal string Decision => Ui.Text(Offer, "decision");
    internal DateTimeOffset? DecidedAt => Kit.When(Offer, "decidedAt");
    internal string QuoteItemId => Ui.Text(Offer, "quoteItemId");
    internal JsonElement Credit => TradeCase.Obj(Row, "credit");
    internal bool Credited => Credit.ValueKind == JsonValueKind.Object;
    internal long? CreditVnd => TradeCase.Money(Credit, "vnd");
    internal long? CapVnd => TradeCase.Money(Row, "capVnd");
    /// <summary>The customer took the offer and the credit is not granted yet: finalize_trade_in takes it now.</summary>
    internal bool AwaitsCredit => State == "accepted" && !Credited;
    /// <summary>The customer refused the offer: the device goes back, at the counter or by parcel.</summary>
    internal bool AwaitsReturn => State == "rejected";
    internal bool AtInspection => State is "requested" or "received" or "inspected";
    /// <summary>What identifies the device on the bench: its serial, else its options.</summary>
    internal string Identity => string.Join(" · ", new[] { Identifier.Length > 0 ? "Số máy " + Identifier : "", Options, Qty > 1 ? Kit.N(Qty) + " cái" : "" }.Where(x => x.Length > 0));
    internal string Grade => Ui.Text(Checked, "grade");
    internal string Battery => Ui.Text(Checked, "battery");
}

/// <summary>A trade-in request with its devices, quote versions, parcels and steps (D19). Queue says whose turn it is:
/// the warehouse receives and inspects, the order staff or owner quote, the owner approves offers above the price cap,
/// the customer decides on the web, then the credit is granted or the device goes back.</summary>
internal sealed class TradeCase(JsonElement row)
{
    internal JsonElement Row { get; } = row;
    internal string Id => Ui.Text(Row, "id");
    internal string CustomerId => Ui.Text(Row, "customer_id");
    internal string Method => Ui.Text(Row, "reception_method");
    internal bool Remote => Method == "remote";
    internal string State => Ui.Text(Row, "state");
    internal DateTimeOffset? Created => Kit.When(Row, "created_at");
    /// <summary>The database clock when the page read the case: quote deadlines count from it, not from this PC.</summary>
    internal DateTimeOffset Now => Kit.When(Row, "read_at") ?? DateTimeOffset.UtcNow;
    internal IReadOnlyList<TradeItem> Items => items ??= Ui.Rows(Row, "items").Select(x => new TradeItem(x)).Where(x => x.Id.Length > 0).ToList();
    private List<TradeItem>? items;
    internal IReadOnlyList<JsonElement> Quotes => quotes ??= Ui.Rows(Row, "quotes");
    private List<JsonElement>? quotes;
    internal JsonElement Latest => Quotes.Count > 0 ? Quotes[0] : default;
    internal bool Quoted => Latest.ValueKind == JsonValueKind.Object;
    internal int Version => Kit.Int(Latest, "version");
    internal bool LatestApproved => Ui.Text(Latest, "approvedBy").Length > 0;
    internal bool LatestExpired => Flag(Latest, "expired");
    internal DateTimeOffset? ExpiresAt => Kit.When(Latest, "expiresAt");
    internal IReadOnlyList<JsonElement> Shipments => Ui.Rows(Row, "shipments");
    internal JsonElement Inbound => Shipments.FirstOrDefault(x => Ui.Text(x, "direction") == "inbound");
    internal JsonElement Outbound => Shipments.FirstOrDefault(x => Ui.Text(x, "direction") == "outbound");
    internal IReadOnlyList<JsonElement> History => history ??= Ui.Rows(Row, "history");
    private List<JsonElement>? history;
    internal static bool Flag(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
    internal static JsonElement Obj(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;
    internal static long? Money(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    /// <summary>False for a row from an API before D19, which has no devices, quotes or parcels to go by.</summary>
    internal static bool Current(JsonElement row) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty("items", out _) && row.TryGetProperty("quotes", out _);

    internal bool ParcelTrouble => Shipments.Any(x => Ui.Text(x, "state") == "exception");
    internal bool AwaitsCredit => Items.Any(x => x.AwaitsCredit);
    internal bool AwaitsReturn => Items.Any(x => x.AwaitsReturn);
    internal bool PendingChoice => Quoted && Items.Any(x => x.Decision == "pending");
    internal IEnumerable<TradeItem> ToInspect => Items.Where(x => x.State is "requested" or "received");
    internal string Queue => State switch
    {
        "requested" => "intake",
        "exception" => Outbound.ValueKind == JsonValueKind.Object ? "settle" : "intake",
        "received" => "inspect",
        "inspected" => "quote",
        "contact_pending" => AwaitsCredit || AwaitsReturn ? "settle" : "quote",
        "quoted" when AwaitsCredit || AwaitsReturn => "settle",
        "quoted" when !LatestApproved || LatestExpired => "quote",
        "quoted" => "customer",
        "completed" or "returned" => "done",
        _ => "done"
    };
    /// <summary>The newest step of the case: how long it has waited where it is.</summary>
    internal DateTimeOffset? Since
    {
        get
        {
            var moments = new List<DateTimeOffset?> { Created };
            moments.AddRange(History.Select(x => Kit.When(x, "at")));
            foreach (var item in Items) { moments.Add(Kit.When(item.Inspection, "at")); moments.Add(item.DecidedAt); moments.Add(Kit.When(item.Credit, "at")); }
            foreach (var quote in Quotes) { moments.Add(Kit.When(quote, "quotedAt")); moments.Add(Kit.When(quote, "approvedAt")); }
            return moments.Where(x => x is not null).DefaultIfEmpty(Created).Max();
        }
    }
    internal string Products => Items.Count switch { 0 => "Chưa có thiết bị", 1 => Items[0].Product, _ => Items[0].Product + $" và {Kit.N(Items.Count - 1)} máy khác" };
    internal long OfferTotal => Items.Sum(x => x.OfferVnd ?? 0);
}

/// <summary>Vietnamese labels for what the customer declares and the warehouse records, shared by the page and its forms.</summary>
internal static class TradeLabels
{
    internal static string Method(string method) => method switch { "store" => "Tại cửa hàng", "remote" => "Gửi từ xa", _ => method };
    internal static string Working(string value) => value switch
    {
        "working" => "Hoạt động bình thường", "damaged" => "Có lỗi hoặc hư hỏng", "not_working" => "Không lên nguồn",
        // Results written by the generic form before D19.
        "new" => "Nguyên trạng", "opened" => "Đã mở hộp", "used" => "Đã sử dụng", "faulty" => "Có lỗi", _ => value
    };
    /// <summary>The same answer in a table cell, where the row already says it is about working.</summary>
    internal static string WorkingShort(string value) => value switch { "working" => "Bình thường", "damaged" => "Có lỗi", "not_working" => "Không lên nguồn", _ => Working(value) };
    internal static string Screen(string value) => value switch { "intact" => "Nguyên vẹn", "scratched" => "Trầy xước", "cracked" => "Nứt vỡ", _ => value };
    internal static string Grade(string value) => value switch { "A" => "Loại A · như mới", "B" => "Loại B · trầy nhẹ", "C" => "Loại C · trầy nhiều, móp", "D" => "Loại D · lỗi chức năng", _ => value };
    internal static string GradeShort(string value) => value is "A" or "B" or "C" or "D" ? "Loại " + value : value;
    internal static string ItemState(string state) => state switch
    {
        "requested" => "Chờ nhận", "received" => "Chờ kiểm định", "inspected" => "Đã kiểm định", "quoted" => "Đã báo giá",
        "accepted" => "Khách đồng ý", "rejected" => "Khách từ chối", "completed" => "Đã cấp số dư", "returned" => "Đã trả lại máy", "exception" => "Ngoại lệ", _ => state
    };
    internal static string Parcel(string state, bool inbound) => state switch
    {
        "created" => inbound ? "chờ khách gửi" : "chờ gửi đi", "in_transit" => "đang vận chuyển", "delivered" => inbound ? "đã tới cửa hàng" : "khách đã nhận", "exception" => "gặp sự cố", _ => state
    };
    internal static string Battery(string value) => value.Length == 0 ? "" : value.All(char.IsAsciiDigit) ? value + "%" : value;
    /// <summary>One line for the list: grade, battery and screen as the warehouse found them.</summary>
    internal static string Found(TradeItem item)
    {
        if (!item.Inspected) return "";
        var c = item.Checked;
        return string.Join(" · ", new[] { GradeShort(Ui.Text(c, "grade")), Ui.Text(c, "condition") is "damaged" or "not_working" ? WorkingShort(Ui.Text(c, "condition")).ToLowerInvariant() : "", Ui.Text(c, "battery") is { Length: > 0 } b ? "pin " + Battery(b) : "", Ui.Text(c, "screen") is { Length: > 0 } s ? Screen(s).ToLowerInvariant() : "",
            TradeCase.Flag(c, "activationLock") ? "còn khóa iCloud" : "" }.Where(x => x.Length > 0).DefaultIfEmpty(Working(Ui.Text(c, "condition"))));
    }
}

/// <summary>What the customer declared beside what the warehouse found, one fact per line. A fact that disagrees is
/// marked, so the person quoting sees at once where the device differs from the customer's word.</summary>
internal sealed class FactTable : Control
{
    internal sealed record Fact(string Label, string Declared, string Found, Tone Tone = Tone.Neutral, bool Differs = false);
    private IReadOnlyList<Fact> facts = [];
    private string declaredHead = "Khách khai", foundHead = "Kho kiểm";
    internal IReadOnlyList<Fact> Facts => facts;
    internal FactTable(string name)
    {
        Name = name;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Surface;
        TabStop = false;
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = "Khách khai và kho kiểm";
    }
    internal void Set(IReadOnlyList<Fact> values, string declared = "Khách khai", string found = "Kho kiểm")
    {
        facts = values;
        declaredHead = declared;
        foundHead = found;
        AccessibleDescription = string.Join("; ", values.Select(x => $"{x.Label}: khách khai {(x.Declared.Length > 0 ? x.Declared : "không ghi")}, kho kiểm {(x.Found.Length > 0 ? x.Found : "chưa có")}" + (x.Differs ? ", khác lời khách" : "")));
        Invalidate();
    }
    private int Row => this.S(30);
    internal int Measure() => facts.Count == 0 ? 0 : Row * (facts.Count + 1) + this.S(4);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (facts.Count == 0) return;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var shape = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10))) using (var fill = new SolidBrush(Ui.Paper)) g.FillPath(fill, shape);
        var label = (int)(Width * .26f);
        var half = (Width - label) / 2;
        var pad = this.S(12);
        Kit.Draw(g, "", Kit.SmallStrong, new Rectangle(pad, 0, label - pad, Row), Ui.Muted);
        Kit.Draw(g, declaredHead, Kit.SmallStrong, new Rectangle(label, 0, half - this.S(8), Row), Ui.Muted);
        Kit.Draw(g, foundHead, Kit.SmallStrong, new Rectangle(label + half, 0, half - pad, Row), Ui.Muted);
        using var line = new Pen(Ui.Line);
        for (var i = 0; i < facts.Count; i++)
        {
            var y = Row * (i + 1);
            g.DrawLine(line, pad, y, Width - pad, y);
            var fact = facts[i];
            Kit.Draw(g, fact.Label, Kit.Small, new Rectangle(pad, y, label - pad, Row), Ui.Muted);
            Kit.Draw(g, fact.Declared.Length > 0 ? fact.Declared : "—", Kit.Small, new Rectangle(label, y, half - this.S(8), Row), fact.Declared.Length > 0 ? Ui.Ink : Ui.Muted);
            var color = fact.Tone == Tone.Neutral ? fact.Found.Length > 0 ? Ui.Ink : Ui.Muted : Kit.Ink(fact.Tone);
            var font = fact.Differs || fact.Tone is Tone.Bad or Tone.Warn ? Kit.SmallStrong : Kit.Small;
            var text = (fact.Differs ? "≠ " : "") + (fact.Found.Length > 0 ? fact.Found : "—");
            Kit.Draw(g, text, font, new Rectangle(label + half, y, half - pad, Row), color);
        }
    }
}
