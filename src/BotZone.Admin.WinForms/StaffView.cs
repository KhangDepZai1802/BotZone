using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 21 · Nhân viên &amp; quyền (D96–D101). Who holds which role, laid out as one lane per role, each person with
/// whether they are signed in right now. Choosing a person opens the change in place: the role and state before and
/// after, the pages they gain and lose, and the sessions the save will end. <c>update_staff</c> ends every session of
/// the account, so the page says so with the real count before the save, and the save button names it. The history
/// below says who changed whom, why, and how many sessions that ended.
/// </summary>
internal sealed class StaffView : WorkspacePage
{
    internal sealed record Session(string Client, DateTimeOffset? Started);
    internal sealed record Change(DateTimeOffset? At, string ById, string By, string Reason, string BeforeCode, string BeforeRole, bool? BeforeActive, string AfterCode, string AfterRole, bool? AfterActive, int SessionsEnded);
    internal sealed record Person(string Id, string Code, string Role, bool Active, string Name, string Email, int LiveWinForms, int LiveWeb, IReadOnlyList<Session> Live,
        DateTimeOffset? LastSignIn, string LastClient, int ChangeCount, IReadOnlyList<Change> History)
    {
        internal int LiveCount => LiveWinForms + LiveWeb;
    }
    internal sealed record Target(string Code, string Role, bool Active);

    /// <summary>One person being changed: the account as it was when the change was opened, and what is chosen.</summary>
    internal sealed class Draft(Person person)
    {
        internal Person Base { get; set; } = person;
        internal string Role { get; set; } = person.Role;
        internal bool Active { get; set; } = person.Active;
        internal string Note { get; set; } = "";
        internal Tone NoteTone { get; set; } = Tone.Info;
    }

    internal static readonly string[] Roles = ["owner", "order_staff", "warehouse_staff", "content_staff"];
    internal static string RoleName(string role) => role switch { "owner" => "Chủ cửa hàng", "order_staff" => "Xử lý đơn", "warehouse_staff" => "Kho", "content_staff" => "Nội dung", _ => role };
    internal static string RoleJob(string role) => role switch
    {
        "owner" => "Toàn quyền: duyệt, tiền, cài đặt, nhân viên", "order_staff" => "Đơn, thanh toán, trả hàng, hoàn tiền, khách",
        "warehouse_staff" => "Kho, nhập hàng, kiểm kê, bàn giao đơn", "content_staff" => "Sản phẩm, trang chủ, ảnh, ưu đãi", _ => ""
    };
    internal static Color RoleColor(string role) => role switch { "owner" => Ui.Primary, "order_staff" => Kit.Blue, "warehouse_staff" => Kit.Available, "content_staff" => Kit.Check, _ => Ui.Muted };

    /// <summary>The pages a role opens, in menu order, from the same list that builds the menu. A locked account opens none.</summary>
    internal static List<string> Pages(string role, bool active = true) => active ? MainForm.ModuleAccess.Where(m => m.Roles.Contains(role)).Select(m => m.Title).ToList() : [];
    internal static (List<string> Lost, List<string> Gained, List<string> Kept) Reach(string fromRole, bool fromActive, string toRole, bool toActive)
    {
        var before = Pages(fromRole, fromActive); var after = Pages(toRole, toActive);
        return (before.Except(after).ToList(), after.Except(before).ToList(), after.Intersect(before).ToList());
    }

    internal static bool Same(Person p, Target t) => p.Code == t.Code.Trim() && p.Role == t.Role && p.Active == t.Active;
    /// <summary>The staff code is unique on the server; say whose it is before the save fails.</summary>
    internal static string? CodeProblem(string typed, Person p, IEnumerable<Person> roster)
    {
        var code = typed.Trim();
        if (code.Length == 0) return "Nhập mã nhân viên.";
        var other = roster.FirstOrDefault(x => x.Id != p.Id && x.Code == code);
        return other is null ? null : $"Mã {code} đang là của {other.Name}.";
    }
    /// <summary>The server keeps at least one active owner (update_staff). The same rule, said before the save.</summary>
    internal static string? OwnerProblem(Person p, Target t, IEnumerable<Person> roster) =>
        p.Role == "owner" && p.Active && (t.Role != "owner" || !t.Active) && !roster.Any(x => x.Id != p.Id && x.Role == "owner" && x.Active)
            ? $"Phải giữ ít nhất một chủ cửa hàng đang hoạt động. {p.Name} là chủ duy nhất, nên chưa đổi vai trò hay khóa được. Cho một người khác vai trò Chủ cửa hàng trước."
            : null;

    internal static string Clock(DateTimeOffset? at) => at is null ? "" : at.Value.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm", CultureInfo.InvariantCulture);
    /// <summary>"hôm nay 20:48", "hôm qua 08:10" or the date, in shop time.</summary>
    internal static string When(DateTimeOffset? at, DateTimeOffset now)
    {
        if (at is null) return "";
        var local = at.Value.ToOffset(TimeSpan.FromHours(7)); var today = now.ToOffset(TimeSpan.FromHours(7)).Date;
        return local.Date == today ? "hôm nay " + Clock(at) : local.Date == today.AddDays(-1) ? "hôm qua " + Clock(at) : local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }
    internal static string ClientName(string client) => client == "web" ? "web" : "WinForms";
    /// <summary>"1 WinForms từ 20:48, 1 web từ 19:02": each client with its oldest open session.</summary>
    internal static string Clients(Person p)
    {
        var parts = new List<string>();
        foreach (var (client, count) in new[] { ("winforms", p.LiveWinForms), ("web", p.LiveWeb) })
        {
            if (count == 0) continue;
            var first = p.Live.Where(s => s.Client == client).Select(s => s.Started).Where(s => s is not null).DefaultIfEmpty(null).Min();
            parts.Add($"{count} {ClientName(client)}" + (first is null ? "" : $" từ {Clock(first)}"));
        }
        return string.Join(", ", parts);
    }
    internal static string Presence(Person p, bool rich, DateTimeOffset now) =>
        !p.Active ? (rich && p.LiveCount > 0 ? $"Đã khóa · còn {p.LiveCount} phiên chưa hết hạn" : "Đã khóa · không đăng nhập được")
        : !rich ? "Chưa rõ phiên (API bản cũ)"
        : p.LiveCount > 0 ? $"Đang đăng nhập · {p.LiveCount} phiên"
        : p.LastSignIn is { } last ? $"Đăng nhập {When(last, now)}"
        : "Chưa đăng nhập lần nào";

    /// <summary>What saving will do to the sessions of this account, said before the save.</summary>
    internal static (string Text, Tone Tone) SessionImpact(Person p, Target t, bool self, bool rich)
    {
        var after = t.Active ? " Lần đăng nhập tới dùng quyền mới." : " Đã khóa thì không đăng nhập lại được cho tới khi mở khóa.";
        if (self) return ("Bạn đang sửa tài khoản của chính mình. Lưu xong, mọi phiên của bạn đăng xuất, kể cả phiên đang dùng; bạn phải đăng nhập lại.", Tone.Bad);
        if (!rich) return ($"Mọi phiên đang mở của {p.Name} sẽ đăng xuất ngay. API bản cũ chưa cho biết số phiên." + after, Tone.Warn);
        if (p.LiveCount == 0) return ($"{p.Name} không có phiên nào đang mở." + after, Tone.Info);
        var all = p.LiveCount == 1 ? "phiên này" : $"cả {p.LiveCount} phiên";
        return ($"{p.Name} đang mở {p.LiveCount} phiên: {Clients(p)}. Lưu xong, {all} đăng xuất ngay; việc đang làm dở chưa gửi trên đó sẽ mất." + after, Tone.Warn);
    }
    internal static string SaveLabel(Person p, bool self, bool rich) => self ? "Lưu và đăng nhập lại" : rich && p.LiveCount > 0 ? $"Lưu, đăng xuất {p.LiveCount} phiên" : "Lưu thay đổi";

    /// <summary>What one saved change did, one line each, in the words of the page.</summary>
    internal static List<string> ChangeLines(Change c)
    {
        if (c.BeforeRole.Length == 0) return [$"Tạo hồ sơ nhân viên: {RoleName(c.AfterRole)}" + (c.AfterActive == false ? ", đang khóa" : "")];
        var lines = new List<string>();
        if (c.BeforeRole != c.AfterRole && c.AfterRole.Length > 0) lines.Add($"Vai trò: {RoleName(c.BeforeRole)} → {RoleName(c.AfterRole)}");
        if (c.BeforeActive is { } was && c.AfterActive is { } now && was != now) lines.Add(now ? "Mở khóa tài khoản" : "Khóa tài khoản");
        if (c.AfterCode.Length > 0 && c.BeforeCode != c.AfterCode) lines.Add($"Mã nhân viên: {c.BeforeCode} → {c.AfterCode}");
        if (lines.Count == 0) lines.Add("Lưu lại, không đổi vai trò hay trạng thái");
        return lines;
    }
    internal static string Ended(int sessions) => sessions > 0 ? $"Đăng xuất {sessions} phiên đang mở" : "Không có phiên nào đang mở";

    internal static Person Parse(JsonElement row)
    {
        static bool? Flag(JsonElement r, string key) => r.TryGetProperty(key, out var v) ? v.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, JsonValueKind.String => v.GetString() == "true" ? true : v.GetString() == "false" ? false : null, _ => null } : null;
        var code = Ui.Text(row, "staff_code");
        var live = new List<Session>();
        if (row.TryGetProperty("live_sessions", out var l) && l.ValueKind == JsonValueKind.Array)
            foreach (var s in l.EnumerateArray()) live.Add(new(Ui.Text(s, "client"), Kit.When(s, "started_at")));
        var history = new List<Change>();
        if (row.TryGetProperty("history", out var h) && h.ValueKind == JsonValueKind.Array)
            foreach (var c in h.EnumerateArray())
                history.Add(new(Kit.When(c, "occurred_at"), Ui.Text(c, "by_id"), Ui.Text(c, "by_name"), Ui.Text(c, "reason"), Ui.Text(c, "before_code"), Ui.Text(c, "before_role"), Flag(c, "before_active"),
                    "", Ui.Text(c, "after_role"), Flag(c, "after_active"), Kit.Int(c, "sessions_ended")));
        history = history.OrderByDescending(x => x.At ?? DateTimeOffset.MinValue).ToList();
        // The audit row keeps the code before each change; the code after is the one before the next change, or today's.
        for (var i = 0; i < history.Count; i++) history[i] = history[i] with { AfterCode = i == 0 ? code : history[i - 1].BeforeCode };
        return new(Ui.Text(row, "id", "user_id"), code, Ui.Text(row, "role"), Flag(row, "active") ?? true, Ui.Text(row, "name"), Ui.Text(row, "email"),
            Kit.Int(row, "live_winforms"), Kit.Int(row, "live_web"), live, Kit.When(row, "last_sign_in_at"), Ui.Text(row, "last_sign_in_client"), Kit.Int(row, "change_count"), history);
    }

    private readonly Actor actor;
    private readonly List<Person> people = [];
    private readonly ScrollArea board = new(Ui.Paper);
    private readonly Notice banner = new("staffBanner");
    private readonly Dictionary<string, RoleLane> lanes = [];
    private readonly Dictionary<string, PersonTile> tiles = [];
    private readonly StaffEditor editor;
    private readonly Card historyCard = new() { Title = "Lịch sử đổi quyền", Name = "staffHistory", BodyInset = 14 };
    private readonly StaffHistory history = new() { Name = "staffHistoryList" };
    private readonly EmptyPanel empty = new("staffEmpty");
    private Draft? draft;
    private string selected = "";
    private bool saving, rich = true, beside;

    internal IReadOnlyList<Person> People => people;
    internal Draft? Editing => draft;
    internal StaffEditor Editor => editor;
    internal StaffHistory History => history;
    internal bool Outdated => !rich;
    internal bool Beside => beside;
    internal string Selected => selected;
    internal IReadOnlyDictionary<string, RoleLane> Lanes => lanes;
    internal IReadOnlyDictionary<string, PersonTile> Tiles => tiles;
    internal Actor Actor => actor;

    internal StaffView(ApiClient api, Actor actor) : base(api, "Nhân viên & quyền")
    {
        this.actor = actor;
        Subtitle = "Ai được mở trang nào. Đổi vai trò hay khóa tài khoản thì mọi phiên của người đó đăng xuất ngay.";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        board.Body.BackColor = Ui.Paper;
        board.Body.Controls.Add(banner);
        foreach (var role in Roles) { var lane = new RoleLane(role) { Name = "lane_" + role }; lanes[role] = lane; board.Body.Controls.Add(lane); }
        editor = new StaffEditor(this) { Name = "staffEditor", Visible = false };
        board.Body.Controls.Add(editor);
        historyCard.SetBody(history); board.Body.Controls.Add(historyCard);
        Controls.Add(board); Controls.Add(empty);
    }

    public override Task RefreshAsync() => LoadLatestAsync(Read, Apply);
    private Task<JsonElement> Read(CancellationToken token) => Api.GetAsync<JsonElement>("api/admin/data/staff?page=1&pageSize=100", token);

    private void Apply(JsonElement data)
    {
        var rows = Ui.Rows(data);
        // A server before D96 returns only code, role, state, name and e-mail: no sessions and no history.
        rich = rows.Count == 0 || rows.Any(r => r.TryGetProperty("live_sessions", out _));
        people.Clear();
        people.AddRange(rows.Select(Parse).Where(p => p.Id.Length > 0).OrderBy(p => Array.IndexOf(Roles, p.Role) is var i and >= 0 ? i : 9).ThenBy(p => p.Active ? 0 : 1).ThenBy(p => p.Code, StringComparer.Ordinal));
        banner.Show(rich ? "" : "API đang chạy bản cũ nên chưa cho biết ai đang đăng nhập và lịch sử đổi quyền. Vẫn đổi quyền được; mọi phiên đang mở của người được sửa sẽ đăng xuất. Chạy lại API từ mã nguồn hiện tại rồi bấm Làm mới.", Tone.Warn);
        empty.Visible = people.Count == 0;
        if (people.Count == 0) empty.Set("Chưa có nhân viên", "Máy chủ chưa có hồ sơ nhân viên nào. Chạy dữ liệu khởi tạo rồi bấm Làm mới.", "Làm mới", () => _ = RefreshAsync());
        var now = DateTimeOffset.UtcNow;
        foreach (var gone in tiles.Keys.Except(people.Select(p => p.Id)).ToList()) { tiles[gone].Parent?.Controls.Remove(tiles[gone]); tiles[gone].Dispose(); tiles.Remove(gone); }
        foreach (var p in people)
        {
            if (!tiles.TryGetValue(p.Id, out var tile)) { tile = new PersonTile(this) { Name = "person_" + p.Code }; tiles[p.Id] = tile; }
            tile.Name = "person_" + p.Code;
            tile.Set(p, p.Id == actor.Id, rich, Presence(p, rich, now), p.Id == selected);
        }
        foreach (var (role, lane) in lanes) lane.Set(people.Where(p => p.Role == role).Select(p => tiles[p.Id]).ToList(), Pages(role).Count);
        if (draft is not null)
        {
            var fresh = people.FirstOrDefault(p => p.Id == draft.Base.Id);
            if (fresh is null) { draft = null; editor.Close(); Status.ForeColor = Ui.Warning; Status.Text = "Tài khoản đang sửa không còn trong danh sách nhân viên. Chưa ghi gì."; }
            else if (!saving) Reconcile(draft, fresh);
        }
        history.Set(people.SelectMany(p => p.History.Select(c => new StaffHistory.Entry(p, c))).OrderByDescending(e => e.Change.At ?? DateTimeOffset.MinValue).ToList(), selected, rich);
        historyCard.Note = rich ? "12 lần gần nhất mỗi người" : "";
        if (draft is not null) editor.Update(draft, saving);
        if (!rich) { Status.ForeColor = Ui.Warning; Status.Text = "API bản cũ: chưa có phiên đăng nhập và lịch sử đổi quyền (D96)."; }
        else if (!saving && draft?.Note.Length is null or 0) { Status.ForeColor = Ui.Muted; Status.Text = people.Count > 0 ? $"{people.Count} người · {people.Count(p => p.Active && p.LiveCount > 0)} đang đăng nhập · cập nhật lúc {DateTimeOffset.Now:HH:mm}." : ""; }
        Rearrange();
    }

    /// <summary>
    /// The account changed since the change was opened (another owner saved, or a reply was lost and the save did land).
    /// What is chosen stays; "before" moves to the new account, and nothing is sent until the owner saves again.
    /// </summary>
    private bool Reconcile(Draft d, Person fresh)
    {
        var old = d.Base; d.Base = fresh;
        if (old.Code == fresh.Code && old.Role == fresh.Role && old.Active == fresh.Active) return true;
        var change = fresh.History.FirstOrDefault();
        var who = change is null ? "Phiên khác" : $"{change.By} ({Clock(change.At)})";
        var lines = change is null ? $"{RoleName(fresh.Role)}, {(fresh.Active ? "đang hoạt động" : "đã khóa")}" : string.Join("; ", ChangeLines(change));
        if (Same(fresh, Chosen(d)))
        {
            d.Note = $"{who} vừa lưu đúng thay đổi bạn chọn cho {fresh.Name} ({lines}). Không cần lưu thêm."; d.NoteTone = Tone.Good;
            return false;
        }
        d.Note = $"{who} vừa đổi {fresh.Name} ({lines}). Phần \"trước\" đã theo bản mới; lựa chọn của bạn vẫn giữ, chưa ghi gì. Xem lại rồi bấm Lưu."; d.NoteTone = Tone.Warn;
        return false;
    }

    internal Target Chosen(Draft d) => new(editor.Code, d.Role, d.Active);
    internal bool Dirty(Draft d) => !Same(d.Base, Chosen(d)) || editor.Reason.Length > 0;
    internal string? Gate(Draft d)
    {
        var target = Chosen(d);
        if (OwnerProblem(d.Base, target, people) is not null) return "Cần giữ một chủ cửa hàng.";
        if (CodeProblem(editor.Code, d.Base, people) is not null) return "Sửa mã nhân viên để lưu.";
        if (Same(d.Base, target)) return "Chưa đổi gì để lưu.";
        return SettingsView.ReasonProblem(editor.Reason);
    }
    internal bool IsSelf(Person p) => p.Id == actor.Id;
    internal bool Rich => rich;
    internal IReadOnlyList<Person> Roster => people;

    internal void Choose(Person p)
    {
        if (saving) return;
        if (draft is { } d && d.Base.Id != p.Id && Dirty(d))
        {
            Status.ForeColor = Ui.Warning; Status.Text = $"Đang đổi quyền cho {d.Base.Name}. Lưu hoặc hủy trước khi chọn người khác.";
            board.Reveal(editor); Ui.Pulse(editor); return;
        }
        selected = p.Id;
        foreach (var (id, tile) in tiles) tile.Selected = id == p.Id;
        history.Highlight(p.Id);
        if (draft?.Base.Id != p.Id)
        {
            draft = new Draft(p);
            editor.Open(draft);
            Status.ForeColor = Ui.Muted; Status.Text = $"Đang xem quyền của {p.Name}. Chưa ghi gì cho tới khi bấm Lưu.";
        }
        Rearrange(); board.Reveal(editor); editor.FocusFirst();
    }

    internal void Cancel()
    {
        if (draft is null || saving) return;
        Closed(draft.Base.Id);
        Status.ForeColor = Ui.Muted; Status.Text = "Đã đóng, không ghi gì.";
    }

    internal void Typed() { if (draft is not null) { editor.Update(draft, saving); Rearrange(); } }
    internal void Pick(string? role, bool? active)
    {
        if (draft is null || saving) return;
        if (role is not null) draft.Role = role;
        if (active is not null) draft.Active = active.Value;
        editor.Update(draft, saving); Rearrange();
    }

    internal async Task SaveAsync()
    {
        if (draft is not { } d || saving || Gate(d) is not null) return;
        var target = Chosen(d); var reason = editor.Reason; var person = d.Base;
        var input = new Dictionary<string, object?> { ["userId"] = person.Id, ["staffCode"] = target.Code.Trim(), ["role"] = target.Role, ["active"] = target.Active, ["reason"] = reason };
        saving = true; d.Note = ""; var done = false; var self = IsSelf(person);
        try
        {
            using (Ui.Busy(editor.SaveButton, "Đang lưu…"))
            {
                editor.Update(d, true);
                // Read again just before sending: another owner may have changed this account (update_staff checks no
                // version), or a reply lost earlier may have landed. Either way the owner looks again before writing.
                var fresh = await Read(CancellationToken.None);
                if (IsDisposed) return;
                saving = false; Apply(fresh); saving = true;
                if (draft != d) return;
                if (Same(d.Base, target))
                {
                    Api.PendingCommands.Succeeded("update_staff", input);
                    saving = false; Closed(person.Id);
                    Status.ForeColor = Ui.Success; Status.Text = $"{person.Name} đã ở đúng vai trò và trạng thái bạn chọn (lần lưu trước đã tới máy chủ). Không gửi thêm.";
                    return;
                }
                if (d.Base.Code != person.Code || d.Base.Role != person.Role || d.Base.Active != person.Active || Gate(d) is not null)
                {
                    Status.ForeColor = Ui.Warning; Status.Text = Gate(d) ?? $"{person.Name} vừa được đổi ở phiên khác. Xem lại rồi bấm Lưu lần nữa.";
                    return;
                }
                await Api.CommandAsync("update_staff", input, Api.PendingCommands.For("update_staff", input));
                Api.PendingCommands.Succeeded("update_staff", input);
                done = true;
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            var unknown = ex is HttpRequestException or OperationCanceledException;
            d.Note = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Lựa chọn của bạn vẫn giữ. Bấm Lưu lại vẫn an toàn: trang đọc lại trước, và máy chủ nhận ra yêu cầu cũ nên không ghi hay đăng xuất thêm lần nào."
                : Ui.Error(ex) + " Lựa chọn của bạn vẫn giữ.";
            d.NoteTone = unknown ? Tone.Warn : Tone.Bad;
            Status.ForeColor = Ui.Warning; Status.Text = unknown ? $"{person.Name}: chưa rõ kết quả lưu." : $"{person.Name}: chưa lưu được. {Ui.Error(ex)}";
        }
        finally
        {
            saving = false;
            if (!IsDisposed && draft == d) { editor.Update(d, false); Rearrange(); if (!done) editor.FocusSave(); }
        }
        if (!done || IsDisposed) return;
        Closed(person.Id);
        var what = string.Join("; ", ChangeLines(new Change(null, "", "", "", person.Code, person.Role, person.Active, target.Code.Trim(), target.Role, target.Active, 0)));
        if (self)
        {
            // update_staff ended this very session too: the next request fails, and the main window asks to sign in again.
            Status.ForeColor = Ui.Success; Status.Text = $"Đã lưu cho tài khoản của bạn ({what}). Máy chủ đã đăng xuất mọi phiên của bạn, kể cả phiên này: đăng nhập lại để tiếp tục.";
            try { await Api.SessionAsync(); } catch (Exception) { }
            return;
        }
        await RefreshAsync();
        if (IsDisposed) return;
        var now = people.FirstOrDefault(p => p.Id == person.Id);
        var ended = now?.History.FirstOrDefault()?.SessionsEnded;
        Status.ForeColor = Ui.Success;
        Status.Text = $"Đã lưu {person.Name} ({what}). " + (ended is { } n ? (n > 0 ? $"Đã đăng xuất {n} phiên; " : "Không có phiên nào phải đăng xuất; ") : "Mọi phiên đã đăng xuất; ")
            + (target.Active ? "lần đăng nhập tới dùng quyền mới." : "tài khoản không đăng nhập được cho tới khi mở khóa.");
        // The person may now sit in another lane.
        if (tiles.TryGetValue(person.Id, out var tile)) { board.Reveal(tile.Parent ?? tile); tile.Focus(); Ui.Pulse(tile); }
    }

    /// <summary>The change is over (saved, or found already saved): back to the person in their lane, which may be a new one.</summary>
    private void Closed(string id)
    {
        draft = null; editor.Close(); Rearrange();
        if (tiles.TryGetValue(id, out var tile)) { board.Reveal(tile.Parent ?? tile); tile.Focus(); } else board.ToTop();
    }

    /// <summary>From another page (the audit log): show this person, change open.</summary>
    internal async Task FocusAsync(string id)
    {
        if (!HasLoaded) await RefreshAsync();
        if (people.FirstOrDefault(p => p.Id == id) is { } p) Choose(p);
    }

    protected override void Arrange(Rectangle area)
    {
        empty.Bounds = area; board.Visible = !empty.Visible; if (empty.Visible) return;
        board.Bounds = area;
        var gap = this.S(16); var width = board.Width - this.S(16); var y = 0;
        if (banner.Visible) { var h = TextFit.Wrap(banner, banner.Text, banner.Font, width - this.S(24)) + this.S(16); banner.SetBounds(0, 0, width, h); y = h + gap; }
        var logical = this.Logical(width);
        var columns = logical >= 1000 ? 4 : logical >= 520 ? 2 : 1;
        var laneW = (width - gap * (columns - 1)) / columns;
        for (var i = 0; i < Roles.Length; i += columns)
        {
            var row = Roles.Skip(i).Take(columns).Select(r => lanes[r]).ToList();
            var h = row.Max(l => l.Measure(laneW));
            for (var c = 0; c < row.Count; c++) row[c].SetBounds(c * (laneW + gap), y, laneW, h);
            y += h + gap;
        }
        editor.Visible = draft is not null;
        beside = editor.Visible && logical >= 1100;
        if (beside)
        {
            var editorW = (width - gap) * 60 / 100; var historyW = width - editorW - gap;
            var eh = editor.Arrange(editorW, true); editor.SetBounds(0, y, editorW, eh);
            var hh = this.S(48) + history.Measure(historyW - this.S(30)) + this.S(16); historyCard.SetBounds(editorW + gap, y, historyW, hh);
            y += Math.Max(eh, hh) + gap;
        }
        else
        {
            if (editor.Visible) { var eh = editor.Arrange(width, true); editor.SetBounds(0, y, width, eh); y += eh + gap; }
            var hh = this.S(48) + history.Measure(width - this.S(30)) + this.S(16); historyCard.SetBounds(0, y, width, hh); y += hh + gap;
        }
        board.SetHeight(Math.Max(0, y - gap));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S) && draft is not null) { _ = SaveAsync(); return true; }
        if (keyData == Keys.Escape && draft is { } d && !saving && !Dirty(d)) { Cancel(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal override bool CanLeave() => !saving;
    internal override bool HasPendingWrite => saving;
    internal override bool CanClose()
    {
        if (!CanLeave()) return false;
        if (draft is not { } d || !Dirty(d)) return true;
        return MessageBox.Show(FindForm(), $"Đổi quyền cho {d.Base.Name} chưa lưu.\n\nThoát và bỏ thay đổi này?", "Nhân viên chưa lưu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }
}

/// <summary>Text measured on the control's own device, at its real DPI (a measure without one assumes 96 DPI).</summary>
internal static class TextFit
{
    internal static int Wrap(Control owner, string text, Font font, int width)
    {
        if (text.Length == 0) return 0;
        using var g = owner.CreateGraphics();
        return TextRenderer.MeasureText(g, text, font, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
    }
    /// <summary>Single-line width as <see cref="Kit.Draw"/> paints it, side padding included.</summary>
    internal static int Line(Graphics g, string text, Font font) => TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
}

/// <summary>One role as a lane: what it is for, how many pages it opens, and the people holding it.</summary>
internal sealed class RoleLane : Control
{
    private List<PersonTile> people = []; private int pages;
    internal string Role { get; }
    internal IReadOnlyList<PersonTile> People => people;
    internal RoleLane(string role)
    {
        Role = role; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping; AccessibleName = StaffView.RoleName(role);
    }
    private int Header => this.S(88);
    private int Row => this.S(76);
    internal void Set(List<PersonTile> list, int pageCount)
    {
        foreach (var tile in list.Where(t => t.Parent != this)) { tile.Parent?.Controls.Remove(tile); Controls.Add(tile); }
        foreach (var stale in Controls.OfType<PersonTile>().Except(list).ToList()) Controls.Remove(stale);
        people = list; pages = pageCount;
        AccessibleDescription = $"{StaffView.RoleJob(Role)}. Mở {pages} trang. {people.Count} người.";
        PerformLayout(); Invalidate();
    }
    internal int Measure(int width) => Header + Math.Max(1, people.Count) * Row + this.S(8);
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var y = Header;
        foreach (var tile in people) { tile.SetBounds(this.S(6), y, Width - this.S(12), Row - this.S(4)); y += Row; }
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle);
        if (Width < 4 || Height < 4) return;
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var shape = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(shape, this.S(10))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var border = new Pen(Ui.Line); g.DrawPath(border, path); g.SetClip(path); }
        using (var accent = new SolidBrush(StaffView.RoleColor(Role))) g.FillRectangle(accent, 0, 0, Width, this.S(4));
        g.ResetClip();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; var pad = this.S(16);
        var title = StaffView.RoleName(Role); var titleW = TextFit.Line(g, title, Kit.Section);
        Kit.Draw(g, title, Kit.Section, new Rectangle(pad - this.S(3), this.S(12), Math.Min(titleW, Width - pad * 2), this.S(28)), Ui.Ink);
        if (pad + titleW + this.S(48) < Width) Kit.Pill(g, this, people.Count.ToString(CultureInfo.InvariantCulture), Tone.Neutral, pad + titleW + this.S(2), this.S(26));
        Kit.Draw(g, StaffView.RoleJob(Role), Kit.Small, new Rectangle(pad, this.S(40), Width - pad * 2, this.S(20)), Ui.Muted);
        Kit.Draw(g, $"Mở {pages} trang", Kit.SmallStrong, new Rectangle(pad, this.S(60), Width - pad * 2, this.S(20)), StaffView.RoleColor(Role));
        using (var line = new Pen(Ui.Line)) g.DrawLine(line, pad, Header - this.S(4), Width - pad, Header - this.S(4));
        if (people.Count == 0) Kit.Draw(g, "Chưa có ai giữ vai trò này", Kit.Small, new Rectangle(pad, Header, Width - pad * 2, this.S(48)), Ui.Muted);
    }
}

/// <summary>One person in a lane: who, their code, and whether they are signed in now.</summary>
internal sealed class PersonTile : Control
{
    private readonly StaffView view; private bool hover, selected;
    private string presence = ""; private bool self, rich;
    internal StaffView.Person Person { get; private set; } = null!;
    internal string PresenceText => presence;
    internal bool Self => self;
    internal PersonTile(StaffView view)
    {
        this.view = view; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Ui.Surface; TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.PushButton;
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool Selected { get => selected; set { if (selected == value) return; selected = value; Invalidate(); } }
    internal void Set(StaffView.Person person, bool isSelf, bool isRich, string text, bool isSelected)
    {
        Person = person; self = isSelf; rich = isRich; presence = text; selected = isSelected;
        AccessibleName = $"{person.Name}, {person.Code}";
        AccessibleDescription = $"{StaffView.RoleName(person.Role)}. {text}." + (isSelf ? " Tài khoản của bạn." : "") + " Enter để đổi quyền.";
        Invalidate();
    }
    internal static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "?";
        if (words[^1].All(char.IsAsciiDigit)) return words[^1].Length <= 3 ? words[^1] : words[^1][^3..];
        return words.Length == 1 ? words[0][..1].ToUpperInvariant() : (words[0][..1] + words[^1][..1]).ToUpperInvariant();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) view.Choose(Person); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = e.SuppressKeyPress = true; view.Choose(Person); }
        else if (e.KeyCode is Keys.Up or Keys.Down && Parent is RoleLane lane)
        {
            var list = lane.People; var i = list.ToList().IndexOf(this) + (e.KeyCode == Keys.Down ? 1 : -1);
            if (i >= 0 && i < list.Count) { list[i].Focus(); e.Handled = true; }
        }
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Ui.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Person is null) return;
        var box = new Rectangle(0, 0, Width - 1, Height - 1);
        if (selected || hover)
        {
            using var path = FieldPaint.Shape(box, this.S(8)); using var fill = new SolidBrush(selected ? Ui.Soft : Ui.Paper); g.FillPath(fill, path);
            if (selected) { using var edge = new Pen(Ui.Primary, this.S(1.5f)); g.DrawPath(edge, path); }
        }
        var color = Person.Active ? StaffView.RoleColor(Person.Role) : Ui.ControlBorder;
        var d = this.S(38); var avatar = new Rectangle(this.S(10), (Height - d) / 2, d, d);
        using (var fill = new SolidBrush(Person.Active ? Color.FromArgb(36, color) : Ui.Paper)) g.FillEllipse(fill, avatar);
        using (var edge = new Pen(color, this.S(1.5f))) g.DrawEllipse(edge, avatar);
        Kit.Draw(g, Initials(Person.Name), Kit.SmallStrong, avatar, Person.Active ? color : Ui.Muted, TextFormatFlags.HorizontalCenter);
        var x = avatar.Right + this.S(12); var right = Width - this.S(10);
        // Tags first, at the right of the name: they must never be cut.
        var tags = new List<(string Text, Tone Tone)>();
        if (!Person.Active) tags.Add(("Đã khóa", Tone.Bad));
        if (self) tags.Add(("Bạn", Tone.Accent));
        var tagRight = right; var tagWidth = 0;
        foreach (var (text, tone) in tags.AsEnumerable().Reverse()) { var w = Kit.Pill(g, this, text, tone, tagRight, this.S(18), true, selected ? Ui.Surface : null); tagRight -= w + this.S(4); tagWidth += w + this.S(4); }
        Kit.Draw(g, Person.Name, Kit.Strong, new Rectangle(x, this.S(6), Math.Max(0, right - x - tagWidth - this.S(4)), this.S(24)), Person.Active ? Ui.Ink : Ui.Muted);
        Kit.Draw(g, Person.Code + " · " + Person.Email, Kit.Small, new Rectangle(x, this.S(29), right - x, this.S(20)), Ui.Muted);
        var live = rich && Person.Active && Person.LiveCount > 0;
        var dot = this.S(8); var dy = this.S(51) + (this.S(20) - dot) / 2;
        using (var b = new SolidBrush(live ? Kit.Available : Ui.ControlBorder)) g.FillEllipse(b, x, dy, dot, dot);
        Kit.Draw(g, presence, live ? Kit.SmallStrong : Kit.Small, new Rectangle(x + dot + this.S(6), this.S(51), right - x - dot - this.S(6), this.S(20)), live ? Kit.Available : Ui.Muted);
        if (Focused && ShowFocusCues) { using var focus = new Pen(Ui.Focus) { DashStyle = DashStyle.Dot }; g.DrawRectangle(focus, Rectangle.Inflate(box, -2, -2)); }
    }
}

/// <summary>A pressable choice drawn as a card: a title, one line under it, and a mark on the value in use today.</summary>
internal sealed class ChoiceTile : Button
{
    private bool hover, on;
    internal string Value { get; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal string Detail { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool Current { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal Color Accent { get; set; } = Ui.Primary;
    internal ChoiceTile(string value, string title, string detail)
    {
        Value = value; Text = title; Detail = detail; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.RadioButton; UseMnemonic = false;
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool On { get => on; set { on = value; AccessibleDescription = (on ? "Đang chọn. " : "") + (Current ? "Đang dùng. " : "") + Detail; Invalidate(); } }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Left or Keys.Right or Keys.Up or Keys.Down) || Parent is null) return;
        var group = Parent.Controls.OfType<ChoiceTile>().Where(c => c.Visible && Equals(c.Tag, Tag)).OrderBy(c => c.TabIndex).ToList();
        var i = group.IndexOf(this) + (e.KeyCode is Keys.Right or Keys.Down ? 1 : -1);
        if (i >= 0 && i < group.Count) { group[i].Focus(); group[i].PerformClick(); e.Handled = true; }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Surface)) g.FillRectangle(outside, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var path = FieldPaint.Shape(box, this.S(8)))
        {
            using var fill = new SolidBrush(on ? Ui.Soft : hover && Enabled ? Ui.Paper : Ui.Surface); g.FillPath(fill, path);
            using var edge = new Pen(on ? Ui.Primary : Focused && ShowFocusCues ? Ui.Focus : Ui.Line, on ? this.S(1.5f) : 1); g.DrawPath(edge, path);
        }
        var pad = this.S(12); var mark = this.S(16); var one = Detail.Length == 0;
        var top = one ? (Height - this.S(24)) / 2 : this.S(8);
        var circle = new Rectangle(pad, top + this.S(4), mark, mark);
        using (var ring = new Pen(on ? Ui.Primary : Ui.ControlBorder, this.S(1.5f))) g.DrawEllipse(ring, circle);
        if (on) { using var dot = new SolidBrush(Ui.Primary); g.FillEllipse(dot, Rectangle.Inflate(circle, -this.S(4), -this.S(4))); }
        var x = circle.Right + this.S(10); var right = Width - pad;
        if (Current) right -= Kit.Pill(g, this, "Đang dùng", Tone.Neutral, right, top + this.S(12), true) + this.S(6);
        using (var bar = new SolidBrush(Accent)) g.FillRectangle(bar, x, top + this.S(3), this.S(3), this.S(18));
        Kit.Draw(g, Text, Kit.Strong, new Rectangle(x + this.S(8), top, Math.Max(0, right - x - this.S(8)), this.S(24)), Enabled ? Ui.Ink : Ui.Muted);
        if (!one) Kit.Draw(g, Detail, Kit.Small, new Rectangle(x, top + this.S(25), Width - x - pad, this.S(20)), Ui.Muted);
    }
}

/// <summary>Pills that wrap: the pages lost (−) and gained (+).</summary>
internal sealed class ChipFlow : Control
{
    private List<(string Text, Tone Tone)> chips = [];
    internal IReadOnlyList<(string Text, Tone Tone)> Chips => chips;
    internal ChipFlow() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.List; }
    internal void Set(List<(string Text, Tone Tone)> list) { chips = list; AccessibleDescription = string.Join(", ", list.Select(c => c.Text)); Invalidate(); }
    private List<Rectangle> Places(Graphics g, int width)
    {
        var result = new List<Rectangle>(); int x = 0, y = 0, h = this.S(26), gap = this.S(6);
        foreach (var (text, _) in chips)
        {
            var w = Math.Min(width, TextRenderer.MeasureText(g, text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(16));
            if (x > 0 && x + w > width) { x = 0; y += h + gap; }
            result.Add(new Rectangle(x, y, w, h)); x += w + gap;
        }
        return result;
    }
    internal int Measure(int width) { if (chips.Count == 0) return 0; using var g = CreateGraphics(); return Places(g, width).Max(r => r.Bottom); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); var places = Places(g, Width);
        for (var i = 0; i < chips.Count; i++) Kit.Pill(g, this, chips[i].Text, chips[i].Tone, places[i].Left, places[i].Top + places[i].Height / 2);
    }
}

/// <summary>The change for one person, in place: choose the role and state, see before → after and the sessions it ends, give a reason, save.</summary>
internal sealed class StaffEditor : Panel
{
    private readonly StaffView view;
    private readonly Label roleCaption = Kit.Text("Vai trò sau khi lưu", Kit.SmallStrong, Ui.Muted), stateCaption = Kit.Text("Trạng thái", Kit.SmallStrong, Ui.Muted), codeCaption = Kit.Text("Mã nhân viên", Kit.SmallStrong, Ui.Muted),
        codeHint = Kit.Text("", Kit.Small, Ui.Muted), afterCaption = Kit.Text("Thay đổi khi lưu", Kit.SmallStrong, Ui.Muted), changes = Kit.Text("", Kit.Body, Ui.Ink),
        pagesCaption = Kit.Text("", Kit.SmallStrong, Ui.Muted), kept = Kit.Text("", Kit.Small, Ui.Muted), reasonCaption = Kit.Text("Lý do thay đổi", Kit.SmallStrong, Ui.Muted), reasonHint = Kit.Text("", Kit.Small, Ui.Muted),
        gate = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Dictionary<string, ChoiceTile> roles = [];
    private readonly ChoiceTile activeOn, activeOff;
    private readonly TextBox code = new() { Name = "staffCode", AccessibleName = "Mã nhân viên" };
    private readonly TextBox reason = new() { Name = "staffReason", Multiline = true, AccessibleName = "Lý do thay đổi", Height = 48 };
    private readonly Control codeSurface, reasonSurface;
    private readonly ChipFlow pages = new() { Name = "staffPages" };
    private readonly Notice sessions = new("staffSessions"), owner = new("staffOwner"), note = new("staffNote");
    private readonly Button cancel, save;
    private string title = "", pill = ""; private bool filling, built;

    internal Button SaveButton => save;
    internal Button CancelButton => cancel;
    internal TextBox CodeBox => code;
    internal TextBox ReasonBox => reason;
    internal string Code => code.Text;
    internal string Reason => reason.Text.Trim();
    internal string Changes => changes.Text;
    internal string GateText => gate.Text;
    internal string CodeHint => codeHint.Text;
    internal string SessionText => sessions.Visible ? sessions.Text : "";
    internal Tone SessionTone { get; private set; }
    internal string OwnerText => owner.Visible ? owner.Text : "";
    internal string NoteText => note.Visible ? note.Text : "";
    internal string PagesTitle => pagesCaption.Text;
    internal string KeptText => kept.Text;
    internal ChipFlow PageChips => pages;
    internal IReadOnlyDictionary<string, ChoiceTile> RoleChoices => roles;
    internal ChoiceTile ActiveChoice => activeOn;
    internal ChoiceTile LockChoice => activeOff;
    internal string TitleText => title;

    internal StaffEditor(StaffView view)
    {
        this.view = view; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping;
        var index = 0;
        foreach (var role in StaffView.Roles)
        {
            var tile = new ChoiceTile(role, StaffView.RoleName(role), StaffView.RoleJob(role)) { Name = "role_" + role, Tag = "role", TabIndex = index++, Accent = StaffView.RoleColor(role) };
            tile.Click += (_, _) => view.Pick(role, null); roles[role] = tile; Controls.Add(tile);
        }
        activeOn = new ChoiceTile("active", "Hoạt động", "") { Name = "state_active", Tag = "state", TabIndex = index++, Accent = Kit.Available };
        activeOff = new ChoiceTile("locked", "Khóa", "") { Name = "state_locked", Tag = "state", TabIndex = index++, Accent = Ui.Danger };
        activeOn.Click += (_, _) => view.Pick(null, true); activeOff.Click += (_, _) => view.Pick(null, false);
        codeSurface = Ui.FrameInput(code); codeSurface.Dock = DockStyle.None; codeSurface.TabIndex = index++;
        reason.PlaceholderText = "Ví dụ: chuyển sang phụ trách kho từ tuần này";
        reasonSurface = Ui.FrameInput(reason); reasonSurface.Dock = DockStyle.None;
        code.TextChanged += (_, _) => { if (!filling) view.Typed(); };
        reason.TextChanged += (_, _) => { if (!filling) view.Typed(); };
        cancel = Ui.Button("Hủy", (_, _) => view.Cancel()); cancel.Name = "staffCancel";
        save = Ui.Button("Lưu thay đổi", async (_, _) => await view.SaveAsync(), true); save.Name = "staffSave";
        changes.AutoEllipsis = false; kept.AutoEllipsis = false; codeHint.AutoEllipsis = false; reasonHint.AutoEllipsis = false; gate.TextAlign = ContentAlignment.MiddleRight;
        Controls.AddRange([activeOn, activeOff, roleCaption, stateCaption, codeCaption, codeSurface, codeHint, afterCaption, changes, pagesCaption, pages, kept, sessions, owner, note, reasonCaption, reasonSurface, reasonHint, gate, cancel, save]);
        reasonSurface.TabIndex = index++; cancel.TabIndex = index++; save.TabIndex = index++;
        built = true;
    }

    internal void Open(StaffView.Draft d)
    {
        filling = true; code.Text = d.Base.Code; reason.Text = ""; filling = false;
        foreach (var tile in roles.Values) tile.Current = tile.Value == d.Base.Role;
        Visible = true; Update(d, false);
    }
    internal void Close() { Visible = false; }
    internal void FocusFirst() { var on = roles.Values.FirstOrDefault(t => t.On) ?? roles.Values.First(); on.Focus(); }
    internal void FocusSave() { if (save.Enabled) save.Focus(); else reason.Focus(); }

    /// <summary>Everything that follows from the choice: before → after, pages, sessions, owner rule, gate. Called on every change.</summary>
    internal void Update(StaffView.Draft d, bool saving)
    {
        var p = d.Base; var target = view.Chosen(d); var self = view.IsSelf(p);
        title = "Đổi quyền · " + p.Name; pill = p.Code; AccessibleName = title;
        foreach (var tile in roles.Values) { tile.Current = tile.Value == p.Role; tile.On = tile.Value == d.Role; tile.Enabled = !saving; }
        stateCaption.Text = "Trạng thái · đang " + (p.Active ? "hoạt động" : "khóa"); activeOn.On = d.Active; activeOff.On = !d.Active; activeOn.Enabled = activeOff.Enabled = !saving;
        code.Enabled = reason.Enabled = !saving;

        var lines = StaffView.ChangeLines(new StaffView.Change(null, "", "", "", p.Code, p.Role, p.Active, target.Code.Trim(), target.Role, target.Active, 0));
        var nothing = StaffView.Same(p, target);
        changes.Text = nothing ? $"Chưa đổi gì. {p.Name} vẫn là {StaffView.RoleName(p.Role)}, {(p.Active ? "đang hoạt động" : "đang khóa")}." : string.Join("\n", lines);
        changes.ForeColor = nothing ? Ui.Muted : Ui.Primary; changes.Font = nothing ? Kit.Small : Kit.Strong;

        var (lost, gained, keep) = StaffView.Reach(p.Role, p.Active, target.Role, target.Active);
        var chips = lost.Select(x => ("− " + x, Tone.Bad)).Concat(gained.Select(x => ("+ " + x, Tone.Good))).ToList();
        pages.Set(chips);
        pagesCaption.Text = !target.Active ? "Trang mở được: không trang nào khi đã khóa" : lost.Count + gained.Count == 0 ? $"Trang mở được: {keep.Count} trang, không đổi"
            : string.Join(", ", new[] { lost.Count > 0 ? $"mất {lost.Count}" : "", gained.Count > 0 ? $"thêm {gained.Count}" : "" }.Where(x => x.Length > 0)) is var delta ? "Trang mở được: " + delta : "";
        kept.Text = target.Active && keep.Count > 0 && lost.Count + gained.Count > 0 ? $"Vẫn mở {keep.Count} trang: {string.Join(", ", keep)}." : !target.Active && p.Active ? "Mọi trang đều đóng cho tới khi mở khóa." : "";

        var (text, tone) = StaffView.SessionImpact(p, target, self, view.Rich);
        sessions.Show(text, tone); SessionTone = tone;
        owner.Show(StaffView.OwnerProblem(p, target, view.Roster) ?? "", Tone.Bad);
        note.Show(d.Note, d.NoteTone);

        var codeProblem = StaffView.CodeProblem(code.Text, p, view.Roster);
        codeHint.Text = codeProblem ?? (code.Text.Trim() == p.Code ? "Mã dùng trên hóa đơn và nhật ký." : $"Mã đang dùng: {p.Code}.");
        codeHint.ForeColor = codeProblem is not null ? Ui.Danger : Ui.Muted;
        var why = SettingsView.ReasonProblem(reason.Text);
        reasonHint.Text = why is not null && reason.Text.Trim().Length > 0 ? why : "Ghi vào lịch sử đổi quyền và nhật ký, cùng tên bạn.";
        reasonHint.ForeColor = why is not null && reason.Text.Trim().Length > 0 ? Ui.Danger : Ui.Muted;
        save.Text = save.AccessibleName = StaffView.SaveLabel(p, self, view.Rich);
        var blocked = view.Gate(d);
        gate.Text = saving ? "" : blocked ?? "";
        save.Enabled = blocked is null && !saving; cancel.Enabled = !saving;
        PerformLayout(); Invalidate();
    }

    internal int Arrange(int width, bool apply)
    {
        void Place(Control c, int x, int y, int w, int h) { if (apply) c.SetBounds(x, y, Math.Max(0, w), Math.Max(0, h)); }
        int pad = this.S(18), gap = this.S(22), top = this.S(56);
        var two = this.Logical(width) >= 700;
        var leftW = two ? (width - pad * 2 - gap) * 48 / 100 : width - pad * 2;
        var rightX = two ? pad + leftW + gap : pad; var rightW = two ? width - rightX - pad : width - pad * 2;
        // Left: the choice.
        var ly = top;
        Place(roleCaption, pad, ly, leftW, this.S(20)); ly += this.S(24);
        // One role per row: the line under each name says what the role is for, and must not be cut.
        var roleH = this.S(54);
        foreach (var role in StaffView.Roles) { Place(roles[role], pad, ly, leftW, roleH); ly += roleH + this.S(5); }
        ly += this.S(10);
        var tileW = (leftW - this.S(8)) / 2;
        Place(stateCaption, pad, ly, leftW, this.S(20)); ly += this.S(24);
        Place(activeOn, pad, ly, tileW, this.S(42)); Place(activeOff, pad + tileW + this.S(8), ly, tileW, this.S(42)); ly += this.S(42) + this.S(14);
        Place(codeCaption, pad, ly, leftW, this.S(20)); ly += this.S(22);
        Place(codeSurface, pad, ly, Math.Min(tileW, this.S(240)), this.S(42)); ly += this.S(46);
        var ch = TextFit.Wrap(this, codeHint.Text, Kit.Small, leftW); Place(codeHint, pad, ly, leftW, ch); ly += ch;
        // Right: what the save does.
        var ry = two ? top : ly + this.S(18);
        Place(afterCaption, rightX, ry, rightW, this.S(20)); ry += this.S(24);
        var cl = TextFit.Wrap(this, changes.Text, changes.Font, rightW); Place(changes, rightX, ry, rightW, cl); ry += cl + this.S(12);
        Place(pagesCaption, rightX, ry, rightW, this.S(20)); ry += this.S(24);
        var pc = pages.Chips.Count > 0 ? pages.Measure(rightW) : 0; Place(pages, rightX, ry, rightW, pc); if (pc > 0) ry += pc + this.S(6);
        var kh = TextFit.Wrap(this, kept.Text, Kit.Small, rightW); Place(kept, rightX, ry, rightW, kh); if (kh > 0) ry += kh;
        ry += this.S(10);
        foreach (var n in new[] { sessions, owner, note })
        {
            if (!n.Visible) { Place(n, rightX, ry, rightW, 0); continue; }
            var nh = TextFit.Wrap(n, n.Text, n.Font, rightW - this.S(24)) + this.S(16); Place(n, rightX, ry, rightW, nh); ry += nh + this.S(8);
        }
        // Below both: the reason and the save.
        var by = Math.Max(ly, ry) + this.S(14);
        if (apply) dividerY = by - this.S(8);
        Place(reasonCaption, pad, by, width - pad * 2, this.S(20)); by += this.S(24);
        var buttonsW = Kit.Fit(save).Width + Kit.Fit(cancel).Width + this.S(8);
        var wideRow = this.Logical(width) >= 620;
        var reasonW = wideRow ? width - pad * 2 - buttonsW - gap : width - pad * 2;
        Place(reasonSurface, pad, by, reasonW, this.S(64));
        var rh = TextFit.Wrap(this, reasonHint.Text, Kit.Small, reasonW); Place(reasonHint, pad, by + this.S(68), reasonW, rh);
        var buttonsY = wideRow ? by + this.S(64) - this.S(40) : by + this.S(72) + rh;
        var right = width - pad;
        foreach (var b in new[] { save, cancel }) { var size = Kit.Fit(b); right -= size.Width; Place(b, right, buttonsY + (this.S(40) - size.Height) / 2, size.Width, size.Height); right -= this.S(8); }
        var gw = wideRow ? buttonsW : right - pad;
        Place(gate, wideRow ? width - pad - buttonsW : pad, wideRow ? buttonsY - this.S(26) : buttonsY, gw, this.S(24));
        var bottom = wideRow ? Math.Max(by + this.S(68) + rh, buttonsY + this.S(40)) : buttonsY + this.S(40);
        return bottom + pad;
    }
    private int dividerY;

    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (built && Width > 40 && Visible) Arrange(Width, true); }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle);
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10)); using var fill = new SolidBrush(Ui.Surface); using var border = new Pen(Ui.Focus, this.S(1.5f));
        e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; var pad = this.S(18); var y = this.S(28);
        using var font = new Font("Segoe UI Semibold", 14f);
        var width = TextFit.Line(g, title, font);
        Kit.Draw(g, title, font, new Rectangle(pad - this.S(2), y - this.S(18), Math.Min(width + this.S(4), Width - pad * 2 - this.S(90)), this.S(36)), Ui.Ink);
        if (pill.Length > 0 && pad + width + this.S(80) < Width) Kit.Pill(g, this, pill, Tone.Neutral, pad + width + this.S(8), y);
        if (dividerY > 0) { using var line = new Pen(Ui.Line); g.DrawLine(line, pad, dividerY, Width - pad, dividerY); }
    }
}

/// <summary>Every saved change of every person, newest first: who changed whom, what, the sessions it ended, and why.</summary>
internal sealed class StaffHistory : Control
{
    internal sealed record Entry(StaffView.Person Person, StaffView.Change Change);
    private List<Entry> entries = []; private string highlight = ""; private bool rich = true;
    internal IReadOnlyList<Entry> Entries => entries;
    internal StaffHistory() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; AccessibleRole = AccessibleRole.List; AccessibleName = "Lịch sử đổi quyền"; TabStop = false; }
    internal void Set(List<Entry> list, string selected, bool isRich)
    {
        entries = list; highlight = selected; rich = isRich;
        AccessibleDescription = entries.Count == 0 ? Empty : string.Join(". ", entries.Take(5).Select(Speak));
        Invalidate();
    }
    internal void Highlight(string id) { highlight = id; Invalidate(); }
    internal string Empty => rich ? "Chưa có lần đổi quyền nào được ghi lại. Mỗi lần lưu ở đây ghi người sửa, lý do và số phiên đã đăng xuất." : "API bản cũ chưa trả lịch sử đổi quyền.";
    internal static string Heading(Entry x) => $"{x.Person.Code} · {x.Person.Name}";
    internal static List<string> Lines(Entry x) => [.. StaffView.ChangeLines(x.Change), StaffView.Ended(x.Change.SessionsEnded)];
    internal static string Who(Entry x) => x.Change.Reason.Length > 0 ? $"{x.Change.By}: “{x.Change.Reason}”" : x.Change.By;
    private static string Speak(Entry x) => $"{Heading(x)}, {Kit.Moment(x.Change.At)}. {string.Join(". ", Lines(x))}. {Who(x)}";
    private int EntryHeight(Graphics g, Entry x, int width)
    {
        var inner = width - this.S(28);
        int Tall(string t) => TextRenderer.MeasureText(g, t, Kit.Small, new Size(Math.Max(20, inner), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        return this.S(26) + Lines(x).Sum(Tall) + this.S(2) + Tall(Who(x)) + this.S(18);
    }
    internal int Measure(int width)
    {
        if (entries.Count == 0) { using var g0 = CreateGraphics(); return TextRenderer.MeasureText(g0, Empty, Kit.Small, new Size(Math.Max(20, width - this.S(8)), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(16); }
        using var g = CreateGraphics(); return entries.Sum(x => EntryHeight(g, x, width)) + this.S(8);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (entries.Count == 0) { TextRenderer.DrawText(g, Empty, Kit.Small, new Rectangle(this.S(4), this.S(4), Width - this.S(8), Height - this.S(4)), rich ? Ui.Muted : Ui.Warning, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix); return; }
        var y = this.S(4); var inner = Width - this.S(28); var x0 = this.S(28);
        using var rail = new Pen(Ui.Line, this.S(2));
        for (var i = 0; i < entries.Count; i++)
        {
            var item = entries[i]; var h = EntryHeight(g, item, Width); var mine = item.Person.Id == highlight;
            if (mine) { using var band = new SolidBrush(Ui.Soft); using var path = FieldPaint.Shape(new Rectangle(x0 - this.S(6), y - this.S(2), inner + this.S(8), h - this.S(8)), this.S(6)); g.FillPath(band, path); }
            if (i < entries.Count - 1) g.DrawLine(rail, this.S(8), y + this.S(16), this.S(8), y + h + this.S(6));
            using (var dot = new SolidBrush(StaffView.RoleColor(item.Change.AfterRole.Length > 0 ? item.Change.AfterRole : item.Person.Role))) g.FillEllipse(dot, this.S(3), y + this.S(6), this.S(10), this.S(10));
            var when = Kit.Moment(item.Change.At); var whenW = TextFit.Line(g, when, Kit.Small);
            Kit.Draw(g, Heading(item), Kit.SmallStrong, new Rectangle(x0, y, Math.Max(20, inner - whenW - this.S(8)), this.S(22)), Ui.Ink);
            Kit.Draw(g, when, Kit.Small, new Rectangle(Width - whenW - this.S(4), y, whenW, this.S(22)), Ui.Muted);
            var ly = y + this.S(26);
            var lines = Lines(item);
            for (var k = 0; k < lines.Count; k++)
            {
                var last = k == lines.Count - 1;
                var lh = TextRenderer.MeasureText(g, lines[k], Kit.Small, new Size(Math.Max(20, inner), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                TextRenderer.DrawText(g, lines[k], Kit.Small, new Rectangle(x0, ly, inner, lh), last ? (item.Change.SessionsEnded > 0 ? Ui.Warning : Ui.Muted) : Ui.Ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                ly += lh;
            }
            ly += this.S(2); var who = Who(item); var wh = TextRenderer.MeasureText(g, who, Kit.Small, new Size(Math.Max(20, inner), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            TextRenderer.DrawText(g, who, Kit.Small, new Rectangle(x0, ly, inner, wh), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += h;
        }
    }
}
