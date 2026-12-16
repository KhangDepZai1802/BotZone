using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

// Home of the owner: what needs a decision first, then money of the period, orders in progress and low stock.
internal sealed class OverviewView : WorkspacePage
{
    private sealed record Decision(string Kind, string Module, string Id, string Code, string Content, string Detail, string Amount, Tone Tone, string By, DateTimeOffset? Since);
    private sealed class Box<T>(T value) { internal T Value => value; }
    private static readonly (string State, string Title, string Detail)[] Stages =
    [
        ("pending", "Chờ xác nhận", "đơn mới"),
        ("reconciliation", "Kiểm tra thanh toán", "tiền chưa khớp"),
        ("confirmed", "Chờ bàn giao", "đã duyệt, chờ xuất kho"),
        ("handed_off", "Đã bàn giao", "đang giao khách")
    ];
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private readonly Action<InvoiceQuery> openInvoices;
    private readonly Action<DateTime, DateTime, string> openReport;
    private readonly Action<string> openOrders;
    private readonly Func<string, string, Task> openRecord;
    private readonly Action<string, string> openInventory;
    private readonly SegmentTabs periods = new() { Name = "periodTabs" };
    private readonly Button choosePeriod, refresh;
    private readonly ScrollArea scroll = new(Ui.Paper) { Name = "overviewScroll" };
    private readonly StatStrip stats = new() { Name = "ownerFigures" };
    private readonly StatTile issued, adjusted, net, waiting;
    private readonly Card decisionCard = new() { Title = "Việc cần xử lý", Name = "decisionCard" };
    private readonly KitGrid decisions = new("decisionList", "Việc đang chờ chủ cửa hàng: đơn hàng và các đề nghị cần duyệt", openOnClick: true, height: 52);
    private readonly Notice partial = new("decisionNotice");
    private readonly EmptyPanel empty = new("decisionEmpty");
    private readonly Card chartCard = new() { Title = "Giá trị hóa đơn", Name = "chartCard", BodyInset = 4 };
    private readonly TrendChart chart = new() { Name = "invoiceTrend" };
    private readonly Card stockCard = new() { Title = "Sắp hết hàng", Name = "stockCard" };
    private readonly KitGrid stock = new("lowStockList", "Sản phẩm sắp hết hàng", headers: false, openOnClick: true, height: 50);
    private readonly EmptyPanel stockEmpty = new("lowStockEmpty");
    private readonly Card orderCard = new() { Title = "Đơn hàng đang xử lý", Name = "orderCard", BodyInset = 6 };
    private readonly Pipeline pipeline = new() { Name = "orderPipeline" };
    private readonly Dictionary<string, StatTile> stages = [];
    private DateTime from, to; // "to" is exclusive
    private string period = "", periodName = "Tháng này";
    private OverviewMetric[] metricDetails = [];
    private bool disposing;

    internal OverviewView(ApiClient api, Action<InvoiceQuery> openInvoices, Action<DateTime, DateTime, string> openReport, Action<string> openOrders, Func<string, string, Task> openRecord, Action<string, string> openInventory) : base(api, "Tổng quan cửa hàng")
    {
        (this.openInvoices, this.openReport, this.openOrders, this.openRecord, this.openInventory) = (openInvoices, openReport, openOrders, openRecord, openInventory);
        refresh = AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        AddAction(Ui.Button("Xem báo cáo", (_, _) => openReport(from, to.AddDays(-1), "issued"), true)).Name = "openReports";
        foreach (var (key, text) in new[] { ("7", "7 ngày"), ("30", "30 ngày"), ("month", "Tháng này") }) periods.Add(key, text);
        periods.Select("month", false);
        periods.Changed += async key => { SetPeriod(key); await RefreshAsync(); };
        choosePeriod = Ui.Button("Đổi khoảng ngày", async (_, _) => await ChoosePeriodAsync());
        choosePeriod.Name = "choosePeriod";
        choosePeriod.Margin = Padding.Empty;

        issued = stats.Add("openIssued", "Tổng hóa đơn phát hành", () => openInvoices(Window()));
        issued.Short = "Hóa đơn phát hành";
        adjusted = stats.Add("openAdjustments", "Điều chỉnh giảm", () => openReport(from, to.AddDays(-1), "adjustments"));
        net = stats.Add("openNet", "Ròng phát sinh kỳ", () => openReport(from, to.AddDays(-1), "net"));
        waiting = stats.Add("openDecisions", "Việc cần xử lý", () => { scroll.ToTop(); decisions.Focus(); });

        decisions.AddColumn("Kind", "Loại việc", 31, 150);
        decisions.AddColumn("Content", "Nội dung", 42, 150);
        decisions.AddColumn("Amount", "Giá trị", 17, 122);
        decisions.AddColumn("Wait", "Đã chờ", 10, 92, true);
        decisions.AddColumn("Open", "", 3, 32, true, false);
        decisions.RowOpened += async x => { if (x is Decision item) await openRecord(item.Module, item.Id); };
        decisionCard.Controls.AddRange([partial, decisions, empty]);
        decisionCard.Layout += (_, _) => ArrangeDecisions();

        chartCard.SetBody(chart);
        var explain = Kit.Plain("Giải thích số liệu", "Giải thích số liệu", async (_, _) => { using var dialog = new OverviewMetricsDialog(metricDetails, period); await dialog.ShowDialogAsync(FindForm() ?? (IWin32Window)this); });
        explain.Name = "explainMetrics";
        chartCard.SetAction(explain);
        chart.AccessibleName = "Giá trị hóa đơn theo thời gian";
        chart.Opened += point => { if (point.Value != 0 && point.Key.Split('|') is [var start, var end]) openInvoices(new InvoiceQuery { FromInclusive = start, ToExclusive = end, Lifecycle = "issued" }); };

        stock.AddColumn("Product", "", 66, 130, sortable: false);
        stock.AddColumn("Left", "", 34, 92, sortable: false);
        stock.RowOpened += x => { if (x is string id) openInventory("low", id); };
        var allStock = Kit.Plain("Xem kho", "Mở danh sách sắp hết hàng", (_, _) => openInventory("low", ""));
        allStock.Name = "openLowStock";
        stockCard.SetAction(allStock);
        stockCard.Controls.AddRange([stock, stockEmpty]);
        stockCard.Layout += (_, _) => { var area = new Rectangle(this.S(2), this.S(48), Math.Max(0, stockCard.Width - this.S(4)), Math.Max(0, stockCard.Height - this.S(56))); stock.Bounds = stockEmpty.Bounds = area; };

        var allOrders = Kit.Plain("Tất cả đơn hàng", "Tất cả đơn hàng", (_, _) => openOrders(""));
        allOrders.Name = "openOrders";
        orderCard.SetAction(allOrders);
        foreach (var (state, title, _) in Stages) stages[state] = pipeline.Add("openStage_" + state, title, () => openOrders(state));
        orderCard.SetBody(pipeline);

        scroll.Body.Controls.AddRange([stats, decisionCard, orderCard, chartCard, stockCard]);
        Controls.AddRange([periods, choosePeriod, scroll]);
        periods.BringToFront();
        choosePeriod.BringToFront();
        empty.Set("Đang tải việc cần xử lý…", "");
        empty.Visible = true;
        empty.BringToFront();
        SetPeriod("month");
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var narrow = this.Logical(area.Width) < 860;
        var tabs = periods.PreferredWidth;
        var pick = Kit.Fit(choosePeriod);
        var line = this.S(36);
        var top = area.Top;
        if (narrow)
        {
            periods.SetBounds(area.Left, top, tabs, line);
            choosePeriod.SetBounds(periods.Right + this.S(8), top + (line - pick.Height) / 2, pick.Width, pick.Height);
            top += line + gap;
        }
        else
        {
            choosePeriod.SetBounds(refresh.Left - this.S(16) - pick.Width, refresh.Top, pick.Width, pick.Height);
            periods.SetBounds(choosePeriod.Left - this.S(8) - tabs, refresh.Top + (refresh.Height - line) / 2, tabs, line);
        }
        // The thin scroll bar lives in the page margin, so the cards keep their full width.
        scroll.SetBounds(area.Left, top, area.Width + this.S(14), Math.Max(this.S(80), area.Bottom - top));
        var width = area.Width;
        var strip = stats.PreferredHeight(Compact || narrow);
        stats.SetBounds(0, 0, width, strip);
        var y = strip + gap;
        var room = scroll.Height - y;
        var flow = this.S(126);
        if (narrow)
        {
            Place(decisionCard, 0, width, Math.Max(this.S(260), room - this.S(40)));
            Place(orderCard, 0, width, flow);
            Place(chartCard, 0, width, this.S(280));
            Place(stockCard, 0, width, this.S(56 + 50 * 4));
            scroll.SetHeight(y - gap);
            return;
        }
        var right = Math.Clamp((int)(width * .37), this.S(360), this.S(520));
        var left = width - right - gap;
        if (room >= this.S(430))
        {
            decisionCard.SetBounds(0, y, left, room - flow - gap);
            orderCard.SetBounds(0, y + room - flow, left, flow);
            var low = Math.Max(this.S(56 + 50 * 3), (int)(room * .42));
            chartCard.SetBounds(left + gap, y, right, room - low - gap);
            stockCard.SetBounds(left + gap, y + room - low, right, low);
            scroll.SetHeight(scroll.Height);
            return;
        }
        var first = Math.Max(this.S(220), room - gap - this.S(14)); // the next row of cards stays in sight
        var second = this.S(56 + 50 * 2);
        decisionCard.SetBounds(0, y, left, first);
        chartCard.SetBounds(left + gap, y, right, first);
        orderCard.SetBounds(0, y + first + gap, left, second);
        stockCard.SetBounds(left + gap, y + first + gap, right, second);
        scroll.SetHeight(y + first + gap + second);

        void Place(Control control, int x, int w, int height) { control.SetBounds(x, y, w, height); y += height + gap; }
    }
    private void ArrangeDecisions()
    {
        var y = this.S(48);
        var inner = Math.Max(60, decisionCard.Width - this.S(28));
        var note = partial.Measure(inner);
        if (note > 0) { partial.SetBounds(this.S(14), y, inner, note); y += note + this.S(6); }
        decisions.Bounds = empty.Bounds = new Rectangle(this.S(2), y, Math.Max(0, decisionCard.Width - this.S(4)), Math.Max(0, decisionCard.Height - y - this.S(8)));
        var logical = this.Logical(decisionCard.Width);
        decisions.Columns["Wait"]!.Visible = logical >= 520;
    }

    // ------------------------------------------------------------------ period
    private static DateTime Today => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
    private static string Iso(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private InvoiceQuery Window() => new() { FromInclusive = Iso(from), ToExclusive = Iso(to), Lifecycle = "issued" };
    private void SetPeriod(string key)
    {
        (from, periodName) = Preset(key);
        to = Today.AddDays(1);
        Describe(null);
    }
    private static (DateTime From, string Name) Preset(string key) => key switch { "7" => (Today.AddDays(-6), "7 ngày gần đây"), "30" => (Today.AddDays(-29), "30 ngày gần đây"), _ => (new DateTime(Today.Year, Today.Month, 1), "Tháng này") };
    private void Describe(DateTime? updated)
    {
        var last = to.AddDays(-1);
        period = $"{periodName} ({(from.Year == last.Year ? from.ToString("dd/MM") : from.ToString("dd/MM/yyyy"))} – {last:dd/MM/yyyy})";
        Subtitle = period + " · VND" + (updated is null ? "" : $" · Cập nhật {updated:HH:mm}");
    }
    private async Task ChoosePeriodAsync()
    {
        using var dialog = new OverviewPeriodDialog(from, to.AddDays(-1));
        if (await dialog.ShowDialogAsync(FindForm() ?? (IWin32Window)this) != DialogResult.OK) return;
        from = dialog.StartDate;
        to = dialog.EndDate.AddDays(1);
        // A range that equals one of the tabs is shown as that tab.
        if (to == Today.AddDays(1) && new[] { "month", "7", "30" }.FirstOrDefault(x => Preset(x).From == from) is { } key) { periods.Select(key, false); periodName = Preset(key).Name; }
        else { periods.Clear(); periodName = "Tùy chọn"; }
        Describe(null);
        await RefreshAsync();
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        var (first, end) = (from, to);
        await LoadLatestAsync(async token =>
        {
            var overview = Api.GetAsync<JsonElement>("api/admin/overview", token);
            var money = MoneyAsync(first, end, token);
            // Each secondary source may fail alone; a failed one is named on screen and never counted as zero.
            Task<List<JsonElement>?> Part(string module, string q = "", int pages = 5) => Kit.Optional(() => Kit.AllRows(Api, module, q, pages, token));
            var counts = Part("stock_adjustments", "requested");
            var purchases = Part("purchases", "draft");
            var returns = Part("returns", "inspected");
            var trades = Part("trade_ins");
            var warranty = Part("warranty", "replace");
            var refunds = Part("refunds", "", 10);
            var staff = Part("staff");
            // Orders still open are the owner's work too (D144: the owner can take an order from approval to delivery alone).
            var open = Kit.Optional(async () =>
            {
                var rows = new List<JsonElement>();
                foreach (var state in OpenStates) rows.AddRange((await Kit.AllRows(Api, "orders", state, 5, token)).Where(x => Ui.Text(x, "order_status") == state));
                // A handed-off order's next step depends on its parcel (start delivery, confirm, collect cash, failed, returned),
                // and the list names the goods: both only the order itself carries, so read the orders the way the order page does.
                var facts = await Task.WhenAll(rows.Where(x => OrderStep(x, null) is not null).Take(80).Select(async x =>
                {
                    try { return OrderFacts.From(await Api.GetAsync<JsonElement>("api/orders/" + Ui.Text(x, "id"), token), "owner"); }
                    catch (Exception e) when (e is not OperationCanceledException) { return null; }
                }));
                return new OpenOrders(rows, facts.OfType<OrderFacts>().ToDictionary(f => f.Id));
            });
            var catalogue = Part("catalogue");
            var lookups = Kit.Optional(async () => new Box<JsonElement>(await Api.GetAsync<JsonElement>("api/admin/lookups", token)));
            await Task.WhenAll(overview, money, counts, purchases, returns, trades, warranty, refunds, staff, catalogue, lookups, open);
            var inspected = await returns;
            var numbers = new Dictionary<string, string>();
            foreach (var id in (inspected ?? []).Where(x => Ui.Text(x, "state") == "inspected").Select(x => Ui.Text(x, "order_id")).Distinct().Take(10))
                if (await Kit.Optional(() => Kit.AllRows(Api, "orders", id, 1, token)) is { } found && found.FirstOrDefault(x => Ui.Text(x, "id") == id) is { ValueKind: JsonValueKind.Object } order) numbers[id] = Ui.Text(order, "order_no");
            return (overview: await overview, money: await money, counts: await counts, purchases: await purchases, returns: inspected, trades: await trades, warranty: await warranty, refunds: await refunds, staff: await staff, catalogue: await catalogue, lookups: await lookups, numbers, orders: await open);
        }, data =>
        {
            if ((first, end) != (from, to)) return;
            BindMoney(data.money.issued, data.money.adjusted, data.money.net, data.money.invoices);
            BindOrders(data.overview);
            var products = (data.catalogue ?? []).DistinctBy(x => Ui.Text(x, "sku")).ToDictionary(x => Ui.Text(x, "sku"), x => Ui.Text(x, "name"));
            BindStock(Ui.Rows(data.overview, "lowStock"), products);
            BindDecisions(data.orders, data.counts, data.purchases, data.returns, data.trades, data.warranty, data.refunds, data.staff, data.lookups?.Value, products, data.numbers);
            Describe(DateTime.Now);
            Status.ForeColor = Ui.Muted;
            Status.Text = $"Số tiền theo kỳ đã chọn; việc cần xử lý, đơn hàng và tồn kho là tình hình hiện tại · Cập nhật {DateTime.Now:HH:mm} · F5 làm mới";
            Rearrange();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed)
        {
            empty.Set("Chưa tải được tổng quan", Status.Text, "Thử lại", async () => await RefreshAsync());
            empty.Visible = true;
            empty.BringToFront();
            chart.Set([], "Chưa tải được số liệu hóa đơn.");
            stockEmpty.Set("Chưa tải được tồn kho", "");
            stockEmpty.Visible = true;
            stockEmpty.BringToFront();
        }
    }
    private async Task<(InvoiceStatisticsResult? issued, InvoiceStatisticsResult? adjusted, InvoiceStatisticsResult? net, List<InvoiceListItemDto>? invoices)> MoneyAsync(DateTime first, DateTime end, CancellationToken token)
    {
        var query = new InvoiceQuery { FromInclusive = Iso(first), ToExclusive = Iso(end) };
        async Task<InvoiceStatisticsResult?> Total(string metric) => await Kit.Optional(() => Api.PostAsync<InvoiceStatisticsResult>("api/admin/reports/invoices", new ReportRequest { Metric = metric, Query = query }, token));
        var sum = await Total("issued");
        var less = await Total("adjustments");
        var rest = await Total("net");
        // The reports API groups by month at the finest, so short periods are grouped by day from the invoice list.
        var daily = (end - first).TotalDays <= 62 ? await Kit.Optional(async () =>
        {
            var found = new List<InvoiceListItemDto>();
            for (var page = 1; page <= 5; page++)
            {
                var batch = await Api.PostAsync<InvoiceListResult>("api/admin/invoices/search", query with { Lifecycle = "issued", Page = page, PageSize = 100 }, token);
                found.AddRange(batch.Items);
                if (found.Count >= batch.MatchedCount) return new Box<List<InvoiceListItemDto>?>(found);
            }
            return new Box<List<InvoiceListItemDto>?>(null);
        }) : null;
        return (sum, less, rest, daily?.Value);
    }
    private static decimal Amount(string? text) => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : 0;
    private void BindMoney(InvoiceStatisticsResult? sum, InvoiceStatisticsResult? less, InvoiceStatisticsResult? rest, List<InvoiceListItemDto>? invoices)
    {
        Show(issued, sum, sum is null ? "" : $"{Kit.N(sum.Rows.Sum(x => x.InvoiceCount))} hóa đơn trong kỳ", Tone.Neutral);
        Show(adjusted, less, less is null ? "" : Amount(less.TotalVnd) == 0 ? "không có chứng từ giảm" : $"trên {Kit.N(less.Rows.Sum(x => x.InvoiceCount))} hóa đơn", Tone.Neutral);
        Show(net, rest, "phát hành trừ điều chỉnh giảm", rest is not null && Amount(rest.TotalVnd) < 0 ? Tone.Bad : Tone.Neutral);
        void Show(StatTile tile, InvoiceStatisticsResult? value, string detail, Tone tone) { if (value is null) tile.Set("—", "Không tải được · bấm Làm mới", Tone.Bad); else tile.Set(Ui.Money(value.TotalVnd), detail, tone); }
        string Figure(InvoiceStatisticsResult? value) => value is null ? "Không tải được" : Ui.Money(value.TotalVnd);
        metricDetails =
        [
            new("Tổng hóa đơn phát hành", Figure(sum), "Giá trị các hóa đơn được phát hành trong kỳ đã chọn."),
            new("Điều chỉnh giảm", Figure(less), "Số tiền giảm theo chứng từ điều chỉnh phát sinh trong kỳ."),
            new("Ròng phát sinh kỳ", Figure(rest), "Giá trị hóa đơn trừ khoản điều chỉnh giảm của kỳ. Có thể âm nếu điều chỉnh hóa đơn từ kỳ trước.")
        ];
        if (invoices is not null)
        {
            var days = invoices.Where(x => x.IssuedAt is not null).GroupBy(x => x.IssuedAt!.Value.ToOffset(TimeSpan.FromHours(7)).Date).ToDictionary(x => x.Key, x => (total: x.Sum(i => Amount(i.GrandTotalVnd)), count: x.Count()));
            chart.Set(Enumerable.Range(0, (int)(to - from).TotalDays).Select(i => from.AddDays(i)).Select(day =>
            {
                var (total, count) = days.GetValueOrDefault(day);
                return new TrendPoint(day.ToString("dd/MM"), char.ToUpper(day.ToString("dddd", Vi)[0], Vi) + day.ToString("dddd, dd/MM/yyyy", Vi)[1..], total, $"{Kit.N(count)} hóa đơn", Iso(day) + "|" + Iso(day.AddDays(1)));
            }), "Chưa có hóa đơn phát hành trong kỳ này.");
            chartCard.Title = "Giá trị hóa đơn theo ngày";
        }
        else if (sum is not null)
        {
            var months = sum.Rows.Select(x => (ok: DateTime.TryParse(x.Period, CultureInfo.InvariantCulture, DateTimeStyles.None, out var month), month, row: x)).Where(x => x.ok).OrderBy(x => x.month);
            chart.Set(months.Select(x =>
            {
                var start = x.month < from ? from : x.month;
                var end = x.month.AddMonths(1) > to ? to : x.month.AddMonths(1);
                return new TrendPoint(x.month.ToString("MM/yyyy"), $"Tháng {x.month:MM/yyyy}", Amount(x.row.TotalVnd), $"{Kit.N(x.row.InvoiceCount)} hóa đơn", Iso(start) + "|" + Iso(end));
            }), "Chưa có hóa đơn phát hành trong kỳ này.");
            chartCard.Title = "Giá trị hóa đơn theo tháng";
        }
        else chart.Set([], "Không tải được số liệu hóa đơn. Bấm Làm mới để thử lại.");
    }
    private void BindOrders(JsonElement overview)
    {
        var counts = Ui.Rows(overview, "orders").ToDictionary(x => Ui.Text(x, "order_status"), x => Kit.Int(x, "count"));
        foreach (var (state, _, detail) in Stages)
        {
            var number = counts.GetValueOrDefault(state);
            stages[state].Set(Kit.N(number), number == 0 ? "không có đơn" : detail, number == 0 || state is "confirmed" or "handed_off" ? Tone.Neutral : state == "reconciliation" ? Tone.Bad : Tone.Accent);
        }
        pipeline.Invalidate();
    }
    private void BindStock(List<JsonElement> low, Dictionary<string, string> products)
    {
        stockCard.SetPill($"{Kit.N(low.Count)} mã dưới 5", low.Count > 0 ? Tone.Warn : Tone.Good);
        stock.Fill(low.OrderBy(x => Amount(Ui.Text(x, "available"))).ThenBy(x => Ui.Text(x, "sku")).Select(x =>
        {
            var sku = Ui.Text(x, "sku");
            var left = Amount(Ui.Text(x, "available"));
            var name = products.GetValueOrDefault(sku) is { Length: > 0 } found ? found : sku;
            return new KitRow(Ui.Text(x, "id"), Ui.Text(x, "id"), new KitCell(name, name == sku ? "" : sku, Bold: true), new KitCell(left <= 0 ? "Hết hàng" : "Còn " + Kit.N(left), Color: left <= 0 ? Ui.Danger : Ui.Ink, Meter: (float)left / 5f));
        }).ToList());
        stockEmpty.Visible = low.Count == 0;
        if (low.Count == 0) { stockEmpty.Set("Tồn kho ổn", "Mọi sản phẩm đang bán còn từ 5 trở lên."); stockEmpty.BringToFront(); }
    }
    private static readonly string[] OpenStates = ["pending", "reconciliation", "confirmed", "handed_off"];
    private sealed record OpenOrders(List<JsonElement> Rows, Dictionary<string, OrderFacts> Facts);
    private void BindDecisions(OpenOrders? orders, List<JsonElement>? counts, List<JsonElement>? purchases, List<JsonElement>? returns, List<JsonElement>? trades, List<JsonElement>? warranty, List<JsonElement>? refunds, List<JsonElement>? staff, JsonElement? lookups, Dictionary<string, string> products, Dictionary<string, string> numbers)
    {
        if (disposing) return;
        var people = (staff ?? []).DistinctBy(x => Ui.Text(x, "id")).ToDictionary(x => Ui.Text(x, "id"), x => Ui.Text(x, "name"));
        string Person(string id) => id.Length == 0 ? "—" : people.GetValueOrDefault(id) is { Length: > 0 } name ? name : "Nhân viên kho";
        var missing = new List<string>();
        var items = new List<Decision>();
        // Each open order is listed once, under the step that waits for the shop. An order the customer still has to pay by
        // card or MoMo waits for the customer, and an order past its hold time is being expired by the system: neither is listed.
        Each(orders?.Rows, "đơn hàng", x => OrderStep(x, orders!.Facts) is not null, x =>
        {
            var (kind, detail, tone) = OrderStep(x, orders!.Facts)!.Value;
            var f = orders.Facts.GetValueOrDefault(Ui.Text(x, "id"));
            var goods = (f?.Goods ?? []).Where(g => !g.Care).ToList();
            var content = goods.Count == 0 ? "Đơn " + OrderPreview.Payment(Ui.Text(x, "payment_method")).ToLowerInvariant()
                : (goods[0].Quantity > 1 ? $"{goods[0].Quantity} × " : "") + goods[0].Name + (goods.Count > 1 ? $" +{goods.Count - 1} mặt hàng" : "");
            // How long the order has waited at this step: since delivery, hand-off, or since it was placed.
            var since = f is null ? null : Ui.Text(x, "order_status") == "handed_off" ? f.Delivered ?? f.HandedOff : null;
            Add(kind, "orders", x, Ui.Text(x, "order_no"), content, detail, Ui.Money(Ui.Text(x, "total_vnd")), tone, "—", since);
        });
        Each(counts, "kiểm kê", x => Ui.Text(x, "status") == "requested", x =>
        {
            var delta = Kit.Int(x, "quantity_delta");
            var sku = Ui.Text(x, "sku");
            Add("Duyệt kiểm kê", "stock_adjustments", x, "Phiếu " + Kit.ShortId(Ui.Text(x, "id")), products.GetValueOrDefault(sku) is { Length: > 0 } name ? name : sku, Ui.Text(x, "reason"), StockCount.Signed(delta) + " sản phẩm", delta < 0 ? Tone.Bad : Tone.Warn, Person(Ui.Text(x, "requested_by")));
        });
        Each(purchases, "nhập hàng", x => Ui.Text(x, "status") == "draft", x =>
        {
            var ordered = lookups is { } all ? Ui.Rows(all, "purchaseItems").Where(i => Ui.Text(i, "purchaseOrderId") == Ui.Text(x, "id")).Sum(i => Kit.Int(i, "quantity")) : 0;
            Add("Duyệt phiếu nhập", "purchases", x, Ui.Text(x, "code"), Ui.Text(x, "supplier"), "Nhà cung cấp", ordered > 0 ? $"{Kit.N(ordered)} sản phẩm" : "—", Tone.Info, "—");
        });
        Each(returns, "trả hàng", x => Ui.Text(x, "state") == "inspected", x =>
        {
            var eligible = Inspection(x, out var condition);
            var order = numbers.GetValueOrDefault(Ui.Text(x, "order_id")) is { Length: > 0 } number ? "Đơn " + number : "Đơn " + Kit.ShortId(Ui.Text(x, "order_id"));
            Add("Duyệt trả hàng", "returns", x, "Trả hàng " + Kit.ShortId(Ui.Text(x, "id")), order, string.Join(" · ", new[] { ModuleView.ValueLabel("reason", Ui.Text(x, "reason")), condition }.Where(t => t.Length > 0)), eligible is null ? "—" : eligible == true ? "Đủ điều kiện" : "Không đủ điều kiện", eligible switch { true => Tone.Good, false => Tone.Bad, _ => Tone.Neutral }, Person(Ui.Text(x, "inspected_by")));
        });
        var quotes = lookups is { } found ? Ui.Rows(found, "tradeInQuotes").Where(x => Ui.Text(x, "status") == "awaiting_approval").Select(x => Ui.Text(x, "requestId")).ToHashSet() : null;
        // A completed request can keep an older quote that was never approved.
        Each(quotes is null ? null : trades, "thu cũ", x => quotes!.Contains(Ui.Text(x, "id")) && Ui.Text(x, "state") is not ("completed" or "cancelled" or "rejected" or "closed"), x =>
            Add("Duyệt giá thu cũ", "trade_ins", x, "Thu cũ " + Kit.ShortId(Ui.Text(x, "id")), "Báo giá mới chờ duyệt", ModuleView.ValueLabel("reception_method", Ui.Text(x, "reception_method")), "—", Tone.Info, "—"));
        // A swap the owner already approved is the warehouse's to hand over, unless nothing is left to swap in (D16).
        Each(warranty, "bảo hành", x => Ui.Text(x, "state") == "replace" && (!CareCase.Flag(x, "approved") || Kit.Int(x, "available") <= 0), x =>
        {
            var care = new CareCase(x);
            var by = Ui.Text(care.Last("unrepairable"), "by");
            Add(care.Approved ? "Hoàn tiền Care" : "Duyệt đổi máy", "warranty", x, care.OrderNo, care.Product, care.Description, !CareCase.Current(x) ? "—" : care.OutOfStock ? "Hết máy để đổi" : $"Còn {Kit.N(care.Available)} máy", Tone.Warn, by.Length > 0 ? Person(by) : "Nhân viên kho");
        });
        // A failed try stops being work once the same credit note, or the same cancelled order, is refunded.
        static string Case(JsonElement x) => Ui.Text(x, "order_id") + ":" + Ui.Text(x, "credit_note_id");
        var paid = (refunds ?? []).Where(x => Ui.Text(x, "status") == "completed").Select(Case).ToHashSet();
        Each(refunds, "hoàn tiền", x => Ui.Text(x, "status") == "failed" && !paid.Contains(Case(x)), x =>
            Add("Hoàn tiền chưa xong", "refunds", x, "Hoàn tiền " + Kit.ShortId(Ui.Text(x, "id")), "Đơn " + Ui.Text(x, "order_no"), "Lần hoàn tiền trước bị lỗi", Ui.Money(Ui.Text(x, "amount_vnd")), Tone.Bad, Person(Ui.Text(x, "approved_by"))));

        items = items.OrderBy(x => x.Since ?? DateTimeOffset.MaxValue).ToList();
        decisions.Fill(items.Select(x => new KitRow(x.Module + ":" + x.Id, x,
            new KitCell(x.Kind, x.Code, Bold: true), new KitCell(x.Content, x.By == "—" ? x.Detail : x.By + " · " + x.Detail), new KitCell(x.Amount, Color: x.Tone == Tone.Info ? null : Kit.Ink(x.Tone), Bold: true),
            new KitCell(Kit.Waiting(x.Since) is { Length: > 0 } waited ? waited : "—", Color: Ui.Muted, Order: x.Since is null ? 0 : -x.Since.Value.ToUnixTimeSeconds()), new KitCell("›"))).ToList());
        partial.Show(missing.Count == 0 ? "" : $"Chưa tải được: {string.Join(", ", missing)}. Danh sách có thể thiếu việc, hãy bấm Làm mới.", Tone.Warn);
        decisionCard.SetPill(missing.Count > 0 ? $"{items.Count}+ việc" : items.Count == 0 ? "Đã xong" : $"{items.Count} việc", missing.Count > 0 ? Tone.Warn : items.Count == 0 ? Tone.Good : Tone.Accent);
        decisionCard.Note = items.Count > 1 ? "Chờ lâu nhất ở trên" : "";
        var oldest = items.FirstOrDefault(x => x.Since is not null);
        if (missing.Count > 0) waiting.Set(items.Count > 0 ? Kit.N(items.Count) + "+" : "—", "Chưa tải đủ · bấm Làm mới", Tone.Bad);
        else waiting.Set(Kit.N(items.Count), oldest is null ? "không có việc chờ" : "chờ lâu nhất " + Kit.Waiting(oldest.Since), items.Count > 0 ? Tone.Accent : Tone.Good);
        empty.Visible = items.Count == 0;
        if (items.Count == 0)
        {
            if (missing.Count > 0) empty.Set("Chưa tải được việc cần xử lý", "Bấm thử lại để tải đầy đủ.", "Thử lại", async () => await RefreshAsync());
            else empty.Set("Không có việc chờ xử lý", "Đơn cần duyệt, bàn giao hoặc xác nhận giao, và các đề nghị kiểm kê, nhập hàng, trả hàng, thu cũ, bảo hành cần bạn duyệt sẽ hiện ở đây.");
            empty.BringToFront();
        }
        ArrangeDecisions();

        void Each(List<JsonElement>? rows, string label, Func<JsonElement, bool> match, Action<JsonElement> add)
        {
            if (rows is null) { missing.Add(label); return; }
            foreach (var row in rows.Where(match)) add(row);
        }
        void Add(string kind, string module, JsonElement row, string code, string content, string detail, string amount, Tone tone, string by, DateTimeOffset? since = null) => items.Add(new Decision(kind, module, Ui.Text(row, "id"), code, content, detail, amount, tone, by, since ?? Kit.When(row, "created_at")));
    }
    /// <summary>What an open order waits for from the shop, as the order page names it; null when it waits for nobody here.</summary>
    private static (string Kind, string Detail, Tone Tone)? OrderStep(JsonElement order, IReadOnlyDictionary<string, OrderFacts>? read)
    {
        var awaiting = order.TryGetProperty("awaiting_payment", out var flag) && flag.ValueKind == JsonValueKind.True;
        var method = Ui.Text(order, "payment_method");
        switch (Ui.Text(order, "order_status"))
        {
            case "pending":
                if (Kit.When(order, "expires_at") is { } until && until <= DateTimeOffset.UtcNow) return null;
                if (awaiting) return method == "banking" ? ("Nhận tiền & duyệt", "Chờ chuyển khoản · kiểm tra rồi duyệt", Tone.Warn) : null;
                return ("Duyệt đơn", method == "cod" ? "Đơn mới · khách trả khi nhận hàng" : "Đơn mới · đã thu đủ tiền", Tone.Accent);
            case "reconciliation": return ("Đối soát thanh toán", "Tiền về sau khi đơn hết hạn · cần hoàn", Tone.Bad);
            case "confirmed": return ("Bàn giao vận chuyển", "Đã duyệt · lấy hàng, tạo vận đơn", Tone.Info);
            case "handed_off" when read is not null && read.TryGetValue(Ui.Text(order, "id"), out var f):
                return f.Parcel switch
                {
                    "handed_off" => ("Giao cho khách", "Đã bàn giao · chờ bắt đầu giao", Tone.Info),
                    "in_transit" => ("Xác nhận giao hàng", "Đang giao · chờ khách nhận hàng", Tone.Info),
                    "delivered" when !f.Paid => ("Thu tiền khi giao", $"Khách đã nhận · thu {Ui.Money(f.CashDue.ToString())}", Tone.Warn),
                    "failed" => ("Giao không thành", "Giao lại hoặc ghi đã thu hồi", Tone.Bad),
                    "returned" when f.Inspected is null => ("Kiểm kiện thu hồi", "Hàng đã về · mở kiện, ghi tình trạng", Tone.Bad),
                    "returned" => ("Chốt đơn giao không thành", "Đã kiểm kiện · chốt, quyết định nhập tồn", Tone.Bad),
                    _ => null,
                };
            case "handed_off":
                // The order could not be read: still list it, by what the journal knows.
                return Kit.When(order, "delivered_at") is null
                    ? ("Theo dõi giao hàng", "Đã bàn giao · mở đơn xem bước giao", Tone.Info)
                    : ("Thu tiền khi giao", "Khách đã nhận · ghi tiền đã thu", Tone.Warn);
            default: return null;
        }
    }
    private static bool? Inspection(JsonElement row, out string condition)
    {
        condition = "";
        try
        {
            if (!row.TryGetProperty("inspection_result", out var value)) return null;
            using var parsed = value.ValueKind == JsonValueKind.String ? JsonDocument.Parse(value.GetString() ?? "{}") : null;
            var result = parsed?.RootElement ?? value;
            if (result.ValueKind != JsonValueKind.Object) return null;
            condition = Ui.Text(result, "condition") switch { "new" => "Nguyên trạng", "opened" => "Đã mở hộp", "used" => "Đã sử dụng", "faulty" => "Lỗi", var other => other };
            return result.TryGetProperty("eligible", out var eligible) ? eligible.ValueKind == JsonValueKind.True : null;
        }
        catch (JsonException) { return null; }
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }

    /// <summary>The steps an order goes through, in order. Each step opens its own list.</summary>
    private sealed class Pipeline : Panel
    {
        private readonly List<StatTile> steps = [];
        internal Pipeline() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; }
        internal StatTile Add(string name, string caption, Action open)
        {
            var tile = new StatTile(name, caption);
            tile.Click += (_, _) => open();
            steps.Add(tile);
            Controls.Add(tile);
            return tile;
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (steps.Count == 0) return;
            var between = this.S(14);
            var width = (Width - between * (steps.Count - 1)) / (float)steps.Count;
            for (var i = 0; i < steps.Count; i++)
            {
                steps[i].Compact = Height < this.S(88);
                steps[i].SetBounds((int)(i * (width + between)), 0, (int)width, Height);
            }
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            foreach (var step in steps.Skip(1)) Kit.Chevron(e.Graphics, this, step.Left - this.S(5), Math.Min(Height / 2, this.S(42)), Ui.Muted);
        }
    }
}
