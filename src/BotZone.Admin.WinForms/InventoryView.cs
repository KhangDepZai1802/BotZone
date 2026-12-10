using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

internal sealed record StockLot(string Id, string VariantId, string Sku, DateTimeOffset? Received, int OnHand, int Reserved, int Quarantine, string UnitCost)
{
    internal string Code => "Lô " + Kit.ShortId(Id);
}
internal sealed record StockUnit(string Id, string Serial, string Custody, string Condition, string LotId, string VariantId);
internal sealed record StockCount(string Id, string LotId, int Delta, string Reason, string Status, DateTimeOffset? Created)
{
    internal string Change => Signed(Delta);
    internal static string Signed(int value) => value > 0 ? "+" + Kit.N(value) : value < 0 ? "−" + Kit.N(Math.Abs(value)) : "0";
}
internal sealed class StockItem(string variantId, string sku, string name, int available)
{
    internal string VariantId => variantId;
    internal string Sku => sku;
    internal string Name => name;
    internal int Available => available;
    internal List<StockLot> Lots { get; } = [];
    internal List<StockUnit> Units { get; } = [];
    internal List<StockCount> Pending { get; } = [];
    internal int Reserved => Lots.Sum(x => x.Reserved);
    internal int Quarantine => Lots.Sum(x => x.Quarantine);
    internal int OnHand => Lots.Sum(x => x.OnHand);
    internal bool Low => available < 5;
}

// Kho & thiết bị: find by product or serial, read the quantities, then count one exact lot.
internal sealed class InventoryView : WorkspacePage
{
    private readonly Actor actor;
    private readonly Action<string> navigate;
    private readonly Func<string, string, Task> openRecord;
    private readonly bool canCount;
    private readonly StatStrip stats = new() { Name = "inventoryStats" };
    private readonly StatTile all, held, check, low, pending;
    private readonly SegmentTabs tabs = new() { Name = "inventoryTabs" };
    private readonly SearchField search = new("inventorySearch", "Quét hoặc tìm serial, SKU, tên", true);
    private readonly Card listCard = new(), detailCard = new();
    private readonly KitGrid items = new("stockItems", "Tồn kho theo phiên bản"), devices = new("stockDevices", "Thiết bị theo số máy");
    private readonly EmptyPanel empty = new("inventoryEmpty"), detailEmpty = new("inventoryDetailEmpty");
    private readonly ScrollArea detailScroll = new();
    private readonly Panel detailFooter = new() { BackColor = Ui.Surface };
    private readonly Label dName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), dSku = Kit.Text("", Kit.Small, Ui.Muted), dFacts = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label dLotsTitle = Kit.Text("", Kit.Strong), dHistoryTitle = Kit.Text("Kiểm kê của lô đang chọn", Kit.Strong), dHistoryNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label dSerial = Kit.Text("", Kit.Code), dExplain = Kit.Text("", Kit.Body);
    private readonly Tag dTag = new("stockState");
    private readonly StockBar dBar = new();
    private readonly StepStrip dSteps = new();
    private readonly KitGrid dLots = new("stockLots", "Lô hàng của phiên bản", height: 54), dHistory = new("lotCounts", "Lịch sử kiểm kê của lô", headers: false, openOnClick: true, height: 54);
    private readonly Button dBack, dDevices, dPrimary, dSecondary, dCopy;
    private readonly Notice dNotice = new("inventoryNotice");
    private readonly System.Windows.Forms.Timer debounce = new() { Interval = 250 };
    private List<StockItem> stock = [];
    private List<StockUnit> units = [];
    private Dictionary<string, StockItem> byVariant = [];
    private Dictionary<string, StockLot> lots = [];
    private string filter = "all", serverQuery = "", sentLot = "", sentMessage = "";
    private bool truncated, unitLimit, detailOpen, disposing, stackedLayout, showPrimary, showSecondary;
    private StockItem? current;
    private StockUnit? device;
    private CancellationTokenSource? historyRead;

    internal StockCountForm? ActiveCount { get; private set; }

    internal InventoryView(ApiClient api, Actor actor, Action<string> navigate, Func<string, string, Task> openRecord) : base(api, "Kho & thiết bị")
    {
        this.actor = actor;
        this.navigate = navigate;
        this.openRecord = openRecord;
        canCount = actor.Role == "warehouse_staff";
        Subtitle = canCount ? "Quét hoặc tìm hàng, xem số lượng thật và gửi đề nghị kiểm kê đúng lô." : "Xem hàng còn bán được, hàng đang giữ và đề nghị kiểm kê chờ duyệt.";
        AddAction(Ui.Button("Nhập hàng", (_, _) => navigate("purchases"))).Name = "openPurchases";
        AddAction(Ui.Button("Phiếu kiểm kê", (_, _) => navigate("stock_adjustments"))).Name = "openCounts";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));

        all = stats.Add("stockAll", "Có thể bán", () => SetFilter("all"));
        held = stats.Add("stockHeld", "Đang giữ cho đơn", () => SetFilter("held"));
        held.Short = "Đang giữ";
        check = stats.Add("stockCheck", "Chờ kiểm tra", () => SetFilter("check"));
        low = stats.Add("stockLow", "Sắp hết hàng", () => SetFilter("low"));
        pending = stats.Add("stockPending", "Kiểm kê chờ duyệt", () => SetFilter("pending"));
        pending.Short = "Chờ duyệt";
        tabs.Add("items", "Tồn theo sản phẩm");
        tabs.Add("devices", "Thiết bị theo serial");
        tabs.Changed += key => { if (key == "devices" && filter is "low" or "pending") filter = "all"; Bind(); };

        items.AddColumn("Product", "Sản phẩm", 38, 200);
        items.AddColumn("Available", "Có thể bán", 13, 98, true);
        items.AddColumn("Reserved", "Đang giữ", 12, 88, true);
        items.AddColumn("Quarantine", "Chờ kiểm tra", 14, 112, true);
        items.AddColumn("OnHand", "Trong lô", 12, 84, true);
        items.AddColumn("State", "Tình trạng", 18, 136);
        devices.AddColumn("Serial", "Serial / IMEI", 26, 190);
        devices.AddColumn("Product", "Sản phẩm", 34, 180);
        devices.AddColumn("Custody", "Vị trí", 20, 136);
        devices.AddColumn("Condition", "Tình trạng", 15, 104);
        devices.AddColumn("Received", "Ngày nhận", 14, 96);
        dLots.AddColumn("Lot", "Ngày nhận", 40, 104, sortable: false);
        dLots.AddColumn("OnHand", "Trong lô", 22, 80, true, false);
        dLots.AddColumn("Reserved", "Giữ", 16, 52, true, false);
        dLots.AddColumn("Quarantine", "Chờ KT", 20, 74, true, false);
        dHistory.AddColumn("Change", "Chênh lệch", 14, 54);
        dHistory.AddColumn("Reason", "Lý do", 56, 100);
        dHistory.AddColumn("State", "Trạng thái", 30, 96, true);

        items.RowSelected += x => { if (tabs.Selected == "items") ShowItem(x as StockItem); };
        devices.RowSelected += x => { if (tabs.Selected == "devices") ShowDevice(x as StockUnit); };
        foreach (var grid in new[] { items, devices }) grid.CellClick += (_, e) => { if (stackedLayout && e.RowIndex >= 0) { detailOpen = true; Rearrange(); } };
        items.RowOpened += _ => FocusDetail();
        devices.RowOpened += _ => FocusDetail();
        dLots.RowSelected += async _ => await ShowLotAsync();
        dLots.RowOpened += async _ => await CountAsync();
        dHistory.RowOpened += async x => await openRecord("stock_adjustments", ((StockCount)x).Id);
        search.Box.TextChanged += (_, _) => { debounce.Stop(); debounce.Start(); };
        debounce.Tick += async (_, _) => { debounce.Stop(); await SearchAsync(); };
        search.Submitted += async () => { debounce.Stop(); await SubmitSearchAsync(); };

        dBack = Ui.Button("← Danh sách", (_, _) => { detailOpen = false; Rearrange(); (tabs.Selected == "items" ? items : devices).Focus(); });
        dBack.Name = "inventoryBack";
        dDevices = Ui.Button("", (_, _) => ShowDevicesOfItem());
        dDevices.Name = "openItemDevices";
        dPrimary = Ui.Button("", async (_, _) => await PrimaryAsync(), true);
        dPrimary.Name = canCount ? "action_request_stock_adjustment" : "openPendingCount";
        dSecondary = Ui.Button("", (_, _) => Secondary());
        dSecondary.Name = "inventorySecondary";
        dCopy = Ui.Button("Chép số máy", (_, _) => CopySerial());
        dCopy.Name = "copySerial";
        foreach (var label in new[] { dName, dExplain, dFacts, dHistoryNote, dSerial }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        listCard.Controls.AddRange([items, devices, empty]);
        detailScroll.Body.Controls.AddRange([dName, dSku, dTag, dBar, dFacts, dSerial, dCopy, dSteps, dExplain, dLotsTitle, dLots, dDevices, dHistoryTitle, dHistory, dHistoryNote]);
        detailFooter.Controls.AddRange([dNotice, dPrimary, dSecondary]);
        detailCard.Controls.AddRange([dBack, detailScroll, detailFooter, detailEmpty]);
        Controls.AddRange([search, tabs, stats, listCard, detailCard]);
        listCard.Layout += (_, _) => { var inner = Rectangle.Inflate(listCard.ClientRectangle, -this.S(2), -this.S(6)); items.Bounds = devices.Bounds = empty.Bounds = inner; };
        detailCard.Layout += (_, _) => ArrangeDetail();
        VisibleChanged += (_, _) => { if (!Visible) { debounce.Stop(); historyRead?.Cancel(); } };
        ShowItem(null);
    }

    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var strip = stats.PreferredHeight(Compact);
        stats.SetBounds(area.Left, area.Top, area.Width, strip);
        var y = area.Top + strip + gap;
        var row = this.S(40);
        // The detail column runs the full height beside the search row; the list keeps the wider side.
        var panel = this.S(this.Logical(area.Width) < 1100 ? 340 : 408);
        stackedLayout = this.Logical(area.Width) < 860;
        var left = stackedLayout ? area.Width : area.Width - panel - gap;
        var showList = !stackedLayout || !detailOpen;
        tabs.Visible = search.Visible = listCard.Visible = showList;
        detailCard.Visible = !stackedLayout || detailOpen;
        detailCard.SetBounds(stackedLayout ? area.Left : area.Right - panel, y, stackedLayout ? area.Width : panel, Math.Max(this.S(120), area.Bottom - y));
        var tabWidth = Math.Min(tabs.PreferredWidth, left);
        tabs.SetBounds(area.Left, y, tabWidth, row);
        if (left - tabWidth > this.S(212)) search.SetBounds(area.Left + tabWidth + this.S(8), y, left - tabWidth - this.S(8), row);
        else { y += row + this.S(6); search.SetBounds(area.Left, y, left, row); }
        y += row + gap;
        listCard.SetBounds(area.Left, y, left, Math.Max(this.S(100), area.Bottom - y));
        FitColumns();
        var list = this.Logical(listCard.Width);
        devices.Columns["Received"]!.Visible = list >= 720;
        devices.Columns["Condition"]!.Visible = list >= 620;
        ArrangeDetail();
    }

    // The product name is read first; figures repeated in the detail column give way to it.
    private void FitColumns()
    {
        var list = this.Logical(listCard.Width);
        items.Columns["OnHand"]!.Visible = list >= 760;
        items.Columns["Quarantine"]!.Visible = list >= 700 || filter == "check";
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        var query = serverQuery;
        await LoadLatestAsync(async token =>
        {
            var more = false;
            var lotRows = Kit.AllRows(Api, "inventory", query, 10, token, x => more = x);
            var catalogue = Kit.AllRows(Api, "catalogue", "", 10, token);
            var counts = Kit.AllRows(Api, "stock_adjustments", "requested", 5, token);
            var lookups = Api.GetAsync<JsonElement>("api/admin/lookups", token);
            await Task.WhenAll(lotRows, catalogue, counts, lookups);
            return (lots: await lotRows, catalogue: await catalogue, counts: await counts, units: Ui.Rows(await lookups, "inventoryUnits"), more);
        }, data =>
        {
            truncated = data.more;
            unitLimit = data.units.Count >= 1000;
            byVariant = data.catalogue.Select(x => new StockItem(Ui.Text(x, "variant_id"), Ui.Text(x, "sku"), Ui.Text(x, "name"), Kit.Int(x, "available"))).DistinctBy(x => x.VariantId).ToDictionary(x => x.VariantId);
            lots = data.lots.Select(x => new StockLot(Ui.Text(x, "id"), Ui.Text(x, "variant_id"), Ui.Text(x, "sku"), Kit.When(x, "received_at"), Kit.Int(x, "qty_on_hand"), Kit.Int(x, "qty_reserved"), Kit.Int(x, "quarantine"), Ui.Text(x, "unit_cost_vnd"))).DistinctBy(x => x.Id).ToDictionary(x => x.Id);
            foreach (var lot in lots.Values.OrderByDescending(x => x.Received))
            {
                if (!byVariant.TryGetValue(lot.VariantId, out var item)) byVariant[lot.VariantId] = item = new StockItem(lot.VariantId, lot.Sku, lot.Sku, Math.Max(0, lot.OnHand - lot.Reserved));
                item.Lots.Add(lot);
            }
            units = data.units.Select(x => new StockUnit(Ui.Text(x, "id"), Ui.Text(x, "name"), Ui.Text(x, "custody_status"), Ui.Text(x, "condition_status"), Ui.Text(x, "lotId"), Ui.Text(x, "variantId"))).OrderBy(x => x.Serial, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var unit in units) if (byVariant.TryGetValue(unit.VariantId, out var item)) item.Units.Add(unit);
            foreach (var row in data.counts.Where(x => Ui.Text(x, "status") == "requested"))
            {
                var count = ReadCount(row);
                if (lots.TryGetValue(count.LotId, out var lot)) byVariant[lot.VariantId].Pending.Add(count);
            }
            stock = byVariant.Values.Where(x => !truncated || x.Lots.Count > 0).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Sku, StringComparer.OrdinalIgnoreCase).ToList();
            Summarise();
            Bind();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed)
        {
            empty.Set("Chưa tải được kho", Status.Text, "Thử lại", async () => await RefreshAsync());
            empty.Visible = true;
            empty.BringToFront();
        }
    }
    private static StockCount ReadCount(JsonElement row) => new(Ui.Text(row, "id"), Ui.Text(row, "lot_id"), Kit.Int(row, "quantity_delta"), Ui.Text(row, "reason"), Ui.Text(row, "status"), Kit.When(row, "created_at"));
    private void Summarise()
    {
        var sold = stock.Count(x => x.Available <= 0);
        var lowCount = stock.Count(x => x.Low);
        var quarantine = stock.Sum(x => x.Quarantine);
        var waiting = stock.Sum(x => x.Pending.Count);
        all.Set(Kit.N(stock.Sum(x => x.Available)), $"trong {Kit.N(stock.Count)} phiên bản");
        held.Set(Kit.N(stock.Sum(x => x.Reserved)), "đã dành cho đơn");
        check.Set(Kit.N(quarantine), "cách ly hoặc bảo hành", quarantine > 0 ? Tone.Warn : Tone.Neutral);
        low.Set(Kit.N(lowCount), $"phiên bản dưới 5 · {Kit.N(sold)} đã hết", lowCount > 0 ? Tone.Bad : Tone.Neutral);
        pending.Set(Kit.N(waiting), canCount ? "chờ chủ cửa hàng duyệt" : "cần bạn quyết định", waiting > 0 ? Tone.Accent : Tone.Neutral);
        tabs.SetCount("items", stock.Count);
        tabs.SetCount("devices", units.Count, unitLimit);
    }
    private static (string Text, Tone Tone) Level(StockItem item) =>
        item.Lots.Count == 0 && item.Available == 0 ? ("Chưa nhập lô nào", Tone.Neutral) : item.Available <= 0 ? ("Hết hàng", Tone.Bad) : item.Low ? ("Sắp hết", Tone.Warn) : ("Còn hàng", Tone.Good);
    internal static (string Text, Tone Tone) Custody(string value) => value switch
    {
        "available" => ("Sẵn sàng bán", Tone.Good), "reserved" => ("Đang giữ cho đơn", Tone.Info), "shipped" => ("Đã xuất kho", Tone.Neutral),
        "quarantine" => ("Chờ kiểm tra", Tone.Warn), "service" => ("Đang bảo hành", Tone.Warn), _ => (value, Tone.Neutral)
    };
    internal static string Condition(string value) => value switch { "new" => "Mới", "opened" => "Đã mở hộp", "used" => "Đã sử dụng", "faulty" => "Lỗi", _ => value };

    // ------------------------------------------------------------------ list
    private void SetFilter(string value)
    {
        filter = filter == value ? "all" : value;
        if (filter is "low" or "pending") tabs.Select("items", false);
        Bind();
        (tabs.Selected == "items" ? items : devices).Focus();
    }
    private string Query => search.Box.Text.Trim();
    private static bool Matches(StockItem x, string q) => q.Length == 0 || x.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || x.Sku.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Lots.Any(l => Kit.ShortId(l.Id).StartsWith(q, StringComparison.OrdinalIgnoreCase));
    private bool Matches(StockUnit x, string q) => q.Length == 0 || x.Serial.Contains(q, StringComparison.OrdinalIgnoreCase) || byVariant.TryGetValue(x.VariantId, out var item) && (item.Sku.Contains(q, StringComparison.OrdinalIgnoreCase) || item.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase));
    private void Bind()
    {
        if (disposing || IsDisposed || byVariant.Count == 0 && !HasLoaded) return;
        var q = Query;
        var onItems = tabs.Selected == "items";
        foreach (var (key, tile) in new[] { ("held", held), ("check", check), ("low", low), ("pending", pending) }) tile.Selected = filter == key;
        items.Visible = onItems;
        FitColumns();
        devices.Visible = !onItems;
        empty.Visible = false;
        if (onItems)
        {
            var visible = stock.Where(x => Matches(x, q) && filter switch { "held" => x.Reserved > 0, "check" => x.Quarantine > 0, "low" => x.Low, "pending" => x.Pending.Count > 0, _ => true }).ToList();
            if (filter == "low") visible = visible.OrderBy(x => x.Available).ToList();
            items.Fill(visible.Select(Row).ToList());
            if (visible.Count == 0)
            {
                var serials = q.Length == 0 ? 0 : units.Count(x => Matches(x, q));
                if (serials > 0) ShowEmpty("Không có sản phẩm khớp", $"“{q}” khớp {Kit.N(serials)} thiết bị theo serial.", "Xem thiết bị", () => tabs.Select("devices"));
                else ShowEmpty(q.Length > 0 ? "Không tìm thấy hàng" : "Không có hàng trong nhóm này", q.Length > 0 ? "Kiểm tra lại mã quét, hoặc tìm bằng tên, SKU, serial." : "Nhóm này đang trống. Chọn nhóm khác hoặc xem tất cả.", "Xem tất cả", ClearFilters);
            }
            Footer(visible.Count, stock.Count, "phiên bản");
        }
        else
        {
            var visible = units.Where(x => Matches(x, q) && filter switch { "held" => x.Custody == "reserved", "check" => x.Custody is "quarantine" or "service", _ => true }).ToList();
            devices.Fill(visible.Select(Row).ToList());
            if (visible.Count == 0) ShowEmpty(q.Length > 0 ? "Không tìm thấy thiết bị" : "Không có thiết bị trong nhóm này", q.Length > 0 ? "Kiểm tra lại serial / IMEI. Phụ kiện theo số lượng nằm ở Tồn theo sản phẩm." : "Chọn nhóm khác hoặc xem tất cả.", "Xem tất cả", ClearFilters);
            Footer(visible.Count, units.Count, "thiết bị");
        }
    }
    private void ClearFilters()
    {
        filter = "all";
        search.Box.Clear();
        debounce.Stop();
        if (serverQuery.Length > 0) { serverQuery = ""; _ = RefreshAsync(); } else Bind();
    }
    private void ShowEmpty(string heading, string text, string action, Action run)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
        ShowItem(null);
    }
    private void Footer(int shown, int total, string noun)
    {
        Status.ForeColor = Ui.Muted;
        var limit = truncated ? " · Kho có hơn 1.000 lô: gõ từ khóa để tìm trong toàn bộ kho" : unitLimit && tabs.Selected == "devices" ? " · Đang hiện 1.000 thiết bị đầu tiên" : "";
        Status.Text = (shown == total ? $"{Kit.N(total)} {noun}" : $"{Kit.N(shown)} / {Kit.N(total)} {noun}") + $" · Cập nhật {DateTime.Now:HH:mm}{limit} · Ctrl+F tìm hoặc quét · Enter sang chi tiết · F5 làm mới";
    }
    private static KitRow Row(StockItem x)
    {
        var level = Level(x);
        var state = x.Pending.Count > 0 ? new KitCell("Chờ duyệt kiểm kê", "", Tone.Accent, Order: 0) : new KitCell(level.Text, "", level.Tone, Order: level.Tone switch { Tone.Bad => 1, Tone.Warn => 2, Tone.Neutral => 3, _ => 4 });
        static KitCell Number(int value, Color? color = null, bool bold = false) => new(Kit.N(value), Color: color ?? (value == 0 ? Ui.Muted : null), Bold: bold, Order: value);
        return new(x.VariantId, x, new KitCell(x.Name, x.Sku, Bold: true), Number(x.Available, x.Available <= 0 ? Ui.Danger : x.Low ? Ui.Warning : Ui.Ink, true), Number(x.Reserved), Number(x.Quarantine, x.Quarantine > 0 ? Ui.Warning : null), Number(x.OnHand), state);
    }
    private KitRow Row(StockUnit x)
    {
        var item = byVariant.GetValueOrDefault(x.VariantId);
        var custody = Custody(x.Custody);
        var lot = lots.GetValueOrDefault(x.LotId);
        return new(x.Id, x, new KitCell(x.Serial, Mono: true), new KitCell(item?.Name ?? "Sản phẩm", item?.Sku ?? ""), new KitCell(custody.Text, "", custody.Tone, Order: x.Custody), new KitCell(Condition(x.Condition), Color: x.Condition == "new" ? Ui.Ink : Ui.Warning), new KitCell(Kit.Day(lot?.Received), Color: Ui.Muted, Order: lot?.Received ?? DateTimeOffset.MinValue));
    }
    private async Task SearchAsync()
    {
        if (disposing || IsDisposed) return;
        // A store with more lots than one load can hold searches on the server instead of only the loaded part.
        if (truncated || serverQuery.Length > 0) { serverQuery = Query; await RefreshAsync(); }
        else Bind();
    }
    private async Task SubmitSearchAsync()
    {
        var q = Query;
        if (q.Length == 0) return;
        var code = new string(q.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
        var unit = units.FirstOrDefault(x => x.Serial.Split(", ").Any(s => s.Equals(code, StringComparison.OrdinalIgnoreCase) || s.Equals(q, StringComparison.OrdinalIgnoreCase)));
        if (unit is not null)
        {
            filter = "all";
            tabs.Select("devices", false);
            Bind();
            devices.SelectKey(unit.Id);
            ShowDevice(unit);
            Status.ForeColor = Ui.Success;
            Status.Text = "Đã tìm thấy thiết bị " + unit.Serial + ". Quét mã tiếp theo để thay.";
            search.Box.SelectAll();
            detailOpen = true;
            Rearrange();
            return;
        }
        await SearchAsync();
        var grid = tabs.Selected == "items" ? items : devices;
        if (grid.Rows.Count > 0) grid.Focus(); else { search.Box.SelectAll(); search.Box.Focus(); }
    }
    internal void Reveal(string variantId, string filterKey = "all", string lotId = "")
    {
        filter = filterKey;
        search.Box.Clear();
        debounce.Stop();
        tabs.Select("items", false);
        Bind();
        if (variantId.Length > 0 && items.SelectKey(variantId)) ShowItem(byVariant.GetValueOrDefault(variantId));
        if (lotId.Length > 0) dLots.SelectKey(lotId);
        items.Focus();
    }
    private void ShowDevicesOfItem()
    {
        if (current is null) return;
        filter = "all";
        var sku = current.Sku;
        tabs.Select("devices", false);
        search.Box.Text = sku;
        debounce.Stop();
        detailOpen = false;
        Bind();
        Rearrange();
        devices.Focus();
    }

    // ---------------------------------------------------------------- detail
    private void ShowItem(StockItem? item)
    {
        if (disposing) return;
        current = item;
        device = null;
        historyRead?.Cancel();
        detailEmpty.Visible = item is null;
        detailScroll.Visible = detailFooter.Visible = item is not null;
        if (item is null)
        {
            detailEmpty.Set("Chưa chọn hàng", "Chọn một dòng trong danh sách để xem số lượng, lô hàng và lịch sử kiểm kê.");
            detailEmpty.BringToFront();
            ArrangeDetail();
            return;
        }
        var level = Level(item);
        dName.Text = item.Name;
        dSku.Text = "SKU " + item.Sku;
        dTag.Set(level.Text, level.Tone);
        dBar.Set(("Có thể bán", item.Available, Kit.Available), ("Đang giữ", item.Reserved, Kit.Held), ("Chờ kiểm tra", item.Quarantine, Kit.Check));
        dLotsTitle.Text = item.Lots.Count switch { 0 => "Chưa nhập lô nào", 1 => "Lô hàng", var n => $"{n} lô hàng · chọn lô cần kiểm kê" };
        var preferred = item.Lots.Any(x => x.Id == dLots.SelectedKey) ? dLots.SelectedKey : item.Pending.FirstOrDefault()?.LotId;
        dLots.Fill(item.Lots.Select(x => new KitRow(x.Id, x,
            new KitCell(Kit.Day(x.Received), item.Pending.FirstOrDefault(p => p.LotId == x.Id) is { } wait ? "Chờ duyệt " + wait.Change : x.Code),
            new KitCell(Kit.N(x.OnHand), Bold: true), new KitCell(Kit.N(x.Reserved), Color: x.Reserved == 0 ? Ui.Muted : null), new KitCell(Kit.N(x.Quarantine), Color: x.Quarantine == 0 ? Ui.Muted : Ui.Warning))).ToList(), preferred);
        dDevices.Text = dDevices.AccessibleName = $"Xem {Kit.N(item.Units.Count)} thiết bị theo serial";
        if (item.Lots.Count == 0) ShowFooter();
        ArrangeDetail();
        detailScroll.ToTop();
    }
    private StockLot? Lot => device is not null ? lots.GetValueOrDefault(device.LotId) : dLots.SelectedSource as StockLot;
    private async Task ShowLotAsync()
    {
        if (disposing || current is null || device is not null) return;
        var lot = Lot;
        ShowFooter();
        dHistory.Fill([]);
        dHistoryNote.Text = "";
        if (lot is null) { ArrangeDetail(); return; }
        dFacts.Text = decimal.TryParse(lot.UnitCost, out var cost) ? $"Giá vốn lô này {Ui.Money(lot.UnitCost)} · Giá trị tồn {Ui.Money((cost * lot.OnHand).ToString("0"))}" : "";
        historyRead?.Cancel();
        historyRead?.Dispose();
        historyRead = new();
        var token = historyRead.Token;
        dHistoryNote.Text = "Đang tải lịch sử kiểm kê…";
        ArrangeDetail();
        try
        {
            var rows = (await Kit.AllRows(Api, "stock_adjustments", lot.Id, 2, token)).Select(ReadCount).Where(x => x.LotId == lot.Id).OrderByDescending(x => x.Created).ToList();
            if (token.IsCancellationRequested || disposing || IsDisposed) return;
            dHistory.Fill(rows.Select(x => new KitRow(x.Id, x, new KitCell(x.Change, Bold: true, Color: x.Delta < 0 ? Ui.Danger : Ui.Success), new KitCell(x.Reason.ReplaceLineEndings(" "), Kit.Moment(x.Created)),
                new KitCell(x.Status switch { "requested" => "Chờ duyệt", "approved" => "Đã duyệt", "rejected" => "Từ chối", _ => x.Status }, "", x.Status switch { "approved" => Tone.Good, "rejected" => Tone.Bad, _ => Tone.Accent }))).ToList());
            dHistoryNote.Text = rows.Count == 0 ? "Lô này chưa có đề nghị kiểm kê nào." : "";
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            if (disposing || IsDisposed) return;
            dHistoryNote.Text = "Chưa tải được lịch sử kiểm kê: " + Ui.Error(ex);
        }
        ArrangeDetail();
    }
    private void ShowDevice(StockUnit? unit)
    {
        if (disposing) return;
        if (unit is null) { ShowItem(null); return; }
        historyRead?.Cancel();
        device = unit;
        current = byVariant.GetValueOrDefault(unit.VariantId);
        detailEmpty.Visible = false;
        detailScroll.Visible = detailFooter.Visible = true;
        var custody = Custody(unit.Custody);
        var lot = lots.GetValueOrDefault(unit.LotId);
        dName.Text = current?.Name ?? "Thiết bị";
        dSku.Text = current is null ? "" : "SKU " + current.Sku;
        dTag.Set(custody.Text, custody.Tone);
        dSerial.Text = unit.Serial.Replace(", ", "\n");
        dSteps.Set(unit.Custody switch { "available" => 0, "reserved" => 1, "shipped" => 2, _ => -1 }, custody.Tone == Tone.Neutral ? Tone.Accent : custody.Tone, "Trong kho", "Giữ cho đơn", "Đã xuất");
        var next = unit.Custody switch
        {
            "available" => "Máy đang ở kho và bán được.",
            "reserved" => "Máy đã dành cho một đơn. Chờ kho bàn giao, không bán cho khách khác.",
            "shipped" => "Máy đã bàn giao cho khách. Trả hàng hoặc bảo hành xử lý ở hồ sơ hậu mãi.",
            "quarantine" => "Máy đang tách khỏi hàng bán để kiểm tra.",
            "service" => "Máy đang ở bước bảo hành.",
            _ => ""
        };
        dExplain.Text = $"{next}\n\nTình trạng máy: {Condition(unit.Condition)}" + (lot is null ? "" : $"\nNhận kho: {Kit.Moment(lot.Received)}\n{lot.Code}");
        ShowFooter();
        ArrangeDetail();
        detailScroll.ToTop();
    }
    private void ShowFooter()
    {
        var lot = Lot;
        var waiting = current is null || lot is null ? [] : current.Pending.Where(x => x.LotId == lot.Id).ToList();
        var total = current?.Pending.Count ?? 0;
        if (lot is not null && sentLot == lot.Id) dNotice.Show(sentMessage, Tone.Good);
        else if (device is not null && waiting.Count > 0) dNotice.Show($"Lô của máy này đang có {waiting.Count} đề nghị chờ duyệt (" + string.Join(", ", waiting.Select(x => x.Change)) + ").", Tone.Accent);
        else if (current is { Low: true } && device is null) dNotice.Show(current.Available <= 0 ? "Phiên bản này đã hết hàng để bán." : $"Chỉ còn {Kit.N(current.Available)} sản phẩm có thể bán.", current.Available <= 0 ? Tone.Bad : Tone.Warn);
        else dNotice.Show("", Tone.Info);
        showPrimary = canCount ? lot is not null : total > 0;
        dPrimary.Text = dPrimary.AccessibleName = !canCount ? $"Duyệt kiểm kê ({total})" : device is null ? "Đề nghị kiểm kê lô này" : "Kiểm kê lô này";
        showSecondary = device is not null ? current is not null : current is { Low: true };
        dSecondary.Text = dSecondary.AccessibleName = device is not null ? "Xem tồn sản phẩm" : "Nhập thêm hàng";
        dPrimary.Visible = showPrimary;
        dSecondary.Visible = showSecondary;
    }
    private bool arrangingDetail;
    private void ArrangeDetail()
    {
        if (disposing || arrangingDetail || detailCard.Width < 40 || detailCard.Height < 40) return;
        arrangingDetail = true;
        try
        {
            var pad = this.S(16);
            var inner = new Rectangle(1, this.S(6), detailCard.Width - 2, detailCard.Height - this.S(12));
            dBack.Visible = stackedLayout;
            var top = inner.Top;
            if (stackedLayout) { var size = Kit.Fit(dBack); dBack.SetBounds(pad, top + this.S(2), size.Width, size.Height); top += size.Height + this.S(8); }
            detailEmpty.SetBounds(inner.Left, top, inner.Width, Math.Max(0, inner.Bottom - top));
            if (current is null && device is null) return;
            // The action area is laid out first and never scrolls away.
            var wide = inner.Width - pad * 2;
            var y = this.S(10);
            var noticeHeight = dNotice.Measure(wide);
            if (noticeHeight > 0) { dNotice.SetBounds(pad, y, wide, noticeHeight); y += noticeHeight + this.S(8); }
            var buttons = new List<Button>();
            if (showPrimary) buttons.Add(dPrimary);
            if (showSecondary) buttons.Add(dSecondary);
            var needed = buttons.Sum(x => Kit.Fit(x).Width) + this.S(8) * Math.Max(0, buttons.Count - 1);
            var sameRow = needed <= wide;
            var x0 = pad;
            foreach (var button in buttons)
            {
                var width = sameRow ? buttons.Count == 1 ? wide : (int)((wide - this.S(8) * (buttons.Count - 1)) * (Kit.Fit(button).Width / (float)buttons.Sum(x => Kit.Fit(x).Width))) : wide;
                button.SetBounds(x0, y, width, this.S(40));
                if (sameRow) x0 += width + this.S(8); else y += this.S(46);
            }
            if (sameRow && buttons.Count > 0) y += this.S(46);
            var footer = noticeHeight == 0 && buttons.Count == 0 ? 0 : y + this.S(2);
            detailFooter.SetBounds(inner.Left, inner.Bottom - footer, inner.Width, footer);
            detailScroll.SetBounds(inner.Left, top, inner.Width, Math.Max(0, inner.Bottom - footer - top));

            var isDevice = device is not null;
            var body = Math.Max(60, detailScroll.Width - pad * 2);
            y = this.S(8);
            void Place(Control control, bool show, int height, int after = 8, int width = 0)
            {
                control.Visible = show;
                if (!show) return;
                control.SetBounds(pad, y, width > 0 ? width : body, height);
                y += height + this.S(after);
            }
            int Wrap(Label label) => TextRenderer.MeasureText(label.Text.Length == 0 ? " " : label.Text, label.Font, new Size(body, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4);
            var lotCount = current?.Lots.Count ?? 0;
            Place(dName, true, Math.Min(Wrap(dName), this.S(56)), 2);
            var tag = Math.Min(body, dTag.Measure());
            dTag.Visible = dTag.Text.Length > 0;
            dTag.SetBounds(pad + body - tag, y, tag, this.S(26));
            Place(dSku, true, this.S(26), 12, Math.Max(this.S(60), body - tag - this.S(8)));
            Place(dBar, !isDevice, this.S(detailScroll.Height < this.S(330) ? 48 : 74), 6);
            Place(dFacts, !isDevice && actor.Role == "owner" && dFacts.Text.Length > 0 && lotCount > 0, Wrap(dFacts), 8);
            var copy = Kit.Fit(dCopy);
            dCopy.Visible = isDevice;
            dCopy.SetBounds(pad + body - copy.Width, y, copy.Width, copy.Height);
            Place(dSerial, isDevice, Math.Max(copy.Height, Wrap(dSerial)), 14, Math.Max(this.S(60), body - copy.Width - this.S(8)));
            Place(dSteps, isDevice, this.S(54), 12);
            Place(dExplain, isDevice, Wrap(dExplain), 10);
            // A narrow column drops figures that are zero in every lot; the bar above already says so.
            var cramped = this.Logical(body) < 330;
            dLots.Columns["Reserved"]!.Visible = !cramped || current is { Reserved: > 0 };
            dLots.Columns["Quarantine"]!.Visible = !cramped || current is { Quarantine: > 0 };
            Place(dLotsTitle, !isDevice && lotCount != 1, this.S(26), 2);
            Place(dLots, !isDevice && lotCount > 0, this.S(40) + Math.Min(4, lotCount) * this.S(54), 8);
            Place(dDevices, !isDevice && current is { Units.Count: > 0 }, Kit.Fit(dDevices).Height, 14, Math.Min(body, Kit.Fit(dDevices).Width));
            Place(dHistoryTitle, !isDevice && lotCount > 0, this.S(26), 2);
            Place(dHistory, !isDevice && dHistory.Rows.Count > 0, Math.Min(5, dHistory.Rows.Count) * this.S(54) + 2, 4);
            Place(dHistoryNote, !isDevice && lotCount > 0 && dHistoryNote.Text.Length > 0, Wrap(dHistoryNote), 2);
            detailScroll.SetHeight(y - this.S(2));
        }
        finally { arrangingDetail = false; }
    }
    private void FocusDetail()
    {
        detailOpen = true;
        Rearrange();
        if (showPrimary && dPrimary.CanFocus) dPrimary.Focus(); else if (dLots.CanFocus) dLots.Focus();
    }
    private void CopySerial()
    {
        if (device is null) return;
        try { Clipboard.SetText(device.Serial); Status.ForeColor = Ui.Success; Status.Text = "Đã chép " + device.Serial; }
        catch (System.Runtime.InteropServices.ExternalException) { Status.Text = "Bộ nhớ tạm đang bận. Hãy thử lại."; }
    }
    private async Task PrimaryAsync()
    {
        if (canCount) await CountAsync();
        else if (current is { } item && item.Pending.OrderByDescending(x => x.LotId == Lot?.Id).FirstOrDefault() is { } first) await openRecord("stock_adjustments", first.Id);
    }
    private void Secondary() { if (device is not null && current is not null) Reveal(current.VariantId); else navigate("purchases"); }
    private async Task CountAsync()
    {
        var lot = Lot;
        var item = current;
        if (!canCount || lot is null || item is null || ActiveCount is not null) return;
        using var form = new StockCountForm(Api, item, lot, item.Units.Where(x => x.LotId == lot.Id).ToList(), item.Pending.Where(x => x.LotId == lot.Id).ToList());
        ActiveCount = form;
        try { if (await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this) != DialogResult.OK || IsDisposed) return; }
        finally { ActiveCount = null; }
        sentLot = lot.Id;
        sentMessage = $"Đã gửi đề nghị {form.ChangeText}. Tồn chỉ đổi sau khi chủ cửa hàng duyệt.";
        await RefreshAsync();
        if (IsDisposed) return;
        if (device is null) dLots.SelectKey(lot.Id);
        ShowFooter();
        ArrangeDetail();
    }
    internal override bool HasPendingWrite => ActiveCount?.Submitting == true;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed)
    {
        if (managed && !disposing)
        {
            disposing = true;
            historyRead?.Cancel();
            historyRead?.Dispose();
            historyRead = null;
            debounce.Dispose();
        }
        base.Dispose(managed);
    }
}
