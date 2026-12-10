using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 09, read only. Owner and warehouse open Nhập hàng and every order in every queue: the queue, the button and
    // the lines must match the server (D21 read), and only the owner reads costs. The receipt and creation forms are
    // filled and checked but never sent. Real receipts, approvals and creations belong to the clone runs in
    // docs/ux-audit/acceptance/09-purchases.md.
    private async Task PurchaseChecks(ApiClient owner, Form ownerMain)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) ? v.ValueKind switch { JsonValueKind.String => v.GetString()!, JsonValueKind.Number => v.GetRawText(), _ => "" } : "";
        static int Int(JsonElement row, string key) => int.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        static JsonElement[] List(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        static int Remaining(JsonElement o) => List(o, "lines").Sum(l => Int(l, "remaining"));
        static string Queue(JsonElement o) => Text(o, "status") switch { "draft" => "approve", "approved" or "part_received" => "receive", _ => "done" };
        // approve_purchase: owner, draft. receive_goods: warehouse, approved or part received, approved by someone, something left.
        static bool Approvable(string role, JsonElement o) => role == "owner" && Text(o, "status") == "draft";
        static bool Receivable(string role, JsonElement o) => role == "warehouse_staff" && Text(o, "status") is "approved" or "part_received" && Text(o, "approved_by").Length > 0 && Remaining(o) > 0;
        static IEnumerable<string> Serials(JsonElement o) => List(o, "receipts").SelectMany(r => List(r, "lines")).SelectMany(l => List(l, "serials")).Select(s => s.GetString() ?? "");
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        async Task<List<JsonElement>> All(ApiClient api)
        {
            var rows = new List<JsonElement>();
            for (var number = 1; ; number++)
            {
                var data = await api.GetAsync<JsonElement>($"api/admin/data/purchases?page={number}&pageSize=100");
                rows.AddRange(data.GetProperty("rows").EnumerateArray().Select(x => x.Clone()));
                if (number * 100 >= data.GetProperty("totalCount").GetInt32()) break;
            }
            return rows;
        }

        var orders = await All(owner);
        var byId = orders.ToDictionary(o => Text(o, "id"));
        var queues = new[] { "approve", "receive", "done" };
        Check("purchase-fixtures-present", queues.All(k => orders.Any(o => Queue(o) == k)) && orders.Any(o => Text(o, "status") == "part_received" && List(o, "lines").Any(l => Text(l, "tracking") == "serialized" && Int(l, "remaining") > 0) && Serials(o).Any())
            && orders.Any(o => List(o, "lines").Any(l => Text(l, "tracking") != "serialized" && Int(l, "remaining") > 0)),
            new { queues = orders.GroupBy(Queue).ToDictionary(g => g.Key, g => g.Count()) });
        // The read route (D21): every order carries its lines with what is received and left, and its receipts.
        Check("purchase-read-route-current", orders.All(o => o.TryGetProperty("lines", out _) && o.TryGetProperty("receipts", out _) && o.TryGetProperty("approved_at", out _))
            && orders.SelectMany(o => List(o, "lines")).All(l => Int(l, "remaining") == Math.Max(0, Int(l, "ordered") - Int(l, "received"))));

        async Task Walk(string role, Form main, List<JsonElement> read)
        {
            var owns = role == "owner";
            Check($"purchase-{role}-cost-only-for-owner", read.SelectMany(o => List(o, "lines")).All(l => l.TryGetProperty("unitCostVnd", out _) == owns));
            await Call(main, "NavigateAsync", "purchases", null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "Purchases did not load for " + role + ".");
            Check($"purchase-{role}-own-workspace", page.GetType().Name == "PurchasesView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
            var first = owns && read.Any(o => Queue(o) == "approve") ? "approve" : "receive";
            Check($"purchase-{role}-opens-on-work", (string?)Property(page, "ActiveQueue") == first, new { active = Property(page, "ActiveQueue"), expected = first });
            // The groups are tabs over the cards (D46): each counts its orders; the dot marks this person's work.
            var bar = Desc(page).Single(c => c.Name == "purchaseQueues");
            RadioButton Tab(string key) => Desc(bar).OfType<RadioButton>().Single(r => r.Name == "segment_" + key);
            bool Mine(string k) => k == "approve" ? owns && read.Any(o => Queue(o) == k) : k == "receive" && !owns && read.Any(o => Receivable(role, o));
            var counts = queues.Where(k => (string)Property(Tab(k), "CountText")! != read.Count(o => Queue(o) == k).ToString(CultureInfo.InvariantCulture) || (bool)Property(Tab(k), "Marked")! != Mine(k))
                .Select(k => new { queue = k, shown = Property(Tab(k), "CountText"), want = read.Count(o => Queue(o) == k), marked = Property(Tab(k), "Marked"), mine = Mine(k) }).ToList();
            Check($"purchase-{role}-queue-counts-match-server", counts.Count == 0, new { counts });
            var create = Desc(page).OfType<Button>().Single(b => b.Name == "createPurchase");
            Check($"purchase-{role}-can-create", create.Visible && create.Enabled);

            var approve = Desc(page).OfType<Button>().Single(b => b.Name == "approvePurchase");
            var receive = Desc(page).OfType<Button>().Single(b => b.Name == "receivePurchase");
            var lines = Field<DataGridView>(page, "pLines");
            var figures = Field<Control>(page, "pFigures");
            var history = Field<Control>(page, "pHistory");
            var notice = (Control)Property(Property(Field<object>(page, "preview"), "Footer")!, "Notice")!;
            var board = Field<Control>(page, "board");
            List<object> Cards() => ((System.Collections.IEnumerable)Property(board, "Cards")!).Cast<object>().ToList();
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            string N(long n) => n.ToString("N0", vi);
            var least = (int)Math.Round(3 * board.DeviceDpi / 96.0);
            var cardsWrong = new List<object>();
            var barsWrong = new List<object>();
            var start = requests.Entries.Length;
            var seen = new List<string>();
            var wrong = new List<object>();
            var linesWrong = new List<object>();
            var leaks = new List<object>();
            // An open order whose lines are all received (old data): nothing to receive, said so, and listed after the real work.
            var unclosedSeen = 0;
            var unclosedWrong = new List<object>();
            foreach (var key in queues)
            {
                Tab(key).PerformClick();
                await Settle();
                var pastUnclosed = false;
                var cards = Cards();
                for (var i = 0; i < cards.Count; i++)
                {
                    var card = cards[i];
                    Invoke(board, "SelectKey", (string)Property(card, "Key")!, true);
                    await Task.Delay(120);
                    var id = (string)Property(Property(page, "Shown")!, "Id")!;
                    seen.Add(id);
                    if (!byId.TryGetValue(id, out var o)) { wrong.Add(new { id, queue = key, unexpected = true }); continue; }
                    if (Queue(o) != key || approve.Visible != Approvable(role, o) || receive.Visible != Receivable(role, o))
                        wrong.Add(new { id, queue = key, want = Queue(o), status = Text(o, "status"), approve = approve.Visible, receive = receive.Visible });
                    // Every line is listed, with what is left of it; devices first, as the receipt form scans them first.
                    var listed = lines.Rows.Cast<DataGridViewRow>().Select(x => (string)Property(x.Tag!, "Key")!).ToList();
                    var want = List(o, "lines").OrderByDescending(l => Text(l, "tracking") == "serialized").Select(l => Text(l, "id")).ToList();
                    var lefts = lines.Rows.Cast<DataGridViewRow>().Select(x => x.Cells["Left"].Value?.ToString() ?? "").ToList();
                    var wantLeft = List(o, "lines").OrderByDescending(l => Text(l, "tracking") == "serialized").Select(l => Int(l, "remaining") > 0 || key == "approve" ? Int(l, "remaining").ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) : "Đủ").ToList();
                    if (!listed.SequenceEqual(want) || !lefts.SequenceEqual(wantLeft)) linesWrong.Add(new { id, listed, want, lefts, wantLeft });

                    // The card against the server: code, state, the owner's total, its first three lines with what is
                    // ordered, received and left, and the count of the rest. While receiving, each bar is as long as
                    // received / ordered of its line (at least 3 px once something came in).
                    var server = List(o, "lines").OrderByDescending(l => Text(l, "tracking") == "serialized").ToList();
                    int Got(JsonElement l) => Math.Min(Int(l, "received"), Int(l, "ordered"));
                    var open = Queue(o) == "receive" && List(o, "lines").Length > 0 && Remaining(o) == 0;
                    var inactive = o.TryGetProperty("supplier_active", out var active) && active.ValueKind == JsonValueKind.False;
                    var wantPill = key switch
                    {
                        "approve" => inactive ? "Nhà cung cấp ngừng" : "",
                        "receive" => open ? "Đủ hàng, chưa đóng" : server.Sum(Got) == 0 ? "" : "Nhận dở",
                        _ => Text(o, "status") == "cancelled" ? "Đã hủy" : ""
                    };
                    var costs = server.Select(l => long.TryParse(Text(l, "unitCostVnd"), out var c) ? c * Int(l, "ordered") : (long?)null).ToList();
                    var wantSub = key == "approve" && owns && server.Count > 0 && costs.All(c => c is not null) ? $"Tổng {N(costs.Sum(c => c!.Value))} ₫ · {Text(o, "supplier")}" : Text(o, "supplier");
                    var shownLines = ((System.Collections.IEnumerable)Property(card, "Lines")!).Cast<object>().ToList();
                    var wantLines = server.Take(3).Select((l, j) => (Name: Text(l, "product"), Ordered: Int(l, "ordered"), Received: key == "approve" ? 0 : Got(l), Bar: key == "receive",
                        End: key switch
                        {
                            "approve" => owns && costs[j] is { } c ? N(c) + " ₫" : "",
                            "receive" => Int(l, "remaining") > 0 ? $"{N(Got(l))}/{N(Int(l, "ordered"))} · còn {N(Int(l, "remaining"))}" : "Đủ",
                            _ => Int(l, "remaining") > 0 ? "nhận " + N(Got(l)) : "Đủ"
                        })).ToList();
                    var gotLines = shownLines.Select(l => (Name: (string)Property(l, "Name")!, Ordered: (int)Property(l, "Ordered")!, Received: (int)Property(l, "Received")!, Bar: (bool)Property(l, "Bar")!, End: (string)Property(l, "End")!)).ToList();
                    var hidden = server.Skip(3).ToList();
                    var wantMore = server.Count == 0 ? "Chưa có dòng hàng" : hidden.Count == 0 ? "" : $"+ {N(hidden.Count)} dòng khác" + (key == "receive" && hidden.Sum(l => Int(l, "remaining")) is var rest and > 0 ? $" · còn {N(rest)} sản phẩm" : "");
                    var card2 = new { title = (string)Property(card, "Title")!, pill = (string)Property(card, "Pill")!, sub = (string)Property(card, "Sub")!, more = (string)Property(card, "More")! };
                    if (card2.title != Text(o, "code") || card2.pill != wantPill || card2.sub != wantSub || card2.more != wantMore || !gotLines.SequenceEqual(wantLines))
                        cardsWrong.Add(new { id, card2, wantPill, wantSub, wantMore, lines = gotLines.Select(x => x.ToString()), want = wantLines.Select(x => x.ToString()) });
                    for (var j = 0; j < wantLines.Count && key == "receive"; j++)
                    {
                        var shape = Invoke(board, "BarOf", i, j)!;
                        var filled = (int)shape.GetType().GetField("Item1")!.GetValue(shape)!;
                        var room = (int)shape.GetType().GetField("Item2")!.GetValue(shape)!;
                        var l = server[j];
                        var wantFill = Got(l) <= 0 || Int(l, "ordered") <= 0 ? 0 : Math.Min(room, Math.Max(least, (int)Math.Round(room * (double)Got(l) / Int(l, "ordered"))));
                        if (Math.Abs(filled - wantFill) > 1 || room < 40) barsWrong.Add(new { id, line = Text(l, "product"), filled, wantFill, room });
                    }
                    var unclosed = Queue(o) == "receive" && List(o, "lines").Length > 0 && Remaining(o) == 0;
                    if (unclosed)
                    {
                        unclosedSeen++;
                        var when = (string)Property(card, "Pill")!;
                        if (!when.StartsWith("Đủ hàng", StringComparison.Ordinal) || !notice.Visible || !notice.Text.Contains("Không cần nhận thêm", StringComparison.Ordinal) || receive.Visible)
                            unclosedWrong.Add(new { id, when, notice = notice.Text, receive = receive.Visible });
                    }
                    else if (pastUnclosed) unclosedWrong.Add(new { id, listedAfterUnclosed = true });
                    pastUnclosed |= unclosed;
                    if (!owns)
                    {
                        var plain = figures.AccessibleName + " " + (string)Property(history, "Plain")! + " " + notice.Text + " " + string.Join(" ", lines.Rows.Cast<DataGridViewRow>().SelectMany(x => x.Cells.Cast<DataGridViewCell>().Where(c => c.Visible).Select(c => c.Value?.ToString())))
                            + " " + board.AccessibleDescription + " " + card2.sub + " " + string.Join(" ", gotLines.Select(x => x.End));
                        if (plain.Contains('₫') || lines.Columns["Cost"]!.Visible) leaks.Add(new { id, figures = figures.AccessibleName });
                    }
                }
            }
            Check($"purchase-{role}-every-order-listed", seen.Order().SequenceEqual(read.Select(o => Text(o, "id")).Order()), new { seen = seen.Count, total = read.Count });
            Check($"purchase-{role}-buttons-match-server", wrong.Count == 0, new { wrong = wrong.Take(10) });
            Check($"purchase-{role}-lines-and-left-match-server", linesWrong.Count == 0, new { linesWrong = linesWrong.Take(5) });
            Check($"purchase-{role}-received-but-open-flagged", unclosedWrong.Count == 0, new { seen = unclosedSeen, wrong = unclosedWrong.Take(5) });
            Check($"purchase-{role}-cards-match-server", seen.Count > 0 && cardsWrong.Count == 0, new { wrong = cardsWrong.Take(4) });
            Check($"purchase-{role}-bars-match-server", barsWrong.Count == 0 && read.Any(o => Queue(o) == "receive" && Remaining(o) > 0), new { wrong = barsWrong.Take(6) });
            if (!owns) Check("purchase-warehouse-no-costs", leaks.Count == 0, new { leaks = leaks.Take(5) });
            Check($"purchase-{role}-reading-sends-nothing", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));

            // Khang's laptop at 1366×768 (125%) and the compact window: the groups whole, and on every card the code, state,
            // wait, counts and the words at each line's end whole, with room left for the product's name and its bar.
            var size = main.Size;
            var fitWrong = new List<object>();
            foreach (var small in new[] { new Size(1366, 768), new Size(1000, 720) })
            {
                main.Size = small;
                await Settle();
                foreach (var key in queues)
                {
                    Tab(key).PerformClick();
                    await Settle();
                    var count = Cards().Count;
                    var cut = Enumerable.Range(0, count).SelectMany(i => ((IEnumerable<string>)Invoke(board, "Clipped", i)!).Select(x => $"{i}:{x}")).Take(6).ToList();
                    var tabsCut = bar.Width < (int)Property(bar, "PreferredWidth")! || Desc(bar).OfType<RadioButton>().Any(r => r.Width < (int)Invoke(r, "Measure")!);
                    var box = Desc(page).OfType<TextBox>().Single(x => x.Name == "purchaseSearch");
                    var hintCut = TextRenderer.MeasureText(box.PlaceholderText, box.Font).Width > box.ClientSize.Width;
                    if (cut.Count > 0 || tabsCut || hintCut) fitWrong.Add(new { small, key, cut, tabsCut, hint = hintCut ? box.PlaceholderText : null, width = board.Width });
                }
            }
            Check($"purchase-{role}-cards-fit-small-screens", fitWrong.Count == 0, new { fitWrong = fitWrong.Take(6) });
            main.Size = size;
            await Settle();
        }

        await Walk("owner", ownerMain, orders);
        // Hoàn tiền and Thanh toán wrote their hint the same way; the owner opens both straight in the compact window.
        await FreshCompactHint("owner@botzone.local", "refunds", "refundSearch");
        await FreshCompactHint("owner@botzone.local", "payments", "paymentSearch");

        using (var api = new ApiClient(Url()))
        {
            var actor = await api.LoginAsync("warehouse@botzone.local", Password());
            Check("purchase-warehouse_staff-session", actor.Role == "warehouse_staff", new { actor.Role });
            var read = await All(api);
            Check("purchase-warehouse_staff-reads-same-orders", read.Select(o => Text(o, "id")).Order().SequenceEqual(orders.Select(o => Text(o, "id")).Order()), new { read = read.Count, total = orders.Count });
            var main = (Form)Create("MainForm", api, actor, false);
            main.Show();
            Fit(main, true);
            try
            {
                await Walk("warehouse_staff", main, read);
                await ReceiptFormChecks(main, read);
                await CreationFormChecks(main);
                await DuplicateLookupChecks(main, read);
                await StackedChecks(main, read);
                await FreshCompactHint("warehouse@botzone.local", "purchases", "purchaseSearch");
            }
            finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The warehouse window did not close."); }
            try { await api.LogoutAsync(); } catch (ApiException) { }
        }

        // Order staff and the content team have neither the page nor the read.
        foreach (var email in new[] { "nv01@botzone.local", "content@botzone.local" })
        {
            using var other = new ApiClient(Url());
            var actor = await other.LoginAsync(email, Password());
            var main = (Form)Create("MainForm", other, actor, false);
            try
            {
                var refused = false;
                try { await other.GetAsync<JsonElement>("api/admin/data/purchases?page=1&pageSize=1"); }
                catch (ApiException ex) when (ex.Code == "FORBIDDEN") { refused = true; }
                Check($"purchase-{actor.Role}-has-no-page-or-read", !Nav(main, "buttons").Any(x => x.Key == "purchases") && refused, new { refused });
            }
            finally { main.Dispose(); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }

        // Optional: an API from before D21 (BOTZONE_OLD_API_URL) must leave the page empty with the reason, never guess.
        if (Environment.GetEnvironmentVariable("BOTZONE_OLD_API_URL") is { Length: > 0 } old)
        {
            using var oldApi = new ApiClient(old);
            var actor = await oldApi.LoginAsync("warehouse@botzone.local", Password());
            var oldMain = (Form)Create("MainForm", oldApi, actor, false);
            oldMain.Show();
            try
            {
                await Call(oldMain, "NavigateAsync", "purchases", null);
                var page = (Control)Property(oldMain, "CurrentPage")!;
                await Until(() => (bool)Property(page, "HasLoaded")! || (bool)Property(page, "HasLoadError")!, "Purchases did not load on the old API.");
                await Settle();
                var empty = Desc(page).Single(c => c.Name == "purchaseEmpty");
                var listed = ((System.Collections.IEnumerable)Property(page, "Orders")!).Cast<object>().Count();
                var create = Desc(page).OfType<Button>().Single(b => b.Name == "createPurchase");
                Check("purchase-old-api-shows-update-needed", empty.Visible && (string)Property(empty, "TitleText")! == "Cần cập nhật API cho Nhập hàng" && listed == 0 && !create.Enabled, new { listed, empty = Property(empty, "TitleText"), create = create.Enabled });
            }
            finally { oldMain.Close(); await Until(() => oldMain.IsDisposed || !oldMain.Visible, "The old-API window did not close."); }
        }
    }

    private static async Task<Form> OpenDialog(Form main, Button button, string name)
    {
        main.BeginInvoke(() => button.PerformClick());
        await Until(() => Application.OpenForms.Cast<Form>().Any(f => f.Name == name && f.Visible), "The form " + name + " did not open.");
        await Settle();
        return Application.OpenForms.Cast<Form>().Single(f => f.Name == name);
    }
    private static async Task CloseDialog(Form form)
    {
        // Closing with entries asks first; these checks keep nothing, so they clear the mark before closing.
        form.GetType().GetField("dirty", Instance)!.SetValue(form, false);
        form.Close();
        await Until(() => form.IsDisposed || !form.Visible, "The form " + form.Name + " did not close.");
        await Settle();
    }

    // The receipt form on an order already part received: each refusal is said at the scan, an over-quantity blocks the
    // button, and nothing is sent until it is pressed.
    private async Task ReceiptFormChecks(Form main, List<JsonElement> read)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) ? v.ValueKind switch { JsonValueKind.String => v.GetString()!, JsonValueKind.Number => v.GetRawText(), _ => "" } : "";
        static JsonElement[] List(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        static int Left(JsonElement l) => int.TryParse(Text(l, "remaining"), out var n) ? n : 0;
        var target = read.FirstOrDefault(o => Text(o, "status") == "part_received" && List(o, "lines").Any(l => Text(l, "tracking") == "serialized" && Left(l) > 0)
            && List(o, "lines").Any(l => Text(l, "tracking") != "serialized" && Left(l) > 0) && List(o, "receipts").SelectMany(r => List(r, "lines")).Any(l => List(l, "serials").Length > 0));
        if (target.ValueKind != JsonValueKind.Object) { Check("purchase-receipt-fixture-present", false, new { reason = "no part received order with a device line and a quantity line left" }); return; }
        var page = (Control)Property(main, "CurrentPage")!;
        await Call(page, "FocusAsync", Text(target, "id"));
        await Settle();
        var start = requests.Entries.Length;
        var form = await OpenDialog(main, Desc(page).OfType<Button>().Single(b => b.Name == "receivePurchase"), "purchaseReceiveForm");
        try
        {
            int Take(string code) => (int)form.GetType().GetMethod("Take", Instance)!.Invoke(form, [code])!;
            string Scan() => (string)Property(form, "ScanMessage")!;
            var submit = Desc(form).OfType<Button>().Single(b => b.Name == "submitReceipt");
            var earlier = List(target, "receipts").SelectMany(r => List(r, "lines")).SelectMany(l => List(l, "serials")).First().GetString()!;
            Check("purchase-receipt-opens-empty", (int)Property(form, "Quantity")! == 0 && !submit.Enabled);
            var again = Take(earlier);
            Check("purchase-receipt-refuses-earlier-serial", again == 0 && Scan().Contains("lần nhận trước", StringComparison.Ordinal), new { scan = Scan() });
            var bad = Take("AB");
            Check("purchase-receipt-refuses-bad-format", bad == 0 && Scan().StartsWith("Chưa ghi mã", StringComparison.Ordinal), new { scan = Scan() });
            var fresh = "35" + Random.Shared.NextInt64(1_000_000_000_000, 9_999_999_999_999).ToString(CultureInfo.InvariantCulture);
            var once = Take(fresh);
            var twice = Take(fresh);
            Check("purchase-receipt-takes-new-serial-once", once == 1 && twice == 0 && Scan().Contains("đã quét", StringComparison.Ordinal) && submit.Enabled, new { once, twice, scan = Scan() });
            var piece = List(target, "lines").First(l => Text(l, "tracking") != "serialized" && Left(l) > 0);
            form.GetType().GetMethod("Type", Instance)!.Invoke(form, [Text(piece, "id"), (Left(piece) + 1).ToString(CultureInfo.InvariantCulture)]);
            await Settle();
            var message = (string)Property(form, "Message")!;
            Check("purchase-receipt-blocks-over-quantity", !submit.Enabled && message.Contains("vượt", StringComparison.Ordinal), new { message });
            form.GetType().GetMethod("Type", Instance)!.Invoke(form, [Text(piece, "id"), "1"]);
            await Settle();
            Check("purchase-receipt-counts-what-is-left", submit.Enabled && (int)Property(form, "Quantity")! == 2 && (int)Property(form, "LeftAfter")! == List(target, "lines").Sum(Left) - 2 && submit.Text.Contains("2 sản phẩm", StringComparison.Ordinal),
                new { quantity = Property(form, "Quantity"), left = Property(form, "LeftAfter"), button = submit.Text });
            // Two forms never stack: the page refuses another while this one is open.
            Check("purchase-receipt-is-the-only-form", Property(page, "ActiveForm") == form);
            Check("purchase-receipt-sends-nothing-until-pressed", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));
        }
        finally { await CloseDialog(form); }
    }

    // The creation form: a product found by name without accents, no cost means no button, and the total follows.
    private async Task CreationFormChecks(Form main)
    {
        var page = (Control)Property(main, "CurrentPage")!;
        var start = requests.Entries.Length;
        var form = await OpenDialog(main, Desc(page).OfType<Button>().Single(b => b.Name == "createPurchase"), "purchaseCreateForm");
        try
        {
            var submit = Desc(form).OfType<Button>().Single(b => b.Name == "submitPurchase");
            var found = ((System.Collections.IEnumerable)form.GetType().GetMethod("Find", Instance)!.Invoke(form, ["iphone"])!).Cast<object>().ToList();
            Check("purchase-create-finds-products", found.Count > 0 && !submit.Enabled, new { found = found.Count });
            if (found.Count == 0) return;
            var option = found[0];
            form.GetType().GetMethod("Add", Instance)!.Invoke(form, [option]);
            await Settle();
            Check("purchase-create-needs-cost", (int)Property(form, "LineCount")! == 1 && !submit.Enabled && ((string)Property(form, "Message")!).Contains("giá nhập", StringComparison.Ordinal), new { message = Property(form, "Message") });
            form.GetType().GetMethod("Type", Instance)!.Invoke(form, [(string)Property(option, "VariantId")!, "2", "1250000"]);
            await Settle();
            Check("purchase-create-totals", submit.Enabled && (long)Property(form, "Total")! == 2_500_000 && (int)Property(form, "Quantity")! == 2, new { total = Property(form, "Total"), button = submit.Text });
            // The warehouse types the cost but is not shown the cost of earlier lots.
            Check("purchase-create-warehouse-sees-no-last-cost", !Desc(form).Any(c => c.Name == "purchaseUseLast"));
            Check("purchase-create-sends-nothing-until-pressed", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));
        }
        finally { await CloseDialog(form); }
    }

    // The server refuses a duplicate serial without naming it; the page finds it again by reading, and names the order.
    private async Task DuplicateLookupChecks(Form main, List<JsonElement> read)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static JsonElement[] List(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        var holder = read.First(o => List(o, "receipts").SelectMany(r => List(r, "lines")).Any(l => List(l, "serials").Length > 0));
        var serial = List(holder, "receipts").SelectMany(r => List(r, "lines")).SelectMany(l => List(l, "serials")).First().GetString()!;
        var page = (Control)Property(main, "CurrentPage")!;
        var start = requests.Entries.Length;
        var task = (Task)page.GetType().GetMethod("Locate", Instance)!.Invoke(page, [new List<string> { serial, "NOTASERIAL0000" }])!;
        await task;
        var found = (IReadOnlyDictionary<string, string>)task.GetType().GetProperty("Result")!.GetValue(task)!;
        Check("purchase-duplicate-named-with-its-order", found.TryGetValue(serial, out var code) && code == Text(holder, "code") && !found.ContainsKey("NOTASERIAL0000"), new { serial, found });
        Check("purchase-duplicate-lookup-only-reads", requests.Entries.Skip(start).All(e => e.IsAllowed));
    }

    // A page first opened in the compact window (not shrunk from a wide one): the search hint still fits its box, before
    // and after a record opens over the list. Its own session, so closing the window signs out nothing else.
    private async Task FreshCompactHint(string email, string key, string boxName)
    {
        using var api = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
        var actor = await api.LoginAsync(email, Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
        var main = (Form)Create("MainForm", api, actor, false);
        Fit(main, false);
        main.Show();
        try
        {
            await Call(main, "NavigateAsync", key, null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")!, key + " did not load in the compact window.");
            await Settle();
            var box = Desc(page).OfType<TextBox>().Single(x => x.Name == boxName);
            bool Fits() => TextRenderer.MeasureText(box.PlaceholderText, box.Font).Width <= box.ClientSize.Width;
            var before = (Fits(), box.PlaceholderText);
            Invoke(page, "OpenDetail");
            await Settle();
            var after = (Fits(), box.PlaceholderText);
            Check($"{key}-compact-start-hint-fits", before.Item1 && after.Item1 && (bool)Property(page, "DetailOpen")!, new { before = before.PlaceholderText, after = after.PlaceholderText, width = box.ClientSize.Width });
        }
        finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The compact window did not close."); }
    }

    // A narrow window lists the orders alone; opening one shows its detail with the step, and Back returns to the list.
    private async Task StackedChecks(Form main, List<JsonElement> read)
    {
        var page = (Control)Property(main, "CurrentPage")!;
        var size = main.Size;
        main.Size = new Size(1000, 700);
        await Settle();
        try
        {
            var tab = Desc(page).OfType<RadioButton>().Single(b => b.Name == "segment_receive" && b.Parent?.Name == "purchaseQueues");
            tab.PerformClick();
            await Settle();
            var board = Field<Control>(page, "board");
            var preview = Field<Control>(page, "preview");
            var listCard = Field<Control>(page, "listCard");
            var stackedList = listCard.Visible && !preview.Visible;
            var cards = ((System.Collections.IEnumerable)Property(board, "Cards")!).Cast<object>().ToList();
            var second = cards.Count > 1 ? 1 : 0;
            var key = (string)Property(cards[second], "Key")!;
            Invoke(board, "ClickCard", second);
            await Settle();
            var receive = Desc(page).OfType<Button>().Single(b => b.Name == "receivePurchase");
            var box = Desc(page).OfType<TextBox>().Single(x => x.Name == "purchaseSearch");
            var hintFits = TextRenderer.MeasureText(box.PlaceholderText, box.Font).Width <= box.ClientSize.Width;
            Check("purchase-stacked-list-then-detail", stackedList && preview.Visible && !listCard.Visible && receive.Visible && hintFits && (string?)Property(Property(page, "Shown")!, "Id") == key, new { stackedList, preview = preview.Visible, receive = receive.Visible, hint = box.PlaceholderText, hintFits });
            // "← Phiếu nhập" returns to the cards with the same order chosen.
            var back = Desc(page).OfType<Button>().Single(b => b.Name == "purchasePreviewBack");
            var backText = back.Text;
            back.PerformClick();
            await Settle();
            Check("purchase-stacked-back-returns", listCard.Visible && !preview.Visible && (string?)Property(board, "SelectedKey") == key && backText == "← Phiếu nhập", new { list = listCard.Visible, preview = preview.Visible, selected = Property(board, "SelectedKey"), key, backText });
        }
        finally { main.Size = size; await Settle(); }
    }
}
