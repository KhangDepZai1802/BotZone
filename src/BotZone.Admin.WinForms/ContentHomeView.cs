using System.Text.Json;

namespace BotZone.Admin.WinForms;

// Home of the content staff: which blocks of the storefront are incomplete or not published, and what is live now.
internal sealed class ContentHomeView : WorkspacePage
{
    private sealed record Block(string Id, int Order, string Name, string Kind, string Vi, string En, List<string> Problems, bool Changed, JsonElement Section);
    private readonly Action<string> editSection;
    private readonly SegmentTabs tabs = new() { Name = "contentTabs" };
    private readonly Card listCard = new() { Name = "contentList" };
    private readonly SearchField search = new("contentSearch", "Tìm khối nội dung");
    private readonly KitGrid blocks = new("contentBlocks", "Khối nội dung trang chủ");
    private readonly EmptyPanel empty = new("contentEmpty");
    private readonly Card liveCard = new() { Name = "publicationCard", Title = "Trang chủ" };
    private readonly StepStrip steps = new();
    private readonly Label live = Kit.Text("", Kit.Strong), liveDetail = Kit.Text("", Kit.Small, Ui.Muted), draftText = Kit.Text("", Kit.Strong), draftDetail = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly SidePanel panel = new("contentPanel");
    private readonly Label title = Kit.Text("", new Font("Segoe UI Semibold", 13f)), kind = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag state = new("blockState");
    private readonly Label viCaption = Kit.Text("Tiếng Việt", Kit.SmallStrong, Ui.Muted), viTitle = Kit.Text("", Kit.Strong), viBody = Kit.Text("", Kit.Body);
    private readonly Label enCaption = Kit.Text("Tiếng Anh", Kit.SmallStrong, Ui.Muted), enTitle = Kit.Text("", Kit.Strong), enBody = Kit.Text("", Kit.Body);
    private readonly Label linkCaption = Kit.Text("Ảnh và liên kết", Kit.SmallStrong, Ui.Muted), link = Kit.Text("", Kit.Body);
    private readonly Button edit;
    private List<Block> rows = [];
    private string[] liveLines = [], draftLines = [];
    private bool detailOpen, stacked, disposing;

    internal string? SelectedContentId => blocks.SelectedKey;

    internal ContentHomeView(ApiClient api, Action<string> navigate, Action<string>? editSection = null) : base(api, "Việc nội dung")
    {
        this.editSection = editSection ?? (_ => navigate("landing"));
        Subtitle = "Hoàn thiện nội dung Việt / Anh và theo dõi bản đang hiển thị trên BotZone.";
        AddAction(Ui.Button("Nội dung sản phẩm", (_, _) => navigate("catalogue"))).Name = "openProductContent";
        AddAction(Ui.Button("Ảnh && tài nguyên", (_, _) => navigate("media"))).Name = "openMedia";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        AddAction(Ui.Button("Mở trang chủ", (_, _) => navigate("landing"), true)).Name = "openLanding";
        foreach (var (key, text) in new[] { ("all", "Tất cả"), ("missing", "Cần hoàn thiện"), ("changed", "Chưa xuất bản"), ("published", "Đang công khai") }) tabs.Add(key, text);
        tabs.Changed += _ => Bind();
        blocks.AddColumn("Name", "Nội dung", 40, 190);
        blocks.AddColumn("Vi", "Tiếng Việt", 15, 104);
        blocks.AddColumn("En", "Tiếng Anh", 15, 104);
        blocks.AddColumn("Problems", "Vấn đề cần xử lý", 24, 140);
        blocks.AddColumn("State", "Trạng thái", 18, 136);
        blocks.RowSelected += x => Show(x as Block);
        blocks.RowOpened += x => Open(x as Block);
        blocks.CellClick += (_, e) => { if (stacked && e.RowIndex >= 0) { detailOpen = true; Rearrange(); } };
        search.Box.TextChanged += (_, _) => Bind();
        search.Submitted += () => { if (blocks.Rows.Count > 0) blocks.Focus(); };
        listCard.Controls.AddRange([blocks, empty]);
        listCard.Layout += (_, _) =>
        {
            blocks.Bounds = empty.Bounds = new Rectangle(this.S(2), this.S(6), Math.Max(0, listCard.Width - this.S(4)), Math.Max(0, listCard.Height - this.S(14)));
            var logical = this.Logical(listCard.Width);
            blocks.Columns["Problems"]!.Visible = logical >= 740;
            blocks.Columns["State"]!.Visible = logical >= 520;
        };
        liveCard.Controls.AddRange([steps, live, liveDetail, draftText, draftDetail]);
        liveCard.Layout += (_, _) => ArrangeLive();

        foreach (var label in new[] { title, viBody, enBody, viTitle, enTitle, link }) label.TextAlign = ContentAlignment.TopLeft;
        panel.Facts.Body.Controls.AddRange([title, kind, state, viCaption, viTitle, viBody, enCaption, enTitle, enBody, linkCaption, link]);
        panel.Body = ArrangePanel;
        panel.BackRequested += () => { detailOpen = false; Rearrange(); blocks.Focus(); };
        edit = panel.Footer.Add(Ui.Button("Biên tập khối", (_, _) => Open(blocks.SelectedSource as Block), true));
        edit.Name = "editContentSection";
        panel.ShowEmpty("Chưa chọn khối", "Chọn một khối để xem nội dung Việt / Anh và việc còn thiếu.");
        empty.Set("Đang tải nội dung…", "");
        empty.Visible = true;
        empty.BringToFront();
        Controls.AddRange([tabs, search, listCard, liveCard, panel]);
    }

    // ------------------------------------------------------------------ layout
    protected override void OnResize(EventArgs e)
    {
        // Both are also in the menu; the page title and the main action come first on a small window.
        foreach (var button in Controls.OfType<Button>().Where(x => x.Name is "openProductContent" or "openMedia")) button.Visible = this.Logical(Width) >= 900;
        base.OnResize(e);
    }
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var line = this.S(38);
        stacked = this.Logical(area.Width) < 860;
        panel.SetStacked(stacked);
        var side = stacked ? area.Width : this.S(this.Logical(area.Width) < 1100 ? 350 : 420);
        var left = stacked ? area.Width : area.Width - side - gap;
        var showDetail = stacked && detailOpen;
        tabs.Visible = search.Visible = listCard.Visible = !showDetail;
        panel.Visible = !stacked || detailOpen;
        liveCard.Visible = !showDetail;
        if (showDetail) { panel.Bounds = area; return; }

        var top = area.Top;
        var card = this.S(stacked ? 52 : 190);
        if (stacked) { liveCard.SetBounds(area.Left, top, area.Width, card); top += card + gap; }
        var wanted = tabs.PreferredWidth;
        var find = left - wanted - this.S(12);
        var oneRow = find >= this.S(170);
        tabs.SetBounds(area.Left, top, Math.Min(left, wanted), this.S(36));
        if (oneRow) { var box = Math.Min(find, this.S(260)); search.SetBounds(area.Left + left - box, top - this.S(1), box, line); }
        else { search.SetBounds(area.Left, top + this.S(42), left, line); }
        var y = top + line + (oneRow ? 0 : this.S(44)) + gap;
        listCard.SetBounds(area.Left, y, left, Math.Max(this.S(120), area.Bottom - y));
        if (stacked) return;
        var tight = area.Height < this.S(480);
        card = this.S(tight ? 104 : 190);
        liveCard.SetBounds(area.Right - side, area.Top, side, card);
        panel.SetBounds(area.Right - side, area.Top + card + gap, side, Math.Max(this.S(120), area.Bottom - area.Top - card - gap));
    }
    private void ArrangeLive()
    {
        var pad = this.S(16);
        var width = Math.Max(60, liveCard.Width - pad * 2);
        var y = this.S(46);
        // One line when the window is at its smallest: the versions move beside the title.
        var line = liveCard.Height < this.S(80);
        live.Visible = liveDetail.Visible = draftText.Visible = draftDetail.Visible = !line;
        liveCard.Note = line ? string.Join(" · ", new[] { live.Text, draftText.Text }.Where(x => x.Length > 0)) : "";
        // Without room for the steps the two versions still show; the steps only repeat them visually.
        var roomy = liveCard.Height >= this.S(150);
        steps.Visible = roomy;
        if (roomy) { steps.SetBounds(pad, y, width, this.S(56)); y += this.S(60); }
        var half = width / 2;
        live.SetBounds(pad, y, half, this.S(24));
        liveDetail.SetBounds(pad, y + this.S(24), half, roomy ? this.S(42) : this.S(22));
        draftText.SetBounds(pad + half + this.S(8), y, half - this.S(8), this.S(24));
        draftDetail.SetBounds(pad + half + this.S(8), y + this.S(24), half - this.S(8), roomy ? this.S(42) : this.S(22));
        liveDetail.Text = roomy ? string.Join("\n", liveLines) : string.Join(" · ", liveLines.Select(x => x.Length == 16 ? x[6..] : x));
        draftDetail.Text = roomy ? string.Join("\n", draftLines) : draftLines.FirstOrDefault() ?? "";
        liveDetail.TextAlign = draftDetail.TextAlign = ContentAlignment.TopLeft;
    }
    private int ArrangePanel(int width)
    {
        var flow = new SidePanel.Flow(this, width);
        flow.Put(title, true, flow.Wrap(title, 2), 0);
        flow.Pair(kind, state, Math.Min(flow.Width, state.Measure()), this.S(26), 8);
        foreach (var (caption, heading, body) in new[] { (viCaption, viTitle, viBody), (enCaption, enTitle, enBody) })
        {
            flow.Put(caption, true, this.S(22), 0);
            flow.Put(heading, true, flow.Wrap(heading), 0);
            flow.Put(body, true, flow.Wrap(body), 8);
        }
        flow.Put(linkCaption, true, this.S(22), 0);
        flow.Put(link, true, flow.Wrap(link), 8);
        return flow.Y;
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        await LoadLatestAsync(async token =>
        {
            var draft = Api.GetAsync<JsonElement>("api/admin/landing", token);
            var current = Api.GetAsync<JsonElement>("api/landing", token);
            await Task.WhenAll(draft, current);
            return (admin: await draft, current: await current);
        }, data =>
        {
            var draft = data.admin.GetProperty("draft");
            var current = Ui.Rows(data.current, "sections");
            rows = Ui.Rows(draft, "sections").Select((section, index) =>
            {
                var id = Ui.Text(section, "id");
                var old = current.FirstOrDefault(x => Ui.Text(x, "id") == id);
                var changed = old.ValueKind == JsonValueKind.Undefined || !JsonElement.DeepEquals(section, old) || current.FindIndex(x => Ui.Text(x, "id") == id) != index;
                var name = new[] { Nested(section, "title", "vi"), Nested(section, "title", "en") }.FirstOrDefault(x => x.Trim().Length > 0) ?? "Khối chưa có tiêu đề";
                var problems = new List<string>();
                if (string.IsNullOrWhiteSpace(Ui.Text(section, "poster"))) problems.Add("Chưa chọn ảnh đại diện");
                if (Ui.Text(section, "type") is "hero" or "duo" && string.IsNullOrWhiteSpace(Ui.Text(section, "productSlug"))) problems.Add("Chưa chọn sản phẩm liên kết");
                return new Block(id, index + 1, name, SectionKind(Ui.Text(section, "type")), Language(section, "vi"), Language(section, "en"), problems, changed, section.Clone());
            }).ToList();
            var history = Ui.Rows(data.admin, "history");
            var latest = history.FirstOrDefault();
            var changedCount = rows.Count(x => x.Changed);
            var missing = rows.Count(Incomplete);
            live.Text = "Đang công khai · v" + Ui.Text(data.current, "revision");
            liveLines = history.Count == 0 ? ["Chưa có lịch sử xuất bản"] : [Ui.Text(latest, "createdBy"), Kit.Moment(Kit.When(latest, "publishedAt"))];
            draftText.Text = "Bản nháp · r" + Ui.Text(draft, "revision");
            draftLines = [changedCount == 0 ? "Khớp bản công khai" : $"{changedCount} khối chưa xuất bản", "Cập nhật " + Kit.Moment(Kit.When(draft, "updated_at"))];
            ArrangeLive();
            liveCard.SetPill(missing > 0 ? "Cần hoàn thiện" : changedCount > 0 ? "Chờ xuất bản" : "Đã công khai", missing > 0 ? Tone.Warn : changedCount > 0 ? Tone.Accent : Tone.Good);
            steps.Set(missing > 0 ? 0 : changedCount > 0 ? 1 : 2, missing > 0 ? Tone.Warn : changedCount > 0 ? Tone.Accent : Tone.Good, "Hoàn thiện", "Xuất bản", "Đang công khai");
            tabs.SetCount("all", rows.Count);
            tabs.SetCount("missing", missing);
            tabs.SetCount("changed", changedCount);
            tabs.SetCount("published", rows.Count - changedCount);
            Bind();
            Rearrange();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed)
        {
            empty.Set("Chưa tải được nội dung", Status.Text, "Thử lại", async () => await RefreshAsync());
            empty.Visible = true;
            empty.BringToFront();
        }
    }
    private static bool Incomplete(Block block) => block.Vi != "Đủ" || block.En != "Đủ" || block.Problems.Count > 0;
    private static string Language(JsonElement section, string code)
    {
        var noTitle = string.IsNullOrWhiteSpace(Nested(section, "title", code));
        var noBody = string.IsNullOrWhiteSpace(Nested(section, "subtitle", code));
        return noTitle && noBody ? "Chưa có" : noTitle ? "Thiếu tiêu đề" : noBody ? "Thiếu mô tả" : "Đủ";
    }
    private void Bind()
    {
        if (disposing) return;
        var q = search.Box.Text.Trim();
        var key = tabs.Selected;
        var group = rows.Where(x => key switch { "missing" => Incomplete(x), "changed" => x.Changed, "published" => !x.Changed, _ => true }).ToList();
        var visible = group.Where(x => q.Length == 0 || x.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || x.Kind.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        blocks.Fill(visible.Select(x => new KitRow(x.Id, x, new KitCell($"{x.Order:00} · {x.Name}", x.Kind, Bold: true, Order: x.Order), LanguageCell(x.Vi), LanguageCell(x.En),
            new KitCell(x.Problems.Count == 0 ? "Không có" : string.Join(", ", x.Problems), Color: x.Problems.Count == 0 ? Ui.Muted : Ui.Warning),
            new KitCell(x.Changed ? "Chưa xuất bản" : "Đang công khai", Pill: x.Changed ? Tone.Accent : Tone.Good))).ToList());
        empty.Visible = HasLoaded || rows.Count > 0 ? visible.Count == 0 : empty.Visible;
        if (visible.Count == 0 && (HasLoaded || rows.Count > 0))
        {
            if (q.Length > 0) empty.Set("Không có khối phù hợp", "Từ khóa chỉ tìm trong nhóm đang mở.", "Xóa từ khóa", () => search.Box.Clear());
            else if (key == "missing") empty.Set("Nội dung đã đủ", "Mọi khối có tiêu đề, mô tả Việt / Anh, ảnh và liên kết cần thiết.", "Xem tất cả khối", () => tabs.Select("all"));
            else if (key == "changed") empty.Set("Không có thay đổi chờ xuất bản", "Bản nháp đang khớp với trang công khai.", "Xem tất cả khối", () => tabs.Select("all"));
            else if (key == "published") empty.Set("Chưa có khối nào khớp bản công khai", "Các khối đang có thay đổi chưa xuất bản.", "Xem thay đổi", () => tabs.Select("changed"));
            else empty.Set("Trang chủ chưa có khối nội dung", "Mở trang chủ để thêm khối đầu tiên.");
            empty.BringToFront();
        }
        Status.ForeColor = Ui.Muted;
        Status.Text = $"{visible.Count} / {rows.Count} khối · Cập nhật {DateTime.Now:HH:mm} · ↑↓ chọn khối · Enter biên tập · F5 làm mới";
    }
    private static KitCell LanguageCell(string text) => new(text, Pill: text == "Đủ" ? Tone.Good : Tone.Warn);
    private void Show(Block? block)
    {
        if (disposing) return;
        if (block is null) { panel.ShowEmpty("Chưa chọn khối", "Chọn một khối để xem nội dung Việt / Anh và việc còn thiếu."); return; }
        title.Text = block.Name;
        kind.Text = $"Khối {block.Order:00} · {block.Kind}";
        state.Set(block.Changed ? "Chưa xuất bản" : "Đang công khai", block.Changed ? Tone.Accent : Tone.Good);
        Fill(viTitle, viBody, "vi");
        Fill(enTitle, enBody, "en");
        var product = Ui.Text(block.Section, "productSlug");
        var poster = Ui.Text(block.Section, "poster");
        link.Text = "Ảnh đại diện: " + (poster.Length > 0 ? Path.GetFileName(poster) : "chưa chọn") + (block.Kind is "Sản phẩm nổi bật" or "Điện thoại gập" || product.Length > 0 ? "\nSản phẩm: " + (product.Length > 0 ? product : "chưa chọn") : "");
        var issues = new List<string>();
        if (block.Vi != "Đủ") issues.Add("Tiếng Việt: " + block.Vi.ToLowerInvariant());
        if (block.En != "Đủ") issues.Add("Tiếng Anh: " + block.En.ToLowerInvariant());
        issues.AddRange(block.Problems);
        panel.Footer.Notice.Show(issues.Count > 0 ? string.Join(" · ", issues) : block.Changed ? "Đủ nội dung. Mở khối để xem trước rồi xuất bản." : "Khối này khớp với bản đang công khai.", issues.Count > 0 ? Tone.Warn : block.Changed ? Tone.Info : Tone.Good);
        panel.Footer.Show(edit, true);
        panel.Facts.ToTop();
        panel.ShowRecord(true);

        void Fill(Label heading, Label body, string code)
        {
            heading.Text = Nested(block.Section, "title", code) is { Length: > 0 } text ? text : "Chưa có tiêu đề";
            body.Text = Nested(block.Section, "subtitle", code) is { Length: > 0 } sub ? sub : "Chưa có mô tả";
            heading.ForeColor = Nested(block.Section, "title", code).Trim().Length > 0 ? Ui.Ink : Ui.Warning;
            body.ForeColor = Nested(block.Section, "subtitle", code).Trim().Length > 0 ? Ui.Ink : Ui.Warning;
        }
    }
    private void Open(Block? block)
    {
        if (block is null) return;
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); return; }
        editSection(block.Id);
    }
    private static string Nested(JsonElement item, string property, string language) => item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Object ? Ui.Text(value, language) : "";
    private static string SectionKind(string value) => value switch { "hero" => "Sản phẩm nổi bật", "duo" => "Điện thoại gập", "collection" => "Bộ sưu tập", "benefits" => "Lợi ích", _ => value };
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }
}
