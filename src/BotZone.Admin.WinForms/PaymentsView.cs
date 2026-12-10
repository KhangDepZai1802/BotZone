using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>One simulated payment attempt, with the order facts the list can show without reading the order.
/// Status "unstarted" is an order that can take money but has no attempt waiting yet (Id "order:" + order id):
/// recording it starts the attempt first. Earlier counts the attempts it already had, which all came to nothing.</summary>
internal sealed record PaymentAttempt(string Id, string OrderNo, string OrderId, string Method, string Status, long Amount, DateTimeOffset? Created, string OrderStatus, long OrderTotal, string CustomerId, int Earlier = 0)
{
    internal const string OrderPrefix = "order:";
    internal bool Unstarted => Status == "unstarted";
    internal bool Open => Status is "pending" or "unstarted";
    internal static long Money(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    /// <summary>An order with nothing waiting, as a row: the amount is the one start_payment will ask for.</summary>
    internal static PaymentAttempt? FromOrder(JsonElement detail)
    {
        if (!detail.TryGetProperty("order", out var order) || order.ValueKind != JsonValueKind.Object) return null;
        var method = Ui.Text(order, "payment_method");
        var attempts = Ui.Rows(detail, "attempts");
        // The checks start_payment and record_payment make, so a row only appears when both will take it.
        if (method is not ("cod" or "banking") || Ui.Text(order, "order_status") is not ("pending" or "confirmed" or "handed_off")) return null;
        if (method == "cod" && Ui.Text(order, "delivered_at").Length == 0) return null;
        if (attempts.Any(x => Ui.Text(x, "status") == "pending") || Ui.Rows(detail, "receipts").Any(x => Ui.Text(x, "tender_kind") == "cash_demo")) return null;
        var amount = Ui.Rows(detail, "units").DistinctBy(x => Ui.Text(x, "id")).Sum(x => Money(x, "cash_planned_vnd"));
        if (amount <= 0) return null;
        // Waiting since it could first be collected, or since the last try came to nothing.
        var since = new[] { method == "cod" ? Kit.When(order, "delivered_at") : Kit.When(order, "created_at") }.Concat(attempts.Select(x => Kit.When(x, "created_at"))).Max();
        var id = Ui.Text(order, "id");
        return new(OrderPrefix + id, Ui.Text(order, "order_no"), id, method, "unstarted", amount, since, Ui.Text(order, "order_status"), Money(order, "total_vnd"), Ui.Text(order, "customer_id"), attempts.Count);
    }
    internal static PaymentAttempt Read(JsonElement row, IReadOnlyDictionary<string, JsonElement> orders)
    {
        var no = Ui.Text(row, "order_no");
        var found = orders.TryGetValue(no, out var order);
        return new(Ui.Text(row, "id"), no, found ? Ui.Text(order, "id") : "", Ui.Text(row, "method"), Ui.Text(row, "status"), Money(row, "requested_amount_vnd"), Kit.When(row, "created_at"),
            found ? Ui.Text(order, "order_status") : "", found ? Money(order, "total_vnd") : 0, found ? Ui.Text(order, "customer_id") : "");
    }
    internal string MethodLabel => PaymentsView.MethodLabel(Method);
    internal string AmountText => Kit.N(Amount) + " ₫";
}

/// <summary>Fixed reminder in the page header that nothing here moves real money.</summary>
internal sealed class DemoBadge : Control
{
    private readonly string whole;
    internal DemoBadge(string text)
    {
        Name = "demoBadge"; Text = whole = text; AccessibleName = text; AccessibleRole = AccessibleRole.StaticText; TabStop = false; BackColor = Ui.Paper;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    /// <summary>On a narrow page the badge says only "Mô phỏng", so a long page title keeps its words; it is still read in full.</summary>
    internal void SetBrief(bool brief) => Text = brief ? whole.Split(" · ")[0] : whole;
    public override Size GetPreferredSize(Size proposedSize) => new(TextRenderer.MeasureText(Text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(40), this.S(32));
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(8)))
        {
            using var fill = new SolidBrush(Kit.Back(Tone.Warn)); g.FillPath(fill, path);
            using var edge = new Pen(Motion.Blend(Kit.Back(Tone.Warn), Ui.Warning, .3)); g.DrawPath(edge, path);
        }
        var dot = this.S(8);
        using (var mark = new SolidBrush(Ui.Warning)) g.FillEllipse(mark, this.S(13), (Height - dot) / 2, dot, dot);
        Kit.Draw(g, Text, Kit.SmallStrong, new Rectangle(this.S(28), 0, Width - this.S(34), Height), Ui.Warning);
    }
}

// Thanh toán & đối soát: every simulated payment attempt in queues by what can be done with it. A result can be
// recorded only where the server will accept it, and the page says why before anyone presses when it will not.
//
// Reconciliation is work by the day (D44): under the groups, a calendar of the last fourteen days says how many items of
// the open group fall on each day and how much they come to; choosing a day lists only that day. The list keeps each
// payment method together, with the method's count and sum on its first line. The attempt and its result stay in the
// panel beside it.
internal sealed class PaymentsView : WorkspacePage
{
    private static readonly (string Key, string Title, string Short)[] Queues =
        [("todo", "Cần đối soát", "Cần đối soát"), ("waiting", "Chờ điều kiện", "Chờ"), ("paid", "Đã thu", "Đã thu"), ("late", "Tiền về muộn", "Về muộn"), ("closed", "Không thành công", "Không thu")];
    private readonly Actor actor;
    private readonly Action<string> navigate;
    private readonly Func<string, Task> openOrder;
    private readonly Func<string, Task>? openRefund;
    private readonly SegmentTabs steps = new() { Name = "paymentQueues", AccessibleName = "Nhóm thanh toán" };
    private readonly DayStrip days = new("paymentDays", "Lịch đối soát theo ngày");
    private readonly Card listCard = new() { Name = "paymentList" };
    private readonly SearchField search = new("paymentSearch", "Tìm mã đơn, khách, số tiền");
    private readonly FixedHost searchHost;
    private readonly DemoBadge badge;
    private bool narrowHeader;
    private readonly KitGrid list = new("paymentAttempts", "Lần thanh toán");
    private readonly EmptyPanel empty = new("paymentEmpty");
    private readonly SidePanel preview = new("paymentPreview");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted), pWhen = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label pOrder = Kit.Text("", Kit.Small, Ui.Ink), pReceipts = Kit.Text("", Kit.Small, Ui.Muted), pHistoryTitle = Kit.Text("", Kit.Strong);
    private readonly Tag pState = new("paymentState");
    private readonly StepStrip pSteps = new();
    private readonly CountFigures pFigures = new() { Name = "paymentFigures" };
    private readonly KitGrid pHistory = new("paymentHistory", "Các lần thanh toán của đơn", headers: false, openOnClick: true, height: 44) { Flush = true };
    private readonly Panel decision = new() { Name = "paymentDecision", BackColor = Ui.Surface };
    private readonly Label scenarioTitle = Kit.Text("Kết quả mô phỏng nhận được", Kit.SmallStrong, Ui.Muted);
    private SegmentTabs scenarios = new();
    private string scenarioMethod = "";
    private readonly Button record, showOrder, refunds;
    private List<PaymentAttempt> all = [];
    private Dictionary<string, string> customers = [];
    private readonly Dictionary<string, JsonElement> details = [];
    private readonly HashSet<string> unreadable = [];
    private PaymentAttempt? shown;
    private string state = "", sent = "";
    // A write that failed or whose answer never came back: kept on its attempt until fresh data replaces it.
    private string failedId = "", failure = "";
    private Tone failureTone = Tone.Bad;
    // Orders read per refresh to find ones that can take money with nothing waiting; the order page reaches the rest.
    private const int Scan = 120;
    private bool sentWarning, truncated, ordersCut, recording, detailOpen, stacked, disposing, terse;
    private Dictionary<string, string> orderNumbers = [];
    private int detailGeneration;

    internal string ActiveQueue => state;
    internal string? SelectedId => list.SelectedKey;
    internal PaymentAttempt? Shown => shown;
    internal string Outcome => scenarios.Selected.Length > 0 ? scenarios.Selected : "success";
    internal bool DetailOpen => detailOpen;
    /// <summary>The order the list keeps payment methods in.</summary>
    internal static readonly string[] MethodOrder = ["cod", "banking", "momo", "visa"];
    internal static int MethodRank(string method) => Array.IndexOf(MethodOrder, method) is var i and >= 0 ? i : MethodOrder.Length;

    internal PaymentsView(ApiClient api, Actor actor, Action<string> navigate, Func<string, Task> openOrder, Func<string, Task>? openRefund = null) : base(api, "Thanh toán & đối soát")
    {
        this.actor = actor;
        this.navigate = navigate;
        this.openOrder = openOrder;
        this.openRefund = openRefund;
        Subtitle = "Ghi kết quả mô phỏng cho khoản đang chờ. Số tiền lấy đúng theo yêu cầu thanh toán, không nhập tay.";
        badge = AddAction(new DemoBadge("Mô phỏng · không thu tiền thật"));
        searchHost = AddAction(new FixedHost(search, 290, 38, share: .22f) { Name = "paymentSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, title, _) in Queues) steps.Add(key, title).Spoken = title;
        steps.Changed += Select;
        days.Chose += () => { sent = ""; sentWarning = false; Bind(); if (list.Rows.Count > 0 && !days.Focused) list.Focus(); };
        search.Box.SizeChanged += (_, _) => FitHint();

        // Each method together, its count and sum on its first line; sorting by a column would break the groups.
        list.AddColumn("Method", "Phương thức", 20, 132, sortable: false);
        list.AddColumn("Order", "Đơn và khách", 32, 170, sortable: false);
        list.AddColumn("Amount", "Số tiền", 16, 110, true, false);
        list.AddColumn("State", "Kết quả", 18, 128, sortable: false);
        list.AddColumn("When", "Chờ từ", 14, 124, true, false);
        list.RowSelected += x => ShowRecord(x as PaymentAttempt);
        list.RowOpened += _ => OpenDetail();
        list.CellClick += (_, e) => { if (stacked && e.RowIndex >= 0) { detailOpen = true; Rearrange(); } };
        search.Box.TextChanged += (_, _) => Bind();
        search.Submitted += () => { if (list.Rows.Count > 0) list.Focus(); };
        listCard.Controls.AddRange([list, empty]);
        listCard.Layout += (_, _) => ArrangeList();

        pHistory.AddColumn("Method", "", 46, 120, sortable: false);
        pHistory.AddColumn("State", "", 28, 96, sortable: false);
        pHistory.AddColumn("Amount", "", 26, 96, true, false);
        // Another attempt of the same order opens in place.
        pHistory.RowOpened += x => { if (x is JsonElement row && Ui.Text(row, "id") is { Length: > 0 } id && id != shown?.Id) _ = FocusAsync(id); };
        foreach (var label in new[] { pName, pOrder, pReceipts }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        pFigures.BackColor = pState.BackColor = Ui.Surface;
        decision.Controls.Add(scenarioTitle);
        decision.Visible = false;
        BuildScenarios("success-only");
        preview.Footer.SetEditor(decision, ArrangeDecision);
        preview.Facts.Body.Controls.AddRange([pName, pIdentity, pWhen, pState, pSteps, pFigures, pOrder, pReceipts, pHistoryTitle, pHistory]);
        preview.Body = ArrangePreview;
        record = preview.Footer.Add(Ui.Button("Xác nhận thu", async (_, _) => await RecordAsync(), true));
        record.Name = "recordPayment";
        showOrder = preview.Footer.Add(Ui.Button("Mở đơn hàng", async (_, _) => { if (shown is { OrderId.Length: > 0 } p) await openOrder(p.OrderId); }));
        showOrder.Name = "openPaymentOrder";
        // Straight to this order's refund, not the top of the refunds page.
        refunds = preview.Footer.Add(Ui.Button("Mở Hoàn tiền", async (_, _) => { if (openRefund is not null && shown is { OrderId.Length: > 0 } p) await openRefund("order:" + p.OrderId); else navigate("refunds"); }));
        refunds.Name = "openRefunds";
        preview.ShowEmpty("Chưa chọn lần thanh toán", "Chọn một dòng để xem số tiền, đơn hàng và kết quả.");
        preview.SetBackText("← Đối soát");
        preview.BackRequested += () => { detailOpen = false; Rearrange(); list.Focus(); };
        Controls.AddRange([steps, days, listCard, preview]);
    }

    // ------------------------------------------------------------------ labels
    internal static string MethodLabel(string method) => method switch { "cod" => "COD", "banking" => "Chuyển khoản", "momo" => "Ví MoMo", "visa" => "Thẻ Visa", _ => method };
    internal static (string Text, Tone Tone) StatusLabel(string status) => status switch
    {
        "pending" => ("Đang chờ", Tone.Accent), "success" => ("Thành công", Tone.Good), "failed" => ("Thất bại", Tone.Bad), "cancelled" => ("Khách hủy", Tone.Neutral),
        "expired" => ("Hết hạn", Tone.Neutral), "reconciliation" => ("Tiền về muộn", Tone.Warn), "unstarted" => ("Chưa tạo lần thu", Tone.Accent), _ => (status, Tone.Neutral)
    };
    private static string Unstarted(PaymentAttempt p) => p.Earlier > 0 ? "Thu lại" : "Chưa tạo lần thu";
    private static string MethodLong(string method) => method == "cod" ? "COD, thu tiền khi giao" : MethodLabel(method);
    private static string Tender(string kind) => kind switch { "cash_demo" => "Tiền mô phỏng", "store_credit" => "Số dư thu cũ", _ => kind };
    private static (string Key, string Label)[] ScenarioSet(string method) => method switch
    {
        "cod" => [("success", "Đã thu tiền"), ("failed", "Không thu được")],
        "banking" => [("success", "Đã nhận tiền"), ("failed", "Không nhận được"), ("expired", "Quá hạn")],
        "success-only" => [("success", "Thành công")],
        _ => [("success", "Thành công"), ("failed", "Thất bại"), ("cancelled", "Khách hủy"), ("expired", "Hết hạn")]
    };
    // Hour and day for this year, the full date for older ones; Vietnam time like the rest of the admin.
    private static string Stamp(DateTimeOffset? at)
    {
        if (at is null) return "—";
        var local = at.Value.ToOffset(TimeSpan.FromHours(7));
        return local.Year == DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year ? local.ToString("HH:mm dd/MM") : local.ToString("dd/MM/yyyy");
    }
    private string Customer(PaymentAttempt p) => customers.GetValueOrDefault(p.CustomerId) ?? "";
    private JsonElement OrderOf(PaymentAttempt p) => details.GetValueOrDefault(p.OrderId) is { ValueKind: JsonValueKind.Object } data && data.TryGetProperty("order", out var order) && order.ValueKind == JsonValueKind.Object ? order : default;

    // The checks the server makes before it accepts a result, in its order. An attempt that would be refused says why first.
    internal string? Blocker(PaymentAttempt p)
    {
        if (p.Status != "pending") return null;
        if (p.OrderId.Length == 0) return "Không tìm thấy đơn của lần thanh toán này. Bấm Làm mới để tải lại.";
        var order = OrderOf(p);
        var orderState = order.ValueKind == JsonValueKind.Object ? Ui.Text(order, "order_status") : p.OrderStatus;
        if (orderState == "cancelled") return "Đơn đã hủy nên không nhận thêm kết quả thanh toán.";
        if (orderState == "completed") return "Đơn đã hoàn tất nên không nhận thêm kết quả thanh toán.";
        if (p.Method != "cod") return null;
        if (order.ValueKind != JsonValueKind.Object) return unreadable.Contains(p.OrderId) ? "Chưa đọc được tình trạng giao hàng của đơn. Bấm Làm mới để thử lại." : "Đang đọc tình trạng giao hàng của đơn…";
        return Ui.Text(order, "delivered_at").Length == 0 ? $"COD chỉ đối soát sau khi giao xong. Đơn đang ở bước «{OrdersView.StateLabel(orderState)}». Mở đơn để cập nhật giao hàng." : null;
    }
    private string BlockerShort(PaymentAttempt p)
    {
        var orderState = OrderOf(p) is { ValueKind: JsonValueKind.Object } order ? Ui.Text(order, "order_status") : p.OrderStatus;
        return p.OrderId.Length == 0 ? "Thiếu đơn" : orderState == "cancelled" ? "Đơn đã hủy" : orderState == "completed" ? "Đơn đã hoàn tất" : p.Method == "cod" && OrderOf(p).ValueKind != JsonValueKind.Object ? "Chưa rõ giao hàng" : "Chờ giao xong";
    }
    private static bool Owed(PaymentAttempt p) => p is { Status: "reconciliation", OrderStatus: "reconciliation" };
    private string QueueOf(PaymentAttempt p) => p.Status switch { "pending" => Blocker(p) is null ? "todo" : "waiting", "unstarted" => "todo", "success" => "paid", "reconciliation" => "late", _ => "closed" };

    // ------------------------------------------------------------------ layout
    // The hint names everything a search reads while it fits whole; a narrower box keeps the one word that matters.
    // Fitted again with each layout of the page, by which time the title row has given the box its final width.
    private void FitHint()
    {
        const string whole = "Tìm mã đơn, khách, số tiền";
        var room = search.Box.ClientSize.Width - this.S(4);
        var hint = new[] { whole, "Tìm khoản", "Tìm" }.First(x => x == "Tìm" || TextRenderer.MeasureText(x, search.Box.Font).Width <= room);
        if (search.Box.PlaceholderText != hint) search.Box.PlaceholderText = hint;
    }
    protected override void Arrange(Rectangle area)
    {
        FitHint();
        var gap = this.S(Compact ? 8 : 12);
        stacked = this.Logical(area.Width) < 860;
        var side = this.S(this.Logical(area.Width) < 1100 ? 390 : 460);
        // The page title is long: on a narrow page the badge says only "Mô phỏng" and the search gives way, so the title keeps
        // its words. The header is laid out before this, so a change lays the page out once more.
        if (narrowHeader != stacked)
        {
            narrowHeader = stacked;
            badge.SetBrief(stacked);
            searchHost.GiveWay(stacked ? .13f : .22f, 130);
            if (IsHandleCreated) BeginInvoke(Rearrange);
        }
        // The groups and the calendar lead both the list and the attempt beside it, so they take the whole width; the
        // attempt keeps the height below them. On a narrow page the attempt opens over all of it.
        var top = !(stacked && detailOpen);
        var y = area.Top;
        steps.Visible = days.Visible = top;
        if (top)
        {
            var row = this.S(36);
            FitSteps(area.Width);
            steps.SetBounds(area.Left, y, Math.Min(area.Width, steps.PreferredWidth), row);
            y += row + gap;
            days.SetBounds(area.Left, y, area.Width, days.PreferredHeight);
            y += days.PreferredHeight + gap;
        }
        listCard.Visible = top;
        listCard.SetBounds(area.Left, y, stacked ? area.Width : area.Width - side - gap, Math.Max(this.S(120), area.Bottom - y));
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        preview.SetBounds(stacked ? area.Left : area.Right - side, stacked ? area.Top : y, stacked ? area.Width : side, stacked ? area.Height : Math.Max(this.S(120), area.Bottom - y));
        // A resize alone can move the choice in or out of the footer; the panel then places its parts again.
        if (PinDecision()) preview.Refit();
        // Every column keeps its least width: the time goes first, then the result's sub line stays in the panel.
        var width = this.Logical(listCard.Width);
        list.Columns["When"]!.Visible = width >= 700;
    }
    // The group names stay whole while they fit, else the short ones; the full name is still said aloud.
    private void FitSteps(int width)
    {
        foreach (var segment in steps.Items) segment.Text = Queues.First(q => q.Key == segment.Key).Title;
        if (steps.PreferredWidth <= width) return;
        foreach (var segment in steps.Items) segment.Text = Queues.First(q => q.Key == segment.Key).Short;
    }
    private void ArrangeList()
    {
        var header = this.S(48);
        var inner = new Rectangle(this.S(2), header, listCard.Width - this.S(4), Math.Max(0, listCard.Height - header - this.S(8)));
        list.Bounds = empty.Bounds = inner;
    }
    private int ArrangePreview(int width)
    {
        if (shown is null) return 0;
        var flow = new SidePanel.Flow(preview, width, 10);
        var history = pHistoryTitle.Text.Length > 0 && pHistory.Rows.Count > 0;
        // The steps go first when space runs short; the money and the order never do.
        var core = flow.Wrap(pName, 2) + flow.Wrap(pOrder, 3) + (pReceipts.Text.Length > 0 ? flow.Wrap(pReceipts, 3) + this.S(10) : 0) + (history ? this.S(24) + Math.Min(4, pHistory.Rows.Count) * this.S(44) + this.S(12) : 0)
            + this.S(22 + 6 + 26 + 8 + 72 + 10 + 10);
        var steps = core + this.S(64) <= preview.Facts.Height;
        // On a short panel the name and the money stay in view. After the timeline, the request time and who pays
        // give way (the list row shows both), then the figures fold onto one line.
        var head = this.S(10) + flow.Wrap(pName, 2);
        var tail = (pOrder.Text.Length > 0 ? flow.Wrap(pOrder, 3) + this.S(10) : 0) + (pReceipts.Text.Length > 0 ? flow.Wrap(pReceipts, 3) + this.S(10) : 0) + (history ? this.S(22 + 2 + 44 + 12) : 0);
        int Need(bool who, bool at, int figures) => head + (who ? this.S(28) : 0) + (at ? this.S(34) : 0) + this.S(figures + 10) + tail;
        var room = preview.Facts.Height;
        var (showWho, showAt, figures) = steps || Need(true, true, 72) <= room ? (true, true, 72) : Need(true, false, 72) <= room ? (true, false, 72)
            : Need(true, false, 44) <= room ? (true, false, 44) : (false, false, 44);
        flow.Put(pName, true, flow.Wrap(pName, 2), 0);
        flow.Put(pIdentity, showWho && pIdentity.Text.Length > 0, this.S(22), 6);
        if (showAt) flow.Pair(pWhen, pState, Math.Min(flow.Width / 2, pState.Measure()), this.S(26), 8);
        else pWhen.Visible = pState.Visible = false;
        flow.Put(pSteps, steps, this.S(54), 10);
        flow.Put(pFigures, true, this.S(figures), 10);
        flow.Put(pOrder, pOrder.Text.Length > 0, flow.Wrap(pOrder, 3), 10);
        flow.Put(pReceipts, pReceipts.Text.Length > 0, flow.Wrap(pReceipts, 3), 10);
        // Whole rows only: when the footer leaves less room, the history scrolls inside itself instead of being cut.
        var fit = (room - flow.Y - this.S(22 + 2 + 12)) / this.S(44);
        var lines = Math.Min(4, pHistory.Rows.Count);
        if (fit >= 1) lines = Math.Min(lines, fit);
        flow.Put(pHistoryTitle, history, this.S(22), 2);
        flow.Put(pHistory, history, lines * this.S(44) + 2, 12);
        if (!preview.Footer.EditorPinned && decision.Visible) flow.Put(decision, true, ArrangeDecision(flow.Width), 10);
        return flow.Y;
    }
    // The choice stays beside the button it feeds unless that leaves the attempt itself too little room.
    private bool PinDecision()
    {
        if (preview.Height < 60) return false;
        var was = (preview.Footer.EditorPinned, terse);
        // The choice of result belongs beside the button it changes. On short panels drop its caption first
        // (the segments carry it as their accessible name), and only then let it move into the scrolling facts.
        preview.Footer.EditorPinned = true;
        var width = Math.Max(60, preview.Width - 2);
        terse = false;
        var pin = preview.Footer.Place(width, false) <= preview.Height * .6;
        if (!pin) { terse = true; pin = preview.Footer.Place(width, false) <= preview.Height * .6; }
        if (!pin) terse = false;
        scenarioTitle.Visible = !terse;
        preview.Footer.EditorPinned = pin;
        var home = pin ? (Control)preview.Footer : preview.Facts.Body;
        if (decision.Parent != home) decision.Parent = home;
        return was != (pin, terse);
    }
    private int ArrangeDecision(int width)
    {
        var top = terse ? 0 : this.S(22);
        scenarioTitle.SetBounds(0, 0, width, this.S(20));
        scenarios.SetBounds(0, top, Math.Min(width, scenarios.PreferredWidth), this.S(36));
        return top + this.S(36);
    }
    private void BuildScenarios(string method)
    {
        if (scenarioMethod == method) { scenarios.Select("success", false); return; }
        scenarioMethod = method;
        var old = scenarios;
        scenarios = new SegmentTabs { Name = "paymentScenarios", BackColor = Ui.Surface, AccessibleName = "Kết quả mô phỏng nhận được" };
        foreach (var (key, label) in ScenarioSet(method)) scenarios.Add(key, label);
        scenarios.Changed += _ => Evaluate();
        decision.Controls.Remove(old);
        old.Dispose();
        decision.Controls.Add(scenarios);
        if (decision.Width > 0) ArrangeDecision(decision.Width);
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            bool cut = false, ordersTruncated = false;
            var payments = Kit.AllRows(Api, "payments", "", 10, token, x => cut = x);
            var orders = Kit.AllRows(Api, "orders", "", 10, token, x => ordersTruncated = x);
            var lookups = Api.GetAsync<JsonElement>("api/admin/lookups", token);
            // The recent list carries delivery, so COD orders still on the road need no detail read.
            var recent = Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/orders", token));
            await Task.WhenAll(payments, orders, lookups, recent);
            var orderRows = (await orders).Where(x => Ui.Text(x, "order_no").Length > 0).ToList();
            var byNumber = orderRows.GroupBy(x => Ui.Text(x, "order_no")).ToDictionary(g => g.Key, g => g.First());
            var rows = (await payments).Select(x => PaymentAttempt.Read(x, byNumber)).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            // Orders that can take money but have nothing waiting: COD once delivered, bank transfers while the order still
            // takes payment. Orders with a receipt from an attempt are paid in full already and are skipped without reading.
            var delivery = (await recent) is JsonElement list ? Ui.Rows(list, "orders").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "delivered_at")) : [];
            var busy = rows.Where(x => x.Status is "pending" or "success" or "reconciliation").Select(x => x.OrderId).ToHashSet();
            var candidates = orderRows.Where(x => Ui.Text(x, "id") is { Length: > 0 } id && !busy.Contains(id)
                    && Ui.Text(x, "order_status") is "pending" or "confirmed" or "handed_off"
                    && Ui.Text(x, "payment_method") switch { "banking" => true, "cod" => Ui.Text(x, "order_status") == "handed_off" && delivery.GetValueOrDefault(id) is not { Length: 0 }, _ => false })
                // Known deliveries first, then transfers, then COD orders too old for the recent list, newest first.
                .OrderBy(x => delivery.GetValueOrDefault(Ui.Text(x, "id")) is { Length: > 0 } ? 0 : Ui.Text(x, "payment_method") == "banking" ? 1 : 2).ThenByDescending(x => Kit.When(x, "created_at"))
                .Select(x => Ui.Text(x, "id")).ToList();
            // Delivery and the order's own state decide whether a waiting attempt can take a result: read them for every one.
            var reads = rows.Where(x => x.Status == "pending" && x.OrderId.Length > 0).Select(x => x.OrderId).Distinct().Take(60).Concat(candidates.Take(Scan)).Distinct().ToList();
            var fetched = new Dictionary<string, JsonElement>();
            var failed = new HashSet<string>();
            foreach (var batch in reads.Chunk(12))
                foreach (var (id, data) in await Task.WhenAll(batch.Select(async id => (id, data: await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/orders/" + id, token))))))
                    if (data is JsonElement value) fetched[id] = value; else failed.Add(id);
            rows.AddRange(candidates.Where(fetched.ContainsKey).Select(id => PaymentAttempt.FromOrder(fetched[id])).OfType<PaymentAttempt>());
            var numbers = orderRows.Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "order_no"));
            return (rows, customers: Ui.Rows(await lookups, "customers"), fetched, failed, cut, ordersCut: ordersTruncated || candidates.Count > Scan, numbers);
        }, data =>
        {
            truncated = data.cut;
            ordersCut = data.ordersCut;
            orderNumbers = data.numbers;
            failedId = failure = "";
            all = data.rows;
            details.Clear();
            foreach (var (id, value) in data.fetched) details[id] = value;
            unreadable.Clear();
            unreadable.UnionWith(data.failed);
            customers = data.customers.Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            if (state.Length == 0) state = all.Any(x => QueueOf(x) == "todo") ? "todo" : all.Any(x => QueueOf(x) == "waiting") ? "waiting" : "paid";
            Summarise();
            Bind();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được thanh toán", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
    }
    private void Summarise()
    {
        foreach (var (key, _, _) in Queues)
        {
            var rows = all.Where(x => QueueOf(x) == key).ToList();
            steps.SetCount(key, rows.Count, truncated && key is not ("todo" or "waiting"));
            // Both roles record results: the items that can take one now are the reader's own work.
            steps.SetMark(key, key == "todo" && rows.Count > 0);
        }
        steps.Select(state, false);
        days.Fill(all.Where(x => QueueOf(x) == state).Select(x => (x.Created, x.Amount)));
    }

    private void Select(string key)
    {
        if (recording) { steps.Select(state, false); return; }
        sent = "";
        sentWarning = false;
        state = key;
        days.Reset();
        search.Box.Clear();
        detailOpen = false;
        Summarise();
        Bind();
        if (!IsDisposed && list.Rows.Count > 0) list.Focus();
    }
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
    }
    private KitCell StateCell(PaymentAttempt p)
    {
        if (state == "todo" && p.Unstarted) return new KitCell(Unstarted(p), p.Earlier > 0 ? $"lần thứ {p.Earlier + 1}" : p.Method == "cod" ? "đã giao" : "", Tone.Warn);
        if (state == "todo") return new KitCell("Chờ kết quả", p.Method == "cod" ? "đã giao" : "", Tone.Accent);
        if (state == "waiting") { var reason = BlockerShort(p); return new KitCell(reason, "", reason == "Chờ giao xong" ? Tone.Warn : Tone.Neutral); }
        var (text, tone) = StatusLabel(p.Status);
        return new KitCell(text, Owed(p) ? "chờ hoàn" : "", tone);
    }
    private void Bind(string? select = null)
    {
        if (disposing || state.Length == 0) return;
        var q = search.Box.Text.Trim();
        var digits = new string(q.Where(char.IsAsciiDigit).ToArray());
        var rows = all.Where(x => QueueOf(x) == state && days.Holds(x.Created) && (q.Length == 0 || new[] { x.OrderNo, Customer(x), x.MethodLabel }.Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase))
            || digits.Length >= 3 && digits.Length == q.Replace(".", "").Replace(",", "").Trim().Length && x.Amount.ToString(CultureInfo.InvariantCulture).Contains(digits, StringComparison.Ordinal)));
        var open = state is "todo" or "waiting";
        // Oldest first while something can still be done; newest first once settled.
        var ordered = (open ? rows.OrderBy(x => MethodRank(x.Method)).ThenBy(x => x.Created) : rows.OrderBy(x => MethodRank(x.Method)).ThenByDescending(x => x.Created)).ToList();
        var visible = ordered;
        list.Columns["When"]!.HeaderText = open ? "Chờ từ" : "Tạo lúc";
        list.Columns["State"]!.HeaderText = state == "waiting" ? "Đang chờ" : "Kết quả";
        empty.Visible = false;
        // The first line of each method carries the method's count and sum; the lines after it only the method.
        var groups = visible.GroupBy(x => x.Method).ToDictionary(g => g.Key, g => (First: g.First().Id, Count: g.Count(), Sum: g.Sum(x => x.Amount)));
        KitCell MethodCell(PaymentAttempt x) => groups[x.Method] is var g && g.First == x.Id
            ? new KitCell(x.MethodLabel, $"{Kit.N(g.Count)} {(state == "todo" ? "khoản" : "lần")} · {DayStrip.Brief(g.Sum)}", Bold: true)
            : new KitCell(x.MethodLabel, "", Color: Ui.Muted);
        list.Fill(visible.Select(x => new KitRow(x.Id, x,
            MethodCell(x),
            new KitCell(x.OrderNo, Customer(x) is { Length: > 0 } name ? name : "Khách chưa có tên", Bold: true),
            new KitCell(x.AmountText, "", Bold: true, Order: x.Amount),
            StateCell(x),
            open ? new KitCell(Kit.Waiting(x.Created), Kit.Day(x.Created), Color: Ui.Muted, Order: -(x.Created?.ToUnixTimeSeconds() ?? 0))
                : new KitCell(Stamp(x.Created), "", Color: Ui.Muted, Order: x.Created?.ToUnixTimeSeconds() ?? 0))).ToList(), select ?? list.SelectedKey);
        var title = Queues.First(x => x.Key == state).Title;
        var day = days.Older ? "trước " + days.First.ToString("dd/MM") : days.Chosen is { } on ? (on == DayStrip.Today ? "hôm nay" : $"{DayStrip.Weekday(on)} {on:dd/MM}") : "";
        listCard.Title = day.Length > 0 ? $"{title} · {day}" : title;
        var money = visible.Sum(x => x.Amount);
        // The work queue mixes attempts and orders that have none yet, so it counts items, not attempts.
        var unit = state == "todo" ? " khoản" : " lần";
        listCard.SetPill(Kit.N(visible.Count) + unit + (visible.Count > 0 ? " · " + Kit.N(money) + " ₫" : ""), state == "todo" && visible.Count > 0 ? Tone.Accent : Tone.Neutral);
        if (visible.Count == 0)
        {
            if (q.Length > 0) ShowEmpty("Không có lần thanh toán phù hợp", day.Length > 0 ? $"Từ khóa chỉ tìm trong nhóm đang mở, ngày {day}." : "Từ khóa chỉ tìm trong nhóm đang mở.", "Xóa từ khóa", () => search.Box.Clear());
            else if (state == "todo") ShowEmpty("Không còn khoản chờ ghi kết quả", all.Any(x => QueueOf(x) == "waiting") ? "Các khoản còn lại đang chờ giao hàng hoặc thuộc đơn đã đóng." : "Đơn COD giao xong và lần thanh toán đang chờ sẽ xuất hiện tại đây.",
                all.Any(x => QueueOf(x) == "waiting") ? "Xem khoản chờ điều kiện" : "", all.Any(x => QueueOf(x) == "waiting") ? () => Select("waiting") : null);
            else ShowEmpty("Chưa có lần thanh toán " + title.ToLowerInvariant(), "Lần thanh toán sẽ xuất hiện tại đây khi có kết quả tương ứng.");
            ShowRecord(null);
        }
        else if (list.SelectedSource is PaymentAttempt current) ShowRecord(current);
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; ArrangeList(); return; }
        Status.ForeColor = Ui.Muted;
        var fresh = visible.Count(x => x.Unstarted);
        Status.Text = (state == "todo" ? $"{Kit.N(visible.Count)} khoản" + (fresh > 0 ? $", {Kit.N(fresh)} đơn chưa tạo lần thu" : "") : $"{Kit.N(visible.Count)} lần thanh toán")
            + (open ? ", theo phương thức, chờ lâu nhất ở trên" : ", theo phương thức, mới nhất ở trên") + (day.Length > 0 ? $" · chỉ {day}, chọn lại ngày để xem tất cả" : "") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn lần cũ chưa tải" : "")
            + (ordersCut && state == "todo" ? " · Đơn cũ hơn chưa được rà, mở từ trang Đơn hàng" : "") + " · ↑↓ chọn · Ctrl+F tìm · F5 làm mới";
        ArrangeList();
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(PaymentAttempt? p)
    {
        if (disposing) return;
        if (p is null) { shown = null; preview.ShowEmpty("Chưa chọn lần thanh toán", "Chọn một dòng để xem số tiền, đơn hàng và kết quả."); return; }
        var changed = shown?.Id != p.Id;
        shown = p;
        pName.Text = p.OrderNo;
        pIdentity.Text = string.Join(" · ", new[] { Customer(p), MethodLong(p.Method) }.Where(x => x.Length > 0));
        pWhen.Text = p.Unstarted ? "Chờ thu từ " + Kit.Moment(p.Created) : "Tạo yêu cầu " + Kit.Moment(p.Created);
        var (label, tone) = p.Unstarted ? (Unstarted(p), Tone.Warn) : StatusLabel(p.Status);
        pState.Set(label, tone);
        pSteps.Set(p.Status switch { "unstarted" => 0, "pending" => 1, _ => 2 }, p.Status switch { "unstarted" or "pending" => Tone.Accent, "success" => Tone.Good, "reconciliation" => Tone.Warn, _ => Tone.Bad },
            "Tạo yêu cầu", "Chờ phản hồi", p.Open ? "Kết quả" : label);
        if (changed) BuildScenarios(p.Method);
        FillOrder(p);
        preview.ShowRecord(true);
        Evaluate();
        if (changed) { preview.Facts.ToTop(); _ = LoadDetailAsync(p); }
    }
    private async Task LoadDetailAsync(PaymentAttempt p)
    {
        if (p.OrderId.Length == 0 || details.ContainsKey(p.OrderId)) return;
        var generation = ++detailGeneration;
        object? data;
        try { data = await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/orders/" + p.OrderId)); }
        catch (OperationCanceledException) { data = null; }
        if (IsDisposed || disposing || generation != detailGeneration) return;
        if (data is JsonElement value) { details[p.OrderId] = value; unreadable.Remove(p.OrderId); } else unreadable.Add(p.OrderId);
        if (shown?.Id == p.Id) { FillOrder(p); Evaluate(); }
    }
    private void FillOrder(PaymentAttempt p)
    {
        var detail = details.GetValueOrDefault(p.OrderId);
        var loaded = detail.ValueKind == JsonValueKind.Object;
        var order = OrderOf(p);
        var receipts = loaded ? Ui.Rows(detail, "receipts") : [];
        var received = receipts.Sum(x => PaymentAttempt.Money(x, "amount_vnd"));
        var total = order.ValueKind == JsonValueKind.Object ? PaymentAttempt.Money(order, "total_vnd") : p.OrderTotal;
        var first = p.Status switch { "pending" => "Cần thu lần này", "unstarted" => "Cần thu", "success" or "reconciliation" => "Đã thu lần này", _ => "Không thu được" };
        var color = p.Status switch { "success" => Ui.Success, "reconciliation" => Ui.Warning, "pending" or "unstarted" => Ui.Ink, _ => Ui.Muted };
        pFigures.Set((first, p.AmountText, color), (total > 0 ? $"Đơn đã thu / {Kit.N(total)} ₫" : "Đơn đã thu", loaded ? Kit.N(received) + " ₫" : "…", received >= total && total > 0 ? Ui.Success : Ui.Ink));
        var parts = new List<string>();
        var orderState = order.ValueKind == JsonValueKind.Object ? Ui.Text(order, "order_status") : p.OrderStatus;
        if (orderState.Length > 0) parts.Add("Đơn: " + OrdersView.StateLabel(orderState));
        if (order.ValueKind == JsonValueKind.Object && p.Method == "cod") parts.Add(Kit.When(order, "delivered_at") is { } delivered ? "đã giao " + Kit.Moment(delivered) : "chưa giao xong");
        if (loaded && detail.TryGetProperty("invoice", out var invoice) && invoice.ValueKind == JsonValueKind.Object) parts.Add(Ui.Text(invoice, "invoice_no") is { Length: > 0 } number ? "hóa đơn " + number : "hóa đơn nháp");
        if (!loaded) parts.Add(unreadable.Contains(p.OrderId) ? "chưa đọc được chi tiết đơn" : "đang đọc chi tiết đơn…");
        pOrder.Text = string.Join(" · ", parts);
        pReceipts.Text = receipts.Count == 0 ? "" : "Biên nhận: " + string.Join("; ", receipts.Select(x => $"{Tender(Ui.Text(x, "tender_kind"))} {Kit.N(PaymentAttempt.Money(x, "amount_vnd"))} ₫, {Stamp(Kit.When(x, "received_at"))}"));
        var attempts = loaded ? Ui.Rows(detail, "attempts") : [];
        // An order with nothing waiting shows every earlier try; an attempt only when it has siblings.
        pHistoryTitle.Text = attempts.Count > (p.Unstarted ? 0 : 1) ? (p.Unstarted ? "Các lần trước của đơn" : "Các lần thanh toán của đơn") + $" ({Kit.N(attempts.Count)})" : "";
        pHistory.Fill(attempts.OrderByDescending(x => Kit.When(x, "created_at")).Select(x =>
        {
            var id = Ui.Text(x, "id");
            var (text, kind) = StatusLabel(Ui.Text(x, "status"));
            return new KitRow(id, x, new KitCell(MethodLabel(Ui.Text(x, "method")), id == p.Id ? "đang xem · " + Stamp(Kit.When(x, "created_at")) : Stamp(Kit.When(x, "created_at")), Bold: id == p.Id),
                new KitCell(text, "", kind), new KitCell(Kit.N(PaymentAttempt.Money(x, "requested_amount_vnd")) + " ₫", "", Order: PaymentAttempt.Money(x, "requested_amount_vnd")));
        }).ToList(), p.Id);
    }
    // What the chosen result will do, from the same facts the server uses.
    private string Effect(PaymentAttempt p, string outcome)
    {
        var order = OrderOf(p);
        if (outcome != "success")
        {
            var start = p.Unstarted ? $"Tạo lần thu {p.AmountText} rồi đóng lại, không ghi biên nhận." : "Lần thanh toán này đóng lại, không ghi biên nhận.";
            if (p.Method is not ("cod" or "banking")) return start + " Đơn vẫn chờ thu tiền; khách cần thanh toán lại để có lần mới.";
            // The order comes back here while it still takes payment; a bank transfer past its hold does not.
            var lapsed = order.ValueKind == JsonValueKind.Object && Ui.Text(order, "order_status") == "pending" && Kit.When(order, "expires_at") is { } hold && hold < DateTimeOffset.UtcNow;
            return start + (lapsed ? " Đơn đã quá hạn giữ hàng nên sẽ không quay lại hàng đợi." : " Đơn vẫn chờ thu tiền và ở lại hàng đợi này với nhãn «Thu lại».");
        }
        var text = p.Unstarted ? $"Tạo lần thu {p.AmountText} rồi ghi biên nhận vào đơn này, trong một lần bấm." : $"Ghi biên nhận {p.AmountText} vào đơn này.";
        if (order.ValueKind != JsonValueKind.Object) return text;
        var orderState = Ui.Text(order, "order_status");
        var expired = orderState is "expired" or "reconciliation" || orderState == "pending" && Kit.When(order, "expires_at") is { } until && until < DateTimeOffset.UtcNow;
        if (expired) return text + " Đơn đã quá hạn giữ hàng nên khoản này sẽ chuyển sang Tiền về muộn, hàng giữ cho đơn được nhả và chủ cửa hàng cần hoàn cho khách.";
        var received = details.GetValueOrDefault(p.OrderId) is { ValueKind: JsonValueKind.Object } data ? Ui.Rows(data, "receipts").Sum(x => PaymentAttempt.Money(x, "amount_vnd")) : 0;
        if (orderState == "handed_off" && Ui.Text(order, "delivered_at").Length > 0 && received + p.Amount == PaymentAttempt.Money(order, "total_vnd")) return text + " Đơn đã giao và thu đủ nên sẽ chuyển sang Hoàn tất.";
        // Paid-first orders wait for staff to confirm them once the money is in.
        if (orderState == "pending" && p.Method != "cod" && received == 0) return text + " Sau đó xác nhận đơn ở trang Đơn hàng.";
        return text;
    }
    private (string Text, Tone Tone) Settled(PaymentAttempt p) => p.Status switch
    {
        // Settled attempts: the figures already say what was received. Only money that came too late still needs someone.
        // The server lets an order in reconciliation only be refunded or cancelled; once it has moved on, nothing is owed from here.
        "reconciliation" => p.OrderStatus switch
        {
            "reconciliation" => ("Tiền về sau khi đơn đã quá hạn giữ hàng. Biên nhận đã ghi và hàng giữ cho đơn đã nhả. Chủ cửa hàng hoàn khoản này cho khách ở Hoàn tiền.", Tone.Warn),
            "cancelled" or "expired" => ($"Tiền về sau khi đơn đã quá hạn giữ hàng. Đơn đã {(p.OrderStatus == "cancelled" ? "hủy" : "hết hạn")}; khoản hoàn cho khách xem ở Hoàn tiền.", Tone.Info),
            _ => ($"Tiền về sau khi đơn đã quá hạn giữ hàng. Đơn hiện ở bước «{OrdersView.StateLabel(p.OrderStatus)}», khoản này nằm trong biên nhận của đơn.", Tone.Info)
        },
        "success" or "failed" or "cancelled" or "expired" => ("", Tone.Neutral),
        _ => ("Trạng thái đã đổi. Bấm Làm mới.", Tone.Info)
    };
    private void Evaluate()
    {
        if (shown is not { } p || record is null) return;
        var pending = p.Open;
        var blocker = pending ? Blocker(p) : null;
        var can = pending && blocker is null;
        var outcome = Outcome;
        record.Text = record.AccessibleName = outcome switch
        {
            "success" => $"Xác nhận thu {p.AmountText}",
            "failed" => p.Method switch { "cod" => "Ghi nhận không thu được", "banking" => "Ghi nhận không nhận được", _ => "Ghi nhận thất bại" },
            "cancelled" => "Ghi nhận khách hủy",
            "expired" => "Ghi nhận hết hạn",
            _ => "Ghi nhận kết quả"
        };
        var (text, tone) = pending ? blocker is not null ? (blocker, Tone.Warn) : failedId == p.Id ? (failure, failureTone) : (Effect(p, outcome), Tone.Info) : Settled(p);
        preview.Footer.Notice.Show(text, tone);
        record.AccessibleDescription = text;
        // Blocked attempts keep the action in place, switched off, with the reason above it.
        preview.Footer.Show(record, pending);
        record.Enabled = can && !recording;
        decision.Visible = can;
        preview.Footer.Show(showOrder, p.OrderId.Length > 0);
        preview.Footer.Show(refunds, p.Status == "reconciliation" && p.OrderStatus is "reconciliation" or "cancelled" or "expired" && actor.Role == "owner");
        foreach (Control segment in scenarios.Controls) segment.Enabled = !recording;
        PinDecision();
        preview.Refit();
    }
    private void OpenDetail()
    {
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); }
        if (record.Visible && record.Enabled && record.CanFocus) record.Focus();
        else if (showOrder.Visible && showOrder.CanFocus) showOrder.Focus();
    }
    /// <summary>Selects one attempt, wherever it is, e.g. another attempt of the same order.</summary>
    internal async Task FocusAsync(string id)
    {
        if (all.All(x => x.Id != id)) await RefreshAsync();
        if (IsDisposed || all.FirstOrDefault(x => x.Id == id) is not { } p) return;
        state = QueueOf(p);
        days.Reset();
        search.Box.Clear();
        Summarise();
        Bind(id);
        list.SelectKey(id);
        ShowRecord(p);
        if (stacked) { detailOpen = true; Rearrange(); }
        list.Focus();
    }
    /// <summary>From the order page: selects what can be collected for this order, or says why there is nothing.</summary>
    internal async Task FocusOrderAsync(string orderId)
    {
        if (!HasLoaded) await RefreshAsync();
        if (IsDisposed) return;
        PaymentAttempt? Target() => all.Where(x => x.OrderId == orderId && x.Open).OrderBy(x => QueueOf(x) == "todo" ? 0 : 1).ThenBy(x => x.Unstarted ? 1 : 0).ThenBy(x => x.Created).FirstOrDefault();
        var target = Target();
        if (target is null)
        {
            // Older than the orders the page looks through: read this one directly.
            var data = await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/orders/" + orderId));
            if (IsDisposed) return;
            if (data is JsonElement value && PaymentAttempt.FromOrder(value) is { } row && all.All(x => x.Id != row.Id)) { details[orderId] = value; all.Add(row); Summarise(); }
            target = Target();
        }
        if (target is not null) { await FocusAsync(target.Id); return; }
        var number = all.FirstOrDefault(x => x.OrderId == orderId)?.OrderNo ?? orderNumbers.GetValueOrDefault(orderId) ?? "Đơn này";
        sent = all.Any(x => x.OrderId == orderId && x.Status is "success" or "reconciliation") ? $"{number} đã có biên nhận nên không còn khoản cần đối soát." : $"{number} hiện không có khoản cần đối soát. Bấm Làm mới nếu đơn vừa đổi trạng thái.";
        sentWarning = true;
        Status.ForeColor = Ui.Warning;
        Status.Text = sent;
    }

    // ------------------------------------------------------------------ command
    private async Task RecordAsync()
    {
        if (recording || shown is not { Open: true } p || Blocker(p) is not null) return;
        sent = "";
        sentWarning = false;
        failedId = failure = "";
        var outcome = Outcome;
        var index = list.CurrentRow?.Index ?? 0;
        var next = index + 1 < list.Rows.Count ? (list.Rows[index + 1].Tag as KitRow)?.Key : index > 0 ? (list.Rows[index - 1].Tag as KitRow)?.Key : null;
        var done = false;
        // An order with nothing waiting gets its attempt first; from then on the write is about that attempt.
        var attemptId = p.Unstarted ? "" : p.Id;
        recording = true;
        Evaluate();
        using (Ui.Busy(record, outcome == "success" ? "Đang ghi nhận thu…" : "Đang ghi nhận…"))
        {
            try
            {
                if (p.Unstarted)
                {
                    var start = new Dictionary<string, object?> { ["orderId"] = p.OrderId };
                    var created = await Api.CommandAsync("start_payment", start, Api.PendingCommands.For("start_payment", start));
                    Api.PendingCommands.Succeeded("start_payment", start);
                    attemptId = Ui.Text(created, "id");
                    var asked = PaymentAttempt.Money(created, "requested_amount_vnd");
                    if (attemptId.Length == 0 || asked != p.Amount)
                    {
                        // The order changed between reading and pressing: never record a sum nobody saw.
                        recording = false;
                        await RefreshAsync();
                        if (IsDisposed) return;
                        sent = $"{p.OrderNo}: đã tạo lần thu nhưng số tiền cần thu là {Kit.N(asked)} ₫, khác {p.AmountText} đang hiện. Kiểm lại rồi bấm xác nhận.";
                        sentWarning = true;
                        if (attemptId.Length > 0 && all.Any(x => x.Id == attemptId)) await FocusAsync(attemptId); else { Status.ForeColor = Ui.Warning; Status.Text = sent; }
                        return;
                    }
                }
                // The amount is the one the attempt asked for: the server takes no other.
                var input = new Dictionary<string, object?> { ["attemptId"] = attemptId, ["amountVnd"] = p.Amount.ToString(CultureInfo.InvariantCulture), ["outcome"] = outcome };
                var result = await Api.CommandAsync("record_payment", input, Api.PendingCommands.For("record_payment", input));
                Api.PendingCommands.Succeeded("record_payment", input);
                var status = Ui.Text(result, "status");
                sent = status switch
                {
                    "success" => $"Đã ghi nhận thu {p.AmountText} cho {p.OrderNo}.",
                    "reconciliation" => $"Đã ghi nhận {p.AmountText} cho {p.OrderNo}. Đơn đã quá hạn nên khoản này chuyển sang Tiền về muộn, cần hoàn cho khách.",
                    _ => $"{p.OrderNo}: đã ghi nhận «{ScenarioSet(p.Method).FirstOrDefault(x => x.Key == outcome).Label ?? StatusLabel(outcome).Text}» cho lần thanh toán {p.AmountText}, không ghi biên nhận."
                };
                sentWarning = status == "reconciliation";
                done = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                var unknown = ex is HttpRequestException or OperationCanceledException;
                var conflict = ex is ApiException { Code: "STATE_CONFLICT" };
                // The attempt was made but its result was not: show it as the attempt it now is, with the message on it.
                var started = p.Unstarted && attemptId.Length > 0;
                if (!conflict)
                {
                    failureTone = unknown ? Tone.Warn : Tone.Bad;
                    failure = unknown ? (p.Unstarted && !started
                            ? "Chưa rõ đã tạo được lần thu chưa vì kết nối bị ngắt khi gửi. Bấm lại vẫn an toàn: máy chủ nhận ra yêu cầu cũ, không tạo hai lần thu và không ghi hai lần."
                            : "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Đừng coi là thất bại: bấm Làm mới để xem lần thanh toán đã được ghi chưa. Bấm lại vẫn an toàn, máy chủ nhận ra yêu cầu cũ và không ghi hai lần.")
                        : Ui.Error(ex);
                    var line = unknown ? $"{p.OrderNo}: chưa rõ kết quả ghi nhận. Bấm Làm mới để kiểm tra." : $"{p.OrderNo}: chưa ghi được kết quả. {Ui.Error(ex)}";
                    if (started)
                    {
                        var (keep, tone) = (failure, failureTone);
                        recording = false;
                        await RefreshAsync();
                        if (IsDisposed) return;
                        if (all.Any(x => x.Id == attemptId)) await FocusAsync(attemptId);
                        (failedId, failure, failureTone) = (attemptId, keep, tone);
                    }
                    // Evaluate in finally redraws the footer from this, so the message stays until the next refresh.
                    else failedId = p.Id;
                    Status.ForeColor = Ui.Warning;
                    Status.Text = line;
                }
                if (conflict)
                {
                    // Someone else got there first, or the order moved on. Show the attempt as it is now, with what happened.
                    recording = false;
                    await RefreshAsync();
                    if (IsDisposed) return;
                    var id = started ? attemptId : p.Id;
                    var now = all.FirstOrDefault(x => x.Id == id);
                    sent = now is { Open: false } moved
                        ? $"{p.OrderNo}: lần thanh toán này vừa được ghi «{StatusLabel(moved.Status).Text}» ở phiên khác nên không ghi thêm. Đang hiện kết quả hiện tại."
                        : $"{p.OrderNo}: {Ui.Error(ex)} Danh sách vừa được làm mới.";
                    sentWarning = true;
                    if (now is not null) await FocusAsync(id);
                    else { Status.ForeColor = Ui.Warning; Status.Text = sent; }
                    return;
                }
            }
            finally { recording = false; if (!IsDisposed) Evaluate(); }
        }
        if (IsDisposed || !done) return;
        await RefreshAsync();
        if (IsDisposed) return;
        // The server closes the order itself when this receipt makes it whole; say so once the list shows it.
        if (all.FirstOrDefault(x => x.Id == attemptId) is { Status: "success", OrderStatus: "completed" } && p.OrderStatus != "completed") { sent += " Đơn đã chuyển sang Hoàn tất."; Status.Text = sent; }
        // A failed try puts the order back in this queue as "Thu lại"; say so, so it is not taken for a duplicate.
        if (outcome != "success" && all.Any(x => x.OrderId == p.OrderId && x.Unstarted)) { sent += " Đơn ở lại hàng đợi với nhãn «Thu lại»."; Status.Text = sent; }
        if (next is not null && list.SelectKey(next) && list.SelectedSource is PaymentAttempt following) ShowRecord(following);
        list.Focus();
    }
    internal override bool CanLeave() => !recording;
    internal override bool HasPendingWrite => recording;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }
}
