using System.Diagnostics;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// 19 Nội dung trang chủ (D116–): the blocks of the home page on the left, the chosen block's words in Vietnamese and
/// English side by side in the middle, and on the right a drawing of the block as the storefront lays it out, with what
/// differs from the page customers see now (the public read /api/landing). History and restore belong to the whole page,
/// so they open from the version line under the title, not from a block. The owner sees the same page without any
/// command that writes.
/// </summary>
internal sealed class LandingView : WorkspacePage
{
    /// <summary>One input with its caption, its inline error and the line that says what customers see now.</summary>
    private sealed class EditField(string key, Label caption, Control input, Control frame, Label error, Label hint)
    {
        internal string Key { get; } = key; internal Label Caption { get; } = caption; internal Control Input { get; } = input; internal Control Frame { get; } = frame;
        internal Label Error { get; } = error; internal Label Hint { get; } = hint; internal string Text { get; set; } = "";
        internal bool Tall => Input is TextBox { Multiline: true };
        internal void Show(bool on) { Caption.Visible = Frame.Visible = on; Error.Visible = on && Error.Text.Length > 0; Hint.Visible = on && Hint.Text.Length > 0; }
    }
    private sealed record FieldProblem(string SectionId, Control Field, string Message);

    private readonly bool canEdit;
    private readonly CommandKeys keys;
    private readonly CancellationTokenSource lifetime = new();
    private readonly PosterArt art;
    private List<LandingSection> sections = [];
    private List<LandingSection>? live;
    private List<LandingVersion> versions = [];
    private LandingComparison comparison = new([], [], false);
    private readonly Dictionary<string, string> productNames = [];
    private List<string> categoryNames = [];
    private int revision, liveVersion;
    private DateTimeOffset? savedAt;
    private string savedSectionsJson = "", selectedKey = "";
    private int selectedIndex = -1;
    private bool syncing, busy, previewBusy, needsReload, cleaned, libraryLoaded;
    private string mode = "wide";
    private bool refreshShown = true;
    private FieldProblem? validationProblem;
    private Button? activeWriteButton;

    private readonly Button previewWeb, refreshButton, saveButton, publishButton, historyButton;
    private readonly ContextMenuStrip previewMenu = new BzContextMenu();
    private readonly VersionStrip strip;
    private readonly Card outlineCard = new() { Name = "landingOutlineCard", Title = "Cấu trúc trang" };
    private readonly Panel outlineBody = new() { BackColor = Ui.Surface };
    private readonly BlockOutline outline = new("landingOutline");
    private readonly Button up, down, add, remove;
    private readonly ComboBox sectionPicker = Ui.Combo();
    private readonly Control pickerFrame;
    private readonly Button blockMenu;
    private readonly SegmentTabs paneTabs = new() { Name = "landingPane", AccessibleName = "Soạn hoặc xem trước" };
    private readonly Card editorCard = new() { Name = "landingEditor" };
    private readonly ScrollArea editorScroll = new();
    private readonly Label blockHeading = Kit.Text("", Kit.Section);
    private readonly Tag blockTag = new("landingBlockState");
    private readonly Label textHead = Kit.Text("Chữ trên trang", Kit.Strong), textNote = Kit.Text("", Kit.Small, Ui.Muted), viHead = Kit.Text("TIẾNG VIỆT", Kit.SmallStrong, Ui.Muted), enHead = Kit.Text("TIẾNG ANH", Kit.SmallStrong, Ui.Muted), sceneHead = Kit.Text("Liên kết & hình ảnh", Kit.Strong);
    private readonly FoldHeader sceneFold = new("landingSceneFold", "Ảnh, mô hình và chuyển động"), advancedFold = new("landingAdvancedFold", "Thiết lập nâng cao");
    private readonly Button defaults;
    private readonly Panel swatches = new() { Name = "landingSwatches", BackColor = Ui.Surface };
    private readonly EmptyPanel removedPanel = new("landingRemoved");
    private readonly Card previewCard = new() { Name = "landingPreviewCard", Title = "Xem trước" };
    private readonly ScrollArea previewScroll = new();
    private readonly SegmentTabs languageTabs = new() { Name = "landingLanguage", AccessibleName = "Ngôn ngữ xem trước", BackColor = Ui.Surface }, sideTabs = new() { Name = "landingSide", AccessibleName = "Bản đang xem trước", BackColor = Ui.Surface }, deviceTabs = new() { Name = "landingDevice", AccessibleName = "Màn hình xem trước", BackColor = Ui.Surface };
    private readonly BlockPreview preview = new("landingPreview");
    private readonly Label legend = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly DraftChanges changes = new("landingChanges");

    private readonly TextBox titleVi = new(), titleEn = new(), subtitleVi = new() { Multiline = true }, subtitleEn = new() { Multiline = true }, colors = new();
    private readonly ComboBox type = Ui.Combo(new("hero", "Giới thiệu sản phẩm (Hero)"), new("duo", "Điện thoại gập (Duo)"), new("collection", "Bộ sưu tập"), new("benefits", "Lợi ích"));
    private readonly ComboBox product = Ui.Combo();
    private readonly ComboBox poster = Ui.Combo(new("/models/v003/iphone-18-pro-max.webp", "Pro Max — màn khóa đỏ rượu"), new("/models/v003/iphone-duo.webp", "Duo — màn khóa phong cảnh"), new("/media/phone-burgundy.svg", "iPhone Burgundy — minh họa cũ"), new("/media/duo.svg", "Duo — minh họa cũ"), new("/media/ipad.svg", "iPad — có sẵn"), new("/media/mac.svg", "Mac — có sẵn"), new("/media/watch.svg", "Watch — có sẵn"));
    private readonly ComboBox model = Ui.Combo(new("v003:iphone-18-pro-max", "Pro Max — điện thoại / máy tính"), new("v003:iphone-duo", "Duo — gập và tắt màn ngoài"), new("procedural:phone", "Điện thoại — tương thích bản cũ"), new("procedural:duo", "Duo — tương thích bản cũ"));
    private readonly ComboBox preset = Ui.Combo(new("float", "Nghiêng nhẹ"), new("rotate", "Xoay"), new("fold", "Mở/gập"));
    private readonly NumericUpDown camera = Number(2, 12, 5), tilt = Number(0, 30, 12), light = Number(.2m, 5, 2), speed = Number(0, 3, 1), fold = Number(0, 180, 70);
    // D87: library choices. The bundled choices stay first; then every checked image or GLB from module 20, by name.
    private readonly Choice[] posterBase, modelBase;
    private readonly Dictionary<string, MediaModelFacts> libraryModels = [];
    private readonly List<EditField> fields = [];
    private readonly Dictionary<Control, EditField> byInput = [];

    internal int CurrentRevision => revision;
    internal string SelectedSectionId => selectedIndex >= 0 && selectedIndex < sections.Count ? sections[selectedIndex].Id : "";
    internal string SelectedKey => selectedKey;
    internal LandingComparison Comparison => comparison;
    internal IReadOnlyList<LandingSection> Draft => sections;
    internal IReadOnlyList<LandingSection>? Live => live;
    internal int LiveVersion => liveVersion;
    internal IReadOnlyList<LandingVersion> Versions => versions;
    internal string Mode => mode;
    internal bool CanEdit => canEdit;
    internal PosterArt Art => art;

    public LandingView(ApiClient api, Actor actor) : base(api, "Nội dung trang chủ")
    {
        canEdit = actor.Role == "content_staff"; keys = api.PendingCommands; art = new PosterArt(api); art.Arrived += () => { if (!IsDisposed) BeginInvoke(ShowPreview); };
        posterBase = poster.Items.Cast<Choice>().ToArray(); modelBase = model.Items.Cast<Choice>().ToArray();
        Subtitle = canEdit ? "Soạn từng khối bằng tiếng Việt và tiếng Anh, xem khối trông ra sao và khác gì trang khách đang xem trước khi xuất bản."
            : "Chỉ xem · Nhân viên nội dung soạn và xuất bản. Anh/chị vẫn xem trước được bản nháp trên web.";

        previewWeb = Ui.Button("Xem trên web ▾", (_, _) => previewMenu.Show(previewWeb!, new Point(0, previewWeb!.Height))); previewWeb.Name = "landingPreviewWeb";
        previewMenu.Items.Add("Màn hình laptop", null, async (_, _) => await PreviewAsync("laptop")); previewMenu.Items.Add("Màn hình điện thoại", null, async (_, _) => await PreviewAsync("mobile"));
        refreshButton = QuietRefresh(async (_, _) => await RefreshAsync());
        saveButton = Ui.Button("&Lưu nháp", async (_, _) => await SendAsync("save_landing")); saveButton.Name = "saveLanding";
        publishButton = Ui.Button("&Xuất bản", async (_, _) => await SendAsync("publish_landing"), true); publishButton.Name = "publishLanding";
        // The owner reads the page; a write button there, even disabled, looked like something to press (07-kept-review).
        saveButton.Visible = publishButton.Visible = canEdit; saveButton.Enabled = publishButton.Enabled = false;
        AddAction(previewWeb); AddAction(refreshButton); AddAction(saveButton); AddAction(publishButton);

        historyButton = Ui.Button("Lịch sử xuất bản", (_, _) => OpenHistory()); historyButton.Name = "landingHistoryOpen";
        strip = new VersionStrip(historyButton);

        up = Ui.Button("↑ Lên", (_, _) => MoveSection(-1)); up.Name = "landingUp";
        down = Ui.Button("↓ Xuống", (_, _) => MoveSection(1)); down.Name = "landingDown";
        add = Ui.Button("+ Thêm khối", (_, _) => Add()); add.Name = "landingAdd";
        remove = Ui.Button("Xóa", (_, _) => Remove()); remove.Name = "landingRemove";
        foreach (var b in new[] { up, down, add, remove }) b.Visible = canEdit;
        outlineBody.Controls.AddRange([outline, up, down, add, remove]); outlineBody.Layout += (_, _) => ArrangeOutline();
        outlineCard.SetBody(outlineBody);
        outline.Picked += item => Select(item.Key);
        outline.Opened += _ => { if (mode == "stacked") paneTabs.Select("edit"); titleVi.Focus(); };

        sectionPicker.AccessibleName = "Khối đang soạn"; sectionPicker.DropDownWidth = 460; pickerFrame = Ui.FrameInput(sectionPicker); pickerFrame.Dock = DockStyle.None; pickerFrame.Name = "landingPickerFrame";
        sectionPicker.SelectedIndexChanged += (_, _) => { if (!syncing && sectionPicker.SelectedItem is Choice c) Select(c.Value); };
        blockMenu = Ui.MenuButton("Khối", ("Đưa lên", () => MoveSection(-1)), ("Đưa xuống", () => MoveSection(1)), ("Thêm khối", Add), ("Xóa khối", Remove)); blockMenu.Name = "landingBlockMenu"; blockMenu.Visible = canEdit;
        paneTabs.Add("edit", "Soạn"); paneTabs.Add("preview", "Xem trước"); paneTabs.Changed += _ => Rearrange();

        // The editor: heading, kind, the words in two columns, then pictures and motion.
        var body = editorScroll.Body;
        blockHeading.AccessibleRole = AccessibleRole.StaticText; blockHeading.Name = "landingBlockHeading";
        textNote.AutoEllipsis = false; textNote.TextAlign = ContentAlignment.TopLeft;
        body.Controls.AddRange([blockHeading, blockTag, textHead, textNote, viHead, enHead, sceneHead, sceneFold, advancedFold, swatches, removedPanel]);
        Field("type", "Loại khối", type, "Loại khối");
        Field("titleVi", "Tiêu đề", titleVi, "Tiêu đề tiếng Việt"); Field("titleEn", "Tiêu đề", titleEn, "Tiêu đề tiếng Anh");
        Field("subtitleVi", "Mô tả", subtitleVi, "Mô tả tiếng Việt"); Field("subtitleEn", "Mô tả", subtitleEn, "Mô tả tiếng Anh");
        Field("productSlug", "Sản phẩm liên kết · nút Khám phá", product, "Sản phẩm liên kết"); Field("poster", "Ảnh đại diện", poster, "Ảnh đại diện");
        Field("model", "Mô hình 3D", model, "Mô hình 3D"); Field("preset", "Mẫu chuyển động", preset, "Mẫu chuyển động");
        Field("colors", "Màu đại diện · #RRGGBB, cách nhau dấu phẩy", colors, "Màu đại diện (#RRGGBB)");
        Field("camera", "Khoảng cách camera · 2–12", camera, "Khoảng cách camera"); Field("tilt", "Mức nghiêng · 0–30°", tilt, "Mức nghiêng"); Field("light", "Ánh sáng · 0,2–5", light, "Ánh sáng");
        Field("speed", "Tốc độ · 0–3", speed, "Tốc độ"); Field("fold", "Góc mở Duo · 0–180°", fold, "Góc mở Duo");
        defaults = Ui.Button("Về mặc định", (_, _) => { camera.Value = 5; tilt.Value = 12; light.Value = 2; speed.Value = 1; fold.Value = 70; }); defaults.Name = "landingDefaults"; defaults.Visible = canEdit; body.Controls.Add(defaults);
        swatches.Paint += PaintSwatches;
        sceneFold.Toggled += ArrangeEditor; advancedFold.Toggled += ArrangeEditor;
        advancedFold.Detail = "màu, camera, nghiêng, ánh sáng, tốc độ, góc mở";
        removedPanel.Visible = false;
        editorCard.SetBody(editorScroll);

        // The preview: language, draft or live, the drawing, what the drawing means, and what differs.
        languageTabs.Add("vi", "Việt").Spoken = "Tiếng Việt"; languageTabs.Add("en", "Anh").Spoken = "Tiếng Anh"; foreach (var t in languageTabs.Items) t.Describe(); languageTabs.Changed += _ => ShowPreview();
        sideTabs.Add("draft", "Bản nháp"); sideTabs.Add("live", "Khách đang xem"); sideTabs.Changed += _ => ShowPreview();
        deviceTabs.Add("laptop", "Laptop"); deviceTabs.Add("phone", "Điện thoại"); deviceTabs.Changed += _ => ShowPreview();
        legend.AutoEllipsis = false; legend.TextAlign = ContentAlignment.TopLeft; legend.Name = "landingLegend";
        previewScroll.Body.Controls.AddRange([sideTabs, languageTabs, deviceTabs, preview, legend, changes]);
        preview.AreaClicked += area => RevealField(area switch { "title" => languageTabs.Selected == "en" ? titleEn : titleVi, "subtitle" => languageTabs.Selected == "en" ? subtitleEn : subtitleVi, "product" => product, _ => poster });
        previewCard.SetBody(previewScroll); previewCard.Layout += (_, _) => ArrangePreview();
        editorCard.Layout += (_, _) => ArrangeEditor();

        Controls.AddRange([strip, outlineCard, pickerFrame, blockMenu, paneTabs, editorCard, previewCard]);
        foreach (var f in fields) Wire(f);
        UpdateEnabled();
    }

    internal override Control? FirstFocus => outline.Visible ? outline : sectionPicker;
    private static NumericUpDown Number(decimal min, decimal max, decimal value) => new() { Minimum = min, Maximum = max, Value = value, DecimalPlaces = 1, Increment = .1m, TextAlign = HorizontalAlignment.Left };

    private void Field(string key, string caption, Control input, string spoken)
    {
        if (input is TextBox box) { box.MaxLength = input == colors ? 80 : 500; if (box.Multiline) { box.ScrollBars = ScrollBars.None; box.AcceptsReturn = false; box.WordWrap = true; } }
        input.AccessibleName = spoken; input.Width = 200; input.Name = key == "productSlug" ? "product" : key;
        var frame = Ui.FrameInput(input); frame.Dock = DockStyle.None; frame.MinimumSize = Size.Empty;
        var label = Kit.Text(caption, Kit.Small, Ui.Muted);
        var error = Kit.Text("", Kit.Small, Ui.Danger); error.AutoEllipsis = false; error.TextAlign = ContentAlignment.TopLeft; error.AccessibleName = "Lỗi: " + spoken;
        var hint = Kit.Text("", Kit.Small, Ui.Muted); hint.Name = "hint_" + key;
        var field = new EditField(key, label, input, frame, error, hint) { Text = caption };
        fields.Add(field); byInput[input] = field; editorScroll.Body.Controls.AddRange([label, frame, error, hint]);
    }
    private void Wire(EditField f)
    {
        switch (f.Input)
        {
            case TextBox box: box.ReadOnly = !canEdit; box.TextChanged += EditorChanged; break;
            case ComboBox combo: combo.Enabled = canEdit; combo.SelectedIndexChanged += EditorChanged; break;
            case NumericUpDown number: number.Enabled = canEdit; number.ValueChanged += EditorChanged; break;
        }
        f.Input.Enter += (_, _) => { editorScroll.Reveal(f.Frame); preview.Highlight = f.Key switch { "titleVi" or "titleEn" => "title", "subtitleVi" or "subtitleEn" => "subtitle", "productSlug" => "product", "poster" => "poster", _ => "" }; if (f.Key.EndsWith("En") && languageTabs.Selected != "en") languageTabs.Select("en"); else if (f.Key.EndsWith("Vi") && languageTabs.Selected != "vi") languageTabs.Select("vi"); };
        f.Input.Leave += (_, _) => preview.Highlight = "";
    }

    // ---------------------------------------------------------------- reading

    public override async Task RefreshAsync()
    {
        if (busy || previewBusy) return; if (IsDirty() && !ConfirmLeave()) return;
        await LoadAsync();
    }
    private Task LoadAsync()
    {
        var keep = selectedKey;
        return LoadLatestAsync(async token =>
        {
            var data = await Api.GetAsync<JsonElement>("api/admin/landing", token); var lookups = await Api.GetAsync<JsonElement>("api/admin/lookups", token);
            // The page customers see: the public read the storefront itself uses. It may fail alone; then nothing is compared.
            var published = await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/landing", token));
            var images = await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/admin/data/media?kind=image&page=1&pageSize=100", token));
            var models = await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/admin/data/media?kind=model&page=1&pageSize=100", token));
            return (data, lookups, published, images, models);
        }, r =>
        {
            syncing = true;
            try
            {
                productNames.Clear(); product.Items.Clear(); product.Items.Add(new Choice("", "Không gắn nút mở sản phẩm"));
                foreach (var p in Ui.Rows(r.lookups, "products")) { var slug = Ui.Text(p, "slug"); productNames[slug] = Ui.Text(p, "name"); product.Items.Add(new Choice(slug, Ui.Text(p, "name"))); }
                categoryNames = Ui.Rows(r.lookups, "categories").Select(c => Ui.Text(c, "name")).Where(x => x.Length > 0).ToList();
                LoadLibrary(r.images as JsonElement?, r.models as JsonElement?);
            }
            finally { syncing = false; }
            Apply(r.data, r.published as JsonElement?, keep);
        });
    }
    private void Apply(JsonElement data, JsonElement? published, string keep)
    {
        var draft = data.GetProperty("draft"); revision = draft.GetProperty("revision").GetInt32(); sections = LandingSection.Read(draft.GetProperty("sections"));
        savedAt = Kit.When(draft, "updated_at"); savedSectionsJson = JsonSerializer.Serialize(sections, ApiClient.Json);
        if (published is { } pub) { liveVersion = Kit.Int(pub, "revision"); live = pub.TryGetProperty("sections", out var s) ? LandingSection.Read(s) : []; }
        else { live = null; liveVersion = 0; }
        versions = Ui.Rows(data, "history").Select(h => new LandingVersion(Ui.Text(h, "id", "versionId"), Kit.Int(h, "versionNo"), Kit.When(h, "publishedAt"), Ui.Text(h, "createdBy"), published is not null && Kit.Int(h, "versionNo") == liveVersion)).ToList();
        validationProblem = null; needsReload = false; selectedIndex = -1;
        selectedKey = sections.Any(x => x.Id == keep) || keep.StartsWith("removed:", StringComparison.Ordinal) ? keep : sections.FirstOrDefault()?.Id ?? "";
        Recompare(); ShowSelected();
        Status.ForeColor = Ui.Muted;
        Status.Text = (canEdit ? "Lưu nháp không đổi trang khách xem · Ctrl+S lưu · F5 tải lại" : "Chỉ xem · Nhân viên nội dung phụ trách soạn và xuất bản")
            + (live is null ? " · Chưa đọc được trang khách đang xem nên chưa so được." : "") + (!libraryLoaded ? " · Chưa tải được thư viện ảnh: ô ảnh và mô hình chỉ có tài nguyên có sẵn." : "");
    }
    private void LoadLibrary(JsonElement? images, JsonElement? models)
    {
        libraryLoaded = images is not null && models is not null; libraryModels.Clear();
        poster.Items.Clear(); poster.Items.AddRange(posterBase); model.Items.Clear(); model.Items.AddRange(modelBase);
        foreach (var item in Library(images, "image")) poster.Items.Add(new Choice("/api/media/" + item.Id, $"Thư viện · {item.Name}{(item.Width is int w && item.Height is int h ? $" · {w}×{h}" : "")}"));
        foreach (var item in Library(models, "model"))
        {
            var facts = item.Model ?? new MediaModelFacts(false, false, [], [], false, false); libraryModels["/api/media/" + item.Id] = facts;
            model.Items.Add(new Choice("/api/media/" + item.Id, $"Thư viện · {item.Name}{(facts.Fold ? " · mở/gập" : "")}{(facts.Color ? " · đổi màu" : "")}"));
        }
    }
    private static IEnumerable<MediaItem> Library(JsonElement? data, string kind) => data is { } d ? Ui.Rows(d).Select(MediaItem.From).Where(x => x.Status == "valid" && x.Kind == kind) : [];
    private static string LibraryLabel(string value) => value.StartsWith("/api/media/", StringComparison.Ordinal) ? "Tệp thư viện không còn dùng được · " + value[11..Math.Min(value.Length, 19)] : value;
    private static void Set(ComboBox c, string value) { for (var i = 0; i < c.Items.Count; i++) if ((c.Items[i] as Choice)?.Value == value) { c.SelectedIndex = i; return; } c.Items.Add(new Choice(value, value.Length == 0 ? "Chưa chọn" : LibraryLabel(value))); c.SelectedIndex = c.Items.Count - 1; }
    /// <summary>What the reader knows a stored value as: a product's name, a picture's label, a kind of block.</summary>
    private string Describe(string field, string value) => field switch
    {
        "productSlug" => value.Length == 0 ? "Không gắn sản phẩm" : productNames.GetValueOrDefault(value, value),
        "poster" => ChoiceLabel(poster, value), "model" => ChoiceLabel(model, value), "type" => LandingText.Kind(value), "preset" => LandingText.Preset(value), _ => value
    };
    private static string ChoiceLabel(ComboBox combo, string value) => combo.Items.OfType<Choice>().FirstOrDefault(c => c.Value == value)?.Label ?? (value.Length == 0 ? "Chưa chọn" : LibraryLabel(value));

    // ---------------------------------------------------------------- comparing and showing

    private void Recompare()
    {
        comparison = LandingText.Compare(sections, live, Describe);
        FillOutline(); UpdateStrip(); UpdateEnabled();
    }
    private void FillOutline()
    {
        var items = new List<OutlineItem>();
        foreach (var b in comparison.Blocks)
        {
            var problem = validationProblem?.SectionId == b.Block.Id;
            var (pill, tone) = problem ? ("Lỗi", Tone.Bad) : !comparison.LiveKnown ? ("", Tone.Neutral) : b.IsNew ? ("Mới", Tone.Info) : b.Changes.Count > 0 ? ("Đã đổi", Tone.Accent) : b.Moved ? ("Đổi chỗ", Tone.Neutral) : ("", Tone.Neutral);
            items.Add(new OutlineItem(b.Block.Id, b.Index + 1, LandingText.Title(b.Block), LandingText.ShortKind(b.Block.Type), b.Block.Complete, pill, tone, false, problem));
        }
        foreach (var (block, index) in comparison.Removed) items.Add(new OutlineItem("removed:" + block.Id, index + 1, LandingText.Title(block), LandingText.ShortKind(block.Type), block.Complete, "Đã bỏ", Tone.Bad, true, false));
        outline.Fill(items, selectedKey.Length > 0 ? selectedKey : null, reveal: false);
        syncing = true;
        try
        {
            sectionPicker.BeginUpdate(); sectionPicker.Items.Clear();
            foreach (var o in items) sectionPicker.Items.Add(new Choice(o.Key, (o.Removed ? "Đã bỏ · " : "") + $"{o.Number:00} · {o.Title}" + (!o.Removed && o.Pill.Length > 0 ? " · " + o.Pill.ToLowerInvariant() : "")));
            sectionPicker.SelectedIndex = items.FindIndex(x => x.Key == selectedKey); sectionPicker.EndUpdate();
        }
        finally { syncing = false; }
    }
    private static string When(DateTimeOffset? at)
    {
        if (at is null) return ""; var local = at.Value.ToOffset(TimeSpan.FromHours(7)); var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
        return local.ToString("HH:mm") + (local.Date == today ? " hôm nay" : local.Date == today.AddDays(-1) ? " hôm qua" : " " + local.ToString("dd/MM/yyyy"));
    }
    private void UpdateStrip()
    {
        var dirty = IsDirty(); var current = versions.FirstOrDefault(v => v.Live);
        var (state, tone) = dirty ? ("Có thay đổi chưa lưu", Tone.Warn) : !comparison.LiveKnown ? ("Chưa so được với trang khách xem", Tone.Warn) : liveVersion == 0 ? ("Trang chưa xuất bản lần nào", Tone.Info)
            : comparison.Same ? ("Trùng trang khách đang xem", Tone.Good) : ("Khác: " + comparison.Summary(), Tone.Accent);
        strip.Set(savedSectionsJson.Length == 0 ? "Đang đọc…" : $"r{revision} · {sections.Count} khối", savedAt is null ? "" : "lưu " + When(savedAt),
            !comparison.LiveKnown ? "Chưa đọc được" : liveVersion == 0 ? "Chưa có" : $"Phiên bản {liveVersion}", current is null ? "" : When(current.At) + (current.By.Length > 0 ? " · " + current.By : ""), state, tone);
        historyButton.Text = versions.Count > 0 ? $"Lịch sử xuất bản · {versions.Count}" : "Lịch sử xuất bản"; historyButton.AccessibleName = $"Lịch sử xuất bản, {versions.Count} phiên bản";
        strip.PerformLayout();
    }
    private void Select(string key)
    {
        if (syncing || key == selectedKey && (selectedIndex >= 0 || key.StartsWith("removed:", StringComparison.Ordinal))) return;
        SaveSelected(); selectedKey = key; ShowSelected();
    }
    private void ShowSelected()
    {
        selectedIndex = sections.FindIndex(s => s.Id == selectedKey);
        syncing = true;
        try
        {
            outline.SelectKey(selectedKey);
            sectionPicker.SelectedIndex = sectionPicker.Items.OfType<Choice>().ToList().FindIndex(c => c.Value == selectedKey);
            if (selectedIndex >= 0)
            {
                var s = sections[selectedIndex];
                Set(type, s.Type); Set(product, s.ProductSlug); titleVi.Text = s.Title.Vi; titleEn.Text = s.Title.En; subtitleVi.Text = s.Subtitle.Vi; subtitleEn.Text = s.Subtitle.En;
                Set(poster, s.Poster); Set(model, s.Model); Set(preset, s.Preset); colors.Text = string.Join(',', s.Colors);
                camera.Value = Math.Clamp(s.Camera, camera.Minimum, camera.Maximum); tilt.Value = Math.Clamp(s.Tilt, tilt.Minimum, tilt.Maximum); light.Value = Math.Clamp(s.Light, light.Minimum, light.Maximum);
                speed.Value = Math.Clamp(s.Speed, speed.Minimum, speed.Maximum); fold.Value = Math.Clamp(s.Fold, fold.Minimum, fold.Maximum);
            }
        }
        finally { syncing = false; }
        if (selectedKey.StartsWith("removed:", StringComparison.Ordinal) && comparison.Removed.FirstOrDefault(r => "removed:" + r.Block.Id == selectedKey) is { Block: { } gone } removed)
            removedPanel.Set($"{removed.Index + 1:00} · {LandingText.Title(gone)}", "Bản nháp đã bỏ khối này. Khách vẫn thấy nó cho tới lần xuất bản sau.", canEdit ? "Đưa lại vào bản nháp" : "", canEdit ? () => PutBack(gone, removed.Index) : null);
        ApplyFieldErrors(); UpdateHeading(); ArrangeEditor(); ShowPreview(); UpdateEnabled();
    }
    private void UpdateHeading()
    {
        var state = selectedIndex >= 0 ? comparison.Of(sections[selectedIndex].Id) : null;
        blockHeading.Text = selectedIndex >= 0 ? $"{selectedIndex + 1:00} · {LandingText.Title(sections[selectedIndex])}" : selectedKey.StartsWith("removed:", StringComparison.Ordinal) ? "Khối đã bỏ" : "Chọn một khối";
        var tag = state is null || !comparison.LiveKnown ? ("", Tone.Neutral) : state.IsNew ? ("Khối mới", Tone.Info) : state.Changes.Count > 0 ? ($"Đã đổi {state.Changes.Count} mục", Tone.Accent) : state.Moved ? ("Đổi chỗ", Tone.Neutral) : ("Như trang khách xem", Tone.Good);
        blockTag.Set(tag.Item1, tag.Item2);
        // The line under a field: what customers see there now, when the draft says something else.
        var changed = false;
        foreach (var f in fields)
        {
            var c = state?.Change(f.Key); var text = c is null ? "" : "Khách đang xem: " + (c.Live.Trim().Length == 0 ? "(trống)" : c.Live.ReplaceLineEndings(" "));
            if (f.Hint.Text != text) { if (f.Hint.Text.Length == 0 != (text.Length == 0)) changed = true; f.Hint.Text = text; f.Hint.AccessibleName = text; }
            var count = f.Input is TextBox { MaxLength: 500 } box && box.TextLength > 400 ? $" · {box.TextLength}/500" : "";
            f.Caption.Text = f.Text + count;
        }
        if (changed) ArrangeEditor();
    }
    private void ShowPreview()
    {
        if (IsDisposed) return;
        var draft = selectedIndex >= 0 ? sections[selectedIndex] : null; var removed = comparison.Removed.FirstOrDefault(r => "removed:" + r.Block.Id == selectedKey);
        var state = draft is null ? null : comparison.Of(draft.Id);
        var liveBlock = draft is not null ? state?.Live : removed.Block; var liveIndex = draft is not null ? state?.LiveIndex ?? -1 : removed.Index;
        var draftTab = sideTabs.Items.First(x => x.Key == "draft"); var liveTab = sideTabs.Items.First(x => x.Key == "live");
        draftTab.Enabled = draft is not null; liveTab.Enabled = comparison.LiveKnown;
        if (draft is null && sideTabs.Selected == "draft") sideTabs.Select("live", false);
        var side = sideTabs.Selected; var block = side == "live" ? liveBlock : draft; var index = side == "live" ? liveIndex : selectedIndex;
        var message = side == "live" && !comparison.LiveKnown ? "Chưa đọc được trang khách đang xem nên chưa so được." : side == "live" ? "Khối này chưa có trên trang khách đang xem. Khách sẽ thấy sau khi xuất bản." : "Chọn một khối để xem trước.";
        Image? picture = null; var pictureState = "";
        if (block is not null && block.ShowsScene) { picture = art.Get(block.Poster); pictureState = picture is not null ? "" : art.Loading(block.Poster) ? "Đang tải ảnh…" : "Không tải được ảnh đại diện"; }
        preview.Show(block, Math.Max(0, index), languageTabs.Selected, deviceTabs.Selected, picture, pictureState, categoryNames, message);
        legend.Text = block is null ? "" : block.Type switch
        {
            "hero" => "Chữ đậm ở giữa là phần soạn: tiêu đề và mô tả. Nút “Khám phá ngay” mở sản phẩm liên kết. Chữ nhỏ quanh khối, dòng IPHONE 18 PRO MAX và chữ trên nút là chữ cố định của mẫu. Trên web, ảnh nhường chỗ cho mô hình 3D khi tải xong.",
            "duo" => "Phần soạn: tiêu đề và mô tả; nút mở sản phẩm liên kết. Dòng IPHONE DUO và chữ trên nút cố định theo mẫu. Trên web, ảnh nhường chỗ cho mô hình 3D mở/gập khi tải xong.",
            "collection" => "Phần soạn: tiêu đề và mô tả. Nhóm sản phẩm, bốn sản phẩm đầu và hai thẻ Thu cũ, Care lấy từ danh mục và mẫu khối. Khối này không dùng ảnh đại diện, mô hình 3D hay màu.",
            _ => $"Khối Lợi ích chỉ hiện ba lợi ích cố định. Tiêu đề soạn ở đây chỉ dành cho trình đọc màn hình (“{block.Text("title", languageTabs.Selected)}”), mô tả không hiện trên web."
        };
        if (draft is null && removed.Block is not null) changes.Set("Khác trang khách đang xem", $"Bản nháp đã bỏ khối này. Khách vẫn thấy nó ở vị trí {removed.Index + 1:00} cho tới lần xuất bản sau.", []);
        else if (state is null) changes.Set("", "", []);
        else if (!comparison.LiveKnown) changes.Set("Khác trang khách đang xem", "Chưa đọc được trang khách đang xem (/api/landing). Bấm Làm mới để thử lại.", []);
        else if (state.IsNew) changes.Set("Khác trang khách đang xem", "Khối mới. Khách chưa thấy khối này.", []);
        else changes.Set("Khác trang khách đang xem", state.Changes.Count == 0 && !state.Moved ? "Khối này giống hệt trên trang khách đang xem." : state.Moved ? $"Đổi chỗ: khách đang thấy khối này ở vị trí {state.LiveIndex + 1:00}, bản nháp đặt ở {state.Index + 1:00}." : "", state.Changes);
        ArrangePreview();
    }

    // ---------------------------------------------------------------- editing

    private IEnumerable<Control> Inputs() => fields.Select(f => f.Input);
    private bool IsDirty() { SaveSelected(); return canEdit && savedSectionsJson.Length > 0 && JsonSerializer.Serialize(sections, ApiClient.Json) != savedSectionsJson; }
    private void SaveSelected()
    {
        if (syncing || !canEdit || selectedIndex < 0 || selectedIndex >= sections.Count) return;
        var s = sections[selectedIndex]; s.Type = Ui.Selected(type); s.ProductSlug = Ui.Selected(product); s.Title = new(titleVi.Text, titleEn.Text); s.Subtitle = new(subtitleVi.Text, subtitleEn.Text);
        s.Poster = Ui.Selected(poster); s.Model = Ui.Selected(model); s.Preset = Ui.Selected(preset); s.Colors = colors.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        s.Camera = camera.Value; s.Tilt = tilt.Value; s.Light = light.Value; s.Speed = speed.Value; s.Fold = fold.Value;
    }
    private void EditorChanged(object? sender, EventArgs e)
    {
        if (syncing || !canEdit) return; SaveSelected();
        if (validationProblem is { } problem && problem.SectionId == SelectedSectionId && ReferenceEquals(sender, problem.Field)) validationProblem = null;
        var kindChanged = ReferenceEquals(sender, type);
        Recompare(); ApplyFieldErrors(); UpdateHeading(); if (kindChanged || ReferenceEquals(sender, colors)) ArrangeEditor(); ShowPreview();
        if (!busy && !previewBusy) ShowEditStatus();
    }
    private void ShowEditStatus()
    {
        Status.ForeColor = validationProblem is null ? Ui.Muted : Ui.Danger;
        Status.Text = validationProblem is { } problem ? $"Khối {sections.FindIndex(x => x.Id == problem.SectionId) + 1} · {problem.Message}" : IsDirty() ? "Có thay đổi chưa lưu · Ctrl+S để lưu nháp." : "Không có thay đổi chưa lưu · Lưu nháp không đổi trang khách xem.";
    }
    private void ApplyFieldErrors()
    {
        foreach (var f in fields)
        {
            var message = validationProblem is { } problem && problem.SectionId == SelectedSectionId && ReferenceEquals(problem.Field, f.Input) ? problem.Message : "";
            if (f.Error.Text != message) { f.Error.Text = message; f.Input.AccessibleDescription = message; }
        }
        ArrangeEditor();
    }
    private void Add()
    {
        if (!canEdit || busy || needsReload) return; if (sections.Count >= 20) { Status.Text = "Trang chủ có tối đa 20 khối."; return; }
        SaveSelected(); var at = selectedIndex >= 0 ? selectedIndex + 1 : sections.Count;
        var block = new LandingSection { Id = Guid.NewGuid().ToString(), Type = "collection", Title = new("Khám phá sản phẩm", "Explore the product"), Subtitle = new("Thiết kế cho trải nghiệm của bạn.", "Designed for your everyday."), Poster = "/media/phone-burgundy.svg", Model = "procedural:phone", Colors = ["#5b2333"] };
        sections.Insert(at, block); selectedIndex = -1; selectedKey = block.Id; Recompare(); ShowSelected(); if (mode == "stacked") paneTabs.Select("edit"); titleVi.Focus(); titleVi.SelectAll(); ShowEditStatus();
    }
    private void PutBack(LandingSection block, int index)
    {
        if (!canEdit || busy || needsReload || sections.Count >= 20) return;
        SaveSelected(); var copy = block.Copy(); sections.Insert(Math.Clamp(index, 0, sections.Count), copy); selectedIndex = -1; selectedKey = copy.Id; Recompare(); ShowSelected(); ShowEditStatus();
    }
    private void Remove()
    {
        if (!canEdit || busy || needsReload || selectedIndex < 0 || sections.Count <= 1) return;
        if (MessageBox.Show(this, $"Xóa khối {selectedIndex + 1:00} · {LandingText.Title(sections[selectedIndex])} khỏi bản nháp? Khách vẫn thấy khối này cho tới khi xuất bản.", "Xóa khối", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var next = selectedIndex; if (validationProblem?.SectionId == SelectedSectionId) validationProblem = null;
        sections.RemoveAt(selectedIndex); selectedIndex = -1; selectedKey = sections[Math.Min(next, sections.Count - 1)].Id; Recompare(); ShowSelected(); ShowEditStatus();
    }
    private void MoveSection(int direction)
    {
        if (!canEdit || busy || needsReload) return; SaveSelected(); var next = selectedIndex + direction;
        if (selectedIndex < 0 || next < 0 || next >= sections.Count) return;
        (sections[selectedIndex], sections[next]) = (sections[next], sections[selectedIndex]); selectedIndex = -1; Recompare(); ShowSelected(); ShowEditStatus();
        (direction < 0 ? up : down).Focus();
    }
    private void PaintSwatches(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(swatches.BackColor); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; var d = swatches.S(22); var x = 0;
        foreach (var value in colors.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Take(8))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$")) continue;
            using var fill = new SolidBrush(ColorTranslator.FromHtml(value)); using var edge = new Pen(Ui.Line); var box = new Rectangle(x, (swatches.Height - d) / 2, d, d); g.FillEllipse(fill, box); g.DrawEllipse(edge, box); x += d + swatches.S(6);
        }
    }

    // ---------------------------------------------------------------- checks before sending (the server's own rules)

    private bool ValidateDraft()
    {
        validationProblem = null;
        for (var i = 0; i < sections.Count; i++)
        {
            var s = sections[i]; Control? invalid = null; string message = "";
            foreach (var item in new[] { (titleVi, s.Title.Vi, "tiêu đề tiếng Việt"), (subtitleVi, s.Subtitle.Vi, "mô tả tiếng Việt"), (titleEn, s.Title.En, "tiêu đề tiếng Anh"), (subtitleEn, s.Subtitle.En, "mô tả tiếng Anh") })
                if (string.IsNullOrWhiteSpace(item.Item2) || item.Item2.Trim().Length > 500) { invalid = item.Item1; message = $"Nhập {item.Item3} từ 1 đến 500 ký tự."; break; }
            if (invalid is null && s.Type is "hero" or "duo" && string.IsNullOrWhiteSpace(s.ProductSlug)) { invalid = product; message = "Chọn sản phẩm cho khối Hero / Duo."; }
            if (invalid is null && string.IsNullOrWhiteSpace(s.Poster)) { invalid = poster; message = "Chọn ảnh đại diện cho khối nội dung."; }
            if (invalid is null && string.IsNullOrWhiteSpace(s.Model)) { invalid = model; message = "Chọn mô hình 3D cho khối nội dung."; }
            if (invalid is null && (s.Colors.Count is < 1 or > 8 || s.Colors.Any(c => !System.Text.RegularExpressions.Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$")))) { invalid = colors; message = "Nhập từ 1 đến 8 mã màu dạng #RRGGBB."; }
            if (invalid is null && s.Type == "duo" && s.Model is "procedural:phone" or "v003:iphone-18-pro-max") { invalid = model; message = "Khối Duo cần mô hình 3D hỗ trợ mở/gập."; }
            if (invalid is null && libraryModels.TryGetValue(s.Model, out var facts) && !facts.Fold && (s.Type == "duo" || s.Preset == "fold")) { invalid = s.Type == "duo" ? model : preset; message = "Mô hình thư viện này không có bản lề (node Hinge) nên không mở/gập được. Chọn mô hình có ghi “mở/gập”."; }
            if (invalid is null && libraryModels.TryGetValue(s.Model, out facts) && !facts.Color && s.Colors.Count > 1) { invalid = colors; message = "Mô hình thư viện này không có vật liệu BodyColorable nên chỉ dùng được một màu."; }
            if (invalid is null && s.Preset == "fold" && s.Model is "procedural:phone" or "v003:iphone-18-pro-max") { invalid = preset; message = "Mẫu mở/gập cần mô hình Duo. Chọn Nghiêng nhẹ hoặc Xoay cho điện thoại thường."; }
            if (invalid is null && s.Type is "hero" or "duo" && s.Model is "v003:iphone-18-pro-max" or "v003:iphone-duo" && s.ProductSlug != s.Model[5..]) { invalid = product; message = "Sản phẩm liên kết phải khớp mô hình 3D v003 đã chọn."; }
            if (invalid is null) continue;
            validationProblem = new FieldProblem(s.Id, invalid, message); selectedKey = s.Id; Recompare(); ShowSelected();
            RevealField(invalid); Status.Text = $"Khối {i + 1} · {message}"; Status.ForeColor = Ui.Danger; return false;
        }
        Recompare(); ApplyFieldErrors(); return true;
    }
    private void RevealField(Control field)
    {
        if (!byInput.TryGetValue(field, out var f) || selectedIndex < 0) return;
        if (mode == "stacked") paneTabs.Select("edit");
        var block = sections[selectedIndex]; var scene = f.Key is "productSlug" or "poster" or "model" or "preset"; var advanced = f.Key is "colors" or "camera" or "tilt" or "light" or "speed" or "fold";
        if ((scene || advanced) && !block.ShowsScene && !sceneFold.Open) { sceneFold.Open = true; ArrangeEditor(); }
        if (advanced && block.ShowsScene && !advancedFold.Open) { advancedFold.Open = true; ArrangeEditor(); }
        editorScroll.Reveal(f.Frame); field.Focus();
    }

    // ---------------------------------------------------------------- writing

    private async Task<bool> SendAsync(string command, LandingVersion? version = null)
    {
        if (busy || previewBusy || needsReload || savedSectionsJson.Length == 0 || !canEdit) return false; SaveSelected();
        if (command != "restore_landing" && !ValidateDraft()) return false;
        if (command is "publish_landing" or "restore_landing" && IsDirty()) { Status.Text = "Có thay đổi chưa lưu. Lưu nháp trước khi xuất bản hoặc khôi phục."; Status.ForeColor = Ui.Danger; saveButton.Focus(); return false; }
        if (command == "restore_landing" && version is null) return false;
        if (command == "publish_landing" && !ConfirmPublish()) return false;
        object input = command switch { "save_landing" => new { pageSlug = "home", revision, sections }, "restore_landing" => new { pageSlug = "home", revision, versionId = version!.Id }, _ => new { pageSlug = "home", revision } };
        var button = command == "save_landing" ? saveButton : publishButton; var message = command == "save_landing" ? "Đang lưu nháp…" : command == "publish_landing" ? "Đang xuất bản…" : "Đang khôi phục…";
        busy = true; activeWriteButton = command == "restore_landing" ? null : button; using var feedback = command == "restore_landing" ? null : Ui.Busy(button, message); UpdateEnabled(); Status.Text = message; Status.ForeColor = Ui.Muted; var confirmed = false;
        try
        {
            // Leaving a view does not cancel a committed write. Keep the same pending key until confirmation.
            var result = await Api.CommandAsync(command, input, keys.For(command, input)); keys.Succeeded(command, input); confirmed = true; if (IsDisposed || Disposing) return true;
            if (result.TryGetProperty("revision", out var r)) revision = r.GetInt32();
            if (command == "save_landing")
            {
                savedSectionsJson = JsonSerializer.Serialize(sections, ApiClient.Json); savedAt = DateTimeOffset.UtcNow; Recompare(); UpdateHeading(); ShowPreview();
                Status.Text = $"Đã lưu bản nháp r{revision}. Trang khách xem chưa đổi" + (comparison.LiveKnown && !comparison.Same ? " · Xuất bản khi sẵn sàng." : ".");
            }
            else
            {
                needsReload = true;
                var data = await Api.GetAsync<JsonElement>("api/admin/landing", lifetime.Token); var published = await Kit.Optional(async () => (object)await Api.GetAsync<JsonElement>("api/landing", lifetime.Token));
                if (IsDisposed || Disposing) return true;
                Apply(data, published as JsonElement?, selectedKey);
                Status.Text = command == "publish_landing" ? $"Đã xuất bản phiên bản {liveVersion}. Khách thấy trang mới ngay." : $"Đã khôi phục phiên bản {version!.Number} thành phiên bản {liveVersion} cho cả trang. Bản nháp cũng về đúng bản này.";
            }
            return true;
        }
        catch (Exception ex) { if (!IsDisposed && !Disposing) { Status.Text = confirmed ? "Lệnh đã được dịch vụ xác nhận, nhưng chưa tải được dữ liệu mới. Chọn Làm mới để đối chiếu; không gửi lại lệnh." : Ui.Error(ex) + " Dữ liệu đang nhập được giữ lại."; Status.ForeColor = Ui.Danger; } return false; }
        finally { busy = false; activeWriteButton = null; UpdateEnabled(); }
    }
    /// <summary>Before publishing: the version it becomes and, block by block, what customers will see change.</summary>
    internal string PublishSummary()
    {
        var lines = new List<string> { $"Bản nháp r{revision} sẽ thành phiên bản {Math.Max(liveVersion, versions.Select(v => v.Number).DefaultIfEmpty(0).Max()) + 1}. Khách thấy ngay trên trang chủ, cả tiếng Việt và tiếng Anh.", "" };
        if (!comparison.LiveKnown) lines.Add("Chưa đọc được trang khách đang xem nên không liệt kê được thay đổi.");
        else if (comparison.Same) lines.Add("Bản nháp giống hệt trang khách đang xem.");
        foreach (var b in comparison.Blocks.Where(b => b.Differs))
        {
            lines.Add($"{b.Index + 1:00} · {LandingText.Title(b.Block)}" + (b.IsNew ? " — khối mới" : b.Moved ? $" — từ vị trí {b.LiveIndex + 1:00}" : ""));
            foreach (var c in b.Changes) lines.Add($"    {c.Label}: {Short(c.Live)} → {Short(c.Draft)}");
        }
        foreach (var (block, index) in comparison.Removed) lines.Add($"Bỏ khối {index + 1:00} · {LandingText.Title(block)}");
        return string.Join(Environment.NewLine, lines);
        static string Short(string value) { var v = value.ReplaceLineEndings(" ").Trim(); return v.Length == 0 ? "(trống)" : v.Length > 90 ? v[..88] + "…" : v; }
    }
    private bool ConfirmPublish()
    {
        using var dialog = new Form { Text = "Xuất bản trang chủ", StartPosition = FormStartPosition.CenterParent, Size = new Size(760, 520), MinimumSize = new Size(520, 360), MaximizeBox = false, MinimizeBox = false };
        var text = new TextBox { Name = "publishSummary", Text = PublishSummary(), Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Ui.Surface, ScrollBars = ScrollBars.Vertical, AccessibleName = "Những gì khách sẽ thấy đổi" };
        var box = new Panel { Padding = new Padding(16), BackColor = Ui.Surface }; text.Dock = DockStyle.Fill; box.Controls.Add(text);
        var next = Math.Max(liveVersion, versions.Select(v => v.Number).DefaultIfEmpty(0).Max()) + 1;
        var ok = Ui.Button($"Xuất bản phiên bản {next}", (_, _) => { dialog.DialogResult = DialogResult.OK; dialog.Close(); }, true); ok.Name = "publishConfirm";
        var cancel = Ui.Button("Hủy", (_, _) => { dialog.DialogResult = DialogResult.Cancel; dialog.Close(); });
        dialog.Controls.Add(Ui.DialogLayout(Ui.PageHeader("Khách sẽ thấy những thay đổi này", comparison.LiveKnown && !comparison.Same ? comparison.Summary() : ""), box, ok, cancel)); dialog.CancelButton = cancel; Ui.Prepare(dialog);
        return dialog.ShowDialog(FindForm()) == DialogResult.OK;
    }
    private async Task PreviewAsync(string viewport)
    {
        if (busy || previewBusy || needsReload || savedSectionsJson.Length == 0) return; if (IsDirty()) { Status.Text = "Lưu nháp trước khi mở xem trước trên web của bản này."; Status.ForeColor = Ui.Danger; saveButton.Focus(); return; }
        var requestedRevision = revision; previewBusy = true; using var feedback = Ui.Busy(previewWeb, "Đang mở…"); UpdateEnabled(); Status.Text = "Đang mở bản nháp đã lưu trên web…"; Status.ForeColor = Ui.Muted;
        try
        {
            var input = new { revision = requestedRevision, viewport }; var result = await Api.CommandAsync("preview_landing", input, keys.For("preview_landing", input)); keys.Succeeded("preview_landing", input); if (IsDisposed || Disposing) return;
            var url = Ui.Text(result, "url"); if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) throw new InvalidOperationException("Dịch vụ chưa trả địa chỉ xem trước hợp lệ.");
            Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true }); Status.Text = $"Đã mở bản nháp r{requestedRevision} trên web · {(viewport == "mobile" ? "điện thoại" : "laptop")} · phiên xem có hạn 10 phút.";
        }
        catch (Exception ex) { if (!IsDisposed && !Disposing) { Status.Text = Ui.Error(ex); Status.ForeColor = Ui.Danger; } }
        finally { previewBusy = false; UpdateEnabled(); }
    }

    // ---------------------------------------------------------------- history (the whole page)

    /// <summary>
    /// The page's published versions. Picking one reads its blocks (D125) and shows them against the page customers see now;
    /// restoring republishes it for every block and replaces the draft as well.
    /// </summary>
    internal Form CreateHistory()
    {
        var dialog = new Form { Name = "landingHistoryDialog", Text = "Lịch sử xuất bản trang chủ", StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
        // Sized in logical units: the list and the picked version side by side at 125 %; FitWindow still clamps it to a small screen.
        var k = DeviceDpi / 96f; dialog.Size = new Size((int)(1040 * k), (int)(780 * k)); dialog.MinimumSize = new Size((int)(560 * k), (int)(520 * k));
        var list = new VersionList("landingHistory"); list.Fill(versions);
        // The list always shows its first row chosen; restoring waits for a version the reader picked (mouse, arrows or Enter).
        var picked = false;
        var intro = new Notice("landingHistoryIntro"); intro.Show("Chọn một phiên bản để xem các khối của nó và chỗ khác trang khách đang xem. Khôi phục áp dụng cho cả trang: mọi khối trở về đúng như phiên bản đã chọn, trang khách xem đổi ngay (thành một phiên bản mới), và bản nháp cũng được thay bằng bản đó. Các phiên bản cũ vẫn giữ.", Tone.Info);
        var impact = Kit.Text("", Kit.Small, Ui.Ink); impact.Name = "landingRestoreImpact"; impact.AutoEllipsis = false; impact.TextAlign = ContentAlignment.TopLeft;
        var empty = new EmptyPanel("landingHistoryEmpty"); empty.Set("Chưa xuất bản lần nào", "Phiên bản đầu tiên xuất hiện ở đây sau khi bản nháp được xuất bản.");
        var detail = new VersionDetail(); var frame = new Panel { Name = "landingVersionFrame", BackColor = Ui.Surface }; frame.Controls.Add(detail);
        frame.Layout += (_, _) => { var pad = frame.S(16); detail.SetBounds(pad, pad, Math.Max(0, frame.ClientSize.Width - pad * 2), Math.Max(0, frame.ClientSize.Height - pad * 2)); };
        detail.ShowMessage("Chưa chọn phiên bản", "Chọn một phiên bản bên cạnh để xem các khối của nó và so với trang khách đang xem.");
        var read = new Dictionary<string, List<LandingSection>>();
        var restore = Ui.Button("Khôi phục", async (sender, _) =>
        {
            if (!picked || list.Current is not { } v) return; var button = (Button)sender!; using var wait = Ui.Busy(button, "Đang khôi phục…"); list.Enabled = false;
            if (await SendAsync("restore_landing", v)) { dialog.DialogResult = DialogResult.OK; dialog.Close(); } else { impact.Text = Status.Text; impact.ForeColor = Ui.Danger; list.Enabled = true; }
        }, true);
        restore.Name = "restoreLanding"; restore.Visible = canEdit; restore.Enabled = false;
        var close = Ui.Button("Đóng", (_, _) => dialog.Close()); close.Name = "landingHistoryClose";
        var body = new Panel { BackColor = Ui.Paper }; body.Controls.AddRange([intro, list, empty, frame, impact]);
        void Explain()
        {
            var v = picked ? list.Current : null; var dirty = IsDirty();
            restore.Text = v is null ? "Khôi phục" : $"Khôi phục phiên bản {v.Number} cho cả trang"; restore.Enabled = canEdit && v is not null && !dirty && !busy && !needsReload;
            impact.ForeColor = dirty ? Ui.Danger : Ui.Ink;
            impact.Text = !canEdit ? "Chủ cửa hàng chỉ xem lịch sử. Nhân viên nội dung khôi phục khi cần." : v is null ? "Chọn một phiên bản để xem khôi phục sẽ làm gì với trang." : dirty ? "Có thay đổi chưa lưu trong bản nháp. Lưu hoặc bỏ thay đổi trước khi khôi phục."
                : (v.Live ? $"Phiên bản {v.Number} là trang khách đang xem. Khôi phục sẽ tạo một phiên bản mới giống hệt và đưa bản nháp về đúng trang này." : $"Phiên bản {v.Number} ({Kit.Moment(v.At)}, {v.By}) sẽ thay trang khách đang xem (phiên bản {liveVersion}).")
                  + (comparison.LiveKnown && !comparison.Same ? $" Bản nháp r{revision} đang khác trang khách xem ({comparison.Summary()}); những thay đổi này sẽ mất." : "");
            body.PerformLayout(); // the explanation can grow to two or three lines
        }
        void Present(LandingVersion v, List<LandingSection> blocks)
        {
            var compared = LandingText.Compare(blocks, live, Describe);
            var note = !compared.LiveKnown ? "Chưa đọc được trang khách đang xem nên chưa so được."
                : v.Live && compared.Same ? "Đây là trang khách đang xem."
                : compared.Same ? $"Giống hệt trang khách đang xem (phiên bản {liveVersion})."
                : $"So với trang khách đang xem (phiên bản {liveVersion}): {compared.Summary()}.";
            detail.ShowVersion($"Phiên bản {v.Number} · {Kit.Moment(v.At)} · {v.By}", note, blocks, compared,
                path => { var image = art.Get(path); return (image, image is not null ? "" : art.Loading(path) ? "Đang tải ảnh…" : "Không tải được ảnh đại diện"); }, categoryNames);
        }
        async Task ShowPickedAsync()
        {
            if (!picked || list.Current is not { } v) return;
            if (read.TryGetValue(v.Id, out var known)) { Present(v, known); return; }
            detail.ShowMessage($"Phiên bản {v.Number}", "Đang đọc các khối của phiên bản này…");
            try
            {
                var data = await Api.GetAsync<JsonElement>("api/admin/landing/versions/" + Uri.EscapeDataString(v.Id), lifetime.Token);
                var blocks = data.TryGetProperty("sections", out var s) ? LandingSection.Read(s) : []; read[v.Id] = blocks;
                if (dialog.IsDisposed || list.Current?.Id != v.Id) return;
                Present(v, blocks);
            }
            catch (Exception ex) when (ex is ApiException or HttpRequestException or OperationCanceledException or JsonException)
            {
                if (dialog.IsDisposed || list.Current?.Id != v.Id) return;
                // An API from before D125 has no such route: the list and the restore still work, only the preview is missing.
                detail.ShowMessage($"Phiên bản {v.Number}", ex is ApiException { Code: "HTTP_404" }
                    ? "API đang chạy chưa đọc được nội dung phiên bản cũ. Cập nhật API để xem trước; khôi phục vẫn dùng được."
                    : "Không đọc được phiên bản này: " + Ui.Error(ex));
            }
        }
        void Pick() { picked = true; Explain(); _ = ShowPickedAsync(); }
        list.Picked += _ => Pick();
        // Enter or a double-click on the row already shown chosen also counts as a pick; it never restores by itself.
        list.Opened += _ => Pick();
        void Arrived() { if (!dialog.IsDisposed && dialog.IsHandleCreated) dialog.BeginInvoke(detail.Redraw); }
        art.Arrived += Arrived; dialog.FormClosed += (_, _) => art.Arrived -= Arrived;
        body.Layout += (_, _) =>
        {
            var w = body.ClientSize.Width; var ih = intro.Measure(w); intro.SetBounds(0, 0, w, ih); var y = ih + body.S(12);
            using var g = body.CreateGraphics(); var mh = TextRenderer.MeasureText(g, impact.Text, impact.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + body.S(4);
            var h = Math.Max(body.S(160), body.ClientSize.Height - y - mh - body.S(12)); var gap = body.S(16);
            if (body.Logical(w) >= 780)
            {
                // Side by side: the versions on the left, the picked one on the right.
                var lw = body.S(290); list.SetBounds(0, y, lw, h); empty.SetBounds(0, y, w, h); frame.SetBounds(lw + gap, y, w - lw - gap, h);
            }
            else
            {
                var lh = Math.Min(body.S(190), h / 3); list.SetBounds(0, y, w, lh); empty.SetBounds(0, y, w, h); frame.SetBounds(0, y + lh + body.S(10), w, Math.Max(body.S(80), h - lh - body.S(10)));
            }
            impact.SetBounds(0, y + h + body.S(12), w, mh);
            list.Visible = frame.Visible = versions.Count > 0; empty.Visible = versions.Count == 0;
        };
        dialog.Controls.Add(Ui.DialogLayout(Ui.PageHeader("Lịch sử xuất bản", $"{versions.Count} phiên bản · khách đang xem phiên bản {liveVersion}"), body, canEdit ? new Control[] { restore, close } : new Control[] { close }));
        dialog.CancelButton = close; dialog.FormClosing += (_, e) => { if (busy) e.Cancel = true; }; Ui.Prepare(dialog);
        Explain(); dialog.Shown += (_, _) => list.Focus();
        return dialog;
    }
    private void OpenHistory()
    {
        if (savedSectionsJson.Length == 0 || busy) return; SaveSelected();
        using var dialog = CreateHistory(); dialog.ShowDialog(FindForm());
    }

    // ---------------------------------------------------------------- state of the commands

    private void UpdateEnabled()
    {
        if (IsDisposed || Disposing) return;
        var ready = savedSectionsJson.Length > 0; var editable = canEdit && ready && !busy && !needsReload;
        saveButton.Enabled = editable && !previewBusy || busy && ReferenceEquals(saveButton, activeWriteButton);
        // Nothing to publish when the saved draft is the page customers already see (D-row): the version line says so.
        publishButton.Enabled = editable && !previewBusy && (IsDirty() || !comparison.LiveKnown || !comparison.Same) || busy && ReferenceEquals(publishButton, activeWriteButton);
        up.Enabled = editable && selectedIndex > 0; down.Enabled = editable && selectedIndex >= 0 && selectedIndex < sections.Count - 1; add.Enabled = editable && sections.Count < 20; remove.Enabled = editable && selectedIndex >= 0 && sections.Count > 1;
        blockMenu.Enabled = editable; defaults.Enabled = editable && selectedIndex >= 0;
        foreach (var c in Inputs()) { if (c is TextBox t) t.ReadOnly = !editable; else c.Enabled = editable; }
        outline.Enabled = sectionPicker.Enabled = !busy; historyButton.Enabled = ready && !busy; refreshButton.Enabled = !busy && !previewBusy; previewWeb.Enabled = ready && !busy && !needsReload;
    }

    // ---------------------------------------------------------------- layout

    protected override void Arrange(Rectangle area)
    {
        var w = this.Logical(area.Width); var gap = this.S(14);
        mode = w >= 1140 ? "wide" : w >= 840 ? "medium" : "stacked";
        // The header's buttons were placed before Arrange runs: a change in what shows waits for the next layout.
        // Own flag: Visible reads false while the page is out of sight, which would ask for layouts forever.
        if (refreshShown != w >= 860) { refreshShown = w >= 860; refreshButton.Visible = refreshShown; BeginInvoke(Rearrange); }
        previewCard.Title = this.Logical(Height) < 700 ? "" : "Xem trước";
        var stripH = this.S(Compact ? 50 : 56); strip.SetBounds(area.Left, area.Top, area.Width, stripH); var top = area.Top + stripH + this.S(12);
        outlineCard.Visible = mode == "wide"; pickerFrame.Visible = mode != "wide"; blockMenu.Visible = canEdit && mode != "wide"; paneTabs.Visible = mode == "stacked";
        if (mode != "wide")
        {
            var menu = blockMenu.Visible ? Kit.Fit(blockMenu) : Size.Empty; var tabs = paneTabs.Visible ? paneTabs.PreferredWidth : 0;
            var pw = Math.Min(this.S(460), area.Width - (menu.Width > 0 ? menu.Width + this.S(8) : 0) - (tabs > 0 ? tabs + this.S(16) : 0));
            pickerFrame.SetBounds(area.Left, top, Math.Max(this.S(160), pw), this.S(42));
            if (menu.Width > 0) blockMenu.SetBounds(pickerFrame.Right + this.S(8), top + (this.S(42) - menu.Height) / 2, menu.Width, menu.Height);
            if (tabs > 0) paneTabs.SetBounds(area.Right - tabs, top + this.S(3), tabs, this.S(36));
            top += this.S(54);
        }
        var height = Math.Max(this.S(120), area.Bottom - top);
        if (mode == "wide")
        {
            var left = this.S(244); var right = Math.Clamp((int)(area.Width * .31), this.S(350), this.S(470));
            outlineCard.SetBounds(area.Left, top, left, height);
            editorCard.SetBounds(area.Left + left + gap, top, area.Width - left - right - gap * 2, height);
            previewCard.SetBounds(area.Right - right, top, right, height);
            editorCard.Visible = previewCard.Visible = true;
        }
        else if (mode == "medium")
        {
            var right = Math.Clamp((int)(area.Width * .4), this.S(320), this.S(440));
            editorCard.SetBounds(area.Left, top, area.Width - right - gap, height); previewCard.SetBounds(area.Right - right, top, right, height);
            editorCard.Visible = previewCard.Visible = true;
        }
        else
        {
            var editing = paneTabs.Selected != "preview"; editorCard.Visible = editing; previewCard.Visible = !editing;
            editorCard.SetBounds(area.Left, top, area.Width, height); previewCard.SetBounds(area.Left, top, area.Width, height);
        }
        ArrangeEditor(); ArrangePreview();
    }
    private void ArrangeOutline()
    {
        var w = outlineBody.ClientSize.Width; var h = outlineBody.ClientSize.Height; var pad = this.S(8);
        if (!canEdit) { outline.SetBounds(0, 0, w, h); return; }
        var bh = this.S(36); var half = (w - pad * 3) / 2; var bottom = h - pad;
        add.SetBounds(pad, bottom - bh, half, bh); remove.SetBounds(pad * 2 + half, bottom - bh, half, bh);
        up.SetBounds(pad, bottom - bh * 2 - pad, half, bh); down.SetBounds(pad * 2 + half, bottom - bh * 2 - pad, half, bh);
        outline.SetBounds(0, 0, w, Math.Max(this.S(60), bottom - bh * 2 - pad * 3));
    }
    private void ArrangeEditor()
    {
        if (editorScroll.Body is not { } body || editorScroll.Width < 40) return;
        var pad = this.S(20); var w = editorScroll.BodyWidth - pad * 2 - this.S(6); if (w < this.S(120)) return;
        using var g = editorScroll.CreateGraphics();
        var y = this.S(14); var removedShown = selectedIndex < 0 && selectedKey.StartsWith("removed:", StringComparison.Ordinal);
        var tagW = blockTag.Measure(); blockTag.Visible = tagW > 0 && !removedShown; blockHeading.Visible = mode == "wide" || removedShown;
        if (blockHeading.Visible)
        {
            blockHeading.SetBounds(pad - this.S(2), y, Math.Max(this.S(60), w - (blockTag.Visible ? tagW + this.S(10) : 0)), this.S(32));
            if (blockTag.Visible) blockTag.SetBounds(pad + w - tagW, y + this.S(4), tagW, this.S(26));
            y += this.S(42);
        }
        // Without the heading the state tag sits beside the kind of block.
        else if (blockTag.Visible) blockTag.SetBounds(pad + w - tagW, y + this.S(30), tagW, this.S(26));
        var block = selectedIndex >= 0 ? sections[selectedIndex] : null;
        foreach (var f in fields) f.Show(false);
        foreach (var c in new Control[] { textHead, textNote, viHead, enHead, sceneHead, sceneFold, advancedFold, swatches, defaults }) c.Visible = false;
        removedPanel.Visible = removedShown;
        if (removedShown) { removedPanel.SetBounds(pad, y, w, this.S(200)); editorScroll.SetHeight(y + this.S(220)); return; }
        if (block is null) { editorScroll.SetHeight(y); return; }
        var kind = ByKey("type"); y = Place(g, kind, pad, y, Math.Min(w - (blockHeading.Visible ? 0 : tagW + this.S(16)), this.S(340))) + this.S(8);
        // The words, Vietnamese beside English: the two have to say the same thing, and both are required.
        textHead.Visible = true; textHead.SetBounds(pad, y, w, this.S(26)); y += this.S(30);
        textNote.Text = block.Type == "benefits" ? "Khối Lợi ích không hiện tiêu đề và mô tả trên web: tiêu đề chỉ đọc cho trình đọc màn hình. Server vẫn cần đủ hai ngôn ngữ." : "";
        if (textNote.Text.Length > 0) { var nh = TextRenderer.MeasureText(g, textNote.Text, textNote.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height; textNote.Visible = true; textNote.SetBounds(pad, y, w, nh + this.S(2)); y += nh + this.S(8); }
        var two = w >= this.S(460); var colW = two ? (w - this.S(18)) / 2 : w;
        if (two)
        {
            viHead.Visible = enHead.Visible = true; viHead.SetBounds(pad, y, colW, this.S(22)); enHead.SetBounds(pad + colW + this.S(18), y, colW, this.S(22)); y += this.S(26);
            foreach (var row in new[] { ("titleVi", "titleEn"), ("subtitleVi", "subtitleEn") })
            {
                var a = Place(g, ByKey(row.Item1), pad, y, colW); var b = Place(g, ByKey(row.Item2), pad + colW + this.S(18), y, colW); y = Math.Max(a, b);
            }
        }
        else
        {
            viHead.Visible = true; viHead.SetBounds(pad, y, w, this.S(22)); y += this.S(26); y = Place(g, ByKey("titleVi"), pad, y, w); y = Place(g, ByKey("subtitleVi"), pad, y, w);
            enHead.Visible = true; enHead.SetBounds(pad, y, w, this.S(22)); y += this.S(26); y = Place(g, ByKey("titleEn"), pad, y, w); y = Place(g, ByKey("subtitleEn"), pad, y, w);
        }
        y += this.S(6);
        var sceneKeys = new[] { "productSlug", "preset", "poster", "model" };
        if (block.ShowsScene)
        {
            sceneHead.Visible = true; sceneHead.SetBounds(pad, y, w, this.S(26)); y += this.S(30);
            y = Grid(g, sceneKeys, pad, y, w, w >= this.S(520) ? 2 : 1);
            advancedFold.Visible = true; advancedFold.SetBounds(pad, y, w, this.S(40)); y += this.S(48);
            if (advancedFold.Open) y = Advanced(g, pad, y, w);
        }
        else
        {
            sceneFold.Detail = "không hiện với khối " + LandingText.Kind(block.Type);
            sceneFold.Visible = true; sceneFold.SetBounds(pad, y, w, this.S(40)); y += this.S(48);
            if (sceneFold.Open) { y = Grid(g, sceneKeys, pad, y, w, w >= this.S(520) ? 2 : 1); y = Advanced(g, pad, y, w); }
        }
        editorScroll.SetHeight(y + this.S(16));
    }
    private EditField ByKey(string key) => fields.First(f => f.Key == key);
    private int Grid(Graphics g, string[] keys, int x, int y, int w, int columns)
    {
        var gap = this.S(18); var colW = (w - gap * (columns - 1)) / columns;
        for (var i = 0; i < keys.Length; i += columns)
        {
            var bottom = y; for (var c = 0; c < columns && i + c < keys.Length; c++) bottom = Math.Max(bottom, Place(g, ByKey(keys[i + c]), x + c * (colW + gap), y, colW)); y = bottom;
        }
        return y;
    }
    private int Advanced(Graphics g, int x, int y, int w)
    {
        var colorField = ByKey("colors"); var sw = this.S(8 * 28);
        var end = Place(g, colorField, x, y, Math.Max(this.S(160), w - sw - this.S(12)));
        swatches.Visible = true; swatches.SetBounds(colorField.Frame.Right + this.S(12), colorField.Frame.Top, Math.Max(0, x + w - colorField.Frame.Right - this.S(12)), colorField.Frame.Height); swatches.Invalidate();
        y = Grid(g, ["camera", "tilt", "light", "speed", "fold"], x, end, w, w >= this.S(560) ? 3 : 2);
        if (canEdit) { var size = Kit.Fit(defaults); defaults.Visible = true; defaults.SetBounds(x, y, size.Width, size.Height); y += size.Height + this.S(10); }
        return y;
    }
    /// <summary>Caption, input, the inline error (wrapped) and the "customers see" line; returns the bottom.</summary>
    private int Place(Graphics g, EditField f, int x, int y, int w)
    {
        f.Show(true);
        f.Caption.SetBounds(x, y, w, this.S(22)); y += this.S(24);
        var fh = f.Tall ? this.S(84) : this.S(42); f.Frame.SetBounds(x, y, w, fh); y += fh + this.S(4);
        if (f.Error.Text.Length > 0) { var eh = TextRenderer.MeasureText(g, f.Error.Text, f.Error.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height; f.Error.SetBounds(x, y, w, eh + this.S(2)); y += eh + this.S(4); }
        if (f.Hint.Text.Length > 0) { f.Hint.SetBounds(x, y, w, this.S(20)); y += this.S(22); }
        return y + this.S(10);
    }
    private void ArrangePreview()
    {
        if (previewScroll.Width < 40) return; var pad = this.S(16); var w = previewScroll.BodyWidth - pad * 2 - this.S(6); if (w < this.S(100)) return;
        using var g = previewScroll.CreateGraphics(); var y = this.S(4);
        // Which page (draft or live) first, then how to look at it: language and screen.
        sideTabs.SetBounds(pad, y, Math.Min(w, sideTabs.PreferredWidth), this.S(34)); y += this.S(40);
        var lw = languageTabs.PreferredWidth; var dw = deviceTabs.PreferredWidth;
        if (lw + dw + this.S(12) <= w) { languageTabs.SetBounds(pad, y, lw, this.S(34)); deviceTabs.SetBounds(pad + w - dw, y, dw, this.S(34)); y += this.S(46); }
        else { languageTabs.SetBounds(pad, y, Math.Min(w, lw), this.S(34)); y += this.S(40); deviceTabs.SetBounds(pad, y, Math.Min(w, dw), this.S(34)); y += this.S(46); }
        var ph = preview.HeightFor(w); preview.SetBounds(pad, y, w, ph); y += ph + this.S(10);
        var legendH = legend.Text.Length == 0 ? 0 : TextRenderer.MeasureText(g, legend.Text, legend.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(2);
        legend.SetBounds(pad, y, w, legendH); legend.Visible = legendH > 0; y += legendH + (legendH > 0 ? this.S(16) : 0);
        var ch = changes.Heading.Length == 0 ? 0 : changes.Measure(w); changes.SetBounds(pad, y, w, ch); changes.Visible = ch > 0; changes.Invalidate(); y += ch + this.S(12);
        previewScroll.SetHeight(y);
    }

    // ---------------------------------------------------------------- the ways in from other pages

    /// <summary>Sets the three preview choices at once (page, language, screen); for the checks and the capture tool.</summary>
    internal void Look(string side, string language, string screen) { sideTabs.Select(side, false); languageTabs.Select(language, false); deviceTabs.Select(screen, false); if (mode == "stacked") paneTabs.Select("preview", false); ShowPreview(); Rearrange(); }

    /// <summary>From module 20: the block that uses a file (or the current one) on its picture or model field.</summary>
    internal void ShowMedia(string sectionId, string field) { if (sections.Count == 0) return; if (sectionId.Length > 0 && !SelectSection(sectionId)) return; if (field is "poster" or "model") RevealField(field == "model" ? model : poster); }
    internal bool SelectSection(string id)
    {
        if (sections.All(x => x.Id != id)) { Status.Text = "Khối đã thay đổi hoặc không còn trong bản nháp. Làm mới để đối chiếu."; Status.ForeColor = Ui.Danger; return false; }
        Select(id); if (mode == "stacked") paneTabs.Select("edit"); return true;
    }

    // ---------------------------------------------------------------- leaving

    internal override bool HasPendingWrite => busy;
    internal override bool CanLeave() { if (busy) return true; return !IsDirty() || ConfirmLeave(); }
    private bool ConfirmLeave()
    {
        using var dialog = new Form { Text = "Thay đổi chưa lưu", StartPosition = FormStartPosition.CenterParent, Size = new Size(680, 310), MinimumSize = new Size(480, 240), MaximizeBox = false, MinimizeBox = false };
        var note = Ui.Label("Bản nháp đang sửa chưa được lưu. Chọn cách tiếp tục.");
        var discard = Ui.Button("Bỏ thay đổi", (_, _) => { sections = LandingSection.Read(JsonSerializer.Deserialize<JsonElement>(savedSectionsJson)); validationProblem = null; selectedIndex = -1; if (sections.All(x => x.Id != selectedKey)) selectedKey = sections.FirstOrDefault()?.Id ?? ""; Recompare(); ShowSelected(); Status.ForeColor = Ui.Muted; Status.Text = "Đã bỏ thay đổi cục bộ. Bản nháp đã lưu được giữ nguyên."; dialog.DialogResult = DialogResult.OK; dialog.Close(); });
        var stay = Ui.Button("Ở lại", (_, _) => { dialog.DialogResult = DialogResult.Cancel; dialog.Close(); });
        var save = Ui.Button("Lưu rồi tiếp tục", async (sender, _) => { if (busy) return; using var feedback = Ui.Busy((Control)sender!, "Đang lưu…"); discard.Enabled = stay.Enabled = false; if (await SendAsync("save_landing")) { dialog.DialogResult = DialogResult.OK; dialog.Close(); } else { note.Text = Status.Text; note.ForeColor = Ui.Danger; discard.Enabled = stay.Enabled = true; } }, true);
        dialog.Controls.Add(Ui.Vertical(Ui.PageHeader("Giữ lại thay đổi của bạn", $"Nội dung trang chủ · bản nháp r{revision}"), note, Ui.Bar(save, discard, stay))); dialog.CancelButton = stay; dialog.FormClosing += (_, e) => { if (busy) e.Cancel = true; }; Ui.Prepare(dialog);
        return dialog.ShowDialog(FindForm()) == DialogResult.OK;
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) { if (keyData == (Keys.Control | Keys.S) && canEdit) { _ = SendAsync("save_landing"); return true; } return base.ProcessCmdKey(ref msg, keyData); }
    protected override void Dispose(bool disposing) { if (disposing && !cleaned) { cleaned = true; lifetime.Cancel(); lifetime.Dispose(); previewMenu.Dispose(); art.Dispose(); } base.Dispose(disposing); }
}

internal sealed class CommandKeys
{
    private readonly Dictionary<string, string> pending = [];
    private static string Identity(string command, object input) => command + ":" + JsonSerializer.Serialize(input, ApiClient.Json);
    public string For(string command, object input) { var id = Identity(command, input); if (!pending.TryGetValue(id, out var key)) { key = Guid.NewGuid().ToString(); pending[id] = key; } return key; }
    public void Succeeded(string command, object input) => pending.Remove(Identity(command, input));
}
