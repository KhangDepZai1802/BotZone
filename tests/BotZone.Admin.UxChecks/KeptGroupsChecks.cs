using System.Collections;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Kept-modules review, batch 3 (D107), read only: module 05 (categories: what customers see on the web, unnamed chips,
    // the change under its row) and module 08 (suppliers: directory, file, change with every field in view). Every figure
    // is computed again from the raw API rows and compared; editors are typed into and cancelled, nothing is saved.
    private async Task KeptGroupsChecks(ApiClient api, Form main)
    {
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString()) : "";
        static int I(JsonElement row, string key) => int.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        static bool Active(JsonElement row) => !Text(row, "active").Equals("false", StringComparison.OrdinalIgnoreCase);
        static IEnumerable<JsonElement> Arr(JsonElement row, string key) => row.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : [];
        static int Logical(Control c, int px) => (int)Math.Round(px * 96f / Math.Max(96, c.DeviceDpi));
        static Rectangle In(Control root, Control c) => root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        var kit = admin.GetType("BotZone.Admin.WinForms.Kit")!;
        string N(long v) => (string)kit.GetMethod("N", Static, [typeof(decimal)])!.Invoke(null, [(decimal)v])!;
        string Day(DateTimeOffset d) => (string)kit.GetMethods(Static).First(m => m.Name == "Day" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(DateTimeOffset?)).Invoke(null, [(DateTimeOffset?)d])!;
        var categoriesType = admin.GetType("BotZone.Admin.WinForms.CategoriesView")!;
        var suppliersType = admin.GetType("BotZone.Admin.WinForms.SuppliersView")!;
        object? StaticCall(Type t, string name, params object?[] args) => t.GetMethods(Static).First(m => m.Name == name && m.GetParameters().Length == args.Length && (args.Length == 0 || m.GetParameters()[0].ParameterType == (args[0]?.GetType() ?? typeof(string)))).Invoke(null, args);
        object? Do(object target, string name, params object?[] args) => target.GetType().GetMethods(Instance).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        async Task<Control> Open(Form form, string key, string type)
        {
            await Call(form, "NavigateAsync", key, null);
            await Until(() => Property(form, "CurrentPage") is Control p && p.GetType().Name == type && Idle(p), key + " did not load.");
            await Settle(); return (Control)Property(form, "CurrentPage")!;
        }
        void SetSize(Form form, string size)
        {
            Fit(form, size != "compact");
            if (size == "mid") form.Size = new Size(Math.Min(1366, Screen.FromControl(form).WorkingArea.Width), Math.Min(768, Screen.FromControl(form).WorkingArea.Height));
        }
        // A label that does not ellipsize must be tall and wide enough for its whole text at its width.
        List<string> Clipped(Control root)
        {
            var bad = new List<string>();
            foreach (var l in Desc(root).OfType<Label>().Where(l => l.Visible && l.Text.Length > 0 && !l.AutoEllipsis && l.Width > 0 && IsShown(l)))
            {
                var need = TextRenderer.MeasureText(l.Text, l.Font, new Size(l.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
                if (need.Height > l.Height + 2 || (l.Text.IndexOf(' ') < 0 && need.Width > l.Width + 2)) bad.Add($"{l.Name}:{l.Text[..Math.Min(40, l.Text.Length)]} ({l.Width}x{l.Height} need {need.Width}x{need.Height})");
            }
            return bad;
        }
        static bool IsShown(Control c) { for (var x = c; x is not null; x = x.Parent) if (!x.Visible) return false; return true; }
        var start = requests.Entries.Count();

        // ═══ 05 · Nhóm sản phẩm ═══
        var catRows = new List<JsonElement>();
        for (var p = 1; p <= 10; p++) { var d = await api.GetAsync<JsonElement>($"api/admin/data/categories?q=&page={p}&pageSize=100"); catRows.AddRange(Arr(d, "rows").Select(r => r.Clone())); if (p * 100 >= I(d, "totalCount")) break; }
        var productRows = new List<JsonElement>();
        for (var p = 1; p <= 20; p++) { var d = await api.GetAsync<JsonElement>($"api/admin/data/products?q=&page={p}&pageSize=100"); productRows.AddRange(Arr(d, "rows").Select(r => r.Clone())); if (p * 100 >= I(d, "totalCount")) break; }
        var cats = catRows.Select(r => (Id: Text(r, "id"), Code: Text(r, "code"), Slug: Text(r, "slug"), Vi: Text(r, "name_vi") is { Length: > 0 } v ? v : Text(r, "nameVi"), En: Text(r, "name_en") is { Length: > 0 } e ? e : Text(r, "nameEn"), Active: Active(r)))
            .OrderBy(c => c.Code, StringComparer.Ordinal).ToList();
        // The unnamed rule as stated in D128: empty, or exactly the path, or exactly the code.
        static bool Bare(string name, string slug, string code) => name.Trim().Length == 0 || name.Trim() == slug.Trim() || name.Trim() == code.Trim();
        var unnamedVi = cats.Where(c => Bare(c.Vi, c.Slug, c.Code)).Select(c => c.Code).ToList();
        var unnamedAny = cats.Where(c => Bare(c.Vi, c.Slug, c.Code) || Bare(c.En, c.Slug, c.Code)).Select(c => c.Code).ToList();
        Check("groups-server-has-categories", cats.Count > 0 && productRows.Count > 0, new { cats = cats.Count, products = productRows.Count });
        Check("groups-unnamed-helper", !(bool)StaticCall(categoriesType, "Unnamed", "iPhone", "iphone", "IPHONE")! && (bool)StaticCall(categoriesType, "Unnamed", "iphone", "iphone", "IPHONE")!
            && (bool)StaticCall(categoriesType, "Unnamed", " IPHONE ", "iphone", "IPHONE")! && (bool)StaticCall(categoriesType, "Unnamed", "  ", "iphone", "IPHONE")! && !(bool)StaticCall(categoriesType, "Unnamed", "Iphone", "iphone", "IPHONE")!);
        // The product mix on made-up products: on the clone every product on sale is published in Vietnamese, so a mix that
        // ignored the language or the publication would still match the real data.
        {
            var modelType = categoriesType.GetNestedType("Model", Static | Instance)!;
            var made = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(modelType))!;
            foreach (var (id, status, vi, en) in new[] { ("a", "active", true, false), ("b", "active", false, true), ("c", "draft", true, true), ("d", "archived", false, false), ("e", "active", true, true) })
                made.Add(Activator.CreateInstance(modelType, id, id, id == "e" ? "OTHER" : "X", status, vi, en));
            string MixText(bool active, string lang) { var m = categoriesType.GetMethod("MixOf", Static)!.Invoke(null, [active, "X", made, lang])!; return $"{Property(m, "OnWeb")}/{Property(m, "Hidden")}/{Property(m, "Draft")}/{Property(m, "Archived")}"; }
            Check("groups-mix-helper", MixText(true, "vi") == "1/1/1/1" && MixText(true, "en") == "1/1/1/1" && MixText(false, "vi") == "0/2/1/1", new { vi = MixText(true, "vi"), en = MixText(true, "en"), stopped = MixText(false, "vi") });
        }
        (int Web, int Hidden, int Draft, int Archived) MixOf((string Id, string Code, string Slug, string Vi, string En, bool Active) c, string lang)
        {
            int web = 0, hidden = 0, draft = 0, archived = 0;
            foreach (var m in productRows.Where(m => Text(m, "category_code") == c.Code))
                switch (Text(m, "business_status"))
                {
                    case "active": if (c.Active && m.TryGetProperty(lang, out var t) && t.ValueKind == JsonValueKind.Object && Text(t, "status") == "published") web++; else hidden++; break;
                    case "draft": draft++; break;
                    default: archived++; break;
                }
            return (web, hidden, draft, archived);
        }

        foreach (var size in new[] { "wide", "mid", "compact" })
        {
            SetSize(main, size); await Foreground(main);
            var page = await Open(main, "categories", "CategoriesView");
            var board = (Control)Property(page, "Board")!; var shelf = (Control)Property(page, "Shelf")!; var filters = (Control)Property(page, "Filters")!;
            var list = ((IEnumerable)Property(page, "Categories")!).Cast<object>().ToList();
            if (size == "wide")
            {
                Check("groups-page-matches-server", list.Select(c => $"{Property(c, "Code")}|{Property(c, "Slug")}|{Property(c, "NameVi")}|{Property(c, "NameEn")}|{Property(c, "Active")}")
                    .SequenceEqual(cats.Select(c => $"{c.Code}|{c.Slug}|{c.Vi}|{c.En}|{c.Active}")), list.Count);
                // Status line counts the unnamed chips customers actually see (active categories, Vietnamese).
                var status = Field<Label>(page, "Status").Text; var seen = cats.Count(c => c.Active && unnamedVi.Contains(c.Code));
                Check("groups-status-counts-unnamed", status.StartsWith($"{cats.Count} nhóm · {cats.Count(c => c.Active)} đang hiện", StringComparison.Ordinal) && (seen == 0 ? !status.Contains("chưa có tên") : status.Contains($"{seen} nút trên web chưa có tên tiếng Việt")), status);
                // Filter counts and what each filter keeps.
                var segs = ((IEnumerable)Property(filters, "Items")!).Cast<object>().ToDictionary(s => (string)Property(s, "Key")!, s => (string)Property(s, "CountText")!);
                var expectCounts = new Dictionary<string, int> { ["all"] = cats.Count, ["unnamed"] = unnamedAny.Count, ["shown"] = cats.Count(c => c.Active), ["stopped"] = cats.Count(c => !c.Active) };
                Check("groups-filter-counts", expectCounts.All(kv => segs.TryGetValue(kv.Key, out var t) && t.Contains(N(kv.Value))), new { segs, expectCounts });
                var kept = new Dictionary<string, List<string>>();
                foreach (var key in new[] { "unnamed", "shown", "stopped", "all" })
                {
                    Do(filters, "Select", key, true); await Settle();
                    kept[key] = Desc(page).Where(c => c.GetType().Name == "CategoryRow" && c.Visible).OrderBy(c => c.Top).Select(c => (string)Property(Property(c, "Category")!, "Code")!).ToList();
                }
                Check("groups-filter-rows", kept["unnamed"].SequenceEqual(unnamedAny) && kept["shown"].SequenceEqual(cats.Where(c => c.Active).Select(c => c.Code)) && kept["stopped"].SequenceEqual(cats.Where(c => !c.Active).Select(c => c.Code)) && kept["all"].SequenceEqual(cats.Select(c => c.Code)), kept);
                // The shelf: active categories in code order, with the names the web shows and the unnamed ones marked, in both languages.
                foreach (var lang in new[] { "vi", "en" })
                {
                    Do(Property(shelf, "Languages")!, "Select", lang, true); await Settle(); shelf.Refresh();
                    var chips = ((IEnumerable)Property(shelf, "Shown")!).Cast<object>().Select(t => (Name: (string)t.GetType().GetField("Item1")!.GetValue(t)!, Unnamed: (bool)t.GetType().GetField("Item2")!.GetValue(t)!)).ToList();
                    var expect = cats.Where(c => c.Active).Select(c => (Name: lang == "en" ? c.En : c.Vi, Unnamed: Bare(lang == "en" ? c.En : c.Vi, c.Slug, c.Code))).ToList();
                    Check("groups-shelf-chips-" + lang, chips.SequenceEqual(expect), new { chips, expect });
                    var notes = ((IEnumerable<string>)Property(shelf, "Notes")!).ToList(); var bare = expect.Count(x => x.Unnamed);
                    Check("groups-shelf-note-" + lang, bare == 0 || notes.Any(n => n.Contains(N(bare)) && n.Contains(lang == "en" ? "tiếng Anh" : "tiếng Việt")), notes);
                    if (lang == "vi") await Capture(main, "groups-05-wide");
                }
                Do(Property(shelf, "Languages")!, "Select", "vi", true); await Settle();
                // What the products do on the web, per category, recomputed from the products read.
                var mixBad = new List<string>();
                foreach (var c in list)
                {
                    var code = (string)Property(c, "Code")!; var saved = cats.Single(x => x.Code == code);
                    var mix = Do(page, "MixFor", c, "vi")!; var got = ((int)Property(mix, "OnWeb")!, (int)Property(mix, "Hidden")!, (int)Property(mix, "Draft")!, (int)Property(mix, "Archived")!);
                    if (got != MixOf(saved, "vi")) mixBad.Add($"{code}: {got} vs {MixOf(saved, "vi")}");
                }
                Check("groups-product-mix", mixBad.Count == 0, mixBad);
            }

            // Layout: wide rows at ≥ 860 logical, rows stacked without overlap, everything inside the board.
            var rowsShown = Desc(page).Where(c => c.GetType().Name == "CategoryRow" && c.Visible).OrderBy(c => c.Top).ToList();
            var wide = Logical(page, board.Width) >= 860;
            var overlaps = rowsShown.Zip(rowsShown.Skip(1)).Where(x => x.First.Bottom > x.Second.Top).Select(x => x.First.Name).ToList();
            Check("groups-layout-" + size, (bool)Property(page, "Wide")! == wide && rowsShown.All(r => (bool)Property(r, "Wide")! == wide) && overlaps.Count == 0 && rowsShown.All(r => r.Right <= board.Width) && shelf.Bottom <= filters.Top && filters.Bottom <= rowsShown[0].Top,
                new { width = Logical(page, board.Width), wide, overlaps });
            Check("groups-shelf-compact-" + size, (bool)Property(shelf, "Compact")! == (Logical(page, board.Height) < 600), new { h = Logical(page, board.Height) });
            Check("groups-first-focus-row-" + size, page.GetType().GetProperty("FirstFocus", Instance)!.GetValue(page) is Control ff && ff.GetType().Name == "CategoryRow");

            // The editor opens right under its row, says what the web shows and blocks what the server refuses.
            var iphone = cats.FirstOrDefault(c => c.Code == "IPHONE"); if (iphone.Id is null) iphone = cats.First(c => c.Active);
            await Call(page, "FocusAsync", iphone.Id); await Settle();
            var editor = (Control)Property(page, "Editor")!; var row = Desc(page).First(c => c.Name == "category_" + iphone.Code);
            Check("groups-editor-under-row-" + size, editor.Visible && editor.Top >= row.Bottom && editor.Top - row.Bottom <= page.LogicalToDeviceUnits(12) && (string)Property(page, "Selected")! == iphone.Id, new { row = row.Bounds, editor = editor.Bounds });
            Check("groups-editor-carries-saved-" + size, (string)Property(editor, "NameVi")! == iphone.Vi && (string)Property(editor, "NameEn")! == iphone.En && (string)Property(editor, "Code")! == iphone.Code && (string)Property(editor, "Slug")! == iphone.Slug
                && (string)Property(editor, "GateText")! == "Chưa đổi gì để lưu." && !((Button)Property(editor, "SaveButton")!).Enabled);
            if (Bare(iphone.Vi, iphone.Slug, iphone.Code)) Check("groups-editor-hint-unnamed-" + size, ((string)Property(editor, "ViHint")!).Contains("trùng đường dẫn") && (Color)Property(editor, "ViHintColor")! == (Color)admin.GetType("BotZone.Admin.WinForms.Ui")!.GetField("Danger", Static)!.GetValue(null)!, Property(editor, "ViHint"));
            var models = (Control)Property(editor, "ModelList")!;
            var expectModels = productRows.Count(m => Text(m, "category_code") == iphone.Code);
            var listed = ((IEnumerable)Field<object>(models, "items")).Cast<object>().Count() + (int)Property(models, "More")!;
            Check("groups-editor-models-" + size, listed == expectModels, new { listed, expectModels });
            // Stopping says what goes off the web, counted from the products read, and the save button says it too.
            Do(page, "Pick", false); await Settle();
            var selling = productRows.Where(m => Text(m, "category_code") == iphone.Code && Text(m, "business_status") == "active").ToList();
            var published = selling.Count(m => m.TryGetProperty("vi", out var t) && t.ValueKind == JsonValueKind.Object && Text(t, "status") == "published");
            var impact = (string)Property(editor, "ImpactText")!;
            Check("groups-stop-impact-" + size, impact.StartsWith("Ngừng nhóm", StringComparison.Ordinal) && (selling.Count == 0 || impact.Contains($"{N(selling.Count)} sản phẩm đang bán trong nhóm ({N(published)} đang có trên web)")) && impact.Contains("Menu đầu trang") == new[] { "IPHONE", "MAC", "IPAD" }.Contains(iphone.Code)
                && ((Button)Property(editor, "SaveButton")!).Text == "Lưu và ngừng nhóm" && ((string)Property(editor, "ChangesText")!).Contains("Ngừng hiện trên web"), impact);
            // The live preview: the chip on the shelf shows the typed name, no longer marked.
            // (The shelf may be scrolled out of view here, so its list is read from what it draws from: the page's chips.)
            var viBox = (TextBox)Property(editor, "NameViBox")!; viBox.Text = "iPhone thử"; await Settle();
            Do(page, "Pick", true); await Settle();
            var chipList = ((IEnumerable)Do(page, "Chips", "vi")!).Cast<object>().Select(t => (Name: (string)t.GetType().GetField("Item2")!.GetValue(t)!, Unnamed: (bool)t.GetType().GetField("Item3")!.GetValue(t)!, Preview: (bool)t.GetType().GetField("Item4")!.GetValue(t)!)).ToList();
            var shown = chipList.Select(c => c.Name).ToList();
            var previewTuple = Property(Property(editor, "Preview")!, "Shown")!;
            Check("groups-live-preview-" + size, chipList.Any(c => c.Name == "iPhone thử" && c.Preview && !c.Unnamed) && chipList.Count(c => c.Preview) == 1 && (string)previewTuple.GetType().GetField("Item1")!.GetValue(previewTuple)! == "iPhone thử" && !(bool)previewTuple.GetType().GetField("Item2")!.GetValue(previewTuple)!
                && ((Button)Property(editor, "SaveButton")!).Enabled && ((Button)Property(editor, "SaveButton")!).Text == "Lưu thay đổi", shown);
            // Refusals the server would give, shown on the field: empty name, a code or path another category has, a bad path.
            viBox.Text = " "; var codeBox = (TextBox)Property(editor, "CodeBox")!; var slugBox = (TextBox)Property(editor, "SlugBox")!;
            var other = cats.First(c => c.Id != iphone.Id); codeBox.Text = other.Code.ToLowerInvariant(); slugBox.Text = "Bad Slug"; await Settle();
            Check("groups-gate-" + size, ((string)Property(editor, "ViHint")!).StartsWith("Nhập tên tiếng Việt") && ((string)Property(editor, "CodeHint")!).Contains($"Mã {other.Code} đang là của nhóm") && ((string)Property(editor, "SlugHint")!).StartsWith("Đường dẫn chỉ gồm")
                && (string)Property(editor, "GateText")! == "Sửa các ô báo đỏ để lưu." && !((Button)Property(editor, "SaveButton")!).Enabled, new { vi = Property(editor, "ViHint"), code = Property(editor, "CodeHint"), slug = Property(editor, "SlugHint") });
            // One refusal alone still closes the save: names and code back as saved, only the path taken by another category.
            viBox.Text = iphone.Vi; slugBox.Text = other.Slug; codeBox.Text = iphone.Code; await Settle();
            Check("groups-slug-taken-" + size, ((string)Property(editor, "SlugHint")!).Contains($"Đường dẫn {other.Slug} đang là của nhóm") && (string)Property(editor, "GateText")! == "Sửa các ô báo đỏ để lưu." && !((Button)Property(editor, "SaveButton")!).Enabled, Property(editor, "SlugHint"));
            slugBox.Text = iphone.Slug; viBox.Text = iphone.Vi; await Settle();
            Check("groups-no-label-clipped-editor-" + size, Clipped(editor) is var clip && clip.Count == 0, Clipped(editor));
            Check("groups-editor-inside-" + size, editor.Left >= 0 && editor.Right <= board.Width, new { editor = editor.Bounds, board = board.Width });
            Do(page, "Pick", false); board.GetType().GetMethod("Reveal", Instance)!.Invoke(board, [(Control)Property(editor, "SaveButton")!]); await Settle();
            if (size != "wide") await Capture(main, "groups-05-stop-" + size);
            Do(page, "Cancel"); await Settle();
            Check("groups-cancel-closes-" + size, !editor.Visible && Property(page, "Editing") is null);

            // A new category opens at the top, fills the path from the code and names its button.
            Do(page, "OpenNew"); await Settle();
            var firstRow = Desc(page).Where(c => c.GetType().Name == "CategoryRow" && c.Visible).OrderBy(c => c.Top).First();
            codeBox.Text = "audio tv"; await Settle();
            Check("groups-new-category-" + size, editor.Visible && editor.Bottom <= firstRow.Top && (string)Property(editor, "Slug")! == "audio-tv" && ((Button)Property(editor, "SaveButton")!).Text == "Tạo nhóm"
                && (string)Property(editor, "GateText")! == "Sửa các ô báo đỏ để lưu." && ((string)Property(editor, "ImpactText")!).StartsWith("Nhóm mới"), new { slug = Property(editor, "Slug"), gate = Property(editor, "GateText") });
            Check("groups-no-label-clipped-new-" + size, Clipped(editor).Count == 0, Clipped(editor));
            codeBox.Text = ""; await Settle(); Do(page, "Cancel"); await Settle();
        }

        // ═══ 08 · Nhà cung cấp ═══
        var supRows = new List<JsonElement>();
        for (var p = 1; p <= 10; p++) { var d = await api.GetAsync<JsonElement>($"api/admin/data/suppliers?q=&page={p}&pageSize=100"); supRows.AddRange(Arr(d, "rows").Select(r => r.Clone())); if (p * 100 >= I(d, "totalCount")) break; }
        var poRows = new List<JsonElement>();
        for (var p = 1; p <= 20; p++) { var d = await api.GetAsync<JsonElement>($"api/admin/data/purchases?q=&page={p}&pageSize=100"); poRows.AddRange(Arr(d, "rows").Select(r => r.Clone())); if (p * 100 >= I(d, "totalCount")) break; }
        var sups = supRows.Select(r => (Id: Text(r, "id"), Code: Text(r, "code"), Name: Text(r, "name"), Contact: Text(r, "contact"), Active: Active(r))).ToList();
        var busy = sups.Where(s => s.Active).OrderByDescending(s => poRows.Count(o => Text(o, "supplier_code") == s.Code)).First();
        var stopped = sups.FirstOrDefault(s => !s.Active);
        var mine = poRows.Where(o => Text(o, "supplier_code") == busy.Code).ToList();
        static int Remaining(JsonElement o) => Arr(o, "lines").Sum(l => I(l, "remaining"));
        var drafts = mine.Where(o => Text(o, "status") == "draft").ToList();
        var receiving = mine.Where(o => Text(o, "status") is "approved" or "part_received" && Text(o, "approved_by").Length > 0 && Remaining(o) > 0).ToList();
        var unclosed = mine.Where(o => Text(o, "status") is "approved" or "part_received" && Arr(o, "lines").Any() && Remaining(o) == 0).ToList();
        var open = mine.Where(o => Text(o, "status") is "draft" or "approved" or "part_received").ToList();
        var nowVn = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)); var monthStart = new DateTimeOffset(new DateTime(nowVn.Year, nowVn.Month, 1).AddMonths(-11), TimeSpan.FromHours(7));
        var receipts = mine.SelectMany(o => Arr(o, "receipts")).Select(r => (At: DateTimeOffset.TryParse(Text(r, "at"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : (DateTimeOffset?)null, Qty: Arr(r, "lines").Sum(l => I(l, "qty")))).ToList();
        var units12 = receipts.Where(r => r.At is { } at && at >= monthStart).Sum(r => r.Qty);
        var lastReceipt = receipts.Where(r => r.At is not null).Select(r => r.At!.Value).DefaultIfEmpty().Max();
        Check("vendors-server-has-data", sups.Count > 0 && mine.Count > 0, new { sups = sups.Count, orders = mine.Count });
        var contact = (IEnumerable)StaticCall(suppliersType, "ContactLines", "kho@ncc.vn\n0901 234 567; www.ncc.vn · gọi buổi chiều")!;
        var labels = contact.Cast<object>().Select(t => (string)t.GetType().GetField("Item1")!.GetValue(t)!).ToList();
        Check("vendors-contact-lines", labels.SequenceEqual(["Email", "Điện thoại", "Web", "Ghi chú"]), labels);
        Check("vendors-code-rule", (string?)StaticCall(suppliersType, "CodeProblem", "x", "", Activator.CreateInstance(typeof(List<>).MakeGenericType(suppliersType.GetNestedType("Supplier", Static | Instance)!))) == "Mã nhà cung cấp cần từ 2 đến 40 ký tự."
            && (string)StaticCall(suppliersType, "Normal", " demo-x ")! == "DEMO-X");

        // Months on a made-up order: the clone has receipts only in the last two months and none just after midnight on the
        // first of a month, so a window one month short or a month counted in UTC would still match the real data.
        {
            var po = admin.GetType("BotZone.Admin.WinForms.PurchaseOrder")!;
            var json = JsonDocument.Parse("""{"id":"t","code":"PO-T","status":"received","supplier_code":"T","lines":[],"receipts":[{"id":"r1","at":"2026-01-01T00:30:00+07:00","lines":[{"qty":2}]},{"id":"r2","at":"2026-12-01T01:00:00+07:00","lines":[{"qty":3}]},{"id":"r3","at":"2025-12-31T23:30:00+07:00","lines":[{"qty":5}]}]}""").RootElement.Clone();
            var order = Activator.CreateInstance(po, Instance, null, [json], null)!;
            var orders = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(po))!; orders.Add(order);
            var ledger = Activator.CreateInstance(suppliersType.GetNestedType("Ledger", Static | Instance)!, Instance, null, [orders, true], null)!;
            var at = new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.FromHours(7)).ToUniversalTime(); // the page passes UtcNow
            var shown = ((IEnumerable)Do(ledger, "Months", at)!).Cast<object>().Select(t => (Month: (DateTime)t.GetType().GetField("Item1")!.GetValue(t)!, Units: (int)t.GetType().GetField("Item2")!.GetValue(t)!)).ToList();
            Check("vendors-months-helper", shown.Count == 12 && shown[0] == (new DateTime(2026, 1, 1), 2) && shown[11] == (new DateTime(2026, 12, 1), 3) && shown.Sum(m => m.Units) == 5, shown.Select(m => $"{m.Month:yyyy-MM}:{m.Units}"));
        }
        // The purchase form chooses the supplier it is given, not merely the first one: the clone has a single active supplier.
        {
            var two = new[] { JsonDocument.Parse("""{"id":"s1","name":"Một"}""").RootElement.Clone(), JsonDocument.Parse("""{"id":"s2","name":"Hai"}""").RootElement.Clone() };
            string? Chosen(string? id)
            {
                using var form = (Form)Create("PurchaseCreateForm", api, "owner", two, Array.Empty<JsonElement>(), Array.Empty<JsonElement>(), id);
                var combo = (ComboBox)Desc(form).First(c => c.Name == "purchaseSupplier");
                return combo.SelectedItem is { } item ? (string?)item.GetType().GetProperty("Value", Instance)!.GetValue(item) : null;
            }
            Check("vendors-purchase-form-preselect-helper", Chosen("s2") == "s2" && Chosen("missing") != "s2", new { s2 = Chosen("s2"), none = Chosen(null) });
        }

        foreach (var size in new[] { "wide", "mid", "compact" })
        {
            SetSize(main, size); await Foreground(main);
            var page = await Open(main, "suppliers", "SuppliersView");
            // 1920 and 1366 keep the directory beside the file; 1000 stacks them (D127: under 900 logical).
            var stackedNow = size == "compact";
            if ((bool)Property(page, "Stacked")! && (bool)Property(page, "FileOpen")!) { Do(page, "Back"); await Settle(); }
            var list = ((IEnumerable)Property(page, "Suppliers")!).Cast<object>().ToList();
            if (size == "wide")
                Check("vendors-page-matches-server", list.Select(s => (string)Property(s, "Id")!).OrderBy(x => x).SequenceEqual(sups.Select(s => s.Id).OrderBy(x => x))
                    && list.All(s => sups.Single(x => x.Id == (string)Property(s, "Id")!) is var m && m.Code == (string)Property(s, "Code")! && m.Name == (string)Property(s, "Name")! && m.Active == (bool)Property(s, "Active")!), list.Count);
            Do(Property(page, "Tabs")!, "Select", "active", true); await Settle();
            var directory = (Control)Property(page, "Directory")!; var fileArea = (Control)Property(page, "FileArea")!;
            Check("vendors-layout-" + size, (bool)Property(page, "Stacked")! == stackedNow && (stackedNow ? directory.Visible && !fileArea.Visible : directory.Visible && fileArea.Visible && In(page, directory).Right <= In(page, fileArea).Left),
                new { width = Logical(page, page.Width), stacked = Property(page, "Stacked"), dir = directory.Visible, file = fileArea.Visible });
            // The active tab keeps the active suppliers only; search ignores accents.
            var cards = Desc(page).Where(c => c.GetType().Name == "SupplierCard" && c.Visible).Select(c => (string)Property(Property(c, "Supplier")!, "Code")!).ToList();
            Check("vendors-active-tab-" + size, cards.OrderBy(x => x).SequenceEqual(sups.Where(s => s.Active).Select(s => s.Code).OrderBy(x => x)), cards);
            var search = (Control)Property(page, "Search")!; var box = (TextBox)Property(search, "Box")!;
            var plainName = (string)StaticCall(suppliersType, "Plain", busy.Name)!; box.Text = plainName.Length > 6 ? plainName[..6] : plainName; await Settle();
            cards = Desc(page).Where(c => c.GetType().Name == "SupplierCard" && c.Visible).Select(c => (string)Property(Property(c, "Supplier")!, "Code")!).ToList();
            Check("vendors-search-plain-" + size, cards.Contains(busy.Code), new { box.Text, cards });
            box.Text = ""; await Settle();

            // The file of the busiest supplier, every figure recomputed from the purchases read.
            await Call(page, "FocusAsync", busy.Id); await Settle();
            var cells = ((IEnumerable)Property(Property(page, "Figures")!, "Cells")!).Cast<object>().Select(t => (Caption: (string)t.GetType().GetField("Item1")!.GetValue(t)!, Value: (string)t.GetType().GetField("Item2")!.GetValue(t)!, Sub: (string)t.GetType().GetField("Item3")!.GetValue(t)!)).ToList();
            var openSub = string.Join(" · ", new[] { drafts.Count > 0 ? $"{N(drafts.Count)} chờ duyệt" : "", receiving.Count > 0 ? $"{N(receiving.Count)} chờ nhận" : "", unclosed.Count > 0 ? $"{N(unclosed.Count)} đủ hàng chưa đóng" : "" }.Where(x => x.Length > 0));
            Check("vendors-figures-" + size, cells.Count == 4 && cells[0].Value == N(mine.Count) && cells[1].Value == N(open.Count) && (open.Count == 0 || cells[1].Sub == openSub) && cells[2].Value == N(units12) && cells[3].Caption == "Giá trị đã nhận", cells);
            var months = ((IEnumerable)Property(Property(page, "MonthChart")!, "Months")!).Cast<object>().Select(t => (int)t.GetType().GetField("Item2")!.GetValue(t)!).ToList();
            Check("vendors-months-" + size, months.Count == 12 && months.Sum() == units12, new { months, units12 });
            var openIds = ((IEnumerable)Property(Property(page, "OpenList")!, "Items")!).Cast<object>().Select(o => (string)Property(o, "Id")!).ToList();
            var doneIds = ((IEnumerable)Property(Property(page, "DoneList")!, "Items")!).Cast<object>().Select(o => (string)Property(o, "Id")!).ToList();
            Check("vendors-open-list-" + size, openIds.OrderBy(x => x).SequenceEqual(open.Select(o => Text(o, "id")).OrderBy(x => x)) && (drafts.Count == 0 || drafts.Select(o => Text(o, "id")).Contains(openIds[0])), new { shown = openIds.Count, open = open.Count });
            Check("vendors-done-list-" + size, doneIds.Count == Math.Min(8, mine.Count - open.Count) && doneIds.All(id => mine.Any(o => Text(o, "id") == id && !open.Contains(o))), doneIds.Count);
            var head = (Control)Property(page, "Head")!;
            Check("vendors-head-actions-" + size, ((Button)Property(head, "PurchaseButton")!).Enabled && ((Button)Property(head, "EditButton")!).Visible && ((Button)Property(head, "BackButton")!).Visible == stackedNow);
            Check("vendors-no-label-clipped-file-" + size, Clipped(fileArea).Count == 0, Clipped(fileArea));
            if (size != "mid") await Capture(main, "vendors-08-file-" + size);

            // The change opens in place of the head with every field in view, and says what stopping does to open orders.
            Do(page, "Edit"); await Settle();
            var editor = (Control)Property(page, "Editor")!;
            var fields = ((IEnumerable)Property(editor, "Fields")!).Cast<Control>().ToList();
            var outside = fields.Where(f => !f.Visible || !editor.ClientRectangle.Contains(In(editor, f))).Select(f => f.Name).ToList();
            var clash = fields.SelectMany((a, i) => fields.Skip(i + 1).Where(b => In(editor, a).IntersectsWith(In(editor, b))).Select(b => a.Name + "×" + b.Name)).ToList();
            Check("vendors-editor-all-fields-" + size, editor.Visible && !head.Visible && outside.Count == 0 && clash.Count == 0 && (string)Property(editor, "Code")! == busy.Code && (string)Property(editor, "NameText")! == busy.Name && (string)Property(editor, "Contact")! == busy.Contact,
                new { outside, clash });
            Do(page, "Pick", false); await Settle();
            var impact = (string)Property(editor, "ImpactText")!;
            Check("vendors-stop-impact-" + size, impact.StartsWith("Ngừng giao dịch", StringComparison.Ordinal) && (drafts.Count == 0 || impact.Contains($"{N(drafts.Count)} phiếu nháp")) && (receiving.Count == 0 || impact.Contains($"{N(receiving.Count)} phiếu đã duyệt"))
                && ((Button)Property(editor, "SaveButton")!).Text == "Lưu và ngừng giao dịch" && ((Button)Property(editor, "SaveButton")!).Enabled, impact);
            Check("vendors-no-label-clipped-editor-" + size, Clipped(editor).Count == 0, Clipped(editor));
            if (size == "compact") { fileArea.GetType().GetMethod("Reveal", Instance)!.Invoke(fileArea, [(Control)Property(editor, "SaveButton")!]); await Settle(); await Capture(main, "vendors-08-stop-compact"); }
            Do(page, "Pick", true);
            var codeBox = (TextBox)Property(editor, "CodeBox")!; var nameBox = (TextBox)Property(editor, "NameBox")!;
            if (stopped.Id is not null) { codeBox.Text = stopped.Code.ToLowerInvariant(); await Settle(); }
            nameBox.Text = ""; await Settle();
            Check("vendors-gate-" + size, (stopped.Id is null || ((string)Property(editor, "CodeHint")!).Contains($"đang là của {stopped.Name}")) && ((string)Property(editor, "NameHint")!) == "Nhập tên nhà cung cấp."
                && (string)Property(editor, "GateText")! == "Sửa các ô báo đỏ để lưu." && !((Button)Property(editor, "SaveButton")!).Enabled, new { code = Property(editor, "CodeHint"), name = Property(editor, "NameHint") });
            codeBox.Text = busy.Code.ToLowerInvariant() + "-x"; nameBox.Text = busy.Name; await Settle();
            Check("vendors-code-upper-" + size, ((string)Property(editor, "ChangesText")!).Contains($"{busy.Code} → {busy.Code}-X"), Property(editor, "ChangesText"));
            codeBox.Text = busy.Code; await Settle();
            Do(page, "Cancel"); await Settle();
            Check("vendors-cancel-" + size, !editor.Visible && head.Visible && Property(page, "Editing") is null);

            // A stopped supplier: no new order from here, and the notice says how to change that.
            if (stopped.Id is not null)
            {
                await Call(page, "FocusAsync", stopped.Id); await Settle();
                var notice = (Control)Property(page, "FileNotice")!;
                Check("vendors-stopped-file-" + size, !((Button)Property(head, "PurchaseButton")!).Enabled && notice.Visible && notice.Text.StartsWith("Đã ngừng giao dịch") && notice.Text.Contains("đổi sang Đang giao dịch"), notice.Text);
                if (stackedNow) { Do(page, "Back"); await Settle(); Check("vendors-back-to-list-" + size, directory.Visible && !fileArea.Visible); }
            }
            // A new supplier: all fields empty, code first, the button says what it does.
            Do(page, "OpenNew"); await Settle();
            Check("vendors-new-" + size, editor.Visible && ((Button)Property(editor, "SaveButton")!).Text == "Thêm nhà cung cấp" && codeBox.Focused && (string)Property(editor, "GateText")! == "Sửa các ô báo đỏ để lưu.", ((Button)Property(editor, "SaveButton")!).Text);
            Do(page, "Cancel"); await Settle();
        }

        // "Lập phiếu nhập" opens 09 with this supplier chosen; the form is closed without sending.
        {
            Fit(main, true); var page = await Open(main, "suppliers", "SuppliersView");
            await Call(page, "FocusAsync", busy.Id); await Settle();
            var pending = Call(page, "CreatePurchaseAsync");
            await Until(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "PurchaseCreateForm" && f.Visible), "The purchase form did not open from the supplier file.");
            var form = Application.OpenForms.Cast<Form>().First(f => f.GetType().Name == "PurchaseCreateForm"); await Settle();
            var combo = (ComboBox)Desc(form).First(c => c.Name == "purchaseSupplier");
            var chosen = combo.SelectedItem is { } item ? (string?)item.GetType().GetProperty("Value", Instance)!.GetValue(item) : null;
            Check("vendors-purchase-preselect", chosen == busy.Id && Property(main, "CurrentPage")!.GetType().Name == "PurchasesView", new { chosen, busy.Id });
            await Capture(form, "vendors-purchase-preselect");
            form.DialogResult = DialogResult.Cancel; form.Close(); await pending; await Settle();
        }

        // Warehouse staff: same file, no money; order staff do not see the page.
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("warehouse@botzone.local", Password());
            var whMain = (Form)Create("MainForm", other, actor, false); whMain.Show(); Fit(whMain, true);
            try
            {
                await Foreground(whMain);
                var page = await Open(whMain, "suppliers", "SuppliersView");
                await Call(page, "FocusAsync", busy.Id); await Settle();
                var cells = ((IEnumerable)Property(Property(page, "Figures")!, "Cells")!).Cast<object>().Select(t => (Caption: (string)t.GetType().GetField("Item1")!.GetValue(t)!, Value: (string)t.GetType().GetField("Item2")!.GetValue(t)!, Sub: (string)t.GetType().GetField("Item3")!.GetValue(t)!)).ToList();
                Check("vendors-warehouse-no-money", cells.Count == 4 && cells[3].Caption == "Lần nhận gần nhất" && (lastReceipt == default || cells[3].Value == Day(lastReceipt)) && cells.All(c => !c.Value.Contains('₫') && !c.Sub.Contains('₫')), cells);
                Check("vendors-warehouse-can-purchase", ((Button)Property(Property(page, "Head")!, "PurchaseButton")!).Enabled);
                await Capture(whMain, "vendors-08-warehouse");
            }
            finally { whMain.Close(); await Until(() => whMain.IsDisposed || !whMain.Visible, "The warehouse window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }
        var access = ((IEnumerable)admin.GetType("BotZone.Admin.WinForms.MainForm")!.GetProperty("ModuleAccess", Static)!.GetValue(null)!).Cast<object>()
            .ToDictionary(t => (string)t.GetType().GetField("Item1")!.GetValue(t)!, t => (string[])t.GetType().GetField("Item3")!.GetValue(t)!);
        Check("groups-vendors-roles-unchanged", access["categories"].SequenceEqual(["owner"]) && access["suppliers"].SequenceEqual(["owner", "warehouse_staff"]), new { categories = access["categories"], suppliers = access["suppliers"] });
        Check("kept3-read-only", requests.Entries.Skip(start).All(item => item.IsAllowed) && !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));
    }
}
