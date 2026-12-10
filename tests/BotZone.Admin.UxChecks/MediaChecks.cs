using System.Collections;
using System.Security.Cryptography;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 20 (D87–D95), read only. The server's library (newest first before paging, counts that add up, the kind and
    // use filters, search by name and by checksum, where the home page uses each file, the staff it is closed to), the
    // decoders against the server's own facts (every picture's size, every model's hinge), and the page against the
    // server at both window sizes: the wall, thumbnails that are real pictures, the light table, a model drawn, the
    // filters beside the inspector, the owner's view-only footer, the local checks for a refused, a duplicate and a new
    // file (nothing is uploaded), the way to the landing editor, and the old-API state. Nothing is written.
    private async Task MediaChecks(ApiClient api, Form main)
    {
        static string T(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString()) : "";
        static List<JsonElement> Rows(JsonElement data, string key = "rows") => data.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.Clone()).ToList() : [];
        static int Count(JsonElement data, string key) => data.GetProperty("counts").GetProperty(key).GetInt32();
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        var root = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(root, "BotZone.slnx")) && Directory.GetParent(root) is { } up) root = up.FullName;
        var imaging = admin.GetType("BotZone.Admin.WinForms.MediaImaging")!;
        var glb = admin.GetType("BotZone.Admin.WinForms.GlbScene")!;
        // A picture is real when it is not one flat colour: at least a few distinct, clearly different pixels.
        static bool Real(Bitmap? b)
        {
            if (b is null || b.Width < 8 || b.Height < 8) return false;
            var seen = new HashSet<int>();
            for (var y = 0; y < b.Height; y += Math.Max(1, b.Height / 24)) for (var x = 0; x < b.Width; x += Math.Max(1, b.Width / 24)) { var c = b.GetPixel(x, y); seen.Add((c.R / 24) << 16 | (c.G / 24) << 8 | c.B / 24); }
            return seen.Count >= 6;
        }

        // ── The server ──
        var first = await api.GetAsync<JsonElement>("api/admin/data/media?pageSize=100");
        Check("media-api-is-current", first.TryGetProperty("counts", out _) && first.TryGetProperty("landing", out _), "Run the test API from current source (D87).");
        var rows = Rows(first); var total = first.GetProperty("totalCount").GetInt32();
        var at = rows.Select(r => (DateTimeOffset.Parse(T(r, "created_at")), T(r, "id"))).ToList();
        Check("media-newest-first", at.Zip(at.Skip(1)).All(p => p.First.Item1 > p.Second.Item1 || p.First.Item1 == p.Second.Item1 && string.CompareOrdinal(p.First.Item2, p.Second.Item2) > 0));
        Check("media-counts-add-up", Count(first, "all") == total && Count(first, "image") + Count(first, "model") == total && Count(first, "used") + Count(first, "unused") == Count(first, "allUses"), first.GetProperty("counts").ToString());
        var models = await api.GetAsync<JsonElement>("api/admin/data/media?pageSize=100&kind=model");
        Check("media-kind-filter", Rows(models).All(r => T(r, "kind") == "model") && models.GetProperty("totalCount").GetInt32() == Count(first, "model"));
        var used = await api.GetAsync<JsonElement>("api/admin/data/media?pageSize=100&use=used");
        Check("media-use-filter", Rows(used).Count > 0 && Rows(used).All(r => T(r, "in_use") == "True" && Rows(r, "uses").Count > 0) && used.GetProperty("totalCount").GetInt32() == Count(first, "used"));
        var named = rows.FirstOrDefault(r => T(r, "file_name").Length > 0);
        Check("media-rows-carry-names-and-uploader", named.ValueKind == JsonValueKind.Object && rows.All(r => T(r, "uploader_name").Length > 0), new { named = T(named, "file_name") });
        var byName = await api.GetAsync<JsonElement>("api/admin/data/media?pageSize=100&q=" + Uri.EscapeDataString(T(named, "file_name")));
        Check("media-search-by-file-name", Rows(byName).Any(r => T(r, "id") == T(named, "id")));
        var bySum = await api.GetAsync<JsonElement>("api/admin/data/media?pageSize=5&q=" + T(named, "checksum").ToLowerInvariant());
        Check("media-search-by-checksum", Rows(bySum).Count == 1 && T(Rows(bySum)[0], "id") == T(named, "id"));
        // Uses: the live publication's pictures are marked live, the draft's draft; each names its block and field.
        var landing = await api.GetAsync<JsonElement>("api/admin/landing");
        var draftRefs = landing.GetProperty("draft").GetProperty("sections").EnumerateArray().SelectMany(s => new[] { ("poster", T(s, "poster"), T(s, "id")), ("model", T(s, "model"), T(s, "id")) }).Where(x => x.Item2.StartsWith("/api/media/", StringComparison.Ordinal)).ToList();
        var everyUse = rows.SelectMany(r => Rows(r, "uses").Select(u => (Id: T(r, "id"), Place: T(u, "place"), Field: T(u, "field"), Section: T(u, "sectionId")))).ToList();
        Check("media-draft-uses-match-landing", draftRefs.All(d => everyUse.Any(u => u.Place == "draft" && u.Id == d.Item2[11..] && u.Field == d.Item1 && u.Section == d.Item3)) && everyUse.Where(u => u.Place == "draft").All(u => draftRefs.Any(d => d.Item2[11..] == u.Id && d.Item1 == u.Field)), new { draftRefs = draftRefs.Count, uses = everyUse.Count });
        Check("media-live-version-named", everyUse.All(u => u.Place != "live") || first.GetProperty("landing").GetProperty("liveVersion").ValueKind == JsonValueKind.Number);
        using (var other = new ApiClient(Url()))
        {
            await other.LoginAsync("nv01@botzone.local", Password());
            var refused = false; try { await other.GetAsync<JsonElement>("api/admin/data/media?pageSize=1"); } catch (ApiException ex) { refused = ex.Status == 403; }
            Check("media-closed-to-order-staff", refused);
            try { await other.LogoutAsync(); } catch (ApiException) { }
        }

        // ── The decoders against the server ──
        var page0 = (Control)Create("MediaView", api, Field<object>(main, "actor"), (Func<string, string, Task>)((_, _) => Task.CompletedTask));
        async Task<byte[]> Bytes(string id) => await (Task<byte[]>)page0.GetType().GetMethod("BytesAsync", Instance)!.Invoke(page0, [id, CancellationToken.None])!;
        var sizes = new List<object>(); var hinges = new List<object>();
        foreach (var r in rows.Take(24))
        {
            var bytes = await Bytes(T(r, "id"));
            Check("media-bytes-match-checksum-" + T(r, "id")[..8], Convert.ToHexString(SHA256.HashData(bytes)).Equals(T(r, "checksum"), StringComparison.OrdinalIgnoreCase));
            if (T(r, "kind") == "image")
            {
                using var bitmap = (Bitmap)imaging.GetMethod("Decode", Static)!.Invoke(null, [bytes, 0])!;
                if (bitmap.Width.ToString() != T(r, "width") || bitmap.Height.ToString() != T(r, "height")) sizes.Add(new { id = T(r, "id"), decoded = bitmap.Size, server = T(r, "width") + "x" + T(r, "height") });
            }
            else
            {
                var scene = glb.GetMethod("Read", Static)!.Invoke(null, [bytes])!;
                var hinge = (bool)Property(scene, "HasHinge")!; var server = r.GetProperty("model").GetProperty("supportsFold").GetBoolean();
                if (hinge != server) hinges.Add(new { id = T(r, "id"), hinge, server });
            }
        }
        Check("media-decoder-sizes-match-server", sizes.Count == 0, sizes);
        Check("media-glb-hinge-matches-server", hinges.Count == 0, hinges);
        page0.Dispose();

        // ── The page ──
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        async Task<Control> Open(Form window)
        {
            await Call(window, "NavigateAsync", "media", null);
            await Until(() => Property(window, "CurrentPage") is Control p && p.GetType().Name == "MediaView" && Idle(p), "The media page did not load.");
            await Settle(); return (Control)Property(window, "CurrentPage")!;
        }
        async Task Loaded(Control page) { await Task.Delay(150); await Until(() => Idle(page), "The media page did not finish loading."); await Settle(); }
        static Rectangle In(Control root, Control c) => root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        async Task StageSettled(Control page) { var stage = (Control)Property(Property(page, "Inspector")!, "Stage")!; await (Task)Invoke(stage, "Settled")!; await Settle(); }
        var startRequests = requests.Entries.Length;
        // 1920×1000, 1366×768 (Khang's small laptop: the filters and the inspector compete for width) and 1000×720.
        foreach (var size in new[] { "wide", "mid", "compact" })
        {
            var wide = size != "compact";
            Fit(main, wide); if (size == "mid") main.Size = new Size(Math.Min(1366, Screen.FromControl(main).WorkingArea.Width), Math.Min(768, Screen.FromControl(main).WorkingArea.Height));
            await Foreground(main);
            var page = await Open(main);
            var wall = (Control)Property(page, "Wall")!;
            var inspector = (Control)Property(page, "Inspector")!;
            List<object> Items() => ((IEnumerable)Property(wall, "Items")!).Cast<object>().ToList();
            // Narrow windows show the wall alone; Enter opens the chosen file over it, ← Thư viện goes back (D88).
            var stacked = (bool)Property(page, "Stacked")!;
            Check("media-stacked-only-when-narrow-" + size, stacked == !wide);
            async Task Detail() { if (!stacked || inspector.Visible) return; wall.Focus(); Invoke(wall, "OnKeyDown", new KeyEventArgs(Keys.Enter)); await Settle(); await Until(() => inspector.Visible, "Enter did not open the file."); }
            var items = Items();
            Check("media-page-reads-newest-" + size, items.Count == Math.Min(60, total) && (string)Property(items[0], "Id")! == T(rows[0], "id") && (bool)Property(page, "Modern")! && (int)Property(page, "Total")! == total, new { page = items.Count, total });
            var cut = Enumerable.Range(0, Math.Min(12, items.Count)).Select(i => Invoke(wall, "NameShown", i)!).Where(n => !(bool)n.GetType().GetField("Item2")!.GetValue(n)!).Select(n => n.ToString()).ToList();
            Check("media-tile-names-fit-" + size, cut.Count == 0, cut);
            var middle = Enumerable.Range(0, Math.Min(12, items.Count)).Select(i => (string)Invoke(wall, "NameShown", i)!.GetType().GetField("Item1")!.GetValue(Invoke(wall, "NameShown", i))!).Where(n => n.Count(c => c == '…') > 1 || n.EndsWith("…", StringComparison.Ordinal)).ToList();
            Check("media-long-names-keep-their-end-" + size, middle.Count == 0, middle);
            await (Task)Invoke(page, "ThumbsSettled")!; await Settle();
            IDictionary thumbs0() => (IDictionary)Property(page, "Thumbs")!;
            var thumbs = thumbs0();
            // Only tiles in view load their picture; check those.
            var shown = Enumerable.Range(0, items.Count).Where(i => Invoke(wall, "TileBounds", i) is Rectangle r && r.Height > 0 && wall.ClientRectangle.Contains(new Point(r.X + r.Width / 2, r.Y + r.Height / 2))).Select(i => (string)Property(items[i], "Id")!).ToList();
            await Until(() => shown.All(id => thumbs0().Contains(id) && !(bool)Property(thumbs0()[id]!, "Loading")!), "Thumbnails in view did not load.");
            var blank = shown.Where(id => !thumbs.Contains(id) || !Real((Bitmap?)Property(thumbs[id]!, "Image"))).ToList();
            Check("media-thumbnails-are-pictures-" + size, shown.Count >= 3 && blank.Count == 0, new { shown = shown.Count, blank });
            // Kinds and uses carry the server's counts; the filters stay over the wall, clear of the inspector.
            var kinds = Field<Control>(page, "kinds"); var usage = Field<Control>(page, "usage");
            string Tally(Control tabs, string key) => (string)Property(((IEnumerable)Property(tabs, "Items")!).Cast<object>().First(i => (string)Property(i, "Key")! == key), "CountText")!;
            string N(int n) => n.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
            Check("media-filter-counts-" + size, Tally(kinds, "") == N(total) && Tally(kinds, "model") == N(Count(first, "model")) && Tally(usage, "used") == N(Count(first, "used")), new { all = Tally(kinds, ""), model = Tally(kinds, "model"), used = Tally(usage, "used") });
            var lane = In(page, inspector);
            Check("media-filters-clear-of-inspector-" + size, stacked ? !inspector.Visible && In(page, usage).Right <= page.ClientSize.Width && Field<Control>(page, "wallCard").Visible
                : In(page, kinds).Right <= lane.Left && In(page, usage).Right <= lane.Left && lane.Right <= page.ClientSize.Width && lane.Bottom <= page.ClientSize.Height, new { kinds = In(page, kinds), usage = In(page, usage), inspector = lane });
            var chosenId = size == "wide" ? T(rows[0], "id") : (string)Property(Property(wall, "Current")!, "Id")!;
            await Detail();
            Check("media-detail-fills-narrow-window-" + size, !stacked || inspector.Visible && !Field<Control>(page, "wallCard").Visible && Field<Button>(inspector, "back").Visible && In(page, inspector).Right <= page.ClientSize.Width);
            // The first file is on the light table, with room for its facts.
            await StageSettled(page);
            var stage = (Control)Property(inspector, "Stage")!; var facts = (Control)Property(inspector, "Facts")!;
            var item0 = Property(inspector, "Item");
            Check("media-inspector-shows-chosen-" + size, item0 is not null && (string)Property(item0, "Id")! == chosenId && Field<Label>(inspector, "name").Text == (string)Property(item0, "Name")!);
            Check("media-facts-keep-room-" + size, facts.Height >= 140 * facts.DeviceDpi / 96 && stage.Height >= 120 * stage.DeviceDpi / 96, new { facts = facts.Height, stage = stage.Height });
            await Capture(main, "media-" + size);

            // A model: drawn, turned, on the dark backdrop.
            var model = items.FirstOrDefault(x => (bool)Property(x, "IsModel")!);
            if (model is not null)
            {
                await Call(page, "FocusAsync", (string)Property(model, "Id")!); await Detail(); await Until(() => Property(stage, "Mode")!.ToString() == "Model" && Property(stage, "Frame") is not null, "The model was not drawn."); await StageSettled(page);
                Check("media-model-drawn-" + size, Real((Bitmap?)Property(stage, "Frame")) && (long)Property(stage, "LastRenderMs")! < 2000, new { ms = Property(stage, "LastRenderMs") });
                var frames = (int)Property(stage, "Frames")!;
                Invoke(stage, "Turn", admin.GetType("BotZone.Admin.WinForms.GlbRenderer+View")!.GetField("Back", Static)!.GetValue(null));
                await StageSettled(page);
                Check("media-model-turns-" + size, (int)Property(stage, "Frames")! > frames);
                stage.GetType().GetProperty("Backdrop", Instance)!.SetValue(stage, "dark"); await StageSettled(page);
                var swatches = (string[])Property(stage, "Backdrops")!;
                Check("media-model-backdrops-" + size, swatches.SequenceEqual(["light", "dark"]) && Invoke(stage, "SwatchBounds", 1) is Rectangle r && stage.ClientRectangle.Contains(r));
                await Capture(main, "media-model-" + size);
                stage.GetType().GetProperty("Backdrop", Instance)!.SetValue(stage, "light");
            }
            // Kind and use filters on the page match the server.
            await (Task)Invoke(page, "SetKindAsync", "model")!; await Loaded(page);
            Check("media-page-kind-filter-" + size, Items().Count == Count(first, "model") && Items().All(x => (bool)Property(x, "IsModel")!));
            await (Task)Invoke(page, "SetKindAsync", "")!; await (Task)Invoke(page, "SetUseAsync", "used")!; await Loaded(page);
            Check("media-page-use-filter-" + size, Items().Count == Count(first, "used") && Items().All(x => (bool)Property(x, "InUse")!));
            var live = Items().FirstOrDefault(x => (bool)Property(x, "Live")!);
            if (live is not null)
            {
                await Call(page, "FocusAsync", (string)Property(live, "Id")!); await Detail(); await StageSettled(page);
                var links = Field<List<LinkLabel>>(inspector, "useLinks");
                Check("media-uses-listed-" + size, links.Count == ((IEnumerable)Property(live, "Uses")!).Cast<object>().Count() && links.Any(l => l.Text.StartsWith("Trang chủ khách đang xem", StringComparison.Ordinal)), links.Select(l => l.Text));
                await Capture(main, "media-live-" + size);
            }
            await (Task)Invoke(page, "SetUseAsync", "")!; await Loaded(page); await Detail();
            // The owner looks only: no upload, no way into the editor beyond opening it.
            var footer = (Control)Property(inspector, "Footer")!;
            if (stacked) { Field<Button>(inspector, "back").PerformClick(); await Settle(); Check("media-back-to-wall-" + size, !inspector.Visible && Field<Control>(page, "wallCard").Visible); await Detail(); }
            Check("media-owner-view-only-" + size, !(bool)Property(page, "CanUpload")! && !Desc(page).OfType<Button>().Any(b => b.Visible && b.Text == "Thêm tệp") && !Field<Button>(inspector, "useOnHome").Visible && Field<Button>(inspector, "openHome").Visible && Field<Label>(page, "Status").Text.Contains("Chỉ xem", StringComparison.Ordinal));
        }
        Check("media-walk-sends-nothing", !requests.Entries.Skip(startRequests).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase) || e.Method == "POST" && e.Path.StartsWith("/api/media", StringComparison.OrdinalIgnoreCase)));

        // ── Content staff: the local checks, without uploading; then the way to the landing editor ──
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("content@botzone.local", Password());
            var staffMain = (Form)Create("MainForm", other, actor, false); staffMain.Show(); Fit(staffMain, true);
            var temp = Path.Combine(Path.GetTempPath(), "botzone-media-checks-" + Environment.ProcessId); Directory.CreateDirectory(temp);
            try
            {
                await Foreground(staffMain);
                var page = await Open(staffMain);
                var inspector = (Control)Property(page, "Inspector")!;
                var checks = Field<Control>(inspector, "checks");
                List<string> Lines() => ((IEnumerable)Property(checks, "Lines")!).Cast<object>().Select(l => Property(l, "Tone") + "|" + Property(l, "Text")).ToList();
                async Task StageFile(string path) { await Call(page, "StageAsync", path); await Until(() => (bool)Property(inspector, "Staging")! && !Lines().Any(l => l.Contains("Đang", StringComparison.Ordinal)), "Staging did not finish."); await StageSettled(page); }
                bool Shown(string field) => Field<Control>(inspector, field).Visible;
                Check("media-content-can-upload", (bool)Property(page, "CanUpload")! && Desc(page).OfType<Button>().Any(b => b.Visible && b.Text == "Thêm tệp"));
                // An SVG is refused for what it is, first in the list, and asks for nothing more.
                await StageFile(Path.Combine(root, "public", "media", "duo.svg"));
                var lines = Lines();
                Check("media-svg-refused", lines.FirstOrDefault()?.StartsWith("Bad|Loại tệp: SVG", StringComparison.Ordinal) == true && !Shown("send") && !Shown("sourceFrame") && Shown("other"), lines);
                await Capture(staffMain, "media-refused-svg");
                // Bytes already in the library: refused, with the way to the file already there.
                var copy = Rows(first).First(r => T(r, "kind") == "image");
                var dupPath = Path.Combine(temp, "copy-of-" + (T(copy, "file_name").Length > 0 ? T(copy, "file_name") : "image.bin")); File.WriteAllBytes(dupPath, await other.GetBytesAsync("api/media/" + T(copy, "id")));
                await StageFile(dupPath);
                lines = Lines();
                Check("media-duplicate-found", lines.FirstOrDefault()?.StartsWith("Bad|Thư viện đã có đúng tệp này", StringComparison.Ordinal) == true && Shown("existing") && !Shown("send"), lines);
                await Capture(staffMain, "media-duplicate");
                Field<Button>(inspector, "existing").PerformClick(); await Until(() => !(bool)Property(inspector, "Staging")! && Property(inspector, "Item") is { } i && (string)Property(i, "Id")! == T(copy, "id"), "Mở tệp đã có did not open the file."); await Settle();
                Check("media-duplicate-opens-existing", true);
                // A new picture made here: every check passes and the form asks for source and licence.
                var fresh = Path.Combine(temp, "kiem-" + Guid.NewGuid().ToString("N")[..8] + ".png");
                using (var b = new Bitmap(320, 240)) { using (var g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(91, 35, 51)); g.FillEllipse(Brushes.White, 60, 40, 200, 160); g.DrawString(DateTime.Now.Ticks.ToString(), SystemFonts.DefaultFont, Brushes.Black, 70, 110); } b.Save(fresh, System.Drawing.Imaging.ImageFormat.Png); }
                await StageFile(fresh);
                lines = Lines();
                Check("media-new-file-ready", lines.All(l => l.StartsWith("Good|", StringComparison.Ordinal)) && lines.Any(l => l.Contains("Chưa có trong thư viện", StringComparison.Ordinal)) && Shown("send") && Field<Button>(inspector, "send").Enabled && Shown("sourceFrame") && Shown("licenseFrame"), lines);
                Field<TextBox>(inspector, "sourceBox").Text = "apple.com";
                await (Task)Invoke(inspector, "SendAsync")!; await Settle();
                Check("media-source-rule-mirrored", Field<Label>(inspector, "sourceError").Text.Length > 0 && Field<Label>(inspector, "sourceError").Visible && In(staffMain, Field<Label>(inspector, "sourceError")).Bottom <= In(staffMain, (Control)Property(inspector, "Footer")!).Top + 2, Field<Label>(inspector, "sourceError").Text);
                await Capture(staffMain, "media-new-file");
                Invoke(inspector, "Unstage"); await Settle();
                Check("media-staging-sends-nothing", !requests.Entries.Skip(startRequests).Any(e => e.Method == "POST" && e.Path.StartsWith("/api/media", StringComparison.OrdinalIgnoreCase)));

                // The way to the landing editor: the block and the field the file is used on, the library by name (D87).
                var draftModel = draftRefs.FirstOrDefault(d => d.Item1 == "model");
                if (draftModel.Item2 is { Length: > 0 })
                {
                    await Call(page, "OpenLandingAsync", draftModel.Item3, "model");
                    await Until(() => Property(staffMain, "CurrentPage") is Control p && p.GetType().Name == "LandingView" && (bool)Property(p, "HasLoaded")!, "The landing editor did not open.");
                    await Settle();
                    var editor = (Control)Property(staffMain, "CurrentPage")!;
                    var combo = Field<ComboBox>(editor, "model"); var poster = Field<ComboBox>(editor, "poster");
                    var libraryImages = Rows(first).Count(r => T(r, "kind") == "image" && T(r, "validation_status") == "valid");
                    Check("media-bridge-opens-model-field", (string?)editor.GetType().GetProperty("SelectedSectionId", Instance)?.GetValue(editor) == draftModel.Item3 && combo.Text.StartsWith("Thư viện · ", StringComparison.Ordinal) && combo.Focused, new { combo = combo.Text });
                    Check("media-landing-lists-library", poster.Items.Cast<object>().Count(x => x.ToString()!.StartsWith("Thư viện · ", StringComparison.Ordinal)) == Math.Min(100, libraryImages), new { listed = poster.Items.Count, libraryImages });
                    await Capture(staffMain, "media-bridge");
                }
            }
            finally { staffMain.Close(); await Until(() => staffMain.IsDisposed || !staffMain.Visible, "The content window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } try { Directory.Delete(temp, true); } catch (IOException) { } }
        }
        // Optional: an API from before D87 (BOTZONE_OLD_API_URL). The page says what is missing in a row over the wall,
        // keeps the files newest first and locks the use filter it cannot apply.
        if (Environment.GetEnvironmentVariable("BOTZONE_OLD_API_URL") is { Length: > 0 } oldUrl)
        {
            using var oldClient = new ApiClient(oldUrl);
            var oldActor = await oldClient.LoginAsync("owner@botzone.local", Password());
            var oldMain = (Form)Create("MainForm", oldClient, oldActor, false); oldMain.Show(); Fit(oldMain, true);
            try
            {
                var page = await Open(oldMain);
                var banner = Field<Label>(page, "oldApi"); var box = In(page, banner); var card = In(page, Field<Control>(page, "wallCard"));
                var items = ((IEnumerable)Property(Property(page, "Wall")!, "Items")!).Cast<object>().Select(x => (DateTimeOffset?)Property(x, "At")).ToList();
                using var g = banner.CreateGraphics();
                Check("media-old-api-says-so", !(bool)Property(page, "Modern")! && banner.Visible && box.Bottom <= card.Top && TextRenderer.MeasureText(g, banner.Text, banner.Font).Width <= box.Width
                    && !Field<Control>(page, "usage").Enabled && items.Count > 0 && items.Zip(items.Skip(1)).All(p => p.First >= p.Second), new { banner = box, card });
                await Foreground(oldMain); await Capture(oldMain, "media-old-api");
            }
            finally { oldMain.Close(); await Until(() => oldMain.IsDisposed || !oldMain.Visible, "The old-API window did not close."); try { await oldClient.LogoutAsync(); } catch (ApiException) { } }
        }
        Fit(main, true);
    }
}
