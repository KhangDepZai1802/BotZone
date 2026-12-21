using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

internal sealed record CustomerRow(string Id, string Name, string Phone, string Email, bool Verified, long Credit, int Points, long Spend, string Tier, int Orders);

/// <summary>One thing that happened to a customer: an order, a balance or points entry, a return, a trade-in or a Care claim.</summary>
internal sealed record CustomerEvent(string Key, string Group, DateTimeOffset? At, string Title, string Code, string Line, string Amount, Tone AmountTone,
    string Pill, Tone PillTone, string OpenKind, string OpenId, string OpenText);

internal static class CustomerText
{
    internal static string Tier(string tier) => tier switch { "Platinum" => "Bạch kim", "Gold" => "Vàng", "Silver" => "Bạc", _ => "Thành viên" };
    internal static Tone TierTone(string tier) => tier switch { "Platinum" => Tone.Accent, "Gold" => Tone.Warn, "Silver" => Tone.Info, _ => Tone.Neutral };
    /// <summary>
    /// The server's own ladder (ReadService and CommerceService): net spend of 20, 50 and 100 million đồng makes Bạc, Vàng
    /// and Bạch kim, and each tier multiplies the points earned by 1.25, 1.5 and 2. Shown, never decided, here.
    /// </summary>
    internal static (long Floor, string Next, long At, string Multiplier) Ladder(long spend) => spend >= 100_000_000 ? (100_000_000, "", 0, "×2")
        : spend >= 50_000_000 ? (50_000_000, "Bạch kim", 100_000_000, "×1,5") : spend >= 20_000_000 ? (20_000_000, "Vàng", 50_000_000, "×1,25") : (0, "Bạc", 20_000_000, "×1");
    internal static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "?";
        var picked = words.Length == 1 ? words : words[^2..];
        return string.Concat(picked.Select(w => char.ToUpper(w[0], CultureInfo.GetCultureInfo("vi-VN"))));
    }
    internal static string Money(long value) => Ui.Money(value.ToString(CultureInfo.InvariantCulture));
    internal static string Signed(long value) => (value > 0 ? "+" : value < 0 ? "−" : "") + Money(Math.Abs(value));
    internal static string Points(long value, bool signed = false) => (signed && value > 0 ? "+" : value < 0 ? "−" : "") + Kit.N(Math.Abs(value)) + " điểm";
    internal static Tone StateTone(string state) => state switch
    {
        "rejected" or "cancelled" or "expired" or "failed" or "exception" or "returned" => Tone.Bad,
        "completed" or "closed" or "credited" or "repaired" or "replaced" or "refunded" or "delivered" => Tone.Good,
        "requested" or "pending" or "received" or "contact_pending" or "reconciliation" => Tone.Warn,
        _ => Tone.Info
    };
    internal static void Avatar(Graphics g, Control owner, Rectangle box, string name, string tier)
    {
        var tone = TierTone(tier);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(tone == Tone.Neutral ? Ui.Paper : Kit.Back(tone))) g.FillEllipse(fill, box);
        using (var ring = new Pen(tone == Tone.Neutral ? Ui.Line : Kit.Ink(tone), Math.Max(1f, owner.S(1.5f)))) g.DrawEllipse(ring, box);
        g.SmoothingMode = SmoothingMode.Default;
        using var font = new Font("Segoe UI Semibold", box.Height >= owner.S(48) ? 15f : 10f);
        TextRenderer.DrawText(g, Initials(name), font, box, tone == Tone.Neutral ? Ui.Muted : Kit.Ink(tone), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
}

/// <summary>The customers on the left: initials ringed in the tier colour, name and tier, then phone, orders and what the customer holds.</summary>
internal sealed class CustomerList(string name) : LedgerList<CustomerRow>(name, "Danh sách khách hàng")
{
    protected override string KeyOf(CustomerRow item) => item.Id;
    protected override int RowHeight => this.S(64);
    internal static string Holding(CustomerRow c) => c.Credit > 0 ? "Số dư " + CustomerText.Money(c.Credit) : c.Points > 0 ? CustomerText.Points(c.Points) : "";
    internal static string Second(CustomerRow c) => string.Join(" · ", new[] { c.Phone, c.Orders > 0 ? Kit.N(c.Orders) + " đơn" : "Chưa mua" }.Where(x => x.Length > 0));
    protected override string Spoken(CustomerRow c) => string.Join(", ", new[] { c.Name, "hạng " + CustomerText.Tier(c.Tier), Second(c), Holding(c) }.Where(x => x.Length > 0));
    /// <summary>Where the parts of a row go; the checks measure the same boxes.</summary>
    internal (Rectangle Avatar, Rectangle Name, Rectangle Second, Rectangle Right, Rectangle Pill) Parts(Rectangle row)
    {
        var avatar = new Rectangle(row.Left + this.S(14), row.Top + (row.Height - this.S(38)) / 2, this.S(38), this.S(38));
        var left = avatar.Right + this.S(12); var right = row.Right - this.S(12); var half = (row.Height - this.S(16)) / 2; var top = row.Top + this.S(8);
        var pill = this.S(92);
        return (avatar, Rectangle.FromLTRB(left, top, right - pill, top + half), Rectangle.FromLTRB(left, top + half, right, top + half * 2), Rectangle.FromLTRB(left, top + half, right, top + half * 2), Rectangle.FromLTRB(right - pill, top, right, top + half));
    }
    protected override void PaintRow(Graphics g, CustomerRow c, Rectangle row, bool chosen)
    {
        var p = Parts(row);
        CustomerText.Avatar(g, this, p.Avatar, c.Name, c.Tier);
        var tierWidth = Kit.Pill(g, this, CustomerText.Tier(c.Tier), CustomerText.TierTone(c.Tier), p.Pill.Right, p.Pill.Top + p.Pill.Height / 2, rightAligned: true);
        var nameRoom = Math.Max(0, p.Pill.Right - tierWidth - this.S(10) - p.Name.Left);
        Kit.Draw(g, c.Name, Kit.Strong, new Rectangle(p.Name.Left, p.Name.Top, nameRoom, p.Name.Height), Ui.Ink);
        var holding = Holding(c); var hw = Measure(g, holding, Kit.SmallStrong);
        if (c.Credit > 0 && hw + Measure(g, Second(c), Kit.Small) + this.S(12) > p.Second.Width) { holding = CustomerText.Money(c.Credit); hw = Measure(g, holding, Kit.SmallStrong); }
        if (hw > 0) Kit.Draw(g, holding, Kit.SmallStrong, new Rectangle(p.Right.Right - hw, p.Right.Top, hw, p.Right.Height), c.Credit > 0 ? Ui.Success : Ui.Ink, TextFormatFlags.Right);
        Kit.Draw(g, Second(c), Kit.Small, new Rectangle(p.Second.Left, p.Second.Top, Math.Max(0, p.Second.Width - (hw > 0 ? hw + this.S(12) : 0)), p.Second.Height), Ui.Muted);
    }
}

/// <summary>Everything that happened to one customer, newest first under day headings.</summary>
internal sealed class CustomerTimeline(string name) : LedgerList<CustomerEvent>(name, "Dòng thời gian của khách")
{
    protected override string KeyOf(CustomerEvent item) => item.Key;
    protected override int RowHeight => this.S(58);
    internal static DateTime Day(CustomerEvent e) => e.At?.ToOffset(TimeSpan.FromHours(7)).Date ?? DateTime.MinValue;
    protected override string? GroupOf(CustomerEvent item) => Day(item) == DateTime.MinValue ? "Chưa rõ ngày" : JournalText.Day(Day(item));
    protected override bool GroupIsToday(string head) => head.StartsWith("Hôm nay", StringComparison.Ordinal);
    protected override string GroupNote(string head, IReadOnlyList<CustomerEvent> rows) => Kit.N(rows.Count) + " việc";
    protected override string Spoken(CustomerEvent e) => string.Join(", ", new[] { e.Title, e.Code, e.Line, e.Amount, e.Pill, Kit.Moment(e.At) }.Where(x => x.Length > 0));
    internal (Rectangle Time, Rectangle Top, Rectangle Bottom, Rectangle Amount) Parts(Rectangle row)
    {
        var inner = Rectangle.FromLTRB(row.Left + this.S(14), row.Top + this.S(8), row.Right - this.S(12), row.Bottom - this.S(8));
        var time = this.S(46); var gap = this.S(12); var half = inner.Height / 2; var mid = inner.Left + time + gap;
        return (new Rectangle(inner.Left, inner.Top, time, half), Rectangle.FromLTRB(mid, inner.Top, inner.Right, inner.Top + half), Rectangle.FromLTRB(mid, inner.Top + half, inner.Right, inner.Bottom), Rectangle.FromLTRB(mid, inner.Top, inner.Right, inner.Top + half));
    }
    protected override void PaintRow(Graphics g, CustomerEvent e, Rectangle row, bool chosen)
    {
        var p = Parts(row);
        Kit.Draw(g, e.At is { } at ? at.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm", CultureInfo.InvariantCulture) : "", Kit.Small, p.Time, Ui.Muted);
        var amount = Measure(g, e.Amount, Kit.Strong);
        if (amount > 0) Kit.Draw(g, e.Amount, Kit.Strong, new Rectangle(p.Amount.Right - amount, p.Amount.Top, amount, p.Amount.Height), e.AmountTone == Tone.Neutral ? Ui.Ink : Kit.Ink(e.AmountTone), TextFormatFlags.Right);
        var room = p.Top.Width - (amount > 0 ? amount + this.S(14) : 0);
        var tw = Math.Min(Measure(g, e.Title, Kit.Strong), room);
        Kit.Draw(g, e.Title, Kit.Strong, new Rectangle(p.Top.Left, p.Top.Top, tw, p.Top.Height), Ui.Ink);
        var codeRoom = room - tw - this.S(10);
        if (e.Code.Length > 0 && codeRoom > this.S(40)) Kit.Draw(g, Kit.TrimCode(g, e.Code, Kit.Body, codeRoom), Kit.Body, new Rectangle(p.Top.Left + tw + this.S(10), p.Top.Top, codeRoom, p.Top.Height), Ui.Primary);
        var pill = 0;
        if (e.Pill.Length > 0) pill = Kit.Pill(g, this, e.Pill, e.PillTone, p.Bottom.Right, p.Bottom.Top + p.Bottom.Height / 2, rightAligned: true);
        Kit.Draw(g, e.Line, Kit.Small, new Rectangle(p.Bottom.Left, p.Bottom.Top, Math.Max(0, p.Bottom.Width - (pill > 0 ? pill + this.S(12) : 0)), p.Bottom.Height), Ui.Muted);
    }
}

/// <summary>Who the customer is, at the top of the profile: initials, name and tier, how to reach them, where they get deliveries, and the tier ladder.</summary>
internal sealed class CustomerHead : Control
{
    private string name = "", tier = "", contact = "", address = "", ladderLeft = "", ladderRight = "", figures = "";
    private bool noEmail, verified; private float progress; private Tone tone;
    internal CustomerHead(string name)
    {
        Name = name; BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Grouping;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    internal string Ladder => ladderLeft + (ladderRight.Length > 0 ? " · " + ladderRight : "");
    /// <summary>Short of height the head drops the address and carries the balance and points the tiles would show.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Compact { get; set { field = value; Invalidate(); } }
    /// <summary>Compact with the tiles shown: the second line keeps the ladder instead of repeating the balance and points.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool CarryFigures { get; set { field = value; Invalidate(); } } = true;
    /// <summary>Room kept free at the top right for a button laid over the head (the way back when the profile stands alone).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Reserve { get; set { field = value; Invalidate(); } }
    internal string Figures => figures;
    internal string Contact => contact;
    internal string Address => address;
    internal void Set(JsonElement customer, JsonElement balances, IReadOnlyList<JsonElement> addresses)
    {
        name = Ui.Text(customer, "display_name", "displayName", "name"); tier = Ui.Text(balances, "tier"); tone = CustomerText.TierTone(tier);
        verified = Ui.Text(customer, "email_verified", "emailVerified") is "True" or "true";
        noEmail = Ui.Text(customer, "email").Length == 0;
        contact = string.Join("  ·  ", new[] { Ui.Text(customer, "phone"), Ui.Text(customer, "email") }.Where(x => x.Length > 0));
        var main = addresses.FirstOrDefault(a => Ui.Text(a, "is_default") is "True" or "true");
        if (main.ValueKind != JsonValueKind.Object && addresses.Count > 0) main = addresses[0];
        address = main.ValueKind == JsonValueKind.Object
            ? "Giao tới " + string.Join(", ", new[] { "address_line", "ward", "province" }.Select(k => Ui.Text(main, k)).Where(x => x.Length > 0)) + (addresses.Count > 1 ? $"  ·  +{addresses.Count - 1} địa chỉ khác" : "")
            : "Chưa lưu địa chỉ giao hàng";
        var spend = long.TryParse(Ui.Text(balances, "net_spend_vnd"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) ? s : 0;
        var (floor, next, at, multiplier) = CustomerText.Ladder(spend);
        ladderLeft = $"Hạng {CustomerText.Tier(tier)} · tích điểm {multiplier} · đã chi {CustomerText.Money(spend)}";
        long L(string key) => long.TryParse(Ui.Text(balances, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        figures = $"Số dư {CustomerText.Money(L("credit_vnd"))} · {CustomerText.Points(L("balance_points"))} · tích điểm {multiplier}";
        ladderRight = next.Length == 0 ? "Hạng cao nhất" : $"còn {CustomerText.Money(at - spend)} để lên {next}";
        progress = next.Length == 0 ? 1f : Math.Clamp((float)(spend - floor) / Math.Max(1, at - floor), 0f, 1f);
        AccessibleName = name; AccessibleDescription = string.Join(". ", new[] { contact, noEmail ? "Chưa có email" : verified ? "Email đã xác minh" : "Email chưa xác minh", address, Ladder });
        Invalidate();
    }
    internal int Measure() => this.S(Compact ? 100 : 140);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        if (name.Length == 0) return;
        var pad = this.S(18);
        if (Compact) { PaintCompact(g, pad); return; }
        var avatar = new Rectangle(pad, this.S(16), this.S(56), this.S(56));
        CustomerText.Avatar(g, this, avatar, name, tier);
        var left = avatar.Right + this.S(16); var right = Width - pad - Reserve;
        using var title = new Font("Segoe UI Semibold", 15f);
        var tw = TextRenderer.MeasureText(g, name, title, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        var pillWidth = TextRenderer.MeasureText(g, CustomerText.Tier(tier), Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(24);
        var nameWidth = Math.Min(tw, Math.Max(0, right - left - pillWidth - this.S(10)));
        Kit.Draw(g, name, title, new Rectangle(left, this.S(12), nameWidth, this.S(32)), Ui.Ink);
        Kit.Pill(g, this, CustomerText.Tier(tier), tone, left + nameWidth + this.S(10), this.S(28));
        var cw = Math.Min(TextRenderer.MeasureText(g, contact, Kit.Body, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width, Math.Max(0, right - left - this.S(150)));
        Kit.Draw(g, contact, Kit.Body, new Rectangle(left, this.S(44), cw, this.S(24)), Ui.Ink);
        Kit.Draw(g, noEmail ? "· chưa có email" : verified ? "✓ Email đã xác minh" : "Email chưa xác minh", Kit.Small, new Rectangle(left + cw + this.S(10), this.S(45), Math.Max(0, right - left - cw - this.S(10)), this.S(22)), noEmail ? Ui.Muted : verified ? Ui.Success : Ui.Warning);
        Kit.Draw(g, address, Kit.Small, new Rectangle(left, this.S(68), right - left, this.S(22)), Ui.Muted);
        // The tier ladder: where the customer stands between this tier's floor and the next.
        right = Width - pad; var y = this.S(100);
        var rw = TextRenderer.MeasureText(g, ladderRight, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        Kit.Draw(g, ladderLeft, Kit.Small, new Rectangle(pad, y, Math.Max(0, right - pad - rw - this.S(12)), this.S(20)), Ui.Ink);
        Kit.Draw(g, ladderRight, Kit.Small, new Rectangle(right - rw, y, rw, this.S(20)), Ui.Muted, TextFormatFlags.Right);
        Track(g, new Rectangle(pad, y + this.S(24), right - pad, this.S(6)));
    }
    private void Track(Graphics g, Rectangle track)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var back = new SolidBrush(Ui.Paper)) using (var path = FieldPaint.Shape(track, track.Height / 2)) g.FillPath(back, path);
        var done = new Rectangle(track.Left, track.Top, Math.Max(track.Height, (int)(track.Width * progress)), track.Height);
        using (var fill = new SolidBrush(tone == Tone.Neutral ? Ui.ControlBorder : Kit.Ink(tone))) using (var path = FieldPaint.Shape(done, track.Height / 2)) g.FillPath(fill, path);
        g.SmoothingMode = SmoothingMode.Default;
    }
    private void PaintCompact(Graphics g, int pad)
    {
        var avatar = new Rectangle(pad, this.S(10), this.S(44), this.S(44));
        CustomerText.Avatar(g, this, avatar, name, tier);
        var left = avatar.Right + this.S(14); var right = Width - pad - Reserve;
        using var title = new Font("Segoe UI Semibold", 13.5f);
        var tw = TextRenderer.MeasureText(g, name, title, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        var pillWidth = TextRenderer.MeasureText(g, CustomerText.Tier(tier), Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(24);
        var nameWidth = Math.Min(tw, Math.Max(0, right - left - pillWidth - this.S(10)));
        Kit.Draw(g, name, title, new Rectangle(left, this.S(6), nameWidth, this.S(28)), Ui.Ink);
        Kit.Pill(g, this, CustomerText.Tier(tier), tone, left + nameWidth + this.S(10), this.S(20));
        var mark = noEmail ? "· chưa có email" : verified ? "✓" : "· email chưa xác minh";
        var mw = TextRenderer.MeasureText(g, mark, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        var cw = Math.Min(TextRenderer.MeasureText(g, contact, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width, Math.Max(0, right - left - mw - this.S(8)));
        Kit.Draw(g, contact, Kit.Small, new Rectangle(left, this.S(34), cw, this.S(20)), Ui.Ink);
        Kit.Draw(g, mark, Kit.Small, new Rectangle(left + cw + this.S(6), this.S(34), mw, this.S(20)), noEmail ? Ui.Muted : verified ? Ui.Success : Ui.Warning);
        right = Width - pad; var y = this.S(64);
        var rw = TextRenderer.MeasureText(g, ladderRight, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        Kit.Draw(g, CarryFigures ? figures : ladderLeft, CarryFigures ? Kit.SmallStrong : Kit.Small, new Rectangle(pad, y, Math.Max(0, right - pad - rw - this.S(12)), this.S(20)), Ui.Ink);
        Kit.Draw(g, ladderRight, Kit.Small, new Rectangle(right - rw, y, rw, this.S(20)), Ui.Muted, TextFormatFlags.Right);
        Track(g, new Rectangle(pad, y + this.S(24), right - pad, this.S(5)));
    }
}

/// <summary>
/// Module 11 · Khách hàng (D107). The customers on the left, sorted by what they have spent; the profile of the chosen one
/// on the right: who they are and their tier, what they hold (balance, points), and one timeline of everything that
/// happened to them: orders, balance and points entries, returns, trade-ins and Care claims, each with the order code
/// instead of an id. Nothing here writes. Below 860 points the list stands alone and Enter opens the profile.
/// </summary>
internal sealed class CustomersView : WorkspacePage
{
    private readonly Func<string, string, Task> openRecord;
    private readonly Func<string, bool> canOpen;
    private readonly SearchField search = new("customerSearch", "Tìm tên, số điện thoại, email");
    private readonly Card listCard = new() { Name = "customerListCard", Title = "Khách hàng" };
    private readonly SegmentTabs filters = new() { Name = "customerFilter", AccessibleName = "Lọc khách hàng", BackColor = Ui.Surface };
    private readonly CustomerList list = new("customerList");
    private readonly EmptyPanel listEmpty = new("customerListEmpty");
    private readonly Card profile = new() { Name = "customerProfile" };
    private readonly Button back;
    private readonly CustomerHead head = new("customerHead");
    private readonly StatStrip tiles = new() { Name = "customerTiles" };
    private readonly StatTile creditTile, pointsTile, ordersTile, careTile;
    private readonly SegmentTabs groups = new() { Name = "customerTimelineFilter", AccessibleName = "Lọc dòng thời gian", BackColor = Ui.Surface };
    private readonly Label timelineTitle = Kit.Text("Dòng thời gian", Kit.Section);
    private readonly CustomerTimeline timeline = new("customerTimeline");
    private readonly EmptyPanel timelineEmpty = new("customerTimelineEmpty");
    private readonly EmptyPanel profileEmpty = new("customerProfileEmpty");
    private readonly Label footNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Button open, order;
    /// <summary>Set by the main window: starts an order for the customer shown (D157).</summary>
    internal Func<string, Task>? CreateOrder;
    private readonly System.Windows.Forms.Timer typing = new() { Interval = 350 }, picking = new() { Interval = 180 };
    private List<CustomerRow> rows = [];
    private List<CustomerEvent> events = [];
    private CancellationTokenSource? profileRead;
    private string filter = "all", group = "all", shownId = "", sentQuery = "";
    private bool truncated, stacked, detailOpen, loadingProfile, disposing;

    public CustomersView(ApiClient api, Func<string, string, Task> openRecord, Func<string, bool> canOpen) : base(api, "Khách hàng")
    {
        this.openRecord = openRecord; this.canOpen = canOpen;
        Subtitle = "Số dư mua hàng, điểm, hạng và mọi việc của từng khách: đơn, trả hàng, thu cũ, BotZone Care.";
        AddAction(new FixedHost(search, 340, 38, share: .3f) { Name = "customerSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, text, spoken) in new[] { ("all", "Tất cả", "Mọi khách"), ("withCredit", "Số dư", "Khách có số dư mua hàng"), ("withPoints", "Điểm", "Khách có điểm thưởng"), ("noOrders", "Chưa mua", "Khách chưa mua đơn nào") }) filters.Add(key, text).Spoken = spoken;
        filters.Select("all", false);
        filters.Changed += key => { filter = key; Show(list.Current?.Id); };
        list.Picked += c => { if (!stacked) { picking.Stop(); picking.Start(); } };
        list.Opened += c => { if (stacked) { detailOpen = true; Rearrange(); _ = LoadProfileAsync(c.Id); } else { picking.Stop(); _ = LoadProfileAsync(c.Id); timeline.Focus(); } };
        picking.Tick += async (_, _) => { picking.Stop(); if (list.Current is { } c && c.Id != shownId) await LoadProfileAsync(c.Id); };
        listCard.SetBody(new Panel { BackColor = Ui.Surface }).Controls.AddRange([filters, list, listEmpty]);
        listCard.Layout += (_, _) => ArrangeList();
        back = Ui.Button("← Khách hàng", (_, _) => { detailOpen = false; Rearrange(); list.Focus(); }); back.Name = "customerBack";
        creditTile = tiles.Add("customerCreditTile", "Số dư mua hàng", () => Pick("credit"));
        pointsTile = tiles.Add("customerPointsTile", "Điểm thưởng", () => Pick("points"));
        ordersTile = tiles.Add("customerOrdersTile", "Đơn hàng", () => Pick("orders"));
        careTile = tiles.Add("customerCareTile", "Hậu mãi", () => Pick("care"));
        foreach (var (key, text) in new[] { ("all", "Tất cả"), ("orders", "Đơn hàng"), ("credit", "Số dư"), ("points", "Điểm"), ("care", "Hậu mãi") }) groups.Add(key, text);
        groups.Select("all", false);
        groups.Changed += key => { group = key; FillTimeline(timeline.Current?.Key); };
        timeline.Picked += _ => Describe();
        timeline.Opened += async e => await OpenAsync(e);
        open = Ui.Button("Mở", async (_, _) => { if (timeline.Current is { } e) await OpenAsync(e); }, true); open.Name = "customerOpen";
        order = Ui.Button("Đặt hàng cho khách", async (_, _) => { if (CreateOrder is { } go && shownId.Length > 0) await go(shownId); }); order.Name = "customerCreateOrder";
        profile.Controls.AddRange([back, head, tiles, timelineTitle, groups, timeline, timelineEmpty, footNote, order, open, profileEmpty]);
        profile.Layout += (_, _) => ArrangeProfile();
        profileEmpty.Set("Chọn một khách", "Hồ sơ, số dư, điểm và dòng thời gian của khách hiện ở đây.");
        Controls.AddRange([listCard, profile]);
        search.Box.TextChanged += (_, _) => { typing.Stop(); typing.Start(); };
        search.Submitted += async () => { typing.Stop(); await RefreshAsync(); };
        typing.Tick += async (_, _) => { typing.Stop(); if (search.Box.Text.Trim() != sentQuery) await RefreshAsync(); };
        ShowProfile(false);
    }

    internal override Control? FirstFocus => search.Box;
    internal IReadOnlyList<CustomerRow> Rows => rows;
    internal IReadOnlyList<CustomerEvent> TimelineEvents => events;
    internal string ShownId => shownId;
    internal bool LoadingProfile => loadingProfile;
    internal bool Stacked => stacked;

    public override Task RefreshAsync()
    {
        var query = search.Box.Text.Trim(); sentQuery = query;
        return LoadLatestAsync(async token =>
        {
            var cut = false;
            var all = await Kit.AllRows(Api, "customers", query, 10, token, t => cut = t);
            return (all, cut);
        }, data =>
        {
            truncated = data.cut;
            rows = data.all.Select(Row).OrderByDescending(c => c.Spend).ThenByDescending(c => c.Orders).ThenBy(c => c.Name, StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), true)).ToList();
            listCard.Note = truncated ? "đã tải 1.000 khách đầu · gõ để tìm thêm" : "xếp theo chi tiêu";
            Status.Text = rows.Count == 0 ? "" : $"{Kit.N(rows.Count)} khách" + (query.Length > 0 ? $" khớp “{query}”" : "") + " · đọc lúc " + DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            Show(shownId.Length > 0 ? shownId : null);
            if (!stacked && list.Current is { } first && first.Id != shownId && !loadingProfile) _ = LoadProfileAsync(first.Id);
            else if (shownId.Length > 0 && !loadingProfile) _ = LoadProfileAsync(shownId, quiet: true);
            Rearrange();
        });
    }
    private IEnumerable<(string Key, int Count)> Counts() => [("all", rows.Count), ("withCredit", rows.Count(c => c.Credit > 0)), ("withPoints", rows.Count(c => c.Points > 0)), ("noOrders", rows.Count(c => c.Orders == 0))];
    private static CustomerRow Row(JsonElement r)
    {
        static long L(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        return new(Ui.Text(r, "id", "user_id"), Ui.Text(r, "display_name", "displayName", "name"), Ui.Text(r, "phone"), Ui.Text(r, "email"), Ui.Text(r, "email_verified") is "True" or "true",
            L(r, "credit_vnd"), Kit.Int(r, "balance_points"), L(r, "net_spend_vnd"), Ui.Text(r, "tier"), Kit.Int(r, "order_count"));
    }
    private void Show(string? keep)
    {
        var shown = rows.Where(c => filter switch { "withCredit" => c.Credit > 0, "withPoints" => c.Points > 0, "noOrders" => c.Orders == 0, _ => true }).ToList();
        list.Fill(shown, keep);
        var none = shown.Count == 0;
        listEmpty.Visible = none; list.Visible = !none;
        if (none) listEmpty.Set(rows.Count == 0 ? (sentQuery.Length > 0 ? "Không có khách khớp" : "Chưa có khách hàng") : "Không có khách trong nhóm này",
            rows.Count == 0 && sentQuery.Length > 0 ? $"Không tìm thấy “{sentQuery}” trong tên, số điện thoại hay email." : "Chọn Tất cả để xem mọi khách.",
            rows.Count == 0 && sentQuery.Length > 0 ? "Xóa từ khóa" : filter != "all" ? "Tất cả" : "", () => { if (filter != "all") filters.Select("all"); else search.Box.Clear(); });
        ArrangeList();
    }

    /// <summary>Opens a customer from another page (a trade-in, the journal): chosen in the list when it is there, read directly when not.</summary>
    internal async Task FocusAsync(string id)
    {
        if (!HasLoaded) await RefreshAsync();
        if (IsDisposed) return;
        if (filter != "all" && rows.Any(c => c.Id == id) && !list.Items.Any(c => c.Id == id)) filters.Select("all");
        list.SelectKey(id);
        if (stacked) { detailOpen = true; Rearrange(); }
        await LoadProfileAsync(id);
    }

    private async Task LoadProfileAsync(string id, bool quiet = false)
    {
        profileRead?.Cancel(); profileRead?.Dispose(); profileRead = new(); var token = profileRead.Token;
        loadingProfile = true;
        if (!quiet) footNote.Text = "Đang tải hồ sơ…";
        try
        {
            var data = await Api.GetAsync<JsonElement>("api/admin/customers/" + Uri.EscapeDataString(id), token);
            if (IsDisposed || token.IsCancellationRequested) return;
            var same = id == shownId;
            shownId = id;
            Apply(data, same ? timeline.Current?.Key : null);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (IsDisposed || token.IsCancellationRequested) return;
            if (shownId != id) { ShowProfile(false); profileEmpty.Set("Chưa mở được hồ sơ", Ui.Error(ex), "Thử lại", () => _ = LoadProfileAsync(id)); }
            else footNote.Text = "Chưa cập nhật được: " + Ui.Error(ex);
        }
        finally { if (!token.IsCancellationRequested) loadingProfile = false; }
    }

    private void Apply(JsonElement data, string? keep)
    {
        var customer = data.GetProperty("customer"); var balances = data.GetProperty("balances");
        head.Set(customer, balances, Ui.Rows(data, "addresses"));
        long L(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        var credit = L(balances, "credit_vnd"); var heldCredit = L(balances, "held_credit_vnd");
        var points = L(balances, "balance_points"); var heldPoints = L(balances, "held_points");
        var orders = Ui.Rows(data, "orders"); var orderCount = Kit.Int(balances, "order_count");
        var open = orders.Count(o => Ui.Text(o, "order_status") is "pending" or "confirmed" or "handed_off" or "in_transit" or "reconciliation");
        var returns = Ui.Rows(data, "returns"); var trades = Ui.Rows(data, "tradeIns"); var claims = Ui.Rows(data, "claims");
        creditTile.Set(CustomerText.Money(credit), heldCredit > 0 ? CustomerText.Money(heldCredit) + " đang giữ cho đơn chờ" : "Không có khoản đang giữ", credit > 0 ? Tone.Good : Tone.Neutral);
        pointsTile.Set(Kit.N(points), heldPoints > 0 ? CustomerText.Points(heldPoints) + " đang giữ" : "Không có điểm đang giữ", points > 0 ? Tone.Accent : Tone.Neutral);
        ordersTile.Set(Kit.N(orderCount), open > 0 ? $"{Kit.N(open)} đơn đang xử lý" : "Không có đơn đang xử lý", open > 0 ? Tone.Warn : Tone.Neutral);
        careTile.Set(Kit.N(returns.Count + trades.Count + claims.Count), $"{Kit.N(returns.Count)} trả hàng · {Kit.N(trades.Count)} thu cũ · {Kit.N(claims.Count)} Care");
        events = BuildEvents(data);
        groups.SetCount("all", events.Count); foreach (var key in new[] { "orders", "credit", "points", "care" }) groups.SetCount(key, events.Count(e => e.Group == key));
        var limit = Kit.Int(data, "historyLimit");
        var read = Kit.When(data, "readAt") is { } at ? "Đọc lúc " + at.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm", CultureInfo.InvariantCulture) : "";
        var capped = limit > 0 && new[] { "creditEntries", "loyaltyEntries", "returns", "tradeIns", "claims" }.Any(k => Ui.Rows(data, k).Count >= limit);
        footNote.Text = string.Join(" · ", new[] { orderCount > orders.Count ? $"{Kit.N(orders.Count)} đơn gần nhất trên {Kit.N(orderCount)}" : "", capped ? $"mỗi loại tối đa {Kit.N(limit)} dòng" : "", read }.Where(x => x.Length > 0));
        FillTimeline(keep);
        ShowProfile(true);
    }

    /// <summary>One list of what happened, newest first. Order ids become order codes; an order beyond the newest ones read keeps a short id.</summary>
    private static List<CustomerEvent> BuildEvents(JsonElement data)
    {
        var list = new List<CustomerEvent>();
        var codes = Ui.Rows(data, "orders").GroupBy(o => Ui.Text(o, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "order_no"));
        string Code(string orderId) => orderId.Length == 0 ? "" : codes.TryGetValue(orderId, out var code) && code.Length > 0 ? code : "Đơn #" + Kit.ShortId(orderId);
        long L(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        foreach (var o in Ui.Rows(data, "orders"))
        {
            var state = Ui.Text(o, "order_status");
            list.Add(new("o:" + Ui.Text(o, "id"), "orders", Kit.When(o, "created_at"), "Đặt đơn", Ui.Text(o, "order_no"), OrderPreview.Payment(Ui.Text(o, "payment_method")),
                Ui.Money(Ui.Text(o, "total_vnd")), Tone.Neutral, OrderPreview.Label(state), OrderPreview.ToneOf(state), "order", Ui.Text(o, "id"), "Mở đơn"));
        }
        foreach (var c in Ui.Rows(data, "creditEntries"))
        {
            var kind = Ui.Text(c, "kind"); var delta = L(c, "delta_vnd"); var order = Ui.Text(c, "order_id");
            var (title, line) = kind switch
            {
                "trade_in" => ("Cộng số dư từ thu cũ", "Giá thu máy cũ vào số dư mua hàng"),
                "spend" => ("Dùng số dư mua hàng", "Trừ khi thanh toán đơn"),
                "refund" => ("Hoàn vào số dư", "Tiền hoàn trả về số dư mua hàng"),
                _ => ("Số dư mua hàng", ModuleView.ValueLabel("kind", kind))
            };
            list.Add(new("c:" + Ui.Text(c, "id"), "credit", Kit.When(c, "created_at"), title, Code(order), line, CustomerText.Signed(delta), delta > 0 ? Tone.Good : Tone.Neutral, "", Tone.Neutral,
                order.Length > 0 ? "order" : "", order, order.Length > 0 ? "Mở đơn" : ""));
        }
        foreach (var p in Ui.Rows(data, "loyaltyEntries"))
        {
            var kind = Ui.Text(p, "kind"); var delta = L(p, "delta"); var order = Ui.Text(p, "order_id");
            var title = kind switch { "earn" => "Tích điểm", "redeem" => "Đổi điểm", "restore" => "Hoàn lại điểm", "reverse" => "Thu hồi điểm", _ => "Điểm thưởng" };
            var line = kind switch { "earn" => "Điểm của đơn đã hoàn tất", "redeem" => "Dùng điểm giảm tiền đơn", "restore" => "Trả lại điểm đã dùng", "reverse" => "Trừ điểm khi hàng bị trả", _ => "" };
            list.Add(new("p:" + Ui.Text(p, "id"), "points", Kit.When(p, "created_at"), title, Code(order), line, CustomerText.Points(delta, true), delta > 0 ? Tone.Accent : Tone.Neutral, "", Tone.Neutral,
                order.Length > 0 ? "order" : "", order, order.Length > 0 ? "Mở đơn" : ""));
        }
        foreach (var r in Ui.Rows(data, "returns"))
        {
            var state = Ui.Text(r, "state", "status");
            list.Add(new("r:" + Ui.Text(r, "id"), "care", Kit.When(r, "created_at"), "Yêu cầu trả hàng", Code(Ui.Text(r, "order_id")), ReturnsView.ReasonLabel(Ui.Text(r, "reason")), "", Tone.Neutral,
                ModuleView.ValueLabel("state", state), CustomerText.StateTone(state), "returns", Ui.Text(r, "id"), "Mở hồ sơ trả hàng"));
        }
        foreach (var t in Ui.Rows(data, "tradeIns"))
        {
            var state = Ui.Text(t, "state", "status"); var note = Ui.Text(t, "note");
            list.Add(new("t:" + Ui.Text(t, "id"), "care", Kit.When(t, "created_at"), "Thu cũ", "hồ sơ " + Kit.ShortId(Ui.Text(t, "id")), TradeLabels.Method(Ui.Text(t, "reception_method")) + (note.Length > 0 ? " · " + note.ReplaceLineEndings(" ") : ""), "", Tone.Neutral,
                TradeLabels.ItemState(state), CustomerText.StateTone(state), "trade_ins", Ui.Text(t, "id"), "Mở hồ sơ thu cũ"));
        }
        foreach (var w in Ui.Rows(data, "claims"))
        {
            var state = Ui.Text(w, "state", "status"); var damage = CareView.DamageLabel(Ui.Text(w, "damage_kind")); var description = Ui.Text(w, "description").ReplaceLineEndings(" ");
            list.Add(new("w:" + Ui.Text(w, "id"), "care", Kit.When(w, "created_at"), "BotZone Care", Code(Ui.Text(w, "order_id")),
                string.Join(" · ", new[] { damage.Length > 0 ? char.ToUpper(damage[0], CultureInfo.GetCultureInfo("vi-VN")) + damage[1..] : "", description }.Where(x => x.Length > 0)), "", Tone.Neutral,
                ModuleView.ValueLabel("state", state), CustomerText.StateTone(state), "warranty", Ui.Text(w, "id"), "Mở hồ sơ Care"));
        }
        return list.OrderByDescending(e => e.At ?? DateTimeOffset.MinValue).ThenBy(e => e.Key, StringComparer.Ordinal).ToList();
    }

    private void Pick(string key) { groups.Select(key); timeline.Focus(); }
    private void FillTimeline(string? keep)
    {
        var shown = events.Where(e => group == "all" || e.Group == group).ToList();
        timeline.Fill(shown, keep);
        foreach (var (tile, key) in new[] { (creditTile, "credit"), (pointsTile, "points"), (ordersTile, "orders"), (careTile, "care") }) tile.Selected = group == key;
        var none = shown.Count == 0;
        timeline.Visible = !none; timelineEmpty.Visible = none && events.Count >= 0 && shownId.Length > 0;
        if (none) timelineEmpty.Set(group == "all" ? "Chưa có việc nào" : "Không có việc trong nhóm này", group == "all" ? "Khách chưa đặt đơn hay gửi yêu cầu nào." : "Chọn Tất cả để xem mọi việc của khách.", group == "all" ? "" : "Tất cả", () => groups.Select("all"));
        Describe(); ArrangeProfile();
    }
    private void Describe()
    {
        var e = timeline.Current;
        var can = e is { OpenKind.Length: > 0 } && (e.OpenKind == "order" || canOpen(e.OpenKind));
        open.Visible = e is { OpenKind.Length: > 0 };
        open.Enabled = can;
        open.Text = open.AccessibleName = e is null ? "Mở" : e.OpenKind == "order" ? "Mở đơn " + (e.Code.Length > 26 ? e.Code[..10] + "…" + e.Code[^12..] : e.Code) : can ? e.OpenText : e.OpenText + " (trang bạn không được mở)";
        ArrangeProfile();
    }
    private async Task OpenAsync(CustomerEvent e)
    {
        if (e.OpenKind.Length == 0) return;
        try
        {
            if (e.OpenKind == "order") { using var form = new OrderDetailForm(Api, e.OpenId); await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
            else if (canOpen(e.OpenKind)) await openRecord(e.OpenKind, e.OpenId);
        }
        catch (Exception ex) { if (!IsDisposed) Ui.ShowError(FindForm(), ex); }
    }
    private void ShowProfile(bool on)
    {
        foreach (var c in new Control[] { head, tiles, timelineTitle, groups, timeline, footNote, open }) c.Visible = on;
        order.Visible = on && CreateOrder is not null;
        if (on) { timelineEmpty.Visible = timeline.Items.Count == 0; timeline.Visible = !timelineEmpty.Visible; } else timelineEmpty.Visible = false;
        profileEmpty.Visible = !on;
        if (on) Describe();
        ArrangeProfile();
    }

    protected override void Arrange(Rectangle area)
    {
        var width = this.Logical(area.Width); var gap = this.S(Compact ? 8 : 14);
        var was = stacked; stacked = width < 860;
        if (was && !stacked) detailOpen = false;
        back.Visible = stacked;
        var listWidth = stacked ? area.Width : this.S(width >= 1200 ? 460 : width >= 950 ? 380 : 360);
        listCard.Visible = !stacked || !detailOpen; profile.Visible = !stacked || detailOpen;
        listCard.SetBounds(area.Left, area.Top, listWidth, area.Height);
        if (stacked) profile.SetBounds(area.Left, area.Top, area.Width, area.Height);
        else profile.SetBounds(area.Left + listWidth + gap, area.Top, area.Width - listWidth - gap, area.Height);
        ArrangeList(); ArrangeProfile();
    }
    private void ArrangeList()
    {
        if (listCard.Controls.Count == 0 || listCard.Controls[0] is not Panel body) return;
        var w = body.Width; var tabs = this.S(36);
        var room = Math.Max(0, w - this.S(20));
        foreach (var (key, count) in Counts()) filters.SetCount(key, count, truncated);
        // The page status already says how many customers there are, so "Tất cả" gives up its count first.
        if (filters.PreferredWidth > room) filters.SetCount("all", null);
        if (filters.PreferredWidth > room) foreach (var (key, _) in Counts()) filters.SetCount(key, null);
        filters.SetBounds(this.S(10), 0, Math.Max(0, w - this.S(20)), tabs);
        var top = tabs + this.S(8);
        list.SetBounds(0, top, w, Math.Max(0, body.Height - top));
        listEmpty.Bounds = list.Bounds;
    }
    private void ArrangeProfile()
    {
        if (profile.Width < 60 || profile.Height < 60) return;
        var pad = this.S(4); var inner = Rectangle.FromLTRB(pad, this.S(6), profile.Width - pad, profile.Height - this.S(6));
        var y = inner.Top;
        // Standing alone, the way back sits at the top right, over the empty end of the name row, so the timeline keeps its room.
        if (stacked) { var size = Kit.Fit(back); back.SetBounds(inner.Right - this.S(14) - size.Width, y + this.S(8), size.Width, size.Height); back.BringToFront(); head.Reserve = size.Width + this.S(16); }
        else head.Reserve = 0;
        profileEmpty.SetBounds(inner.Left, y, inner.Width, Math.Max(0, inner.Bottom - y));
        if (!head.Visible) return;
        // Short of height (1366×768 at 125 %), the head carries the figures and the tiles give their room to the timeline.
        var logical = this.Logical(profile.Height); var tight = logical < 520; var short_ = logical < 700;
        head.Compact = short_; head.CarryFigures = tight;
        head.SetBounds(inner.Left, y, inner.Width, head.Measure()); y += head.Height + this.S(4);
        tiles.Visible = !tight;
        if (!tight)
        {
            var tileHeight = tiles.PreferredHeight(short_);
            foreach (var t in tiles.Tiles) t.Compact = short_;
            tiles.SetBounds(inner.Left + this.S(14), y, inner.Width - this.S(28), tileHeight); y += tileHeight + this.S(short_ ? 8 : 14);
        }
        var title = TextRenderer.MeasureText(timelineTitle.Text, Kit.Section, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(12);
        var tabs = new Size(groups.PreferredWidth, this.S(36));
        var room = inner.Width - this.S(28);
        // The title gives way rather than push the tabs onto a row of their own.
        timelineTitle.Visible = !tight && title + this.S(12) + tabs.Width <= room;
        if (!timelineTitle.Visible) { groups.SetBounds(inner.Left + this.S(14), y, Math.Min(tabs.Width, room), tabs.Height); y += this.S(40); }
        else if (title + this.S(12) + tabs.Width <= room)
        {
            timelineTitle.SetBounds(inner.Left + this.S(18), y, title, this.S(36));
            groups.SetBounds(inner.Right - this.S(14) - tabs.Width, y, tabs.Width, tabs.Height); y += this.S(40);
        }
        else
        {
            timelineTitle.SetBounds(inner.Left + this.S(18), y, title, this.S(30)); y += this.S(32);
            groups.SetBounds(inner.Left + this.S(14), y, Math.Min(tabs.Width, room), tabs.Height); y += this.S(40);
        }
        var foot = this.S(52);
        var size2 = open.Visible ? Kit.Fit(open) : Size.Empty;
        var footTop = inner.Bottom - foot;
        open.SetBounds(inner.Right - this.S(14) - size2.Width, footTop + (foot - size2.Height) / 2, size2.Width, size2.Height);
        var taken = size2.Width > 0 ? size2.Width + this.S(12) : 0;
        if (order.Visible) { var s = Kit.Fit(order); order.SetBounds(inner.Right - this.S(14) - taken - s.Width, footTop + (foot - s.Height) / 2, s.Width, s.Height); taken += s.Width + this.S(12); }
        footNote.SetBounds(inner.Left + this.S(18), footTop, Math.Max(0, inner.Width - this.S(36) - taken), foot);
        footNote.TextAlign = ContentAlignment.MiddleLeft;
        timeline.SetBounds(inner.Left, y, inner.Width, Math.Max(0, footTop - y));
        timelineEmpty.Bounds = timeline.Bounds;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == Keys.Escape && stacked && detailOpen) { detailOpen = false; Rearrange(); list.Focus(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed)
    {
        if (managed && !disposing) { disposing = true; typing.Stop(); typing.Dispose(); picking.Stop(); picking.Dispose(); profileRead?.Cancel(); profileRead?.Dispose(); }
        base.Dispose(managed);
    }
}
