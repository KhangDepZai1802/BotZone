using System.Collections;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;
using BotZone.Contracts;

internal sealed partial class Harness
{
    // Modules 17 and 18 (D51, D52), read only. Every figure on the six boards of Báo cáo hoạt động is compared with the same
    // operations read asked directly; stock has no period (F18); the best-seller ranking and "Xem theo kỳ"; and in 17 the
    // invoices a period opens add up to that period's figure for order staff (F17).
    private async Task ReportChecks(ApiClient owner, Form ownerMain)
    {
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        static decimal Dec(JsonElement row, string key) => row.TryGetProperty(key, out var v) ? v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : decimal.Parse(v.GetString() ?? "0", NumberStyles.Number, CultureInfo.InvariantCulture) : 0;
        static int Int(JsonElement row, string key) => (int)Dec(row, key);
        static string Text(JsonElement row, string key) => row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : "";
        static object? Item(object tuple, string name) => tuple.GetType().GetField(name)!.GetValue(tuple);
        var vi = StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), true);

        async Task<Control> Open(Form main, string role)
        {
            await Call(main, "NavigateAsync", "operational_reports", null); await Settle();
            var page = (Control)Property(main, "CurrentPage")!;
            Check("reports-page-is-operational-" + role, page.GetType().Name == "OperationalReportsView", new { page = page.GetType().Name });
            return page;
        }
        async Task Select(Control page, string kind)
        {
            await Call(page, "SelectReportAsync", kind);
            await Until(() => Property(page, "Loaded") is { } data && (string)Property(data, "Kind")! == kind && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "The " + kind + " report did not load.");
            await Settle();
        }
        async Task<List<JsonElement>> Read(ApiClient api, Control page, string kind)
        {
            var from = Field<DateTimePicker>(page, "from").Value.Date; var to = Field<DateTimePicker>(page, "to").Value.Date;
            var url = $"api/admin/reports/operations?kind={kind}" + (kind == "inventory" ? "" : $"&from={from:yyyy-MM-dd}&to={to.AddDays(1):yyyy-MM-dd}") + "&q=";
            return (await api.GetAsync<JsonElement>(url)).GetProperty("rows").EnumerateArray().ToList();
        }
        object Board(Control page) => Property(page, "Board")!;
        List<object> List(object owner, string name) => ((IEnumerable)Property(owner, name)!).Cast<object>().ToList();
        static object? P(object value, string name) => value.GetType().GetProperty(name)!.GetValue(value);

        // ── Owner: the six boards ──
        var page = await Open(ownerMain, "owner");
        var kinds = ((IEnumerable<string>)Property(page, "ReportKinds")!).ToList();
        Check("reports-owner-six-kinds-in-order", kinds.SequenceEqual(["inventory", "margin", "top_products", "promotions", "trade_in", "warranty"]), kinds);

        // Stock (F18): no period on screen, a date change asks nothing, figures by SKU equal the read.
        await Select(page, "inventory");
        Check("reports-stock-has-no-period", !(bool)Property(page, "PeriodReport")! && !Field<Control>(page, "fromFrame").Visible && !Field<Control>(page, "toFrame").Visible
            && Field<Control>(page, "snapshot") is { Visible: true } note && note.Text.Contains("không theo ngày", StringComparison.Ordinal), new { text = Field<Control>(page, "snapshot").Text });
        var before = requests.Entries.Length; var loadedBefore = Property(page, "Loaded");
        var fromPicker = Field<DateTimePicker>(page, "from"); var original = fromPicker.Value; fromPicker.Value = original.AddMonths(-3); await Task.Delay(700); await Settle();
        Check("reports-stock-date-change-asks-nothing", requests.Entries.Length == before && ReferenceEquals(loadedBefore, Property(page, "Loaded")), new { before, after = requests.Entries.Length });
        fromPicker.Value = original; await Task.Delay(700); await Settle();
        var stockRows = await Read(owner, page, "inventory"); var stock = Board(page); var lines = List(stock, "Lines");
        var bySku = stockRows.GroupBy(r => Text(r, "sku")).ToDictionary(g => g.Key, g => (A: g.Sum(r => Int(r, "available")), R: g.Sum(r => Int(r, "reserved")), Q: g.Sum(r => Int(r, "quarantine")), V: g.Sum(r => Dec(r, "stock_value_vnd")), Lots: g.Count(r => Int(r, "available") + Int(r, "reserved") + Int(r, "quarantine") > 0)));
        Check("reports-stock-one-line-per-sku", lines.Count == bySku.Count && lines.All(l => bySku.TryGetValue((string)P(l, "Sku")!, out var s)
            && (int)P(l, "Available")! == s.A && (int)P(l, "Reserved")! == s.R && (int)P(l, "Quarantine")! == s.Q && (decimal)P(l, "Value")! == s.V && (int)P(l, "Lots")! == s.Lots), new { lines = lines.Count, skus = bySku.Count });
        var filter = Field<object>(stock, "filter"); var counts = ((IEnumerable)Property(filter, "Items")!).Cast<object>().ToDictionary(x => (string)Property(x, "Key")!, x => (string)Property(x, "CountText")!);
        Check("reports-stock-filter-counts", counts["all"] == bySku.Count.ToString(CultureInfo.InvariantCulture) && counts["out"] == bySku.Count(x => x.Value.A == 0).ToString(CultureInfo.InvariantCulture) && counts["check"] == bySku.Count(x => x.Value.Q > 0).ToString(CultureInfo.InvariantCulture), counts);
        Check("reports-stock-owner-sees-value", Field<DataGridView>(stock, "grid").Columns["value"]!.Visible);
        // Same-named variants stay apart; lots of one SKU add up; no rows give no lines.
        var fixture = new[] { new { product_name = "iPhone 16", sku = "PHONE-128", available = 2 }, new { product_name = "iPhone 16", sku = "PHONE-128", available = 3 }, new { product_name = "iPhone 16", sku = "PHONE-256", available = 7 } }.Select(r => JsonSerializer.SerializeToElement(r)).ToList();
        var group = stock.GetType().GetMethod("Group", Static)!; var grouped = ((IEnumerable)group.Invoke(null, [fixture])!).Cast<object>().ToList();
        Check("reports-stock-same-name-variants-apart", grouped.Count == 2 && grouped.All(x => (string)P(x, "Name")! == "iPhone 16") && grouped.Any(x => (string)P(x, "Sku")! == "PHONE-128" && (int)P(x, "Available")! == 5));
        Check("reports-stock-empty-group", ((IEnumerable)group.Invoke(null, [new List<JsonElement>()])!).Cast<object>().Any() == false);

        // Margin: the bridge adds up to the read; every product line equals its row; sold − returned = net (D52).
        await Select(page, "margin");
        var marginRows = await Read(owner, page, "margin"); var margin = Board(page);
        var figures = Property(Property(margin, "Bridge")!, "Figures")!;
        Check("reports-margin-bridge-totals", (decimal)Item(figures, "Item1")! == marginRows.Sum(r => Dec(r, "product_net_vnd")) && (decimal)Item(figures, "Item2")! == marginRows.Sum(r => Dec(r, "cost_vnd"))
            && (decimal)Item(figures, "Item3")! == marginRows.Sum(r => Dec(r, "gross_margin_vnd")) && (decimal)Item(figures, "Item4")! == marginRows.Sum(r => Dec(r, "care_replacement_cost_vnd")), new { revenue = Item(figures, "Item1"), cost = Item(figures, "Item2"), margin = Item(figures, "Item3") });
        Check("reports-margin-d52-sold-minus-returned", marginRows.Count > 0 && marginRows.All(r => Int(r, "sold_quantity") - Int(r, "returned_quantity") == Int(r, "net_quantity")), marginRows.Select(r => new { n = Text(r, "name"), s = Int(r, "sold_quantity"), r = Int(r, "returned_quantity"), net = Int(r, "net_quantity") }));
        var marginLines = List(margin, "Lines");
        Check("reports-margin-lines-by-margin", marginLines.Count == marginRows.Count && marginLines.Select(l => (decimal)P(l, "Margin")!).SequenceEqual(marginRows.Select(r => Dec(r, "gross_margin_vnd")).OrderByDescending(x => x)));

        // Best sellers: ranked by sold after returns, only products sold or returned, the podium is the first three.
        await Select(page, "top_products");
        var topRows = await Read(owner, page, "top_products"); var best = Board(page);
        var want = topRows.Where(r => Int(r, "sold_quantity") != 0 || Int(r, "returned_quantity") != 0).OrderByDescending(r => Int(r, "net_quantity")).ThenByDescending(r => Int(r, "sold_quantity")).ThenByDescending(r => Dec(r, "product_net_vnd")).ThenBy(r => Text(r, "name"), vi).Select(r => Text(r, "id")).ToList();
        var ranked = List(best, "Ranked").Select(l => (string)P(l, "Id")!).ToList();
        Check("reports-best-ranking", ranked.SequenceEqual(want) && ranked.Count > 0, new { ranked, want });
        Check("reports-best-idle-count", (int)Property(best, "Idle")! == topRows.Count - want.Count, new { idle = Property(best, "Idle"), rows = topRows.Count });
        Check("reports-best-podium-first-three", List(Field<object>(best, "podium"), "Leaders").Select(l => (string)P(l, "Id")!).SequenceEqual(want.Take(3)));
        var rankLines = List(best, "Ranked"); var bestGrid = Field<DataGridView>(best, "grid");
        Check("reports-best-sold-returned-shown", rankLines.All(l => (int)P(l, "Sold")! - (int)P(l, "Returned")! == (int)P(l, "Net")!) && bestGrid.Columns.Cast<DataGridViewColumn>().Select(c => c.Name).SequenceEqual(["rank", "name", "flow", "revenue", "cost", "margin"]));

        // Promotions: one card per code with the read's counts and discount.
        await Select(page, "promotions");
        var promoRows = await Read(owner, page, "promotions"); var promo = List(Board(page), "Lines");
        Check("reports-promotions-codes", promo.Count == promoRows.Count && promoRows.All(r => promo.Any(l => (string)P(l, "Code")! == Text(r, "code_normalized") && (int)P(l, "Consumed")! == Int(r, "consumed")
            && (int)P(l, "Reserved")! == Int(r, "reserved") && (int)P(l, "Released")! == Int(r, "released") && (decimal)P(l, "Discount")! == Dec(r, "consumed_discount_vnd"))), new { shown = promo.Count, rows = promoRows.Count });

        // Trade-in: each step holds the cases now in that state; every case is in one step.
        await Select(page, "trade_in");
        var tradeRows = await Read(owner, page, "trade_in"); var trade = Board(page);
        var steps = List(Property(trade, "Rail")!, "Steps");
        Check("reports-trade-steps", steps.All(s => (int)Item(s, "Item3")! == tradeRows.Count(r => Text(r, "state") == (string)Item(s, "Item1")!)) && steps.Sum(s => (int)Item(s, "Item3")!) == tradeRows.Count,
            steps.Select(s => new { key = Item(s, "Item1"), count = Item(s, "Item3") }));
        Check("reports-trade-cases", List(trade, "Cases").Count == tradeRows.Count);

        // Care: outcome groups add up to the cases; each group holds its states.
        await Select(page, "warranty");
        var careRows = await Read(owner, page, "warranty"); var care = Board(page);
        var outcomes = (Array)care.GetType().GetField("Outcomes", Static)!.GetValue(null)!;
        var parts = List(Property(care, "Ring")!, "Parts");
        var groups = outcomes.Cast<object>().Select(o => (Label: (string)Item(o, "Item2")!, States: (string[])Item(o, "Item3")!)).ToList();
        Check("reports-care-outcomes", parts.Count == groups.Count && parts.Select((p, i) => (int)Item(p, "Item2")! == careRows.Count(r => groups[i].States.Contains(Text(r, "state")))).All(x => x) && parts.Sum(p => (int)Item(p, "Item2")!) == careRows.Count,
            parts.Select(p => new { label = Item(p, "Item1"), count = Item(p, "Item2") }));

        // Layout: no board scrolls sideways; at 1366×768 each fits without the page scrolling; captures at three sizes.
        foreach (var (w, h, tag) in new[] { (1920, 1000, "wide"), (1366, 768, "1366"), (1000, 720, "compact") })
        {
            ownerMain.WindowState = FormWindowState.Normal; ownerMain.Size = new Size(w, h); await Foreground(ownerMain); await Settle();
            foreach (var kind in kinds)
            {
                await Select(page, kind); var board = (ScrollableControl)Board(page);
                Check($"reports-{kind}-{tag}-no-sideways-scroll", !board.HorizontalScroll.Visible && !ScrollsSideways(board));
                if (tag == "1366") Check($"reports-{kind}-1366-fits", !board.VerticalScroll.Visible, new { board.Height, board.DisplayRectangle });
                await Capture(ownerMain, $"reports-{kind}-{tag}");
            }
        }
        Fit(ownerMain, true); await Foreground(ownerMain);

        // "Xem theo kỳ": the product chosen opens in 17, tab Theo sản phẩm, its year, by quantity net of returns.
        await Select(page, "top_products"); best = Board(page); bestGrid = Field<DataGridView>(best, "grid");
        var chosen = (string)P(List(best, "Ranked")[Math.Min(1, want.Count - 1)], "Id")!;
        bestGrid.CurrentCell = bestGrid.Rows.Cast<DataGridViewRow>().First(r => r.Tag is { } tag && (string)P(P(tag, "Source")!, "Id")! == chosen).Cells[1]; await Settle();
        var to = Field<DateTimePicker>(page, "to").Value.Year;
        ((Button)Property(best, "PeriodsButton")!).PerformClick();
        await Until(() => Property(ownerMain, "CurrentPage")?.GetType().Name == "ReportsView" && Property(Property(ownerMain, "CurrentPage")!, "Products") is { } p && Field<string?>(p, "picked") == chosen && !(bool)Property(Field<object>(p, "Status"), "IsBusy")!, "Xem theo kỳ did not open the product in 17.");
        await Settle();
        var report = (Control)Property(ownerMain, "CurrentPage")!; var panel = (Control)Property(report, "Products")!;
        Check("reports-best-opens-17-product", Field<TabControl>(report, "views").SelectedIndex == 2 && Field<int>(panel, "year") == Math.Min(to, DateTime.UtcNow.AddHours(7).Year)
            && (string)Property(Field<object>(panel, "measure"), "Selected")! == "quantity" && Field<CheckBox>(panel, "net").Checked, new { year = Field<int>(panel, "year"), to });
        await Capture(ownerMain, "reports-best-opens-17");

        // ── Warehouse: stock only, no money ──
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("warehouse@botzone.local", Password());
            var main = (Form)Create("MainForm", other, actor, false); main.Show(); Fit(main, true);
            try
            {
                var p = await Open(main, "warehouse"); await Select(p, "inventory");
                var b = Board(p);
                Check("reports-warehouse-stock-only", ((IEnumerable<string>)Property(p, "ReportKinds")!).SequenceEqual(["inventory"]) && !Field<Control>(p, "kinds").Visible);
                Check("reports-warehouse-no-money", !Field<DataGridView>(b, "grid").Columns["value"]!.Visible && string.IsNullOrEmpty((string)Property(Field<object>(b, "summary"), "PillText")!));
                var rows = (await other.GetAsync<JsonElement>("api/admin/reports/operations?kind=inventory&q=")).GetProperty("rows").EnumerateArray().ToList();
                Check("reports-warehouse-read-has-no-cost", rows.All(r => r.TryGetProperty("product_name", out _) && !r.TryGetProperty("unit_cost_vnd", out _) && !r.TryGetProperty("stock_value_vnd", out _)));
                await Foreground(main); await Capture(main, "reports-warehouse");
            }
            finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The warehouse window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }

        // ── Order staff: promotions only in 18; in 17 every period opens exactly the invoices it counts (F17) ──
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("nv01@botzone.local", Password());
            var main = (Form)Create("MainForm", other, actor, false); main.Show(); Fit(main, true);
            try
            {
                var p = await Open(main, "order_staff"); await Select(p, "promotions");
                Check("reports-staff-promotions-only", ((IEnumerable<string>)Property(p, "ReportKinds")!).SequenceEqual(["promotions"]));
                await Foreground(main); await Capture(main, "reports-staff-promotions");

                // The free report is the fourth tab ("Tùy chỉnh"); the first three are the statistics pages.
                async Task<Control> Custom(string failure)
                {
                    await Call(main, "NavigateAsync", "reports", null);
                    var page = (Control)Property(main, "CurrentPage")!; Field<TabControl>(page, "views").SelectedIndex = 3;
                    await Until(() => Field<InvoiceStatisticsResult?>(page, "result") is not null && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, failure);
                    return page;
                }
                // "Theo thời gian": every month of this year opens exactly the invoices its cell monthCounts, in the order staff's scope.
                {
                    await Call(main, "NavigateAsync", "reports", null);
                    var reports = (Control)Property(main, "CurrentPage")!;
                    await Until(() => Property(reports, "Current") is Control c && Field<InvoiceStatisticsResult?>(c, "result") is not null && !(bool)Property(Field<object>(c, "Status"), "IsBusy")!, "The time tab did not load for order staff.");
                    var timePanel = (Control)Property(reports, "Current")!; await Foreground(main); await Capture(main, "reports-17-time-staff");
                    var line = ((IEnumerable)Property(timePanel, "Lines")!).Cast<object>().First(); var id = (string)P(line, "Id")!;
                    var monthCounts = (decimal[])P(line, "Quantity")!; var monthAmounts = (decimal[])P(line, "Amount")!; var opened = 0; var wrong = new List<object>();
                    for (var i = 0; i < monthCounts.Length; i++)
                    {
                        if (monthCounts[i] == 0) continue;
                        timePanel.GetType().GetMethod("Drill", Instance)!.Invoke(timePanel, [id, i]);
                        await Until(() => Property(main, "CurrentPage")?.GetType().Name == "InvoicesView", "A month did not open its invoices.");
                        var query = Field<InvoiceQuery>(Property(main, "CurrentPage")!, "query");
                        var list = await other.PostAsync<InvoiceListResult>("api/admin/invoices/search", query with { Lifecycle = "issued", Page = 1, PageSize = 100 });
                        if (list.MatchedCount != monthCounts[i] || decimal.Parse(list.MatchedTotalVnd, NumberStyles.Number, CultureInfo.InvariantCulture) != monthAmounts[i]) wrong.Add(new { i, count = monthCounts[i], amount = monthAmounts[i], list.MatchedCount, list.MatchedTotalVnd });
                        opened++;
                        await Call(main, "NavigateAsync", "reports", null); reports = (Control)Property(main, "CurrentPage")!;
                        await Until(() => Property(reports, "Current") is Control c && Field<InvoiceStatisticsResult?>(c, "result") is not null && !(bool)Property(Field<object>(c, "Status"), "IsBusy")!, "The time tab did not reload.");
                        timePanel = (Control)Property(reports, "Current")!;
                    }
                    Check("reports-17-time-months-open-what-they-count", opened > 0 && wrong.Count == 0, new { opened, wrong });
                }
                var stats = await Custom("Statistics did not load for order staff.");
                var hint = Field<Label>(stats, "drillHint");
                Check("reports-17-drill-hint-says-scope", hint.Text.Contains("tôi phụ trách", StringComparison.Ordinal), new { hint.Text });
                var result = Field<InvoiceStatisticsResult>(stats, "result"); var binding = Field<BindingSource>(stats, "binding");
                var periods = result.Rows.Select((row, index) => (row, index)).Where(x => x.row.InvoiceCount > 0).ToList(); var mismatches = new List<object>();
                foreach (var (row, index) in periods)
                {
                    binding.Position = index; Invoke(stats, "Drill");
                    await Until(() => Property(main, "CurrentPage")?.GetType().Name == "InvoicesView", "A period did not open its invoices.");
                    var query = Field<InvoiceQuery>(Property(main, "CurrentPage")!, "query");
                    var list = await other.PostAsync<InvoiceListResult>("api/admin/invoices/search", query with { Lifecycle = "issued", Page = 1, PageSize = 100 });
                    var total = decimal.Parse(list.MatchedTotalVnd, NumberStyles.Number, CultureInfo.InvariantCulture); var expected = decimal.Parse(row.TotalVnd, NumberStyles.Number, CultureInfo.InvariantCulture);
                    if (list.MatchedCount != row.InvoiceCount || total != expected) mismatches.Add(new { row.Period, row.InvoiceCount, row.TotalVnd, list.MatchedCount, list.MatchedTotalVnd });
                    stats = await Custom("Statistics did not reload.");
                    binding = Field<BindingSource>(stats, "binding");
                }
                Check("reports-17-staff-periods-open-what-they-count", periods.Count > 0 && mismatches.Count == 0, new { periods = periods.Count, mismatches });
            }
            finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The order staff window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }
    }
}
