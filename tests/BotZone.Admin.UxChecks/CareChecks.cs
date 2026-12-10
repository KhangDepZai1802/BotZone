using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 16, read only. Owner, order staff and warehouse open BotZone Care and every case in every queue. The page
    // may offer only the step the server lets that role take (AfterSalesWarranty.ProcessWarranty), worked out here from
    // the server's facts: the state, the owner's swap approval and the same-version stock. Every press it blocks must
    // send nothing. Real steps belong to the clone runs in docs/ux-audit/acceptance/16-care.md.
    private async Task CareChecks(ApiClient owner, Form ownerMain)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static bool Flag(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
        static long Number(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v)
            ? v.ValueKind == JsonValueKind.Number ? v.GetInt64() : long.TryParse(v.ValueKind == JsonValueKind.String ? v.GetString() : "", out var n) ? n : 0 : 0;
        static JsonElement[] List(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        static string[] Events(JsonElement c) => List(c, "history").Select(e => Text(e, "event")).ToArray();
        // The reason request_warranty writes when it refuses accidental or liquid damage itself: that device never came in.
        const string autoRefusal = "BotZone Care chỉ gia hạn lỗi phần cứng; không bảo vệ rơi vỡ/vào nước.";
        static bool Held(JsonElement c) => Events(c).Contains("receive") || Events(c).Length == 0 && Text(c, "inspection_result") is { Length: > 0 } r && r != autoRefusal;
        // Process_warranty lets the warehouse hand a unit over only after an owner approved it, and the owner refund
        // only when nothing of the same version is left.
        static bool SwapReady(JsonElement c) => Text(c, "state") == "replace" && Flag(c, "approved") && Number(c, "available") > 0;
        static string Queue(JsonElement c) => Text(c, "state") switch
        {
            "requested" => "intake",
            "received" or "inspected" or "repairing" => "tech",
            "replace" when SwapReady(c) => "tech",
            "replace" or "refund" => "decide",
            "repaired" or "replaced" or "refunded" => "handover",
            "rejected" when Held(c) => "handover",
            _ => "done"
        };
        static string Step(string role, JsonElement c) => (role, Text(c, "state")) switch
        {
            ("order_staff", "requested") => "receive",
            ("warehouse_staff", "received") => "inspect",
            ("warehouse_staff", "inspected") => "repair",
            ("warehouse_staff", "repairing") => "repaired",
            ("warehouse_staff", "replace") when SwapReady(c) => "swap",
            ("owner", "replace") when !SwapReady(c) => "decide",
            ("order_staff", "repaired" or "replaced" or "refunded") => "close",
            ("order_staff", "rejected") when Held(c) => "close",
            _ => ""
        };
        static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        static DateTimeOffset Created(JsonElement c) => At(Text(c, "created_at"));
        // The intake step's time, or the request's for a case without one; the latest step's time, or the request's.
        static DateTimeOffset Received(JsonElement c) => List(c, "history").LastOrDefault(e => Text(e, "event") == "receive") is { ValueKind: JsonValueKind.Object } r && Text(r, "at").Length > 0 ? At(Text(r, "at")) : Created(c);
        static DateTimeOffset Since(JsonElement c) => List(c, "history") is { Length: > 0 } h && Text(h[^1], "at").Length > 0 ? At(Text(h[^1], "at")) : Created(c);
        static string Waiting(DateTimeOffset since)
        {
            var span = DateTimeOffset.UtcNow - since;
            return span.TotalMinutes < 1 ? "vừa xong" : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} phút" : span.TotalDays < 1 ? $"{(int)span.TotalHours} giờ" : $"{(int)span.TotalDays} ngày";
        }
        static string ProductOf(JsonElement c) => Text(c, "product_name") is { Length: > 0 } name ? name : Text(c, "sku");
        static string Tail(JsonElement c)
        {
            if (Text(c, "tracking_mode") == "quantity") return "theo lô";
            var serial = Text(c, "serial");
            if (serial.Length == 0) return "chưa ghi số máy";
            if (serial.Length <= 6) return serial;
            var tail = serial[^4..];
            return "…" + (tail.LastIndexOf('-') is var dash and >= 0 ? tail[(dash + 1)..] : tail);
        }
        // The step a tile names, from the server's facts alone; a closed case names how it ended.
        static string Pill(JsonElement c)
        {
            var events = Events(c);
            var state = Text(c, "state");
            var outcome = events.Contains("replace") || state == "replaced" ? "replaced" : events.Contains("refund_approved") || state is "refund" or "refunded" ? "refunded"
                : events.Contains("repaired") || state == "repaired" ? "repaired" : state == "rejected" || events.Contains("reject") || Text(c, "damage_kind") != "hardware" && events.Contains("inspect") ? "rejected" : "";
            return state switch
            {
                "requested" => "Chờ tiếp nhận",
                "received" => "Chờ kiểm định",
                "inspected" => "Đủ điều kiện Care",
                "repairing" => "Đang sửa",
                "replace" when SwapReady(c) => "Chủ đã duyệt đổi máy",
                "replace" when Flag(c, "approved") => "Hết máy để đổi",
                "replace" => "Không sửa được",
                "refund" => "Đã lập chứng từ giảm",
                "repaired" => "Đã sửa xong",
                "replaced" => "Đã đổi máy",
                "refunded" => "Đã hoàn tiền",
                "rejected" when Held(c) => "Từ chối",
                "rejected" => "Từ chối khi yêu cầu",
                "closed" => outcome switch { "repaired" => "Đã trả máy đã sửa", "replaced" => "Đã trao máy thay", "refunded" => "Đã hoàn tiền", "rejected" => "Đã trả lại máy", _ => "Đã đóng" },
                _ => state
            };
        }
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

        var cases = await All(owner, "warranty");
        var byId = cases.ToDictionary(c => Text(c, "id"));
        var queues = new[] { "intake", "tech", "decide", "handover", "done" };
        var refundClaims = (await All(owner, "refund_cases")).Select(r => Text(r, "warranty_claim_id")).Where(x => x.Length > 0).ToHashSet();
        var lookups = await owner.GetAsync<JsonElement>("api/admin/lookups");
        var customerNames = lookups.GetProperty("customers").EnumerateArray().Select(x => Text(x, "name")).Where(x => x.Length > 2).ToHashSet();
        Check("care-fixtures-present", queues.Count(k => cases.Any(c => Queue(c) == k)) >= 4 && cases.Any(SwapReady) && cases.Any(c => Text(c, "state") == "replace" && !SwapReady(c))
            && cases.Any(c => List(c, "evidence").Length > 0) && cases.Any(c => Text(c, "state") == "closed") && cases.Any(c => refundClaims.Contains(Text(c, "id"))),
            new { queues = cases.GroupBy(Queue).ToDictionary(g => g.Key, g => g.Count()), swapReady = cases.Count(SwapReady), photos = cases.Count(c => List(c, "evidence").Length > 0), refunds = refundClaims.Count });

        async Task Walk(string role, Form main, List<JsonElement> read)
        {
            var mineRead = read.ToDictionary(c => Text(c, "id"));
            await Call(main, "NavigateAsync", "warranty", null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "Care did not load for " + role + ".");
            Check($"care-{role}-own-workspace", page.GetType().Name == "CareView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
            // Each role opens on the first of its own queues with a case in it: the counter, the bench or the owner's desk.
            string[] own = role switch { "order_staff" => ["intake", "handover"], "warehouse_staff" => ["tech"], _ => ["decide"] };
            var first = queues.FirstOrDefault(k => own.Contains(k) && cases.Any(c => Queue(c) == k)) ?? queues.FirstOrDefault(k => cases.Any(c => Queue(c) == k)) ?? "intake";
            // D36: the page is a shelf of devices, one level per holder, the device here longest first on each level.
            var shelf = Desc(page).Single(c => c.Name == "careShelf");
            var scope = Desc(page).Single(c => c.Name == "careScope");
            List<object> Tiles() => ((System.Collections.IEnumerable)Property(shelf, "Tiles")!).Cast<object>().ToList();
            List<object> Levels() => ((System.Collections.IEnumerable)Property(shelf, "Levels")!).Cast<object>().ToList();
            static string Key(object x) => (string)Property(x, "Key")!;
            List<string> LevelTiles(object level) => ((System.Collections.IEnumerable)Property(level, "Tiles")!).Cast<object>().Select(Key).ToList();
            RadioButton ScopeTab(string key) => Desc(scope).OfType<RadioButton>().Single(r => r.Name == "segment_" + key);
            async Task View(string key) { ScopeTab(key).Checked = true; await Settle(); }
            List<string> Expected(string key)
            {
                var rows = cases.Where(c => Queue(c) == key).ToList();
                return (key == "done" ? rows.OrderByDescending(Since) : rows.OrderBy(c => key == "intake" ? Created(c) : Received(c)).ThenBy(Since)).Select(c => Text(c, "id")).ToList();
            }
            var ownLevel = own.FirstOrDefault(k => cases.Any(c => Queue(c) == k));
            var firstTile = first == "done" ? Expected("done").FirstOrDefault() : Expected(first).FirstOrDefault();
            var current = Property(shelf, "Current") is { } tile0 ? Key(tile0) : "";
            Check($"care-{role}-opens-on-work", (string?)Property(page, "ActiveQueue") == first && current == firstTile && (string?)Property(page, "View") == (first == "done" ? "done" : "open")
                && ((Rectangle)Invoke(shelf, "LevelBounds", first)!).Top is var levelTop && levelTop >= 0 && levelTop < shelf.Height / 2,
                new { active = Property(page, "ActiveQueue"), expected = first, current, firstTile, view = Property(page, "View") });
            var counts = new[] { ("open", cases.Count(c => Queue(c) != "done")), ("done", cases.Count(c => Queue(c) == "done")) }
                .Where(x => (string)Property(ScopeTab(x.Item1), "CountText")! != x.Item2.ToString(CultureInfo.InvariantCulture))
                .Select(x => new { part = x.Item1, shown = (string)Property(ScopeTab(x.Item1), "CountText")!, want = x.Item2 }).ToList();
            Check($"care-{role}-queue-counts-match-server", counts.Count == 0, new { counts });

            // Each level holds exactly the server's cases at that holder, in the shelf's order, and is marked as the viewer's
            // own work only where the viewer acts and something waits.
            var shelfWrong = new List<object>();
            foreach (var part in new[] { "open", "done" })
            {
                await View(part);
                var keys = part == "open" ? queues.Where(k => k != "done").ToArray() : ["done"];
                var levels = Levels();
                if (!levels.Select(Key).SequenceEqual(keys)) shelfWrong.Add(new { part, levels = levels.Select(Key).ToList() });
                foreach (var level in levels)
                {
                    var key = Key(level);
                    var want = Expected(key);
                    var shown = LevelTiles(level);
                    var mine = (bool)Property(level, "Mine")!;
                    if (!shown.SequenceEqual(want) || mine != (own.Contains(key) && want.Count > 0)) shelfWrong.Add(new { key, shown = shown.Take(6), want = want.Take(6), count = shown.Count, wantCount = want.Count, mine });
                }
            }
            Check($"care-{role}-shelf-matches-server", shelfWrong.Count == 0, new { shelfWrong });

            // Each tile: the device, its serial's end, the step from the server's state, the days here and a ruler of them on
            // one scale for the shelf; no ruler for a device still with its customer. The warehouse reads no customer names.
            var tileWrong = new List<object>();
            foreach (var part in new[] { "open", "done" })
            {
                await View(part);
                var scale = (double)Property(shelf, "Scale")!;
                var longest = cases.Where(c => Queue(c) is not ("intake" or "done")).Select(c => (DateTimeOffset.UtcNow - Received(c)).TotalHours).DefaultIfEmpty(0).Max();
                if (part == "open" && (scale < longest || scale > Math.Max(168, longest + 48))) tileWrong.Add(new { scale, longest });
                foreach (var t in Tiles())
                {
                    var id = Key(t);
                    var c = byId[id];
                    var queue = Queue(c);
                    var held = queue is not ("intake" or "done");
                    var since = held ? Received(c) : Created(c);
                    var days = queue == "done" ? Since(c).ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM") : Waiting(since);
                    var shownDays = (string)Property(t, "Days")!;
                    var (filled, track) = ((ValueTuple<int, int>)Invoke(shelf, "Ruler", id)!);
                    var expect = held ? (int)Math.Round(track * Math.Clamp((DateTimeOffset.UtcNow - since).TotalHours / scale, 0, 1)) : 0;
                    var line2 = (string)Invoke(shelf, "DrawnLine2", id)!;
                    var ok = (string)Property(t, "Title")! == ProductOf(c) && (string)Property(t, "Pill")! == Pill(c) && (bool)Property(t, "Held")! == held
                        && (shownDays == days || shownDays == Waiting(since.AddMinutes(2))) && (held ? track > 0 && Math.Abs(filled - expect) <= 3 && filled <= track : track == 0)
                        && line2.StartsWith(Tail(c), StringComparison.Ordinal) && (role != "warehouse_staff" || !customerNames.Any(n => line2.Contains(n, StringComparison.Ordinal)));
                    if (!ok) tileWrong.Add(new { id, queue, title = Property(t, "Title"), pill = Property(t, "Pill"), want = Pill(c), shownDays, days, filled, expect, track, line2, tail = Tail(c) });
                }
            }
            Check($"care-{role}-tiles-match-server", tileWrong.Count == 0, new { tileWrong = tileWrong.Take(8) });

            // A small laptop and the compact window: every tile and level label whole, inside the shelf, none on another.
            var fitWrong = new List<object>();
            // The warehouse sees no customer names on the shelf at any width: neither on a tile nor in what is read aloud.
            var nameLeaks = new List<object>();
            void Leaks(string at)
            {
                if (role != "warehouse_staff") return;
                foreach (var t in Tiles())
                {
                    var line = (string)Invoke(shelf, "DrawnLine2", Key(t))!;
                    var spoken = (string)Property(t, "Spoken")!;
                    if (customerNames.Any(n => line.Contains(n, StringComparison.Ordinal) || spoken.Contains(n, StringComparison.Ordinal))) nameLeaks.Add(new { at, id = Key(t), line });
                }
            }
            await View("open");
            Leaks("wide");
            var restore = main.Size;
            foreach (var size in new[] { new Size(1366, 768), new Size(1000, 720) })
            {
                main.Size = size;
                await Settle();
                Leaks(size.Width.ToString(CultureInfo.InvariantCulture));
                var places = Tiles().Select(t => (id: Key(t), place: (Rectangle)Invoke(shelf, "TileBounds", Key(t))!)).ToList();
                var clipped = places.Where(p => (bool)Invoke(shelf, "Clipped", p.id)!).Select(p => p.id).ToList();
                var labels = Levels().Select(Key).Where(k => (bool)Invoke(shelf, "LabelClipped", k)!).ToList();
                var outside = places.Where(p => p.place.Left < 0 || p.place.Right > shelf.ClientSize.Width || p.place.Width < shelf.LogicalToDeviceUnits(172)).Select(p => new { p.id, p.place.Left, p.place.Width }).ToList();
                var overlap = places.SelectMany((a, i) => places.Skip(i + 1).Where(b => a.place.IntersectsWith(b.place)).Select(b => a.id + "/" + b.id)).ToList();
                var heading = page.Controls.OfType<Label>().First(l => l.Font.Bold && l.Font.Size >= 20f);
                var titleCut = TextRenderer.MeasureText(heading.Text, heading.Font).Width > heading.Width;
                if (clipped.Count > 0 || labels.Count > 0 || outside.Count > 0 || overlap.Count > 0 || titleCut)
                    fitWrong.Add(new { size, clipped = clipped.Take(5), labels, outside = outside.Take(5), overlap = overlap.Take(5), titleCut, shelf = shelf.Size });
            }
            // On the compact window the case opens over the shelf and "← Kệ máy" returns to the same device.
            var chosen = Property(shelf, "Current") is { } pick ? Key(pick) : "";
            Invoke(shelf, "OnKeyDown", new KeyEventArgs(Keys.Enter));
            await Settle();
            var opened = (bool)Property(page, "DetailOpen")! && !Desc(page).Single(c => c.Name == "careShelfCard").Visible;
            Desc(page).OfType<Button>().Single(b => b.Name == "carePreviewBack").PerformClick();
            await Settle();
            var back = !(bool)Property(page, "DetailOpen")! && Desc(page).Single(c => c.Name == "careShelfCard").Visible && (Property(shelf, "Current") is { } kept ? Key(kept) : "") == chosen;
            main.Size = restore;
            await Settle();
            Check($"care-{role}-shelf-fits-small-screens", fitWrong.Count == 0, new { fitWrong });
            Check($"care-{role}-compact-opens-and-returns", opened && back, new { opened, back, chosen });
            if (role == "warehouse_staff") Check("care-warehouse_staff-no-names-on-shelf", nameLeaks.Count == 0, new { nameLeaks = nameLeaks.Take(5) });

            var act = Desc(page).OfType<Button>().Single(b => b.Name == "careAct");
            var rejectStart = Desc(page).OfType<Button>().Single(b => b.Name == "careRejectStart");
            var refunds = Desc(page).OfType<Button>().Single(b => b.Name == "openCareRefunds");
            var notice = (Control)Property(Property(Field<object>(page, "preview"), "Footer")!, "Notice")!;
            var history = Desc(page).Single(c => c.Name == "careHistory");
            var photos = Desc(page).Single(c => c.Name == "carePhotos");
            var units = Desc(page).OfType<DataGridView>().Single(c => c.Name == "careSwapUnits");
            var identity = Field<Label>(page, "pIdentity");
            RadioButton Segment(string tabs, string key) => Desc(page).OfType<RadioButton>().Single(r => r.Name == "segment_" + key && r.Parent?.Name == tabs);

            var start = requests.Entries.Length;
            var seen = new List<string>();
            var wrong = new List<object>();
            var pressed = new List<string>();
            var swapWrong = new List<object>();
            var decideWrong = new List<object>();
            var stepsMissing = new List<object>();
            var photosWrong = new List<object>();
            var refundWrong = new List<object>();
            var leaks = new List<object>();
            foreach (var part in new[] { "open", "done" })
            {
                await View(part);
                foreach (var tile in Tiles())
                {
                    Invoke(shelf, "SelectKey", Key(tile), true);
                    await Settle();
                    var key = (string)Property(shelf, "CurrentLevel")!;
                    var id = (string)Property(Property(page, "Shown")!, "Id")!;
                    seen.Add(id);
                    if (!byId.TryGetValue(id, out var c)) { wrong.Add(new { id, queue = key, unexpected = true }); continue; }
                    var step = Step(role, c);
                    var mode = (string)Property(page, "Mode")!;
                    var refusable = role == "owner" && Text(c, "state") is "received" or "inspected";
                    var fine = Queue(c) == key && mode == step && act.Visible == (step.Length > 0) && rejectStart.Visible == refusable;
                    if (!fine) wrong.Add(new { id, queue = key, want = Queue(c), state = Text(c, "state"), step, mode, act = act.Visible, rejectStart = rejectStart.Visible, refusable });
                    if (step == "swap")
                    {
                        // The units the warehouse may hand over in the server's order (oldest lot, then serial), with the
                        // unit the owner picked moved to the top and selected.
                        var shownUnits = units.Rows.Cast<DataGridViewRow>().Select(x => (string)Property(x.Tag!, "Key")!).ToList();
                        var picked = List(c, "history").LastOrDefault(e => Text(e, "event") == "replace_approved") is { ValueKind: JsonValueKind.Object } a ? Text(a, Text(c, "tracking_mode") == "quantity" ? "lotId" : "unitId") : "";
                        var server = List(mineRead[id], "candidates").Select(x => Text(x, "id")).ToList();
                        var want = server.Contains(picked) ? [picked, .. server.Where(x => x != picked)] : server;
                        var selected = units.CurrentRow?.Tag is { } tag ? (string)Property(tag, "Key")! : "";
                        var expected = want.FirstOrDefault() ?? "";
                        if (!shownUnits.SequenceEqual(want) || selected != expected || want.Count == 0) swapWrong.Add(new { id, shownUnits = shownUnits.Count, want = want.Count, picked, selected, expected });
                        // The server lists every unit left below 30: a pick missing from it has left the shelf, and the
                        // footer must say so; a pick still there is the one going out, with no warning.
                        var said = notice.Text;
                        var gone = picked.Length > 0 && !server.Contains(picked) && server.Count < 30;
                        if (gone != said.Contains("không còn trong kho", StringComparison.Ordinal) || picked.Length > 0 && server.Contains(picked) && said.Contains("chủ đã chọn", StringComparison.Ordinal))
                            swapWrong.Add(new { id, picked, gone, said });
                    }
                    if (step == "decide")
                    {
                        var outOfStock = Number(c, "available") <= 0;
                        var approved = Flag(c, "approved");
                        var refund = Segment("careDecide", "refund");
                        var approve = Segment("careDecide", "approve_replace");
                        var ok = refund.Enabled == outOfStock && (bool)Property(approve, "Shown")! == !approved && approve.Enabled == (!outOfStock && !approved);
                        if (!ok) decideWrong.Add(new { id, outOfStock, approved, refund = refund.Enabled, approveShown = Property(approve, "Shown"), approve = approve.Enabled });
                    }
                    if (step.Length > 0)
                    {
                        // No note yet (and, before repair, no choice): the page must stop the press itself and say why.
                        act.PerformClick();
                        await Settle();
                        pressed.Add(step);
                        if (notice.Text.Length == 0) wrong.Add(new { id, want = step, silentRefusal = true });
                    }
                    // The latest step shows with the note the customer received (the request itself shows as the description).
                    var plain = (string)Property(history, "Plain")!;
                    if (List(c, "history").LastOrDefault(e => Text(e, "event") is not ("request" or "refund_not_needed")) is { ValueKind: JsonValueKind.Object } last
                        && Text(last, "note") is { Length: > 0 } note && !plain.Contains(note, StringComparison.Ordinal)) stepsMissing.Add(new { id, last = Text(last, "event"), note, plain });
                    var thumbs = photos.Controls.Count;
                    if (thumbs != List(c, "evidence").Length) photosWrong.Add(new { id, thumbs, evidence = List(c, "evidence").Length });
                    // Owner and order staff go straight to the claim's refund; it is the owner's main button while one is due.
                    var linked = role != "warehouse_staff" && refundClaims.Contains(id) && step.Length == 0;
                    var primary = role == "owner" && Text(c, "state") == "refund";
                    if (refunds.Visible != linked || linked && (bool)Property(refunds, "Primary")! != primary) refundWrong.Add(new { id, linked, shown = refunds.Visible, primary, isPrimary = Property(refunds, "Primary") });
                    if (role == "warehouse_staff" && (plain.Contains('₫') || customerNames.Any(n => identity.Text.Contains(n, StringComparison.Ordinal)))) leaks.Add(new { id, identity = identity.Text });
                }
            }
            Check($"care-{role}-every-case-listed", seen.Order().SequenceEqual(cases.Select(c => Text(c, "id")).Order()), new { seen = seen.Count, total = cases.Count });
            Check($"care-{role}-step-matches-server", wrong.Count == 0, new { wrong });
            Check($"care-{role}-blocked-press-sends-nothing", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)), new { pressed });
            Check($"care-{role}-latest-step-and-note-shown", stepsMissing.Count == 0, new { stepsMissing });
            Check($"care-{role}-photos-match-case", photosWrong.Count == 0, new { photosWrong });
            if (role != "warehouse_staff") Check($"care-{role}-refund-link-matches-server", refundWrong.Count == 0, new { refundWrong });
            if (role == "warehouse_staff")
            {
                Check("care-warehouse_staff-swap-units-match-server", swapWrong.Count == 0 && pressed.Contains("swap"), new { swapWrong, pressed });
                Check("care-warehouse_staff-no-amounts-or-names", leaks.Count == 0, new { leaks });
            }
            if (role == "owner") Check("care-owner-decision-follows-stock-and-approval", decideWrong.Count == 0 && pressed.Contains("decide"), new { decideWrong, pressed });
            Check($"care-{role}-step-fixture-present", role switch
            {
                "order_staff" => pressed.Contains("receive") && pressed.Contains("close"),
                "warehouse_staff" => pressed.Contains("inspect") || pressed.Contains("repair") || pressed.Contains("repaired"),
                _ => pressed.Contains("decide")
            }, new { pressed });
        }

        await Walk("owner", ownerMain, cases);
        Check("care-owner-reads-swap-units", cases.Where(SwapReady).All(c => List(c, "candidates").Length > 0));
        foreach (var (role, email) in new[] { ("order_staff", "nv01@botzone.local"), ("warehouse_staff", "warehouse@botzone.local") })
        {
            var api = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
            var actor = await api.LoginAsync(email, Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
            Check($"care-{role}-session", actor.Role == role, new { actor.Role });
            var read = await All(api, "warranty");
            // Only the owner and the warehouse read the units that could replace a device.
            Check($"care-{role}-reads-same-cases", read.Select(c => Text(c, "id")).Order().SequenceEqual(cases.Select(c => Text(c, "id")).Order())
                && read.All(c => c.TryGetProperty("candidates", out _) == (role == "warehouse_staff")), new { read = read.Count, total = cases.Count });
            var main = (Form)Create("MainForm", api, actor, false);
            main.Show();
            Fit(main, true);
            // Closing the window ends its session itself (MainForm logs out before it closes).
            try { await Walk(role, main, read); }
            finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The " + role + " window did not close."); }
        }

        // The content team has neither the page nor the read.
        using var contentApi = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
        var content = await contentApi.LoginAsync("content@botzone.local", Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
        var contentMain = (Form)Create("MainForm", contentApi, content, false);
        try
        {
            var refused = false;
            try { await contentApi.GetAsync<JsonElement>("api/admin/data/warranty?page=1&pageSize=1"); }
            catch (ApiException ex) when (ex.Code == "FORBIDDEN") { refused = true; }
            Check("care-content-has-no-page-or-read", !Nav(contentMain, "buttons").Any(x => x.Key == "warranty") && refused, new { refused });
        }
        finally { contentMain.Dispose(); try { await contentApi.LogoutAsync(); } catch (ApiException) { } }
    }
}
