using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

// Home of the warehouse: one list per kind of work, the facts of the selected record, and its next step.
internal sealed class WarehouseHomeView : WorkspacePage
{
    private sealed record Work(string Queue, string Module, string Id, string Code, string Detail, string Kind, string State, Tone Tone, DateTimeOffset? Since, JsonElement Row);
    private static readonly (string Key, string Title, string Heading, string Detail, string Empty)[] Queues =
    [
        ("out", "Xuất hàng", "Đơn chờ bàn giao", "đơn chờ bàn giao", "Không có đơn chờ bàn giao"),
        ("in", "Nhập hàng", "Phiếu chờ nhận hàng", "phiếu chờ nhận", "Không có phiếu chờ nhận"),
        ("inspect", "Kiểm định", "Hàng cần nhận hoặc kiểm tra", "hồ sơ cần kho xử lý", "Không có máy chờ kiểm định"),
        ("count", "Kiểm kê", "Đề nghị chờ chủ cửa hàng duyệt", "chờ chủ cửa hàng duyệt", "Không có đề nghị chờ duyệt")
    ];
    private readonly Actor actor;
    private readonly Func<string, string, Task> openRecord;
    private readonly Action<string> openInventory;
    private readonly StatStrip stats = new() { Name = "warehouseQueues" };
    private readonly Dictionary<string, StatTile> tiles = [];
    private readonly StatTile low;
    private readonly Card listCard = new();
    private readonly SearchField search = new("workSearch", "Quét hoặc tìm mã phiếu", true);
    private readonly KitGrid list = new("warehouseWork", "Việc trong kho");
    private readonly EmptyPanel empty = new("workEmpty");
    private readonly OrderPreview orderPanel;
    private readonly SidePanel recordPanel = new("recordPanel");
    private readonly Label code = Kit.Text("", new Font("Segoe UI Semibold", 13f)), when = Kit.Text("", Kit.Small, Ui.Muted), facts = Kit.Text("", Kit.Body), linesTitle = Kit.Text("", Kit.Strong);
    private readonly Tag state = new("workState");
    private readonly StepStrip steps = new();
    private readonly KitGrid lines = new("workLines", "Hàng trong phiếu", headers: false, openOnClick: true, height: 46) { Flush = true };
    private readonly Button handoff, openOrder, first, second, openFile;
    private List<Work> works = [];
    private Dictionary<string, (string Sku, string Name)> products = [];
    private readonly HashSet<string> failed = [];
    private JsonElement lookups;
    private string queue = "", sent = "";
    private bool truncated, busy, detailOpen, stacked, disposing;
    private Work? current;
    private ActionSpec? firstAction, secondAction;

    internal string ActiveQueue => queue;
    internal NativeCommandForm? ActiveCommand { get; private set; }

    internal WarehouseHomeView(ApiClient api, Actor actor, Func<string, string, Task> openRecord, Action<string> openInventory) : base(api, "Công việc kho")
    {
        this.actor = actor;
        this.openRecord = openRecord;
        this.openInventory = openInventory;
        Subtitle = "Chọn loại việc, xem hồ sơ và làm bước tiếp theo.";
        AddAction(Ui.Button("Kho && thiết bị", (_, _) => openInventory("all"))).Name = "openInventory";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, title, _, _, _) in Queues) tiles[key] = stats.Add("openWork_" + key, title, () => Select(key));
        low = stats.Add("openLowStock", "Sắp hết hàng", () => openInventory("low"));
        list.AddColumn("Code", "Hồ sơ", 46, 180);
        list.AddColumn("Kind", "Loại việc", 22, 110);
        list.AddColumn("State", "Bước hiện tại", 20, 128);
        list.AddColumn("Wait", "Đã chờ", 12, 80, true);
        listCard.Controls.AddRange([search, list, empty]);
        lines.AddColumn("Product", "", 80, 140, sortable: false);
        lines.AddColumn("Quantity", "", 32, 92, true, false);

        orderPanel = new OrderPreview(api, "pickPanel");
        handoff = orderPanel.Footer.Add(Ui.Button("Bàn giao hàng", async (_, _) => await HandoffAsync(), true));
        handoff.Name = "handoffOrder";
        openOrder = orderPanel.Footer.Add(Ui.Button("Mở chi tiết", async (_, _) => await OpenAsync()));
        openOrder.Name = "openWorkOrder";
        orderPanel.Loaded += ShowOrderStep;
        // A Care step is taken on the BotZone Care page, which shows the whole case and offers only the step the server takes.
        first = recordPanel.Footer.Add(Ui.Button("", async (_, _) => { if (current is { Module: "warranty" or "trade_ins" or "purchases" }) await OpenAsync(); else await RunAsync(firstAction); }, true));
        first.Name = "workAction";
        second = recordPanel.Footer.Add(Ui.Button("", async (_, _) => await RunAsync(secondAction)));
        second.Name = "workAction2";
        openFile = recordPanel.Footer.Add(Ui.Button("Mở hồ sơ", async (_, _) => await OpenAsync()));
        openFile.Name = "openWorkRecord";
        code.AutoEllipsis = true;
        facts.AutoEllipsis = false;
        facts.TextAlign = ContentAlignment.TopLeft;
        recordPanel.Facts.Body.Controls.AddRange([code, when, state, steps, facts, linesTitle, lines]);
        recordPanel.Body = ArrangeRecord;
        foreach (var panel in new[] { orderPanel, recordPanel }) panel.BackRequested += () => { detailOpen = false; Rearrange(); list.Focus(); };

        list.RowSelected += async x => await ShowAsync(x as Work);
        list.RowOpened += async _ => { if (stacked && !detailOpen) { detailOpen = true; Rearrange(); } else await OpenAsync(); };
        list.CellClick += (_, e) => { if (stacked && e.RowIndex >= 0) { detailOpen = true; Rearrange(); } };
        search.Box.TextChanged += (_, _) => Bind();
        search.Submitted += FindCode;
        Controls.AddRange([stats, listCard, orderPanel, recordPanel]);
        listCard.Layout += (_, _) =>
        {
            var find = Math.Min(this.S(280), Math.Max(this.S(140), listCard.Width * 2 / 5));
            search.SetBounds(listCard.Width - find - this.S(10), this.S(8), find, this.S(38));
            list.Bounds = empty.Bounds = new Rectangle(this.S(2), this.S(52), listCard.Width - this.S(4), Math.Max(0, listCard.Height - this.S(60)));
        };
        VisibleChanged += (_, _) => { if (!Visible) orderPanel.Stop(); };
    }

    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var strip = stats.PreferredHeight(Compact);
        stats.SetBounds(area.Left, area.Top, area.Width, strip);
        var y = area.Top + strip + gap;
        var height = Math.Max(this.S(120), area.Bottom - y);
        stacked = this.Logical(area.Width) < 860;
        var side = this.S(this.Logical(area.Width) < 1100 ? 350 : 420);
        var showList = !stacked || !detailOpen;
        listCard.Visible = showList;
        listCard.SetBounds(area.Left, y, stacked ? area.Width : area.Width - side - gap, height);
        foreach (var panel in new SidePanel[] { orderPanel, recordPanel })
        {
            panel.SetStacked(stacked);
            panel.Visible = (panel == orderPanel) == (queue == "out") && (!stacked || detailOpen);
            panel.SetBounds(stacked ? area.Left : area.Right - side, y, stacked ? area.Width : side, height);
        }
        list.Columns["Kind"]!.Visible = this.Logical(listCard.Width) >= 560 && queue == "inspect";
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            void More(bool value) => cut |= value;
            var overview = Api.GetAsync<JsonElement>("api/admin/overview", token);
            var orders = Kit.AllRows(Api, "orders", "confirmed", 5, token, More);
            // The other kinds of work may fail alone; a failed one is shown as not loaded, never as zero.
            Task<List<JsonElement>?> Part(string module, string q = "") => Kit.Optional(() => Kit.AllRows(Api, module, q, 5, token, More));
            var purchases = Part("purchases");
            var returns = Part("returns");
            var trades = Part("trade_ins");
            var warranty = Part("warranty");
            var counts = Part("stock_adjustments", "requested");
            var catalogue = Part("catalogue");
            var names = Kit.Optional(async () => new Box(await Api.GetAsync<JsonElement>("api/admin/lookups", token)));
            await Task.WhenAll(overview, orders, purchases, returns, trades, warranty, counts, catalogue, names);
            return (low: Ui.Rows(await overview, "lowStock"), orders: await orders, purchases: await purchases, returns: await returns, trades: await trades, warranty: await warranty, counts: await counts, catalogue: await catalogue, lookups: await names, cut);
        }, data =>
        {
            failed.Clear();
            truncated = data.cut;
            if (data.lookups is not null) lookups = data.lookups.Value;
            if (data.catalogue is not null) products = data.catalogue.Select(x => (sku: Ui.Text(x, "sku"), name: Ui.Text(x, "name"))).DistinctBy(x => x.sku).ToDictionary(x => x.sku, x => (x.sku, x.name));
            works = [];
            foreach (var x in data.orders.Where(x => Ui.Text(x, "order_status") == "confirmed")) Add("out", "orders", x, Ui.Text(x, "order_no"), "Đặt " + Kit.Moment(Kit.When(x, "created_at")), "Bàn giao đơn", "Chờ bàn giao", Tone.Info);
            // Receiving is done on the Nhập hàng page, which shows each line's ordered, received and remaining quantity (D21).
            // An open order whose lines are all received has nothing left to receive, so it is not work.
            Part("in", data.purchases, x => Ui.Text(x, "status") is "approved" or "part_received" or "partially_received" && !(PurchaseOrder.Current(x) && new PurchaseOrder(x).Unclosed), x =>
            {
                var order = PurchaseOrder.Current(x) ? new PurchaseOrder(x) : null;
                Add("in", "purchases", x, Ui.Text(x, "code"), Ui.Text(x, "supplier") + (order is null ? "" : $" · còn {Kit.N(order.Remaining)}/{Kit.N(order.Ordered)}"), "Nhận hàng", Ui.Text(x, "status") == "approved" ? "Chờ nhận hàng" : "Nhận dở", Ui.Text(x, "status") == "approved" ? Tone.Info : Tone.Warn);
            });
            Part("inspect", data.returns, x => Ui.Text(x, "state") is "approved" or "received", x => Add("inspect", "returns", x, "Trả hàng " + Kit.ShortId(Ui.Text(x, "id")), ModuleView.ValueLabel("reason", Ui.Text(x, "reason")), "Hàng trả", Ui.Text(x, "state") == "approved" ? "Chờ nhận hàng" : "Chờ kiểm tra", Tone.Warn));
            // The warehouse's part of a trade-in: receive, inspect, and hand back at the counter a device the customer refused.
            // The work itself is done on the Thu cũ page, which knows each device, its photos and the parcel (D19).
            Part("inspect", data.trades, x => TradeCase.Current(x) && WarehouseTrade(new TradeCase(x)).Length > 0, x =>
            {
                var trade = new TradeCase(x);
                var step = WarehouseTrade(trade);
                Add("inspect", "trade_ins", x, trade.Products, TradeLabels.Method(trade.Method) + (trade.Remote && trade.Inbound.ValueKind == JsonValueKind.Object ? " · vận đơn " + Ui.Text(trade.Inbound, "trackingNo") : "") + $" · {Kit.N(trade.Items.Count)} máy", "Thu cũ", step, step == "Chờ kiểm định" ? Tone.Warn : Tone.Info);
            });
            // Only a swap the owner approved, with a unit left to hand over, is the warehouse's (D16).
            Part("inspect", data.warranty, x => new CareCase(x).Queue == "tech", x => Add("inspect", "warranty", x, new CareCase(x).OrderNo, new CareCase(x).Product + " · " + Ui.Text(x, "description"), "Bảo hành", Ui.Text(x, "state") switch { "received" => "Chờ kiểm định", "inspected" => "Chờ sửa", "replace" => "Chờ xuất máy thay", _ => "Đang sửa chữa" }, Ui.Text(x, "state") is "repairing" ? Tone.Info : Ui.Text(x, "state") == "replace" ? Tone.Good : Tone.Warn));
            Part("count", data.counts, x => Ui.Text(x, "status") == "requested", x => Add("count", "stock_adjustments", x, NameOf(Ui.Text(x, "sku")), "Chênh lệch " + StockCount.Signed(Kit.Int(x, "quantity_delta")), "Kiểm kê", "Chờ duyệt", Tone.Accent));
            void Part(string key, List<JsonElement>? rows, Func<JsonElement, bool> match, Action<JsonElement> add) { if (rows is null) failed.Add(key); else foreach (var row in rows.Where(match)) add(row); }
            void Add(string key, string module, JsonElement row, string name, string detail, string kind, string step, Tone tone) => works.Add(new Work(key, module, Ui.Text(row, "id"), name, detail, kind, step, tone, Kit.When(row, "created_at"), row));
            foreach (var (key, _, _, detail, _) in Queues)
            {
                var number = works.Count(x => x.Queue == key);
                if (failed.Contains(key)) tiles[key].Set(number > 0 ? Kit.N(number) + "+" : "—", "Không tải đủ · bấm để thử lại", Tone.Bad);
                else tiles[key].Set(Kit.N(number), number == 0 ? "không có việc" : detail, number == 0 || key == "count" ? Tone.Neutral : Tone.Accent);
            }
            low.Set(Kit.N(data.low.Count), "mã còn dưới 5 sản phẩm", data.low.Count > 0 ? Tone.Bad : Tone.Neutral);
            if (queue.Length == 0) queue = Queues.Select(x => x.Key).FirstOrDefault(x => works.Any(w => w.Queue == x)) ?? "out";
            Bind();
            Rearrange();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed) { recordPanel.ShowEmpty("Chưa có việc để xem", "Danh sách sẽ hiện lại khi tải được dữ liệu."); empty.Set("Chưa tải được việc trong kho", Status.Text, "Thử lại", async () => await RefreshAsync()); empty.Visible = true; empty.BringToFront(); }
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = Ui.Success; Status.Text = sent; }
    }
    /// <summary>The warehouse's step on a trade-in, if it has one now: the same rule as the Thu cũ page.</summary>
    private static string WarehouseTrade(TradeCase trade) => trade.State switch
    {
        "requested" => trade.Remote ? Ui.Text(trade.Inbound, "state") == "delivered" ? "Chờ nhận máy" : "Chờ kiện tới" : "Chờ nhận máy",
        "received" when trade.ToInspect.Any() => "Chờ kiểm định",
        _ when trade.AwaitsReturn && !trade.Remote && trade.State != "exception" => "Chờ trả máy",
        _ => ""
    };
    private sealed class Box(JsonElement value) { internal JsonElement Value => value; }
    private string NameOf(string sku) => products.TryGetValue(sku, out var found) && found.Name.Length > 0 ? found.Name : sku;

    private void Select(string key)
    {
        if (busy) return;
        var retry = failed.Contains(key);
        queue = key;
        sent = "";
        detailOpen = false;
        search.Box.Clear();
        Bind();
        Rearrange();
        list.Focus();
        if (retry) _ = RefreshAsync();
    }
    private void Bind()
    {
        if (disposing || queue.Length == 0) return;
        var info = Queues.First(x => x.Key == queue);
        foreach (var (key, tile) in tiles) tile.Selected = key == queue;
        listCard.Title = info.Heading;
        var all = works.Where(x => x.Queue == queue).OrderBy(x => x.Since).ToList();
        listCard.SetPill(Kit.N(all.Count), queue == "count" ? Tone.Neutral : Tone.Accent);
        var q = search.Box.Text.Trim();
        var visible = all.Where(x => Matches(x, q)).ToList();
        empty.Visible = false;
        list.Fill(visible.Select(x => new KitRow(x.Id, x, new KitCell(x.Code, x.Detail, Bold: true), new KitCell(x.Kind), new KitCell(x.State, "", x.Tone), new KitCell(Kit.Waiting(x.Since), Color: Ui.Muted, Order: x.Since is null ? 0 : -x.Since.Value.ToUnixTimeSeconds()))).ToList());
        if (visible.Count == 0)
        {
            var others = works.Count(x => x.Queue != queue && Matches(x, q));
            if (failed.Contains(queue)) empty.Set("Chưa tải được nhóm việc này", "Các nhóm khác vẫn dùng bình thường.", "Thử lại", async () => await RefreshAsync());
            else if (q.Length > 0) empty.Set("Không có mã phù hợp", others > 0 ? $"Có {Kit.N(others)} hồ sơ khớp ở nhóm việc khác." : "Kiểm tra lại mã quét.", "Xóa từ khóa", () => search.Box.Clear());
            else if (Queues.FirstOrDefault(x => x.Key != queue && works.Any(w => w.Queue == x.Key)) is { Key: not null } next) empty.Set(info.Empty, "Việc mới sẽ xuất hiện tại đây.", $"Xem {next.Title.ToLowerInvariant()} ({Kit.N(works.Count(x => x.Queue == next.Key))})", () => Select(next.Key));
            else empty.Set(info.Empty, "Việc mới sẽ xuất hiện tại đây. Bấm F5 để cập nhật.");
            empty.Visible = true;
            empty.BringToFront();
        }
        Status.ForeColor = failed.Count > 0 ? Ui.Warning : Ui.Muted;
        Status.Text = failed.Count > 0 ? "Một số nhóm việc chưa tải được. Bấm nhóm đó hoặc F5 để thử lại." : $"{Kit.N(visible.Count)} việc, chờ lâu nhất ở trên · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Chỉ hiện 500 hồ sơ đầu mỗi nhóm" : "") + " · ↑↓ chọn · Enter mở hồ sơ · F5 làm mới";
    }
    private static bool Matches(Work x, string q) => q.Length == 0 || x.Code.Contains(q, StringComparison.CurrentCultureIgnoreCase) || x.Detail.Contains(q, StringComparison.CurrentCultureIgnoreCase) || Ui.Text(x.Row, "sku").Contains(q, StringComparison.OrdinalIgnoreCase);
    private void FindCode()
    {
        var q = search.Box.Text.Trim();
        if (q.Length == 0) return;
        // A scanned code may belong to another kind of work; go to it instead of reporting "not found".
        if (!works.Any(x => x.Queue == queue && Matches(x, q)) && works.FirstOrDefault(x => Matches(x, q)) is { } other)
        {
            queue = other.Queue;
            Bind();
            Rearrange();
        }
        if (list.Rows.Count > 0) list.Focus(); else { search.Box.SelectAll(); search.Box.Focus(); }
    }

    // ---------------------------------------------------------------- detail
    private async Task ShowAsync(Work? work)
    {
        if (disposing) return;
        current = work;
        if (queue == "out")
        {
            if (work is null) { await orderPanel.ShowAsync(null); orderPanel.ShowEmpty("Chưa chọn đơn", "Chọn một đơn để xem hàng cần bàn giao."); }
            else await orderPanel.ShowAsync(work.Id);
            return;
        }
        orderPanel.Stop();
        if (work is null) { recordPanel.ShowEmpty("Chưa chọn hồ sơ", "Chọn một dòng để xem nội dung và bước tiếp theo."); return; }
        code.Text = work.Code;
        when.Text = $"Tạo {Kit.Moment(work.Since)}";
        state.Set(work.State, work.Tone);
        var rowState = Ui.Text(work.Row, "state", "status");
        (facts.Text, var note, var tone) = Describe(work, rowState);
        SetSteps(work.Module, rowState);
        FillLines(work);
        var actions = Actions(work, rowState);
        firstAction = actions.ElementAtOrDefault(0);
        secondAction = actions.ElementAtOrDefault(1);
        first.Text = first.AccessibleName = work.Module == "purchases" ? (rowState == "approved" ? "Nhận hàng ở Nhập hàng" : "Nhận tiếp ở Nhập hàng") : work.Module == "trade_ins" ? WarehouseTrade(new TradeCase(work.Row)) switch { "Chờ kiện tới" => "Nhận kiện ở Thu cũ", "Chờ nhận máy" => "Nhận máy ở Thu cũ", "Chờ kiểm định" => "Kiểm định ở Thu cũ", _ => "Trả máy ở Thu cũ" } : work.Module == "warranty" ? rowState switch { "received" => "Kiểm định ở BotZone Care", "inspected" => "Sửa máy ở BotZone Care", "repairing" => "Ghi kết quả sửa ở BotZone Care", "replace" => "Chọn máy thay ở BotZone Care", _ => "Mở ở BotZone Care" } : firstAction?.Label ?? "";
        second.Text = second.AccessibleName = secondAction?.Label ?? "";
        recordPanel.Footer.Show(first, firstAction is not null || work.Module is "warranty" or "trade_ins" or "purchases");
        recordPanel.Footer.Show(second, secondAction is not null);
        recordPanel.Footer.Show(openFile, work.Module is not ("warranty" or "trade_ins" or "purchases"));
        openFile.Text = openFile.AccessibleName = work.Module switch { "purchases" => "Mở phiếu nhập", "stock_adjustments" => "Mở phiếu kiểm kê", _ => "Mở hồ sơ" };
        recordPanel.Footer.Notice.Show(note, tone);
        recordPanel.ShowRecord(true);
        recordPanel.Facts.ToTop();
    }
    private (string Facts, string Note, Tone Tone) Describe(Work work, string rowState) => work.Module switch
    {
        "purchases" => PurchaseOrder.Current(work.Row) && new PurchaseOrder(work.Row) is var order
            ? ($"Nhà cung cấp: {order.Supplier}\nĐã nhận {Kit.N(order.Received)}/{Kit.N(order.Ordered)} · còn thiếu {Kit.N(order.Remaining)}", order.Received == 0 ? "Quét số máy và nhập số lượng từng dòng ở Nhập hàng." : "Phiếu đã nhận một phần. Lần nhận tiếp ghi phần còn thiếu của từng dòng.", order.Received == 0 ? Tone.Info : Tone.Warn)
            : ("Nhà cung cấp: " + Ui.Text(work.Row, "supplier"), rowState == "approved" ? "" : "Phiếu đã nhận một phần. Phần còn thiếu hiện khi mở Nhận hàng.", Tone.Warn),
        "returns" => ("Lý do: " + ModuleView.ValueLabel("reason", Ui.Text(work.Row, "reason")), "Kiểm tra hàng thực nhận trước khi ghi kết quả.", Tone.Info),
        "trade_ins" => (TradeLabels.Method(new TradeCase(work.Row).Method) + (new TradeCase(work.Row).Remote ? " · cần ảnh tình trạng khi nhận" : ""), WarehouseTrade(new TradeCase(work.Row)) switch
        {
            "Chờ kiện tới" => "Kiện khách gửi đang về. Khi kiện tới, xác nhận ở Thu cũ rồi kiểm định từng máy.",
            "Chờ nhận máy" => "Khách mang máy tới quầy: nhận máy ở Thu cũ, rồi kiểm định từng máy.",
            "Chờ kiểm định" => "Kiểm định từng máy ở Thu cũ, so với lời khách khai" + (new TradeCase(work.Row).Remote ? ", kèm ảnh tình trạng khi nhận." : "."),
            _ => "Khách từ chối báo giá: trả máy cho khách tại quầy ở Thu cũ."
        }, Tone.Info),
        "warranty" => (string.Join("\n", new[] { new CareCase(work.Row).Product + (Ui.Text(work.Row, "serial") is { Length: > 0 } serial ? " · Số máy " + serial : ""), Ui.Text(work.Row, "description"), Ui.Text(work.Row, "damage_kind") is { Length: > 0 } kind ? "Loại lỗi: " + ModuleView.ValueLabel("damage_kind", kind) : "", Ui.Text(work.Row, "inspection_result") is { Length: > 0 } result ? "Kết quả kiểm định: " + result : "" }.Where(x => x.Length > 0)), rowState == "replace" ? "Chủ cửa hàng đã duyệt đổi máy. Chọn máy thay ở trang BotZone Care." : "Ghi bước kỹ thuật ở trang BotZone Care, nơi có diễn biến và ảnh khách gửi. Khách nhận ghi chú của bạn.", rowState == "replace" ? Tone.Good : Tone.Info),
        "stock_adjustments" => ($"SKU {Ui.Text(work.Row, "sku")} · Lô {Kit.ShortId(Ui.Text(work.Row, "lot_id"))}\nChênh lệch: {StockCount.Signed(Kit.Int(work.Row, "quantity_delta"))}\n\n{Ui.Text(work.Row, "reason")}", "Chờ chủ cửa hàng duyệt. Tồn chưa thay đổi.", Tone.Accent),
        _ => ("", "", Tone.Info)
    };
    private void SetSteps(string module, string rowState)
    {
        switch (module)
        {
            case "purchases": steps.Set(2, Tone.Accent, "Lập phiếu", "Chủ duyệt", "Kho nhận"); break;
            case "returns": steps.Set(1, Tone.Accent, "Tiếp nhận", "Kho kiểm tra", "Chủ duyệt", "Hoàn tất"); break;
            case "trade_ins": var at = rowState switch { "requested" => 0, "received" => 1, _ => 3 }; steps.Set(at, Tone.Accent, "Nhận máy", "Kiểm định", "Báo giá", at == 3 ? "Trả lại" : "Cấp số dư"); break;
            case "warranty": steps.Set(rowState == "received" ? 1 : 2, Tone.Accent, "Tiếp nhận", "Kiểm định", rowState == "replace" ? "Đổi máy" : "Sửa / đổi", "Trả máy"); break;
            default: steps.Set(1, Tone.Accent, "Kho đề nghị", "Chủ duyệt", "Cập nhật tồn"); break;
        }
    }
    private void FillLines(Work work)
    {
        var rows = new List<KitRow>();
        if (work.Module == "purchases" && PurchaseOrder.Current(work.Row))
            foreach (var item in new PurchaseOrder(work.Row).Lines)
                rows.Add(new KitRow(item.Id, item, new KitCell(item.Product, item.Sku, Bold: true), new KitCell(item.Remaining > 0 ? $"Còn {Kit.N(item.Remaining)}/{Kit.N(item.Ordered)}" : "Đủ " + Kit.N(item.Ordered), Color: item.Remaining > 0 ? Ui.Warning : Ui.Success)));
        else if (work.Module == "purchases" && lookups.ValueKind == JsonValueKind.Object)
            foreach (var item in Ui.Rows(lookups, "purchaseItems").Where(x => Ui.Text(x, "purchaseOrderId") == work.Id))
                rows.Add(new KitRow(Ui.Text(item, "id"), item, new KitCell(NameOf(Ui.Text(item, "name")), Ui.Text(item, "name"), Bold: true), new KitCell("Đặt " + Ui.Text(item, "quantity"))));
        else if (work.Module == "trade_ins")
            foreach (var item in new TradeCase(work.Row).Items)
                rows.Add(new KitRow(item.Id, item, new KitCell(item.Product, item.Identity, Bold: true), new KitCell(item.State == "received" ? "Chưa kiểm" : TradeLabels.ItemState(item.State), Color: Ui.Muted)));
        lines.Fill(rows);
        linesTitle.Text = work.Module == "trade_ins" ? $"Máy trong yêu cầu ({rows.Count})" : $"Hàng trong phiếu ({rows.Count} dòng)";
    }
    // The same commands as the module screens, limited to the step the server accepts next.
    private List<ActionSpec> Actions(Work work, string rowState) => work.Queue == "count" || work.Module is "warranty" or "trade_ins" or "purchases" ? [] : ModuleActions.For(work.Module)
        .Where(x => x.Roles.Contains(actor.Role) && ModuleActions.RequiresSelection(x) && ModuleActions.Available(x, work.Row))
        .Where(x => x.Command switch { "receive_trade_in" => rowState == "requested", "inspect_trade_in" => rowState == "received", "inspect_return" => rowState is "approved" or "received", _ => true }).ToList();
    private int ArrangeRecord(int width)
    {
        var flow = new SidePanel.Flow(this, width);
        flow.Put(code, true, this.S(28), 0);
        flow.Pair(when, state, Math.Min(flow.Width, state.Measure()), this.S(26), 10);
        flow.Put(steps, true, this.S(54), 10);
        flow.Put(facts, facts.Text.Length > 0, flow.Wrap(facts), 10);
        flow.Put(linesTitle, lines.Rows.Count > 0, this.S(26), 2);
        flow.Put(lines, lines.Rows.Count > 0, lines.Rows.Count * this.S(46) + 2, 4);
        return flow.Y;
    }
    private void ShowOrderStep()
    {
        var ready = orderPanel.State == "confirmed";
        orderPanel.Footer.Show(handoff, ready);
        orderPanel.Footer.Show(openOrder, true);
        orderPanel.Footer.Notice.Show(ready ? "Kiểm đủ hàng trước khi bàn giao." : "Đơn đã đổi trạng thái. Làm mới để cập nhật.", ready ? Tone.Info : Tone.Warn);
        orderPanel.Refit();
    }
    private Task OpenAsync() => current is { } work && !busy ? openRecord(work.Module, work.Id) : Task.CompletedTask;
    private async Task HandoffAsync()
    {
        if (busy || current is not { Queue: "out" } work || orderPanel.Data is not { } data) return;
        var context = new Dictionary<string, object?> { ["orderId"] = work.Id };
        await SendAsync(new ActionSpec("Bàn giao hàng", "handoff", [actor.Role], _ => context, []), data.GetProperty("order"), default, $"Đã bàn giao {work.Code}.", handoff);
    }
    private async Task RunAsync(ActionSpec? action)
    {
        if (busy || action is null || current is not { } work) return;
        await SendAsync(action, work.Row, null, $"Đã ghi nhận: {action.Label.ToLowerInvariant()} · {work.Code}.", first);
    }
    private async Task SendAsync(ActionSpec action, JsonElement row, JsonElement? ready, string done, Control source)
    {
        busy = true;
        try
        {
            var data = ready ?? JsonSerializer.SerializeToElement(new { });
            using (Ui.Busy(source, "Đang mở…"))
                if (ready is null && action.Fields.Any(f => f.Lookup is not null || f.Kind is FieldKind.PurchaseLines or FieldKind.ReceiptLines or FieldKind.QuoteLines)) data = await Api.GetAsync<JsonElement>("api/admin/lookups");
            if (IsDisposed || !Visible) return;
            using var form = new NativeCommandForm(Api, action, row, data);
            ActiveCommand = form;
            if (await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this) != DialogResult.OK || IsDisposed) return;
            sent = done;
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) { if (!IsDisposed) { Status.Text = Ui.Error(ex); Status.ForeColor = Ui.Danger; } return; }
        finally { ActiveCommand = null; busy = false; }
        await RefreshAsync();
        if (!IsDisposed) list.Focus();
    }
    internal override bool CanLeave() => ActiveCommand is null;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }
}
