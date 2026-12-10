using System.Data;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    private async Task OrderQueueChecks(ApiClient owner, Form ownerMain)
    {
        var password = Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")
            ?? throw new InvalidOperationException("Set the password for the test profiles.");

        async Task CheckHome(ApiClient client, Form main, string role)
        {
            var start = requests.Entries.Length;
            var timer = Stopwatch.StartNew();
            Nav(main, "buttons").Single(x => x.Key == "overview").Button.PerformClick();
            await Until(() => Property(main, "CurrentPage") is not null &&
                !(bool)Property(Field<object>(main, "loading"), "IsBusy")!, "Overview navigation did not finish.");
            var page = (Control)Property(main, "CurrentPage")!;
            var loaded = (bool)Property(page, "HasLoaded")! && !(bool)Property(page, "HasLoadError")!;
            var routes = requests.Entries.Skip(start).Select(e => e.Path).Distinct().ToArray();
            Check(role + "-overview-loaded", loaded, new { page = page.GetType().Name, routes, elapsedMs = timer.ElapsedMilliseconds });
            var purchaseAccess = true;
            try { await client.GetAsync<JsonElement>("api/admin/data/purchases?page=1&pageSize=1"); }
            catch (ApiException ex) when (ex.Status == 403) { purchaseAccess = false; }
            Check(role + "-purchase-permission", purchaseAccess == (role is "owner" or "warehouse_staff"));
            try
            {
                var list = await client.GetAsync<JsonElement>("api/admin/data/orders?page=1&pageSize=1");
                var row = list.GetProperty("rows").EnumerateArray().First();
                Check(role + "-orders-field-scope", role != "content_staff" &&
                    row.TryGetProperty("total_vnd", out _) == (role is "order_staff" or "owner"));
            }
            catch (ApiException ex) when (ex.Status == 403) { Check(role + "-orders-forbidden", role == "content_staff"); }
            switch (role)
            {
                case "owner":
                    Check("owner-figures-and-decisions", new[] { "openIssued", "openAdjustments", "openNet", "openDecisions" }.All(n =>
                        FullyVisible(page.Controls.Find(n, true).Single())) && Field<DataGridView>(page, "decisions").Visible &&
                        routes.Contains("/api/admin/reports/invoices") && routes.Contains("/api/admin/data/stock_adjustments"));
                    Check("owner-home-has-no-approval-action", !Desc(page).OfType<CheckBox>().Any() &&
                        !Desc(page).OfType<Button>().Any(b => b.Text.StartsWith("Duyệt", StringComparison.Ordinal)));
                    break;
                case "warehouse_staff":
                    Check("warehouse-work-scope", page.GetType().Name == "WarehouseHomeView" && routes.Contains("/api/admin/data/purchases") &&
                        !routes.Contains("/api/admin/reports/invoices") && !routes.Contains("/api/admin/data/refunds") &&
                        new[] { "openWork_out", "openWork_in", "openWork_inspect", "openWork_count", "openLowStock" }.All(n => FullyVisible(page.Controls.Find(n, true).Single())));
                    Check("warehouse-home-shows-no-money", !Desc(page).Any(c => c.Visible && c.Text.Contains('₫')));
                    break;
                case "content_staff":
                    Check("content-home", page.GetType().Name == "ContentHomeView" && Field<DataGridView>(page, "blocks").Visible &&
                        !Desc(page).Any(c => c.Visible && c.Text.Contains('₫')));
                    break;
                case "order_staff":
                    Check("order-staff-only-order-overview", routes.Contains("/api/admin/overview") &&
                        !routes.Contains("/api/admin/data/purchases") && !routes.Contains("/api/admin/reports/invoices") &&
                        !Desc(page).Any(c => c.Text == "Mở tồn kho"));
                    foreach (var wide in new[] { true, false })
                    {
                        Fit(main, wide);
                        await Settle();
                        var name = wide ? "order-staff-wide" : "order-staff-compact";
                        using var bitmap = new Bitmap(page.Width, page.Height);
                        page.DrawToBitmap(bitmap, new Rectangle(Point.Empty, page.Size));
                        bitmap.Save(Path.Combine(Program.Output, name + ".png"), ImageFormat.Png);
                        captures.Add(new { name, deviceDpi = page.DeviceDpi, page.Width, page.Height, method = "DrawToBitmap" });
                        Check(name + "-queue-actions-visible", page.GetType().Name == "OrderQueueView" &&
                            Desc(page).OfType<Button>().Where(b => b.Name.StartsWith("openQueue_")).All(FullyVisible));
                    }
                    Fit(main, true);
                    await Settle();
                    if (loaded && page.GetType().Name == "OrderQueueView") await CheckOrderDrill(client, main, page);
                    break;
            }
        }

        await CheckHome(owner, ownerMain, "owner");
        ownerMain.Hide();
        foreach (var account in new[] { "warehouse", "content", "nv01" })
        {
            using var client = new ApiClient(owner.BaseUri.AbsoluteUri);
            var actor = await client.LoginAsync(account + "@botzone.local", password);
            using var main = (Form)Create("MainForm", client, actor, false);
            main.Show(); Fit(main, true);
            await CheckHome(client, main, actor.Role);
            main.Hide();
            await client.LogoutAsync();
        }
    }

    private static TextBox SearchBox(Control page) => (TextBox)Property(Field<Control>(page, "search"), "Box")!;
    private async Task CheckOrderDrill(ApiClient client, Form main, Control home)
    {
        Button ActionFor(string state) => (Button)home.Controls.Find("openQueue_" + state, true).Single();
        var current = await client.GetAsync<JsonElement>("api/admin/overview");
        var counts = current.GetProperty("orders").EnumerateArray().ToDictionary(
            r => r.GetProperty("order_status").ToString(), r => r.GetProperty("count").GetInt32());
        foreach (var state in new[] { "pending", "reconciliation", "confirmed", "handed_off" })
        {
            var count = counts.GetValueOrDefault(state);
            Check("queue-count-" + state, (string?)Property(ActionFor(state), "Value") == count.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")), new { count });
        }
        var recent = (await client.GetAsync<JsonElement>("api/orders")).GetProperty("orders").EnumerateArray()
            .Select(r => r.GetProperty("order_no").GetString()).ToHashSet();
        var expected = new Dictionary<string, string>();
        for (var number = 1; ; number++)
        {
            var batch = await client.GetAsync<JsonElement>($"api/admin/data/orders?page={number}&pageSize=100");
            foreach (var row in batch.GetProperty("rows").EnumerateArray())
                expected.Add(row.GetProperty("order_no").ToString(), row.GetProperty("order_status").ToString());
            if (number * 100 >= batch.GetProperty("totalCount").GetInt32()) break;
        }
        var older = expected.Where(x => x.Value == "pending" && !recent.Contains(x.Key)).Select(x => x.Key).ToHashSet();
        var decoys = expected.Where(x => x.Value != "pending" && x.Key.Contains("pending",StringComparison.OrdinalIgnoreCase)).Select(x => x.Key).ToHashSet();
        Check("historical-and-text-match-fixtures", recent.Count == 200 && older.Count > 0 && decoys.Count > 0);
        await Call(main, "NavigateAsync", "orders", null);
        var previous = (Control)Property(main, "CurrentPage")!;
        SearchBox(previous).Text = "previous-filter";
        await Call(main, "NavigateAsync", "overview", null);

        var queue = Field<DataGridView>(home, "orders");
        var queueMore = Field<Button>(home, "more");
        var preview = Field<Control>(home, "preview");
        string Key(DataGridViewRow row) => (string)Property(row.Tag!, "Key")!;
        static string Code(DataGridViewRow row) => (string)Property(row.Cells["Order"].Value!, "Main")!;
        bool Idle() => !(bool)Property(Field<object>(home, "Status"), "IsBusy")!;
        foreach (var state in new[] { "pending", "reconciliation", "confirmed", "handed_off" }.Where(s => counts.GetValueOrDefault(s) > 0))
        {
            // In-page queue: every matching order, the preview of the selected one, and a return to the same row.
            ActionFor(state).PerformClick();
            await Until(() => Idle() && (string?)Property(home, "ActiveQueue") == state, "Queue did not load: " + state);
            for (var turn = 0; queueMore.Visible && turn < 20; turn++) { queueMore.PerformClick(); await Settle(); await Until(Idle, "More orders did not load."); }
            var shown = queue.Rows.Cast<DataGridViewRow>().Select(Code).ToHashSet();
            Check("home-" + state + "-all-and-only-matching-orders", shown.Count == queue.Rows.Count && shown.SetEquals(expected.Where(x => x.Value == state).Select(x => x.Key)), new { rows = shown.Count });
            Check("home-" + state + "-tile-marked", (bool)Property(ActionFor(state), "Selected")!);
            var last = queue.Rows[queue.Rows.Count - 1];
            queue.CurrentCell = last.Cells["Order"];
            var id = Key(last);
            await Until(() => (string?)Property(preview, "OrderId") == id && (string?)Property(preview, "Code") == Code(last), "Preview did not follow the selected order.");
            Check("home-" + state + "-preview-state", (string?)Property(preview, "State") == state);
            Check("home-" + state + "-confirm-only-for-pending", home.Controls.Find("confirmOrder", true).Single().Visible == (state == "pending"));
            home.Controls.Find("openOrderDetail", true).OfType<Button>().Single().PerformClick();
            await Until(() => Property(main, "CurrentPage") is Control p && p.GetType().Name == "OrdersView" && Property(p, "ActiveDetail") is Form f && Property(f, "CurrentState") is string, "Order detail did not open from the queue.");
            Check("home-" + state + "-opens-that-order", (string?)Property(Property(Property(main, "CurrentPage")!, "ActiveDetail")!, "CurrentState") == state);
            ((Form)Property(Property(main, "CurrentPage")!, "ActiveDetail")!).Close();
            await Until(() => Property(Property(main, "CurrentPage")!, "ActiveDetail") is null, "Order detail did not close.");
            await Call(main, "NavigateAsync", "overview", null);
            await Until(Idle, "Queue did not refresh on return.");
            Check("home-" + state + "-return-keeps-queue-and-row", (string?)Property(home, "ActiveQueue") == state && queue.CurrentRow is { } kept && Key(kept) == id);
        }
        // Module 02 (D61): the journal of the order page lists the orders of the state picked on the overview.
        static List<object> Listed(Control page) => ((System.Collections.IEnumerable)Property(Field<Control>(page, "journal"), "Orders")!).Cast<object>().ToList();
        static HashSet<string> Journal(Control page) => Listed(page).Select(o => (string)Property(o, "Code")!).ToHashSet();
        bool PageIdle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        foreach (var state in new[] { "pending", "reconciliation", "confirmed", "handed_off" }.Where(s => counts.GetValueOrDefault(s) > 0))
        {
            await Call(main, "OpenOrdersAsync", state, null);
            await Until(() => Property(main, "CurrentPage") is Control p && p.GetType().Name == "OrdersView" && PageIdle(p) &&
                !(bool)Property(p, "NeedsQueueLoad")!, "Queue did not open: " + state);
            var page = (Control)Property(main, "CurrentPage")!;
            Check(state + "-clean-filter", SearchBox(page).Text.Length == 0 && (string?)Property(page, "ActiveState") == state);
            var codes = Journal(page);
            Check(state + "-all-and-only-matching-orders", codes.Count == counts[state] &&
                codes.SetEquals(expected.Where(x => x.Value == state).Select(x => x.Key)) &&
                codes.Count == Listed(page).Count && Listed(page).All(o => (string)Property(o, "State")! == state), new { rows = codes.Count });
            if (state == "pending")
            {
                Check("older-orders-included-and-text-decoys-excluded", older.IsSubsetOf(codes) && !decoys.Overlaps(codes),
                    new { older = older.Count, decoys = decoys.Count });
                var journal = Field<Control>(page, "journal");
                var chosen = (string)Property(Listed(page)[^1], "Id")!;
                Invoke(journal, "SelectKey", chosen, true);
                await Settle();
                await Call(page, "OpenAsync");
                await Until(() => Property(page, "ActiveDetail") is Form f && Property(f, "CurrentState") is string, "Order detail did not load.");
                var detail = (Form)Property(page, "ActiveDetail")!;
                Check("matching-order-detail", (string?)Property(detail, "CurrentState") == state);
                detail.Close();
                await Until(() => Property(page, "ActiveDetail") is null && journal.Visible && PageIdle(page), "Order list did not reload after detail.");
                Check("return-keeps-status", (string?)Property(page, "ActiveState") == state);
                Check("return-keeps-loaded-orders-and-order", Journal(page).SetEquals(codes) && (string?)Property(journal, "SelectedKey") == chosen);
            }
            await Call(main, "NavigateAsync", "overview", null);
        }
        Desc(home).OfType<Button>().Single(b => b.Text == "Đơn hàng gần đây").PerformClick();
        await Until(() => Property(main, "CurrentPage") is Control p && p.GetType().Name == "OrdersView" && PageIdle(p), "Recent orders did not load.");
        var recentPage = (Control)Property(main, "CurrentPage")!;
        Check("recent-list-preserved", Journal(recentPage).SetEquals(recent!) && (string?)Property(recentPage, "ActiveState") == "");

        await Call(main, "NavigateAsync", "overview", null);
        var pendingCount = ActionFor("pending").AccessibleName;
        await client.LogoutAsync();
        await Call(home, "RefreshAsync");
        Check("refresh-error-keeps-last-known-count", (bool)Property(home, "HasLoadError")! &&
            ActionFor("pending").AccessibleName == pendingCount);
        await client.LoginAsync("nv01@botzone.local", Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")!);
        await Call(home, "RefreshAsync");
        Check("refresh-recovers-on-authenticated-session", !(bool)Property(home, "HasLoadError")! &&
            ActionFor("pending").Enabled && ActionFor("pending").AccessibleName == pendingCount);
    }
}
