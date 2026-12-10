using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 23 · Nhật ký (D78–D80). Who did what, to which record, when, and what it changed. Newest first across the
/// whole trail, not per page: the server sorts before it pages (D78). The left column picks a line of business, the row
/// above the journal a period and a person, the search box a code (order, purchase, SKU) or a word. The panel beside
/// shows one event: the record with a way to open it, the person, the reason and the fields before → after. The trail
/// is append-only; nothing here writes. Leaving and coming back keeps the filters (the main window keeps the page).
/// </summary>
internal sealed class AuditView : WorkspacePage
{
    internal sealed record Person(string Id, string Name, string Role, string Code, int Count);
    internal const int PageSize = 100;
    private readonly Func<string, string, Task> openRecord;
    private readonly Func<string, bool> canOpen;
    private readonly bool owner;
    private readonly OrderStates groups = new("auditGroups", "Nhóm việc", "sự kiện");
    private readonly SegmentTabs periods = new() { Name = "auditPeriod", AccessibleName = "Khoảng thời gian" };
    private readonly Button person;
    private readonly ContextMenuStrip personMenu = new() { ShowImageMargin = false, Font = Kit.Body };
    // "Chọn ngày…" opens a row under the periods: two of the app's own date fields (Vietnamese calendar) and a button.
    private readonly Panel range = new() { Name = "auditRange", Visible = false };
    private readonly BzDateTimePicker fromPick = new() { Name = "auditFrom", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", AccessibleName = "Từ ngày" };
    private readonly BzDateTimePicker toPick = new() { Name = "auditTo", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", AccessibleName = "Đến ngày" };
    private readonly Label rangeFrom = Kit.Text("Từ", Kit.Body, Ui.Muted), rangeTo = Kit.Text("đến", Kit.Body, Ui.Muted), rangeNote = Kit.Text("", Kit.Small, Ui.Danger);
    private readonly Control fromFrame, toFrame;
    private readonly Button rangeApply;
    private bool picking, oldShown;
    private readonly Card listCard = new() { Name = "auditJournalCard" };
    private readonly AuditJournal journal = new("auditJournal", "Nhật ký hoạt động");
    private readonly Label more = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly EmptyPanel empty = new("auditEmpty");
    private readonly Label oldApi = Kit.Text("", Kit.Small, Ui.Warning);
    private readonly SearchField search = new("auditSearch", "Tìm mã đơn, mã phiếu, SKU, người, lý do");
    private readonly SidePanel detail = new("auditDetail");
    private readonly Label dTitle = Kit.Text("", new Font("Segoe UI Semibold", 13f)), dWhen = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag dOutcome = new("auditOutcome");
    private readonly Label dSubjectCap = Kit.Text("ĐỐI TƯỢNG", Kit.SmallStrong, Ui.Muted), dSubject = Kit.Text("", Kit.Strong, Ui.Primary), dSubjectNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label dActorCap = Kit.Text("NGƯỜI THỰC HIỆN", Kit.SmallStrong, Ui.Muted), dActor = Kit.Text("", Kit.Body);
    private readonly Label dReasonCap = Kit.Text("LÝ DO", Kit.SmallStrong, Ui.Muted), dReason = Kit.Text("", Kit.Body);
    private readonly Label dChangesCap = Kit.Text("THAY ĐỔI", Kit.SmallStrong, Ui.Muted), dNoChanges = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly ChangeList changes = new("auditChanges");
    private readonly Label dTech = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Button open, follow;
    private readonly System.Windows.Forms.Timer typing = new() { Interval = 400 };
    private List<AuditEvent> events = [];
    private Dictionary<DateTime, int> dayTotals = [];
    private Dictionary<string, int?> counts = [];
    private readonly HashSet<string> seenGroups = [];
    private List<Person> staff = [];
    private int total, customers, system;
    private string group = "", period = "all", actor = "", from = "", to = "", sentQuery = "";
    private bool modern = true, loadingMore, stacked, detailOpen, disposing;

    internal AuditView(ApiClient api, Actor viewer, Func<string, string, Task> openRecord, Func<string, bool> canOpen) : base(api, "Nhật ký hoạt động")
    {
        this.openRecord = openRecord; this.canOpen = canOpen;
        owner = viewer.Role == "owner";
        Subtitle = owner ? "Mọi thao tác trong cửa hàng, mới nhất ở trên. Chọn một dòng để xem trước → sau và mở hồ sơ."
            : "Việc của bạn và các việc cùng nghiệp vụ, mới nhất ở trên. Chọn một dòng để xem trước → sau và mở hồ sơ.";
        search.Box.AccessibleDescription = "Tìm trong mọi sự kiện bạn được xem: mã đơn, mã phiếu nhập, SKU, mã ưu đãi, tên người, lý do";
        AddAction(new FixedHost(search, 360, 38, share: .32f) { Name = "auditSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));

        foreach (var (key, text) in new[] { ("all", "Tất cả"), ("today", "Hôm nay"), ("7", "7 ngày"), ("30", "30 ngày"), ("pick", "Chọn ngày…") }) periods.Add(key, text);
        periods.Changed += key => { if (key == "pick") OpenRange(); else SetPeriod(key); };
        periods.Items.First(x => x.Key == "pick").Click += (_, _) => { if (periods.Selected == "pick" && !picking) OpenRange(); };
        foreach (var p in new[] { fromPick, toPick }) { p.MinDate = new DateTime(2020, 1, 1); p.MaxDate = JournalText.Today.AddDays(1).AddTicks(-1); p.Value = JournalText.Today; p.ValueChanged += (_, _) => rangeNote.Text = ""; }
        fromFrame = Ui.FrameInput(fromPick); toFrame = Ui.FrameInput(toPick); fromFrame.Dock = toFrame.Dock = DockStyle.None; fromFrame.MinimumSize = toFrame.MinimumSize = Size.Empty;
        rangeApply = Ui.Button("Xem các ngày này", (_, _) => ApplyRange(), true); rangeApply.Name = "auditRangeApply";
        var rangeClose = Ui.Button("Bỏ", (_, _) => { picking = false; rangeNote.Text = ""; periods.Select(period, false); Rearrange(); }); rangeClose.Name = "auditRangeClose";
        range.Controls.AddRange([rangeFrom, fromFrame, rangeTo, toFrame, rangeApply, rangeClose, rangeNote]);
        range.Layout += (_, _) => ArrangeRange(rangeClose);
        person = Ui.Button("Mọi người", (_, _) => OpenPeople());
        person.Name = "auditPerson"; person.AccessibleName = "Người thực hiện: mọi người";

        groups.Changed += async key => { group = key; detailOpen = false; Rearrange(); await LoadAsync(false); };
        groups.Set(Items());
        groups.Select("");

        listCard.Controls.AddRange([journal, more, empty]);
        listCard.Layout += (_, _) => ArrangeList();
        journal.Picked += x => { Show(x); if (stacked && journal.ByMouse) { detailOpen = true; Rearrange(); } };
        // In a narrow window Enter first shows the event over the journal, the way a click does; the record opens from there.
        journal.Opened += async x => { if (stacked && !detailOpen) { Show(x); detailOpen = true; Rearrange(); return; } await OpenAsync(x); };
        journal.NearEnd += async () => await LoadAsync(true);

        foreach (var label in new[] { dTitle, dWhen, dSubject, dActor, dReason, dTech, dSubjectNote, dNoChanges }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        dOutcome.BackColor = Ui.Surface;
        detail.Facts.Body.Controls.AddRange([dTitle, dWhen, dOutcome, dSubjectCap, dSubject, dSubjectNote, dActorCap, dActor, dReasonCap, dReason, dChangesCap, changes, dNoChanges, dTech]);
        detail.Body = ArrangeDetail;
        open = detail.Footer.Add(Ui.Button("Mở hồ sơ", async (_, _) => { if (journal.Current is { } e) await OpenAsync(e); }, true));
        open.Name = "auditOpenRecord";
        follow = detail.Footer.Add(Ui.Button("Mọi sự kiện của hồ sơ này", (_, _) => FollowSubject()));
        follow.Name = "auditFollow";
        detail.SetBackText("← Nhật ký");
        detail.BackRequested += () => { detailOpen = false; Rearrange(); journal.Focus(); };
        detail.ShowEmpty("Chưa chọn sự kiện", "Chọn một dòng để xem ai làm, trên hồ sơ nào và đã đổi gì.");

        oldApi.Visible = false; oldApi.BackColor = Kit.Back(Tone.Warn); oldApi.Padding = new Padding(10, 0, 10, 0); oldApi.TextAlign = ContentAlignment.MiddleLeft; oldApi.Name = "auditOldApi";
        search.Box.TextChanged += (_, _) => { typing.Stop(); typing.Start(); };
        search.Submitted += async () => { typing.Stop(); await SearchAsync(); };
        typing.Tick += async (_, _) => { typing.Stop(); await SearchAsync(); };
        Controls.AddRange([groups, periods, person, range, oldApi, listCard, detail]);
        VisibleChanged += (_, _) => { if (!base.Visible) typing.Stop(); };
    }

    // ------------------------------------------------------------------ filters
    internal string Group => group;
    internal string Period => period;
    internal string ActorFilter => actor;
    internal (string From, string To) Range => (from, to);
    internal string Query => search.Box.Text.Trim();
    internal int Total => total;
    internal bool Modern => modern;
    internal IReadOnlyList<Person> Staff => staff;
    internal AuditJournal Journal => journal;
    internal ChangeList Changes => changes;

    private List<OrderStates.Item> Items()
    {
        var list = new List<OrderStates.Item> { new("", "Mọi hoạt động", Tone.Neutral, false, "Mọi việc") };
        foreach (var g in AuditText.Groups)
            if (owner && g.Key != "other" || seenGroups.Contains(g.Key) || g.Key == group)
                list.Add(new(g.Key, g.Title, g.Tone, g.Key == "customer" || g.Key == "other" && !list.Any(x => x.Key == "customer"), g.Short));
        return list;
    }
    internal async Task SetGroupAsync(string key) { group = key; groups.Select(key); Rearrange(); await LoadAsync(false); }
    internal void SetPeriod(string key, DateTime? start = null, DateTime? end = null)
    {
        var today = JournalText.Today;
        (period, from, to) = key switch
        {
            "today" => ("today", Day(today), Day(today)),
            "7" => ("7", Day(today.AddDays(-6)), Day(today)),
            "30" => ("30", Day(today.AddDays(-29)), Day(today)),
            "pick" when start is { } s => ("pick", Day(s.Date), Day((end ?? s).Date)),
            _ => ("all", "", "")
        };
        var pick = periods.Items.First(x => x.Key == "pick");
        pick.Text = period == "pick" ? Short(from) + (from == to ? "" : " – " + Short(to)) : "Chọn ngày…";
        pick.Describe();
        periods.Select(period, false);
        picking = period == "pick";
        Rearrange();
        _ = LoadAsync(false);
    }
    private static string Day(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Short(string day) => DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("dd/MM", CultureInfo.InvariantCulture) : day;
    private void OpenRange()
    {
        if (period == "pick" && DateTime.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var a) && DateTime.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var b))
            (fromPick.Value, toPick.Value) = (a, b);
        else (fromPick.Value, toPick.Value) = (JournalText.Today.AddDays(-6), JournalText.Today);
        picking = true; rangeNote.Text = ""; Rearrange(); fromPick.Focus();
    }
    private void ApplyRange()
    {
        var (a, b) = (fromPick.Value.Date, toPick.Value.Date);
        if (a > b) { rangeNote.Text = "Ngày đầu phải trước hoặc bằng ngày cuối."; toPick.Focus(); return; }
        SetPeriod("pick", a, b);
    }
    private void ArrangeRange(Button close)
    {
        var h = this.S(38); var x = 0; var gap = this.S(8);
        void Put(Control c, int w) { c.SetBounds(x, 0, w, h); x += w + gap; }
        using var g = range.CreateGraphics();
        int Word(Label l) => TextRenderer.MeasureText(g, l.Text, l.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(4);
        rangeFrom.TextAlign = rangeTo.TextAlign = ContentAlignment.MiddleLeft;
        Put(rangeFrom, Word(rangeFrom)); Put(fromFrame, this.S(150)); Put(rangeTo, Word(rangeTo)); Put(toFrame, this.S(150));
        Put(rangeApply, Kit.Fit(rangeApply).Width); Put(close, Math.Max(this.S(64), Kit.Fit(close).Width));
        rangeNote.SetBounds(x, 0, Math.Max(0, range.Width - x), h); rangeNote.TextAlign = ContentAlignment.MiddleLeft;
    }
    private void OpenPeople()
    {
        personMenu.Items.Clear();
        void Add(string key, string text) { var item = new ToolStripMenuItem(text) { Checked = actor == key, Tag = key }; item.Click += async (_, _) => await SetActorAsync(key); personMenu.Items.Add(item); }
        Add("", "Mọi người");
        Add("staff", "Chỉ nhân viên");
        if (customers > 0 || actor == "customer") Add("customer", $"Khách trên web   {Kit.N(customers)}");
        if (system > 0 || actor == "system") Add("system", $"Hệ thống   {Kit.N(system)}");
        if (staff.Count > 0) personMenu.Items.Add(new ToolStripSeparator());
        foreach (var p in staff) Add(p.Id, $"{p.Name} · {AuditText.Role(p.Role)}   {Kit.N(p.Count)}");
        personMenu.Show(person, new Point(0, person.Height));
    }
    internal async Task SetActorAsync(string key) { actor = key; ShowPerson(); detailOpen = false; Rearrange(); await LoadAsync(false); }
    private void ShowPerson()
    {
        var text = actor switch { "" => "Mọi người", "staff" => "Chỉ nhân viên", "customer" => "Khách trên web", "system" => "Hệ thống", _ => staff.FirstOrDefault(p => p.Id == actor)?.Name ?? "Một người" };
        person.Text = text + "  ▾"; person.AccessibleName = "Người thực hiện: " + text;
    }
    private async Task SearchAsync() { if (Query == sentQuery) return; detailOpen = false; await LoadAsync(false); }
    /// <summary>Every event of the record on screen: its code in the search, every line of business, every person and period.</summary>
    private void FollowSubject()
    {
        if (journal.Current is not { } e) return;
        var key = e.SubjectLabel.Length > 0 && e.SubjectKind != "setting" ? e.SubjectLabel : e.SubjectId;
        if (key.Length == 0) return;
        typing.Stop();
        group = ""; groups.Select(""); actor = ""; ShowPerson(); (period, from, to) = ("all", "", ""); periods.Select("all", false);
        periods.Items.First(x => x.Key == "pick").Text = "Chọn ngày…";
        picking = false; Rearrange();
        search.Box.Text = key; typing.Stop();
        keep = e.Id;
        _ = LoadAsync(false);
    }
    private string? keep;

    // ------------------------------------------------------------------ data
    public override Task RefreshAsync() => LoadAsync(false);
    private string Url(string before)
    {
        var q = new List<string> { "pageSize=" + PageSize };
        void Put(string key, string value) { if (value.Length > 0) q.Add(key + "=" + Uri.EscapeDataString(value)); }
        Put("q", Query); Put("from", from); Put("to", to); Put("actor", actor); Put("group", group); Put("before", before);
        return "api/admin/data/audit?" + string.Join("&", q);
    }
    /// <summary>Reads the newest events under the filters, or (<paramref name="next"/>) the ones after the last loaded, by the cursor of the last event.</summary>
    private async Task LoadAsync(bool next)
    {
        if (disposing || IsDisposed) return;
        if (next && (loadingMore || !modern || events.Count == 0 || events.Count >= total)) return;
        var url = Url(next ? events[^1].Id : "");
        var query = Query;
        loadingMore = next;
        if (next) Describe();
        await LoadLatestAsync(token => Api.GetAsync<JsonElement>(url, token), data => Apply(data, next, query));
        loadingMore = false;
        // Apply runs before the page counts as loaded: name the time of this read once it does, unless a newer read is under way.
        if (!IsDisposed && HasLoaded && !HasLoadError && Status is not BusyLabel { IsBusy: true }) Describe();
        if (!IsDisposed && HasLoadError) { Describe(); if (!HasLoaded) { empty.Set("Chưa tải được nhật ký", Status.Text, "Thử lại", async () => await RefreshAsync()); empty.Visible = true; empty.BringToFront(); } }
    }
    private void Apply(JsonElement data, bool next, string query)
    {
        modern = data.TryGetProperty("groups", out _);
        var rows = Ui.Rows(data).Select(AuditEvent.From).ToList();
        sentQuery = query;
        if (next) { var have = events.Select(x => x.Id).ToHashSet(); events.AddRange(rows.Where(x => !have.Contains(x.Id))); }
        else events = rows;
        // An API from before D78 pages by id: the page is put in time order here, and the filters are not offered.
        if (!modern) events = events.OrderByDescending(x => x.At ?? DateTimeOffset.MinValue).ThenByDescending(x => x.Id, StringComparer.Ordinal).ToList();
        total = Kit.Int(data, "totalCount");
        if (!next)
        {
            counts = [];
            if (modern)
            {
                foreach (var g in Ui.Rows(data, "groups")) { var key = Ui.Text(g, "key"); var n = Kit.Int(g, "count"); counts[key] = n; if (n > 0) seenGroups.Add(key); }
                counts[""] = counts.Values.Sum(x => x ?? 0);
                dayTotals = Ui.Rows(data, "days").Where(x => DateTime.TryParseExact(Ui.Text(x, "day"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    .ToDictionary(x => DateTime.ParseExact(Ui.Text(x, "day"), "yyyy-MM-dd", CultureInfo.InvariantCulture), x => Kit.Int(x, "count"));
                if (data.TryGetProperty("actors", out var people) && people.ValueKind == JsonValueKind.Object)
                {
                    staff = Ui.Rows(people, "staff").Select(p => new Person(Ui.Text(p, "id"), Ui.Text(p, "name"), Ui.Text(p, "role"), Ui.Text(p, "code"), Kit.Int(p, "count"))).ToList();
                    customers = Kit.Int(people, "customers"); system = Kit.Int(people, "system");
                }
            }
            else { dayTotals = []; counts[""] = total; }
            // Staff see only the lines their events fall in, known after the first read: the rail grows, so lay it out again.
            var before = (groups.PreferredHeight, groups.CollapsedWidth);
            groups.Set(Items());
            groups.SetCounts(counts);
            groups.Select(group);
            if ((groups.PreferredHeight, groups.CollapsedWidth) != before) Rearrange();
        }
        ShowPerson();
        Bind(!next);
    }
    private void Bind(bool reread = true)
    {
        if (disposing || IsDisposed) return;
        var key = keep ?? journal.SelectedKey; keep = null;
        journal.Fill(events, dayTotals, key, reread);
        listCard.Title = Query.Length > 0 ? $"Tìm «{(Query.Length > 24 ? Query[..24] + "…" : Query)}»" : AuditText.GroupTitle(group);
        listCard.SetPill(Kit.N(total) + " sự kiện", Tone.Neutral);
        FitNote();
        oldApi.Text = modern ? "" : "API đang chạy bản cũ: nhật ký chỉ sắp theo thời gian trong trang đang xem, chưa lọc được và chưa có tên người, hồ sơ. Chạy lại API từ mã nguồn mới.";
        // The warning takes a row above the journal: lay the page out again when it comes or goes.
        if (oldShown == modern) { oldShown = !modern; oldApi.Visible = oldShown; Rearrange(); }
        foreach (var c in new Control[] { groups, periods, person }) c.Enabled = modern;
        empty.Visible = events.Count == 0 && HasLoaded;
        if (empty.Visible)
        {
            var filtered = group.Length > 0 || actor.Length > 0 || period != "all";
            if (Query.Length > 0) empty.Set("Không có sự kiện khớp", $"Không thấy «{Query}» trong các sự kiện bạn được xem" + (filtered ? " với bộ lọc đang chọn." : "."), "Xóa từ khóa", () => search.Box.Clear());
            else if (filtered) empty.Set("Không có sự kiện trong bộ lọc này", "Thử khoảng thời gian rộng hơn hoặc mọi người, mọi nhóm việc.", "Bỏ mọi bộ lọc", ClearFilters);
            else empty.Set("Chưa có sự kiện", "Thao tác của bạn và đồng nghiệp sẽ hiện ở đây.");
            empty.BringToFront();
        }
        if (journal.Current is { } current) { if (reread || shown?.Id != current.Id) Show(current); } else { shown = null; detail.ShowEmpty("Chưa chọn sự kiện", events.Count == 0 ? "Danh sách bên trái đang trống." : "Chọn một dòng để xem ai làm, trên hồ sơ nào và đã đổi gì."); }
        Describe();
        ArrangeList();
    }
    private void ClearFilters()
    {
        group = ""; groups.Select(""); actor = ""; ShowPerson(); search.Box.Clear(); typing.Stop();
        SetPeriod("all");
    }
    /// <summary>The note beside the journal's title says the period, the person and the order, and drops from the end what the card has no room for.</summary>
    private void FitNote()
    {
        if (!listCard.IsHandleCreated || listCard.Width <= 0) { listCard.Note = string.Join(" · ", ScopeParts()); return; }
        var parts = ScopeParts();
        using var g = listCard.CreateGraphics();
        int Width(string text, Font font, TextFormatFlags flags = TextFormatFlags.NoPrefix) => text.Length == 0 ? 0 : TextRenderer.MeasureText(g, text, font, Size.Empty, flags).Width;
        var used = this.S(16) + Width(listCard.Title, Kit.Section) + this.S(4) + Width(listCard.PillText, Kit.SmallStrong, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix) + this.S(16) + this.S(8);
        var room = listCard.Width - this.S(16) - used;
        var note = Enumerable.Range(0, parts.Count).Select(drop => string.Join(" · ", parts.Take(parts.Count - drop))).FirstOrDefault(n => Width(n, Kit.Small) <= room) ?? "";
        if (listCard.Note != note) listCard.Note = note;
    }
    private List<string> ScopeParts()
    {
        var parts = new List<string>();
        parts.Add(period switch { "today" => "hôm nay", "7" => "7 ngày qua", "30" => "30 ngày qua", "pick" => from == to ? "ngày " + Short(from) : Short(from) + " – " + Short(to), _ => "mọi thời gian" });
        if (actor.Length > 0) parts.Add(actor switch { "staff" => "nhân viên", "customer" => "khách trên web", "system" => "hệ thống", _ => staff.FirstOrDefault(p => p.Id == actor)?.Name ?? "một người" });
        if (Query.Length > 0 && group.Length > 0) parts.Add(AuditText.GroupTitle(group).ToLowerInvariant());
        parts.Add("mới nhất ở trên");
        return parts;
    }
    private void Describe()
    {
        more.Text = events.Count == 0 ? "" : events.Count >= total ? $"Đã hiện đủ {Kit.N(total)} sự kiện." : loadingMore ? $"Đang tải thêm… · đã hiện {Kit.N(events.Count)}/{Kit.N(total)}" : $"Đã hiện {Kit.N(events.Count)}/{Kit.N(total)} · cuộn xuống để xem tiếp";
        if (HasLoadError) return;
        Status.ForeColor = Ui.Muted;
        Status.Text = (HasLoaded ? $"Cập nhật {DateTime.Now:HH:mm} · " : "") + "↑↓ chọn sự kiện · " + (stacked ? "Enter xem chi tiết" : "Enter mở hồ sơ") + " · Ctrl+F tìm · F5 làm mới · Nhật ký chỉ đọc";
    }

    // ------------------------------------------------------------------ the chosen event
    private AuditEvent? shown;
    private void Show(AuditEvent e)
    {
        shown = e;
        dTitle.Text = AuditText.Action(e);
        var ago = AuditText.Ago(e.At);
        dWhen.Text = (e.At is { } at ? AuditText.Clock(at) + " · " + JournalText.Day(e.Day) : "Không rõ thời điểm") + (ago.Length > 0 ? " · " + ago : "");
        var (outcome, tone) = AuditText.Outcome(e);
        dOutcome.Set(outcome, tone);
        var subject = AuditText.Subject(e.SubjectKind);
        dSubject.Text = AuditText.SubjectText(e);
        var reachable = subject is not null && canOpen(subject.Module) && (e.SubjectId.Length > 0 || e.SubjectKind is "landing" or "setting");
        dSubjectNote.Text = subject is null ? "" : !canOpen(subject.Module) ? "Hồ sơ này thuộc trang bạn không được mở." : e.SubjectId.Length == 0 && e.SubjectKind is not ("landing" or "setting") ? "Sự kiện không ghi mã hồ sơ." : "";
        dActor.Text = AuditText.Actor(e) + (e.ActorCode.Length > 0 ? " · mã " + e.ActorCode : "");
        dReason.Text = e.Reason;
        var list = AuditText.Changes(e);
        changes.Set(list);
        dNoChanges.Text = list.Count == 0 ? "Lệnh này không lưu ảnh chụp dữ liệu trước hay sau." : "";
        dTech.Text = "Mã sự kiện " + Kit.ShortId(e.Id) + (e.Correlation.Length > 0 ? " · lượt thao tác " + Kit.ShortId(e.Correlation) : "") + ". Nhật ký chỉ ghi thêm; không sửa hay xóa được.";
        open.Text = open.AccessibleName = subject?.OpenText ?? "Mở hồ sơ";
        detail.Footer.Show(open, reachable);
        var code = AuditText.SubjectCode(e);
        follow.Text = follow.AccessibleName = code.Length > 0 && e.SubjectKind != "setting" ? $"Mọi sự kiện của {code}" : "Mọi sự kiện của hồ sơ này";
        detail.Footer.Show(follow, subject is not null && e.SubjectKind is not ("landing") && (e.SubjectLabel.Length > 0 || e.SubjectId.Length > 0));
        detail.ShowRecord(true);
        detail.Facts.ToTop();
        detail.Refit();
    }
    private int ArrangeDetail(int width)
    {
        if (shown is null) return 0;
        FitFollow(width);
        var flow = new SidePanel.Flow(detail, width, 12);
        flow.Put(dTitle, true, flow.Wrap(dTitle, 3), 2);
        flow.Put(dWhen, true, flow.Wrap(dWhen, 2), 6);
        flow.Put(dOutcome, dOutcome.Text.Length > 0, this.S(28), 10, Math.Min(flow.Width, dOutcome.Measure()));
        if (dOutcome.Text.Length == 0) flow.Gap(4);
        var subject = dSubject.Text.Length > 0;
        flow.Put(dSubjectCap, subject, this.S(20), 0);
        flow.Put(dSubject, subject, flow.Wrap(dSubject, 2), dSubjectNote.Text.Length > 0 ? 0 : 12);
        flow.Put(dSubjectNote, subject && dSubjectNote.Text.Length > 0, flow.Wrap(dSubjectNote, 2), 12);
        flow.Put(dActorCap, true, this.S(20), 0);
        flow.Put(dActor, true, flow.Wrap(dActor, 2), 12);
        var reason = dReason.Text.Length > 0;
        flow.Put(dReasonCap, reason, this.S(20), 0);
        flow.Put(dReason, reason, flow.Wrap(dReason, 8), 12);
        flow.Put(dChangesCap, true, this.S(20), 2);
        var h = changes.Measure(flow.Width);
        flow.Put(changes, h > 0, h, 8);
        flow.Put(dNoChanges, h == 0, flow.Wrap(dNoChanges, 2), 8);
        flow.Gap(6);
        flow.Put(dTech, true, flow.Wrap(dTech, 3), 8);
        return flow.Y;
    }
    /// <summary>A long code in "Mọi sự kiện của …" gives way in the middle, keeping its end, before the button would cut it.</summary>
    private void FitFollow(int width)
    {
        if (shown is null || !follow.IsHandleCreated) return;
        var code = AuditText.SubjectCode(shown);
        if (code.Length == 0 || shown.SubjectKind == "setting") return;
        const string lead = "Mọi sự kiện của ";
        using var g = follow.CreateGraphics();
        var room = width - this.S(40) - TextRenderer.MeasureText(g, lead, follow.Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
        var text = lead + Kit.TrimCode(g, code, follow.Font, room);
        if (TextRenderer.MeasureText(g, text, follow.Font, Size.Empty, TextFormatFlags.NoPrefix).Width > width - this.S(40)) text = "Mọi sự kiện của hồ sơ này";
        follow.Text = text; follow.AccessibleName = lead + code;
    }
    private async Task OpenAsync(AuditEvent e)
    {
        if (AuditText.Subject(e.SubjectKind) is not { } s || !canOpen(s.Module)) return;
        var id = e.SubjectId;
        if (id.Length == 0 && e.SubjectKind is not ("landing" or "setting")) return;
        await openRecord(s.Module, id);
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var width = this.Logical(area.Width);
        var was = stacked;
        stacked = width < 860;
        groups.Collapsed = stacked;
        if (was != stacked && HasLoaded) Describe();
        var rail = stacked ? 0 : this.S(width >= 1400 ? 220 : width >= 1180 ? 206 : 180);
        var side = this.S(width >= 1400 ? 430 : width >= 1180 ? 400 : 350);
        var top = area.Top;
        var listLeft = stacked ? area.Left : area.Left + rail + gap;
        // The period and the person sit above the journal and the panel, the way a question is asked before the answer.
        var row = this.S(38);
        var tabs = new Size(periods.PreferredWidth, this.S(36));
        var who = Kit.Fit(person); who.Width = Math.Max(who.Width, this.S(150));
        var railButton = stacked ? Math.Min(area.Width, Math.Max(this.S(170), groups.CollapsedWidth)) : 0;
        var line = stacked ? railButton + gap : 0;
        var visible = !stacked || !detailOpen;
        if (stacked)
        {
            groups.Visible = visible;
            groups.SetBounds(area.Left, top, railButton, row);
            if (line + tabs.Width + gap + who.Width > area.Width) { person.SetBounds(area.Left + line, top, who.Width, row); top += row + this.S(8); periods.SetBounds(area.Left, top, Math.Min(tabs.Width, area.Width), tabs.Height); }
            else { periods.SetBounds(area.Left + line, top + 1, tabs.Width, tabs.Height); person.SetBounds(area.Left + line + tabs.Width + gap, top, who.Width, row); }
            top += row + gap;
        }
        else
        {
            groups.Visible = true;
            groups.SetBounds(area.Left, area.Top, rail, Math.Min(area.Height, groups.PreferredHeight));
            var room = area.Right - listLeft;
            periods.SetBounds(listLeft, top + 1, Math.Min(tabs.Width, room - who.Width - gap), tabs.Height);
            person.SetBounds(Math.Min(listLeft + tabs.Width + gap, area.Right - who.Width), top, who.Width, row);
            top += row + gap;
        }
        periods.Visible = person.Visible = visible;
        range.Visible = visible && picking;
        if (range.Visible) { range.SetBounds(stacked ? area.Left : listLeft, top, (stacked ? area.Right : area.Right) - (stacked ? area.Left : listLeft), this.S(38)); top += this.S(38) + gap; }
        if (oldShown) { oldApi.SetBounds(listLeft, top, area.Right - listLeft, this.S(34)); top += this.S(34) + gap; }
        var listWidth = stacked ? area.Width : area.Right - listLeft - side - gap;
        listCard.Visible = visible;
        detail.Visible = !stacked || detailOpen;
        detail.SetStacked(stacked);
        listCard.SetBounds(listLeft, top, listWidth, Math.Max(this.S(120), area.Bottom - top));
        if (stacked) detail.SetBounds(area.Left, area.Top, area.Width, area.Height);
        else detail.SetBounds(area.Right - side, top, side, Math.Max(this.S(120), area.Bottom - top));
        FitHint();
    }
    private void FitHint()
    {
        if (!search.Box.IsHandleCreated) return;
        var room = search.Box.ClientSize.Width - this.S(4);
        using var g = search.Box.CreateGraphics();
        var hint = new[] { "Tìm mã đơn, mã phiếu, SKU, người, lý do", "Tìm mã đơn, mã phiếu, SKU", "Tìm mã, người, lý do", "Tìm" }.First(x => x == "Tìm" || TextRenderer.MeasureText(g, x, search.Box.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= room);
        if (search.Box.PlaceholderText != hint) search.Box.PlaceholderText = hint;
    }
    private void ArrangeList()
    {
        var header = this.S(48); var foot = more.Text.Length > 0 ? this.S(30) : 0;
        var inner = new Rectangle(this.S(2), header, listCard.Width - this.S(4), Math.Max(0, listCard.Height - header - foot - this.S(4)));
        journal.Bounds = empty.Bounds = inner;
        FitNote();
        more.Visible = foot > 0;
        more.SetBounds(this.S(20), inner.Bottom, Math.Max(0, listCard.Width - this.S(40)), foot);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed)
    {
        if (managed && !disposing) { disposing = true; typing.Stop(); typing.Dispose(); personMenu.Dispose(); }
        base.Dispose(managed);
    }
}
