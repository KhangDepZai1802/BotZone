using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 04, read only. Every attempt is opened in its queue and the record action is compared with
    // the checks the server makes before it accepts a result. Blocked attempts are pressed anyway: nothing
    // may be sent. Real results belong to the clone runs in docs/ux-audit/acceptance/04-payments.md.
    // Since the calendar layout (D44): the group counts, every day on the calendar, the day filter and the grouping by
    // method are checked against the same reads, and the page must fit a small laptop and the compact window.
    private async Task PaymentChecks(ApiClient owner, Form main)
    {
        static List<JsonElement> Rows(JsonElement data) => data.GetProperty("rows").EnumerateArray().ToList();
        async Task<List<JsonElement>> All(string module)
        {
            var rows = new List<JsonElement>();
            for (var page = 1; ; page++)
            {
                var data = await owner.GetAsync<JsonElement>($"api/admin/data/{module}?page={page}&pageSize=100");
                rows.AddRange(Rows(data));
                if (page * 100 >= data.GetProperty("totalCount").GetInt32()) return rows;
            }
        }
        static string Text(JsonElement row, string key) => row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static long Money(JsonElement row, string key) => row.TryGetProperty(key, out var v) ? v.ValueKind == JsonValueKind.Number ? v.GetInt64() : long.TryParse(v.GetString(), out var n) ? n : 0 : 0;
        static string N(long value) => value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
        // The group's sum in the short form the day strip uses, so the line fits beside the method's name.
        static string Brief(long amount)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            if (amount <= 0) return "";
            if (amount >= 1_000_000_000) return (amount / 1e9).ToString(amount >= 10_000_000_000 ? "0" : "0.#", vi) + " tỷ";
            if (amount >= 1_000_000) return (amount / 1e6).ToString(amount >= 100_000_000 ? "0" : "0.#", vi) + " tr";
            return (amount / 1e3).ToString("0", vi) + " ng";
        }

        var payments = await All("payments");
        var orders = (await All("orders")).GroupBy(x => Text(x, "order_no")).ToDictionary(g => g.Key, g => g.First());
        // Delivery is only in the order detail: read it for every order with a waiting attempt, as the server would.
        var detail = new Dictionary<string, JsonElement>();
        foreach (var no in payments.Where(x => Text(x, "status") == "pending").Select(x => Text(x, "order_no")).Distinct())
            if (orders.TryGetValue(no, out var order)) detail[no] = (await owner.GetAsync<JsonElement>("api/orders/" + Text(order, "id"))).GetProperty("order");
        bool Accepts(JsonElement attempt)
        {
            if (Text(attempt, "status") != "pending" || !detail.TryGetValue(Text(attempt, "order_no"), out var order)) return false;
            if (Text(order, "order_status") is "cancelled" or "completed") return false;
            return Text(attempt, "method") != "cod" || Text(order, "delivered_at").Length > 0;
        }
        static string Queue(JsonElement attempt, bool accepts) => Text(attempt, "status") switch { "pending" => accepts ? "todo" : "waiting", "success" => "paid", "reconciliation" => "late", _ => "closed" };
        // Orders that can take money with nothing waiting (round 2): the checks of start_payment and record_payment,
        // read from each order's own detail, independently of the page.
        var busy = payments.Where(x => Text(x, "status") is "pending" or "success" or "reconciliation").Select(x => Text(x, "order_no")).ToHashSet();
        var unstarted = new Dictionary<string, (string No, long Amount)>();
        // When each order with nothing waiting could first be collected, or its last try came to nothing.
        var unstartedSince = new Dictionary<string, DateTimeOffset?>();
        static DateTimeOffset? At(JsonElement row, string key) => DateTimeOffset.TryParse(Text(row, key), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var v) ? v : null;
        foreach (var order in orders.Values.Where(x => Text(x, "payment_method") is "cod" or "banking" && Text(x, "order_status") is "pending" or "confirmed" or "handed_off" && !busy.Contains(Text(x, "order_no"))))
        {
            var data = await owner.GetAsync<JsonElement>("api/orders/" + Text(order, "id"));
            var head = data.GetProperty("order");
            if (Text(head, "payment_method") == "cod" && Text(head, "delivered_at").Length == 0) continue;
            if (data.GetProperty("attempts").EnumerateArray().Any(a => Text(a, "status") == "pending") || data.GetProperty("receipts").EnumerateArray().Any(r => Text(r, "tender_kind") == "cash_demo")) continue;
            var cash = data.GetProperty("units").EnumerateArray().DistinctBy(u => Text(u, "id")).Sum(u => Money(u, "cash_planned_vnd"));
            if (cash > 0)
            {
                unstarted["order:" + Text(order, "id")] = (Text(order, "order_no"), cash);
                unstartedSince["order:" + Text(order, "id")] = new[] { Text(head, "payment_method") == "cod" ? At(head, "delivered_at") : At(head, "created_at") }
                    .Concat(data.GetProperty("attempts").EnumerateArray().Select(a => At(a, "created_at"))).Max();
            }
        }

        await Call(main, "NavigateAsync", "payments", null);
        var page = (Control)Property(main, "CurrentPage")!;
        await Until(() => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "Payments did not load.");
        var grid = Field<DataGridView>(page, "list");
        var record = Desc(page).OfType<Button>().Single(b => b.Name == "recordPayment");
        var notice = (Control)Property(Property(Field<object>(page, "preview"), "Footer")!, "Notice")!;
        var search = (TextBox)Property(Field<object>(page, "search"), "Box")!;
        Check("payments-own-workspace", page.GetType().Name == "PaymentsView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
        // The store takes real payments, so the page carries no demo badge (D147).
        Check("payments-no-demo-badge", !Desc(page).Any(c => c.Name == "demoBadge"));
        Check("payments-amount-not-editable", !Desc(page).OfType<NumericUpDown>().Any() && Desc(page).OfType<TextBox>().All(t => t == search));
        var todo = payments.Count(x => Queue(x, Accepts(x)) == "todo") + unstarted.Count;
        Check("payments-opens-on-work", (string?)Property(page, "ActiveQueue") == (todo > 0 ? "todo" : payments.Any(x => Queue(x, Accepts(x)) == "waiting") ? "waiting" : "paid"), new { active = Property(page, "ActiveQueue"), todo });

        var byId = payments.ToDictionary(x => Text(x, "id"));
        var bar = Desc(page).Single(c => c.Name == "paymentQueues");
        var strip = Desc(page).Single(c => c.Name == "paymentDays");
        var card = Desc(page).Single(c => c.Name == "paymentList");
        RadioButton Tab(string key) => Desc(bar).OfType<RadioButton>().Single(r => r.Name == "segment_" + key);
        var queues = new[] { "todo", "waiting", "paid", "late", "closed" };
        // Every item of a group with the day it counts from and its amount, read from the server, not the page.
        List<(string Id, string Method, DateTimeOffset? At, long Amount)> Items(string key) =>
            payments.Where(x => Queue(x, Accepts(x)) == key).Select(x => (Text(x, "id"), Text(x, "method"), At(x, "created_at"), Money(x, "requested_amount_vnd")))
                .Concat(key == "todo" ? unstarted.Select(x => (x.Key, orders.TryGetValue(x.Value.No, out var o) ? Text(o, "payment_method") : "", unstartedSince[x.Key], x.Value.Amount)) : []).ToList();
        static DateOnly Local(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(TimeSpan.FromHours(7)).DateTime);
        var counts = queues.Where(k => (string)Property(Tab(k), "CountText")! != Items(k).Count.ToString(CultureInfo.InvariantCulture) || (bool)Property(Tab(k), "Marked")! != (k == "todo" && Items(k).Count > 0))
            .Select(k => new { queue = k, shown = Property(Tab(k), "CountText"), want = Items(k).Count, marked = Property(Tab(k), "Marked") }).ToList();
        Check("payments-queue-counts-match-server", counts.Count == 0, new { counts });
        var start = requests.Entries.Length;
        var wrong = new List<object>();
        int seen = 0, blockedPressed = 0, openSeen = 0;
        var listedOrders = new List<string>();
        var dayWrong = new List<object>();
        var groupWrong = new List<object>();
        foreach (var key in queues)
        {
            Tab(key).PerformClick();
            await Settle();
            // The calendar: one cell for everything older, then each day up to today, with the group's count and sum on it
            // and a column on the scale of the largest day.
            var items = Items(key);
            var today = Local(DateTimeOffset.UtcNow);
            var span = (int)Property(strip, "Span")!;
            var first = today.AddDays(1 - span);
            var wantDays = new List<(string Day, int Count, long Amount)> { ("older", items.Count(x => x.At is { } a && Local(a) < first), items.Where(x => x.At is { } a && Local(a) < first).Sum(x => x.Amount)) };
            for (var d = first; d <= today; d = d.AddDays(1)) { var on = d; wantDays.Add((on.ToString("dd/MM"), items.Count(x => x.At is { } a && Local(a) == on), items.Where(x => x.At is { } a && Local(a) == on).Sum(x => x.Amount))); }
            var cells = ((System.Collections.IEnumerable)Property(strip, "Days")!).Cast<object>()
                .Select(x => (Day: Property(x, "Day") is DateOnly on ? on.ToString("dd/MM") : "older", Count: (int)Property(x, "Count")!, Amount: (long)Property(x, "Amount")!)).ToList();
            var largest = wantDays.Select(x => x.Amount).DefaultIfEmpty().Max();
            var room = (int)Math.Round(22 * strip.DeviceDpi / 96.0);
            var heights = wantDays.Select((x, i) => new { x.Day, drawn = (int)Invoke(strip, "ColumnHeight", i)!, expected = x.Amount <= 0 || largest <= 0 ? 0 : Math.Max((int)Math.Round(3 * strip.DeviceDpi / 96.0), (int)Math.Round(room * (double)x.Amount / largest)) })
                .Where(x => Math.Abs(x.drawn - x.expected) > 1).ToList();
            if (!cells.SequenceEqual(wantDays) || heights.Count > 0 || span < 7)
                dayWrong.Add(new { key, span, cells = cells.Select(x => $"{x.Day} {x.Count} {x.Amount}"), want = wantDays.Select(x => $"{x.Day} {x.Count} {x.Amount}"), heights });
            // The list keeps each method together in a fixed order, oldest first while open, with the method's count and
            // sum on its first line.
            var open = key is "todo" or "waiting";
            var lines = grid.Rows.Cast<DataGridViewRow>().Select(r => (Id: (string)Property(r.Tag!, "Key")!, Cell: r.Cells["Method"].Value!)).ToList();
            var expectedOrder = items.OrderBy(x => Array.IndexOf(new[] { "cod", "banking", "momo", "visa" }, x.Method) is var i and >= 0 ? i : 4)
                .ThenBy(x => open ? x.At : null).ThenByDescending(x => open ? null : x.At).ToList();
            var methodsInOrder = lines.Select(l => byId.TryGetValue(l.Id, out var a) ? Text(a, "method") : items.FirstOrDefault(x => x.Id == l.Id).Method).ToList();
            var ranks = methodsInOrder.Select(m => Array.IndexOf(new[] { "cod", "banking", "momo", "visa" }, m) is var i and >= 0 ? i : 4).ToList();
            var subs = lines.Select((l, i) => (string)Property(l.Cell, "Sub")!).ToList();
            var badSubs = expectedOrder.GroupBy(x => x.Method).Select(g => (g.Key, Want: $"{g.Count().ToString("N0", CultureInfo.GetCultureInfo("vi-VN"))} {(key == "todo" ? "khoản" : "lần")} · {Brief(g.Sum(x => x.Amount))}", Index: methodsInOrder.IndexOf(g.Key)))
                .Where(g => g.Index < 0 || subs[g.Index] != g.Want).Select(g => new { g.Key, g.Want, shown = g.Index >= 0 ? subs[g.Index] : null }).ToList();
            var extraSubs = subs.Where((x, i) => x.Length > 0 && (i == 0 ? false : methodsInOrder[i - 1] == methodsInOrder[i])).Count();
            var timeOrder = lines.Zip(lines.Skip(1)).Where(p => methodsInOrder[lines.IndexOf(p.First)] == methodsInOrder[lines.IndexOf(p.Second)])
                .Count(p => { var a = items.First(x => x.Id == p.First.Id).At; var b = items.First(x => x.Id == p.Second.Id).At; return open ? a > b : a < b; });
            if (!ranks.SequenceEqual(ranks.Order()) || badSubs.Count > 0 || extraSubs > 0 || timeOrder > 0 || lines.Count != items.Count)
                groupWrong.Add(new { key, ranks, badSubs, extraSubs, timeOrder, lines = lines.Count, items = items.Count });
            foreach (DataGridViewRow row in grid.Rows)
            {
                grid.CurrentCell = row.Cells.Cast<DataGridViewCell>().First(c => c.Visible);
                await Settle();
                var shown = Property(page, "Shown")!;
                var id = (string)Property(shown, "Id")!;
                if (unstarted.TryGetValue(id, out var expected))
                {
                    // One press starts the attempt and records it, for exactly the sum start_payment will ask.
                    listedOrders.Add(id);
                    var want = $"Xác nhận thu {N(expected.Amount)} ₫";
                    if (key != "todo" || !record.Visible || !record.Enabled || (string?)Property(page, "Outcome") == "success" && record.Text != want || !notice.Text.StartsWith("Tạo lần thu", StringComparison.Ordinal))
                        wrong.Add(new { id, queue = key, expected = want, visible = record.Visible, enabled = record.Enabled, text = record.Text, notice = notice.Text });
                    continue;
                }
                if (!byId.TryGetValue(id, out var api)) { wrong.Add(new { id, queue = key, unexpected = true }); continue; }
                var accepts = Accepts(api);
                var pending = Text(api, "status") == "pending";
                var amount = Money(api, "requested_amount_vnd");
                var label = (string?)Property(page, "Outcome") == "success" ? $"Xác nhận thu {N(amount)} ₫" : record.Text;
                var fine = Queue(api, accepts) == key && record.Visible == pending && record.Enabled == accepts
                    && (!accepts || record.Text == label) && (!pending || accepts || notice.Visible && notice.Text.Length > 0);
                if (!fine) wrong.Add(new { id, queue = key, status = Text(api, "status"), accepts, visible = record.Visible, enabled = record.Enabled, text = record.Text, notice = notice.Text });
                if (pending && !accepts) { record.PerformClick(); await Settle(); blockedPressed++; }
                if (accepts && openSeen++ == 0)
                {
                    // The result choice changes the action, never the amount.
                    var scenarios = Desc(page).OfType<RadioButton>().Where(r => r.Name.StartsWith("segment_", StringComparison.Ordinal) && r.Parent?.Name == "paymentScenarios").ToList();
                    var labels = new List<string>();
                    foreach (var choice in scenarios) { choice.Checked = true; await Settle(); labels.Add(record.Text); }
                    scenarios.FirstOrDefault()?.Select();
                    if (scenarios.Count > 0) { scenarios[0].Checked = true; await Settle(); }
                    Check("payments-choice-changes-action", scenarios.Count >= 2 && labels.Distinct().Count() == scenarios.Count && labels[0] == $"Xác nhận thu {N(amount)} ₫", new { labels });
                }
                seen++;
            }
        }
        Check("payments-every-attempt-listed", seen == payments.Count, new { seen, total = payments.Count });
        Check("payments-days-match-server", dayWrong.Count == 0, new { dayWrong });
        Check("payments-list-grouped-by-method", groupWrong.Count == 0, new { groupWrong });
        Check("payments-record-only-when-server-accepts", wrong.Count == 0, new { wrong });
        Check("payments-unstarted-orders-listed", unstarted.Count > 0 && listedOrders.Order().SequenceEqual(unstarted.Keys.Order()), new { expected = unstarted.Values.Select(x => x.No), listed = listedOrders.Count });
        Check("payments-blocked-fixture-present", blockedPressed > 0 && openSeen > 0, new { blockedPressed, openSeen });
        Check("payments-blocked-press-sends-nothing", requests.Entries.Skip(start).All(e => e.IsAllowed) && !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));

        // Choosing a day lists only that day and says so; choosing it again lists every day. The older cell gathers the rest.
        var filterWrong = new List<object>();
        var busiest = queues.OrderByDescending(k => Items(k).Count).First();
        Tab(busiest).PerformClick();
        await Settle();
        var spanNow = (int)Property(strip, "Span")!;
        var firstNow = Local(DateTimeOffset.UtcNow).AddDays(1 - spanNow);
        var pool = Items(busiest);
        var choices = pool.Where(x => x.At is not null).Select(x => Local(x.At!.Value)).Select(d => d < firstNow ? (DateOnly?)null : d).Distinct().ToList();
        foreach (var choice in choices)
        {
            Invoke(strip, "Choose", choice, true);
            await Settle();
            var ids = grid.Rows.Cast<DataGridViewRow>().Select(r => (string)Property(r.Tag!, "Key")!).Order().ToList();
            var wantIds = pool.Where(x => x.At is { } a && (choice is { } d ? Local(a) == d : Local(a) < firstNow)).Select(x => x.Id).Order().ToList();
            var title = (string)Property(card, "Title")!;
            var named = choice is { } c ? title.Contains(c.ToString("dd/MM"), StringComparison.Ordinal) || title.EndsWith("hôm nay", StringComparison.Ordinal) : title.Contains("trước " + firstNow.ToString("dd/MM"), StringComparison.Ordinal);
            if (!ids.SequenceEqual(wantIds) || !named) filterWrong.Add(new { day = choice?.ToString("dd/MM") ?? "older", shown = ids.Count, want = wantIds.Count, title });
            Invoke(strip, "Choose", choice, true);
            await Settle();
            if (grid.Rows.Count != pool.Count || (bool)Property(strip, "Filtered")!) filterWrong.Add(new { day = choice?.ToString("dd/MM") ?? "older", cleared = grid.Rows.Count, want = pool.Count });
        }
        Check("payments-day-filter", choices.Count >= 2 && filterWrong.Count == 0, new { busiest, choices = choices.Count, filterWrong });

        // A small laptop and the compact window: the group names, every day and the list's columns whole; on the compact
        // window the attempt opens over the list and "← Đối soát" comes back to the same line.
        var fitWrong = new List<object>();
        var restore = main.Size;
        foreach (var size in new[] { new Size(1366, 768), new Size(1000, 720) })
        {
            main.Size = size;
            await Settle();
            var heading = page.Controls.OfType<Label>().First(l => l.Font.Bold && l.Font.Size >= 20f);
            var titleCut = TextRenderer.MeasureText(heading.Text, heading.Font).Width > heading.Width;
            var tabsCut = bar.Width < (int)Property(bar, "PreferredWidth")! || Desc(bar).OfType<RadioButton>().Any(r => r.Width < (int)Invoke(r, "Measure")!);
            var clipped = new List<string>();
            foreach (var key in queues)
            {
                Tab(key).PerformClick();
                await Settle();
                var count = ((System.Collections.IEnumerable)Property(strip, "Days")!).Cast<object>().Count();
                clipped.AddRange(Enumerable.Range(0, count).Where(i => (bool)Invoke(strip, "Clipped", i)!).Select(i => $"{key} day {i}"));
                if ((int)Property(strip, "Span")! < 7) clipped.Add(key + " fewer than seven days");
                var columns = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
                if (columns.Sum(c => c.Width) > grid.Width || columns.Any(c => c.Width < c.MinimumWidth)) clipped.Add(key + " columns " + string.Join(",", columns.Select(c => c.Name + ":" + c.Width)) + " of " + grid.Width);
                if (!grid.Columns["Method"]!.Visible || !grid.Columns["Amount"]!.Visible) clipped.Add(key + " method or amount hidden");
                // The count and sum under each method's first line stay whole (the first column pads 16 + 6 pixels).
                var method = grid.Columns["Method"]!;
                var room = method.Width - (int)Math.Round(22 * grid.DeviceDpi / 96.0);
                using var small = new Font("Segoe UI", 9.5f);
                clipped.AddRange(grid.Rows.Cast<DataGridViewRow>().Select(r => (string)Property(r.Cells["Method"].Value!, "Sub")!)
                    .Where(x => x.Length > 0 && TextRenderer.MeasureText(x, small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width > room)
                    .Select(x => $"{key} method line '{x}' over {room}"));
            }
            if (titleCut || tabsCut || clipped.Count > 0) fitWrong.Add(new { size, titleCut, title = $"{TextRenderer.MeasureText(heading.Text, heading.Font).Width}/{heading.Width} '{heading.Text}'", tabsCut, clipped = clipped.Take(6) });
        }
        Tab("paid").PerformClick();
        await Settle();
        var chosen = (string?)Property(Property(page, "Shown")!, "Id") ?? "";
        grid.Focus();
        Invoke(grid, "ProcessDialogKey", Keys.Enter);
        await Settle();
        var opened = (bool)Property(page, "DetailOpen")! && !card.Visible && !strip.Visible && Desc(page).Single(c => c.Name == "paymentPreview").Visible;
        Desc(page).OfType<Button>().Single(b => b.Name == "paymentPreviewBack").PerformClick();
        await Settle();
        var back = !(bool)Property(page, "DetailOpen")! && card.Visible && (string?)Property(Property(page, "Shown")!, "Id") == chosen;
        main.Size = restore;
        await Settle();
        Check("payments-fits-small-screens", fitWrong.Count == 0, new { fitWrong });
        Check("payments-compact-opens-and-returns", opened && back, new { opened, back, chosen });

        // From an order: the reconcile button opens this page on that order, and writes nothing on the way.
        var target = unstarted.First();
        var paid = orders.Values.FirstOrDefault(x => payments.Any(p => Text(p, "order_no") == Text(x, "order_no") && Text(p, "status") == "success") && Text(x, "order_status") is not ("completed" or "cancelled"));
        var before = requests.Entries.Length;
        await Call(main, "NavigateAsync", "orders", null);
        var ordersPage = (Control)Property(main, "CurrentPage")!;
        Button? Reconcile() => Desc(ordersPage).OfType<Button>().FirstOrDefault(b => b.Name == "reconcileOrderPayment" && b.Visible);
        async Task OpenOrder(string orderId)
        {
            await Call(ordersPage, "OpenOrder", orderId);
            await Until(() => Property(ordersPage, "ActiveDetail") is { } detail && Property(detail, "CurrentState") is not null, "Order detail did not load.");
            await Settle();
        }
        var paidHasButton = false;
        if (paid.ValueKind == JsonValueKind.Object)
        {
            await OpenOrder(Text(paid, "id"));
            paidHasButton = Reconcile() is not null;
            ((Form)Property(ordersPage, "ActiveDetail")!).Close();
            await Settle();
        }
        Check("payments-paid-order-has-no-reconcile", paid.ValueKind == JsonValueKind.Object && !paidHasButton, new { paid = paid.ValueKind == JsonValueKind.Object ? Text(paid, "order_no") : "" });
        await OpenOrder(target.Key["order:".Length..]);
        var button = Reconcile();
        button?.PerformClick();
        await Until(() => Property(main, "CurrentPage") is Control now && now.GetType().Name == "PaymentsView" && Property(now, "Shown") is { } s && (string)Property(s, "Id")! == target.Key, "Reconcile did not open the order on the payments page.");
        var landed = (Control)Property(main, "CurrentPage")!;
        Check("payments-order-reconcile-opens-order", button is not null && (string?)Property(landed, "ActiveQueue") == "todo" && Field<DataGridView>(landed, "list").SelectedRows.Count == 1, new { order = target.Value.No });
        Check("payments-order-reconcile-sends-nothing", !requests.Entries.Skip(before).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));
    }
}
