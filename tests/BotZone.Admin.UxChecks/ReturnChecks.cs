using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 13, read only. Each role opens Trả hàng and every case in every queue. The page may offer only the
    // step the server lets that role take (AfterSalesService), and every press it blocks must send nothing. Each case
    // shows the goods and photos the server read for it, its credit note and send-back, and the warehouse no amounts.
    // Real decisions belong to the clone runs in docs/ux-audit/acceptance/13-returns.md.
    private async Task ReturnChecks(ApiClient owner, Form ownerMain)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static JsonElement Result(JsonElement row)
        {
            if (!row.TryGetProperty("inspection_result", out var value)) return default;
            if (value.ValueKind == JsonValueKind.Object) return value;
            if (value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 } raw) return default;
            try { using var doc = JsonDocument.Parse(raw); return doc.RootElement.ValueKind == JsonValueKind.Object ? doc.RootElement.Clone() : default; }
            catch (JsonException) { return default; }
        }
        static string Queue(JsonElement c) => Text(c, "state") switch { "requested" => "intake", "approved" or "received" => "inspect", "inspected" => "decide", "credited" or "closed" => "credited", _ => "rejected" };
        static JsonElement[] List(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        // A send-back is written on the case (sendBack) or, for cases from before that, only in the audit trail;
        // resolve_return refuses a second one, so the step ends once either holds one.
        var sentBack = new HashSet<string>();
        for (var number = 1; ; number++)
        {
            var data = await owner.GetAsync<JsonElement>($"api/admin/data/audit?q=return_rejected_goods&page={number}&pageSize=100");
            foreach (var e in data.GetProperty("rows").EnumerateArray()) if (Text(e, "action") == "return_rejected_goods") sentBack.Add(Text(e, "entity_id"));
            if (number * 100 >= data.GetProperty("totalCount").GetInt32()) break;
        }
        string Tracking(JsonElement c) => Result(c) is { ValueKind: JsonValueKind.Object } r && r.TryGetProperty("sendBack", out var b) && b.ValueKind == JsonValueKind.Object ? Text(b, "trackingNo") : "";
        // The next step each role may take, read from the server's rules, not from the page.
        string Step(string role, JsonElement c)
        {
            var result = Result(c);
            var condition = Text(result, "condition");
            bool? eligible = result.ValueKind == JsonValueKind.Object && result.TryGetProperty("eligible", out var e) && e.ValueKind is JsonValueKind.True or JsonValueKind.False ? e.GetBoolean() : null;
            // Goods are at the shop only once the warehouse looked at them; a case refused at intake has nothing to send back.
            var held = Text(c, "state") == "rejected" && (Text(c, "inspected_at").Length > 0 || condition.Length > 0)
                && Tracking(c).Length == 0 && !sentBack.Contains(Text(c, "id"));
            return (role, Text(c, "state")) switch
            {
                ("order_staff", "requested") => "intake",
                ("warehouse_staff", "approved" or "received") => "inspect",
                ("owner", "inspected") => condition.Length == 0 && eligible is null ? "broken" : eligible == true ? "credit" : "refuse",
                ("order_staff", "rejected") when held => "sendback",
                _ => ""
            };
        }

        var cases = new List<JsonElement>();
        for (var number = 1; ; number++)
        {
            var data = await owner.GetAsync<JsonElement>($"api/admin/data/returns?page={number}&pageSize=100");
            cases.AddRange(data.GetProperty("rows").EnumerateArray().Select(x => x.Clone()));
            if (number * 100 >= data.GetProperty("totalCount").GetInt32()) break;
        }
        var byId = cases.ToDictionary(c => Text(c, "id"));
        // The refund behind each credited case, as the owner reads it on Hoàn tiền.
        static long Money(JsonElement row, string key) => !row.TryGetProperty(key, out var v) ? 0 : v.ValueKind == JsonValueKind.Number ? (long)v.GetDecimal()
            : v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? (long)n : 0;
        var refunds = new Dictionary<string, JsonElement>();
        for (var number = 1; ; number++)
        {
            var data = await owner.GetAsync<JsonElement>($"api/admin/data/refund_cases?page={number}&pageSize=100");
            foreach (var r in data.GetProperty("rows").EnumerateArray()) if (Text(r, "return_request_id") is { Length: > 0 } rid) refunds.TryAdd(rid, r.Clone());
            if (number * 100 >= data.GetProperty("totalCount").GetInt32()) break;
        }
        // What the board must say about each case, worked out from the server's facts rather than from the page.
        static DateTimeOffset At(JsonElement c, string key) => DateTimeOffset.TryParse(Text(c, key), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var v) ? v : DateTimeOffset.MinValue;
        static DateTimeOffset Since(JsonElement c) => Text(c, "state") is "inspected" or "credited" or "rejected" && Text(c, "inspected_at").Length > 0 ? At(c, "inspected_at") : At(c, "created_at");
        bool Held(JsonElement c) => Text(c, "state") == "rejected" && (Text(c, "inspected_at").Length > 0 || Text(Result(c), "condition").Length > 0);
        bool Returned(JsonElement c) => Tracking(c).Length > 0 || sentBack.Contains(Text(c, "id"));
        bool NoRefund(JsonElement c) => Text(c, "state") == "closed" && List(c, "history").Any(h => Text(h, "step") == "norefund");
        bool Paid(JsonElement c) => Text(c, "state") == "closed" || refunds.TryGetValue(Text(c, "id"), out var r) && Money(r, "refunded_vnd") > 0 && Money(r, "remaining_vnd") == 0;
        bool Unpaid(JsonElement c) => refunds.TryGetValue(Text(c, "id"), out var r) && Money(r, "refunded_vnd") == 0 && Money(r, "remaining_vnd") == 0 && Text(r, "return_state") == "credited";
        bool Pending(string role, JsonElement c) => Queue(c) == "credited" ? role != "warehouse_staff" && !Paid(c) && !NoRefund(c) : Held(c) && !Returned(c);
        string Badge(string role, JsonElement c)
        {
            var result = Result(c);
            bool? eligible = result.ValueKind == JsonValueKind.Object && result.TryGetProperty("eligible", out var e) && e.ValueKind is JsonValueKind.True or JsonValueKind.False ? e.GetBoolean() : null;
            var photos = List(c, "evidence").Count(x => !(x.TryGetProperty("byCustomer", out var b) && b.ValueKind == JsonValueKind.False));
            return Text(c, "state") switch
            {
                "requested" => photos > 0 ? $"{photos} ảnh khách gửi" : "Khách chưa gửi ảnh",
                "approved" => "Khách đang gửi hàng",
                "received" => "Hàng đã về kho",
                "inspected" => eligible == true ? "Đủ điều kiện" : eligible == false || Text(result, "condition").Length > 0 ? "Không đủ điều kiện" : "Thiếu kết quả kiểm",
                "credited" or "closed" => NoRefund(c) ? "Không cần hoàn tiền" : role == "warehouse_staff" ? Text(c, "state") == "closed" ? "Đã hoàn tiền" : "Đã lập chứng từ"
                    : Paid(c) ? "Đã hoàn tiền" : Unpaid(c) ? "Không có tiền để hoàn" : "Chưa hoàn tiền",
                _ => Held(c) ? Returned(c) ? "Đã gửi trả lại" : "Hàng chờ gửi trả lại" : "Từ chối khi tiếp nhận"
            };
        }
        // The credit note of each credited case, read from its invoice as the staff would open it.
        var creditNo = new Dictionary<string, string>();
        foreach (var c in cases.Where(x => Text(x, "state") is "credited" or "closed"))
        {
            var order = await owner.GetAsync<JsonElement>("api/orders/" + Text(c, "order_id"));
            if (!order.TryGetProperty("invoice", out var invoice) || Text(invoice, "id").Length == 0) continue;
            var detail = await owner.GetAsync<JsonElement>("api/invoices/" + Text(invoice, "id"));
            if (detail.GetProperty("creditNotes").EnumerateArray().FirstOrDefault(n => Text(n, "return_request_id") == Text(c, "id")) is { ValueKind: JsonValueKind.Object } note) creditNo[Text(c, "id")] = Text(note, "credit_note_no");
        }
        Check("returns-fixtures-present", new[] { "intake", "inspect", "decide", "credited", "rejected" }.Count(k => cases.Any(c => Queue(c) == k)) >= 4 && creditNo.Count > 0,
            new { queues = cases.GroupBy(Queue).ToDictionary(g => g.Key, g => g.Count()), creditNotes = creditNo.Count });
        Check("returns-fixtures-detail", cases.Any(c => List(c, "evidence").Length > 0) && cases.Any(c => Tracking(c).Length > 0) && cases.Any(c => List(c, "items").Length > 0),
            new { withPhotos = cases.Count(c => List(c, "evidence").Length > 0), sentBackOnRecord = cases.Count(c => Tracking(c).Length > 0), sentBackInAudit = sentBack.Count });

        async Task Walk(string role, Form main)
        {
            await Call(main, "NavigateAsync", "returns", null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "Returns did not load for " + role + ".");
            var act = Desc(page).OfType<Button>().Single(b => b.Name == "returnAct");
            var receive = Desc(page).OfType<Button>().Single(b => b.Name == "returnReceive");
            var notice = (Control)Property(Property(Field<object>(page, "preview"), "Footer")!, "Notice")!;
            var history = Desc(page).Single(c => c.Name == "returnHistory");
            var goods = Desc(page).OfType<DataGridView>().Single(c => c.Name == "returnItems");
            var photos = Desc(page).Single(c => c.Name == "returnPhotos");
            string Plain() => (string)Property(history, "Plain")!;
            var restock = Desc(page).OfType<RadioButton>().Single(r => r.Name == "segment_restock" && r.Parent?.Name == "returnRestock");
            // The board: three step columns and a last one that shows either branch of the outcome.
            Control Lane(string key) => Desc(page).Single(c => c.Name == "returnLane_" + (key is "credited" or "rejected" ? "outcome" : key));
            List<(string Key, string Pill)> Cards(Control lane) => ((System.Collections.IEnumerable)Property(lane, "Cards")!).Cast<object>().Select(x => ((string)Property(x, "Key")!, (string)Property(x, "Pill")!)).ToList();
            Check($"returns-{role}-own-workspace", page.GetType().Name == "ReturnsView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
            var mine = role switch { "order_staff" => "intake", "warehouse_staff" => "inspect", _ => "decide" };
            // With nothing in their own queue, order staff open the goods still waiting to go back to the customer.
            var first = cases.Any(c => Queue(c) == mine) ? mine
                : role == "order_staff" && cases.Any(c => Step(role, c) == "sendback") ? "rejected"
                : new[] { "intake", "inspect", "decide", "credited", "rejected" }.FirstOrDefault(k => cases.Any(c => Queue(c) == k)) ?? mine;
            Check($"returns-{role}-opens-on-work", (string?)Property(page, "ActiveQueue") == first, new { active = Property(page, "ActiveQueue"), expected = first });

            var start = requests.Entries.Length;
            var wrong = new List<object>();
            var seen = new List<string>();
            var pressed = new List<string>();
            var restockWrong = new List<object>();
            var notesMissing = new List<object>();
            var goodsWrong = new List<object>();
            var trackingMissing = new List<object>();
            var amounts = new List<object>();
            var orderWrong = new List<object>();
            var badgeWrong = new List<object>();
            var headWrong = new List<object>();
            foreach (var key in new[] { "intake", "inspect", "decide", "credited", "rejected" })
            {
                var head = Desc(page).OfType<Button>().Single(b => b.Name == "returnQueue_" + key);
                // Each column head counts the cases the server has at that step and marks only the reader's own work.
                var inQueue = cases.Where(c => Queue(c) == key).ToList();
                var ownWork = key is "credited" or "rejected" ? key == "rejected" && role == "order_staff" && inQueue.Any(c => Pending(role, c)) : key == mine;
                var unpaid = inQueue.Count(c => !Paid(c));
                var detail = key != "credited" ? (string?)null : inQueue.Count == 0 ? "chưa có hồ sơ" : role == "warehouse_staff" ? "kho không cần làm thêm" : unpaid > 0 ? $"{unpaid} chưa hoàn tiền" : inQueue.Any(NoRefund) ? "đều đã xong" : "đều đã hoàn tiền";
                if ((string)Property(head, "Value")! != inQueue.Count.ToString(CultureInfo.InvariantCulture) || (bool)Property(head, "Mine")! != ownWork || detail is not null && (string)Property(head, "Detail")! != detail)
                    headWrong.Add(new { key, value = Property(head, "Value"), want = inQueue.Count, mine = Property(head, "Mine"), wantMine = ownWork, detail = Property(head, "Detail"), wantDetail = detail });
                head.PerformClick();
                await Settle();
                var lane = Lane(key);
                var cards = Cards(lane);
                // The steps run oldest first; the outcome puts what someone still owes first, then the latest request.
                var shownCases = cards.Select(x => byId.GetValueOrDefault(x.Key)).ToList();
                var ordered = shownCases.All(c => c.ValueKind == JsonValueKind.Object) && (key is "credited" or "rejected"
                    ? shownCases.Zip(shownCases.Skip(1)).All(p => Pending(role, p.First) && !Pending(role, p.Second) || Pending(role, p.First) == Pending(role, p.Second) && At(p.First, "created_at") >= At(p.Second, "created_at"))
                    : shownCases.Zip(shownCases.Skip(1)).All(p => Since(p.First) <= Since(p.Second)));
                if (!ordered || !cards.Select(x => x.Key).Order().SequenceEqual(inQueue.Select(c => Text(c, "id")).Order()))
                    orderWrong.Add(new { key, shown = cards.Select(x => x.Key), want = inQueue.Select(c => Text(c, "id")), ordered });
                foreach (var (cardKey, pill) in cards)
                {
                    if (byId.TryGetValue(cardKey, out var known) && Badge(role, known) != pill) badgeWrong.Add(new { id = cardKey, key, pill, want = Badge(role, known) });
                    lane.GetType().GetMethod("Select", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, [typeof(string), typeof(bool)])!.Invoke(lane, [cardKey, true]);
                    await Settle();
                    var id = (string)Property(Property(page, "Shown")!, "Id")!;
                    seen.Add(id);
                    if (id != cardKey) wrong.Add(new { id, card = cardKey, notShown = true });
                    if (!byId.TryGetValue(id, out var c)) { wrong.Add(new { id, queue = key, unexpected = true }); continue; }
                    var step = Step(role, c);
                    var fine = Queue(c) == key && act.Visible == (step.Length > 0) && (step != "broken" || !act.Enabled)
                        && receive.Visible == (step == "inspect" && Text(c, "state") == "approved");
                    if (!fine) wrong.Add(new { id, queue = key, state = Text(c, "state"), want = step, act = act.Visible, enabled = act.Enabled, receive = receive.Visible });
                    if (step == "credit")
                    {
                        var allowed = Text(Result(c), "condition") == "new" && Text(c, "reason") != "wrong_item";
                        if (restock.Enabled != allowed) restockWrong.Add(new { id, allowed, enabled = restock.Enabled });
                    }
                    if (step.Length > 0 && step != "broken")
                    {
                        // Nothing chosen and no note: the page must stop the press itself and say why.
                        act.PerformClick();
                        await Settle();
                        pressed.Add(step);
                        if (notice.Text.Length == 0) wrong.Add(new { id, want = step, silentRefusal = true });
                    }
                    // Every role reads the credit note number in the history; only the warehouse reads no amount.
                    if (creditNo.TryGetValue(id, out var no))
                    {
                        try { await Until(() => Plain().Contains(no, StringComparison.Ordinal), "credit note not shown"); }
                        catch (InvalidOperationException) { notesMissing.Add(new { id, expected = no, history = Plain() }); }
                    }
                    if (Tracking(c) is { Length: > 0 } tracking && !Plain().Contains(tracking, StringComparison.Ordinal)) trackingMissing.Add(new { id, tracking, history = Plain() });
                    if (role == "warehouse_staff" && Plain().Contains('₫')) amounts.Add(new { id, history = Plain() });
                    // The goods are the lines the customer returns, as the server read them for this case, and each photo they sent.
                    var want = List(c, "items").Select(x => (Text(x, "orderItemId"), Text(x, "name"))).Order().ToList();
                    var shownGoods = goods.Rows.Cast<DataGridViewRow>().Select(x => ((string)Property(x.Tag!, "Key")!, (string)Property(x.Cells[0].Value!, "Main")!)).Order().ToList();
                    var thumbs = photos.Controls.Count;
                    if (!shownGoods.SequenceEqual(want) || thumbs != List(c, "evidence").Length) goodsWrong.Add(new { id, want, shownGoods, photos = thumbs, evidence = List(c, "evidence").Length });
                }
            }
            Check($"returns-{role}-board-columns-match-server", orderWrong.Count == 0, new { orderWrong });
            Check($"returns-{role}-heads-match-server", headWrong.Count == 0, new { headWrong });
            Check($"returns-{role}-card-badges-match-server", badgeWrong.Count == 0 && seen.Count > 0, new { badgeWrong });
            // The board stays readable on a small laptop and in the compact window: columns side by side or two by two,
            // none outside the board or over another, and every outcome tab wide enough for its name and count.
            var layoutWrong = new List<object>();
            var restore = main.Size;
            foreach (var size in new[] { new Size(1366, 768), new Size(1000, 720) })
            {
                main.Size = size;
                await Settle();
                var board = Desc(page).Single(c => c.Name == "returnBoard");
                var places = ((IEnumerable<Rectangle>)Property(board, "Places")!).ToList();
                var inside = places.All(r => board.ClientRectangle.Contains(r)) && places.SelectMany((a, i) => places.Skip(i + 1).Select(b => (a, b))).All(p => !p.a.IntersectsWith(p.b));
                var tabs = Desc(page).OfType<Button>().Where(b => b.Name is "returnQueue_credited" or "returnQueue_rejected").Select(b => new { b.Name, b.Width, need = (int)Invoke(b, "Measure")! }).ToList();
                var lanes = Desc(page).Where(c => c.Name.StartsWith("returnLane_", StringComparison.Ordinal)).Select(c => new { c.Name, c.Width, c.Height }).ToList();
                if (!inside || places.Count != 4 || tabs.Any(t => t.Width < t.need) || lanes.Any(l => l.Width < board.LogicalToDeviceUnits(140) || l.Height < board.LogicalToDeviceUnits(66)))
                    layoutWrong.Add(new { size, places, perRow = Property(board, "PerRow"), tabs, lanes });
            }
            main.Size = restore;
            await Settle();
            Check($"returns-{role}-board-fits-small-screens", layoutWrong.Count == 0, new { layoutWrong });
            Check($"returns-{role}-every-case-listed", seen.Order().SequenceEqual(cases.Select(c => Text(c, "id")).Order()), new { seen = seen.Count, total = cases.Count });
            Check($"returns-{role}-action-matches-server", wrong.Count == 0, new { wrong });
            Check($"returns-{role}-blocked-press-sends-nothing", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)), new { pressed });
            if (role == "owner") Check("returns-owner-restock-only-when-allowed", restockWrong.Count == 0 && cases.Any(c => Step("owner", c) == "credit") , new { restockWrong });
            Check($"returns-{role}-credited-shows-credit-note", notesMissing.Count == 0 && creditNo.Count > 0, new { notesMissing });
            Check($"returns-{role}-goods-and-photos-match-case", goodsWrong.Count == 0, new { goodsWrong });
            Check($"returns-{role}-sent-back-shows-tracking", trackingMissing.Count == 0 && cases.Any(c => Tracking(c).Length > 0), new { trackingMissing });
            if (role == "warehouse_staff") Check("returns-warehouse_staff-history-has-no-amounts", amounts.Count == 0, new { amounts });
            Check($"returns-{role}-step-fixture-present", role switch
            {
                "order_staff" => pressed.Contains("intake") || pressed.Contains("sendback"),
                "warehouse_staff" => pressed.Contains("inspect"),
                _ => pressed.Contains("credit") || pressed.Contains("refuse")
            }, new { pressed });
        }

        await Walk("owner", ownerMain);
        foreach (var (role, email) in new[] { ("order_staff", "nv01@botzone.local"), ("warehouse_staff", "warehouse@botzone.local") })
        {
            var api = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
            var actor = await api.LoginAsync(email, Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
            Check($"returns-{role}-session", actor.Role == role, new { actor.Role });
            var main = (Form)Create("MainForm", api, actor, false);
            main.Show();
            Fit(main, true);
            // Closing the window ends its session itself (MainForm logs out before it closes).
            try { await Walk(role, main); }
            finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The " + role + " window did not close."); }
        }
    }
}
