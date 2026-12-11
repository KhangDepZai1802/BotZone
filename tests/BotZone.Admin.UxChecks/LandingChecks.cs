using System.Collections;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 19 · Nội dung trang chủ (D116–), read only. The draft and the versions come from api/admin/landing, the page
    // customers see from the public /api/landing; the difference is worked out again here from the JSON, field by field,
    // and compared with what the editor shows. Nothing is saved, published or restored; the content staff's edits are undone.
    private async Task LandingChecks(ApiClient api, Form main)
    {
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        static Rectangle In(Control root, Control c) => root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        static int Logical(Control c, int px) => (int)Math.Round(px * 96f / Math.Max(96, c.DeviceDpi));
        var start = requests.Entries.Count();

        // ── What the server holds ──
        var admin = await api.GetAsync<JsonElement>("api/admin/landing");
        var draftJson = admin.GetProperty("draft"); var draftSections = draftJson.GetProperty("sections").EnumerateArray().Select(s => s.Clone()).ToList();
        var history = admin.GetProperty("history").EnumerateArray().Select(h => h.Clone()).ToList();
        JsonElement? publicRead = null;
        using (var anonymous = new HttpClient { BaseAddress = new Uri(Url().TrimEnd('/') + "/") })
            try { publicRead = JsonDocument.Parse(await anonymous.GetStringAsync("api/landing")).RootElement.Clone(); } catch (HttpRequestException) { }
        var liveSections = publicRead?.GetProperty("sections").EnumerateArray().Select(s => s.Clone()).ToList();
        var liveNo = publicRead is { } pr && pr.TryGetProperty("revision", out var rv) && rv.ValueKind == JsonValueKind.Number ? rv.GetInt32() : 0;
        Check("landing-public-read-available", liveSections is not null, "The public /api/landing must answer for the comparison.");

        // The same difference, from the JSON: missing values take the editor's defaults, numbers compare by value.
        static string Prop(JsonElement s, string key) => s.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString()) : "";
        static string Lang(JsonElement s, string key, string lang) => s.TryGetProperty(key, out var o) && o.ValueKind == JsonValueKind.Object ? Prop(o, lang) : "";
        static string Num(JsonElement s, string key, decimal fallback) => (decimal.TryParse(Prop(s, key), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : fallback).ToString("0.#", CultureInfo.InvariantCulture);
        static string Value(JsonElement s, string field) => field switch
        {
            "type" => Prop(s, "type") is { Length: > 0 } t ? t : "hero",
            "titleVi" => Lang(s, "title", "vi").Trim(), "titleEn" => Lang(s, "title", "en").Trim(), "subtitleVi" => Lang(s, "subtitle", "vi").Trim(), "subtitleEn" => Lang(s, "subtitle", "en").Trim(),
            "productSlug" => Prop(s, "productSlug").Trim(), "poster" => Prop(s, "poster").Trim(), "model" => Prop(s, "model").Trim(),
            "preset" => Prop(s, "preset") is { Length: > 0 } p ? p : "float",
            "colors" => s.TryGetProperty("colors", out var c) && c.ValueKind == JsonValueKind.Array ? string.Join(",", c.EnumerateArray().Select(x => (x.GetString() ?? "").Trim().ToLowerInvariant())) : "#5b2333,#b7d8e5",
            "camera" => Num(s, "camera", 5), "tilt" => Num(s, "tilt", 12), "light" => Num(s, "light", 2), "speed" => Num(s, "speed", 1), "fold" => Num(s, "fold", 70),
            _ => throw new ArgumentOutOfRangeException(field)
        };
        var fieldKeys = new[] { "type", "titleVi", "titleEn", "subtitleVi", "subtitleEn", "productSlug", "poster", "model", "preset", "colors", "camera", "tilt", "light", "speed", "fold" };
        string Expected(List<JsonElement> draft)
        {
            if (liveSections is null) return "unknown";
            var parts = new List<string>();
            for (var i = 0; i < draft.Count; i++)
            {
                var id = Prop(draft[i], "id"); var at = liveSections.FindIndex(l => Prop(l, "id") == id);
                if (at < 0) { parts.Add($"{id}:new"); continue; }
                var diff = fieldKeys.Where(f => Value(draft[i], f) != Value(liveSections[at], f)).ToList();
                if (diff.Count > 0 || at != i) parts.Add($"{id}:{string.Join("+", diff)}{(at != i ? "@moved" : "")}");
            }
            parts.AddRange(liveSections.Where(l => draft.All(d => Prop(d, "id") != Prop(l, "id"))).Select(l => Prop(l, "id") + ":removed"));
            return string.Join(" ", parts);
        }
        string Shown(Control page)
        {
            var comparison = Property(page, "Comparison")!;
            if (!(bool)Property(comparison, "LiveKnown")!) return "unknown";
            var parts = new List<string>();
            foreach (var b in ((IEnumerable)Property(comparison, "Blocks")!).Cast<object>())
            {
                var id = (string)Property(Property(b, "Block")!, "Id")!;
                if ((bool)Property(b, "IsNew")!) { parts.Add($"{id}:new"); continue; }
                var diff = ((IEnumerable)Property(b, "Changes")!).Cast<object>().Select(c => (string)Property(c, "Field")!).ToList();
                var moved = (bool)Property(b, "Moved")!;
                if (diff.Count > 0 || moved) parts.Add($"{id}:{string.Join("+", diff)}{(moved ? "@moved" : "")}");
            }
            foreach (var r in ((IEnumerable)Property(comparison, "Removed")!).Cast<object>())
                parts.Add((string)Property(r.GetType().GetField("Item1")!.GetValue(r)!, "Id")! + ":removed");
            return string.Join(" ", parts);
        }
        var expected = Expected(draftSections);
        var differing = liveSections is null ? 0 : expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

        async Task<Control> Open(Form form)
        {
            await Call(form, "NavigateAsync", "landing", null);
            await Until(() => Property(form, "CurrentPage") is Control p && p.GetType().Name == "LandingView" && (bool)Property(p, "HasLoaded")! && !(bool)Property(Field<object>(p, "Status"), "IsBusy")!, "The landing editor did not load.");
            await Settle(); return (Control)Property(form, "CurrentPage")!;
        }
        bool Select(Control page, string id) => (bool)page.GetType().GetMethod("SelectSection", Instance)!.Invoke(page, [id])!;
        void Look(Control page, string side, string language, string screen) => page.GetType().GetMethod("Look", Instance)!.Invoke(page, [side, language, screen]);
        Control Named(Control root, string name) => Desc(root).First(c => c.Name == name);
        var changedId = draftSections.Select(s => Prop(s, "id")).FirstOrDefault(id => liveSections is not null && liveSections.Any(l => Prop(l, "id") == id) && expected.Split(' ').Any(p => p.StartsWith(id + ":", StringComparison.Ordinal))) ?? "";
        var firstId = draftSections.Count > 0 ? Prop(draftSections[0], "id") : "";

        // ── The owner reads it, at three sizes ──
        foreach (var size in new[] { "wide", "mid", "compact" })
        {
            Fit(main, size != "compact"); if (size == "mid") main.Size = new Size(Math.Min(1366, Screen.FromControl(main).WorkingArea.Width), Math.Min(768, Screen.FromControl(main).WorkingArea.Height));
            await Foreground(main);
            var page = await Open(main);
            var mode = (string)Property(page, "Mode")!; var width = Logical(page, page.Width);
            var draft = ((IEnumerable)Property(page, "Draft")!).Cast<object>().ToList();
            Check("landing-draft-matches-server-" + size, (int)Property(page, "CurrentRevision")! == draftJson.GetProperty("revision").GetInt32() && draft.Select(s => (string)Property(s, "Id")!).SequenceEqual(draftSections.Select(s => Prop(s, "id"))), new { revision = Property(page, "CurrentRevision"), server = draftJson.GetProperty("revision").GetInt32() });
            Check("landing-live-version-matches-public-" + size, (int)Property(page, "LiveVersion")! == liveNo && ((IEnumerable?)Property(page, "Live"))?.Cast<object>().Count() == liveSections?.Count, new { shown = Property(page, "LiveVersion"), liveNo });
            var shown = Shown(page);
            Check("landing-difference-matches-json-" + size, shown == expected, new { shown, expected });

            // The strip names the draft revision, the version customers see and the state between them.
            var strip = Named(page, "landingVersions"); var pill = (string)Property(strip, "Pill")!; var summary = (string)page.GetType().GetProperty("Comparison", Instance)!.GetValue(page)!.GetType().GetMethod("Summary", Instance)!.Invoke(Property(page, "Comparison"), [])!;
            Check("landing-strip-states-difference-" + size, ((string)Property(strip, "Draft")!).StartsWith($"r{draftJson.GetProperty("revision").GetInt32()} · {draftSections.Count} khối", StringComparison.Ordinal) && ((string)Property(strip, "Live")!).StartsWith($"Phiên bản {liveNo}", StringComparison.Ordinal) && (differing == 0 ? pill.StartsWith("Trùng", StringComparison.Ordinal) : pill == "Khác: " + summary), new { draft = Property(strip, "Draft"), live = Property(strip, "Live"), pill, summary });

            // The owner reads: no write button shows, the history button does, and so does the web preview.
            var write = Desc(page).OfType<Button>().Where(b => b.Name is "saveLanding" or "publishLanding" or "landingAdd" or "landingRemove" or "landingUp" or "landingDown" or "landingDefaults").Where(b => b.Visible).Select(b => b.Name).ToList();
            Check("landing-owner-no-write-buttons-" + size, write.Count == 0 && !(bool)Property(page, "CanEdit")! && Named(page, "landingHistoryOpen").Enabled && ((string)Field<Label>(page, "Status").Text).StartsWith("Chỉ xem", StringComparison.Ordinal), write);
            Check("landing-owner-inputs-locked-" + size, Field<TextBox>(page, "titleVi").ReadOnly && Field<TextBox>(page, "titleEn").ReadOnly && Field<TextBox>(page, "colors").ReadOnly && !Field<ComboBox>(page, "type").Enabled && !Field<ComboBox>(page, "product").Enabled);

            // Layout per mode: what shows, nothing overlaps, everything inside the page.
            var outlineCard = Named(page, "landingOutlineCard"); var editor = Named(page, "landingEditor"); var previewCard = Named(page, "landingPreviewCard"); var picker = Named(page, "landingPickerFrame"); var pane = Named(page, "landingPane");
            var expectedMode = width >= 1140 ? "wide" : width >= 840 ? "medium" : "stacked";
            Check("landing-mode-" + size, mode == expectedMode && (mode != "wide" || outlineCard.Visible && !picker.Visible && !pane.Visible) && (mode != "medium" || !outlineCard.Visible && picker.Visible && !pane.Visible) && (mode != "stacked" || picker.Visible && pane.Visible && editor.Visible != previewCard.Visible), new { mode, width });
            var cards = new[] { outlineCard, editor, previewCard, strip, picker }.Where(c => c.Visible).Select(c => (c.Name, R: In(page, c))).ToList();
            var overlaps = cards.SelectMany((a, i) => cards.Skip(i + 1).Where(b => a.R.IntersectsWith(b.R)).Select(b => a.Name + "×" + b.Name)).ToList();
            var outside = cards.Where(c => !page.ClientRectangle.Contains(c.R)).Select(c => c.Name).ToList();
            Check("landing-cards-do-not-overlap-" + size, overlaps.Count == 0 && outside.Count == 0, new { overlaps, outside });
            var header = Desc(page).OfType<Button>().Where(b => b.Visible && (b.Name == "landingPreviewWeb" || b.Text == "Làm mới")).Select(b => In(page, b)).ToList();
            Check("landing-header-buttons-above-strip-" + size, header.Count > 0 && header.All(r => r.Bottom <= In(page, strip).Top && r.Right <= page.ClientSize.Width), header);

            // The preview: the chosen block, the side and the language asked for, with the title placed.
            if (firstId.Length > 0)
            {
                Select(page, firstId); Look(page, "draft", "vi", "laptop"); await Settle();
                var preview = Named(page, "landingPreview");
                var block = Property(preview, "Block"); var areas = (IDictionary)Property(preview, "Areas")!;
                Check("landing-preview-shows-draft-" + size, block is not null && (string)Property(block, "Id")! == firstId && (string)Property(preview, "Locale")! == "vi" && preview.Visible && preview.Height > 0, new { id = block is null ? null : Property(block, "Id") });
                Check("landing-preview-places-title-" + size, Prop(draftSections[0], "type") == "benefits" || areas.Contains("title"));
                Look(page, "draft", "en", "phone"); await Settle();
                block = Property(preview, "Block");
                Check("landing-preview-english-phone-" + size, (string)Property(preview, "Locale")! == "en" && (string)Property(preview, "Device")! == "phone" && block is not null && Lang(draftSections[0], "title", "en") == ((string)Property(Property(block, "Title")!, "En")!).Trim());
                if (size == "wide") await Capture(main, "landing-owner-phone-en");
                Look(page, "draft", "vi", "laptop"); await Settle();
            }
            if (changedId.Length > 0 && liveSections is not null)
            {
                Select(page, changedId); Look(page, "live", "vi", "laptop"); await Settle();
                var preview = Named(page, "landingPreview"); var block = Property(preview, "Block");
                var liveBlock = liveSections.First(l => Prop(l, "id") == changedId);
                Check("landing-preview-live-side-is-public-block-" + size, block is not null && (string)Property(block, "Id")! == changedId && (string)Property(block, "Model")! == Prop(liveBlock, "model") && (string)Property(block, "Poster")! == Prop(liveBlock, "poster"), new { id = changedId });
                // The change list: every field that differs, the old value above the new.
                var rows = ((IEnumerable)Property(Named(page, "landingChanges"), "Rows")!).Cast<object>().Select(r => (string)Property(r, "Field")!).ToList();
                var want = expected.Split(' ').First(p => p.StartsWith(changedId + ":", StringComparison.Ordinal))[(changedId.Length + 1)..].Split('@')[0].Split('+', StringSplitOptions.RemoveEmptyEntries).ToList();
                Check("landing-change-rows-match-" + size, rows.SequenceEqual(want), new { rows, want });
                var tag = Named(page, "landingBlockState");
                Check("landing-block-tag-counts-changes-" + size, (tag.Visible || !editor.Visible) && tag.Text == $"Đã đổi {want.Count} mục", tag.Text);
                if (size == "wide") await Capture(main, "landing-owner-live-side");
                Look(page, "draft", "vi", "laptop"); await Settle();
                if (size == "wide") await Capture(main, "landing-owner-wide");
            }
            if (size != "wide") await Capture(main, "landing-owner-" + size);

            // History: every version, the live one marked, no restore for the owner.
            using (var dialog = (Form)page.GetType().GetMethod("CreateHistory", Instance)!.Invoke(page, [])!)
            {
                dialog.Show(main); await Settle();
                var list = Named(dialog, "landingHistory");
                var items = ((IEnumerable)Property(list, "Items")!).Cast<object>().ToList();
                var numbers = items.Select(i => (int)Property(i, "Number")!).ToList();
                Check("landing-history-every-version-" + size, numbers.SequenceEqual(history.Select(h => h.GetProperty("versionNo").GetInt32())) && items.Count(i => (bool)Property(i, "Live")!) == (liveNo > 0 ? 1 : 0) && items.Where(i => (bool)Property(i, "Live")!).All(i => (int)Property(i, "Number")! == liveNo), numbers);
                Check("landing-history-owner-cannot-restore-" + size, !Desc(dialog).Any(c => c.Name == "restoreLanding") && Named(dialog, "landingRestoreImpact").Text.StartsWith("Chủ cửa hàng chỉ xem", StringComparison.Ordinal));
                Check("landing-history-explains-whole-page-" + size, Named(dialog, "landingHistoryIntro").Text.Contains("cả trang", StringComparison.Ordinal) && Named(dialog, "landingHistoryIntro").Text.Contains("bản nháp", StringComparison.Ordinal));
                var listR = In(dialog, list); var impactR = In(dialog, Named(dialog, "landingRestoreImpact")); var closeR = In(dialog, Named(dialog, "landingHistoryClose"));
                Check("landing-history-layout-" + size, listR.Bottom <= impactR.Top && impactR.Bottom <= closeR.Top && Logical(dialog, listR.Height) >= 200 && dialog.ClientRectangle.Contains(closeR), new { list = listR, impact = impactR, close = closeR });
                if (size == "wide") { await Foreground(dialog); await Capture(dialog, "landing-owner-history"); }
                dialog.Close(); await Foreground(main);
            }
        }
        Check("landing-owner-sends-no-command", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));

        // ── Content staff: the write controls, the restore rule, the hints and folds; every edit undone ──
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("content@botzone.local", Password());
            var staffMain = (Form)Create("MainForm", other, actor, false); staffMain.Show(); Fit(staffMain, true);
            try
            {
                await Foreground(staffMain);
                var page = await Open(staffMain);
                var save = (Button)Named(page, "saveLanding"); var publish = (Button)Named(page, "publishLanding");
                Check("landing-content-write-buttons", save.Visible && publish.Visible && (bool)Property(page, "CanEdit")!);
                Check("landing-content-publish-only-when-different", publish.Enabled == (differing > 0), new { publish = publish.Enabled, differing });
                Check("landing-content-no-restore-on-page", !Desc(page).Any(c => c.Name == "restoreLanding"));
                // The same page when the draft matches what customers see: simulated on screen only (the live copy is set to the
                // draft, then put back), since the test copy's draft differs and nothing may be published to make them equal.
                {
                    var liveField = page.GetType().GetField("live", Instance)!; var kept = liveField.GetValue(page)!;
                    var same = (IList)Activator.CreateInstance(kept.GetType())!;
                    foreach (var s in ((IEnumerable)Property(page, "Draft")!).Cast<object>()) same.Add(s.GetType().GetMethod("Copy", Instance)!.Invoke(s, [])!);
                    void Recompare() => page.GetType().GetMethod("Recompare", Instance)!.Invoke(page, []);
                    liveField.SetValue(page, same); Recompare(); await Settle();
                    var pillSame = (string)Property(Named(page, "landingVersions"), "Pill")!;
                    Check("landing-publish-off-when-same", !publish.Enabled && pillSame == "Trùng trang khách đang xem", new { publish = publish.Enabled, save = save.Enabled, pillSame });
                    liveField.SetValue(page, kept); Recompare(); await Settle();
                    Check("landing-publish-back-when-different", publish.Enabled == (differing > 0) && Shown(page) == expected);
                }

                // Restore waits for a version the reader picks, and says what it will replace.
                using (var dialog = (Form)page.GetType().GetMethod("CreateHistory", Instance)!.Invoke(page, [])!)
                {
                    dialog.Show(staffMain); await Settle();
                    var restore = (Button)Named(dialog, "restoreLanding"); var list = Named(dialog, "landingHistory");
                    var items = ((IEnumerable)Property(list, "Items")!).Cast<object>().ToList();
                    Check("landing-restore-locked-before-pick", !restore.Enabled && restore.Text == "Khôi phục");
                    if (items.Count > 1)
                    {
                        var older = items[1];
                        list.GetType().GetMethod("SelectKey", Instance)!.Invoke(list, [(string)Property(older, "Id")!, true]); await Settle();
                        var impact = Named(dialog, "landingRestoreImpact").Text;
                        Check("landing-restore-after-pick-names-version", restore.Enabled && restore.Text == $"Khôi phục phiên bản {Property(older, "Number")} cho cả trang" && impact.Contains($"phiên bản {liveNo}", StringComparison.Ordinal) && (differing == 0 || impact.Contains("sẽ mất", StringComparison.Ordinal)), new { restore = restore.Text, impact });
                        var impactLabel = Named(dialog, "landingRestoreImpact");
                        using var g = impactLabel.CreateGraphics();
                        var need = TextRenderer.MeasureText(g, impactLabel.Text, impactLabel.Font, new Size(impactLabel.Width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                        Check("landing-restore-impact-not-cut", impactLabel.Height >= need, new { height = impactLabel.Height, need });
                        await Foreground(dialog); await Capture(dialog, "landing-content-history-picked");
                    }
                    dialog.Close(); await Foreground(staffMain);
                }

                // Two languages side by side at full width; a hint under a changed field says what customers see now.
                Check("landing-content-two-columns-wide", In(page, Field<TextBox>(page, "titleVi")).Right < In(page, Field<TextBox>(page, "titleEn")).Left && Math.Abs(In(page, Field<TextBox>(page, "titleVi")).Top - In(page, Field<TextBox>(page, "titleEn")).Top) <= 2);
                if (firstId.Length > 0)
                {
                    Select(page, firstId); await Settle();
                    var titleVi = Field<TextBox>(page, "titleVi"); var original = titleVi.Text;
                    titleVi.Text = original + " (thử)"; await Settle();
                    var strip = Named(page, "landingVersions");
                    var outline = ((IEnumerable)Property(Named(page, "landingOutline"), "Items")!).Cast<object>().First(i => (string)Property(i, "Key")! == firstId);
                    var hints = Desc(page).OfType<Label>().Where(l => l.Visible && l.Text.StartsWith("Khách đang xem: ", StringComparison.Ordinal)).Select(l => l.Text).ToList();
                    var liveTitle = liveSections?.FirstOrDefault(l => Prop(l, "id") == firstId) is { ValueKind: JsonValueKind.Object } lt ? Lang(lt, "title", "vi") : null;
                    Check("landing-edit-marks-unsaved", ((string)Property(strip, "Pill")!).StartsWith("Có thay đổi chưa lưu", StringComparison.Ordinal) && publish.Enabled && save.Enabled, Property(strip, "Pill"));
                    Check("landing-edit-outline-pill", (string)Property(outline, "Pill")! is "Đã đổi" or "Mới", Property(outline, "Pill"));
                    Check("landing-edit-hint-names-live-text", liveTitle is null || hints.Any(h => h == "Khách đang xem: " + liveTitle.Trim()), new { hints, liveTitle });
                    var preview = Named(page, "landingPreview");
                    Look(page, "draft", "vi", "laptop"); await Settle();
                    Check("landing-edit-preview-follows-typing", (string)Property(Property(Property(preview, "Block")!, "Title")!, "Vi")! == titleVi.Text);
                    await Capture(staffMain, "landing-content-editing");
                    titleVi.Text = original; await Settle();
                    Check("landing-edit-undone-clean", !(bool)page.GetType().GetMethod("IsDirty", Instance)!.Invoke(page, [])! && Shown(page) == expected, Shown(page));
                }
                // A field hidden in a fold opens when an error points at it (collection and benefits keep colours folded).
                var folded = draftSections.FirstOrDefault(s => Prop(s, "type") is "collection" or "benefits");
                if (folded.ValueKind == JsonValueKind.Object)
                {
                    Select(page, Prop(folded, "id")); await Settle();
                    var colors = Field<TextBox>(page, "colors"); var fold = Named(page, "landingSceneFold");
                    Check("landing-fold-closed-for-unused-fields", fold.Visible && !(bool)Property(fold, "Open")! && !colors.Visible);
                    page.GetType().GetMethod("RevealField", Instance)!.Invoke(page, [colors]); await Settle();
                    Check("landing-reveal-opens-fold", (bool)Property(fold, "Open")! && colors.Visible);
                    await Capture(staffMain, "landing-content-fold-open");
                }
                // Compact: one pane at a time, the preview a tab away.
                Fit(staffMain, false); await Settle();
                var pane = Named(page, "landingPane"); var editor = Named(page, "landingEditor"); var previewCard = Named(page, "landingPreviewCard");
                Check("landing-compact-edit-pane", (string)Property(page, "Mode")! == "stacked" && editor.Visible && !previewCard.Visible);
                Look(page, "draft", "vi", "phone"); await Settle();
                Check("landing-compact-preview-pane", !editor.Visible && previewCard.Visible);
                await Capture(staffMain, "landing-content-compact-preview");
                pane.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(pane, ["edit", true]); await Settle();
                var after = await other.GetAsync<JsonElement>("api/admin/landing");
                Check("landing-content-nothing-saved", after.GetProperty("draft").GetProperty("revision").GetInt32() == draftJson.GetProperty("revision").GetInt32() && after.GetProperty("history").GetArrayLength() == history.Count);
            }
            finally { staffMain.Close(); await Until(() => staffMain.IsDisposed || !staffMain.Visible, "The content window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }
        Check("landing-read-only", requests.Entries.Skip(start).All(item => item.IsAllowed));
    }
}
