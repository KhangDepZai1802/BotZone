using System.Collections;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 21 (D96–D101), read only: never saves. The rules shared with the server (pages per role, the last-owner rule,
    // unique staff codes, reason), the lanes and presence against api/admin/data/staff, the history against each saved
    // change, the editor (prefill, before → after, pages, sessions, gate) at 1920, 1366 and 1000 wide, the jump from the
    // audit log, and an API from before D96. Real saves (sessions ended, a change from another session, a lost reply,
    // editing oneself) are the clone runs in docs/ux-audit/acceptance/21-staff.md.
    private async Task StaffChecks(ApiClient api, Form main)
    {
        var view = admin.GetType("BotZone.Admin.WinForms.StaffView")!;
        object? S(string name, params object?[] args) => view.GetMethods(Static).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(null, args);
        var personType = view.GetNestedType("Person", Instance | Static)!; var targetType = view.GetNestedType("Target", Instance | Static)!; var changeType = view.GetNestedType("Change", Instance | Static)!;
        object Target(string code, string role, bool active) => Activator.CreateInstance(targetType, code, role, active)!;
        object Person(object row) => S("Parse", JsonSerializer.SerializeToElement(row))!;
        object Roster(params object[] people) { var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(personType))!; foreach (var p in people) list.Add(p); return list; }
        static string Text(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? (v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString()) : "";
        static int Int(JsonElement row, string key) => int.TryParse(Text(row, key), out var n) ? n : 0;
        static bool On(JsonElement row, string key) => row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        var roleNames = new Dictionary<string, string> { ["owner"] = "Chủ cửa hàng", ["order_staff"] = "Xử lý đơn", ["warehouse_staff"] = "Kho", ["content_staff"] = "Nội dung" };

        // ── The pages a role opens: the menu's own list, which the server's role checks mirror ──
        var access = ((IEnumerable)admin.GetType("BotZone.Admin.WinForms.MainForm")!.GetProperty("ModuleAccess", Static)!.GetValue(null)!).Cast<object>()
            .Select(x => (Key: (string)x.GetType().GetField("Item1")!.GetValue(x)!, Title: (string)x.GetType().GetField("Item2")!.GetValue(x)!, Roles: (string[])x.GetType().GetField("Item3")!.GetValue(x)!)).ToList();
        List<string> Opens(string role) => access.Where(m => m.Roles.Contains(role)).Select(m => m.Title).ToList();
        List<string> Pages(string role, bool active) => ((IEnumerable<string>)S("Pages", role, active)!).ToList();
        var menu = Nav(main, "buttons").Select(x => x.Key).ToHashSet();
        Check("staff-pages-per-role", Pages("owner", true).Count == access.Count && Pages("order_staff", true).SequenceEqual(Opens("order_staff")) && Pages("warehouse_staff", true).SequenceEqual(Opens("warehouse_staff"))
            && Pages("content_staff", true).SequenceEqual(Opens("content_staff")) && access.All(m => menu.Contains(m.Key)) && Pages("order_staff", false).Count == 0,
            new { owner = Pages("owner", true).Count, order = Pages("order_staff", true).Count, warehouse = Pages("warehouse_staff", true).Count, content = Pages("content_staff", true).Count, missingFromMenu = access.Where(m => !menu.Contains(m.Key)).Select(m => m.Key) });
        (List<string> Lost, List<string> Gained, List<string> Kept) Reach(string a, bool aa, string b, bool ba) { var t = S("Reach", a, aa, b, ba)!; return ((List<string>)t.GetType().GetField("Item1")!.GetValue(t)!, (List<string>)t.GetType().GetField("Item2")!.GetValue(t)!, (List<string>)t.GetType().GetField("Item3")!.GetValue(t)!); }
        var move = Reach("order_staff", true, "warehouse_staff", true);
        Check("staff-reach-order-to-warehouse", move.Lost.Contains("Hóa đơn") && move.Gained.Contains("Kho & thiết bị") && move.Kept.Contains("Đơn hàng") && !move.Lost.Intersect(move.Gained).Any()
            && move.Kept.Concat(move.Gained).OrderBy(x => x).SequenceEqual(Opens("warehouse_staff").OrderBy(x => x)) && move.Kept.Concat(move.Lost).OrderBy(x => x).SequenceEqual(Opens("order_staff").OrderBy(x => x)), move);
        var locking = Reach("order_staff", true, "order_staff", false); var unlocking = Reach("order_staff", false, "order_staff", true);
        Check("staff-lock-closes-every-page", locking.Lost.Count == Opens("order_staff").Count && locking.Gained.Count == 0 && unlocking.Gained.Count == Opens("order_staff").Count && unlocking.Lost.Count == 0);

        // ── The server's rules, said before the save ──
        object Row(string id, string code, string role, bool active, string name, int win = 0, int web = 0, object[]? history = null, object[]? live = null) =>
            Person(new { id, staff_code = code, role, active, name, email = id + "@botzone.local", live_winforms = win, live_web = web, live_sessions = live ?? Array.Empty<object>(), history = history ?? Array.Empty<object>() });
        var owner1 = Row("o1", "OWNER", "owner", true, "Chủ 1"); var owner2 = Row("o2", "CH02", "owner", true, "Chủ 2"); var owner2Locked = Row("o2", "CH02", "owner", false, "Chủ 2");
        var nv01 = Row("n1", "NV01", "order_staff", true, "Nhân viên 01"); var nv02 = Row("n2", "NV02", "order_staff", true, "Nhân viên 02", 1, 1);
        string? Owner(object p, object t, object roster) => (string?)S("OwnerProblem", p, t, roster);
        Check("staff-last-owner-rule", Owner(owner1, Target("OWNER", "order_staff", true), Roster(owner1, nv01)) is not null && Owner(owner1, Target("OWNER", "owner", false), Roster(owner1, nv01)) is not null
            && Owner(owner1, Target("CH01", "owner", true), Roster(owner1)) is null && Owner(owner1, Target("OWNER", "order_staff", true), Roster(owner1, owner2)) is null
            && Owner(owner1, Target("OWNER", "order_staff", true), Roster(owner1, owner2Locked)) is not null && Owner(nv01, Target("NV01", "warehouse_staff", false), Roster(owner1, nv01)) is null);
        string? Code(string typed, object p, object roster) => (string?)S("CodeProblem", typed, p, roster);
        Check("staff-code-rule", Code("", nv02, Roster(nv01, nv02)) == "Nhập mã nhân viên." && Code("NV01", nv02, Roster(nv01, nv02))?.Contains("Nhân viên 01") == true
            && Code(" NV02 ", nv02, Roster(nv01, nv02)) is null && Code("NV09", nv02, Roster(nv01, nv02)) is null, Code("NV01", nv02, Roster(nv01, nv02)));
        var reason = admin.GetType("BotZone.Admin.WinForms.SettingsView")!.GetMethod("ReasonProblem", Static)!;
        Check("staff-reason-limits-match-server", reason.Invoke(null, ["abcd"]) is not null && reason.Invoke(null, ["abcde"]) is null && reason.Invoke(null, [new string('x', 2001)]) is not null);
        List<string> Lines(string beforeCode, string beforeRole, bool? beforeActive, string afterCode, string afterRole, bool? afterActive) =>
            (List<string>)S("ChangeLines", Activator.CreateInstance(changeType, null, "", "", "", beforeCode, beforeRole, beforeActive, afterCode, afterRole, afterActive, 0))!;
        Check("staff-change-lines", Lines("NV02", "order_staff", true, "NV02", "warehouse_staff", true).SequenceEqual(["Vai trò: Xử lý đơn → Kho"])
            && Lines("NV03", "order_staff", true, "NV03", "order_staff", false).SequenceEqual(["Khóa tài khoản"]) && Lines("NV03", "order_staff", false, "NV03", "order_staff", true).SequenceEqual(["Mở khóa tài khoản"])
            && Lines("OWNER", "owner", true, "CH01", "owner", true).SequenceEqual(["Mã nhân viên: OWNER → CH01"]) && Lines("NV02", "order_staff", true, "NV02", "order_staff", true).Count == 1
            && Lines("", "", null, "NV09", "content_staff", true).Single().StartsWith("Tạo hồ sơ", StringComparison.Ordinal));
        (string Text, string Tone) Impact(object p, object t, bool self, bool rich) { var r = S("SessionImpact", p, t, self, rich)!; return ((string)r.GetType().GetField("Item1")!.GetValue(r)!, r.GetType().GetField("Item2")!.GetValue(r)!.ToString()!); }
        var two = Impact(nv02, Target("NV02", "warehouse_staff", true), false, true); var none = Impact(nv01, Target("NV01", "warehouse_staff", true), false, true);
        var mine = Impact(owner1, Target("CH01", "owner", true), true, true); var old = Impact(nv02, Target("NV02", "warehouse_staff", true), false, false); var locked = Impact(nv01, Target("NV01", "order_staff", false), false, true);
        Check("staff-session-impact", two.Tone == "Warn" && two.Text.Contains("đang mở 2 phiên") && two.Text.Contains("cả 2 phiên đăng xuất") && two.Text.Contains("1 WinForms") && two.Text.Contains("1 web")
            && none.Tone == "Info" && none.Text.Contains("không có phiên nào") && mine.Tone == "Bad" && mine.Text.Contains("kể cả phiên đang dùng") && old.Tone == "Warn" && old.Text.Contains("chưa cho biết số phiên")
            && locked.Text.Contains("không đăng nhập lại được"), new { two, none, mine, old, locked });
        Check("staff-save-label-names-sessions", (string)S("SaveLabel", nv02, false, true)! == "Lưu, đăng xuất 2 phiên" && (string)S("SaveLabel", nv01, false, true)! == "Lưu thay đổi"
            && (string)S("SaveLabel", owner1, true, true)! == "Lưu và đăng nhập lại" && (string)S("SaveLabel", nv02, false, false)! == "Lưu thay đổi");
        var parsed = Row("n2", "NV02", "order_staff", true, "Nhân viên 02", history: [new { occurred_at = "2026-12-10T10:00:00Z", by_name = "Chủ", reason = "b", before_code = "NV9", before_role = "warehouse_staff", before_active = true, after_role = "order_staff", after_active = true, sessions_ended = 0 },
            new { occurred_at = "2026-12-09T10:00:00Z", by_name = "Chủ", reason = "a", before_code = "NV8", before_role = "order_staff", before_active = true, after_role = "warehouse_staff", after_active = true, sessions_ended = 2 }]);
        var parsedHistory = ((IEnumerable)Property(parsed, "History")!).Cast<object>().ToList();
        Check("staff-history-code-after-each-change", parsedHistory.Count == 2 && (string)Property(parsedHistory[0], "AfterCode")! == "NV02" && (string)Property(parsedHistory[1], "AfterCode")! == "NV9" && (int)Property(parsedHistory[1], "SessionsEnded")! == 2);
        var initials = admin.GetType("BotZone.Admin.WinForms.PersonTile")!.GetMethod("Initials", Static)!;
        Check("staff-initials", (string)initials.Invoke(null, ["Nhân viên 02"])! == "02" && (string)initials.Invoke(null, ["Chủ cửa hàng BotZone"])! == "CB" && (string)initials.Invoke(null, ["Biên tập viên"])! == "BV");

        // ── The page against the server ──
        var data = await api.GetAsync<JsonElement>("api/admin/data/staff?page=1&pageSize=100");
        var rows = data.GetProperty("rows").EnumerateArray().Select(x => x.Clone()).ToList();
        Check("staff-fixture", rows.Count >= 6 && rows.Any(r => !On(r, "active")) && rows.Any(r => r.GetProperty("history").GetArrayLength() > 0) && rows.Any(r => Int(r, "live_winforms") + Int(r, "live_web") > 0)
            && rows.Any(r => r.GetProperty("history").EnumerateArray().Any(h => Int(h, "sessions_ended") > 0)), rows.Select(r => new { code = Text(r, "staff_code"), role = Text(r, "role"), active = On(r, "active"), live = Int(r, "live_winforms") + Int(r, "live_web"), changes = r.GetProperty("history").GetArrayLength() }));
        var me = (string)Property(Field<object>(main, "actor"), "Id")!;
        var other = rows.First(r => Text(r, "id") != me && On(r, "active") && Text(r, "role") == "order_staff");
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        async Task<Control> Open(Form form)
        {
            await Call(form, "NavigateAsync", "staff", null);
            await Until(() => Property(form, "CurrentPage") is Control p && p.GetType().Name == "StaffView" && Idle(p), "Staff page did not load.");
            await Settle(); return (Control)Property(form, "CurrentPage")!;
        }
        static Rectangle In(Control root, Control c) => root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        string Expected(JsonElement r)
        {
            var live = Int(r, "live_winforms") + Int(r, "live_web");
            if (!On(r, "active")) return live > 0 ? $"Đã khóa · còn {live} phiên chưa hết hạn" : "Đã khóa · không đăng nhập được";
            if (live > 0) return $"Đang đăng nhập · {live} phiên";
            return Text(r, "last_sign_in_at").Length > 0 ? "Đăng nhập " : "Chưa đăng nhập lần nào";
        }
        var start = requests.Entries.Count();

        foreach (var size in new[] { "wide", "mid", "compact" })
        {
            Fit(main, size != "compact"); if (size == "mid") main.Size = new Size(Math.Min(1366, Screen.FromControl(main).WorkingArea.Width), Math.Min(768, Screen.FromControl(main).WorkingArea.Height));
            await Foreground(main);
            var page = await Open(main);
            if (Property(page, "Editing") is not null) { ((Button)Property(Property(page, "Editor")!, "CancelButton")!).PerformClick(); await Settle(); }
            Check("staff-not-outdated-" + size, !(bool)Property(page, "Outdated")! && !Desc(page).OfType<DataGridView>().Any());
            var lanes = ((IDictionary)Property(page, "Lanes")!).Values.Cast<Control>().ToList();
            var tiles = ((IDictionary)Property(page, "Tiles")!).Values.Cast<Control>().ToList();
            var wrongLane = new List<object>(); var wrongPresence = new List<object>();
            foreach (var r in rows)
            {
                var tile = tiles.SingleOrDefault(t => (string)Property(Property(t, "Person")!, "Id")! == Text(r, "id"));
                var lane = lanes.Single(l => (string)Property(l, "Role")! == Text(r, "role"));
                if (tile is null || tile.Parent != lane) { wrongLane.Add(new { code = Text(r, "staff_code"), role = Text(r, "role"), lane = tile?.Parent?.Name }); continue; }
                var shown = (string)Property(tile, "PresenceText")!; var expected = Expected(r);
                if (!shown.StartsWith(expected, StringComparison.Ordinal)) wrongPresence.Add(new { code = Text(r, "staff_code"), shown, expected });
                if ((bool)Property(tile, "Self")! != (Text(r, "id") == me)) wrongPresence.Add(new { code = Text(r, "staff_code"), self = Property(tile, "Self") });
            }
            Check("staff-lanes-hold-their-people-" + size, tiles.Count == rows.Count && wrongLane.Count == 0 && lanes.All(l => ((IEnumerable)Property(l, "People")!).Cast<object>().Count() == rows.Count(r => Text(r, "role") == (string)Property(l, "Role")!)), wrongLane);
            Check("staff-presence-matches-server-" + size, wrongPresence.Count == 0, wrongPresence);
            // Lanes: four side by side when there is room, otherwise two by two; nothing beyond the page.
            var tops = lanes.Select(l => In(page, l).Top).Distinct().Count();
            var board = (Control)Field<Control>(page, "board");
            var boardLogical = (int)((board.Width - Math.Round(16 * page.DeviceDpi / 96f)) * 96f / Math.Max(96, page.DeviceDpi));
            Check("staff-lane-columns-" + size, (boardLogical >= 1000 ? tops == 1 : boardLogical >= 520 ? tops == 2 : tops == 4) && lanes.All(l => In(page, l).Right <= page.ClientSize.Width), new { tops, board = board.Width, dpi = page.DeviceDpi });
            // Text measured on each control's own device at its real DPI, as it is painted.
            var cut = new List<object>();
            foreach (var lane in lanes)
            {
                using var g = lane.CreateGraphics(); var title = roleNames[(string)Property(lane, "Role")!];
                var need = TextRenderer.MeasureText(g, title, new Font("Segoe UI Semibold", 12f), Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + lane.LogicalToDeviceUnits(16 + 40);
                if (need > lane.Width) cut.Add(new { lane = title, need, lane.Width });
            }
            foreach (var tile in tiles)
            {
                using var g = tile.CreateGraphics(); var p = Property(tile, "Person")!; var name = (string)Property(p, "Name")!;
                var tags = ((bool)Property(p, "Active")! ? 0 : 70) + ((bool)Property(tile, "Self")! ? 44 : 0);
                var need = TextRenderer.MeasureText(g, name, new Font("Segoe UI Semibold", 10.5f), Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + tile.LogicalToDeviceUnits(10 + 38 + 12 + 10 + tags);
                if (need > tile.Width) cut.Add(new { name, need, tile.Width });
                // The presence line keeps its time: avatar, dot and padding take 84 logical points.
                var kitType = admin.GetType("BotZone.Admin.WinForms.Kit")!; var presence = (string)Property(tile, "PresenceText")!;
                var liveLine = presence.StartsWith("Đang đăng nhập", StringComparison.Ordinal);
                var pf = (Font)(kitType.GetProperty(liveLine ? "SmallStrong" : "Small", Static)?.GetValue(null) ?? kitType.GetField(liveLine ? "SmallStrong" : "Small", Static)!.GetValue(null))!;
                var presenceNeed = TextRenderer.MeasureText(g, presence, pf, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + tile.LogicalToDeviceUnits(84);
                if (presenceNeed > tile.Width) cut.Add(new { presence, need = presenceNeed, tile.Width });
            }
            Check("staff-names-not-cut-" + size, cut.Count == 0, cut);
            // History: every saved change the server returned, newest first, each with what it ended and why.
            var entries = ((IEnumerable)Property(Property(page, "History")!, "Entries")!).Cast<object>().ToList();
            var expectedEntries = rows.SelectMany(r => r.GetProperty("history").EnumerateArray().Select(h => (r, h))).ToList();
            var historyWrong = new List<object>();
            foreach (var (r, h) in expectedEntries)
            {
                var at = DateTimeOffset.Parse(Text(h, "occurred_at"), CultureInfo.InvariantCulture);
                var entry = entries.SingleOrDefault(e => (string)Property(Property(e, "Person")!, "Id")! == Text(r, "id") && (DateTimeOffset?)Property(Property(e, "Change")!, "At") == at);
                if (entry is null) { historyWrong.Add(new { code = Text(r, "staff_code"), at, missing = true }); continue; }
                var lines = (List<string>)admin.GetType("BotZone.Admin.WinForms.StaffHistory")!.GetMethod("Lines", Static)!.Invoke(null, [entry])!;
                var ended = Int(h, "sessions_ended");
                var ok = lines[^1] == (ended > 0 ? $"Đăng xuất {ended} phiên đang mở" : "Không có phiên nào đang mở") && (string)Property(Property(entry, "Change")!, "Reason")! == Text(h, "reason") && (string)Property(Property(entry, "Change")!, "By")! == Text(h, "by_name");
                if (Text(h, "before_role") != Text(h, "after_role") && !lines.Contains($"Vai trò: {roleNames[Text(h, "before_role")]} → {roleNames[Text(h, "after_role")]}")) ok = false;
                if (Text(h, "before_active") != Text(h, "after_active") && !lines.Contains(On(h, "after_active") ? "Mở khóa tài khoản" : "Khóa tài khoản")) ok = false;
                if (!ok) historyWrong.Add(new { code = Text(r, "staff_code"), at, lines, ended });
            }
            var whens = entries.Select(e => (DateTimeOffset?)Property(Property(e, "Change")!, "At") ?? DateTimeOffset.MinValue).ToList();
            Check("staff-history-every-change-" + size, entries.Count == expectedEntries.Count && historyWrong.Count == 0 && whens.Zip(whens.Skip(1)).All(x => x.First >= x.Second), new { entries = entries.Count, expected = expectedEntries.Count, wrong = historyWrong.Take(5) });
            // The width the page hands Kit.Draw must hold the text as Kit.Draw paints it, side padding included.
            var kit = admin.GetType("BotZone.Admin.WinForms.Kit")!; var fit = admin.GetType("BotZone.Admin.WinForms.TextFit")!.GetMethod("Line", Static)!;
            Font KitFont(string n) => (Font)(kit.GetProperty(n, Static)?.GetValue(null) ?? kit.GetField(n, Static)!.GetValue(null))!;
            var paintFlags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            var narrow = new List<object>();
            void Given(Control on, string text, Font font)
            {
                using var g = on.CreateGraphics();
                var given = (int)fit.Invoke(null, [g, text, font])!; var painted = TextRenderer.MeasureText(g, text, font, Size.Empty, paintFlags).Width;
                if (given < painted) narrow.Add(new { text, given, painted });
            }
            foreach (var lane in lanes) Given(lane, roleNames[(string)Property(lane, "Role")!], KitFont("Section"));
            var historyControl = (Control)Property(page, "History")!;
            foreach (var e in entries.Take(6)) Given(historyControl, (string)kit.GetMethod("Moment", Static)!.Invoke(null, [(DateTimeOffset?)Property(Property(e, "Change")!, "At")])!, KitFont("Small"));
            Check("staff-width-as-painted-" + size, narrow.Count == 0, narrow);
            await Capture(main, "staff-" + size);

            // ── The change in place, for an order staff member: nothing is sent ──
            object Who(string id) => ((IEnumerable)Property(page, "People")!).Cast<object>().Single(p => (string)Property(p, "Id")! == id);
            async Task Choose(string id) { view.GetMethod("Choose", Instance)!.Invoke(page, [Who(id)]); await Settle(); }
            await Choose(Text(other, "id"));
            var editor = (Control)Property(page, "Editor")!;
            T E<T>(string name) => (T)Property(editor, name)!;
            var roles = ((IDictionary)Property(editor, "RoleChoices")!).Values.Cast<Button>().ToList();
            Button RoleTile(string role) => roles.Single(b => (string)Property(b, "Value")! == role);
            var draft = Property(page, "Editing");
            Check("staff-editor-opens-on-person-" + size, draft is not null && editor.Visible && (string)Property(Property(draft, "Base")!, "Id")! == Text(other, "id") && (bool)Property(RoleTile("order_staff"), "On")!
                && (bool)Property(E<Button>("ActiveChoice"), "On")! && E<TextBox>("CodeBox").Text == Text(other, "staff_code") && E<string>("TitleText").Contains(Text(other, "name")));
            Check("staff-editor-nothing-to-save-" + size, !E<Button>("SaveButton").Enabled && E<string>("GateText") == "Chưa đổi gì để lưu.", E<string>("GateText"));
            var live = Int(other, "live_winforms") + Int(other, "live_web");
            Check("staff-editor-sessions-from-server-" + size, live > 0 ? E<string>("SessionText").Contains($"đang mở {live} phiên") && E<Button>("SaveButton").Text == $"Lưu, đăng xuất {live} phiên"
                : E<string>("SessionText").Contains("không có phiên nào đang mở") && E<Button>("SaveButton").Text == "Lưu thay đổi", new { live, text = E<string>("SessionText"), button = E<Button>("SaveButton").Text });
            RoleTile("warehouse_staff").PerformClick(); await Settle();
            var chips = ((IEnumerable)Property(E<object>("PageChips"), "Chips")!).Cast<object>().Select(c => (string)c.GetType().GetField("Item1")!.GetValue(c)!).ToList();
            var lost = Opens("order_staff").Except(Opens("warehouse_staff")).ToList(); var gained = Opens("warehouse_staff").Except(Opens("order_staff")).ToList();
            Check("staff-editor-before-after-" + size, E<string>("Changes") == "Vai trò: Xử lý đơn → Kho" && chips.Count == lost.Count + gained.Count && lost.All(x => chips.Contains("− " + x)) && gained.All(x => chips.Contains("+ " + x))
                && E<string>("PagesTitle") == $"Trang mở được: mất {lost.Count}, thêm {gained.Count}", new { changes = E<string>("Changes"), chips, title = E<string>("PagesTitle") });
            Check("staff-editor-needs-reason-" + size, !E<Button>("SaveButton").Enabled && E<string>("GateText") == "Cần lý do để lưu.", E<string>("GateText"));
            E<TextBox>("ReasonBox").Text = "Kiểm tra trình đổi quyền"; await Settle();
            Check("staff-editor-ready-with-reason-" + size, E<Button>("SaveButton").Enabled && E<string>("GateText").Length == 0);
            var taken = rows.First(r => Text(r, "id") != Text(other, "id"));
            E<TextBox>("CodeBox").Text = Text(taken, "staff_code"); await Settle();
            Check("staff-editor-code-taken-" + size, !E<Button>("SaveButton").Enabled && E<string>("GateText") == "Sửa mã nhân viên để lưu." && E<string>("CodeHint").Contains(Text(taken, "name")), E<string>("CodeHint"));
            E<TextBox>("CodeBox").Text = Text(other, "staff_code"); await Settle();
            E<Button>("LockChoice").PerformClick(); await Settle();
            Check("staff-editor-lock-closes-pages-" + size, E<string>("PagesTitle") == "Trang mở được: không trang nào khi đã khóa" && E<string>("Changes").Contains("Khóa tài khoản") && E<string>("SessionText").Contains("không đăng nhập lại được"), new { title = E<string>("PagesTitle"), changes = E<string>("Changes") });
            // A half-made change is not dropped by a click on someone else.
            await Choose(me);
            Check("staff-editor-keeps-unsaved-change-" + size, Property(page, "Editing") is { } still && (string)Property(Property(still, "Base")!, "Id")! == Text(other, "id"));
            var outside = Desc(editor).Where(c => c.Visible && c.Parent == editor && !editor.ClientRectangle.Contains(c.Bounds)).Select(c => new { c.Name, c.Bounds }).ToList();
            var historyCard = Field<Control>(page, "historyCard");
            var beside = (bool)Property(page, "Beside")!;
            Check("staff-editor-layout-" + size, outside.Count == 0 && In(page, editor).Right <= page.ClientSize.Width && (beside ? In(page, historyCard).Left >= In(page, editor).Right && In(page, historyCard).Top == In(page, editor).Top : In(page, historyCard).Top >= In(page, editor).Bottom)
                && beside == (size == "wide"), new { outside, beside, editor = In(page, editor), history = In(page, historyCard) });
            await Capture(main, "staff-editor-" + size);
            E<Button>("CancelButton").PerformClick(); await Settle();
            Check("staff-editor-cancel-" + size, Property(page, "Editing") is null && !editor.Visible);

            // ── Oneself, the only owner: told before, and the last-owner rule blocks a demotion ──
            await Choose(me);
            Check("staff-self-warned-" + size, Property(page, "Editing") is not null && E<object>("SessionTone").ToString() == "Bad" && E<Button>("SaveButton").Text == "Lưu và đăng nhập lại");
            RoleTile("order_staff").PerformClick(); await Settle();
            var owners = rows.Count(r => Text(r, "role") == "owner" && On(r, "active"));
            Check("staff-last-owner-blocks-" + size, owners > 1 || E<string>("OwnerText").Length > 0 && !E<Button>("SaveButton").Enabled && E<string>("GateText") == "Cần giữ một chủ cửa hàng.", new { owners, text = E<string>("OwnerText") });
            if (size == "wide") await Capture(main, "staff-last-owner");
            E<Button>("CancelButton").PerformClick(); await Settle();
        }

        // From the audit log: the person opens with the change ready.
        Fit(main, true);
        await Call(main, "OpenRecordAsync", "staff", Text(other, "id")); await Settle();
        var focused = (Control)Property(main, "CurrentPage")!;
        Check("staff-open-from-audit", focused.GetType().Name == "StaffView" && Property(focused, "Editing") is { } opened && (string)Property(Property(opened, "Base")!, "Id")! == Text(other, "id"));
        ((Button)Property(Property(focused, "Editor")!, "CancelButton")!).PerformClick(); await Settle();
        Check("staff-walk-sends-nothing", !requests.Entries.Skip(start).Any(e => e.Path.Contains("commands", StringComparison.OrdinalIgnoreCase)));

        // An API from before D96: the lanes still work, the page says what it cannot know.
        if (Environment.GetEnvironmentVariable("BOTZONE_OLD_API_URL") is { Length: > 0 } oldUrl)
        {
            using var oldClient = new ApiClient(oldUrl);
            var oldActor = await oldClient.LoginAsync("owner@botzone.local", Password());
            var oldMain = (Form)Create("MainForm", oldClient, oldActor, false); oldMain.Show(); Fit(oldMain, true);
            try
            {
                var page = await Open(oldMain);
                var banner = Field<Control>(page, "banner");
                var tiles = ((IDictionary)Property(page, "Tiles")!).Values.Cast<Control>().ToList();
                var history = Property(page, "History")!;
                Check("staff-old-api-says-so", (bool)Property(page, "Outdated")! && banner.Visible && tiles.Count >= 6
                    && tiles.All(t => (string)Property(t, "PresenceText")! is "Chưa rõ phiên (API bản cũ)" or "Đã khóa · không đăng nhập được") && ((IEnumerable)Property(history, "Entries")!).Cast<object>().Count() == 0);
                await Foreground(oldMain); await Capture(oldMain, "staff-old-api");
            }
            finally { oldMain.Close(); await Until(() => oldMain.IsDisposed || !oldMain.Visible, "The old-API window did not close."); try { await oldClient.LogoutAsync(); } catch (ApiException) { } }
        }
        Fit(main, true);
    }
}
