using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>Money that may go back to a customer: an issued credit note, or an order cancelled, expired or paid too late
/// that has receipts and no issued invoice. The server works out every amount the way <c>execute_refund</c> pays it, so
/// what the page shows as still owed is what the next refund pays.</summary>
internal sealed record RefundCase(JsonElement Row)
{
    internal string Id => Ui.Text(Row, "id");
    internal bool ForOrder => Ui.Text(Row, "kind") == "order";
    internal string CreditNoteId => Ui.Text(Row, "credit_note_id");
    internal string CreditNoteNo => Ui.Text(Row, "credit_note_no");
    internal string OrderId => Ui.Text(Row, "order_id");
    internal string OrderNo => Ui.Text(Row, "order_no");
    internal string OrderStatus => Ui.Text(Row, "order_status");
    internal string Method => Ui.Text(Row, "payment_method");
    internal string Customer => Ui.Text(Row, "customer_name");
    internal string InvoiceId => Ui.Text(Row, "invoice_id");
    internal string ReturnId => Ui.Text(Row, "return_request_id");
    internal string ClaimId => Ui.Text(Row, "warranty_claim_id");
    internal string ReturnReason => Ui.Text(Row, "return_reason");
    internal string Reason => Ui.Text(Row, "reason");
    internal string ApprovedBy => Ui.Text(Row, "approved_by");
    internal string ApprovedByName => Ui.Text(Row, "approved_by_name");
    internal long Credit => PaymentAttempt.Money(Row, "credit_vnd");
    internal long Paid => PaymentAttempt.Money(Row, "paid_vnd");
    internal long Remaining => PaymentAttempt.Money(Row, "remaining_vnd");
    internal long RemainingCredit => PaymentAttempt.Money(Row, "remaining_credit_vnd");
    internal long Refunded => PaymentAttempt.Money(Row, "refunded_vnd");
    internal int Failed => Kit.Int(Row, "failed_count");
    internal DateTimeOffset? Opened => Kit.When(Row, "opened_at");
    internal IReadOnlyList<JsonElement> Refunds => Ui.Rows(Row, "refunds");
    internal JsonElement NoRefund => Row.TryGetProperty("no_refund", out var v) && v.ValueKind == JsonValueKind.Object ? v : default;
    /// <summary>The return or Care case behind the credit note still waits for this refund.</summary>
    internal bool CaseOpen => Ui.Text(Row, "return_state") == "credited" || Ui.Text(Row, "claim_state") == "refund";
    /// <summary>Nothing was paid for it, yet the case behind it waits: the owner confirms there is nothing to refund (D14).</summary>
    internal bool NeedsConfirm => Remaining == 0 && Refunded == 0 && CaseOpen;
    /// <summary>A delivered COD order whose cash the courier may hold: no receipt is recorded until it is reconciled.</summary>
    internal bool CodPending => Method == "cod" && OrderStatus == "handed_off";
    internal bool LastFailed => Refunds.Count > 0 && Ui.Text(Refunds[^1], "status") == "failed";
    internal string Queue => Remaining > 0 ? LastFailed ? "failed" : "todo" : NeedsConfirm ? "todo" : Refunded > 0 ? "done" : "none";
    internal DateTimeOffset? LastRefund => Refunds.Where(x => Ui.Text(x, "status") == "completed").Select(x => Kit.When(x, "at")).Max();
    internal string Source => ReturnId.Length > 0 ? "return" : ClaimId.Length > 0 ? "care" : Ui.Text(Row, "shipment_id").Length > 0 ? "shipment"
        : ForOrder ? OrderStatus switch { "reconciliation" => "late", "expired" => "expired", _ => "cancelled" } : "credit";
}

// Hoàn tiền: every credit note and every cancelled order that took money, in queues by what is left to give back.
// The owner refunds what the server says is still owed, to the source the customer paid with; order staff see the same
// facts to answer the customer. Nothing here moves real money.
//
// The page is a ledger of money owed to customers (D42): the group's total and its sources in a band, then one ledger
// line per case with a bar of what the customer paid, split into what went back and what is still owed, on a scale the
// whole group shares. The case and its refund stay in the panel beside it.
internal sealed class RefundsView : WorkspacePage
{
    private static readonly (string Key, string Title, string Short)[] Queues =
        [("todo", "Chờ hoàn", "Chờ hoàn"), ("failed", "Hoàn lỗi", "Lỗi"), ("done", "Đã hoàn", "Đã hoàn"), ("none", "Không cần hoàn", "Không hoàn")];
    private readonly Actor actor;
    private readonly string role;
    private readonly Func<string, string, Task> openRecord;
    private readonly SegmentTabs steps = new() { Name = "refundQueues", AccessibleName = "Nhóm khoản hoàn tiền" };
    private readonly SourceBand band = new("refundSources");
    private readonly LedgerLegend legend = new("refundLegend");
    private readonly Card listCard = new() { Name = "refundLedger" };
    private readonly SearchField search = new("refundSearch", "Tìm mã đơn, khách, chứng từ");
    private readonly FixedHost searchHost;
    private readonly KitGrid list = new("refundCases", "Sổ khoản hoàn tiền");
    private readonly EmptyPanel empty = new("refundEmpty");
    private readonly SidePanel preview = new("refundPreview");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted), pSplit = Kit.Text("", Kit.Small, Ui.Ink);
    private readonly Label pHistoryTitle = Kit.Text("Diễn biến · mới nhất ở trên", Kit.Strong);
    private readonly Tag pState = new("refundState");
    private readonly StepStrip pSteps = new();
    private readonly CountFigures pFigures = new() { Name = "refundFigures" };
    private readonly CaseTimeline pHistory = new("refundHistory");
    private readonly Panel decision = new() { Name = "refundDecision", BackColor = Ui.Surface };
    private readonly Label outcomeTitle = Kit.Text("Kết quả mô phỏng", Kit.SmallStrong, Ui.Muted);
    private readonly SegmentTabs outcomes = new() { Name = "refundOutcome", BackColor = Ui.Surface, AccessibleName = "Kết quả mô phỏng" };
    private readonly Button act, openCase, showOrder, showPayment, showInvoice;
    private List<RefundCase> all = [];
    private RefundCase? shown;
    private string state = "", sent = "", failedId = "", failure = "";
    private Tone failureTone = Tone.Bad;
    private bool sentWarning, truncated, working, detailOpen, stacked, disposing, terse;

    internal string ActiveQueue => state;
    internal RefundCase? Shown => shown;
    internal IReadOnlyList<RefundCase> Cases => all;
    internal string Outcome => outcomes.Selected.Length > 0 ? outcomes.Selected : "success";
    internal bool DetailOpen => detailOpen;
    /// <summary>The source the ledger is narrowed to, or "" for all.</summary>
    internal string SourceFilter => band.Chosen;

    internal RefundsView(ApiClient api, Actor actor, Func<string, string, Task> openRecord, Func<string, Task>? openPayment = null) : base(api, "Hoàn tiền")
    {
        this.actor = actor;
        role = actor.Role;
        this.openRecord = openRecord;
        Subtitle = role == "owner"
            ? "Hoàn cho khách phần tiền còn lại của chứng từ giảm hoặc đơn đã hủy. Số tiền và nguồn hoàn do máy chủ tính, không nhập tay."
            : "Xem khoản nào đã hoàn, khoản nào còn chờ để trả lời khách. Chủ cửa hàng thực hiện hoàn tiền.";
        AddAction(new DemoBadge("Mô phỏng · không chuyển tiền thật"));
        searchHost = AddAction(new FixedHost(search, 290, 38, share: .22f) { Name = "refundSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, title, _) in Queues) steps.Add(key, title).Spoken = title;
        steps.Changed += Select;
        band.Chose += _ => { sent = ""; sentWarning = false; Bind(); if (list.Rows.Count > 0 && !band.Focused) list.Focus(); };
        search.Box.SizeChanged += (_, _) => FitHint();

        list.AddColumn("Order", "Đơn và khách", 32, 170);
        list.AddColumn("Source", "Nguồn", 19, 130);
        list.AddColumn("Amount", "Còn hoàn", 23, 150);
        list.AddColumn("State", "Trạng thái", 15, 130);
        list.AddColumn("When", "Chờ từ", 11, 110, true);
        list.RowSelected += x => ShowRecord(x as RefundCase);
        list.RowOpened += _ => OpenDetail();
        list.CellClick += (_, e) => { if (stacked && e.RowIndex >= 0) { detailOpen = true; Rearrange(); } };
        search.Box.TextChanged += (_, _) => Bind();
        search.Submitted += () => { if (list.Rows.Count > 0) list.Focus(); };
        listCard.Controls.AddRange([legend, list, empty]);
        listCard.Layout += (_, _) => ArrangeList();

        foreach (var label in new[] { pName, pIdentity, pSplit }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        pFigures.BackColor = pState.BackColor = Ui.Surface;
        outcomes.Add("success", "Hoàn thành");
        outcomes.Add("failed", "Thất bại, cho thử lại");
        outcomes.Select("success", false);
        outcomes.Changed += _ => { if (failedId.Length > 0) failedId = ""; Evaluate(); };
        decision.Controls.AddRange([outcomeTitle, outcomes]);
        decision.Visible = false;
        preview.Footer.SetEditor(decision, ArrangeDecision);
        preview.Facts.Body.Controls.AddRange([pName, pState, pIdentity, pSteps, pFigures, pSplit, pHistoryTitle, pHistory]);
        preview.Body = ArrangePreview;
        act = preview.Footer.Add(Ui.Button("Hoàn tiền", async (_, _) => await ExecuteAsync(), true));
        act.Name = "executeRefund";
        openCase = preview.Footer.Add(Ui.Button("Mở hồ sơ trả hàng", async (_, _) => await OpenCaseAsync()));
        openCase.Name = "openRefundCase";
        showOrder = preview.Footer.Add(Ui.Button("Mở đơn hàng", async (_, _) => { if (shown is { OrderId.Length: > 0 } c) await openRecord("orders", c.OrderId); }));
        showOrder.Name = "openRefundOrder";
        showPayment = preview.Footer.Add(Ui.Button("Mở Thanh toán", async (_, _) => { if (shown is { OrderId.Length: > 0 } c) { if (openPayment is not null) await openPayment(c.OrderId); else await openRecord("payments", c.OrderId); } }));
        showPayment.Name = "openRefundPayment";
        showInvoice = preview.Footer.Add(Ui.Button("Xem trong hóa đơn", async (_, _) => await OpenInvoiceAsync()));
        showInvoice.Name = "openRefundInvoice";
        preview.ShowEmpty("Chưa chọn khoản hoàn", "Chọn một dòng để xem khách đã trả bao nhiêu, đã hoàn bao nhiêu và còn hoàn bao nhiêu.");
        preview.SetBackText("← Sổ hoàn tiền");
        preview.BackRequested += () => { detailOpen = false; Rearrange(); list.Focus(); };
        Controls.AddRange([steps, band, listCard, preview]);
    }

    // ------------------------------------------------------------------ labels
    internal static (string Text, string Sub) SourceLabel(RefundCase c) => c.Source switch
    {
        "return" => ("Trả hàng", ReturnsView.ReasonLabel(c.ReturnReason)),
        "care" => ("BotZone Care", "hoàn theo gói Care"),
        "shipment" => ("Giao thất bại", "đơn không giao được"),
        "late" => ("Tiền về muộn", "sau khi đơn quá hạn"),
        "expired" => ("Đơn hết hạn", "đã thu tiền"),
        "cancelled" => ("Đơn đã hủy", "đã thu tiền"),
        _ => ("Chứng từ giảm", "")
    };
    internal static (string Text, Tone Tone) StateLabel(RefundCase c) => c.Queue switch
    {
        "todo" when c.NeedsConfirm => ("Chờ xác nhận", Tone.Warn),
        "todo" => ("Chờ hoàn", Tone.Accent),
        "failed" => ("Hoàn lỗi", Tone.Bad),
        "done" => ("Đã hoàn", Tone.Good),
        _ => ("Không cần hoàn", Tone.Neutral)
    };
    private string CaseWord(RefundCase c) => c.Source == "care" ? "hồ sơ Care" : "hồ sơ trả hàng";
    private string Person(string id, string name, string fallback) => id.Length > 0 && id == actor.Id ? "Bạn" : name.Length > 0 ? name : fallback;
    private static string Money(long value) => Kit.N(value) + " ₫";
    private static string Stamp(DateTimeOffset? at)
    {
        if (at is null) return "—";
        var local = at.Value.ToOffset(TimeSpan.FromHours(7));
        return local.Year == DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year ? local.ToString("HH:mm dd/MM") : local.ToString("dd/MM/yyyy");
    }
    private static string Meta(string who, DateTimeOffset? at) => at is null ? who : who.Length == 0 ? Stamp(at) : $"{who} · {Stamp(at)}";
    // Where the money goes back to: simulated money of the method the customer used, and store credit to the balance.
    private static string Split(long total, long credit, string method)
    {
        var cash = total - credit;
        return string.Join(", ", new[] { cash > 0 ? $"{Money(cash)} tiền mô phỏng ({PaymentsView.MethodLabel(method)})" : "", credit > 0 ? $"{Money(credit)} về số dư mua hàng" : "" }.Where(x => x.Length > 0));
    }
    // The queue a case waits in, and since when; settled cases by when they settled.
    private static DateTimeOffset? Since(RefundCase c) => c.Queue switch
    {
        "failed" => c.Refunds.Count > 0 ? Kit.When(c.Refunds[^1], "at") ?? c.Opened : c.Opened,
        "done" => c.LastRefund ?? c.Opened,
        "none" when c.NoRefund.ValueKind == JsonValueKind.Object => Kit.When(c.NoRefund, "at") ?? c.Opened,
        _ => c.Opened
    };

    // ------------------------------------------------------------------ layout
    // The hint names everything a search reads while it fits whole; a narrower box keeps the one word that matters.
    // Fitted again with each layout of the page, by which time the title row has given the box its final width.
    private void FitHint()
    {
        const string whole = "Tìm mã đơn, khách, chứng từ";
        var room = search.Box.ClientSize.Width - this.S(4);
        var hint = new[] { whole, "Tìm khoản", "Tìm" }.First(x => x == "Tìm" || TextRenderer.MeasureText(x, search.Box.Font).Width <= room);
        if (search.Box.PlaceholderText != hint) search.Box.PlaceholderText = hint;
    }
    protected override void Arrange(Rectangle area)
    {
        FitHint();
        var gap = this.S(Compact ? 8 : 12);
        stacked = this.Logical(area.Width) < 860;
        var side = this.S(this.Logical(area.Width) < 1100 ? 400 : 470);
        var left = stacked ? area.Width : area.Width - side - gap;
        // The groups lead both the ledger and the case beside it, so they take the whole width; the band and the ledger
        // share the left, and the case keeps the height below the groups. On a narrow page the case opens over all of it.
        var top = !(stacked && detailOpen);
        var y = area.Top;
        steps.Visible = top;
        if (top)
        {
            var row = this.S(36);
            FitSteps(area.Width);
            steps.SetBounds(area.Left, y, Math.Min(area.Width, steps.PreferredWidth), row);
            y += row + gap;
        }
        var below = y;
        band.Visible = top;
        if (top) { band.SetBounds(area.Left, y, left, band.PreferredHeight); y += band.PreferredHeight + gap; }
        listCard.Visible = top;
        listCard.SetBounds(area.Left, y, left, Math.Max(this.S(120), area.Bottom - y));
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        preview.SetBounds(stacked ? area.Left : area.Right - side, stacked ? area.Top : below, stacked ? area.Width : side, stacked ? area.Height : area.Bottom - below);
        PinDecision();
        var width = this.Logical(listCard.Width);
        // Every column keeps its least width: the source goes first, then the time, before anything is cut.
        list.Columns["Source"]!.Visible = width >= 770;
        list.Columns["When"]!.Visible = width >= 610;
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
        // The legend sits at the right of the ledger's header, as far as the title leaves room; the scale note goes first.
        var title = TextRenderer.MeasureText(listCard.Title, Kit.Section, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(16)
            + (listCard.PillText.Length > 0 ? TextRenderer.MeasureText(listCard.PillText, Kit.SmallStrong).Width + this.S(28) : 0);
        var room = listCard.Width - title - this.S(32);
        var width = Math.Min(legend.PreferredWidth, room);
        legend.Visible = width >= legend.ShortWidth && !empty.Visible;
        legend.SetBounds(listCard.Width - width - this.S(14), this.S(12), Math.Max(0, width), this.S(26));
        var inner = new Rectangle(this.S(2), header, listCard.Width - this.S(4), Math.Max(0, listCard.Height - header - this.S(8)));
        list.Bounds = empty.Bounds = inner;
    }
    private int ArrangePreview(int width)
    {
        if (shown is null) return 0;
        var flow = new SidePanel.Flow(preview, width, 10);
        var pill = pState.Measure();
        var oneLine = TextRenderer.MeasureText(pName.Text, pName.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(12) + pill <= flow.Width;
        if (oneLine) flow.Pair(pName, pState, pill, Math.Max(this.S(30), flow.Wrap(pName, 1)), 2);
        else { flow.Put(pName, true, flow.Wrap(pName, 2), 2); flow.Put(pState, true, this.S(26), 6, pill); }
        flow.Put(pIdentity, pIdentity.Text.Length > 0, flow.Wrap(pIdentity, 3), 10);
        // The steps go first when the panel runs short: the money, where it goes and the latest event stay in view.
        flow.Put(pSteps, flow.Y + this.S(54 + 12 + 76 + 10) + flow.Wrap(pSplit, 4) + this.S(12 + 30 + 56) <= preview.Facts.Height, this.S(54), 12);
        // A short panel gets the figures on one line, so they show whole above the footer instead of cut in half.
        var roomy = flow.Y + this.S(76 + 10) <= preview.Facts.Height;
        flow.Put(pFigures, true, this.S(roomy ? 76 : 46), 10);
        flow.Put(pSplit, pSplit.Text.Length > 0, flow.Wrap(pSplit, 4), 12);
        flow.Put(pHistoryTitle, pHistory.Entries.Count > 0, this.S(24), 6);
        flow.Put(pHistory, pHistory.Entries.Count > 0, pHistory.Measure(flow.Width), 12);
        if (!preview.Footer.EditorPinned && decision.Visible) flow.Put(decision, true, ArrangeDecision(flow.Width), 10);
        return flow.Y;
    }
    // The result choice stays beside the button it changes unless that leaves the case itself too little room.
    private void PinDecision()
    {
        if (preview.Height < 60) return;
        preview.Footer.EditorPinned = true;
        var width = Math.Max(60, preview.Width - 2);
        terse = false;
        var pin = preview.Footer.Place(width, false) <= preview.Height * .6;
        if (!pin) { terse = true; pin = preview.Footer.Place(width, false) <= preview.Height * .6; }
        if (!pin) terse = false;
        outcomeTitle.Visible = !terse;
        preview.Footer.EditorPinned = pin;
        var home = pin ? (Control)preview.Footer : preview.Facts.Body;
        if (decision.Parent != home) decision.Parent = home;
    }
    private int ArrangeDecision(int width)
    {
        var top = terse ? 0 : this.S(22);
        outcomeTitle.SetBounds(0, 0, width, this.S(20));
        outcomes.SetBounds(0, top, Math.Min(width, outcomes.PreferredWidth), this.S(36));
        return top + this.S(36);
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            List<JsonElement> rows;
            try { rows = await Kit.AllRows(Api, "refund_cases", "", 10, token, x => cut = x); }
            // An API built before this page has no such read: say what to do instead of "module not found".
            catch (ApiException ex) when (ex.Code == "NOT_FOUND") { throw new InvalidOperationException("Máy chủ đang chạy bản cũ, chưa có đường đọc khoản hoàn tiền. Chạy API từ mã nguồn hiện tại rồi bấm Làm mới."); }
            return (rows, cut);
        }, data =>
        {
            truncated = data.cut;
            failedId = failure = "";
            all = data.rows.Select(x => new RefundCase(x)).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            if (state.Length == 0) state = all.Any(x => x.Queue == "todo") ? "todo" : all.Any(x => x.Queue == "failed") ? "failed" : "done";
            Summarise();
            Bind();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được khoản hoàn tiền", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
    }
    private void Summarise()
    {
        foreach (var (key, _, _) in Queues)
        {
            var rows = all.Where(x => x.Queue == key).ToList();
            steps.SetCount(key, rows.Count, truncated);
            // The owner's own work: what is still to refund or to confirm, and the refunds to try again.
            steps.SetMark(key, role == "owner" && key is "todo" or "failed" && rows.Count > 0);
        }
        steps.Select(state, false);
        FillBand();
    }
    /// <summary>What the open group shows in the ledger, by the queue: the amount still owed, or what went back.</summary>
    private long Value(RefundCase c) => state switch { "done" => c.Refunded, "none" => 0, _ => c.Remaining };
    // The band: the group's total and how it splits by source, before any search or source is chosen.
    private void FillBand()
    {
        var rows = all.Where(x => x.Queue == state).ToList();
        var count = Kit.N(rows.Count) + " khoản";
        var oldest = rows.Select(Since).Where(x => x is not null).DefaultIfEmpty().Min();
        var latest = rows.Select(Since).Where(x => x is not null).DefaultIfEmpty().Max();
        var confirm = rows.Count(x => x.NeedsConfirm);
        var wait = oldest is null ? "" : " · lâu nhất " + Kit.Waiting(oldest);
        var (caption, figure, sub) = state switch
        {
            "todo" => ("Còn phải hoàn", Money(rows.Sum(x => x.Remaining)),
                rows.Count == 0 ? "không có khoản chờ hoàn" : confirm > 0 ? $"{count} · {Kit.N(confirm)} chờ xác nhận{wait}|{count}{wait}|{count}" : $"{count}{wait}|{count}"),
            "failed" => ("Chờ thử lại", Money(rows.Sum(x => x.Remaining)), rows.Count == 0 ? "không có lần hoàn lỗi" : $"{count}{wait}|{count}"),
            "done" => ("Đã trả khách", Money(rows.Sum(x => x.Refunded)), rows.Count == 0 ? "chưa có khoản đã hoàn" : $"{count} · gần nhất {Stamp(latest)}|{count}"),
            _ => ("Không cần hoàn", count, "khách chưa trả tiền nên không hoàn|khách chưa trả tiền")
        };
        var sources = rows.GroupBy(x => SourceLabel(x).Text)
            .Select(g => new BandSource(g.Key, g.Key, g.Sum(Value), g.Count(), g.All(x => x.NeedsConfirm) ? "chờ xác nhận" : state == "none" ? "khách chưa trả" : ""))
            .OrderByDescending(x => x.Amount).ThenByDescending(x => x.Count).ThenBy(x => x.Title, StringComparer.CurrentCulture).ToList();
        band.Fill(caption, figure, sub, sources, state == "done" ? LedgerPaint.Refunded : LedgerPaint.Owed, state != "none");
    }
    private void Select(string key)
    {
        if (working) { steps.Select(state, false); return; }
        sent = "";
        sentWarning = false;
        state = key;
        band.Reset();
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
    /// <summary>The ledger bar of a case: what the customer paid, laid out as what went back, then what is still owed.</summary>
    internal static KitBar Bar(RefundCase c, long scale) => new(scale, (c.Refunded, LedgerPaint.Refunded), (c.Remaining, LedgerPaint.Owed));
    private KitCell AmountCell(RefundCase c, long scale) => state switch
    {
        "done" => new KitCell(Money(c.Refunded), "", Bold: true, Order: c.Refunded, Bar: Bar(c, scale)),
        "none" => new KitCell(Money(c.Paid), c.Paid == 0 ? "chưa thu" : "", Color: Ui.Muted, Order: c.Paid),
        _ => c.NeedsConfirm ? new KitCell(Money(0), "chưa thu tiền", Color: Ui.Muted, Order: 0L) : new KitCell(Money(c.Remaining), c.RemainingCredit > 0 ? $"{Money(c.RemainingCredit)} về số dư" : "", Bold: true, Order: c.Remaining, Bar: Bar(c, scale))
    };
    private KitCell StateCell(RefundCase c)
    {
        var (text, tone) = StateLabel(c);
        var sub = c.Queue switch
        {
            "todo" when c.NeedsConfirm => "không có gì để hoàn",
            "todo" => role == "owner" ? "việc của bạn" : "chủ cửa hàng hoàn",
            "failed" => c.Failed > 1 ? $"{Kit.N(c.Failed)} lần lỗi" : "lần trước lỗi",
            "none" when c.NoRefund.ValueKind == JsonValueKind.Object => "đã xác nhận",
            "none" => c.Paid == 0 ? "khách chưa trả" : "",
            _ => ""
        };
        return new KitCell(text, sub, tone);
    }
    private void Bind(string? select = null)
    {
        if (disposing || state.Length == 0) return;
        var q = search.Box.Text.Trim();
        var digits = new string(q.Where(char.IsAsciiDigit).ToArray());
        var source = band.Chosen;
        var rows = all.Where(x => x.Queue == state && (source.Length == 0 || SourceLabel(x).Text == source) && (q.Length == 0 || new[] { x.OrderNo, x.Customer, x.CreditNoteNo, SourceLabel(x).Text, SourceLabel(x).Sub }.Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase))
            || digits.Length >= 3 && digits.Length == q.Replace(".", "").Replace(",", "").Trim().Length && new[] { x.Remaining, x.Paid, x.Refunded }.Any(v => v.ToString(CultureInfo.InvariantCulture).Contains(digits, StringComparison.Ordinal))));
        var open = state is "todo" or "failed";
        // Oldest first while money is still owed; newest first once settled.
        var visible = (open ? rows.OrderBy(Since) : rows.OrderByDescending(Since)).ToList();
        // One scale for the whole group, so a line's bar compares with every other line's, whatever is searched.
        var scale = all.Where(x => x.Queue == state).Select(x => x.Paid).DefaultIfEmpty().Max();
        list.Columns["Amount"]!.HeaderText = state switch { "done" => "Đã hoàn", "none" => "Khách đã trả", _ => "Còn hoàn" };
        list.Columns["When"]!.HeaderText = state switch { "done" => "Hoàn lúc", "none" => "Xong lúc", "failed" => "Lỗi lúc", _ => "Chờ từ" };
        empty.Visible = false;
        list.Fill(visible.Select(x =>
        {
            var (source, sub) = SourceLabel(x);
            var since = Since(x);
            return new KitRow(x.Id, x, new KitCell(x.OrderNo, x.Customer.Length > 0 ? x.Customer : "Khách chưa có tên", Bold: true),
                new KitCell(source, x.CreditNoteNo.Length > 0 ? x.CreditNoteNo : sub, Color: Ui.Ink),
                AmountCell(x, scale), StateCell(x),
                // Settled rows: the hour over the day, so neither is cut in a narrow column.
                open ? new KitCell(Kit.Waiting(since), Kit.Day(since), Color: Ui.Muted, Order: -(since?.ToUnixTimeSeconds() ?? 0))
                    : new KitCell(since is { } at ? at.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm") : "—", Kit.Day(since), Color: Ui.Muted, Order: since?.ToUnixTimeSeconds() ?? 0));
        }).ToList(), select ?? list.SelectedKey);
        var title = Queues.First(x => x.Key == state).Title;
        listCard.Title = source.Length > 0 ? $"{title} · {source}" : title;
        // The band already counts the whole group; the ledger says so only when a search or a source narrows it.
        var whole = all.Count(x => x.Queue == state);
        listCard.SetPill(visible.Count < whole ? $"{Kit.N(visible.Count)} / {Kit.N(whole)} khoản" : "", Tone.Neutral);
        if (visible.Count == 0)
        {
            if (q.Length > 0) ShowEmpty("Không có khoản phù hợp", source.Length > 0 ? $"Từ khóa chỉ tìm trong nhóm đang mở, nguồn {source}." : "Từ khóa chỉ tìm trong nhóm đang mở.", "Xóa từ khóa", () => search.Box.Clear());
            else if (state == "todo")
            {
                var failed = all.Any(x => x.Queue == "failed");
                ShowEmpty("Không còn khoản chờ hoàn", failed ? "Còn khoản hoàn lỗi cần thử lại." : "Chứng từ giảm của trả hàng, Care và đơn hủy đã thu tiền sẽ chờ hoàn tại đây.",
                    failed ? "Xem khoản hoàn lỗi" : "", failed ? () => Select("failed") : null);
            }
            else ShowEmpty("Không có khoản " + title.ToLowerInvariant(), "Khoản hoàn tiền sẽ xuất hiện tại đây khi tới bước này.");
            ShowRecord(null);
        }
        else if (list.SelectedSource is RefundCase current) ShowRecord(current);
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; ArrangeList(); return; }
        Status.ForeColor = Ui.Muted;
        Status.Text = $"{Kit.N(visible.Count)} khoản" + (open ? ", chờ lâu nhất ở trên" : ", mới nhất ở trên") + (source.Length > 0 ? $" · chỉ nguồn {source}, chọn lại ô nguồn để xem tất cả" : "") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn khoản cũ chưa tải" : "") + " · ↑↓ chọn · Ctrl+F tìm · F5 làm mới";
        ArrangeList();
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(RefundCase? c)
    {
        if (disposing) return;
        if (c is null) { shown = null; preview.ShowEmpty("Chưa chọn khoản hoàn", "Chọn một dòng để xem khách đã trả bao nhiêu, đã hoàn bao nhiêu và còn hoàn bao nhiêu."); return; }
        var changed = shown?.Id != c.Id;
        shown = c;
        pName.Text = c.OrderNo;
        var (label, tone) = StateLabel(c);
        pState.Set(label, tone);
        var (source, sub) = SourceLabel(c);
        pIdentity.Text = string.Join(" · ", new[] { c.Customer, sub.Length > 0 ? $"{source}, {sub.ToLowerInvariant()}" : source, c.CreditNoteNo }.Where(x => x.Length > 0));
        var origin = c.ForOrder ? "Khách trả tiền" : "Chứng từ giảm";
        var end = c.Source switch { "return" => "Đóng hồ sơ trả hàng", "care" => "Đóng hồ sơ Care", _ => "Xong" };
        switch (c.Queue)
        {
            case "todo" when c.NeedsConfirm: pSteps.Set(1, Tone.Warn, origin, "Xác nhận không hoàn", end); break;
            case "todo": pSteps.Set(1, Tone.Accent, origin, "Hoàn tiền", end); break;
            case "failed": pSteps.Set(1, Tone.Bad, origin, "Hoàn lỗi, thử lại", end); break;
            case "done": pSteps.Set(2, Tone.Good, origin, "Đã hoàn", end); break;
            default: pSteps.Set(2, Tone.Neutral, origin, "Không cần hoàn", end); break;
        }
        pFigures.Set(("Khách đã trả", Money(c.Paid), Ui.Ink), ("Đã hoàn", Money(c.Refunded), c.Refunded > 0 ? Ui.Success : Ui.Muted), ("Còn hoàn", Money(c.Remaining), c.Remaining > 0 ? Ui.Primary : Ui.Muted));
        pSplit.Text = c.Remaining > 0 ? "Hoàn về đúng nguồn khách đã trả: " + Split(c.Remaining, c.RemainingCredit, c.Method) + "."
            : c.Refunded > 0 ? "Khách đã nhận lại toàn bộ phần đã trả cho khoản này."
            : c.ForOrder ? "" : c.CodPending ? $"Chứng từ giảm {Money(c.Credit)}, nhưng cửa hàng chưa ghi khoản thu nào cho phần này: tiền thu hộ COD của đơn chưa đối soát. Nếu bưu tá đã thu tiền, khoản hoàn sẽ hiện ở đây sau khi ghi khoản thu."
            : $"Chứng từ giảm {Money(c.Credit)}, nhưng khách chưa trả đồng nào cho phần này" + (c.Source == "shipment" ? " (COD chưa thu vì đơn không giao được)." : ".");
        FillHistory(c);
        if (changed) { ResetDecision(); preview.Facts.ToTop(); }
        preview.ShowRecord(true);
        Evaluate();
    }
    private void FillHistory(RefundCase c)
    {
        var entries = new List<CaseTimeline.Entry>();
        var (source, sub) = SourceLabel(c);
        if (c.ForOrder)
            entries.Add(new($"Khách trả {Money(c.Paid)}", Meta(c.Customer, c.Opened), c.Source switch { "late" => "Tiền về sau khi đơn đã quá hạn giữ hàng", "expired" => "Đơn đã hết hạn", _ => "Đơn đã hủy" }, "", Tone.Info));
        else
            entries.Add(new($"Lập chứng từ giảm {Money(c.Credit)}", Meta(Person(c.ApprovedBy, c.ApprovedByName, "Chủ cửa hàng"), c.Opened),
                string.Join(" · ", new[] { c.CreditNoteNo, sub.Length > 0 ? $"{source}, {sub.ToLowerInvariant()}" : source }.Where(x => x.Length > 0)), c.Reason, Tone.Info));
        foreach (var refund in c.Refunds)
        {
            var amount = PaymentAttempt.Money(refund, "amountVnd");
            var who = Meta(Person(Ui.Text(refund, "by"), Ui.Text(refund, "byName"), "Chủ cửa hàng"), Kit.When(refund, "at"));
            if (Ui.Text(refund, "status") == "completed")
                entries.Add(new($"Hoàn {Money(amount)}", who, "Đã trả về " + Split(amount, PaymentAttempt.Money(refund, "creditVnd"), c.Method), "", Tone.Good));
            else if (Ui.Text(refund, "status") == "failed")
                entries.Add(new($"Hoàn {Money(amount)} thất bại", who, "Không chuyển tiền, có thể thử lại", "", Tone.Bad));
            else entries.Add(new($"Hoàn {Money(amount)}", who, Ui.Text(refund, "status"), "", Tone.Info));
        }
        if (c.NoRefund.ValueKind == JsonValueKind.Object)
            entries.Add(new("Xác nhận không cần hoàn", Meta(Person(Ui.Text(c.NoRefund, "by"), Ui.Text(c.NoRefund, "byName"), "Chủ cửa hàng"), Kit.When(c.NoRefund, "at")),
                $"Khách chưa trả tiền cho phần này, {CaseWord(c)} đã đóng", "", Tone.Neutral));
        entries.Reverse();
        // The step still to come, when someone else holds it; the owner's own step is the button below.
        if (role != "owner" && c.Queue is "todo" or "failed")
            entries.Insert(0, new(c.NeedsConfirm ? "Chờ chủ cửa hàng xác nhận không cần hoàn" : c.Queue == "failed" ? $"Chờ chủ cửa hàng thử hoàn lại {Money(c.Remaining)}" : $"Chờ chủ cửa hàng hoàn {Money(c.Remaining)}", "", "", "", Tone.Neutral, true));
        pHistory.Set(entries);
    }

    // ------------------------------------------------------------------ decision
    private bool Actionable(RefundCase c) => role == "owner" && (c.Remaining > 0 || c.NeedsConfirm);
    private void ResetDecision()
    {
        outcomes.Select("success", false);
        failedId = failure = "";
    }
    private string After(RefundCase c) => c.Source switch { "return" => "Hồ sơ trả hàng sẽ đóng.", "care" => "Hồ sơ Care chuyển sang Đã hoàn.", _ => "" };
    // What pressing will do, from the facts the server uses.
    private (string Text, Tone Tone) Effect(RefundCase c, string outcome)
    {
        if (c.NeedsConfirm && c.CodPending) return ($"Nếu bưu tá đã thu tiền COD, ghi khoản thu ở Thanh toán trước. Xác nhận sẽ đóng {CaseWord(c)}, không chuyển tiền.", Tone.Warn);
        if (c.NeedsConfirm) return ($"Xác nhận sẽ đóng {CaseWord(c)}, không tạo khoản hoàn, không chuyển tiền. Khách nhận thông báo.", Tone.Info);
        if (outcome == "failed") return ($"Ghi một lần hoàn thất bại: không chuyển tiền. {Money(c.Remaining)} chuyển sang Hoàn lỗi để thử lại.", Tone.Info);
        return (string.Join(" ", new[] { $"Hoàn {Money(c.Remaining)} về đúng nguồn khách đã trả.", After(c), "Khách nhận thông báo." }.Where(x => x.Length > 0)), Tone.Info);
    }
    private (string Text, Tone Tone) Settled(RefundCase c) => c.Queue switch
    {
        "todo" when c.NeedsConfirm && c.CodPending => ($"Tiền thu hộ COD của đơn này chưa đối soát. Ghi khoản thu ở trang Thanh toán nếu bưu tá đã thu tiền; nếu không, chủ cửa hàng xác nhận không cần hoàn.", Tone.Warn),
        "todo" when c.NeedsConfirm => ($"Khách chưa trả tiền cho phần này. Chủ cửa hàng xác nhận không cần hoàn để đóng {CaseWord(c)}.", Tone.Info),
        "todo" => ($"Chủ cửa hàng hoàn {Money(c.Remaining)} cho khách. Trang này giúp bạn trả lời khách khi được hỏi.", Tone.Info),
        "failed" => ($"Lần hoàn trước thất bại, chưa chuyển tiền. Chủ cửa hàng hoàn lại {Money(c.Remaining)}.", Tone.Warn),
        "done" => ($"Đã hoàn đủ {Money(c.Refunded)} cho khách. Không còn gì để hoàn.", Tone.Good),
        _ when c.NoRefund.ValueKind == JsonValueKind.Object => ($"Không có khoản thu để hoàn. Đã xác nhận và đóng {CaseWord(c)}.", Tone.Neutral),
        _ => (c.Source == "shipment" ? "Đơn không giao được, COD chưa thu nên không có gì để hoàn." : "Khách chưa trả tiền cho phần này nên không có gì để hoàn.", Tone.Neutral)
    };
    private void Evaluate()
    {
        if (shown is not { } c || act is null) return;
        var acting = Actionable(c);
        var outcome = c.NeedsConfirm ? "success" : Outcome;
        var (text, tone) = failedId == c.Id ? (failure, failureTone) : acting ? Effect(c, outcome) : Settled(c);
        preview.Footer.Notice.Show(text, tone);
        act.Text = act.AccessibleName = c.NeedsConfirm ? "Xác nhận không cần hoàn" : outcome == "failed" ? "Ghi hoàn thất bại" : $"Hoàn {Money(c.Remaining)}";
        act.AccessibleDescription = text;
        preview.Footer.Show(act, acting);
        act.Enabled = acting && !working;
        decision.Visible = acting && !c.NeedsConfirm;
        foreach (Control segment in outcomes.Controls) segment.Enabled = !working;
        var linked = c.ReturnId.Length > 0 || c.ClaimId.Length > 0;
        openCase.Text = openCase.AccessibleName = c.ReturnId.Length > 0 ? "Mở hồ sơ trả hàng" : "Mở hồ sơ Care";
        preview.Footer.Show(openCase, linked);
        preview.Footer.Show(showOrder, !linked && c.OrderId.Length > 0);
        preview.Footer.Show(showPayment, c.NeedsConfirm && c.CodPending);
        // While the owner decides, one way out besides the button keeps the outcome choice in view; the invoice is a
        // step away in the case or the order.
        preview.Footer.Show(showInvoice, Guid.TryParse(c.InvoiceId, out _) && !(acting && (linked || c.OrderId.Length > 0)));
        PinDecision();
        preview.Refit();
    }
    private void OpenDetail()
    {
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); }
        if (act.Visible && act.Enabled && act.CanFocus) act.Focus();
        else if (openCase.Visible && openCase.CanFocus) openCase.Focus();
        else if (showOrder.Visible && showOrder.CanFocus) showOrder.Focus();
    }
    private async Task OpenCaseAsync()
    {
        if (shown is not { } c) return;
        if (c.ReturnId.Length > 0) await openRecord("returns", c.ReturnId);
        else if (c.ClaimId.Length > 0) await openRecord("warranty", c.ClaimId);
    }
    private async Task OpenInvoiceAsync()
    {
        if (shown is not { } c || !Guid.TryParse(c.InvoiceId, out var id)) return;
        try { using var form = new InvoiceDetailForm(Api, id); await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
        catch (Exception ex) { if (!IsDisposed) Ui.ShowError(this, ex); }
    }
    /// <summary>Selects the case of a credit note, an order, a refund or the case id itself, e.g. from Trả hàng, Thanh toán or the overview.</summary>
    internal async Task FocusAsync(string id)
    {
        id = id.StartsWith("order:", StringComparison.Ordinal) ? id[6..] : id;
        RefundCase? Find() => all.FirstOrDefault(x => x.Id == id || x.CreditNoteId == id || x.Refunds.Any(r => Ui.Text(r, "id") == id))
            ?? all.Where(x => x.OrderId == id || x.ReturnId == id || x.ClaimId == id).OrderBy(x => x.Queue switch { "todo" => 0, "failed" => 1, "done" => 2, _ => 3 }).FirstOrDefault();
        if (!HasLoaded || Find() is null) await RefreshAsync();
        if (IsDisposed) return;
        if (Find() is not { } c)
        {
            sent = "Không thấy khoản hoàn tiền này. Đơn chưa thu tiền hoặc chưa có chứng từ giảm. Bấm Làm mới nếu vừa có thay đổi.";
            sentWarning = true;
            Status.ForeColor = Ui.Warning;
            Status.Text = sent;
            return;
        }
        state = c.Queue;
        band.Reset();
        search.Box.Clear();
        Summarise();
        Bind(c.Id);
        list.SelectKey(c.Id);
        ShowRecord(c);
        if (stacked) { detailOpen = true; Rearrange(); }
        list.Focus();
    }

    // ------------------------------------------------------------------ command
    private async Task ExecuteAsync()
    {
        if (working || shown is not { } c || !Actionable(c)) return;
        sent = "";
        sentWarning = false;
        failedId = failure = "";
        var outcome = c.NeedsConfirm ? "success" : Outcome;
        // The server takes the case and works out the amount itself; the page never sends a sum.
        var input = c.ForOrder ? new Dictionary<string, object?> { ["orderId"] = c.OrderId, ["outcome"] = outcome } : new Dictionary<string, object?> { ["creditNoteId"] = c.CreditNoteId, ["outcome"] = outcome };
        var index = list.CurrentRow?.Index ?? 0;
        var next = index + 1 < list.Rows.Count ? (list.Rows[index + 1].Tag as KitRow)?.Key : index > 0 ? (list.Rows[index - 1].Tag as KitRow)?.Key : null;
        bool done = false, elsewhere = false;
        working = true;
        Evaluate();
        using (Ui.Busy(act, c.NeedsConfirm ? "Đang xác nhận…" : "Đang hoàn…"))
        {
            try
            {
                var result = await Api.CommandAsync("execute_refund", input, Api.PendingCommands.For("execute_refund", input));
                Api.PendingCommands.Succeeded("execute_refund", input);
                var status = Ui.Text(result, "status");
                var total = PaymentAttempt.Money(result, "totalVnd");
                var closed = Ui.Text(result, "closedReturnId").Length > 0 || Ui.Text(result, "closedClaimId").Length > 0;
                (sent, sentWarning) = status switch
                {
                    "completed" => ($"{c.OrderNo}: đã hoàn {Money(total)} cho khách" + (total != c.Remaining ? $", theo số mới nhất của máy chủ (trang đang hiện {Money(c.Remaining)})" : "") + "." + (After(c) is { Length: > 0 } after ? " " + after.Replace("sẽ đóng", "đã đóng").Replace("chuyển sang", "đã chuyển sang") : ""), total != c.Remaining),
                    "failed" => ($"{c.OrderNo}: đã ghi lần hoàn {Money(total)} thất bại, chưa chuyển tiền. Khoản này ở Hoàn lỗi để thử lại.", true),
                    "no_payment_to_refund" when c.NeedsConfirm && closed => ($"{c.OrderNo}: đã xác nhận không cần hoàn. {char.ToUpper(CaseWord(c)[0], CultureInfo.CurrentCulture) + CaseWord(c)[1..]} đã đóng, không tạo khoản hoàn.", false),
                    "no_payment_to_refund" when c.NeedsConfirm => ($"{c.OrderNo}: {CaseWord(c)} đã được đóng ở phiên khác nên không ghi gì thêm.", true),
                    "no_payment_to_refund" => ($"{c.OrderNo}: không còn gì để hoàn. Khoản này vừa được hoàn ở phiên khác nên không hoàn thêm.", true),
                    _ => ($"{c.OrderNo}: máy chủ trả về «{status}». Bấm Làm mới để xem kết quả.", true)
                };
                // Someone else got there first: show the case where it is now, with their step in its history.
                elsewhere = status == "no_payment_to_refund" && !(c.NeedsConfirm && closed) || status == "completed" && total != c.Remaining;
                done = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                var unknown = ex is HttpRequestException or OperationCanceledException;
                if (ex is ApiException { Code: "STATE_CONFLICT" or "NOT_FOUND" })
                {
                    // The credit note or the order moved on elsewhere. Show the case as it is now, with what happened.
                    working = false;
                    await RefreshAsync();
                    if (IsDisposed) return;
                    sent = $"{c.OrderNo}: {Ui.Error(ex)} Danh sách vừa được làm mới, chưa hoàn gì thêm.";
                    sentWarning = true;
                    if (all.Any(x => x.Id == c.Id)) await FocusAsync(c.Id); else { Status.ForeColor = Ui.Warning; Status.Text = sent; }
                    return;
                }
                failedId = c.Id;
                failureTone = unknown ? Tone.Warn : Tone.Bad;
                failure = unknown ? "Chưa rõ kết quả vì kết nối ngắt khi gửi. Bấm Làm mới để xem đã hoàn chưa. Bấm lại vẫn an toàn: máy chủ nhận ra yêu cầu cũ, không hoàn hai lần."
                    : Ui.Error(ex);
                Status.ForeColor = Ui.Warning;
                Status.Text = unknown ? $"{c.OrderNo}: chưa rõ kết quả hoàn tiền. Bấm Làm mới để kiểm tra." : $"{c.OrderNo}: chưa hoàn được. {Ui.Error(ex)}";
            }
            finally { working = false; if (!IsDisposed) Evaluate(); }
        }
        if (IsDisposed || !done) return;
        var stay = c.Id;
        shown = null;
        await RefreshAsync();
        if (IsDisposed) return;
        if (elsewhere && all.Any(x => x.Id == stay)) { await FocusAsync(stay); return; }
        // Move on to the next case in the same queue; the one just handled is in another queue now.
        if (all.FirstOrDefault(x => x.Id == stay) is { } moved && moved.Queue == state) { list.SelectKey(stay); ShowRecord(moved); }
        else if (next is not null && list.SelectKey(next) && list.SelectedSource is RefundCase following) ShowRecord(following);
        list.Focus();
    }
    internal override bool CanLeave() => !working;
    internal override bool HasPendingWrite => working;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }
}
