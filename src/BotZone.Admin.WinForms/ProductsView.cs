using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>One locale of a product's content as the server saved it. Status is empty when the locale has no row yet.</summary>
internal sealed record ProductText(string Name, string Description, string SeoTitle, string Status)
{
    internal static readonly ProductText Missing = new("", "", "", "");
    internal static ProductText From(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Object
        ? new(Ui.Text(v, "name"), Ui.Text(v, "description"), Ui.Text(v, "seoTitle"), Ui.Text(v, "status")) : Missing;
    internal bool Exists => Status.Length > 0;
    internal bool Published => Status == "published";
    internal bool Complete => Name.Trim().Length > 0 && Description.Trim().Length > 0 && SeoTitle.Trim().Length > 0;
    /// <summary>The same three texts, whatever line breaks they were typed with.</summary>
    internal bool SameText(string name, string description, string seo) => name == Name && ProductsView.Wire(description) == ProductsView.Wire(Description) && seo == SeoTitle;
}

/// <summary>One sale version (SKU) of a model.</summary>
internal sealed record ProductVersion(JsonElement Row)
{
    internal string Id => Ui.Text(Row, "id");
    internal string Sku => Ui.Text(Row, "sku");
    internal decimal Price => decimal.TryParse(Ui.Text(Row, "priceVnd"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
    internal string CareFee => Ui.Text(Row, "careFeeVnd");
    internal int Months => Kit.Int(Row, "standardWarrantyMonths");
    internal bool Serialized => Ui.Text(Row, "trackingMode") != "quantity";
    internal bool Active => CareCase.Flag(Row, "active");
    internal int Available => Kit.Int(Row, "available");
    internal string Options => Row.TryGetProperty("options", out var o) && o.ValueKind == JsonValueKind.Object
        ? string.Join(" · ", o.EnumerateObject().Select(x => x.Value.ValueKind == JsonValueKind.String ? x.Value.GetString() ?? "" : x.Value.ToString()).Where(x => x.Length > 0)) : "";
}

/// <summary>A product model as the D17 read returns it: its content in both languages and its sale versions.</summary>
internal sealed record ProductModel(JsonElement Row)
{
    internal string Id => Ui.Text(Row, "id");
    internal string Slug => Ui.Text(Row, "slug");
    internal string ModelCode => Ui.Text(Row, "model_code");
    internal string Status => Ui.Text(Row, "business_status");
    internal string Category => Ui.Text(Row, "category");
    internal bool CategoryActive => !Row.TryGetProperty("category_active", out var v) || v.ValueKind != JsonValueKind.False;
    internal ProductText Vi => ProductText.From(Row, "vi");
    internal ProductText En => ProductText.From(Row, "en");
    internal ProductText Text(string locale) => locale == "en" ? En : Vi;
    internal string Name => Vi.Name.Trim() is { Length: > 0 } vi ? vi : En.Name.Trim() is { Length: > 0 } en ? en : ModelCode;
    internal IReadOnlyList<ProductVersion> Versions => Ui.Rows(Row, "variants").Select(x => new ProductVersion(x)).ToList();
    internal IReadOnlyList<string> Compatible => Ui.Rows(Row, "compatible").Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : x.ToString()).Where(x => x.Length > 0).ToList();
    /// <summary>Both languages published with a name, a description and a search title.</summary>
    internal bool Ready => Vi.Published && En.Published && Vi.Complete && En.Complete;
    internal bool Stopped => Status is "discontinued" or "archived";
    /// <summary>Where the model waits: content to write, the owner to open it for sale, on sale, or no longer sold.</summary>
    internal string Queue => Stopped ? "stopped" : !Ready ? "content" : Status != "active" || !Versions.Any(v => v.Active) ? "launch" : "selling";
    /// <summary>The storefront shows a locale only for an active model in an active category, once that locale is published.</summary>
    internal bool Visible(string locale) => Status == "active" && CategoryActive && Text(locale).Published;
    /// <summary>False for a row from an API before D17, which has no content to edit.</summary>
    internal static bool Current(JsonElement row) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty("vi", out _) && row.TryGetProperty("variants", out _);
}

// Products & versions: one row per model. Content staff write the Vietnamese and English content in place, opened on
// what is saved; a published locale is updated where it stands, taking it down to draft is a separate, confirmed step,
// and a save made meanwhile in another session is never overwritten (D17). The owner adds models and versions, sets
// prices and opens a model for sale; order and warehouse staff read.
// Layout (D31–D35): the catalogue is a readiness table (model × the conditions for opening it for sale), grouped by
// where each model waits; opening a model shows its own page, with Vietnamese and English side by side.
internal sealed class ProductsView : WorkspacePage
{
    private static readonly (string Key, string Title, string Short)[] Queues =
        [("content", "Cần nội dung", "Nội dung"), ("launch", "Chờ mở bán", "Mở bán"), ("selling", "Đang bán", "Đang bán"), ("stopped", "Ngừng / lưu trữ", "Ngừng")];
    private static readonly (string Key, string Name)[] Locales = [("vi", "Tiếng Việt"), ("en", "Tiếng Anh")];
    private const int NameLimit = 200, DescriptionLimit = 10000, SeoLimit = 200;
    private const string All = "all";

    /// <summary>Text being edited for one locale, with what was saved when editing began (sent back as <c>expected</c>).</summary>
    private sealed record Draft(ProductText Base, string Name, string Description, string Seo);

    private readonly string role;
    private readonly Action<string> openInventory;
    private readonly SegmentTabs groupTabs = new() { Name = "productGroups", AccessibleName = "Nhóm mẫu sản phẩm" };
    private readonly ReadyLegend legend = new() { Name = "productLegend" };
    private readonly Card listCard = new() { Name = "productCatalogue" };
    private readonly SearchField search = new("productSearch", "Tìm tên, mã mẫu, SKU");
    private readonly ReadinessMatrix matrix = new("productMatrix", "Độ sẵn sàng mở bán của các mẫu");
    private readonly EmptyPanel empty = new("productEmpty");
    private readonly SidePanel preview = new("productPreview");
    private readonly Label pName = Kit.Text("", new Font("Segoe UI Semibold", 13f)), pIdentity = Kit.Text("", Kit.Small, Ui.Muted), pShop = Kit.Text("", Kit.Body, Ui.Ink);
    private readonly Tag pState = new("productState");
    private readonly Notice pConflict = new("productConflict");
    private readonly SegmentTabs langTabs = new() { Name = "productLocale", BackColor = Ui.Surface, AccessibleName = "Ngôn ngữ đang sửa" };
    private readonly Dictionary<string, SegmentTabs.Segment> langSegments = [];
    private readonly Label lName = Kit.Text("Tên sản phẩm", Kit.SmallStrong, Ui.Muted), lDescription = Kit.Text("Mô tả", Kit.SmallStrong, Ui.Muted), lSeo = Kit.Text("Tiêu đề trên công cụ tìm kiếm", Kit.SmallStrong, Ui.Muted);
    private readonly Label cName = Count("productNameCount"), cDescription = Count("productDescriptionCount"), cSeo = Count("productSeoCount");
    private readonly Label rName = Reference("productNameOther"), rDescription = Reference("productDescriptionOther"), rSeo = Reference("productSeoOther");
    private readonly TextBox eName = new() { Name = "productName", AccessibleName = "Tên sản phẩm", MaxLength = NameLimit, Font = Kit.Body };
    private readonly TextBox eDescription = new() { Name = "productDescription", AccessibleName = "Mô tả", Multiline = true, AcceptsReturn = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, MaxLength = DescriptionLimit, Font = Kit.Body };
    private readonly TextBox eSeo = new() { Name = "productSeo", AccessibleName = "Tiêu đề trên công cụ tìm kiếm", MaxLength = SeoLimit, Font = Kit.Body };
    private readonly Control fName, fDescription, fSeo;
    // The other language's column on a wide page: captions, and its text (grey boxes for the writer, plain text for readers).
    private readonly Label xlName = Kit.Text("Tên sản phẩm", Kit.SmallStrong, Ui.Muted), xlDescription = Kit.Text("Mô tả", Kit.SmallStrong, Ui.Muted), xlSeo = Kit.Text("Tiêu đề trên công cụ tìm kiếm", Kit.SmallStrong, Ui.Muted);
    private readonly ReferenceText xName = new("productTwinName", "Tên sản phẩm, ngôn ngữ kia", false), xDescription = new("productTwinDescription", "Mô tả, ngôn ngữ kia", true), xSeo = new("productTwinSeo", "Tiêu đề tìm kiếm, ngôn ngữ kia", false);
    private readonly Label qName = Kit.Text("", Kit.Body, Ui.Ink), qDescription = Kit.Text("", Kit.Body, Ui.Ink), qSeo = Kit.Text("", Kit.Body, Ui.Ink);
    private readonly Label pVersionsTitle = Kit.Text("", Kit.Strong), pContentTitle = Kit.Text("Nội dung trên trang bán", Kit.Strong);
    // What readers see of the content: plain text, so nothing looks editable that is not.
    private readonly Label oName = Kit.Text("", Kit.Body, Ui.Ink), oDescription = Kit.Text("", Kit.Body, Ui.Ink), oSeo = Kit.Text("", Kit.Body, Ui.Ink);
    private readonly KitGrid pVersions = new("productVersions", "Phiên bản bán", height: 48);
    private readonly Button save, publish, unpublish, revert, confirm, cancel, keepMine, takeTheirs;
    private readonly Button launch, price, addVersion, changeStatus, compat, inventory;
    private readonly Button addProduct; private readonly FixedHost searchHost;

    private List<ProductModel> all = [];
    private readonly Dictionary<string, Draft> edits = [];
    // Locales whose text was saved in another session after editing began here.
    private readonly HashSet<string> stale = [];
    private ProductModel? shown;
    private string state = "", locale = "vi", mode = "", sent = "", sentKey = "", failure = "", failedKey = "", conflictStatus = "";
    private Tone failureTone = Tone.Bad;
    private bool loading, saving, opening, detailOpen, disposing, outdated, truncated, sentWarning, twin;

    internal string ActiveQueue => state;
    internal string Locale => locale;
    internal string Mode => mode;
    internal ProductModel? Shown => shown;
    internal IReadOnlyList<ProductModel> Models => all;
    internal int UnsavedCount => edits.Count;
    /// <summary>True while a model's own page is open instead of the catalogue.</summary>
    internal bool DetailOpen => detailOpen;
    /// <summary>True when the open model shows Vietnamese and English side by side.</summary>
    internal bool SideBySide => twin;

    internal ProductsView(ApiClient api, Actor actor, Action<string> openInventory) : base(api, "Sản phẩm & phiên bản")
    {
        role = actor.Role;
        this.openInventory = openInventory;
        Subtitle = role switch
        {
            "content_staff" => "Soạn nội dung tiếng Việt và tiếng Anh của từng mẫu. Giá, phiên bản và tồn kho chỉ xem.",
            "owner" => "Thêm mẫu và phiên bản, đặt giá, mở bán. Nội dung tiếng Việt và tiếng Anh do nhân viên nội dung soạn.",
            _ => "Tra cứu mẫu sản phẩm, phiên bản, giá và số còn bán."
        };
        addProduct = Ui.Button("Thêm mẫu sản phẩm", async (s, _) => await OwnerAsync("create_product", (Control)s!));
        addProduct.Name = "productAdd"; addProduct.AccessibleName = "Thêm mẫu sản phẩm";
        // The search looks through the whole catalogue, so it sits in the title row, above the groups.
        searchHost = AddAction(new FixedHost(search, 280, 38, share: .24f) { Name = "productSearchHost" });
        if (role == "owner") AddAction(addProduct);
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));

        groupTabs.Add(All, "Tất cả").Name = "productQueue_" + All;
        foreach (var (key, title, _) in Queues) groupTabs.Add(key, title).Name = "productQueue_" + key;
        groupTabs.Changed += key => Select(key);
        matrix.AddColumn("model", "Mẫu sản phẩm", "Mẫu", 30, 150);
        matrix.AddColumn("vi", "Tiếng Việt", "VI", 15, 112);
        matrix.AddColumn("en", "Tiếng Anh", "EN", 15, 112);
        matrix.AddColumn("versions", "Phiên bản · giá", "Phiên bản", 20, 130);
        matrix.AddColumn("stock", "Còn bán", "Còn", 8, 96);
        matrix.AddColumn("shop", "Trang bán", "Bán", 14, 124);
        matrix.Opened += row => { if (row.Source is ProductModel p) Open(p); };
        search.Box.TextChanged += (_, _) => { if (detailOpen && search.Box.ContainsFocus) { detailOpen = false; Rearrange(); } Bind(); };
        search.Submitted += () => { if (matrix.Rows.Count > 0) matrix.Focus(); };
        listCard.Controls.AddRange([matrix, empty]);
        listCard.Layout += (_, _) => ArrangeList();

        foreach (var (key, name) in Locales) langSegments[key] = langTabs.Add(key, name);
        langTabs.Changed += key => { if (shown is null || key == locale) return; locale = key; mode = ""; failedKey = ""; SyncMode(); LoadEditor(); Evaluate(); };
        fName = Frame(eName); fDescription = Frame(eDescription); fSeo = Frame(eSeo);
        foreach (var box in new[] { eName, eDescription, eSeo }) box.TextChanged += (_, _) => Edited();
        // On a short window the panel scrolls: the field being typed in is brought fully into view.
        foreach (var (box, frame) in new[] { (eName, fName), (eDescription, fDescription), (eSeo, fSeo) }) box.Enter += (_, _) => { if (frame.Visible) preview.Facts.Reveal(frame); };
        // Clicking the other language's text moves the editor there, on the same field.
        foreach (var (other, box) in new[] { (xName, eName), (xDescription, eDescription), (xSeo, eSeo) }) other.Chosen += () => Switch(box);
        pVersions.AddColumn("Version", "Phiên bản", 44, 150);
        pVersions.AddColumn("Price", "Giá bán", 26, 110, true);
        pVersions.AddColumn("Stock", "Còn bán", 14, 88, true);
        pVersions.AddColumn("Open", "Bán", 16, 96);
        pVersions.RowSelected += _ => Evaluate();
        foreach (var label in new[] { pName, pShop, rDescription, oName, oDescription, oSeo, qName, qDescription, qSeo }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        oName.Name = "productNameText"; oDescription.Name = "productDescriptionText"; oSeo.Name = "productSeoText";
        qName.Name = "productTwinNameText"; qDescription.Name = "productTwinDescriptionText"; qSeo.Name = "productTwinSeoText";
        pState.BackColor = Ui.Surface;
        preview.Facts.Body.Controls.AddRange([pName, pState, pIdentity, pShop, pConflict, pContentTitle, langTabs, lName, cName, fName, rName, oName, lDescription, cDescription, fDescription, rDescription, oDescription, lSeo, cSeo, fSeo, rSeo, oSeo,
            xlName, xName, qName, xlDescription, xDescription, qDescription, xlSeo, xSeo, qSeo, pVersionsTitle, pVersions]);
        preview.Body = ArrangePreview;
        preview.SetBackText("← Danh mục");
        preview.Footer.MaxButtonWidth = 260;

        save = Footer("Lưu nháp", "productSave", async () => await SaveAsync(PrimaryStatus), true);
        publish = Footer("Xuất bản", "productPublish", async () => await SaveAsync("published"));
        unpublish = Footer("Gỡ xuống thành nháp", "productUnpublish", () => { if (shown is null || saving) return; mode = "unpublish"; failedKey = ""; Evaluate(); if (confirm!.CanFocus) confirm.Focus(); });
        revert = Footer("Hoàn tác", "productRevert", () => { if (shown is { } p && !saving) { edits.Remove(Key(p, locale)); stale.Remove(Key(p, locale)); merged.Remove(Key(p, locale)); mode = ""; failedKey = ""; LoadEditor(); Evaluate(); Bind(); KeepFocus(); } });
        confirm = Footer("Gỡ xuống thành nháp", "productConfirmUnpublish", async () => await SaveAsync("draft"), true);
        cancel = Footer("Thôi", "productCancel", () => { mode = ""; Evaluate(); KeepFocus(unpublish); });
        keepMine = Footer("Lưu bản của tôi", "productKeepMine", async () => await KeepMineAsync(), true);
        takeTheirs = Footer("Dùng bản mới", "productTakeTheirs", () => { if (shown is { } p && !saving) { edits.Remove(Key(p, locale)); stale.Remove(Key(p, locale)); merged.Remove(Key(p, locale)); mode = ""; failedKey = ""; LoadEditor(); Evaluate(); Bind(); KeepFocus(); } });
        launch = Footer("Mở bán mẫu này", "productLaunch", async () => await OwnerAsync("update_product_status", launch!, open: true), true);
        price = Beside("Sửa giá / mở bán", "productPrice", async () => await OwnerAsync("update_variant", price!));
        addVersion = Footer("Thêm phiên bản", "productAddVersion", async () => await OwnerAsync("create_variant", addVersion!));
        changeStatus = Footer("Đổi trạng thái mẫu", "productStatus", async () => await OwnerAsync("update_product_status", changeStatus!));
        compat = Footer("Ghép phụ kiện", "productCompat", async () => await OwnerAsync("set_compatibility", compat!));
        inventory = Beside("Xem tồn ở Kho", "productInventory", () => { if (pVersions.SelectedSource is ProductVersion v) openInventory(v.Id); });
        preview.ShowEmpty("Chưa chọn mẫu", "Chọn một mẫu sản phẩm để xem nội dung tiếng Việt, tiếng Anh và các phiên bản bán.");
        preview.BackRequested += Back;
        Controls.AddRange([groupTabs, legend, listCard, preview]);
        ApplyReadOnly();
    }
    private Button Footer(string text, string name, Action click, bool primary = false)
    {
        var button = preview.Footer.Add(Ui.Button(text, (_, _) => click(), primary));
        button.Name = name;
        return button;
    }
    private Button Beside(string text, string name, Action click)
    {
        var button = Ui.Button(text, (_, _) => click());
        button.Name = name; button.Margin = Padding.Empty; button.Visible = false;
        preview.Facts.Body.Controls.Add(button);
        return button;
    }
    private static Label Count(string name) { var label = Kit.Text("", Kit.Small, Ui.Muted); label.Name = name; label.TextAlign = ContentAlignment.MiddleRight; return label; }
    private static Label Reference(string name) { var label = Kit.Text("", Kit.Small, Ui.Muted); label.Name = name; return label; }
    private static Control Frame(TextBox box) { var frame = Ui.FrameInput(box); frame.Dock = DockStyle.None; return frame; }
    private bool Writer => role == "content_staff";
    private void ApplyReadOnly()
    {
        foreach (var box in new[] { eName, eDescription, eSeo }) { box.ReadOnly = !Writer; box.BackColor = Ui.Surface; }
        cName.Visible = cDescription.Visible = cSeo.Visible = Writer;
    }

    // ------------------------------------------------------------------ text helpers
    /// <summary>How the server stores line breaks; the text box shows them as Windows breaks.</summary>
    internal static string Wire(string text) => text.Replace("\r\n", "\n");
    private static string Display(string text) => Wire(text).Replace("\n", "\r\n");
    private static string Key(ProductModel p, string loc) => p.Id + "|" + loc;
    private static string LocaleName(string loc) => loc == "en" ? "Tiếng Anh" : "Tiếng Việt";
    private static string Lower(string loc) => loc == "en" ? "tiếng Anh" : "tiếng Việt";
    private static string Other(string loc) => loc == "en" ? "vi" : "en";
    private bool Mine(ProductModel p) => p.Queue switch { "content" => Writer, "launch" => role == "owner", _ => false };
    private bool Edited(ProductModel p) => edits.Keys.Any(k => k.StartsWith(p.Id + "|", StringComparison.Ordinal));
    private static string StatusLabel(string status) => status switch { "active" => "Đang kinh doanh", "draft" => "Chưa mở bán", "discontinued" => "Ngừng kinh doanh", "archived" => "Lưu trữ", _ => status };
    private static Tone StatusTone(string status) => status switch { "active" => Tone.Good, "draft" => Tone.Info, "discontinued" => Tone.Warn, _ => Tone.Neutral };
    private static string Lack(ProductText text) => !text.Exists ? "chưa có" : !text.Published ? "nháp" : text.Description.Trim().Length == 0 ? "thiếu mô tả" : text.Complete ? "" : "thiếu nội dung";
    private static int Order(string queue) => Array.FindIndex(Queues, q => q.Key == queue);
    private static string PriceRange(ProductModel p)
    {
        var prices = p.Versions.Select(v => v.Price).Where(v => v > 0).ToList();
        if (prices.Count == 0) return "";
        var (low, high) = (prices.Min(), prices.Max());
        return low == high ? Kit.N(low) + " ₫" : $"{Kit.N(low)} – {Kit.N(high)} ₫";
    }
    /// <summary>The range's short form for a narrow column: where the prices start.</summary>
    /// <remarks>In millions it is rounded down, so "từ" stays true.</remarks>
    private static string PriceFrom(ProductModel p)
    {
        var prices = p.Versions.Select(v => v.Price).Where(v => v > 0).Distinct().ToList();
        if (prices.Count < 2) return "";
        var low = prices.Min();
        var from = $"từ {Kit.N(low)} ₫";
        return low < 1_000_000 ? from : from + "|từ " + (Math.Floor(low / 100_000m) / 10m).ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + " triệu";
    }

    // ------------------------------------------------------------------ readiness cells
    /// <summary>
    /// One language of a model: missing (no text yet, or published without a description) blocks the sale and is outlined;
    /// a draft is not published yet; a model no longer sold shows its facts without marking anything as missing.
    /// </summary>
    private ReadyCell LocaleCell(ProductModel p, string loc)
    {
        var t = p.Text(loc);
        var editing = edits.ContainsKey(Key(p, loc)) ? "đang sửa, chưa lưu" : ""; var busy = editing.Length > 0 ? "đang sửa" : "";
        if (p.Stopped) return new(t.Published ? "Đã xuất bản" : t.Exists ? "Nháp" : "Chưa có", editing, Readiness.Off, SubBrief: busy);
        if (!t.Exists) return new("Chưa có", editing.Length > 0 ? editing : "chưa soạn", Readiness.Missing, SubBrief: busy);
        if (!t.Published) return new("Nháp", editing.Length > 0 ? editing : t.Description.Trim().Length == 0 ? "thiếu mô tả" : !t.Complete ? "thiếu nội dung" : "chưa xuất bản", Readiness.Draft, SubBrief: busy);
        if (!t.Complete) return new(t.Description.Trim().Length == 0 ? "Thiếu mô tả" : "Thiếu nội dung", editing.Length > 0 ? editing : "đã xuất bản", Readiness.Missing, Brief: "Thiếu", SubBrief: busy);
        return new("Đã xuất bản", editing, Readiness.Done, Brief: "Đủ", SubBrief: busy);
    }
    /// <summary>A model opens for sale only with at least one version open for sale.</summary>
    private static ReadyCell VersionsCell(ProductModel p)
    {
        var versions = p.Versions;
        var open = versions.Count(v => v.Active);
        var text = versions.Count == 0 ? "Chưa có" : $"{Kit.N(versions.Count)} phiên bản";
        var brief = versions.Count == 0 ? "" : $"{Kit.N(versions.Count)} bản";
        if (p.Stopped) return new(versions.Count == 0 ? "Chưa có phiên bản" : text, PriceRange(p), Readiness.Off, SubBrief: PriceFrom(p));
        if (versions.Count == 0) return new(text, "cần thêm phiên bản", Readiness.Missing);
        if (open == 0) return new(text, "chưa mở bán phiên bản nào", Readiness.Missing, Brief: brief);
        return new(text, PriceRange(p), Readiness.Done, Brief: brief, SubBrief: PriceFrom(p));
    }
    /// <summary>Units left to sell; none left never blocks opening, so it is a warning, not a missing condition.</summary>
    private static ReadyCell StockCell(ProductModel p)
    {
        var available = p.Versions.Where(v => v.Active).Sum(v => v.Available);
        if (p.Stopped || p.Versions.All(v => !v.Active)) return new(available > 0 ? Kit.N(available) : "—", "", Readiness.Off);
        return available == 0 ? new("0", "hết hàng", Readiness.Low) : new(Kit.N(available), "", Readiness.Plain);
    }
    /// <summary>Where the model stands on the storefront and who acts next.</summary>
    private ReadyCell ShopCell(ProductModel p) => p.Queue switch
    {
        "content" => new("Chờ nội dung", Writer ? "việc của bạn" : "nhân viên nội dung", Readiness.Plain, Writer ? Tone.Accent : Tone.Warn),
        "launch" => new("Chờ mở bán", role == "owner" ? "việc của bạn" : "chủ cửa hàng", Readiness.Plain, role == "owner" ? Tone.Accent : Tone.Info),
        "selling" => new("Đang bán", p.CategoryActive ? "" : "nhóm sản phẩm đang tắt", Readiness.Plain, Tone.Good),
        _ => new(StatusLabel(p.Status), "", Readiness.Plain, Tone.Neutral)
    };
    private ReadyRow Row(ProductModel p)
    {
        ReadyCell[] cells = [LocaleCell(p, "vi"), LocaleCell(p, "en"), VersionsCell(p), StockCell(p), ShopCell(p)];
        string Say(ReadyCell c) => c.Text + (c.Sub.Length > 0 ? " (" + c.Sub + ")" : "");
        var spoken = $"{p.Name}: tiếng Việt {Say(cells[0])}, tiếng Anh {Say(cells[1])}, phiên bản {Say(cells[2])}, còn bán {Say(cells[3])}, trang bán {Say(cells[4])}";
        return new ReadyRow(p.Id, p, p.Queue, p.Name, string.Join(" · ", new[] { p.ModelCode, p.Category }.Where(t => t.Length > 0)), cells, spoken);
    }
    private string GroupNote(string key, List<ProductModel> rows)
    {
        string CountOf(Func<ProductModel, bool> match, string text) => rows.Count(match) is var n and > 0 ? $"{Kit.N(n)} {text}" : "";
        string Join(params string[] parts) => string.Join(" · ", parts.Where(x => x.Length > 0));
        return key switch
        {
            "content" => Join(CountOf(x => !x.Vi.Published || !x.En.Published, "còn nháp"), CountOf(x => x.Vi.Published && x.En.Published, "thiếu nội dung")) is { Length: > 0 } c ? c : "cần soạn",
            "launch" => role == "owner" ? "nội dung đã xuất bản, chờ bạn mở bán" : "chờ chủ cửa hàng mở bán",
            "selling" => "khách thấy cả hai ngôn ngữ",
            _ => Join(CountOf(x => x.Status == "discontinued", "ngừng"), CountOf(x => x.Status == "archived", "lưu trữ"))
        };
    }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var catalogue = !detailOpen;
        groupTabs.Visible = listCard.Visible = catalogue;
        preview.Visible = detailOpen;
        preview.SetStacked(true);
        if (catalogue)
        {
            var tabs = this.S(36);
            var room = area.Width - groupTabs.PreferredWidth - this.S(24);
            // The legend gives way first; the groups then squeeze their padding rather than lose one.
            legend.Visible = room >= legend.PreferredWidth;
            groupTabs.SetBounds(area.Left, area.Top, Math.Min(groupTabs.PreferredWidth, area.Width), tabs);
            if (legend.Visible) legend.SetBounds(area.Right - legend.PreferredWidth, area.Top, legend.PreferredWidth, tabs);
            var y = area.Top + tabs + gap;
            listCard.SetBounds(area.Left, y, area.Width, Math.Max(this.S(120), area.Bottom - y));
            // Units left is a lookup, not a condition: it is the first column to go on a narrow page.
            matrix.ShowColumn("stock", this.Logical(listCard.Width) >= 760);
        }
        else
        {
            legend.Visible = false;
            preview.SetBounds(area.Left, area.Top, area.Width, area.Height);
        }
        // On a short window the footer drops its at-rest line (the language tabs and the storefront line already say
        // where the model stands), so the description, or the versions table, keeps its lines in view.
        var roomFits = this.Logical(preview.Height) >= 460;
        if (roomFits != roomy) { roomy = roomFits; if (shown is not null && IsHandleCreated) BeginInvoke(Evaluate); }
        preview.Refit();
    }
    private bool roomy = true;
    private void ArrangeList()
    {
        var inner = new Rectangle(this.S(2), this.S(4), listCard.Width - this.S(4), Math.Max(0, listCard.Height - this.S(10)));
        matrix.Bounds = empty.Bounds = inner;
    }
    /// <summary>Wide enough to show Vietnamese and English side by side.</summary>
    private bool Twin(int width) => this.Logical(width) - 32 >= 700;
    private void HideTwin()
    {
        foreach (var c in new Control[] { xlName, xName, qName, xlDescription, xDescription, qDescription, xlSeo, xSeo, qSeo }) c.Visible = false;
        if (langTabs.SpreadGap != -1) { langTabs.SpreadGap = -1; langTabs.PerformLayout(); }
    }
    private void SpreadTabs()
    {
        if (langTabs.SpreadGap != 16) { langTabs.SpreadGap = 16; langTabs.PerformLayout(); }
    }
    private static int WrapAt(Label label, int width, int lines) =>
        Math.Min(TextRenderer.MeasureText(label.Text.Length == 0 ? " " : label.Text, label.Font, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height, TextRenderer.MeasureText("Ag", label.Font).Height * lines) + 4;
    private int ArrangePreview(int width)
    {
        if (shown is null) return 0;
        twin = Twin(width);
        if (!Writer) return ArrangeReader(width);
        // Side by side only while the three fields and at least four lines of description fit; else the compact form.
        if (twin && ArrangeWriterTwin(width) is var used and >= 0) return used;
        twin = false;
        HideTwin();
        pContentTitle.Visible = oName.Visible = oDescription.Visible = oSeo.Visible = false;
        var pill = pState.Measure();
        var inner = Math.Max(60, width - this.S(32));
        var oneLine = TextRenderer.MeasureText(pName.Text, pName.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(12) + pill <= inner;
        // The three fields stay in view together: the description takes what is left, the other language's text and
        // the storefront line give way first (the footer still says whether customers see this locale).
        var line = TextRenderer.MeasureText("Ag", eDescription.Font).Height;
        var single = eName.PreferredHeight + this.S(18);
        int Wrap(Label label, int lines) => Math.Min(TextRenderer.MeasureText(label.Text.Length == 0 ? " " : label.Text, label.Font, new Size(inner, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height, TextRenderer.MeasureText("Ag", label.Font).Height * lines) + this.S(4);
        // Wide enough: name and search title share one row, so the description gets their second row.
        var sideBySide = inner >= this.S(500);
        lSeo.Text = sideBySide ? "Tiêu đề tìm kiếm" : "Tiêu đề trên công cụ tìm kiếm";
        int Fixed(bool shop, bool others, bool identity = true)
        {
            var name = oneLine ? Math.Max(this.S(30), Wrap(pName, 1)) + this.S(2) : Wrap(pName, 2) + this.S(2) + this.S(30);
            var head = this.S(10) + name + (identity ? this.S(26) : 0) + (shop && pShop.Text.Length > 0 ? Wrap(pShop, 3) + this.S(10) : 0) + (pConflict.Text.Length > 0 ? pConflict.Measure(inner) + this.S(10) : 0) + this.S(48);
            int Other(Label l, int lines) => others && l.Text.Length > 0 ? Wrap(l, lines) + this.S(8) : this.S(8);
            var singles = sideBySide ? this.S(22) + single + Math.Max(Other(rName, 1), Other(rSeo, 1)) : 2 * this.S(22) + 2 * single + Other(rName, 1) + Other(rSeo, 1);
            return head + singles + this.S(22) + this.S(22) + Other(rDescription, 2) + this.S(8);
        }
        var room = preview.Facts.Height;
        int Fit(bool shop, bool others, bool identity = true) => (room - Fixed(shop, others, identity)) / Math.Max(1, line);
        // What gives way, in order: the code and category line (the catalogue row shows it too), the storefront line (the
        // footer says whether customers see this language), then the other language's text, which is what a
        // translator works from. If even that cannot fit, the two short lines come back first.
        (bool, bool, bool)[] tries = [(true, true, true), (true, true, false), (false, true, false), (true, false, true), (false, false, true), (false, false, false)];
        var (showShop, showOthers, showIdentity) = tries.FirstOrDefault(t => Fit(t.Item1, t.Item2, t.Item3) >= 3, (false, false, false));
        // With every optional line gone and still no room, the description keeps two lines (it scrolls inside) rather
        // than push the search title out of view.
        var lines = Math.Clamp(Fit(showShop, showOthers, showIdentity), showShop || showOthers || showIdentity ? 3 : 2, 14);
        var flow = new SidePanel.Flow(preview, width, 10);
        if (oneLine) flow.Pair(pName, pState, pill, Math.Max(this.S(30), flow.Wrap(pName, 1)), 2);
        else { flow.Put(pName, true, flow.Wrap(pName, 2), 2); flow.Put(pState, true, this.S(26), 4, pill); }
        flow.Put(pIdentity, showIdentity && pIdentity.Text.Length > 0, this.S(22), 4);
        flow.Put(pShop, showShop && pShop.Text.Length > 0, flow.Wrap(pShop, 3), 10);
        flow.Put(pConflict, pConflict.Text.Length > 0, pConflict.Measure(flow.Width), 10);
        flow.Put(langTabs, true, this.S(36), 12, Math.Min(flow.Width, langTabs.PreferredWidth));
        var counter = this.S(84);
        void Field(Label label, Label count, Control frame, int height, Label other, int otherLines)
        {
            var show = showOthers && other.Text.Length > 0;
            if (Writer) flow.Pair(label, count, counter, this.S(20), 2); else flow.Put(label, true, this.S(20), 2);
            flow.Put(frame, true, height, show ? 2 : 8);
            flow.Put(other, show, flow.Wrap(other, otherLines), 8);
        }
        if (sideBySide)
        {
            var gap = this.S(16);
            var column = (flow.Width - gap) / 2;
            var top = flow.Y;
            int Column(int x, Label label, Label count, Control frame, Label other)
            {
                label.Visible = count.Visible = frame.Visible = true;
                label.SetBounds(x, top, Math.Max(this.S(40), column - counter - this.S(8)), this.S(20));
                count.SetBounds(x + column - counter, top, counter, this.S(20));
                frame.SetBounds(x, top + this.S(22), column, single);
                var y = top + this.S(22) + single;
                var show = showOthers && other.Text.Length > 0;
                other.Visible = show;
                if (!show) return y + this.S(8);
                var height = Math.Min(TextRenderer.MeasureText(other.Text, other.Font, new Size(column, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height, TextRenderer.MeasureText("Ag", other.Font).Height) + this.S(4);
                other.SetBounds(x, y + this.S(2), column, height);
                return y + this.S(2) + height + this.S(8);
            }
            var bottom = Math.Max(Column(flow.Pad, lName, cName, fName, rName), Column(flow.Pad + column + gap, lSeo, cSeo, fSeo, rSeo));
            flow.Skip(bottom - top);
            Field(lDescription, cDescription, fDescription, lines * line + this.S(22), rDescription, 2);
        }
        else
        {
            Field(lName, cName, fName, single, rName, 1);
            Field(lDescription, cDescription, fDescription, lines * line + this.S(22), rDescription, 2);
            Field(lSeo, cSeo, fSeo, single, rSeo, 1);
        }
        flow.Gap(8);
        flow.Put(pVersionsTitle, true, this.S(24), 4);
        var rows = Math.Max(1, Math.Min(4, pVersions.Rows.Count));
        flow.Put(pVersions, pVersions.Rows.Count > 0, this.S(38) + rows * this.S(48) + 2, 10);
        return flow.Y;
    }
    /// <summary>
    /// Content staff on a wide page: the two languages as two columns, Vietnamese on the left. The language being edited
    /// has the fields; the other shows its text in grey, and a click on it moves the editor there. The language tabs head
    /// the columns. The description takes the height left, so the three fields stay in view together.
    /// </summary>
    private int ArrangeWriterTwin(int width)
    {
        pContentTitle.Visible = oName.Visible = oDescription.Visible = oSeo.Visible = false;
        foreach (var c in new Control[] { rName, rDescription, rSeo, qName, qDescription, qSeo }) c.Visible = false;
        SpreadTabs();
        var flow = new SidePanel.Flow(preview, width, 10);
        var pill = pState.Measure();
        var oneLine = TextRenderer.MeasureText(pName.Text, pName.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(12) + pill <= flow.Width;
        var line = TextRenderer.MeasureText("Ag", eDescription.Font).Height;
        var single = eName.PreferredHeight + this.S(18);
        var gap = this.S(16);
        var column = (flow.Width - gap) / 2;
        var caption = this.S(22);
        int Head(bool shop, bool identity) => this.S(10) + (oneLine ? Math.Max(this.S(30), flow.Wrap(pName, 1)) + this.S(2) : flow.Wrap(pName, 2) + this.S(32))
            + (identity && pIdentity.Text.Length > 0 ? this.S(26) : 0) + (shop && pShop.Text.Length > 0 ? flow.Wrap(pShop, 2) + this.S(10) : 0)
            + (pConflict.Text.Length > 0 ? pConflict.Measure(flow.Width) + this.S(10) : 0) + this.S(36) + this.S(10);
        var fields = caption + single + this.S(10) + caption + this.S(22) + this.S(10) + caption + single + this.S(8);
        var room = preview.Facts.Height;
        // The code line goes first, then the storefront line (the footer says whether customers see this language).
        (bool Shop, bool Identity)[] tries = [(true, true), (true, false), (false, false)];
        var (showShop, showIdentity) = tries.FirstOrDefault(t => (room - Head(t.Shop, t.Identity) - fields) / Math.Max(1, line) >= 4, (Shop: false, Identity: false));
        var lines = Math.Clamp((room - Head(showShop, showIdentity) - fields) / Math.Max(1, line), 3, 18);
        if ((room - Head(false, false) - fields) / Math.Max(1, line) < 4) return -1;

        if (oneLine) flow.Pair(pName, pState, pill, Math.Max(this.S(30), flow.Wrap(pName, 1)), 2);
        else { flow.Put(pName, true, flow.Wrap(pName, 2), 2); flow.Put(pState, true, this.S(26), 4, pill); }
        flow.Put(pIdentity, showIdentity && pIdentity.Text.Length > 0, this.S(22), 4);
        flow.Put(pShop, showShop && pShop.Text.Length > 0, flow.Wrap(pShop, 2), 10);
        flow.Put(pConflict, pConflict.Text.Length > 0, pConflict.Measure(flow.Width), 10);
        flow.Put(langTabs, true, this.S(36), 10);

        var editX = locale == "vi" ? flow.Pad : flow.Pad + column + gap;
        var otherX = locale == "vi" ? flow.Pad + column + gap : flow.Pad;
        var counter = this.S(84);
        var long_ = column >= this.S(420);
        lSeo.Text = xlSeo.Text = long_ ? "Tiêu đề trên công cụ tìm kiếm" : "Tiêu đề tìm kiếm";
        var describe = lines * line + this.S(22);
        var y = flow.Y;
        void Pair(Label label, Label count, Control frame, Label otherLabel, Control other, int height)
        {
            label.Visible = count.Visible = frame.Visible = otherLabel.Visible = other.Visible = true;
            label.SetBounds(editX, y, Math.Max(this.S(40), column - counter - this.S(8)), this.S(20));
            count.SetBounds(editX + column - counter, y, counter, this.S(20));
            frame.SetBounds(editX, y + caption, column, height);
            otherLabel.SetBounds(otherX, y, column, this.S(20));
            other.SetBounds(otherX, y + caption, column, height);
            y += caption + height + this.S(10);
        }
        Pair(lName, cName, fName, xlName, xName, single);
        Pair(lDescription, cDescription, fDescription, xlDescription, xDescription, describe);
        Pair(lSeo, cSeo, fSeo, xlSeo, xSeo, single);
        flow.Skip(y - flow.Y);
        flow.Gap(6);
        flow.Put(pVersionsTitle, true, this.S(24), 4);
        var rows = Math.Max(1, Math.Min(4, pVersions.Rows.Count));
        flow.Put(pVersions, pVersions.Rows.Count > 0, this.S(38) + rows * this.S(48) + 2, 10);
        return flow.Y;
    }

    /// <summary>Owner, order and warehouse staff: the versions they act on first, then the content as customers read it.</summary>
    private int ArrangeReader(int width)
    {
        var flow = new SidePanel.Flow(preview, width, 10);
        var pill = pState.Measure();
        var oneLine = TextRenderer.MeasureText(pName.Text, pName.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(12) + pill <= flow.Width;
        if (oneLine) flow.Pair(pName, pState, pill, Math.Max(this.S(30), flow.Wrap(pName, 1)), 2);
        else { flow.Put(pName, true, flow.Wrap(pName, 2), 2); flow.Put(pState, true, this.S(26), 4, pill); }
        flow.Put(pIdentity, pIdentity.Text.Length > 0, this.S(22), 4);
        flow.Put(pShop, pShop.Text.Length > 0, flow.Wrap(pShop, 3), 12);
        pConflict.Visible = false;
        foreach (var c in new Control[] { cName, cDescription, cSeo, fName, fDescription, fSeo, rName, rDescription, rSeo, xName, xDescription, xSeo }) c.Visible = false;
        // The buttons for the selected version sit on the table's title line, right-aligned.
        var beside = new[] { price, inventory }.Where(b => b.Visible).ToList();
        var x = flow.Pad + flow.Width;
        foreach (var button in beside.AsEnumerable().Reverse()) { var size = Kit.Fit(button); x -= size.Width; button.SetBounds(x, flow.Y, size.Width, size.Height); x -= this.S(8); }
        var titleHeight = beside.Count > 0 ? Kit.Fit(beside[0]).Height : this.S(24);
        flow.Put(pVersionsTitle, true, titleHeight, 6, Math.Max(this.S(120), x - flow.Pad));
        var rows = Math.Max(1, Math.Min(6, pVersions.Rows.Count));
        flow.Put(pVersions, pVersions.Rows.Count > 0, this.S(38) + rows * this.S(48) + 2, 14);
        flow.Put(pContentTitle, true, this.S(24), 6);
        lSeo.Text = xlSeo.Text = "Tiêu đề trên công cụ tìm kiếm";
        if (!twin)
        {
            HideTwin();
            flow.Put(langTabs, true, this.S(36), 10, Math.Min(flow.Width, langTabs.PreferredWidth));
            void Text(Label caption, Label value, int lines) { flow.Put(caption, true, this.S(20), 2); flow.Put(value, true, flow.Wrap(value, lines), 8); }
            Text(lName, oName, 2);
            Text(lDescription, oDescription, 10);
            Text(lSeo, oSeo, 2);
            return flow.Y;
        }
        // Wide: Vietnamese and English side by side, each under its tab, as customers read them.
        SpreadTabs();
        flow.Put(langTabs, true, this.S(36), 10);
        var gap = this.S(16);
        var column = (flow.Width - gap) / 2;
        var mineX = locale == "vi" ? flow.Pad : flow.Pad + column + gap;
        var otherX = locale == "vi" ? flow.Pad + column + gap : flow.Pad;
        var y = flow.Y;
        void Both(Label caption, Label value, Label otherCaption, Label other, int lines)
        {
            caption.Visible = value.Visible = otherCaption.Visible = other.Visible = true;
            var height = Math.Max(WrapAt(value, column, lines), WrapAt(other, column, lines));
            caption.SetBounds(mineX, y, column, this.S(20)); otherCaption.SetBounds(otherX, y, column, this.S(20));
            value.SetBounds(mineX, y + this.S(22), column, height); other.SetBounds(otherX, y + this.S(22), column, height);
            y += this.S(22) + height + this.S(8);
        }
        Both(lName, oName, xlName, qName, 2);
        Both(lDescription, oDescription, xlDescription, qDescription, 14);
        Both(lSeo, oSeo, xlSeo, qSeo, 2);
        flow.Skip(y - flow.Y);
        return flow.Y;
    }

    // ------------------------------------------------------------------ data
    public override async Task RefreshAsync()
    {
        var first = state.Length == 0;
        await LoadLatestAsync(async token =>
        {
            var cut = false;
            try { var rows = await Kit.AllRows(Api, "products", "", 10, token, x => cut = x); return (rows: (List<JsonElement>?)rows, cut); }
            // An API from before D17 has no products read: say so rather than open an empty editor.
            catch (ApiException ex) when (ex.Status == 404) { return (rows: (List<JsonElement>?)null, cut); }
        }, data =>
        {
            truncated = data.cut;
            outdated = data.rows is null || data.rows.Any(x => x.ValueKind == JsonValueKind.Object && !ProductModel.Current(x));
            all = outdated ? [] : data.rows!.Select(x => new ProductModel(x)).Where(x => x.Id.Length > 0).DistinctBy(x => x.Id).ToList();
            Reconcile();
            // D31: the whole catalogue opens, grouped, on the first model that is this role's work.
            string? open = null;
            if (state.Length == 0)
            {
                state = All;
                groupTabs.Select(All, false);
                open = Sorted(all).FirstOrDefault(Mine)?.Id;
            }
            Summarise();
            Bind(open);
        });
        if (outdated && !HasLoadError && !IsDisposed)
        {
            ShowEmpty("Cần cập nhật API cho trang Sản phẩm", "API đang chạy bản cũ nên chưa trả nội dung tiếng Việt, tiếng Anh và trạng thái xuất bản của từng mẫu. Trang không mở trình sửa để không lưu đè nội dung đang có. Chạy lại API từ mã nguồn hiện tại rồi bấm Thử lại.", "Thử lại", async () => await RefreshAsync());
            Status.ForeColor = Ui.Warning;
            Status.Text = "API bản cũ: chưa có đường đọc nội dung sản phẩm (D17).";
            foreach (var (key, _, _) in Queues.Prepend((All, "", ""))) groupTabs.SetCount(key, null);
            detailOpen = false; Rearrange();
            preview.ShowEmpty("Chưa đọc được nội dung", "Cần API từ mã nguồn hiện tại.");
            return;
        }
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được sản phẩm", Status.Text, "Thử lại", async () => await RefreshAsync());
        if (first && !IsDisposed && HasLoaded && matrix.CanFocus && !search.Box.ContainsFocus) matrix.Focus();
    }
    /// <summary>
    /// After a read: an edit the server now holds is done. If the locale was saved elsewhere since editing began, a
    /// field not touched here takes the new text; only a field changed on both sides, to different text, is a conflict.
    /// </summary>
    private void Reconcile()
    {
        foreach (var (key, draft) in edits.ToList())
        {
            var parts = key.Split('|');
            if (all.FirstOrDefault(x => x.Id == parts[0]) is not { } p) continue;
            var saved = p.Text(parts[1]);
            if (saved.SameText(draft.Name, draft.Description, draft.Seo)) { edits.Remove(key); stale.Remove(key); continue; }
            if (saved == draft.Base) { stale.Remove(key); continue; }
            var taken = new List<string>();
            var clash = false;
            string Merge(string mine, string was, string now, string what, bool text)
            {
                bool Same(string a, string b) => text ? Wire(a) == Wire(b) : a == b;
                if (Same(now, was) || Same(mine, now)) return mine;
                if (Same(mine, was)) { taken.Add(what); return now; }
                clash = true;
                return mine;
            }
            var name = Merge(draft.Name, draft.Base.Name, saved.Name, $"tên mới «{saved.Name}»", false);
            var description = Merge(draft.Description, draft.Base.Description, Wire(saved.Description), "mô tả mới", true);
            var seo = Merge(draft.Seo, draft.Base.SeoTitle, saved.SeoTitle, $"tiêu đề tìm kiếm mới «{saved.SeoTitle}»", false);
            if (saved.Status != draft.Base.Status) taken.Add(saved.Published ? "bản này vừa được xuất bản" : "bản này vừa chuyển về nháp");
            if (taken.Count > 0) merged[key] = string.Join(", ", taken);
            if (saved.SameText(name, description, seo)) { edits.Remove(key); stale.Remove(key); continue; }
            if (clash) { edits[key] = draft with { Name = name, Description = description, Seo = seo }; stale.Add(key); }
            else { edits[key] = new Draft(saved, name, description, seo); stale.Remove(key); }
        }
        stale.RemoveWhere(k => !edits.ContainsKey(k));
        foreach (var key in merged.Keys.Where(k => !edits.ContainsKey(k)).ToList()) merged.Remove(key);
    }
    /// <summary>What a save from another session brought into the edit in progress, per locale key.</summary>
    private readonly Dictionary<string, string> merged = [];
    /// <summary>The catalogue order: by group in the order of the work (content, opening, on sale, stopped), then by name.</summary>
    private static IEnumerable<ProductModel> Sorted(IEnumerable<ProductModel> models) =>
        models.OrderBy(x => Order(x.Queue)).ThenBy(x => x.Name, StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), true));
    private void Summarise()
    {
        groupTabs.SetCount(All, all.Count, truncated);
        foreach (var (key, _, _) in Queues) groupTabs.SetCount(key, all.Count(x => x.Queue == key), truncated);
        // A search looks through every group, so no group reads as chosen meanwhile.
        if (search.Box.Text.Trim().Length > 0) groupTabs.Clear();
        else groupTabs.Select(state, false);
    }
    private void Select(string key)
    {
        if (saving || state.Length == 0) return;
        sent = "";
        state = key;
        detailOpen = false;
        if (search.Box.TextLength > 0) search.Box.Clear(); else Bind();
        Rearrange();
        if (!IsDisposed && matrix.Rows.Count > 0 && !groupTabs.ContainsFocus) matrix.Focus();
    }
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
    }
    private void Bind(string? select = null)
    {
        if (disposing || state.Length == 0 || outdated) return;
        var q = search.Box.Text.Trim();
        // A search looks through every model, whatever group is open.
        var models = Sorted(all.Where(x => q.Length > 0 ? new[] { x.Vi.Name, x.En.Name, x.ModelCode, x.Slug, x.Category }.Concat(x.Versions.Select(v => v.Sku)).Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase)) : state == All || x.Queue == state)).ToList();
        empty.Visible = false;
        var groups = Queues.Select(g => (g, rows: models.Where(x => x.Queue == g.Key).ToList())).Where(x => x.rows.Count > 0)
            .Select(x => new ReadyGroup(x.g.Key, x.g.Title, GroupNote(x.g.Key, x.rows), x.rows.Any(Mine), x.rows.Count)).ToList();
        matrix.Fill(groups, models.Select(Row).ToList(), select ?? shown?.Id);
        // How many shown models are short of each condition, beside its header; models no longer sold do not count.
        var live = models.Where(x => !x.Stopped).ToList();
        void Badge(string key, Func<ProductModel, ReadyCell> cell, string word)
        {
            var marks = live.Select(cell).Select(c => c.Mark).ToList();
            var missing = marks.Count(m => m == Readiness.Missing); var draft = marks.Count(m => m is Readiness.Draft or Readiness.Low);
            matrix.SetBadge(key, missing + draft > 0 ? $"{Kit.N(missing + draft)} {word}" : "", missing > 0 ? Tone.Bad : Tone.Warn);
        }
        Badge("vi", x => LocaleCell(x, "vi"), "chưa xong");
        Badge("en", x => LocaleCell(x, "en"), "chưa xong");
        Badge("versions", VersionsCell, "thiếu");
        Badge("stock", StockCell, "hết hàng");
        Summarise();
        if (models.Count == 0)
        {
            if (q.Length > 0) ShowEmpty("Không có mẫu phù hợp", "Tìm theo tên tiếng Việt hoặc tiếng Anh, mã mẫu, đường dẫn hoặc SKU.", "Xóa từ khóa", () => search.Box.Clear());
            else
            {
                var next = Queues.Select(x => x.Key).FirstOrDefault(k => k != state && all.Any(x => x.Queue == k && Mine(x)));
                ShowEmpty(state == All ? "Chưa có mẫu sản phẩm" : "Không có mẫu " + Queues.First(x => x.Key == state).Title.ToLowerInvariant(), state switch
                {
                    "content" => "Mẫu còn bản nháp hoặc thiếu mô tả ở tiếng Việt hay tiếng Anh sẽ nằm tại đây.",
                    "launch" => "Mẫu đã xuất bản đủ hai ngôn ngữ nhưng chưa mở bán sẽ chờ chủ cửa hàng tại đây.",
                    "selling" => "Mẫu đang kinh doanh, có phiên bản mở bán và nội dung đã xuất bản nằm tại đây.",
                    "stopped" => "Mẫu ngừng kinh doanh hoặc đã lưu trữ nằm tại đây.",
                    _ => role == "owner" ? "Thêm mẫu sản phẩm để bắt đầu." : "Chủ cửa hàng thêm mẫu sản phẩm trước."
                }, next is null ? "" : "Xem " + Queues.First(x => x.Key == next).Title.ToLowerInvariant(), next is null ? null : () => Select(next));
            }
        }
        // The open model follows the read; one that is gone closes its page.
        if (shown is { } open)
        {
            if (all.FirstOrDefault(x => x.Id == open.Id) is { } now) ShowRecord(now);
            else { ShowRecord(null); if (detailOpen) { detailOpen = false; Rearrange(); } }
        }
        ArrangeList();
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; return; }
        Status.ForeColor = Ui.Muted;
        var keys = detailOpen ? " · Esc về danh mục" : " · ↑↓ chọn · Enter mở";
        Status.Text = $"{Kit.N(models.Count)} mẫu" + (edits.Count > 0 ? $" · {Kit.N(edits.Count)} bản đang sửa chưa lưu" : "") + $" · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn mẫu chưa tải" : "") + keys + " · Ctrl+F tìm" + (Writer ? " · Ctrl+S lưu" : "") + " · F5 làm mới";
    }

    // ------------------------------------------------------------------ detail
    private void ShowRecord(ProductModel? p)
    {
        if (disposing) return;
        if (p is null) { shown = null; mode = ""; preview.ShowEmpty("Chưa chọn mẫu", "Chọn một mẫu sản phẩm để xem nội dung tiếng Việt, tiếng Anh và các phiên bản bán."); return; }
        var changed = shown?.Id != p.Id;
        shown = p;
        if (changed)
        {
            mode = "";
            // Open where the work is: the first locale with something left to do, or the one being edited.
            locale = Locales.Select(x => x.Key).FirstOrDefault(k => edits.ContainsKey(Key(p, k))) ?? (Writer ? Locales.Select(x => x.Key).FirstOrDefault(k => !p.Text(k).Published || !p.Text(k).Complete) : null) ?? "vi";
            failedKey = "";
            preview.Facts.ToTop();
        }
        SyncMode();
        pName.Text = p.Name;
        pState.Set(StatusLabel(p.Status), StatusTone(p.Status));
        pIdentity.Text = string.Join(" · ", new[] { p.ModelCode, p.Category, p.Versions.Count == 0 ? "chưa có phiên bản" : $"{Kit.N(p.Versions.Count)} phiên bản" }.Where(x => x.Length > 0));
        FillVersions(p, changed);
        langTabs.Select(locale, false);
        LoadEditor();
        preview.ShowRecord(true);
        Evaluate();
    }
    private void FillVersions(ProductModel p, bool changed)
    {
        var versions = p.Versions;
        pVersionsTitle.Text = versions.Count == 0 ? "Chưa có phiên bản bán" : $"Phiên bản bán · {Kit.N(versions.Count)}";
        pVersions.Fill(versions.Select(v => new KitRow(v.Id, v,
            new KitCell(v.Sku, v.Options, Mono: false, Bold: true),
            new KitCell(Kit.N(v.Price) + " ₫", v.CareFee.Length > 0 && v.CareFee != "0" ? "Care " + Ui.Money(v.CareFee) : "", Order: v.Price),
            new KitCell(Kit.N(v.Available), "", Color: v.Available == 0 ? Ui.Muted : Ui.Ink, Order: v.Available),
            new KitCell(v.Active ? "Mở bán" : "Tạm ngừng", "", v.Active ? Tone.Good : Tone.Neutral))).ToList(), changed ? versions.FirstOrDefault()?.Id : null);
    }
    /// <summary>A locale saved elsewhere since editing began opens on the comparison; otherwise no comparison is shown.</summary>
    private void SyncMode()
    {
        if (shown is not { } p) return;
        var key = Key(p, locale);
        mode = stale.Contains(key) && edits.ContainsKey(key) ? "conflict" : mode == "conflict" ? "" : mode;
    }
    /// <summary>Puts the text of the current locale in the editor: the edit in progress, or what is saved.</summary>
    private void LoadEditor()
    {
        if (shown is not { } p) return;
        loading = true;
        try
        {
            var saved = p.Text(locale);
            var draft = edits.GetValueOrDefault(Key(p, locale));
            eName.Text = draft?.Name ?? saved.Name;
            eDescription.Text = Display(draft?.Description ?? saved.Description);
            eSeo.Text = draft?.Seo ?? saved.SeoTitle;
            eDescription.SelectionStart = 0;
            eDescription.ScrollToCaret();
            var other = p.Text(Other(locale));
            var otherName = LocaleName(Other(locale));
            rName.Text = other.Name.Length > 0 ? $"{otherName}: {other.Name}" : "";
            var description = Wire(other.Description).Replace("\n", " ");
            rDescription.Text = description.Length > 0 ? $"{otherName}: {(description.Length > 260 ? description[..260].TrimEnd() + "…" : description)}" : "";
            rSeo.Text = other.SeoTitle.Length > 0 ? $"{otherName}: {other.SeoTitle}" : "";
            // The other column on a wide page: what that language holds now, the edit in progress if there is one.
            var otherDraft = edits.GetValueOrDefault(Key(p, Other(locale)));
            xName.Box.Text = otherDraft?.Name ?? other.Name;
            xDescription.Box.Text = Display(otherDraft?.Description ?? other.Description);
            xSeo.Box.Text = otherDraft?.Seo ?? other.SeoTitle;
            oName.Text = saved.Name.Length > 0 ? saved.Name : "Chưa có";
            oDescription.Text = saved.Description.Trim().Length > 0 ? Display(saved.Description) : "Chưa có mô tả";
            oSeo.Text = saved.SeoTitle.Length > 0 ? saved.SeoTitle : "Chưa có";
            qName.Text = other.Name.Length > 0 ? other.Name : "Chưa có";
            qDescription.Text = other.Description.Trim().Length > 0 ? Display(other.Description) : "Chưa có mô tả";
            qSeo.Text = other.SeoTitle.Length > 0 ? other.SeoTitle : "Chưa có";
            foreach (var (label, empty) in new[] { (oName, saved.Name.Length == 0), (oDescription, saved.Description.Trim().Length == 0), (oSeo, saved.SeoTitle.Length == 0), (qName, other.Name.Length == 0), (qDescription, other.Description.Trim().Length == 0), (qSeo, other.SeoTitle.Length == 0) }) label.ForeColor = empty ? Ui.Muted : Ui.Ink;
            Counters();
        }
        finally { loading = false; }
    }
    /// <summary>A click on the other language's text: edit that language, on the field that was clicked.</summary>
    private void Switch(TextBox target)
    {
        if (shown is null || saving || mode == "unpublish" || !Writer) return;
        langTabs.Select(Other(locale));
        BeginInvoke(() => { if (!IsDisposed && target.CanFocus) { target.Focus(); target.Select(target.TextLength, 0); } });
    }
    private void Counters()
    {
        void Set(Label label, TextBox box, int limit) { var n = box.TextLength; label.Text = $"{Kit.N(n)}/{Kit.N(limit)}"; label.ForeColor = n == 0 ? Ui.Danger : n > limit * 9 / 10 ? Ui.Warning : Ui.Muted; }
        Set(cName, eName, NameLimit);
        Set(cDescription, eDescription, DescriptionLimit);
        Set(cSeo, eSeo, SeoLimit);
    }
    private void Edited()
    {
        if (loading || shown is not { } p || !Writer) return;
        var key = Key(p, locale);
        var before = edits.ContainsKey(key);
        var origin = edits.GetValueOrDefault(key)?.Base ?? p.Text(locale);
        if (origin.SameText(eName.Text, eDescription.Text, eSeo.Text)) { edits.Remove(key); stale.Remove(key); merged.Remove(key); }
        else edits[key] = new Draft(origin, eName.Text, Wire(eDescription.Text), eSeo.Text);
        if (failedKey == key) failedKey = "";
        if (sentKey == key) sentKey = "";
        Counters();
        Evaluate();
        // The catalogue marks a model being edited; refill it only when that changes.
        if (before != edits.ContainsKey(key)) Bind();
    }
    private string ChangedFields(ProductModel p)
    {
        if (edits.GetValueOrDefault(Key(p, locale)) is not { } d) return "";
        var saved = d.Base;
        var parts = new List<string>();
        if (d.Name != saved.Name) parts.Add("tên");
        if (Wire(d.Description) != Wire(saved.Description)) parts.Add("mô tả");
        if (d.Seo != saved.SeoTitle) parts.Add("tiêu đề tìm kiếm");
        return parts.Count == 0 ? "" : string.Join(", ", parts);
    }
    /// <summary>The status a plain save keeps: a published locale stays on the storefront, any other stays a draft.</summary>
    private string PrimaryStatus => shown is { } p && p.Text(locale).Published ? "published" : "draft";
    private string Shop(ProductModel p)
    {
        var path = p.Slug.Length > 0 ? $" Đường dẫn /{locale}/products/{p.Slug}." : "";
        if (p.Stopped) return $"Khách không thấy mẫu này: {StatusLabel(p.Status).ToLowerInvariant()}.";
        if (p.Status != "active") return "Khách chưa thấy: mẫu chưa mở bán." + (p.Ready ? " Nội dung đã xuất bản đủ hai ngôn ngữ." : "");
        if (!p.CategoryActive) return "Khách chưa thấy: nhóm sản phẩm đang tắt.";
        var shownIn = Locales.Where(l => p.Visible(l.Key)).Select(l => "trang " + Lower(l.Key)).ToList();
        var hidden = Locales.Where(l => !p.Visible(l.Key)).Select(l => $"bản {Lower(l.Key)} {(p.Text(l.Key).Exists ? "đang nháp" : "chưa có")}").ToList();
        if (shownIn.Count == 0) return "Khách chưa thấy: " + string.Join(", ", hidden) + ".";
        return "Khách thấy ở " + string.Join(" và ", shownIn) + "." + (hidden.Count > 0 ? " Chưa hiện: " + string.Join(", ", hidden) + "." : path);
    }
    private void Evaluate()
    {
        if (shown is not { } p || save is null) return;
        var key = Key(p, locale);
        var saved = p.Text(locale);
        var draft = edits.GetValueOrDefault(key);
        var edited = draft is not null;
        var lower = Lower(locale);
        foreach (var (k, name) in Locales)
        {
            var content = p.Text(k);
            var segment = langSegments[k];
            var label = $"{name} · {(edits.ContainsKey(Key(p, k)) ? "đang sửa" : content.Published ? "đã xuất bản" : content.Exists ? "nháp" : "chưa có")}";
            if (segment.Text != label) { segment.Text = label; segment.AccessibleName = label; langTabs.PerformLayout(); }
        }
        pShop.Text = Shop(p);
        pShop.ForeColor = p.Visible(locale) ? Ui.Success : Ui.Ink;
        // What the other session saved, beside what is typed here.
        if (mode == "conflict" && draft is not null)
        {
            // Only the fields changed on both sides; what was taken from the other save is already in the boxes.
            var parts = new List<string>();
            if (saved.Name != draft.Base.Name && saved.Name != draft.Name) parts.Add($"Tên mới: «{saved.Name}»");
            if (Wire(saved.Description) != Wire(draft.Base.Description) && Wire(saved.Description) != Wire(draft.Description)) { var d = Wire(saved.Description).Replace("\n", " "); parts.Add($"Mô tả mới: «{(d.Length > 180 ? d[..180].TrimEnd() + "…" : d)}»"); }
            if (saved.SeoTitle != draft.Base.SeoTitle && saved.SeoTitle != draft.Seo) parts.Add($"Tiêu đề tìm kiếm mới: «{saved.SeoTitle}»");
            if (merged.TryGetValue(key, out var took)) parts.Add($"Đã lấy theo bản mới: {took}.");
            pConflict.Show($"Bản {lower} vừa được lưu ở phiên khác, cùng chỗ bạn đang sửa.\n" + string.Join("\n", parts), Tone.Warn);
        }
        else pConflict.Show("", Tone.Neutral);

        string text; Tone tone;
        var atRest = false;
        if (!Writer) (text, tone, atRest) = (Settled(p).Item1, Settled(p).Item2, true);
        else if (failedKey == key && failure.Length > 0) (text, tone) = (failure, failureTone);
        else if (mode == "conflict" && draft is not null)
        {
            var keep = KeepStatus(draft, saved);
            var effect = keep == "published" && saved.Published ? " và hiện ngay trên trang bán" : keep == "published" ? " và xuất bản" : saved.Published ? " và gỡ bản này xuống thành nháp" : "";
            (text, tone) = ($"Chưa ghi gì. Chữ bạn đang nhập vẫn giữ. Lưu bản của tôi thì thay bản mới ở trên{effect}; Dùng bản mới thì bỏ phần bạn đang sửa.", Tone.Warn);
        }
        else if (mode == "unpublish") (text, tone) = ($"Gỡ bản {lower} xuống thành nháp? Khách sẽ không thấy {p.Name} ở trang {lower} cho tới khi xuất bản lại; banner trang chủ có sản phẩm này cũng không xuất bản lại được." + (edited ? " Phần đang sửa được lưu vào bản nháp." : ""), Tone.Warn);
        else if (sentKey == key && sent.Length > 0) (text, tone) = (sent, sentWarning ? Tone.Warn : Tone.Good);
        else if (edited && merged.TryGetValue(key, out var brought)) (text, tone) = ($"Phiên khác vừa lưu bản {lower}: {brought}. Đã lấy phần đó vào đây, phần bạn sửa vẫn giữ. Chưa ghi gì; xem lại rồi bấm {(saved.Published ? "Cập nhật trang bán" : "Lưu nháp")}.", Tone.Info);
        else if (edited) (text, tone) = ($"Đã sửa {ChangedFields(p)}. " + (saved.Published ? "Bấm Cập nhật trang bán để khách thấy nội dung mới." : "Lưu nháp để giữ lại, hoặc Xuất bản."), Tone.Info);
        else if (saved.Published) (text, tone, atRest) = (p.Visible(locale) ? $"Đang hiện ở trang {lower}. Sửa ở trên rồi bấm Cập nhật trang bán." : $"Đã xuất bản. Khách thấy ở trang {lower} khi mẫu được mở bán.", Tone.Neutral, true);
        else if (saved.Exists) (text, tone, atRest) = ($"Bản nháp, khách chưa thấy. Xuất bản để hiện ở trang {lower}" + (p.Status == "active" ? "." : " khi chủ cửa hàng mở bán mẫu này."), Tone.Neutral, true);
        else (text, tone, atRest) = ($"Chưa có bản {lower}. Soạn rồi Lưu nháp hoặc Xuất bản.", Tone.Neutral, true);
        preview.Footer.Notice.Show(atRest && !roomy ? "" : text, tone);

        var normal = Writer && mode == "";
        save.Text = save.AccessibleName = saved.Published ? "Cập nhật trang bán" : "Lưu nháp";
        preview.Footer.Show(save, normal);
        save.Enabled = edited && !saving;
        preview.Footer.Show(publish, normal && !saved.Published);
        publish.Enabled = !saving;
        preview.Footer.Show(unpublish, normal && saved.Published);
        unpublish.Enabled = !saving;
        preview.Footer.Show(revert, normal && edited);
        revert.Enabled = !saving;
        preview.Footer.Show(confirm, Writer && mode == "unpublish");
        preview.Footer.Show(cancel, Writer && mode == "unpublish");
        confirm.Enabled = cancel.Enabled = !saving;
        preview.Footer.Show(keepMine, Writer && mode == "conflict");
        preview.Footer.Show(takeTheirs, Writer && mode == "conflict");
        keepMine.Enabled = takeTheirs.Enabled = !saving;

        var owner = role == "owner";
        var version = pVersions.SelectedSource as ProductVersion;
        var canLaunch = owner && p.Status == "draft" && p.Ready && p.Versions.Any(v => v.Active);
        preview.Footer.Show(launch, canLaunch);
        preview.Footer.Show(addVersion, owner && !p.Stopped);
        if (addVersion is BzButton first) first.Primary = owner && p.Versions.Count == 0 && !p.Stopped;
        price.Visible = owner && version is not null;
        price.Text = price.AccessibleName = version is null ? "Sửa giá / mở bán" : $"Sửa giá {version.Sku}";
        preview.Footer.Show(changeStatus, owner);
        // Only an accessory is matched to the models it fits.
        preview.Footer.Show(compat, owner && (p.Compatible.Count > 0 || p.Versions.Count > 0 && p.Versions.All(v => !v.Serialized)));
        inventory.Visible = role is "owner" or "warehouse_staff" && version is not null;
        foreach (var button in new[] { launch, price, addVersion, changeStatus, compat, inventory }) button.Enabled = !opening;
        foreach (var box in new[] { eName, eDescription, eSeo }) box.ReadOnly = !Writer || saving || mode == "unpublish";
        preview.Refit();
    }
    /// <summary>What a reader is told about the model: where it stands and who acts next.</summary>
    private (string, Tone) Settled(ProductModel p) => p.Queue switch
    {
        "content" => ($"Chờ nhân viên nội dung: {string.Join(", ", Locales.Where(l => Lack(p.Text(l.Key)).Length > 0).Select(l => $"bản {Lower(l.Key)} {Lack(p.Text(l.Key))}"))}.", Tone.Neutral),
        "launch" when role == "owner" => p.Versions.Any(v => v.Active) ? ("Nội dung đã xuất bản đủ hai ngôn ngữ. Mở bán mẫu này để khách thấy trên trang bán.", Tone.Info) : ("Nội dung đã đủ. Thêm hoặc mở bán một phiên bản trước khi mở bán mẫu.", Tone.Info),
        "launch" => ("Nội dung đã đủ, chờ chủ cửa hàng mở bán.", Tone.Neutral),
        "selling" => ("Đang bán ở trang tiếng Việt và tiếng Anh.", Tone.Good),
        _ => ($"{StatusLabel(p.Status)}: không hiện trên trang bán.", Tone.Neutral)
    };
    /// <summary>Opens a model's own page from the catalogue (a click or Enter on its row).</summary>
    private void Open(ProductModel p)
    {
        if (saving) return;
        ShowRecord(p);
        preview.Facts.ToTop();
        OpenDetail();
    }
    private void OpenDetail()
    {
        if (!detailOpen) { detailOpen = true; Rearrange(); Bind(); }
        if (Writer && eName.CanFocus) { eName.Focus(); eName.Select(eName.TextLength, 0); }
        else if (pVersions.Visible && pVersions.CanFocus) pVersions.Focus();
    }
    /// <summary>Back to the catalogue, on the model that was open. Edits in progress stay, as they do between pages.</summary>
    private void Back()
    {
        if (!detailOpen || saving) return;
        detailOpen = false;
        if (mode == "unpublish") mode = "";
        Rearrange();
        Bind(shown?.Id);
        if (matrix.CanFocus) matrix.Focus();
    }
    /// <summary>The version picked in the open model's table; the price and inventory buttons act on it.</summary>
    internal string? SelectedVersionId => (pVersions.SelectedSource as ProductVersion)?.Id;
    /// <summary>Opens one model's page wherever it is, e.g. after the owner creates it.</summary>
    internal async Task FocusAsync(string id)
    {
        if (all.All(x => x.Id != id)) await RefreshAsync();
        if (IsDisposed || all.FirstOrDefault(x => x.Id == id) is not { } p) return;
        // A group that does not hold the model gives way to the whole catalogue.
        if (state != All && state != p.Queue) state = All;
        if (search.Box.TextLength > 0) search.Box.Clear();
        Bind(id);
        matrix.SelectKey(id);
        ShowRecord(p);
        OpenDetail();
        preview.Facts.ToTop();
    }

    // ------------------------------------------------------------------ content commands
    private async Task SaveAsync(string status)
    {
        if (saving || shown is not { } p || !Writer) return;
        var key = Key(p, locale);
        var draft = edits.GetValueOrDefault(key);
        var origin = draft?.Base ?? p.Text(locale);
        await SendAsync(p, key, origin, status);
    }
    /// <summary>After a conflict: save what is typed here over what the other session saved, now that it was seen.</summary>
    private async Task KeepMineAsync()
    {
        if (saving || shown is not { } p || !Writer) return;
        var key = Key(p, locale);
        if (edits.GetValueOrDefault(key) is not { } draft) { mode = ""; Evaluate(); return; }
        var latest = p.Text(locale);
        var status = KeepStatus(draft, latest);
        edits[key] = draft with { Base = latest };
        stale.Remove(key);
        await SendAsync(p, key, latest, status);
    }
    /// <summary>
    /// The status "Lưu bản của tôi" sends: what was clicked, except that saving text on a draft does not take down a
    /// locale the other session published meanwhile. Only a deliberate "Gỡ xuống thành nháp" unpublishes.
    /// </summary>
    private string KeepStatus(Draft draft, ProductText latest)
    {
        var status = conflictStatus.Length > 0 ? conflictStatus : latest.Published ? "published" : "draft";
        return status == "draft" && !draft.Base.Published && latest.Published ? "published" : status;
    }
    private async Task SendAsync(ProductModel p, string key, ProductText origin, string status)
    {
        sent = ""; sentKey = ""; sentWarning = false; failedKey = ""; failure = "";
        string name = eName.Text.Trim(), description = Wire(eDescription.Text).Trim(), seo = eSeo.Text.Trim();
        void Refuse(string message, Control focus) { failedKey = key; failure = message; failureTone = Tone.Bad; Evaluate(); focus.Focus(); preview.Facts.Reveal(focus.Parent ?? focus); }
        if (name.Length == 0) { Refuse("Nhập tên sản phẩm.", eName); return; }
        if (description.Length == 0) { Refuse("Nhập mô tả. Trang sản phẩm hiện mô tả này dưới tên.", eDescription); return; }
        if (seo.Length == 0) { Refuse("Nhập tiêu đề trên công cụ tìm kiếm, ví dụ «" + name + " | BotZone».", eSeo); return; }
        var input = new Dictionary<string, object?>
        {
            ["productId"] = p.Id, ["locale"] = locale, ["name"] = name, ["description"] = description, ["seoTitle"] = seo, ["contentStatus"] = status,
            // D17: what this editor opened; the server writes only if the locale still holds it.
            ["expected"] = new Dictionary<string, object?> { ["name"] = origin.Name, ["description"] = origin.Description, ["seoTitle"] = origin.SeoTitle, ["contentStatus"] = origin.Status }
        };
        const string command = "update_translation";
        var lower = Lower(locale);
        var savedLocale = locale;
        var next = matrix.Neighbour(p.Id);
        var done = false;
        saving = true;
        var button = mode == "conflict" ? keepMine : mode == "unpublish" ? confirm : status == "published" && !origin.Published ? publish : save;
        Evaluate();
        using (Ui.Busy(button, status == "published" && !origin.Published ? "Đang xuất bản…" : "Đang lưu…"))
        {
            try
            {
                await Api.CommandAsync(command, input, Api.PendingCommands.For(command, input));
                Api.PendingCommands.Succeeded(command, input);
                edits.Remove(key);
                stale.Remove(key);
                merged.Remove(key);
                sent = status == "draft" && origin.Published ? $"Đã gỡ nội dung {lower} xuống thành nháp. Khách không còn thấy {p.Name} ở trang {lower}."
                    : status == "published" && !origin.Published ? $"Đã xuất bản nội dung {lower}." + (p.Status == "active" ? $" Khách thấy ở trang {lower}." : " Khách thấy khi chủ cửa hàng mở bán mẫu này.")
                    : status == "published" ? $"Đã cập nhật nội dung {lower} trên trang bán."
                    : $"Đã lưu nháp nội dung {lower}.";
                sentKey = key;
                mode = "";
                done = true;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                if (ex is ApiException { Code: "CONTENT_CONFLICT" })
                {
                    // Someone saved this locale meanwhile. Keep what is typed here and show what they saved.
                    conflictStatus = status;
                    edits[key] = new Draft(origin, name, description, seo);
                    saving = false;
                    await RefreshAsync();
                    if (IsDisposed) return;
                    // The read merged what it could: fields touched on one side only. What is left to decide is shown.
                    if (all.FirstOrDefault(x => x.Id == p.Id) is { } now) { locale = savedLocale; ShowRecord(now); }
                    Status.ForeColor = Ui.Warning;
                    Status.Text = stale.Contains(key) ? $"{p.Name}: bản {lower} vừa được lưu ở phiên khác, cùng chỗ bạn sửa, nên chưa ghi gì."
                        : edits.ContainsKey(key) ? $"{p.Name}: bản {lower} vừa được lưu ở phiên khác. Đã gộp vào chữ bạn đang sửa, chưa ghi gì."
                        : $"{p.Name}: phiên khác vừa lưu đúng nội dung này cho bản {lower}.";
                    KeepFocus();
                    return;
                }
                var unknown = ex is HttpRequestException or OperationCanceledException;
                failedKey = key;
                failureTone = unknown ? Tone.Warn : Tone.Bad;
                failure = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Chữ bạn đang nhập vẫn giữ. Bấm lại với cùng nội dung vẫn an toàn: máy chủ nhận ra yêu cầu cũ. Bấm Làm mới để xem đã lưu chưa."
                    : Ui.Error(ex) + " Chữ bạn đang nhập vẫn giữ.";
                Status.ForeColor = Ui.Warning;
                Status.Text = unknown ? $"{p.Name}: chưa rõ kết quả lưu bản {lower}." : $"{p.Name}: chưa lưu được bản {lower}. {Ui.Error(ex)}";
            }
            finally { saving = false; if (!IsDisposed) Evaluate(); }
        }
        if (IsDisposed) return;
        // Not saved (no reply, refused): the button is enabled again; Enter retries with the same content.
        if (!done) { KeepFocus(button); return; }
        await RefreshAsync();
        if (IsDisposed) return;
        var moved = "";
        if (all.FirstOrDefault(x => x.Id == p.Id) is { } after)
        {
            // Stay on the model while it is still in this group; once its work here is done, go on to the next one.
            if (state == All || after.Queue == state || search.Box.Text.Trim().Length > 0) { matrix.SelectKey(after.Id); locale = savedLocale; ShowRecord(after); }
            else
            {
                moved = $" Mẫu chuyển sang «{Queues.First(x => x.Key == after.Queue).Title}».";
                if (next is not null && matrix.SelectKey(next) && matrix.Current?.Source is ProductModel following) { ShowRecord(following); preview.Facts.ToTop(); }
            }
        }
        Status.ForeColor = Ui.Success;
        Status.Text = $"{p.Name}: {sent}{moved}";
        KeepFocus();
    }
    /// <summary>
    /// A button is disabled while its command runs and may be gone afterwards (Xuất bản on a locale that is now
    /// published, Mở bán mẫu này), so WinForms moves the keyboard elsewhere (the navigation, Làm mới). Put it back
    /// where the work goes on: on <paramref name="prefer"/> when it can take it, else in the editor or the list. The
    /// search box is left alone if the user went there meanwhile.
    /// </summary>
    private void KeepFocus(Control? prefer = null)
    {
        if (IsDisposed || search.Box.ContainsFocus) return;
        if (prefer is { Visible: true, Enabled: true } && prefer.CanFocus) { prefer.Focus(); return; }
        // The caret goes to the end with nothing selected, so a key press cannot replace the name.
        if (Writer && preview.Visible && eName.CanFocus) { eName.Focus(); eName.Select(eName.TextLength, 0); }
        else if (!detailOpen && matrix.CanFocus) matrix.Focus();
        else if (pVersions.Visible && pVersions.CanFocus) pVersions.Focus();
    }

    // ------------------------------------------------------------------ owner commands
    private async Task OwnerAsync(string command, Control source, bool open = false)
    {
        if (opening || role != "owner") return;
        var action = ModuleActions.For("catalogue").SingleOrDefault(x => x.Command == command);
        if (action is null) return;
        var p = shown;
        var version = pVersions.SelectedSource as ProductVersion;
        var row = new Dictionary<string, object?>();
        if (command != "create_product")
        {
            if (p is null) return;
            row["productId"] = p.Id; row["name"] = p.Name; row["model_code"] = p.ModelCode; row["business_status"] = p.Status;
        }
        if (command == "update_variant")
        {
            if (version is null) return;
            row["variant_id"] = version.Id; row["sku"] = version.Sku; row["price_vnd"] = ((long)version.Price).ToString(CultureInfo.InvariantCulture); row["active"] = version.Active ? "true" : "false";
            row["care_fee_vnd"] = version.CareFee; row["standard_warranty_months"] = version.Months.ToString(CultureInfo.InvariantCulture);
        }
        // Opening for sale presets the status; matching an accessory starts from the models it already fits.
        var basic = action.Context;
        if (open) action = action with { Label = "Mở bán mẫu sản phẩm", Context = r => { var context = basic(r); context["businessStatus"] = "active"; return context; } };
        if (command == "set_compatibility" && p is not null) { var fits = p.Compatible.ToArray(); action = action with { Context = r => { var context = basic(r); context["targetProductIds"] = fits; return context; } }; }
        opening = true;
        Evaluate();
        using var busy = Ui.Busy(source, "Đang mở…");
        try
        {
            var lookups = action.Fields.Any(f => f.Lookup is not null) ? await Api.GetAsync<JsonElement>("api/admin/lookups") : JsonSerializer.SerializeToElement(new { });
            if (IsDisposed) return;
            using var form = new NativeCommandForm(Api, action, JsonSerializer.SerializeToElement(row), lookups);
            if (await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this) != DialogResult.OK || IsDisposed) return;
            var created = command == "create_product" ? Ui.Text(form.CommandResult, "id") : "";
            sent = command switch
            {
                "create_product" => "Đã thêm mẫu sản phẩm. Nhân viên nội dung soạn mô tả rồi xuất bản; sau đó thêm phiên bản và mở bán.",
                "create_variant" => $"{p?.Name}: đã thêm phiên bản.",
                "update_variant" => $"{p?.Name}: đã cập nhật {version?.Sku}.",
                "update_product_status" => $"{p?.Name}: đã đổi trạng thái mẫu.",
                _ => $"{p?.Name}: đã cập nhật các mẫu máy dùng được phụ kiện."
            };
            sentWarning = false;
            opening = false;
            await RefreshAsync();
            if (IsDisposed) return;
            var target = created.Length > 0 ? created : p?.Id;
            if (target is not null) await FocusAsync(target);
            // Say what changed in the words of the result: the new SKU, or whether customers now see the model.
            if (p is not null && all.FirstOrDefault(x => x.Id == p.Id) is { } after)
            {
                if (command == "create_variant" && after.Versions.FirstOrDefault(v => p.Versions.All(o => o.Id != v.Id)) is { } added) sent = $"{p.Name}: đã thêm phiên bản {added.Sku}.";
                if (command == "update_product_status") sent = $"{p.Name}: " + (after.Status == "active" ? "đã mở bán. " : $"chuyển sang «{StatusLabel(after.Status)}». ") + Shop(after);
            }
            Status.ForeColor = Ui.Success;
            Status.Text = sent;
            sent = "";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!IsDisposed) { Status.Text = Ui.Error(ex); Status.ForeColor = Ui.Danger; } }
        finally { opening = false; if (!IsDisposed) { Evaluate(); KeepFocus(source); } }
    }

    // ------------------------------------------------------------------ page
    /// <summary>On a narrow page the add button drops "sản phẩm" and the search gives way further, so the page title keeps its words; the accessible name stays whole.</summary>
    protected override void OnSizeChanged(EventArgs e) { if (addProduct is null || searchHost is null) { base.OnSizeChanged(e); return; } var narrow = this.Logical(Width) < 900; var text = narrow ? "Thêm mẫu" : "Thêm mẫu sản phẩm"; if (addProduct.Text != text) addProduct.Text = text; searchHost.GiveWay(narrow ? .15f : .24f, narrow ? 144 : 160); search.Box.PlaceholderText = narrow ? "Tìm mẫu" : "Tìm tên, mã mẫu, SKU"; base.OnSizeChanged(e); }
    protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); if (Parent is null) { sent = ""; sentKey = ""; sentWarning = false; } }
    internal override bool CanLeave() => !saving && !opening;
    internal override bool HasPendingWrite => saving;
    /// <summary>Edits survive moving between pages; closing the app would lose them, so ask first.</summary>
    internal override bool CanClose()
    {
        if (!CanLeave()) return false;
        if (edits.Count == 0) return true;
        var names = edits.Keys.Select(k => k.Split('|')).Select(k => (all.FirstOrDefault(x => x.Id == k[0])?.Name ?? "Mẫu sản phẩm") + " (" + Lower(k[1]) + ")").Take(3);
        return MessageBox.Show(FindForm(), $"Còn {Kit.N(edits.Count)} bản nội dung sản phẩm đang sửa chưa lưu: {string.Join(", ", names)}{(edits.Count > 3 ? "…" : "")}.\n\nThoát và bỏ các thay đổi này?", "Nội dung chưa lưu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { if (detailOpen && !saving) Back(); search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == (Keys.Control | Keys.S) && Writer && shown is not null)
        {
            var target = mode switch { "conflict" => keepMine, "unpublish" => confirm, _ => save.Enabled ? save : null };
            if (target is { Enabled: true }) target.PerformClick();
            return true;
        }
        if (keyData == Keys.Escape && mode == "unpublish") { mode = ""; Evaluate(); return true; }
        // Esc leaves a model's page for the catalogue; in the search box it clears the words instead.
        if (keyData == Keys.Escape && detailOpen && !saving && !search.Box.ContainsFocus) { Back(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed)
    {
        if (managed) disposing = true;
        base.Dispose(managed);
    }
}
