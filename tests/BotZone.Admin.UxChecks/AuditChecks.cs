using System.Collections;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 23 (D78–D80), read only. The server's order and scope (newest first before paging, a cursor walk that never
    // repeats or skips an event, the D02 lines of each staff role plus their own events), the words the page puts on
    // events and their changes, and the page itself against the server at both window sizes: the journal, its day
    // headings, the lines of business, the filters, the search, loading further, the panel and its way to the record.
    // Nothing is written; the trail is append-only.
    private async Task AuditChecks(ApiClient api, Form main)
    {
        var text = admin.GetType("BotZone.Admin.WinForms.AuditText")!;
        var eventType = admin.GetType("BotZone.Admin.WinForms.AuditEvent")!;
        object? S(string name, params object?[] args) => text.GetMethods(Static).First(m => m.Name == name && m.GetParameters().Length == args.Length && (args.Length == 0 || m.GetParameters()[0].ParameterType.IsInstanceOfType(args[0]))).Invoke(null, args);
        object Event(object row) => eventType.GetMethod("From", Static)!.Invoke(null, [JsonSerializer.SerializeToElement(row)])!;
        static string T(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString()) : "";
        static List<JsonElement> Rows(JsonElement data, string key = "rows") => data.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.Clone()).ToList() : [];
        var Today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";

        // ── Words ──
        var confirm = Event(new
        {
            id = Guid.NewGuid().ToString(), action = "confirm_order", group = "orders", occurred_at = "2026-12-10T05:28:31.99861Z", actor_user_id = "u1", actor_name = "Nhân viên 01", actor_role = "order_staff",
            subject_kind = "order", subject_id = Guid.NewGuid().ToString(), subject_label = "BZ-20261210052831-93DE9D", reason = "",
            before_data = new { id = Guid.NewGuid().ToString(), order_no = "BZ-20261210052831-93DE9D", order_status = "pending", payment_method = "banking", delivered_at = (string?)null, responsible_staff_id = Guid.NewGuid().ToString() },
            after_data = new { status = "confirmed" }
        });
        var lines = ((IEnumerable)S("Changes", confirm)!).Cast<object>().Select(c => $"{Property(c, "Kind")}|{Property(c, "Field")}|{Property(c, "Old")}|{Property(c, "New")}").ToList();
        Check("audit-change-joins-state-before-and-after", lines.FirstOrDefault() == "changed|Trạng thái|Chờ xử lý|Đã xác nhận", lines);
        Check("audit-change-hides-ids-and-repeats", lines.All(l => !l.Contains("BZ-", StringComparison.Ordinal) && !System.Text.RegularExpressions.Regex.IsMatch(l, "[0-9a-f]{8}-")) && lines.Any(l => l.StartsWith("context|Cách thanh toán|Chuyển khoản", StringComparison.Ordinal)), lines);
        Check("audit-action-and-subject-words", (string)S("Action", confirm)! == "Xác nhận đơn" && (string)S("SubjectText", confirm)! == "Đơn BZ-20261210052831-93DE9D" && (string)S("Actor", confirm)! == "Nhân viên 01 · Nhân viên đơn");
        var rejected = Event(new { id = "x", action = "approve_stock_adjustment", after_data = new { status = "rejected", quantityDelta = -2 }, actor_role = "owner", actor_name = "Chủ" });
        var outcome = S("Outcome", rejected)!;
        Check("audit-decision-says-which-way", (string)S("Action", rejected)! == "Từ chối điều chỉnh tồn" && (string)outcome.GetType().GetField("Item1")!.GetValue(outcome)! == "Từ chối" && outcome.GetType().GetField("Item2")!.GetValue(outcome)!.ToString() == "Bad");
        var settings = Event(new { id = "s", action = "update_settings", subject_kind = "setting", subject_id = "commerce", subject_label = "commerce", before_data = new { key = "commerce", value = new { shippingVnd = "30000", returnDays = 14 }, version = 34 }, after_data = new { key = "commerce", version = 35 } });
        var settingLines = ((IEnumerable)S("Changes", settings)!).Cast<object>().Select(c => $"{Property(c, "Kind")}|{Property(c, "Field")}|{Property(c, "Old")}|{Property(c, "New")}").ToList();
        Check("audit-settings-in-words", settingLines.Contains("changed|Bản|34|35") && settingLines.Contains("context|Phí giao|30.000 ₫|") && settingLines.Contains("context|Thời hạn trả hàng|14|") && ((string)S("SubjectText", settings)!).StartsWith("Cài đặt · Giao hàng", StringComparison.Ordinal), settingLines);

        // ── The server ──
        var first = await api.GetAsync<JsonElement>("api/admin/data/audit?pageSize=100");
        Check("audit-api-is-current", first.TryGetProperty("groups", out _) && first.TryGetProperty("days", out _), "Run the test API from current source (D78).");
        var rows = Rows(first);
        var at = rows.Select(r => (DateTimeOffset.Parse(T(r, "occurred_at")), T(r, "id"))).ToList();
        Check("audit-newest-first", at.Zip(at.Skip(1)).All(p => p.First.Item1 > p.Second.Item1 || p.First.Item1 == p.Second.Item1 && string.CompareOrdinal(p.First.Item2, p.Second.Item2) > 0));
        var total = first.GetProperty("totalCount").GetInt32();
        var groupSum = first.GetProperty("groups").EnumerateArray().Sum(g => g.GetProperty("count").GetInt32());
        Check("audit-groups-add-up", groupSum == total, new { groupSum, total });
        var unlabelled = rows.Where(r => T(r, "subject_kind").Length == 0 && T(r, "group") != "customer").Select(r => T(r, "action")).Distinct().ToList();
        Check("audit-every-staff-event-names-a-record", unlabelled.Count == 0, unlabelled);
        var walk = new List<string>(); var cursor = "";
        for (var i = 0; i < 6; i++) { var page = await api.GetAsync<JsonElement>("api/admin/data/audit?pageSize=50" + (cursor.Length > 0 ? "&before=" + cursor : "")); var ids = Rows(page).Select(r => T(r, "id")).ToList(); if (ids.Count == 0) break; walk.AddRange(ids); cursor = ids[^1]; }
        var offset = new List<string>();
        for (var p = 1; p <= 6; p++) offset.AddRange(Rows(await api.GetAsync<JsonElement>($"api/admin/data/audit?pageSize=50&page={p}")).Select(r => T(r, "id")));
        Check("audit-cursor-walk-matches-pages", walk.Count == Math.Min(300, total) && walk.Distinct().Count() == walk.Count && walk.SequenceEqual(offset.Take(walk.Count)), new { walk = walk.Count, distinct = walk.Distinct().Count() });
        var today = Today.ToString("yyyy-MM-dd");
        var todays = await api.GetAsync<JsonElement>($"api/admin/data/audit?pageSize=100&from={today}&to={today}");
        Check("audit-period-filter", Rows(todays).All(r => DateTimeOffset.Parse(T(r, "occurred_at")).ToOffset(TimeSpan.FromHours(7)).Date == Today));
        var stock = await api.GetAsync<JsonElement>("api/admin/data/audit?pageSize=100&group=stock&actor=staff");
        Check("audit-group-and-person-filters", Rows(stock).All(r => T(r, "group") == "stock" && T(r, "actor_role") is not ("customer" or "system")) && stock.GetProperty("totalCount").GetInt32() <= total);
        var order = rows.Select(r => T(r, "subject_label")).FirstOrDefault(l => l.StartsWith("BZ-", StringComparison.Ordinal)) ?? "BZ-";
        var found = await api.GetAsync<JsonElement>("api/admin/data/audit?pageSize=100&q=" + Uri.EscapeDataString(order));
        Check("audit-search-by-order-code-finds-id-only-events", Rows(found).Count > 0 && Rows(found).All(r => T(r, "subject_label") == order || r.ToString().Contains(order, StringComparison.Ordinal)), new { order, n = Rows(found).Count });

        foreach (var (email, role, own) in new[] { ("nv01@botzone.local", "order_staff", "start_payment"), ("warehouse@botzone.local", "warehouse_staff", "create_purchase"), ("content@botzone.local", "content_staff", "") })
        {
            using var other = new ApiClient(Url());
            var me = await other.LoginAsync(email, Password());
            var data = await other.GetAsync<JsonElement>("api/admin/data/audit?pageSize=100");
            var lines2 = data.GetProperty("scope").GetProperty("actions").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
            var outside = Rows(data).Where(r => !lines2.Contains(T(r, "action")) && T(r, "actor_user_id") != me.Id).Select(r => T(r, "action")).Distinct().ToList();
            Check("audit-scope-" + role, outside.Count == 0 && lines2.Count > 0, outside);
            if (own.Length > 0)
            {
                var mine = await other.GetAsync<JsonElement>("api/admin/data/audit?pageSize=5&q=" + own);
                Check("audit-scope-includes-own-" + role, Rows(mine).Any(r => T(r, "action") == own && T(r, "actor_user_id") == me.Id));
            }
            try { await other.LogoutAsync(); } catch (ApiException) { }
        }

        // ── The page ──
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        async Task<Control> Open(Form window)
        {
            await Call(window, "NavigateAsync", "audit", null);
            await Until(() => Property(window, "CurrentPage") is Control p && p.GetType().Name == "AuditView" && Idle(p), "The audit page did not load.");
            await Settle(); return (Control)Property(window, "CurrentPage")!;
        }
        async Task Loaded(Control page) { await Task.Delay(150); await Until(() => Idle(page), "The audit page did not finish loading."); await Settle(); }
        static Rectangle In(Control root, Control c) => root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        // Whether the collapsed rail button shows its whole label, measured here on the button's own device, the way it is drawn.
        (int Need, int Has) RailLabel(Control rail)
        {
            var current = ((IEnumerable)Property(rail, "Items")!).Cast<object>().FirstOrDefault(i => (string)Property(i, "Key")! == Field<string>(rail, "selected"));
            var label = (string)Invoke(rail, "Label", current)!;
            using var g = rail.CreateGraphics();
            var need = TextRenderer.MeasureText(g, label, new Font("Segoe UI Semibold", 10.5f), Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            return (need, rail.Width - (int)Math.Round(46 * rail.DeviceDpi / 96f));
        }
        var startRequests = requests.Entries.Length;
        foreach (var wide in new[] { true, false })
        {
            var size = wide ? "wide" : "compact";
            Fit(main, wide); await Foreground(main);
            var page = await Open(main);
            var journal = (Control)Property(page, "Journal")!;
            List<object> Items() => ((IEnumerable)Property(journal, "Items")!).Cast<object>().ToList();
            var items = Items();
            Check("audit-page-reads-newest-" + size, items.Count == Math.Min(100, total) && (string)Property(items[0], "Id")! == T(rows[0], "id") && (bool)Property(page, "Modern")!, new { page = items.Count, total });
            var times = items.Select(x => (DateTimeOffset?)Property(x, "At")).ToList();
            Check("audit-page-order-" + size, times.Zip(times.Skip(1)).All(p => p.First >= p.Second));
            var clipped = Enumerable.Range(0, Math.Min(12, items.Count)).Select(i => ((IEnumerable)Invoke(journal, "Clipped", i)!).Cast<string>().ToList()).Where(c => c.Count > 0).ToList();
            Check("audit-lines-not-cut-" + size, clipped.Count == 0, clipped);
            var day = (DateTime)Property(items[0], "Day")!;
            var tally = (string)Invoke(journal, "DayTally", day)!;
            var serverDay = first.GetProperty("days").EnumerateArray().First();
            Check("audit-day-heading-counts-whole-day-" + size, tally == serverDay.GetProperty("count").GetInt32().ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " sự kiện" && serverDay.GetProperty("day").GetString() == day.ToString("yyyy-MM-dd"), tally);
            var groups = Field<Control>(page, "groups");
            var counts = first.GetProperty("groups").EnumerateArray().ToDictionary(g => g.GetProperty("key").GetString()!, g => g.GetProperty("count").GetInt32());
            var shownCounts = ((IEnumerable)Property(groups, "Items")!).Cast<object>().Select(i => (string)Property(i, "Key")!).Where(k => k.Length > 0).ToDictionary(k => k, k => (int?)Invoke(groups, "Count", k));
            Check("audit-rail-counts-" + size, shownCounts.All(p => p.Value == counts.GetValueOrDefault(p.Key)) && (int?)Invoke(groups, "Count", "") == total, shownCounts);
            var detail = Field<Control>(page, "detail");
            var title = Field<Label>(page, "dTitle");
            // A fresh page opens on the newest event; coming back keeps the event chosen before (D79).
            var chosen = wide ? items[0] : Property(journal, "Current")!;
            Check("audit-panel-shows-chosen-" + size, title.Text == (string)S("Action", chosen)! && Field<Label>(page, "dActor").Text.Length > 0 && (!wide || (string)Property(journal, "SelectedKey")! == (string)Property(items[0], "Id")!));
            var firstLabel = RailLabel(groups);
            Check("audit-compact-journal-alone-" + size, wide || !detail.Visible && Field<Control>(page, "listCard").Visible && firstLabel.Need <= firstLabel.Has, firstLabel);
            Check("audit-panel-within-window-" + size, In(page, detail).Right <= page.ClientSize.Width && In(page, detail).Bottom <= page.ClientSize.Height && In(page, Field<Control>(page, "listCard")).Width >= 300 || !wide, new { detail = In(page, detail), list = In(page, Field<Control>(page, "listCard")) });
            var statusText = Field<Label>(page, "Status").Text;
            Check("audit-status-names-read-time-" + size, statusText.StartsWith("Cập nhật ", StringComparison.Ordinal) && statusText.Contains(wide ? "Enter mở hồ sơ" : "Enter xem chi tiết", StringComparison.Ordinal), statusText);
            await Capture(main, "audit-" + size);

            // Choose an order event: the panel names the order and offers to open it.
            int OrderIndex() => items.FindIndex(x => (string)Property(x, "SubjectKind")! == "order" && ((string)Property(x, "SubjectLabel")!).Length > 0);
            var orderIndex = OrderIndex();
            // Newer events (staff changes, settings) can push every order event off the first page: look in the orders line then.
            if (orderIndex < 0) { await (Task)Invoke(page, "SetGroupAsync", "orders")!; await Loaded(page); items = Items(); orderIndex = OrderIndex(); }
            Check("audit-order-event-found-" + size, orderIndex >= 0, new { shown = items.Count });
            if (orderIndex >= 0)
            {
                Invoke(journal, "SelectKey", (string)Property(items[orderIndex], "Id")!, true); await Settle();
                // Narrow: Enter shows the event over the journal instead of leaving the page.
                if (!wide) { journal.Focus(); Invoke(journal, "OnKeyDown", new KeyEventArgs(Keys.Enter)); await Settle(); }
                Check("audit-compact-enter-shows-event-" + size, wide || detail.Visible && !Field<Control>(page, "listCard").Visible && ReferenceEquals(Property(main, "CurrentPage"), page));
                var openButton = Field<Button>(page, "open");
                Check("audit-panel-open-record-" + size, openButton.Visible && openButton.Text == "Mở đơn" && Field<Label>(page, "dSubject").Text.StartsWith("Đơn BZ-", StringComparison.Ordinal));
                var changeLines = (IEnumerable)Property(Property(page, "Changes")!, "Lines")!;
                Check("audit-panel-lists-changes-" + size, changeLines.Cast<object>().Any() || Field<Label>(page, "dNoChanges").Text.Length > 0);
                await Capture(main, "audit-order-" + size);
                if (!wide) { detail.Controls.OfType<Button>().First(b => b.Name == "auditDetailBack").PerformClick(); await Settle(); Check("audit-compact-back-to-journal", !detail.Visible && Field<Control>(page, "listCard").Visible); }
            }

            // A line of business.
            await (Task)Invoke(page, "SetGroupAsync", "stock")!; await Loaded(page);
            items = Items();
            var railNow = Field<Control>(page, "groups");
            var railLabel = RailLabel(railNow);
            Check("audit-rail-button-whole-" + size, wide || railLabel.Need <= railLabel.Has, railLabel);
            Check("audit-group-filter-" + size, items.Count > 0 && items.All(x => (string)Property(x, "Group")! == "stock") && (int)Property(page, "Total")! == counts["stock"], new { n = items.Count, total = Property(page, "Total") });
            await Capture(main, "audit-stock-" + size);
            await (Task)Invoke(page, "SetGroupAsync", "")!; await Loaded(page);

            // Search by an order code, then the record of one event.
            var box = (TextBox)Property(Field<object>(page, "search"), "Box")!;
            box.Text = order; await Task.Delay(500); await Loaded(page);
            items = Items();
            Check("audit-search-" + size, items.Count == Rows(found).Count && items.Count > 0, new { page = items.Count, server = Rows(found).Count });
            await Capture(main, "audit-search-" + size);
            box.Text = ""; await Task.Delay(500); await Loaded(page);

            // Loading further keeps the order and repeats nothing.
            if (total > 100)
            {
                await (Task)Invoke(page, "LoadAsync", true)!; await Loaded(page);
                items = Items();
                var ids = items.Select(x => (string)Property(x, "Id")!).ToList();
                Check("audit-load-more-" + size, ids.Count == Math.Min(200, total) && ids.Distinct().Count() == ids.Count && ids.SequenceEqual(walk.Take(ids.Count)), new { n = ids.Count });
            }
            // Today only.
            Invoke(page, "SetPeriod", "today", null, null); await Loaded(page);
            items = Items();
            Check("audit-today-" + size, items.All(x => (DateTime)Property(x, "Day")! == Today) && (int)Property(page, "Total")! == todays.GetProperty("totalCount").GetInt32());
            Invoke(page, "SetPeriod", "all", null, null); await Loaded(page);

            // A range of days: the app's own date fields open in a row under the periods, inside the window, above the journal.
            Invoke(page, "OpenRange"); await Settle();
            var rangeRow = Field<Control>(page, "range");
            var fromPick = Field<DateTimePicker>(page, "fromPick"); var toPick = Field<DateTimePicker>(page, "toPick");
            var rowBox = In(page, rangeRow);
            Check("audit-range-row-opens-" + size, rangeRow.Visible && rowBox.Right <= page.ClientSize.Width && rowBox.Bottom <= In(page, Field<Control>(page, "listCard")).Top
                && rangeRow.Controls.Cast<Control>().Where(c => c.Visible && c.Width > 0 && c.Name != "").All(c => c.Right <= rangeRow.Width), new { row = rowBox, page = page.ClientSize });
            fromPick.Value = Today; toPick.Value = Today.AddDays(-1);
            Invoke(page, "ApplyRange"); await Settle();
            Check("audit-range-refuses-backwards-" + size, (string)Property(page, "Period")! == "all" && Field<Label>(page, "rangeNote").Text.Length > 0);
            fromPick.Value = Today.AddDays(-6); toPick.Value = Today;
            Invoke(page, "ApplyRange"); await Loaded(page);
            var week = await api.GetAsync<JsonElement>($"api/admin/data/audit?pageSize=1&from={Today.AddDays(-6):yyyy-MM-dd}&to={today}");
            Check("audit-range-reads-those-days-" + size, (string)Property(page, "Period")! == "pick" && (int)Property(page, "Total")! == week.GetProperty("totalCount").GetInt32() && rangeRow.Visible, new { page = Property(page, "Total"), server = week.GetProperty("totalCount").GetInt32() });
            await Capture(main, "audit-range-" + size);
            Invoke(page, "SetPeriod", "all", null, null); await Loaded(page);
            Check("audit-range-row-closes-" + size, !rangeRow.Visible);
        }
        Check("audit-walk-sends-nothing", !requests.Entries.Skip(startRequests).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));

        // ── Warehouse: own purchases appear, the page reads the same scope ──
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("warehouse@botzone.local", Password());
            var staffMain = (Form)Create("MainForm", other, actor, false); staffMain.Show(); Fit(staffMain, true);
            try
            {
                var page = await Open(staffMain);
                var server = await other.GetAsync<JsonElement>("api/admin/data/audit?pageSize=100");
                var items = ((IEnumerable)Property(Property(page, "Journal")!, "Items")!).Cast<object>().ToList();
                Check("audit-staff-page-matches-scope", items.Count == Rows(server).Count && (int)Property(page, "Total")! == server.GetProperty("totalCount").GetInt32());
                // The rail lists exactly the lines this scope has events in, every one of them in view.
                var rail = Field<Control>(page, "groups");
                var keys = ((IEnumerable)Property(rail, "Items")!).Cast<object>().Select(i => (string)Property(i, "Key")!).Where(k => k.Length > 0).ToHashSet();
                var withEvents = server.GetProperty("groups").EnumerateArray().Where(g => g.GetProperty("count").GetInt32() > 0).Select(g => g.GetProperty("key").GetString()!).ToHashSet();
                Check("audit-staff-rail-only-own-lines", keys.SetEquals(withEvents) && keys.All(k => k is "orders" or "after_sales" or "stock" or "content") && rail.Height >= (int)Property(rail, "PreferredHeight")!, new { keys, withEvents, height = rail.Height, wanted = Property(rail, "PreferredHeight") });
                await Foreground(staffMain); await Capture(staffMain, "audit-warehouse");
            }
            finally { staffMain.Close(); await Until(() => staffMain.IsDisposed || !staffMain.Visible, "The warehouse window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }
        // Optional: an API from before D78 (BOTZONE_OLD_API_URL). The page says so in a full-width row above the journal,
        // keeps the events it got in time order and locks the filters it cannot apply.
        if (Environment.GetEnvironmentVariable("BOTZONE_OLD_API_URL") is { Length: > 0 } oldUrl)
        {
            using var oldClient = new ApiClient(oldUrl);
            var oldActor = await oldClient.LoginAsync("owner@botzone.local", Password());
            var oldMain = (Form)Create("MainForm", oldClient, oldActor, false); oldMain.Show(); Fit(oldMain, true);
            try
            {
                var page = await Open(oldMain);
                var banner = Field<Label>(page, "oldApi"); var box = In(page, banner); var card = In(page, Field<Control>(page, "listCard"));
                var items = ((IEnumerable)Property(Property(page, "Journal")!, "Items")!).Cast<object>().Select(x => (DateTimeOffset?)Property(x, "At")).ToList();
                Check("audit-old-api-says-so", !(bool)Property(page, "Modern")! && banner.Visible && box.Width >= card.Width && box.Bottom <= card.Top && TextRenderer.MeasureText(banner.Text, banner.Font).Width <= box.Width
                    && !Field<Control>(page, "periods").Enabled && !Field<Control>(page, "person").Enabled && items.Count > 0 && items.Zip(items.Skip(1)).All(p => p.First >= p.Second), new { banner = box, card });
                await Foreground(oldMain); await Capture(oldMain, "audit-old-api");
            }
            finally { oldMain.Close(); await Until(() => oldMain.IsDisposed || !oldMain.Visible, "The old-API window did not close."); try { await oldClient.LogoutAsync(); } catch (ApiException) { } }
        }
        Fit(main, true);
    }
}
