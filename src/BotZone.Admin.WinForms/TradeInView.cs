using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

// Trade-in: the warehouse receives the device (at the counter, or the parcel the customer sent) and inspects each one,
// with photos of how it arrived when it came by parcel; the order staff or the owner quote a price per device, and the
// owner approves any offer above the trade-in price cap; the customer accepts or refuses each device on the web; then
// the accepted ones become store credit, once each, and the refused ones go back. Every role sees the whole request and
// acts only on its own step, which the server would take now.
internal sealed class TradeInView : WorkspacePage
{
    // Title names the step in sentences; Tab and Short are the step bar's label, Short where the full one does not fit.
    private static readonly (string Key, string Title, string Tab, string Short)[] Queues =
        [("intake", "Chờ nhận máy", "Nhận máy", "Nhận"), ("inspect", "Chờ kiểm định", "Kiểm định", "Kiểm"), ("quote", "Báo giá", "Báo giá", "Giá"),
         ("customer", "Chờ khách chọn", "Khách chọn", "Khách"), ("settle", "Chờ hoàn tất", "Hoàn tất", "Hoàn tất"), ("done", "Đã xong", "Đã xong", "Xong")];
    private readonly Actor actor;
    private readonly string role;
    private readonly Func<string, string, Task> openRecord;
    // The steps a request goes through, each with its count; the reader's own work carries a dot.
    private readonly SegmentTabs steps = new() { Name = "tradeQueues", AccessibleName = "Bước của hồ sơ thu cũ" };
    private readonly SearchField search = new("tradeSearch", "Tìm khách, máy, số máy");
    private readonly FixedHost searchHost;
    // The requests at this step, side by side above the desk.
    private readonly CaseStrip strip = new("tradeCases", "Hồ sơ thu cũ");
    // The desk: the request chosen in the strip, one sheet per device, each with what the customer declared beside what
    // the warehouse found and, for those who price, the offer against the price cap.
    private readonly Card deskCard = new() { Name = "tradeDeskCard" };
    private readonly ScrollArea desk = new() { Name = "tradeDesk" };
    private readonly List<DeviceSheet> sheets = [];
    private readonly EmptyPanel empty = new("tradeEmpty");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag pState = new("tradeState");
    private readonly Button openCase;
    // Beside the desk: the figures of the whole request, the photos of the device chosen, the steps so far, and the step
    // this role takes, with its button.
    private readonly SidePanel preview = new("tradePreview");
    private readonly Label pPanelTitle = Kit.Text("", Kit.Strong);
    private readonly CountFigures pFigures = new() { Name = "tradeFigures" };
    private readonly Label pPhotosTitle = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly FlowLayoutPanel pPhotos = new() { Name = "tradePhotos", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly Label pHistoryTitle = Kit.Text("Diễn biến · mới nhất ở trên", Kit.Strong);
    private readonly CaseTimeline pHistory = new("tradeHistory");
    // The step this role owns, pinned beside its button: a note, or what happened to the parcel.
    private readonly Panel decision = new() { Name = "tradeDecision", BackColor = Ui.Surface };
    private readonly Label caption = Kit.Text("", Kit.SmallStrong, Ui.Muted);
    private readonly SegmentTabs parcelChoice = new() { Name = "tradeParcel", BackColor = Ui.Surface, AccessibleName = "Kiện gửi trả" };
    private readonly FlowLayoutPanel picks = new() { Name = "tradePicks", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly TextBox pNote = new() { Name = "tradeNote", AccessibleName = "Ghi chú, bắt buộc", Multiline = true, AcceptsReturn = false, MaxLength = 2000, Font = Kit.Body };
    private readonly Control noteFrame;
    private readonly Button act, requote, incident, cancel, showCustomer;
    private List<TradeCase> all = [];
    private Dictionary<string, string> customers = [], staff = [];
    private readonly Dictionary<string, (Image? Image, string Missing)> photos = [];
    private readonly HashSet<string> loadingPhotos = [];
    // Photos already sent to the server for an inspection not recorded yet, kept per device until it is.
    private readonly Dictionary<string, List<EvidenceUpload>> drafts = [];
    private TradeCase? shown;
    private string state = "", sent = "", mode = "", failedId = "", failure = "", photosHead = "", itemId = "";
    private Tone failureTone = Tone.Bad;
    private bool sentWarning, truncated, deciding, detailOpen, stacked, disposing, outdated;
    private string pinnedFor = "";
    // How much of the decision gives way on a short panel: 1 drops its caption, 2 also the quick notes.
    private int terse;
    // The note put in for the reader when a step has one natural wording; replaced only while nobody has edited it.
    private string suggested = "";
    internal Form? ActiveForm { get; private set; }

    /// <summary>The step whose requests fill the strip; it stays while a search spans every step.</summary>
    internal string ActiveQueue => state;
    internal TradeCase? Shown => shown;
    internal string Mode => mode;
    internal string ShownItem => itemId;
    internal IReadOnlyList<TradeCase> Cases => all;
    internal bool DetailOpen => detailOpen;
    /// <summary>The devices on the desk, in the order of the request.</summary>
    internal IReadOnlyList<DeviceSheet> Sheets => sheets;
    private bool Searching => search.Box.Text.Trim().Length > 0;

    internal TradeInView(ApiClient api, Actor actor, Func<string, string, Task> openRecord) : base(api, "Thu cũ & số dư")
    {
        this.actor = actor;
        role = actor.Role;
        this.openRecord = openRecord;
        Subtitle = role switch
        {
            "warehouse_staff" => "Nhận máy, kiểm định từng máy và chụp ảnh tình trạng kiện gửi từ xa. Trả lại máy khách từ chối.",
            "order_staff" => "Báo giá từng máy sau kiểm định, cấp số dư khi khách đồng ý và theo dõi kiện gửi trả.",
            _ => "Duyệt báo giá vượt giá trần, báo giá, cấp số dư mua hàng và xử lý ngoại lệ vận đơn."
        };
        searchHost = AddAction(new FixedHost(search, 300, 38, share: .24f) { Name = "tradeSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, title, tab, _) in Queues) steps.Add(key, tab).Spoken = title;
        steps.Changed += Select;
        strip.Picked += () => { if (strip.Current?.Source is TradeCase r) ShowRecord(r); };
        strip.Opened += OpenDetail;
        search.Box.TextChanged += (_, _) => Searched();
        search.Submitted += () => { if (strip.Chips.Count > 0) strip.Focus(); };
        // The hint names everything a search reads while it fits whole; a narrower box keeps the one word that matters.
        search.Box.SizeChanged += (_, _) =>
        {
            const string whole = "Tìm khách, máy, số máy";
            search.Box.PlaceholderText = TextRenderer.MeasureText(whole, search.Box.Font).Width <= search.Box.ClientSize.Width - this.S(4) ? whole : "Tìm hồ sơ";
        };

        foreach (var label in new[] { pName, pPanelTitle, pPhotosTitle }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        pFigures.BackColor = pState.BackColor = Ui.Surface;
        // On a narrow page the case and its step open over the desk; this says which step waits there.
        openCase = Ui.Button("Việc tiếp theo ›", (_, _) => OpenDetail());
        openCase.Name = "tradeOpenCase";
        desk.Body.Controls.AddRange([pName, pState, pIdentity, openCase]);
        deskCard.Controls.AddRange([desk, empty]);
        deskCard.Layout += (_, _) => ArrangeDesk();
        desk.Resize += (_, _) => ArrangeDesk();

        noteFrame = Ui.FrameInput(pNote); noteFrame.Dock = DockStyle.None;
        foreach (var (key, text) in new[] { ("in_transit", "Đã gửi kiện"), ("delivered", "Khách đã nhận"), ("exception", "Sự cố") }) parcelChoice.Add(key, text);
        parcelChoice.Clear();
        parcelChoice.Changed += _ => { FillPicks(); Evaluate(); };
        pNote.TextChanged += (_, _) => { if (failedId.Length > 0) { failedId = ""; Evaluate(); } };
        decision.Controls.AddRange([caption, parcelChoice, picks, noteFrame]);
        decision.Visible = false;
        preview.Footer.SetEditor(decision, ArrangeDecision);
        preview.Facts.Body.Controls.AddRange([pPanelTitle, pFigures, pPhotosTitle, pPhotos, pHistoryTitle, pHistory]);
        preview.Body = ArrangePreview;
        act = preview.Footer.Add(Ui.Button("Ghi nhận", async (_, _) => await ActAsync(), true));
        act.Name = "tradeAct";
        requote = preview.Footer.Add(Ui.Button("Báo giá lại", async (_, _) => await QuoteAsync()));
        requote.Name = "tradeRequote";
        requote.AccessibleDescription = "Lập phiên bản báo giá mới thay cho phiên bản đang chờ. Khách chọn lại từng máy.";
        incident = preview.Footer.Add(Ui.Button("Báo sự cố vận đơn", (_, _) => StartIncident()));
        incident.Name = "tradeIncident";
        cancel = preview.Footer.Add(Ui.Button("Thôi", (_, _) => { if (shown is { } r) { mode = ModeOf(r); ResetDecision(r); Evaluate(); } }));
        cancel.Name = "tradeCancel";
        showCustomer = preview.Footer.Add(Ui.Button("Mở hồ sơ khách", async (_, _) => { if (shown is { CustomerId.Length: > 0 } r) await openRecord("customers", r.CustomerId); }));
        showCustomer.Name = "openTradeCustomer";
        preview.ShowEmpty("Chưa chọn hồ sơ", "Chọn một hồ sơ trên dải để xem từng máy, kết quả kiểm định, báo giá và việc tiếp theo.");
        preview.SetBackText("← Bàn thu cũ");
        preview.BackRequested += () => { detailOpen = false; Rearrange(); strip.Focus(); };
        Controls.AddRange([steps, strip, deskCard, preview]);
    }

    // ------------------------------------------------------------------ roles and steps
    private bool Money => role is "owner" or "order_staff";
    private static bool InFlight(JsonElement parcel) => Ui.Text(parcel, "state") is "created" or "in_transit";
    /// <summary>Priced and approved quotes the customer has not answered yet are the customer's; this is the rest.</summary>
    internal static bool NeedsQuote(TradeCase r) => r.State is "inspected" or "contact_pending" && !r.AwaitsCredit && !r.AwaitsReturn
        || r.State == "quoted" && r.LatestExpired && !r.AwaitsCredit && !r.AwaitsReturn;
    internal static bool AwaitsOwner(TradeCase r) => r.State == "quoted" && r.Quoted && !r.LatestApproved && !r.LatestExpired;
    private bool Mine(TradeCase r) => r.Queue switch
    {
        "intake" => r.State == "exception" ? r.ParcelTrouble ? role is "order_staff" or "warehouse_staff" : role == "owner" : role == "warehouse_staff",
        "inspect" => role == "warehouse_staff",
        "quote" => AwaitsOwner(r) ? role == "owner" : Money,
        "settle" => ModeOf(r).Length > 0,
        _ => false
    };
    // Which step this role can take on this case, if any. The server enforces the same rules.
    private string ModeOf(TradeCase r)
    {
        var parcelOut = r.Outbound.ValueKind == JsonValueKind.Object && InFlight(r.Outbound);
        return role switch
        {
            "warehouse_staff" when r.State == "exception" => r.ParcelTrouble ? "resume" : "",
            "warehouse_staff" when r.State == "requested" => "receive",
            "warehouse_staff" when r.State == "received" && r.ToInspect.Any() => "inspect",
            "warehouse_staff" when r.AwaitsReturn && !r.Remote => "return",
            "warehouse_staff" when parcelOut => "ship",
            "order_staff" when r.State == "exception" => r.ParcelTrouble ? "resume" : "",
            "order_staff" when r.AwaitsCredit => "finalize",
            "order_staff" when NeedsQuote(r) => "quote",
            "order_staff" when parcelOut => "ship",
            "owner" when r.State == "exception" => r.ParcelTrouble ? "" : "resolve",
            "owner" when r.AwaitsCredit => "finalize",
            "owner" when AwaitsOwner(r) => "approve",
            "owner" when NeedsQuote(r) => "quote",
            _ => ""
        };
    }
    private string Customer(TradeCase r) => customers.GetValueOrDefault(r.CustomerId) ?? "";
    private string Who(TradeCase r) => Customer(r) is { Length: > 0 } name ? name : "Hồ sơ thu cũ " + Kit.ShortId(r.Id);
    /// <summary>The customer when this role may see who it is; the warehouse, which may not, goes by the device.</summary>
    private string CaseName(TradeCase r) => Customer(r) is { Length: > 0 } name ? name : r.Products;
    private string Person(string id, string roleName = "")
    {
        if (id.Length > 0 && id == actor.Id) return "Bạn";
        if (staff.GetValueOrDefault(id) is { Length: > 0 } name) return name;
        return roleName switch { "owner" => "Chủ cửa hàng", "order_staff" => "Nhân viên đơn", "warehouse_staff" => "Kho", "customer" => "Khách", _ => "" };
    }
    private static string Stamp(DateTimeOffset? at)
    {
        if (at is null) return "—";
        var local = at.Value.ToOffset(TimeSpan.FromHours(7));
        return local.Year == DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year ? local.ToString("HH:mm dd/MM") : local.ToString("dd/MM/yyyy");
    }
    private static string Vnd(long? amount) => amount is null ? "—" : Kit.N(amount.Value) + " ₫";
    /// <summary>How long the latest quote still holds, by the database clock.</summary>
    private static string Deadline(TradeCase r)
    {
        if (r.ExpiresAt is not { } end) return "";
        if (r.LatestExpired) return "đã hết hạn " + Stamp(end);
        var left = end - r.Now;
        return left.TotalHours < 1 ? $"còn {Math.Max(1, (int)left.TotalMinutes)} phút" : left.TotalDays < 1 ? $"còn {(int)left.TotalHours} giờ" : $"còn {(int)Math.Ceiling(left.TotalDays)} ngày · hạn {end.ToOffset(TimeSpan.FromHours(7)):dd/MM}";
    }
    private (string Text, string Sub, Tone Tone) Step(TradeCase r)
    {
        var mine = Mine(r);
        Tone Turn(Tone other) => mine ? Tone.Accent : other;
        var inspected = r.Items.Count(x => x.Inspected);
        return r.State switch
        {
            "requested" when r.Remote => Ui.Text(r.Inbound, "state") switch
            {
                "in_transit" => ("Kiện đang về", "vận đơn " + Ui.Text(r.Inbound, "trackingNo"), Turn(Tone.Neutral)),
                "delivered" => ("Kiện đã tới", role == "warehouse_staff" ? "xác nhận để kiểm định" : "chờ kho xác nhận", Turn(Tone.Neutral)),
                _ => ("Chờ khách gửi kiện", role == "warehouse_staff" ? "xác nhận khi kiện tới" : "kho xác nhận khi kiện tới", Turn(Tone.Neutral))
            },
            "requested" => ("Chờ khách mang máy", role == "warehouse_staff" ? "việc của bạn khi khách tới" : "kho nhận tại quầy", Turn(Tone.Neutral)),
            "exception" => ("Vận đơn gặp sự cố", r.ParcelTrouble ? "chờ tin đơn vị vận chuyển" : "chờ chủ cửa hàng đóng ngoại lệ", Turn(Tone.Bad)),
            "received" => ("Chờ kiểm định", $"{Kit.N(inspected)}/{Kit.N(r.Items.Count)} máy đã kiểm" + (r.Remote ? " · cần ảnh" : ""), Turn(Tone.Neutral)),
            "inspected" => ("Chờ báo giá", "đã kiểm định " + Kit.N(r.Items.Count) + " máy", Turn(Tone.Info)),
            "contact_pending" when r.AwaitsCredit || r.AwaitsReturn => Settling(r, Turn),
            "contact_pending" => ("Báo giá hết hạn", "liên hệ khách, báo giá lại", Turn(Tone.Warn)),
            "quoted" when r.AwaitsCredit || r.AwaitsReturn => Settling(r, Turn),
            "quoted" when r.LatestExpired => ("Báo giá hết hạn", "báo giá lại", Turn(Tone.Warn)),
            "quoted" when !r.LatestApproved => ("Chờ chủ duyệt giá", $"báo giá v{r.Version}" + (Money ? " · " + Vnd(r.OfferTotal) : ""), Turn(Tone.Warn)),
            "quoted" => ("Chờ khách chọn", Deadline(r), Tone.Info),
            "completed" => ("Đã cấp số dư", Money ? Vnd(r.Items.Sum(x => x.CreditVnd ?? 0)) + (r.Items.Any(x => x.State == "returned") ? " · trả lại một phần" : "") : r.Items.Any(x => x.State == "returned") ? "trả lại một phần" : "", Tone.Good),
            "returned" => ("Đã trả lại máy", "khách từ chối báo giá", Tone.Neutral),
            _ => (r.State, "", Tone.Neutral)
        };
    }
    private (string, string, Tone) Settling(TradeCase r, Func<Tone, Tone> turn)
    {
        var credit = r.Items.Where(x => x.AwaitsCredit).ToList();
        var back = r.Items.Count(x => x.AwaitsReturn);
        if (credit.Count > 0) return ("Chờ cấp số dư", Money ? Vnd(credit.Sum(x => x.OfferVnd ?? 0)) + (back > 0 ? $" · trả lại {Kit.N(back)} máy" : "") : $"{Kit.N(credit.Count)} máy khách đồng ý", turn(Tone.Good));
        if (r.Remote) return ("Gửi trả máy", "kiện " + TradeLabels.Parcel(Ui.Text(r.Outbound, "state"), false), turn(Tone.Info));
        return ("Chờ trả máy", $"khách từ chối {Kit.N(back)} máy", turn(Tone.Info));
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        stacked = this.Logical(area.Width) < 860;
        var side = this.S(this.Logical(area.Width) < 1100 ? 420 : 490);
        var left = stacked ? area.Width : area.Width - side - gap;
        // The steps, the strip and the desk share the left; the case beside them keeps the full height. On a narrow page
        // the case opens over all three.
        var top = !(stacked && detailOpen);
        var y = area.Top;
        // The steps lead both the desk and the case beside it, so they take the whole width.
        steps.Visible = top;
        if (top)
        {
            var row = this.S(36);
            FitSteps(area.Width);
            steps.SetBounds(area.Left, y, Math.Min(area.Width, steps.PreferredWidth), row);
            y += row + gap;
        }
        var below = y;
        strip.Visible = top && strip.Chips.Count > 0;
        if (strip.Visible) { strip.SetBounds(area.Left, y, left, strip.PreferredHeight); y += strip.PreferredHeight + gap; }
        deskCard.Visible = top;
        deskCard.SetBounds(area.Left, y, left, Math.Max(this.S(120), area.Bottom - y));
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        preview.SetBounds(stacked ? area.Left : area.Right - side, stacked ? area.Top : below, stacked ? area.Width : side, stacked ? area.Height : area.Bottom - below);
        PinDecision();
    }
    // The step bar keeps its full labels while they fit, else the short ones; the full name is still said aloud.
    private void FitSteps(int width)
    {
        foreach (var segment in steps.Items) segment.Text = Queues.First(q => q.Key == segment.Key).Tab;
        if (steps.PreferredWidth <= width) return;
        foreach (var segment in steps.Items) segment.Text = Queues.First(q => q.Key == segment.Key).Short;
    }
    private void ArrangeDesk()
    {
        var inner = Rectangle.FromLTRB(this.S(2), this.S(6), deskCard.Width - this.S(2), deskCard.Height - this.S(6));
        if (desk.Bounds != inner) desk.Bounds = inner;
        empty.Bounds = inner;
        if (shown is null) { foreach (Control c in desk.Body.Controls) c.Visible = false; desk.SetHeight(0); return; }
        var flow = new SidePanel.Flow(desk, desk.BodyWidth, 12);
        if (stacked)
        {
            // Narrow: the chosen chip right above already names the request and its step, so the desk keeps its height
            // for the devices: how the request came on the left, the way to its step on the right.
            pName.Visible = pState.Visible = false;
            var size = Kit.Fit(openCase);
            var button = Math.Min(size.Width, flow.Width / 2);
            var words = Math.Max(this.S(60), flow.Width - button - this.S(12));
            var text = Math.Max(this.S(22), TextRenderer.MeasureText(pIdentity.Text, pIdentity.Font, new Size(words, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4));
            var row = Math.Max(size.Height, text);
            pIdentity.Visible = openCase.Visible = true;
            pIdentity.SetBounds(flow.Pad, flow.Y + (row - text) / 2, words, text);
            openCase.SetBounds(flow.Pad + flow.Width - button, flow.Y + (row - size.Height) / 2, button, size.Height);
            flow.Skip(row + this.S(12));
        }
        else
        {
            openCase.Visible = false;
            var pill = pState.Measure();
            var oneLine = TextRenderer.MeasureText(pName.Text, pName.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(12) + pill <= flow.Width;
            if (oneLine) flow.Pair(pName, pState, pill, Math.Max(this.S(30), flow.Wrap(pName, 1)), 2);
            else { flow.Put(pName, true, flow.Wrap(pName, 2), 2); flow.Put(pState, true, this.S(26), 4, pill); }
            // The step bar above already shows where the request is; the desk goes straight to its devices.
            flow.Put(pIdentity, pIdentity.Text.Length > 0, flow.Wrap(pIdentity, 2), 12);
        }
        foreach (var sheet in sheets)
        {
            var height = sheet.Arrange(flow.Width);
            flow.Put(sheet, true, height, 12);
        }
        desk.SetHeight(flow.Y + this.S(4));
    }
    private int ArrangePreview(int width)
    {
        if (shown is null) return 0;
        var flow = new SidePanel.Flow(preview, width, 10);
        // Over the desk on a narrow page, the panel names the request it belongs to.
        flow.Put(pPanelTitle, stacked, flow.Wrap(pPanelTitle, 2), 8);
        flow.Put(pFigures, true, this.S(76), 12);
        var thumbs = pPhotos.Controls.Count > 0;
        pPhotos.MaximumSize = new Size(flow.Width, 0);
        flow.Put(pPhotosTitle, pPhotosTitle.Text.Length > 0, flow.Wrap(pPhotosTitle, 2), 2);
        flow.Put(pPhotos, thumbs, thumbs ? pPhotos.GetPreferredSize(new Size(flow.Width, 0)).Height : 0, 10);
        flow.Put(pHistoryTitle, pHistory.Entries.Count > 0, this.S(24), 6);
        flow.Put(pHistory, pHistory.Entries.Count > 0, pHistory.Measure(flow.Width), 14);
        if (!preview.Footer.EditorPinned && decision.Visible) flow.Put(decision, true, ArrangeDecision(flow.Width), 10);
        return flow.Y;
    }
    // The note stays beside the button it feeds unless that leaves the panel too little room for the request's figures.
    private void PinDecision()
    {
        if (preview.Height < 60) return;
        // A hidden panel measures nothing true: the key includes whether it shows, so it is worked out again once it does.
        var key = $"{shown?.Id}|{shown?.State}|{mode}|{parcelChoice.Selected}|{preview.Width}x{preview.Height}|{preview.Visible}|{stacked}";
        if (key == pinnedFor) { Visibility(); return; }
        pinnedFor = key;
        preview.Footer.EditorPinned = true;
        var width = Math.Max(60, preview.Width - 2);
        // The panel keeps room for the figures (and, over the desk, the request's name); then the caption and the quick
        // notes give way; only then does the note move into the scrolling facts.
        var room = preview.Height - this.S(stacked ? 200 : 150);
        terse = 0;
        Visibility();
        var pin = preview.Footer.Place(width, false) <= room;
        for (; !pin && terse < 2; pin = preview.Footer.Place(width, false) <= room) { terse++; Visibility(); }
        if (!pin) pin = preview.Footer.Place(width, false) <= preview.Height - this.S(170);
        if (!pin) { terse = 0; Visibility(); }
        preview.Footer.EditorPinned = pin;
        var home = pin ? (Control)preview.Footer : preview.Facts.Body;
        if (decision.Parent != home) decision.Parent = home;
        preview.Refit();
    }
    private void Visibility()
    {
        caption.Visible = Inline && caption.Text.Length > 0 && terse == 0;
        picks.Visible = Inline && picks.Controls.Count > 0 && terse < 2;
    }
    private int NoteHeight(int lines) => lines * TextRenderer.MeasureText("Ag", pNote.Font).Height + this.S(16) + this.S(6);
    private int ArrangeDecision(int width)
    {
        var y = 0;
        void Put(Control c, int height, int after = 6) { if (!c.Visible) return; c.SetBounds(0, y, width, height); y += height + this.S(after); }
        Put(caption, this.S(20), 2);
        if (parcelChoice.Visible) { parcelChoice.SetBounds(0, y, Math.Min(width, parcelChoice.PreferredWidth), this.S(36)); y += this.S(36 + 6); }
        if (picks.Visible) { picks.MaximumSize = new Size(width, 0); Put(picks, picks.GetPreferredSize(new Size(width, 0)).Height); }
        Put(noteFrame, NoteHeight(2), 0);
        return y;
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            var cases = Kit.AllRows(Api, "trade_ins", "", 10, token, x => cut = x);
            var lookups = Api.GetAsync<JsonElement>("api/admin/lookups", token);
            await Task.WhenAll(cases, lookups);
            return (cases: await cases, lookups: await lookups, cut);
        }, data =>
        {
            truncated = data.cut;
            // An API from before D19 returns the bare request: no devices, quotes or parcels. Read as it is, the page
            // would offer steps the server refuses, so it shows nothing.
            outdated = data.cases.Any(x => x.ValueKind == JsonValueKind.Object && !TradeCase.Current(x));
            all = outdated ? [] : data.cases.Select(x => new TradeCase(x)).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            customers = Ui.Rows(data.lookups, "customers").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            staff = Ui.Rows(data.lookups, "staff").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            failedId = failure = "";
            var first = state.Length == 0;
            if (first) state = Queues.Select(q => q.Key).FirstOrDefault(k => all.Any(x => x.Queue == k && Mine(x))) ?? Queues.Select(q => q.Key).FirstOrDefault(k => all.Any(x => x.Queue == k)) ?? "intake";
            Summarise();
            Bind();
            if (first && strip.Chips.Count > 0) strip.Focus();
        });
        if (outdated && !HasLoadError && !IsDisposed)
        {
            preview.ShowEmpty("Chưa đọc được hồ sơ", "Hồ sơ hiện ở đây khi API được cập nhật.");
            ShowEmpty("Cần cập nhật API cho Thu cũ", "API đang chạy bản cũ nên chưa trả từng máy, kết quả kiểm định, ảnh, báo giá và vận đơn của hồ sơ. Trang không hiện hồ sơ để không gợi ý sai bước. Chạy lại API từ mã nguồn hiện tại rồi bấm Thử lại.", "Thử lại", async () => await RefreshAsync());
            Status.ForeColor = Ui.Warning;
            Status.Text = "API bản cũ: chưa có đường đọc hồ sơ thu cũ mới (D19).";
            return;
        }
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được hồ sơ thu cũ", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
    }
    private void Summarise()
    {
        foreach (var (key, _, _, _) in Queues)
        {
            var rows = outdated ? [] : all.Where(x => x.Queue == key).ToList();
            steps.SetCount(key, outdated ? null : rows.Count, truncated);
            steps.SetMark(key, rows.Any(Mine));
        }
        if (Searching) steps.Clear(); else steps.Select(state, false);
    }
    private void Select(string key)
    {
        if (deciding) return;
        sent = "";
        sentWarning = false;
        state = key;
        detailOpen = false;
        if (Searching) search.Box.Clear();
        Summarise();
        Bind();
        Rearrange();
        if (!IsDisposed && strip.Chips.Count > 0) strip.Focus();
    }
    // A search reads every step, so the step bar shows none chosen; clearing it brings back the step that was open.
    private void Searched()
    {
        if (deciding) return;
        Summarise();
        Bind();
        Rearrange();
    }
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
    }
    /// <summary>The line under the step for this request: how many devices, which, and how they came.</summary>
    private string ChipLine(TradeCase x)
    {
        var how = TradeLabels.Method(x.Method);
        var devices = x.Items.Count > 1 ? $"{Kit.N(x.Items.Count)} máy" : x.Products;
        // The warehouse sees no names, so the title already is the device: the line says which request it is.
        if (Customer(x).Length == 0) return $"hồ sơ {Kit.ShortId(x.Id)} · {how}|hồ sơ {Kit.ShortId(x.Id)}";
        return $"{x.Products} · {how}|{devices} · {how}|{devices}";
    }
    private void Bind(string? select = null)
    {
        if (disposing || state.Length == 0) return;
        var q = search.Box.Text.Trim();
        var searching = q.Length > 0;
        bool Hit(TradeCase x) => q.Length == 0 || new[] { Customer(x), Kit.ShortId(x.Id), Step(x).Text, TradeLabels.Method(x.Method), Ui.Text(x.Inbound, "trackingNo"), Ui.Text(x.Outbound, "trackingNo"), x.Id }
            .Concat(x.Items.SelectMany(i => new[] { i.Product, i.Sku, i.Identifier, i.Code })).Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase));
        int Order(TradeCase x) => Array.FindIndex(Queues, k => k.Key == x.Queue);
        var rows = all.Where(x => (searching || x.Queue == state) && Hit(x));
        var open = searching || state != "done";
        // Own work first, then the longest waiting; finished requests newest first. A search keeps the steps in order.
        var visible = (searching ? rows.OrderBy(Order).ThenByDescending(Mine).ThenBy(x => x.Queue == "done" ? -(x.Since?.ToUnixTimeSeconds() ?? 0) : x.Since?.ToUnixTimeSeconds() ?? 0)
            : open ? rows.OrderByDescending(Mine).ThenBy(x => x.Since) : rows.OrderByDescending(x => x.Since)).ToList();
        empty.Visible = false;
        strip.Fill(visible.Select(x =>
        {
            var (text, sub, tone) = Step(x);
            var age = x.Queue == "done" ? x.Since is { } at ? at.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM") : "" : Kit.Waiting(x.Since);
            var line = ChipLine(x);
            // Where the title is the devices, a request of several shortens to the first and how many more.
            var title = CaseName(x) + (Customer(x).Length == 0 && x.Items.Count > 1 ? $"|{x.Items[0].Product} + {Kit.N(x.Items.Count - 1)} máy|{Kit.N(x.Items.Count)} máy" : "");
            return new StripChip(x.Id, x, title, line, text, tone, age,
                string.Join(", ", new[] { CaseName(x), line.Split('|')[0], text, sub, x.Queue == "done" ? "xong ngày " + age : "chờ " + age }.Where(t => t.Length > 0)));
        }).ToList(), select);
        var title = Queues.First(x => x.Key == state).Title;
        if (visible.Count == 0)
        {
            if (searching) ShowEmpty("Không có hồ sơ phù hợp", "Từ khóa tìm trên mọi bước: tên khách, máy, số máy, mã hồ sơ và vận đơn.", "Xóa từ khóa", () => search.Box.Clear());
            else
            {
                var next = Queues.Select(x => x.Key).FirstOrDefault(k => k != state && all.Any(x => x.Queue == k && Mine(x)));
                ShowEmpty("Không có hồ sơ " + title.ToLowerInvariant(), state switch
                {
                    "intake" => "Yêu cầu thu cũ khách gửi từ trang web chờ kho nhận máy tại đây: tại quầy, hoặc khi kiện gửi từ xa tới cửa hàng.",
                    "inspect" => "Máy đã nhận chờ kho kiểm định tại đây. Kiện gửi từ xa cần ảnh tình trạng khi nhận.",
                    "quote" => "Máy đã kiểm định chờ báo giá, và báo giá vượt giá trần chờ chủ cửa hàng duyệt tại đây.",
                    "customer" => "Báo giá đã có hiệu lực chờ khách đồng ý hoặc từ chối từng máy trên trang web.",
                    "settle" => "Máy khách đồng ý chờ cấp số dư, máy khách từ chối chờ trả lại tại đây.",
                    _ => "Hồ sơ đã cấp số dư hoặc đã trả lại máy nằm tại đây."
                }, next is null ? "" : "Xem " + Queues.First(x => x.Key == next).Title.ToLowerInvariant(), next is null ? null : () => steps.Select(next));
            }
            ShowRecord(null);
        }
        else if (strip.Current?.Source is TradeCase current) ShowRecord(current);
        if (strip.Visible != visible.Count > 0) Rearrange();
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; return; }
        Status.ForeColor = Ui.Muted;
        Status.Text = $"{Kit.N(visible.Count)} hồ sơ" + (searching ? " tìm được trên mọi bước" : open ? ", việc của bạn và chờ lâu nhất ở đầu dải" : ", mới xong ở đầu dải") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn hồ sơ cũ chưa tải" : "") + " · ←→ chọn · Enter mở · Ctrl+F tìm · F5 làm mới";
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(TradeCase? r)
    {
        if (disposing) return;
        if (r is null)
        {
            shown = null; mode = ""; itemId = "";
            ClearSheets();
            ArrangeDesk();
            preview.ShowEmpty("Chưa chọn hồ sơ", "Chọn một hồ sơ trên dải để xem từng máy, kết quả kiểm định, báo giá và việc tiếp theo.");
            return;
        }
        var changed = shown?.Id != r.Id || shown?.State != r.State || shown?.Version != r.Version || shown?.LatestApproved != r.LatestApproved || shown?.Items.Count(x => x.Inspected) != r.Items.Count(x => x.Inspected)
            || shown?.Items.Count(x => x.Credited) != r.Items.Count(x => x.Credited) || Ui.Text(shown?.Outbound ?? default, "state") != Ui.Text(r.Outbound, "state");
        shown = r;
        pName.Text = CaseName(r);
        var parcel = r.Remote ? r.State == "requested" ? r.Inbound : r.Outbound.ValueKind == JsonValueKind.Object ? r.Outbound : r.Inbound : default;
        pIdentity.Text = string.Join(" · ", new[] { TradeLabels.Method(r.Method), parcel.ValueKind == JsonValueKind.Object ? $"vận đơn {(Ui.Text(parcel, "direction") == "outbound" ? "gửi trả " : "")}{Ui.Text(parcel, "trackingNo")}" : "", "hồ sơ " + Kit.ShortId(r.Id), "khách gửi " + Kit.Moment(r.Created) }.Where(x => x.Length > 0));
        var (label, _, tone) = Step(r);
        pState.Set(label, tone);
        pPanelTitle.Text = CaseName(r) + " · " + label;
        FillFigures(r);
        FillItems(r, changed);
        FillHistory(r);
        if (changed) { mode = ModeOf(r); ResetDecision(r); preview.Facts.ToTop(); desk.ToTop(); }
        preview.ShowRecord(true);
        Evaluate();
        ArrangeDesk();
    }
    // A parcel's state as a figure: a big figure in a third of the panel holds two short words, so a parcel on its way
    // reads "Đang về" or "Đang gửi"; the steps below still say "đang vận chuyển".
    private static string ParcelFigure(string state, bool inbound)
    {
        if (state.Length == 0) return "—";
        if (state == "in_transit") return inbound ? "Đang về" : "Đang gửi";
        var text = TradeLabels.Parcel(state, inbound);
        return char.ToUpper(text[0]) + text[1..];
    }
    private void FillFigures(TradeCase r)
    {
        var count = r.Items.Count;
        var inspected = r.Items.Count(x => x.Inspected);
        if (r.Queue is "settle" or "done" && !r.Items.Any(x => x.Decision == "accepted" || x.Credited || x.State is "accepted" or "completed"))
        {
            // Refused throughout: what was offered, and where the device is on its way back.
            var back = r.Items.Count(x => x.State is "rejected" or "returned");
            var parcel = Ui.Text(r.Outbound, "state");
            var returned = r.Items.All(x => x.State is "returned" or "completed" or "exception");
            pFigures.Set(("Khách từ chối", $"{Kit.N(back)} máy", Ui.Ink), Money ? ("Giá đã báo", Vnd(r.OfferTotal), Ui.Ink) : ("Báo giá", "v" + r.Version, Ui.Ink),
                r.Remote ? ("Kiện gửi trả", ParcelFigure(parcel, false), parcel == "exception" ? Ui.Danger : parcel == "delivered" ? Ui.Success : Ui.Ink)
                    : ("Trả tại quầy", returned ? "Đã trả" : "Chờ trả", returned ? Ui.Success : Ui.Warning));
            return;
        }
        if (r.Queue is "settle" or "done")
        {
            var accepted = r.Items.Where(x => x.Decision == "accepted" || x.Credited).ToList();
            var back = r.Items.Count(x => x.State is "rejected" or "returned");
            pFigures.Set(Money ? ("Khách đồng ý", Vnd(accepted.Sum(x => x.OfferVnd ?? 0)), Ui.Ink) : ("Khách đồng ý", $"{Kit.N(accepted.Count)}/{Kit.N(count)} máy", Ui.Ink),
                Money ? ("Đã cấp số dư", Vnd(r.Items.Sum(x => x.CreditVnd ?? 0)), r.AwaitsCredit ? Ui.Warning : Ui.Success) : ("Đã cấp số dư", $"{Kit.N(r.Items.Count(x => x.Credited))} máy", Ui.Ink),
                ("Trả lại khách", back == 0 ? "Không" : $"{Kit.N(back)} máy", back > 0 && r.AwaitsReturn ? Ui.Warning : Ui.Ink));
            return;
        }
        if (r.Quoted && r.Queue is "quote" or "customer")
        {
            var caps = r.Items.Select(x => x.CapVnd).ToList();
            var deadline = r.LatestExpired ? "Đã hết hạn" : r.ExpiresAt is { } end ? end.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM HH:mm") : "—";
            pFigures.Set(Money ? ($"Báo giá v{r.Version}", Vnd(r.OfferTotal), Ui.Ink) : ("Báo giá", "v" + r.Version, Ui.Ink),
                Money ? ("Giá trần", caps.All(x => x is not null) ? Vnd(caps.Sum()) : "Chưa có", caps.All(x => x is not null) && r.OfferTotal > caps.Sum() ? Ui.Warning : Ui.Ink) : ("Thiết bị", $"{Kit.N(count)} máy", Ui.Ink),
                ("Hạn trả lời", deadline, r.LatestExpired ? Ui.Danger : Ui.Ink));
            return;
        }
        if (r.Queue == "intake")
        {
            var parcel = Ui.Text(r.Inbound, "state");
            pFigures.Set(("Thiết bị", $"{Kit.N(count)} máy", Ui.Ink), ("Cách nhận", r.Remote ? "Gửi từ xa" : "Tại quầy", Ui.Ink),
                r.Remote ? ("Kiện gửi về", ParcelFigure(parcel, true), parcel == "exception" ? Ui.Danger : Ui.Ink) : ("Khách gửi yêu cầu", r.Created is { } at ? at.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM") : "—", Ui.Ink));
            return;
        }
        if (r.Queue == "quote")
        {
            // Not priced yet: what the warehouse found, and, for those who price, the cap that decides on approval.
            var caps = r.Items.Select(x => x.CapVnd).ToList();
            var grades = r.Items.Where(x => x.Inspected).Select(x => TradeLabels.GradeShort(x.Grade)).Where(x => x.Length > 0).Distinct().ToList();
            pFigures.Set(("Thiết bị", $"{Kit.N(count)} máy", Ui.Ink), ("Kho phân loại", grades.Count == 0 ? "—" : string.Join(", ", grades), Ui.Ink),
                Money ? ("Giá trần", caps.All(x => x is not null) ? Vnd(caps.Sum()) : "Chưa có", caps.All(x => x is not null) ? Ui.Ink : Ui.Warning) : ("Đã kiểm định", $"{Kit.N(inspected)}/{Kit.N(count)}", Ui.Ink));
            return;
        }
        pFigures.Set(("Thiết bị", $"{Kit.N(count)} máy", Ui.Ink), ("Đã kiểm định", $"{Kit.N(inspected)}/{Kit.N(count)}", inspected < count && r.Queue == "inspect" ? Ui.Warning : Ui.Ink),
            ("Ảnh tình trạng", r.Remote ? $"{Kit.N(r.Items.Sum(x => x.Photos.Count))} ảnh" : "Không bắt buộc", r.Remote && r.Items.Any(x => x.Inspected && x.Photos.Count == 0) ? Ui.Warning : Ui.Ink));
    }
    private void FillItems(TradeCase r, bool changed)
    {
        // On a new case, or when the device shown has moved on: the device this role works on next comes first.
        if (changed || r.Items.All(x => x.Id != itemId))
        {
            var mode = ModeOf(r);
            var focus = mode == "inspect" ? r.ToInspect.FirstOrDefault() : mode == "finalize" ? r.Items.FirstOrDefault(x => x.AwaitsCredit) : mode == "return" ? r.Items.FirstOrDefault(x => x.AwaitsReturn) : null;
            if (focus is null || r.Items.All(x => x.Id != itemId) && changed) itemId = (focus ?? r.Items.FirstOrDefault())?.Id ?? "";
            else if (changed) itemId = focus.Id;
        }
        if (!sheets.Select(x => x.Key).SequenceEqual(r.Items.Select(x => x.Id)))
        {
            ClearSheets();
            foreach (var x in r.Items)
            {
                var sheet = new DeviceSheet(x.Id);
                sheet.Picked += PickDevice;
                sheets.Add(sheet);
                desk.Body.Controls.Add(sheet);
            }
        }
        // One scale for every device of the request, so their offers compare at a glance; a tenth more than the largest
        // amount, so the cap's tick never sits on the end of the track.
        var range = (long)Math.Ceiling(r.Items.SelectMany(x => new[] { x.CapVnd, x.OfferVnd, x.CreditVnd }).Where(v => v is > 0).Select(v => v!.Value).DefaultIfEmpty(1).Max() * 1.1);
        foreach (var sheet in sheets) FillSheet(r, r.Items.First(x => x.Id == sheet.Key), sheet, range);
        FillItem();
    }
    private void ClearSheets()
    {
        foreach (var sheet in sheets) { desk.Body.Controls.Remove(sheet); sheet.Dispose(); }
        sheets.Clear();
    }
    private void PickDevice(DeviceSheet sheet)
    {
        if (sheet.Key == itemId) return;
        itemId = sheet.Key;
        FillItem();
        Evaluate();
    }
    private TradeItem? Item => shown?.Items.FirstOrDefault(x => x.Id == itemId);
    // The device chosen on the desk: its sheet carries the marker and its photos show beside the desk.
    private void FillItem()
    {
        foreach (var sheet in sheets) { sheet.Chosen = sheet.Key == itemId; sheet.Marked = sheets.Count > 1; }
        FillPhotos(Item);
    }
    /// <summary>A short tag for where the device is: the grade once inspected, else its state.</summary>
    private static (string Text, Tone Tone) ItemTag(TradeItem x) => x.State switch
    {
        "inspected" or "quoted" when x.Grade.Length > 0 => (TradeLabels.GradeShort(x.Grade), Tone.Neutral),
        "accepted" => (x.Credited ? "Đã cấp số dư" : "Khách đồng ý", Tone.Good),
        "rejected" => ("Khách từ chối", Tone.Bad),
        "completed" => ("Đã cấp số dư", Tone.Good),
        _ => (TradeLabels.ItemState(x.State), Tone.Neutral)
    };
    // What the customer declared beside what the warehouse found, both notes, and the offer against the price cap.
    private void FillSheet(TradeCase r, TradeItem x, DeviceSheet sheet, long range)
    {
        sheet.Head.Text = x.Product + (x.Sku.Length > 0 && x.Sku != x.Product ? " · " + x.Sku : "");
        sheet.Sub.Text = string.Join(" · ", new[] { x.Identity, x.SoldHere ? "máy BotZone đã bán" : "", "mã món " + Tail(x.Code) }.Where(s => s.Length > 0));
        var (tag, tagTone) = ItemTag(x);
        sheet.SetPill(tag, tagTone);
        sheet.AccessibleName = sheet.Head.Text + ", " + tag;
        var d = x.Declared;
        var c = x.Checked;
        string declaredBattery = Ui.Text(d, "battery"), foundBattery = Ui.Text(c, "battery");
        static int? Percent(string text) => int.TryParse(new string(text.Where(char.IsAsciiDigit).ToArray()), out var n) && n is >= 0 and <= 100 ? n : null;
        var batteryDiffers = Percent(declaredBattery) is { } a && Percent(foundBattery) is { } b && Math.Abs(a - b) >= 5;
        var working = Ui.Text(c, "condition");
        var facts = new List<FactTable.Fact>
        {
            new("Hoạt động", TradeLabels.WorkingShort(Ui.Text(d, "condition")), x.Inspected ? TradeLabels.WorkingShort(working) : "", working is "damaged" or "not_working" ? Tone.Warn : Tone.Neutral, x.Inspected && working.Length > 0 && Ui.Text(d, "condition").Length > 0 && working != Ui.Text(d, "condition")),
            new("Pin", TradeLabels.Battery(declaredBattery), TradeLabels.Battery(foundBattery), batteryDiffers ? Tone.Warn : Tone.Neutral, batteryDiffers),
            new("Màn hình", Ui.Text(d, "screen"), TradeLabels.Screen(Ui.Text(c, "screen")), Ui.Text(c, "screen") == "cracked" ? Tone.Warn : Tone.Neutral)
        };
        if (Ui.Text(d, "components") is { Length: > 0 } parts) facts.Add(new("Linh kiện", parts, ""));
        if (x.Inspected)
        {
            facts.Add(new("Phân loại", "", TradeLabels.Grade(x.Grade)));
            if (c.TryGetProperty("activationLock", out var locked) && locked.ValueKind is JsonValueKind.True or JsonValueKind.False)
                facts.Add(new("iCloud", "", locked.ValueKind == JsonValueKind.True ? "Còn khóa kích hoạt" : "Đã gỡ", locked.ValueKind == JsonValueKind.True ? Tone.Bad : Tone.Good));
            if (x.Identifier.Length > 0 && c.TryGetProperty("identifierMatches", out var match) && match.ValueKind is JsonValueKind.True or JsonValueKind.False)
                facts.Add(new("Số máy", x.Identifier, match.ValueKind == JsonValueKind.True ? "Khớp" : "Không khớp", match.ValueKind == JsonValueKind.True ? Tone.Good : Tone.Bad, match.ValueKind == JsonValueKind.False));
        }
        sheet.Compare.Set(facts, "Khách khai", x.Inspected ? "Kho kiểm" : "Kho chưa kiểm");
        var said = Ui.Text(d, "notes").Trim();
        var found = (Ui.Text(c, "note") is { Length: > 0 } n ? n : Ui.Text(c, "notes")).Trim();
        var by = x.Inspected ? string.Join(" · ", new[] { Person(Ui.Text(x.Inspection, "by"), "warehouse_staff"), Stamp(Kit.When(x.Inspection, "at")) }.Where(s => s.Length > 0)) : "";
        sheet.Note.Text = string.Join("\n", new[] { said.Length > 0 ? $"Khách ghi: «{said}»" : "", found.Length > 0 ? $"Kho ghi: «{found}» · {by}" : x.Inspected ? $"Kho kiểm định · {by}" : "", x.Inspections > 1 ? $"Đã kiểm định {Kit.N(x.Inspections)} lần, đây là lần mới nhất." : "" }.Where(s => s.Length > 0));
        // The price only for those who price it, and only once there is something to price: after inspection.
        sheet.Price.Visible = Money && (x.Inspected || x.OfferVnd is not null || x.Credited);
        if (sheet.Price.Visible) FillPrice(r, x, sheet.Price, range);
    }
    private void FillPrice(TradeCase r, TradeItem x, PriceRuler ruler, long range)
    {
        var choice = x.Decision switch { "accepted" => " · khách đồng ý", "rejected" => " · khách từ chối", _ => "" };
        if (x.Credited) { ruler.Set("Đã cấp số dư", x.CreditVnd, x.CapVnd, range, "Đã cộng vào số dư mua hàng của khách", Tone.Good); return; }
        var (words, tone) = (x.OfferVnd, x.CapVnd) switch
        {
            (null, null) => ("Chưa có giá trần cho phiên bản này", Tone.Warn),
            // Not priced yet: the amount on the left already says so, and the cap stands on the track.
            (null, _) => ("", Tone.Neutral),
            ({ } o, null) => ("Chưa có giá trần" + (AwaitsOwner(r) ? " · chờ chủ duyệt" : r.LatestApproved ? " · chủ đã duyệt" : "") + choice, Tone.Warn),
            ({ } o, { } c) when o > c => ($"Vượt trần {Vnd(o - c)}" + (AwaitsOwner(r) ? " · chờ chủ duyệt" : r.LatestApproved ? " · chủ đã duyệt" : "") + choice, Tone.Warn),
            ({ } o, { } c) when o == c => ("Bằng giá trần" + choice, Tone.Neutral),
            ({ } o, { } c) => ($"Trong giá trần · thấp hơn {Vnd(c - o)}" + choice, Tone.Neutral)
        };
        ruler.Set(r.Quoted && x.OfferVnd is not null ? $"Báo giá v{r.Version}" : "Báo giá", x.OfferVnd, x.CapVnd, range, words, tone);
    }
    private static string Tail(string code) => code.Split('-').LastOrDefault() is { Length: > 0 } tail ? tail : code;
    // Each step in order: who took it, when, what it found or wrote; then, on top, what comes next.
    private void FillHistory(TradeCase r)
    {
        var entries = new List<(DateTimeOffset? At, CaseTimeline.Entry Entry)>();
        var parcels = r.Shipments.ToDictionary(x => Ui.Text(x, "id"), x => x);
        entries.Add((r.Created, new("Khách gửi yêu cầu thu cũ", $"{(Customer(r) is { Length: > 0 } n ? n : "Khách")} · {Stamp(r.Created)}",
            TradeLabels.Method(r.Method) + $" · {Kit.N(r.Items.Count)} máy" + (r.Remote && r.Inbound.ValueKind == JsonValueKind.Object ? " · vận đơn " + Ui.Text(r.Inbound, "trackingNo") : ""), "", Tone.Neutral)));
        string Meta(JsonElement step) { var who = Person(Ui.Text(step, "by"), Ui.Text(step, "role")); var at = Kit.When(step, "at"); return who.Length == 0 ? Stamp(at) : $"{who} · {Stamp(at)}"; }
        string ItemName(string id) => r.Items.FirstOrDefault(x => x.Id == id)?.Product ?? "máy";
        foreach (var step in r.History)
        {
            var data = TradeCase.Obj(step, "data");
            var note = Ui.Text(step, "note");
            var at = Kit.When(step, "at");
            CaseTimeline.Entry? entry = Ui.Text(step, "action") switch
            {
                "receive_trade_in" => new(r.Remote ? "Nhận kiện tại cửa hàng" : "Nhận máy tại quầy", Meta(step), Ui.Text(data, "itemId") is { Length: > 0 } one ? "Nhận " + ItemName(one) : $"Nhận {Kit.N(r.Items.Count)} máy", note, Tone.Info),
                "approve_trade_in_quote" => new($"Duyệt báo giá v{Kit.Int(r.Quotes.FirstOrDefault(q => Ui.Text(q, "id") == Ui.Text(data, "quoteId")), "version")}", Meta(step), "Khách thấy báo giá và chọn từng máy", note, Tone.Good),
                "trade_in_shipment" => Parcel(step, data, parcels, note),
                "return_trade_in" => new("Trả lại " + ItemName(Ui.Text(data, "itemId")) + " tại quầy", Meta(step), "Khách từ chối báo giá", note, Tone.Neutral),
                "resolve_trade_in_exception" => new("Đóng ngoại lệ", Meta(step), "Hồ sơ trở lại bước đang làm", note, Tone.Good),
                _ => null
            };
            if (entry is not null) entries.Add((at, entry));
        }
        foreach (var x in r.Items.Where(i => i.Inspected))
        {
            var count = x.Photos.Count(p => Ui.Text(p, "inspectionId") == Ui.Text(x.Inspection, "id"));
            entries.Add((Kit.When(x.Inspection, "at"), new("Kiểm định " + x.Product, $"{Person(Ui.Text(x.Inspection, "by"), "warehouse_staff")} · {Stamp(Kit.When(x.Inspection, "at"))}",
                string.Join(" · ", new[] { TradeLabels.Found(x), count > 0 ? $"{Kit.N(count)} ảnh" : r.Remote ? "" : "" }.Where(s => s.Length > 0)), Ui.Text(x.Checked, "note"), Tone.Info)));
        }
        foreach (var quote in r.Quotes)
        {
            var version = Kit.Int(quote, "version");
            var by = Ui.Text(quote, "quotedBy");
            var self = by.Length > 0 && by == Ui.Text(quote, "approvedBy") && Kit.When(quote, "approvedAt") is null;
            var offers = Ui.Rows(quote, "items");
            var total = offers.Sum(x => TradeCase.Money(x, "offeredVnd") ?? 0);
            var fact = string.Join(" · ", new[] { Money ? Vnd(total) : "", self ? "có hiệu lực ngay" : Ui.Text(quote, "approvedBy").Length > 0 ? "" : "vượt giá trần, cần chủ duyệt", "hạn " + Stamp(Kit.When(quote, "expiresAt")) }.Where(s => s.Length > 0));
            entries.Add((Kit.When(quote, "quotedAt") ?? Kit.When(quote, "expiresAt"), new($"Báo giá v{version}", $"{(Person(by) is { Length: > 0 } p ? p : "Người báo giá")} · {Stamp(Kit.When(quote, "quotedAt"))}", fact, "", Tone.Info)));
            foreach (var offer in offers.Where(x => Ui.Text(x, "decision") is "accepted" or "rejected"))
            {
                var yes = Ui.Text(offer, "decision") == "accepted";
                var amount = Money && TradeCase.Money(offer, "offeredVnd") is { } v ? " · " + Vnd(v) : "";
                entries.Add((Kit.When(offer, "decidedAt"), new($"Khách {(yes ? "đồng ý" : "từ chối")} {ItemName(Ui.Text(offer, "itemId"))}", $"{(Customer(r) is { Length: > 0 } c ? c : "Khách")} · {Stamp(Kit.When(offer, "decidedAt"))}", $"báo giá v{version}{amount}", "", yes ? Tone.Good : Tone.Bad)));
            }
            if (Flag(quote, "expired") && offers.Any(x => Ui.Text(x, "decision") == "pending"))
                entries.Add((Kit.When(quote, "expiresAt"), new($"Báo giá v{version} hết hạn", Stamp(Kit.When(quote, "expiresAt")), "Khách chưa chọn hết các máy", "", Tone.Warn)));
        }
        foreach (var x in r.Items.Where(i => i.Credited))
            entries.Add((Kit.When(x.Credit, "at"), new("Cấp số dư cho " + x.Product, Stamp(Kit.When(x.Credit, "at")), (Money && x.CreditVnd is { } v ? Vnd(v) + " · " : "") + "vào số dư mua hàng của khách", "", Tone.Good)));
        var ordered = entries.OrderBy(x => x.At ?? DateTimeOffset.MinValue).Select(x => x.Entry).ToList();
        ordered.Reverse();
        if (Next(r) is { } next) ordered.Insert(0, next);
        pHistory.Set(ordered);
    }
    private static bool Flag(JsonElement row, string key) => TradeCase.Flag(row, key);
    private CaseTimeline.Entry Parcel(JsonElement step, JsonElement data, Dictionary<string, JsonElement> parcels, string note)
    {
        var parcel = parcels.GetValueOrDefault(Ui.Text(data, "shipmentId"));
        var inbound = Ui.Text(parcel, "direction") != "outbound";
        var to = Ui.Text(data, "state");
        var title = (inbound, to) switch
        {
            (true, "in_transit") => "Kiện gửi về: đang vận chuyển",
            (true, "delivered") => "Kiện gửi về đã tới cửa hàng",
            (true, "exception") => "Kiện gửi về gặp sự cố",
            (false, "in_transit") => "Đã gửi kiện trả khách",
            (false, "delivered") => "Khách đã nhận kiện trả",
            (false, "exception") => "Kiện gửi trả gặp sự cố",
            _ => "Cập nhật vận đơn"
        };
        var who = Person(Ui.Text(step, "by"), Ui.Text(step, "role"));
        return new(title, $"{who} · {Stamp(Kit.When(step, "at"))}".Trim(' ', '·'), "vận đơn " + Ui.Text(parcel, "trackingNo"), note, to == "exception" ? Tone.Bad : to == "delivered" ? Tone.Good : Tone.Info);
    }
    // The step still to come when someone else holds the case; the reader's own step is the form beside the button.
    private CaseTimeline.Entry? Next(TradeCase r)
    {
        CaseTimeline.Entry? Wait(string mine, string other, bool isMine) => isMine && ModeOf(r).Length > 0 ? null : new(isMine ? "Đến lượt bạn: " + mine : other, "", "", "", isMine ? Tone.Accent : Tone.Neutral, true);
        var wh = role == "warehouse_staff";
        return r.Queue switch
        {
            "intake" when r.State == "exception" => r.ParcelTrouble ? Wait("cập nhật khi kiện có tin", "Chờ đơn vị vận chuyển báo tin về kiện", role is "order_staff" or "warehouse_staff") : Wait("đóng ngoại lệ", "Chờ chủ cửa hàng đóng ngoại lệ", role == "owner"),
            "intake" => Wait(r.Remote ? "xác nhận kiện đã đến" : "nhận máy khi khách mang tới", r.Remote ? "Chờ kiện tới cửa hàng, kho xác nhận" : "Chờ khách mang máy tới, kho nhận tại quầy", wh),
            "inspect" => Wait("kiểm định từng máy" + (r.Remote ? ", kèm ảnh tình trạng" : ""), "Chờ kho kiểm định" + (r.Remote ? " và chụp ảnh tình trạng" : ""), wh),
            "quote" when AwaitsOwner(r) => Wait("duyệt báo giá vượt giá trần", "Chờ chủ cửa hàng duyệt báo giá v" + r.Version, role == "owner"),
            "quote" => Wait(r.State == "contact_pending" || r.LatestExpired ? "liên hệ khách và báo giá lại" : "báo giá từng máy", r.State == "contact_pending" || r.LatestExpired ? "Báo giá hết hạn: chờ liên hệ khách và báo giá lại" : "Chờ nhân viên đơn hoặc chủ cửa hàng báo giá", Money),
            "customer" => new("Chờ khách đồng ý hoặc từ chối từng máy trên trang web", Deadline(r), "", "", Tone.Neutral, true),
            "settle" when r.State == "exception" => r.ParcelTrouble ? Wait("cập nhật khi kiện có tin", "Chờ đơn vị vận chuyển báo tin về kiện gửi trả", role is "order_staff" or "warehouse_staff") : Wait("đóng ngoại lệ", "Chờ chủ cửa hàng đóng ngoại lệ", role == "owner"),
            "settle" when r.AwaitsCredit => Wait("cấp số dư cho máy khách đồng ý", "Chờ nhân viên đơn hoặc chủ cửa hàng cấp số dư", Money),
            "settle" when r.AwaitsReturn && !r.Remote => Wait("trả lại máy khách từ chối", "Chờ kho trả lại máy tại quầy", wh),
            "settle" when r.AwaitsReturn => Wait("gửi trả kiện cho khách", "Chờ gửi trả kiện cho khách", role is "order_staff" or "warehouse_staff"),
            _ => null
        };
    }

    // ------------------------------------------------------------------ photos
    private void FillPhotos(TradeItem? x)
    {
        foreach (Control c in pPhotos.Controls.Cast<Control>().ToArray()) c.Dispose();
        pPhotos.Controls.Clear();
        var items = x?.Photos.OrderBy(p => Kit.When(p, "at")).ToList() ?? [];
        photosHead = items.Count == 0 ? x is { Inspected: true } && shown is { Remote: true } ? "Lần kiểm định này không có ảnh." : "" : $"Ảnh kho chụp khi kiểm định ({Kit.N(items.Count)})";
        for (var i = 0; i < items.Count; i++)
        {
            var thumb = new PhotoThumb(Ui.Text(items[i], "id"), $"{x!.Product}, chụp {Stamp(Kit.When(items[i], "at"))}") { Name = "tradePhoto", Size = new Size(this.S(60), this.S(60)), Margin = new Padding(0, 0, this.S(8), this.S(4)) };
            thumb.Opened += OpenPhoto;
            if (photos.TryGetValue(thumb.Id, out var known)) thumb.Show(known.Image, known.Missing, PhotoProblem(known.Missing).Short);
            pPhotos.Controls.Add(thumb);
        }
        PhotosTitle();
        if (x is not null) _ = LoadPhotosAsync(x);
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
    private async Task LoadPhotosAsync(TradeItem x)
    {
        foreach (var id in x.Photos.Select(p => Ui.Text(p, "id")).Where(p => p.Length > 0 && !photos.ContainsKey(p) && !loadingPhotos.Contains(p)).ToList())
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
        using var viewer = new PhotoViewer(readable.Select(t => (t.Image!, t.AccessibleName ?? "")).ToList(), start, (shown is { } r ? Who(r) + " · " : "") + "Ảnh kiểm định thu cũ", size);
        viewer.ShowDialog(owner);
        if (!thumb.IsDisposed) thumb.Focus();
    }

    // ------------------------------------------------------------------ decision
    private void StartIncident()
    {
        if (shown is not { } r || deciding) return;
        mode = "incident";
        ResetDecision(r, keepMode: true);
        Evaluate();
        if (pNote.CanFocus) pNote.Focus();
    }
    // The parcel a staff member may report as lost or damaged: the one on its way in, else the one going back.
    private static JsonElement Moving(TradeCase r) => r.State == "requested" && InFlight(r.Inbound) ? r.Inbound : r.Outbound.ValueKind == JsonValueKind.Object && InFlight(r.Outbound) ? r.Outbound : default;
    private void ResetDecision(TradeCase r, bool keepMode = false)
    {
        if (!keepMode) mode = ModeOf(r);
        suggested = "";
        pNote.Clear();
        parcelChoice.Clear();
        var outbound = Ui.Text(r.Outbound, "state");
        parcelChoice.Show("in_transit", outbound == "created");
        if (mode == "ship") parcelChoice.Select(outbound == "created" ? "in_transit" : "delivered", false);
        caption.Text = mode switch
        {
            "receive" => r.Remote ? "Kiện đã tới cửa hàng" : "Nhận máy tại quầy",
            "approve" => $"Duyệt báo giá v{r.Version}",
            "return" => "Trả lại máy khách từ chối",
            "ship" => "Kiện gửi trả " + Ui.Text(r.Outbound, "trackingNo"),
            "incident" => "Sự cố vận đơn " + Ui.Text(Moving(r), "trackingNo"),
            "resume" => "Kiện có tin trở lại",
            "resolve" => "Đóng ngoại lệ",
            _ => ""
        };
        pNote.PlaceholderText = mode switch
        {
            "receive" => "Ghi chú nhận máy, lưu trong hồ sơ (bắt buộc)",
            "approve" => "Lý do duyệt giá, khách không thấy (bắt buộc)",
            "return" => "Ghi chú trả máy (bắt buộc)",
            "ship" or "incident" or "resume" => "Ghi chú vận đơn (bắt buộc)",
            "resolve" => "Cách đã xử lý (bắt buộc)",
            _ => ""
        };
        FillPicks();
        failedId = failure = "";
        pinnedFor = "";
    }
    private void FillPicks()
    {
        if (shown is not { } r) return;
        foreach (Control c in picks.Controls.Cast<Control>().ToArray()) c.Dispose();
        picks.Controls.Clear();
        (string Label, string Text)[] quick = mode switch
        {
            "receive" => r.Remote
                ? [("Kiện nguyên vẹn", "Đã nhận kiện, niêm phong nguyên vẹn."), ("Hộp móp", "Đã nhận kiện, hộp móp nhẹ; chụp ảnh tình trạng khi kiểm định.")]
                : [("Khách giao máy", "Khách mang máy tới quầy, đã nhận máy."), ("Kèm sạc, hộp", "Đã nhận máy kèm sạc và hộp.")],
            "approve" => [("Hợp tình trạng", "Giá phù hợp tình trạng máy và giá thị trường."), ("Máy đẹp", "Máy đẹp, nhu cầu cao; đồng ý giá trên giá trần.")],
            "return" => [("Khách đã nhận lại", "Khách đã nhận lại máy tại quầy.")],
            "ship" => parcelChoice.Selected switch
            {
                "in_transit" => [("Đã giao vận chuyển", "Đã đóng gói và giao kiện cho đơn vị vận chuyển.")],
                "delivered" => [("Khách đã nhận", "Đơn vị vận chuyển báo khách đã nhận kiện.")],
                "exception" => [("Thất lạc", "Đơn vị vận chuyển báo kiện thất lạc, đang tra soát."), ("Hư hỏng", "Kiện bị hư hỏng khi vận chuyển.")],
                _ => []
            },
            "incident" => [("Thất lạc", "Đơn vị vận chuyển báo kiện thất lạc, đang tra soát."), ("Hư hỏng", "Kiện bị hư hỏng khi vận chuyển.")],
            "resume" => [("Đã tìm thấy kiện", "Đơn vị vận chuyển đã tìm thấy kiện, tiếp tục giao.")],
            "resolve" => [("Kiện đã tới", "Kiện đã có tin và tiếp tục giao; hồ sơ trở lại bước đang làm.")],
            _ => []
        };
        // One natural wording (the parcel left, the customer got it back): it is written in, ready to send or change.
        var only = quick.Length == 1 ? quick[0].Text : "";
        if (pNote.Text.Trim().Length == 0 || pNote.Text == suggested)
        {
            pNote.Text = only;
            suggested = only;
            pNote.SelectionStart = pNote.TextLength;
        }
        foreach (var (label, text) in quick)
        {
            var pick = Kit.Plain(label, "Ghi chú nhanh: " + text, (_, _) => { pNote.Text = text; pNote.Focus(); pNote.SelectionStart = pNote.TextLength; });
            pick.Name = "tradePick";
            pick.Font = Kit.Small;
            pick.Margin = new Padding(0, 0, this.S(6), this.S(4));
            pick.Size = new Size(Kit.Fit(pick).Width, this.S(32));
            picks.Controls.Add(pick);
        }
        pinnedFor = "";
        if (decision.Visible) { PinDecision(); preview.Refit(); }
    }
    private bool Inline => mode is "receive" or "approve" or "return" or "ship" or "incident" or "resume" or "resolve";
    // What pressing will do, from the same facts the server uses; or why it cannot be pressed yet.
    private (bool Can, string Text, Tone Tone) Readiness(TradeCase r)
    {
        var next = Item is { } chosen && chosen.State is "requested" or "received" ? chosen : r.ToInspect.FirstOrDefault();
        switch (mode)
        {
            case "receive":
                return r.Remote
                    ? (true, $"Vận đơn {Ui.Text(r.Inbound, "trackingNo")} chuyển sang đã tới cửa hàng. Bước tiếp: kiểm định từng máy và chụp ảnh tình trạng khi nhận.", Tone.Info)
                    : (true, $"{Kit.N(r.Items.Count)} máy vào khu thu cũ. Bước tiếp: kiểm định từng máy.", Tone.Info);
            case "inspect":
                if (next is null) return (false, "Mọi máy trong hồ sơ đã kiểm định.", Tone.Info);
                return (true, $"Mở phiếu kiểm định {next.Product}: tình trạng, pin, màn hình, iCloud" + (r.Remote ? ", và ảnh tình trạng khi nhận (bắt buộc với kiện gửi từ xa)." : ". Ảnh không bắt buộc với máy nhận tại quầy."), Tone.Info);
            case "quote":
                if (r.Items.Any(x => x.State is not ("completed" or "returned" or "exception") && !x.Inspected)) return (false, "Còn máy chưa kiểm định. Kho kiểm định xong mới báo giá được.", Tone.Warn);
                return (true, (r.State == "contact_pending" || r.LatestExpired ? $"Báo giá v{r.Version} đã hết hạn khi khách chưa chọn hết. " : "") + (role == "owner" ? "Bạn lập báo giá thì có hiệu lực ngay, khách chọn trên web." : "Báo giá trong giá trần có hiệu lực ngay; vượt giá trần thì chờ chủ cửa hàng duyệt."), Tone.Info);
            case "approve":
                {
                    var over = r.Items.Where(x => x.OfferVnd is { } v && (x.CapVnd is null || v > x.CapVnd)).ToList();
                    var why = over.Count == 0 ? "" : string.Join("; ", over.Select(x => x.CapVnd is { } c ? $"{x.Product} {Vnd(x.OfferVnd)}, trần {Vnd(c)}" : $"{x.Product} chưa có giá trần")) + ". ";
                    return (true, why + $"Duyệt thì khách thấy báo giá {Vnd(r.OfferTotal)} và chọn từng máy, {Deadline(r)}.", Tone.Info);
                }
            case "finalize":
                {
                    var credit = r.Items.Where(x => x.AwaitsCredit).ToList();
                    return (true, $"Cộng {Vnd(credit.Sum(x => x.OfferVnd ?? 0))} vào số dư mua hàng của khách cho {string.Join(", ", credit.Select(x => x.Product))}. Số dư dùng khi mua hàng, không đổi ra tiền mặt. Mỗi máy chỉ cấp một lần.", Tone.Info);
                }
            case "return":
                {
                    var back = r.Items.Where(x => x.AwaitsReturn).ToList();
                    return (true, $"{string.Join(", ", back.Select(x => x.Product))} rời khu thu cũ, trả cho khách tại quầy.", Tone.Info);
                }
            case "ship":
                return parcelChoice.Selected switch
                {
                    "in_transit" => (true, "Kiện gửi trả rời cửa hàng. Ghi khách đã nhận khi đơn vị vận chuyển báo giao xong.", Tone.Info),
                    "delivered" => (true, $"Khách đã nhận lại {string.Join(", ", r.Items.Where(x => x.AwaitsReturn).Select(x => x.Product))}. Hồ sơ kết thúc phần trả máy.", Tone.Info),
                    "exception" => (true, "Hồ sơ chuyển sang Ngoại lệ cho tới khi kiện có tin; sau đó chủ cửa hàng đóng ngoại lệ.", Tone.Warn),
                    _ => (false, "Chọn tình trạng kiện gửi trả.", Tone.Warn)
                };
            case "incident":
                return (true, $"Vận đơn {Ui.Text(Moving(r), "trackingNo")} ghi gặp sự cố, hồ sơ chuyển sang Ngoại lệ. Khi kiện có tin, cập nhật lại; chủ cửa hàng đóng ngoại lệ.", Tone.Warn);
            case "resume":
                return (true, "Vận đơn trở lại đang vận chuyển. Chủ cửa hàng đóng ngoại lệ để hồ sơ đi tiếp.", Tone.Info);
            case "resolve":
                return (true, "Hồ sơ trở lại bước đang làm trước sự cố.", Tone.Info);
        }
        return (false, "", Tone.Neutral);
    }
    private (string Text, Tone Tone) Settled(TradeCase r) => r.Queue switch
    {
        "intake" when r.State == "exception" => (r.ParcelTrouble ? "Vận đơn đang gặp sự cố. Nhân viên đơn hoặc kho cập nhật khi kiện có tin." : "Kiện đã có tin. Chờ chủ cửa hàng đóng ngoại lệ.", Tone.Warn),
        "intake" => (r.Remote ? $"Khách gửi kiện qua vận đơn {Ui.Text(r.Inbound, "trackingNo")} ({TradeLabels.Parcel(Ui.Text(r.Inbound, "state"), true)}). Kho xác nhận khi kiện tới." : "Khách chưa mang máy tới. Kho nhận máy tại quầy.", Tone.Info),
        "inspect" => ("Máy đã ở cửa hàng, chờ kho kiểm định" + (r.Remote ? " và chụp ảnh tình trạng." : "."), Tone.Info),
        "quote" when AwaitsOwner(r) => (role == "order_staff" ? $"Báo giá v{r.Version} vượt giá trần, chờ chủ cửa hàng duyệt. Khách chưa thấy báo giá." : $"Báo giá v{r.Version} chờ chủ cửa hàng duyệt.", Tone.Info),
        "quote" => (r.Items.Any(x => !x.Inspected) ? "Còn máy chưa kiểm định." : "Máy đã kiểm định, chờ nhân viên đơn hoặc chủ cửa hàng báo giá.", Tone.Info),
        "customer" => ($"Khách chọn đồng ý hoặc từ chối từng máy trên trang web, {Deadline(r)}. Hết hạn mà khách chưa chọn thì hồ sơ về Báo giá để liên hệ khách.", Tone.Info),
        "settle" when r.AwaitsCredit => ("Khách đã đồng ý. Chờ nhân viên đơn hoặc chủ cửa hàng cấp số dư.", Tone.Info),
        "settle" when r.AwaitsReturn && !r.Remote => ("Khách từ chối báo giá. Chờ kho trả lại máy tại quầy.", Tone.Info),
        "settle" when r.State == "exception" => (r.ParcelTrouble ? "Kiện gửi trả gặp sự cố. Nhân viên đơn hoặc kho cập nhật khi kiện có tin." : "Kiện đã có tin. Chờ chủ cửa hàng đóng ngoại lệ.", Tone.Warn),
        "settle" => ($"Khách từ chối báo giá. Kiện gửi trả {Ui.Text(r.Outbound, "trackingNo")}: {TradeLabels.Parcel(Ui.Text(r.Outbound, "state"), false)}.", Tone.Info),
        _ => (r.State == "completed" ? Money ? $"Đã cấp {Vnd(r.Items.Sum(x => x.CreditVnd ?? 0))} vào số dư mua hàng của khách." : "Đã cấp số dư mua hàng cho khách." : "Đã trả lại máy cho khách.", Tone.Good)
    };
    private void Evaluate()
    {
        if (shown is not { } r || act is null) return;
        var acting = mode.Length > 0;
        var (can, text, tone) = acting ? Readiness(r) : (false, "", Tone.Neutral);
        if (failedId == r.Id) (text, tone) = (failure, failureTone);
        else if (!acting) (text, tone) = Settled(r);
        preview.Footer.Notice.Show(text, tone);
        var target = Item is { State: "requested" or "received" } chosen ? chosen : r.ToInspect.FirstOrDefault();
        act.Text = act.AccessibleName = mode switch
        {
            "receive" => r.Remote ? "Xác nhận kiện đã đến" : $"Nhận {Kit.N(r.Items.Count)} máy",
            "inspect" => "Kiểm định " + (target?.Product ?? "máy"),
            "quote" => r.Quoted ? "Lập báo giá mới" : "Lập báo giá",
            "approve" => $"Duyệt báo giá v{r.Version}",
            "finalize" => "Cấp số dư " + (Money ? Vnd(r.Items.Where(x => x.AwaitsCredit).Sum(x => x.OfferVnd ?? 0)) : ""),
            "return" => r.Items.Count(x => x.AwaitsReturn) > 1 ? $"Trả {Kit.N(r.Items.Count(x => x.AwaitsReturn))} máy cho khách" : "Trả máy cho khách",
            "ship" => parcelChoice.Selected switch { "in_transit" => "Ghi đã gửi kiện", "delivered" => "Ghi khách đã nhận kiện", "exception" => "Báo sự cố vận đơn", _ => "Cập nhật kiện gửi trả" },
            "incident" => "Báo sự cố vận đơn",
            "resume" => "Kiện tiếp tục vận chuyển",
            "resolve" => "Đóng ngoại lệ",
            _ => "Ghi nhận"
        };
        act.AccessibleDescription = text;
        // The inputs lock before the button, so focus leaving the button never lands on a choice.
        foreach (Control c in decision.Controls) if (c is not Label) c.Enabled = !deciding;
        preview.Footer.Show(act, acting);
        act.Enabled = can && !deciding && ActiveForm is null;
        var staffRole = role is "order_staff" or "warehouse_staff";
        preview.Footer.Show(requote, Money && mode is "" or "approve" && (AwaitsOwner(r) || r.Queue == "customer") && !r.AwaitsCredit);
        requote.Enabled = !deciding && ActiveForm is null;
        preview.Footer.Show(incident, staffRole && mode is "" or "receive" && Moving(r).ValueKind == JsonValueKind.Object && r.State != "exception");
        incident.Enabled = !deciding;
        preview.Footer.Show(cancel, mode == "incident");
        cancel.Enabled = !deciding;
        preview.Footer.Show(showCustomer, Money && r.CustomerId.Length > 0 && (!acting || r.State == "contact_pending"));
        showCustomer.Enabled = !deciding;
        decision.Visible = Inline;
        // On a narrow page the button on the desk names the step that waits beside it.
        var next = (acting ? act.Text : "Xem diễn biến") + " ›";
        if (openCase.Text != next) { openCase.Text = openCase.AccessibleName = next; if (stacked) ArrangeDesk(); }
        parcelChoice.Visible = mode == "ship";
        Visibility();
        noteFrame.Visible = Inline;
        PinDecision();
        preview.Refit();
    }
    private void OpenDetail()
    {
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); }
        if (mode is "inspect" or "quote" or "finalize" && act.Visible && act.CanFocus) act.Focus();
        else if (mode == "ship" && parcelChoice.Visible && parcelChoice.Controls.Count > 0) parcelChoice.Controls[0].Focus();
        else if (decision.Visible && pNote.CanFocus) pNote.Focus();
        else if (sheets.FirstOrDefault(x => x.Key == itemId) is { CanFocus: true } sheet) sheet.Focus();
    }
    /// <summary>Selects one case, wherever it is, e.g. when opened from the overview or the warehouse home.</summary>
    internal async Task FocusAsync(string id)
    {
        if (all.All(x => x.Id != id)) await RefreshAsync();
        if (IsDisposed || all.FirstOrDefault(x => x.Id == id) is not { } r) return;
        state = r.Queue;
        if (Searching) search.Box.Clear();
        Summarise();
        Bind(id);
        strip.SelectKey(id, false);
        ShowRecord(r);
        if (stacked) detailOpen = true;
        Rearrange();
        strip.Focus();
        preview.Facts.ToTop();
        desk.ToTop();
    }

    // ------------------------------------------------------------------ commands
    private async Task ActAsync()
    {
        if (deciding || ActiveForm is not null || shown is not { } r || mode.Length == 0) return;
        if (mode == "inspect") { await InspectAsync(); return; }
        if (mode == "quote") { await QuoteAsync(); return; }
        sent = "";
        sentWarning = false;
        failedId = failure = "";
        var note = pNote.Text.Trim();
        void Refuse(string message, Control focus)
        {
            failedId = r.Id; failure = message; failureTone = Tone.Bad; Evaluate(); focus.Focus();
            if (!preview.Footer.EditorPinned) preview.Facts.Reveal(focus == pNote ? noteFrame : focus);
        }
        if (!Readiness(r).Can) { Evaluate(); return; }
        if (Inline && note.Length < 5) { Refuse("Nhập ghi chú từ 5 ký tự" + (picks.Visible ? ", hoặc chọn một ghi chú có sẵn." : "."), pNote); return; }
        var steps = new List<(string Command, Dictionary<string, object?> Input, string Name)>();
        switch (mode)
        {
            case "receive": steps.Add(("receive_trade_in", new() { ["requestId"] = r.Id, ["note"] = note }, "")); break;
            case "approve": steps.Add(("approve_trade_in_quote", new() { ["quoteId"] = Ui.Text(r.Latest, "id"), ["reason"] = note }, "")); break;
            case "finalize": foreach (var x in r.Items.Where(x => x.AwaitsCredit)) steps.Add(("finalize_trade_in", new() { ["itemId"] = x.Id, ["quoteItemId"] = x.QuoteItemId }, x.Product)); break;
            case "return": foreach (var x in r.Items.Where(x => x.AwaitsReturn)) steps.Add(("return_trade_in", new() { ["itemId"] = x.Id, ["note"] = note }, x.Product)); break;
            case "ship": steps.Add(("trade_in_shipment", new() { ["shipmentId"] = Ui.Text(r.Outbound, "id"), ["status"] = parcelChoice.Selected, ["note"] = note }, "")); break;
            case "incident": steps.Add(("trade_in_shipment", new() { ["shipmentId"] = Ui.Text(Moving(r), "id"), ["status"] = "exception", ["note"] = note }, "")); break;
            case "resume": steps.Add(("trade_in_shipment", new() { ["shipmentId"] = Ui.Text(r.Shipments.FirstOrDefault(x => Ui.Text(x, "state") == "exception"), "id"), ["status"] = "in_transit", ["note"] = note }, "")); break;
            case "resolve": steps.Add(("resolve_trade_in_exception", new() { ["requestId"] = r.Id, ["note"] = note }, "")); break;
        }
        if (steps.Count == 0) return;
        var who = Who(r);
        var action = mode;
        var choice = parcelChoice.Selected;
        var following = Following();
        var done = new List<string>();
        long credited = 0;
        var finished = false;
        deciding = true;
        Evaluate();
        using (Ui.Busy(act, "Đang ghi…"))
        {
            try
            {
                foreach (var (command, input, name) in steps)
                {
                    var result = await Api.CommandAsync(command, input, Api.PendingCommands.For(command, input));
                    Api.PendingCommands.Succeeded(command, input);
                    if (command == "finalize_trade_in") credited += TradeCase.Money(result, "creditVnd") ?? 0;
                    if (name.Length > 0) done.Add(name);
                }
                sent = action switch
                {
                    "receive" => $"{who}: đã {(r.Remote ? "nhận kiện" : "nhận máy")}. Hồ sơ chờ kho kiểm định.",
                    "approve" => $"{who}: đã duyệt báo giá v{r.Version}. Khách thấy báo giá trên web.",
                    "finalize" => $"{who}: đã cấp {(Money ? Vnd(credited) + " " : "")}số dư cho {string.Join(", ", done)}.",
                    "return" => $"{who}: đã trả lại {string.Join(", ", done)} cho khách.",
                    "ship" => choice switch { "in_transit" => $"{who}: đã ghi gửi kiện trả.", "delivered" => $"{who}: khách đã nhận kiện trả.", _ => $"{who}: đã báo sự cố vận đơn. Hồ sơ chuyển sang Ngoại lệ." },
                    "incident" => $"{who}: đã báo sự cố vận đơn. Hồ sơ chuyển sang Ngoại lệ.",
                    "resume" => $"{who}: kiện tiếp tục vận chuyển. Chờ chủ cửa hàng đóng ngoại lệ.",
                    _ => $"{who}: đã đóng ngoại lệ."
                };
                finished = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                var unknown = ex is HttpRequestException or OperationCanceledException;
                var partly = done.Count > 0 ? $"Đã ghi cho {string.Join(", ", done)}; " : "";
                if (ex is ApiException { Code: "STATE_CONFLICT" })
                {
                    deciding = false;
                    await RefreshAsync();
                    if (IsDisposed) return;
                    var now = all.FirstOrDefault(x => x.Id == r.Id);
                    var elsewhere = now is not null && (now.State != r.State || now.Version != r.Version || now.LatestApproved != r.LatestApproved || now.Items.Count(x => x.Credited) != r.Items.Count(x => x.Credited) + done.Count(_ => action == "finalize"));
                    // Say what moved: a new quote version keeps the same step, so naming the step alone would read as nothing changed.
                    string Moved(TradeCase n) => n.Version != r.Version ? $"báo giá vừa đổi sang v{n.Version}" : n.State != r.State ? $"hồ sơ vừa chuyển sang «{Step(n).Text}»"
                        : n.LatestApproved != r.LatestApproved ? $"báo giá v{n.Version} vừa được duyệt" : "số dư vừa được cấp";
                    sent = partly + (elsewhere ? $"{who}: {Moved(now!)} ở phiên khác nên chưa ghi gì thêm. Đang hiện hồ sơ hiện tại." : $"{who}: {Ui.Error(ex)} Danh sách vừa được làm mới.");
                    sentWarning = true;
                    if (now is null) { Status.ForeColor = Ui.Warning; Status.Text = sent; return; }
                    await FocusAsync(r.Id);
                    if (IsDisposed || shown?.Id != r.Id) return;
                    failedId = r.Id;
                    var moved = elsewhere ? Moved(now) : "";
                    failure = partly + (elsewhere ? char.ToUpperInvariant(moved[0]) + moved[1..] + " ở phiên khác nên chưa ghi gì thêm. " + (now.Version != r.Version ? "Xem giá mới trước khi làm tiếp." : "Đây là bước hiện tại của hồ sơ.") : Ui.Error(ex));
                    failureTone = Tone.Warn;
                    Evaluate();
                    return;
                }
                failedId = r.Id;
                failureTone = unknown ? Tone.Warn : Tone.Bad;
                failure = partly + (unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Bấm Làm mới để xem hồ sơ đã sang bước mới chưa. Bấm lại với cùng nội dung vẫn an toàn: máy chủ nhận ra yêu cầu cũ." : Ui.Error(ex) + (Inline ? " Nội dung đang nhập được giữ." : ""));
                Status.ForeColor = Ui.Warning;
                Status.Text = unknown ? $"{who}: chưa rõ kết quả. Bấm Làm mới để kiểm tra." : $"{who}: chưa ghi được. {Ui.Error(ex)}";
                if (done.Count > 0) { deciding = false; await RefreshAsync(); if (IsDisposed) return; await FocusAsync(r.Id); failedId = r.Id; Evaluate(); }
            }
            finally { deciding = false; if (!IsDisposed) Evaluate(); }
        }
        if (IsDisposed || !finished) return;
        await Settle(r.Id, following);
    }
    /// <summary>The request after the one chosen on the strip, else the one before it: where the strip goes once this
    /// one has moved to another step.</summary>
    private string? Following()
    {
        var keys = strip.Chips.Select(c => c.Key).ToList();
        var i = strip.Current is { } current ? keys.IndexOf(current.Key) : -1;
        return i < 0 ? null : i + 1 < keys.Count ? keys[i + 1] : i > 0 ? keys[i - 1] : null;
    }
    // After a step: stay on the case while it is still on the strip, else move on to the next one.
    private async Task Settle(string stay, string? following)
    {
        shown = null;
        await RefreshAsync();
        if (IsDisposed) return;
        if (strip.Chips.Any(c => c.Key == stay) && all.FirstOrDefault(x => x.Id == stay) is { } moved) { strip.SelectKey(stay, false); ShowRecord(moved); }
        else if (following is not null && strip.SelectKey(following, false) && strip.Current?.Source is TradeCase next) ShowRecord(next);
        strip.Focus();
    }
    private async Task InspectAsync()
    {
        if (shown is not { } r || ActiveForm is not null || deciding) return;
        var target = Item is { State: "requested" or "received" } chosen ? chosen : r.ToInspect.FirstOrDefault();
        if (target is null) return;
        var following = Following();
        if (!drafts.TryGetValue(target.Id, out var kept)) drafts[target.Id] = kept = [];
        using var form = new TradeInspectionForm(Api, r, target, kept);
        ActiveForm = form;
        Evaluate();
        DialogResult result;
        try { result = await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
        finally { ActiveForm = null; }
        if (IsDisposed) return;
        if (result != DialogResult.OK) { Evaluate(); act.Focus(); return; }
        drafts.Remove(target.Id);
        var left = r.ToInspect.Count(x => x.Id != target.Id);
        sent = $"{Who(r)}: đã ghi kiểm định {target.Product}" + (form.PhotoCount > 0 ? $" kèm {Kit.N(form.PhotoCount)} ảnh" : "") + (left > 0 ? $". Còn {Kit.N(left)} máy chờ kiểm định." : ". Hồ sơ chờ báo giá.");
        sentWarning = false;
        await Settle(r.Id, following);
    }
    private async Task QuoteAsync()
    {
        if (shown is not { } r || ActiveForm is not null || deciding || !Money) return;
        var following = Following();
        using var form = new TradeQuoteForm(Api, r, role, Who(r));
        ActiveForm = form;
        Evaluate();
        DialogResult result;
        try { result = await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
        finally { ActiveForm = null; }
        if (IsDisposed) return;
        if (result != DialogResult.OK) { Evaluate(); act.Focus(); return; }
        sent = $"{Who(r)}: đã lập báo giá v{form.Version} · {Vnd(form.Total)}. " + (form.NeedsOwner ? "Vượt giá trần nên chờ chủ cửa hàng duyệt." : "Khách thấy báo giá trên web.");
        sentWarning = false;
        await Settle(r.Id, following);
    }
    // What was just sent belongs to that moment: after a visit to another page it would be stale.
    protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); if (Parent is null) { sent = ""; sentWarning = false; } }
    internal override bool CanLeave() => !deciding && ActiveForm is null;
    internal override bool HasPendingWrite => deciding || ActiveForm is TradeInspectionForm { Busy: true } or TradeQuoteForm { Busy: true };
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == Keys.Escape && mode == "incident" && shown is { } r) { mode = ModeOf(r); ResetDecision(r); Evaluate(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed)
    {
        if (managed) disposing = true;
        base.Dispose(managed);
        if (!managed) return;
        foreach (var (image, _) in photos.Values) image?.Dispose();
        photos.Clear();
        foreach (var upload in drafts.Values.SelectMany(x => x)) upload.Preview?.Dispose();
        drafts.Clear();
    }
}
