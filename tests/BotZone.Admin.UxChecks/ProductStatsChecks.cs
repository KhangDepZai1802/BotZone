using System.Collections;
using System.Globalization;
using System.Runtime.InteropServices;
using BotZone.Admin.WinForms;
using BotZone.Contracts;

internal sealed partial class Harness
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowStyle(IntPtr handle, int index);
    private static bool ScrollsSideways(Control control) => (GetWindowStyle(control.Handle, -16) & 0x00100000) != 0;
    // Module 17, tab "Theo sản phẩm", read only. Every figure on the tab (cells, totals, headline, chart) is compared with
    // the same statistics read the page uses, asked here directly; owner and order staff (whose read is their own invoices).
    private async Task ProductStatsChecks(ApiClient owner, Form ownerMain)
    {
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        var year = DateTime.UtcNow.AddHours(7).Year;
        static decimal Money(string value) => decimal.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        static object? Item(object tuple, string name) => tuple.GetType().GetField(name)!.GetValue(tuple);

        // Server truth: one entry per product with its values per period, ranked the way the page promises.
        async Task<(List<(string Id, decimal[] Q, decimal[] A)> Lines, InvoiceStatisticsResult Raw)> Server(ApiClient api, string grain, string metric, int forYear)
        {
            var raw = await api.PostAsync<InvoiceStatisticsResult>("api/admin/reports/invoices", new ReportRequest { GroupBy = "product", ProductLevel = "model", Granularity = grain, Metric = metric, Query = new InvoiceQuery { FromInclusive = $"{(grain == "year" ? forYear - 2 : forYear)}-01-01", ToExclusive = $"{forYear + 1}-01-01" } });
            var periods = raw.Rows.Select(x => x.Period).Distinct().Order(StringComparer.Ordinal).ToList();
            var lines = raw.Rows.Where(x => x.DimensionId is not null).GroupBy(x => x.DimensionId!).Select(g => (Id: g.Key, Q: periods.Select(p => (decimal)g.Where(x => x.Period == p).Sum(x => x.Quantity)).ToArray(), A: periods.Select(p => g.Where(x => x.Period == p).Sum(x => Money(x.TotalVnd))).ToArray()))
                .Where(x => x.Q.Any(v => v != 0) || x.A.Any(v => v != 0)).ToList();
            return (lines, raw);
        }
        static List<string> Rank(List<(string Id, decimal[] Q, decimal[] A)> lines, bool money, Dictionary<string, string> names) =>
            lines.OrderByDescending(x => money ? x.A.Sum() : x.Q.Sum()).ThenByDescending(x => money ? x.Q.Sum() : x.A.Sum()).ThenBy(x => names[x.Id], StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), true)).Select(x => x.Id).ToList();

        async Task<Control> Open(Form main, string role)
        {
            await Call(main, "NavigateAsync", "reports", null);
            var report = (Control)Property(main, "CurrentPage")!;
            var views = Field<TabControl>(report, "views"); views.SelectedIndex = 2;
            await Until(() => Field<object?>(report, "products") is Control panel && (bool)Property(panel, "HasLoaded")! && !(bool)Property(Field<object>(panel, "Status"), "IsBusy")!, "The product tab did not load for " + role + ".");
            await Settle();
            return Field<Control>(report, "products");
        }
        async Task Choose(Control panel, string tabs, string key)
        {
            var strip = Field<object>(panel, tabs); strip.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(strip, [key, true]);
            await Until(() => !(bool)Property(Field<object>(panel, "Status"), "IsBusy")!, "The product tab did not reload after " + key + ".");
            await Settle();
        }
        List<object> Shown(Control panel) => Field<DataGridView>(panel, "table").Rows.Cast<DataGridViewRow>().Where(r => r.Tag?.GetType().Name == "ProductLine").Select(r => r.Tag!).ToList();
        List<object> Footers(Control panel) => Field<DataGridView>(panel, "table").Rows.Cast<DataGridViewRow>().Where(r => r.Tag?.GetType().Name == "Footer").Select(r => r.Tag!).ToList();
        static string Id(object line) => (string)Property(line, "Id")!;
        static decimal[] Values(object line, string name) => (decimal[])Property(line, name)!;
        List<object> Series(Control panel) => ((IEnumerable)Property(Field<Control>(panel, "chart"), "Series")!).Cast<object>().ToList();

        // Compare what the panel holds and shows with the server for one setting.
        async Task Compare(string role, ApiClient api, Control panel, string grain, string metric, bool money, int count, int forYear)
        {
            var (server, raw) = await Server(api, grain, metric, forYear);
            var names = raw.Rows.Where(x => x.DimensionId is not null).GroupBy(x => x.DimensionId!).ToDictionary(g => g.Key, g => g.First().DimensionName);
            var ranked = Rank(server, money, names); var want = ranked.Take(count).ToList();
            var shown = Shown(panel); var byId = server.ToDictionary(x => x.Id);
            var label = $"product-stats-{role}-{grain}-{metric}-{(money ? "amount" : "quantity")}-top{count}-{forYear}";
            var wrong = shown.Where(x => !byId.TryGetValue(Id(x), out var s) || !s.Q.SequenceEqual(Values(x, "Quantity")) || !s.A.SequenceEqual(Values(x, "Amount"))).Select(Id).ToList();
            Check(label + "-rows-match-server", shown.Select(Id).SequenceEqual(want) && wrong.Count == 0, new { shown = shown.Count, want = want.Count, wrong });
            var periods = raw.Rows.Select(x => x.Period).Distinct().Count();
            var table = Field<DataGridView>(panel, "table");
            Check(label + "-one-column-per-period", table.Columns.Cast<DataGridViewColumn>().Count(c => c.Name.StartsWith('p')) == periods && periods == (grain == "month" ? 12 : grain == "quarter" ? 4 : 3), new { periods });
            var footers = Footers(panel); var all = server.Sum(x => money ? x.A.Sum() : x.Q.Sum()); var top = want.Sum(id => money ? byId[id].A.Sum() : byId[id].Q.Sum());
            var footerTotals = footers.Select(f => (decimal)Property(f, "Total")!).ToList();
            Check(label + "-totals", server.Count == 0 ? footers.Count == 0 : count < server.Count ? footerTotals.SequenceEqual([top, all]) : footerTotals.SequenceEqual([all]), new { footerTotals, top, all });
            if (metric == "issued" && money && server.Count > 0) Check(label + "-all-equals-report-total", all == Money(raw.TotalVnd), new { all, raw.TotalVnd });
            var series = Series(panel).Select(x => Id(Item(x, "Item1")!)).ToList(); var picked = (string?)Property(panel, "Picked");
            var chartWant = ranked.Take(5).ToList(); if (picked is not null && !chartWant.Contains(picked)) chartWant.Add(picked);
            Check(label + "-chart-is-top-five", series.SequenceEqual(chartWant), new { series = series.Count, want = chartWant.Count });
        }

        async Task Walk(string role, ApiClient api, Form main)
        {
            var panel = await Open(main, role);
            Check($"product-stats-{role}-own-panel", panel.GetType().Name == "ProductStatsPanel" && panel.Visible && !(bool)Property(panel, "HasLoadError")!, new { type = panel.GetType().Name });
            var report = (Control)Property(main, "CurrentPage")!;
            Check($"product-stats-{role}-export-ready", Desc(report).OfType<Button>().Single(b => b.Text.Contains("Xuất báo cáo")).Enabled);
            await Compare(role, api, panel, "quarter", "issued", true, 5, year);
            // Headline: this year's value and quantity, as the server sums them.
            var (server, _) = await Server(api, "quarter", "issued", year);
            var cells = ((IEnumerable)Property(Field<Control>(panel, "headline"), "Cells")!).Cast<object>().ToList();
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            Check($"product-stats-{role}-headline-matches-server", cells.Count == 4 && (string)Property(cells[0], "Value")! == server.Sum(x => x.A.Sum()).ToString("N0", vi) + " ₫" && (string)Property(cells[1], "Value")! == server.Sum(x => x.Q.Sum()).ToString("N0", vi) + " sản phẩm",
                new { revenue = Property(cells[0], "Value"), quantity = Property(cells[1], "Value") });
            // "Top 5 chiếm": the five leaders' share of every product's revenue.
            if (server.Count > 5)
            {
                var amounts = server.Select(x => x.A.Sum()).OrderDescending().ToList(); var share = (amounts.Take(5).Sum() / amounts.Sum() * 100).ToString("0.#", vi) + "%";
                Check($"product-stats-{role}-top-share-matches-server", (string)Property(cells[2], "Value")! == share, new { shown = Property(cells[2], "Value"), share });
            }
            await Choose(panel, "measure", "quantity"); await Compare(role, api, panel, "quarter", "issued", false, 5, year);
            await Choose(panel, "top", "10"); await Compare(role, api, panel, "quarter", "issued", false, 10, year);
            await Choose(panel, "measure", "amount"); await Choose(panel, "top", "all"); await Compare(role, api, panel, "quarter", "issued", true, int.MaxValue, year);
            await Choose(panel, "grain", "month"); await Compare(role, api, panel, "month", "issued", true, int.MaxValue, year);
            await Choose(panel, "grain", "year"); await Compare(role, api, panel, "year", "issued", true, int.MaxValue, year);
            await Choose(panel, "grain", "quarter"); await Choose(panel, "top", "5");
            var net = Field<CheckBox>(panel, "net"); net.Checked = true;
            await Until(() => !(bool)Property(Field<object>(panel, "Status"), "IsBusy")!, "The net view did not load."); await Settle();
            await Compare(role, api, panel, "quarter", "net", true, 5, year);
            net.Checked = false; await Until(() => !(bool)Property(Field<object>(panel, "Status"), "IsBusy")!, "The view did not reload."); await Settle();

            // The year steps: the earlier year is read for that year; the next step stops at this year.
            var previous = Field<Control>(panel, "previous"); var next = Field<Control>(panel, "next");
            Check($"product-stats-{role}-no-future-year", !next.Enabled && previous.Enabled);
            Invoke(previous, "OnClick", EventArgs.Empty); await Until(() => !(bool)Property(Field<object>(panel, "Status"), "IsBusy")!, "The earlier year did not load."); await Settle();
            await Compare(role, api, panel, "quarter", "issued", true, 5, year - 1);
            Check($"product-stats-{role}-next-year-after-step", next.Enabled);
            Invoke(next, "OnClick", EventArgs.Empty); await Until(() => !(bool)Property(Field<object>(panel, "Status"), "IsBusy")!, "This year did not load again."); await Settle();

            // Table and chart point at the same product, from either side.
            var table = Field<DataGridView>(panel, "table"); var chart = Field<Control>(panel, "chart"); var shown = Shown(panel);
            if (shown.Count >= 2)
            {
                var row = table.Rows.Cast<DataGridViewRow>().First(r => r.Tag == shown[1]); table.CurrentCell = row.Cells[1]; await Settle();
                Check($"product-stats-{role}-table-pick-lights-chart", (string?)Property(chart, "Highlighted") == Id(shown[1]) && (string?)Property(panel, "Picked") == Id(shown[1]));
                chart.Focus(); Invoke(chart, "OnKeyDown", new KeyEventArgs(Keys.Up)); await Settle();
                Check($"product-stats-{role}-chart-keys-move-pick", (string?)Property(table, "SelectedId") == Id(shown[0]) && (string?)Property(chart, "Highlighted") == Id(shown[0]), new { table = Property(table, "SelectedId"), chart = Property(chart, "Highlighted") });
                Check($"product-stats-{role}-chart-describes-focus", (chart.AccessibleDescription ?? "").Contains((string)Property(shown[0], "Name")!, StringComparison.Ordinal), new { chart.AccessibleDescription });
            }
            await Choose(panel, "top", "10"); shown = Shown(panel);
            if (shown.Count > 5)
            {
                var row = table.Rows.Cast<DataGridViewRow>().First(r => r.Tag == shown[5]); table.CurrentCell = row.Cells[1]; await Settle();
                var series = Series(panel); var colors = Field<Dictionary<string, Color>>(table, "colors");
                Check($"product-stats-{role}-pick-below-five-joins-chart", series.Count == 6 && Id(Item(series[5], "Item1")!) == Id(shown[5]) && (Color)Item(series[5], "Item2")! == ColorTranslator.FromHtml("#4E5A6B") && colors.TryGetValue(Id(shown[5]), out var swatch) && swatch == (Color)Item(series[5], "Item2")!, new { series = series.Count });
                Check($"product-stats-{role}-colors-follow-products", series.Take(5).All(s => colors[Id(Item(s, "Item1")!)] == (Color)Item(s, "Item2")!));
            }
            await Choose(panel, "top", "5");

            // Small window: nothing runs off to the side and the page scrolls instead.
            var wide = main.Size; main.WindowState = FormWindowState.Normal; main.Size = new Size(1366, 768); await Settle(); await Settle();
            var outside = Desc(panel).Where(c => c.Visible && c.Parent == panel && c.Right > panel.ClientSize.Width + 1).Select(c => c.Name).ToList();
            // What a person sees: no horizontal scroll bar on the window (WS_HSCROLL) and no part placed past the right edge.
            Check($"product-stats-{role}-fits-1366", !ScrollsSideways(panel) && outside.Count == 0, new { outside, client = panel.ClientSize.Width, vertical = panel.DisplayRectangle.Height > panel.ClientSize.Height });
            await Foreground(main); await Capture(main, $"product-stats-{role}-1366");
            main.Size = wide; Fit(main, true); await Settle();
            ((ScrollableControl)panel).AutoScrollPosition = Point.Empty; await Foreground(main); await Capture(main, $"product-stats-{role}");

            // Opening a product: the invoice list for that product and year, and for order staff only their invoices.
            if (shown.Count > 0)
            {
                var row = table.Rows.Cast<DataGridViewRow>().First(r => r.Tag == shown[0]); table.CurrentCell = row.Cells[1]; await Settle();
                Invoke(panel, "OpenSelected");
                await Until(() => Property(main, "CurrentPage")?.GetType().Name == "InvoicesView", "Opening a product did not show its invoices.");
                var query = Field<InvoiceQuery>(Property(main, "CurrentPage")!, "query");
                var product = Guid.Parse(Id(shown[0]));
                bool HasProduct(FilterNode? node) => node switch { InvoiceProductFilter p => p.ProductId == product, InvoiceGroupFilter g => g.Children.Any(HasProduct), _ => false };
                bool HasStaff(FilterNode? node, string id) => node switch { InvoiceRuleFilter r => r.Field == "responsibleStaffId" && r.Value.GetString() == id, InvoiceGroupFilter g => g.Children.Any(c => HasStaff(c, id)), _ => false };
                var staff = api.Actor!.Role == "order_staff";
                Check($"product-stats-{role}-opens-product-invoices", HasProduct(query.Filter) && (query.FromInclusive ?? "").StartsWith($"{year}-01-01T00:00:00", StringComparison.Ordinal) && (query.ToExclusive ?? "").StartsWith($"{year + 1}-01-01T00:00:00", StringComparison.Ordinal) && HasStaff(query.Filter, api.Actor.Id) == staff,
                    new { query.FromInclusive, query.ToExclusive, staff });
                await Call(main, "NavigateAsync", "reports", null); await Settle();
            }
        }

        await Walk("owner", owner, ownerMain);
        using var other = new ApiClient(Url());
        var actor = await other.LoginAsync("nv01@botzone.local", Password());
        var main = (Form)Create("MainForm", other, actor, false);
        main.Show(); Fit(main, true);
        try
        {
            var panel = await Open(main, "order_staff");
            var scope = Field<Label>(panel, "scope");
            Check("product-stats-order_staff-scope-said", scope.Visible && scope.Text.Contains("tôi phụ trách", StringComparison.Ordinal), new { scope.Text });
            await Walk("order_staff", other, main);
        }
        finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The order staff window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
    }
}
