using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

internal sealed record CountRequest(string Id, string LotId, string Sku, int Delta, string Reason, string Status, string RequestedBy, string DecidedBy, DateTimeOffset? Created, string DecisionNote = "", DateTimeOffset? Decided = null)
{
    internal bool IsDecided => Status is "approved" or "rejected";
    private const string Missing = "Số máy không thấy:", Found = "Số máy tìm lại:";
    internal string Change => StockCount.Signed(Delta);
    // The count form adds the serials it saw missing or found on their own line; the note is what the staff wrote.
    internal string Note => string.Join(" ", Reason.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith(Missing, StringComparison.Ordinal) && !x.StartsWith(Found, StringComparison.Ordinal)));
    internal IReadOnlyList<string> Serials => Reason.Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith(Missing, StringComparison.Ordinal) || x.StartsWith(Found, StringComparison.Ordinal))
        .SelectMany(x => x[(x.IndexOf(':') + 1)..].Split(',')).Select(x => x.Trim().TrimEnd('…')).Where(x => x.Length > 0).ToList();
    internal StockCount AsStockCount => new(Id, LotId, Delta, Reason, Status, Created);
    internal static CountRequest Read(JsonElement row) => new(Ui.Text(row, "id"), Ui.Text(row, "lot_id"), Ui.Text(row, "sku"), Kit.Int(row, "quantity_delta"), Ui.Text(row, "reason"), Ui.Text(row, "status"), Ui.Text(row, "requested_by"), Ui.Text(row, "approved_by"), Kit.When(row, "created_at"),
        Ui.Text(row, "decision_note").Trim(), Kit.When(row, "decided_at"));
}

/// <summary>The owner's decision on a count: who decided, when, and the note, tinted by the outcome.</summary>
internal sealed class DecisionCard : Control
{
    private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    private string heading = "", note = "";
    private Tone tone = Tone.Neutral;
    private bool missing;
    internal DecisionCard() { Name = "countDecisionNote"; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.StaticText; }
    internal string Heading => heading;
    internal string Note => note;
    internal bool Missing => missing;
    internal void Set(string title, string text, Tone kind, bool absent) { heading = title; note = text; tone = kind; missing = absent; AccessibleName = title + ". " + text; Invalidate(); }
    private int Inner(int width) => Math.Max(40, width - this.S(30));
    private int NoteHeight(int width, int lines) => Math.Min(TextRenderer.MeasureText(note.Length == 0 ? " " : note, Kit.Body, new Size(Inner(width), 0), Wrap).Height, TextRenderer.MeasureText("Ag", Kit.Body).Height * lines);
    internal int Measure(int width, int lines = 6) => this.S(10) + this.S(20) + this.S(4) + NoteHeight(width, lines) + this.S(12);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (heading.Length == 0) return; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var shape = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10))) using (var fill = new SolidBrush(Kit.Back(tone))) g.FillPath(fill, shape);
        using (var bar = new SolidBrush(Kit.Ink(tone))) g.FillRectangle(bar, 0, this.S(10), this.S(3), Height - this.S(20));
        var left = this.S(16);
        Kit.Draw(g, heading, Kit.SmallStrong, new Rectangle(left, this.S(10), Inner(Width), this.S(20)), Kit.Ink(tone));
        TextRenderer.DrawText(g, note, Kit.Body, new Rectangle(left, this.S(34), Inner(Width), Height - this.S(40)), missing ? Ui.Muted : Ui.Ink, Wrap | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Two or three large figures side by side, e.g. stock now, difference, stock after the decision.</summary>
internal sealed class CountFigures : Control
{
    private static readonly Font Big = new("Segoe UI Semibold", 20f), Medium = new("Segoe UI Semibold", 15f);
    private (string Caption, string Value, Color Color)[] parts = [];
    internal CountFigures() { Name = "countFigures"; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.StaticText; }
    internal IReadOnlyList<string> Values => parts.Select(x => x.Value).ToList();
    internal void Set(params (string Caption, string Value, Color Color)[] values) { parts = values; AccessibleName = string.Join(", ", values.Select(x => x.Caption + " " + x.Value)); Invalidate(); }
    // One size for every figure, the largest that lets the widest of them show whole, so money reads in a narrow panel.
    private Font Fit(Graphics g, Font first, int width)
    {
        foreach (var font in new[] { Big, Medium, Kit.Section, Kit.Strong })
            if (font.Size <= first.Size && parts.All(x => TextRenderer.MeasureText(g, x.Value, font, Size.Empty, TextFormatFlags.NoPrefix).Width <= width)) return font;
        return Kit.Strong;
    }
    private static string Shorten(string caption) => caption switch { "Trong lô hiện tại" => "Hiện tại", "Sau khi duyệt" => "Sau duyệt", "Đã điều chỉnh" => "Đã áp", "Đề nghị, không áp" => "Không áp", "Khách đã trả" => "Đã trả", "Còn hoàn" => "Còn", _ => caption };
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (parts.Length == 0) return; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var shape = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10))) using (var fill = new SolidBrush(Ui.Paper)) g.FillPath(fill, shape);
        var cell = Width / (float)parts.Length;
        using var line = new Pen(Ui.Line);
        if (Height < this.S(56))
        {
            // One line: caption then figure. Equal thirds would leave "0 ₫" with room to spare while a long amount runs
            // into the divider, so each part takes the room its words need and the rest is shared out; the figure font
            // gives way first.
            var labels = parts.Select(x => Shorten(x.Caption)).ToArray();
            var captions = labels.Select(x => TextRenderer.MeasureText(g, x, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width).ToArray();
            int[] Figures(Font font) => parts.Select(x => TextRenderer.MeasureText(g, x.Value, font, Size.Empty, TextFormatFlags.NoPrefix).Width).ToArray();
            var rowFont = new[] { Kit.Section, Kit.Strong, Kit.SmallStrong }.FirstOrDefault(font => captions.Sum() + Figures(font).Sum() + parts.Length * this.S(4 + 16) <= Width);
            if (rowFont is null)
            {
                // Long captions ("Đơn đã thu / 530.000 ₫") leave no room beside the figure even at the smallest size, so
                // each part puts its caption over its figure, centred, rather than running into the next part.
                var inner = (int)cell - this.S(8);
                var valueFont = new[] { Kit.Strong, Kit.SmallStrong }.FirstOrDefault(font => parts.All(x => TextRenderer.MeasureText(g, x.Value, font, Size.Empty, TextFormatFlags.NoPrefix).Width <= inner)) ?? Kit.SmallStrong;
                var top = Math.Max(0, (Height - this.S(18 + 20)) / 2);
                for (var i = 0; i < parts.Length; i++)
                {
                    var left = (int)(cell * i);
                    if (i > 0) g.DrawLine(line, left, this.S(8), left, Height - this.S(8));
                    Kit.Draw(g, parts[i].Caption, Kit.Small, new Rectangle(left + this.S(4), top, inner, this.S(18)), Ui.Muted, TextFormatFlags.HorizontalCenter);
                    Kit.Draw(g, parts[i].Value, valueFont, new Rectangle(left + this.S(4), top + this.S(18), inner, this.S(20)), parts[i].Color, TextFormatFlags.HorizontalCenter);
                }
                return;
            }
            var figures = Figures(rowFont);
            var needs = captions.Zip(figures, (caption, figure) => caption + this.S(4) + figure).ToArray();
            var spare = Math.Max(0, Width - needs.Sum()) / parts.Length;
            for (int i = 0, left = 0; i < parts.Length; left += needs[i] + spare, i++)
            {
                if (i > 0) g.DrawLine(line, left, this.S(10), left, Height - this.S(10));
                var x = left + Math.Max(this.S(6), (i == parts.Length - 1 ? Width - left - needs[i] : spare) / 2);
                Kit.Draw(g, labels[i], Kit.Small, new Rectangle(x, 0, captions[i], Height), Ui.Muted, TextFormatFlags.VerticalCenter);
                Kit.Draw(g, parts[i].Value, rowFont, new Rectangle(x + captions[i] + this.S(4), 0, figures[i] + this.S(2), Height), parts[i].Color, TextFormatFlags.VerticalCenter);
            }
            return;
        }
        for (var i = 0; i < parts.Length; i++)
        {
            var left = (int)(cell * i);
            if (i > 0) g.DrawLine(line, left, this.S(14), left, Height - this.S(14));
            var small = Height < this.S(76);
            Kit.Draw(g, parts[i].Caption, Kit.Small, new Rectangle(left + this.S(6), this.S(small ? 6 : 10), (int)cell - this.S(12), this.S(20)), Ui.Muted, TextFormatFlags.HorizontalCenter);
            Kit.Draw(g, parts[i].Value, Fit(g, small ? Medium : Big, (int)cell - this.S(8)), new Rectangle(left + this.S(4), this.S(small ? 26 : 32), (int)cell - this.S(8), this.S(small ? 32 : 40)), parts[i].Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

// Kiểm kê & điều chỉnh: the owner reads each count beside its lot and decides in place;
// the warehouse follows what it sent and counts a lot again from here.
//
// Each request is a card that sets the book against the count (D48): two bars on the card's own scale, the book in
// blue and the count in wine, the difference in words at the end. The decision stays beside the cards, where the
// note, the devices to pick and the reason a decision is blocked have room.
internal sealed class StockCountsView : WorkspacePage
{
    private static readonly (string State, string Title, string Short)[] Queues = [("requested", "Chờ duyệt", "Chờ duyệt"), ("approved", "Đã duyệt", "Đã duyệt"), ("rejected", "Đã từ chối", "Từ chối")];
    /// <summary>The book and the count on a card; the pair checked in Hoàn tiền (D43).</summary>
    internal static Color BookInk => LedgerPaint.Refunded;
    internal static Color CountInk => LedgerPaint.Owed;
    private readonly Actor actor;
    private readonly bool owner;
    private readonly Action<string> navigate;
    private readonly Action<string, string> openLot;
    private readonly SegmentTabs steps = new() { Name = "countQueues", AccessibleName = "Nhóm phiếu kiểm kê" };
    private readonly Card listCard = new() { Name = "countList" };
    private readonly SearchField search = new("countSearch", "Tìm sản phẩm, SKU, lô");
    private readonly FixedHost searchHost;
    private readonly ProgressBoard board = new("countRequests", "Phiếu kiểm kê");
    private readonly EmptyPanel empty = new("countEmpty");
    private readonly SidePanel preview = new("countPreview");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted), pWhen = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label pLot = Kit.Text("", Kit.Small, Ui.Muted), pReasonTitle = Kit.Text("Lý do của kho", Kit.Strong), pReason = Kit.Text("", Kit.Body);
    private readonly Label pUnitsTitle = Kit.Text("", Kit.Strong), pUnitsNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag pState = new("countState");
    private readonly StepStrip pSteps = new();
    private readonly CountFigures pFigures = new();
    private readonly DecisionCard pDecision = new();
    private readonly KitGrid pUnits = new("countUnits", "Số máy của lô", headers: false, openOnClick: true, height: 40) { Flush = true };
    private readonly FlowLayoutPanel pPicks = new() { Name = "decisionPicks", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty };
    private readonly TextBox pNote = new() { Name = "decisionNote", AccessibleName = "Ghi chú quyết định, bắt buộc", PlaceholderText = "Ghi chú quyết định (bắt buộc)", Multiline = true, AcceptsReturn = false, MaxLength = 1500, Font = Kit.Body };
    private readonly Control pNoteFrame;
    private readonly Panel decision = new() { Name = "countDecision", BackColor = Ui.Surface };
    private readonly Button approve, reject, recount, showLot;
    private List<CountRequest> all = [];
    private Dictionary<string, StockLot> lots = [];
    private Dictionary<string, string> names = [], people = [];
    private List<StockUnit> units = [];
    private readonly HashSet<string> picked = [];
    private CountRequest? shown;
    private string state = "", sent = "";
    private bool sentWarning;
    private bool truncated, deciding, detailOpen, stacked, disposing;

    internal string ActiveQueue => state;
    internal string? SelectedId => board.SelectedKey;
    internal bool DetailOpen => detailOpen;
    internal CountRequest? Shown => shown;
    internal StockCountForm? ActiveCount { get; private set; }

    internal StockCountsView(ApiClient api, Actor actor, Action<string> navigate, Action<string, string> openLot) : base(api, "Kiểm kê & điều chỉnh")
    {
        this.actor = actor;
        this.navigate = navigate;
        this.openLot = openLot;
        owner = actor.Role == "owner";
        Subtitle = owner ? "Đối chiếu số đếm với tồn của lô, rồi duyệt hoặc từ chối ngay tại đây." : "Theo dõi phiếu đã gửi. Chủ cửa hàng duyệt thì tồn mới thay đổi.";
        if (!owner) AddAction(Ui.Button("Kiểm kê lô khác", (_, _) => navigate("inventory"), true)).Name = "countAnotherLot";
        else { var stock = AddAction(Ui.Button("Kho && thiết bị", (_, _) => navigate("inventory"))); stock.Name = "openInventory"; stock.AccessibleName = "Kho & thiết bị"; }
        searchHost = AddAction(new FixedHost(search, 280, 38, share: .22f) { Name = "countSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, title, _) in Queues) steps.Add(key, title).Spoken = title;
        steps.Changed += Select;
        search.Box.SizeChanged += (_, _) => FitHint();

        board.Picked += x =>
        {
            ShowRecord(x as CountRequest);
            if (stacked && board.ByMouse) { detailOpen = true; Rearrange(); }
        };
        board.Opened += _ => OpenDetail();
        search.Box.TextChanged += (_, _) => Bind();
        search.Submitted += () => { if (board.Cards.Count > 0) board.Focus(); };
        listCard.Controls.AddRange([board, empty]);
        listCard.Layout += (_, _) => ArrangeList();

        pUnits.AddColumn("Pick", "", 10, 40, sortable: false);
        pUnits.AddColumn("Serial", "", 55, 140, sortable: false);
        pUnits.AddColumn("State", "", 35, 110, true, false);
        pUnits.RowOpened += x => Toggle((StockUnit)x);
        foreach (var label in new[] { pName, pReason, pUnitsNote }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        pFigures.BackColor = pState.BackColor = Ui.Surface;
        // Short labels; each fills a complete note the owner can still edit.
        foreach (var (label, text) in new[] { ("Đồng ý", "Đã đối chiếu số đếm, đồng ý điều chỉnh."), ("Cần đếm lại", "Chưa khớp, cần kho đếm lại lô này."), ("Sai lô / số máy", "Sai lô hoặc sai số máy, kho gửi lại phiếu khác.") })
        {
            var pick = Kit.Plain(label, "Ghi chú nhanh: " + text, (_, _) => { pNote.Text = text; pNote.Focus(); pNote.SelectionStart = pNote.TextLength; });
            pick.Name = "decisionPick";
            pick.Font = Kit.Small;
            pick.Margin = new Padding(0, 0, this.S(6), 0);
            pick.Size = new Size(Kit.Fit(pick).Width, this.S(32));
            pPicks.Controls.Add(pick);
        }
        pNoteFrame = Ui.FrameInput(pNote);
        pNoteFrame.Dock = DockStyle.None;
        pNote.TextChanged += (_, _) => Evaluate();
        // The note and the two decisions stay pinned together; the facts above scroll.
        decision.Controls.AddRange([pPicks, pNoteFrame]);
        decision.Visible = false;
        preview.Footer.SetEditor(decision, ArrangeDecision);
        preview.Facts.Body.Controls.AddRange([pName, pIdentity, pWhen, pState, pSteps, pDecision, pFigures, pLot, pReasonTitle, pReason, pUnitsTitle, pUnits, pUnitsNote]);
        preview.Body = ArrangePreview;
        reject = preview.Footer.Add(Ui.Button("Từ chối", async (_, _) => await DecideAsync(false)));
        reject.Name = "rejectCount";
        approve = preview.Footer.Add(Ui.Button("Duyệt", async (_, _) => await DecideAsync(true), true));
        approve.Name = "approveCount";
        recount = preview.Footer.Add(Ui.Button("Đếm lại lô này", async (_, _) => await RecountAsync(), true));
        recount.Name = "recountLot";
        showLot = preview.Footer.Add(Ui.Button("Xem lô trong Kho", (_, _) => { if (shown is { } r && lots.GetValueOrDefault(r.LotId) is { } lot) openLot(lot.VariantId, lot.Id); }));
        showLot.Name = "showCountLot";
        preview.ShowEmpty("Chưa chọn phiếu", "Chọn một phiếu để xem số đếm, tồn của lô và lý do.");
        preview.SetBackText("← Phiếu kiểm kê");
        preview.BackRequested += () => { detailOpen = false; Rearrange(); board.Focus(); };
        Controls.AddRange([steps, listCard, preview]);
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        FitHint();
        var gap = this.S(Compact ? 8 : 12);
        stacked = this.Logical(area.Width) < 860;
        // The groups lead both the cards and the request beside them, so they take the whole width; a narrow window
        // reading one request gives all of it to the request.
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
        var height = Math.Max(this.S(120), area.Bottom - y);
        var side = this.S(this.Logical(area.Width) < 1100 ? 380 : 460);
        listCard.Visible = top;
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        listCard.SetBounds(area.Left, y, stacked ? area.Width : area.Width - side - gap, height);
        preview.SetBounds(stacked ? area.Left : area.Right - side, stacked ? area.Top : y, stacked ? area.Width : side, stacked ? area.Height : height);
        PinDecision();
    }
    // The hint names everything a search reads while it fits whole; a narrower box keeps the one word that matters.
    private void FitHint()
    {
        const string whole = "Tìm sản phẩm, SKU, lô";
        var room = search.Box.ClientSize.Width - this.S(4);
        var hint = new[] { whole, "Tìm" }.First(x => x == "Tìm" || TextRenderer.MeasureText(x, search.Box.Font).Width <= room);
        if (search.Box.PlaceholderText != hint) search.Box.PlaceholderText = hint;
    }
    // The group names stay whole while they fit, else the short ones; the full name is still said aloud.
    private void FitSteps(int width)
    {
        foreach (var segment in steps.Items) segment.Text = Queues.First(q => q.State == segment.Key).Title;
        if (steps.PreferredWidth <= width) return;
        foreach (var segment in steps.Items) segment.Text = Queues.First(q => q.State == segment.Key).Short;
    }
    private void ArrangeList()
    {
        var header = this.S(48);
        var inner = new Rectangle(this.S(2), header, listCard.Width - this.S(4), Math.Max(0, listCard.Height - header - this.S(4)));
        board.Bounds = empty.Bounds = inner;
    }
    private int ArrangePreview(int width)
    {
        if (shown is not { } r) return 0;
        var flow = new SidePanel.Flow(preview, width, 10);
        var lot = lots.GetValueOrDefault(r.LotId);
        var held = lot is { Reserved: > 0 };
        var units = (pUnits.Rows.Count > 0 ? Math.Min(5, pUnits.Rows.Count) * this.S(40) + this.S(4) : 0) + (pUnitsTitle.Text.Length > 0 ? this.S(24) : 0) + (pUnitsNote.Text.Length > 0 ? flow.Wrap(pUnitsNote, 3) + this.S(12) : 0);
        // Most room: steps too. Less: without steps. Short panel: figures on one line, the reason first,
        // who and when after it, and the lot line only when goods held for orders limit the decision.
        // A decided request leads with the owner's decision: for the warehouse it says why, and what to do next.
        var ruling = r.IsDecided ? pDecision.Measure(flow.Width) + this.S(10) : 0;
        var core = flow.Wrap(pName, 2) + flow.Wrap(pReason, 6) + units + ruling + this.S(22 + 6 + 26 + 6 + 84 + 4 + 22 + 10 + 22 + 2 + 12 + 10);
        var tight = core > preview.Facts.Height;
        var steps = !tight && core + this.S(64) <= preview.Facts.Height;
        var reason = r.Note.Length > 0 ? r.Note : "Kho không ghi lý do.";
        pReason.Text = tight ? "Lý do: " + reason : reason;
        flow.Put(pName, true, flow.Wrap(pName, 2), 0);
        flow.Put(pIdentity, true, this.S(22), tight ? 4 : 6);
        if (!tight) flow.Pair(pWhen, pState, Math.Min(flow.Width / 2, pState.Measure()), this.S(26), 6);
        flow.Put(pSteps, steps, this.S(54), 10);
        flow.Put(pDecision, r.IsDecided, ruling - this.S(10), 10);
        flow.Put(pFigures, true, this.S(tight ? 40 : 84), tight ? 8 : 4);
        flow.Put(pLot, lot is not null && (!tight || held), this.S(22), 10);
        flow.Put(pReasonTitle, !tight, this.S(22), 2);
        flow.Put(pReason, true, flow.Wrap(pReason, 6), tight ? 8 : 12);
        flow.Put(pUnitsTitle, pUnitsTitle.Text.Length > 0, this.S(22), 2);
        flow.Put(pUnits, pUnits.Rows.Count > 0, Math.Min(5, Math.Max(1, pUnits.Rows.Count)) * this.S(40) + 2, 2);
        flow.Put(pUnitsNote, pUnitsNote.Text.Length > 0, flow.Wrap(pUnitsNote, 3), 12);
        if (!preview.Footer.EditorPinned && decision.Visible) { var high = ArrangeDecision(flow.Width); flow.Put(decision, true, high, 10); }
        if (tight)
        {
            flow.Pair(pWhen, pState, Math.Min(flow.Width / 2, pState.Measure()), this.S(26), 6);
            if (lot is not null && !held) flow.Put(pLot, true, this.S(22), 10);
        }
        return flow.Y;
    }
    // The note stays beside the buttons unless that leaves the request itself too little room.
    private void PinDecision()
    {
        if (preview.Height < 60) return;
        preview.Footer.EditorPinned = true;
        var pin = preview.Footer.Place(Math.Max(60, preview.Width - 2), false) <= preview.Height * .55;
        preview.Footer.EditorPinned = pin;
        var home = pin ? (Control)preview.Footer : preview.Facts.Body;
        if (decision.Parent != home) decision.Parent = home;
    }
    private int ArrangeDecision(int width)
    {
        pPicks.MaximumSize = new Size(width, 0);
        var picks = pPicks.GetPreferredSize(new Size(width, 0)).Height;
        pPicks.SetBounds(0, 0, width, picks);
        pNoteFrame.SetBounds(0, picks + this.S(6), width, this.S(50));
        return picks + this.S(56);
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            var waiting = Kit.AllRows(Api, "stock_adjustments", "requested", 10, token);
            var recent = Kit.AllRows(Api, "stock_adjustments", "", 5, token, x => cut = x);
            var lotRows = Kit.AllRows(Api, "inventory", "", 10, token);
            var catalogue = Kit.AllRows(Api, "catalogue", "", 10, token);
            var lookups = Api.GetAsync<JsonElement>("api/admin/lookups", token);
            await Task.WhenAll(waiting, recent, lotRows, catalogue, lookups);
            return (rows: (await waiting).Concat(await recent).ToList(), lots: await lotRows, catalogue: await catalogue, lookups: await lookups, cut);
        }, data =>
        {
            truncated = data.cut;
            all = data.rows.Select(CountRequest.Read).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            lots = data.lots.Select(x => new StockLot(Ui.Text(x, "id"), Ui.Text(x, "variant_id"), Ui.Text(x, "sku"), Kit.When(x, "received_at"), Kit.Int(x, "qty_on_hand"), Kit.Int(x, "qty_reserved"), Kit.Int(x, "quarantine"), Ui.Text(x, "unit_cost_vnd"))).DistinctBy(x => x.Id).ToDictionary(x => x.Id);
            names = data.catalogue.Where(x => Ui.Text(x, "name").Length > 0).DistinctBy(x => Ui.Text(x, "variant_id")).ToDictionary(x => Ui.Text(x, "variant_id"), x => Ui.Text(x, "name"));
            units = Ui.Rows(data.lookups, "inventoryUnits").Select(x => new StockUnit(Ui.Text(x, "id"), Ui.Text(x, "name"), Ui.Text(x, "custody_status"), Ui.Text(x, "condition_status"), Ui.Text(x, "lotId"), Ui.Text(x, "variantId"))).ToList();
            people = Ui.Rows(data.lookups, "staff").ToDictionary(x => Ui.Text(x, "id"), x => Ui.Text(x, "name"));
            if (state.Length == 0) state = all.Any(x => x.Status == "requested") || !all.Any() ? "requested" : all.OrderByDescending(x => x.Created).First().Status;
            Summarise();
            Bind();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được phiếu kiểm kê", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
    }
    private void Summarise()
    {
        foreach (var (key, _, _) in Queues)
        {
            var rows = all.Where(x => x.Status == key).ToList();
            steps.SetCount(key, rows.Count, truncated && key != "requested");
            // The dot marks the owner's work: requests waiting for a decision.
            steps.SetMark(key, key == "requested" && owner && rows.Count > 0);
        }
        steps.Select(state, false);
    }
    private string NameOf(CountRequest r) => lots.GetValueOrDefault(r.LotId) is { } lot && names.GetValueOrDefault(lot.VariantId) is { Length: > 0 } name ? name : r.Sku;
    private string LotCode(CountRequest r) => "Lô " + Kit.ShortId(r.LotId);
    private string Person(string id, string fallback) => id.Length == 0 ? "" : id == actor.Id ? "Bạn" : people.GetValueOrDefault(id) is { Length: > 0 } name ? name : fallback;
    private bool Serialized(CountRequest r) => units.Any(x => x.LotId == r.LotId);
    // Hour and day for this year's decisions, the full date for older ones; Vietnam time like the rest of the admin.
    private static string Stamp(DateTimeOffset at) { var local = at.ToOffset(TimeSpan.FromHours(7)); return local.Year == DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year ? local.ToString("HH:mm dd/MM") : local.ToString("dd/MM/yyyy"); }

    private void Select(string key)
    {
        if (deciding) { steps.Select(state, false); return; }
        sent = "";
        sentWarning = false;
        state = key;
        search.Box.Clear();
        detailOpen = false;
        Summarise();
        Bind();
        Rearrange();
        if (!IsDisposed && board.Cards.Count > 0) board.Focus();
    }
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
    }
    private void Bind(string? select = null)
    {
        if (disposing || state.Length == 0) return;
        var q = search.Box.Text.Trim();
        var rows = all.Where(x => x.Status == state && (q.Length == 0 || new[] { NameOf(x), x.Sku, LotCode(x), x.Reason, x.DecisionNote }.Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase))));
        // Oldest request first while it waits; latest decision first once decided.
        var waiting = state == "requested";
        var visible = (waiting ? rows.OrderBy(x => x.Created) : rows.OrderByDescending(x => x.Decided ?? x.Created)).ToList();
        empty.Visible = false;
        board.Fill(visible.Select(Card).ToList(), select ?? board.SelectedKey);
        var title = Queues.First(x => x.State == state).Title;
        listCard.Title = title;
        var less = visible.Where(x => x.Delta < 0).Sum(x => x.Delta);
        var more = visible.Where(x => x.Delta > 0).Sum(x => x.Delta);
        var effect = string.Join(" · ", new[] { less < 0 ? "thiếu " + Kit.N(-less) : "", more > 0 ? "thừa " + Kit.N(more) : "" }.Where(x => x.Length > 0));
        listCard.SetPill(Kit.N(visible.Count) + " phiếu" + (state == "requested" && effect.Length > 0 ? " · " + effect : ""), state == "requested" && visible.Count > 0 ? Tone.Accent : Tone.Neutral);
        if (visible.Count == 0)
        {
            if (q.Length > 0) ShowEmpty("Không có phiếu phù hợp", "Từ khóa chỉ tìm trong nhóm đang mở.", "Xóa từ khóa", () => search.Box.Clear());
            else if (state == "requested" && all.Any()) ShowEmpty("Không còn phiếu chờ duyệt", owner ? "Phiếu kho gửi sẽ xuất hiện tại đây." : "Phiếu bạn gửi sẽ chờ ở đây tới khi chủ cửa hàng quyết định.", owner ? "Xem phiếu đã duyệt" : "Kiểm kê một lô", owner ? () => Select("approved") : () => navigate("inventory"));
            else if (state == "requested") ShowEmpty("Chưa có phiếu kiểm kê", owner ? "Kho gửi đề nghị từ Kho & thiết bị. Phiếu sẽ chờ bạn duyệt tại đây." : "Chọn một lô trong Kho & thiết bị, nhập số đếm được và gửi.", owner ? "" : "Kiểm kê một lô", owner ? null : () => navigate("inventory"));
            else ShowEmpty("Chưa có phiếu " + title.ToLowerInvariant(), "Phiếu sẽ xuất hiện tại đây sau khi chủ cửa hàng quyết định.");
            ShowRecord(null);
        }
        else if (board.SelectedSource is CountRequest current) ShowRecord(current);
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; ArrangeList(); return; }
        Status.ForeColor = Ui.Muted;
        Status.Text = $"{Kit.N(visible.Count)} phiếu" + (state == "requested" ? ", chờ lâu nhất ở trên" : ", mới nhất ở trên") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn phiếu cũ chưa tải" : "") + " · ↑↓ chọn phiếu · Enter mở · Ctrl+F tìm · F5 làm mới";
        ArrangeList();
    }

    // A card: what was counted and where, then the book against the count. While it waits, two bars on the card's own
    // scale (the larger of the two) show how far apart they are, and the last line gives the warehouse's reason; once
    // decided, the card gives the change and the owner's note.
    private ProgressCard Card(CountRequest x)
    {
        var lot = lots.GetValueOrDefault(x.LotId);
        var waiting = x.Status == "requested";
        var sub = x.Sku + " · " + LotCode(x) + (x.Serials.Count > 0 ? " · " + Kit.N(x.Serials.Count) + " số máy" : "");
        var ink = x.Delta < 0 ? Ui.Danger : Ui.Success;
        var lines = new List<ProgressLine>();
        var (pill, tone) = ("", Tone.Neutral);
        if (waiting && lot is not null)
        {
            var book = lot.OnHand;
            var count = Math.Max(0, lot.OnHand + x.Delta);
            var scale = Math.Max(1, Math.Max(book, count));
            lines.Add(new ProgressLine("Sổ", scale, book, Kit.N(book), Ui.Ink, true, "", BookInk));
            lines.Add(new ProgressLine("Đếm", scale, count, $"{Kit.N(count)} · lệch {x.Change}", ink, true, "", CountInk));
            // D139: a lot that does not hold what is taken off is short; only a lot that still does can be held up by orders.
            if (lot.OnHand + x.Delta < 0) (pill, tone) = ("Lô không đủ hàng", Tone.Bad);
            else if (lot.OnHand + x.Delta < lot.Reserved) (pill, tone) = ("Vướng hàng giữ cho đơn", Tone.Bad);
        }
        else lines.Add(new ProgressLine(waiting ? "Chênh lệch" : x.Status == "approved" ? "Đã điều chỉnh" : "Đề nghị, không áp", 0, 0, x.Change, waiting || x.Status == "approved" ? ink : Ui.Muted, false, ""));
        var (corner, cornerSub) = waiting ? (Kit.Waiting(x.Created) is var age && age == "vừa xong" ? "Vừa gửi" : "Chờ " + age, Person(x.RequestedBy, "Nhân viên kho")) : (x.Decided is null ? "—" : Stamp(x.Decided.Value), Person(x.DecidedBy, "Chủ cửa hàng"));
        var more = waiting ? "Lý do: " + (x.Note.Length > 0 ? x.Note : "không ghi lý do") : "Ghi chú: " + (x.DecisionNote.Length > 0 ? x.DecisionNote : "—");
        return new ProgressCard(x.Id, x, NameOf(x), pill, tone, corner, sub, cornerSub, lines, more, true);
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(CountRequest? r)
    {
        if (disposing) return;
        if (r is null) { shown = null; preview.ShowEmpty("Chưa chọn phiếu", "Chọn một phiếu để xem số đếm, tồn của lô và lý do."); return; }
        var changed = shown?.Id != r.Id;
        shown = r;
        var lot = lots.GetValueOrDefault(r.LotId);
        pName.Text = NameOf(r);
        pIdentity.Text = $"SKU {r.Sku} · {LotCode(r)}" + (lot is null ? "" : " · nhận " + Kit.Day(lot.Received));
        pWhen.Text = $"Gửi {Kit.Moment(r.Created)} · {Person(r.RequestedBy, "Nhân viên kho")}";
        var (label, tone) = r.Status switch { "requested" => ("Chờ duyệt", Tone.Accent), "approved" => ("Đã duyệt", Tone.Good), "rejected" => ("Đã từ chối", Tone.Bad), _ => (r.Status, Tone.Neutral) };
        pState.Set(label, tone);
        pSteps.Set(r.Status switch { "requested" => 1, "approved" => 2, "rejected" => 1, _ => -1 }, r.Status switch { "approved" => Tone.Good, "rejected" => Tone.Bad, _ => Tone.Accent },
            "Kho đếm và gửi", r.Status == "rejected" ? "Chủ cửa hàng từ chối" : "Chủ cửa hàng duyệt", "Cập nhật tồn");
        var color = r.Delta < 0 ? Ui.Danger : Ui.Success;
        if (lot is null) pFigures.Set(("Chênh lệch", r.Change, color));
        else if (r.Status == "requested")
        {
            var after = lot.OnHand + r.Delta;
            pFigures.Set(("Trong lô hiện tại", Kit.N(lot.OnHand), Ui.Ink), ("Chênh lệch", r.Change, color), ("Sau khi duyệt", Kit.N(after), after < lot.Reserved ? Ui.Danger : Ui.Ink));
        }
        else pFigures.Set((r.Status == "approved" ? "Đã điều chỉnh" : "Đề nghị, không áp", r.Change, r.Status == "approved" ? color : Ui.Muted), ("Trong lô hiện tại", Kit.N(lot.OnHand), Ui.Ink));
        if (lot is not null) pLot.Text = $"Trong lô: có thể bán {Kit.N(Math.Max(0, lot.OnHand - lot.Reserved))} · đang giữ cho đơn {Kit.N(lot.Reserved)} · chờ kiểm tra {Kit.N(lot.Quarantine)}";
        pLot.ForeColor = lot is not null && lot.Reserved > 0 ? Ui.Ink : Ui.Muted;
        pReason.Text = r.Note.Length > 0 ? r.Note : "Kho không ghi lý do.";
        if (r.IsDecided)
        {
            var who = Person(r.DecidedBy, "Chủ cửa hàng");
            var heading = (who.Length > 0 ? who : "Chủ cửa hàng") + (r.Status == "approved" ? " đã duyệt" : " đã từ chối") + (r.Decided is { } at ? " · " + Kit.Moment(at) : "");
            pDecision.Set(heading, r.DecisionNote.Length > 0 ? r.DecisionNote : "Phiếu cũ, quyết định trước khi hệ thống lưu ghi chú.", r.Status == "approved" ? Tone.Good : Tone.Bad, r.DecisionNote.Length == 0);
        }
        if (changed) { picked.Clear(); pNote.Clear(); }
        FillUnits(r, changed);
        preview.ShowRecord(true);
        Evaluate();
        if (changed) preview.Facts.ToTop();
    }
    // Devices the server accepts: new and in stock to separate, or separated by an earlier count to bring back.
    private List<StockUnit> Eligible(CountRequest r) => units.Where(x => x.LotId == r.LotId && x.Condition == "new" && (r.Delta < 0 ? x.Custody == "available" : x.Custody == "quarantine"))
        .OrderBy(x => x.Serial, StringComparer.OrdinalIgnoreCase).ToList();
    private static string Plain(string value) => value.Replace("-", "").Trim().ToUpperInvariant();
    private static bool Named(StockUnit unit, IEnumerable<string> serials) => unit.Serial.Split(", ").Any(s => serials.Any(x => Plain(x) == Plain(s)));
    private void FillUnits(CountRequest r, bool fresh)
    {
        var serial = Serialized(r);
        var need = Math.Abs(r.Delta);
        var verb = r.Delta < 0 ? "tách khỏi tồn" : "trở lại tồn";
        if (!serial) { pUnitsTitle.Text = pUnitsNote.Text = ""; pUnits.Fill([]); return; }
        if (!(owner && r.Status == "requested"))
        {
            pUnitsTitle.Text = r.Serials.Count == 0 ? "" : (r.Delta < 0 ? "Số máy kho báo không thấy" : "Số máy kho tìm lại") + $" ({Kit.N(r.Serials.Count)})";
            pUnitsNote.Text = string.Join(", ", r.Serials);
            pUnits.Fill([]);
            return;
        }
        var eligible = Eligible(r);
        if (fresh)
        {
            foreach (var unit in eligible.Where(x => Named(x, r.Serials)).Take(need)) picked.Add(unit.Id);
            if (picked.Count == 0 && eligible.Count == need) foreach (var unit in eligible) picked.Add(unit.Id);
        }
        picked.IntersectWith(eligible.Select(x => x.Id));
        pUnits.Fill(eligible.OrderByDescending(x => picked.Contains(x.Id)).ThenBy(x => x.Serial, StringComparer.OrdinalIgnoreCase).Select(UnitRow).ToList());
        pUnitsTitle.Text = $"Chọn {Kit.N(need)} máy {verb} · đã chọn {Kit.N(picked.Count)}";
        pUnitsNote.Text = eligible.Count == 0 ? (r.Delta < 0 ? "Lô không còn máy mới đang trong kho để tách." : "Lô không có máy đang cách ly để đưa trở lại.")
            : r.Serials.Count > 0 ? "Đã chọn sẵn theo số máy kho báo. Bấm vào một máy để đổi." : "Bấm vào máy để chọn.";
    }
    private KitRow UnitRow(StockUnit unit)
    {
        var on = picked.Contains(unit.Id);
        var named = shown is { } r && Named(unit, r.Serials);
        return new KitRow(unit.Id, unit, new KitCell(on ? "☑" : "☐", Color: on ? Ui.Primary : Ui.Muted), new KitCell(unit.Serial, Mono: true), named ? new KitCell("Kho báo", "", Tone.Warn) : new KitCell(InventoryView.Custody(unit.Custody).Text, "", Tone.Neutral));
    }
    private void Toggle(StockUnit unit)
    {
        if (deciding || shown is not { } r) return;
        if (!picked.Remove(unit.Id))
        {
            if (picked.Count >= Math.Abs(r.Delta)) { preview.Footer.Notice.Show($"Đã chọn đủ {Kit.N(Math.Abs(r.Delta))} máy. Bỏ chọn một máy trước khi chọn máy khác.", Tone.Warn); preview.Refit(); return; }
            picked.Add(unit.Id);
        }
        var key = unit.Id;
        FillUnits(r, false);
        pUnits.SelectKey(key);
        Evaluate();
    }
    // What the owner can do now and what the decision will change.
    private (bool CanApprove, string Text, Tone Tone) Readiness(CountRequest r)
    {
        var lot = lots.GetValueOrDefault(r.LotId);
        var need = Math.Abs(r.Delta);
        if (lot is not null && lot.OnHand + r.Delta < 0)
            return (false, $"Chưa duyệt được: lô chỉ còn {Kit.N(lot.OnHand)}, không trừ được {Kit.N(need)}. Đếm lại hoặc từ chối.", Tone.Bad);
        if (lot is not null && lot.OnHand + r.Delta < lot.Reserved)
            return (false, $"Chưa duyệt được: lô sẽ còn {Kit.N(lot.OnHand + r.Delta)}, ít hơn {Kit.N(lot.Reserved)} đang giữ cho đơn. Xử lý đơn trước, hoặc từ chối.", Tone.Bad);
        if (Serialized(r) && picked.Count != need)
            return (false, $"Chọn đúng {Kit.N(need)} máy {(r.Delta < 0 ? "tách khỏi tồn" : "trở lại tồn")} trước khi duyệt. Đã chọn {Kit.N(picked.Count)}.", Tone.Warn);
        var effect = lot is null ? $"Duyệt sẽ {(r.Delta < 0 ? "trừ" : "cộng")} {Kit.N(need)} sản phẩm cho lô. Máy chủ kiểm tra tồn khi duyệt."
            : $"Duyệt: lô từ {Kit.N(lot.OnHand)} thành {Kit.N(lot.OnHand + r.Delta)}" + (Serialized(r) ? (r.Delta < 0 ? ", máy đã chọn chuyển sang cách ly." : ", máy đã chọn trở lại tồn.") : ".") + " Từ chối: tồn giữ nguyên.";
        return (true, effect, Tone.Info);
    }
    private void Evaluate()
    {
        if (shown is not { } r || approve is null) return;
        var decide = owner && r.Status == "requested";
        if (decide)
        {
            var (can, text, tone) = Readiness(r);
            // When nothing blocks, the figures already say what the decision does.
            preview.Footer.Notice.Show(can ? "" : text, tone);
            approve.AccessibleDescription = text;
            approve.Text = approve.AccessibleName = $"Duyệt {r.Change}";
            approve.Enabled = can && !deciding;
            reject.Enabled = !deciding;
        }
        else preview.Footer.Notice.Show(r.Status switch
        {
            "requested" => "Chờ chủ cửa hàng duyệt. Tồn chưa thay đổi.",
            // The decision card says who decided, when and why, and the figures what it did to the stock;
            // only the warehouse gets a line here, the next step after a refusal.
            "approved" => "",
            "rejected" => owner ? "" : "Tồn giữ nguyên. Nếu số đếm vẫn lệch, đếm lại và gửi phiếu mới.",
            _ => "Phiếu đã đổi trạng thái. Bấm Làm mới."
        }, r.Status switch { "approved" => Tone.Good, "rejected" => Tone.Warn, _ => Tone.Info });
        decision.Visible = decide;
        preview.Footer.Show(reject, decide);
        preview.Footer.Show(approve, decide);
        preview.Footer.Show(recount, !owner && actor.Role == "warehouse_staff" && lots.ContainsKey(r.LotId));
        recount.Text = recount.AccessibleName = r.Status == "requested" ? "Đếm lại lô này" : "Đếm lại và gửi lại";
        preview.Footer.Show(showLot, lots.ContainsKey(r.LotId) && !decide);
        pNote.Enabled = !deciding;
        foreach (Control pick in pPicks.Controls) pick.Enabled = !deciding;
        PinDecision();
        preview.Refit();
    }
    private void OpenDetail()
    {
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); }
        if (owner && shown?.Status == "requested" && pNote.CanFocus) pNote.Focus();
        else if (preview.Footer.IsShown(recount) && recount.CanFocus) recount.Focus();
    }
    /// <summary>Selects one request, wherever it is, e.g. when opened from the overview or the stock screen.</summary>
    internal async Task FocusAsync(string id)
    {
        if (all.All(x => x.Id != id)) await RefreshAsync();
        if (IsDisposed || all.FirstOrDefault(x => x.Id == id) is not { } r) return;
        state = r.Status;
        search.Box.Clear();
        Summarise();
        Bind(id);
        board.SelectKey(id);
        ShowRecord(r);
        if (stacked) { detailOpen = true; Rearrange(); }
        board.Focus();
    }

    // ------------------------------------------------------------------ commands
    private async Task DecideAsync(bool yes)
    {
        if (deciding || !owner || shown is not { Status: "requested" } r) return;
        sent = "";
        sentWarning = false;
        var note = pNote.Text.Trim();
        if (note.Length < 5) { preview.Footer.Notice.Show("Nhập ghi chú quyết định từ 5 ký tự, hoặc chọn một ghi chú có sẵn.", Tone.Bad); preview.Refit(); pNote.Focus(); return; }
        if (yes && !Readiness(r).CanApprove) { Evaluate(); return; }
        var lot = lots.GetValueOrDefault(r.LotId);
        var input = new Dictionary<string, object?> { ["adjustmentId"] = r.Id, ["approve"] = yes, ["reason"] = note };
        if (yes && Serialized(r)) input["inventoryUnitIds"] = picked.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var next = board.Neighbour;
        var done = false;
        deciding = true;
        Evaluate();
        using (Ui.Busy(yes ? approve : reject, yes ? "Đang duyệt…" : "Đang từ chối…"))
        {
            try
            {
                await Api.CommandAsync("approve_stock_adjustment", input, Api.PendingCommands.For("approve_stock_adjustment", input));
                Api.PendingCommands.Succeeded("approve_stock_adjustment", input);
                sent = yes ? $"Đã duyệt {r.Change} cho {NameOf(r)} · {LotCode(r)}." + (lot is null ? "" : $" Tồn lô {Kit.N(lot.OnHand)} → {Kit.N(lot.OnHand + r.Delta)}.")
                    : $"Đã từ chối {r.Change} cho {NameOf(r)} · {LotCode(r)}. Tồn giữ nguyên.";
                sentWarning = false;
                done = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                var stale = ex is ApiException { Code: "ADJUSTMENT_STATE" };
                preview.Footer.Notice.Show(stale ? "Phiếu này đã có quyết định từ trước. Danh sách vừa được làm mới." : Ui.Error(ex) + (ex is HttpRequestException or OperationCanceledException ? " Chưa xác định kết quả, hãy làm mới trước khi thử lại." : " Ghi chú đang nhập được giữ."), Tone.Bad);
                preview.Refit();
                if (stale)
                {
                    deciding = false;
                    sent = $"Phiếu {r.Change} cho {NameOf(r)} · {LotCode(r)} đã có quyết định từ trước, chưa áp lại. Danh sách vừa được làm mới.";
                    sentWarning = true;
                    await RefreshAsync();
                    return;
                }
            }
            finally { deciding = false; if (!IsDisposed) Evaluate(); }
        }
        if (IsDisposed || !done) return;
        await RefreshAsync();
        if (IsDisposed) return;
        if (next is not null && board.SelectKey(next) && board.SelectedSource is CountRequest following) ShowRecord(following);
        board.Focus();
    }
    private async Task RecountAsync()
    {
        if (owner || ActiveCount is not null || shown is not { } r || lots.GetValueOrDefault(r.LotId) is not { } lot) return;
        var item = new StockItem(lot.VariantId, lot.Sku, NameOf(r), Math.Max(0, lot.OnHand - lot.Reserved));
        var pending = all.Where(x => x.LotId == lot.Id && x.Status == "requested").Select(x => x.AsStockCount).ToList();
        using var form = new StockCountForm(Api, item, lot, units.Where(x => x.LotId == lot.Id).ToList(), pending);
        ActiveCount = form;
        try { if (await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this) != DialogResult.OK || IsDisposed) return; }
        finally { ActiveCount = null; }
        sent = $"Đã gửi đề nghị {form.ChangeText}. Tồn chỉ đổi sau khi chủ cửa hàng duyệt.";
        sentWarning = false;
        var before = all.Select(x => x.Id).ToHashSet();
        state = "requested";
        await RefreshAsync();
        if (IsDisposed) return;
        if (all.Where(x => x.LotId == lot.Id && !before.Contains(x.Id)).OrderByDescending(x => x.Created).FirstOrDefault() is { } added) await FocusAsync(added.Id);
    }
    internal override bool CanLeave() => !deciding && ActiveCount is null;
    internal override bool HasPendingWrite => deciding || ActiveCount?.Submitting == true;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == Keys.Space && pUnits.Focused && pUnits.SelectedSource is StockUnit unit) { Toggle(unit); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }
}
