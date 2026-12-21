using System.Drawing.Drawing2D;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 12 · Ưu đãi (D71–D75). A desk for the code a customer reads out: whether it works right now, how much it takes
/// off, on which goods and until when. Each code is a ticket; its page walks through the same checks the checkout makes,
/// in the same order, with the reason when one fails. The owner opens a new version in place, beside a preview of what
/// the customer will get. Nothing here changes how a discount is computed; the trial figure mirrors the checkout rule.
/// </summary>
internal sealed class PromotionsView : WorkspacePage
{
    internal sealed record Target(string Kind, string Id, string Name, bool Excluded = false);
    internal sealed record Version(int No, string Type, long Value, long? Cap, long MinPurchase, DateTimeOffset Starts, DateTimeOffset Ends, bool AllProducts, IReadOnlyList<Target> Targets, int Used, DateTimeOffset? At, string By, string Reason)
    {
        internal string Kind { get; init; } = PromotionKinds.Voucher;
        /// <summary>The steps above the first one; only an order promotion has them.</summary>
        internal IReadOnlyList<Step> Higher { get; init; } = [];
        internal IReadOnlyList<Step> Steps => [new(MinPurchase, Value, Cap), .. Higher];
        internal Step Top => Steps[^1];
    }
    /// <summary>From this much of goods, take off this much, at most the cap.</summary>
    internal sealed record Step(long Min, long Value, long? Cap);
    internal sealed record Promo(string Id, string Code, string Name, bool Active, int? MaxUses, int? PerCustomer, int Used, int Held, int VersionCount, IReadOnlyList<Version> Versions)
    {
        /// <summary>The checkout always takes the highest version number, whatever its dates.</summary>
        internal Version? Current => Versions.Count > 0 ? Versions[0] : null;
        internal string Kind { get; init; } = PromotionKinds.Voucher;
        internal bool Automatic => PromotionKinds.Automatic(Kind);
        /// <summary>Only a customer who has never ordered may use it.</summary>
        internal bool NewOnly { get; init; }
    }
    internal enum State { Usable, Upcoming, Exhausted, Expired, Off, Empty }
    /// <summary>One check of the checkout. <c>Ok</c> is null when it depends on the customer's cart.</summary>
    internal sealed record Gate(string Title, bool? Ok, string Detail, string Kind = "");
    /// <summary>What the owner typed for a new version, as text, the way the fields hold it.</summary>
    /// <summary><c>Scope</c> is "all" or "pick"; <c>Targets</c> holds the applied goods and the left-out ones (<c>Excluded</c>).</summary>
    internal sealed record Entry(string Code, string Name, string Type, string Value, string Cap, string Min, DateTime Starts, DateTime Ends, string MaxUses, string PerCustomer, string Scope, IReadOnlyList<Target> Targets, string Reason)
    {
        internal string Kind { get; init; } = PromotionKinds.Voucher;
        /// <summary>The steps above the first one, as typed; the first is Min, Value and Cap.</summary>
        internal IReadOnlyList<TierEditor.Row> Higher { get; init; } = [];
        internal bool NewOnly { get; init; }
        internal IReadOnlyList<TierEditor.Row> Steps => [new(Min, Value, Cap), .. Higher];
    }

    internal sealed class Draft
    {
        /// <summary>Null when a new code is being created.</summary>
        internal Promo? Of { get; init; }
        /// <summary>The version the preview and the change list compare against; moves when another session adds one.</summary>
        internal Version? Base { get; set; }
        internal string Note { get; set; } = "";
        internal Tone NoteTone { get; set; } = Tone.Info;
    }

    internal static readonly Color UsedColor = ColorTranslator.FromHtml("#2E78B0"), HeldColor = ColorTranslator.FromHtml("#C9851A");
    private static readonly TimeSpan Vn = TimeSpan.FromHours(7);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    internal static readonly Font CodeFont = new("Consolas", 11.5f, FontStyle.Bold), BigCode = new("Consolas", 17f, FontStyle.Bold);

    internal static string Money(long value) => Kit.N(value) + " ₫";
    internal static string Normalize(string code) => code.Trim().ToUpperInvariant();
    internal static string When(DateTimeOffset at) => at.ToOffset(Vn).ToString("HH:mm dd/MM/yyyy", Inv);
    internal static string Date(DateTimeOffset at) => at.ToOffset(Vn).ToString("dd/MM/yyyy", Inv);
    internal static string Span(TimeSpan t) { t = t.Duration(); return t.TotalDays >= 1 ? $"{(int)t.TotalDays} ngày" : t.TotalHours >= 1 ? $"{(int)t.TotalHours} giờ" : $"{Math.Max(1, (int)t.TotalMinutes)} phút"; }
    internal static DateTimeOffset Vietnam(DateTime typed) => new(DateTime.SpecifyKind(typed, DateTimeKind.Unspecified), Vn);

    private static long? Long(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, Inv, out var v) ? v : null;
    private static bool Bool(JsonElement row, string key) => row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;

    internal static Promo Parse(JsonElement row)
    {
        var versions = new List<Version>(); var kind = Ui.Text(row, "kind") is { Length: > 0 } k ? k : PromotionKinds.Voucher;
        if (row.TryGetProperty("versions", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var v in list.EnumerateArray())
            {
                var targets = new List<Target>();
                if (v.TryGetProperty("targets", out var ts) && ts.ValueKind == JsonValueKind.Array)
                    foreach (var t in ts.EnumerateArray()) targets.Add(new(Ui.Text(t, "kind"), Ui.Text(t, "id"), Ui.Text(t, "name"), Bool(t, "excluded")));
                versions.Add(new(Kit.Int(v, "version_no"), Ui.Text(v, "discount_type"), Long(v, "value") ?? 0, Long(v, "max_discount_vnd"), Long(v, "min_purchase_vnd") ?? 0,
                    Kit.When(v, "starts_at") ?? DateTimeOffset.MinValue, Kit.When(v, "ends_at") ?? DateTimeOffset.MinValue, Bool(v, "all_products"), targets,
                    Kit.Int(v, "used_count"), Kit.When(v, "created_at"), Ui.Text(v, "created_by"), Ui.Text(v, "reason"))
                {
                    Kind = kind,
                    Higher = v.TryGetProperty("tiers", out var tiers) && tiers.ValueKind == JsonValueKind.Array ? tiers.EnumerateArray().Select(t => new Step(Long(t, "min_purchase_vnd") ?? 0, Long(t, "value") ?? 0, Long(t, "max_discount_vnd"))).ToList() : []
                });
            }
        var max = Long(row, "max_uses"); var per = Long(row, "max_uses_per_customer");
        return new(Ui.Text(row, "id"), Ui.Text(row, "code_normalized"), Ui.Text(row, "name").Trim(), Bool(row, "active"), max is > 0 ? (int)max : null, per is > 0 ? (int)per : null,
            Kit.Int(row, "used_count"), Kit.Int(row, "held_count"), Math.Max(Kit.Int(row, "version_count"), versions.Count), versions.OrderByDescending(x => x.No).ToList()) { Kind = kind, NewOnly = Bool(row, "new_customers_only") };
    }

    // ── What the checkout decides (CommerceService.Plan), said in words ──

    internal static State StateOf(Promo p, DateTimeOffset now)
    {
        if (p.Current is not { } v) return State.Empty;
        if (!p.Active) return State.Off;
        if (now >= v.Ends) return State.Expired;
        if (now < v.Starts) return State.Upcoming;
        if (p.MaxUses is { } max && p.Used + p.Held >= max) return State.Exhausted;
        return State.Usable;
    }
    internal static string Label(State s) => s switch { State.Usable => "Dùng được", State.Upcoming => "Sắp áp dụng", State.Exhausted => "Hết lượt", State.Expired => "Hết hạn", State.Off => "Đang tắt", _ => "Chưa có nội dung" };
    internal static Tone ToneOf(State s) => s switch { State.Usable => Tone.Good, State.Upcoming => Tone.Info, State.Exhausted => Tone.Warn, State.Off => Tone.Bad, _ => Tone.Neutral };
    internal static Color StubColor(State s) => s switch { State.Usable => Ui.Soft, State.Upcoming => Kit.Back(Tone.Info), State.Exhausted => Kit.Back(Tone.Warn), _ => ColorTranslator.FromHtml("#F1F1F3") };

    private static string Amount(string type, long value) => type == "percentage" ? value.ToString(Inv) + "%" : Money(value);
    /// <summary>The most it takes off: the highest step of an order promotion, else its one value.</summary>
    internal static string Amount(Version v) => Amount(v.Type, v.Top.Value);
    internal static string Lead(Version v) => v.Higher.Count > 0 ? "Giảm đến" : "Giảm";
    internal static string Headline(Version v) => Lead(v) + " " + Amount(v) + (v.Kind == PromotionKinds.Product ? " mỗi sản phẩm" : "");
    internal static string CapText(Version v) => v.Type != "percentage" ? "" : v.Top.Cap is { } cap ? "tối đa " + Money(cap) : "không giới hạn số tiền giảm";
    internal static string MinText(Version v) => v.Kind == PromotionKinds.Order ? "tiền hàng từ " + Money(v.MinPurchase) : v.Kind == PromotionKinds.Product ? "tự giảm trên giá bán"
        : v.MinPurchase > 0 ? "hàng trong phạm vi từ " + Money(v.MinPurchase) : "không cần giá trị tối thiểu";
    internal static string StepText(Version v, Step s) => $"từ {Money(s.Min)} giảm {Amount(v.Type, s.Value)}" + (v.Type == "percentage" && s.Cap is { } cap ? $", tối đa {Money(cap)}" : "");
    internal static string StepsText(Version v) => string.Join("; ", v.Steps.Select(s => StepText(v, s)));
    internal static string Sentence(string text) => text.Length == 0 ? text : char.ToUpper(text[0]) + text[1..];
    // A product name keeps its own spelling (iPhone); only the words this page adds take a capital.
    private static string One(Target t, bool first) => t.Kind == "category" ? (first ? "Dòng " : "dòng ") + t.Name : t.Kind == "variant" ? (first ? "Phiên bản " : "phiên bản ") + t.Name : t.Name;
    private static string Items(IReadOnlyList<Target> list, bool first) => list.Count == 1 ? One(list[0], first) : $"{list.Count} mục: " + string.Join(", ", list.Take(2).Select(t => One(t, false))) + (list.Count > 2 ? ", …" : "");
    internal static IReadOnlyList<Target> Applied(Version v) => v.Targets.Where(t => !t.Excluded).ToList();
    internal static IReadOnlyList<Target> LeftOut(Version v) => v.Targets.Where(t => t.Excluded).ToList();
    /// <summary>The goods the discount applies to, without what it leaves out.</summary>
    internal static string ScopeIn(Version v) => v.Kind == PromotionKinds.Order ? (v.Higher.Count > 0 ? $"{v.Steps.Count} mức, hóa đơn từ {Money(v.MinPurchase)}" : $"Hóa đơn từ {Money(v.MinPurchase)}") : v.AllProducts ? "Mọi sản phẩm" : Applied(v) is { Count: > 0 } a ? Items(a, true) : "Chưa chọn hàng";
    /// <summary>The goods left out, or "" when none.</summary>
    internal static string ScopeOut(Version v) => LeftOut(v) is { Count: > 0 } o ? Items(o, true) : "";
    internal static string Scope(Version v) => ScopeOut(v) is { Length: > 0 } o ? ScopeIn(v) + ", trừ " + (LeftOut(v).Count == 1 ? One(LeftOut(v)[0], false) : o) : ScopeIn(v);
    internal static string ScopeKey(Version v) => (v.AllProducts ? "all" : "") + "|" + string.Join("|", v.Targets.Where(t => !v.AllProducts || t.Excluded).Select(t => (t.Excluded ? "-" : "+") + t.Kind + ":" + t.Id).OrderBy(x => x, StringComparer.Ordinal));

    internal static string WindowText(Version v, DateTimeOffset now) =>
        now < v.Starts ? $"Bắt đầu {When(v.Starts)}, sau {Span(v.Starts - now)} nữa"
        : now >= v.Ends ? $"Đã hết hạn lúc {When(v.Ends)}, {Span(now - v.Ends)} trước"
        : $"Còn {Span(v.Ends - now)}, hết lúc {When(v.Ends)}";
    internal static int Remaining(Promo p) => p.MaxUses is { } max ? Math.Max(0, max - p.Used - p.Held) : int.MaxValue;
    internal static string UsesText(Promo p) => p.MaxUses is { } max
        ? $"Còn {Kit.N(Remaining(p))} trên {Kit.N(max)} lượt: đã dùng {Kit.N(p.Used)}, đang giữ cho đơn chưa xong {Kit.N(p.Held)}"
        : $"Không giới hạn lượt. Đã dùng {Kit.N(p.Used)}" + (p.Held > 0 ? $", đang giữ {Kit.N(p.Held)}" : "");

    internal static List<Gate> Gates(Promo p, DateTimeOffset now)
    {
        var list = new List<Gate> { p.Automatic ? new("Chương trình đang bật", p.Active, p.Active ? "Chương trình chưa bị tắt." : "Chương trình đang tắt nên không giảm.") : new("Mã đang bật", p.Active, p.Active ? "Mã chưa bị tắt." : "Mã đang tắt. Khách nhập sẽ bị báo mã không hiệu lực.") };
        if (p.Current is not { } v) return list;
        list.Add(new("Trong thời hạn", now >= v.Starts && now < v.Ends, WindowText(v, now), "window"));
        var room = p.MaxUses is null || p.Used + p.Held < p.MaxUses;
        var uses = UsesText(p) + "." + (p.Kind == PromotionKinds.Product ? " Mỗi đơn có hàng được giảm tính một lượt." : p.PerCustomer is { } per ? $" Mỗi khách dùng tối đa {Kit.N(per)} lượt." : " Mỗi khách không giới hạn lượt.");
        if (!room && p.Held > 0) uses += " Nếu đơn đang giữ lượt bị hủy, lượt được trả lại.";
        list.Add(new("Còn lượt", room, uses, "uses"));
        if (p.NewOnly) list.Add(new("Khách mua lần đầu", null, "Chỉ khách chưa có đơn nào dùng được. Đơn đã hủy hoặc hết hạn không tính."));
        list.Add(p.Kind switch
        {
            PromotionKinds.Order => new("Hóa đơn đạt mức", null, $"{Sentence(StepsText(v))}. Tính trên tiền hàng sau khuyến mãi sản phẩm, không gồm Care và phí giao."),
            PromotionKinds.Product => new("Giỏ có hàng được giảm", null, $"{Scope(v)}. Mỗi sản phẩm giảm {Amount(v)}{(CapText(v).Length > 0 ? ", " + CapText(v) : "")}. Một món thuộc nhiều chương trình thì lấy chương trình giảm nhiều nhất."),
            _ => new("Giỏ đủ điều kiện", null, $"{Scope(v)}, {MinText(v)}. Mức giảm tính trên hàng thuộc phạm vi.")
        });
        return list;
    }
    internal static string Verdict(Promo p, DateTimeOffset now) => p.Automatic ? StateOf(p, now) switch
    {
        State.Usable => p.Kind == PromotionKinds.Order ? "Đang chạy: giỏ đạt mức là tự giảm, khách không cần nhập gì." : "Đang chạy: web hiện giá đã giảm, khách không cần nhập gì.",
        State.Off => "Không giảm: chương trình đang tắt.",
        State.Expired => $"Đã kết thúc từ {When(p.Current!.Ends)}.",
        State.Upcoming => $"Chưa chạy: bắt đầu từ {When(p.Current!.Starts)}.",
        State.Exhausted => "Đã ngừng giảm: hết lượt" + (p.Held > 0 ? $", trong đó {Kit.N(p.Held)} lượt đang giữ cho đơn chưa xong." : "."),
        _ => "Chương trình chưa có nội dung giảm giá."
    } : StateOf(p, now) switch
    {
        State.Usable => "Dùng được ngay nếu giỏ có hàng thuộc phạm vi.",
        State.Off => "Chưa dùng được: mã đang tắt.",
        State.Expired => $"Chưa dùng được: hết hạn từ {When(p.Current!.Ends)}.",
        State.Upcoming => $"Chưa dùng được: bắt đầu từ {When(p.Current!.Starts)}.",
        State.Exhausted => "Chưa dùng được: đã hết lượt" + (p.Held > 0 ? $", trong đó {Kit.N(p.Held)} lượt đang giữ cho đơn chưa xong." : "."),
        _ => "Mã chưa có nội dung giảm giá."
    };

    /// <summary>The checkout rule on an amount of goods within scope: minimum, fixed or percentage, cap, never above the goods.</summary>
    internal static (long Discount, string? Problem) Discount(Version v, long eligible)
    {
        if (eligible <= 0) return (0, "Chưa có hàng thuộc phạm vi.");
        if (v.Kind == PromotionKinds.Order)
            return v.Steps.LastOrDefault(s => s.Min <= eligible) is { } step ? (Off(v.Type, step, eligible), null) : (0, $"Chưa đạt mức {Money(v.MinPurchase)}, còn thiếu {Money(v.MinPurchase - eligible)}.");
        if (eligible < v.MinPurchase) return (0, $"Chưa đạt {Money(v.MinPurchase)} hàng trong phạm vi, còn thiếu {Money(v.MinPurchase - eligible)}.");
        return (Off(v.Type, v.Steps[0], eligible), null);
    }
    private static long Off(string type, Step step, long amount)
    {
        var d = type == "fixed" ? step.Value : (long)((BigInteger)amount * step.Value / 100);
        if (step.Cap is { } cap) d = Math.Min(d, cap);
        return Math.Min(d, amount);
    }

    internal static List<string> Summary(Version v) => v.Kind == PromotionKinds.Order ? [.. v.Steps.Select(s => "Hóa đơn " + StepText(v, s)), $"Từ {When(v.Starts)} đến {When(v.Ends)}"] : [Headline(v) + (CapText(v).Length > 0 ? ", " + CapText(v) : ""), "Áp cho: " + Scope(v), $"Từ {When(v.Starts)} đến {When(v.Ends)}", char.ToUpper(MinText(v)[0]) + MinText(v)[1..]];
    internal static List<string> Diff(Version older, Version newer)
    {
        var lines = new List<string>();
        if (newer.Kind == PromotionKinds.Order) { if (StepsText(older) != StepsText(newer)) lines.Add($"Mức hóa đơn: {StepsText(older)} → {StepsText(newer)}"); }
        else if (older.Type != newer.Type || older.Value != newer.Value) lines.Add($"Mức giảm: {Amount(older)} → {Amount(newer)}");
        if (newer.Kind != PromotionKinds.Order && (older.Type == "percentage" || newer.Type == "percentage") && (older.Cap != newer.Cap || older.Type != newer.Type))
        { string Cap(Version v) => v.Type != "percentage" ? "không áp dụng" : v.Cap is { } c ? Money(c) : "không trần"; if (Cap(older) != Cap(newer)) lines.Add($"Trần giảm: {Cap(older)} → {Cap(newer)}"); }
        if (newer.Kind == PromotionKinds.Voucher && older.MinPurchase != newer.MinPurchase) lines.Add($"Hàng tối thiểu: {Money(older.MinPurchase)} → {Money(newer.MinPurchase)}");
        if (Math.Abs((older.Starts - newer.Starts).TotalSeconds) >= 1) lines.Add($"Bắt đầu: {When(older.Starts)} → {When(newer.Starts)}");
        if (Math.Abs((older.Ends - newer.Ends).TotalSeconds) >= 1) lines.Add($"Kết thúc: {When(older.Ends)} → {When(newer.Ends)}");
        if (ScopeKey(older) != ScopeKey(newer)) lines.Add($"Phạm vi: {Scope(older)} → {Scope(newer)}");
        return lines;
    }

    // ── A new version: the same limits as create_promotion, plus a reason for the history ──

    internal static long? Digits(string typed)
    {
        var text = typed.Trim();
        if (text.Length == 0 || text.Any(c => !(char.IsAsciiDigit(c) || c is '.' or ',' or ' ' or '₫' or '%'))) return null;
        var raw = new string(text.Where(char.IsAsciiDigit).ToArray());
        return raw.Length is > 0 and <= 15 ? long.Parse(raw, Inv) : null;
    }
    internal static Dictionary<string, string> Problems(Entry e, bool isNew, IReadOnlyCollection<string> codes)
    {
        var p = new Dictionary<string, string>();
        if (isNew)
        {
            var code = Normalize(e.Code);
            if (code.Length is < 2 or > 40) p["code"] = "Mã dài từ 2 đến 40 ký tự.";
            else if (code.Any(char.IsWhiteSpace)) p["code"] = "Mã không chứa khoảng trắng.";
            else if (codes.Contains(code)) p["code"] = $"Mã {code} đã có. Chọn mã đó trong danh sách rồi bấm Lập bản mới.";
        }
        var name = e.Name.Trim();
        if (name.Length == 0) p["name"] = "Đặt tên chương trình, ví dụ: Tết giảm 8% iPhone.";
        else if (name.Length > 120) p["name"] = "Tên tối đa 120 ký tự.";
        var value = Digits(e.Value); var order = e.Kind == PromotionKinds.Order;
        if (order) { if (StepProblem(e) is { } step) p["tiers"] = step; }
        else if (value is null or <= 0) p["value"] = e.Type == "percentage" ? "Nhập phần trăm từ 1 đến 100." : "Nhập số tiền lớn hơn 0.";
        else if (e.Type == "percentage" && value > 100) p["value"] = "Tối đa 100%.";
        if (!order && e.Type == "percentage" && e.Cap.Trim().Length > 0 && Digits(e.Cap) is null or <= 0) p["cap"] = "Nhập số tiền lớn hơn 0, hoặc để trống nếu không giới hạn.";
        if (e.Kind == PromotionKinds.Voucher && e.Min.Trim().Length > 0 && Digits(e.Min) is null) p["min"] = "Nhập số tiền, hoặc để trống nếu không cần.";
        if (e.Ends <= e.Starts) p["ends"] = "Kết thúc phải sau lúc bắt đầu.";
        if (e.MaxUses.Trim().Length > 0 && Digits(e.MaxUses) is null or > 1_000_000) p["maxUses"] = "Nhập số lượt, 0 là không giới hạn.";
        if (e.Kind != PromotionKinds.Product && e.PerCustomer.Trim().Length > 0 && Digits(e.PerCustomer) is null or > 1_000_000) p["perCustomer"] = "Nhập số lượt, 0 là không giới hạn.";
        if (Picks(e) && !e.Targets.Any(t => !t.Excluded)) p["scope"] = "Thêm ít nhất một dòng, mẫu hoặc phiên bản được giảm.";
        var reason = e.Reason.Trim().Length;
        if (reason == 0) p["reason"] = "Cần lý do để lưu."; else if (reason < 5) p["reason"] = "Lý do cần ít nhất 5 ký tự."; else if (reason > 2000) p["reason"] = "Lý do tối đa 2.000 ký tự.";
        return p;
    }
    /// <summary>Whether the promotion is limited to picked goods: always by product, never by order size.</summary>
    internal static bool Picks(Entry e) => e.Kind == PromotionKinds.Product || e.Kind == PromotionKinds.Voucher && e.Scope == "pick";
    private static IEnumerable<Target> Goods(Entry e) => e.Kind == PromotionKinds.Order ? [] : e.Targets.Where(t => Picks(e) || t.Excluded);
    /// <summary>The first thing wrong with the steps, or null. Each step needs a bigger bill and takes off more than the one before.</summary>
    private static string? StepProblem(Entry e)
    {
        long lastMin = 0, lastValue = 0; var n = 0;
        foreach (var step in e.Steps)
        {
            var at = $"Mức {++n}: "; long min = Digits(step.Min) ?? 0, value = Digits(step.Value) ?? 0;
            if (min <= 0) return at + "nhập tiền hóa đơn lớn hơn 0.";
            if (value <= 0 || e.Type == "percentage" && value > 100) return at + (e.Type == "percentage" ? "nhập phần trăm từ 1 đến 100." : "nhập số tiền giảm lớn hơn 0.");
            if (e.Type == "percentage" && step.Cap.Trim().Length > 0 && Digits(step.Cap) is null or <= 0) return at + "mức tối đa phải lớn hơn 0, hoặc để trống.";
            if (e.Type == "fixed" && value > min) return at + "số tiền giảm lớn hơn tiền hóa đơn.";
            if (min <= lastMin) return at + $"tiền hóa đơn phải cao hơn mức {n - 1}.";
            if (value <= lastValue) return at + $"phải giảm nhiều hơn mức {n - 1}.";
            lastMin = min; lastValue = value;
        }
        return null;
    }
    private static Step? Parsed(TierEditor.Row row, string type)
    {
        long min = Digits(row.Min) ?? 0, value = Digits(row.Value) ?? 0;
        return min <= 0 || value <= 0 || type == "percentage" && value > 100 ? null : new(min, value, type == "percentage" && Digits(row.Cap) is > 0 and var cap ? cap : null);
    }
    /// <summary>The version the typed values would make; a value not yet valid keeps the one it replaces.</summary>
    internal static Version Preview(Entry e, Version? from, int number)
    {
        var value = Digits(e.Value) is { } v && v > 0 && (e.Type != "percentage" || v <= 100) ? v : from is not null && from.Type == e.Type ? from.Value : 0;
        long? cap = e.Type != "percentage" ? null : e.Cap.Trim().Length == 0 ? null : Digits(e.Cap) is > 0 and var c ? c : from?.Cap;
        var min = e.Min.Trim().Length == 0 ? 0 : Digits(e.Min) ?? from?.MinPurchase ?? 0;
        IReadOnlyList<Step> higher = [];
        if (e.Kind == PromotionKinds.Order)
        {
            var steps = e.Steps.Select(x => Parsed(x, e.Type)).OfType<Step>().ToList();
            if (steps.Count > 0) { (min, value, cap) = steps[0]; higher = steps.Skip(1).ToList(); }
        }
        return new(number, e.Type, value, cap, min, Vietnam(e.Starts), Vietnam(e.Ends), !Picks(e), Goods(e).ToList(), 0, null, "", e.Reason.Trim()) { Kind = e.Kind, Higher = higher };
    }
    internal static Dictionary<string, object?> Payload(Entry e, Version? from)
    {
        var max = Digits(e.MaxUses); var per = e.Kind == PromotionKinds.Product ? null : Digits(e.PerCustomer);
        string? Cap(string typed) => e.Type == "percentage" && Digits(typed) is > 0 and var cap ? cap.ToString(Inv) : null;
        return new()
        {
            ["kind"] = e.Kind, ["code"] = Normalize(e.Code), ["name"] = e.Name.Trim(), ["discountType"] = e.Type, ["value"] = Digits(e.Value)!.Value.ToString(Inv),
            ["maxDiscountVnd"] = Cap(e.Cap),
            ["minPurchaseVnd"] = (e.Kind == PromotionKinds.Product ? 0 : Digits(e.Min) ?? 0).ToString(Inv),
            ["tiers"] = e.Kind != PromotionKinds.Order ? Array.Empty<object?>()
                : e.Higher.Select(t => (object?)new Dictionary<string, object?> { ["minPurchaseVnd"] = Digits(t.Min)!.Value.ToString(Inv), ["value"] = Digits(t.Value)!.Value.ToString(Inv), ["maxDiscountVnd"] = Cap(t.Cap) }).ToArray(),
            ["newCustomersOnly"] = e.Kind == PromotionKinds.Voucher && e.NewOnly,
            ["startsAt"] = Vietnam(e.Starts).ToString("o", Inv), ["endsAt"] = Vietnam(e.Ends).ToString("o", Inv),
            ["maxUses"] = max is > 0 ? (int)max : null, ["maxUsesPerCustomer"] = per is > 0 ? (int)per : null,
            ["allProducts"] = !Picks(e),
            ["targets"] = Goods(e).Select(t => (object?)new Dictionary<string, object?> { [t.Kind + "Id"] = t.Id, ["excluded"] = t.Excluded }).ToArray(),
            ["active"] = true, ["reason"] = e.Reason.Trim()
        };
    }
    /// <summary>What saving would do at once, beyond the values themselves.</summary>
    internal static List<string> Warnings(Entry e, Promo? of, DateTimeOffset now)
    {
        var list = new List<string>();
        var starts = Vietnam(e.Starts); var ends = Vietnam(e.Ends);
        if (of is not null && !of.Active) list.Add(of.Automatic ? "Chương trình đang tắt. Lưu bản mới sẽ bật lại." : "Mã đang tắt. Lưu bản mới sẽ bật lại mã.");
        if (ends > starts && ends <= now) list.Add(PromotionKinds.Automatic(e.Kind) ? "Kết thúc đã qua: chương trình dừng ngay khi lưu." : "Kết thúc đã qua: mã hết hạn ngay khi lưu.");
        else if (starts > now)
            list.Add(of is not null && StateOf(of, now) == State.Usable
                ? $"Bản mới thay bản {of.Current!.No} ngay khi lưu. Từ lúc lưu tới {When(starts)}, " + (of.Automatic ? "chương trình không giảm giá." : "khách không dùng được mã này.")
                : PromotionKinds.Automatic(e.Kind) ? $"Chương trình chỉ chạy từ {When(starts)}." : $"Mã chỉ dùng được từ {When(starts)}.");
        if (of is not null && Digits(e.MaxUses) is > 0 and var max && max <= of.Used + of.Held)
            list.Add($"Lượt cả mã {Kit.N(max)} không lớn hơn {Kit.N(of.Used + of.Held)} lượt đã dùng hoặc đang giữ: mã hết lượt ngay khi lưu.");
        return list;
    }
    internal static List<string> LimitChanges(Entry e, Promo of)
    {
        static string L(long? n) => n is > 0 ? Kit.N(n.Value) : "không giới hạn";
        var list = new List<string>();
        long? max = Digits(e.MaxUses) is > 0 and var m ? m : null, per = Digits(e.PerCustomer) is > 0 and var c ? c : null;
        if (e.Name.Trim() is { Length: > 0 } name && name != of.Name) list.Add(of.Name.Length > 0 ? $"Tên: {of.Name} → {name}" : $"Đặt tên: {name}");
        if ((max ?? 0) != (of.MaxUses ?? 0) && (e.MaxUses.Trim().Length == 0 || Digits(e.MaxUses) is not null)) list.Add($"Lượt cả mã: {L(of.MaxUses)} → {L(max)}");
        if ((per ?? 0) != (of.PerCustomer ?? 0) && (e.PerCustomer.Trim().Length == 0 || Digits(e.PerCustomer) is not null)) list.Add($"Lượt mỗi khách: {L(of.PerCustomer)} → {L(per)}");
        if (e.Kind == PromotionKinds.Voucher && e.NewOnly != of.NewOnly) list.Add($"Đối tượng: {Audience(of.NewOnly)} → {Audience(e.NewOnly)}");
        return list;
    }

    internal static string Audience(bool newOnly) => newOnly ? "khách mua lần đầu" : "mọi khách";

    // ── The page ──

    private static readonly (string Key, string Text, string Spoken)[] Tabs = [("usable", "Dùng được", "Đang dùng được"), ("upcoming", "Sắp tới", "Sắp áp dụng"), ("exhausted", "Hết lượt", "Hết lượt"), ("expired", "Hết hạn", "Hết hạn"), ("off", "Đang tắt", "Đang tắt"), ("all", "Tất cả", "Tất cả mã")];
    internal static bool InTab(string tab, State s) => tab switch { "usable" => s == State.Usable, "upcoming" => s == State.Upcoming, "exhausted" => s == State.Exhausted, "expired" => s == State.Expired, "off" => s == State.Off, _ => true };

    private readonly Actor actor;
    private readonly List<Promo> promos = [];
    private readonly SegmentTabs kinds = new() { Name = "promotionKinds", AccessibleName = "Loại khuyến mãi" };
    private readonly ComboBox kindCombo = Ui.Combo(new Choice(PromotionKinds.Order, "Theo mức hóa đơn"), new Choice(PromotionKinds.Voucher, "Theo voucher"), new Choice(PromotionKinds.Product, "Theo sản phẩm")),
        audienceCombo = Ui.Combo(new Choice("all", "Mọi khách"), new Choice("new", "Chỉ khách mua lần đầu"));
    private readonly TierEditor tierEditor = new();
    private readonly HashSet<string> shownFields = [];
    private string suggested = "", kindFilter = "all";
    private readonly SegmentTabs tabs = new() { Name = "promotionTabs", AccessibleName = "Lọc mã theo trạng thái" };
    private readonly SearchField search = new("promotionSearch", "Tra mã khách đưa, tên chương trình hoặc tên sản phẩm");
    private readonly Label listNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly ScrollArea listScroll = new(Ui.Paper);
    private readonly CouponList list = new() { Name = "promotionList" };
    private readonly Notice banner = new("promotionBanner");
    private readonly Card detailCard = new() { Name = "promotionDetail", BodyInset = 0 };
    private readonly ScrollArea detailScroll = new();
    private readonly EmptyPanel empty = new("promotionEmpty");
    private readonly Button createButton, backButton, copyButton, versionButton;
    private readonly Label codeLabel = Kit.Text("", BigCode), nameLabel = Kit.Text("", Kit.Section), metaLine = Kit.Text("", Kit.Small, Ui.Muted), gatesCaption = Kit.Text("Khi khách nhập mã", Kit.Section),
        calcCaption = Kit.Text("Thử tính cho giỏ của khách", Kit.Section), calcResult = Kit.Text("", Kit.Strong), historyCaption = Kit.Text("Lịch sử bản", Kit.Section),
        changes = Kit.Text("", Kit.Small, Ui.Primary), warnings = Kit.Text("", Kit.Small, Ui.Warning), gate = Kit.Text("", Kit.Small, Ui.Muted), detailEmpty = Kit.Text("", Kit.Body, Ui.Muted);
    private readonly Tag stateTag = new("promotionState");
    private readonly Notice verdict = new("promotionVerdict"), editNotice = new("promotionEditNotice");
    private readonly VoucherFace face = new() { Name = "promotionFace" };
    private readonly GateList gates = new() { Name = "promotionGates" };
    private readonly VersionHistory history = new() { Name = "promotionHistory" };
    private readonly TextBox calcBox = new() { Name = "promotionTrial", TextAlign = HorizontalAlignment.Right, AccessibleName = "Tiền hàng thuộc phạm vi trong giỏ (đồng)", PlaceholderText = "Tiền hàng thuộc phạm vi, ví dụ 25.000.000" };
    private readonly Control calcSurface;
    private readonly Button cancelButton, saveButton;
    private readonly TextBox codeBox = new() { Name = "code", CharacterCasing = CharacterCasing.Upper, AccessibleName = "Mã ưu đãi" },
        nameBox = new() { Name = "name", MaxLength = 120, AccessibleName = "Tên chương trình", PlaceholderText = "Ví dụ: Tết giảm 8% cho iPhone" },
        valueBox = new() { Name = "value", TextAlign = HorizontalAlignment.Right }, capBox = new() { Name = "cap", TextAlign = HorizontalAlignment.Right, AccessibleName = "Trần giảm (đồng)" },
        minBox = new() { Name = "min", TextAlign = HorizontalAlignment.Right, AccessibleName = "Hàng tối thiểu (đồng)" }, maxBox = new() { Name = "maxUses", TextAlign = HorizontalAlignment.Right, AccessibleName = "Lượt cả mã" },
        perBox = new() { Name = "perCustomer", TextAlign = HorizontalAlignment.Right, AccessibleName = "Lượt mỗi khách" }, reasonBox = new() { Name = "reason", Multiline = true, AccessibleName = "Lý do lập bản", PlaceholderText = "Ví dụ: kéo dài chương trình cuối năm theo kế hoạch bán hàng" };
    private readonly ComboBox typeCombo = Ui.Combo(new Choice("fixed", "Giảm số tiền"), new Choice("percentage", "Giảm theo phần trăm")), scopeCombo = Ui.Combo();
    private readonly TargetPicker includePicker = new("promotionInclude", "Được giảm", false), excludePicker = new("promotionExclude", "Trừ ra · không giảm", true);
    private readonly BzDateTimePicker startPicker = new() { Name = "starts", Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm dd/MM/yyyy", AccessibleName = "Bắt đầu" }, endPicker = new() { Name = "ends", Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm dd/MM/yyyy", AccessibleName = "Kết thúc" };
    private readonly Dictionary<string, (Label Caption, Control Surface, Label Hint, Control Input)> fields = [];
    private JsonElement? lookups;
    private string tab = "usable", selectedId = "";
    private Draft? draft;
    private bool saving, outdated, narrow, showDetail, filling, tabsBelow;

    internal IReadOnlyList<Promo> Promotions => promos;
    internal CouponList List => list;
    internal Promo? Selected => promos.FirstOrDefault(p => p.Id == selectedId);
    internal Draft? Editing => draft;
    internal bool Outdated => outdated;
    internal bool NarrowMode => narrow;
    internal bool TabsBelow => tabsBelow;
    internal bool DetailShown => detailCard.Visible;
    internal string Tab => tab;
    internal IReadOnlyList<Gate> GateRows => gates.Rows;
    internal string VerdictText => verdict.Visible ? verdict.Text : "";
    internal string TrialText => calcResult.Text;
    internal string ChangesText => changes.Text;
    internal string WarningsText => warnings.Text;
    internal string GateText => gate.Text;
    internal string NoticeText => editNotice.Visible ? editNotice.Text : "";
    internal string Meta => metaLine.Text;
    internal string NameText => nameLabel.Text;
    internal TargetPicker IncludePicker => includePicker;
    internal TargetPicker ExcludePicker => excludePicker;
    internal VoucherFace Face => face;
    internal VersionHistory History => history;
    internal TextBox TrialBox => calcBox;
    internal Button VersionButton => versionButton;
    internal Button CreateButton => createButton;
    internal Button SaveButton => saveButton;
    internal Button CancelButton => cancelButton;
    internal Button BackButton => backButton;
    internal SearchField Search => search;
    internal SegmentTabs TabStrip => tabs;
    internal SegmentTabs KindStrip => kinds;
    internal TierEditor Tiers => tierEditor;
    internal Control Field(string key) => fields[key].Input;
    internal string Hint(string key) => fields[key].Hint.Text;
    internal bool FieldShown(string key) => shownFields.Contains(key) && fields[key].Surface.Visible;

    internal PromotionsView(ApiClient api, Actor actor) : base(api, "Khuyến mãi")
    {
        this.actor = actor;
        var owner = actor.Role == "owner";
        Subtitle = owner ? "Ba loại khuyến mãi: theo mức hóa đơn, theo voucher và theo sản phẩm. Đổi mức giảm hay thời hạn bằng một bản mới."
            : "Tra khuyến mãi đang chạy: giảm bao nhiêu, cho hàng nào, đến khi nào.";
        foreach (var k in PromotionKinds.Filter) { var s = kinds.Add(k.Key, k.Text); s.Spoken = k.Spoken; }
        kinds.Changed += key => { if (filling) return; kindFilter = key; ShowTabs(); FillList(); };
        foreach (var t in Tabs) { var s = tabs.Add(t.Key, t.Text); s.Spoken = t.Spoken; }
        tabs.Select("usable", false);
        tabs.Changed += key => { if (filling) return; tab = key; if (search.Box.TextLength > 0) { filling = true; search.Box.Clear(); filling = false; } FillList(); };
        AddAction(tabs);
        createButton = AddAction(Ui.Button("Tạo khuyến mãi", (_, _) => _ = OpenAsync(null))); createButton.Name = "promotionCreate"; createButton.Visible = owner;
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));

        search.Box.TextChanged += (_, _) => { if (!filling) FillList(); };
        search.Submitted += () => { if (list.Selected is { } p) Opened(p); };
        list.SelectionChanged += p => { selectedId = p?.Id ?? selectedId; if (p is not null && draft is null) ShowDetail(); };
        list.Opened += Opened;
        list.RevealNeeded += r => listScroll.RevealArea(r);
        listScroll.Body.BackColor = Ui.Paper; listScroll.Body.Controls.Add(list); listScroll.Body.Controls.Add(listNote);
        listNote.AutoEllipsis = false; listNote.TextAlign = ContentAlignment.TopLeft;

        backButton = Ui.Button("← Danh sách mã", (_, _) => BackToList()); backButton.Name = "promotionBack";
        copyButton = Ui.Button("Chép mã", (_, _) => CopyCode()); copyButton.Name = "promotionCopy";
        versionButton = Ui.Button("Lập bản mới", (_, _) => { if (Selected is { } p) _ = OpenAsync(p); }); versionButton.Name = "promotionNewVersion"; versionButton.Visible = owner;
        cancelButton = Ui.Button("Hủy", (_, _) => Cancel()); cancelButton.Name = "promotionCancel";
        saveButton = Ui.Button("Lưu bản mới", async (_, _) => await SaveAsync(), true); saveButton.Name = "promotionSave";
        calcSurface = Ui.FrameInput(calcBox); calcSurface.Dock = DockStyle.None;
        calcBox.TextChanged += (_, _) => UpdateTrial();
        calcResult.AutoEllipsis = false; changes.AutoEllipsis = false; warnings.AutoEllipsis = false; metaLine.AutoEllipsis = true; detailEmpty.TextAlign = ContentAlignment.MiddleCenter;
        gate.TextAlign = ContentAlignment.MiddleRight;

        void Add(string key, string caption, Control input)
        {
            var surface = Ui.FrameInput(input); surface.Dock = DockStyle.None;
            var label = Kit.Text(caption, Kit.Small, Ui.Muted); var hint = Kit.Text("", Kit.Small, Ui.Muted); hint.AutoEllipsis = false;
            if (input.AccessibleName is null or "") input.AccessibleName = caption;
            fields[key] = (label, surface, hint, input);
            detailScroll.Body.Controls.AddRange([label, surface, hint]);
            input.Enter += (_, _) => detailScroll.Reveal(surface);
            switch (input)
            {
                case TextBox box: box.TextChanged += (_, _) => Typed(); break;
                case ComboBox combo: combo.SelectedIndexChanged += (_, _) => Typed(); break;
                case DateTimePicker picker: picker.ValueChanged += (_, _) => Typed(); break;
            }
        }
        Add("kind", "Loại khuyến mãi", kindCombo);
        Add("code", "Mã ưu đãi", codeBox);
        Add("name", "Tên chương trình", nameBox);
        Add("type", "Cách giảm", typeCombo);
        Add("value", "Mức giảm", valueBox);
        Add("cap", "Trần giảm · ₫", capBox);
        Add("min", "Hàng tối thiểu · ₫", minBox);
        Add("starts", "Bắt đầu", startPicker);
        Add("ends", "Kết thúc", endPicker);
        Add("maxUses", "Lượt cả mã", maxBox);
        Add("perCustomer", "Lượt mỗi khách", perBox);
        Add("audience", "Đối tượng", audienceCombo);
        Add("scope", "Áp cho", scopeCombo);
        Add("reason", "Lý do lập bản", reasonBox);
        kindCombo.SelectedIndexChanged += (_, _) => { if (!filling && draft is { Of: null }) KindChosen(); };
        tierEditor.Changed += Typed; tierEditor.Entered += c => detailScroll.Reveal(c);
        detailScroll.Body.Controls.Add(tierEditor);
        includePicker.TakenElsewhere = (kind, id) => excludePicker.Items.Any(t => t.Kind == kind && t.Id == id);
        excludePicker.TakenElsewhere = (kind, id) => includePicker.Items.Any(t => t.Kind == kind && t.Id == id);
        foreach (var picker in new[] { includePicker, excludePicker })
        {
            picker.Changed += () => { includePicker.Refresh(); excludePicker.Refresh(); Typed(); };
            picker.Enter += (_, _) => detailScroll.Reveal(picker);
            detailScroll.Body.Controls.Add(picker);
        }
        foreach (var c in new Control[] { cancelButton, saveButton }) c.Enter += (_, _) => detailScroll.Reveal(c);

        detailScroll.Body.Controls.AddRange([backButton, codeLabel, nameLabel, stateTag, copyButton, versionButton, metaLine, face, verdict, gatesCaption, gates, calcCaption, calcSurface, calcResult,
            changes, warnings, editNotice, gate, cancelButton, saveButton, historyCaption, history, detailEmpty]);
        detailCard.SetBody(detailScroll);
        Controls.Add(banner); Controls.Add(kinds); Controls.Add(search); Controls.Add(listScroll); Controls.Add(detailCard); Controls.Add(empty);
        SetEditing(false);
    }

    public override Task RefreshAsync() => LoadLatestAsync(t => Kit.AllRows(Api, "promotions", "", 10, t), Apply);

    private void Apply(List<JsonElement> rows)
    {
        promos.Clear();
        foreach (var row in rows) { var p = Parse(row); if (p.Code.Length > 0) promos.Add(p); }
        // A server before D72 returns the code row only: no amount, dates or versions.
        outdated = rows.Count > 0 && rows.All(r => !r.TryGetProperty("versions", out _) || !r.TryGetProperty("kind", out _));
        createButton.Enabled = !outdated;
        banner.Show(outdated ? "API đang chạy bản cũ nên chưa trả đủ nội dung khuyến mãi (loại, mức giảm, thời hạn, lịch sử bản). Trang chưa cho tạo khuyến mãi hay lập bản. Chạy lại API từ mã nguồn hiện tại rồi bấm Làm mới." : "", Tone.Warn);
        empty.Visible = promos.Count == 0;
        if (empty.Visible)
            empty.Set("Chưa có khuyến mãi", actor.Role == "owner" ? "Tạo khuyến mãi đầu tiên: theo mức hóa đơn, theo voucher hoặc theo sản phẩm." : "Khi chủ cửa hàng tạo khuyến mãi, chương trình sẽ hiện ở đây.",
                actor.Role == "owner" ? "Tạo khuyến mãi" : "Làm mới", actor.Role == "owner" ? () => _ = OpenAsync(null) : () => _ = RefreshAsync());
        if (draft is { Of: { } of } d && !saving)
        {
            var latest = promos.FirstOrDefault(p => p.Id == of.Id);
            if (latest?.Current is { } now && d.Base is { } was && now.No > was.No)
            {
                d.Base = now;
                d.Note = $"{(now.By.Length > 0 ? now.By : "Phiên khác")} vừa lập bản {now.No}{(now.At is { } at ? " lúc " + When(at) : "")}. Bản của bạn sẽ là bản {now.No + 1} và thay bản đó. Thay đổi bên trên đã so lại với bản {now.No}.";
                d.NoteTone = Tone.Warn;
            }
        }
        ShowTabs();
        FillList();
        if (!saving) { Status.ForeColor = outdated ? Ui.Warning : Ui.Muted; Status.Text = outdated ? "API bản cũ: chưa có mức giảm và thời hạn (D72)." : promos.Count > 0 ? $"{Kit.N(promos.Count)} mã · cập nhật lúc {DateTimeOffset.Now:HH:mm}." : ""; }
        Rearrange();
    }

    private List<Promo> OfKind() => promos.Where(p => kindFilter == "all" || p.Kind == kindFilter).ToList();
    /// <summary>Keeps the state tab on one that has something for the kind being looked at.</summary>
    private void ShowTabs()
    {
        var now = DateTimeOffset.UtcNow; var mine = OfKind(); int Count(string key) => mine.Count(p => InTab(key, StateOf(p, now)));
        tabs.Show("off", Count("off") > 0);
        if (tab is "usable" or "off" && Count(tab) == 0 && (!HasLoaded || tab == "off" || mine.Count > 0)) { filling = true; tab = "all"; tabs.Select("all", false); filling = false; }
    }

    /// <summary>The tickets for the tab, or every code that matches the search, wherever its state.</summary>
    private void FillList()
    {
        var now = DateTimeOffset.UtcNow; var query = search.Box.Text.Trim(); var code = Normalize(query);
        List<Promo> shown; string note; var mine = OfKind();
        if (query.Length > 0)
        {
            bool Matches(Promo p) => p.Code.Contains(code, StringComparison.Ordinal) || p.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) || p.Current is { } v && Scope(v).Contains(query, StringComparison.CurrentCultureIgnoreCase);
            foreach (var k in PromotionKinds.Filter) kinds.SetCount(k.Key, promos.Count(p => (k.Key == "all" || p.Kind == k.Key) && Matches(p)));
            shown = mine.Where(Matches).OrderBy(p => p.Code == code ? 0 : p.Code.StartsWith(code, StringComparison.Ordinal) ? 1 : 2).ThenBy(p => (int)StateOf(p, now)).ThenBy(p => p.Code, StringComparer.Ordinal).ToList();
            foreach (var t in Tabs) tabs.SetCount(t.Key, shown.Count(p => InTab(t.Key, StateOf(p, now))));
            tabs.Clear();
            note = shown.Count == 0 ? $"Không có mã nào khớp “{query}”" + (kindFilter == "all" ? ". Hỏi lại khách mã in trên phiếu hoặc tin nhắn, mã có thể đã gõ sai." : $" trong loại {PromotionKinds.Name(kindFilter).ToLower(CultureInfo.GetCultureInfo("vi-VN"))}. Chọn Tất cả loại để tìm hết.") : "";
        }
        else
        {
            foreach (var t in Tabs) tabs.SetCount(t.Key, mine.Count(p => InTab(t.Key, StateOf(p, now))));
            foreach (var k in PromotionKinds.Filter) kinds.SetCount(k.Key, promos.Count(p => k.Key == "all" || p.Kind == k.Key));
            if (tabs.Selected != tab) { filling = true; tabs.Select(tab, false); filling = false; }
            var inTab = mine.Where(p => InTab(tab, StateOf(p, now)));
            shown = (tab switch
            {
                "usable" => inTab.OrderBy(p => p.Current!.Ends),
                "upcoming" => inTab.OrderBy(p => p.Current!.Starts),
                "expired" => inTab.OrderByDescending(p => p.Current!.Ends),
                _ => inTab.OrderBy(p => (int)StateOf(p, now)).ThenBy(p => p.Current?.Ends ?? DateTimeOffset.MaxValue)
            }).ThenBy(p => p.Code, StringComparer.Ordinal).ToList();
            note = shown.Count > 0 ? "" : tab switch
            {
                "usable" => "Không có khuyến mãi nào đang chạy.", "upcoming" => "Không có khuyến mãi nào sắp áp dụng.", "exhausted" => "Không có khuyến mãi nào hết lượt.", "expired" => "Không có khuyến mãi nào hết hạn.",
                _ when kindFilter != "all" => $"Chưa có khuyến mãi loại này. {PromotionKinds.Explain(kindFilter)}", _ => "Chưa có khuyến mãi nào."
            };
        }
        var keep = query.Length > 0 && shown.FirstOrDefault(p => p.Code == code) is { } exact ? exact.Id : selectedId;
        list.Set(shown, keep, now);
        listNote.Text = note; listNote.Visible = note.Length > 0;
        if (list.Selected is null) { selectedId = ""; ShowDetail(); }
        Rearrange();
    }

    private void Opened(Promo p)
    {
        selectedId = p.Id; list.Select(p.Id);
        if (narrow && draft is null) { showDetail = true; Rearrange(); detailScroll.ToTop(); backButton.Focus(); }
    }
    private void BackToList()
    {
        if (draft is not null) return;
        showDetail = false; Rearrange(); list.Focus();
    }
    internal async Task FocusAsync(string id)
    {
        if (!HasLoaded) await RefreshAsync();
        if (promos.All(p => p.Id != id)) return;
        filling = true; search.Box.Clear(); tab = "all"; tabs.Select("all", false); kindFilter = "all"; kinds.Select("all", false); filling = false;
        selectedId = id; FillList(); if (Selected is { } p) Opened(p);
    }
    private void CopyCode()
    {
        if (Selected is not { } p) return;
        try { Clipboard.SetText(p.Code); Status.ForeColor = Ui.Success; Status.Text = $"Đã chép mã {p.Code}."; }
        catch (System.Runtime.InteropServices.ExternalException) { Status.ForeColor = Ui.Warning; Status.Text = "Chưa chép được mã. Thử lại."; }
    }

    /// <summary>The selected code, read only.</summary>
    private void ShowDetail()
    {
        if (draft is not null) return;
        var now = DateTimeOffset.UtcNow;
        if (Selected is not { } p)
        {
            detailEmpty.Text = promos.Count == 0 ? "" : "Chọn một khuyến mãi bên trái để xem điều kiện.";
            Rearrange(); return;
        }
        var state = StateOf(p, now);
        codeLabel.Text = p.Code; codeLabel.AccessibleName = "Mã " + p.Code;
        ShowName(p.Name, "Chưa đặt tên chương trình");
        stateTag.Set(Label(state), ToneOf(state));
        metaLine.Text = p.Current is { } v
            ? (p.Automatic ? PromotionKinds.Name(p.Kind) + " · mã nội bộ, khách không cần nhập · " : "") + $"Bản {v.No} đang áp dụng · " + (v.At is { } at ? $"lập {When(at)}" + (v.By.Length > 0 ? " bởi " + v.By : "") : "lập từ dữ liệu khởi tạo, không rõ người lập")
            : outdated ? "API bản cũ chưa trả nội dung bản đang áp dụng." : "Mã chưa có bản nào.";
        face.Set(p.Code, p.Current, state);
        verdict.Show(outdated ? "Cần API mới để biết mã có dùng được không." : Verdict(p, now), outdated ? Tone.Warn : state == State.Usable ? Tone.Good : state == State.Upcoming ? Tone.Info : Tone.Warn);
        gates.Set(p, now, outdated);
        history.Set(p, outdated);
        gatesCaption.Text = p.Automatic ? "Khi nào được giảm" : "Khi khách nhập mã";
        calcCaption.Text = p.Kind == PromotionKinds.Order ? "Thử tính cho một hóa đơn" : p.Kind == PromotionKinds.Product ? "Thử tính giá sau giảm" : "Thử tính cho giỏ của khách";
        calcBox.PlaceholderText = p.Kind == PromotionKinds.Order ? "Tiền hàng, ví dụ 25.000.000" : p.Kind == PromotionKinds.Product ? "Giá bán một sản phẩm" : "Tiền hàng thuộc phạm vi, ví dụ 25.000.000";
        calcBox.AccessibleName = p.Kind == PromotionKinds.Order ? "Tiền hàng của hóa đơn (đồng)" : p.Kind == PromotionKinds.Product ? "Giá bán một sản phẩm (đồng)" : "Tiền hàng thuộc phạm vi trong giỏ (đồng)";
        versionButton.Enabled = !outdated && p.Current is not null && !saving;
        versionButton.AccessibleDescription = outdated ? "API bản cũ chưa trả nội dung bản hiện hành." : $"Lập bản {p.Current?.No + 1} cho mã {p.Code}";
        UpdateTrial();
        Rearrange();
    }

    private void ShowName(string name, string missing)
    {
        nameLabel.Text = name.Length > 0 ? name : missing; nameLabel.ForeColor = name.Length > 0 ? Ui.Ink : Ui.Muted;
        nameLabel.AccessibleName = name.Length > 0 ? "Tên chương trình: " + name : missing;
    }

    private void UpdateTrial()
    {
        if (Selected is not { Current: { } v } p) { calcResult.Text = ""; return; }
        var typed = calcBox.Text.Trim();
        if (typed.Length == 0) { calcResult.Text = p.Kind == PromotionKinds.Order ? "Nhập tiền hàng để biết hóa đơn được giảm bao nhiêu." : p.Kind == PromotionKinds.Product ? "Nhập giá bán để biết giá sau giảm." : $"Nhập tổng tiền các món thuộc phạm vi ({Scope(v).ToLower(CultureInfo.GetCultureInfo("vi-VN"))}) để biết khách được giảm bao nhiêu."; calcResult.ForeColor = Ui.Muted; calcResult.Font = Kit.Small; Rearrange(); return; }
        if (Digits(typed) is not { } amount) { calcResult.Text = "Nhập số tiền, ví dụ 25.000.000."; calcResult.ForeColor = Ui.Danger; calcResult.Font = Kit.Small; Rearrange(); return; }
        var (discount, problem) = Discount(v, amount);
        var usable = StateOf(p, DateTimeOffset.UtcNow) == State.Usable;
        calcResult.Text = problem is not null ? problem
            : (p.Kind == PromotionKinds.Product ? $"Giảm {Money(discount)}, giá bán còn {Money(amount - discount)}." : $"Giảm {Money(discount)}, khách trả {Money(amount - discount)} cho phần hàng này.") + (v.Type == "percentage" && v.Steps.LastOrDefault(s => s.Min <= amount) is { Cap: { } cap } step && discount == cap && (long)((BigInteger)amount * step.Value / 100) > cap ? " Đã chạm trần giảm." : "")
              + (usable ? "" : p.Automatic ? " Chương trình không chạy lúc này, con số chỉ để tham khảo." : " Mã chưa dùng được lúc này, con số chỉ để tham khảo.");
        calcResult.ForeColor = problem is not null ? Ui.Warning : usable ? Ui.Success : Ui.Muted; calcResult.Font = problem is not null ? Kit.Small : Kit.Strong;
        Rearrange();
    }

    // ── The editor ──

    private void SetEditing(bool on)
    {
        var owner = actor.Role == "owner";
        foreach (var c in new Control[] { verdict, gatesCaption, gates, calcCaption, calcSurface, calcResult }) c.Visible = !on;
        foreach (var c in new Control[] { changes, warnings, gate, cancelButton, saveButton }) c.Visible = on;
        if (!on) editNotice.Show("", Tone.Info);
        foreach (var f in fields.Values) f.Caption.Visible = f.Surface.Visible = f.Hint.Visible = on;
        includePicker.Visible = excludePicker.Visible = tierEditor.Visible = on;
        copyButton.Visible = !on; versionButton.Visible = owner && !on;
        createButton.Enabled = !on && !outdated; kinds.Enabled = tabs.Enabled = search.Enabled = list.Enabled = !on;
    }

    private async Task OpenAsync(Promo? of)
    {
        if (draft is not null || saving || actor.Role != "owner") return;
        if (outdated || of is not null && of.Current is null) return;
        if (lookups is null)
        {
            try { using (Ui.Busy(of is null ? createButton : versionButton, "Đang mở…")) lookups = await Api.GetAsync<JsonElement>("api/admin/lookups"); }
            catch (Exception ex) when (ex is ApiException or HttpRequestException or OperationCanceledException) { Status.ForeColor = Ui.Danger; Status.Text = "Chưa mở được trình lập bản: " + Ui.Error(ex); return; }
            if (IsDisposed || draft is not null) return;
        }
        draft = new Draft { Of = of, Base = of?.Current };
        var v = of?.Current; var now = DateTime.UtcNow.Add(Vn);
        filling = true;
        var kind = of?.Kind ?? (kindFilter == "all" ? PromotionKinds.Voucher : kindFilter);
        Choose(kindCombo, kind); Choose(audienceCombo, of?.NewOnly == true ? "new" : "all"); suggested = of is null ? PromotionKinds.SuggestCode(kind, promos.Select(p => p.Code).ToHashSet(), now) : "";
        tierEditor.Load(v is { Kind: PromotionKinds.Order } ? v.Steps.Select(s => new TierEditor.Row(Kit.N(s.Min), v.Type == "percentage" ? s.Value.ToString(Inv) : Kit.N(s.Value), s.Cap is { } most ? Kit.N(most) : "")) : []);
        codeBox.Text = of?.Code ?? suggested; codeBox.ReadOnly = of is not null; nameBox.Text = of?.Name ?? "";
        Choose(typeCombo, v?.Type ?? "fixed");
        valueBox.Text = v is null ? "" : v.Type == "percentage" ? v.Value.ToString(Inv) : Kit.N(v.Value);
        capBox.Text = v?.Cap is { } cap ? Kit.N(cap) : "";
        minBox.Text = v is null || v.MinPurchase == 0 ? "" : Kit.N(v.MinPurchase);
        var start = v?.Starts.ToOffset(Vn).DateTime ?? new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
        startPicker.Value = start; endPicker.Value = v?.Ends.ToOffset(Vn).DateTime ?? start.Date.AddDays(31).AddMinutes(-1);
        maxBox.Text = of?.MaxUses is { } max ? max.ToString(Inv) : "0"; perBox.Text = of?.PerCustomer is { } per ? per.ToString(Inv) : "0";
        scopeCombo.Items.Clear();
        scopeCombo.Items.Add(new Choice("all", "Mọi sản phẩm")); scopeCombo.Items.Add(new Choice("pick", "Chỉ một số dòng, mẫu hoặc phiên bản"));
        Choose(scopeCombo, v is null || v.AllProducts ? "all" : "pick");
        includePicker.Load(lookups, v is null || v.AllProducts ? [] : Applied(v));
        excludePicker.Load(lookups, v is null ? [] : LeftOut(v));
        reasonBox.Text = "";
        filling = false;
        SetEditing(true);
        if (narrow) showDetail = true;
        codeLabel.Text = of?.Code ?? "Khuyến mãi mới"; stateTag.Set(of is null ? "Đang tạo" : $"Đang lập bản {v!.No + 1}", Tone.Accent);
        metaLine.Text = of is null ? "Chưa ghi gì cho tới khi bấm Tạo." : $"Từ bản {v!.No}. Chưa ghi gì cho tới khi bấm Lưu.";
        Typed(); detailScroll.ToTop();
        if (of is { Kind: PromotionKinds.Order, Name.Length: > 0 }) tierEditor.FocusFirst(); else (of is null ? kindCombo : of.Name.Length == 0 ? nameBox : (Control)valueBox).Focus();
        Status.ForeColor = Ui.Muted; Status.Text = of is null ? "Đang tạo khuyến mãi mới. Chưa ghi gì cho tới khi bấm Tạo." : $"Đang lập bản {v!.No + 1} cho {of.Code}. Chưa ghi gì cho tới khi bấm Lưu.";
    }
    private static void Choose(ComboBox combo, string value) { for (var i = 0; i < combo.Items.Count; i++) if ((combo.Items[i] as Choice)?.Value == value) { combo.SelectedIndex = i; return; } if (combo.Items.Count > 0) combo.SelectedIndex = 0; }

    /// <summary>A new promotion changes kind: an automatic one gets a code of its own, unless the owner typed one.</summary>
    private void KindChosen()
    {
        var next = PromotionKinds.SuggestCode(Ui.Selected(kindCombo), promos.Select(p => p.Code).ToHashSet(), DateTime.UtcNow.Add(Vn));
        if (codeBox.Text.Trim().Length == 0 || codeBox.Text == suggested) { filling = true; codeBox.Text = next; filling = false; }
        suggested = next; Typed();
    }

    internal Entry Current()
    {
        var kind = draft?.Of?.Kind ?? Ui.Selected(kindCombo); var steps = tierEditor.Rows; var order = kind == PromotionKinds.Order && steps.Count > 0;
        return FromFields(order ? steps[0] : new(minBox.Text, valueBox.Text, capBox.Text)) with { Kind = kind, Higher = order ? steps.Skip(1).ToList() : [], NewOnly = Ui.Selected(audienceCombo) == "new" };
    }
    private Entry FromFields(TierEditor.Row first) => new(codeBox.Text, nameBox.Text, Ui.Selected(typeCombo), first.Value, first.Cap, first.Min, startPicker.Value, endPicker.Value, maxBox.Text, perBox.Text,
        Ui.Selected(scopeCombo), includePicker.Items.Concat(excludePicker.Items).ToList(), reasonBox.Text);
    private bool Dirty()
    {
        if (draft is null) return false;
        var e = Current();
        if (draft.Of is not { } of) return e.Code.Trim().Length > 0 && e.Code != suggested || e.Name.Trim().Length > 0 || e.Steps.Any(t => t.Value.Trim().Length > 0) || e.Reason.Trim().Length > 0 || e.Targets.Count > 0;
        return Diff(draft.Base!, Preview(e, draft.Base, 0)).Count > 0 || LimitChanges(e, of).Count > 0 || e.Reason.Trim().Length > 0;
    }

    /// <summary>Preview, changes, warnings, hints and the save gate from what is typed. Runs on every keystroke.</summary>
    private void Typed()
    {
        if (filling || draft is not { } d) return;
        var e = Current(); var isNew = d.Of is null; var now = DateTimeOffset.UtcNow;
        var problems = Problems(e, isNew, promos.Select(p => p.Code).ToHashSet());
        var preview = Preview(e, d.Base, (d.Base?.No ?? 0) + 1);
        var previewState = Vietnam(e.Ends) <= now ? State.Expired : Vietnam(e.Starts) > now ? State.Upcoming : State.Usable;
        face.Set(isNew ? (Normalize(e.Code).Length > 0 ? Normalize(e.Code) : "MÃ MỚI") : d.Of!.Code, preview, previewState);
        if (isNew) codeLabel.Text = Normalize(e.Code).Length > 0 ? Normalize(e.Code) : "Khuyến mãi mới";
        ShowName(e.Name.Trim(), "Chưa đặt tên chương trình");
        var list = isNew ? (problems.ContainsKey("value") || problems.ContainsKey("tiers") ? [] : Summary(preview)) : Diff(d.Base!, preview).Concat(LimitChanges(e, d.Of!)).ToList();
        changes.Text = isNew ? (list.Count > 0 ? PromotionKinds.Name(e.Kind) + ": " + string.Join("\n", list) : "Nhập mức giảm để xem trước.") : list.Count > 0 ? string.Join("\n", list) : $"Chưa đổi gì so với bản {d.Base!.No}.";
        changes.ForeColor = list.Count > 0 ? Ui.Primary : Ui.Muted;
        var warns = Warnings(e, d.Of, now); warnings.Text = string.Join("\n", warns); warnings.Visible = warns.Count > 0;
        var percent = e.Type == "percentage";
        fields["value"].Caption.Text = percent ? "Mức giảm · %" : "Mức giảm · ₫";
        valueBox.AccessibleName = percent ? "Mức giảm (phần trăm)" : "Mức giảm (đồng)";
        bool auto = PromotionKinds.Automatic(e.Kind), order = e.Kind == PromotionKinds.Order, product = e.Kind == PromotionKinds.Product;
        if (product) fields["value"].Caption.Text = percent ? "Giảm mỗi sản phẩm · %" : "Giảm mỗi sản phẩm · ₫";
        fields["code"].Caption.Text = auto ? "Mã nội bộ" : "Mã ưu đãi"; fields["maxUses"].Caption.Text = auto ? "Số đơn được giảm" : "Lượt cả mã"; fields["perCustomer"].Caption.Text = order ? "Số đơn mỗi khách" : "Lượt mỗi khách";
        fields["cap"].Caption.Text = product ? "Giảm tối đa mỗi sản phẩm · ₫" : "Trần giảm · ₫";
        shownFields.Clear();
        foreach (var (key, f) in fields)
        {
            var on = key switch { "kind" or "code" => isNew, "value" => !order, "cap" => percent && !order, "min" or "audience" or "scope" => !auto, "perCustomer" => !product, _ => true };
            if (on) shownFields.Add(key);
            f.Caption.Visible = f.Surface.Visible = f.Hint.Visible = on;
        }
        var stepWrong = e.Steps.Any(t => t.Value.Trim().Length > 0) ? problems.GetValueOrDefault("tiers") : null;
        tierEditor.Visible = order; tierEditor.SetPercent(percent); tierEditor.Enabled = !saving;
        tierEditor.SetHint(stepWrong ?? "Tính trên tiền hàng, không gồm Care và phí giao. Hóa đơn đạt nhiều mức thì lấy mức cao nhất.", stepWrong is not null);
        includePicker.Visible = Picks(e); excludePicker.Visible = !order;
        includePicker.Enabled = excludePicker.Enabled = !saving;
        includePicker.SetProblem(problems.GetValueOrDefault("scope") ?? "");
        var hints = new Dictionary<string, string>
        {
            ["kind"] = PromotionKinds.Explain(e.Kind),
            ["code"] = auto ? "Chỉ để cửa hàng tra cứu và xem báo cáo. Khách không cần nhập." : "Khách chọn mã này khi đặt hàng. Không phân biệt hoa thường.",
            ["name"] = auto ? "Khách thấy tên này trên web và trong đơn hàng. Tối đa 120 ký tự." : "Tên khách thấy bên cạnh mã. Tối đa 120 ký tự.",
            ["type"] = order ? "Dùng chung cho mọi mức bên dưới." : product ? percent ? "Phần trăm trên giá bán." : "Trừ thẳng vào giá bán." : percent ? "Phần trăm trên hàng thuộc phạm vi." : "Trừ thẳng số tiền vào hàng thuộc phạm vi.",
            ["value"] = percent ? "Từ 1 đến 100%." : product ? "Không vượt quá giá bán." : "Không vượt quá tiền hàng thuộc phạm vi.",
            ["audience"] = e.NewOnly ? "Khách chưa có đơn nào. Đơn đã hủy hoặc hết hạn không tính." : "Ai cũng dùng được.",
            ["cap"] = "Để trống: không giới hạn số tiền giảm.",
            ["min"] = "Tính trên hàng thuộc phạm vi. Để trống: không cần.",
            ["starts"] = "Giờ Việt Nam.",
            ["ends"] = Vietnam(e.Ends) > Vietnam(e.Starts) ? $"Kéo dài {Span(Vietnam(e.Ends) - Vietnam(e.Starts))}." : "",
            ["maxUses"] = d.Of is { } of ? $"Tính cho cả {(auto ? "chương trình" : "mã")}, gồm {Kit.N(of.Used)} lượt đã dùng qua các bản. 0: không giới hạn." : "0: không giới hạn.",
            ["perCustomer"] = "Mỗi tài khoản khách. 0: không giới hạn.",
            ["scope"] = e.Scope == "pick" ? "Chỉ hàng trong danh sách Được giảm mới tính mức giảm." : "Mọi hàng đều được giảm, trừ các mục ở phần Trừ ra.",
            ["reason"] = "Ghi vào lịch sử bản, cùng tên bạn."
        };
        foreach (var (key, f) in fields)
        {
            var why = key == "scope" ? null : problems.GetValueOrDefault(key); var bad = why is not null && (key != "reason" || e.Reason.Trim().Length > 0) && (key != "code" || e.Code.Trim().Length > 0) && (key != "name" || e.Name.Length > 0) && (key != "value" || e.Value.Trim().Length > 0);
            f.Hint.Text = bad ? why! : hints[key]; f.Hint.ForeColor = bad ? Ui.Danger : Ui.Muted;
            f.Input.Enabled = !saving;
        }
        codeBox.Enabled = !saving && isNew;
        editNotice.Show(d.Note, d.NoteTone);
        var unchanged = !isNew && list.Count == 0;
        var first = FieldOrder.FirstOrDefault(problems.ContainsKey);
        gate.Text = saving ? "" : unchanged ? "Chưa đổi gì để lưu." : first is not null ? problems[first] : "";
        saveButton.Text = saveButton.AccessibleName = isNew ? auto ? "Tạo khuyến mãi" : "Tạo mã" : $"Lưu bản {d.Base!.No + 1}";
        saveButton.Enabled = !saving && problems.Count == 0 && !unchanged; cancelButton.Enabled = !saving;
        Rearrange();
    }

    private static readonly string[] FieldOrder = ["code", "name", "value", "tiers", "cap", "min", "ends", "maxUses", "perCustomer", "scope", "reason"];

    internal void Cancel()
    {
        if (draft is null || saving) return;
        var was = draft.Of; draft = null; SetEditing(false);
        if (narrow && was is null) showDetail = false;
        ShowDetail(); (was is null ? (Control)createButton : versionButton).Focus();
        Status.ForeColor = Ui.Muted; Status.Text = "Đã hủy. Không ghi gì.";
    }

    internal async Task SaveAsync()
    {
        if (draft is not { } d || saving || !saveButton.Enabled) return;
        var e = Current(); var input = Payload(e, d.Base); var expected = (d.Base?.No ?? 0) + 1;
        saving = true; d.Note = ""; Typed();
        JsonElement result = default; var done = false;
        try
        {
            using (Ui.Busy(saveButton, "Đang lưu…"))
            {
                result = await Api.CommandAsync("create_promotion", input, Api.PendingCommands.For("create_promotion", input));
                Api.PendingCommands.Succeeded("create_promotion", input); done = true;
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            var unknown = ex is HttpRequestException or OperationCanceledException;
            d.Note = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Giá trị bạn nhập vẫn giữ. Bấm Lưu lại với cùng nội dung vẫn an toàn: máy chủ nhận ra yêu cầu cũ và không lập thêm bản. Bấm Làm mới để xem đã lưu chưa."
                : Ui.Error(ex) + " Giá trị bạn nhập vẫn giữ.";
            d.NoteTone = unknown ? Tone.Warn : Tone.Bad;
            Status.ForeColor = Ui.Warning; Status.Text = unknown ? "Chưa rõ kết quả lưu ưu đãi." : "Chưa lưu được ưu đãi. " + Ui.Error(ex);
        }
        finally { saving = false; if (!IsDisposed && draft == d) { Typed(); if (!done) saveButton.Focus(); } }
        if (!done || IsDisposed) return;
        var number = result.ValueKind == JsonValueKind.Object ? Kit.Int(result, "version") : 0; var id = Ui.Text(result, "promotionId");
        draft = null; SetEditing(false);
        if (id.Length > 0) { selectedId = id; filling = true; search.Box.Clear(); tab = "all"; tabs.Select("all", false); if (kindFilter != "all") { kindFilter = e.Kind; kinds.Select(e.Kind, false); } filling = false; }
        await RefreshAsync();
        if (IsDisposed) return;
        var code = Normalize(e.Code); var start = Vietnam(e.Starts);
        Status.ForeColor = Ui.Success;
        Status.Text = (d.Of is null ? $"Đã tạo {(PromotionKinds.Automatic(e.Kind) ? "khuyến mãi" : "mã")} {code}." : $"Đã lưu bản {number} cho {code}.")
            + (PromotionKinds.Automatic(e.Kind) ? start > DateTimeOffset.UtcNow ? $" Tự giảm từ {When(start)}." : " Web tự giảm ngay từ bây giờ; đơn đã đặt giữ mức giảm lúc đặt."
                : start > DateTimeOffset.UtcNow ? $" Mã dùng được từ {When(start)}." : d.Of is null ? " Khách dùng được ngay." : " Khách dùng được ngay theo nội dung mới; đơn đã đặt giữ mức giảm lúc đặt.")
            + (number > expected && d.Of is not null ? $" Trong lúc bạn sửa, phiên khác đã lập bản {number - 1}; bản của bạn là bản {number} và đang áp dụng." : "");
        Ui.Pulse(face); if (Selected is not null) versionButton.Focus();
    }

    // ── Layout ──

    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(16);
        narrow = this.Logical(area.Width) < 860;
        if (!narrow) showDetail = false;
        var top = area.Top;
        if (banner.Visible) { var h = banner.Measure(area.Width); banner.SetBounds(area.Left, top, area.Width, h); top += h + this.S(10); }
        var body = Rectangle.FromLTRB(area.Left, top, area.Right, area.Bottom);
        empty.Bounds = body;
        var any = !empty.Visible;
        var detail = any && (!narrow || showDetail || draft is not null);
        var rail = any && (!narrow || !detail);
        // The three kinds head the page; the states of the chosen kind are the finer choice.
        kinds.Visible = rail;
        if (rail) { kinds.SetBounds(body.Left, body.Top, Math.Min(body.Width, kinds.PreferredWidth), this.S(36)); body = Rectangle.FromLTRB(body.Left, body.Top + this.S(46), body.Right, body.Bottom); }
        // The filter row sits beside the title while it fits; on a smaller page it takes its own row above the list.
        tabsBelow = this.Logical(Width) < 1180;
        tabs.Visible = !tabsBelow || rail;
        if (tabsBelow && rail)
        {
            tabs.SetBounds(body.Left, body.Top, Math.Min(body.Width, tabs.PreferredWidth), this.S(36));
            body = Rectangle.FromLTRB(body.Left, body.Top + this.S(46), body.Right, body.Bottom);
        }
        search.Visible = listScroll.Visible = rail; detailCard.Visible = detail;
        if (rail)
        {
            var w = narrow ? body.Width : this.S(Math.Clamp(this.Logical(body.Width) * 36 / 100, 300, 430));
            search.SetBounds(body.Left, body.Top, w, this.S(40));
            listScroll.SetBounds(body.Left, body.Top + this.S(52), w, body.Height - this.S(52));
            var lw = listScroll.BodyWidth - this.S(10);
            var nh = listNote.Visible ? TextRenderer.MeasureText(listNote.Text, listNote.Font, new Size(lw, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(8) : 0;
            listNote.SetBounds(this.S(4), 0, lw, nh);
            var lh = list.Measure(); list.SetBounds(0, nh, lw + this.S(6), lh); listScroll.SetHeight(nh + lh);
        }
        if (detail)
        {
            var x = narrow ? body.Left : search.Right + gap;
            detailCard.SetBounds(x, body.Top, body.Right - x, body.Height);
            var width = detailScroll.BodyWidth - this.S(8);
            detailScroll.SetHeight(LayoutDetail(width));
        }
        backButton.Visible = detail && narrow && draft is null;
    }

    private static int Tall(string text, Font font, int width) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;

    /// <summary>Places the detail column for <paramref name="width"/> and returns its height.</summary>
    private int LayoutDetail(int width)
    {
        int pad = this.S(Narrow ? 14 : 22), w = width - pad * 2, y = this.S(14);
        var none = Selected is null && draft is null;
        foreach (var c in new Control[] { codeLabel, nameLabel, stateTag, metaLine, face, historyCaption, history }) c.Visible = !none;
        if (none) copyButton.Visible = versionButton.Visible = verdict.Visible = gatesCaption.Visible = gates.Visible = calcCaption.Visible = calcSurface.Visible = calcResult.Visible = false;
        else if (draft is null) { copyButton.Visible = Selected is { Automatic: false }; verdict.Visible = gatesCaption.Visible = gates.Visible = true; versionButton.Visible = actor.Role == "owner"; }
        detailEmpty.Visible = none;
        if (none) { detailEmpty.SetBounds(pad, this.S(80), w, this.S(60)); return this.S(200); }
        if (backButton.Visible || narrow && draft is null) { var b = Kit.Fit(backButton); backButton.SetBounds(pad, y, b.Width, b.Height); y += b.Height + this.S(10); }
        // Code, state and the actions on one row; the actions drop below a long code on a narrow column.
        var right = pad + w;
        foreach (var b in new[] { versionButton, copyButton }.Where(b => b.Visible)) { var s = Kit.Fit(b); right -= s.Width; b.SetBounds(right, y + (this.S(40) - s.Height) / 2, s.Width, s.Height); right -= this.S(8); }
        var codeW = TextRenderer.MeasureText(codeLabel.Text, BigCode, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(6);
        var tagW = stateTag.Measure();
        if (pad + codeW + this.S(10) + tagW > right - this.S(8)) { codeW = Math.Min(codeW, right - pad - tagW - this.S(18)); }
        codeLabel.SetBounds(pad - this.S(2), y, Math.Max(this.S(60), codeW), this.S(40));
        stateTag.SetBounds(codeLabel.Right + this.S(8), y + this.S(8), tagW, this.S(26));
        y += this.S(42);
        nameLabel.SetBounds(pad, y, w, this.S(28)); y += this.S(30);
        metaLine.SetBounds(pad, y, w, this.S(22)); y += this.S(30);
        face.SetBounds(pad, y, Math.Min(w, this.S(720)), this.S(Narrow ? 150 : 136)); y += face.Height + this.S(16);
        if (draft is null)
        {
            var vh = verdict.Measure(w); verdict.SetBounds(pad, y, w, vh); y += vh + this.S(18);
            gatesCaption.SetBounds(pad, y, w, this.S(28)); y += this.S(34);
            var gh = gates.Measure(w); gates.SetBounds(pad, y, w, gh); y += gh + this.S(14);
            if (Selected?.Current is not null && !outdated)
            {
                calcCaption.Visible = calcSurface.Visible = calcResult.Visible = true;
                calcCaption.SetBounds(pad, y, w, this.S(28)); y += this.S(32);
                calcSurface.SetBounds(pad, y, Math.Min(w, this.S(300)), this.S(42)); y += this.S(48);
                var rh = Tall(calcResult.Text, calcResult.Font, w); calcResult.SetBounds(pad, y, w, rh); y += rh + this.S(18);
            }
            else calcCaption.Visible = calcSurface.Visible = calcResult.Visible = false;
        }
        else y = LayoutEditor(pad, y, w);
        historyCaption.Visible = history.Visible = draft is null || draft.Of is not null;
        if (history.Visible)
        {
            historyCaption.SetBounds(pad, y, w, this.S(28)); y += this.S(34);
            var hh = history.Measure(w); history.SetBounds(pad, y, w, hh); y += hh;
        }
        return y + this.S(18);
    }

    private int LayoutEditor(int pad, int y, int w)
    {
        var ch = Tall(changes.Text, Kit.Small, w); changes.SetBounds(pad, y, w, ch); y += ch + this.S(6);
        if (warnings.Visible) { var wh = Tall(warnings.Text, Kit.Small, w); warnings.SetBounds(pad, y, w, wh); y += wh + this.S(6); }
        y += this.S(10);
        var two = this.Logical(w) >= 540; var colW = two ? (w - this.S(16)) / 2 : w;
        var rows = new List<string[]>();
        foreach (var pair in new string[][] { ["kind"], ["code", "name"], ["type", "value"], ["tiers"], ["cap", "min"], ["starts", "ends"], ["maxUses", "perCustomer"], ["audience", "scope"] })
        {
            var shown = pair.Where(k => k == "tiers" ? tierEditor.Visible : shownFields.Contains(k)).ToArray();
            if (shown.Length > 0) rows.Add(shown);
        }
        foreach (var row in rows.SelectMany(r => two ? [r] : r.Select(k => new[] { k })))
        {
            if (row[0] == "tiers") { var th = tierEditor.Measure(w); tierEditor.SetBounds(pad, y, w, th); tierEditor.PerformLayout(); y += th + this.S(14); continue; }
            var height = 0;
            for (var i = 0; i < row.Length; i++)
            {
                var (caption, surface, hint, _) = fields[row[i]]; var x = pad + i * (colW + this.S(16));
                var fw = Math.Min(colW, this.S(row[i] is "name" or "scope" or "kind" ? 420 : 300));
                caption.SetBounds(x, y, colW, this.S(22)); surface.SetBounds(x, y + this.S(22), fw, this.S(42));
                var hh = Tall(hint.Text, Kit.Small, colW); hint.SetBounds(x, y + this.S(68), colW, hh); height = Math.Max(height, this.S(68) + hh);
            }
            y += height + this.S(10);
        }
        foreach (var picker in new[] { includePicker, excludePicker }.Where(p => p.Visible)) { var ph = picker.Measure(w); picker.SetBounds(pad, y, w, ph); picker.PerformLayout(); y += ph + this.S(16); }
        var reason = fields["reason"];
        reason.Caption.SetBounds(pad, y, w, this.S(22)); reason.Surface.SetBounds(pad, y + this.S(22), w, this.S(64)); y += this.S(90);
        var rh = Tall(reason.Hint.Text, Kit.Small, w); reason.Hint.SetBounds(pad, y, w, rh); y += rh + this.S(12);
        if (editNotice.Visible) { var nh = editNotice.Measure(w); editNotice.SetBounds(pad, y, w, nh); y += nh + this.S(12); }
        var right = pad + w; var buttonH = this.S(40);
        foreach (var b in new[] { saveButton, cancelButton }) { var s = Kit.Fit(b); right -= s.Width; b.SetBounds(right, y + (buttonH - s.Height) / 2, s.Width, s.Height); right -= this.S(8); }
        gate.SetBounds(pad, y, Math.Max(0, right - pad - this.S(4)), buttonH);
        return y + buttonH + this.S(24);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S) && draft is not null) { _ = SaveAsync(); return true; }
        if (keyData == Keys.Escape && draft is not null && !saving && !Dirty()) { Cancel(); return true; }
        if (keyData == (Keys.Control | Keys.F) && draft is null && search.Visible) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == (Keys.Alt | Keys.Left) && narrow && showDetail && draft is null) { BackToList(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal override bool CanLeave() => !saving;
    internal override bool HasPendingWrite => saving;
    internal override bool CanClose()
    {
        if (!CanLeave()) return false;
        if (draft is null || !Dirty()) return true;
        return MessageBox.Show(FindForm(), (draft.Of is null ? "Khuyến mãi mới" : "Bản mới của " + draft.Of.Code) + " đang soạn chưa lưu.\n\nThoát và bỏ phần đang soạn?", "Ưu đãi chưa lưu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }
}

/// <summary>Draws a ticket: a stub on the left cut off by a perforation with a notch at each edge.</summary>
internal static class TicketShape
{
    internal static GraphicsPath Path(Rectangle r, int cut, int notch, int radius)
    {
        var p = new GraphicsPath(); var d = radius * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(cut - notch, r.Top - notch, notch * 2, notch * 2, 180, -180);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(cut - notch, r.Bottom - notch, notch * 2, notch * 2, 0, -180);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    internal static void Paint(Graphics g, Control owner, Rectangle r, int cut, Color body, Color stub, Color edge, float edgeWidth)
    {
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Path(r, cut, owner.S(8), owner.S(10));
        using (var fill = new SolidBrush(body)) g.FillPath(fill, path);
        var state = g.Save(); g.SetClip(path, CombineMode.Intersect);
        using (var fill = new SolidBrush(stub)) g.FillRectangle(fill, r.Left, r.Top, cut - r.Left, r.Height + 1);
        g.Restore(state);
        using (var pen = new Pen(edge, edgeWidth)) g.DrawPath(pen, path);
        using (var dash = new Pen(Ui.ControlBorder, 1) { DashPattern = [3f, 3f] }) g.DrawLine(dash, cut, r.Top + owner.S(12), cut, r.Bottom - owner.S(12));
        g.SmoothingMode = mode;
    }
    internal static Font Fit(Graphics g, string text, int width, float largest, float smallest)
    {
        for (var size = largest; size > smallest; size -= 1f)
        {
            var font = new Font("Segoe UI Semibold", size);
            if (TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= width) return font;
            font.Dispose();
        }
        return new Font("Segoe UI Semibold", smallest);
    }
}

/// <summary>The codes as a stack of tickets. Arrow keys move, Enter or a click opens.</summary>
internal sealed class CouponList : Control
{
    private List<PromotionsView.Promo> items = []; private int selected = -1, hover = -1; private DateTimeOffset now;
    internal event Action<PromotionsView.Promo?>? SelectionChanged; internal event Action<PromotionsView.Promo>? Opened; internal event Action<Rectangle>? RevealNeeded;
    internal IReadOnlyList<PromotionsView.Promo> Items => items;
    internal PromotionsView.Promo? Selected => selected >= 0 && selected < items.Count ? items[selected] : null;
    internal CouponList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true; BackColor = Ui.Paper; AccessibleRole = AccessibleRole.List; AccessibleName = "Danh sách khuyến mãi";
    }
    private int Row => this.S(112); private int Gap => this.S(10);
    internal int Measure() => items.Count == 0 ? 0 : items.Count * (Row + Gap);
    internal Rectangle Place(int i) => new(0, i * (Row + Gap), Width - this.S(8) - 1, Row);
    internal void Set(List<PromotionsView.Promo> list, string? keep, DateTimeOffset at)
    {
        items = list; now = at; hover = -1;
        var index = keep is null ? -1 : list.FindIndex(p => p.Id == keep);
        selected = index >= 0 ? index : list.Count > 0 ? 0 : -1;
        Describe(); Invalidate();
        SelectionChanged?.Invoke(Selected);
    }
    internal void Select(string id) { var i = items.FindIndex(p => p.Id == id); if (i >= 0) Go(i); }
    private void Go(int index)
    {
        if (items.Count == 0) return; index = Math.Clamp(index, 0, items.Count - 1);
        var changed = index != selected; selected = index; Describe(); Invalidate();
        RevealNeeded?.Invoke(Place(index) with { X = Left, Y = Top + Place(index).Top });
        if (changed) SelectionChanged?.Invoke(Selected);
    }
    private void Describe()
    {
        if (Selected is not { } p) { AccessibleDescription = "Không có mã"; return; }
        var s = PromotionsView.StateOf(p, now); var v = p.Current;
        AccessibleDescription = $"{p.Code}{(p.Name.Length > 0 ? ", " + p.Name : "")}, {PromotionsView.Label(s)}" + (v is null ? "" : $", {PromotionKinds.Name(p.Kind)}, {PromotionsView.Headline(v)}, {PromotionsView.Scope(v)}") + $". Mục {selected + 1} trên {items.Count}. Enter để mở.";
    }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (items.Count == 0) return;
        var page = Math.Max(1, (Parent?.Parent?.Height ?? Row) / (Row + Gap));
        int? to = e.KeyCode switch { Keys.Up => selected - 1, Keys.Down => selected + 1, Keys.Home => 0, Keys.End => items.Count - 1, Keys.PageUp => selected - page, Keys.PageDown => selected + page, _ => null };
        if (to is { } i) { Go(i); e.Handled = true; }
        else if (e.KeyCode is Keys.Enter or Keys.Space && Selected is { } p) { e.Handled = e.SuppressKeyPress = true; Opened?.Invoke(p); }
    }
    private int At(Point p) { for (var i = 0; i < items.Count; i++) if (Place(i).Contains(p)) return i; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = At(e.Location); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (!Enabled) return; Focus(); var i = At(e.Location); if (i < 0) return; Go(i); if (Selected is { } p) Opened?.Invoke(p); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        for (var i = 0; i < items.Count; i++)
        {
            var r = Place(i); if (!e.ClipRectangle.IntersectsWith(Rectangle.Inflate(r, 2, 2))) continue;
            var p = items[i]; var state = PromotionsView.StateOf(p, now); var v = p.Current; var current = i == selected;
            var stubW = Math.Min(this.S(116), r.Width * 36 / 100); var cut = r.Left + stubW;
            var edge = current ? Focused ? Ui.Focus : Ui.Primary : i == hover ? Ui.ControlBorder : Ui.Line;
            TicketShape.Paint(g, this, r, cut, Enabled || current ? Ui.Surface : Ui.Paper, PromotionsView.StubColor(state), edge, current ? 2f * DeviceDpi / 96f : 1f);
            // Stub: the amount, large, with what bounds it.
            var stub = new Rectangle(r.Left + this.S(6), r.Top, stubW - this.S(12), r.Height); var top = r.Top + this.S(11);
            if (v is null) Kit.Draw(g, "—", Kit.Section, stub, Ui.Muted, TextFormatFlags.HorizontalCenter);
            else
            {
                Kit.Draw(g, PromotionsView.Lead(v), Kit.Small, new Rectangle(stub.Left, top + this.S(10), stub.Width, this.S(20)), Ui.Muted, TextFormatFlags.HorizontalCenter);
                var amount = PromotionsView.Amount(v);
                using var big = TicketShape.Fit(g, amount, stub.Width, v.Type == "percentage" ? 20f : 14f, 9f);
                Kit.Draw(g, amount, big, new Rectangle(stub.Left, top + this.S(30), stub.Width, this.S(32)), state == PromotionsView.State.Usable ? Ui.Primary : Ui.Ink, TextFormatFlags.HorizontalCenter);
                var under = v.Kind == PromotionKinds.Product ? "mỗi sản phẩm" : v.Type == "percentage" ? v.Top.Cap is { } cap ? "tối đa " + Short(cap) : "không trần" : v.MinPurchase > 0 ? "từ " + Short(v.MinPurchase) : "";
                if (under.Length > 0) Kit.Draw(g, under, Kit.Small, new Rectangle(stub.Left, top + this.S(62), stub.Width, this.S(20)), Ui.Muted, TextFormatFlags.HorizontalCenter);
            }
            // Body: code and state, scope, then when and how many uses are left.
            var x = cut + this.S(14); var w = r.Right - x - this.S(12);
            var pill = PromotionsView.Label(state);
            var pillW = TextRenderer.MeasureText(g, pill, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(16);
            Kit.Pill(g, this, pill, PromotionsView.ToneOf(state), r.Right - this.S(12), r.Top + this.S(22), true);
            Kit.Draw(g, p.Code, PromotionsView.CodeFont, new Rectangle(x, r.Top + this.S(10), Math.Max(10, w - pillW - this.S(8)), this.S(24)), Ui.Ink);
            Kit.Draw(g, p.Name.Length > 0 ? p.Name : "Chưa đặt tên", Kit.Strong, new Rectangle(x, r.Top + this.S(36), w, this.S(22)), p.Name.Length > 0 ? Ui.Ink : Ui.Muted);
            Kit.Draw(g, v is null ? "Cần API mới để xem nội dung" : PromotionKinds.Name(p.Kind) + " · " + PromotionsView.Scope(v), Kit.Small, new Rectangle(x, r.Top + this.S(60), w, this.S(20)), Ui.Ink);
            Kit.Draw(g, Line(p, state, v), Kit.Small, new Rectangle(x, r.Top + this.S(82), w, this.S(20)), Ui.Muted);
        }
    }
    private static string Short(long vnd) => vnd >= 1_000_000 && vnd % 100_000 == 0 ? (vnd / 1_000_000m).ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + " tr" : vnd >= 1000 && vnd % 1000 == 0 ? Kit.N(vnd / 1000) + "k" : Kit.N(vnd) + " ₫";
    private string Line(PromotionsView.Promo p, PromotionsView.State state, PromotionsView.Version? v)
    {
        var uses = p.MaxUses is not null ? $"còn {Kit.N(PromotionsView.Remaining(p))} lượt" : "không giới hạn lượt";
        if (v is null) return uses;
        return state switch
        {
            PromotionsView.State.Upcoming => $"Từ {PromotionsView.Date(v.Starts)} · {uses}",
            PromotionsView.State.Expired => $"Hết hạn {PromotionsView.Date(v.Ends)} · đã dùng {Kit.N(p.Used)} lượt",
            PromotionsView.State.Exhausted => $"Đến {PromotionsView.Date(v.Ends)} · đã dùng {Kit.N(p.Used)}, giữ {Kit.N(p.Held)}",
            _ => $"Đến {PromotionsView.Date(v.Ends)} · {uses}"
        };
    }
}

/// <summary>The selected code drawn as the ticket the customer holds: amount on the stub, the conditions beside it.</summary>
internal sealed class VoucherFace : Control
{
    private string code = ""; private PromotionsView.Version? version; private PromotionsView.State state;
    internal PromotionsView.Version? Version => version;
    internal string Code => code;
    internal VoucherFace() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Graphic; AccessibleName = "Phiếu ưu đãi"; }
    internal void Set(string text, PromotionsView.Version? v, PromotionsView.State s)
    {
        code = text; version = v; state = s;
        AccessibleDescription = v is null ? "Chưa có nội dung giảm giá" : $"{PromotionsView.Headline(v)}{(PromotionsView.CapText(v).Length > 0 ? ", " + PromotionsView.CapText(v) : "")}. Áp cho {PromotionsView.Scope(v)}. {PromotionsView.MinText(v)}. Từ {PromotionsView.When(v.Starts)} đến {PromotionsView.When(v.Ends)}.";
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        var r = new Rectangle(0, 0, Width - 1, Height - 1); var stubW = Math.Clamp(Width * 30 / 100, this.S(150), this.S(230)); var cut = stubW;
        TicketShape.Paint(g, this, r, cut, Ui.Paper, PromotionsView.StubColor(state), Ui.Line, 1f);
        var stub = new Rectangle(this.S(14), 0, stubW - this.S(28), Height);
        if (version is not { } v) { Kit.Draw(g, "Chưa có nội dung", Kit.Body, stub, Ui.Muted, TextFormatFlags.HorizontalCenter); return; }
        Kit.Draw(g, PromotionsView.Lead(v), Kit.Body, new Rectangle(stub.Left, this.S(14), stub.Width, this.S(22)), Ui.Muted, TextFormatFlags.HorizontalCenter);
        var amount = v.Top.Value <= 0 ? "—" : PromotionsView.Amount(v);
        using (var big = TicketShape.Fit(g, amount, stub.Width, v.Type == "percentage" ? 30f : 21f, 11f))
            Kit.Draw(g, amount, big, new Rectangle(stub.Left, this.S(38), stub.Width, this.S(50)), state == PromotionsView.State.Usable ? Ui.Primary : Ui.Ink, TextFormatFlags.HorizontalCenter);
        var cap = v.Kind == PromotionKinds.Product && v.Type == "fixed" ? "mỗi sản phẩm" : PromotionsView.CapText(v);
        if (cap.Length > 0) Kit.Draw(g, cap, Kit.Small, new Rectangle(stub.Left, this.S(90), stub.Width, this.S(22)), Ui.Muted, TextFormatFlags.HorizontalCenter);
        var x = cut + this.S(22); var w = Width - x - this.S(18); var label = this.S(Width < this.S(520) ? 70 : 92);
        var room = Math.Max(10, w - label);
        string Fit(string full, string brief) => TextRenderer.MeasureText(g, full, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= room ? full : brief;
        var rows = new List<(string Caption, string Value)>();
        if (v.Kind == PromotionKinds.Order)
        {
            // Up to three steps fit; with more, the last row gives the highest one.
            var steps = v.Steps; var shown = steps.Count > 3 ? 2 : steps.Count;
            string Line(PromotionsView.Step s) => Fit(PromotionsView.Sentence(PromotionsView.StepText(v, s)), PromotionsView.Sentence(PromotionsView.StepText(v, s with { Cap = null })));
            for (var i = 0; i < shown; i++) rows.Add(($"Mức {i + 1}", Line(steps[i])));
            if (shown < steps.Count) rows.Add(($"Đến mức {steps.Count}", Line(steps[^1])));
        }
        else
        {
            rows.Add(("Áp cho", PromotionsView.ScopeIn(v)));
            if (PromotionsView.ScopeOut(v) is { Length: > 0 } left) rows.Add(("Trừ ra", left));
            rows.Add(("Điều kiện", Fit(PromotionsView.Sentence(PromotionsView.MinText(v)), v.MinPurchase > 0 ? "Từ " + PromotionsView.Money(v.MinPurchase) + " hàng" : v.Kind == PromotionKinds.Product ? "Tự giảm giá" : "Không tối thiểu")));
        }
        rows.Add(("Thời hạn", Fit($"{PromotionsView.When(v.Starts)} → {PromotionsView.When(v.Ends)}", $"{PromotionsView.Date(v.Starts)} → {PromotionsView.Date(v.Ends)}")));
        var y = (Height - rows.Count * this.S(30)) / 2;
        foreach (var (caption, value) in rows)
        {
            Kit.Draw(g, caption, Kit.Small, new Rectangle(x, y, label, this.S(28)), Ui.Muted);
            Kit.Draw(g, value, Kit.Strong, new Rectangle(x + label, y, Math.Max(10, w - label), this.S(28)), Ui.Ink);
            y += this.S(30);
        }
        if (code.Length > 0 && w > this.S(200)) Kit.Draw(g, "Bản " + v.No, Kit.Small, new Rectangle(x, this.S(6), w, this.S(20)), Ui.Muted, TextFormatFlags.Right);
    }
}

/// <summary>The checkout's checks, in its order: switched on, within dates, uses left, then the cart.</summary>
internal sealed class GateList : Control
{
    private List<PromotionsView.Gate> rows = []; private PromotionsView.Promo? promo; private DateTimeOffset now;
    internal IReadOnlyList<PromotionsView.Gate> Rows => rows;
    internal GateList() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.List; AccessibleName = "Điều kiện khi khách nhập mã"; }
    internal void Set(PromotionsView.Promo p, DateTimeOffset at, bool outdated)
    {
        promo = p; now = at;
        rows = outdated ? [new("Mã đang bật", p.Active, p.Active ? "Mã chưa bị tắt." : "Mã đang tắt."), new("Giới hạn lượt", null, (p.MaxUses is { } m ? $"Tối đa {Kit.N(m)} lượt cả mã" : "Không giới hạn lượt cả mã") + (p.PerCustomer is { } c ? $", {Kit.N(c)} lượt mỗi khách." : ".") + " Cần API mới để biết thời hạn và số lượt đã dùng.")]
            : PromotionsView.Gates(p, at);
        AccessibleDescription = string.Join(". ", rows.Select(r => $"{r.Title}: {(r.Ok is true ? "đạt" : r.Ok is false ? "không đạt" : "tùy giỏ")}. {r.Detail}"));
        Invalidate();
    }
    private static int TextHeight(string text, int width) => TextRenderer.MeasureText(text, Kit.Small, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
    private int Extra(PromotionsView.Gate row) => row.Kind == "window" ? this.S(56) : row.Kind == "uses" && promo?.MaxUses is not null ? this.S(46) : 0;
    private int RowHeight(PromotionsView.Gate row, int width) => this.S(24) + TextHeight(row.Detail, width - this.S(40)) + Extra(row) + this.S(16);
    internal int Measure(int width) => rows.Sum(r => RowHeight(r, width));
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var y = 0; var x = this.S(40); var w = Width - x;
        using var rail = new Pen(Ui.Line, this.S(2));
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i]; var h = RowHeight(row, Width);
            if (i < rows.Count - 1) g.DrawLine(rail, this.S(13), y + this.S(28), this.S(13), y + h);
            var tone = row.Ok is true ? Tone.Good : row.Ok is false ? Tone.Bad : Tone.Neutral; var d = this.S(26);
            using (var fill = new SolidBrush(Kit.Back(tone))) g.FillEllipse(fill, 0, y, d, d);
            Kit.Draw(g, row.Ok is true ? "✓" : row.Ok is false ? "✕" : "?", Kit.SmallStrong, new Rectangle(0, y, d, d), Kit.Ink(tone), TextFormatFlags.HorizontalCenter);
            Kit.Draw(g, row.Title, Kit.Strong, new Rectangle(x, y, w, this.S(24)), Ui.Ink);
            var th = TextHeight(row.Detail, w);
            TextRenderer.DrawText(g, row.Detail, Kit.Small, new Rectangle(x, y + this.S(24), w, th), row.Ok is false ? Kit.Ink(Tone.Bad) : Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            var area = new Rectangle(x, y + this.S(28) + th, Math.Min(w, this.S(560)), Extra(row));
            if (row.Kind == "window" && promo?.Current is { } v) Window(g, area, v);
            if (row.Kind == "uses" && promo is { MaxUses: { } max } p) Uses(g, area, p, max);
            y += h;
        }
    }
    /// <summary>The validity window on a line with today marked, so "not yet" and "too late" read at a glance.</summary>
    private void Window(Graphics g, Rectangle area, PromotionsView.Version v)
    {
        var lo = now < v.Starts ? now : v.Starts; var hi = now > v.Ends ? now : v.Ends; var span = Math.Max(1, (hi - lo).TotalSeconds);
        var left = area.Left + this.S(6); var width = area.Width - this.S(12);
        float X(DateTimeOffset t) => left + (float)((t - lo).TotalSeconds / span) * width;
        var line = area.Top + this.S(26);
        using (var track = new Pen(Ui.Line, this.S(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(track, left, line, left + width, line);
        var inside = now >= v.Starts && now < v.Ends;
        using (var segment = new Pen(inside ? Ui.Primary : Ui.ControlBorder, this.S(6)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(segment, X(v.Starts), line, Math.Max(X(v.Starts) + 1, X(v.Ends)), line);
        var mx = X(now); var d = this.S(12);
        using (var ring = new SolidBrush(Ui.Surface)) g.FillEllipse(ring, mx - d / 2f - this.S(2), line - d / 2f - this.S(2), d + this.S(4), d + this.S(4));
        using (var dot = new SolidBrush(Ui.Ink)) g.FillEllipse(dot, mx - d / 2f, line - d / 2f, d, d);
        var todayW = TextRenderer.MeasureText(g, "Hôm nay", Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width;
        Kit.Draw(g, "Hôm nay", Kit.SmallStrong, new Rectangle((int)Math.Clamp(mx - todayW / 2f, area.Left, area.Right - todayW), area.Top, todayW, this.S(18)), Ui.Ink);
        var from = "Từ " + PromotionsView.Date(v.Starts); var to = "Đến " + PromotionsView.Date(v.Ends);
        var fw = TextRenderer.MeasureText(g, from, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width; var tw = TextRenderer.MeasureText(g, to, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width;
        var fx = (int)Math.Clamp(X(v.Starts), area.Left, area.Right - fw); var tx = (int)Math.Clamp(X(v.Ends) - tw, area.Left, area.Right - tw);
        if (tx < fx + fw + this.S(8)) tx = Math.Min(area.Right - tw, fx + fw + this.S(8));
        Kit.Draw(g, from, Kit.Small, new Rectangle(fx, line + this.S(10), fw, this.S(20)), Ui.Muted);
        Kit.Draw(g, to, Kit.Small, new Rectangle(tx, line + this.S(10), tw, this.S(20)), Ui.Muted);
    }
    /// <summary>Uses of the whole code: used, held for orders not yet finished, and what is left, each written out.</summary>
    private void Uses(Graphics g, Rectangle area, PromotionsView.Promo p, int max)
    {
        var bar = new Rectangle(area.Left, area.Top + this.S(6), area.Width, this.S(8));
        using (var track = new SolidBrush(Ui.Line)) using (var path = FieldPaint.Shape(bar, this.S(4))) g.FillPath(track, path);
        var parts = new KitBar(max, (p.Used, PromotionsView.UsedColor), (p.Held, PromotionsView.HeldColor)).Lengths(bar.Width, this.S(3));
        var x = bar.Left;
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i] <= 0) continue; var width = Math.Min(parts[i], bar.Right - x); if (width <= 0) break;
            using var fill = new SolidBrush(i == 0 ? PromotionsView.UsedColor : PromotionsView.HeldColor); using var path = FieldPaint.Shape(new Rectangle(x, bar.Top, width, bar.Height), this.S(4)); g.FillPath(fill, path);
            x += width + this.S(2);
        }
        var lx = area.Left; var ly = bar.Bottom + this.S(8);
        foreach (var (label, value, color) in new[] { ("Đã dùng", p.Used, PromotionsView.UsedColor), ("Đang giữ", p.Held, PromotionsView.HeldColor) })
        {
            using (var dot = new SolidBrush(color)) g.FillEllipse(dot, lx, ly + this.S(6), this.S(8), this.S(8));
            var text = $"{label} {Kit.N(value)}"; var tw = TextRenderer.MeasureText(g, text, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width;
            Kit.Draw(g, text, Kit.Small, new Rectangle(lx + this.S(13), ly, tw, this.S(20)), Ui.Ink); lx += this.S(13) + tw + this.S(16);
        }
        var left = $"Còn {Kit.N(PromotionsView.Remaining(p))} / {Kit.N(max)}";
        Kit.Draw(g, left, Kit.SmallStrong, new Rectangle(lx, ly, Math.Max(0, area.Right - lx), this.S(20)), Ui.Ink, TextFormatFlags.Right);
    }
}

/// <summary>Every version of the code, newest first: what it changed from the one before, who made it and why.</summary>
internal sealed class VersionHistory : Control
{
    internal sealed record Item(int No, bool Current, DateTimeOffset? At, IReadOnlyList<string> Lines, string By, string Reason, int Used);
    private List<Item> items = []; private string footer = "";
    internal IReadOnlyList<Item> Items => items;
    internal string Footer => footer;
    internal VersionHistory() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.List; AccessibleName = "Lịch sử bản"; }
    internal void Set(PromotionsView.Promo p, bool outdated)
    {
        items = [];
        for (var i = 0; i < p.Versions.Count; i++)
        {
            var v = p.Versions[i]; var older = i + 1 < p.Versions.Count ? p.Versions[i + 1] : null;
            List<string> lines = older is not null ? PromotionsView.Diff(older, v) is { Count: > 0 } d ? d : ["Lập lại, không đổi nội dung."]
                : v.No == 1 ? PromotionsView.Summary(v) : ["Bản cũ nhất còn hiển thị: " + PromotionsView.Headline(v) + ", " + PromotionsView.Scope(v).ToLower(CultureInfo.GetCultureInfo("vi-VN"))];
            items.Add(new(v.No, i == 0, v.At, lines, v.By.Length > 0 ? v.By : "Không rõ người lập (dữ liệu khởi tạo)", v.Reason, v.Used));
        }
        footer = outdated ? "API bản cũ chưa trả lịch sử bản." : p.VersionCount > p.Versions.Count ? $"Còn {p.VersionCount - p.Versions.Count} bản cũ hơn không hiển thị." : "";
        AccessibleDescription = string.Join(". ", items.Take(4).Select(x => $"Bản {x.No}{(x.Current ? ", đang áp dụng" : "")}, {(x.At is { } at ? PromotionsView.When(at) : "chưa rõ thời điểm")}. {string.Join(". ", x.Lines)}. {x.By}")) + (footer.Length > 0 ? ". " + footer : "");
        Invalidate();
    }
    private string Who(Item x) => x.By + (x.Reason.Length > 0 ? $": “{x.Reason}”" : "") + $" · {Kit.N(x.Used)} lượt dùng ở bản này";
    private static int TextHeight(string text, Font font, int width) => TextRenderer.MeasureText(text, font, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
    private int ItemHeight(Item x, int width) { var inner = width - this.S(28); return this.S(26) + x.Lines.Sum(l => TextHeight(l, Kit.Small, inner)) + this.S(2) + TextHeight(Who(x), Kit.Small, inner) + this.S(16); }
    internal int Measure(int width) => (items.Count == 0 ? this.S(30) : items.Sum(x => ItemHeight(x, width))) + (footer.Length > 0 ? this.S(26) : 0);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var y = 0; var x0 = this.S(28); var inner = Width - x0;
        using var rail = new Pen(Ui.Line, this.S(2));
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i]; var h = ItemHeight(item, Width);
            if (i < items.Count - 1) g.DrawLine(rail, this.S(8), y + this.S(16), this.S(8), y + h + this.S(6));
            using (var dot = new SolidBrush(item.Current ? Ui.Primary : Ui.ControlBorder)) g.FillEllipse(dot, this.S(3), y + this.S(7), this.S(10), this.S(10));
            var title = "Bản " + item.No; var tw = TextRenderer.MeasureText(g, title, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix).Width;
            Kit.Draw(g, title, Kit.Strong, new Rectangle(x0, y, tw, this.S(24)), Ui.Ink);
            if (item.Current) Kit.Pill(g, this, "Đang áp dụng", Tone.Good, x0 + tw + this.S(8), y + this.S(12));
            var when = item.At is { } at ? PromotionsView.When(at) : "Chưa rõ thời điểm"; var ww = TextRenderer.MeasureText(g, when, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width;
            Kit.Draw(g, when, Kit.Small, new Rectangle(Width - ww - this.S(2), y, ww, this.S(24)), Ui.Muted);
            var ly = y + this.S(26);
            foreach (var line in item.Lines) { var lh = TextHeight(line, Kit.Small, inner); TextRenderer.DrawText(g, line, Kit.Small, new Rectangle(x0, ly, inner, lh), Ui.Ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix); ly += lh; }
            ly += this.S(2); var who = Who(item); var wh = TextHeight(who, Kit.Small, inner);
            TextRenderer.DrawText(g, who, Kit.Small, new Rectangle(x0, ly, inner, wh), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += h;
        }
        if (items.Count == 0 && footer.Length == 0) Kit.Draw(g, "Chưa có bản nào.", Kit.Small, new Rectangle(0, 0, Width, this.S(26)), Ui.Muted);
        if (footer.Length > 0) Kit.Draw(g, footer, Kit.Small, new Rectangle(x0, y, inner, this.S(24)), Ui.Muted);
    }
}
