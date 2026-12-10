using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 06 (D17), read only. Every role opens Sản phẩm & phiên bản on the products read. The queues, the counts and
    // what each model shows are worked out here from the server's rows: the content staff's editor must open on the
    // saved text of each locale with the buttons of its publication state (D17 3A); the other roles read, and only the
    // owner gets the model's sale actions. Nothing is saved: real saves, conflicts and lost replies belong to the clone
    // runs in docs/ux-audit/acceptance/06-products.md.
    private async Task ProductChecks(ApiClient owner, Form ownerMain)
    {
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static JsonElement Locale(JsonElement row, string code) => row.TryGetProperty(code, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;
        static JsonElement[] Versions(JsonElement row) => row.TryGetProperty("variants", out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
        static string Wire(string text) => text.Replace("\r\n", "\n");
        static bool Published(JsonElement l) => Text(l, "status") == "published";
        static bool Complete(JsonElement l) => Text(l, "name").Trim().Length > 0 && Text(l, "description").Trim().Length > 0 && Text(l, "seoTitle").Trim().Length > 0;
        static bool Ready(JsonElement m) => new[] { "vi", "en" }.All(c => Locale(m, c) is var l && l.ValueKind == JsonValueKind.Object && Published(l) && Complete(l));
        static bool Stopped(JsonElement m) => Text(m, "business_status") is "discontinued" or "archived";
        static bool AnyActive(JsonElement m) => Versions(m).Any(v => v.TryGetProperty("active", out var a) && a.ValueKind == JsonValueKind.True);
        static string Queue(JsonElement m) => Stopped(m) ? "stopped" : !Ready(m) ? "content" : Text(m, "business_status") != "active" || !AnyActive(m) ? "launch" : "selling";
        var queues = new[] { "content", "launch", "selling", "stopped" };
        async Task<List<JsonElement>> All(ApiClient api)
        {
            var rows = new List<JsonElement>();
            for (var number = 1; ; number++)
            {
                var page = await api.GetAsync<JsonElement>($"api/admin/data/products?page={number}&pageSize=100");
                var batch = page.GetProperty("rows").EnumerateArray().ToList();
                rows.AddRange(batch);
                if (batch.Count < 100) return rows;
            }
        }

        var models = await All(owner);
        Check("products-read-one-row-per-model", models.Count > 0 && models.Select(m => Text(m, "id")).Distinct().Count() == models.Count, new { models = models.Count });
        // All four queues, a model with two versions, and a draft locale that already holds text (so the draft buttons are walked).
        Check("products-fixtures-present", queues.All(k => models.Any(m => Queue(m) == k)) && models.Any(m => Versions(m).Length >= 2)
            && models.Any(m => new[] { "vi", "en" }.Any(c => Locale(m, c) is var l && l.ValueKind == JsonValueKind.Object && !Published(l) && Text(l, "description").Length > 0)),
            new { queues = models.GroupBy(Queue).ToDictionary(g => g.Key, g => g.Count()), multiVersion = models.Count(m => Versions(m).Length >= 2) });

        async Task Walk(string role, Form main)
        {
            var start = requests.Entries.Length;
            await Call(main, "NavigateAsync", "catalogue", null);
            var page = (Control)Property(main, "CurrentPage")!;
            await Until(() => (bool)Property(page, "HasLoaded")!, "Products did not load for " + role + ".");
            Check($"products-{role}-own-workspace", page.GetType().Name == "ProductsView" && !(bool)Property(page, "HasLoadError")!, new { page = page.GetType().Name });
            var writer = role == "content_staff";
            // D31: every role opens on the whole catalogue as a readiness table, grouped, on the first model that is its own
            // work: the content team on models short of content, the owner on those waiting to open for sale; the others,
            // and anyone with nothing waiting, on the first model listed.
            var own = role switch { "content_staff" => "content", "owner" => "launch", _ => "" };
            var matrix = Desc(page).Single(c => c.Name == "productMatrix");
            object? Current() => Property(matrix, "Current");
            string Key(object row) => (string)Property(row, "Key")!;
            var vi = StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), true);
            static string NameOf(JsonElement m) => Text(Locale(m, "vi"), "name").Trim() is { Length: > 0 } a ? a : Text(Locale(m, "en"), "name").Trim() is { Length: > 0 } b ? b : Text(m, "model_code");
            var sorted = models.OrderBy(m => Array.IndexOf(queues, Queue(m))).ThenBy(NameOf, vi).ToList();
            var expected = own.Length > 0 && models.Any(m => Queue(m) == own) ? sorted.First(m => Queue(m) == own) : sorted[0];
            var opened = Current() is { } first ? Key(first) : "";
            Check($"products-{role}-opens-on-work", Field<string>(page, "state") == "all" && opened == Text(expected, "id") && !(bool)Property(page, "DetailOpen")!,
                new { state = Field<string>(page, "state"), opened, expected = Text(expected, "id"), queue = Queue(expected) });
            RadioButton Group(string key) => Desc(page).OfType<RadioButton>().Single(r => r.Name == "productQueue_" + key && r.Parent?.Name == "productGroups");
            var counts = queues.Prepend("all").Select(k => new { queue = k, shown = (string)Property(Group(k), "CountText")!, want = (k == "all" ? models.Count : models.Count(m => Queue(m) == k)).ToString(CultureInfo.InvariantCulture) }).Where(x => x.shown != x.want).ToList();
            Check($"products-{role}-queue-counts-match-server", counts.Count == 0, new { counts });

            // The table against the server: one row per model, grouped in the order of the work, by name inside a group;
            // each group's count and whether it is this role's work.
            List<object> Rows() => ((System.Collections.IEnumerable)Property(matrix, "Rows")!).Cast<object>().ToList();
            var rows = Rows();
            var groups = ((System.Collections.IEnumerable)Property(matrix, "Groups")!).Cast<object>().Select(g => new { key = (string)Property(g, "Key")!, count = (int)Property(g, "Count")!, mine = (bool)Property(g, "Mine")! }).ToList();
            var wantGroups = queues.Where(k => models.Any(m => Queue(m) == k)).Select(k => new { key = k, count = models.Count(m => Queue(m) == k), mine = k == own }).ToList();
            Check($"products-{role}-matrix-matches-server", rows.Select(Key).SequenceEqual(sorted.Select(m => Text(m, "id"))) && groups.SequenceEqual(wantGroups),
                new { shown = rows.Count, want = sorted.Count, firstWrong = rows.Select(Key).Zip(sorted.Select(m => Text(m, "id"))).Select((x, i) => (x, i)).FirstOrDefault(x => x.x.First != x.x.Second).i, groups, wantGroups });

            // Every cell, worked out here from the server's facts: the word and its mark (done, draft, missing, low, off).
            static int Num(JsonElement row, string key) => row.TryGetProperty(key, out var v) ? v.ValueKind == JsonValueKind.Number ? v.GetInt32() : int.TryParse(v.ValueKind == JsonValueKind.String ? v.GetString() : "", out var n) ? n : 0 : 0;
            static bool Active(JsonElement v) => v.TryGetProperty("active", out var a) && (a.ValueKind == JsonValueKind.True || a.ValueKind == JsonValueKind.String && a.GetString() == "true");
            string N(int n) => n.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
            (string, string, string) Lang(JsonElement m, string code)
            {
                var l = Locale(m, code); var exists = Text(l, "status").Length > 0;
                if (Stopped(m)) return (Published(l) ? "Đã xuất bản" : exists ? "Nháp" : "Chưa có", "Off", "");
                if (!exists) return ("Chưa có", "Missing", "");
                if (!Published(l)) return ("Nháp", "Draft", "");
                if (!Complete(l)) return (Text(l, "description").Trim().Length == 0 ? "Thiếu mô tả" : "Thiếu nội dung", "Missing", "");
                return ("Đã xuất bản", "Done", "");
            }
            (string, string, string) Versioned(JsonElement m)
            {
                var all = Versions(m); var open = all.Count(Active);
                if (Stopped(m)) return (all.Length == 0 ? "Chưa có phiên bản" : $"{N(all.Length)} phiên bản", "Off", "");
                if (all.Length == 0) return ("Chưa có", "Missing", "");
                return ($"{N(all.Length)} phiên bản", open == 0 ? "Missing" : "Done", "");
            }
            (string, string, string) Stock(JsonElement m)
            {
                var left = Versions(m).Where(Active).Sum(v => Num(v, "available"));
                if (Stopped(m) || !Versions(m).Any(Active)) return (left > 0 ? N(left) : "—", "Off", "");
                return left == 0 ? ("0", "Low", "") : (N(left), "Plain", "");
            }
            (string, string, string) Shop(JsonElement m) => Queue(m) switch
            {
                "content" => ("Chờ nội dung", "Plain", writer ? "việc của bạn" : "nhân viên nội dung"),
                "launch" => ("Chờ mở bán", "Plain", role == "owner" ? "việc của bạn" : "chủ cửa hàng"),
                "selling" => ("Đang bán", "Plain", ""),
                _ => (Text(m, "business_status") == "archived" ? "Lưu trữ" : "Ngừng kinh doanh", "Plain", "")
            };
            var cellsWrong = new List<object>();
            foreach (var row in rows)
            {
                var m = models.Single(x => Text(x, "id") == Key(row));
                var shown = ((System.Collections.IEnumerable)Property(row, "Cells")!).Cast<object>().Select(c => ((string)Property(c, "Text")!, Property(c, "Mark")!.ToString()!, (string)Property(c, "Sub")!)).ToList();
                var want = new[] { Lang(m, "vi"), Lang(m, "en"), Versioned(m), Stock(m), Shop(m) };
                for (var i = 0; i < want.Length; i++)
                    if (shown[i].Item1 != want[i].Item1 || shown[i].Item2 != want[i].Item2 || i == 4 && shown[i].Item3 != want[i].Item3)
                        cellsWrong.Add(new { id = Key(row), cell = i, shown = $"{shown[i].Item1} | {shown[i].Item2} | {shown[i].Item3}", want = $"{want[i].Item1} | {want[i].Item2} | {want[i].Item3}" });
            }
            Check($"products-{role}-cells-match-server", cellsWrong.Count == 0 && rows.Count > 0, new { count = cellsWrong.Count, wrong = cellsWrong.Take(6) });
            // Beside each condition's header: how many models still on the way to sale fall short of it.
            var live = models.Where(m => !Stopped(m)).ToList();
            (string, string) Want(Func<JsonElement, (string, string, string)> cell, string word)
            {
                var marks = live.Select(m => cell(m).Item2).ToList(); var missing = marks.Count(x => x == "Missing"); var other = marks.Count(x => x is "Draft" or "Low");
                return (missing + other > 0 ? $"{N(missing + other)} {word}" : "", missing + other == 0 ? "" : missing > 0 ? "Bad" : "Warn");
            }
            var badgeWrong = new[] { ("vi", Want(m => Lang(m, "vi"), "chưa xong")), ("en", Want(m => Lang(m, "en"), "chưa xong")), ("versions", Want(Versioned, "thiếu")), ("stock", Want(Stock, "hết hàng")) }
                .Select(x => (x.Item1, want: x.Item2, shown: (System.Runtime.CompilerServices.ITuple)Invoke(matrix, "Badge", x.Item1)!)).Select(x => new { column = x.Item1, x.want, shown = ((string)x.shown[0]!, x.shown[1]!.ToString()!) })
                .Where(x => x.shown.Item1 != x.want.Item1 || x.want.Item1.Length > 0 && x.shown.Item2 != x.want.Item2).Select(x => new { x.column, want = $"{x.want.Item1} | {x.want.Item2}", shown = $"{x.shown.Item1} | {x.shown.Item2}" }).ToList();
            Check($"products-{role}-badges-match-server", badgeWrong.Count == 0, new { badgeWrong });

            // Each group chip shows exactly that group's models.
            var seen = new Dictionary<string, string>();
            foreach (var key in queues)
            {
                Group(key).Checked = true;
                foreach (var row in Rows()) seen[Key(row)] = key;
            }
            Group("all").Checked = true;
            var misplaced = models.Where(m => seen.GetValueOrDefault(Text(m, "id")) != Queue(m)).Select(m => new { id = Text(m, "id"), shown = seen.GetValueOrDefault(Text(m, "id")), want = Queue(m) }).ToList();
            Check($"products-{role}-every-model-in-its-queue", misplaced.Count == 0 && seen.Count == models.Count && Rows().Count == models.Count, new { seen = seen.Count, total = models.Count, misplaced = misplaced.Take(5) });

            // A small laptop and the compact window: the condition columns stay, side by side inside the table, none
            // narrower than its minimum; no word in a cell is cut, and a count beside a header never runs into the next one.
            var layoutWrong = new List<object>();
            var restore = main.Size;
            foreach (var size in new[] { new Size(1366, 768), new Size(1000, 720) })
            {
                main.Size = size;
                await Settle();
                var columns = ((System.Collections.IEnumerable)Property(matrix, "Columns")!).Cast<object>().Select(c => (key: (string)Property(c, "Key")!, min: (int)Property(c, "Minimum")!))
                    .Where(c => (bool)Invoke(matrix, "ColumnShown", c.key)!).Select(c => (c.key, c.min, place: (Rectangle)Invoke(matrix, "ColumnBounds", c.key)!)).ToList();
                var essential = new[] { "model", "vi", "en", "versions", "shop" }.All(k => columns.Any(c => c.key == k));
                var inside = columns.All(c => c.place.Left >= 0 && c.place.Right <= matrix.ClientSize.Width && c.place.Width >= matrix.LogicalToDeviceUnits(c.min))
                    && columns.Zip(columns.Skip(1)).All(p => p.First.place.Right <= p.Second.place.Left);
                var all = Rows();
                var clipped = Enumerable.Range(0, all.Count).SelectMany(r => Enumerable.Range(0, 5).Where(c => (bool)Invoke(matrix, "Clipped", r, c)!).Select(c => new { id = Key(all[r]), cell = c, text = Invoke(matrix, "DrawnText", r, c) })).ToList();
                var badges = columns.Select(c => (c.key, full: (string)((System.Runtime.CompilerServices.ITuple)Invoke(matrix, "Badge", c.key)!)[0]!, drawn: (string)Invoke(matrix, "FittedBadge", c.key)!)).Where(b => b.full.Length > 0 && b.drawn.Length == 0).Select(b => b.key).ToList();
                // The page title keeps every word: the search and the add button give way first.
                var heading = page.Controls.OfType<Label>().First(l => l.Font.Bold && l.Font.Size >= 20f);
                var titleCut = TextRenderer.MeasureText(heading.Text, heading.Font).Width > heading.Width;
                // A second line may give way on a narrow column, but never the price of a model on sale or an unsaved edit.
                var lostLines = Enumerable.Range(0, all.Count).SelectMany(r => Enumerable.Range(0, 5).Select(c => (r, c, cell: ((System.Collections.IEnumerable)Property(all[r], "Cells")!).Cast<object>().ElementAt(c))))
                    .Where(x => (string)Property(x.cell, "Sub")! is var sub && (sub.Contains('₫') || sub.StartsWith("đang sửa", StringComparison.Ordinal)) && ((string)Invoke(matrix, "DrawnSub", x.r, x.c)!).Length == 0)
                    .Select(x => new { id = Key(all[x.r]), cell = x.c, sub = (string)Property(x.cell, "Sub")! }).ToList();
                if (titleCut || lostLines.Count > 0 || !essential || !inside || clipped.Count > 0 || badges.Count > 0 || matrix.Width < matrix.LogicalToDeviceUnits(560))
                    layoutWrong.Add(new { size, columns = columns.Select(c => new { c.key, c.place.Left, c.place.Width }), clipped = clipped.Take(5), lostBadges = badges, lostLines = lostLines.Take(5), matrix = matrix.Size, title = new { heading.Text, heading.Width, need = TextRenderer.MeasureText(heading.Text, heading.Font).Width } });
            }
            main.Size = restore;
            await Settle();
            Check($"products-{role}-matrix-fits-small-screens", layoutWrong.Count == 0, new { layoutWrong });

            Button B(string name) => Desc(page).OfType<Button>().Single(b => b.Name == name);
            // The add-model button exists only on the owner's page.
            bool Shown(string name) => Desc(page).OfType<Button>().FirstOrDefault(b => b.Name == name) is { Visible: true };
            TextBox Box(string name) => Desc(page).OfType<TextBox>().Single(b => b.Name == name);
            Label Read(string name) => Desc(page).OfType<Label>().Single(b => b.Name == name);
            RadioButton Segment(string key) => Desc(page).OfType<RadioButton>().Single(r => r.Name == "segment_" + key && r.Parent?.Name == "productLocale");
            var versionsTable = Desc(page).OfType<DataGridView>().Single(g => g.Name == "productVersions");
            string[] writes = ["productSave", "productPublish", "productUnpublish", "productRevert", "productConfirmUnpublish", "productKeepMine", "productTakeTheirs"];
            string[] sales = ["productAdd", "productAddVersion", "productLaunch", "productStatus", "productCompat", "productPrice"];
            var prefillWrong = new List<object>();
            var buttonsWrong = new List<object>();
            var readWrong = new List<object>();
            foreach (var m in models)
            {
                var id = Text(m, "id");
                await (Task)Invoke(page, "FocusAsync", id)!;
                if (versionsTable.Rows.Count != Versions(m).Length) readWrong.Add(new { id, versions = versionsTable.Rows.Count, want = Versions(m).Length });
                foreach (var code in new[] { "vi", "en" })
                {
                    Segment(code).Checked = true;
                    var saved = Locale(m, code);
                    string name = Text(saved, "name"), description = Text(saved, "description"), seo = Text(saved, "seoTitle");
                    if (writer)
                    {
                        // D17 F06: the editor opens on what is saved, never empty over saved text.
                        if (Box("productName").Text != name || Wire(Box("productDescription").Text) != Wire(description) || Box("productSeo").Text != seo)
                            prefillWrong.Add(new { id, code, name = Box("productName").Text, want = name });
                        // D17 3A: a published locale updates the page or goes back to draft; a draft saves or publishes.
                        var published = Published(saved);
                        var save = B("productSave");
                        var right = save.Visible && !save.Enabled && save.Text == (published ? "Cập nhật trang bán" : "Lưu nháp")
                            && B("productPublish").Visible == !published && B("productUnpublish").Visible == published && !B("productRevert").Visible
                            && sales.All(s => !Shown(s));
                        if (!right) buttonsWrong.Add(new { id, code, published, save = save.Text, saveEnabled = save.Enabled, publish = B("productPublish").Visible, unpublish = B("productUnpublish").Visible });
                        // Wide page: the other language beside the editor, with its saved text, on the same rows.
                        var other = Locale(m, code == "vi" ? "en" : "vi");
                        var twin = Desc(page).OfType<TextBox>().Single(b => b.Name == "productTwinName");
                        if (!(bool)Property(page, "SideBySide")! || twin.Text != Text(other, "name") || Wire(Desc(page).OfType<TextBox>().Single(b => b.Name == "productTwinDescription").Text) != Wire(Text(other, "description"))
                            || twin.Parent!.Top != Box("productName").Parent!.Top || twin.Parent.Left == Box("productName").Parent!.Left || twin.Parent.Bounds.IntersectsWith(Box("productName").Parent!.Bounds))
                            prefillWrong.Add(new { id, code, twin = twin.Text, want = Text(other, "name"), sideBySide = Property(page, "SideBySide") });
                    }
                    else
                    {
                        var shownName = Read("productNameText").Text;
                        var shownDescription = Wire(Read("productDescriptionText").Text);
                        if (shownName != (name.Length > 0 ? name : "Chưa có") || shownDescription != (description.Trim().Length > 0 ? Wire(description) : "Chưa có mô tả")
                            || new[] { "productName", "productDescription", "productSeo" }.Any(n => Box(n).Visible))
                            readWrong.Add(new { id, code, shownName, want = name });
                        var other = Locale(m, code == "vi" ? "en" : "vi");
                        var twinName = Read("productTwinNameText");
                        if (!(bool)Property(page, "SideBySide")! || twinName.Text != (Text(other, "name").Length > 0 ? Text(other, "name") : "Chưa có") || twinName.Top != Read("productNameText").Top)
                            readWrong.Add(new { id, code, twin = twinName.Text, want = Text(other, "name"), sideBySide = Property(page, "SideBySide") });
                        var launch = role == "owner" && Text(m, "business_status") == "draft" && Ready(m) && AnyActive(m);
                        var right = writes.All(w => !B(w).Visible)
                            && B("productLaunch").Visible == launch
                            && B("productAddVersion").Visible == (role == "owner" && !Stopped(m))
                            && B("productStatus").Visible == (role == "owner")
                            && B("productPrice").Visible == (role == "owner" && Versions(m).Length > 0)
                            && B("productInventory").Visible == (role is "owner" or "warehouse_staff" && Versions(m).Length > 0);
                        if (!right) buttonsWrong.Add(new { id, code, launch = B("productLaunch").Visible, wantLaunch = launch, add = B("productAddVersion").Visible, price = B("productPrice").Visible, inventory = B("productInventory").Visible });
                    }
                }
            }
            // Opening a model shows its own page; Esc (Back) returns to the catalogue on the same model.
            var last = Text(models[^1], "id");
            var detail = (bool)Property(page, "DetailOpen")! && Desc(page).Single(c => c.Name == "productPreview").Visible && !matrix.Visible;
            Invoke(page, "Back");
            await Settle();
            var back = !(bool)Property(page, "DetailOpen")! && matrix.Visible && Current() is { } chosen && Key(chosen) == last;
            Check($"products-{role}-opens-model-page", detail && back, new { detail, back });
            if (writer)
            {
                // On a small laptop the three fields stay in view together without scrolling, side by side or not.
                var fitWrong = new List<object>();
                var restoreSize = main.Size;
                foreach (var size in new[] { new Size(1366, 768), new Size(1000, 720) })
                {
                    main.Size = size;
                    await (Task)Invoke(page, "FocusAsync", Text(sorted.First(x => Queue(x) == "content"), "id"))!;
                    await Settle();
                    var facts = (Control)Property(Desc(page).Single(c => c.Name == "productPreview"), "Facts")!;
                    var frames = new[] { "productName", "productDescription", "productSeo" }.Select(n => Box(n).Parent!).Select(f => facts.RectangleToClient(f.Parent!.RectangleToScreen(f.Bounds))).ToList();
                    if (frames.Any(f => f.Top < 0 || f.Bottom > facts.Height)) fitWrong.Add(new { size, frames, facts = facts.Height, sideBySide = Property(page, "SideBySide") });
                    Invoke(page, "Back");
                }
                main.Size = restoreSize;
                await Settle();
                Check($"products-{role}-fields-in-view-small-screens", fitWrong.Count == 0, new { fitWrong });
            }
            if (writer) Check($"products-{role}-editor-opens-on-saved-text", prefillWrong.Count == 0, new { wrong = prefillWrong.Take(5), count = prefillWrong.Count });
            else Check($"products-{role}-reads-saved-text", readWrong.Count == 0, new { wrong = readWrong.Take(5), count = readWrong.Count });
            Check($"products-{role}-buttons-follow-state", buttonsWrong.Count == 0, new { wrong = buttonsWrong.Take(5), count = buttonsWrong.Count });
            Check($"products-{role}-add-model-owner-only", Shown("productAdd") == (role == "owner"));
            Check($"products-{role}-walk-sends-nothing", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));
            await Foreground(main);
            await Capture(main, "products-" + role);
        }

        await Walk("owner", ownerMain);
        foreach (var (role, email) in new[] { ("content_staff", "content@botzone.local"), ("order_staff", "nv01@botzone.local"), ("warehouse_staff", "warehouse@botzone.local") })
        {
            var api = new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080");
            var actor = await api.LoginAsync(email, Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026");
            Check($"products-{role}-session", actor.Role == role, new { actor.Role });
            var read = await All(api);
            Check($"products-{role}-reads-same-models", read.Select(m => Text(m, "id")).Order().SequenceEqual(models.Select(m => Text(m, "id")).Order()), new { read = read.Count, total = models.Count });
            var main = (Form)Create("MainForm", api, actor, false);
            main.Show();
            Fit(main, true);
            try { await Walk(role, main); }
            finally { main.Close(); await Until(() => main.IsDisposed || !main.Visible, "The " + role + " window did not close."); }
        }
    }
}
