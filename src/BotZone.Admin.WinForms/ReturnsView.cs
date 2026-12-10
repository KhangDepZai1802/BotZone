using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>One return request. The server keeps each step's own words on the case and returns them, oldest first, as
/// <c>history</c>, with the items the customer is returning and the photos attached to the case.</summary>
internal sealed record ReturnCase(string Id, string OrderId, string CustomerId, string State, string Reason, DateTimeOffset? Created, string Raw, string InspectedBy, DateTimeOffset? Inspected, JsonElement Row)
{
    private JsonElement Result
    {
        get
        {
            if (Raw.Length == 0 || Raw[0] != '{') return default;
            try { using var doc = JsonDocument.Parse(Raw); return doc.RootElement.Clone(); } catch (JsonException) { return default; }
        }
    }
    internal static bool? Flag(JsonElement result, string key) => result.ValueKind == JsonValueKind.Object && result.TryGetProperty(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
    internal string Condition => Ui.Text(Result, "condition");
    internal bool? Eligible => Flag(Result, "eligible");
    internal IReadOnlyList<JsonElement> History => Ui.Rows(Row, "history");
    internal IReadOnlyList<JsonElement> Items => Ui.Rows(Row, "items");
    internal IReadOnlyList<JsonElement> Evidence => Ui.Rows(Row, "evidence");
    /// <summary>The latest entry of one step in the history, or default when the step has not happened.</summary>
    internal JsonElement Entry(string step) => History.LastOrDefault(x => Ui.Text(x, "step") == step);
    internal bool SentBack => Entry("sendback").ValueKind == JsonValueKind.Object;
    internal string Tracking => Ui.Text(Entry("sendback"), "trackingNo");
    internal string CreditNoteId => Ui.Text(Entry("decision"), "creditNoteId");
    /// <summary>The owner confirmed there was nothing to refund, which closed the case (D14).</summary>
    internal bool ClosedWithoutRefund => State == "closed" && Entry("norefund").ValueKind == JsonValueKind.Object;
    /// <summary>Refused by the owner after the warehouse checked the goods, so the goods are here and go back to the customer.</summary>
    internal bool GoodsHeld => State == "rejected" && (Inspected is not null || Condition.Length > 0);
    // A completed refund closes a credited case on the server; it stays with the credited ones here.
    internal string Queue => State switch { "requested" => "intake", "approved" or "received" => "inspect", "inspected" => "decide", "credited" or "closed" => "credited", _ => "rejected" };
    internal static ReturnCase Read(JsonElement row) => new(Ui.Text(row, "id"), Ui.Text(row, "order_id"), Ui.Text(row, "customer_id"), Ui.Text(row, "state"), Ui.Text(row, "reason"), Kit.When(row, "created_at"),
        Ui.Text(row, "inspection_result").Trim(), Ui.Text(row, "inspected_by"), Kit.When(row, "inspected_at"), row);
}

// Trả hàng: each request moves through intake (order staff), inspection (warehouse) and the credit decision (owner).
// Every role sees the whole case but acts only on its own step, and the page says what each step will do before it is pressed.
internal sealed class ReturnsView : WorkspacePage
{
    private static readonly (string Key, string Title, string Short)[] Queues =
        [("intake", "Chờ tiếp nhận", "Tiếp nhận"), ("inspect", "Chờ kiểm hàng", "Kiểm hàng"), ("decide", "Chờ quyết định", "Quyết định"), ("credited", "Đã lập chứng từ", "Chứng từ"), ("rejected", "Đã từ chối", "Từ chối")];
    private static readonly (string Key, string Label)[] ConditionSet = [("new", "Mới nguyên"), ("opened", "Đã mở hộp"), ("used", "Đã dùng"), ("faulty", "Lỗi")];
    private readonly Actor actor;
    private readonly string role;
    private readonly Action<string> navigate;
    private readonly Func<string, string, Task> openRecord;
    // The process as a board: one column per step, saying who takes it; the last column splits into the two outcomes.
    private static readonly (string Key, string Number, string Title, string Who)[] Steps = [("intake", "1", "Tiếp nhận", "Nhân viên đơn"), ("inspect", "2", "Kiểm hàng", "Kho"), ("decide", "3", "Quyết định", "Chủ cửa hàng")];
    private readonly CaseBoard board = new("returnBoard");
    private readonly Dictionary<string, LaneHead> heads = [];
    private readonly BranchHead outcomeHead = new("returnOutcome", "4", "Kết quả");
    private readonly Dictionary<string, LaneTab> branches = [];
    private readonly Dictionary<string, BoardLane> lanes = [];
    private readonly SearchField search = new("returnSearch", "Tìm mã đơn, khách, món, lý do");
    private readonly EmptyPanel empty = new("returnEmpty");
    private readonly SidePanel preview = new("returnPreview");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted), pWhen = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label pItemsTitle = Kit.Text("Hàng khách trả", Kit.Strong), pItemsNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag pState = new("returnState");
    private readonly StepStrip pSteps = new();
    private readonly CountFigures pFigures = new() { Name = "returnDates" };
    private readonly Label pHistoryTitle = Kit.Text("Diễn biến hồ sơ · mới nhất ở trên", Kit.Strong), pPhotosTitle = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly CaseTimeline pHistory = new("returnHistory");
    private readonly FlowLayoutPanel pPhotos = new() { Name = "returnPhotos", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty };
    // A list to read, not to pick from: the row is marked only while the list has the keyboard.
    private readonly KitGrid pItems = new("returnItems", "Hàng khách trả", headers: false, openOnClick: true, height: 44) { Flush = true };
    // The decision of the step this role owns, pinned beside its button.
    private readonly Panel decision = new() { Name = "returnDecision", BackColor = Ui.Surface };
    private readonly Label caption = Kit.Text("", Kit.SmallStrong, Ui.Muted), caption2 = Kit.Text("", Kit.SmallStrong, Ui.Muted);
    private readonly SegmentTabs intakeChoice = Segments("returnIntakeChoice", "Quyết định tiếp nhận", [("approve", "Duyệt gửi trả"), ("reject", "Từ chối")]);
    private readonly SegmentTabs conditionChoice = Segments("returnCondition", "Tình trạng thực nhận", ConditionSet);
    private readonly SegmentTabs eligibleChoice = Segments("returnEligible", "Kết luận", [("yes", "Đủ điều kiện trả"), ("no", "Không đủ điều kiện")]);
    private readonly SegmentTabs restockChoice = Segments("returnRestock", "Hàng sau khi duyệt", [("hold", "Giữ cách ly"), ("restock", "Về tồn bán mới")]);
    private readonly FlowLayoutPanel picks = new() { Name = "returnPicks", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly TextBox pTracking = new() { Name = "returnTracking", AccessibleName = "Mã vận đơn trả lại, bắt buộc", PlaceholderText = "Mã vận đơn gửi trả lại (bắt buộc)", MaxLength = 100, Font = Kit.Body };
    private readonly TextBox pNote = new() { Name = "returnNote", AccessibleName = "Ghi chú, bắt buộc", Multiline = true, AcceptsReturn = false, MaxLength = 2000, Font = Kit.Body };
    private readonly Control trackingFrame, noteFrame;
    private readonly Button act, receive, showOrder, showInvoice, refunds;
    private List<ReturnCase> all = [];
    private Dictionary<string, JsonElement> orders = [];
    private Dictionary<string, string> customers = [], staff = [];
    // What the server says is still owed for each credited case, keyed by return id. Empty where the role may not read refunds.
    private Dictionary<string, RefundCase> refundCases = [];
    // Evidence photos read once per session: an image, or why it could not be read.
    private readonly Dictionary<string, (Image? Image, string Missing)> photos = [];
    private readonly HashSet<string> loadingPhotos = [];
    private readonly Dictionary<string, JsonElement> details = [];
    private readonly HashSet<string> unreadable = [];
    private ReturnCase? shown;
    private string state = "", sent = "", mode = "", failedId = "", failure = "";
    // The branch the last column shows: credit notes or refusals.
    private string outcome = "credited";
    private Tone failureTone = Tone.Bad;
    private bool sentWarning, truncated, deciding, detailOpen, stacked, disposing;
    private int terse;
    private string pinnedFor = "";
    private int detailGeneration;

    internal string ActiveQueue => state;
    internal ReturnCase? Shown => shown;
    internal string Mode => mode;
    internal string Outcome => outcome;

    internal ReturnsView(ApiClient api, Actor actor, Action<string> navigate, Func<string, string, Task> openRecord) : base(api, "Trả hàng")
    {
        this.actor = actor;
        role = actor.Role;
        this.navigate = navigate;
        this.openRecord = openRecord;
        Subtitle = role switch
        {
            "order_staff" => "Tiếp nhận yêu cầu của khách và gửi trả lại hàng bị từ chối. Kho kiểm hàng, chủ cửa hàng lập chứng từ giảm.",
            "warehouse_staff" => "Kiểm hàng khách gửi về. Hàng nằm trong khu cách ly tới khi chủ cửa hàng quyết định.",
            _ => "Quyết định chứng từ giảm sau khi kho kiểm hàng. Hoàn tiền cho khách làm riêng ở trang Hoàn tiền."
        };
        // The search runs over the whole board, so it sits with the page actions rather than in one column.
        AddAction(new FixedHost(search, 300, 38) { Name = "returnSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, number, title, _) in Steps)
        {
            var head = new LaneHead("returnQueue_" + key, number, title);
            head.Click += (_, _) => Select(key);
            heads[key] = head;
            board.Add(head, Lane(key, title));
        }
        foreach (var (key, title) in new[] { ("credited", "Chứng từ"), ("rejected", "Từ chối") })
        {
            var tab = outcomeHead.Add(new LaneTab("returnQueue_" + key, title));
            tab.Click += (_, _) => Select(key);
            branches[key] = tab;
        }
        board.Add(outcomeHead, Lane("outcome", "Kết quả"), 1.3f);
        search.Box.TextChanged += (_, _) => { if (state.Length > 0) Bind(); };
        search.Submitted += () => { var lane = LaneOf(state).Cards.Count > 0 ? LaneOf(state) : lanes.Values.FirstOrDefault(l => l.Cards.Count > 0); if (lane is null) return; Picked(lane); lane.Focus(); };

        pItems.AddColumn("Item", "", 82, 200, sortable: false);
        pItems.AddColumn("Qty", "", 18, 48, true, false);
        foreach (var label in new[] { pName, pItemsNote, pPhotosTitle }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        pFigures.BackColor = pState.BackColor = Ui.Surface;
        trackingFrame = Ui.FrameInput(pTracking); trackingFrame.Dock = DockStyle.None;
        noteFrame = Ui.FrameInput(pNote); noteFrame.Dock = DockStyle.None;
        foreach (var tabs in new[] { intakeChoice, conditionChoice, eligibleChoice, restockChoice }) tabs.Changed += _ => Evaluate();
        pNote.TextChanged += (_, _) => { if (failedId.Length > 0) { failedId = ""; Evaluate(); } };
        decision.Controls.AddRange([caption, intakeChoice, conditionChoice, caption2, eligibleChoice, restockChoice, picks, trackingFrame, noteFrame]);
        decision.Visible = false;
        preview.Footer.SetEditor(decision, ArrangeDecision);
        preview.Facts.Body.Controls.AddRange([pName, pIdentity, pWhen, pState, pSteps, pItemsTitle, pItems, pItemsNote, pPhotosTitle, pPhotos, pHistoryTitle, pHistory, pFigures]);
        preview.Body = ArrangePreview;
        act = preview.Footer.Add(Ui.Button("Ghi nhận", async (_, _) => await ActAsync(false), true));
        act.Name = "returnAct";
        receive = preview.Footer.Add(Ui.Button("Nhận hàng, kiểm sau", async (_, _) => await ActAsync(true)));
        receive.Name = "returnReceive";
        receive.AccessibleDescription = "Ghi đã nhận hàng về kho. Hàng vào khu cách ly, kết quả kiểm ghi sau.";
        showOrder = preview.Footer.Add(Ui.Button("Mở đơn hàng", async (_, _) => { if (shown is { OrderId.Length: > 0 } r) await openRecord("orders", r.OrderId); }));
        showOrder.Name = "openReturnOrder";
        showInvoice = preview.Footer.Add(Ui.Button("Xem chứng từ trong hóa đơn", async (_, _) => await OpenInvoiceAsync()));
        showInvoice.Name = "openReturnInvoice";
        refunds = preview.Footer.Add(Ui.Button("Mở Hoàn tiền", async (_, _) => { if (shown is { } r) await openRecord("refunds", r.Id); }));
        refunds.Name = "openReturnRefunds";
        preview.ShowEmpty("Chưa chọn hồ sơ", "Chọn một hồ sơ để xem hàng khách trả, ảnh và diễn biến từng bước.");
        preview.BackRequested += () => { detailOpen = false; Rearrange(); LaneOf(state).Focus(); };
        Controls.AddRange([board, empty, preview]);
    }
    private BoardLane Lane(string key, string title)
    {
        var lane = new BoardLane("returnLane_" + key, "Cột " + title) { Key = key };
        lane.Picked += Picked;
        lane.Opened += _ => OpenDetail();
        lane.Across += (from, step) =>
        {
            var i = board.Columns.ToList().FindIndex(c => c.Lane == from) + step;
            if (i < 0 || i >= board.Columns.Count) return;
            var to = board.Columns[i].Lane;
            Picked(to);
            to.Focus();
        };
        lanes[key] = lane;
        return lane;
    }
    private BoardLane LaneOf(string key) => lanes[key is "credited" or "rejected" ? "outcome" : key];
    private static SegmentTabs Segments(string name, string label, (string Key, string Label)[] items)
    {
        var tabs = new SegmentTabs { Name = name, BackColor = Ui.Surface, AccessibleName = label };
        foreach (var (key, text) in items) tabs.Add(key, text);
        tabs.Clear();
        return tabs;
    }

    // ------------------------------------------------------------------ labels
    internal static string ReasonLabel(string reason) => reason switch { "defective" => "Sản phẩm lỗi", "wrong_item" => "Giao sai món", _ => reason };
    internal static string ConditionLabel(string condition) => condition switch { "new" => "Mới nguyên, đủ chuẩn bán mới", "opened" => "Đã mở hộp", "used" => "Đã qua sử dụng", "faulty" => "Lỗi", _ => condition };
    private string MyQueue => role switch { "order_staff" => "intake", "warehouse_staff" => "inspect", _ => "decide" };
    private static string Upper(string text) => text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
    private string OrderNo(ReturnCase r) => orders.GetValueOrDefault(r.OrderId) is { ValueKind: JsonValueKind.Object } o ? Ui.Text(o, "order_no") : "Đơn " + Kit.ShortId(r.OrderId);
    private string Customer(ReturnCase r) => customers.GetValueOrDefault(r.CustomerId) ?? "";
    private string Person(string id, string fallback) => id.Length == 0 ? fallback : id == actor.Id ? "Bạn" : staff.GetValueOrDefault(id) is { Length: > 0 } name ? name : fallback;
    private JsonElement OrderOf(ReturnCase r) => details.GetValueOrDefault(r.OrderId) is { ValueKind: JsonValueKind.Object } d && d.TryGetProperty("order", out var o) && o.ValueKind == JsonValueKind.Object ? o : default;
    private static string Stamp(DateTimeOffset? at)
    {
        if (at is null) return "—";
        var local = at.Value.ToOffset(TimeSpan.FromHours(7));
        return local.Year == DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year ? local.ToString("HH:mm dd/MM") : local.ToString("dd/MM/yyyy");
    }
    // The step this case waits for, in the list: what is being waited on, and since when.
    private static DateTimeOffset? Since(ReturnCase r) => r.State is "inspected" or "credited" or "rejected" ? r.Inspected ?? r.Created : r.Created;
    private (string Text, string Sub, Tone Tone) Step(ReturnCase r)
    {
        var mine = r.Queue == MyQueue;
        return r.State switch
        {
            "requested" => ("Chờ tiếp nhận", role == "order_staff" ? "việc của bạn" : "nhân viên đơn", mine ? Tone.Accent : Tone.Neutral),
            "approved" => ("Khách đang gửi hàng", role == "warehouse_staff" ? "kiểm khi hàng về" : "kho kiểm", mine ? Tone.Accent : Tone.Neutral),
            "received" => ("Hàng đã về kho", "chờ ghi kết quả kiểm", mine ? Tone.Accent : Tone.Neutral),
            "inspected" => r.Eligible switch { true => ("Kho: đủ điều kiện", ConditionLabel(r.Condition), mine ? Tone.Accent : Tone.Good), false => ("Kho: không đủ điều kiện", ConditionLabel(r.Condition), Tone.Warn), _ => ("Chưa có kết quả kiểm", "dữ liệu cũ", Tone.Warn) },
            "credited" => ("Đã lập chứng từ", role == "warehouse_staff" || Refunded(r) ? "" : refundCases.GetValueOrDefault(r.Id) is { NeedsConfirm: true } ? "không có khoản thu để hoàn" : "chưa hoàn tiền", Tone.Good),
            "closed" when r.ClosedWithoutRefund => ("Đã đóng", "không cần hoàn tiền", Tone.Neutral),
            "closed" => ("Đã hoàn tiền", "", Tone.Good),
            "rejected" => r.GoodsHeld ? ("Từ chối sau kiểm", r.SentBack ? "đã gửi trả lại" : "hàng chờ gửi trả lại", r.SentBack ? Tone.Neutral : Tone.Bad) : ("Từ chối tiếp nhận", "khách chưa gửi hàng", Tone.Neutral),
            _ => (r.State, "", Tone.Neutral)
        };
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        stacked = this.Logical(area.Width) < 860;
        var side = this.S(this.Logical(area.Width) < 1300 ? 400 : 440);
        var boardShown = !stacked || !detailOpen;
        var width = stacked ? area.Width : area.Width - side - gap;
        board.Visible = boardShown;
        board.Compact = Compact;
        board.SetBounds(area.Left, area.Top, width, area.Height);
        empty.Bounds = board.Bounds;
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        preview.SetBounds(stacked ? area.Left : area.Right - side, area.Top, stacked ? area.Width : side, area.Height);
        PinDecision();
    }
    private int ArrangePreview(int width)
    {
        if (shown is null) return 0;
        var flow = new SidePanel.Flow(preview, width, 10);
        // The step state sits beside the order number when both fit on one line; the request time is in the history.
        var pill = pState.Measure();
        var oneLine = TextRenderer.MeasureText(pName.Text, pName.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(12) + pill <= flow.Width;
        pWhen.Visible = !oneLine;
        if (oneLine) flow.Pair(pName, pState, pill, Math.Max(this.S(30), flow.Wrap(pName, 1)), 2);
        else
        {
            flow.Put(pName, true, flow.Wrap(pName, 2), 0);
        }
        flow.Put(pIdentity, pIdentity.Text.Length > 0, this.S(22), oneLine ? 8 : 6);
        if (!oneLine) flow.Pair(pWhen, pState, Math.Min(flow.Width / 2, pill), this.S(26), 10);
        // The steps are the map of the case: kept whenever the panel can show them with the heading, the rest scrolls.
        flow.Put(pSteps, flow.Y + this.S(54 + 12 + 90) <= preview.Facts.Height, this.S(54), 12);
        // What decides the next step comes first: at intake and inspection the goods and the customer's photos; for the
        // owner's decision, a send-back or a closed case, what the last step found (the history, newest first).
        void Goods()
        {
            var lines = pItems.Rows.Count;
            flow.Put(pItemsTitle, lines > 0, this.S(22), 2);
            flow.Put(pItems, lines > 0, Math.Min(6, lines) * this.S(44) + 2, 4);
            flow.Put(pItemsNote, pItemsNote.Text.Length > 0, flow.Wrap(pItemsNote, 4), 8);
            var thumbs = pPhotos.Controls.Count > 0;
            pPhotos.MaximumSize = new Size(flow.Width, 0);
            flow.Put(pPhotosTitle, thumbs, flow.Wrap(pPhotosTitle, 2), 2);
            flow.Put(pPhotos, thumbs, thumbs ? pPhotos.GetPreferredSize(new Size(flow.Width, 0)).Height : 0, 6);
            flow.Gap(6);
        }
        void History()
        {
            flow.Put(pHistoryTitle, pHistory.Entries.Count > 0, this.S(24), 6);
            flow.Put(pHistory, pHistory.Entries.Count > 0, pHistory.Measure(flow.Width), 14);
        }
        if (mode is "intake" or "inspect") { Goods(); History(); } else { History(); Goods(); }
        flow.Put(pFigures, true, this.S(76), 12);
        if (!preview.Footer.EditorPinned && decision.Visible) flow.Put(decision, true, ArrangeDecision(flow.Width), 10);
        return flow.Y;
    }
    // The choice and note stay beside the button they feed unless that leaves the case itself too little room.
    private void PinDecision()
    {
        if (preview.Height < 60) return;
        // Placed once per case, step and panel size: a choice must not jump away while the notice under it
        // grows by a line after a pick.
        var key = $"{shown?.Id}|{shown?.State}|{mode}|{preview.Width}x{preview.Height}";
        if (key == pinnedFor) { Visibility(); return; }
        pinnedFor = key;
        // A choice the server needs must sit beside its button. On short panels drop the captions first (each
        // choice carries its own accessible name), then the quick notes, then give the case less room (it
        // scrolls, the choices do not); only then let the choices move into the facts.
        preview.Footer.EditorPinned = true;
        var width = Math.Max(60, preview.Width - 2);
        var room = preview.Height * .68;
        terse = 0;
        Visibility();
        var pin = preview.Footer.Place(width, false) <= room;
        for (; !pin && terse < 2; pin = preview.Footer.Place(width, false) <= room) { terse++; Visibility(); }
        if (!pin) pin = preview.Footer.Place(width, false) <= preview.Height - this.S(80);
        if (!pin) { terse = 0; Visibility(); }
        preview.Footer.EditorPinned = pin;
        var home = pin ? (Control)preview.Footer : preview.Facts.Body;
        if (decision.Parent != home) decision.Parent = home;
        // The panel was laid out for its new size before the captions and quick notes were dropped or brought back:
        // place it again, or the footer keeps the old height and leaves a gap above the buttons.
        preview.Refit();
    }
    private void Visibility()
    {
        var acting = mode.Length > 0 && mode != "broken";
        caption.Visible = acting && caption.Text.Length > 0 && terse == 0;
        caption2.Visible = mode == "inspect" && terse == 0;
        picks.Visible = acting && picks.Controls.Count > 0 && terse < 2;
    }
    private int ArrangeDecision(int width)
    {
        var y = 0;
        void Put(Control c, int height, int after = 6) { if (!c.Visible) return; c.SetBounds(0, y, width, height); y += height + this.S(after); }
        void Tabs(SegmentTabs tabs) { if (!tabs.Visible) return; tabs.SetBounds(0, y, Math.Min(width, tabs.PreferredWidth), this.S(36)); y += this.S(36 + 6); }
        Put(caption, this.S(20), 2);
        Tabs(intakeChoice);
        Tabs(conditionChoice);
        Put(caption2, this.S(20), 2);
        Tabs(eligibleChoice);
        Tabs(restockChoice);
        if (picks.Visible) { picks.MaximumSize = new Size(width, 0); Put(picks, picks.GetPreferredSize(new Size(width, 0)).Height); }
        Put(trackingFrame, this.S(40));
        Put(noteFrame, this.S(terse >= 2 ? 40 : 50), 0);
        return y;
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            var cases = Kit.AllRows(Api, "returns", "", 10, token, x => cut = x);
            var orderRows = Kit.AllRows(Api, "orders", "", 10, token);
            var lookups = Api.GetAsync<JsonElement>("api/admin/lookups", token);
            // Refunds are read only where the role may see them; every step of the case comes with the case itself.
            // An API built before the refund read (D14) leaves the cases without refund facts rather than failing the page.
            var refundRows = role is "owner" or "order_staff" ? Kit.Optional(() => Kit.AllRows(Api, "refund_cases", "", 10, token)) : Task.FromResult<List<JsonElement>?>(null);
            await Task.WhenAll(cases, orderRows, lookups, refundRows);
            return (cases: await cases, orders: await orderRows, lookups: await lookups, refunds: await refundRows, cut);
        }, data =>
        {
            truncated = data.cut;
            all = data.cases.Select(ReturnCase.Read).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            orders = data.orders.Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => g.First());
            customers = Ui.Rows(data.lookups, "customers").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            staff = Ui.Rows(data.lookups, "staff").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            refundCases = (data.refunds ?? []).Select(x => new RefundCase(x)).Where(x => x.ReturnId.Length > 0).GroupBy(x => x.ReturnId).ToDictionary(g => g.Key, g => g.First());
            details.Clear();
            unreadable.Clear();
            failedId = failure = "";
            if (state.Length == 0)
            {
                state = all.Any(x => x.Queue == MyQueue) ? MyQueue : role == "order_staff" && all.Any(SendBackDue) ? "rejected" : Queues.Select(q => q.Key).FirstOrDefault(k => all.Any(x => x.Queue == k)) ?? MyQueue;
                // The last column opens on the branch with something still to do for this reader.
                outcome = state is "credited" or "rejected" ? state : role == "order_staff" && all.Any(SendBackDue) ? "rejected" : "credited";
            }
            Summarise();
            Bind();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được hồ sơ trả hàng", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
    }
    private void Summarise()
    {
        foreach (var (key, _, _) in Queues)
        {
            var rows = all.Where(x => x.Queue == key).ToList();
            var mine = key == MyQueue;
            var count = Kit.N(rows.Count) + (truncated ? "+" : "");
            // How long the case at the bottom of the column has waited: the cards run oldest first.
            var oldest = rows.Count == 0 ? "" : "lâu nhất " + Kit.Waiting(rows.Min(Since));
            var held = rows.Count(x => x.GoodsHeld);
            var due = rows.Count(SendBackDue);
            switch (key)
            {
                case "intake": heads[key].Set(count, Who(key), rows.Count == 0 ? "không có yêu cầu mới" : oldest, mine); break;
                case "inspect": heads[key].Set(count, Who(key), rows.Count == 0 ? "không có hàng chờ kiểm" : oldest, mine); break;
                case "decide": heads[key].Set(count, Who(key), rows.Count == 0 ? "không có hồ sơ chờ" : oldest, mine); break;
                default:
                    var detail = key == "credited"
                        ? rows.Count == 0 ? "chưa có hồ sơ" : role == "warehouse_staff" ? "kho không cần làm thêm" : rows.Count(x => !Refunded(x)) is var open and > 0 ? $"{Kit.N(open)} chưa hoàn tiền" : rows.Any(x => x.ClosedWithoutRefund) ? "đều đã xong" : "đều đã hoàn tiền"
                        : rows.Count == 0 ? "không có" : due > 0 ? $"{Kit.N(due)} chờ gửi trả lại hàng" + (role == "order_staff" ? ", việc của bạn" : "") : held > 0 ? $"{Kit.N(held)} sau kiểm hàng, {Kit.N(rows.Count - held)} khi tiếp nhận" : "đều từ chối khi tiếp nhận";
                    branches[key].Set(count, detail, key == "rejected" && role == "order_staff" && due > 0);
                    break;
            }
        }
        outcomeHead.Invalidate();
    }
    private static string Who(string key) => Steps.First(x => x.Key == key).Who;
    private void Select(string key)
    {
        if (deciding) return;
        sent = "";
        sentWarning = false;
        state = key;
        if (key is "credited" or "rejected") outcome = key;
        detailOpen = false;
        Summarise();
        Bind();
        if (!IsDisposed) LaneOf(key).Focus();
    }
    // A card chosen on the board, by mouse, arrow keys or the search: its column becomes the one on screen.
    private void Picked(BoardLane lane)
    {
        var key = lane.Key == "outcome" ? outcome : lane.Key;
        if (key != state) { sent = ""; sentWarning = false; state = key; Status.ForeColor = Ui.Muted; }
        Mark();
        if (lane.Current?.Source is ReturnCase r) ShowRecord(r); else Nothing();
        if (stacked && lane.ByMouse && lane.Current is not null) { detailOpen = true; Rearrange(); }
    }
    private void Mark()
    {
        var active = LaneOf(state);
        foreach (var lane in lanes.Values) lane.Active = lane == active;
        foreach (var (key, head) in heads) head.Active = key == state;
        foreach (var (key, tab) in branches) tab.Active = key == outcome;
        outcomeHead.Refresh(state is "credited" or "rejected");
        board.SetActive(board.Columns.ToList().FindIndex(c => c.Lane == active));
    }
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
    }
    // The column on screen has no case: say why, and offer the next step that has one.
    private void Nothing()
    {
        ShowRecord(null);
        var title = Queues.First(x => x.Key == state).Title;
        var next = Queues.Select(x => x.Key).FirstOrDefault(k => k != state && all.Any(x => x.Queue == k));
        var heading = search.Box.TextLength > 0 ? "Không có hồ sơ phù hợp" : state == MyQueue ? "Không còn hồ sơ chờ bạn" : "Không có hồ sơ " + title.ToLowerInvariant();
        var text = search.Box.TextLength > 0 ? "Từ khóa không khớp hồ sơ nào ở cột này. Các cột khác vẫn lọc theo cùng từ khóa." : "Chọn một hồ sơ trên bảng để xem hàng khách trả, ảnh và diễn biến từng bước.";
        preview.ShowEmpty(heading, text, next is null ? "" : "Xem " + Queues.First(x => x.Key == next).Title.ToLowerInvariant(), next is null ? null : () => Select(next));
    }
    // What a card says: at intake how much evidence the customer sent, then the step the case is at, and after the
    // decision what is still owed (a refund or the goods to send back).
    internal (string Text, Tone Tone) Badge(ReturnCase x)
    {
        var (text, sub, tone) = Step(x);
        if (x.State == "requested")
        {
            var photosSent = x.Evidence.Count(e => ReturnCase.Flag(e, "byCustomer") != false);
            return photosSent > 0 ? ($"{Kit.N(photosSent)} ảnh khách gửi", role == "order_staff" ? Tone.Accent : Tone.Info) : ("Khách chưa gửi ảnh", Tone.Warn);
        }
        if (x.State == "inspected") return x.Eligible switch { true => ("Đủ điều kiện", role == "owner" ? Tone.Accent : Tone.Good), false => ("Không đủ điều kiện", Tone.Warn), _ => x.Condition.Length > 0 ? ("Không đủ điều kiện", Tone.Warn) : ("Thiếu kết quả kiểm", Tone.Warn) };
        if (x.Queue == "credited")
        {
            if (x.ClosedWithoutRefund) return ("Không cần hoàn tiền", Tone.Neutral);
            if (role == "warehouse_staff") return (text, Tone.Good);
            if (Refunded(x)) return ("Đã hoàn tiền", Tone.Good);
            return refundCases.GetValueOrDefault(x.Id) is { NeedsConfirm: true } ? ("Không có tiền để hoàn", Tone.Info) : ("Chưa hoàn tiền", Tone.Info);
        }
        if (x.Queue == "rejected") return x.GoodsHeld ? (Upper(sub), tone) : ("Từ chối khi tiếp nhận", Tone.Neutral);
        return (text, tone);
    }
    private BoardCard Card(ReturnCase x)
    {
        var who = Customer(x) is { Length: > 0 } name ? name : role == "warehouse_staff" ? "Hồ sơ " + Kit.ShortId(x.Id) : "Khách chưa có tên";
        var items = x.Items;
        var goods = items.Count == 0 ? "" : Ui.Text(items[0], "name") + " ×" + Kit.N(Kit.Int(items[0], "qty")) + (items.Count > 1 ? $" · +{Kit.N(items.Count - 1)} món" : "");
        var open = x.Queue is "intake" or "inspect" or "decide";
        var (pill, tone) = Badge(x);
        var day = x.Created is { } at ? at.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM") : "";
        return new BoardCard(x.Id, x, OrderNo(x), open ? Kit.Waiting(Since(x)) : day, who, string.Join(" · ", new[] { ReasonLabel(x.Reason), goods }.Where(t => t.Length > 0)), pill, tone);
    }
    // In the last column, the cases somebody still has to act on come first: a refund still owed, goods still to send back.
    private bool Pending(ReturnCase x) => x.Queue == "credited" ? role != "warehouse_staff" && !Refunded(x) && !x.ClosedWithoutRefund : SendBackDue(x);
    private void Bind(string? select = null)
    {
        if (disposing || state.Length == 0) return;
        var q = search.Box.Text.Trim();
        bool Match(ReturnCase x) => q.Length == 0 || new[] { OrderNo(x), Customer(x), ReasonLabel(x.Reason), Step(x).Text, ConditionLabel(x.Condition), x.Tracking, string.Join(" ", x.Items.Select(i => Ui.Text(i, "name") + " " + Ui.Text(i, "sku"))) }.Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase));
        foreach (var (key, _, title, _) in Steps)
        {
            // Oldest first while someone still has to act.
            var rows = all.Where(x => x.Queue == key && Match(x)).OrderBy(Since).ToList();
            lanes[key].EmptyText = q.Length > 0 ? "Không có hồ sơ phù hợp ở bước này." : key == MyQueue ? key switch
            {
                "intake" => "Không còn hồ sơ chờ bạn. Yêu cầu khách gửi từ trang web sẽ xuất hiện ở đây.",
                "inspect" => "Không còn hồ sơ chờ bạn. Hồ sơ nhân viên đơn đã duyệt gửi trả sẽ chờ kho kiểm ở đây.",
                _ => "Không còn hồ sơ chờ bạn. Hồ sơ kho đã kiểm sẽ chờ bạn quyết định ở đây."
            } : "Không có hồ sơ ở bước " + title.ToLowerInvariant() + ".";
            lanes[key].Fill(rows.Select(Card).ToList(), key == state ? select : null);
        }
        // What still waits on somebody first, then the latest the customer asked.
        var done = all.Where(x => x.Queue == outcome && Match(x)).OrderByDescending(Pending).ThenByDescending(x => x.Created).ToList();
        lanes["outcome"].EmptyText = q.Length > 0 ? "Không có hồ sơ phù hợp ở nhánh này." : outcome == "credited" ? "Chưa có hồ sơ nào được lập chứng từ." : "Chưa có hồ sơ nào bị từ chối.";
        lanes["outcome"].Fill(done.Select(Card).ToList(), state == outcome ? select : null);
        Mark();
        empty.Visible = false;
        if (LaneOf(state).Current?.Source is ReturnCase current) ShowRecord(current); else Nothing();
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; return; }
        Status.ForeColor = Ui.Muted;
        var found = all.Count(Match);
        Status.Text = (q.Length > 0 ? $"Tìm «{q}» trên cả bảng: {Kit.N(found)} hồ sơ" : "Mỗi cột: chờ lâu nhất ở trên") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn hồ sơ cũ chưa tải" : "") + " · ←→ đổi cột · ↑↓ chọn · Enter mở · Ctrl+F tìm · F5 làm mới";
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(ReturnCase? r)
    {
        if (disposing) return;
        if (r is null) { shown = null; mode = ""; preview.ShowEmpty("Chưa chọn hồ sơ", "Chọn một hồ sơ để xem hàng khách trả, ảnh và diễn biến từng bước."); return; }
        // A send-back recorded elsewhere leaves the state as it was but takes the step away: that is a change too.
        var changed = shown?.Id != r.Id || shown?.State != r.State || ModeOf(r) != mode;
        shown = r;
        pName.Text = OrderNo(r);
        pIdentity.Text = string.Join(" · ", new[] { Customer(r), ReasonLabel(r.Reason), "hồ sơ " + Kit.ShortId(r.Id) }.Where(x => x.Length > 0));
        pWhen.Text = "Khách yêu cầu " + Kit.Moment(r.Created);
        var (label, _, tone) = Step(r);
        pState.Set(label, tone);
        var names = new[] { "Khách yêu cầu", "Tiếp nhận", "Kho kiểm hàng", "Quyết định" };
        switch (r.State)
        {
            case "requested": pSteps.Set(1, Tone.Accent, names); break;
            case "approved": pSteps.Set(2, Tone.Accent, names); break;
            case "received": pSteps.Set(2, Tone.Accent, "Khách yêu cầu", "Tiếp nhận", "Đã về, chờ kiểm", "Quyết định"); break;
            case "inspected": pSteps.Set(3, Tone.Accent, names); break;
            case "credited" or "closed": pSteps.Set(3, Tone.Good, "Khách yêu cầu", "Tiếp nhận", "Kho kiểm hàng", r.ClosedWithoutRefund ? "Không cần hoàn" : r.State == "closed" ? "Đã hoàn tiền" : "Đã lập chứng từ"); break;
            case "rejected" when r.GoodsHeld: pSteps.Set(3, Tone.Bad, "Khách yêu cầu", "Tiếp nhận", "Kho kiểm hàng", "Từ chối"); break;
            case "rejected": pSteps.Set(1, Tone.Bad, "Khách yêu cầu", "Từ chối tiếp nhận", "Kho kiểm hàng", "Quyết định"); break;
            default: pSteps.Set(-1, Tone.Neutral, names); break;
        }
        FillHistory(r);
        FillOrder(r);
        if (changed) { ResetDecision(r); FillPhotos(r); preview.Facts.ToTop(); _ = LoadDetailAsync(r); }
        preview.ShowRecord(true);
        Evaluate();
    }
    // Each step in order: what it decided, who took it and when, and what they wrote; then what comes next.
    private void FillHistory(ReturnCase r)
    {
        static string Meta(string who, DateTimeOffset? at) => at is null ? who : who.Length == 0 ? Stamp(at) : $"{who} · {Stamp(at)}";
        var entries = new List<CaseTimeline.Entry>();
        var sent = r.Evidence.Count(x => ReturnCase.Flag(x, "byCustomer") != false);
        entries.Add(new("Khách gửi yêu cầu", Meta(Customer(r) is { Length: > 0 } name ? name : "Khách", r.Created),
            string.Join(" · ", new[] { ReasonLabel(r.Reason), sent > 0 ? $"{Kit.N(sent)} ảnh" : "" }.Where(x => x.Length > 0)), "", Tone.Neutral));
        foreach (var step in r.History)
        {
            var by = Ui.Text(step, "by");
            var at = Kit.When(step, "at");
            var note = Ui.Text(step, "note");
            switch (Ui.Text(step, "step"))
            {
                case "intake":
                    var approved = ReturnCase.Flag(step, "approved") != false;
                    entries.Add(new(approved ? "Duyệt gửi trả" : "Từ chối tiếp nhận", Meta(Person(by, "Nhân viên đơn"), at), approved ? "" : "Khách chưa gửi hàng", note, approved ? Tone.Info : Tone.Bad));
                    break;
                case "receive":
                    entries.Add(new("Hàng về kho, vào khu cách ly", Meta(Person(by, "Kho"), at), "", note, Tone.Info));
                    break;
                case "inspect":
                    var condition = Ui.Text(step, "condition");
                    var eligible = ReturnCase.Flag(step, "eligible");
                    entries.Add(new(condition.Length > 0 ? "Kho kiểm: " + ConditionLabel(condition) : "Kho kiểm hàng", Meta(Person(by, "Kho"), at),
                        eligible switch { true => "Đủ điều kiện trả", false => "Không đủ điều kiện trả", _ => "" }, note, eligible == false ? Tone.Warn : Tone.Good));
                    break;
                case "decision" when Ui.Text(step, "decision") == "credited":
                    var total = PaymentAttempt.Money(step, "totalVnd");
                    var restock = ReturnCase.Flag(step, "restock") switch { true => "hàng về tồn bán mới", false => "hàng ở lại khu cách ly", _ => "" };
                    entries.Add(new("Lập chứng từ giảm" + (total > 0 && role != "warehouse_staff" ? $" {Kit.N(total)} ₫" : ""), Meta(Person(by, "Chủ cửa hàng"), at),
                        string.Join(" · ", new[] { Ui.Text(step, "creditNoteNo"), restock }.Where(x => x.Length > 0)), note, Tone.Good));
                    break;
                case "decision":
                    entries.Add(new("Xác nhận từ chối", Meta(Person(by, "Chủ cửa hàng"), at), "Không lập chứng từ, hàng trả lại khách", note, Tone.Bad));
                    break;
                case "sendback":
                    entries.Add(new("Gửi trả lại hàng cho khách", Meta(Person(by, "Nhân viên đơn"), at), "Mã vận đơn " + Ui.Text(step, "trackingNo"), note, Tone.Neutral));
                    break;
                case "note":
                    entries.Add(new("Ghi chú hồ sơ", "", "", note, Tone.Neutral));
                    break;
                case "norefund":
                    entries.Add(new("Xác nhận không cần hoàn", Meta(Person(by, "Chủ cửa hàng"), at), "Khách chưa trả tiền cho phần này, hồ sơ đóng", "", Tone.Neutral));
                    break;
            }
        }
        foreach (var refund in RefundsOf(r))
        {
            var status = Ui.Text(refund, "status");
            var label = RefundLabel(status);
            entries.Add(new($"Hoàn tiền {Kit.N(PaymentAttempt.Money(refund, "amountVnd"))} ₫", Meta(Person(Ui.Text(refund, "by"), Ui.Text(refund, "byName") is { Length: > 0 } payer ? payer : "Chủ cửa hàng"), Kit.When(refund, "at")),
                label.Length > 0 ? char.ToUpper(label[0], CultureInfo.CurrentCulture) + label[1..] : "", "", status switch { "completed" => Tone.Good, "failed" => Tone.Bad, _ => Tone.Info }));
        }
        entries.Reverse();
        if (Next(r) is { } next) entries.Insert(0, next);
        pHistory.Set(entries);
    }
    // The step still to come when someone else holds the case; the reader's own step is the form beside the button.
    private CaseTimeline.Entry? Next(ReturnCase r)
    {
        CaseTimeline.Entry? Wait(string mine, string other, bool isMine) => isMine && ModeOf(r).Length > 0 ? null : new(isMine ? "Đến lượt bạn: " + mine : other, "", "", "", isMine ? Tone.Accent : Tone.Neutral, true);
        return r.State switch
        {
            "requested" => Wait("tiếp nhận yêu cầu", "Chờ nhân viên đơn tiếp nhận", role == "order_staff"),
            "approved" => Wait("nhận và kiểm hàng khi gói hàng về", "Chờ khách gửi hàng về kho", role == "warehouse_staff"),
            "received" => Wait("ghi kết quả kiểm", "Chờ kho ghi kết quả kiểm", role == "warehouse_staff"),
            "inspected" when r.Condition.Length == 0 && r.Eligible is null => new("Thiếu kết quả kiểm hàng", "", "", "", Tone.Bad, true),
            "inspected" => Wait("quyết định chứng từ giảm", "Chờ chủ cửa hàng quyết định", role == "owner"),
            "rejected" when SendBackDue(r) => Wait("gửi trả hàng cho khách", "Chờ nhân viên đơn gửi trả hàng cho khách", role == "order_staff"),
            "credited" when role != "warehouse_staff" && !Refunded(r) => refundCases.GetValueOrDefault(r.Id) switch
            {
                { NeedsConfirm: true } => Wait("xác nhận không cần hoàn ở trang Hoàn tiền", "Chờ chủ cửa hàng xác nhận không cần hoàn", role == "owner"),
                { Remaining: > 0 } owed => Wait($"hoàn {Kit.N(owed.Remaining)} ₫ ở trang Hoàn tiền", $"Chờ chủ cửa hàng hoàn {Kit.N(owed.Remaining)} ₫ cho khách", role == "owner"),
                _ => Wait("hoàn tiền ở trang Hoàn tiền", "Chờ chủ cửa hàng hoàn tiền cho khách", role == "owner")
            },
            _ => null
        };
    }
    private static bool SendBackDue(ReturnCase r) => r.GoodsHeld && !r.SentBack;
    // Every refund of this case's credit note, failed ones included, oldest first, as the server lists them.
    private IReadOnlyList<JsonElement> RefundsOf(ReturnCase r) => refundCases.GetValueOrDefault(r.Id)?.Refunds ?? [];
    // Closed, or nothing left to refund after a refund that went through.
    private bool Refunded(ReturnCase r) => r.State == "closed" || refundCases.GetValueOrDefault(r.Id) is { Refunded: > 0, Remaining: 0 };
    private static string RefundLabel(string status) => status switch { "completed" => "đã hoàn", "pending" => "chờ hoàn", "failed" => "hoàn thất bại", _ => status };
    private async Task LoadDetailAsync(ReturnCase r)
    {
        if (r.OrderId.Length == 0 || details.ContainsKey(r.OrderId)) return;
        var generation = ++detailGeneration;
        object? data;
        try { data = await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/orders/" + r.OrderId)); }
        catch (OperationCanceledException) { data = null; }
        if (IsDisposed || disposing || generation != detailGeneration) return;
        if (data is JsonElement value) { details[r.OrderId] = value; unreadable.Remove(r.OrderId); } else unreadable.Add(r.OrderId);
        if (shown?.Id == r.Id) { FillOrder(r); Evaluate(); }
    }

    // ------------------------------------------------------------------ photos
    private void FillPhotos(ReturnCase r)
    {
        foreach (Control c in pPhotos.Controls.Cast<Control>().ToArray()) c.Dispose();
        pPhotos.Controls.Clear();
        // The customer's photos first, then any the warehouse added at inspection.
        var list = r.Evidence.OrderBy(x => ReturnCase.Flag(x, "byCustomer") == false).ThenBy(x => Kit.When(x, "at")).ToList();
        var fromCustomer = list.Count(x => ReturnCase.Flag(x, "byCustomer") != false);
        photosHead = list.Count == 0 ? "" : fromCustomer == list.Count ? $"Ảnh khách gửi ({Kit.N(list.Count)})" : fromCustomer == 0 ? $"Ảnh kho chụp ({Kit.N(list.Count)})"
            : $"Ảnh bằng chứng ({Kit.N(fromCustomer)} của khách, {Kit.N(list.Count - fromCustomer)} của kho)";
        for (var i = 0; i < list.Count; i++)
        {
            var who = ReturnCase.Flag(list[i], "byCustomer") != false ? "Ảnh khách gửi" : "Ảnh kho chụp";
            var thumb = new PhotoThumb(Ui.Text(list[i], "id"), $"{who} {i + 1}, {Stamp(Kit.When(list[i], "at"))}") { Size = new Size(this.S(60), this.S(60)), Margin = new Padding(0, 0, this.S(8), this.S(4)) };
            thumb.Opened += OpenPhoto;
            if (photos.TryGetValue(thumb.Id, out var known)) thumb.Show(known.Image, known.Missing, PhotoProblem(known.Missing).Short);
            pPhotos.Controls.Add(thumb);
        }
        PhotosTitle();
        _ = LoadPhotosAsync(r);
    }
    private string photosHead = "";
    // Why a photo cannot be shown: the sentence, a label short enough for the square, and the count on the line above.
    private static (string Short, string Count) PhotoProblem(string missing) => missing switch
    {
        "" => ("", ""),
        "Ảnh không còn trong thư viện" => ("Không còn ảnh", "không còn trong thư viện"),
        "Không có quyền xem ảnh" => ("Không có quyền", "không có quyền xem"),
        _ => ("Chưa đọc được", "chưa đọc được, mở lại hồ sơ để thử lại")
    };
    // The line above the photos says how many could not be shown and why, which the squares have no room for.
    private void PhotosTitle()
    {
        var thumbs = pPhotos.Controls.OfType<PhotoThumb>().ToList();
        var problems = thumbs.Where(t => t.Image is null && t.State != PhotoThumb.Loading).GroupBy(t => PhotoProblem(t.State).Count).Select(g => $"{Kit.N(g.Count())} ảnh {g.Key}");
        var text = string.Join(" · ", new[] { photosHead, thumbs.Any(t => t.Image is not null) ? "bấm để xem lớn" : "" }.Concat(problems).Where(x => x.Length > 0));
        if (pPhotosTitle.Text == text) return;
        pPhotosTitle.Text = text;
        preview.Refit();
    }
    private async Task LoadPhotosAsync(ReturnCase r)
    {
        foreach (var id in r.Evidence.Select(x => Ui.Text(x, "id")).Where(x => x.Length > 0 && !photos.ContainsKey(x) && !loadingPhotos.Contains(x)).ToList())
        {
            loadingPhotos.Add(id);
            (Image? Image, string Missing) read;
            try
            {
                var bytes = await Api.GetBytesAsync("api/media/" + id);
                using var stream = new MemoryStream(bytes);
                using var decoded = Image.FromStream(stream);
                read = (new Bitmap(decoded), "");
            }
            catch (ApiException ex) { read = (null, ex.Status switch { 404 => "Ảnh không còn trong thư viện", 403 => "Không có quyền xem ảnh", _ => "Chưa đọc được ảnh" }); }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException) { read = (null, "Chưa đọc được ảnh"); }
            finally { loadingPhotos.Remove(id); }
            if (IsDisposed || disposing) { read.Image?.Dispose(); return; }
            // A dropped connection is not remembered: the photo is read again the next time the case opens.
            if (read.Image is not null || read.Missing != "Chưa đọc được ảnh") photos[id] = read;
            foreach (var thumb in pPhotos.Controls.OfType<PhotoThumb>().Where(t => t.Id == id)) thumb.Show(read.Image, read.Missing, PhotoProblem(read.Missing).Short);
            PhotosTitle();
        }
    }
    private void OpenPhoto(PhotoThumb thumb)
    {
        var readable = pPhotos.Controls.OfType<PhotoThumb>().Where(t => t.Image is not null).ToList();
        var start = readable.IndexOf(thumb);
        if (start < 0) return;
        var owner = FindForm();
        var size = owner is null ? new Size(this.S(900), this.S(700)) : new Size(owner.Width * 3 / 4, owner.Height * 4 / 5);
        using var viewer = new PhotoViewer(readable.Select(t => (t.Image!, t.AccessibleName ?? "")).ToList(), start, (shown is { } r ? OrderNo(r) + " · " : "") + "Ảnh bằng chứng", size);
        viewer.ShowDialog(owner);
        if (!thumb.IsDisposed) thumb.Focus();
    }
    private void FillOrder(ReturnCase r)
    {
        var detail = details.GetValueOrDefault(r.OrderId);
        var loaded = detail.ValueKind == JsonValueKind.Object;
        var order = OrderOf(r);
        var delivered = order.ValueKind == JsonValueKind.Object ? Kit.When(order, "delivered_at") : null;
        // The deadline the server checked when the customer asked, from the order's own policy.
        var days = order.ValueKind == JsonValueKind.Object && order.TryGetProperty("policy_snapshot", out var policy) && policy.ValueKind == JsonValueKind.Object && policy.TryGetProperty("returnDays", out var d) && d.TryGetInt32(out var n) ? Math.Clamp(n, 1, 60) : (int?)null;
        string Day(DateTimeOffset? at) => at is null ? (loaded ? "—" : "…") : at.Value.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM");
        var deadline = delivered is { } at && days is { } span ? at.AddDays(span) : (DateTimeOffset?)null;
        var parts = new List<(string, string, Color)> { ("Giao hàng", Day(delivered), Ui.Ink), ("Khách yêu cầu", Day(r.Created), Ui.Ink) };
        if (deadline is not null || !loaded) parts.Add(($"Hạn trả{(days is { } k ? $" ({k} ngày)" : "")}", Day(deadline), r.Created > deadline ? Ui.Danger : Ui.Ink));
        pFigures.Set([.. parts]);
        var items = r.Items;
        pItems.Fill(items.Select(x =>
        {
            var serials = string.Join(", ", Ui.Rows(x, "identifiers").Select(id => Ui.Text(id, "value")).Where(v => v.Length > 0));
            var sub = string.Join(" · ", new[] { Ui.Text(x, "sku"), serials.Length > 0 ? "Số máy " + serials : "" }.Where(t => t.Length > 0));
            var qty = Kit.Int(x, "qty");
            return new KitRow(Ui.Text(x, "orderItemId"), x, new KitCell(Ui.Text(x, "name"), sub), new KitCell("×" + Kit.N(qty), "", Color: Ui.Ink, Order: qty));
        }).ToList());
        // What the customer said they received instead, and whether the case is the whole order or a part of it.
        var actual = items.Select(x => Ui.Text(x, "actual")).Where(x => x.Length > 0).Distinct().ToList();
        var ordered = loaded ? Ui.Rows(detail, "items").Where(x => Ui.Text(x, "line_type") is "" or "product").Sum(x => Kit.Int(x, "quantity")) : 0;
        var returning = items.Sum(x => Kit.Int(x, "qty"));
        pItemsNote.Text = items.Count == 0 ? "Hồ sơ không ghi món nào. Mở đơn hàng để đối chiếu."
            : r.Reason == "wrong_item" ? (actual.Count > 0 ? $"Khách báo đã nhận: «{string.Join("; ", actual)}». Đối chiếu với món kho nhận về." : "Khách báo giao sai món: đối chiếu món kho nhận về với đơn.")
            : ordered > returning ? $"Đơn gốc có {Kit.N(ordered)} sản phẩm, khách trả {Kit.N(returning)}." : "";
    }

    // ------------------------------------------------------------------ decision
    // Which step this role can take on this case, if any. The server enforces the same rules.
    private string ModeOf(ReturnCase r) => (role, r.State) switch
    {
        ("order_staff", "requested") => "intake",
        ("warehouse_staff", "approved" or "received") => "inspect",
        ("owner", "inspected") => r.Condition.Length > 0 || r.Eligible is not null ? (r.Eligible == true ? "credit" : "refuse") : "broken",
        ("order_staff", "rejected") when SendBackDue(r) => "sendback",
        _ => ""
    };
    private bool RestockAllowed(ReturnCase r) => r.Condition == "new" && r.Reason != "wrong_item";
    private void ResetDecision(ReturnCase r)
    {
        mode = ModeOf(r);
        pNote.Clear();
        pTracking.Clear();
        intakeChoice.Clear();
        conditionChoice.Clear();
        eligibleChoice.Clear();
        restockChoice.Select("hold", false);
        foreach (Control c in restockChoice.Controls) if (c is SegmentTabs.Segment s && s.Key == "restock") s.Enabled = RestockAllowed(r);
        if (mode == "intake") intakeChoice.Select("approve", false);
        caption.Text = mode switch { "inspect" => "Tình trạng thực nhận", "credit" => "Hàng sau khi lập chứng từ", "sendback" => "Gửi trả lại hàng cho khách", _ => "" };
        caption2.Text = mode == "inspect" ? "Kết luận của kho" : "";
        pNote.PlaceholderText = mode switch { "intake" => "Ghi chú gửi khách (bắt buộc)", "inspect" => "Kết quả kiểm: tình trạng, phụ kiện, số máy (bắt buộc)", "credit" or "refuse" => "Lý do quyết định, khách nhận được (bắt buộc)", "sendback" => "Ghi chú bàn giao lại (bắt buộc)", _ => "" };
        foreach (Control c in picks.Controls.Cast<Control>().ToArray()) c.Dispose();
        picks.Controls.Clear();
        (string Label, string Text)[] quick = mode switch
        {
            "intake" => [("Mời gửi hàng", "Đã xem yêu cầu, mời anh/chị gửi hàng về BotZone kèm đủ phụ kiện và hóa đơn."), ("Thiếu bằng chứng", "Chưa đủ ảnh hoặc mô tả lỗi, anh/chị bổ sung rồi gửi lại yêu cầu."), ("Ngoài chính sách", "Lý do trả không thuộc chính sách trả hàng của BotZone.")],
            "inspect" => [("Lỗi đúng mô tả", "Hàng lỗi đúng như khách mô tả, đủ phụ kiện."), ("Giao sai đúng mô tả", "Món khách gửi về khác món trên đơn, đúng như khách báo."), ("Hư do sử dụng", "Hư hỏng do sử dụng, không phải lỗi nhà sản xuất.")],
            "credit" => [("Đồng ý theo kết quả kiểm", "Đồng ý lập chứng từ giảm theo kết quả kiểm của kho.")],
            "refuse" => [("Theo kết luận của kho", "Kho kết luận không đủ điều kiện trả, BotZone gửi trả hàng lại cho anh/chị.")],
            "sendback" => [("Đã gửi trả", "Đã gửi trả hàng cho khách qua đơn vị vận chuyển.")],
            _ => []
        };
        foreach (var (label, text) in quick)
        {
            var pick = Kit.Plain(label, "Ghi chú nhanh: " + text, (_, _) => { pNote.Text = text; pNote.Focus(); pNote.SelectionStart = pNote.TextLength; });
            pick.Name = "returnPick";
            pick.Font = Kit.Small;
            pick.Margin = new Padding(0, 0, this.S(6), this.S(4));
            pick.Size = new Size(Kit.Fit(pick).Width, this.S(32));
            picks.Controls.Add(pick);
        }
        failedId = failure = "";
    }
    // What pressing will do, from the same facts the server uses; or why it cannot be pressed yet.
    private (bool Can, string Text, Tone Tone) Readiness(ReturnCase r)
    {
        switch (mode)
        {
            case "intake":
                return intakeChoice.Selected == "reject"
                    ? (true, "Hồ sơ đóng, khách nhận ghi chú này. Khách chưa gửi hàng nên không có gì phải trả lại.", Tone.Info)
                    : (true, "Khách nhận ghi chú này kèm hướng dẫn gửi hàng về kho.", Tone.Info);
            case "inspect":
                if (conditionChoice.Selected.Length == 0 || eligibleChoice.Selected.Length == 0) return (false, "Chọn tình trạng thực nhận và kết luận đủ điều kiện hay không.", Tone.Warn);
                if (eligibleChoice.Selected == "no") return (true, "Hàng vào khu cách ly. Chủ cửa hàng xác nhận từ chối, rồi nhân viên đơn gửi trả hàng cho khách.", Tone.Info);
                return (true, "Hàng vào khu cách ly. Chủ cửa hàng lập chứng từ giảm" + (conditionChoice.Selected == "new" && r.Reason != "wrong_item" ? " và có thể cho hàng về tồn bán mới." : "; hàng đã mở, đã dùng, lỗi hoặc giao sai không về tồn bán mới."), Tone.Info);
            case "credit":
                var order = OrderOf(r);
                if (details.GetValueOrDefault(r.OrderId).ValueKind != JsonValueKind.Object) return (false, unreadable.Contains(r.OrderId) ? "Chưa đọc được đơn gốc nên chưa biết hóa đơn đã phát hành chưa. Bấm Làm mới." : "Đang đọc đơn gốc…", Tone.Warn);
                var invoice = details[r.OrderId].TryGetProperty("invoice", out var inv) && inv.ValueKind == JsonValueKind.Object ? inv : default;
                if (Ui.Text(invoice, "lifecycle") != "issued") return (false, "Đơn chưa có hóa đơn phát hành nên chưa lập được chứng từ giảm. Phát hành hóa đơn ở trang Đơn hàng trước.", Tone.Bad);
                // Short enough to stay beside the choice it explains; the refund step is in the page heading.
                var goods = restockChoice.Selected == "restock" && RestockAllowed(r) ? "Hàng về tồn bán mới." : RestockAllowed(r) ? "Hàng ở lại khu cách ly."
                    : r.Reason == "wrong_item" ? "Hàng ở lại khu cách ly: món giao sai không nhập lại tồn của đơn gốc." : "Hàng ở lại khu cách ly vì không còn nguyên trạng.";
                return (true, $"Chứng từ giảm vào hóa đơn {Ui.Text(invoice, "invoice_no")}: các món trong hồ sơ, gói Care chưa dùng, phí giao nếu trả hết đơn. {goods}", Tone.Info);
            case "refuse":
                return (true, $"Kho kết luận không đủ điều kiện ({ConditionLabel(r.Condition).ToLowerInvariant()}). Xác nhận sẽ đóng hồ sơ, không lập chứng từ. Khách nhận ghi chú này, rồi nhân viên đơn gửi trả hàng.", Tone.Info);
            case "broken":
                return (false, "Hồ sơ không có kết quả kiểm hàng nên máy chủ không duyệt được. Báo bộ phận kỹ thuật kiểm tra dữ liệu.", Tone.Bad);
            case "sendback":
                return (true, "Khách nhận mã vận đơn và ghi chú. Mỗi hồ sơ chỉ ghi gửi trả một lần; máy khác mở hồ sơ sẽ thấy mã vận đơn này.", Tone.Info);
        }
        return (false, "", Tone.Neutral);
    }
    private (string Text, Tone Tone) Settled(ReturnCase r) => r.State switch
    {
        "requested" => ("Chờ nhân viên xử lý đơn tiếp nhận. Khách chưa gửi hàng.", Tone.Info),
        "approved" => (role == "owner" || role == "order_staff" ? "Khách đang gửi hàng về. Kho kiểm khi hàng tới." : "", Tone.Info),
        "received" => ("Hàng đã về kho, nằm trong khu cách ly chờ ghi kết quả kiểm.", Tone.Info),
        "inspected" => ("Chờ chủ cửa hàng quyết định chứng từ giảm.", Tone.Info),
        "closed" when r.ClosedWithoutRefund => ("Đã lập chứng từ giảm. Khách chưa trả tiền cho phần này nên không cần hoàn; hồ sơ đã đóng.", Tone.Neutral),
        "credited" or "closed" when role == "warehouse_staff" => (r.State == "closed" ? "Đã lập chứng từ giảm, khách đã được hoàn tiền." : "Đã lập chứng từ giảm.", Tone.Good),
        "credited" or "closed" when Refunded(r) => ("Đã lập chứng từ giảm và đã hoàn tiền cho khách.", Tone.Good),
        "credited" => refundCases.GetValueOrDefault(r.Id) switch
        {
            { NeedsConfirm: true } => (role == "owner" ? "Khách chưa trả tiền cho phần này nên không có gì để hoàn. Xác nhận ở trang Hoàn tiền để đóng hồ sơ." : "Khách chưa trả tiền cho phần này. Chủ cửa hàng xác nhận ở trang Hoàn tiền để đóng hồ sơ.", Tone.Info),
            { Remaining: > 0 } owed => (role == "owner" ? $"Còn {Kit.N(owed.Remaining)} ₫ chưa hoàn cho khách. Bấm Hoàn tiền cho khách để mở đúng khoản này." : $"Còn {Kit.N(owed.Remaining)} ₫ chưa hoàn cho khách. Chủ cửa hàng hoàn ở trang Hoàn tiền.", Tone.Info),
            _ => (role == "owner" ? "Chưa hoàn tiền cho khách. Hoàn tiền làm riêng ở trang Hoàn tiền." : "Chưa hoàn tiền cho khách. Chủ cửa hàng hoàn tiền ở trang Hoàn tiền.", Tone.Info)
        },
        "rejected" when r.GoodsHeld && r.SentBack => ($"Đã gửi trả lại hàng cho khách, mã vận đơn {r.Tracking}.", Tone.Good),
        "rejected" when r.GoodsHeld => (role == "owner" ? "Chờ nhân viên đơn gửi trả hàng cho khách." : role == "warehouse_staff" ? "Hàng nằm trong khu cách ly, chờ nhân viên đơn gửi trả lại khách." : "", Tone.Info),
        "rejected" => ("Từ chối ở bước tiếp nhận. Khách chưa gửi hàng nên không có gì cần trả lại.", Tone.Neutral),
        _ => ("Hồ sơ đã đổi bước. Bấm Làm mới.", Tone.Info)
    };
    private void Evaluate()
    {
        if (shown is not { } r || act is null) return;
        var acting = mode.Length > 0;
        var (can, text, tone) = acting ? Readiness(r) : (false, "", Tone.Neutral);
        if (failedId == r.Id) (text, tone) = (failure, failureTone);
        else if (!acting) (text, tone) = Settled(r);
        preview.Footer.Notice.Show(text, tone);
        act.Text = act.AccessibleName = mode switch
        {
            "intake" => intakeChoice.Selected == "reject" ? "Từ chối tiếp nhận" : "Duyệt gửi trả",
            "inspect" => "Ghi kết quả kiểm",
            "credit" => "Lập chứng từ giảm",
            "refuse" => "Xác nhận từ chối",
            "sendback" => "Ghi gửi trả lại hàng",
            "broken" => "Lập chứng từ giảm",
            _ => "Ghi nhận"
        };
        act.AccessibleDescription = text;
        preview.Footer.Show(act, acting);
        act.Enabled = can && !deciding;
        preview.Footer.Show(receive, mode == "inspect" && r.State == "approved");
        receive.Enabled = !deciding;
        decision.Visible = acting && mode != "broken";
        intakeChoice.Visible = mode == "intake";
        conditionChoice.Visible = eligibleChoice.Visible = mode == "inspect";
        restockChoice.Visible = mode == "credit";
        trackingFrame.Visible = mode == "sendback";
        noteFrame.Visible = acting && mode != "broken";
        foreach (Control c in decision.Controls) if (c is not Label) c.Enabled = !deciding;
        var staffRole = role is "owner" or "order_staff";
        preview.Footer.Show(showOrder, staffRole && r.OrderId.Length > 0 && r.Queue != "credited");
        var invoice = details.GetValueOrDefault(r.OrderId) is { ValueKind: JsonValueKind.Object } d && d.TryGetProperty("invoice", out var inv) && inv.ValueKind == JsonValueKind.Object && Guid.TryParse(Ui.Text(inv, "id"), out _);
        preview.Footer.Show(showInvoice, staffRole && r.Queue == "credited" && invoice);
        // Straight to this case's refund: to refund it (owner) or to see what went back to the customer.
        var owes = refundCases.TryGetValue(r.Id, out var refund) && refund.Queue is "todo" or "failed";
        refunds.Text = refunds.AccessibleName = role != "owner" || !owes ? "Xem ở Hoàn tiền" : refund!.NeedsConfirm ? "Xác nhận ở Hoàn tiền" : "Hoàn tiền cho khách";
        // The owner's next step is the refund itself, so it is the main button then.
        if (refunds is BzButton main) main.Primary = role == "owner" && owes;
        preview.Footer.Show(refunds, staffRole && r.Queue == "credited" && refundCases.ContainsKey(r.Id));
        PinDecision();
        preview.Refit();
    }
    private void OpenDetail()
    {
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); }
        if (mode is "inspect" && conditionChoice.Controls.Count > 0) conditionChoice.Controls[0].Focus();
        else if (mode == "sendback" && pTracking.CanFocus) pTracking.Focus();
        else if (decision.Visible && pNote.CanFocus) pNote.Focus();
        else if (showOrder.Visible && showOrder.CanFocus) showOrder.Focus();
    }
    private async Task OpenInvoiceAsync()
    {
        if (shown is not { } r || details.GetValueOrDefault(r.OrderId) is not { ValueKind: JsonValueKind.Object } d || !d.TryGetProperty("invoice", out var inv) || !Guid.TryParse(Ui.Text(inv, "id"), out var id)) return;
        try { using var form = new InvoiceDetailForm(Api, id); await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
        catch (Exception ex) { if (!IsDisposed) Ui.ShowError(this, ex); }
    }
    /// <summary>Selects one case, wherever it is, e.g. when opened from the overview or the warehouse home.</summary>
    internal async Task FocusAsync(string id)
    {
        if (all.All(x => x.Id != id)) await RefreshAsync();
        if (IsDisposed || all.FirstOrDefault(x => x.Id == id) is not { } r) return;
        state = r.Queue;
        if (state is "credited" or "rejected") outcome = state;
        search.Box.Clear();
        Summarise();
        Bind(id);
        var lane = LaneOf(state);
        lane.Select(id, false);
        ShowRecord(r);
        if (stacked) { detailOpen = true; Rearrange(); }
        lane.Focus();
    }

    // ------------------------------------------------------------------ commands
    private async Task ActAsync(bool receiveOnly)
    {
        if (deciding || shown is not { } r || mode.Length == 0) return;
        sent = "";
        sentWarning = false;
        failedId = failure = "";
        var note = pNote.Text.Trim();
        var tracking = pTracking.Text.Trim();
        void Refuse(string message, Control focus) { failedId = r.Id; failure = message; failureTone = Tone.Bad; Evaluate(); focus.Focus(); }
        if (!receiveOnly && !Readiness(r).Can) { Evaluate(); return; }
        if (mode == "sendback" && tracking.Length < 3) { Refuse("Nhập mã vận đơn gửi trả lại, từ 3 ký tự.", pTracking); return; }
        if (note.Length < 5) { Refuse("Nhập ghi chú từ 5 ký tự, hoặc chọn một ghi chú có sẵn.", pNote); return; }
        var number = OrderNo(r);
        var (command, input) = receiveOnly ? ("receive_return", new Dictionary<string, object?> { ["returnId"] = r.Id, ["note"] = note }) : mode switch
        {
            "intake" => ("approve_return_intake", new Dictionary<string, object?> { ["returnId"] = r.Id, ["approve"] = intakeChoice.Selected != "reject", ["reason"] = note }),
            "inspect" => ("inspect_return", new Dictionary<string, object?> { ["returnId"] = r.Id, ["condition"] = conditionChoice.Selected, ["eligible"] = eligibleChoice.Selected == "yes", ["note"] = note }),
            "credit" => ("approve_return", new Dictionary<string, object?> { ["returnId"] = r.Id, ["restock"] = restockChoice.Selected == "restock" && RestockAllowed(r), ["reason"] = note }),
            "refuse" => ("approve_return", new Dictionary<string, object?> { ["returnId"] = r.Id, ["restock"] = false, ["reason"] = note }),
            _ => ("resolve_return", new Dictionary<string, object?> { ["returnId"] = r.Id, ["trackingNo"] = tracking, ["note"] = note })
        };
        var button = receiveOnly ? receive : act;
        var column = LaneOf(state).Cards.Select(c => c.Key).ToList();
        var index = Math.Max(0, column.IndexOf(r.Id));
        var next = index + 1 < column.Count ? column[index + 1] : index > 0 ? column[index - 1] : null;
        var done = false;
        deciding = true;
        Evaluate();
        using (Ui.Busy(button, "Đang ghi…"))
        {
            try
            {
                var result = await Api.CommandAsync(command, input, Api.PendingCommands.For(command, input));
                Api.PendingCommands.Succeeded(command, input);
                sent = command switch
                {
                    "approve_return_intake" => intakeChoice.Selected == "reject" ? $"{number}: đã từ chối tiếp nhận, khách nhận ghi chú." : $"{number}: đã duyệt gửi trả. Hồ sơ chờ kho kiểm khi hàng về.",
                    "receive_return" => $"{number}: đã ghi hàng về kho, hàng vào khu cách ly. Ghi kết quả kiểm khi kiểm xong.",
                    "inspect_return" => $"{number}: đã ghi kết quả kiểm ({ConditionLabel(conditionChoice.Selected).ToLowerInvariant()}, {(eligibleChoice.Selected == "yes" ? "đủ điều kiện" : "không đủ điều kiện")}). Chờ chủ cửa hàng quyết định.",
                    "approve_return" when Ui.Text(result, "state") == "rejected" => $"{number}: đã xác nhận từ chối. Nhân viên đơn gửi trả hàng cho khách.",
                    "approve_return" => $"{number}: đã lập chứng từ giảm {Ui.Text(result, "creditNoteNo")} · {Kit.N(PaymentAttempt.Money(result, "totalVnd"))} ₫. Hoàn tiền cho khách ở trang Hoàn tiền.",
                    _ => $"{number}: đã ghi gửi trả lại hàng, mã vận đơn {tracking}."
                };
                done = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                var unknown = ex is HttpRequestException or OperationCanceledException;
                if (ex is ApiException { Code: "STATE_CONFLICT" })
                {
                    // Someone else moved the case on. Show it where it is now, with what happened.
                    deciding = false;
                    await RefreshAsync();
                    if (IsDisposed) return;
                    var now = all.FirstOrDefault(x => x.Id == r.Id);
                    sent = now is not null && now.State != r.State ? $"{number}: hồ sơ vừa chuyển sang «{Step(now).Text}» ở phiên khác nên chưa ghi gì thêm. Đang hiện hồ sơ hiện tại." : $"{number}: {Ui.Error(ex)} Danh sách vừa được làm mới.";
                    sentWarning = true;
                    if (now is not null) await FocusAsync(r.Id); else { Status.ForeColor = Ui.Warning; Status.Text = sent; }
                    return;
                }
                failedId = r.Id;
                failureTone = unknown ? Tone.Warn : Tone.Bad;
                failure = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Đừng coi là thất bại: bấm Làm mới để xem hồ sơ đã sang bước mới chưa. Bấm lại với cùng nội dung vẫn an toàn, máy chủ nhận ra yêu cầu cũ."
                    : Ui.Error(ex) + " Nội dung đang nhập được giữ.";
                Status.ForeColor = Ui.Warning;
                Status.Text = unknown ? $"{number}: chưa rõ kết quả. Bấm Làm mới để kiểm tra." : $"{number}: chưa ghi được. {Ui.Error(ex)}";
            }
            finally { deciding = false; if (!IsDisposed) Evaluate(); }
        }
        if (IsDisposed || !done) return;
        var stay = r.Id;
        shown = null;
        await RefreshAsync();
        if (IsDisposed) return;
        // Move on to the next card of the same column; the card just handled now stands in the column of its new step.
        var lane = LaneOf(state);
        if (all.FirstOrDefault(x => x.Id == stay) is { } moved && moved.Queue == state) { lane.Select(stay, false); ShowRecord(moved); }
        else if (next is not null && lane.Select(next, false) && lane.Current?.Source is ReturnCase following) ShowRecord(following);
        lane.Focus();
    }
    internal override bool CanLeave() => !deciding;
    internal override bool HasPendingWrite => deciding;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    // What was just sent belongs to that moment: after a visit to another page (e.g. the refund itself) it would be stale.
    protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); if (Parent is null) { sent = ""; sentWarning = false; } }
    protected override void Dispose(bool managed)
    {
        if (managed) disposing = true;
        base.Dispose(managed);
        if (!managed) return;
        foreach (var (image, _) in photos.Values) image?.Dispose();
        photos.Clear();
    }
}
