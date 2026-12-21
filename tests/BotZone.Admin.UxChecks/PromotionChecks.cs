using System.Collections;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 12 (D71–D75), read only. The rules the page shares with the checkout and create_promotion, every code's
    // state and tab against api/admin/data/promotions, the detail of the fixtures (two versions, out of uses with a held
    // use, not started yet, category scope), the trial figure, search, the order staff view, and the in-place editor
    // (prefill, preview, warnings, gate, cancel) without sending anything, at both window sizes.
    // Real saves belong to the clone runs in docs/ux-audit/acceptance/12-promotions.md.
    private async Task PromotionChecks(ApiClient api, Form main)
    {
        var view = admin.GetType("BotZone.Admin.WinForms.PromotionsView")!;
        object? S(string name, params object?[] args) => view.GetMethod(name, Static)!.Invoke(null, args);
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString()) : "";
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        var now = DateTimeOffset.UtcNow;
        object Parse(object row) => S("Parse", JsonSerializer.SerializeToElement(row))!;
        object Version(object promo) => Property(promo, "Current")!;
        string State(object promo, DateTimeOffset at) => S("StateOf", promo, at)!.ToString()!;
        object Row(string code, bool active, int? max, int used, int held, string type, long value, DateTimeOffset starts, DateTimeOffset ends, long? cap = null, long min = 0) => Parse(new
        {
            id = Guid.NewGuid().ToString(), code_normalized = code, active, max_uses = max, max_uses_per_customer = (int?)null, used_count = used, held_count = held, version_count = 1,
            versions = new[] { new { version_no = 1, discount_type = type, value = value.ToString(CultureInfo.InvariantCulture), max_discount_vnd = cap?.ToString(CultureInfo.InvariantCulture), min_purchase_vnd = min.ToString(CultureInfo.InvariantCulture), starts_at = starts, ends_at = ends, all_products = true, targets = Array.Empty<object>(), used_count = used, created_at = (DateTimeOffset?)null, created_by = (string?)null, reason = (string?)null } }
        });

        // ── The checkout's decision, in the checkout's order ──
        var day = TimeSpan.FromDays(1);
        Check("promotions-state-usable", State(Row("A", true, 10, 3, 2, "fixed", 1000, now - day, now + day), now) == "Usable");
        Check("promotions-state-starts-inclusive-ends-exclusive", State(Row("A", true, null, 0, 0, "fixed", 1000, now, now + day), now) == "Usable" && State(Row("A", true, null, 0, 0, "fixed", 1000, now - day, now), now) == "Expired");
        Check("promotions-state-upcoming", State(Row("A", true, null, 0, 0, "fixed", 1000, now + day, now + 2 * day), now) == "Upcoming");
        Check("promotions-state-held-counts-towards-limit", State(Row("A", true, 5, 3, 2, "fixed", 1000, now - day, now + day), now) == "Exhausted" && State(Row("A", true, 5, 3, 1, "fixed", 1000, now - day, now + day), now) == "Usable");
        Check("promotions-state-off-first", State(Row("A", false, 5, 5, 0, "fixed", 1000, now - 2 * day, now - day), now) == "Off");
        (long, string?) Discount(object v, long amount) { var r = S("Discount", v, amount)!; return ((long)r.GetType().GetField("Item1")!.GetValue(r)!, (string?)r.GetType().GetField("Item2")!.GetValue(r)); }
        var tet = Version(Row("T", true, null, 0, 0, "percentage", 8, now - day, now + day, 1_000_000, 5_000_000));
        // 960.000 ₫ is what api/quote returned for TETSALE on a 12.000.000 ₫ iPhone 14 (fixture run, acceptance record).
        Check("promotions-discount-matches-checkout", Discount(tet, 12_000_000) == (960_000, null) && Discount(tet, 20_000_000) == (1_000_000, null) && Discount(tet, 4_999_999).Item2 is { } short1 && short1.Contains("5.000.000 ₫", StringComparison.Ordinal), new { a = Discount(tet, 12_000_000), b = Discount(tet, 20_000_000), c = Discount(tet, 4_999_999) });
        var fixedV = Version(Row("F", true, null, 0, 0, "fixed", 500_000, now - day, now + day));
        Check("promotions-discount-never-above-goods", Discount(fixedV, 300_000) == (300_000, null) && Discount(fixedV, 0).Item2 is not null);
        long? Digits(string s) => (long?)S("Digits", s);
        Check("promotions-digits", Digits("25.000.000") == 25_000_000 && Digits(" 8% ") == 8 && Digits("-5") is null && Digits("abc") is null && Digits("") is null && Digits(new string('9', 16)) is null);

        // ── A new version: the same limits as create_promotion ──
        var entryType = admin.GetType("BotZone.Admin.WinForms.PromotionsView+Entry")!;
        var start = DateTime.Now.Date.AddDays(1); var end = start.AddDays(10);
        var targetType = admin.GetType("BotZone.Admin.WinForms.PromotionsView+Target")!;
        object Target(string kind, string id, bool excluded = false) => Activator.CreateInstance(targetType, [kind, id, kind + " " + id[..4], excluded])!;
        IList Targets(params object[] items) { var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(targetType))!; foreach (var t in items) list.Add(t); return list; }
        object Entry(string code = "NEWCODE", string name = "Chương trình thử", string type = "percentage", string value = "10", string cap = "", string min = "", DateTime? s = null, DateTime? e = null, string max = "0", string per = "0", string scope = "all", IList? targets = null, string reason = "Kiểm tra quy tắc") =>
            Activator.CreateInstance(entryType, [code, name, type, value, cap, min, s ?? start, e ?? end, max, per, scope, targets ?? Targets(), reason])!;
        var codes = new HashSet<string> { "TETSALE" };
        Dictionary<string, string> Problems(object e, bool isNew = true) => (Dictionary<string, string>)S("Problems", e, isNew, codes)!;
        Check("promotions-valid-entry-has-no-problem", Problems(Entry()).Count == 0, Problems(Entry()));
        Check("promotions-value-limits", Problems(Entry(value: "101")).ContainsKey("value") && Problems(Entry(value: "0")).ContainsKey("value") && !Problems(Entry(value: "100")).ContainsKey("value") && !Problems(Entry(type: "fixed", value: "250.000")).ContainsKey("value"));
        Check("promotions-dates-must-order", Problems(Entry(e: start)).ContainsKey("ends") && Problems(Entry(e: start.AddMinutes(-1))).ContainsKey("ends"));
        Check("promotions-code-rules", Problems(Entry(code: "A")).ContainsKey("code") && Problems(Entry(code: "tetsale")).TryGetValue("code", out var dup) && dup.Contains("đã có", StringComparison.Ordinal) && Problems(Entry(code: "AB CD")).ContainsKey("code") && !Problems(Entry(code: "TETSALE"), false).ContainsKey("code"));
        var someId = Guid.NewGuid().ToString();
        Check("promotions-scope-needs-choice", Problems(Entry(scope: "pick")).ContainsKey("scope") && Problems(Entry(scope: "pick", targets: Targets(Target("product", someId, true)))).ContainsKey("scope")
            && !Problems(Entry(scope: "pick", targets: Targets(Target("category", someId)))).ContainsKey("scope") && !Problems(Entry(scope: "all", targets: Targets(Target("product", someId, true)))).ContainsKey("scope"));
        Check("promotions-name-required", Problems(Entry(name: "")).ContainsKey("name") && Problems(Entry(name: "   ")).ContainsKey("name") && Problems(Entry(name: new string('a', 121))).ContainsKey("name") && !Problems(Entry(name: new string('a', 120))).ContainsKey("name"));
        Check("promotions-reason-limits", Problems(Entry(reason: "")).ContainsKey("reason") && Problems(Entry(reason: "abcd")).ContainsKey("reason") && !Problems(Entry(reason: "abcde")).ContainsKey("reason"));
        var pid = Guid.NewGuid().ToString();
        var cid = Guid.NewGuid().ToString(); var vid = Guid.NewGuid().ToString();
        var pay = JsonSerializer.SerializeToElement(S("Payload", Entry(code: " tet2 ", name: "  Tết giảm iPhone  ", cap: "1.000.000", min: "5.000.000", max: "0", per: "2", scope: "pick", targets: Targets(Target("product", pid), Target("category", cid), Target("variant", vid, true)), reason: "  lý do  "), null));
        var payTargets = pay.GetProperty("targets").EnumerateArray().ToList();
        Check("promotions-payload-targets", payTargets.Count == 3 && payTargets[0].GetProperty("productId").GetString() == pid && !payTargets[0].GetProperty("excluded").GetBoolean() && payTargets[1].GetProperty("categoryId").GetString() == cid
            && payTargets[2].GetProperty("variantId").GetString() == vid && payTargets[2].GetProperty("excluded").GetBoolean() && Text(pay, "name") == "Tết giảm iPhone", pay.ToString());
        var allPay = JsonSerializer.SerializeToElement(S("Payload", Entry(scope: "all", targets: Targets(Target("product", pid), Target("variant", vid, true))), null));
        Check("promotions-payload-all-sends-only-exclusions", allPay.GetProperty("allProducts").GetBoolean() && allPay.GetProperty("targets").GetArrayLength() == 1 && allPay.GetProperty("targets")[0].GetProperty("excluded").GetBoolean(), allPay.ToString());
        Check("promotions-payload-shape", Text(pay, "code") == "TET2" && Text(pay, "value") == "10" && pay.GetProperty("value").ValueKind == JsonValueKind.String && Text(pay, "maxDiscountVnd") == "1000000" && Text(pay, "minPurchaseVnd") == "5000000"
            && pay.GetProperty("maxUses").ValueKind == JsonValueKind.Null && pay.GetProperty("maxUsesPerCustomer").GetInt32() == 2 && !pay.GetProperty("allProducts").GetBoolean() && pay.GetProperty("targets")[0].GetProperty("productId").GetString() == pid
            && Text(pay, "startsAt").EndsWith("+07:00", StringComparison.Ordinal) && pay.GetProperty("active").GetBoolean() && Text(pay, "reason") == "lý do", pay.ToString());
        var fixedPay = JsonSerializer.SerializeToElement(S("Payload", Entry(type: "fixed", value: "200.000", cap: "50.000"), null));
        Check("promotions-payload-fixed-has-no-cap", fixedPay.GetProperty("maxDiscountVnd").ValueKind == JsonValueKind.Null && fixedPay.GetProperty("allProducts").GetBoolean() && fixedPay.GetProperty("targets").GetArrayLength() == 0);

        // ── The page against the server ──
        var data = await Kit_AllRows(api);
        var byCode = data.ToDictionary(r => Text(r, "code_normalized"));
        Check("promotions-fixtures-present", new[] { "TETSALE", "FLASH200K", "AIRPODS15", "PHUKIEN50K", "DEMO1M" }.All(byCode.ContainsKey) && byCode["TETSALE"].GetProperty("versions").GetArrayLength() == 2, byCode.Keys);
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        async Task<Control> Open(Form window)
        {
            await Call(window, "NavigateAsync", "promotions", null);
            await Until(() => Property(window, "CurrentPage") is Control p && p.GetType().Name == "PromotionsView" && Idle(p), "Promotions page did not load.");
            await Settle(); return (Control)Property(window, "CurrentPage")!;
        }
        static Rectangle In(Control root, Control c) => root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        var startRequests = requests.Entries.Length;
        var tabKeys = new[] { "usable", "upcoming", "exhausted", "expired", "off", "all" };
        string StateName(object p) => State(p, DateTimeOffset.UtcNow);
        bool InTab(string tab, object p) => (bool)S("InTab", tab, S("StateOf", p, DateTimeOffset.UtcNow))!;

        foreach (var wide in new[] { true, false })
        {
            var size = wide ? "wide" : "compact";
            Fit(main, wide); await Foreground(main);
            var page = await Open(main);
            var promos = ((IEnumerable)Property(page, "Promotions")!).Cast<object>().ToList();
            Check("promotions-not-outdated-" + size, !(bool)Property(page, "Outdated")!);
            Check("promotions-all-codes-loaded-" + size, promos.Count == data.Count && promos.All(p => byCode.ContainsKey((string)Property(p, "Code")!)), new { page = promos.Count, server = data.Count });
            var tabs = (Control)Property(page, "TabStrip")!;
            var segments = Desc(tabs).OfType<RadioButton>().ToList();
            var wrongCounts = tabKeys.Select(k => new { k, shown = (string)Property(segments.Single(s => s.Name == "segment_" + k), "CountText")!, expected = promos.Count(p => InTab(k, p)) })
                .Where(x => x.shown != x.expected.ToString(CultureInfo.InvariantCulture) && !(x.k == "off" && x.expected == 0)).ToList();
            Check("promotions-tab-counts-" + size, wrongCounts.Count == 0, wrongCounts);
            Check("promotions-opens-on-usable-" + size, (string)Property(page, "Tab")! == "usable");
            var list = (Control)Property(page, "List")!; var items = ((IEnumerable)Property(list, "Items")!).Cast<object>().ToList();
            var ends = items.Select(p => (DateTimeOffset)Property(Version(p), "Ends")!).ToList();
            Check("promotions-usable-tab-soonest-end-first-" + size, items.Count > 0 && items.All(p => StateName(p) == "Usable") && ends.Zip(ends.Skip(1)).All(x => x.First <= x.Second), items.Select(p => Property(p, "Code")));
            var heading = Desc(page).OfType<Label>().First(l => l.Text == "Khuyến mãi");
            Check("promotions-tabs-clear-of-title-" + size, tabs.Visible && (In(page, tabs).Left >= In(page, heading).Left + heading.PreferredWidth - 2 || In(page, tabs).Top >= In(page, heading).Bottom) && In(page, tabs).Right <= page.ClientSize.Width,
                new { tabs = In(page, tabs), heading = In(page, heading), below = Property(page, "TabsBelow") });
            await Capture(main, "promotions-" + size);

            var search = (TextBox)Property(Property(page, "Search")!, "Box")!;
            async Task Find(string text) { search.Text = text; await Settle(); }
            object Selected() => Property(page, "Selected")!;
            if (!wide) { await Find("TETSALE"); Invoke(page, "Opened", Selected()); await Settle(); Check("promotions-narrow-opens-detail-over-list", (bool)Property(page, "NarrowMode")! && (bool)Property(page, "DetailShown")! && !((Control)Property(page, "List")!).Parent!.Parent!.Visible && ((Button)Property(page, "BackButton")!).Visible); }
            else await Find("tetsale");
            items = ((IEnumerable)Property(list, "Items")!).Cast<object>().ToList();
            Check("promotions-search-is-case-blind-" + size, items.Count == 1 && (string)Property(Selected(), "Code")! == "TETSALE", items.Select(p => Property(p, "Code")));
            var t = byCode["TETSALE"]; var tv = t.GetProperty("versions");
            var face = Property(page, "Face")!; var shownVersion = Property(face, "Version")!;
            Check("promotions-face-shows-current-version-" + size, (int)Property(shownVersion, "No")! == 2 && (string)Property(shownVersion, "Type")! == "percentage" && (long)Property(shownVersion, "Value")! == 8 && (long?)Property(shownVersion, "Cap") == 1_000_000);
            var meta = (string)Property(page, "Meta")!;
            Check("promotions-meta-names-maker-" + size, meta.StartsWith("Bản 2 đang áp dụng", StringComparison.Ordinal) && meta.Contains(Text(tv[0], "created_by"), StringComparison.Ordinal), meta);
            var gates = ((IEnumerable)Property(page, "GateRows")!).Cast<object>().ToList();
            Check("promotions-gates-in-checkout-order-" + size, gates.Select(g => (string)Property(g, "Title")!).SequenceEqual(["Mã đang bật", "Trong thời hạn", "Còn lượt", "Giỏ đủ điều kiện"]) && gates.Select(g => (bool?)Property(g, "Ok")).SequenceEqual(new bool?[] { true, true, true, null }));
            var uses = (string)Property(gates[2], "Detail")!;
            Check("promotions-uses-written-out-" + size, uses.Contains($"đã dùng {Text(t, "used_count")}", StringComparison.Ordinal) && uses.Contains($"đang giữ cho đơn chưa xong {Text(t, "held_count")}", StringComparison.Ordinal) && uses.Contains("Mỗi khách dùng tối đa 2 lượt", StringComparison.Ordinal), uses);
            var history = Property(page, "History")!; var entries = ((IEnumerable)Property(history, "Items")!).Cast<object>().ToList();
            var newest = ((IEnumerable<string>)Property(entries[0], "Lines")!).ToList();
            Check("promotions-history-diff-and-reason-" + size, entries.Count == 2 && (bool)Property(entries[0], "Current")! && newest.Contains("Mức giảm: 500.000 ₫ → 8%") && newest.Any(l => l.StartsWith("Kết thúc:", StringComparison.Ordinal)) && !newest.Any(l => l.StartsWith("Bắt đầu:", StringComparison.Ordinal))
                && (string)Property(entries[0], "Reason")! == Text(tv[0], "reason") && (string)Property(entries[1], "Reason")! == Text(tv[1], "reason") && (int)Property(entries[0], "Used")! == 1, new { newest, entries = entries.Count });
            var trial = (TextBox)Property(page, "TrialBox")!;
            async Task<string> Try(string amount) { trial.Text = amount; await Settle(); return (string)Property(page, "TrialText")!; }
            var t1 = await Try("12.000.000"); var t2 = await Try("20000000"); var t3 = await Try("4.000.000"); var t4 = await Try("abc");
            Check("promotions-trial-" + size, t1.StartsWith("Giảm 960.000 ₫, khách trả 11.040.000 ₫", StringComparison.Ordinal) && t2.StartsWith("Giảm 1.000.000 ₫", StringComparison.Ordinal) && t2.Contains("trần", StringComparison.Ordinal) && t3.StartsWith("Chưa đạt 5.000.000 ₫", StringComparison.Ordinal) && t4.StartsWith("Nhập số tiền", StringComparison.Ordinal), new { t1, t2, t3, t4 });
            trial.Text = "";
            await Capture(main, "promotions-tetsale-" + size);

            // Out of uses because of a use held for an unfinished order; not started yet; category scope; no match.
            if (!wide) { Invoke(page, "BackToList"); await Settle(); }
            // On the small window a code opens over the list, as a click or Enter would.
            async Task Look(string code) { await Find(code); if (!wide) { Invoke(page, "Opened", Selected()); await Settle(); } }
            await Look("FLASH200K");
            var verdict = (string)Property(page, "VerdictText")!; gates = ((IEnumerable)Property(page, "GateRows")!).Cast<object>().ToList();
            Check("promotions-held-use-explains-exhausted-" + size, StateName(Selected()) == "Exhausted" && verdict.Contains("hết lượt", StringComparison.Ordinal) && verdict.Contains("1 lượt đang giữ", StringComparison.Ordinal) && (bool?)Property(gates[2], "Ok") == false && ((string)Property(gates[2], "Detail")!).Contains("được trả lại", StringComparison.Ordinal), verdict);
            await Look("AIRPODS15"); gates = ((IEnumerable)Property(page, "GateRows")!).Cast<object>().ToList();
            Check("promotions-upcoming-says-when-" + size, StateName(Selected()) == "Upcoming" && (bool?)Property(gates[1], "Ok") == false && ((string)Property(gates[1], "Detail")!).StartsWith("Bắt đầu ", StringComparison.Ordinal) && ((string)Property(page, "VerdictText")!).Contains("bắt đầu từ", StringComparison.Ordinal));
            if (!wide) { Invoke(page, "BackToList"); await Settle(); }
            await Find("phụ kiện");
            Check("promotions-search-by-scope-name-" + size, ((IEnumerable)Property(list, "Items")!).Cast<object>().Any(p => (string)Property(p, "Code")! == "PHUKIEN50K"));
            await Find("KHONGCOMANAY");
            Check("promotions-no-match-says-so-" + size, ((IEnumerable)Property(list, "Items")!).Cast<object>().Count() == 0 && Desc(page).OfType<Label>().Any(l => l.Visible && l.Text.StartsWith("Không có mã nào khớp", StringComparison.Ordinal)));
            await Find("");
            Check("promotions-clearing-search-restores-tab-" + size, (string)Property(page, "Tab")! == "usable" && Desc(tabs).OfType<RadioButton>().Single(s => s.Checked).Name == "segment_usable");

            // ── The editor in place: opened on the current version, a live preview, nothing sent ──
            await Find("TETSALE"); if (!wide) { Invoke(page, "Opened", Selected()); await Settle(); }
            ((Button)Property(page, "VersionButton")!).PerformClick();
            await Until(() => Property(page, "Editing") is not null, "The version editor did not open."); await Settle();
            Control F(string key) => (Control)view.GetMethod("Field", Instance)!.Invoke(page, [key])!;
            string Hint(string key) => (string)view.GetMethod("Hint", Instance)!.Invoke(page, [key])!;
            static string Chosen(Control combo) => ((ComboBox)combo).SelectedItem is { } item ? (string)Property(item, "Value")! : "";
        bool Shown(string key) => (bool)view.GetMethod("FieldShown", Instance)!.Invoke(page, [key])!;
            var save = (Button)Property(page, "SaveButton")!;
            Check("promotions-editor-prefills-current-" + size, F("value").Text == "8" && F("cap").Text == "1.000.000" && F("min").Text == "5.000.000" && F("maxUses").Text == "200" && F("perCustomer").Text == "2"
                && Chosen(F("type")) == "percentage" && Chosen(F("scope")) == "all" && !Shown("code") && Shown("cap") && Shown("name") && F("name").Text == (string)Property(Selected(), "Name")!, new { v = F("value").Text, cap = F("cap").Text, min = F("min").Text });
            Check("promotions-editor-starts-unchanged-" + size, !save.Enabled && (string)Property(page, "GateText")! == "Chưa đổi gì để lưu." && ((string)Property(page, "ChangesText")!).StartsWith("Chưa đổi gì so với bản 2", StringComparison.Ordinal), new { gate = Property(page, "GateText"), changes = Property(page, "ChangesText") });
            Check("promotions-editor-locks-list-" + size, !((Control)Property(page, "CreateButton")!).Enabled || !((Control)Property(page, "CreateButton")!).Visible);
            // A code made before names existed has none: the editor asks for one before anything else.
            if (F("name").Text.Length == 0) { F("value").Text = "10"; await Settle(); Check("promotions-editor-asks-name-first-" + size, ((string)Property(page, "GateText")!).StartsWith("Đặt tên chương trình", StringComparison.Ordinal), Property(page, "GateText")); F("name").Text = "Tết giảm cho iPhone"; F("value").Text = "8"; }
            F("value").Text = "10"; await Settle();
            Check("promotions-editor-preview-follows-" + size, (long)Property(Property(face, "Version")!, "Value")! == 10 && (int)Property(Property(face, "Version")!, "No")! == 3 && ((string)Property(page, "ChangesText")!).Contains("Mức giảm: 8% → 10%", StringComparison.Ordinal) && !save.Enabled && (string)Property(page, "GateText")! == "Cần lý do để lưu.");
            F("reason").Text = "Kiểm tra trình lập bản"; await Settle();
            Check("promotions-editor-ready-" + size, save.Enabled && save.Text == "Lưu bản 3");
            ((DateTimePicker)F("starts")).Value = DateTime.Now.AddDays(3); await Settle();
            Check("promotions-editor-warns-future-start-" + size, ((string)Property(page, "WarningsText")!).Contains("Bản mới thay bản 2 ngay khi lưu", StringComparison.Ordinal), Property(page, "WarningsText"));
            F("maxUses").Text = "1"; await Settle();
            Check("promotions-editor-warns-limit-below-uses-" + size, ((string)Property(page, "WarningsText")!).Contains("hết lượt ngay khi lưu", StringComparison.Ordinal) && ((string)Property(page, "ChangesText")!).Contains("Lượt cả mã: 200 → 1", StringComparison.Ordinal));
            F("value").Text = "150"; await Settle();
            Check("promotions-editor-blocks-invalid-" + size, !save.Enabled && Hint("value") == "Tối đa 100%." && (long)Property(Property(face, "Version")!, "Value")! == 8);
            ((ComboBox)F("scope")).SelectedIndex = 1; await Settle();
            var include = (Control)Property(page, "IncludePicker")!; var exclude = (Control)Property(page, "ExcludePicker")!;
            var includeKind = (ComboBox)Property(include, "KindBox")!; var includeItem = (ComboBox)Property(include, "ItemBox")!;
            Check("promotions-editor-scope-picker-" + size, include.Visible && exclude.Visible && Chosen(includeKind) == "category" && includeItem.Items.Count > 1 && ((string)Property(include, "HintText")!).StartsWith("Thêm ít nhất", StringComparison.Ordinal) && (string)Property(page, "GateText")! == "Tối đa 100%.",
                new { hint = Property(include, "HintText"), gate = Property(page, "GateText") });
            includeItem.SelectedIndex = 1; await Settle(); ((Button)Property(include, "AddButton")!).PerformClick(); await Settle();
            var picked = ((IEnumerable)Property(include, "Items")!).Cast<object>().ToList();
            var excludeKind = (ComboBox)Property(exclude, "KindBox")!; var excludeItem = (ComboBox)Property(exclude, "ItemBox")!;
            Check("promotions-editor-adds-line-" + size, picked.Count == 1 && (string)Property(picked[0], "Kind")! == "category" && ((string)Property(page, "ChangesText")!).Contains("Phạm vi: Mọi sản phẩm → Dòng ", StringComparison.Ordinal) && Chosen(excludeKind) == "product",
                new { changes = Property(page, "ChangesText") });
            excludeKind.SelectedIndex = 0; await Settle();
            var lineId = (string)Property(picked[0], "Id")!;
            var sameLine = Enumerable.Range(0, excludeItem.Items.Count).FirstOrDefault(i => excludeItem.Items[i] is { } it && (string)Property(it, "Value")! == lineId, -1);
            excludeItem.SelectedIndex = sameLine; await Settle();
            Check("promotions-editor-refuses-both-lists-" + size, sameLine > 0 && !((Button)Property(exclude, "AddButton")!).Enabled && ((string)Property(exclude, "HintText")!).StartsWith("Mục này đang ở danh sách được giảm", StringComparison.Ordinal));
            excludeKind.SelectedIndex = 1; await Settle(); excludeItem.SelectedIndex = 1; await Settle(); ((Button)Property(exclude, "AddButton")!).PerformClick(); await Settle();
            var faceScope = (string)S("Scope", Property(face, "Version"))!;
            Check("promotions-editor-exclusion-in-preview-" + size, ((IEnumerable)Property(exclude, "Items")!).Cast<object>().Count() == 1 && faceScope.Contains(", trừ ", StringComparison.Ordinal) && (string)S("ScopeOut", Property(face, "Version"))! != "", faceScope);
            var editor = Desc(page).Where(c => c.Visible && c.Parent?.Parent?.GetType().Name == "ScrollArea" && c.Parent.Parent.Parent?.Name == "promotionDetail").ToList();
            var body = editor.FirstOrDefault()?.Parent;
            Check("promotions-editor-inside-column-" + size, body is not null && editor.All(c => c.Left >= 0 && c.Right <= body.ClientSize.Width + 1), editor.Where(c => body is not null && c.Right > body.ClientSize.Width + 1).Select(c => new { c.Name, c.Bounds }).Take(4));
            await Capture(main, "promotions-editor-" + size);
            ((Button)Property(page, "CancelButton")!).PerformClick(); await Settle();
            if (Property(page, "Editing") is not null) { Invoke(page, "Cancel"); await Settle(); }
            Check("promotions-cancel-restores-" + size, Property(page, "Editing") is null && (int)Property(Property(face, "Version")!, "No")! == 2 && ((Control)Property(page, "VersionButton")!).Visible);

            // A new code: the code field appears and an existing code is refused before anything is sent.
            if (wide)
            {
                ((Button)Property(page, "CreateButton")!).PerformClick();
                await Until(() => Property(page, "Editing") is not null, "The new code editor did not open."); await Settle();
                F("code").Text = "tetsale"; await Settle();
                Check("promotions-new-code-refuses-existing", Shown("code") && Hint("code").Contains("đã có", StringComparison.Ordinal) && !save.Enabled && save.Text == "Tạo mã");
                F("code").Text = ""; F("value").Text = ""; await Settle();
                Invoke(page, "Cancel"); await Settle();
                Check("promotions-new-code-cancel", Property(page, "Editing") is null);
            }
            await Find("");
        }
        Check("promotions-walk-sends-nothing", !requests.Entries.Skip(startRequests).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));

        // ── Order staff: the same answers, no version button ──
        using (var other = new ApiClient(Url()))
        {
            var actor = await other.LoginAsync("nv01@botzone.local", Password());
            var staffMain = (Form)Create("MainForm", other, actor, false); staffMain.Show(); Fit(staffMain, true);
            try
            {
                var page = await Open(staffMain);
                var search = (TextBox)Property(Property(page, "Search")!, "Box")!; search.Text = "TETSALE"; await Settle();
                Check("promotions-staff-reads-same", ((IEnumerable)Property(page, "Promotions")!).Cast<object>().Count() == data.Count && (int)Property(Property(Property(page, "Face")!, "Version")!, "No")! == 2);
                Check("promotions-staff-has-no-writes", !((Control)Property(page, "VersionButton")!).Visible && !((Control)Property(page, "CreateButton")!).Visible && ((Control)Property(page, "TrialBox")!).Visible);
                await Foreground(staffMain); await Capture(staffMain, "promotions-staff");
            }
            finally { staffMain.Close(); await Until(() => staffMain.IsDisposed || !staffMain.Visible, "The order staff window did not close."); try { await other.LogoutAsync(); } catch (ApiException) { } }
        }
        Fit(main, true);
    }

    private static async Task<List<JsonElement>> Kit_AllRows(ApiClient api)
    {
        var data = await api.GetAsync<JsonElement>("api/admin/data/promotions?q=&page=1&pageSize=100");
        return data.GetProperty("rows").EnumerateArray().Select(x => x.Clone()).ToList();
    }
}
