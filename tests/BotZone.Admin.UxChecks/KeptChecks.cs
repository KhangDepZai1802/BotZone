using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BotZone.Admin.WinForms;
using BotZone.Contracts;

internal sealed partial class Harness
{
    // Kept-modules review, batch 1 (D107), read only: the sidebar focus after a page opens, the pager line of the pages
    // still on the shared grid, module 11 (customers: list, profile, one timeline) and module 03 (invoices: ledger by day,
    // periods, sheet). Every figure is read again from the API and compared; nothing is saved.
    private async Task KeptChecks(ApiClient api, Form main)
    {
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString()) : "";
        static long L(JsonElement row, string key) => long.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        static int Logical(Control c, int px) => (int)Math.Round(px * 96f / Math.Max(96, c.DeviceDpi));
        static Rectangle In(Control root, Control c) => root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        var vn = TimeSpan.FromHours(7);
        var kit = admin.GetType("BotZone.Admin.WinForms.Kit")!;
        string N(long v) => (string)kit.GetMethod("N", Static, [typeof(decimal)])!.Invoke(null, [(decimal)v])!;
        string Money(string v) => (string)admin.GetType("BotZone.Admin.WinForms.Ui")!.GetMethod("Money", Static, [typeof(string)])!.Invoke(null, [v])!;
        string Day(DateTime d) => (string)admin.GetType("BotZone.Admin.WinForms.JournalText")!.GetMethod("Day", Static)!.Invoke(null, [d])!;
        var guid = new Regex("^[0-9a-f]{8}-[0-9a-f]{4}-", RegexOptions.IgnoreCase);
        Control? Focused(Form f) { Control? c = f; while (c is ContainerControl cc && cc.ActiveControl is not null) c = cc.ActiveControl; return c == f ? null : c; }
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        async Task<Control> Open(Form form, string key, InvoiceQuery? query = null)
        {
            await Call(form, "NavigateAsync", key, query);
            await Until(() => Property(form, "CurrentPage") is Control p && Idle(p), key + " did not load.");
            await Settle(); return (Control)Property(form, "CurrentPage")!;
        }
        Button NavButton(Form form, string key) => Nav(form, "buttons").Single(x => x.Key == key).Button;
        var start = requests.Entries.Count();

        // ── The sidebar focus (D107): opening a page by code or by mouse leaves no ring on "Tổng quan" ──
        await Foreground(main);
        await Open(main, "overview");
        NavButton(main, "orders").Focus(); await Settle();
        var page = await Open(main, "customers");
        var first = NavButton(main, "overview"); var focused = Focused(main);
        Check("focus-code-navigation-leaves-sidebar", !first.Focused && focused is not null && page.ContainsFocus, new { focused = focused?.Name, type = focused?.GetType().Name });
        Check("focus-code-navigation-on-search", focused is TextBox { Name: "customerSearch" }, focused?.Name);
        // A click on a visible item of the open group, as the mouse does it.
        await Open(main, "orders");
        var invoicesItem = NavButton(main, "invoices");
        invoicesItem.GetType().GetMethod("OnMouseDown", Instance)!.Invoke(invoicesItem, [new MouseEventArgs(MouseButtons.Left, 1, 4, 4, 0)]);
        invoicesItem.PerformClick();
        await Until(() => Property(main, "CurrentPage") is Control p && p.GetType().Name == "InvoicesView" && Idle(p), "Invoices did not open from the sidebar.");
        await Settle(); focused = Focused(main);
        Check("focus-click-navigation-leaves-sidebar", !first.Focused && !NavButton(main, "invoices").Focused && focused is TextBox { Name: "invoiceSearch" }, focused?.Name);
        // By keyboard the reader stays in the sidebar, on the page just chosen.
        var keyed = NavButton(main, "orders"); keyed.Focus(); await Settle();
        SendKeys.SendWait("{ENTER}");
        await Until(() => Property(main, "CurrentPage") is Control p && p.GetType().Name == "OrdersView" && Idle(p), "Orders did not open by keyboard.");
        await Settle();
        Check("focus-keyboard-navigation-stays-on-item", keyed.Focused && !first.Focused, Focused(main)?.Name);
        await Capture(main, "kept-focus-after-keyboard");

        // ── The pager of the shared grid: the page text sits on the buttons' middle line. No page uses the shared grid
        // since D126 and D130 (D134); it stays as the fallback for a module key without a page, so it is checked hosted on its own. ──
        using (var gridHost = new Form { StartPosition = FormStartPosition.Manual, Location = main.Location, Size = main.Size, ShowInTaskbar = false, Text = "ModuleView" })
        {
            var suppliers = (Control)Create("ModuleView", api, api.Actor!, "suppliers"); gridHost.Controls.Add(suppliers); gridHost.Show(main);
            await Call(suppliers, "RefreshAsync"); await Settle();
            var pager = Field<Label>(suppliers, "pagination"); var next = Field<Button>(suppliers, "next");
            var pc = In(suppliers, pager); var nc = In(suppliers, next);
            var middle = Math.Abs((pc.Top + pc.Height / 2) - (nc.Top + nc.Height / 2));
            Check("pager-text-centred-on-buttons", pager.Visible && next.Visible && middle <= Math.Max(2, suppliers.LogicalToDeviceUnits(2)), new { pager = pc, next = nc, middle });
            await Capture(gridHost, "kept-pager");
        }

        // ── 11 · Khách hàng ──
        var server = new List<JsonElement>();
        for (var p = 1; p <= 10; p++)
        {
            var data = await api.GetAsync<JsonElement>($"api/admin/data/customers?q=&page={p}&pageSize=100");
            var rows = data.GetProperty("rows").EnumerateArray().Select(r => r.Clone()).ToList(); server.AddRange(rows);
            if (rows.Count < 100) break;
        }
        var customersType = admin.GetType("BotZone.Admin.WinForms.CustomersView")!;
        var textType = admin.GetType("BotZone.Admin.WinForms.CustomerText")!;
        foreach (var size in new[] { "wide", "mid", "compact" })
        {
            Fit(main, size != "compact"); if (size == "mid") main.Size = new Size(Math.Min(1366, Screen.FromControl(main).WorkingArea.Width), Math.Min(768, Screen.FromControl(main).WorkingArea.Height));
            await Foreground(main);
            page = await Open(main, "customers");
            await Until(() => (bool)Property(page, "Stacked")! || ((string)Property(page, "ShownId")!).Length > 0 && !(bool)Property(page, "LoadingProfile")!, "The first profile did not load.");
            await Settle();
            var rows = ((IEnumerable)Property(page, "Rows")!).Cast<object>().ToList();
            string RowId(object r) => (string)Property(r, "Id")!;
            var spend = rows.Select(r => (long)Property(r, "Spend")!).ToList();
            Check("customers-every-customer-" + size, rows.Count == server.Count && rows.Select(RowId).OrderBy(x => x).SequenceEqual(server.Select(r => Text(r, "id")).OrderBy(x => x)), new { shown = rows.Count, server = server.Count });
            Check("customers-sorted-by-spend-" + size, spend.Zip(spend.Skip(1)).All(x => x.First >= x.Second));
            var wrongRow = rows.Where(r => server.Single(s => Text(s, "id") == RowId(r)) is var s && ((long)Property(r, "Credit")! != L(s, "credit_vnd") || (int)Property(r, "Points")! != L(s, "balance_points") || (string)Property(r, "Tier")! != Text(s, "tier") || (int)Property(r, "Orders")! != L(s, "order_count"))).Select(RowId).ToList();
            Check("customers-row-figures-match-server-" + size, wrongRow.Count == 0, wrongRow);
            var filters = Field<Control>(page, "filters");
            var counts = ((IEnumerable)Property(filters, "Items")!).Cast<Control>().ToDictionary(s => (string)Property(s, "Key")!, s => s.AccessibleName ?? "");
            Check("customers-filter-keys-unique", counts.Keys.Intersect(new[] { "credit", "points", "orders", "care" }).Count() == 0 && counts.ContainsKey("withCredit"), counts.Keys);
            if (size == "wide")
                Check("customers-filter-counts-shown-wide", counts["withCredit"].EndsWith(" " + N(server.Count(s => L(s, "credit_vnd") > 0))) && counts["noOrders"].EndsWith(" " + N(server.Count(s => L(s, "order_count") == 0))), counts);
            if (size == "wide")
            {
                // The "Số dư" filter shows exactly the customers holding a balance, then "Tất cả" brings everyone back.
                filters.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(filters, ["withCredit", true]); await Settle();
                var shownCredit = ((IEnumerable)Property(Field<Control>(page, "list"), "Items")!).Cast<object>().Select(RowId).OrderBy(x => x).ToList();
                var serverCredit = server.Where(s => L(s, "credit_vnd") > 0).Select(s => Text(s, "id")).OrderBy(x => x).ToList();
                Check("customers-filter-balance-shows-holders", shownCredit.SequenceEqual(serverCredit), new { shown = shownCredit.Count, server = serverCredit.Count });
                filters.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(filters, ["all", true]); await Settle();
            }
            var stacked = (bool)Property(page, "Stacked")!;
            Check("customers-stacked-below-860-" + size, stacked == (Logical(page, page.Width) < 900), new { stacked, width = Logical(page, page.Width) });
            var list = Field<Control>(page, "list"); var profile = Field<Control>(page, "profile");
            if (stacked)
            {
                Check("customers-compact-list-alone", list.Visible && !profile.Visible);
                list.Focus(); await Settle(); SendKeys.SendWait("{ENTER}");
                await Until(() => profile.Visible && ((string)Property(page, "ShownId")!).Length > 0 && !(bool)Property(page, "LoadingProfile")!, "Enter did not open the profile.");
                await Settle();
                Check("customers-compact-enter-opens-profile", profile.Visible && !list.Visible && Field<Button>(page, "back").Visible);
                await Capture(main, "kept-customers-compact-profile");
                SendKeys.SendWait("{ESC}"); await Settle();
                Check("customers-compact-escape-returns", list.Visible && !profile.Visible);
                SendKeys.SendWait("{ENTER}");
                await Until(() => profile.Visible && !(bool)Property(page, "LoadingProfile")!, "Enter did not reopen the profile.");
                await Settle();
            }
            else Check("customers-side-by-side-" + size, list.Visible && profile.Visible && In(page, list).Right <= In(page, profile).Left);

            // The profile against api/admin/customers/{id}: figures, the ladder, every event once, real dates, no ids.
            var id = (string)Property(page, "ShownId")!;
            var detail = await api.GetAsync<JsonElement>("api/admin/customers/" + Uri.EscapeDataString(id));
            var balances = detail.GetProperty("balances");
            var events = ((IEnumerable)Property(page, "TimelineEvents")!).Cast<object>().ToList();
            int Count(string key) => detail.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array ? a.GetArrayLength() : 0;
            var expected = new[] { "orders", "creditEntries", "loyaltyEntries", "returns", "tradeIns", "claims" }.Sum(Count);
            Check("customers-timeline-every-entry-" + size, events.Count == expected, new { shown = events.Count, expected });
            var codes = events.Select(e => (string)Property(e, "Code")!).ToList();
            Check("customers-timeline-no-raw-ids-" + size, codes.All(c => !guid.IsMatch(c)) && events.Where(e => (string)Property(e, "Group")! == "orders").All(e => ((string)Property(e, "Code")!).Length > 0), codes.Where(c => guid.IsMatch(c)).Take(3));
            var dayWrong = new List<object>();
            foreach (var o in detail.GetProperty("orders").EnumerateArray().Take(40))
            {
                var at = DateTimeOffset.Parse(Text(o, "created_at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToOffset(vn);
                var e = events.FirstOrDefault(x => (string)Property(x, "Key")! == "o:" + Text(o, "id"));
                var shown = e is null ? null : (DateTimeOffset?)Property(e, "At");
                if (shown is null || shown.Value.ToOffset(vn) != at || Day(shown.Value.ToOffset(vn).Date) != Day(at.Date)) dayWrong.Add(new { order = Text(o, "order_no"), server = at, shown });
            }
            Check("customers-timeline-dates-from-server-" + size, dayWrong.Count == 0, dayWrong.Take(3));
            var spendNow = L(balances, "net_spend_vnd");
            var expectedTier = spendNow >= 100_000_000 ? "Platinum" : spendNow >= 50_000_000 ? "Gold" : spendNow >= 20_000_000 ? "Silver" : "Member";
            var head = Field<Control>(page, "head"); var ladder = (string)Property(head, "Ladder")!;
            var tierLabel = (string)textType.GetMethod("Tier", Static)!.Invoke(null, [Text(balances, "tier")])!;
            Check("customers-ladder-matches-server-" + size, ladder.StartsWith("Hạng " + tierLabel, StringComparison.Ordinal) && (Text(balances, "tier") == expectedTier || Text(balances, "tier").Length == 0 && expectedTier == "Member")
                && ladder.Contains(Money(spendNow.ToString(CultureInfo.InvariantCulture))), new { ladder, tier = Text(balances, "tier"), expectedTier });
            var tight = Logical(profile, profile.Height) < 520;
            Check("customers-head-compact-when-short-" + size, (bool)Property(head, "Compact")! == (Logical(profile, profile.Height) < 700), new { h = Logical(profile, profile.Height) });
            if (!tight)
            {
                var credit = Field<object>(page, "creditTile");
                Check("customers-balance-tile-" + size, (string)Property(credit, "Value")! == Money(Text(balances, "credit_vnd")), Property(credit, "Value"));
            }
            else Check("customers-tight-head-carries-figures-" + size, ((string)Property(head, "Figures")!).Contains(Money(Text(balances, "credit_vnd"))), Property(head, "Figures"));
            var timeline = Field<Control>(page, "timeline");
            var rowHeight = timeline.LogicalToDeviceUnits(58);
            Check("customers-timeline-room-" + size, timeline.Visible && timeline.Height >= rowHeight * (size == "wide" ? 3 : 2) + timeline.LogicalToDeviceUnits(36), new { timeline.Height, rowHeight });
            // Opening from the timeline: an order always; other records only for a page the role opens.
            await Capture(main, "kept-customers-" + size);
        }

        // From another page (a trade-in, the journal): the customer is chosen in the list and the profile opens, even when
        // the list stands on a filter that hides that customer, side by side and stacked.
        var hidden = server.Where(s => L(s, "credit_vnd") == 0).Select(s => Text(s, "id")).LastOrDefault();
        foreach (var wide in new[] { true, false })
        {
            if (hidden is null) { Check("customers-open-from-record-has-target", false, "every customer holds a balance"); break; }
            Fit(main, wide); await Foreground(main);
            page = await Open(main, "customers");
            await Until(() => Idle(page), "Customers did not load.");
            var filters = Field<Control>(page, "filters");
            filters.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(filters, ["withCredit", true]); await Settle();
            var list = Field<Control>(page, "list");
            await (Task)main.GetType().GetMethod("OpenRecordAsync", Instance)!.Invoke(main, ["customers", hidden])!;
            await Until(() => (string)Property(page, "ShownId")! == hidden && !(bool)Property(page, "LoadingProfile")!, "The customer opened from a record did not load.");
            await Settle();
            var current = Property(list, "Current");
            var key = wide ? "wide" : "compact";
            Check("customers-open-from-record-selects-" + key, current is not null && (string)Property(current, "Id")! == hidden && ((IEnumerable)Property(list, "Items")!).Cast<object>().Any(r => (string)Property(r, "Id")! == hidden), new { current = current is null ? null : Property(current, "Id"), hidden });
            Check("customers-open-from-record-shows-profile-" + key, Field<Control>(page, "profile").Visible && ((bool)Property(page, "Stacked")! ? !list.Visible : list.Visible));
        }

        // Order staff: the same customers and the trade-in rows they cannot open say so.
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("nv01@botzone.local", Password());
            var staffMain = (Form)Create("MainForm", other, actor, false); staffMain.Show(); Fit(staffMain, true);
            try
            {
                await Foreground(staffMain);
                var p = await Open(staffMain, "customers");
                await Until(() => ((string)Property(p, "ShownId")!).Length > 0 && !(bool)Property(p, "LoadingProfile")!, "Order staff profile did not load.");
                await Settle();
                var access = ((IEnumerable)admin.GetType("BotZone.Admin.WinForms.MainForm")!.GetProperty("ModuleAccess", Static)!.GetValue(null)!).Cast<object>()
                    .Select(x => (Key: (string)x.GetType().GetField("Item1")!.GetValue(x)!, Roles: (string[])x.GetType().GetField("Item3")!.GetValue(x)!)).ToList();
                bool Opens(string key) => access.Any(m => m.Key == key && m.Roles.Contains("order_staff"));
                var groups = Field<Control>(p, "groups"); var timeline = Field<Control>(p, "timeline"); var open = Field<Button>(p, "open");
                var wrong = new List<object>();
                foreach (var kind in new[] { "orders", "care" })
                {
                    groups.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(groups, [kind, true]); await Settle();
                    var items = ((IEnumerable)Property(timeline, "Items")!).Cast<object>().Take(6).ToList();
                    foreach (var e in items)
                    {
                        timeline.GetType().GetMethod("SelectKey", Instance)!.Invoke(timeline, [(string)Property(e, "Key")!, true]); await Task.Delay(60);
                        var openKind = (string)Property(e, "OpenKind")!;
                        var can = openKind == "order" || Opens(openKind);
                        if (openKind.Length > 0 && (open.Enabled != can || !can && !open.Text.Contains("không được mở"))) wrong.Add(new { openKind, open.Enabled, open.Text });
                    }
                }
                Check("customers-staff-open-follows-role", wrong.Count == 0, wrong.Take(4));
                var staffRows = ((IEnumerable)Property(p, "Rows")!).Cast<object>().Count();
                Check("customers-staff-same-customers", staffRows == server.Count, new { staffRows, server = server.Count });
                await Capture(staffMain, "kept-customers-order-staff");
            }
            finally { staffMain.Close(); await Until(() => staffMain.IsDisposed || !staffMain.Visible, "The order staff window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }

        // ── 03 · Hóa đơn ──
        async Task<InvoiceListResult> Search(ApiClient client, InvoiceQuery q) => await client.PostAsync<InvoiceListResult>("api/admin/invoices/search", q with { Page = 1, PageSize = 100 });
        var everything = await Search(api, new InvoiceQuery { Lifecycle = "issued" });
        foreach (var size in new[] { "wide", "mid", "compact" })
        {
            Fit(main, size != "compact"); if (size == "mid") main.Size = new Size(Math.Min(1366, Screen.FromControl(main).WorkingArea.Width), Math.Min(768, Screen.FromControl(main).WorkingArea.Height));
            await Foreground(main);
            page = await Open(main, "invoices");
            var stacked = (bool)Property(page, "Stacked")!;
            if (!stacked) await Until(() => (Guid)Property(page, "ShownId")! != Guid.Empty, "The first invoice did not open.");
            await Settle();
            var result = (InvoiceListResult)Property(page, "CurrentResult")!;
            var loaded = ((IEnumerable<InvoiceListItemDto>)Property(page, "Loaded")!).ToList();
            Check("invoices-count-and-value-" + size, result.MatchedCount == everything.MatchedCount && result.MatchedTotalVnd == everything.MatchedTotalVnd
                && Field<Label>(page, "tally").Text == N(everything.MatchedCount) + " hóa đơn" && Field<Label>(page, "worth").Text == Money(everything.MatchedTotalVnd), new { result.MatchedCount, result.MatchedTotalVnd, tally = Field<Label>(page, "tally").Text, worth = Field<Label>(page, "worth").Text });
            Check("invoices-first-fifty-" + size, loaded.Count == Math.Min(50, everything.MatchedCount), loaded.Count);
            var times = loaded.Select(i => i.IssuedAt ?? DateTimeOffset.MinValue).ToList();
            Check("invoices-newest-first-" + size, times.Zip(times.Skip(1)).All(x => x.First >= x.Second));
            // An empty sort makes the server order by id, which only matches the issue order by chance: the page always sends one.
            var sent = Field<InvoiceQuery>(page, "query");
            Check("invoices-sort-sent-explicitly-" + size, sent.Sort is [{ Field: "issuedAt", Direction: "desc" }], sent.Sort.Select(x => x.Field + " " + x.Direction));
            var ledger = Field<Control>(page, "ledger");
            var days = loaded.Select(i => i.IssuedAt is { } at ? at.ToOffset(vn).Date : DateTime.MinValue).Distinct().Count();
            Check("invoices-one-heading-per-day-" + size, (int)Property(ledger, "GroupCount")! == days, new { headings = Property(ledger, "GroupCount"), days });
            var periods = Field<Control>(page, "periods"); var lifecycle = Field<Control>(page, "lifecycle");
            Check("invoices-filters-on-page-" + size, periods.Visible && lifecycle.Visible && In(page, periods).Right <= page.ClientSize.Width && In(page, lifecycle).Right <= page.ClientSize.Width);
            var sheetCard = Field<Control>(page, "sheetCard"); var sheet = Field<Control>(page, "sheet");
            if (stacked)
            {
                Check("invoices-compact-ledger-alone", ledger.Visible && !sheetCard.Visible);
                ledger.Focus(); await Settle(); SendKeys.SendWait("{ENTER}");
                await Until(() => sheetCard.Visible && (Guid)Property(page, "ShownId")! != Guid.Empty && Property(sheet, "Data") is not null, "Enter did not open the invoice.");
                await Settle();
                Check("invoices-compact-enter-opens-sheet", sheetCard.Visible && !ledger.Visible && Field<Button>(page, "back").Visible);
                await Capture(main, "kept-invoices-compact-sheet");
                SendKeys.SendWait("{ESC}"); await Settle();
                Check("invoices-compact-escape-returns", ledger.Visible && !sheetCard.Visible);
            }
            else
            {
                // Items first: the item rows start inside the first screen of the sheet, before totals and payment.
                var regions = (IReadOnlyDictionary<string, Rectangle>)Property(sheet, "Regions")!;
                var order = new[] { "head", "parties", "items", "totals", "payment", "moves" }.Select(k => regions[k].Top).ToList();
                Check("invoices-sheet-order-" + size, order.Zip(order.Skip(1)).All(x => x.First < x.Second), order);
                Check("invoices-items-in-first-screen-" + size, regions.ContainsKey("item:1") && regions["item:1"].Top + sheet.LogicalToDeviceUnits(40) <= sheet.Height, new { item = regions.GetValueOrDefault("item:1"), sheet.Height });
                Check("invoices-side-by-side-" + size, In(page, Field<Control>(page, "listCard")).Right <= In(page, sheetCard).Left);
            }
            await Capture(main, "kept-invoices-" + size);
        }
        Fit(main, true); await Foreground(main);
        page = await Open(main, "invoices");
        // Reading on: every page appended once, still newest first.
        for (var i = 0; i < 6 && ((IEnumerable<InvoiceListItemDto>)Property(page, "Loaded")!).Count() < everything.MatchedCount; i++) { await Call(page, "LoadMoreAsync"); await Settle(); }
        var all = ((IEnumerable<InvoiceListItemDto>)Property(page, "Loaded")!).ToList();
        var allTimes = all.Select(i => i.IssuedAt ?? DateTimeOffset.MinValue).ToList();
        Check("invoices-read-on-to-the-end", all.Count == everything.MatchedCount && all.Select(i => i.Id).Distinct().Count() == all.Count && allTimes.Zip(allTimes.Skip(1)).All(x => x.First >= x.Second), new { all = all.Count, everything.MatchedCount });
        Check("invoices-read-on-headings", (int)Property(Field<Control>(page, "ledger"), "GroupCount")! == all.Select(i => i.IssuedAt is { } at ? at.ToOffset(vn).Date : DateTime.MinValue).Distinct().Count());
        Check("invoices-more-line-at-end", Field<Label>(page, "more").Text == $"Đã hiện cả {N(all.Count)} hóa đơn", Field<Label>(page, "more").Text);

        // Periods: each preset asks the bounds it names, and the count is the server's for those bounds.
        var today = DateTimeOffset.UtcNow.ToOffset(vn).Date; string Iso(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var periodsTabs = Field<Control>(page, "periods");
        foreach (var (key, from, to) in new[] { ("today", Iso(today), Iso(today.AddDays(1))), ("7", Iso(today.AddDays(-6)), Iso(today.AddDays(1))), ("month", Iso(new DateTime(today.Year, today.Month, 1)), Iso(today.AddDays(1))) })
        {
            periodsTabs.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(periodsTabs, [key, true]);
            await Until(() => Idle(page) && Field<InvoiceQuery>(page, "query").FromInclusive == from, "Period " + key + " did not apply."); await Settle();
            var q = Field<InvoiceQuery>(page, "query"); var expect = await Search(api, new InvoiceQuery { Lifecycle = "issued", FromInclusive = from, ToExclusive = to });
            var shown = (InvoiceListResult)Property(page, "CurrentResult")!;
            Check("invoices-period-" + key, q.FromInclusive == from && q.ToExclusive == to && shown.MatchedCount == expect.MatchedCount && shown.MatchedTotalVnd == expect.MatchedTotalVnd, new { q.FromInclusive, q.ToExclusive, shown.MatchedCount, expected = expect.MatchedCount });
        }
        await Capture(main, "kept-invoices-month");
        periodsTabs.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(periodsTabs, ["all", true]); await Until(() => Idle(page) && Field<InvoiceQuery>(page, "query").FromInclusive is null, "All did not apply."); await Settle();
        // Drafts.
        var life = Field<Control>(page, "lifecycle");
        life.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(life, ["draft", true]);
        await Until(() => Idle(page) && Field<InvoiceQuery>(page, "query").Lifecycle == "draft", "Drafts did not apply."); await Settle();
        var drafts = await Search(api, new InvoiceQuery { Lifecycle = "draft" });
        Check("invoices-drafts", ((InvoiceListResult)Property(page, "CurrentResult")!).MatchedCount == drafts.MatchedCount, new { drafts.MatchedCount });
        life.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(life, ["issued", true]);
        await Until(() => Idle(page) && Field<InvoiceQuery>(page, "query").Lifecycle == "issued", "Issued did not apply."); await Settle();

        // A drill from a report or the overview keeps its exact bounds and names them as chosen days.
        page = await Open(main, "invoices", new InvoiceQuery { Lifecycle = "issued", FromInclusive = "2026-12-01", ToExclusive = "2026-12-06" });
        var pick = ((IEnumerable)Property(Field<Control>(page, "periods"), "Items")!).Cast<Control>().Single(s => (string)Property(s, "Key")! == "pick");
        var drillQuery = Field<InvoiceQuery>(page, "query");
        Check("invoices-drill-days", (string)Property(page, "Period")! == "pick" && pick.Text == "01/12 – 05/12" && drillQuery.FromInclusive == "2026-12-01" && drillQuery.ToExclusive == "2026-12-06"
            && drillQuery.Sort.Count == 1 && drillQuery.Sort[0].Field == "issuedAt", new { period = Property(page, "Period"), pick.Text });
        page = await Open(main, "invoices", new InvoiceQuery { Lifecycle = "issued", FromInclusive = "2026-01-01T00:00:00.000000+07:00", ToExclusive = "2027-01-01T00:00:00.000000+07:00" });
        pick = ((IEnumerable)Property(Field<Control>(page, "periods"), "Items")!).Cast<Control>().Single(s => (string)Property(s, "Key")! == "pick");
        var yearQuery = Field<InvoiceQuery>(page, "query"); var yearExpect = await Search(api, yearQuery);
        Check("invoices-drill-instants", pick.Text == "01/01 – 31/12" && yearQuery.FromInclusive!.StartsWith("2026-01-01T", StringComparison.Ordinal) && ((InvoiceListResult)Property(page, "CurrentResult")!).MatchedCount == yearExpect.MatchedCount, new { pick.Text, yearExpect.MatchedCount });

        // The advanced filter waits in the menu; once set it shows on the ledger and goes with Bỏ lọc.
        var staffFilter = new InvoiceRuleFilter("responsibleStaffId", "=", JsonSerializer.SerializeToElement("demo-nv02"));
        page = await Open(main, "invoices", new InvoiceQuery { Lifecycle = "issued" });
        page.GetType().GetField("query", Instance)!.SetValue(page, Field<InvoiceQuery>(page, "query") with { Filter = staffFilter });
        await Call(page, "Reload"); await Until(() => Idle(page), "Filtered ledger did not load."); await Settle();
        var filtered = await Search(api, new InvoiceQuery { Lifecycle = "issued", Filter = staffFilter });
        var line = Field<Label>(page, "filterLine");
        Check("invoices-advanced-filter-shown", line.Visible && line.Text.StartsWith("Bộ lọc nâng cao:", StringComparison.Ordinal) && Field<Button>(page, "clearFilter").Visible
            && ((InvoiceListResult)Property(page, "CurrentResult")!).MatchedCount == filtered.MatchedCount, new { line.Text, filtered.MatchedCount });
        await Capture(main, "kept-invoices-filtered");
        Field<Button>(page, "clearFilter").PerformClick();
        await Until(() => Idle(page) && Field<InvoiceQuery>(page, "query").Filter is null, "Bỏ lọc did not clear."); await Settle();
        Check("invoices-advanced-filter-cleared", !Field<Label>(page, "filterLine").Visible && ((InvoiceListResult)Property(page, "CurrentResult")!).MatchedCount == everything.MatchedCount);
        Check("invoices-no-advanced-button-in-header", !Desc(page).OfType<Button>().Any(b => b.Visible && b.Text.StartsWith("Bộ lọc nâng cao", StringComparison.Ordinal)));

        // The sheet of an invoice with credit notes and a refund: figures from the API, one line per movement, the sentence under the bar.
        var noted = everything.Items.Where(i => i.CreditNoteTotalVnd != "0").Select(i => i.Id).ToList();
        InvoiceDetailDto? rich = null;
        foreach (var id in noted.Take(20)) { var d = await api.GetAsync<InvoiceDetailDto>("api/invoices/" + id); if (d.Refunds.Count > 0 && d.CreditNotes.Count > 0) { rich = d; break; } }
        if (rich is null) Check("invoices-fixture-credit-note-and-refund", false, "No invoice with both a credit note and a refund.");
        else
        {
            page = await Open(main, "invoices", new InvoiceQuery { Lifecycle = "issued", QuickSearch = rich.Invoice.InvoiceNo });
            await Until(() => (Guid)Property(page, "ShownId")! == rich.Invoice.Id, "The invoice did not open on the sheet."); await Settle();
            var sheet = Field<Control>(page, "sheet"); var data = (InvoiceDetailDto)Property(sheet, "Data")!;
            var moves = rich.Attempts.Count + rich.Receipts.Count + rich.CreditNotes.Count + rich.Refunds.Count;
            Check("invoices-sheet-is-the-invoice", data.Invoice.Id == rich.Invoice.Id && data.Items.Count == rich.Items.Count && (int)Property(sheet, "MoveCount")! == moves, new { moves, shown = Property(sheet, "MoveCount") });
            var regions = (IReadOnlyDictionary<string, Rectangle>)Property(sheet, "Regions")!;
            Check("invoices-sheet-one-row-per-line", rich.Items.All(i => regions.ContainsKey("item:" + i.LineNo)));
            long Lv(string v) => long.Parse(v, CultureInfo.InvariantCulture);
            var balance = Lv(rich.Invoice.ReceivedVnd) - Lv(rich.Invoice.RefundedVnd) - Lv(rich.Invoice.NetVnd);
            var verdict = (string)Property(sheet, "Verdict")!;
            Check("invoices-sheet-payment-sentence", balance > 0 ? verdict.StartsWith("Còn phải hoàn " + Money(balance.ToString(CultureInfo.InvariantCulture)), StringComparison.Ordinal) : balance < 0 ? verdict.Contains("thu") : verdict.Contains("khớp"), new { balance, verdict });
            await Capture(main, "kept-invoices-credit-note");
            sheet.Focus(); SendKeys.SendWait("{END}"); await Settle();
            Check("invoices-sheet-scrolls-by-keyboard", (int)Property(sheet, "Offset")! > 0 || (int)Property(sheet, "ContentHeight")! <= sheet.Height, new { offset = Property(sheet, "Offset"), content = Property(sheet, "ContentHeight"), sheet.Height });
            await Capture(main, "kept-invoices-credit-note-end");

            // The same sheet in the dialog that orders, returns and refunds open.
            using var dialog = (Form)Create("InvoiceDetailForm", api, rich.Invoice.Id);
            dialog.Show(main); await Call(dialog, "LoadAsync"); await Settle();
            var current = (InvoiceDetailDto?)Property(dialog, "CurrentInvoice");
            var dialogSheet = Desc(dialog).Single(c => c.Name == "invoiceDialogSheet");
            var openOrder = Desc(dialog).OfType<Button>().Single(b => b.Name == "invoiceDialogOpenOrder");
            Check("invoice-dialog-shows-sheet", current?.Invoice.Id == rich.Invoice.Id && dialogSheet.Visible && openOrder.Enabled && openOrder.Text.StartsWith("Mở đơn " + rich.Invoice.OrderNo[..Math.Min(10, rich.Invoice.OrderNo.Length)], StringComparison.Ordinal), openOrder.Text);
            await Foreground(dialog); await Capture(dialog, "kept-invoice-dialog"); dialog.Close(); await Foreground(main);
        }

        // Order staff read every invoice of the shop, and the page says so (D107).
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("nv01@botzone.local", Password());
            var staffMain = (Form)Create("MainForm", other, actor, false); staffMain.Show(); Fit(staffMain, true);
            try
            {
                await Foreground(staffMain);
                var p = await Open(staffMain, "invoices");
                var staffAll = await Search(other, new InvoiceQuery { Lifecycle = "issued" });
                var subtitle = (string)Property(p, "Subtitle")!;
                Check("invoices-staff-reads-whole-shop", ((InvoiceListResult)Property(p, "CurrentResult")!).MatchedCount == staffAll.MatchedCount && staffAll.MatchedCount == everything.MatchedCount, new { staff = staffAll.MatchedCount, owner = everything.MatchedCount });
                Check("invoices-staff-subtitle", subtitle.StartsWith("Hóa đơn của cả cửa hàng", StringComparison.Ordinal) && !Desc(p).Any(c => c.Visible && c.Text.Contains("Dữ liệu của tôi")), subtitle);
                await Capture(staffMain, "kept-invoices-order-staff");
            }
            finally { staffMain.Close(); await Until(() => staffMain.IsDisposed || !staffMain.Visible, "The order staff window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }
        Check("kept-read-only", requests.Entries.Skip(start).All(item => item.IsAllowed));
    }
}
