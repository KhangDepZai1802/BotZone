using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

// Nhập hàng: the warehouse or the owner drafts an order, the owner reads every line and its cost before approving, and
// the warehouse receives it in one go or in parts, seeing for each line what was ordered, what earlier receipts took in
// and what is still to come. Each receipt makes a lot per line; the page lists them with the serials they recorded.
//
// The orders are cards (D46): each shows its first lines with what was ordered and, while the warehouse receives, a bar
// filled as far as the goods came in, so an order nearly in reads apart from one not started without opening either.
internal sealed class PurchasesView : WorkspacePage
{
    private static readonly (string Key, string Title, string Short)[] Queues = [("approve", "Chờ duyệt", "Duyệt"), ("receive", "Chờ nhận hàng", "Nhận"), ("done", "Đã nhận đủ", "Đủ")];
    private readonly Actor actor;
    private readonly bool owner, warehouse;
    private readonly Action<string, string> openLot;
    private readonly SegmentTabs steps = new() { Name = "purchaseQueues", AccessibleName = "Nhóm phiếu nhập" };
    private readonly Card listCard = new() { Name = "purchaseList" };
    private readonly SearchField search = new("purchaseSearch", "Tìm mã phiếu, sản phẩm, SKU, số máy");
    private readonly FixedHost searchHost;
    private readonly ProgressBoard board = new("purchaseOrders", "Phiếu nhập");
    private readonly EmptyPanel empty = new("purchaseEmpty");
    private readonly SidePanel preview = new("purchasePreview");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted), pWhen = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag pState = new("purchaseState");
    private readonly StepStrip pSteps = new();
    private readonly CountFigures pFigures = new() { Name = "purchaseFigures" };
    private readonly Label pLinesTitle = Kit.Text("", Kit.Strong), pLinesNote = Kit.Text("", Kit.Small, Ui.Muted);
    // A table to read, not to pick from: the row under the keyboard is marked only while it has focus.
    private readonly KitGrid pLines = new("purchaseLines", "Hàng trong phiếu", openOnClick: true, height: 52) { Flush = true };
    private readonly Label pHistoryTitle = Kit.Text("Diễn biến · mới nhất ở trên", Kit.Strong);
    private readonly CaseTimeline pHistory = new("purchaseHistory");
    private readonly Button approve, receive, showLot, create;
    private List<PurchaseOrder> all = [];
    private Dictionary<string, string> staff = [];
    private HashSet<string> knownSerials = new(StringComparer.Ordinal);
    private PurchaseOrder? shown;
    private string state = "", sent = "";
    private bool sentWarning, truncated, deciding, detailOpen, stacked, disposing, outdated;
    internal Form? ActiveForm { get; private set; }

    internal string ActiveQueue => state;
    internal PurchaseOrder? Shown => shown;
    internal IReadOnlyList<PurchaseOrder> Orders => all;
    internal bool DetailOpen => detailOpen;

    internal PurchasesView(ApiClient api, Actor actor, Action<string, string> openLot) : base(api, "Nhập hàng")
    {
        this.actor = actor;
        this.openLot = openLot;
        owner = actor.Role == "owner";
        warehouse = actor.Role == "warehouse_staff";
        Subtitle = owner ? "Xem từng dòng hàng và giá nhập trước khi duyệt; theo dõi kho nhận đủ hay còn thiếu." : "Nhận hàng theo phiếu đã duyệt: thấy đặt, đã nhận, còn thiếu của từng dòng, quét số máy ngay khi nhận.";
        create = AddAction(Ui.Button("Tạo phiếu nhập", async (_, _) => await CreateAsync(), warehouse));
        create.Name = "createPurchase";
        searchHost = AddAction(new FixedHost(search, 290, 38, share: .22f) { Name = "purchaseSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, title, _) in Queues) steps.Add(key, title).Spoken = title;
        steps.Changed += Select;
        search.Box.SizeChanged += (_, _) => FitHint();

        board.Picked += x =>
        {
            ShowRecord(x as PurchaseOrder);
            if (stacked && board.ByMouse) { detailOpen = true; Rearrange(); }
        };
        board.Opened += _ => OpenDetail();
        search.Box.TextChanged += (_, _) => Bind();
        search.Submitted += () => { if (board.Cards.Count > 0) board.Focus(); };
        listCard.Controls.AddRange([board, empty]);
        listCard.Layout += (_, _) => ArrangeList();

        // The figures keep the width their header needs; the product takes the rest.
        pLines.AddColumn("Item", "Sản phẩm / SKU", 100, 140, sortable: false);
        pLines.AddColumn("Ordered", "Đặt", 1, 50, true, false);
        pLines.AddColumn("Received", "Đã nhận", 1, 80, true, false);
        pLines.AddColumn("Left", "Còn", 1, 56, true, false);
        pLines.AddColumn("Cost", "Thành tiền", 1, 132, true, false);
        pLines.Columns["Cost"]!.Visible = owner;
        foreach (var label in new[] { pName, pLinesNote }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        pFigures.BackColor = pState.BackColor = Ui.Surface;
        preview.Facts.Body.Controls.AddRange([pName, pIdentity, pWhen, pState, pSteps, pFigures, pLinesTitle, pLines, pLinesNote, pHistoryTitle, pHistory]);
        preview.Body = ArrangePreview;
        approve = preview.Footer.Add(Ui.Button("Duyệt phiếu", async (_, _) => await ApproveAsync(), true));
        approve.Name = "approvePurchase";
        receive = preview.Footer.Add(Ui.Button("Nhận hàng", async (_, _) => await ReceiveAsync(), true));
        receive.Name = "receivePurchase";
        showLot = preview.Footer.Add(Ui.Button("Xem lô trong Kho", (_, _) => ShowLot()));
        showLot.Name = "showPurchaseLot";
        preview.ShowEmpty("Chưa chọn phiếu", "Chọn một phiếu để xem từng dòng hàng, số đã nhận và còn thiếu.");
        preview.SetBackText("← Phiếu nhập");
        preview.BackRequested += () => { detailOpen = false; Rearrange(); board.Focus(); };
        Controls.AddRange([steps, listCard, preview]);
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        stacked = this.Logical(area.Width) < 860;
        // The groups lead both the cards and the order beside them, so they take the whole width; on a narrow page the
        // order opens over all of it.
        FitHint();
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
        var side = this.S(this.Logical(area.Width) switch { < 1100 => 410, < 1240 => 500, _ => 560 });
        listCard.Visible = top;
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        listCard.SetBounds(area.Left, y, stacked ? area.Width : area.Width - side - gap, height);
        preview.SetBounds(stacked ? area.Left : area.Right - side, stacked ? area.Top : y, stacked ? area.Width : side, stacked ? area.Height : height);
        // A narrow panel drops the cost column first; the figures above it still give the order's value.
        pLines.Columns["Cost"]!.Visible = owner && this.Logical(preview.Width) >= 440;
    }
    // The hint names everything a search reads while it fits whole; a narrower box keeps the one word that matters.
    // Fitted again with each layout of the page, by which time the title row has given the box its final width.
    private void FitHint()
    {
        const string whole = "Tìm mã phiếu, sản phẩm, SKU, số máy";
        var room = search.Box.ClientSize.Width - this.S(4);
        var hint = new[] { whole, "Tìm phiếu, số máy", "Tìm" }.First(x => x == "Tìm" || TextRenderer.MeasureText(x, search.Box.Font).Width <= room);
        if (search.Box.PlaceholderText != hint) search.Box.PlaceholderText = hint;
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
        var inner = new Rectangle(this.S(2), header, listCard.Width - this.S(4), Math.Max(0, listCard.Height - header - this.S(4)));
        board.Bounds = empty.Bounds = inner;
    }
    private int ArrangePreview(int width)
    {
        if (shown is null) return 0;
        var flow = new SidePanel.Flow(preview, width, 10);
        flow.Put(pName, true, flow.Wrap(pName, 2), 0);
        flow.Put(pIdentity, true, this.S(22), 6);
        flow.Pair(pWhen, pState, Math.Min(flow.Width / 2, pState.Measure()), this.S(26), 6);
        // The lines come right after the figures, so what is left to receive (or to approve) is in view on a short
        // screen; the steps, which the state tag and the history also tell, follow them.
        flow.Put(pFigures, true, this.S(preview.Height < this.S(560) ? 44 : 84), 12);
        flow.Put(pLinesTitle, true, this.S(22), 2);
        flow.Put(pLines, pLines.Rows.Count > 0, pLines.ColumnHeadersHeight + pLines.Rows.Count * this.S(52) + 2, 4);
        flow.Put(pLinesNote, pLinesNote.Text.Length > 0, flow.Wrap(pLinesNote, 3), 12);
        flow.Put(pSteps, true, this.S(54), 14);
        flow.Put(pHistoryTitle, pHistory.Entries.Count > 0, this.S(22), 6);
        flow.Put(pHistory, pHistory.Entries.Count > 0, pHistory.Measure(flow.Width), 8);
        return flow.Y;
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            var orders = Kit.AllRows(Api, "purchases", "", 10, token, x => cut = x);
            var lookups = Api.GetAsync<JsonElement>("api/admin/lookups", token);
            await Task.WhenAll(orders, lookups);
            return (orders: await orders, lookups: await lookups, cut);
        }, data =>
        {
            truncated = data.cut;
            // An API from before D21 returns only the order's header: no lines, nothing received. Read as it is, the
            // page could not say what is left to receive, so it shows nothing.
            outdated = data.orders.Any(x => x.ValueKind == JsonValueKind.Object && !PurchaseOrder.Current(x));
            all = outdated ? [] : data.orders.Select(x => new PurchaseOrder(x)).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            staff = Ui.Rows(data.lookups, "staff").Where(x => Ui.Text(x, "id").Length > 0).GroupBy(x => Ui.Text(x, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            // Serials already in stock, so a scan can say so at once; the server checks every one again when receiving.
            knownSerials = new HashSet<string>(Ui.Rows(data.lookups, "inventoryUnits").SelectMany(x => Ui.Text(x, "name").Split(", ", StringSplitOptions.RemoveEmptyEntries)).Select(x => x.Trim().ToUpperInvariant()), StringComparer.Ordinal);
            if (state.Length == 0) state = owner ? all.Any(x => x.Queue == "approve") ? "approve" : "receive" : "receive";
            Summarise();
            Bind();
        });
        // An API without the order lines cannot take a new order either: the draft would not show here afterwards.
        if (!IsDisposed) create.Enabled = !outdated;
        if (outdated && !HasLoadError && !IsDisposed)
        {
            listCard.SetPill("", Tone.Neutral);
            preview.ShowEmpty("Chưa đọc được phiếu", "Phiếu hiện ở đây khi API được cập nhật.");
            ShowEmpty("Cần cập nhật API cho Nhập hàng", "API đang chạy bản cũ nên chưa trả dòng hàng, số đã nhận và còn thiếu của từng phiếu. Trang không hiện phiếu để không gợi ý nhận sai số lượng. Chạy lại API từ mã nguồn hiện tại rồi bấm Làm mới.");
            Status.ForeColor = Ui.Warning;
            Status.Text = "API bản cũ: chưa có đường đọc phiếu nhập mới (D21).";
            return;
        }
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được phiếu nhập", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
    }
    private void Summarise()
    {
        foreach (var (key, _, _) in Queues)
        {
            if (outdated) { steps.SetCount(key, null); steps.SetMark(key, false); continue; }
            var rows = all.Where(x => x.Queue == key).ToList();
            steps.SetCount(key, rows.Count, truncated && key == "done");
            // The dot marks the group where this person has work: approving for the owner, receiving for the warehouse.
            steps.SetMark(key, key == "approve" ? owner && rows.Count > 0 : key == "receive" && warehouse && rows.Any(x => x.Receivable));
        }
        steps.Select(state, false);
    }
    private string Person(string id, string role)
    {
        if (id.Length == 0) return "";
        if (id == actor.Id) return "Bạn";
        if (staff.GetValueOrDefault(id) is { Length: > 0 } name) return name;
        return PurchaseOrder.Role(role) is { Length: > 0 } label ? label : "Nhân viên";
    }
    private static string Stamp(DateTimeOffset? at)
    {
        if (at is null) return "—";
        var local = at.Value.ToOffset(TimeSpan.FromHours(7));
        return local.Year == DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year ? local.ToString("HH:mm dd/MM") : local.ToString("dd/MM/yyyy");
    }
    private static string Money(long value) => Kit.N(value) + " ₫";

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
    private bool Matches(PurchaseOrder x, string q) => q.Length == 0 || new[] { x.Code, x.Supplier, x.SupplierCode }.Concat(x.Lines.SelectMany(l => new[] { l.Product, l.Sku })).Concat(x.Serials)
        .Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase));
    private void Bind(string? select = null)
    {
        if (disposing || state.Length == 0 || outdated) return;
        var q = search.Box.Text.Trim();
        var rows = all.Where(x => x.Queue == state && Matches(x, q));
        // Oldest first while an order waits; the latest finished first once done. An open order with nothing left is not work, so it goes last.
        var visible = (state == "done" ? rows.OrderByDescending(x => x.Since) : rows.OrderBy(x => x.Unclosed).ThenBy(x => x.Since)).ToList();
        empty.Visible = false;
        board.Fill(visible.Select(Card).ToList(), select ?? board.SelectedKey);
        var title = Queues.First(x => x.Key == state).Title;
        listCard.Title = title;
        var left = visible.Sum(x => x.Remaining);
        listCard.SetPill(Kit.N(visible.Count) + " phiếu" + (state == "receive" && left > 0 ? $" · còn {Kit.N(left)} sản phẩm" : ""), (state == "approve" && owner || state == "receive" && warehouse) && visible.Count > 0 ? Tone.Accent : Tone.Neutral);
        if (visible.Count == 0)
        {
            if (q.Length > 0) ShowEmpty("Không có phiếu phù hợp", "Từ khóa chỉ tìm trong nhóm đang mở: mã phiếu, nhà cung cấp, sản phẩm, SKU, số máy.", "Xóa từ khóa", () => search.Box.Clear());
            else if (state == "approve") ShowEmpty("Không có phiếu chờ duyệt", owner ? "Phiếu kho lập sẽ chờ bạn duyệt tại đây, kèm từng dòng hàng và giá nhập." : "Phiếu bạn lập chờ chủ cửa hàng duyệt tại đây.", "Tạo phiếu nhập", async () => await CreateAsync());
            else if (state == "receive") ShowEmpty("Không có phiếu chờ nhận", warehouse ? "Phiếu chủ cửa hàng đã duyệt sẽ hiện ở đây để nhận hàng." : "Phiếu đã duyệt chờ kho nhận sẽ hiện ở đây.", owner && all.Any(x => x.Queue == "approve") ? "Xem phiếu chờ duyệt" : "", owner ? () => Select("approve") : null);
            else ShowEmpty("Chưa có phiếu nhận đủ", "Phiếu kho đã nhận đủ hàng sẽ hiện tại đây.");
            ShowRecord(null);
        }
        else if (board.SelectedSource is PurchaseOrder current) ShowRecord(current);
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; ArrangeList(); return; }
        Status.ForeColor = Ui.Muted;
        Status.Text = $"{Kit.N(visible.Count)} phiếu" + (state == "done" ? ", mới nhất ở trên" : ", chờ lâu nhất ở trên") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn phiếu cũ chưa tải" : "") + " · ↑↓ chọn phiếu · Enter mở · Ctrl+F tìm · F5 làm mới";
        ArrangeList();
    }
    // A card: the code and what is unusual about it, then the first lines. While the warehouse receives, each line has a
    // bar from nothing to what was ordered, filled as far as it came in; before approval the owner sees each line's cost,
    // and once done each line says it is whole.
    private ProgressCard Card(PurchaseOrder x)
    {
        var (pill, tone) = x.Queue switch
        {
            "approve" => !x.SupplierActive ? ("Nhà cung cấp ngừng", Tone.Bad) : x.StoppedSkus.Count > 0 ? ("Có SKU ngừng bán", Tone.Bad) : ("", Tone.Neutral),
            // Nothing received yet is the usual case and its bars are empty, so only the unusual states are named (Khang, D50).
            "receive" => x.Unclosed ? ("Đủ hàng, chưa đóng", Tone.Warn) : x.Received == 0 ? ("", Tone.Neutral) : ("Nhận dở", Tone.Warn),
            _ => x.Status == "cancelled" ? ("Đã hủy", Tone.Neutral) : ("", Tone.Neutral)
        };
        var (corner, cornerSub) = x.Queue switch
        {
            "approve" => (Kit.Waiting(x.Created), Person(x.CreatedBy, x.CreatedByRole)),
            "receive" when x.Unclosed => ("", ""),
            "receive" => (Kit.Waiting(x.Since), x.Received == 0 ? "từ lúc duyệt" : "từ lần nhận cuối"),
            _ => (Stamp(x.LastReceipt ?? x.Created), x.Receipts.Count > 0 ? Kit.N(x.Receipts.Count) + " lần nhận" : "")
        };
        var sub = owner && x.Queue == "approve" && x.Value is { } value ? "Tổng " + Money(value) + " · " + x.Supplier : x.Supplier;
        var lines = x.Lines.Take(ProgressBoard.ShownLines).Select(l => x.Queue switch
        {
            "approve" => new ProgressLine(l.Product, l.Ordered, 0, owner && l.Value is { } cost ? Money(cost) : "", Ui.Ink, false),
            "receive" => new ProgressLine(l.Product, l.Ordered, Math.Min(l.Received, l.Ordered), l.Remaining > 0 ? $"{Kit.N(Math.Min(l.Received, l.Ordered))}/{Kit.N(l.Ordered)} · còn {Kit.N(l.Remaining)}" : "Đủ", l.Remaining > 0 ? Ui.Warning : Ui.Success, true),
            _ => new ProgressLine(l.Product, l.Ordered, Math.Min(l.Received, l.Ordered), l.Remaining > 0 ? $"nhận {Kit.N(Math.Min(l.Received, l.Ordered))}" : "Đủ", l.Remaining > 0 ? Ui.Muted : Ui.Success, false)
        }).ToList();
        var hidden = x.Lines.Skip(ProgressBoard.ShownLines).ToList();
        var more = x.Lines.Count == 0 ? "Chưa có dòng hàng"
            : hidden.Count == 0 ? ""
            : $"+ {Kit.N(hidden.Count)} dòng khác" + (x.Queue == "receive" && hidden.Sum(l => l.Remaining) is var left and > 0 ? $" · còn {Kit.N(left)} sản phẩm" : "");
        return new ProgressCard(x.Id, x, x.Code, pill, tone, corner, sub, cornerSub, lines, more);
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(PurchaseOrder? r)
    {
        if (disposing) return;
        if (r is null) { shown = null; preview.ShowEmpty("Chưa chọn phiếu", "Chọn một phiếu để xem từng dòng hàng, số đã nhận và còn thiếu."); return; }
        var changed = shown?.Id != r.Id;
        shown = r;
        pName.Text = r.Code;
        pIdentity.Text = r.Supplier + (r.SupplierCode.Length > 0 ? " · " + r.SupplierCode : "") + (r.SupplierActive ? "" : " · đã ngừng hoạt động");
        pIdentity.ForeColor = r.SupplierActive ? Ui.Muted : Ui.Danger;
        pWhen.Text = $"Lập {Kit.Moment(r.Created)} · {Person(r.CreatedBy, r.CreatedByRole)}";
        var (label, tone) = r.State;
        pState.Set(label, tone);
        var at = r.Status switch { "draft" => 1, "approved" or "part_received" => 2, "received" => 4, _ => -1 };
        pSteps.Set(at, r.Status == "received" ? Tone.Good : Tone.Accent, "Lập phiếu", "Chủ duyệt", r.Received > 0 && r.Remaining > 0 ? "Kho nhận tiếp" : "Kho nhận", "Đủ hàng");
        if (r.Queue == "approve")
        {
            var parts = new List<(string, string, Color)> { ("Sản phẩm", Kit.N(r.Ordered), Ui.Ink), ("Dòng hàng", Kit.N(r.Lines.Count), Ui.Ink) };
            if (owner && r.Value is { } value) parts.Add(("Giá trị nhập", Money(value), Ui.Primary));
            pFigures.Set([.. parts]);
        }
        else pFigures.Set(("Đặt", Kit.N(r.Ordered), Ui.Ink), ("Đã nhận", Kit.N(r.Received), r.Received > 0 ? Ui.Success : Ui.Muted), ("Còn thiếu", Kit.N(r.Remaining), r.Remaining > 0 ? Ui.Warning : Ui.Success));
        pLinesTitle.Text = $"Hàng trong phiếu ({Kit.N(r.Lines.Count)} dòng)";
        pLines.Fill(r.Lines.Select(LineRow).ToList(), changed ? null : pLines.SelectedKey);
        pLinesNote.Text = r.Queue == "approve"
            ? owner ? (r.Value is { } total ? $"Tổng giá nhập {Money(total)}. " : "") + "Duyệt xong kho mới nhận được hàng; tồn chỉ tăng khi kho nhận." : "Giá nhập chỉ chủ cửa hàng xem. Kho nhận hàng sau khi phiếu được duyệt."
            : r.Lines.Any(x => x.Serialized) ? "Máy theo số máy: mỗi máy nhận kèm serial hoặc IMEI. Phụ kiện nhận theo số lượng." : "";
        pHistory.Set(History(r));
        preview.ShowRecord(true);
        Evaluate();
        if (changed) preview.Facts.ToTop();
    }
    private KitRow LineRow(PurchaseLine x)
    {
        var receivable = shown?.Queue == "receive";
        var left = x.Remaining > 0 ? new KitCell(Kit.N(x.Remaining), Color: receivable ? Ui.Warning : Ui.Ink, Bold: receivable) : new KitCell(shown?.Queue == "approve" ? Kit.N(x.Remaining) : "Đủ", Color: shown?.Queue == "approve" ? Ui.Ink : Ui.Success, Bold: shown?.Queue != "approve");
        return new KitRow(x.Id, x,
            new KitCell(x.Product + (x.Active ? "" : " · ngừng bán"), x.Identity, Bold: true),
            new KitCell(Kit.N(x.Ordered)),
            new KitCell(Kit.N(Math.Min(x.Received, x.Ordered)), Color: x.Received > 0 ? Ui.Ink : Ui.Muted),
            left,
            x.UnitCost is { } cost ? new KitCell(Money(x.Value ?? 0), Money(cost) + "/" + x.Unit, Color: Ui.Ink) : new KitCell("—", Color: Ui.Muted));
    }
    private List<CaseTimeline.Entry> History(PurchaseOrder r)
    {
        var entries = new List<CaseTimeline.Entry>();
        if (r.Status == "draft") entries.Add(new("Chờ chủ cửa hàng duyệt", "", "", owner ? "Kiểm từng dòng và giá nhập, rồi bấm Duyệt phiếu." : "Kho nhận được hàng sau khi phiếu được duyệt.", Tone.Accent, true));
        else if (r.Receivable) entries.Add(new($"Chờ kho nhận {Kit.N(r.Remaining)} sản phẩm còn lại", "", string.Join(" · ", r.Lines.Where(x => x.Remaining > 0).Select(x => $"{x.Product} × {Kit.N(x.Remaining)}")), "", Tone.Info, true));
        foreach (var receipt in r.Receipts.AsEnumerable().Reverse())
        {
            var parts = receipt.Parts.Select(p => (Line: r.Lines.FirstOrDefault(l => l.Id == p.ItemId), Part: p)).ToList();
            var serials = parts.SelectMany(p => p.Part.Serials).ToList();
            entries.Add(new($"Nhận {Kit.N(receipt.Quantity)} sản phẩm · {receipt.No}", $"{Person(receipt.By, receipt.ByRole)} · {Kit.Moment(receipt.At)}",
                string.Join(" · ", parts.Select(p => $"{p.Line?.Product ?? "Dòng hàng"} × {Kit.N(p.Part.Quantity)}")),
                serials.Count == 0 ? "" : "Số máy: " + string.Join(", ", serials.Take(8)) + (serials.Count > 8 ? $" và {Kit.N(serials.Count - 8)} máy khác" : ""), Tone.Good));
        }
        if (r.ApprovedBy.Length > 0) entries.Add(new("Chủ cửa hàng duyệt phiếu", $"{Person(r.ApprovedBy, r.ApprovedByRole)} · {Kit.Moment(r.Approved)}", "", "", Tone.Accent));
        entries.Add(new($"Lập phiếu {Kit.N(r.Ordered)} sản phẩm", $"{Person(r.CreatedBy, r.CreatedByRole)} · {Kit.Moment(r.Created)}", r.Count, "", Tone.Neutral));
        return entries;
    }
    private void Evaluate()
    {
        if (shown is not { } r || approve is null) return;
        var decide = owner && r.Status == "draft";
        var take = warehouse && r.Receivable;
        approve.Text = approve.AccessibleName = $"Duyệt phiếu · {Kit.N(r.Ordered)} sản phẩm";
        approve.Enabled = decide && r.SupplierActive && r.StoppedSkus.Count == 0 && r.Lines.Count > 0 && !deciding;
        receive.Text = receive.AccessibleName = r.Received > 0 ? $"Nhận tiếp · còn {Kit.N(r.Remaining)}" : $"Nhận hàng · {Kit.N(r.Remaining)} sản phẩm";
        receive.Enabled = take && !deciding && ActiveForm is null;
        preview.Footer.Show(approve, decide);
        preview.Footer.Show(receive, take);
        preview.Footer.Show(showLot, r.Receipts.Count > 0 && !take && !decide);
        var (text, tone) = (r.Status, owner, warehouse) switch
        {
            ("draft", true, _) when !r.SupplierActive => ("Nhà cung cấp đã ngừng hoạt động nên chưa duyệt được. Mở lại nhà cung cấp ở trang Nhà cung cấp, rồi duyệt.", Tone.Bad),
            ("draft", true, _) when r.StoppedSkus.Count > 0 => ($"Phiếu có SKU đã ngừng bán: {string.Join(", ", r.StoppedSkus)}. Mở bán lại SKU ở trang Sản phẩm, hoặc lập phiếu mới.", Tone.Bad),
            ("draft", true, _) => ("", Tone.Info),
            ("draft", _, _) => ("Chờ chủ cửa hàng duyệt. Chưa nhận hàng được theo phiếu này.", Tone.Info),
            // The figures and the button ("Nhận tiếp · còn N") already say it; the room goes to the lines.
            ("approved" or "part_received", _, true) when r.Remaining > 0 => ("", Tone.Info),
            ("approved" or "part_received", _, _) when r.Remaining > 0 => ($"Chờ kho nhận {Kit.N(r.Remaining)} sản phẩm còn lại. Tồn tăng theo từng lần kho nhận.", Tone.Info),
            ("approved" or "part_received", _, _) when r.Unclosed => ($"Đã nhận đủ {Kit.N(r.Ordered)} sản phẩm nhưng phiếu vẫn mở, nên còn nằm ở Chờ nhận hàng. Không cần nhận thêm. " + (owner ? "Ứng dụng chưa có lệnh đóng phiếu này." : "Báo chủ cửa hàng để đóng phiếu."), Tone.Warn),
            ("received", _, _) => ($"Đã nhận đủ {Kit.N(r.Ordered)} sản phẩm qua {Kit.N(r.Receipts.Count)} lần nhận. Mỗi dòng của mỗi lần nhận là một lô trong Kho & thiết bị.", Tone.Good),
            ("cancelled", _, _) => ("Phiếu đã hủy. Không nhận hàng theo phiếu này.", Tone.Neutral),
            _ => ("Phiếu đã đổi trạng thái. Bấm Làm mới.", Tone.Warn)
        };
        preview.Footer.Notice.Show(text, tone);
        preview.Refit();
    }
    private void OpenDetail()
    {
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); }
        if (preview.Footer.IsShown(approve) && approve.CanFocus) approve.Focus();
        else if (preview.Footer.IsShown(receive) && receive.CanFocus) receive.Focus();
    }
    private void ShowLot()
    {
        if (shown is not { } r) return;
        var line = pLines.SelectedSource as PurchaseLine ?? r.Lines.FirstOrDefault();
        if (line is null) return;
        var lot = r.Receipts.SelectMany(x => x.Parts).LastOrDefault(x => x.ItemId == line.Id)?.LotId ?? "";
        openLot(line.VariantId, lot);
    }
    /// <summary>Selects one order, wherever it is, e.g. when opened from the overview or the warehouse's work.</summary>
    internal async Task FocusAsync(string id)
    {
        if (all.All(x => x.Id != id)) await RefreshAsync();
        if (IsDisposed || all.FirstOrDefault(x => x.Id == id) is not { } r) return;
        state = r.Queue;
        search.Box.Clear();
        Summarise();
        Bind(id);
        board.SelectKey(id);
        ShowRecord(r);
        if (stacked) { detailOpen = true; Rearrange(); }
        // From the warehouse's work list the next step is receiving; the button takes Enter.
        if (preview.Footer.IsShown(receive) && receive.Enabled) receive.Focus();
        else if (preview.Footer.IsShown(approve) && approve.Enabled) approve.Focus();
        else board.Focus();
    }

    // ------------------------------------------------------------------ commands
    private async Task ApproveAsync()
    {
        if (deciding || !owner || shown is not { Status: "draft" } r || !approve.Enabled) return;
        sent = "";
        sentWarning = false;
        var input = new Dictionary<string, object?> { ["purchaseId"] = r.Id };
        var next = board.Neighbour;
        var done = false;
        deciding = true;
        Evaluate();
        using (Ui.Busy(approve, "Đang duyệt…"))
        {
            try
            {
                // Same key for the same order: a click again after a lost reply gets the stored result, not a second approval.
                await Api.CommandAsync("approve_purchase", input, Api.PendingCommands.For("approve_purchase", input));
                Api.PendingCommands.Succeeded("approve_purchase", input);
                sent = $"Đã duyệt {r.Code} · {Kit.N(r.Ordered)} sản phẩm" + (r.Value is { } value ? $" · {Money(value)}" : "") + ". Phiếu chuyển sang Chờ nhận hàng của kho.";
                done = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                var stale = ex is ApiException { Code: "PURCHASE_STATE" };
                var unknown = ex is HttpRequestException or OperationCanceledException;
                preview.Footer.Notice.Show(stale ? "Phiếu này không còn ở trạng thái nháp: đã được duyệt hoặc đổi ở phiên khác. Danh sách vừa được làm mới."
                    : unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Bấm Duyệt lần nữa vẫn an toàn: máy chủ nhận ra yêu cầu cũ và không duyệt hai lần."
                    : Ui.Error(ex), stale || unknown ? Tone.Warn : Tone.Bad);
                preview.Refit();
                if (stale)
                {
                    deciding = false;
                    sent = $"{r.Code} đã được duyệt hoặc đổi trạng thái ở phiên khác. Danh sách vừa được làm mới.";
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
        if (next is not null && board.SelectKey(next) && board.SelectedSource is PurchaseOrder following) ShowRecord(following);
        board.Focus();
    }
    private async Task ReceiveAsync()
    {
        if (deciding || !warehouse || ActiveForm is not null || shown is not { } r || !r.Receivable) return;
        using var form = new PurchaseReceiveForm(Api, r, knownSerials, Reload, Locate);
        ActiveForm = form;
        Evaluate();
        DialogResult result;
        try { result = await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
        finally { ActiveForm = null; }
        if (IsDisposed) return;
        string? next = null;
        if (result == DialogResult.OK)
        {
            sent = $"Đã nhận {Kit.N(form.Quantity)} sản phẩm theo {r.Code} ({form.ReceiptNo})." + (form.Status == "received" ? " Phiếu đã đủ hàng, chuyển sang Đã nhận đủ." : $" Còn thiếu {Kit.N(form.LeftAfter)}, phiếu vẫn mở để nhận tiếp.");
            sentWarning = false;
            // A finished order leaves the queue: the next one to receive takes its place, as an approval does.
            if (form.Status == "received" && state == "receive") next = board.Neighbour;
        }
        else if (form.Unknown) { sent = $"Chưa rõ lần nhận theo {r.Code} đã được ghi chưa. Xem Diễn biến của phiếu sau khi làm mới."; sentWarning = true; }
        else { Evaluate(); return; }
        await RefreshAsync();
        if (IsDisposed) return;
        if (next is not null && state == "receive" && board.SelectKey(next) && board.SelectedSource is PurchaseOrder following)
        {
            ShowRecord(following);
            if (receive.Enabled) receive.Focus(); else board.Focus();
        }
        else if (result == DialogResult.OK && form.Status == "received" && state == "receive") board.Focus();
        else await FocusAsync(r.Id);
    }
    // The order as the server has it now, for a receipt form that learns the order changed in another session.
    private async Task<PurchaseOrder?> Reload(string id)
    {
        var rows = await Kit.AllRows(Api, "purchases", id, 1, CancellationToken.None);
        return rows.Where(PurchaseOrder.Current).Select(x => new PurchaseOrder(x)).FirstOrDefault(x => x.Id == id);
    }
    // Where each code already is, for a receipt the server refused as a duplicate without naming the code: a receipt of
    // an order (found by searching the order read for the code), else a unit in stock (read again from the lookups).
    private async Task<IReadOnlyDictionary<string, string>> Locate(IReadOnlyList<string> codes)
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        if (codes.Count == 0) return found;
        var stock = Api.GetAsync<JsonElement>("api/admin/lookups");
        var searches = codes.Distinct().Select(code => (code, rows: Kit.AllRows(Api, "purchases", code, 1, CancellationToken.None))).ToList();
        await Task.WhenAll(searches.Select(x => (Task)x.rows).Append(stock));
        foreach (var (code, rows) in searches)
            if ((await rows).Where(PurchaseOrder.Current).Select(x => new PurchaseOrder(x)).FirstOrDefault(x => x.Serials.Contains(code)) is { } holder) found[code] = holder.Code;
        knownSerials = new HashSet<string>(Ui.Rows(await stock, "inventoryUnits").SelectMany(x => Ui.Text(x, "name").Split(", ", StringSplitOptions.RemoveEmptyEntries)).Select(x => x.Trim().ToUpperInvariant()), StringComparer.Ordinal);
        foreach (var code in codes) if (!found.ContainsKey(code) && knownSerials.Contains(code)) found[code] = "";
        return found;
    }
    /// <summary>From the supplier file (08): the create form with that supplier already chosen.</summary>
    internal Task CreateForAsync(string supplierId) => CreateAsync(supplierId);
    private async Task CreateAsync(string? supplierId = null)
    {
        if (deciding || ActiveForm is not null || outdated) return;
        JsonElement lookups, inventory = default;
        List<JsonElement> products;
        using (Ui.Busy(create, "Đang mở…"))
        {
            try
            {
                var read = Api.GetAsync<JsonElement>("api/admin/lookups");
                var models = Kit.AllRows(Api, "products", "", 10, CancellationToken.None);
                var lots = owner ? Kit.AllRows(Api, "inventory", "", 10, CancellationToken.None) : Task.FromResult(new List<JsonElement>());
                await Task.WhenAll(read, models, lots);
                lookups = await read;
                products = await models;
                inventory = JsonSerializer.SerializeToElement(await lots);
            }
            catch (Exception ex) { if (!IsDisposed) { Status.ForeColor = Ui.Danger; Status.Text = "Chưa mở được biểu mẫu tạo phiếu: " + Ui.Error(ex); } return; }
        }
        if (IsDisposed) return;
        using var form = new PurchaseCreateForm(Api, actor.Role, Ui.Rows(lookups, "suppliers"), products, Ui.Rows(inventory), supplierId);
        ActiveForm = form;
        try { if (await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this) != DialogResult.OK || IsDisposed) return; }
        finally { ActiveForm = null; }
        sent = $"Đã tạo phiếu nháp {form.Code} · {Kit.N(form.Quantity)} sản phẩm." + (owner ? " Kiểm lại rồi bấm Duyệt phiếu để kho nhận hàng." : " Phiếu chờ chủ cửa hàng duyệt.");
        sentWarning = false;
        state = "approve";
        await RefreshAsync();
        if (!IsDisposed && form.PurchaseId.Length > 0) await FocusAsync(form.PurchaseId);
    }
    internal override bool CanLeave() => !deciding && ActiveForm is null;
    internal override bool HasPendingWrite => deciding || ActiveForm is PurchaseReceiveForm { Busy: true } || ActiveForm is PurchaseCreateForm { Busy: true };
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }
}
