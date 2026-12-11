using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 05 · Nhóm sản phẩm (D126–D129). A category is what a customer sees as a filter chip on the web, so the page
/// starts with those chips as the web draws them, in either language, with the ones still showing a lower-case path
/// instead of a name marked. Below, one row per category with both names, its filter link and what its products are
/// doing on the web. Choosing a row opens the change right under it: both names with their chips, code and path, and
/// whether the category shows, with what stopping it does to its products said before the save. Reads are the existing
/// categories and products reads; the write is the existing <c>save_category</c>.
/// </summary>
internal sealed class CategoriesView : WorkspacePage
{
    internal sealed record Category(string Id, string Code, string Slug, string NameVi, string NameEn, bool Active);
    internal sealed record Model(string Id, string Name, string Category, string Status, bool PublishedVi, bool PublishedEn);
    internal sealed record Target(string Code, string Slug, string NameVi, string NameEn, bool Active);
    /// <summary>What the products of one category do on the web in one language.</summary>
    internal sealed record Mix(int OnWeb, int Hidden, int Draft, int Archived)
    {
        internal int Total => OnWeb + Hidden + Draft + Archived;
    }

    /// <summary>One category being changed (Base null: a new one, with its id chosen here so a retry cannot make two).</summary>
    internal sealed class Draft(Category? category)
    {
        internal Category? Base { get; set; } = category;
        internal string Id { get; } = category?.Id ?? Guid.NewGuid().ToString();
        internal bool Active { get; set; } = category?.Active ?? true;
        internal bool SlugTouched { get; set; } = category is not null;
        internal string Note { get; set; } = "";
        internal Tone NoteTone { get; set; } = Tone.Info;
        internal bool IsNew => Base is null;
    }

    /// <summary>Codes the web links to by name (store-shell.tsx menu: iPhone, Mac, iPad; the home page also links to iphone).</summary>
    internal static readonly string[] MenuCodes = ["IPHONE", "MAC", "IPAD"];
    internal static string Normal(string code) => code.Trim().ToUpperInvariant();
    internal static string FilterLink(string code) => "/products?category=" + Normal(code).ToLowerInvariant();
    /// <summary>A name that is only the path or the code: the seed wrote those, and the web shows them as they are.</summary>
    internal static bool Unnamed(string name, string slug, string code) { var t = name.Trim(); return t.Length == 0 || t == slug.Trim() || t == code.Trim(); }
    internal static bool Unnamed(Category c, string language) => Unnamed(language == "en" ? c.NameEn : c.NameVi, c.Slug, c.Code);
    internal static string LanguageName(string language) => language == "en" ? "tiếng Anh" : "tiếng Việt";
    internal static string SlugFrom(string code) => Regex.Replace(Regex.Replace(code.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-"), "^-+|-+$", "");

    internal static string? CodeProblem(string typed, string id, IEnumerable<Category> all)
    {
        var code = Normal(typed);
        if (code.Length is < 2 or > 40) return "Mã nhóm cần từ 2 đến 40 ký tự.";
        var other = all.FirstOrDefault(c => c.Id != id && c.Code == code);
        return other is null ? null : $"Mã {code} đang là của nhóm {Display(other)}.";
    }
    internal static string? SlugProblem(string typed, string id, IEnumerable<Category> all)
    {
        var slug = typed.Trim();
        if (slug.Length == 0) return "Nhập đường dẫn nhóm.";
        if (slug.Length > 120 || !Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$")) return "Đường dẫn chỉ gồm chữ thường không dấu, số và dấu gạch ngang giữa các chữ (ví dụ tv-home).";
        var other = all.FirstOrDefault(c => c.Id != id && c.Slug == slug);
        return other is null ? null : $"Đường dẫn {slug} đang là của nhóm {Display(other)}.";
    }
    internal static string? NameProblem(string typed, string language)
    {
        var name = typed.Trim();
        if (name.Length == 0) return $"Nhập tên {LanguageName(language)}.";
        return name.Length > 100 ? $"Tên {LanguageName(language)} tối đa 100 ký tự (đang {name.Length})." : null;
    }
    internal static string Display(Category c) => Unnamed(c, "vi") ? c.Code : c.NameVi;
    internal static bool Same(Category c, Target t) => c.Code == Normal(t.Code) && c.Slug == t.Slug.Trim() && c.NameVi == t.NameVi.Trim() && c.NameEn == t.NameEn.Trim() && c.Active == t.Active;

    /// <summary>What a save changes, one line each, in the words of the page.</summary>
    internal static List<string> ChangeLines(Category? before, Target t)
    {
        if (before is null) return [$"Tạo nhóm {Normal(t.Code)}: “{t.NameVi.Trim()}” / “{t.NameEn.Trim()}”" + (t.Active ? ", hiện trên web" : ", đang ngừng")];
        var lines = new List<string>();
        if (before.NameVi != t.NameVi.Trim()) lines.Add($"Tên tiếng Việt: {before.NameVi} → {t.NameVi.Trim()}");
        if (before.NameEn != t.NameEn.Trim()) lines.Add($"Tên tiếng Anh: {before.NameEn} → {t.NameEn.Trim()}");
        if (before.Code != Normal(t.Code)) lines.Add($"Mã: {before.Code} → {Normal(t.Code)}");
        if (before.Slug != t.Slug.Trim()) lines.Add($"Đường dẫn: {before.Slug} → {t.Slug.Trim()}");
        if (before.Active != t.Active) lines.Add(t.Active ? "Hiện lại trên web" : "Ngừng hiện trên web");
        return lines;
    }

    internal static Mix MixOf(bool active, string code, IEnumerable<Model> models, string language)
    {
        int web = 0, hidden = 0, draft = 0, archived = 0;
        foreach (var m in models.Where(m => m.Category == code))
            switch (m.Status)
            {
                case "active": if (active && (language == "en" ? m.PublishedEn : m.PublishedVi)) web++; else hidden++; break;
                case "draft": draft++; break;
                default: archived++; break;
            }
        return new(web, hidden, draft, archived);
    }
    internal static string MixText(Mix x, bool active)
    {
        if (x.Total == 0) return "Chưa có sản phẩm nào";
        var parts = new List<string> { $"{Kit.N(x.OnWeb)} trên web" };
        if (x.Hidden > 0) parts.Add(active ? $"{Kit.N(x.Hidden)} đang bán chưa đăng" : $"{Kit.N(x.Hidden)} đang bán bị ẩn");
        if (x.Draft > 0) parts.Add($"{Kit.N(x.Draft)} nháp");
        if (x.Archived > 0) parts.Add($"{Kit.N(x.Archived)} lưu trữ");
        return string.Join(" · ", parts);
    }
    /// <summary>How one model of the category stands on the web (Vietnamese storefront).</summary>
    internal static (string Text, Tone Tone) ModelState(Model m, bool categoryActive) => m.Status switch
    {
        "active" when !categoryActive => ("Ẩn vì nhóm ngừng", Tone.Warn),
        "active" when m.PublishedVi => ("Trên web", Tone.Good),
        "active" => ("Chưa đăng nội dung", Tone.Warn),
        "draft" => ("Nháp", Tone.Info),
        _ => ("Lưu trữ", Tone.Neutral)
    };

    /// <summary>What the save does on the web, said before it (catalogue read: inactive categories and their products are left out).</summary>
    internal static (string Text, Tone Tone) Impact(Category? before, Target t, IReadOnlyList<Model>? models)
    {
        var code = Normal(t.Code); var name = t.NameVi.Trim().Length > 0 ? t.NameVi.Trim() : code;
        var selling = models?.Where(m => m.Category == (before?.Code ?? code) && m.Status == "active").ToList();
        var published = selling?.Count(m => m.PublishedVi);
        var menu = MenuCodes.Contains(before?.Code ?? code) ? " Menu đầu trang web trỏ thẳng tới nhóm này, nên mục đó sẽ ra trang trống." : "";
        if (before is null)
            return t.Active ? ("Nhóm mới hiện ngay thành một nút trên web nhưng chưa có sản phẩm nào: khách bấm vào sẽ thấy trang trống cho tới khi có sản phẩm được đăng trong nhóm.", Tone.Warn)
                : ("Nhóm mới chưa hiện trên web. Ô chọn nhóm khi thêm sản phẩm chỉ có nhóm đang hiện, nên phải cho nhóm hiện thì mới thêm sản phẩm vào được.", Tone.Info);
        if (before.Active && !t.Active)
        {
            var count = selling is null ? "Các sản phẩm đang bán trong nhóm" : selling.Count == 0 ? "Nhóm không có sản phẩm đang bán nào, nên" : $"{Kit.N(selling.Count)} sản phẩm đang bán trong nhóm ({Kit.N(published ?? 0)} đang có trên web)";
            var tail = selling is { Count: 0 } ? " chỉ nút lọc biến mất." : " cũng ẩn khỏi web, kể cả trang chi tiết.";
            return ($"Ngừng nhóm: nút “{name}” biến khỏi web ở cả hai ngôn ngữ. {count}{tail}{menu} Thêm sản phẩm mới không chọn được nhóm này. Đơn hàng, hóa đơn và tồn kho không đổi.", Tone.Bad);
        }
        if (!before.Active && t.Active)
            return ($"Hiện lại: nút “{name}” trở lại web" + (published is null ? "." : published > 0 ? $" cùng {Kit.N(published.Value)} sản phẩm đang bán có nội dung đã đăng." : ", nhưng chưa có sản phẩm nào đã đăng nội dung: khách bấm vào sẽ thấy trang trống."), published is 0 ? Tone.Warn : Tone.Good);
        if (before.Code != code)
            return ($"Đổi mã: đường lọc trên web đổi từ {FilterLink(before.Code)} thành {FilterLink(code)}; liên kết cũ đã chia sẻ sẽ ra trang trống.{menu}", menu.Length > 0 ? Tone.Bad : Tone.Warn);
        if (!t.Active) return ("Nhóm đang ngừng: khách không thấy nút này, các sản phẩm trong nhóm cũng không hiện trên web.", Tone.Info);
        return ("", Tone.Info);
    }

    internal static Category ReadCategory(JsonElement row) => new(Ui.Text(row, "id"), Ui.Text(row, "code"), Ui.Text(row, "slug"), Ui.Text(row, "name_vi", "nameVi"), Ui.Text(row, "name_en", "nameEn"),
        !Ui.Text(row, "active").Equals("false", StringComparison.OrdinalIgnoreCase));
    internal static Model ReadModel(JsonElement row)
    {
        static bool Published(JsonElement r, string locale) => r.TryGetProperty(locale, out var t) && t.ValueKind == JsonValueKind.Object && Ui.Text(t, "status") == "published";
        var name = Ui.Text(row, "name"); if (name.Length == 0) name = Ui.Text(row, "model_code");
        return new(Ui.Text(row, "id"), name, Ui.Text(row, "category_code"), Ui.Text(row, "business_status"), Published(row, "vi"), Published(row, "en"));
    }

    private readonly Func<string, string, Task>? openRecord;
    private readonly List<Category> categories = [];
    private List<Model>? models;
    private readonly ScrollArea board = new(Ui.Paper);
    private readonly Notice banner = new("categoryBanner");
    private readonly WebShelf shelf;
    private readonly SegmentTabs filters = new() { Name = "categoryFilters", AccessibleName = "Lọc nhóm" };
    private readonly Dictionary<string, CategoryRow> rows = [];
    private readonly CategoryEditor editor;
    private readonly EmptyPanel empty = new("categoryEmpty");
    private readonly Button create;
    private Draft? draft;
    private string selected = "", filter = "all", language = "vi";
    private bool saving;

    internal IReadOnlyList<Category> Categories => categories;
    internal IReadOnlyList<Model>? Models => models;
    internal Draft? Editing => draft;
    internal CategoryEditor Editor => editor;
    internal WebShelf Shelf => shelf;
    internal IReadOnlyDictionary<string, CategoryRow> Rows => rows;
    internal string Selected => selected;
    internal string Filter => filter;
    internal string Language => language;
    internal SegmentTabs Filters => filters;
    internal Button CreateButton => create;
    internal ScrollArea Board => board;
    internal override Control? FirstFocus => rows.Values.Where(r => r.Visible).OrderBy(r => r.Top).FirstOrDefault(r => r.Category.Id == selected) ?? rows.Values.Where(r => r.Visible).OrderBy(r => r.Top).FirstOrDefault();

    internal CategoriesView(ApiClient api, Func<string, string, Task>? openRecord = null) : base(api, "Nhóm sản phẩm")
    {
        this.openRecord = openRecord;
        Subtitle = "Mỗi nhóm là một nút lọc khách thấy trên web. Ngừng một nhóm thì sản phẩm trong nhóm cũng ẩn khỏi web.";
        create = AddAction(Ui.Button("Tạo nhóm", (_, _) => OpenNew(), true)); create.Name = "categoryCreate";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        shelf = new WebShelf(this) { Name = "categoryShelf" };
        foreach (var (key, text) in new[] { ("all", "Tất cả"), ("unnamed", "Cần đặt tên"), ("shown", "Đang hiện"), ("stopped", "Đã ngừng") }) filters.Add(key, text).Name = "categoryFilter_" + key;
        filters.Changed += key => { filter = key; Rearrange(); };
        editor = new CategoryEditor(this) { Name = "categoryEditor", Visible = false };
        board.Body.BackColor = Ui.Paper;
        board.Body.Controls.AddRange([banner, shelf, filters, editor]);
        Controls.Add(board); Controls.Add(empty);
        board.Body.Paint += (_, pe) =>
        {
            if (noneY < 0) return;
            Kit.Draw(pe.Graphics, filter == "unnamed" ? "Mọi nhóm đều đã có tên ở cả hai ngôn ngữ." : filter == "stopped" ? "Không có nhóm nào đang ngừng." : "Không có nhóm nào ở mục này.", Kit.Body, new Rectangle(this.S(4), noneY, board.Width - this.S(24), this.S(40)), Ui.Muted);
        };
    }

    public override Task RefreshAsync() => LoadLatestAsync(Read, Apply);
    private async Task<(List<JsonElement> Categories, List<JsonElement>? Products)> Read(CancellationToken token)
    {
        var cats = Kit.AllRows(Api, "categories", "", 10, token);
        var products = Kit.Optional(() => Kit.AllRows(Api, "products", "", 20, token));
        await Task.WhenAll((Task)cats, products);
        return (await cats, await products);
    }

    private void Apply((List<JsonElement> Categories, List<JsonElement>? Products) data)
    {
        categories.Clear();
        categories.AddRange(data.Categories.Select(ReadCategory).Where(c => c.Id.Length > 0).OrderBy(c => c.Code, StringComparer.Ordinal));
        models = data.Products?.Select(ReadModel).Where(m => m.Id.Length > 0).ToList();
        banner.Show(models is null ? "Chưa đọc được danh sách sản phẩm nên chưa biết mỗi nhóm có bao nhiêu sản phẩm trên web. Tên và trạng thái nhóm vẫn sửa được." : "", Tone.Warn);
        empty.Visible = categories.Count == 0 && draft is null;
        if (empty.Visible) empty.Set("Chưa có nhóm sản phẩm", "Tạo nhóm đầu tiên để khách lọc sản phẩm trên web.", "Tạo nhóm", OpenNew);
        foreach (var gone in rows.Keys.Except(categories.Select(c => c.Id)).ToList()) { board.Body.Controls.Remove(rows[gone]); rows[gone].Dispose(); rows.Remove(gone); }
        foreach (var c in categories)
        {
            if (!rows.TryGetValue(c.Id, out var row)) { row = new CategoryRow(this) { Name = "category_" + c.Code }; rows[c.Id] = row; board.Body.Controls.Add(row); }
            row.Name = "category_" + c.Code; row.Set(c, c.Id == selected);
        }
        if (draft is { IsNew: false } d)
        {
            var fresh = categories.FirstOrDefault(c => c.Id == d.Id);
            if (fresh is null) { draft = null; editor.Close(); Status.ForeColor = Ui.Warning; Status.Text = "Nhóm đang sửa không còn trên máy chủ. Chưa ghi gì."; }
            else if (!saving) Reconcile(d, fresh);
        }
        Count();
        if (draft is not null) editor.Update(draft, saving);
        if (!saving && draft?.Note.Length is null or 0)
        {
            Status.ForeColor = Ui.Muted;
            var unnamed = categories.Count(c => c.Active && Unnamed(c, "vi"));
            Status.Text = categories.Count == 0 ? "" : $"{categories.Count} nhóm · {categories.Count(c => c.Active)} đang hiện" + (unnamed > 0 ? $" · {unnamed} nút trên web chưa có tên tiếng Việt" : "") + $" · cập nhật lúc {DateTimeOffset.Now:HH:mm}.";
        }
        Repaint();
    }

    private void Count()
    {
        filters.SetCount("all", categories.Count);
        filters.SetCount("unnamed", categories.Count(c => Unnamed(c, "vi") || Unnamed(c, "en")));
        filters.SetCount("shown", categories.Count(c => c.Active));
        filters.SetCount("stopped", categories.Count(c => !c.Active));
    }

    internal bool Matches(Category c) => filter switch { "unnamed" => Unnamed(c, "vi") || Unnamed(c, "en"), "shown" => c.Active, "stopped" => !c.Active, _ => true };
    internal Mix MixFor(Category c, string lang) => MixOf(c.Active, c.Code, models ?? [], lang);
    internal IEnumerable<Model> ModelsOf(string code) => (models ?? []).Where(m => m.Category == code).OrderBy(m => m.Status switch { "active" => 0, "draft" => 1, _ => 2 }).ThenBy(m => m.Name, StringComparer.CurrentCulture);

    /// <summary>The name a chip shows now: what is typed in the editor for the category being changed, otherwise what is saved.</summary>
    internal string ShownName(Category c, string lang) => draft is { IsNew: false } d && d.Id == c.Id ? (lang == "en" ? editor.NameEn : editor.NameVi).Trim() : lang == "en" ? c.NameEn : c.NameVi;
    internal bool ShownActive(Category c) => draft is { IsNew: false } d && d.Id == c.Id ? d.Active : c.Active;
    /// <summary>The categories the web shows, in the order the catalogue read returns them (by code), the change being typed included.</summary>
    internal List<(Category Category, string Name, bool Unnamed, bool Preview)> Chips(string lang)
    {
        var list = new List<(Category, string, bool, bool)>();
        foreach (var c in categories)
        {
            var editing = draft is { IsNew: false } d && d.Id == c.Id;
            var code = editing ? Normal(editor.Code) : c.Code; var slug = editing ? editor.Slug.Trim() : c.Slug;
            if (!ShownActive(c)) continue;
            var name = ShownName(c, lang);
            list.Add((c with { Code = code.Length > 0 ? code : c.Code }, name, Unnamed(name, slug, code), editing && Dirty(draft!)));
        }
        if (draft is { IsNew: true } n && n.Active && Normal(editor.Code).Length > 0)
        {
            var name = (lang == "en" ? editor.NameEn : editor.NameVi).Trim();
            list.Add((new Category(n.Id, Normal(editor.Code), editor.Slug.Trim(), editor.NameVi.Trim(), editor.NameEn.Trim(), true), name, Unnamed(name, editor.Slug, editor.Code), true));
        }
        return list.OrderBy(x => x.Item1.Code, StringComparer.Ordinal).ToList();
    }

    internal void SetLanguage(string lang) { language = lang; foreach (var r in rows.Values) r.Invalidate(); shelf.Refresh(); Rearrange(); }

    private void Reconcile(Draft d, Category fresh)
    {
        var old = d.Base!; d.Base = fresh;
        if (old == fresh) return;
        var lines = ChangeLines(old, new Target(fresh.Code, fresh.Slug, fresh.NameVi, fresh.NameEn, fresh.Active));
        if (Same(fresh, Chosen(d)))
        {
            d.Note = $"Phiên khác vừa lưu đúng thay đổi bạn đang soạn cho {fresh.Code} ({string.Join("; ", lines)}). Không cần lưu thêm."; d.NoteTone = Tone.Good;
            return;
        }
        d.Note = $"Phiên khác vừa đổi nhóm này: {string.Join("; ", lines)}. Phần đang soạn của bạn vẫn giữ, chưa ghi gì. Xem lại rồi bấm Lưu."; d.NoteTone = Tone.Warn;
    }

    internal Target Chosen(Draft d) => new(editor.Code, editor.Slug, editor.NameVi, editor.NameEn, d.Active);
    internal bool Dirty(Draft d) => d.Base is null ? editor.Code.Trim().Length + editor.NameVi.Trim().Length + editor.NameEn.Trim().Length > 0 : !Same(d.Base, Chosen(d));
    internal string? Gate(Draft d)
    {
        var t = Chosen(d);
        var problem = NameProblem(t.NameVi, "vi") ?? NameProblem(t.NameEn, "en") ?? CodeProblem(t.Code, d.Id, categories) ?? SlugProblem(t.Slug, d.Id, categories);
        if (problem is not null) return "Sửa các ô báo đỏ để lưu.";
        if (d.Base is not null && Same(d.Base, t)) return "Chưa đổi gì để lưu.";
        return null;
    }

    internal void Choose(Category c)
    {
        if (saving) return;
        if (draft is { } d && d.Id != c.Id && Dirty(d))
        {
            Status.ForeColor = Ui.Warning; Status.Text = d.IsNew ? "Đang tạo nhóm mới. Lưu hoặc hủy trước khi chọn nhóm khác." : $"Đang sửa nhóm {d.Base!.Code}. Lưu hoặc hủy trước khi chọn nhóm khác.";
            board.Reveal(editor); Ui.Pulse(editor); return;
        }
        selected = c.Id;
        foreach (var (id, row) in rows) row.Selected = id == c.Id;
        if (draft?.Id != c.Id)
        {
            draft = new Draft(c); editor.Open(draft);
            Status.ForeColor = Ui.Muted; Status.Text = $"Đang xem nhóm {c.Code}. Chưa ghi gì cho tới khi bấm Lưu.";
        }
        if (!Matches(c) && filter != "all") { filters.Select("all", false); filter = "all"; }
        Repaint(); board.Reveal(editor); if (rows.TryGetValue(c.Id, out var r)) board.Reveal(r);
        editor.FocusFirst();
    }

    internal void OpenNew()
    {
        if (saving) return;
        if (draft is { } d && Dirty(d)) { Status.ForeColor = Ui.Warning; Status.Text = "Đang có thay đổi chưa lưu. Lưu hoặc hủy trước khi tạo nhóm mới."; board.Reveal(editor); Ui.Pulse(editor); return; }
        selected = ""; foreach (var row in rows.Values) row.Selected = false;
        draft = new Draft(null); editor.Open(draft); empty.Visible = false;
        Status.ForeColor = Ui.Muted; Status.Text = "Tạo nhóm mới. Chưa ghi gì cho tới khi bấm Tạo nhóm.";
        Repaint(); board.ToTop(); board.Reveal(editor); editor.FocusFirst();
    }

    internal void Cancel()
    {
        if (draft is null || saving) return;
        var id = draft.IsNew ? "" : draft.Id; draft = null; editor.Close();
        empty.Visible = categories.Count == 0;
        Status.ForeColor = Ui.Muted; Status.Text = "Đã đóng, không ghi gì.";
        Repaint();
        if (rows.TryGetValue(id, out var row)) { board.Reveal(row); row.Focus(); } else FirstFocus?.Focus();
    }

    internal void Typed()
    {
        if (draft is null) return;
        if (draft.IsNew && !draft.SlugTouched) editor.SetSlug(SlugFrom(editor.Code));
        editor.Update(draft, saving); Repaint();
    }
    internal void SlugEdited() { if (draft is not null) draft.SlugTouched = true; }
    internal void Pick(bool active) { if (draft is null || saving) return; draft.Active = active; editor.Update(draft, saving); Repaint(); }
    private void Repaint() { shelf.Refresh(); foreach (var r in rows.Values) r.Invalidate(); Rearrange(); }

    internal async Task OpenModelAsync(string id) { if (openRecord is not null) await openRecord("catalogue", id); }

    internal async Task SaveAsync()
    {
        if (draft is not { } d || saving || Gate(d) is not null) return;
        var t = Chosen(d); var before = d.Base;
        var input = new Dictionary<string, object?> { ["id"] = d.Id, ["code"] = Normal(t.Code), ["slug"] = t.Slug.Trim(), ["nameVi"] = t.NameVi.Trim(), ["nameEn"] = t.NameEn.Trim(), ["active"] = t.Active };
        var what = string.Join("; ", ChangeLines(before, t));
        saving = true; d.Note = ""; var done = false;
        try
        {
            using (Ui.Busy(editor.SaveButton, d.IsNew ? "Đang tạo…" : "Đang lưu…"))
            {
                editor.Update(d, true);
                // save_category checks no version: read again just before sending. Another owner may have changed this
                // category (or taken the code or path), or a reply lost earlier may have landed.
                var fresh = await Read(CancellationToken.None);
                if (IsDisposed) return;
                saving = false; Apply(fresh); saving = true;
                if (draft != d) return;
                var now = categories.FirstOrDefault(c => c.Id == d.Id);
                if (now is not null && Same(now, t))
                {
                    Api.PendingCommands.Succeeded("save_category", input);
                    saving = false; Closed(d.Id);
                    Status.ForeColor = Ui.Success; Status.Text = $"Nhóm {now.Code} đã đúng như bạn soạn (lần lưu trước đã tới máy chủ). Không gửi thêm.";
                    return;
                }
                if (!d.IsNew && before is not null && now != before || Gate(d) is not null)
                {
                    Status.ForeColor = Ui.Warning; Status.Text = Gate(d) is { } g ? $"{g} {editor.FirstProblem}" : "Nhóm vừa được đổi ở phiên khác. Xem lại rồi bấm Lưu lần nữa.";
                    return;
                }
                await Api.CommandAsync("save_category", input, Api.PendingCommands.For("save_category", input));
                Api.PendingCommands.Succeeded("save_category", input);
                done = true;
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            var unknown = ex is HttpRequestException or OperationCanceledException;
            d.Note = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Phần đang soạn vẫn giữ. Bấm Lưu lại vẫn an toàn: trang đọc lại trước, và cùng một yêu cầu thì máy chủ không ghi hai lần."
                : ex is ApiException { Code: "STATE_CONFLICT" } ? "Máy chủ từ chối vì mã hoặc đường dẫn vừa bị một nhóm khác dùng. Trang đọc lại danh sách; đổi mã hoặc đường dẫn rồi lưu lại."
                : Ui.Error(ex) + " Phần đang soạn vẫn giữ.";
            d.NoteTone = unknown ? Tone.Warn : Tone.Bad;
            Status.ForeColor = Ui.Warning; Status.Text = unknown ? "Chưa rõ kết quả lưu nhóm." : "Chưa lưu được nhóm. " + Ui.Error(ex);
            if (ex is ApiException { Code: "STATE_CONFLICT" }) { saving = false; try { Apply(await Read(CancellationToken.None)); } catch (Exception) { } }
        }
        finally
        {
            saving = false;
            if (!IsDisposed && draft == d) { editor.Update(d, false); Repaint(); if (!done) editor.FocusSave(); }
        }
        if (!done || IsDisposed) return;
        Closed(d.Id);
        await RefreshAsync();
        if (IsDisposed) return;
        selected = d.Id; foreach (var (id, row) in rows) row.Selected = id == d.Id;
        Status.ForeColor = Ui.Success; Status.Text = (d.IsNew ? "Đã tạo nhóm. " : $"Đã lưu nhóm {Normal(t.Code)}: ") + what + ".";
        if (rows.TryGetValue(d.Id, out var saved)) { board.Reveal(saved); saved.Focus(); Ui.Pulse(saved); }
    }

    private void Closed(string id)
    {
        draft = null; editor.Close(); Repaint();
        if (rows.TryGetValue(id, out var row)) { board.Reveal(row); row.Focus(); }
    }

    /// <summary>From another page (the audit log): show this category, change open.</summary>
    internal async Task FocusAsync(string id)
    {
        if (!HasLoaded || categories.All(c => c.Id != id)) await RefreshAsync();
        if (categories.FirstOrDefault(c => c.Id == id) is { } c) Choose(c);
    }

    internal bool Wide => this.Logical(board.Width) >= 860;

    protected override void Arrange(Rectangle area)
    {
        empty.Bounds = area; board.Visible = !empty.Visible; if (empty.Visible) return;
        board.Bounds = area;
        var gap = this.S(14); var width = board.Width - this.S(16); var y = 0;
        if (banner.Visible) { var h = banner.Measure(width); banner.SetBounds(0, 0, width, h); y = h + gap; }
        shelf.Compact = this.Logical(board.Height) < 600;
        var sh = shelf.Measure(width); shelf.SetBounds(0, y, width, sh); y += sh + gap;
        filters.SetBounds(0, y, Math.Min(width, filters.PreferredWidth), this.S(36)); y += this.S(36) + this.S(10);
        editor.Visible = draft is not null;
        if (draft is { IsNew: true }) { var eh = editor.Arrange(width, true); editor.SetBounds(0, y, width, eh); y += eh + gap; }
        var wide = Wide; var rowH = this.S(wide ? 68 : 92); var shown = 0;
        foreach (var c in categories)
        {
            var row = rows[c.Id]; var keep = Matches(c) || draft?.Id == c.Id;
            row.Visible = keep; if (!keep) continue;
            row.Wide = wide; row.SetBounds(0, y, width, rowH); y += rowH; shown++;
            if (draft is { IsNew: false } d && d.Id == c.Id) { y += this.S(4); var eh = editor.Arrange(width, true); editor.SetBounds(0, y, width, eh); y += eh + this.S(10); }
            else y += this.S(6);
        }
        if (shown == 0) { noneY = y; y += this.S(60); } else noneY = -1;
        board.SetHeight(Math.Max(0, y));
        board.Body.Invalidate();
    }
    private int noneY = -1;
    internal bool NothingShown => noneY >= 0;


    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S) && draft is not null) { _ = SaveAsync(); return true; }
        if (keyData == (Keys.Control | Keys.N)) { OpenNew(); return true; }
        if (keyData == Keys.Escape && draft is { } d && !saving && !Dirty(d)) { Cancel(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal override bool CanLeave() => !saving;
    internal override bool HasPendingWrite => saving;
    internal override bool CanClose()
    {
        if (!CanLeave()) return false;
        if (draft is not { } d || !Dirty(d)) return true;
        return MessageBox.Show(FindForm(), (d.IsNew ? "Nhóm mới" : $"Thay đổi của nhóm {d.Base!.Code}") + " chưa lưu.\n\nThoát và bỏ thay đổi này?", "Nhóm sản phẩm chưa lưu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }
}

/// <summary>Chips drawn as the web draws them: white, grey edge, round; "Tất cả" filled.</summary>
internal static class WebChip
{
    internal static readonly Color Edge = ColorTranslator.FromHtml("#D5D5D9"), Fill = ColorTranslator.FromHtml("#1B1B1D");
    internal static readonly Font Font = new("Segoe UI", 9.5f);
    internal static int Width(Graphics g, Control owner, string text) => TextRenderer.MeasureText(g, text.Length == 0 ? " " : text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width + owner.S(34);
    /// <summary>Draws one chip; an unnamed one gets a red dashed edge and red text, a selected one a thick primary edge.</summary>
    internal static void Draw(Graphics g, Control owner, Rectangle box, string text, bool filled, bool unnamed, bool selected, bool preview)
    {
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(box, box.Height / 2))
        {
            using var fill = new SolidBrush(filled ? Fill : unnamed ? Kit.Back(Tone.Bad) : Color.White); g.FillPath(fill, path);
            using var edge = new Pen(selected ? Ui.Primary : unnamed ? Ui.Danger : filled ? Fill : Edge, selected ? owner.S(2) : owner.S(1.2f)) { DashStyle = unnamed && !selected ? DashStyle.Dash : DashStyle.Solid };
            g.DrawPath(edge, path);
        }
        g.SmoothingMode = mode;
        var label = text.Length == 0 ? "(trống)" : text;
        Kit.Draw(g, label, preview ? new Font(Font, FontStyle.Italic) : Font, box, filled ? Color.White : unnamed ? Ui.Danger : Ui.Ink, TextFormatFlags.HorizontalCenter);
        if (preview) { using var dot = new SolidBrush(Ui.Primary); g.FillEllipse(dot, box.Right - owner.S(11), box.Top + owner.S(3), owner.S(7), owner.S(7)); }
    }
}

/// <summary>"Khách thấy trên web": the category chips in either language, what is wrong with them said under them.</summary>
internal sealed class WebShelf : Control
{
    private readonly CategoriesView view;
    private readonly SegmentTabs languages = new() { Name = "categoryLanguage", AccessibleName = "Ngôn ngữ trên web" };
    private readonly List<(Rectangle Box, CategoriesView.Category? Category)> hits = [];
    private int hover = -1;
    internal SegmentTabs Languages => languages;
    internal IReadOnlyList<string> Notes { get; private set; } = [];
    internal IReadOnlyList<(string Name, bool Unnamed, bool Preview)> Shown { get; private set; } = [];
    internal WebShelf(CategoriesView view)
    {
        this.view = view; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping; AccessibleName = "Khách thấy trên web";
        languages.BackColor = Ui.Surface; languages.Add("vi", "Tiếng Việt").Name = "categoryLanguage_vi"; languages.Add("en", "Tiếng Anh").Name = "categoryLanguage_en";
        languages.Changed += key => view.SetLanguage(key);
        Controls.Add(languages);
    }
    /// <summary>On a short window the line under the title goes and the chips get lower, so the first rows stay in view.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool Compact { get; set; }
    private int Pad => this.S(Compact ? 16 : 18);
    private int HeadH => this.S(Compact ? 50 : 66);
    private int ChipH => this.S(Compact ? 32 : 36);
    private List<(Rectangle Box, string Text, bool Filled, bool Unnamed, bool Preview, CategoriesView.Category? Category)> Place(Graphics g, int width)
    {
        var lang = view.Language; var list = new List<(Rectangle, string, bool, bool, bool, CategoriesView.Category?)>();
        int x = Pad, y = HeadH, gap = this.S(8), right = width - Pad;
        void Add(string text, bool filled, bool unnamed, bool preview, CategoriesView.Category? c)
        {
            var w = Math.Min(right - Pad, WebChip.Width(g, this, text));
            if (x > Pad && x + w > right) { x = Pad; y += ChipH + gap; }
            list.Add((new Rectangle(x, y, w, ChipH), text, filled, unnamed, preview, c)); x += w + gap;
        }
        Add(lang == "en" ? "All" : "Tất cả", true, false, false, null);
        foreach (var (c, name, unnamed, preview) in view.Chips(lang)) Add(name, false, unnamed, preview, c);
        return list;
    }
    private List<(string Text, Tone Tone)> NoteLines()
    {
        var lang = view.Language; var chips = view.Chips(lang); var lines = new List<(string, Tone)>();
        var unnamed = chips.Where(c => c.Unnamed).Select(c => c.Name.Length == 0 ? c.Category.Code : c.Name).ToList();
        if (unnamed.Count > 0) lines.Add(($"{unnamed.Count} nút đang hiện đúng đường dẫn viết thường vì nhóm chưa có tên {CategoriesView.LanguageName(lang)}: {string.Join(", ", unnamed)}. Khách thấy y như vậy. Chọn nhóm ở dưới để đặt tên.", Tone.Bad));
        if (view.Models is not null)
        {
            var bare = chips.Where(c => !c.Preview && view.MixFor(c.Category, lang).OnWeb == 0).Select(c => c.Name.Length == 0 ? c.Category.Code : c.Name).ToList();
            if (bare.Count > 0) lines.Add(($"{bare.Count} nút chưa có sản phẩm nào trên web ({CategoriesView.LanguageName(lang)}): {string.Join(", ", bare)}. Khách bấm vào sẽ thấy trang trống.", Tone.Warn));
        }
        var stopped = view.Categories.Where(c => !view.ShownActive(c)).Select(c => c.Code).ToList();
        if (stopped.Count > 0) lines.Add(($"Không hiện vì đã ngừng: {string.Join(", ", stopped)}.", Tone.Neutral));
        if (view.Editing is { } d && view.Dirty(d)) lines.Add((d.IsNew ? "Đang xem trước nhóm mới chưa lưu (chấm đỏ)." : $"Đang xem trước thay đổi chưa lưu của {d.Base!.Code} (chấm đỏ).", Tone.Accent));
        return lines;
    }
    internal int Measure(int width)
    {
        using var g = CreateGraphics();
        var chips = Place(g, width); var bottom = chips.Count == 0 ? HeadH : chips.Max(c => c.Box.Bottom);
        var y = bottom + this.S(Compact ? 10 : 14);
        foreach (var (text, _) in NoteLines()) y += TextFit.Wrap(this, text, Kit.Small, width - Pad * 2 - this.S(14)) + this.S(4);
        return y + this.S(Compact ? 8 : 12);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var w = languages.PreferredWidth; languages.SetBounds(Width - Pad - w, this.S(Compact ? 8 : 14), w, this.S(34));
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = hits.FindIndex(h => h.Box.Contains(e.Location) && h.Category is not null); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var hit = hits.FirstOrDefault(h => h.Box.Contains(e.Location));
        if (e.Button == MouseButtons.Left && hit.Category is { } c && view.Categories.FirstOrDefault(x => x.Id == c.Id) is { } real) view.Choose(real);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle);
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10)); using var fill = new SolidBrush(Ui.Surface); using var border = new Pen(Ui.Line);
        e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; hits.Clear();
        var titleRight = languages.Left - this.S(12);
        Kit.Draw(g, "Khách thấy trên web", Kit.Section, new Rectangle(Pad - this.S(2), this.S(Compact ? 10 : 12), Math.Max(10, titleRight - Pad), this.S(26)), Ui.Ink);
        if (!Compact) Kit.Draw(g, "Nút lọc ở trang Sản phẩm và khối Bộ sưu tập của trang chủ, theo thứ tự mã nhóm. Bấm một nút để mở nhóm đó.", Kit.Small, new Rectangle(Pad, this.S(38), Math.Max(10, titleRight - Pad), this.S(20)), Ui.Muted);
        var chips = Place(g, Width); var shown = new List<(string, bool, bool)>();
        for (var i = 0; i < chips.Count; i++)
        {
            var (box, text, filled, unnamed, preview, c) = chips[i];
            var selected = c is not null && c.Id == view.Selected && view.Editing is not null;
            WebChip.Draw(g, this, box, text, filled, unnamed, selected || hits.Count == hover && c is not null, preview);
            hits.Add((box, c)); if (c is not null) shown.Add((text, unnamed, preview));
        }
        Shown = shown;
        var y = (chips.Count == 0 ? HeadH : chips.Max(c => c.Box.Bottom)) + this.S(Compact ? 10 : 14); var notes = new List<string>();
        foreach (var (text, tone) in NoteLines())
        {
            var w = Width - Pad * 2 - this.S(14); var h = TextFit.Wrap(this, text, Kit.Small, w);
            using (var mark = new SolidBrush(tone == Tone.Neutral ? Ui.ControlBorder : Kit.Ink(tone))) g.FillEllipse(mark, Pad, y + this.S(6), this.S(7), this.S(7));
            TextRenderer.DrawText(g, text, Kit.Small, new Rectangle(Pad + this.S(14), y, w, h), tone == Tone.Neutral ? Ui.Muted : Kit.Ink(tone), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += h + this.S(4); notes.Add(text);
        }
        Notes = notes;
        AccessibleDescription = string.Join(", ", shown.Select(s => s.Item1 + (s.Item2 ? " (chưa đặt tên)" : ""))) + ". " + string.Join(" ", notes);
    }
}

/// <summary>One category as a row: code and state, both names, the filter link, and its products on the web.</summary>
internal sealed class CategoryRow : Control
{
    private readonly CategoriesView view; private bool hover, selected;
    internal CategoriesView.Category Category { get; private set; } = null!;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool Wide { get; set; } = true;
    internal CategoryRow(CategoriesView view)
    {
        this.view = view; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Ui.Paper; TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.ListItem;
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool Selected { get => selected; set { if (selected == value) return; selected = value; Invalidate(); } }
    internal void Set(CategoriesView.Category c, bool isSelected)
    {
        Category = c; selected = isSelected;
        AccessibleName = $"{c.Code}, {(CategoriesView.Unnamed(c, "vi") ? "chưa có tên tiếng Việt" : c.NameVi)}";
        Invalidate();
    }
    internal string Describe()
    {
        var c = Category; var mix = view.Models is null ? null : view.MixFor(c, view.Language);
        return $"{(c.Active ? "Đang hiện" : "Đã ngừng")}. Tiếng Việt: {(CategoriesView.Unnamed(c, "vi") ? "chưa đặt tên, đang hiện " + c.NameVi : c.NameVi)}. Tiếng Anh: {(CategoriesView.Unnamed(c, "en") ? "chưa đặt tên, đang hiện " + c.NameEn : c.NameEn)}. "
            + (mix is null ? "" : CategoriesView.MixText(mix, c.Active) + ". ") + "Enter để sửa.";
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) view.Choose(Category); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = e.SuppressKeyPress = true; view.Choose(Category); }
        else if (e.KeyCode is Keys.Up or Keys.Down)
        {
            var list = view.Rows.Values.Where(r => r.Visible).OrderBy(r => r.Top).ToList(); var i = list.IndexOf(this) + (e.KeyCode == Keys.Down ? 1 : -1);
            if (i >= 0 && i < list.Count) { list[i].Focus(); view.Board.Reveal(list[i]); e.Handled = true; }
        }
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); AccessibleDescription = Describe(); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    /// <summary>The columns of the wide row, so a test can read where each part sits.</summary>
    internal (Rectangle Code, Rectangle Vi, Rectangle En, Rectangle Products) Columns()
    {
        var pad = this.S(16); var inner = Width - pad * 2 - this.S(24);
        var codeW = inner * 24 / 100; var nameW = inner * 22 / 100; var x = pad;
        var code = new Rectangle(x, 0, codeW, Height); x += codeW + this.S(10);
        var vi = new Rectangle(x, 0, nameW, Height); x += nameW + this.S(10);
        var en = new Rectangle(x, 0, nameW, Height); x += nameW + this.S(10);
        return (code, vi, en, new Rectangle(x, 0, Width - pad - this.S(24) - x, Height));
    }
    private void DrawName(Graphics g, string label, string value, bool unnamed, Rectangle area, int top)
    {
        Kit.Draw(g, label, Kit.Small, new Rectangle(area.X, top, area.Width, this.S(18)), Ui.Muted);
        if (unnamed)
        {
            var w = Math.Min(area.Width, TextFit.Line(g, value.Length == 0 ? "(trống)" : value, Kit.Strong));
            Kit.Draw(g, value.Length == 0 ? "(trống)" : value, Kit.Strong, new Rectangle(area.X - this.S(3), top + this.S(18), w, this.S(24)), Ui.Danger);
            if (area.X + w + this.S(70) < area.Right) Kit.Pill(g, this, "Chưa đặt tên", Tone.Bad, area.X + w + this.S(4), top + this.S(30), false, selected ? Ui.Surface : null);
        }
        else Kit.Draw(g, value, Kit.Strong, new Rectangle(area.X - this.S(3), top + this.S(18), area.Width, this.S(24)), Ui.Ink);
    }
    internal void DrawBar(Graphics g, Rectangle area, CategoriesView.Mix mix)
    {
        var total = Math.Max(1, mix.Total); var x = area.X;
        var parts = new[] { (mix.OnWeb, Kit.Available), (mix.Hidden, Kit.Check), (mix.Draft, Kit.Blue), (mix.Archived, Ui.ControlBorder) };
        using (var back = new SolidBrush(Ui.Paper)) g.FillRectangle(back, area);
        if (mix.Total == 0) return;
        for (var i = 0; i < parts.Length; i++)
        {
            var (n, color) = parts[i]; if (n == 0) continue;
            var w = i == parts.Length - 1 || parts.Skip(i + 1).All(p => p.Item1 == 0) ? area.Right - x : (int)Math.Round(area.Width * n / (double)total);
            using var b = new SolidBrush(color); g.FillRectangle(b, x, area.Y, Math.Max(this.S(3), w), area.Height); x += w;
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Category is null) return;
        var c = Category; var box = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(box, this.S(10)))
        {
            using var fill = new SolidBrush(selected ? Ui.Soft : hover ? ColorTranslator.FromHtml("#FBFBFC") : Ui.Surface); g.FillPath(fill, path);
            using var edge = new Pen(selected ? Ui.Primary : Focused && ShowFocusCues ? Ui.Focus : Ui.Line, selected ? this.S(1.5f) : 1); g.DrawPath(edge, path);
        }
        if (!c.Active) { using var stripe = new SolidBrush(Ui.ControlBorder); g.FillRectangle(stripe, this.S(1), this.S(10), this.S(3), Height - this.S(20)); }
        var mix = view.Models is null ? null : view.MixFor(c, view.Language);
        var back = selected ? Ui.Surface : (Color?)null;
        if (Wide)
        {
            var (code, vi, en, products) = Columns(); var top = (Height - this.S(44)) / 2;
            var codeW = Math.Min(code.Width - this.S(8), TextFit.Line(g, c.Code, Kit.Strong));
            Kit.Draw(g, c.Code, Kit.Strong, new Rectangle(code.X - this.S(3), top - this.S(2), codeW, this.S(24)), c.Active ? Ui.Ink : Ui.Muted);
            var pill = c.Active ? ("Đang hiện", Tone.Good) : ("Đã ngừng", Tone.Neutral);
            if (code.X + codeW + this.S(90) < code.Right) Kit.Pill(g, this, pill.Item1, pill.Item2, code.X + codeW + this.S(4), top + this.S(10), false, back);
            var link = CategoriesView.FilterLink(c.Code); var menu = CategoriesView.MenuCodes.Contains(c.Code);
            var linkW = Math.Min(code.Width, TextFit.Line(g, link, Kit.Small));
            Kit.Draw(g, link, Kit.Small, new Rectangle(code.X - this.S(3), top + this.S(22), linkW, this.S(22)), Ui.Muted);
            if (menu && code.X + linkW + this.S(80) < code.Right) Kit.Pill(g, this, "Menu web", Tone.Info, code.X + linkW + this.S(2), top + this.S(33), false, back);
            DrawName(g, "Tiếng Việt", c.NameVi, CategoriesView.Unnamed(c, "vi"), vi, top - this.S(2));
            DrawName(g, "Tiếng Anh", c.NameEn, CategoriesView.Unnamed(c, "en"), en, top - this.S(2));
            if (mix is null) Kit.Draw(g, "Chưa đọc được sản phẩm", Kit.Small, products, Ui.Muted);
            else
            {
                Kit.Draw(g, CategoriesView.MixText(mix, c.Active), Kit.Small, new Rectangle(products.X, top - this.S(2), products.Width, this.S(20)), mix.OnWeb == 0 && c.Active ? Ui.Warning : Ui.Ink);
                DrawBar(g, new Rectangle(products.X, top + this.S(26), products.Width, this.S(8)), mix);
            }
        }
        else
        {
            var pad = this.S(16); var right = Width - pad - this.S(20); var y = this.S(10);
            var pill = c.Active ? ("Đang hiện", Tone.Good) : ("Đã ngừng", Tone.Neutral);
            var pw = Kit.Pill(g, this, pill.Item1, pill.Item2, right, y + this.S(11), true, back);
            Kit.Draw(g, c.Code + " · " + CategoriesView.FilterLink(c.Code), Kit.Strong, new Rectangle(pad - this.S(3), y, right - pad - pw - this.S(6), this.S(24)), c.Active ? Ui.Ink : Ui.Muted);
            y += this.S(26);
            var x = pad - this.S(3);
            foreach (var (lang, value) in new[] { ("vi", c.NameVi), ("en", c.NameEn) })
            {
                var unnamed = CategoriesView.Unnamed(c, lang); var text = (lang == "vi" ? "VI " : "EN ") + (value.Length == 0 ? "(trống)" : value);
                var w = Math.Min((right - pad) / 2, TextFit.Line(g, text, Kit.Body));
                Kit.Draw(g, text, Kit.Body, new Rectangle(x, y, w, this.S(24)), unnamed ? Ui.Danger : Ui.Ink); x += w + this.S(12);
            }
            y += this.S(28);
            if (mix is null) Kit.Draw(g, "Chưa đọc được sản phẩm", Kit.Small, new Rectangle(pad, y, right - pad, this.S(20)), Ui.Muted);
            else
            {
                var barW = Math.Min(this.S(120), (right - pad) / 3);
                DrawBar(g, new Rectangle(pad, y + this.S(6), barW, this.S(8)), mix);
                Kit.Draw(g, CategoriesView.MixText(mix, c.Active), Kit.Small, new Rectangle(pad + barW + this.S(10), y - this.S(2), right - pad - barW - this.S(10), this.S(22)), Ui.Ink);
            }
        }
        var open = view.Editing is { IsNew: false } d && d.Id == c.Id;
        var cy = Height / 2; var cx = Width - this.S(18); var a = this.S(5);
        using (var pen = new Pen(Ui.Muted, 1.6f * DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            if (open) g.DrawLines(pen, [new Point(cx - a, cy - a / 2), new Point(cx, cy + a / 2), new Point(cx + a, cy - a / 2)]);
            else g.DrawLines(pen, [new Point(cx - a / 2, cy - a), new Point(cx + a / 2, cy), new Point(cx - a / 2, cy + a)]);
        if (Focused && ShowFocusCues) { using var focus = new Pen(Ui.Focus) { DashStyle = DashStyle.Dot }; g.DrawRectangle(focus, Rectangle.Inflate(box, -3, -3)); }
    }
}

/// <summary>The products of one category, each with how it stands on the web; choosing one opens it on the products page.</summary>
internal sealed class ModelStrip : Control
{
    private List<(CategoriesView.Model Model, string Text, Tone Tone)> items = []; private int more, hover = -1, current = -1;
    private readonly List<Rectangle> hits = [];
    internal event Action<CategoriesView.Model>? Opened;
    internal IReadOnlyList<(CategoriesView.Model Model, string Text, Tone Tone)> Items => items;
    internal int More => more;
    internal ModelStrip() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = Ui.Surface; TabStop = true; AccessibleRole = AccessibleRole.List; AccessibleName = "Sản phẩm trong nhóm"; }
    internal void Set(IEnumerable<CategoriesView.Model> models, bool categoryActive, int cap = 24)
    {
        var all = models.ToList(); items = all.Take(cap).Select(m => { var (t, tone) = CategoriesView.ModelState(m, categoryActive); return (m, t, tone); }).ToList();
        more = all.Count - items.Count; current = items.Count > 0 ? Math.Clamp(current, 0, items.Count - 1) : -1;
        AccessibleDescription = string.Join(", ", items.Select(i => i.Model.Name + ": " + i.Text)) + (more > 0 ? $", và {more} sản phẩm khác" : "");
        TabStop = items.Count > 0; Invalidate();
    }
    private int Columns(int width) => Math.Max(1, width / this.S(270));
    private int RowH => this.S(34);
    internal int Measure(int width) => items.Count == 0 ? this.S(22) : ((items.Count + (more > 0 ? 1 : 0) + Columns(width) - 1) / Columns(width)) * RowH;
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (items.Count == 0) return; var cols = Columns(Width);
        var next = e.KeyCode switch { Keys.Left => current - 1, Keys.Right => current + 1, Keys.Up => current - cols, Keys.Down => current + cols, _ => current };
        if (next != current && next >= 0 && next < items.Count) { current = next; AccessibleDescription = items[current].Model.Name + ": " + items[current].Text + ". Enter để mở trong Sản phẩm."; Invalidate(); e.Handled = true; }
        if (e.KeyCode is Keys.Enter or Keys.Space && current >= 0) { e.Handled = e.SuppressKeyPress = true; Opened?.Invoke(items[current].Model); }
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = hits.FindIndex(h => h.Contains(e.Location)); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); var i = hits.FindIndex(h => h.Contains(e.Location)); if (i < 0) return; Focus(); current = i; Invalidate(); if (e.Button == MouseButtons.Left) Opened?.Invoke(items[i].Model); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); if (current < 0 && items.Count > 0) current = 0; Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); hits.Clear(); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (items.Count == 0) { Kit.Draw(g, "Chưa có sản phẩm nào trong nhóm.", Kit.Small, ClientRectangle, Ui.Muted); return; }
        var cols = Columns(Width); var colW = Width / cols;
        for (var i = 0; i < items.Count; i++)
        {
            var (m, text, tone) = items[i]; var cell = new Rectangle(i % cols * colW, i / cols * RowH, colW - this.S(8), RowH - this.S(4));
            hits.Add(cell);
            if (i == hover || Focused && i == current) { using var path = FieldPaint.Shape(cell, this.S(6)); using var fill = new SolidBrush(Ui.Paper); g.FillPath(fill, path); if (Focused && i == current && ShowFocusCues) { using var edge = new Pen(Ui.Focus); g.DrawPath(edge, path); } }
            var pw = Kit.Pill(g, this, text, tone, cell.Right - this.S(6), cell.Top + cell.Height / 2, true);
            Kit.Draw(g, m.Name, Kit.Body, new Rectangle(cell.X + this.S(6), cell.Y, cell.Width - pw - this.S(16), cell.Height), Ui.Ink);
        }
        if (more > 0) { var i = items.Count; Kit.Draw(g, $"+ {Kit.N(more)} sản phẩm khác: xem ở trang Sản phẩm", Kit.Small, new Rectangle(i % cols * colW + this.S(6), i / cols * RowH, colW - this.S(14), RowH - this.S(4)), Ui.Muted); }
    }
}

/// <summary>Two chips side by side: the Vietnamese and the English name as the web will show them.</summary>
internal sealed class ChipPreview : Control
{
    private string vi = "", en = ""; private bool viBad, enBad;
    internal (string Vi, bool ViUnnamed, string En, bool EnUnnamed) Shown => (vi, viBad, en, enBad);
    internal ChipPreview() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.StaticText; }
    internal void Set(string nameVi, bool viUnnamed, string nameEn, bool enUnnamed) { vi = nameVi; en = nameEn; viBad = viUnnamed; enBad = enUnnamed; AccessibleName = $"Trên web: {vi} / {en}"; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); var x = 0; var h = this.S(34); var y = (Height - h) / 2;
        foreach (var (label, text, bad) in new[] { ("Web tiếng Việt", vi, viBad), ("Web tiếng Anh", en, enBad) })
        {
            var lw = TextFit.Line(g, label, Kit.Small); Kit.Draw(g, label, Kit.Small, new Rectangle(x, y, lw, h), Ui.Muted); x += lw + this.S(6);
            var w = Math.Min(Math.Max(this.S(60), Width / 2 - lw - this.S(18)), WebChip.Width(g, this, text.Length == 0 ? "(trống)" : text));
            WebChip.Draw(g, this, new Rectangle(x, y, w, h), text, false, bad, false, false); x += w + this.S(18);
        }
    }
}

/// <summary>The change for one category, in place under its row: names with their chips, code and path, whether it shows, what that does, save.</summary>
internal sealed class CategoryEditor : Panel
{
    private readonly CategoriesView view;
    private readonly Label namesCaption = Kit.Text("Tên khách thấy", Kit.Section, Ui.Ink), viCaption = Kit.Text("Tên tiếng Việt", Kit.SmallStrong, Ui.Muted), enCaption = Kit.Text("Tên tiếng Anh", Kit.SmallStrong, Ui.Muted),
        viHint = Kit.Text("", Kit.Small, Ui.Muted), enHint = Kit.Text("", Kit.Small, Ui.Muted), codesCaption = Kit.Text("Mã và trạng thái", Kit.Section, Ui.Ink),
        codeCaption = Kit.Text("Mã nhóm", Kit.SmallStrong, Ui.Muted), slugCaption = Kit.Text("Đường dẫn nhóm", Kit.SmallStrong, Ui.Muted), codeHint = Kit.Text("", Kit.Small, Ui.Muted), slugHint = Kit.Text("", Kit.Small, Ui.Muted),
        stateCaption = Kit.Text("Trên web", Kit.SmallStrong, Ui.Muted), modelsCaption = Kit.Text("", Kit.Section, Ui.Ink), modelsHint = Kit.Text("", Kit.Small, Ui.Muted), changes = Kit.Text("", Kit.Small, Ui.Muted), gate = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly TextBox nameVi = new() { Name = "categoryNameVi", AccessibleName = "Tên tiếng Việt" }, nameEn = new() { Name = "categoryNameEn", AccessibleName = "Tên tiếng Anh" },
        code = new() { Name = "categoryCode", AccessibleName = "Mã nhóm", CharacterCasing = CharacterCasing.Upper }, slug = new() { Name = "categorySlug", AccessibleName = "Đường dẫn nhóm", CharacterCasing = CharacterCasing.Lower };
    private readonly Control viSurface, enSurface, codeSurface, slugSurface;
    private readonly ChipPreview preview = new() { Name = "categoryChipPreview" };
    private readonly ChoiceTile showOn, showOff;
    private readonly Notice impact = new("categoryImpact"), note = new("categoryNote");
    private readonly ModelStrip models = new() { Name = "categoryModels" };
    private readonly Button cancel, save;
    private string title = ""; private bool filling, built, isNew;
    private int dividerY, modelsTop;

    internal Button SaveButton => save;
    internal Button CancelButton => cancel;
    internal TextBox NameViBox => nameVi;
    internal TextBox NameEnBox => nameEn;
    internal TextBox CodeBox => code;
    internal TextBox SlugBox => slug;
    internal string NameVi => nameVi.Text;
    internal string NameEn => nameEn.Text;
    internal string Code => code.Text;
    internal string Slug => slug.Text;
    internal string ViHint => viHint.Text;
    internal string EnHint => enHint.Text;
    internal string CodeHint => codeHint.Text;
    internal string SlugHint => slugHint.Text;
    internal Color ViHintColor => viHint.ForeColor;
    internal string ImpactText => impact.Visible ? impact.Text : "";
    internal string NoteText => note.Visible ? note.Text : "";
    internal string GateText => gate.Text;
    internal string ChangesText => changes.Text;
    internal string TitleText => title;
    internal ChipPreview Preview => preview;
    internal ModelStrip ModelList => models;
    internal ChoiceTile ShowChoice => showOn;
    internal ChoiceTile StopChoice => showOff;
    internal string FirstProblem => new[] { viHint, enHint, codeHint, slugHint }.FirstOrDefault(l => l.ForeColor == Ui.Danger)?.Text ?? "";

    internal CategoryEditor(CategoriesView view)
    {
        this.view = view; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping;
        viSurface = Ui.FrameInput(nameVi); enSurface = Ui.FrameInput(nameEn); codeSurface = Ui.FrameInput(code); slugSurface = Ui.FrameInput(slug);
        foreach (var s in new[] { viSurface, enSurface, codeSurface, slugSurface }) s.Dock = DockStyle.None;
        nameVi.PlaceholderText = "Ví dụ: iPhone"; nameEn.PlaceholderText = "Ví dụ: iPhone"; code.PlaceholderText = "Ví dụ: IPHONE"; slug.PlaceholderText = "ví dụ: iphone";
        foreach (var box in new[] { nameVi, nameEn, code }) box.TextChanged += (_, _) => { if (!filling) view.Typed(); };
        slug.TextChanged += (_, _) => { if (filling) return; view.SlugEdited(); view.Typed(); };
        showOn = new ChoiceTile("on", "Hiện trên web", "Có nút lọc; sản phẩm đã đăng hiện") { Name = "categoryShow", Tag = "show", Accent = Kit.Available };
        showOff = new ChoiceTile("off", "Ngừng", "Ẩn nút lọc và sản phẩm trong nhóm") { Name = "categoryStop", Tag = "show", Accent = Ui.Danger };
        showOn.Click += (_, _) => view.Pick(true); showOff.Click += (_, _) => view.Pick(false);
        models.Opened += m => _ = view.OpenModelAsync(m.Id);
        cancel = Ui.Button("Hủy", (_, _) => view.Cancel()); cancel.Name = "categoryCancel";
        save = Ui.Button("Lưu thay đổi", async (_, _) => await view.SaveAsync(), true); save.Name = "categorySave";
        foreach (var l in new[] { viHint, enHint, codeHint, slugHint, modelsHint, changes }) l.AutoEllipsis = false;
        gate.TextAlign = ContentAlignment.MiddleRight;
        var i = 0;
        foreach (var c in new Control[] { viSurface, enSurface, codeSurface, slugSurface, showOn, showOff, models, cancel, save }) c.TabIndex = i++;
        Controls.AddRange([namesCaption, viCaption, viSurface, viHint, enCaption, enSurface, enHint, preview, codesCaption, codeCaption, codeSurface, codeHint, slugCaption, slugSurface, slugHint, stateCaption, showOn, showOff, impact, modelsCaption, modelsHint, models, note, changes, gate, cancel, save]);
        built = true;
    }

    internal void Open(CategoriesView.Draft d)
    {
        filling = true;
        nameVi.Text = d.Base?.NameVi ?? ""; nameEn.Text = d.Base?.NameEn ?? ""; code.Text = d.Base?.Code ?? ""; slug.Text = d.Base?.Slug ?? "";
        filling = false; isNew = d.IsNew; Visible = true; Update(d, false);
    }
    internal void SetSlug(string value) { if (slug.Text == value) return; filling = true; slug.Text = value; filling = false; }
    internal void Close() { Visible = false; }
    /// <summary>The first box a person would fix: an unnamed or empty name first, the code for a new category.</summary>
    internal void FocusFirst()
    {
        var target = isNew ? code : view.Editing?.Base is { } c && CategoriesView.Unnamed(c, "vi") ? nameVi : view.Editing?.Base is { } e && CategoriesView.Unnamed(e, "en") ? nameEn : nameVi;
        target.Focus(); target.SelectAll();
    }
    internal void FocusSave() { if (save.Enabled) save.Focus(); else (new[] { nameVi, nameEn, code, slug }.FirstOrDefault(b => b.Enabled) ?? (Control)cancel).Focus(); }

    private static void Hint(Label label, string? problem, string text, bool warn = false) { label.Text = problem ?? text; label.ForeColor = problem is not null ? Ui.Danger : warn ? Ui.Warning : Ui.Muted; }

    internal void Update(CategoriesView.Draft d, bool saving)
    {
        var c = d.Base; var t = view.Chosen(d); var all = view.Categories;
        title = d.IsNew ? "Tạo nhóm mới" : "Sửa nhóm · " + c!.Code; AccessibleName = title;
        var typedCode = CategoriesView.Normal(t.Code);
        var viUnnamed = CategoriesView.Unnamed(t.NameVi, t.Slug, typedCode); var enUnnamed = CategoriesView.Unnamed(t.NameEn, t.Slug, typedCode);
        Hint(viHint, CategoriesView.NameProblem(t.NameVi, "vi"), viUnnamed ? $"Tên đang trùng {(t.NameVi.Trim() == typedCode ? "mã" : "đường dẫn")}: khách thấy đúng chữ “{t.NameVi.Trim()}”. Đặt tên như khách gọi, ví dụ iPhone, Phụ kiện." : "Hiện ở nút lọc, nhãn sản phẩm và trang chi tiết.", viUnnamed);
        Hint(enHint, CategoriesView.NameProblem(t.NameEn, "en"), enUnnamed ? $"Tên đang trùng {(t.NameEn.Trim() == typedCode ? "mã" : "đường dẫn")}: khách xem web tiếng Anh thấy đúng chữ “{t.NameEn.Trim()}”." : "Khách chọn tiếng Anh trên web thấy tên này.", enUnnamed);
        if (viUnnamed && CategoriesView.NameProblem(t.NameVi, "vi") is null) viHint.ForeColor = Ui.Danger;
        if (enUnnamed && CategoriesView.NameProblem(t.NameEn, "en") is null) enHint.ForeColor = Ui.Danger;
        preview.Set(t.NameVi.Trim(), viUnnamed, t.NameEn.Trim(), enUnnamed);
        var codeProblem = CategoriesView.CodeProblem(t.Code, d.Id, all);
        var menu = CategoriesView.MenuCodes.Contains(c?.Code ?? "") && c!.Code != typedCode;
        Hint(codeHint, codeProblem, typedCode.Length == 0 ? "Chữ in hoa, 2–40 ký tự." : $"Đường lọc trên web: {CategoriesView.FilterLink(typedCode)}" + (c is not null && c.Code != typedCode ? $" (đang là {CategoriesView.FilterLink(c.Code)})" : "") + (menu ? $". Menu web trỏ cố định tới {c!.Code.ToLowerInvariant()}." : "."), c is not null && c.Code != typedCode);
        Hint(slugHint, CategoriesView.SlugProblem(t.Slug, d.Id, all), "Chữ thường, số, gạch ngang; mỗi nhóm một đường dẫn. Web hiện chưa dùng đường dẫn nhóm.");
        showOn.Current = c?.Active == true; showOff.Current = c is { Active: false }; showOn.On = d.Active; showOff.On = !d.Active;
        stateCaption.Text = c is null ? "Trên web" : "Trên web · đang " + (c.Active ? "hiện" : "ngừng");
        var (text, tone) = CategoriesView.Impact(c, t, view.Models); impact.Show(text, tone);
        note.Show(d.Note, d.NoteTone);
        var list = c is null ? [] : view.ModelsOf(c.Code).ToList();
        models.Visible = modelsCaption.Visible = modelsHint.Visible = c is not null;
        if (c is not null)
        {
            models.Set(list, d.Active && c.Active);
            modelsCaption.Text = view.Models is null ? "Sản phẩm trong nhóm" : $"Sản phẩm trong nhóm · {Kit.N(list.Count)}";
            modelsHint.Text = view.Models is null ? "Chưa đọc được danh sách sản phẩm." : list.Count == 0 ? "" : "Bấm một sản phẩm để mở ở trang Sản phẩm. Đổi nhóm của sản phẩm làm ở đó.";
        }
        var lines = CategoriesView.ChangeLines(c, t);
        changes.Text = c is not null && CategoriesView.Same(c, t) ? "" : lines.Count == 0 ? "" : "Khi lưu: " + string.Join("; ", lines) + ".";
        foreach (var box in new[] { nameVi, nameEn, code, slug }) box.Enabled = !saving;
        showOn.Enabled = showOff.Enabled = !saving;
        save.Text = save.AccessibleName = d.IsNew ? "Tạo nhóm" : c!.Active && !d.Active ? "Lưu và ngừng nhóm" : !c.Active && d.Active ? "Lưu và hiện lại" : "Lưu thay đổi";
        var blocked = view.Gate(d);
        gate.Text = saving ? "" : blocked ?? "";
        save.Enabled = blocked is null && !saving; cancel.Enabled = !saving;
        PerformLayout(); Invalidate();
    }

    internal int Arrange(int width, bool apply)
    {
        void Place(Control ctl, int x, int y, int w, int h) { if (apply) ctl.SetBounds(x, y, Math.Max(0, w), Math.Max(0, h)); }
        int pad = this.S(18), gap = this.S(24), top = this.S(58), field = this.S(42);
        var two = this.Logical(width) >= 760;
        var leftW = two ? (width - pad * 2 - gap) / 2 : width - pad * 2;
        var rightX = two ? pad + leftW + gap : pad; var rightW = two ? width - rightX - pad : width - pad * 2;
        int Wrap(Label l, int x, int y, int w) { var h = TextFit.Wrap(this, l.Text, Kit.Small, w); Place(l, x, y, w, h); return h; }
        // Left: the names customers see.
        var ly = top;
        Place(namesCaption, pad, ly, leftW, this.S(26)); ly += this.S(32);
        Place(viCaption, pad, ly, leftW, this.S(20)); ly += this.S(22);
        Place(viSurface, pad, ly, leftW, field); ly += field + this.S(4);
        ly += Wrap(viHint, pad, ly, leftW) + this.S(10);
        Place(enCaption, pad, ly, leftW, this.S(20)); ly += this.S(22);
        Place(enSurface, pad, ly, leftW, field); ly += field + this.S(4);
        ly += Wrap(enHint, pad, ly, leftW) + this.S(10);
        Place(preview, pad, ly, leftW, this.S(40)); ly += this.S(40);
        // Right: code, path and whether it shows.
        var ry = two ? top : ly + this.S(18);
        Place(codesCaption, rightX, ry, rightW, this.S(26)); ry += this.S(32);
        var half = (rightW - this.S(12)) / 2; var pair = this.Logical(rightW) >= 420;
        var codeW = pair ? half : rightW;
        Place(codeCaption, rightX, ry, codeW, this.S(20)); if (pair) Place(slugCaption, rightX + half + this.S(12), ry, half, this.S(20)); ry += this.S(22);
        Place(codeSurface, rightX, ry, codeW, field); if (pair) Place(slugSurface, rightX + half + this.S(12), ry, half, field); ry += field + this.S(4);
        if (pair) { var h1 = TextFit.Wrap(this, codeHint.Text, Kit.Small, half); var h2 = TextFit.Wrap(this, slugHint.Text, Kit.Small, half); Place(codeHint, rightX, ry, half, h1); Place(slugHint, rightX + half + this.S(12), ry, half, h2); ry += Math.Max(h1, h2) + this.S(10); }
        else
        {
            ry += Wrap(codeHint, rightX, ry, rightW) + this.S(10);
            Place(slugCaption, rightX, ry, rightW, this.S(20)); ry += this.S(22);
            Place(slugSurface, rightX, ry, rightW, field); ry += field + this.S(4);
            ry += Wrap(slugHint, rightX, ry, rightW) + this.S(10);
        }
        Place(stateCaption, rightX, ry, rightW, this.S(20)); ry += this.S(24);
        // Side by side while each choice keeps its title and the line under it whole; stacked otherwise.
        var tileW = (rightW - this.S(8)) / 2;
        if (this.Logical(tileW) >= 320) { Place(showOn, rightX, ry, tileW, this.S(54)); Place(showOff, rightX + tileW + this.S(8), ry, tileW, this.S(54)); ry += this.S(54) + this.S(8); }
        else { Place(showOn, rightX, ry, rightW, this.S(54)); ry += this.S(58); Place(showOff, rightX, ry, rightW, this.S(54)); ry += this.S(54) + this.S(8); }
        if (impact.Visible) { var ih = impact.Measure(rightW); Place(impact, rightX, ry, rightW, ih); ry += ih; } else Place(impact, rightX, ry, rightW, 0);
        // Below both: the products of the category, then the save.
        var by = Math.Max(ly, ry) + this.S(16);
        if (models.Visible)
        {
            if (apply) modelsTop = by - this.S(8);
            int capW, hintW; using (var mg = CreateGraphics()) { capW = TextFit.Line(mg, modelsCaption.Text, Kit.Section) + this.S(6); hintW = TextFit.Line(mg, modelsHint.Text, Kit.Small) + this.S(6); }
            Place(modelsCaption, pad, by, Math.Min(capW, width - pad * 2), this.S(26));
            if (hintW <= width - pad * 2 - capW - this.S(8)) { Place(modelsHint, pad + capW + this.S(8), by + this.S(4), width - pad * 2 - capW - this.S(8), this.S(20)); by += this.S(32); }
            else { by += this.S(28); var hh = modelsHint.Text.Length > 0 ? Wrap(modelsHint, pad, by, width - pad * 2) : 0; Place(modelsHint, pad, by, width - pad * 2, hh); by += hh + this.S(8); }
            var mh = models.Measure(width - pad * 2); Place(models, pad, by, width - pad * 2, mh); by += mh + this.S(12);
        }
        else modelsTop = 0;
        if (note.Visible) { var nh = note.Measure(width - pad * 2); Place(note, pad, by, width - pad * 2, nh); by += nh + this.S(10); } else Place(note, pad, by, width - pad * 2, 0);
        if (apply) dividerY = by;
        by += this.S(12);
        var buttonsW = Kit.Fit(save).Width + Kit.Fit(cancel).Width + this.S(8);
        var rowWide = this.Logical(width) >= 640;
        var textW = rowWide ? width - pad * 2 - buttonsW - this.S(16) : width - pad * 2;
        var ch = changes.Text.Length > 0 ? TextFit.Wrap(this, changes.Text, Kit.Small, textW) : 0;
        Place(changes, pad, by, textW, ch);
        var gh = gate.Text.Length > 0 ? this.S(20) : 0;
        if (rowWide)
        {
            Place(gate, pad, by + ch, textW, gh); gate.TextAlign = ContentAlignment.MiddleLeft;
            var right = width - pad; var bh = this.S(40); var bottom = Math.Max(by + ch + gh, by + bh);
            foreach (var b in new[] { save, cancel }) { var size = Kit.Fit(b); right -= size.Width; Place(b, right, by + (bh - size.Height) / 2, size.Width, size.Height); right -= this.S(8); }
            return bottom + pad;
        }
        by += ch + (ch > 0 ? this.S(4) : 0);
        Place(gate, pad, by, width - pad * 2, gh); by += gh + (gh > 0 ? this.S(4) : 0);
        var rx = width - pad;
        foreach (var b in new[] { save, cancel }) { var size = Kit.Fit(b); rx -= size.Width; Place(b, rx, by, size.Width, size.Height); rx -= this.S(8); }
        return by + this.S(40) + pad;
    }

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
        var g = e.Graphics; var pad = this.S(18);
        using var font = new Font("Segoe UI Semibold", 14f);
        var w = TextFit.Line(g, title, font);
        Kit.Draw(g, title, font, new Rectangle(pad - this.S(2), this.S(10), Math.Min(w + this.S(4), Width - pad * 2), this.S(36)), Ui.Ink);
        using var line = new Pen(Ui.Line);
        if (modelsTop > 0) g.DrawLine(line, pad, modelsTop, Width - pad, modelsTop);
        if (dividerY > 0) g.DrawLine(line, pad, dividerY, Width - pad, dividerY);
    }
}
