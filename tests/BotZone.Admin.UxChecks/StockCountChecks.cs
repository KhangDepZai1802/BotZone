using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 10, read only. Needs on the test API: pending requests, one of them on a lot whose
    // held goods block the approval, and decided requests. No decision is sent; guards are checked
    // by pressing the buttons without the inputs they need.
    private async Task StockCountChecks(ApiClient owner, Form ownerMain)
    {
        var password = Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")
            ?? throw new InvalidOperationException("Set the password for the test profiles.");

        static List<JsonElement> Rows(JsonElement data) => data.GetProperty("rows").EnumerateArray().ToList();
        async Task<List<JsonElement>> All(ApiClient client, string module)
        {
            var rows = new List<JsonElement>();
            for (var page = 1; ; page++)
            {
                var data = await client.GetAsync<JsonElement>($"api/admin/data/{module}?page={page}&pageSize=100");
                rows.AddRange(Rows(data));
                if (page * 100 >= data.GetProperty("totalCount").GetInt32()) return rows;
            }
        }
        async Task<Control> Open(Form main)
        {
            await Call(main, "NavigateAsync", "stock_adjustments", null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "Counts did not load.");
            return page;
        }
        // The requests are cards (D48); each carries its request as Source.
        static List<object> Cards(Control board) => ((System.Collections.IEnumerable)Property(board, "Cards")!).Cast<object>().ToList();
        static object Source(object card) => Property(card, "Source")!;
        static string Key(object card) => (string)Property(card, "Key")!;
        static string Text(object card, string name) => (string)Property(card, name)!;
        static async Task Pick(Control board, object card) { Invoke(board, "SelectKey", Key(card), true); await Settle(); }
        static RadioButton Tab(Control page, string key) => Desc(Desc(page).Single(c => c.Name == "countQueues")).OfType<RadioButton>().Single(r => r.Name == "segment_" + key);
        static string N(long value) => value.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
        static string Signed(int value) => value > 0 ? "+" + N(value) : "−" + N(Math.Abs(value));
        // The warehouse's own words: the reason without the lines the count form adds for serials.
        static string Note(string reason) => string.Join(" ", reason.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith("Số máy không thấy:", StringComparison.Ordinal) && !x.StartsWith("Số máy tìm lại:", StringComparison.Ordinal)));

        var adjustments = await All(owner, "stock_adjustments");
        var lots = (await All(owner, "inventory")).ToDictionary(x => x.GetProperty("id").GetString()!);
        var pending = adjustments.Where(x => x.GetProperty("status").GetString() == "requested").ToList();

        // Owner: own workspace, waiting requests first, oldest first, product names, no checkbox decision.
        var page = await Open(ownerMain);
        var grid = Field<Control>(page, "board");
        Check("counts-own-workspace", page.GetType().Name == "StockCountsView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
        Check("counts-waiting-first-and-complete", (string?)Property(page, "ActiveQueue") == "requested" && Cards(grid).Count == pending.Count, new { shown = Cards(grid).Count, pending = pending.Count });
        var created = Cards(grid).Select(r => (DateTimeOffset?)Property(Source(r), "Created")).ToList();
        Check("counts-oldest-waiting-on-top", created.Zip(created.Skip(1)).All(p => p.First <= p.Second));
        Check("counts-rows-name-the-product", Cards(grid).All(r => Text(r, "Title") != (string)Property(Source(r), "Sku")!), new { first = Cards(grid).Select(r => Text(r, "Title")).FirstOrDefault() });
        Check("counts-no-checkbox-decision", !Desc(page).OfType<CheckBox>().Any());

        // The groups are tabs: each counts its requests as the server has them; the dot marks the owner's waiting work.
        var tabsWrong = new[] { "requested", "approved", "rejected" }.Select(k => (k, shown: (string)Property(Tab(page, k), "CountText")!, want: adjustments.Count(x => x.GetProperty("status").GetString() == k), marked: (bool)Property(Tab(page, k), "Marked")!))
            .Where(x => x.shown != x.want.ToString(System.Globalization.CultureInfo.InvariantCulture) || x.marked != (x.k == "requested" && x.want > 0)).Select(x => x.ToString()).ToList();
        Check("counts-queue-counts-match-server", tabsWrong.Count == 0, new { tabsWrong });

        // Each waiting card sets the lot's book against the count on its own scale (the larger of the two): the book
        // in blue, the count in wine, "N · lệch ±d" at the end, the warehouse's reason on the last line, and a tag
        // when goods held for orders block the approval.
        var least = (int)Math.Round(3 * grid.DeviceDpi / 96.0);
        var cardsWrong = new List<object>();
        var barsWrong = new List<object>();
        var cardsNow = Cards(grid);
        for (var i = 0; i < cardsNow.Count; i++)
        {
            var c = cardsNow[i];
            var api = adjustments.First(x => x.GetProperty("id").GetString() == Key(c));
            var lot = lots.GetValueOrDefault(api.GetProperty("lot_id").GetString()!);
            var delta = api.GetProperty("quantity_delta").GetInt32();
            var lines = ((System.Collections.IEnumerable)Property(c, "Lines")!).Cast<object>().Select(l => (Name: (string)Property(l, "Name")!, Ordered: (int)Property(l, "Ordered")!, Received: (int)Property(l, "Received")!, End: (string)Property(l, "End")!, Bar: (bool)Property(l, "Bar")!)).ToList();
            var reason = api.TryGetProperty("reason", out var rv) && rv.ValueKind == JsonValueKind.String ? Note(rv.GetString()!) : "";
            var wantMore = "Lý do: " + (reason.Length > 0 ? reason : "không ghi lý do");
            if (lot.ValueKind != JsonValueKind.Object) { if (lines.Count != 1 || lines[0].End != Signed(delta) || Text(c, "More") != wantMore) cardsWrong.Add(new { id = Key(c), lines = lines.Select(x => x.ToString()) }); continue; }
            var book = lot.GetProperty("qty_on_hand").GetInt32();
            var count = Math.Max(0, book + delta);
            var scale = Math.Max(1, Math.Max(book, count));
            var blocked = book + delta < lot.GetProperty("qty_reserved").GetInt32();
            var want = new[] { (Name: "Sổ", Ordered: scale, Received: book, End: N(book), Bar: true), (Name: "Đếm", Ordered: scale, Received: count, End: $"{N(count)} · lệch {Signed(delta)}", Bar: true) };
            if (!lines.SequenceEqual(want) || Text(c, "More") != wantMore || Text(c, "Pill") != (blocked ? "Vướng hàng giữ cho đơn" : ""))
                cardsWrong.Add(new { id = Key(c), lines = lines.Select(x => x.ToString()), want = want.Select(x => x.ToString()), more = Text(c, "More"), wantMore, pill = Text(c, "Pill"), blocked });
            for (var j = 0; j < 2; j++)
            {
                var shape = Invoke(grid, "BarOf", i, j)!;
                var filled = (int)shape.GetType().GetField("Item1")!.GetValue(shape)!;
                var room = (int)shape.GetType().GetField("Item2")!.GetValue(shape)!;
                var value = j == 0 ? book : count;
                var wantFill = value <= 0 ? 0 : Math.Min(room, Math.Max(least, (int)Math.Round(room * (double)value / scale)));
                if (Math.Abs(filled - wantFill) > 1 || room < 60) barsWrong.Add(new { id = Key(c), line = j == 0 ? "Sổ" : "Đếm", filled, wantFill, room });
            }
        }
        Check("counts-cards-match-server", cardsNow.Count > 0 && cardsWrong.Count == 0, new { wrong = cardsWrong.Take(4) });
        Check("counts-bars-match-server", barsWrong.Count == 0, new { wrong = barsWrong.Take(6) });

        // Guards: a blocked approval and a missing note send nothing.
        var start = requests.Entries.Length;
        var approve = Desc(page).OfType<Button>().Single(b => b.Name == "approveCount");
        var reject = Desc(page).OfType<Button>().Single(b => b.Name == "rejectCount");
        var note = Desc(page).OfType<TextBox>().Single(b => b.Name == "decisionNote");
        var notice = Property(Field<object>(page, "preview"), "Footer")!;
        string Notice() => ((Control)Property(notice, "Notice")!).Text;
        bool blockedSeen = false, emptySeen = false;
        foreach (var row in Cards(grid))
        {
            await Pick(grid, row);
            var source = Source(row);
            var lot = lots.GetValueOrDefault((string)Property(source, "LotId")!);
            var delta = (int)Property(source, "Delta")!;
            var blocked = lot.ValueKind == JsonValueKind.Object && lot.GetProperty("qty_on_hand").GetInt32() + delta < lot.GetProperty("qty_reserved").GetInt32();
            Check("counts-decision-follows-row-" + (string)Property(source, "Id")!, (string?)Property(page, "SelectedId") == (string)Property(source, "Id")! && approve.Visible && reject.Visible && approve.Text.EndsWith(Signed(delta), StringComparison.Ordinal));
            if (blocked)
            {
                blockedSeen = true;
                Check("counts-held-goods-block-approval", !approve.Enabled && Notice().StartsWith("Chưa duyệt được", StringComparison.Ordinal), new { notice = Notice() });
            }
            else if (!emptySeen && approve.Enabled)
            {
                emptySeen = true;
                note.Clear();
                approve.PerformClick();
                await Settle();
                Check("counts-note-required", Notice().StartsWith("Nhập ghi chú quyết định", StringComparison.Ordinal) && note.Focused || Notice().StartsWith("Nhập ghi chú quyết định", StringComparison.Ordinal), new { notice = Notice() });
            }
        }
        Check("counts-guard-fixtures-present", blockedSeen && emptySeen, new { blockedSeen, emptySeen });
        Check("counts-guards-send-nothing", requests.Entries.Skip(start).All(e => e.IsAllowed));

        // Decided requests: latest decision first (older ones, decided before the time was kept, by sending time), read only.
        Tab(page, "approved").PerformClick();
        await Settle();
        var decided = Cards(grid).Select(r => (string)Property(Source(r), "Status")!).ToList();
        var times = Cards(grid).Select(r => (DateTimeOffset?)Property(Source(r), "Decided") ?? (DateTimeOffset?)Property(Source(r), "Created")).ToList();
        Check("counts-approved-queue", (string?)Property(page, "ActiveQueue") == "approved" && decided.Count == adjustments.Count(x => x.GetProperty("status").GetString() == "approved") && decided.All(x => x == "approved") && times.Zip(times.Skip(1)).All(p => p.First >= p.Second));
        Check("counts-decided-is-read-only", !approve.Visible && !reject.Visible);

        // The owner's note and the moment of the decision, as the API returns them, on each decided row and in the panel.
        var byId = adjustments.ToDictionary(x => x.GetProperty("id").GetString()!);
        static string Value(JsonElement row, string key) => row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
        // A decided card ends with the owner's note and gives the moment of the decision in its corner.
        bool RowsCarryDecision(Control rows) => Cards(rows).All(r =>
        {
            var api = byId[(string)Property(Source(r), "Id")!];
            var want = Value(api, "decision_note");
            return Text(r, "More") == "Ghi chú: " + (want.Length > 0 ? want : "—") && (Value(api, "decided_at").Length > 0) == (Text(r, "Corner") != "—");
        });
        var card = Field<Control>(page, "pDecision");
        var cards = new List<object>();
        async Task<bool> CardsFollow(Control rows, Control decision)
        {
            var ok = true;
            foreach (var row in Cards(rows))
            {
                await Pick(rows, row);
                var want = Value(byId[(string)Property(Source(row), "Id")!], "decision_note");
                var shown = (string)Property(decision, "Note")!;
                var fine = decision.Visible && (want.Length > 0 ? shown == want && !(bool)Property(decision, "Missing")! : (bool)Property(decision, "Missing")!);
                if (!fine) { ok = false; cards.Add(new { id = (string)Property(Source(row), "Id")!, want, shown, visible = decision.Visible }); }
            }
            return ok;
        }
        Check("counts-approved-rows-show-decision", Cards(grid).Count > 0 && RowsCarryDecision(grid));
        Check("counts-approved-panel-shows-decision", await CardsFollow(grid, card), new { cards });
        Tab(page, "rejected").PerformClick();
        await Settle();
        var refused = Cards(grid).Select(r => (string)Property(Source(r), "Status")!).ToList();
        Check("counts-rejected-rows-show-decision", refused.Count == adjustments.Count(x => x.GetProperty("status").GetString() == "rejected") && refused.All(x => x == "rejected") && RowsCarryDecision(grid));
        Check("counts-rejected-panel-shows-decision", await CardsFollow(grid, card), new { cards });
        // Khang's laptop and the compact window: every card of every group whole (names may shorten, figures never), the
        // groups and the search hint whole; in the compact window a card opens over the list and "← Phiếu kiểm kê" returns.
        var size = ownerMain.Size;
        var fitWrong = new List<object>();
        foreach (var small in new[] { new Size(1366, 768), new Size(1000, 720) })
        {
            ownerMain.Size = small;
            await Settle();
            var bar = Desc(page).Single(c => c.Name == "countQueues");
            var box = Desc(page).OfType<TextBox>().Single(x => x.Name == "countSearch");
            foreach (var key in new[] { "requested", "approved", "rejected" })
            {
                Tab(page, key).PerformClick();
                await Settle();
                var cut = Enumerable.Range(0, Cards(grid).Count).SelectMany(i => ((IEnumerable<string>)Invoke(grid, "Clipped", i)!).Select(x => $"{i}:{x}")).Take(6).ToList();
                var tabsCut = bar.Width < (int)Property(bar, "PreferredWidth")! || Desc(bar).OfType<RadioButton>().Any(r => r.Width < (int)Invoke(r, "Measure")!);
                var hintCut = TextRenderer.MeasureText(box.PlaceholderText, box.Font).Width > box.ClientSize.Width;
                if (cut.Count > 0 || tabsCut || hintCut) fitWrong.Add(new { small, key, cut, tabsCut, hint = box.PlaceholderText });
            }
        }
        Check("counts-cards-fit-small-screens", fitWrong.Count == 0, new { fitWrong = fitWrong.Take(6) });
        Tab(page, "requested").PerformClick();
        await Settle();
        var listCard = Field<Control>(page, "listCard");
        var preview = Field<Control>(page, "preview");
        var compactCards = Cards(grid);
        if (compactCards.Count > 0)
        {
            var target = compactCards[^1];
            Invoke(grid, "ClickCard", compactCards.Count - 1);
            await Settle();
            var opened = preview.Visible && !listCard.Visible && (string?)Property(page, "SelectedId") == Key(target);
            var back = Desc(page).OfType<Button>().Single(b => b.Name == "countPreviewBack");
            var backText = back.Text;
            back.PerformClick();
            await Settle();
            Check("counts-compact-opens-and-returns", opened && listCard.Visible && !preview.Visible && (string?)Property(page, "SelectedId") == Key(target) && backText == "← Phiếu kiểm kê", new { opened, backText, selected = Property(page, "SelectedId") });
        }
        ownerMain.Size = size;
        await Settle();

        Check("counts-decision-fixtures-present", adjustments.Any(x => x.GetProperty("status").GetString() == "rejected" && Value(x, "decision_note").Length > 0) && adjustments.Any(x => x.GetProperty("status").GetString() == "approved" && Value(x, "decision_note").Length > 0));

        // Opening a waiting request from the overview lands on that request here.
        if (pending.Count > 0)
        {
            await Call(ownerMain, "NavigateAsync", "overview", null);
            var overview = (Control)Property(ownerMain, "CurrentPage")!;
            var decisions = Field<DataGridView>(overview, "decisions");
            var item = decisions.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => ((string)Property(r.Tag!, "Key")!).StartsWith("stock_adjustments:", StringComparison.Ordinal));
            if (item is null) Check("counts-overview-lists-waiting", false);
            else
            {
                var id = ((string)Property(item.Tag!, "Key")!).Split(':')[1];
                decisions.CurrentCell = item.Cells[0];
                Invoke(decisions, "ProcessDialogKey", Keys.Enter);
                await Until(() => Property(ownerMain, "CurrentPage") is Control p && p.GetType().Name == "StockCountsView" && (string?)Property(p, "SelectedId") == id, "Overview did not open the waiting count.");
                Check("counts-overview-opens-the-request", true, new { id });
            }
        }

        // Warehouse: follows requests, cannot decide, counts the same lot again from here.
        using var client = new ApiClient(owner.BaseUri.AbsoluteUri);
        var actor = await client.LoginAsync("warehouse@botzone.local", password);
        using var main = (Form)Create("MainForm", client, actor, false);
        main.Show(); Fit(main, true);
        var staff = await Open(main);
        var staffGrid = Field<Control>(staff, "board");
        Check("counts-warehouse-same-workspace", staff.GetType().Name == "StockCountsView" && Cards(staffGrid).Count == pending.Count && !(bool)Property(Tab(staff, "requested"), "Marked")!);
        Check("counts-warehouse-cannot-decide", !Desc(staff).OfType<Button>().Any(b => b.Name is "approveCount" or "rejectCount" && b.Visible) && !Desc(staff).OfType<TextBox>().Any(b => b.Name == "decisionNote" && b.Visible));
        Check("counts-warehouse-can-recount", Cards(staffGrid).Count == 0 || Desc(staff).OfType<Button>().Any(b => b.Name == "recountLot" && b.Visible && b.Enabled));
        Check("counts-warehouse-has-lot-entry", Desc(staff).OfType<Button>().Any(b => b.Name == "countAnotherLot" && b.Visible));

        // The warehouse reads why a count was refused, and counts the lot again from there.
        Tab(staff, "rejected").PerformClick();
        await Settle();
        var staffCard = Field<Control>(staff, "pDecision");
        var noted = Cards(staffGrid).FirstOrDefault(r => Value(byId[(string)Property(Source(r), "Id")!], "decision_note").Length > 0);
        if (noted is null) Check("counts-warehouse-sees-refusal", false, new { reason = "no refused request with a note" });
        else
        {
            await Pick(staffGrid, noted);
            var want = Value(byId[(string)Property(Source(noted), "Id")!], "decision_note");
            Check("counts-warehouse-sees-refusal", staffCard.Visible && (string)Property(staffCard, "Note")! == want && ((string)Property(staffCard, "Heading")!).Contains("từ chối", StringComparison.Ordinal)
                && Desc(staff).OfType<Button>().Any(b => b.Name == "recountLot" && b.Visible && b.Enabled && b.Text == "Đếm lại và gửi lại"), new { want, heading = (string)Property(staffCard, "Heading")! });
        }
        await client.LogoutAsync();
        main.Close();
        // Opened straight in the compact window, the search hint fits its box before and after a request opens.
        await FreshCompactHint("owner@botzone.local", "stock_adjustments", "countSearch");
    }
}
