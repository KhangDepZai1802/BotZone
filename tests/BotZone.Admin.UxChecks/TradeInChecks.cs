using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 15, read only. Owner, order staff and warehouse open Thu cũ & số dư and every request in every queue. The page
    // may offer only the step the server lets that role take (AfterSalesTradeIn), worked out here again from the server's
    // facts: the request and device states, the latest quote and whether it is approved or expired, and the parcels. A
    // press the page blocks must send nothing; steps that would send at once (credit) or open a form are not pressed.
    // Real steps belong to the clone runs in docs/ux-audit/acceptance/15-trade-in.md.
    private async Task TradeInChecks(ApiClient owner, Form ownerMain)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static bool Flag(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
        static JsonElement Obj(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;
        static JsonElement[] List(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        static bool Remote(JsonElement c) => Text(c, "reception_method") == "remote";
        static JsonElement Latest(JsonElement c) => List(c, "quotes").FirstOrDefault();
        static bool AwaitsCredit(JsonElement c) => List(c, "items").Any(i => Text(i, "state") == "accepted" && Obj(i, "credit").ValueKind != JsonValueKind.Object);
        static bool AwaitsReturn(JsonElement c) => List(c, "items").Any(i => Text(i, "state") == "rejected");
        static bool Approved(JsonElement c) => Text(Latest(c), "approvedBy").Length > 0;
        static bool Expired(JsonElement c) => Flag(Latest(c), "expired");
        static bool Trouble(JsonElement c) => List(c, "shipments").Any(s => Text(s, "state") == "exception");
        static JsonElement Outbound(JsonElement c) => List(c, "shipments").FirstOrDefault(s => Text(s, "direction") == "outbound");
        static bool Sending(JsonElement c) => Text(Outbound(c), "state") is "created" or "in_transit";
        // quote_trade_in needs every open device inspected; approve_trade_in_quote the latest, unexpired, unapproved one.
        static bool NeedsQuote(JsonElement c) => (Text(c, "state") is "inspected" or "contact_pending" || Text(c, "state") == "quoted" && Expired(c)) && !AwaitsCredit(c) && !AwaitsReturn(c);
        static bool AwaitsOwner(JsonElement c) => Text(c, "state") == "quoted" && Latest(c).ValueKind == JsonValueKind.Object && !Approved(c) && !Expired(c);
        static string Queue(JsonElement c) => Text(c, "state") switch
        {
            "requested" => "intake",
            "exception" => Outbound(c).ValueKind == JsonValueKind.Object ? "settle" : "intake",
            "received" => "inspect",
            "inspected" => "quote",
            "contact_pending" => AwaitsCredit(c) || AwaitsReturn(c) ? "settle" : "quote",
            "quoted" when AwaitsCredit(c) || AwaitsReturn(c) => "settle",
            "quoted" when !Approved(c) || Expired(c) => "quote",
            "quoted" => "customer",
            _ => "done"
        };
        static DateTimeOffset? At(JsonElement row, string key) => DateTimeOffset.TryParse(Text(row, key), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var v) ? v : null;
        // The newest step of a request: how long it has waited where it is (TradeCase.Since, from the server's facts).
        static DateTimeOffset? Since(JsonElement c)
        {
            var moments = new List<DateTimeOffset?> { At(c, "created_at") };
            moments.AddRange(List(c, "history").Select(x => At(x, "at")));
            foreach (var i in List(c, "items")) { moments.Add(At(Obj(i, "inspection"), "at")); moments.Add(At(Obj(i, "offer"), "decidedAt")); moments.Add(At(Obj(i, "credit"), "at")); }
            foreach (var q in List(c, "quotes")) { moments.Add(At(q, "quotedAt")); moments.Add(At(q, "approvedAt")); }
            return moments.Where(x => x is not null).DefaultIfEmpty(At(c, "created_at")).Max();
        }
        static string Waiting(DateTimeOffset? since)
        {
            if (since is null) return "";
            var span = DateTimeOffset.UtcNow - since.Value;
            return span.TotalMinutes < 1 ? "vừa xong" : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} phút" : span.TotalDays < 1 ? $"{(int)span.TotalHours} giờ" : $"{(int)span.TotalDays} ngày";
        }
        static string Vnd(long v) => v.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫";
        static long? Money(JsonElement row, string key) => long.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt64() : null;
        static string Products(JsonElement c) { var items = List(c, "items"); string Name(JsonElement i) => Text(i, "product") is { Length: > 0 } p ? p : Text(i, "sku") is { Length: > 0 } k ? k : "Thiết bị"; return items.Length switch { 0 => "Chưa có thiết bị", 1 => Name(items[0]), _ => Name(items[0]) + $" và {items.Length - 1} máy khác" }; }
        // The step a request waits on, named from the server's states (the page's tag on the strip).
        static string Pill(JsonElement c)
        {
            var settling = AwaitsCredit(c) || AwaitsReturn(c);
            string Settling() => AwaitsCredit(c) ? "Chờ cấp số dư" : Remote(c) ? "Gửi trả máy" : "Chờ trả máy";
            var inbound = List(c, "shipments").FirstOrDefault(s => Text(s, "direction") == "inbound");
            return Text(c, "state") switch
            {
                "requested" when Remote(c) => Text(inbound, "state") switch { "in_transit" => "Kiện đang về", "delivered" => "Kiện đã tới", _ => "Chờ khách gửi kiện" },
                "requested" => "Chờ khách mang máy",
                "exception" => "Vận đơn gặp sự cố",
                "received" => "Chờ kiểm định",
                "inspected" => "Chờ báo giá",
                "contact_pending" when settling => Settling(),
                "contact_pending" => "Báo giá hết hạn",
                "quoted" when settling => Settling(),
                "quoted" when Expired(c) => "Báo giá hết hạn",
                "quoted" when !Approved(c) => "Chờ chủ duyệt giá",
                "quoted" => "Chờ khách chọn",
                "completed" => "Đã cấp số dư",
                "returned" => "Đã trả lại máy",
                var other => other
            };
        }
        static string Step(string role, JsonElement c) => role switch
        {
            // trade_in_shipment: order or warehouse move a parcel; resolve_trade_in_exception: the owner, once no parcel is in trouble.
            "warehouse_staff" when Text(c, "state") == "exception" => Trouble(c) ? "resume" : "",
            "warehouse_staff" when Text(c, "state") == "requested" => "receive",
            "warehouse_staff" when Text(c, "state") == "received" && List(c, "items").Any(i => Text(i, "state") is "requested" or "received") => "inspect",
            "warehouse_staff" when AwaitsReturn(c) && !Remote(c) => "return",
            "warehouse_staff" when Sending(c) => "ship",
            "order_staff" when Text(c, "state") == "exception" => Trouble(c) ? "resume" : "",
            "order_staff" when AwaitsCredit(c) => "finalize",
            "order_staff" when NeedsQuote(c) => "quote",
            "order_staff" when Sending(c) => "ship",
            "owner" when Text(c, "state") == "exception" => Trouble(c) ? "" : "resolve",
            "owner" when AwaitsCredit(c) => "finalize",
            "owner" when AwaitsOwner(c) => "approve",
            "owner" when NeedsQuote(c) => "quote",
            _ => ""
        };
        async Task<List<JsonElement>> All(ApiClient api)
        {
            var rows = new List<JsonElement>();
            for (var number = 1; ; number++)
            {
                var data = await api.GetAsync<JsonElement>($"api/admin/data/trade_ins?page={number}&pageSize=100");
                rows.AddRange(data.GetProperty("rows").EnumerateArray().Select(x => x.Clone()));
                if (number * 100 >= data.GetProperty("totalCount").GetInt32()) break;
            }
            return rows;
        }

        var cases = await All(owner);
        var byId = cases.ToDictionary(c => Text(c, "id"));
        var queues = new[] { "intake", "inspect", "quote", "customer", "settle", "done" };
        var lookups = await owner.GetAsync<JsonElement>("api/admin/lookups");
        var customerNames = lookups.GetProperty("customers").EnumerateArray().Select(x => Text(x, "name")).Where(x => x.Length > 2).ToHashSet();
        Check("trade-fixtures-present", queues.Count(k => cases.Any(c => Queue(c) == k)) >= 4 && cases.Any(c => List(c, "items").Any(i => List(i, "photos").Length > 0)) && cases.Any(Remote)
            && cases.Any(c => List(c, "items").Length > 1) && cases.Any(c => Text(c, "state") == "completed"),
            new { queues = cases.GroupBy(Queue).ToDictionary(g => g.Key, g => g.Count()), withPhotos = cases.Count(c => List(c, "items").Any(i => List(i, "photos").Length > 0)) });
        // The read route (D19): devices, quotes, parcels and steps on every request; amounts and caps for those who price only.
        Check("trade-read-route-current", cases.All(c => c.TryGetProperty("items", out _) && c.TryGetProperty("quotes", out _) && c.TryGetProperty("shipments", out _) && c.TryGetProperty("history", out _) && c.TryGetProperty("read_at", out _)));

        async Task Walk(string role, Form main, List<JsonElement> read)
        {
            var money = role is "owner" or "order_staff";
            Check($"trade-{role}-amounts-only-for-pricing", read.SelectMany(c => List(c, "items")).All(i => (Obj(i, "offer").ValueKind != JsonValueKind.Object || Obj(i, "offer").TryGetProperty("offeredVnd", out _) == money) && i.TryGetProperty("capVnd", out _) == money)
                && read.SelectMany(c => List(c, "quotes")).SelectMany(q => List(q, "items")).All(x => x.TryGetProperty("offeredVnd", out _) == money));
            await Call(main, "NavigateAsync", "trade_ins", null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "Trade-ins did not load for " + role + ".");
            Check($"trade-{role}-own-workspace", page.GetType().Name == "TradeInView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
            // Each role opens on the first queue holding one of its own steps.
            var first = queues.FirstOrDefault(k => cases.Any(c => Queue(c) == k && Step(role, c).Length > 0 && !(k == "settle" && Step(role, c) == ""))) ?? queues.FirstOrDefault(k => cases.Any(c => Queue(c) == k)) ?? "intake";
            Check($"trade-{role}-opens-on-work", (string?)Property(page, "ActiveQueue") == first, new { active = Property(page, "ActiveQueue"), expected = first });
            // D39: a step bar, a strip of requests and a desk with one sheet per device; the case beside it.
            var bar = Desc(page).Single(c => c.Name == "tradeQueues");
            var strip = Desc(page).Single(c => c.Name == "tradeCases");
            RadioButton Tab(string key) => Desc(bar).OfType<RadioButton>().Single(r => r.Name == "segment_" + key);
            List<object> Chips() => ((System.Collections.IEnumerable)Property(strip, "Chips")!).Cast<object>().ToList();
            List<object> Sheets() => ((System.Collections.IEnumerable)Property(page, "Sheets")!).Cast<object>().ToList();
            static string Key(object x) => (string)Property(x, "Key")!;
            // Whose turn it is, as the page marks it: the step the server lets this role take now.
            bool Mine(JsonElement c) => Queue(c) switch
            {
                "intake" => Text(c, "state") == "exception" ? Trouble(c) ? role is "order_staff" or "warehouse_staff" : role == "owner" : role == "warehouse_staff",
                "inspect" => role == "warehouse_staff",
                "quote" => AwaitsOwner(c) ? role == "owner" : money,
                "settle" => Step(role, c).Length > 0,
                _ => false
            };
            // Own work first, then the longest waiting; finished requests newest first. Ties keep the server's order.
            List<string> Expected(string key)
            {
                var rows = read.Where(c => Queue(c) == key);
                return (key == "done" ? rows.OrderByDescending(Since) : rows.OrderByDescending(Mine).ThenBy(Since)).Select(c => Text(c, "id")).ToList();
            }
            var current0 = Property(strip, "Current") is { } chip0 ? Key(chip0) : "";
            Check($"trade-{role}-opens-on-work", (string?)Property(page, "ActiveQueue") == first && current0 == Expected(first).FirstOrDefault(""),
                new { active = Property(page, "ActiveQueue"), expected = first, current = current0, want = Expected(first).FirstOrDefault("") });
            var counts = queues.Where(k => (string)Property(Tab(k), "CountText")! != read.Count(c => Queue(c) == k).ToString(CultureInfo.InvariantCulture) || (bool)Property(Tab(k), "Marked")! != read.Any(c => Queue(c) == k && Mine(c)))
                .Select(k => new { queue = k, shown = Property(Tab(k), "CountText"), want = read.Count(c => Queue(c) == k), marked = Property(Tab(k), "Marked") }).ToList();
            Check($"trade-{role}-queue-counts-match-server", counts.Count == 0, new { counts });

            // Each step's strip holds exactly that step's requests, in order; each chip says who, which devices and the step.
            var stripWrong = new List<object>();
            var names = lookups.GetProperty("customers").EnumerateArray().ToDictionary(x => Text(x, "id"), x => Text(x, "name"));
            foreach (var key in queues)
            {
                Tab(key).PerformClick();
                await Settle();
                var chips = Chips();
                var want = Expected(key);
                if (!chips.Select(Key).SequenceEqual(want)) stripWrong.Add(new { key, shown = chips.Select(Key).Take(6), want = want.Take(6) });
                foreach (var chip in chips)
                {
                    var c = byId[Key(chip)];
                    var title = role == "warehouse_staff" ? Products(c) : names.GetValueOrDefault(Text(c, "customer_id")) is { Length: > 0 } n ? n : Products(c);
                    var age = key == "done" ? Since(c)!.Value.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM") : Waiting(Since(c));
                    var shownAge = (string)Property(chip, "Age")!;
                    var line = (string)Invoke(strip, "DrawnLine2", Key(chip))!;
                    var lineOk = role == "warehouse_staff" ? line.StartsWith("hồ sơ ", StringComparison.Ordinal) : line.Contains(List(c, "items").Length > 1 ? $"{List(c, "items").Length} máy" : Products(c), StringComparison.Ordinal) || line.StartsWith(Products(c), StringComparison.Ordinal);
                    var spoken = (string)Property(chip, "Spoken")!;
                    var leak = role == "warehouse_staff" && customerNames.Any(x => line.Contains(x, StringComparison.Ordinal) || spoken.Contains(x, StringComparison.Ordinal) || ((string)Property(chip, "Title")!).Contains(x, StringComparison.Ordinal));
                    if (((string)Property(chip, "Title")!).Split('|')[0] != title || (string)Property(chip, "Pill")! != Pill(c) || shownAge != age && shownAge != Waiting(Since(c)?.AddMinutes(2)) || !lineOk || leak)
                        stripWrong.Add(new { id = Key(chip), title = Property(chip, "Title"), want = title, pill = Property(chip, "Pill"), wantPill = Pill(c), shownAge, age, line });
                }
            }
            Check($"trade-{role}-strip-matches-server", stripWrong.Count == 0, new { stripWrong = stripWrong.Take(8) });

            var act = Desc(page).OfType<Button>().Single(b => b.Name == "tradeAct");
            var notice = (Control)Property(Property(Field<object>(page, "preview"), "Footer")!, "Notice")!;
            var note = Field<TextBox>(page, "pNote");
            var photos = Desc(page).Single(c => c.Name == "tradePhotos");
            var name = Field<Label>(page, "pName");
            var identity = Field<Label>(page, "pIdentity");
            var history = Desc(page).Single(c => c.Name == "tradeHistory");
            var figures = Desc(page).Single(c => c.Name == "tradeFigures");

            var start = requests.Entries.Length;
            var seen = new List<string>();
            var wrong = new List<object>();
            var pressed = new List<string>();
            var photosWrong = new List<object>();
            var itemsWrong = new List<object>();
            var leaks = new List<object>();
            var priceWrong = new List<object>();
            var compareWrong = new List<object>();
            foreach (var key in queues)
            {
                Tab(key).PerformClick();
                await Settle();
                foreach (var chipKey in Chips().Select(Key).ToList())
                {
                    Invoke(strip, "SelectKey", chipKey, true);
                    await Settle();
                    var id = (string)Property(Property(page, "Shown")!, "Id")!;
                    seen.Add(id);
                    if (!byId.TryGetValue(id, out var c)) { wrong.Add(new { id, queue = key, unexpected = true }); continue; }
                    var step = Step(role, c);
                    var mode = (string)Property(page, "Mode")!;
                    if (Queue(c) != key || mode != step || act.Visible != (step.Length > 0)) wrong.Add(new { id, queue = key, want = Queue(c), state = Text(c, "state"), step, mode, act = act.Visible });
                    // Every device of the request is listed; the one shown is the one this role works on next.
                    var devices = List(c, "items").Select(i => Text(i, "id")).ToList();
                    var listed = Sheets().Select(Key).ToList();
                    if (!listed.SequenceEqual(devices)) itemsWrong.Add(new { id, listed = listed.Count, devices = devices.Count });
                    // Each sheet: the customer's word beside the warehouse's, and for those who price, the offer against the cap
                    // on one scale for the request, from the server's amounts.
                    var amounts = List(c, "items").SelectMany(i => new[] { Money(i, "capVnd"), Money(Obj(i, "offer"), "offeredVnd"), Money(Obj(i, "credit"), "vnd") }).Where(v => v is > 0).Select(v => v!.Value).ToList();
                    var range = (long)Math.Ceiling((amounts.Count == 0 ? 1 : amounts.Max()) * 1.1);
                    foreach (var sheet in Sheets())
                    {
                        var item = List(c, "items").First(i => Text(i, "id") == Key(sheet));
                        var inspected = Obj(item, "inspection").ValueKind == JsonValueKind.Object;
                        var facts = ((System.Collections.IEnumerable)Property(Property(sheet, "Compare")!, "Facts")!).Cast<object>().ToList();
                        var pin = facts.FirstOrDefault(f => (string)Property(f, "Label")! == "Pin");
                        static string Battery(string v) => v.Length == 0 ? "" : v.All(char.IsAsciiDigit) ? v + "%" : v;
                        if (pin is null || (string)Property(pin, "Declared")! != Battery(Text(Obj(item, "declared"), "battery")) || (string)Property(pin, "Found")! != Battery(Text(Obj(Obj(item, "inspection"), "condition"), "battery")))
                            compareWrong.Add(new { id, item = Key(sheet), pin = pin is null ? null : new { d = Property(pin, "Declared"), f = Property(pin, "Found") } });
                        var ruler = (Control)Property(sheet, "Price")!;
                        var offer = Money(Obj(item, "offer"), "offeredVnd");
                        var cap = Money(item, "capVnd");
                        var credit = Money(Obj(item, "credit"), "vnd");
                        var show = money && (inspected || offer is not null || Obj(item, "credit").ValueKind == JsonValueKind.Object);
                        if (ruler.Visible != show) { priceWrong.Add(new { id, item = Key(sheet), shown = ruler.Visible, show }); continue; }
                        if (!show) continue;
                        var credited = Obj(item, "credit").ValueKind == JsonValueKind.Object;
                        var lead = credited ? credit : offer;
                        var (atOffer, atCap, track) = ((ValueTuple<int, int, int>)Property(ruler, "Marks")!);
                        int Px(long v) => (int)Math.Round(track * Math.Clamp(v / (double)range, 0, 1));
                        var status = (string)Property(ruler, "Status")!;
                        var words = credited || offer is null || cap is null ? true : offer > cap ? status.StartsWith("Vượt trần " + Vnd(offer.Value - cap.Value), StringComparison.Ordinal) : offer == cap ? status.StartsWith("Bằng giá trần", StringComparison.Ordinal) : status.Contains("thấp hơn " + Vnd(cap.Value - offer.Value), StringComparison.Ordinal);
                        if ((long?)Property(ruler, "Offer") != lead || (long?)Property(ruler, "Cap") != cap || (long)Property(ruler, "Range")! != range || !words
                            || (lead is { } l ? Math.Abs(atOffer - Px(l)) > 2 : atOffer != -1) || (cap is { } k ? Math.Abs(atCap - Px(k)) > 2 : atCap != -1))
                            priceWrong.Add(new { id, item = Key(sheet), offer = Property(ruler, "Offer"), want = lead, cap = Property(ruler, "Cap"), wantCap = cap, rangeShown = Property(ruler, "Range"), range, atOffer, atCap, track, status });
                    }
                    var shownItem = (string)Property(page, "ShownItem")!;
                    var device = List(c, "items").FirstOrDefault(i => Text(i, "id") == shownItem);
                    if (device.ValueKind != JsonValueKind.Object) itemsWrong.Add(new { id, shownItem, missing = true });
                    else if (photos.Controls.Count != List(device, "photos").Length) photosWrong.Add(new { id, shownItem, thumbs = photos.Controls.Count, photos = List(device, "photos").Length });
                    // A step written in the page with a note is pressed with the note emptied: it must refuse and send nothing.
                    // Credit sends at once and inspect/quote open a form, so they are not pressed here.
                    if (step is "receive" or "approve" or "return" or "ship" or "resume" or "resolve")
                    {
                        note.Text = "";
                        act.PerformClick();
                        await Settle();
                        pressed.Add(step);
                        if (notice.Text.Length == 0 || !notice.Text.Contains("5 ký tự", StringComparison.Ordinal)) wrong.Add(new { id, step, silentRefusal = notice.Text });
                    }
                    if (role == "warehouse_staff")
                    {
                        var plain = (string)Property(history, "Plain")! + " " + figures.AccessibleName + " " + notice.Text + " " + act.Text;
                        if (plain.Contains('₫') || customerNames.Any(n => name.Text.Contains(n, StringComparison.Ordinal) || identity.Text.Contains(n, StringComparison.Ordinal))) leaks.Add(new { id, name = name.Text });
                    }
                }
            }
            Check($"trade-{role}-every-case-listed", seen.Order().SequenceEqual(cases.Select(c => Text(c, "id")).Order()), new { seen = seen.Count, total = cases.Count });
            Check($"trade-{role}-step-matches-server", wrong.Count == 0, new { wrong });
            Check($"trade-{role}-devices-listed", itemsWrong.Count == 0, new { itemsWrong });
            Check($"trade-{role}-sheets-compare-match-server", compareWrong.Count == 0, new { compareWrong = compareWrong.Take(6) });
            Check($"trade-{role}-prices-match-server", priceWrong.Count == 0, new { priceWrong = priceWrong.Take(6) });
            Check($"trade-{role}-photos-match-device", photosWrong.Count == 0, new { photosWrong });
            Check($"trade-{role}-blocked-press-sends-nothing", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)), new { pressed });
            if (role == "warehouse_staff") Check("trade-warehouse_staff-no-amounts-or-names", leaks.Count == 0, new { leaks });

            // A small laptop and the compact window: the step bar, every chip and every price whole, the sheets inside the
            // desk, and the first device's price in view as the desk opens; on the compact window the case opens over the
            // desk and "← Bàn thu cũ" comes back to the same request.
            var deskCard = Desc(page).Single(c => c.Name == "tradeDeskCard");
            var desk = Desc(page).Single(c => c.Name == "tradeDesk");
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
                var cut = new List<string>();
                var below = new List<string>();
                foreach (var key in queues)
                {
                    Tab(key).PerformClick();
                    await Settle();
                    clipped.AddRange(Chips().Select(Key).Where(k => (bool)Invoke(strip, "Clipped", k)!));
                    foreach (var k in Chips().Select(Key).ToList())
                    {
                        Invoke(strip, "SelectKey", k, true);
                        await Settle();
                        var sheets = Sheets().Cast<Control>().ToList();
                        foreach (var sheet in sheets)
                        {
                            var ruler = (Control)Property(sheet, "Price")!;
                            if (ruler.Visible && (bool)Property(ruler, "Clipped")!) cut.Add(k + " price");
                            if (sheet.Left < 0 || sheet.Right > desk.Width) cut.Add(k + " outside");
                        }
                        if (sheets.FirstOrDefault() is { } top && (Control)Property(top, "Price")! is { Visible: true } price && desk.RectangleToClient(price.RectangleToScreen(price.ClientRectangle)).Bottom > desk.Height) below.Add(k);
                    }
                }
                if (titleCut || tabsCut || clipped.Count > 0 || cut.Count > 0 || below.Count > 0)
                    fitWrong.Add(new { size, titleCut, tabsCut, clipped = clipped.Take(5), cut = cut.Take(5), below = below.Take(5), desk = desk.Size });
            }
            Tab(first).PerformClick();
            await Settle();
            var chosen = Property(strip, "Current") is { } pick ? Key(pick) : "";
            Invoke(strip, "OnKeyDown", new KeyEventArgs(Keys.Enter));
            await Settle();
            var opened = (bool)Property(page, "DetailOpen")! && !deskCard.Visible && act.Visible == (Step(role, byId[chosen]).Length > 0);
            Desc(page).OfType<Button>().Single(b => b.Name == "tradePreviewBack").PerformClick();
            await Settle();
            var back = !(bool)Property(page, "DetailOpen")! && deskCard.Visible && (Property(strip, "Current") is { } kept ? Key(kept) : "") == chosen;
            main.Size = restore;
            await Settle();
            Check($"trade-{role}-desk-fits-small-screens", fitWrong.Count == 0, new { fitWrong });
            Check($"trade-{role}-compact-opens-and-returns", opened && back, new { opened, back, chosen });
        }

        await Walk("owner", ownerMain, cases);
        foreach (var (role, email) in new[] { ("order_staff", "nv01@botzone.local"), ("warehouse_staff", "warehouse@botzone.local") })
        {
            var api = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
            var actor = await api.LoginAsync(email, Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
            Check($"trade-{role}-session", actor.Role == role, new { actor.Role });
            var read = await All(api);
            Check($"trade-{role}-reads-same-cases", read.Select(c => Text(c, "id")).Order().SequenceEqual(cases.Select(c => Text(c, "id")).Order()), new { read = read.Count, total = cases.Count });
            var main = (Form)Create("MainForm", api, actor, false);
            main.Show();
            Fit(main, true);
            try
            {
                await Walk(role, main, read);
                if (role == "warehouse_staff") await InspectionFormChecks(main, read);
            }
            finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The " + role + " window did not close."); }
        }

        // The content team has neither the page nor the read.
        using var contentApi = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
        var content = await contentApi.LoginAsync("content@botzone.local", Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
        var contentMain = (Form)Create("MainForm", contentApi, content, false);
        try
        {
            var refused = false;
            try { await contentApi.GetAsync<JsonElement>("api/admin/data/trade_ins?page=1&pageSize=1"); }
            catch (ApiException ex) when (ex.Code == "FORBIDDEN") { refused = true; }
            Check("trade-content-has-no-page-or-read", !Nav(contentMain, "buttons").Any(x => x.Key == "trade_ins") && refused, new { refused });
        }
        finally { contentMain.Dispose(); try { await contentApi.LogoutAsync(); } catch (ApiException) { } }

        // Optional: an API from before D19 (BOTZONE_OLD_API_URL) must leave the page empty with the reason, never guess.
        if (Environment.GetEnvironmentVariable("BOTZONE_OLD_API_URL") is { Length: > 0 } old)
        {
            using var oldApi = new ApiClient(old);
            var actor = await oldApi.LoginAsync("owner@botzone.local", Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
            var oldMain = (Form)Create("MainForm", oldApi, actor, false);
            oldMain.Show();
            try
            {
                await Call(oldMain, "NavigateAsync", "trade_ins", null);
                var page = (Control)Property(oldMain, "CurrentPage")!;
                await Until(() => (bool)Property(page, "HasLoaded")! || (bool)Property(page, "HasLoadError")!, "Trade-ins did not load on the old API.");
                await Settle();
                var empty = Desc(page).Single(c => c.Name == "tradeEmpty");
                var listed = ((System.Collections.IEnumerable)Property(page, "Cases")!).Cast<object>().Count();
                Check("trade-old-api-shows-update-needed", empty.Visible && (string)Property(empty, "TitleText")! == "Cần cập nhật API cho Thu cũ" && listed == 0, new { listed, empty = Property(empty, "TitleText") });
            }
            finally { oldMain.Close(); await Until(() => oldMain.IsDisposed || !oldMain.Visible, "The old-API window did not close."); }
        }
    }

    // The warehouse's inspection form on a request sent from afar: it cannot record without a photo of how the parcel
    // came, and focus moving onto a choice (as when the button locks while sending) never picks an answer by itself.
    private async Task InspectionFormChecks(Form main, List<JsonElement> read)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        var remote = read.FirstOrDefault(c => Text(c, "state") == "received" && Text(c, "reception_method") == "remote");
        var any = remote.ValueKind == JsonValueKind.Object ? remote : read.FirstOrDefault(c => Text(c, "state") == "received");
        if (any.ValueKind != JsonValueKind.Object) { Check("trade-inspect-fixture-present", false, new { reason = "no received request" }); return; }
        var page = (Control)Property(main, "CurrentPage")!;
        await Call(page, "FocusAsync", Text(any, "id"));
        await Settle();
        var act = Desc(page).OfType<Button>().Single(b => b.Name == "tradeAct");
        var start = requests.Entries.Length;
        main.BeginInvoke(() => act.PerformClick());
        await Until(() => Application.OpenForms.Cast<Form>().Any(f => f.Name == "tradeInspectForm" && f.Visible), "The inspection form did not open.");
        var form = Application.OpenForms.Cast<Form>().Single(f => f.Name == "tradeInspectForm");
        try
        {
            await Settle();
            var submit = Desc(form).OfType<Button>().Single(b => b.Name == "submitInspection");
            var radios = Desc(form).OfType<RadioButton>().Where(r => r.Visible).ToList();
            // Focus handed to every choice in turn, as a disabled button would hand it on: none may become chosen.
            foreach (var radio in radios) { radio.Focus(); await Task.Delay(30); }
            Check("trade-inspect-focus-does-not-choose", radios.All(r => !r.Checked) && !submit.Enabled, new { chosen = radios.Where(r => r.Checked).Select(r => r.Name).ToList(), focused = radios.Count });
            foreach (var key in new[] { "working", "intact", "clear", "B" }) Desc(form).OfType<RadioButton>().First(r => r.Name == "segment_" + key).PerformClick();
            if (Desc(form).OfType<RadioButton>().FirstOrDefault(r => r.Name == "segment_yes" && r.Visible) is { } yes) yes.PerformClick();
            await Settle();
            var notice = Desc(form).Single(c => c.Name == "inspectNotice");
            if (Text(any, "reception_method") == "remote")
                Check("trade-inspect-remote-needs-photo", !submit.Enabled && notice.Text.Contains("ảnh", StringComparison.Ordinal), new { notice = notice.Text });
            else Check("trade-inspect-store-photo-optional", submit.Enabled, new { notice = notice.Text });
            Check("trade-inspect-form-sends-nothing-until-pressed", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase) || e.Path.Contains("media", StringComparison.OrdinalIgnoreCase)));
        }
        finally
        {
            // Closing with answers asks first; this check leaves nothing to keep, so it clears the mark before closing.
            form.GetType().GetField("dirty", Instance)!.SetValue(form, false);
            form.Close();
            await Until(() => form.IsDisposed || !form.Visible, "The inspection form did not close.");
            await Settle();
        }
    }
}
