using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 14, read only. Owner and order staff open Hoàn tiền and every case in every queue. Each case must show
    // what the server's refund_cases read says (paid, refunded, still to refund) and sit in the queue those facts put
    // it in; only the owner gets the button, and it names the amount the server will refund. The warehouse has no
    // page and no read. Real refunds belong to the clone runs in docs/ux-audit/acceptance/14-refunds.md.
    // Since the ledger layout (D42): the band's total and sources, every ledger bar and the source filter are checked
    // against the same read, and the page must fit a small laptop and the compact window.
    private async Task RefundChecks(ApiClient owner, Form ownerMain)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static long Money(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v)
            ? v.ValueKind == JsonValueKind.Number ? v.GetInt64() : long.TryParse(v.ValueKind == JsonValueKind.String ? v.GetString() : "", out var n) ? n : 0 : 0;
        static string Vnd(long value) => value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫";
        static JsonElement[] List(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        // The queue the server's facts put a case in, worked out here rather than read from the page.
        static bool Confirm(JsonElement c) => Money(c, "remaining_vnd") == 0 && Money(c, "refunded_vnd") == 0 && (Text(c, "return_state") == "credited" || Text(c, "claim_state") == "refund");
        static string Queue(JsonElement c) => Money(c, "remaining_vnd") > 0 ? (List(c, "refunds") is { Length: > 0 } tries && Text(tries[^1], "status") == "failed" ? "failed" : "todo")
            : Confirm(c) ? "todo" : Money(c, "refunded_vnd") > 0 ? "done" : "none";
        // Where the money came from, named as the page names it, from the read's own links.
        static string Source(JsonElement c) => Text(c, "return_request_id").Length > 0 ? "Trả hàng" : Text(c, "warranty_claim_id").Length > 0 ? "BotZone Care"
            : Text(c, "shipment_id").Length > 0 ? "Giao thất bại" : Text(c, "kind") == "order" ? Text(c, "order_status") switch { "reconciliation" => "Tiền về muộn", "expired" => "Đơn hết hạn", _ => "Đơn đã hủy" } : "Chứng từ giảm";
        // What a group adds up: still owed while open, what went back once refunded, nothing for "no refund".
        static long Value(string queue, JsonElement c) => queue switch { "done" => Money(c, "refunded_vnd"), "none" => 0, _ => Money(c, "remaining_vnd") };
        static string Count(int n) => n.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " khoản";
        async Task<List<JsonElement>> All(ApiClient api, string module)
        {
            var rows = new List<JsonElement>();
            for (var number = 1; ; number++)
            {
                var data = await api.GetAsync<JsonElement>($"api/admin/data/{module}?page={number}&pageSize=100");
                rows.AddRange(data.GetProperty("rows").EnumerateArray().Select(x => x.Clone()));
                if (number * 100 >= data.GetProperty("totalCount").GetInt32()) break;
            }
            return rows;
        }

        var cases = await All(owner, "refund_cases");
        var byId = cases.ToDictionary(c => Text(c, "id"));
        var queues = new[] { "todo", "failed", "done", "none" };
        Check("refunds-fixtures-present", queues.Count(k => cases.Any(c => Queue(c) == k)) >= 3 && cases.Any(Confirm) && cases.Any(c => Text(c, "kind") == "order"),
            new { queues = cases.GroupBy(Queue).ToDictionary(g => g.Key, g => g.Count()), confirm = cases.Count(Confirm), orders = cases.Count(c => Text(c, "kind") == "order") });
        // What the read says went back matches the refunds themselves, case by case (credit note, or cancelled order).
        var refunds = await All(owner, "refunds");
        var paidBack = refunds.Where(r => Text(r, "status") == "completed").GroupBy(r => Text(r, "order_id") + ":" + Text(r, "credit_note_id")).ToDictionary(g => g.Key, g => g.Sum(r => Money(r, "amount_vnd")));
        var sums = cases.Select(c => new { id = Text(c, "id"), read = Money(c, "refunded_vnd"), refunds = paidBack.GetValueOrDefault(Text(c, "order_id") + ":" + Text(c, "credit_note_id")) }).Where(x => x.read != x.refunds).ToList();
        Check("refunds-read-matches-refund-rows", sums.Count == 0, new { mismatched = sums });
        // Nothing is still to refund beyond what was paid, and a case already paid back in full owes nothing.
        var impossible = cases.Where(c => Money(c, "remaining_vnd") < 0 || Money(c, "remaining_vnd") + Money(c, "refunded_vnd") > Money(c, "paid_vnd")).Select(c => Text(c, "id")).ToList();
        Check("refunds-remaining-within-paid", impossible.Count == 0, new { impossible });

        async Task Walk(string role, Form main)
        {
            await Call(main, "NavigateAsync", "refunds", null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "Refunds did not load for " + role + ".");
            Check($"refunds-{role}-own-workspace", page.GetType().Name == "RefundsView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
            var first = cases.Any(c => Queue(c) == "todo") ? "todo" : cases.Any(c => Queue(c) == "failed") ? "failed" : "done";
            Check($"refunds-{role}-opens-on-work", (string?)Property(page, "ActiveQueue") == first, new { active = Property(page, "ActiveQueue"), expected = first });
            var act = Desc(page).OfType<Button>().Single(b => b.Name == "executeRefund");
            var figures = Desc(page).Single(c => c.Name == "refundFigures");
            var grid = Field<DataGridView>(page, "list");
            var bar = Desc(page).Single(c => c.Name == "refundQueues");
            var band = Desc(page).Single(c => c.Name == "refundSources");
            var ledger = Desc(page).Single(c => c.Name == "refundLedger");
            RadioButton Tab(string key) => Desc(bar).OfType<RadioButton>().Single(r => r.Name == "segment_" + key);
            // The owner's own work is marked: what is still to refund or confirm, and the refunds to try again.
            bool Mine(string key) => role == "owner" && key is "todo" or "failed" && cases.Any(c => Queue(c) == key);
            var counts = queues.Where(k => (string)Property(Tab(k), "CountText")! != cases.Count(c => Queue(c) == k).ToString(CultureInfo.InvariantCulture) || (bool)Property(Tab(k), "Marked")! != Mine(k))
                .Select(k => new { queue = k, shown = Property(Tab(k), "CountText"), want = cases.Count(c => Queue(c) == k), marked = Property(Tab(k), "Marked"), mine = Mine(k) }).ToList();
            Check($"refunds-{role}-queue-counts-match-server", counts.Count == 0, new { counts });

            var start = requests.Entries.Length;
            var seen = new List<string>();
            var wrong = new List<object>();
            var bandWrong = new List<object>();
            var barWrong = new List<object>();
            foreach (var key in queues)
            {
                Tab(key).PerformClick();
                await Settle();
                // The band: the group's total, then each source with its amount and count, largest first, on one scale.
                var group = cases.Where(c => Queue(c) == key).ToList();
                var caption = key switch { "todo" => "Còn phải hoàn", "failed" => "Chờ thử lại", "done" => "Đã trả khách", _ => "Không cần hoàn" };
                var figure = key == "none" ? Count(group.Count) : Vnd(group.Sum(c => Value(key, c)));
                var wantSources = group.GroupBy(Source).Select(g => (Key: g.Key, Amount: g.Sum(c => Value(key, c)), Count: g.Count()))
                    .OrderByDescending(x => x.Amount).ThenByDescending(x => x.Count).ThenBy(x => x.Key, StringComparer.CurrentCulture).ToList();
                var shownSources = ((System.Collections.IEnumerable)Property(band, "Sources")!).Cast<object>()
                    .Select(x => (Key: (string)Property(x, "Key")!, Amount: (long)Property(x, "Amount")!, Count: (int)Property(x, "Count")!)).ToList();
                var largest = wantSources.Select(x => x.Amount).DefaultIfEmpty().Max();
                var lengths = wantSources.Where(x => (int)Invoke(band, "BarRoom", x.Key)! > 0).Select(x =>
                {
                    var room = (int)Invoke(band, "BarRoom", x.Key)!;
                    var expected = !(bool)Property(band, "Bars")! || x.Amount <= 0 || largest <= 0 ? 0 : Math.Max((int)Math.Round(3 * band.DeviceDpi / 96.0), (int)Math.Round(room * (double)x.Amount / largest));
                    return new { x.Key, drawn = (int)Invoke(band, "BarWidth", x.Key)!, expected };
                }).Where(x => Math.Abs(x.drawn - x.expected) > 1).ToList();
                var ink = (Color)Property(band, "Ink")!;
                if ((string)Property(band, "Caption")! != caption || (string)Property(band, "Figure")! != figure || !shownSources.SequenceEqual(wantSources) || lengths.Count > 0
                    || (bool)Property(band, "Bars")! != (key != "none") || ink.ToArgb() != (key == "done" ? ColorTranslator.FromHtml("#2E78B0") : ColorTranslator.FromHtml("#963A5E")).ToArgb())
                    bandWrong.Add(new { key, caption = Property(band, "Caption"), figure = Property(band, "Figure"), want = figure, sources = shownSources.Select(x => $"{x.Key} {x.Amount} {x.Count}"), expected = wantSources.Select(x => $"{x.Key} {x.Amount} {x.Count}"), lengths, ink = ink.Name });
                var scale = group.Select(c => Money(c, "paid_vnd")).DefaultIfEmpty().Max();
                foreach (DataGridViewRow row in grid.Rows)
                {
                    grid.CurrentCell = row.Cells.Cast<DataGridViewCell>().First(c => c.Visible);
                    await Settle();
                    var id = (string)Property(Property(page, "Shown")!, "Id")!;
                    seen.Add(id);
                    if (!byId.TryGetValue(id, out var c)) { wrong.Add(new { id, queue = key, unexpected = true }); continue; }
                    var shown = ((IReadOnlyList<string>)Property(figures, "Values")!).ToArray();
                    var want = new[] { Vnd(Money(c, "paid_vnd")), Vnd(Money(c, "refunded_vnd")), Vnd(Money(c, "remaining_vnd")) };
                    // The owner may act while something is owed or a case waits for the no-refund confirmation.
                    var acting = role == "owner" && (Money(c, "remaining_vnd") > 0 || Confirm(c));
                    // A newly opened case starts on "Hoàn thành", so the button names what the server will refund.
                    var label = Confirm(c) ? "Xác nhận không cần hoàn" : "Hoàn " + Vnd(Money(c, "remaining_vnd"));
                    var fine = Queue(c) == key && shown.SequenceEqual(want) && act.Visible == acting && (!acting || act.Enabled && act.Text == label);
                    if (!fine) wrong.Add(new { id, queue = key, want = Queue(c), figures = shown, expected = want, act = act.Visible, act.Text, acting });
                    // The ledger line's bar: what the customer paid, as refunded then still owed, on the group's scale; none
                    // where nothing was paid or nothing is refunded in this group.
                    var cell = row.Cells["Amount"].Value!;
                    var drawn = Property(cell, "Bar");
                    var bars = key != "none" && !Confirm(c);
                    var parts = drawn is null ? [] : ((ValueTuple<long, Color>[])Property(drawn, "Parts")!).Select(x => (x.Item1, x.Item2.ToArgb())).ToArray();
                    var expectedParts = new[] { (Money(c, "refunded_vnd"), ColorTranslator.FromHtml("#2E78B0").ToArgb()), (Money(c, "remaining_vnd"), ColorTranslator.FromHtml("#963A5E").ToArgb()) };
                    var mainText = (string)Property(cell, "Main")!;
                    var amount = Vnd(key switch { "done" => Money(c, "refunded_vnd"), "none" => Money(c, "paid_vnd"), _ => Money(c, "remaining_vnd") });
                    if ((drawn is not null) != bars || drawn is not null && ((long)Property(drawn, "Scale")! != scale || !parts.SequenceEqual(expectedParts)) || mainText != amount)
                        barWrong.Add(new { id, key, bar = drawn is not null, bars, scale = drawn is null ? 0 : Property(drawn, "Scale"), want = scale, parts = parts.Select(x => $"{x.Item1}:{x.Item2:X8}"), expectedParts = expectedParts.Select(x => $"{x.Item1}:{x.Item2:X8}"), mainText, amount });
                }
            }
            Check($"refunds-{role}-every-case-listed", seen.Order().SequenceEqual(cases.Select(c => Text(c, "id")).Order()), new { seen = seen.Count, total = cases.Count });
            Check($"refunds-{role}-figures-and-action-match-server", wrong.Count == 0, new { wrong });
            Check($"refunds-{role}-band-matches-server", bandWrong.Count == 0, new { bandWrong });
            Check($"refunds-{role}-ledger-bars-match-server", barWrong.Count == 0, new { barWrong = barWrong.Take(6), count = barWrong.Count });

            // Choosing a source narrows the ledger to it and says so; choosing it again shows the whole group.
            var filterKey = queues.FirstOrDefault(k => cases.Where(c => Queue(c) == k).Select(Source).Distinct().Count() > 1) ?? "";
            var filterWrong = new List<object>();
            if (filterKey.Length > 0)
            {
                Tab(filterKey).PerformClick();
                await Settle();
                var group = cases.Where(c => Queue(c) == filterKey).ToList();
                foreach (var source in group.Select(Source).Distinct().ToList())
                {
                    Invoke(band, "Choose", source, true);
                    await Settle();
                    var ids = grid.Rows.Cast<DataGridViewRow>().Select(r => (string)Property(r.Tag!, "Key")!).ToList();
                    var expected = group.Where(c => Source(c) == source).Select(c => Text(c, "id")).Order().ToList();
                    var title = (string)Property(ledger, "Title")!;
                    if (!ids.Order().SequenceEqual(expected) || (string)Property(page, "SourceFilter")! != source || !title.EndsWith(" · " + source, StringComparison.Ordinal))
                        filterWrong.Add(new { source, shown = ids.Count, want = expected.Count, filter = Property(page, "SourceFilter"), title });
                    Invoke(band, "Choose", source, true);
                    await Settle();
                    if (grid.Rows.Count != group.Count || (string)Property(page, "SourceFilter")! != "")
                        filterWrong.Add(new { source, cleared = grid.Rows.Count, want = group.Count, filter = Property(page, "SourceFilter") });
                }
            }
            Check($"refunds-{role}-source-filter", filterKey.Length > 0 && filterWrong.Count == 0, new { filterKey, filterWrong });
            Check($"refunds-{role}-reading-sends-nothing", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));

            // A small laptop and the compact window: the group names, the band and the ledger's amounts whole; on the
            // compact window the case opens over the ledger and "← Sổ hoàn tiền" comes back to the same line.
            var fitWrong = new List<object>();
            var restore = main.Size;
            var legend = Desc(page).Single(c => c.Name == "refundLegend");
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
                    if ((bool)Invoke(band, "Clipped", "#hero")!) clipped.Add(key + " total");
                    clipped.AddRange(((System.Collections.IEnumerable)Property(band, "Cells")!).Cast<object>().Select(x => (string)Property(x.GetType().GetField("Item1")!.GetValue(x)!, "Key")!)
                        .Where(k => k.Length > 0 && (bool)Invoke(band, "Clipped", k)!).Select(k => key + " " + k));
                    var amount = grid.Columns["Amount"]!;
                    if (!amount.Visible || amount.Width < (int)Math.Round(150 * grid.DeviceDpi / 96.0)) clipped.Add(key + " amount column " + amount.Width);
                    // No column runs past the ledger's edge, and none is squeezed under its least width.
                    var columns = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
                    if (columns.Sum(c => c.Width) > grid.Width || columns.Any(c => c.Width < c.MinimumWidth)) clipped.Add(key + " columns " + string.Join(",", columns.Select(c => c.Name + ":" + c.Width)) + " of " + grid.Width);
                    var titleWidth = TextRenderer.MeasureText((string)Property(ledger, "Title")!, new Font("Segoe UI Semibold", 12f)).Width;
                    if (legend.Visible && legend.Left < titleWidth) clipped.Add(key + " legend over title");
                    if (band.Right > ledger.Right || grid.Parent != ledger) clipped.Add(key + " band");
                }
                if (titleCut || tabsCut || clipped.Count > 0) fitWrong.Add(new { size, titleCut, tabsCut, clipped = clipped.Take(6) });
            }
            Tab(first).PerformClick();
            await Settle();
            var chosen = (string?)Property(Property(page, "Shown")!, "Id") ?? "";
            grid.Focus();
            Invoke(grid, "ProcessDialogKey", Keys.Enter);
            await Settle();
            var opened = (bool)Property(page, "DetailOpen")! && !ledger.Visible && !band.Visible && Desc(page).Single(c => c.Name == "refundPreview").Visible;
            Desc(page).OfType<Button>().Single(b => b.Name == "refundPreviewBack").PerformClick();
            await Settle();
            var back = !(bool)Property(page, "DetailOpen")! && ledger.Visible && (string?)Property(Property(page, "Shown")!, "Id") == chosen;
            main.Size = restore;
            await Settle();
            Check($"refunds-{role}-ledger-fits-small-screens", fitWrong.Count == 0, new { fitWrong });
            Check($"refunds-{role}-compact-opens-and-returns", opened && back, new { opened, back, chosen });
        }

        await Walk("owner", ownerMain);
        var staffApi = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
        var staff = await staffApi.LoginAsync("nv01@botzone.local", Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
        Check("refunds-order_staff-session", staff.Role == "order_staff", new { staff.Role });
        var staffMain = (Form)Create("MainForm", staffApi, staff, false);
        staffMain.Show();
        Fit(staffMain, true);
        try { await Walk("order_staff", staffMain); }
        finally { staffMain.Close(); await Until(() => staffMain.IsDisposed || !staffMain.Visible, "The order staff window did not close."); }

        // The warehouse has neither the page nor the read.
        using var warehouseApi = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
        var warehouse = await warehouseApi.LoginAsync("warehouse@botzone.local", Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
        var warehouseMain = (Form)Create("MainForm", warehouseApi, warehouse, false);
        try
        {
            var refused = false;
            try { await warehouseApi.GetAsync<JsonElement>("api/admin/data/refund_cases?page=1&pageSize=1"); }
            catch (ApiException ex) when (ex.Code == "FORBIDDEN") { refused = true; }
            Check("refunds-warehouse-has-no-page-or-read", !Nav(warehouseMain, "buttons").Any(x => x.Key == "refunds") && refused, new { refused });
        }
        finally { warehouseMain.Dispose(); try { await warehouseApi.LogoutAsync(); } catch (ApiException) { } }
    }
}
