using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>One BotZone Care case as the server reads it (D16): the device and its order, the Care dates, every step
/// taken with the note the customer received, whether the owner approved a swap (the same check the server makes
/// before the warehouse may hand one over), the device swap and the Care credit note. No amounts: the warehouse reads it too.</summary>
internal sealed record CareCase(JsonElement Row)
{
    internal string Id => Ui.Text(Row, "id");
    internal string State => Ui.Text(Row, "state");
    internal string OrderId => Ui.Text(Row, "order_id");
    internal string OrderNo => Ui.Text(Row, "order_no") is { Length: > 0 } no ? no : OrderId.Length > 0 ? "Đơn " + Kit.ShortId(OrderId) : "Hồ sơ Care " + Kit.ShortId(Id);
    internal string CustomerId => Ui.Text(Row, "customer_id");
    internal string Description => Ui.Text(Row, "description").Trim();
    internal string DamageKind => Ui.Text(Row, "damage_kind");
    internal string Inspection => Ui.Text(Row, "inspection_result").Trim();
    internal DateTimeOffset? Created => Kit.When(Row, "created_at");
    internal string Product => Ui.Text(Row, "product_name") is { Length: > 0 } name ? name : Sku;
    internal string Sku => Ui.Text(Row, "sku");
    internal bool Serialized => Ui.Text(Row, "tracking_mode") != "quantity";
    internal string Serial => Ui.Text(Row, "serial");
    internal DateOnly? StartsOn => DateOnly.TryParse(Ui.Text(Row, "starts_on"), CultureInfo.InvariantCulture, out var d) ? d : null;
    internal DateOnly? EndsOn => DateOnly.TryParse(Ui.Text(Row, "ends_on"), CultureInfo.InvariantCulture, out var d) ? d : null;
    internal bool Used => Flag(Row, "used");
    internal int Available => Kit.Int(Row, "available");
    /// <summary>An owner approved swapping the device; the warehouse may hand one over only then.</summary>
    internal bool Approved => Flag(Row, "approved");
    internal IReadOnlyList<JsonElement> History => Ui.Rows(Row, "history");
    internal IReadOnlyList<JsonElement> Evidence => Ui.Rows(Row, "evidence");
    internal IReadOnlyList<JsonElement> Candidates => Ui.Rows(Row, "candidates");
    internal JsonElement Replacement => Row.TryGetProperty("replacement", out var v) && v.ValueKind == JsonValueKind.Object ? v : default;
    internal string CreditNoteId => Ui.Text(Row, "credit_note_id");
    internal string CreditNoteNo => Ui.Text(Row, "credit_note_no");
    internal static bool Flag(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
    internal JsonElement Last(string step) => History.LastOrDefault(x => Ui.Text(x, "event") == step);
    /// <summary>False for a row from an API before D16, which has no steps, approval or stock to go by.</summary>
    internal static bool Current(JsonElement row) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty("history", out _);
    internal bool Has(string step) => Last(step).ValueKind == JsonValueKind.Object;
    /// <summary>The device is at the store: received at the counter. A case refused when asked never left the customer.</summary>
    internal bool DeviceHeld => State switch
    {
        "requested" => false,
        // Cases from before the step log have no steps: one refused at the request carries the server's fixed reason.
        "rejected" => Has("receive") || History.Count == 0 && Inspection.Length > 0 && Inspection != AutoRefusal,
        _ => true
    };
    /// <summary>The reason request_warranty writes when it refuses accidental or liquid damage on its own.</summary>
    internal const string AutoRefusal = "BotZone Care chỉ gia hạn lỗi phần cứng; không bảo vệ rơi vỡ/vào nước.";
    /// <summary>No same-version unit left to swap in: the owner refunds instead (the server allows a refund only then).</summary>
    internal bool OutOfStock => Available <= 0;
    internal string Queue => State switch
    {
        "requested" => "intake",
        "received" or "inspected" or "repairing" => "tech",
        "replace" when Approved && !OutOfStock => "tech",
        "replace" or "refund" => "decide",
        "repaired" or "replaced" or "refunded" => "handover",
        "rejected" when DeviceHeld => "handover",
        _ => "done"
    };
    /// <summary>When the case reached the step it waits on: its latest step, or the request.</summary>
    internal DateTimeOffset? Since => History.Count > 0 ? Kit.When(History[^1], "at") ?? Created : Created;
    /// <summary>When the device came in at the counter; a case from before the step log, or without its intake step, counts from the request.</summary>
    internal DateTimeOffset? HeldSince => Has("receive") ? Kit.When(Last("receive"), "at") ?? Created : Created;
    /// <summary>How the case ended or is ending: repair, swap, refund or refusal.</summary>
    internal string Outcome => Has("replace") || State == "replaced" ? "replaced" : Has("refund_approved") || State is "refund" or "refunded" ? "refunded"
        : Has("repaired") || State == "repaired" ? "repaired" : State == "rejected" || Has("reject") || DamageKind != "hardware" && Has("inspect") ? "rejected" : "";
}

// BotZone Care: a device under the extended hardware warranty moves through intake at the counter (order staff), the
// technical work (warehouse), the owner's decision when it cannot be repaired, and the hand-back that closes it. Every
// role sees the whole case and acts only on its own step; the swap button appears only once the owner has approved it.
internal sealed class CareView : WorkspacePage
{
    // D36: one level of the shelf per holder of the device, in the order a device passes them.
    private static readonly (string Key, string Title, string Who)[] Queues =
        [("intake", "Chờ khách mang tới", "khách còn giữ máy"), ("tech", "Kho", "kiểm định, sửa, xuất máy thay"), ("decide", "Chủ cửa hàng", "duyệt đổi máy hoặc hoàn tiền"),
         ("handover", "Quầy trả máy", "trả máy cho khách rồi đóng hồ sơ"), ("done", "Đã xong", "đã trả máy, đã hoàn tiền hoặc từ chối")];
    private readonly Actor actor;
    private readonly string role;
    private readonly Func<string, string, Task> openRecord;
    private readonly SegmentTabs scope = new() { Name = "careScope", AccessibleName = "Phần kệ đang xem" };
    private readonly RulerLegend legend = new("careRuler");
    private readonly Card shelfCard = new() { Name = "careShelfCard" };
    private readonly SearchField search = new("careSearch", "Tìm đơn, máy, số máy, khách");
    private readonly FixedHost searchHost;
    private readonly DeviceShelf shelf = new("careShelf", "Kệ máy BotZone Care");
    private readonly EmptyPanel empty = new("careEmpty");
    private readonly SidePanel preview = new("carePreview");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted), pWhen = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag pState = new("careState");
    private readonly StepStrip pSteps = new();
    private readonly Label pDevice = Kit.Text("", Kit.Strong), pDeviceNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly CountFigures pFigures = new() { Name = "careFigures" };
    private readonly Label pAskTitle = Kit.Text("Khách mô tả", Kit.Strong), pAsk = Kit.Text("", Kit.Body, Ui.Ink), pPhotosTitle = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly FlowLayoutPanel pPhotos = new() { Name = "carePhotos", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly Label pHistoryTitle = Kit.Text("Diễn biến · mới nhất ở trên", Kit.Strong);
    private readonly CaseTimeline pHistory = new("careHistory");
    // The step this role owns, pinned beside its button.
    private readonly Panel decision = new() { Name = "careDecision", BackColor = Ui.Surface };
    private readonly Label caption = Kit.Text("", Kit.SmallStrong, Ui.Muted), unitsCaption = Kit.Text("", Kit.SmallStrong, Ui.Muted);
    private readonly SegmentTabs damageChoice = Segments("careDamage", "Kết quả kiểm định", [("hardware", "Lỗi phần cứng"), ("accidental", "Rơi vỡ, va đập"), ("liquid", "Vào nước")]);
    private readonly SegmentTabs repairChoice = Segments("careRepair", "Bước kỹ thuật", [("repair", "Bắt đầu sửa"), ("unrepairable", "Không sửa được")]);
    private readonly SegmentTabs fixedChoice = Segments("careRepaired", "Kết quả sửa", [("repaired", "Sửa xong"), ("unrepairable", "Không sửa được")]);
    private readonly SegmentTabs decideChoice = Segments("careDecide", "Phương án", [("approve_replace", "Đổi máy cùng phiên bản"), ("refund", "Hoàn tiền"), ("reject", "Từ chối")]);
    // The units (or lots) the warehouse may hand over, oldest first, as the server takes them.
    // Not flush: rows here are chosen, so the current one carries the marker and needs the usual indent beside it.
    private readonly KitGrid pUnits = new("careSwapUnits", "Máy thay thế", headers: false, height: 40);
    private readonly FlowLayoutPanel picks = new() { Name = "carePicks", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly TextBox pNote = new() { Name = "careNote", AccessibleName = "Ghi chú gửi khách, bắt buộc", Multiline = true, AcceptsReturn = false, MaxLength = 2000, Font = Kit.Body };
    private readonly Control noteFrame;
    private readonly Button act, cancel, rejectStart, refunds, showOrder;
    private List<CareCase> all = [];
    private Dictionary<string, string> customers = [], staff = [];
    // What the server says is still owed for each Care credit note, keyed by claim. Empty where the role may not read refunds.
    private Dictionary<string, RefundCase> refundCases = [];
    private readonly Dictionary<string, (Image? Image, string Missing)> photos = [];
    private readonly HashSet<string> loadingPhotos = [];
    private CareCase? shown;
    private string state = "", view = "open", sent = "", mode = "", failedId = "", failure = "", photosHead = "";
    private Tone failureTone = Tone.Bad;
    private bool sentWarning, truncated, deciding, detailOpen, stacked, disposing, outdated, placed;
    private int terse;
    private string pinnedFor = "";

    internal string ActiveQueue => state;
    /// <summary>"open" (the shelf of devices being handled) or "done"; empty while a search spans both.</summary>
    internal string View => scope.Selected;
    internal bool DetailOpen => detailOpen;
    internal CareCase? Shown => shown;
    internal string Mode => mode;
    internal IReadOnlyList<CareCase> Cases => all;

    internal CareView(ApiClient api, Actor actor, Func<string, string, Task> openRecord) : base(api, "BotZone Care")
    {
        this.actor = actor;
        role = actor.Role;
        this.openRecord = openRecord;
        Subtitle = role switch
        {
            "order_staff" => "Tiếp nhận máy khách mang tới và trả máy khi có kết quả. Kho kiểm định và sửa, chủ cửa hàng duyệt đổi máy hoặc hoàn tiền.",
            "warehouse_staff" => "Kiểm định, sửa máy và xuất máy thay khi chủ cửa hàng đã duyệt. Care chỉ gia hạn lỗi phần cứng.",
            _ => "Duyệt đổi máy cùng phiên bản, hoàn tiền khi hết máy, hoặc từ chối. Care gia hạn lỗi phần cứng 12 tháng sau bảo hành chuẩn."
        };
        searchHost = AddAction(new FixedHost(search, 300, 38, share: .24f) { Name = "careSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        scope.Add("open", "Đang xử lý");
        scope.Add("done", "Đã xong");
        scope.Select("open", false);
        scope.Changed += Scope;
        shelf.Picked += () =>
        {
            if (shelf.Current?.Source is not CareCase r) return;
            state = r.Queue;
            ShowRecord(r);
            if (stacked && shelf.ByMouse && !detailOpen) { detailOpen = true; Rearrange(); }
        };
        shelf.Opened += OpenDetail;
        search.Box.TextChanged += (_, _) => Searched();
        search.Submitted += () => { if (shelf.Tiles.Count > 0) shelf.Focus(); };
        // The hint names everything a search reads while it fits whole; a narrower box keeps the one word that matters.
        search.Box.SizeChanged += (_, _) =>
        {
            const string whole = "Tìm đơn, máy, số máy, khách";
            search.Box.PlaceholderText = TextRenderer.MeasureText(whole, search.Box.Font).Width <= search.Box.ClientSize.Width - this.S(4) ? whole : "Tìm máy";
        };
        shelfCard.Controls.AddRange([shelf, empty]);
        shelfCard.Layout += (_, _) => ArrangeShelf();

        pUnits.AddColumn("Unit", "", 62, 150, sortable: false);
        pUnits.AddColumn("Lot", "", 38, 110, true, false);
        pUnits.RowSelected += _ => Evaluate();
        foreach (var label in new[] { pName, pAsk, pDeviceNote, pPhotosTitle }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        pFigures.BackColor = pState.BackColor = Ui.Surface;
        noteFrame = Ui.FrameInput(pNote); noteFrame.Dock = DockStyle.None;
        foreach (var tabs in new[] { damageChoice, repairChoice, fixedChoice, decideChoice }) tabs.Changed += _ => Evaluate();
        pNote.TextChanged += (_, _) => { if (failedId.Length > 0) { failedId = ""; Evaluate(); } };
        decision.Controls.AddRange([caption, damageChoice, repairChoice, fixedChoice, decideChoice, unitsCaption, pUnits, picks, noteFrame]);
        decision.Visible = false;
        preview.Footer.SetEditor(decision, ArrangeDecision);
        preview.Facts.Body.Controls.AddRange([pName, pIdentity, pWhen, pState, pSteps, pDevice, pDeviceNote, pFigures, pAskTitle, pAsk, pPhotosTitle, pPhotos, pHistoryTitle, pHistory]);
        preview.Body = ArrangePreview;
        act = preview.Footer.Add(Ui.Button("Ghi nhận", async (_, _) => await ActAsync(), true));
        act.Name = "careAct";
        cancel = preview.Footer.Add(Ui.Button("Thôi", (_, _) => { if (shown is { } r) { mode = ModeOf(r); ResetDecision(r); Evaluate(); } }));
        cancel.Name = "careCancel";
        rejectStart = preview.Footer.Add(Ui.Button("Từ chối hồ sơ", (_, _) => StartReject()));
        rejectStart.Name = "careRejectStart";
        rejectStart.AccessibleDescription = "Từ chối hồ sơ trước khi kho có kết luận. Nhân viên đơn trả lại máy cho khách.";
        refunds = preview.Footer.Add(Ui.Button("Mở Hoàn tiền", async (_, _) => { if (shown is { } r) await openRecord("refunds", r.Id); }));
        refunds.Name = "openCareRefunds";
        showOrder = preview.Footer.Add(Ui.Button("Mở đơn hàng", async (_, _) => { if (shown is { OrderId.Length: > 0 } r) await openRecord("orders", r.OrderId); }));
        showOrder.Name = "openCareOrder";
        preview.ShowEmpty("Chưa chọn hồ sơ", "Chọn một hồ sơ để xem máy, diễn biến từng bước và việc tiếp theo.");
        preview.SetBackText("← Kệ máy");
        preview.BackRequested += () => { detailOpen = false; Rearrange(); shelf.Focus(); };
        Controls.AddRange([scope, legend, shelfCard, preview]);
    }
    private static SegmentTabs Segments(string name, string label, (string Key, string Label)[] items)
    {
        var tabs = new SegmentTabs { Name = name, BackColor = Ui.Surface, AccessibleName = label };
        foreach (var (key, text) in items) tabs.Add(key, text);
        tabs.Clear();
        return tabs;
    }

    // ------------------------------------------------------------------ labels
    internal static string DamageLabel(string kind) => kind switch { "hardware" => "lỗi phần cứng", "accidental" => "rơi vỡ, va đập", "liquid" => "vào nước", _ => kind };
    private bool Mine(CareCase r) => r.Queue switch { "intake" or "handover" => role == "order_staff", "tech" => role == "warehouse_staff", "decide" => role == "owner", _ => false };
    private string Customer(CareCase r) => customers.GetValueOrDefault(r.CustomerId) ?? "";
    private string Who(CareCase r) => Customer(r) is { Length: > 0 } name ? name : role == "warehouse_staff" ? "Hồ sơ " + Kit.ShortId(r.Id) : "Khách chưa có tên";
    private string Person(JsonElement step, CareCase r)
    {
        var id = Ui.Text(step, "by");
        if (id.Length > 0 && id == actor.Id) return "Bạn";
        if (staff.GetValueOrDefault(id) is { Length: > 0 } name) return name;
        return Ui.Text(step, "role") switch { "owner" => "Chủ cửa hàng", "order_staff" => "Nhân viên đơn", "warehouse_staff" => "Kho", "customer" => Customer(r) is { Length: > 0 } c ? c : "Khách", _ => "" };
    }
    private static string Stamp(DateTimeOffset? at)
    {
        if (at is null) return "—";
        var local = at.Value.ToOffset(TimeSpan.FromHours(7));
        return local.Year == DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year ? local.ToString("HH:mm dd/MM") : local.ToString("dd/MM/yyyy");
    }
    private static string Date(DateOnly? day) => day?.ToString("dd/MM/yyyy") ?? "—";
    private string DeviceLine(CareCase r) => r.Serialized ? r.Serial.Length > 0 ? "Số máy " + r.Serial : "Chưa ghi số máy" : "Phụ kiện theo lô";
    private (string Text, string Sub, Tone Tone) Step(CareCase r)
    {
        var mine = Mine(r);
        Tone Turn(Tone other) => mine ? Tone.Accent : other;
        var refund = refundCases.GetValueOrDefault(r.Id);
        return r.State switch
        {
            "requested" => ("Chờ tiếp nhận", role == "order_staff" ? "việc của bạn" : "khách mang máy tới", Turn(Tone.Neutral)),
            "received" => ("Chờ kiểm định", role == "warehouse_staff" ? "việc của bạn" : "máy đã ở cửa hàng", Turn(Tone.Neutral)),
            "inspected" => ("Đủ điều kiện Care", "chờ kho sửa", Turn(Tone.Info)),
            "repairing" => ("Đang sửa", role == "warehouse_staff" ? "ghi khi sửa xong" : "kho đang sửa", Turn(Tone.Info)),
            "replace" when r.Approved && !r.OutOfStock => ("Chủ đã duyệt đổi máy", role == "warehouse_staff" ? "việc của bạn: xuất máy" : "chờ kho xuất máy thay", Turn(Tone.Good)),
            "replace" when r.Approved => ("Hết máy để đổi", "chờ chủ cửa hàng hoàn tiền", Turn(Tone.Warn)),
            "replace" => ("Không sửa được", r.OutOfStock ? "hết máy cùng phiên bản" : "chờ chủ duyệt đổi máy", Turn(Tone.Warn)),
            "refund" => ("Đã lập chứng từ giảm", refund switch
            {
                { NeedsConfirm: true } => "chờ xác nhận ở Hoàn tiền",
                { Remaining: > 0 } owed => $"chờ hoàn {Kit.N(owed.Remaining)} ₫",
                _ => "chờ hoàn tiền"
            }, Turn(Tone.Info)),
            "repaired" => ("Đã sửa xong", "chờ trả máy cho khách", Turn(Tone.Good)),
            "replaced" => ("Đã đổi máy", "chờ trao máy thay", Turn(Tone.Good)),
            "refunded" => ("Đã hoàn tiền", "chờ đóng hồ sơ", Turn(Tone.Good)),
            "rejected" when r.DeviceHeld => ("Từ chối", "chờ trả lại máy", Turn(Tone.Bad)),
            "rejected" => ("Từ chối khi yêu cầu", "khách báo " + DamageLabel(r.DamageKind), Tone.Neutral),
            "closed" => ("Đã đóng", r.Outcome switch { "repaired" => "đã trả máy đã sửa", "replaced" => "đã trao máy thay", "refunded" => "đã hoàn tiền", "rejected" => "đã trả lại máy", _ => "" }, Tone.Neutral),
            _ => (r.State, "", Tone.Neutral)
        };
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        stacked = this.Logical(area.Width) < 860;
        var side = this.S(this.Logical(area.Width) < 1100 ? 410 : 480);
        var left = stacked ? area.Width : area.Width - side - gap;
        var top = !(stacked && detailOpen);
        // The part of the shelf, and what its rulers measure, sit above the shelf only; the case beside it keeps the full height.
        scope.Visible = top;
        var y = area.Top;
        if (top)
        {
            var row = this.S(36);
            scope.SetBounds(area.Left, y, Math.Min(left, scope.PreferredWidth), row);
            var room = left - scope.Width - this.S(16);
            legend.Visible = view == "open" && search.Box.Text.Trim().Length == 0 && legend.PreferredWidth <= room;
            if (legend.Visible) legend.SetBounds(area.Left + left - legend.PreferredWidth, y, legend.PreferredWidth, row);
            y += row + gap;
        }
        else legend.Visible = false;
        shelfCard.Visible = !stacked || !detailOpen;
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        shelfCard.SetBounds(area.Left, y, left, Math.Max(this.S(120), area.Bottom - y));
        preview.SetBounds(stacked ? area.Left : area.Right - side, stacked ? area.Top : area.Top, stacked ? area.Width : side, area.Height);
        PinDecision();
    }
    private void ArrangeShelf()
    {
        var inner = Rectangle.FromLTRB(this.S(2), this.S(4), shelfCard.Width - this.S(2), shelfCard.Height - this.S(4));
        shelf.Bounds = empty.Bounds = inner;
    }
    private int ArrangePreview(int width)
    {
        if (shown is null) return 0;
        var flow = new SidePanel.Flow(preview, width, 10);
        var pill = pState.Measure();
        var oneLine = TextRenderer.MeasureText(pName.Text, pName.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(12) + pill <= flow.Width;
        pWhen.Visible = !oneLine;
        if (oneLine) flow.Pair(pName, pState, pill, Math.Max(this.S(30), flow.Wrap(pName, 1)), 2);
        else flow.Put(pName, true, flow.Wrap(pName, 2), 0);
        flow.Put(pIdentity, pIdentity.Text.Length > 0, this.S(22), oneLine ? 8 : 6);
        if (!oneLine) flow.Pair(pWhen, pState, Math.Min(flow.Width / 2, pill), this.S(26), 10);
        // The state pill already names the step; the strip gives way first so the device and its figures stay in view.
        flow.Put(pSteps, flow.Y + this.S(54 + 12 + 150) <= preview.Facts.Height, this.S(54), 12);
        flow.Put(pDevice, true, flow.Wrap(pDevice, 2), 0);
        flow.Put(pDeviceNote, pDeviceNote.Text.Length > 0, flow.Wrap(pDeviceNote, 3), 10);
        // Past inspection, the step at hand rests on what the last one found: that comes before the figures, so a short
        // panel still shows it above the pinned decision. The stock it needs is also in the footer's sentence.
        var later = mode.Length > 0 && mode is not ("receive" or "inspect");
        if (!later) flow.Put(pFigures, true, this.S(76), 12);
        void Ask()
        {
            flow.Put(pAskTitle, pAsk.Text.Length > 0, this.S(22), 2);
            flow.Put(pAsk, pAsk.Text.Length > 0, flow.Wrap(pAsk, 6), 6);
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
        // At intake and inspection what the customer said decides the step; later, what the last step found.
        if (mode is "receive" or "inspect") { Ask(); History(); }
        else if (later) { History(); flow.Put(pFigures, true, this.S(76), 12); Ask(); }
        else { History(); Ask(); }
        if (!preview.Footer.EditorPinned && decision.Visible) flow.Put(decision, true, ArrangeDecision(flow.Width), 10);
        return flow.Y;
    }
    // The choice and note stay beside the button they feed unless that leaves the case itself too little room.
    private void PinDecision()
    {
        if (preview.Height < 60) return;
        // A hidden panel measures its notice as empty: work it out again once the case is on screen.
        var key = $"{shown?.Id}|{shown?.State}|{mode}|{preview.Width}x{preview.Height}|{preview.Visible}";
        if (key == pinnedFor) { Visibility(); return; }
        pinnedFor = key;
        preview.Footer.EditorPinned = true;
        var width = Math.Max(60, preview.Width - 2);
        // The case keeps room for its heading, device and the figures or the latest step (the step strip gives way); then
        // the choices give way.
        var room = preview.Height - this.S(236);
        terse = 0;
        Visibility();
        var pin = preview.Footer.Place(width, false) <= room;
        for (; !pin && terse < 2; pin = preview.Footer.Place(width, false) <= room) { terse++; Visibility(); }
        // Even at its tersest, the choice may not leave the case less than its heading, device and latest step: below that it
        // scrolls with the case and only the buttons stay pinned.
        if (!pin) pin = preview.Footer.Place(width, false) <= preview.Height - this.S(170);
        if (!pin) { terse = 0; Visibility(); }
        preview.Footer.EditorPinned = pin;
        var home = pin ? (Control)preview.Footer : preview.Facts.Body;
        if (decision.Parent != home) decision.Parent = home;
        preview.Refit();
    }
    private void Visibility()
    {
        var acting = mode.Length > 0;
        caption.Visible = acting && caption.Text.Length > 0 && terse == 0;
        unitsCaption.Visible = mode == "swap" && terse == 0;
        picks.Visible = acting && picks.Controls.Count > 0 && terse < 2;
    }
    // Whole lines only: the frame keeps 8 px above and below the text box, which adds a few px of its own.
    private int NoteHeight(int lines) => lines * TextRenderer.MeasureText("Ag", pNote.Font).Height + this.S(16) + this.S(6);
    private int ArrangeDecision(int width)
    {
        var y = 0;
        void Put(Control c, int height, int after = 6) { if (!c.Visible) return; c.SetBounds(0, y, width, height); y += height + this.S(after); }
        void Tabs(SegmentTabs tabs) { if (!tabs.Visible) return; tabs.SetBounds(0, y, Math.Min(width, tabs.PreferredWidth), this.S(36)); y += this.S(36 + 6); }
        Put(caption, this.S(20), 2);
        Tabs(damageChoice);
        Tabs(repairChoice);
        Tabs(fixedChoice);
        Tabs(decideChoice);
        Put(unitsCaption, this.S(20), 2);
        if (pUnits.Visible) Put(pUnits, Math.Max(1, Math.Min(terse >= 1 ? 2 : 3, pUnits.Rows.Count)) * this.S(40) + 2);
        if (picks.Visible) { picks.MaximumSize = new Size(width, 0); Put(picks, picks.GetPreferredSize(new Size(width, 0)).Height); }
        Put(noteFrame, NoteHeight(terse >= 1 ? 1 : 2), 0);
        return y;
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            var cases = Kit.AllRows(Api, "warranty", "", 10, token, x => cut = x);
            var lookups = Api.GetAsync<JsonElement>("api/admin/lookups", token);
            // Refund facts only where the role may read them; an API from before the refund read leaves them out.
            var refundRows = role is "owner" or "order_staff" ? Kit.Optional(() => Kit.AllRows(Api, "refund_cases", "", 10, token)) : Task.FromResult<List<JsonElement>?>(null);
            await Task.WhenAll(cases, lookups, refundRows);
            return (cases: await cases, lookups: await lookups, refunds: await refundRows, cut);
        }, data =>
        {
            truncated = data.cut;
            // An API from before D16 returns the bare claim: no order, steps, approval or stock. Read as it is, it would
            // offer the wrong step (no stock reads as none left, no approval as none given), so the page shows nothing.
            outdated = data.cases.Any(x => x.ValueKind == JsonValueKind.Object && !CareCase.Current(x));
            all = outdated ? [] : data.cases.Select(x => new CareCase(x)).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            customers = Ui.Rows(data.lookups, "customers").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            staff = Ui.Rows(data.lookups, "staff").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            refundCases = (data.refunds ?? []).Select(x => new RefundCase(x)).Where(x => x.ClaimId.Length > 0).GroupBy(x => x.ClaimId).ToDictionary(g => g.Key, g => g.First());
            failedId = failure = "";
            if (state.Length == 0)
            {
                state = Queues.Select(q => q.Key).FirstOrDefault(k => all.Any(x => x.Queue == k && Mine(x))) ?? Queues.Select(q => q.Key).FirstOrDefault(k => all.Any(x => x.Queue == k)) ?? "intake";
                view = state == "done" ? "done" : "open";
                scope.Select(view, false);
            }
            Summarise();
            Bind();
        });
        if (outdated && !HasLoadError && !IsDisposed)
        {
            ShowEmpty("Cần cập nhật API cho BotZone Care", "API đang chạy bản cũ nên chưa trả mã đơn, các bước đã làm, máy còn trong kho và việc chủ đã duyệt đổi máy. Trang không hiện hồ sơ để không gợi ý sai bước. Chạy lại API từ mã nguồn hiện tại rồi bấm Thử lại.", "Thử lại", async () => await RefreshAsync());
            Status.ForeColor = Ui.Warning;
            Status.Text = "API bản cũ: chưa có đường đọc hồ sơ Care mới (D16).";
            return;
        }
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được hồ sơ Care", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
    }
    private void Summarise()
    {
        scope.SetCount("open", outdated ? null : all.Count(x => x.Queue != "done"), truncated);
        scope.SetCount("done", outdated ? null : all.Count(x => x.Queue == "done"), truncated);
    }
    /// <summary>The split of a level by the step its devices wait on, or how its days are counted.</summary>
    private string LevelNote(string key, List<CareCase> rows)
    {
        string Count(Func<CareCase, bool> match, string text) => rows.Count(match) is var n and > 0 ? $"{Kit.N(n)} {text}" : "";
        string Join(params string[] parts) => string.Join(" · ", parts.Where(x => x.Length > 0));
        return key switch
        {
            "intake" => rows.Count > 0 ? "số ngày tính từ lúc khách yêu cầu" : "",
            "tech" => Join(Count(x => x.State == "received", "kiểm định"), Count(x => x.State is "inspected" or "repairing", "sửa"), Count(x => x.State == "replace", "xuất máy")),
            "decide" => Join(Count(x => x.State == "replace" && !x.OutOfStock, "chờ duyệt đổi"), Count(x => x.State == "replace" && x.OutOfStock, "hết máy"), Count(x => x.State == "refund", "chờ hoàn")),
            "handover" => Join(Count(x => x.State == "repaired", "đã sửa"), Count(x => x.State == "replaced", "đổi máy"), Count(x => x.State == "refunded", "đã hoàn"), Count(x => x.State == "rejected", "trả lại")),
            _ => Join(Count(x => x.State == "closed", "đã đóng"), Count(x => x.State == "rejected", "từ chối khi yêu cầu"))
        };
    }
    private static string LevelEmpty(string key) => key switch
    {
        "intake" => "Không có yêu cầu nào chờ khách mang máy tới.",
        "tech" => "Kho không có máy chờ.",
        "decide" => "Không có hồ sơ chờ chủ quyết định.",
        "handover" => "Không có máy chờ trả.",
        _ => "Chưa có hồ sơ xong."
    };
    /// <summary>The end of the serial: enough to find the device on the bench without reading eighteen digits.</summary>
    private static string Tail(CareCase r)
    {
        if (!r.Serialized) return "theo lô";
        if (r.Serial.Length == 0) return "chưa ghi số máy";
        if (r.Serial.Length <= 6) return r.Serial;
        // The last four characters, as a card is read out, from the last dash when one falls inside them ("…0005", not "…-005").
        var tail = r.Serial[^4..];
        return "…" + (tail.LastIndexOf('-') is var dash and >= 0 ? tail[(dash + 1)..] : tail);
    }
    private static string ShortOrder(CareCase r) => r.OrderNo.Length <= 12 ? r.OrderNo : "…" + r.OrderNo[^6..];
    private ShelfTile Tile(CareCase x)
    {
        var (text, sub, tone) = Step(x);
        var done = x.Queue == "done";
        var held = !done && x.DeviceHeld;
        var since = held ? x.HeldSince : x.Created;
        var hours = held && since is { } at ? Math.Max(0, (DateTimeOffset.UtcNow - at).TotalHours) : 0;
        var local = x.Since?.ToOffset(TimeSpan.FromHours(7));
        var days = done ? local?.ToString("dd/MM") ?? "" : Kit.Waiting(since);
        // The warehouse sees no customer names; the counter and the owner know the device by whose it is.
        var tail = Tail(x);
        var line2 = role == "warehouse_staff" || Customer(x).Length == 0 ? $"{tail} · {ShortOrder(x)}|{tail}" : $"{tail} · {Customer(x)}|{tail} · {ShortOrder(x)}|{tail}";
        var pill = done && x.State == "closed" && sub.Length > 0 ? char.ToUpper(sub[0], CultureInfo.GetCultureInfo("vi-VN")) + sub[1..] : text;
        var when = done ? "cập nhật " + Kit.Day(x.Since) : held ? "ở cửa hàng " + days : "khách yêu cầu " + days + " trước, máy chưa tới";
        var spoken = string.Join(", ", new[] { x.Product, DeviceLine(x), role == "warehouse_staff" ? x.OrderNo : Who(x), text, sub, when }.Where(v => v.Length > 0));
        return new ShelfTile(x.Id, x, x.Product, line2, pill, done ? Tone.Neutral : tone, days, hours, held, spoken);
    }
    private void Scope(string key)
    {
        if (deciding || key.Length == 0) return;
        sent = "";
        sentWarning = false;
        view = key;
        detailOpen = false;
        if (search.Box.Text.Length > 0) search.Box.Clear();
        Bind(shelf.Tiles.FirstOrDefault(t => t.Source is CareCase c && (c.Queue == "done") == (key == "done"))?.Key);
        Rearrange();
        if (!IsDisposed && shelf.Tiles.Count > 0) shelf.Focus();
    }
    private void Searched()
    {
        // A search spans the whole shelf, finished cases included; clearing it returns to the part that was open.
        if (search.Box.Text.Trim().Length > 0) scope.Clear(); else scope.Select(view, false);
        Bind();
        Rearrange();
    }
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
    }
    private void Bind(string? select = null)
    {
        if (disposing) return;
        var q = search.Box.Text.Trim();
        bool Match(CareCase x) => q.Length == 0 || new[] { x.OrderNo, Customer(x), x.Product, x.Sku, x.Serial, x.Description, Step(x).Text, x.CreditNoteNo, Ui.Text(x.Replacement, "newSerial") }.Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase));
        var keys = q.Length > 0 ? Queues.Select(h => h.Key) : view == "done" ? ["done"] : Queues.Where(h => h.Key != "done").Select(h => h.Key);
        var levels = new List<ShelfLevel>();
        foreach (var key in keys)
        {
            var rows = all.Where(x => x.Queue == key && Match(x)).ToList();
            if (q.Length > 0 && rows.Count == 0) continue;
            // D36: the device here longest first, so the rulers shorten down the level; finished cases, latest first.
            var ordered = key == "done" ? rows.OrderByDescending(x => x.Since).ToList()
                : rows.OrderBy(x => x.DeviceHeld ? x.HeldSince : x.Created).ThenBy(x => x.Since).ToList();
            var (_, title, who) = Queues.First(h => h.Key == key);
            levels.Add(new ShelfLevel(key, title, who, LevelNote(key, rows), rows.Any(Mine), ordered.Select(Tile).ToList(), LevelEmpty(key)));
        }
        empty.Visible = false;
        // The page opens on the oldest device of the viewer's own level.
        if (!placed && select is null && levels.FirstOrDefault(l => l.Key == state) is { Tiles.Count: > 0 } own) select = own.Tiles[0].Key;
        shelf.Fill(levels, select ?? shelf.Current?.Key);
        if (!placed && shelf.Tiles.Count > 0) { placed = true; shelf.ShowLevel(shelf.CurrentLevel); }
        var count = levels.Sum(l => l.Tiles.Count);
        var words = $"số ngày máy ở cửa hàng · đầy thước = {Kit.N((int)Math.Round(shelf.Scale / 24))} ngày";
        if (legend.Words != words) { legend.Words = words; Rearrange(); }
        if (count == 0)
        {
            if (q.Length > 0) ShowEmpty("Không có máy phù hợp", "Từ khóa tìm trên cả kệ, kể cả hồ sơ đã xong.", "Xóa từ khóa", () => search.Box.Clear());
            else if (view == "done") ShowEmpty("Chưa có hồ sơ xong", "Hồ sơ đã đóng và hồ sơ từ chối khi yêu cầu nằm tại đây.", "Xem kệ đang xử lý", () => scope.Select("open"));
            ShowRecord(null);
        }
        else if (shelf.Current?.Source is CareCase current) { state = current.Queue; ShowRecord(current); }
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; ArrangeShelf(); return; }
        Status.ForeColor = Ui.Muted;
        Status.Text = $"{Kit.N(count)} máy" + (q.Length > 0 ? " khớp từ khóa" : view == "done" ? ", mới xong ở trên" : ", mỗi kệ: máy ở lâu nhất đứng đầu") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn hồ sơ cũ chưa tải" : "") + " · ←→↑↓ chọn · Enter mở · Ctrl+F tìm · F5 làm mới";
        ArrangeShelf();
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(CareCase? r)
    {
        if (disposing) return;
        if (r is null) { shown = null; mode = ""; preview.ShowEmpty("Chưa chọn hồ sơ", "Chọn một hồ sơ để xem máy, diễn biến từng bước và việc tiếp theo."); return; }
        var changed = shown?.Id != r.Id || shown?.State != r.State || shown?.Approved != r.Approved || shown?.OutOfStock != r.OutOfStock;
        shown = r;
        pName.Text = r.OrderNo;
        pIdentity.Text = string.Join(" · ", new[] { role == "warehouse_staff" ? "" : Customer(r), "hồ sơ Care " + Kit.ShortId(r.Id) }.Where(x => x.Length > 0));
        pWhen.Text = "Khách yêu cầu " + Kit.Moment(r.Created);
        var (label, _, tone) = Step(r);
        pState.Set(label, tone);
        var work = r.Outcome switch { "replaced" => "Đổi máy", "refunded" => "Hoàn tiền", "repaired" => "Sửa chữa", _ => r.State is "replace" ? "Đổi máy" : "Sửa / đổi" };
        string[] names = ["Khách yêu cầu", "Tiếp nhận", "Kiểm định", work, "Trao trả"];
        // The owner may refuse a case before the warehouse inspects it.
        var looked = r.Has("inspect") || r.Inspection.Length > 0 && r.DamageKind != "" && r.History.Count == 0 ? "Kiểm định" : "Xem xét";
        switch (r.State)
        {
            case "requested": pSteps.Set(1, Tone.Accent, names); break;
            case "received": pSteps.Set(2, Tone.Accent, names); break;
            case "inspected" or "repairing" or "replace" or "refund": pSteps.Set(3, r.State == "replace" ? Tone.Warn : Tone.Accent, names); break;
            case "repaired" or "replaced" or "refunded": pSteps.Set(4, Tone.Accent, names); break;
            // A closed case names how it ended: a refusal was never repaired, a refund hands nothing back.
            case "closed": pSteps.Set(4, Tone.Good, "Khách yêu cầu", "Tiếp nhận", looked, r.Outcome == "rejected" ? "Từ chối" : work, r.Outcome switch { "rejected" => "Đã trả lại máy", "refunded" => "Đã đóng", "replaced" => "Đã trao máy thay", _ => "Đã trả máy" }); break;
            case "rejected" when r.DeviceHeld: pSteps.Set(4, Tone.Bad, "Khách yêu cầu", "Tiếp nhận", looked, "Từ chối", "Trả lại máy"); break;
            case "rejected": pSteps.Set(1, Tone.Bad, "Khách yêu cầu", "Từ chối", "Kiểm định", "Xử lý", "Trao trả"); break;
            default: pSteps.Set(-1, Tone.Neutral, names); break;
        }
        FillDevice(r);
        FillHistory(r);
        pAsk.Text = r.Description.Length > 0 ? $"«{r.Description}»" + (r.DamageKind.Length > 0 && !r.Has("inspect") ? $"\nKhách báo: {DamageLabel(r.DamageKind)}." : "") : "";
        if (changed) { mode = ModeOf(r); ResetDecision(r); FillPhotos(r); preview.Facts.ToTop(); }
        preview.ShowRecord(true);
        Evaluate();
    }
    private void FillDevice(CareCase r)
    {
        pDevice.Text = r.Product + (r.Sku.Length > 0 && r.Sku != r.Product ? " · " + r.Sku : "");
        var swap = r.Replacement;
        pDeviceNote.Text = swap.ValueKind == JsonValueKind.Object
            ? r.Serialized ? $"Máy cũ {Ui.Text(swap, "oldSerial")} đã đổi sang máy {Ui.Text(swap, "newSerial")} lúc {Stamp(Kit.When(swap, "at"))}." : $"Đã đổi một sản phẩm mới từ lô khác lúc {Stamp(Kit.When(swap, "at"))}."
            : DeviceLine(r);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var lapsed = r.EndsOn is { } end && today >= end;
        // The same version still for sale decides between a swap and a refund; only open cases need it.
        var stock = r.State is "inspected" or "repairing" or "replace" ? (r.OutOfStock ? "Hết hàng" : Kit.N(r.Available) + " máy") : r.Used ? "Đã dùng" : "Chưa dùng";
        var period = r.StartsOn is null && r.EndsOn is null ? "—" : $"{(r.StartsOn is { } s ? s.ToString("dd/MM/yy") : "—")} – {(r.EndsOn is { } e ? e.ToString("dd/MM/yy") : "—")}";
        pFigures.Set(("Care hiệu lực", period, lapsed ? Ui.Danger : Ui.Ink),
            ("Khách yêu cầu", r.Created is { } c ? c.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yy") : "—", Ui.Ink),
            (r.State is "inspected" or "repairing" or "replace" ? "Cùng phiên bản còn" : "Gói Care", stock, r.State == "replace" && r.OutOfStock ? Ui.Danger : Ui.Ink));
    }
    // Each step in order: what it found, who took it and when, and the note the customer received; then what comes next.
    private void FillHistory(CareCase r)
    {
        string Meta(JsonElement step) { var who = Person(step, r); var at = Kit.When(step, "at"); return at is null ? who : who.Length == 0 ? Stamp(at) : $"{who} · {Stamp(at)}"; }
        var entries = new List<CareTimelineItem>();
        var request = r.Last("request");
        var photosCount = r.Evidence.Count(x => CareCase.Flag(x, "byCustomer"));
        var asked = string.Join(" · ", new[] { "Khách báo " + DamageLabel(r.Has("inspect") ? "hardware" : r.DamageKind), photosCount > 0 ? $"{Kit.N(photosCount)} ảnh" : "" }.Where(x => x.Length > 0));
        entries.Add(new(Kit.When(request, "at") ?? r.Created, new("Khách gửi yêu cầu Care", request.ValueKind == JsonValueKind.Object ? Meta(request) : $"{(Customer(r) is { Length: > 0 } n ? n : "Khách")} · {Stamp(r.Created)}", asked, "", Tone.Neutral)));
        if (r.State == "rejected" && !r.DeviceHeld && r.DamageKind != "hardware")
            entries.Add(new(r.Created, new("Tự động từ chối", Stamp(r.Created), "Care không bảo vệ " + DamageLabel(r.DamageKind), r.Inspection, Tone.Bad)));
        foreach (var step in r.History)
        {
            var note = Ui.Text(step, "note");
            var at = Kit.When(step, "at");
            CaseTimeline.Entry? entry = Ui.Text(step, "event") switch
            {
                "receive" => new("Tiếp nhận máy", Meta(step), "Máy ở khu bảo hành của cửa hàng", note, Tone.Info),
                "inspect" => r.DamageKind == "hardware" || r.State != "rejected"
                    ? new("Kiểm định: lỗi phần cứng", Meta(step), "Đủ điều kiện Care", note, Tone.Good)
                    : new("Kiểm định: " + DamageLabel(r.DamageKind), Meta(step), "Không thuộc Care", note, Tone.Bad),
                "repair" => new("Bắt đầu sửa", Meta(step), "Gói Care tính là đã dùng", note, Tone.Info),
                "repaired" => new("Sửa xong", Meta(step), "", note, Tone.Good),
                "unrepairable" => new("Không sửa được", Meta(step), "Chờ chủ cửa hàng quyết định", note, Tone.Warn),
                "replace_approved" => new("Duyệt đổi máy cùng phiên bản", Meta(step), Ui.Text(step, "serial") is { Length: > 0 } pick ? "Chọn máy " + pick : "Kho chọn máy khi xuất", note, Tone.Good),
                "replace" => new("Xuất máy thay", Meta(step), r.Replacement.ValueKind == JsonValueKind.Object && r.Serialized ? $"Máy mới {Ui.Text(r.Replacement, "newSerial")} · máy cũ vào khu cách ly" : "Máy cũ vào khu cách ly", note, Tone.Good),
                "refund_approved" => new("Duyệt hoàn tiền thay đổi máy", Meta(step), string.Join(" · ", new[] { r.CreditNoteNo, refundCases.GetValueOrDefault(r.Id) is { Credit: > 0 } rc ? $"chứng từ giảm {Kit.N(rc.Credit)} ₫" : "đã lập chứng từ giảm" }.Where(x => x.Length > 0)), note, Tone.Good),
                "refund_not_needed" => new("Xác nhận không cần hoàn", Meta(step), "Khách chưa trả tiền cho máy này", "", Tone.Neutral),
                "reject" => new("Chủ cửa hàng từ chối", Meta(step), r.DeviceHeld ? "Máy trả lại cho khách" : "", note, Tone.Bad),
                "close" => new(r.Outcome switch { "repaired" => "Trả máy đã sửa, đóng hồ sơ", "replaced" => "Trao máy thay, đóng hồ sơ", "rejected" => "Trả lại máy, đóng hồ sơ", _ => "Đóng hồ sơ" }, Meta(step), "", note, Tone.Neutral),
                _ => null
            };
            if (entry is not null) entries.Add(new(at, entry));
        }
        foreach (var refund in refundCases.GetValueOrDefault(r.Id)?.Refunds ?? [])
        {
            var status = Ui.Text(refund, "status");
            var by = Ui.Text(refund, "byName") is { Length: > 0 } payer ? payer : "Chủ cửa hàng";
            entries.Add(new(Kit.When(refund, "at"), new($"Hoàn tiền {Kit.N(PaymentAttempt.Money(refund, "amountVnd"))} ₫", $"{(Ui.Text(refund, "by") == actor.Id ? "Bạn" : by)} · {Stamp(Kit.When(refund, "at"))}",
                status switch { "completed" => "Đã hoàn", "failed" => "Hoàn thất bại", _ => "Chờ hoàn" }, "", status switch { "completed" => Tone.Good, "failed" => Tone.Bad, _ => Tone.Info })));
        }
        var ordered = entries.OrderBy(x => x.At ?? DateTimeOffset.MinValue).Select(x => x.Entry).ToList();
        ordered.Reverse();
        if (Next(r) is { } next) ordered.Insert(0, next);
        pHistory.Set(ordered);
    }
    private sealed record CareTimelineItem(DateTimeOffset? At, CaseTimeline.Entry Entry);
    // The step still to come when someone else holds the case; the reader's own step is the form beside the button.
    private CaseTimeline.Entry? Next(CareCase r)
    {
        CaseTimeline.Entry? Wait(string mine, string other, bool isMine) => isMine && ModeOf(r).Length > 0 ? null : new(isMine ? "Đến lượt bạn: " + mine : other, "", "", "", isMine ? Tone.Accent : Tone.Neutral, true);
        var owed = refundCases.GetValueOrDefault(r.Id);
        return r.State switch
        {
            "requested" => Wait("tiếp nhận máy khi khách mang tới", "Chờ nhân viên đơn tiếp nhận máy", role == "order_staff"),
            "received" => Wait("kiểm định máy", "Chờ kho kiểm định", role == "warehouse_staff"),
            "inspected" => Wait("sửa, hoặc kết luận không sửa được", "Chờ kho sửa máy", role == "warehouse_staff"),
            "repairing" => Wait("ghi sửa xong", "Kho đang sửa máy", role == "warehouse_staff"),
            "replace" when r.Approved && !r.OutOfStock => Wait("xuất máy thay cùng phiên bản", "Chờ kho xuất máy thay", role == "warehouse_staff"),
            "replace" when r.Approved => Wait("hoàn tiền, vì kho đã hết máy để đổi", "Kho hết máy cùng phiên bản, chờ chủ cửa hàng hoàn tiền", role == "owner"),
            "replace" => Wait("duyệt đổi máy, hoàn tiền hoặc từ chối", "Chờ chủ cửa hàng duyệt đổi máy hoặc hoàn tiền", role == "owner"),
            "refund" => owed switch
            {
                { NeedsConfirm: true } => Wait("xác nhận không cần hoàn ở trang Hoàn tiền", "Chờ chủ cửa hàng xác nhận ở trang Hoàn tiền", role == "owner"),
                { Remaining: > 0 } o => Wait($"hoàn {Kit.N(o.Remaining)} ₫ ở trang Hoàn tiền", $"Chờ chủ cửa hàng hoàn {Kit.N(o.Remaining)} ₫ cho khách", role == "owner"),
                _ => Wait("hoàn tiền ở trang Hoàn tiền", "Chờ chủ cửa hàng hoàn tiền cho khách", role == "owner")
            },
            "repaired" => Wait("trả máy đã sửa cho khách", "Chờ nhân viên đơn trả máy cho khách", role == "order_staff"),
            "replaced" => Wait("trao máy thay cho khách", "Chờ nhân viên đơn trao máy thay", role == "order_staff"),
            "refunded" => Wait("đóng hồ sơ", "Chờ nhân viên đơn đóng hồ sơ", role == "order_staff"),
            "rejected" when r.DeviceHeld => Wait("trả lại máy cho khách", "Chờ nhân viên đơn trả lại máy", role == "order_staff"),
            _ => null
        };
    }

    // ------------------------------------------------------------------ photos
    private void FillPhotos(CareCase r)
    {
        foreach (Control c in pPhotos.Controls.Cast<Control>().ToArray()) c.Dispose();
        pPhotos.Controls.Clear();
        var items = r.Evidence.OrderBy(x => !CareCase.Flag(x, "byCustomer")).ThenBy(x => Kit.When(x, "at")).ToList();
        var fromCustomer = items.Count(x => CareCase.Flag(x, "byCustomer"));
        photosHead = items.Count == 0 ? "" : fromCustomer == items.Count ? $"Ảnh khách gửi ({Kit.N(items.Count)})" : fromCustomer == 0 ? $"Ảnh kho chụp ({Kit.N(items.Count)})"
            : $"Ảnh bằng chứng ({Kit.N(fromCustomer)} của khách, {Kit.N(items.Count - fromCustomer)} của kho)";
        for (var i = 0; i < items.Count; i++)
        {
            var who = CareCase.Flag(items[i], "byCustomer") ? "Ảnh khách gửi" : "Ảnh kho chụp";
            var thumb = new PhotoThumb(Ui.Text(items[i], "id"), $"{who} {i + 1}, {Stamp(Kit.When(items[i], "at"))}") { Size = new Size(this.S(60), this.S(60)), Margin = new Padding(0, 0, this.S(8), this.S(4)) };
            thumb.Opened += OpenPhoto;
            if (photos.TryGetValue(thumb.Id, out var known)) thumb.Show(known.Image, known.Missing, PhotoProblem(known.Missing).Short);
            pPhotos.Controls.Add(thumb);
        }
        PhotosTitle();
        _ = LoadPhotosAsync(r);
    }
    private static (string Short, string Count) PhotoProblem(string missing) => missing switch
    {
        "" => ("", ""),
        "Ảnh không còn trong thư viện" => ("Không còn ảnh", "không còn trong thư viện"),
        "Không có quyền xem ảnh" => ("Không có quyền", "không có quyền xem"),
        _ => ("Chưa đọc được", "chưa đọc được, mở lại hồ sơ để thử lại")
    };
    private void PhotosTitle()
    {
        var thumbs = pPhotos.Controls.OfType<PhotoThumb>().ToList();
        var problems = thumbs.Where(t => t.Image is null && t.State != PhotoThumb.Loading).GroupBy(t => PhotoProblem(t.State).Count).Select(g => $"{Kit.N(g.Count())} ảnh {g.Key}");
        var text = string.Join(" · ", new[] { photosHead, thumbs.Any(t => t.Image is not null) ? "bấm để xem lớn" : "" }.Concat(problems).Where(x => x.Length > 0));
        if (pPhotosTitle.Text == text) return;
        pPhotosTitle.Text = text;
        preview.Refit();
    }
    private async Task LoadPhotosAsync(CareCase r)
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
        using var viewer = new PhotoViewer(readable.Select(t => (t.Image!, t.AccessibleName ?? "")).ToList(), start, (shown is { } r ? r.OrderNo + " · " : "") + "Ảnh Care", size);
        viewer.ShowDialog(owner);
        if (!thumb.IsDisposed) thumb.Focus();
    }

    // ------------------------------------------------------------------ decision
    // Which step this role can take on this case, if any. The server enforces the same rules.
    private string ModeOf(CareCase r) => (role, r.State) switch
    {
        ("order_staff", "requested") => "receive",
        ("warehouse_staff", "received") => "inspect",
        ("warehouse_staff", "inspected") => "repair",
        ("warehouse_staff", "repairing") => "repaired",
        ("warehouse_staff", "replace") when r.Approved && !r.OutOfStock => "swap",
        ("owner", "replace") when !r.Approved || r.OutOfStock => "decide",
        ("order_staff", "repaired" or "replaced" or "refunded") => "close",
        ("order_staff", "rejected") when r.DeviceHeld => "close",
        _ => ""
    };
    private void StartReject()
    {
        if (shown is not { } r || deciding) return;
        mode = "reject";
        ResetDecision(r, keepMode: true);
        Evaluate();
        if (pNote.CanFocus) pNote.Focus();
    }
    private void ResetDecision(CareCase r, bool keepMode = false)
    {
        if (!keepMode) mode = ModeOf(r);
        pNote.Clear();
        damageChoice.Clear();
        repairChoice.Clear();
        fixedChoice.Clear();
        decideChoice.Clear();
        // The server refunds only when nothing of the same version is left to swap in; a swap needs one, and an approved
        // swap needs no second approval.
        foreach (Control c in decideChoice.Controls)
            if (c is SegmentTabs.Segment s) s.Enabled = s.Key switch { "approve_replace" => !r.OutOfStock && !r.Approved, "refund" => r.OutOfStock, _ => true };
        decideChoice.Show("approve_replace", !r.Approved);
        if (mode == "inspect") damageChoice.Select("hardware", false);
        if (mode == "decide") decideChoice.Select(r.OutOfStock ? "refund" : "approve_replace", false);
        caption.Text = mode switch { "inspect" => "Kết quả kiểm định", "repair" or "repaired" => "Bước kỹ thuật", "decide" => "Phương án cho khách", "swap" => "", "close" => "", "reject" => "Từ chối hồ sơ", _ => "" };
        pNote.PlaceholderText = mode switch
        {
            "receive" => "Ghi chú tiếp nhận, khách nhận được (bắt buộc)",
            "inspect" => "Kết quả kiểm định, khách nhận được (bắt buộc)",
            "repair" or "repaired" => "Kết quả kỹ thuật, khách nhận được (bắt buộc)",
            "decide" => NotePrompt(),
            "reject" => "Lý do từ chối, khách nhận được (bắt buộc)",
            "swap" => "Ghi chú xuất máy, khách nhận được (bắt buộc)",
            "close" => "Ghi chú trao trả, khách nhận được (bắt buộc)",
            _ => ""
        };
        FillUnits(r);
        foreach (Control c in picks.Controls.Cast<Control>().ToArray()) c.Dispose();
        picks.Controls.Clear();
        // A quick note that names an outcome also picks it, so the note and the choice cannot disagree.
        (string Label, string Text, string Choice)[] quick = mode switch
        {
            "receive" => [("Đã nhận máy", "Đã nhận máy tại quầy, máy còn nguyên tem Care. BotZone sẽ báo kết quả kiểm định.", ""), ("Kèm phụ kiện", "Đã nhận máy kèm sạc và hộp. BotZone sẽ báo kết quả kiểm định.", "")],
            "inspect" => [("Lỗi phần cứng", "Xác nhận lỗi phần cứng, thuộc phạm vi BotZone Care.", "hardware"), ("Rơi vỡ", "Máy hư do rơi vỡ, va đập; BotZone Care không bảo vệ trường hợp này.", "accidental"), ("Vào nước", "Máy có dấu hiệu vào nước; BotZone Care không bảo vệ trường hợp này.", "liquid")],
            "repair" => [("Bắt đầu sửa", "Đã có linh kiện, bắt đầu sửa máy.", "repair"), ("Không sửa được", "Không có linh kiện thay thế, máy không sửa được.", "unrepairable")],
            "repaired" => [("Sửa xong", "Đã sửa xong, máy hoạt động bình thường.", "repaired"), ("Không sửa được", "Đã thử sửa nhưng máy không sửa được.", "unrepairable")],
            "decide" => [("Đổi máy mới", "Đồng ý đổi máy mới cùng phiên bản, hạn Care giữ nguyên.", "approve_replace"), ("Hoàn tiền", "Hết máy cùng phiên bản, hoàn tiền máy cho khách.", "refund"), ("Ngoài phạm vi", "Lỗi không thuộc phạm vi BotZone Care.", "reject")],
            "reject" => [("Ngoài phạm vi", "Lỗi không thuộc phạm vi BotZone Care, cửa hàng trả lại máy cho anh/chị.", "")],
            "swap" => [("Đã xuất máy", "Đã xuất máy mới cùng phiên bản, mời anh/chị nhận máy tại cửa hàng.", "")],
            "close" => r.State switch
            {
                "refunded" => [("Đã hoàn xong", "Đã hoàn tiền cho khách, máy lỗi được giữ lại cửa hàng. Hồ sơ Care đóng.", "")],
                "replaced" => [("Khách đã nhận", "Khách đã nhận máy thay tại cửa hàng.", ""), ("Đã gửi máy", "Đã gửi máy thay cho khách qua đơn vị vận chuyển.", "")],
                "repaired" => [("Khách đã nhận", "Khách đã nhận lại máy đã sửa tại cửa hàng.", ""), ("Đã gửi máy", "Đã gửi máy đã sửa cho khách qua đơn vị vận chuyển.", "")],
                _ => [("Khách đã nhận", "Khách đã nhận lại máy tại cửa hàng.", ""), ("Đã gửi máy", "Đã gửi trả máy cho khách qua đơn vị vận chuyển.", "")]
            },
            _ => []
        };
        var tabs = mode switch { "inspect" => damageChoice, "repair" => repairChoice, "repaired" => fixedChoice, "decide" => decideChoice, _ => null };
        foreach (var (label, text, choice) in quick)
        {
            // Only outcomes the server would take now: no refund while a same-version unit is left, no second approval.
            if (tabs is not null && choice.Length > 0 && !tabs.Controls.OfType<SegmentTabs.Segment>().Any(x => x.Key == choice && x.Enabled && x.Shown)) continue;
            var pick = Kit.Plain(label, "Ghi chú nhanh: " + text, (_, _) => { if (tabs is not null && choice.Length > 0) tabs.Select(choice); pNote.Text = text; pNote.Focus(); pNote.SelectionStart = pNote.TextLength; });
            pick.Name = "carePick";
            pick.Font = Kit.Small;
            pick.Margin = new Padding(0, 0, this.S(6), this.S(4));
            pick.Size = new Size(Kit.Fit(pick).Width, this.S(32));
            picks.Controls.Add(pick);
        }
        failedId = failure = "";
        pinnedFor = "";
    }
    // The units the warehouse may hand over. The owner's pick, if any, comes first; otherwise the oldest.
    private void FillUnits(CareCase r)
    {
        var approved = Ui.Text(r.Last("replace_approved"), r.Serialized ? "unitId" : "lotId");
        var rows = r.Candidates.Select(x =>
        {
            var received = Kit.When(x, "received_at");
            var lot = "Nhập " + (received is null ? "—" : received.Value.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy"));
            return r.Serialized
                ? new KitRow(Ui.Text(x, "id"), x, new KitCell(Ui.Text(x, "serial"), Ui.Text(x, "id") == approved ? "chủ cửa hàng đã chọn" : ""), new KitCell(lot, "", Color: Ui.Muted))
                : new KitRow(Ui.Text(x, "id"), x, new KitCell(lot, "", Color: Ui.Ink), new KitCell($"còn {Kit.N(Kit.Int(x, "qty"))}", "", Color: Ui.Muted));
        }).ToList();
        var chosen = rows.FindIndex(x => x.Key == approved);
        if (chosen > 0) { var pick = rows[chosen]; rows.RemoveAt(chosen); rows.Insert(0, pick); }
        pUnits.Fill(rows, rows.FirstOrDefault()?.Key);
        // A pick that has left is said in the footer, which stays in view.
        unitsCaption.Text = r.Serialized ? $"Máy thay thế · {Kit.N(rows.Count)} máy mới, " + (chosen >= 0 ? "máy chủ chọn ở trên cùng" : "lô cũ nhất ở trên") : "Lô xuất sản phẩm thay";
    }
    // The server lists up to 30 units, oldest first. Below that the list is every unit left, so a pick missing from it was
    // sold or handed over since the owner chose it.
    private const int UnitsListed = 30;
    private static string Picked(CareCase r) => Ui.Text(r.Last("replace_approved"), r.Serialized ? "unitId" : "lotId");
    private static bool PickGone(CareCase r) => Picked(r) is { Length: > 0 } pick && r.Candidates.Count < UnitsListed && !r.Candidates.Any(x => Ui.Text(x, "id") == pick);
    // What pressing will do, from the same facts the server uses; or why it cannot be pressed yet.
    private (bool Can, string Text, Tone Tone) Readiness(CareCase r)
    {
        switch (mode)
        {
            case "receive":
                return (true, "Máy vào khu bảo hành của cửa hàng, kho kiểm định tiếp. Khách nhận ghi chú này.", Tone.Info);
            case "inspect":
                return damageChoice.Selected == "hardware"
                    ? (true, "Đủ điều kiện Care: hồ sơ sang bước sửa. Khách nhận ghi chú này.", Tone.Info)
                    : (true, $"Care không bảo vệ {DamageLabel(damageChoice.Selected)}: hồ sơ bị từ chối, nhân viên đơn trả lại máy. Khách nhận ghi chú này.", Tone.Warn);
            case "repair":
                if (repairChoice.Selected.Length == 0) return (false, "Chọn bắt đầu sửa, hoặc kết luận không sửa được.", Tone.Warn);
                return repairChoice.Selected == "repair" ? (true, "Bắt đầu sửa thì gói Care tính là đã dùng. Khách nhận ghi chú này.", Tone.Info) : (true, Unrepairable(r), Tone.Info);
            case "repaired":
                if (fixedChoice.Selected.Length == 0) return (false, "Chọn sửa xong, hoặc không sửa được.", Tone.Warn);
                return fixedChoice.Selected == "repaired" ? (true, "Máy chờ nhân viên đơn trả cho khách. Khách nhận ghi chú này.", Tone.Info) : (true, Unrepairable(r), Tone.Info);
            case "decide":
                return decideChoice.Selected switch
                {
                    "approve_replace" => (true, $"Kho xuất một máy mới cùng phiên bản (còn {Kit.N(r.Available)} máy) thay cho máy lỗi, hạn Care giữ nguyên. Khách nhận tin khi kho xuất máy.", Tone.Info),
                    "refund" => (true, "Lập chứng từ giảm bằng giá máy khách đã trả. Hoàn tiền ở trang Hoàn tiền, khách nhận tin khi đó. Máy lỗi ở lại cửa hàng.", Tone.Info),
                    "reject" => (true, "Hồ sơ bị từ chối, nhân viên đơn trả lại máy chưa sửa cho khách. Khách nhận ghi chú này.", Tone.Warn),
                    _ => (false, r.OutOfStock ? "Hết máy cùng phiên bản: chọn hoàn tiền hoặc từ chối." : $"Còn {Kit.N(r.Available)} máy cùng phiên bản: chọn đổi máy hoặc từ chối. Hoàn tiền chỉ khi hết máy.", Tone.Warn)
                };
            case "reject":
                return (true, "Hồ sơ bị từ chối, nhân viên đơn trả lại máy chưa sửa cho khách. Khách nhận ghi chú này.", Tone.Warn);
            case "swap":
                if (pUnits.SelectedSource is not JsonElement unit) return (false, r.Candidates.Count == 0 ? "Kho không còn máy mới cùng phiên bản để xuất. Báo chủ cửa hàng hoàn tiền thay đổi máy." : "Chọn máy thay thế.", Tone.Warn);
                {
                    // Say so when the unit going out is not the one the owner chose, and why when that one has left.
                    var other = Picked(r) is { Length: > 0 } pick && Ui.Text(unit, "id") != pick;
                    var chose = Ui.Text(r.Last("replace_approved"), "serial");
                    var head = !other ? "" : r.Serialized
                        ? (PickGone(r) ? $"Máy chủ đã chọn ({chose}) không còn trong kho. " : $"Khác máy chủ đã chọn ({chose}). ")
                        : (PickGone(r) ? "Lô chủ đã chọn đã hết hàng. " : "Khác lô chủ đã chọn. ");
                    return r.Serialized
                        ? (true, head + $"Máy {Ui.Text(unit, "serial")} rời kho, giao cho khách. Máy cũ {r.Serial} vào khu cách ly, ghi lỗi." + (other ? "" : " Hạn Care giữ nguyên."), other ? Tone.Warn : Tone.Info)
                        : (true, head + "Một sản phẩm mới từ lô này rời kho, sản phẩm cũ vào khu cách ly." + (other ? "" : " Hạn Care giữ nguyên."), other ? Tone.Warn : Tone.Info);
                }
            case "close":
                return r.State switch
                {
                    "repaired" => (true, $"Khách nhận lại máy {(r.Serial.Length > 0 ? r.Serial + " " : "")}đã sửa. Hồ sơ đóng.", Tone.Info),
                    "replaced" => (true, $"Khách nhận máy thay {Ui.Text(r.Replacement, "newSerial")}; máy cũ ở lại cửa hàng. Hồ sơ đóng.".Replace("  ", " "), Tone.Info),
                    "refunded" => (true, "Khách đã được hoàn tiền, máy lỗi ở lại cửa hàng. Hồ sơ đóng.", Tone.Info),
                    _ => (true, "Khách nhận lại máy chưa sửa. Hồ sơ đóng.", Tone.Info)
                };
        }
        return (false, "", Tone.Neutral);
    }
    // The server tells the customer every step except the owner's swap approval and refund decision: those reach the
    // customer when the warehouse hands the new unit over, or when the refund is paid.
    private bool CustomerReads => !(mode == "decide" && decideChoice.Selected is "approve_replace" or "refund");
    private string NotePrompt() => CustomerReads ? "Lý do quyết định, khách nhận được (bắt buộc)" : "Lý do quyết định, lưu trong hồ sơ (bắt buộc)";
    private static string Unrepairable(CareCase r) => r.OutOfStock
        ? "Chủ cửa hàng quyết định tiếp. Đã hết máy cùng phiên bản nên chủ có thể hoàn tiền."
        : $"Chủ cửa hàng duyệt đổi máy (còn {Kit.N(r.Available)} máy cùng phiên bản) hoặc từ chối. Kho xuất máy thay sau khi chủ duyệt.";
    private (string Text, Tone Tone) Settled(CareCase r)
    {
        var owed = refundCases.GetValueOrDefault(r.Id);
        return r.State switch
        {
            "requested" => ("Khách chưa mang máy tới. Nhân viên đơn tiếp nhận khi nhận máy.", Tone.Info),
            "received" => ("Máy đã ở cửa hàng, chờ kho kiểm định.", Tone.Info),
            "inspected" => ("Đủ điều kiện Care. Kho sửa hoặc kết luận không sửa được.", Tone.Info),
            "repairing" => ("Kho đang sửa máy.", Tone.Info),
            "replace" when r.Approved && !r.OutOfStock => ($"Chủ cửa hàng đã duyệt đổi máy. Chờ kho xuất máy thay (còn {Kit.N(r.Available)} máy cùng phiên bản).", Tone.Info),
            "replace" when r.Approved => ("Chủ đã duyệt đổi máy nhưng kho đã hết máy cùng phiên bản. Chờ chủ cửa hàng hoàn tiền.", Tone.Warn),
            "replace" => (role == "warehouse_staff" ? "Chờ chủ cửa hàng duyệt đổi máy. Kho chỉ xuất máy thay sau khi chủ duyệt." : "Kho kết luận không sửa được. Chờ chủ cửa hàng duyệt đổi máy hoặc hoàn tiền.", Tone.Info),
            "refund" when role == "owner" => owed switch
            {
                { NeedsConfirm: true } => ("Khách chưa trả tiền cho máy này nên không có gì để hoàn. Xác nhận ở trang Hoàn tiền để hồ sơ sang bước trao trả.", Tone.Info),
                { Remaining: > 0 } o => ($"Còn {Kit.N(o.Remaining)} ₫ chưa hoàn cho khách. Bấm Hoàn tiền cho khách để mở đúng khoản này.", Tone.Info),
                _ => ("Đã lập chứng từ giảm. Hoàn tiền cho khách ở trang Hoàn tiền.", Tone.Info)
            },
            "refund" => (owed is { Remaining: > 0 } o2 ? $"Đã lập chứng từ giảm {r.CreditNoteNo}. Chủ cửa hàng hoàn {Kit.N(o2.Remaining)} ₫ cho khách ở trang Hoàn tiền." : $"Đã lập chứng từ giảm {r.CreditNoteNo}. Chủ cửa hàng hoàn tiền ở trang Hoàn tiền.".Replace("  ", " "), Tone.Info),
            "repaired" or "replaced" or "refunded" => ("Chờ nhân viên đơn trả máy cho khách và đóng hồ sơ.", Tone.Info),
            "rejected" when r.DeviceHeld => ("Hồ sơ bị từ chối. Chờ nhân viên đơn trả lại máy cho khách.", Tone.Info),
            "rejected" => ($"Khách báo máy {DamageLabel(r.DamageKind)}: Care không bảo vệ nên hồ sơ tự từ chối. Khách chưa gửi máy nên không có gì cần trả.", Tone.Neutral),
            "closed" => (r.Outcome switch { "repaired" => "Đã trả máy đã sửa cho khách. Hồ sơ đã đóng.", "replaced" => "Đã trao máy thay cho khách. Hồ sơ đã đóng.", "refunded" => "Đã hoàn tiền cho khách. Hồ sơ đã đóng.", "rejected" => "Đã trả lại máy cho khách. Hồ sơ đã đóng.", _ => "Hồ sơ đã đóng." }, Tone.Good),
            _ => ("Hồ sơ đã đổi bước. Bấm Làm mới.", Tone.Info)
        };
    }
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
            "receive" => "Tiếp nhận máy",
            "inspect" => "Ghi kết quả kiểm định",
            "repair" => repairChoice.Selected == "unrepairable" ? "Ghi không sửa được" : "Bắt đầu sửa",
            "repaired" => fixedChoice.Selected == "unrepairable" ? "Ghi không sửa được" : "Ghi sửa xong",
            "decide" => decideChoice.Selected switch { "refund" => "Lập chứng từ hoàn tiền", "reject" => "Từ chối hồ sơ", _ => "Duyệt đổi máy" },
            "reject" => "Xác nhận từ chối",
            "swap" => "Xuất máy thay",
            "close" => r.State switch { "repaired" => "Trả máy, đóng hồ sơ", "replaced" => "Trao máy thay, đóng hồ sơ", "refunded" => "Đóng hồ sơ", _ => "Trả lại máy, đóng hồ sơ" },
            _ => "Ghi nhận"
        };
        act.AccessibleDescription = text;
        if (mode == "decide") pNote.PlaceholderText = NotePrompt();
        preview.Footer.Show(act, acting);
        act.Enabled = can && !deciding;
        preview.Footer.Show(cancel, mode == "reject");
        cancel.Enabled = !deciding;
        // The owner may refuse a case the warehouse has not concluded on; the other steps are the warehouse's.
        preview.Footer.Show(rejectStart, role == "owner" && mode == "" && r.State is "received" or "inspected");
        rejectStart.Enabled = !deciding;
        decision.Visible = acting;
        damageChoice.Visible = mode == "inspect";
        repairChoice.Visible = mode == "repair";
        fixedChoice.Visible = mode == "repaired";
        decideChoice.Visible = mode == "decide";
        pUnits.Visible = mode == "swap" && pUnits.Rows.Count > 0;
        noteFrame.Visible = acting;
        foreach (Control c in decision.Controls) if (c is not Label) c.Enabled = !deciding;
        var staffRole = role is "owner" or "order_staff";
        var refund = refundCases.GetValueOrDefault(r.Id);
        // Straight to this claim's refund: to pay it (owner) or to see what went back to the customer.
        refunds.Text = refunds.AccessibleName = role == "owner" && r.State == "refund" ? refund is { NeedsConfirm: true } ? "Xác nhận ở Hoàn tiền" : "Hoàn tiền cho khách" : "Xem ở Hoàn tiền";
        // The owner's next step is the refund itself, so it is the main button then.
        if (refunds is BzButton main) main.Primary = role == "owner" && r.State == "refund";
        preview.Footer.Show(refunds, staffRole && refund is not null && !acting);
        preview.Footer.Show(showOrder, staffRole && r.OrderId.Length > 0 && !(acting && mode == "decide" && refund is not null));
        PinDecision();
        preview.Refit();
    }
    private void OpenDetail()
    {
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); }
        var tabs = new[] { damageChoice, repairChoice, fixedChoice, decideChoice }.FirstOrDefault(t => t.Visible && t.Controls.Count > 0);
        if (tabs is not null) tabs.Controls[0].Focus();
        else if (mode == "swap" && pUnits.Visible) pUnits.Focus();
        else if (decision.Visible && pNote.CanFocus) pNote.Focus();
        else if (refunds.Visible && refunds.CanFocus) refunds.Focus();
        else if (showOrder.Visible && showOrder.CanFocus) showOrder.Focus();
        // Over the shelf on a narrow page, with the choice scrolling with the case, the case reads from its top first.
        if (stacked && !preview.Footer.EditorPinned) preview.Facts.ToTop();
    }
    /// <summary>Selects one case, wherever it is, e.g. when opened from the overview, the warehouse home or a refund.</summary>
    internal async Task FocusAsync(string id)
    {
        if (all.All(x => x.Id != id)) await RefreshAsync();
        if (IsDisposed || all.FirstOrDefault(x => x.Id == id) is not { } r) return;
        state = r.Queue;
        view = r.Queue == "done" ? "done" : "open";
        placed = true;
        if (search.Box.Text.Length > 0) search.Box.Clear();
        scope.Select(view, false);
        Summarise();
        Bind(id);
        shelf.SelectKey(id, false);
        ShowRecord(r);
        if (stacked) detailOpen = true;
        Rearrange();
        shelf.Focus();
        // Arriving from another page, focus may first land inside the facts and scroll them; the case starts at its top.
        preview.Facts.ToTop();
    }

    // ------------------------------------------------------------------ commands
    private async Task ActAsync()
    {
        if (deciding || shown is not { } r || mode.Length == 0) return;
        sent = "";
        sentWarning = false;
        failedId = failure = "";
        var note = pNote.Text.Trim();
        void Refuse(string message, Control focus)
        {
            failedId = r.Id; failure = message; failureTone = Tone.Bad; Evaluate(); focus.Focus();
            // On a short panel the choices scroll with the case: bring the field that needs filling into view.
            if (!preview.Footer.EditorPinned) preview.Facts.Reveal(focus == pNote ? noteFrame : focus);
        }
        if (!Readiness(r).Can) { Evaluate(); return; }
        if (note.Length < 5) { Refuse("Nhập ghi chú từ 5 ký tự" + (picks.Visible ? ", hoặc chọn một ghi chú có sẵn." : ".") + (CustomerReads ? " Khách nhận ghi chú này." : ""), pNote); return; }
        var action = mode switch
        {
            "receive" => "receive",
            "inspect" => "inspect",
            "repair" => repairChoice.Selected,
            "repaired" => fixedChoice.Selected,
            "decide" => decideChoice.Selected,
            "reject" => "reject",
            "swap" => "replace",
            _ => "close"
        };
        var input = new Dictionary<string, object?> { ["claimId"] = r.Id, ["action"] = action, ["note"] = note };
        if (action == "inspect") input["damageKind"] = damageChoice.Selected;
        if (action == "replace" && pUnits.SelectedSource is JsonElement unit) input[r.Serialized ? "replacementUnitId" : "replacementLotId"] = Ui.Text(unit, "id");
        const string command = "process_warranty";
        var number = r.OrderNo;
        // The next device on the same level, for when this one leaves it.
        var from = r.Queue;
        var level = shelf.Levels.FirstOrDefault(l => l.Key == from)?.Tiles.Select(t => t.Key).ToList() ?? [];
        var index = level.IndexOf(r.Id);
        var next = index >= 0 && index + 1 < level.Count ? level[index + 1] : index > 0 ? level[index - 1] : null;
        var done = false;
        deciding = true;
        Evaluate();
        using (Ui.Busy(act, "Đang ghi…"))
        {
            try
            {
                var result = await Api.CommandAsync(command, input, Api.PendingCommands.For(command, input));
                Api.PendingCommands.Succeeded(command, input);
                sent = action switch
                {
                    "receive" => $"{number}: đã tiếp nhận máy. Hồ sơ chờ kho kiểm định.",
                    "inspect" => damageChoice.Selected == "hardware" ? $"{number}: đủ điều kiện Care, hồ sơ sang bước sửa." : $"{number}: đã từ chối vì {DamageLabel(damageChoice.Selected)}. Nhân viên đơn trả lại máy.",
                    "repair" => $"{number}: đã bắt đầu sửa.",
                    "repaired" => $"{number}: đã sửa xong. Chờ nhân viên đơn trả máy cho khách.",
                    "unrepairable" => $"{number}: đã ghi không sửa được. Chờ chủ cửa hàng quyết định.",
                    "approve_replace" => $"{number}: đã duyệt đổi máy. Kho xuất máy thay.",
                    "refund" => $"{number}: đã lập chứng từ giảm {Ui.Text(result, "creditNoteNo")} · {Kit.N(PaymentAttempt.Money(result, "totalVnd"))} ₫. Hoàn tiền cho khách ở trang Hoàn tiền.",
                    "reject" => $"{number}: đã từ chối hồ sơ. Nhân viên đơn trả lại máy cho khách.",
                    "replace" => $"{number}: đã xuất máy thay. Chờ nhân viên đơn trao máy cho khách.",
                    _ => $"{number}: đã đóng hồ sơ."
                };
                done = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                var unknown = ex is HttpRequestException or OperationCanceledException;
                if (ex is ApiException { Code: "STATE_CONFLICT" })
                {
                    // Someone else moved the case on, or the swap is not approved yet. Show the case as it is now.
                    deciding = false;
                    await RefreshAsync();
                    if (IsDisposed) return;
                    var now = all.FirstOrDefault(x => x.Id == r.Id);
                    var elsewhere = now is not null && (now.State != r.State || now.Approved != r.Approved);
                    sent = elsewhere ? $"{number}: hồ sơ vừa chuyển sang «{Step(now!).Text}» ở phiên khác nên chưa ghi gì thêm. Đang hiện hồ sơ hiện tại." : $"{number}: {Ui.Error(ex)} Danh sách vừa được làm mới.";
                    sentWarning = true;
                    if (now is null) { Status.ForeColor = Ui.Warning; Status.Text = sent; return; }
                    await FocusAsync(r.Id);
                    // Say it beside the action that was pressed too, until the next note is typed.
                    if (IsDisposed || shown?.Id != r.Id) return;
                    failedId = r.Id;
                    failure = elsewhere ? $"Hồ sơ vừa chuyển sang «{Step(now).Text}» ở phiên khác nên chưa ghi gì thêm. Đây là bước hiện tại của hồ sơ." : Ui.Error(ex);
                    failureTone = Tone.Warn;
                    Evaluate();
                    return;
                }
                failedId = r.Id;
                failureTone = unknown ? Tone.Warn : Tone.Bad;
                failure = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Bấm Làm mới để xem hồ sơ đã sang bước mới chưa. Bấm lại với cùng nội dung vẫn an toàn: máy chủ nhận ra yêu cầu cũ."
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
        // Stay on the case while it is still in this queue (e.g. repair started); otherwise move on to the next one.
        // Stay on the device while it is still on this level (e.g. repair started); otherwise move on to the next one there,
        // or follow the device to its new holder when its level is now empty.
        var moved = all.FirstOrDefault(x => x.Id == stay);
        var target = moved is not null && moved.Queue == from ? stay : next is not null && shelf.Tiles.Any(t => t.Key == next) ? next : moved is not null && shelf.Tiles.Any(t => t.Key == stay) ? stay : null;
        if (target is not null && shelf.SelectKey(target, false) && shelf.Current?.Source is CareCase following) { state = following.Queue; ShowRecord(following); }
        shelf.Focus();
    }
    // What was just sent belongs to that moment: after a visit to another page (e.g. the refund itself) it would be stale.
    protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); if (Parent is null) { sent = ""; sentWarning = false; } }
    /// <summary>On a narrow page the search gives way, so the page title keeps its words.</summary>
    protected override void OnSizeChanged(EventArgs e)
    {
        if (searchHost is not null)
        {
            var narrow = this.Logical(Width) < 900;
            searchHost.GiveWay(narrow ? .2f : .24f, narrow ? 150 : 160);
        }
        base.OnSizeChanged(e);
    }
    internal override bool CanLeave() => !deciding;
    internal override bool HasPendingWrite => deciding;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == Keys.Escape && mode == "reject" && shown is { } r) { mode = ModeOf(r); ResetDecision(r); Evaluate(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed)
    {
        if (managed) disposing = true;
        base.Dispose(managed);
        if (!managed) return;
        foreach (var (image, _) in photos.Values) image?.Dispose();
        photos.Clear();
    }
}
