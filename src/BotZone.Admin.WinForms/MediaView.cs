using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 20 · Ảnh &amp; tài nguyên (D87–D92). The question of the page is "which file is it, what does it look like,
/// and can I use it": the library is a contact sheet of real thumbnails, newest first by upload day, and beside it a
/// light table shows the chosen file large (a picture at fit or 100 %, a 3D model turned with the mouse), with its name,
/// size, source and licence, who uploaded it, and where the home page uses it. Content staff add a file here: it is
/// read and checked on this computer first (kind by content, size, pixels, whether the library already has it), shown,
/// and only then sent. The owner reads the same page without the upload. The server read is MediaLibrary (D87).
/// </summary>
internal sealed class MediaView : WorkspacePage
{
    internal const int PageSize = 60;
    private readonly bool content;
    private readonly Func<string, string, Task> openLanding;
    private readonly SegmentTabs kinds = new() { Name = "mediaKinds", AccessibleName = "Loại tệp" };
    private readonly SegmentTabs usage = new() { Name = "mediaUse", AccessibleName = "Nơi dùng" };
    private readonly SearchField search = new("mediaSearch", "Tìm tên tệp, nguồn, người tải");
    private readonly Button add;
    private readonly Card wallCard = new() { Name = "mediaWallCard" };
    private readonly MediaWall wall;
    private readonly EmptyPanel empty = new("mediaEmpty");
    private readonly Label more = Kit.Text("", Kit.Small, Ui.Muted), oldApi = Kit.Text("", Kit.Small, Ui.Warning);
    private readonly MediaInspector inspector;
    private readonly System.Windows.Forms.Timer typing = new() { Interval = 400 };
    private readonly Dictionary<string, MediaThumb> thumbs = [];
    private readonly Queue<MediaItem> thumbQueue = new();
    private readonly HashSet<string> queued = [];
    private readonly LinkedList<(string Id, byte[] Bytes)> recent = new();
    private int thumbWorkers;
    private List<MediaItem> items = [];
    private string kind = "", use = "", sentQuery = "";
    private int total, page = 1;
    private bool modern = true, loadingMore, stacked, detailOpen, disposing, oldShown;
    private JsonElement landing;
    private string? keep;

    internal MediaView(ApiClient api, Actor viewer, Func<string, string, Task> openLanding) : base(api, "Ảnh & tài nguyên")
    {
        content = viewer.Role == "content_staff"; this.openLanding = openLanding;
        Subtitle = content ? "Ảnh và mô hình 3D công khai của cửa hàng. Chọn một tệp để xem như khách sẽ thấy; tệp mới được kiểm trên máy trước khi tải lên."
            : "Ảnh và mô hình 3D công khai của cửa hàng. Chọn một tệp để xem như khách sẽ thấy và biết trang chủ đang dùng nó ở đâu.";
        wall = new MediaWall("mediaWall", id => thumbs.GetValueOrDefault(id));
        inspector = new MediaInspector(this, content);
        search.Box.AccessibleDescription = "Tìm theo tên tệp, nguồn, điều kiện sử dụng, người tải lên";
        AddAction(new FixedHost(search, 340, 38, share: .3f) { Name = "mediaSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        add = Ui.Button("Thêm tệp", async (_, _) => await PickAsync(), true); add.Name = "mediaAdd"; add.AccessibleName = "Thêm ảnh hoặc mô hình 3D";
        if (content) AddAction(add);

        foreach (var (key, text) in new[] { ("", "Tất cả"), ("image", "Ảnh"), ("model", "Mô hình 3D") }) kinds.Add(key, text);
        foreach (var (key, text) in new[] { ("", "Mọi nơi"), ("used", "Đang dùng"), ("unused", "Chưa dùng") }) usage.Add(key, text);
        kinds.Changed += async k => { kind = k; detailOpen = false; Rearrange(); await LoadAsync(false); };
        usage.Changed += async k => { use = k; detailOpen = false; Rearrange(); await LoadAsync(false); };

        wallCard.Controls.AddRange([wall, more, empty]);
        wallCard.Layout += (_, _) => ArrangeWall();
        wall.Picked += x => { Show(x); if (stacked && wall.ByMouse) { detailOpen = true; Rearrange(); } };
        wall.Opened += async x => { if (stacked && !detailOpen) { Show(x); detailOpen = true; Rearrange(); return; } await inspector.OpenLargeAsync(); };
        wall.NearEnd += async () => await LoadAsync(true);
        wall.InView += list => { foreach (var x in list) Want(x); };
        // A file dropped on the library goes to the same check as "Thêm tệp".
        if (content) foreach (var target in new Control[] { wallCard, wall, empty })
        {
            target.AllowDrop = true;
            target.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
            target.DragDrop += async (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) await StageAsync(files[0]); };
        }
        inspector.BackRequested += () => { detailOpen = false; Rearrange(); wall.Focus(); };
        oldApi.Visible = false; oldApi.BackColor = Kit.Back(Tone.Warn); oldApi.Padding = new Padding(10, 0, 10, 0); oldApi.TextAlign = ContentAlignment.MiddleLeft; oldApi.Name = "mediaOldApi";
        search.Box.TextChanged += (_, _) => { typing.Stop(); typing.Start(); };
        search.Submitted += async () => { typing.Stop(); await SearchAsync(); };
        typing.Tick += async (_, _) => { typing.Stop(); await SearchAsync(); };
        Controls.AddRange([kinds, usage, oldApi, wallCard, inspector]);
        VisibleChanged += (_, _) => { if (!base.Visible) typing.Stop(); };
    }

    // ------------------------------------------------------------------ state for the checks and the inspector
    internal MediaWall Wall => wall;
    internal MediaInspector Inspector => inspector;
    internal string Kind => kind;
    internal string Use => use;
    internal string Query => search.Box.Text.Trim();
    internal int Total => total;
    internal bool Modern => modern;
    internal bool Stacked => stacked;
    internal bool CanUpload => content;
    internal JsonElement Landing => landing;
    internal IReadOnlyDictionary<string, MediaThumb> Thumbs => thumbs;
    internal ApiClient Client => Api;
    /// <summary>Opens the landing editor on a block and, when given, on its picture or model field (D87).</summary>
    internal Task OpenLandingAsync(string sectionId, string field = "") => openLanding(sectionId, field);
    internal void SetStatus(string text, Tone tone = Tone.Neutral) { Status.Text = text; Status.ForeColor = tone == Tone.Bad ? Ui.Danger : tone == Tone.Good ? Ui.Success : Ui.Muted; }

    internal async Task SetKindAsync(string key) { kind = key; kinds.Select(key, false); detailOpen = false; Rearrange(); await LoadAsync(false); }
    internal async Task SetUseAsync(string key) { use = key; usage.Select(key, false); detailOpen = false; Rearrange(); await LoadAsync(false); }
    private async Task SearchAsync() { if (Query == sentQuery) return; detailOpen = false; await LoadAsync(false); }
    private async Task ClearFiltersAsync() { kind = ""; use = ""; kinds.Select("", false); usage.Select("", false); search.Box.Clear(); typing.Stop(); await LoadAsync(false); }

    /// <summary>From another page (the audit trail): the library with no filter, on that file.</summary>
    internal async Task FocusAsync(string id)
    {
        kind = ""; use = ""; kinds.Select("", false); usage.Select("", false); typing.Stop(); if (search.Box.TextLength > 0) search.Box.Clear(); typing.Stop();
        keep = id; await LoadAsync(false);
        if (wall.SelectedKey == id) { if (wall.Current is { } c) Show(c); return; }
        // Further down the library: read until it shows, a few pages at most.
        for (var i = 0; i < 10 && modern && items.Count < total && wall.SelectedKey != id; i++) { keep = id; await LoadAsync(true); }
        if (wall.SelectKey(id, true)) return;
        SetStatus("Tệp này không có trong thư viện công khai. Ảnh bằng chứng của khách chỉ mở trên hồ sơ của nó (trả hàng, Care, thu cũ).", Tone.Bad);
    }

    // ------------------------------------------------------------------ data
    public override Task RefreshAsync() => LoadAsync(false);
    private string Url(int at)
    {
        var q = new List<string> { "pageSize=" + PageSize, "page=" + at };
        void Put(string key, string value) { if (value.Length > 0) q.Add(key + "=" + Uri.EscapeDataString(value)); }
        Put("q", Query); Put("kind", kind); Put("use", use);
        return "api/admin/data/media?" + string.Join("&", q);
    }
    internal async Task LoadAsync(bool next)
    {
        if (disposing || IsDisposed) return;
        if (next && (loadingMore || !modern || items.Count == 0 || items.Count >= total)) return;
        var at = next ? page + 1 : 1; var url = Url(at); var query = Query;
        loadingMore = next;
        if (next) Describe();
        await LoadLatestAsync(async token =>
        {
            var data = await Api.GetAsync<JsonElement>(url, token);
            // An API from before D87 sorts by id and pages by 20 at most per call: read the whole (small) library and sort here.
            if (!data.TryGetProperty("counts", out _) && Kit.Int(data, "totalCount") > Ui.Rows(data).Count && !next)
            {
                var rows = await Kit.AllRows(Api, "media", query, 10, token);
                return JsonSerializer.SerializeToElement(new { rows, totalCount = rows.Count });
            }
            return data;
        }, data => Apply(data, next, query, at));
        loadingMore = false;
        if (!IsDisposed && HasLoaded && !HasLoadError && Status is not BusyLabel { IsBusy: true }) Describe();
        if (!IsDisposed && HasLoadError) { if (!HasLoaded) { empty.Set("Chưa tải được thư viện", Status.Text, "Thử lại", async () => await RefreshAsync()); empty.Visible = true; empty.BringToFront(); } }
    }
    private void Apply(JsonElement data, bool next, string query, int at)
    {
        modern = data.TryGetProperty("counts", out var counts);
        var rows = Ui.Rows(data).Select(MediaItem.From).ToList();
        sentQuery = query; page = at;
        if (next) { var have = items.Select(x => x.Id).ToHashSet(); items.AddRange(rows.Where(x => !have.Contains(x.Id))); }
        else items = rows;
        if (!modern)
        {
            items = items.OrderByDescending(x => x.At ?? DateTimeOffset.MinValue).ThenByDescending(x => x.Id, StringComparer.Ordinal).ToList();
            if (kind.Length > 0) items = items.Where(x => x.Kind == kind).ToList();
        }
        total = modern ? Kit.Int(data, "totalCount") : items.Count;
        landing = data.TryGetProperty("landing", out var l) ? l.Clone() : default;
        if (modern && counts.ValueKind == JsonValueKind.Object)
        {
            kinds.SetCount("", Kit.Int(counts, "all")); kinds.SetCount("image", Kit.Int(counts, "image")); kinds.SetCount("model", Kit.Int(counts, "model"));
            usage.SetCount("", Kit.Int(counts, "allUses")); usage.SetCount("used", Kit.Int(counts, "used")); usage.SetCount("unused", Kit.Int(counts, "unused"));
        }
        // Drop thumbnails of files no longer listed, so memory follows the page (each is at most a few hundred kilobytes).
        if (!next) foreach (var id in thumbs.Keys.Except(items.Select(x => x.Id)).ToList()) { thumbs[id].Image?.Dispose(); thumbs.Remove(id); }
        Bind(!next);
    }
    private void Bind(bool reread)
    {
        if (disposing || IsDisposed) return;
        var key = keep ?? wall.SelectedKey; keep = null;
        wall.Fill(items, key, reread);
        wallCard.Title = Query.Length > 0 ? $"Tìm «{(Query.Length > 24 ? Query[..24] + "…" : Query)}»" : kind == "image" ? "Ảnh" : kind == "model" ? "Mô hình 3D" : "Thư viện";
        wallCard.SetPill(Kit.N(total) + " tệp", Tone.Neutral);
        wallCard.Note = use == "used" ? "đang dùng trên trang chủ · mới nhất ở trên" : use == "unused" ? "chưa dùng ở đâu · mới nhất ở trên" : "mới nhất ở trên";
        oldApi.Text = modern ? "" : "API đang chạy bản cũ: thư viện chưa có tên tệp, người tải và nơi dùng, chưa lọc được theo nơi dùng. Chạy lại API từ mã nguồn mới.";
        if (oldShown == modern) { oldShown = !modern; oldApi.Visible = oldShown; Rearrange(); }
        usage.Enabled = modern;
        empty.Visible = items.Count == 0;
        if (empty.Visible)
        {
            var filtered = kind.Length > 0 || use.Length > 0;
            if (Query.Length > 0) empty.Set("Không có tệp khớp", $"Không thấy «{Query}» trong tên tệp, nguồn hay người tải" + (filtered ? " với bộ lọc đang chọn." : "."), "Xóa từ khóa", () => search.Box.Clear());
            else if (filtered) empty.Set("Không có tệp trong bộ lọc này", use == "used" ? "Trang chủ chưa dùng tệp nào của thư viện." : "Thử chọn Tất cả và Mọi nơi.", "Bỏ bộ lọc", () => _ = ClearFiltersAsync());
            else if (content) empty.Set("Thư viện chưa có tệp", "Thêm ảnh JPEG, PNG, WebP (tối đa 5 MB) hoặc mô hình GLB (tối đa 20 MB), có nguồn và điều kiện sử dụng. Có thể kéo thả tệp vào đây.", "Thêm tệp đầu tiên", () => _ = PickAsync());
            else empty.Set("Thư viện chưa có tệp", "Nhân viên nội dung tải ảnh và mô hình 3D lên; chúng sẽ hiện ở đây.");
            empty.BringToFront();
        }
        if (!inspector.Staging)
        {
            if (wall.Current is { } current) { if (reread || inspector.Item?.Id != current.Id) Show(current); }
            else inspector.ShowNothing(items.Count == 0 ? "Thư viện bên trái đang trống." : "Chọn một tệp để xem lớn.");
        }
        Describe(); ArrangeWall();
    }
    private void Describe()
    {
        more.Text = items.Count == 0 || !modern ? "" : items.Count >= total ? (total > PageSize ? $"Đã hiện đủ {Kit.N(total)} tệp." : "") : loadingMore ? $"Đang tải thêm… · đã hiện {Kit.N(items.Count)}/{Kit.N(total)}" : $"Đã hiện {Kit.N(items.Count)}/{Kit.N(total)} · cuộn xuống để xem tiếp";
        if (HasLoadError || inspector.Busy) return;
        Status.ForeColor = Ui.Muted;
        Status.Text = (HasLoaded ? $"Cập nhật {DateTime.Now:HH:mm} · " : "") + "←↑↓→ chọn tệp · Enter " + (stacked ? "xem chi tiết" : "xem lớn") + " · Ctrl+F tìm · F5 làm mới" + (content ? " · Ctrl+O thêm tệp" : " · Chỉ xem");
    }
    private void Show(MediaItem item) => _ = inspector.ShowAsync(item);

    // ------------------------------------------------------------------ files: bytes, thumbnails
    /// <summary>The file's bytes, from the last few read (about 64 MB) or from the server.</summary>
    internal async Task<byte[]> BytesAsync(string id, CancellationToken token = default)
    {
        foreach (var r in recent) if (r.Id == id) return r.Bytes;
        var bytes = await Api.GetBytesAsync("api/media/" + id, token);
        recent.AddFirst((id, bytes));
        while (recent.Sum(x => (long)x.Bytes.Length) > 64L * 1024 * 1024 && recent.Count > 1) recent.RemoveLast();
        return bytes;
    }
    internal static (string Short, string Long) Problem(Exception ex) => ex switch
    {
        ApiException { Status: 404 } => ("Tệp đã mất", "Hồ sơ còn trong thư viện nhưng tệp không còn trên máy chủ. Báo người quản trị máy chủ."),
        ApiException { Status: 409 } => ("Tệp bị thay đổi", "Tệp trên máy chủ không còn khớp với lúc tải lên (sai mã kiểm tra). Không nên dùng tệp này."),
        ApiException { Status: 403 } => ("Không có quyền", "Tài khoản này không được đọc tệp."),
        ApiException api => ("Chưa đọc được", api.Message),
        MediaImaging.DecodeException { MissingCodec: true } d => ("Thiếu bộ đọc", d.Message + " Cài Web Media Extensions từ Microsoft Store để xem ảnh WebP."),
        MediaImaging.DecodeException d => ("Ảnh hỏng", d.Message),
        FormatException f => ("Không dựng được", f.Message),
        HttpRequestException or TaskCanceledException => ("Mất kết nối", "Không kết nối được dịch vụ. Thử lại khi có mạng."),
        _ => ("Chưa đọc được", ex.Message)
    };
    private void Want(MediaItem item)
    {
        if (thumbs.ContainsKey(item.Id) || !queued.Add(item.Id)) return;
        thumbQueue.Enqueue(item); Pump();
    }
    private void Pump()
    {
        while (thumbWorkers < 3 && thumbQueue.Count > 0)
        {
            var item = thumbQueue.Dequeue(); thumbWorkers++;
            _ = ThumbAsync(item).ContinueWith(_ => { thumbWorkers--; queued.Remove(item.Id); if (!IsDisposed && !disposing) Pump(); }, TaskScheduler.FromCurrentSynchronizationContext());
        }
    }
    private async Task ThumbAsync(MediaItem item)
    {
        var state = new MediaThumb(); thumbs[item.Id] = state;
        var side = Math.Max(this.S(176), Math.Min(this.S(260), wall.Width / Math.Max(1, wall.Columns))) * 2;
        try
        {
            var bytes = item.IsModel ? await Api.GetBytesAsync("api/media/" + item.Id) : await BytesAsync(item.Id);
            var bitmap = await Task.Run(() =>
            {
                if (!item.IsModel) return MediaImaging.Decode(bytes, side);
                var scene = GlbScene.Read(bytes);
                return GlbRenderer.Render(scene, side, side * 3 / 4, GlbRenderer.View.ThreeQuarter, 2, Color.FromArgb(250, 249, 251), Color.FromArgb(232, 230, 235));
            });
            if (IsDisposed || disposing || thumbs.GetValueOrDefault(item.Id) != state) { bitmap.Dispose(); return; }
            state.Image = bitmap;
        }
        catch (Exception ex) { var (s, l) = Problem(ex); state.Short = s; state.Problem = l; }
        state.Loading = false;
        if (!IsDisposed && !disposing) { wall.Refresh(item.Id); inspector.ThumbChanged(item.Id); }
    }
    /// <summary>For the checks: waits until every thumbnail asked for so far has been read or has failed.</summary>
    internal async Task ThumbsSettled() { for (var i = 0; i < 400 && (thumbWorkers > 0 || thumbQueue.Count > 0); i++) await Task.Delay(50); }

    // ------------------------------------------------------------------ adding a file (content staff)
    internal async Task PickAsync()
    {
        if (!content || inspector.Busy) return;
        using var dialog = new OpenFileDialog { Title = "Chọn ảnh hoặc mô hình 3D để thêm vào thư viện", Filter = "Ảnh và mô hình 3D (*.jpg;*.jpeg;*.png;*.webp;*.glb)|*.jpg;*.jpeg;*.png;*.webp;*.glb|Mọi tệp|*.*", Multiselect = false };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        await StageAsync(dialog.FileName);
    }
    internal async Task StageAsync(string path)
    {
        if (!content || inspector.Busy) return;
        if (stacked) { detailOpen = true; Rearrange(); }
        await inspector.StageAsync(path);
    }
    /// <summary>After an upload: the whole library again, on the new file.</summary>
    internal async Task UploadedAsync(string id, string name)
    {
        kind = ""; use = ""; kinds.Select("", false); usage.Select("", false); typing.Stop(); if (search.Box.TextLength > 0) search.Box.Clear(); typing.Stop();
        keep = id; await LoadAsync(false);
        if (wall.Current is { } c && c.Id == id) Show(c);
        SetStatus($"Đã tải lên «{name}». Tệp đã có trong thư viện, chưa dùng ở đâu.", Tone.Good);
    }
    internal bool SelectFile(string id) => wall.SelectKey(id, true);

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var width = this.Logical(area.Width);
        var was = stacked; stacked = width < 860;
        if (was != stacked && HasLoaded) Describe();
        var side = this.S(width >= 1400 ? 470 : width >= 1180 ? 420 : 370);
        var top = area.Top; var row = this.S(36);
        var visible = !stacked || !detailOpen;
        // The filters sit over the wall only: beside the inspector they must not run under it.
        var lane = stacked ? area.Width : area.Width - side - gap;
        var k = new Size(kinds.PreferredWidth, row); var u = new Size(usage.PreferredWidth, row);
        if (k.Width + gap * 2 + u.Width <= lane) { kinds.SetBounds(area.Left, top, k.Width, row); usage.SetBounds(area.Left + k.Width + gap * 2, top, u.Width, row); top += row + gap; }
        else { kinds.SetBounds(area.Left, top, Math.Min(k.Width, lane), row); top += row + this.S(6); usage.SetBounds(area.Left, top, Math.Min(u.Width, lane), row); top += row + gap; }
        kinds.Visible = usage.Visible = visible;
        if (oldShown) { oldApi.SetBounds(area.Left, top, lane, this.S(34)); top += this.S(34) + gap; }
        oldApi.Visible = oldShown && visible;
        wallCard.Visible = visible;
        inspector.Visible = !stacked || detailOpen;
        inspector.SetStacked(stacked);
        if (stacked)
        {
            wallCard.SetBounds(area.Left, top, area.Width, Math.Max(this.S(120), area.Bottom - top));
            inspector.SetBounds(area.Left, area.Top, area.Width, area.Height);
        }
        else
        {
            wallCard.SetBounds(area.Left, top, area.Width - side - gap, Math.Max(this.S(120), area.Bottom - top));
            inspector.SetBounds(area.Right - side, area.Top, side, area.Height);
        }
        FitHint();
    }
    private void FitHint()
    {
        if (!search.Box.IsHandleCreated) return;
        var room = search.Box.ClientSize.Width - this.S(4);
        using var g = search.Box.CreateGraphics();
        var hint = new[] { "Tìm tên tệp, nguồn, người tải", "Tìm tên tệp, nguồn", "Tìm tệp", "Tìm" }.First(x => x == "Tìm" || TextRenderer.MeasureText(g, x, search.Box.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= room);
        if (search.Box.PlaceholderText != hint) search.Box.PlaceholderText = hint;
    }
    private void ArrangeWall()
    {
        var header = this.S(48); var foot = more.Text.Length > 0 ? this.S(30) : 0;
        var inner = new Rectangle(this.S(2), header, wallCard.Width - this.S(4), Math.Max(0, wallCard.Height - header - foot - this.S(4)));
        wall.Bounds = empty.Bounds = inner;
        more.Visible = foot > 0;
        more.SetBounds(this.S(20), inner.Bottom, Math.Max(0, wallCard.Width - this.S(40)), foot);
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == (Keys.Control | Keys.O) && content) { _ = PickAsync(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    internal override bool CanLeave() => inspector.CanLeave();
    internal override bool HasPendingWrite => inspector.Busy;
    protected override void Dispose(bool managed)
    {
        if (managed && !disposing)
        {
            disposing = true; typing.Stop(); typing.Dispose();
            foreach (var t in thumbs.Values) t.Image?.Dispose(); thumbs.Clear(); recent.Clear();
        }
        base.Dispose(managed);
    }
}

/// <summary>
/// The right-hand column of the media page: the stage with its tools on top, the facts of the file below, actions
/// pinned at the bottom. In staging it shows a file from this computer instead: what was checked, the two fields the
/// server needs (source, licence) and the upload.
/// </summary>
internal sealed class MediaInspector : Card
{
    private readonly MediaView page;
    private readonly bool content;
    private readonly Button back;
    internal MediaStage Stage { get; } = new("mediaStage");
    private readonly SegmentTabs fit = new() { Name = "mediaFit", AccessibleName = "Cỡ ảnh" };
    private readonly SegmentTabs angles = new() { Name = "mediaAngles", AccessibleName = "Góc nhìn mô hình" };
    private readonly Label toolNote = Kit.Text("", Kit.Small, Ui.Muted);
    internal ScrollArea Facts { get; } = new();
    internal ActionFooter Footer { get; }
    private readonly EmptyPanel nothing = new("mediaNothing");
    private readonly Label name = Kit.Text("", new Font("Segoe UI Semibold", 13f)), brief = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Tag useTag = new("mediaUseTag");
    private readonly Label usesCap = Kit.Text("ĐANG DÙNG Ở", Kit.SmallStrong, Ui.Muted), usesNone = Kit.Text("", Kit.Small, Ui.Muted), historyNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly List<LinkLabel> useLinks = [];
    private readonly Label modelCap = Kit.Text("MÔ HÌNH 3D", Kit.SmallStrong, Ui.Muted), modelFacts = Kit.Text("", Kit.Body);
    private readonly Label sourceCap = Kit.Text("NGUỒN", Kit.SmallStrong, Ui.Muted), licenseCap = Kit.Text("ĐIỀU KIỆN SỬ DỤNG", Kit.SmallStrong, Ui.Muted), license = Kit.Text("", Kit.Body);
    private readonly LinkLabel source = new() { Name = "mediaSource", AutoSize = false, Font = Kit.Body, LinkColor = Kit.Blue, ActiveLinkColor = Ui.Primary, UseMnemonic = false, BackColor = Ui.Surface };
    private readonly Label uploadCap = Kit.Text("TẢI LÊN", Kit.SmallStrong, Ui.Muted), uploaded = Kit.Text("", Kit.Body), weight = Kit.Text("", Kit.Small, Ui.Warning), tech = Kit.Text("", Kit.Small, Ui.Muted);
    // Staging: a file from this computer.
    private readonly Label checksCap = Kit.Text("KIỂM TRÊN MÁY", Kit.SmallStrong, Ui.Muted);
    private readonly CheckList checks = new("mediaChecks");
    private readonly TextBox sourceBox = new() { Name = "mediaSourceInput", BorderStyle = BorderStyle.None, Font = Kit.Body, AccessibleName = "Nguồn hoặc tác giả" };
    private readonly TextBox licenseBox = new() { Name = "mediaLicenseInput", BorderStyle = BorderStyle.None, Font = Kit.Body, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, AccessibleName = "Điều kiện sử dụng" };
    private readonly Control sourceFrame, licenseFrame;
    private readonly Label sourceLabel = Kit.Text("Nguồn hoặc tác giả *", Kit.SmallStrong, Ui.Ink), sourceHint = Kit.Text("Đường dẫn http(s) của nơi lấy ảnh, hoặc original:tên-người-làm nếu cửa hàng tự làm.", Kit.Small, Ui.Muted), sourceError = Kit.Text("", Kit.Small, Ui.Danger);
    private readonly Label licenseLabel = Kit.Text("Điều kiện sử dụng *", Kit.SmallStrong, Ui.Ink), licenseError = Kit.Text("", Kit.Small, Ui.Danger);
    private readonly ProgressBar progress = new() { Name = "mediaProgress", Minimum = 0, Maximum = 1000, Style = ProgressBarStyle.Continuous, Visible = false };
    private readonly Button useOnHome, openHome, large, send, existing, other, cancel;
    private readonly LinkLabel save = new() { Name = "mediaSave", Text = "Lưu bản gốc về máy…", AutoSize = false, Font = Kit.Body, LinkColor = Kit.Blue, ActiveLinkColor = Ui.Primary, UseMnemonic = false, BackColor = Ui.Surface, TextAlign = ContentAlignment.TopLeft };
    private MediaItem? item;
    private int generation;
    private bool stacked, busy;
    private Staged? staged;
    internal event Action? BackRequested;

    internal sealed record Staged(string Path, string FileName, byte[] Bytes, string Mime, Size? Pixels, string Checksum, bool Ready, string Duplicate, GlbScene? Scene);

    internal MediaInspector(MediaView page, bool content)
    {
        this.page = page; this.content = content; Name = "mediaInspector";
        Footer = new ActionFooter("mediaFooter");
        back = Ui.Button("← Thư viện", (_, _) => BackRequested?.Invoke()); back.Name = "mediaBack"; back.Visible = false;
        foreach (var (k, t) in new[] { ("fit", "Vừa khung"), ("actual", "100%") }) fit.Add(k, t);
        foreach (var (k, t) in new[] { ("front", "Trước"), ("tq", "Nghiêng"), ("side", "Cạnh"), ("back", "Sau") }) angles.Add(k, t);
        angles.Select("tq", false);
        fit.Changed += k => { Stage.Actual = k == "actual"; Tools(); };
        angles.Changed += k => Stage.Turn(k switch { "front" => GlbRenderer.View.Front, "side" => GlbRenderer.View.Side, "back" => GlbRenderer.View.Back, _ => GlbRenderer.View.ThreeQuarter });
        Stage.Changed += () => { if (fit.Selected != (Stage.Actual ? "actual" : "fit")) fit.Select(Stage.Actual ? "actual" : "fit", false); Tools(); };
        foreach (var l in new[] { name, brief, usesNone, historyNote, modelFacts, license, uploaded, weight, tech, sourceHint, sourceError, licenseError }) { l.AutoEllipsis = false; l.TextAlign = ContentAlignment.TopLeft; }
        source.TextAlign = ContentAlignment.TopLeft;
        source.LinkClicked += (_, _) => { if (item is { } i && Uri.TryCreate(i.Source, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https") try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { } };
        sourceFrame = Ui.FrameInput(sourceBox); licenseFrame = Ui.FrameInput(licenseBox); sourceFrame.Dock = licenseFrame.Dock = DockStyle.None; sourceFrame.MinimumSize = licenseFrame.MinimumSize = Size.Empty;
        sourceBox.TextChanged += (_, _) => { sourceError.Text = ""; Ready(); }; licenseBox.TextChanged += (_, _) => { licenseError.Text = ""; Ready(); };
        Facts.Body.Controls.AddRange([name, brief, useTag, usesCap, usesNone, historyNote, modelCap, modelFacts, sourceCap, source, licenseCap, license, uploadCap, uploaded, weight, tech, save,
            checksCap, checks, sourceLabel, sourceFrame, sourceHint, sourceError, licenseLabel, licenseFrame, licenseError, progress]);
        useOnHome = Footer.Add(Ui.Button("Dùng trên trang chủ", async (_, _) => await UseOnHomeAsync(), true)); useOnHome.Name = "mediaUseOnHome";
        openHome = Footer.Add(Ui.Button("Mở trang chủ", async (_, _) => await page.OpenLandingAsync(""))); openHome.Name = "mediaOpenHome";
        large = Footer.Add(Ui.Button("Xem lớn", async (_, _) => await OpenLargeAsync())); large.Name = "mediaLarge";
        save.LinkClicked += async (_, _) => await SaveAsync();
        send = Footer.Add(Ui.Button("Tải lên công khai", async (_, _) => await SendAsync(), true)); send.Name = "mediaSend";
        existing = Footer.Add(Ui.Button("Mở tệp đã có", async (_, _) => { if (staged?.Duplicate is { Length: > 0 } id && Unstage()) await page.FocusAsync(id); }, true)); existing.Name = "mediaOpenExisting";
        other = Footer.Add(Ui.Button("Chọn tệp khác…", async (_, _) => await page.PickAsync(), true)); other.Name = "mediaPickOther";
        cancel = Footer.Add(Ui.Button("Bỏ tệp này", (_, _) => Unstage())); cancel.Name = "mediaCancel";
        Controls.AddRange([back, Stage, fit, angles, toolNote, Facts, Footer, nothing]);
        Facts.Scrolled += () => Footer.Divider = Facts.MoreBelow;
        nothing.Set("Chưa chọn tệp", "Chọn một tệp để xem lớn.");
        ShowNothing("Chọn một tệp để xem lớn.");
    }
    internal MediaItem? Item => item;
    internal bool Staging => staged is not null;
    internal Staged? StagedFile => staged;
    internal bool Busy => busy;
    internal CheckList Checks => checks;
    internal void SetStacked(bool value) { if (stacked == value) return; stacked = value; back.Visible = value; PerformLayout(); }
    internal bool CanLeave()
    {
        if (busy) { Ui.ShowInformation(FindForm(), "Đang tải lên", "Chờ tệp tải xong rồi hãy rời trang."); return false; }
        if (staged is null) return true;
        return MessageBox.Show(FindForm(), $"Tệp «{staged.FileName}» chưa tải lên. Rời trang và bỏ tệp này?", "BotZone", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes && Unstage();
    }

    // ------------------------------------------------------------------ a library file
    internal void ShowNothing(string text)
    {
        if (staged is not null) return;
        item = null; generation++; nothing.Set("Chưa chọn tệp", text); Stage.ShowEmpty("Chưa chọn tệp", text); Mode(false); PerformLayout();
    }
    internal async Task ShowAsync(MediaItem file)
    {
        if (staged is not null) return;
        var other = item?.Id != file.Id; item = file; var mine = ++generation;
        Fill(file); Mode(true); if (other) Facts.ToTop();
        Stage.ShowLoading(file.IsModel ? "Đang tải mô hình…" : "Đang tải ảnh…");
        try
        {
            var bytes = await page.BytesAsync(file.Id);
            if (mine != generation || IsDisposed) return;
            if (file.IsModel)
            {
                var scene = await Task.Run(() => GlbScene.Read(bytes));
                if (mine != generation || IsDisposed) return;
                Stage.ShowModel(scene, Angle());
                modelFacts.Text = ModelText(file, scene); Refit();
            }
            else
            {
                var bitmap = await Task.Run(() => MediaImaging.Decode(bytes, 4096));
                if (mine != generation || IsDisposed) { bitmap.Dispose(); return; }
                Stage.ShowImage(bitmap); fit.Select("fit", false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (mine != generation || IsDisposed) return;
            var (s, l) = MediaView.Problem(ex); Stage.ShowProblem(s, l);
        }
        Tools();
    }
    private GlbRenderer.View Angle() => angles.Selected switch { "front" => GlbRenderer.View.Front, "side" => GlbRenderer.View.Side, "back" => GlbRenderer.View.Back, _ => GlbRenderer.View.ThreeQuarter };
    internal void ThumbChanged(string id) { }
    private void Fill(MediaItem f)
    {
        name.Text = f.Name;
        brief.Text = string.Join(" · ", new[] { f.IsModel ? "GLB · mô hình 3D" : "Ảnh " + f.Format, f.Pixels.Length > 0 ? f.Pixels + " điểm ảnh" : "", MediaImaging.Bytes(f.Size) }.Where(x => x.Length > 0));
        if (!f.Named) brief.Text += " · tải lên trước khi thư viện lưu tên tệp";
        useTag.Set(f.Live ? "Đang hiện trên trang chủ" : f.Draft ? "Chỉ trong bản nháp trang chủ" : "Chưa dùng ở đâu", f.Live ? Tone.Accent : f.Draft ? Tone.Warn : Tone.Neutral);
        foreach (var l in useLinks) { Facts.Body.Controls.Remove(l); l.Dispose(); }
        useLinks.Clear();
        var draftRevision = page.Landing.ValueKind == JsonValueKind.Object ? Ui.Text(page.Landing, "draftRevision") : "";
        foreach (var u in f.Uses.OrderBy(u => u.Place == "live" ? 0 : 1).ThenBy(u => u.Section))
        {
            var where = u.Place == "live" ? $"Trang chủ khách đang xem (bản v{u.Version})" : "Bản nháp" + (draftRevision.Length > 0 ? " r" + draftRevision : "") + ", chưa xuất bản";
            var text = $"{where} · khối {u.Section}{(u.Title.Length > 0 ? " «" + u.Title + "»" : "")} · {(u.Field == "model" ? "mô hình 3D" : "ảnh đại diện")}";
            var link = new LinkLabel { Text = text, AutoSize = false, Font = Kit.Body, LinkColor = Kit.Blue, ActiveLinkColor = Ui.Primary, UseMnemonic = false, BackColor = Ui.Surface, TextAlign = ContentAlignment.TopLeft, Name = "mediaUse" + useLinks.Count, AccessibleDescription = "Mở trình soạn trang chủ ở khối này" };
            var section = u.SectionId; var field = u.Field; link.LinkClicked += async (_, _) => await page.OpenLandingAsync(section, field);
            useLinks.Add(link); Facts.Body.Controls.Add(link);
        }
        usesNone.Text = f.Uses.Count == 0 ? (content ? "Trang chủ chưa dùng tệp này. Chọn Dùng trên trang chủ, rồi chọn tệp ở ô Ảnh đại diện hoặc Mô hình 3D của một khối." : "Trang chủ chưa dùng tệp này.") : "";
        historyNote.Text = f.History.Count > 0 ? "Từng có trong bản " + string.Join(", ", f.History.Take(6).Select(v => "v" + v)) + (f.History.Count > 6 ? "…" : "") + " (khách không còn thấy; khôi phục bản đó thì tệp hiện lại)." : "";
        modelFacts.Text = f.IsModel ? ModelText(f, null) : "";
        var http = Uri.TryCreate(f.Source, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
        source.Text = f.Source.StartsWith("original:", StringComparison.Ordinal) ? "Cửa hàng tự làm · " + f.Source[9..].Trim() : f.Source.Length > 0 ? f.Source : "Không ghi";
        source.LinkArea = http ? new LinkArea(0, source.Text.Length) : new LinkArea(0, 0);
        source.AccessibleDescription = http ? "Mở trang nguồn trong trình duyệt" : "";
        license.Text = f.License.Length > 0 ? f.License : "Không ghi";
        var role = f.UploaderRole switch { "content_staff" => "Nhân viên nội dung", "owner" => "Chủ cửa hàng", "" => "", var r => AuditText.Role(r) };
        var ago = Kit.Waiting(f.At);
        uploaded.Text = (f.Uploader.Length > 0 ? f.Uploader + (role.Length > 0 ? " · " + role : "") : "Không ghi người tải") + "\n" + (f.At is { } at ? Kit.Moment(at) + (ago.Length > 0 ? " · " + (ago == "vừa xong" ? ago : ago + " trước") : "") : "");
        weight.Text = !f.IsModel && f.Size > 2 * 1024 * 1024 ? $"Tệp nặng {MediaImaging.Bytes(f.Size)}: khách dùng điện thoại sẽ tải lâu. Nên xuất bản nhỏ hơn (2560 điểm ảnh, dưới 1 MB) nếu dùng làm ảnh đại diện." : "";
        tech.Text = $"Mã tệp {Kit.ShortId(f.Id)} · SHA-256 {(f.Checksum.Length >= 12 ? f.Checksum[..12] + "…" : f.Checksum)} · {(f.Status == "valid" ? "máy chủ đã kiểm: hợp lệ" : f.Status)}. Thư viện chỉ thêm tệp; chưa có lệnh thay hay xóa.";
        useOnHome.Text = useOnHome.AccessibleName = f.Uses.Count > 0 ? "Mở trình soạn trang chủ" : "Dùng trên trang chủ";
        Refit();
    }
    private static string ModelText(MediaItem f, GlbScene? scene)
    {
        var lines = new List<string>();
        if (scene is not null) lines.Add($"{Kit.N(scene.TriangleCount)} tam giác · {Kit.N(scene.MeshCount)} phần · {(scene.TextureCount > 0 ? Kit.N(scene.TextureCount) + " ảnh vân bề mặt" : "không có ảnh vân")}" + (scene.AnimationCount > 0 ? " · có chuyển động" : ""));
        if (f.Model is { } m)
        {
            lines.Add(m.Fold ? "✓ Có bản lề (Hinge): dùng được cho khối Điện thoại gập và kiểu chuyển động Mở/gập." : "✕ Không có bản lề: không dùng cho khối Điện thoại gập hay kiểu chuyển động Mở/gập.");
            lines.Add(m.Color ? "✓ Có vật liệu thân máy đổi màu: dùng được với nhiều màu đại diện." : "✕ Không có vật liệu đổi màu: khối dùng mô hình này chỉ để một màu đại diện.");
            if (m.Hotspots.Length > 0) lines.Add("Điểm chú thích: " + string.Join(", ", m.Hotspots.Select(h => h.Replace("Hotspot_", ""))));
            if (m.LaptopOver) lines.Add("⚠ Trên 10 MB: nặng cả với laptop.");
            else if (m.MobileOver) lines.Add("⚠ Trên 4 MB: nặng với điện thoại; vẫn ổn trên laptop.");
        }
        if (scene is not null) lines.AddRange(scene.Notes);
        return string.Join("\n", lines);
    }
    private async Task UseOnHomeAsync()
    {
        if (item is null) return;
        var first = item.Uses.FirstOrDefault(u => u.Place == "draft") ?? item.Uses.FirstOrDefault();
        await page.OpenLandingAsync(first?.SectionId ?? "", first?.Field is { Length: > 0 } f ? f : item.IsModel ? "model" : "poster");
    }
    internal async Task OpenLargeAsync()
    {
        if (item is null && staged is null) return;
        var title = staged?.FileName ?? item!.Name;
        using var viewer = new MediaViewerForm(title);
        if (Stage.Mode == MediaStage.Showing.Model && Stage.Scene is { } scene) viewer.Stage.ShowModel(scene, Stage.ViewAngle);
        else if (Stage.Mode == MediaStage.Showing.Image && Stage.Picture is { } picture) viewer.Stage.ShowImage(new Bitmap(picture));
        else return;
        viewer.Stage.Backdrop = Stage.Backdrop;
        var owner = FindForm(); if (owner is not null) viewer.Size = new Size(owner.Width * 4 / 5, owner.Height * 5 / 6);
        await viewer.ShowDialogAsync(owner ?? (IWin32Window)this);
    }
    private async Task SaveAsync()
    {
        if (item is null) return;
        var ext = item.Mime switch { "image/png" => ".png", "image/jpeg" => ".jpg", "image/webp" => ".webp", "model/gltf-binary" => ".glb", _ => "" };
        using var dialog = new SaveFileDialog { Title = "Lưu bản gốc của tệp", FileName = item.Named ? item.FileName : "botzone-" + Kit.ShortId(item.Id).ToLowerInvariant() + ext, Filter = "Tệp gốc|*" + ext + "|Mọi tệp|*.*" };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        try { var bytes = await page.BytesAsync(item.Id); await File.WriteAllBytesAsync(dialog.FileName, bytes); page.SetStatus("Đã lưu bản gốc vào " + dialog.FileName, Tone.Good); }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or IOException or UnauthorizedAccessException) { page.SetStatus(ex is IOException or UnauthorizedAccessException ? "Không ghi được tệp: " + ex.Message : MediaView.Problem(ex).Long, Tone.Bad); }
    }

    // ------------------------------------------------------------------ staging a file from this computer
    internal async Task StageAsync(string path)
    {
        if (busy) return;
        generation++; item = null;
        var fileName = Path.GetFileName(path);
        byte[] bytes;
        try
        {
            var info = new FileInfo(path);
            if (info.Length > MediaImaging.ModelLimit) { Present(new Staged(path, fileName, [], "", null, "", false, "", null), [new("✕", $"Tệp {MediaImaging.Bytes(info.Length)}: vượt 20 MB, giới hạn của mô hình 3D. Ảnh tối đa 5 MB.", Tone.Bad)], "Tệp quá lớn", "Chọn tệp nhỏ hơn."); return; }
            bytes = await File.ReadAllBytesAsync(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Present(new Staged(path, fileName, [], "", null, "", false, "", null), [new("✕", "Không đọc được tệp trên máy: " + ex.Message, Tone.Bad)], "Không đọc được tệp", ex.Message); return; }
        var mime = MediaImaging.Sniff(bytes);
        var list = new List<CheckList.Line>();
        var image = mime is "image/png" or "image/jpeg" or "image/webp"; var model = mime == "model/gltf-binary";
        list.Add(image || model ? new("✓", "Loại tệp theo nội dung: " + MediaImaging.KindName(mime) + (Path.GetExtension(path).Trim('.').Length > 0 && !Matches(mime, Path.GetExtension(path)) ? $" (đuôi tệp ghi {Path.GetExtension(path)}, máy chủ đọc theo nội dung)" : ""), Tone.Good)
            : new("✕", "Loại tệp: " + MediaImaging.KindName(mime) + ". Thư viện chỉ nhận ảnh JPEG, PNG, WebP hoặc mô hình GLB" + (mime is "image/svg+xml" or "text/html" ? "; SVG và HTML có thể chứa mã chạy trên trang nên không được nhận." : "."), Tone.Bad));
        var limit = model ? MediaImaging.ModelLimit : MediaImaging.ImageLimit;
        if (image || model) list.Add(bytes.Length <= limit ? new("✓", $"Dung lượng {MediaImaging.Bytes(bytes.Length)} · tối đa {MediaImaging.Bytes(limit)}", Tone.Good) : new("✕", $"Dung lượng {MediaImaging.Bytes(bytes.Length)}: vượt {MediaImaging.Bytes(limit)} cho {(model ? "mô hình 3D" : "ảnh")}.", Tone.Bad));
        var pixels = image ? MediaImaging.Dimensions(bytes, mime) : null;
        if (pixels is { } px) list.Add((long)px.Width * px.Height <= MediaImaging.PixelLimit ? new("✓", $"Kích thước {px.Width} × {px.Height} điểm ảnh · {(px.Width * (long)px.Height / 1e6).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))} MP, tối đa 20 MP", Tone.Good) : new("✕", $"Kích thước {px.Width} × {px.Height}: vượt 20 megapixel.", Tone.Bad));
        if (!model && image && mime == "image/webp" && bytes.Length > 30 && System.Text.Encoding.ASCII.GetString(bytes, 12, 4) == "VP8X" && (bytes[20] & 0x02) != 0) list.Add(new("✕", "WebP động: thư viện chỉ nhận ảnh tĩnh.", Tone.Bad));
        var checksum = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var ready = list.All(l => l.Tone != Tone.Bad);
        Present(new Staged(path, fileName, bytes, mime, pixels, checksum, false, "", null), list, ready ? "Đang đọc tệp…" : "Không nhận tệp này", ready ? "" : "Xem các mục đỏ bên dưới.");
        var mine = generation;
        GlbScene? scene = null;
        if (ready)
        {
            try
            {
                if (model) { scene = await Task.Run(() => GlbScene.Read(bytes)); if (mine != generation) return; Stage.ShowModel(scene); list.Add(new("✓", $"Đọc được mô hình: {Kit.N(scene.TriangleCount)} tam giác, {(scene.TextureCount > 0 ? Kit.N(scene.TextureCount) + " ảnh vân" : "không có ảnh vân")}{(scene.HasHinge ? ", có bản lề" : "")}", Tone.Good)); if (bytes.Length > 4 * 1024 * 1024) list.Add(new("⚠", "Trên 4 MB: nặng với điện thoại.", Tone.Warn)); }
                else { var bitmap = await Task.Run(() => MediaImaging.Decode(bytes, 4096)); if (mine != generation) { bitmap.Dispose(); return; } Stage.ShowImage(bitmap); list.Add(new("✓", "Đọc được ảnh trên máy này", Tone.Good)); if (bytes.Length > 2 * 1024 * 1024) list.Add(new("⚠", $"Tệp nặng {MediaImaging.Bytes(bytes.Length)}: khách dùng điện thoại sẽ tải lâu.", Tone.Warn)); }
            }
            catch (Exception ex) when (ex is MediaImaging.DecodeException or FormatException)
            {
                if (mine != generation) return;
                var missing = ex is MediaImaging.DecodeException { MissingCodec: true };
                list.Add(missing ? new("⚠", ex.Message + " Máy chủ vẫn kiểm được tệp; chỉ là không xem trước được ở đây.", Tone.Warn) : new("✕", (model ? "Không dựng được mô hình: " : "Ảnh hỏng: ") + ex.Message, Tone.Bad));
                Stage.ShowProblem(missing ? "Không xem trước được" : "Tệp hỏng", ex.Message);
                ready = missing;
            }
            // Already in the library? The same bytes give the same SHA-256 the server stored.
            var duplicate = "";
            if (ready)
            {
                try
                {
                    var found = await page.Client.GetAsync<JsonElement>("api/admin/data/media?pageSize=5&q=" + checksum);
                    if (mine != generation) return;
                    var same = Ui.Rows(found).Select(MediaItem.From).FirstOrDefault(x => x.Checksum == checksum);
                    if (same is not null) { duplicate = same.Id; list.Add(new("✕", $"Thư viện đã có đúng tệp này: «{same.Name}», tải lên {Kit.Moment(same.At)}. Dùng tệp đó thay vì tải lại.", Tone.Bad)); ready = false; }
                    else if (found.TryGetProperty("counts", out _)) list.Add(new("✓", "Chưa có trong thư viện", Tone.Good));
                }
                catch (Exception ex) when (ex is ApiException or HttpRequestException) { list.Add(new("⚠", "Chưa kiểm được tệp đã có trong thư viện hay chưa (mất kết nối).", Tone.Warn)); }
            }
            staged = staged! with { Ready = ready, Duplicate = duplicate, Scene = scene };
            checks.Set(list);
        }
        Mode(true); Ready(); Refit();
    }
    private static bool Matches(string mime, string extension) => extension.ToLowerInvariant() switch { ".png" => mime == "image/png", ".jpg" or ".jpeg" => mime == "image/jpeg", ".webp" => mime == "image/webp", ".glb" => mime == "model/gltf-binary", _ => false };
    private void Present(Staged file, List<CheckList.Line> list, string stageTitle, string stageText)
    {
        staged = file;
        name.Text = file.FileName;
        brief.Text = "Tệp trên máy này · chưa tải lên" + (file.Bytes.Length > 0 ? " · " + MediaImaging.Bytes(file.Bytes.Length) : "");
        checks.Set(list); Facts.ToTop();
        Footer.Notice.Show("", Tone.Info);
        progress.Visible = false;
        if (list.Any(l => l.Tone == Tone.Bad)) Stage.ShowProblem(stageTitle, stageText); else Stage.ShowLoading(stageTitle);
        Mode(true); Ready(); Refit();
        if (!Refused) sourceBox.Focus();
    }
    internal bool Unstage()
    {
        if (busy) return false;
        staged = null; sourceError.Text = licenseError.Text = ""; Footer.Notice.Show("", Tone.Info); progress.Visible = false;
        generation++;
        if (page.Wall.Current is { } c) _ = ShowAsync(c); else ShowNothing("Chọn một tệp để xem lớn.");
        return true;
    }
    private string? SourceProblem()
    {
        var text = sourceBox.Text.Trim();
        if (text.Length == 0) return "Nhập nguồn hoặc tác giả của tệp.";
        if (text.Length > 1000) return "Nguồn dài quá 1000 ký tự.";
        if (text.StartsWith("original:", StringComparison.Ordinal)) return text.Length > 9 ? null : "Ghi tên người làm sau original:, ví dụ original:BotZone studio.";
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? null : "Nguồn phải là đường dẫn http(s) hoặc original:tên-người-làm.";
    }
    private string? LicenseProblem() { var t = licenseBox.Text.Trim(); return t.Length < 3 ? "Ghi điều kiện sử dụng (ít nhất 3 ký tự), ví dụ ai được dùng, dùng ở đâu." : t.Length > 2000 ? "Điều kiện sử dụng dài quá 2000 ký tự." : null; }
    private bool Refused => checks.Lines.Any(l => l.Tone == Tone.Bad);
    private void Ready() { if (staged is null) return; send.Enabled = !busy && staged.Ready; }
    private async Task SendAsync()
    {
        if (staged is not { Ready: true } file || busy) return;
        var s = SourceProblem(); var l = LicenseProblem();
        sourceError.Text = s ?? ""; licenseError.Text = l ?? "";
        if (s is not null || l is not null) { Refit(); Facts.Reveal(s is not null ? sourceError : licenseError); (s is not null ? sourceBox : licenseBox).Focus(); return; }
        busy = true; Ready(); cancel.Enabled = false; sourceBox.ReadOnly = licenseBox.ReadOnly = true;
        progress.Value = 0; progress.Visible = true; Footer.Notice.Show("Đang tải lên và để máy chủ kiểm tệp…", Tone.Info); Refit();
        var meter = new Progress<double>(v => { if (!progress.IsDisposed) progress.Value = Math.Clamp((int)(v * 1000), 0, 1000); });
        string? id = null; var lost = false;
        try { var result = await page.Client.UploadPublicAsync(file.Bytes, file.FileName, sourceBox.Text.Trim(), licenseBox.Text.Trim(), meter); id = Ui.Text(result, "id"); }
        catch (ApiException ex) { Footer.Notice.Show("Máy chủ không nhận tệp: " + ex.Message + " Thông tin đã nhập vẫn được giữ.", Tone.Bad); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { lost = true; }
        // A reply lost on the way back: the same bytes in the library mean the upload went through; never send twice.
        if (lost)
        {
            try
            {
                var found = await page.Client.GetAsync<JsonElement>("api/admin/data/media?pageSize=5&q=" + file.Checksum);
                id = Ui.Rows(found).Select(MediaItem.From).FirstOrDefault(x => x.Checksum == file.Checksum)?.Id;
                if (id is null) Footer.Notice.Show("Mất kết nối và thư viện chưa có tệp này. Kiểm tra mạng rồi chọn Tải lên công khai lần nữa.", Tone.Bad);
            }
            catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException) { Footer.Notice.Show("Mất kết nối, chưa rõ tệp đã lên chưa. Khi có mạng, mở lại tệp này: trang sẽ báo nếu thư viện đã có.", Tone.Bad); }
        }
        busy = false; cancel.Enabled = true; sourceBox.ReadOnly = licenseBox.ReadOnly = false; progress.Visible = false;
        if (id is { Length: > 0 })
        {
            staged = null; sourceBox.Clear(); licenseBox.Clear(); Footer.Notice.Show("", Tone.Info);
            await page.UploadedAsync(id, file.FileName);
        }
        else { Ready(); Refit(); }
    }

    // ------------------------------------------------------------------ layout
    private void Mode(bool record)
    {
        var stagingNow = staged is not null;
        nothing.Visible = !record && !stagingNow;
        Facts.Visible = Footer.Visible = factsShown = record || stagingNow;
        foreach (var c in new Control[] { useTag, usesCap, usesNone, historyNote, modelCap, modelFacts, sourceCap, source, licenseCap, license, uploadCap, uploaded, weight, tech }) c.Visible = !stagingNow;
        foreach (var l in useLinks) l.Visible = !stagingNow;
        // A file the checks refused asks for nothing more: no source, no licence, no upload button (D88).
        var refused = stagingNow && Refused; var duplicate = stagingNow && staged!.Duplicate.Length > 0;
        foreach (var c in new Control[] { checksCap, checks }) c.Visible = stagingNow;
        foreach (var c in new Control[] { sourceLabel, sourceFrame, sourceHint, sourceError, licenseLabel, licenseFrame, licenseError }) c.Visible = stagingNow && !refused;
        Footer.Show(useOnHome, !stagingNow && content && item is not null);
        Footer.Show(openHome, !stagingNow && !content && item is not null);
        Footer.Show(large, !stagingNow && item is not null);
        save.Visible = !stagingNow && item is not null;
        Footer.Show(send, stagingNow && !refused);
        Footer.Show(existing, duplicate);
        Footer.Show(other, refused && !duplicate && content);
        Footer.Show(cancel, stagingNow);
        Tools(); PerformLayout();
    }
    private bool factsShown, wantFit, wantAngles;
    private void Tools()
    {
        var image = Stage.Mode == MediaStage.Showing.Image; var model = Stage.Mode == MediaStage.Showing.Model;
        // Kept apart from Control.Visible, which reads false while any parent is hidden (a window being restored).
        wantFit = fit.Visible = image; wantAngles = angles.Visible = model;
        toolNote.Text = image && Stage.Picture is { } p ? (Stage.Actual ? (p.Width > Stage.Width || p.Height > Stage.Height ? "Cỡ thật · kéo để xem phần khác" : "Cỡ thật") : $"Đang xem {Stage.FitPercent}% · nhấp đúp xem cỡ thật")
            : model ? "Kéo để xoay · lăn chuột phóng to · nhấp đúp về góc đầu" : "";
        PerformLayout();
    }
    internal void Refit() { if (IsHandleCreated) PerformLayout(); }
    private bool arranging;
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (arranging || Footer is null || !IsHandleCreated || Width < 60 || Height < 60) return;
        arranging = true;
        try
        {
            var pad = this.S(12); var inner = new Rectangle(pad, pad, Width - pad * 2, Height - pad * 2); var top = inner.Top;
            if (stacked) { var size = Kit.Fit(back); back.SetBounds(inner.Left, top, size.Width, size.Height); top += size.Height + this.S(8); }
            nothing.SetBounds(1, top, Width - 2, Math.Max(0, Height - top - this.S(6)));
            if (!factsShown) { Stage.SetBounds(0, 0, 0, 0); fit.Visible = angles.Visible = toolNote.Visible = false; return; }
            var footer = Footer.Place(Width - 2, false);
            var room = inner.Bottom - top - footer;
            // On a short screen the hint under the tools goes (the stage itself says how to turn or zoom): its line goes to the facts.
            var hint = room >= this.S(150 + 150 + 70);
            var tools = this.S(32 + 4 + (hint ? 22 : 0) + 12);
            // Wide and low (the narrow window's detail, D88): picture on the left, facts beside it, so neither is starved.
            var beside = inner.Width >= this.S(600) && room - this.S(70) - this.S(150) < this.S(180);
            if (beside) { hint = true; tools = this.S(70); }
            var col = beside ? new Rectangle(inner.Left, top, (int)(inner.Width * .56), room) : new Rectangle(inner.Left, top, inner.Width, room);
            // Otherwise the picture takes up to half the height but leaves the facts at least 140 points (name, state and where
            // it is used); on a short screen (1366×768) the picture gives way down to 120 points.
            var stageHeight = beside ? Math.Max(this.S(120), room - tools) : Math.Max(this.S(120), Math.Min((int)(inner.Width * .8), Math.Min((int)(room * .5), room - tools - this.S(140))));
            Stage.SetBounds(col.Left, top, col.Width, stageHeight); var y = top + stageHeight + this.S(8);
            var row = this.S(32); var x = col.Left;
            // One row of tools: the backdrop is chosen on the stage itself (D88), so the facts keep their room.
            var used = false;
            foreach (var tabs in new[] { (fit, wantFit), (angles, wantAngles) }.Where(t => t.Item2).Select(t => t.Item1))
            {
                if (used && x + tabs.PreferredWidth > col.Right) { y += row + this.S(4); x = col.Left; }
                var w = Math.Min(tabs.PreferredWidth, col.Right - x); tabs.SetBounds(x, y, w, row); x += w + this.S(8); used = true;
            }
            fit.Visible = wantFit; angles.Visible = wantAngles;
            toolNote.Visible = toolNote.Text.Length > 0 && hint;
            if (used) y += row + this.S(4);
            if (toolNote.Visible) { toolNote.SetBounds(col.Left + this.S(2), y, col.Width, this.S(20)); y += this.S(22); }
            y += this.S(4);
            Footer.SetBounds(1, Height - footer - this.S(4), Width - 2, footer); Footer.Place(Width - 2, true);
            var factsLeft = beside ? col.Right + this.S(8) : 1; var factsTop = beside ? top : y;
            Facts.SetBounds(factsLeft, factsTop, Width - 1 - factsLeft, Math.Max(0, Height - footer - this.S(4) - factsTop));
            Facts.SetHeight(ArrangeFacts(Facts.Width));
        }
        finally { arranging = false; }
    }
    private int ArrangeFacts(int width)
    {
        var flow = new SidePanel.Flow(this, width, 4);
        int Wrap(Label l, int lines = 99)
        {
            using var g = l.CreateGraphics();
            var one = TextRenderer.MeasureText(g, "Ag", l.Font, Size.Empty, TextFormatFlags.NoPrefix).Height;
            var h = TextRenderer.MeasureText(g, l.Text.Length == 0 ? " " : l.Text, l.Font, new Size(flow.Width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            return Math.Min(h, one * lines) + this.S(4);
        }
        flow.Put(name, true, Wrap(name, 3), 2);
        flow.Put(brief, true, Wrap(brief, 3), 8);
        if (staged is not null)
        {
            flow.Put(checksCap, true, this.S(20), 2);
            var h = checks.Measure(flow.Width); flow.Put(checks, h > 0, h, 10);
            if (Refused) return flow.Y;
            flow.Put(sourceLabel, true, this.S(22), 2);
            flow.Put(sourceFrame, true, this.S(38), 2);
            flow.Put(sourceHint, true, Wrap(sourceHint, 3), 0);
            flow.Put(sourceError, sourceError.Text.Length > 0, Wrap(sourceError, 2), 0);
            flow.Gap(8);
            flow.Put(licenseLabel, true, this.S(22), 2);
            flow.Put(licenseFrame, true, this.S(76), 2);
            flow.Put(licenseError, licenseError.Text.Length > 0, Wrap(licenseError, 2), 0);
            flow.Gap(8);
            flow.Put(progress, progress.Visible, this.S(8), 8);
            return flow.Y;
        }
        if (item is null) return flow.Y;
        flow.Put(useTag, true, this.S(28), 10, Math.Min(flow.Width, MeasureTag(useTag)));
        flow.Put(usesCap, true, this.S(20), 2);
        foreach (var link in useLinks) { using var g = link.CreateGraphics(); var h = TextRenderer.MeasureText(g, link.Text, link.Font, new Size(flow.Width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4); flow.Put(link, true, h, 4); }
        flow.Put(usesNone, usesNone.Text.Length > 0, Wrap(usesNone, 4), 4);
        flow.Put(historyNote, historyNote.Text.Length > 0, Wrap(historyNote, 3), 4);
        flow.Gap(6);
        var isModel = item.IsModel;
        flow.Put(modelCap, isModel, this.S(20), 2);
        flow.Put(modelFacts, isModel && modelFacts.Text.Length > 0, Wrap(modelFacts), 10);
        flow.Put(sourceCap, true, this.S(20), 2);
        using (var g = source.CreateGraphics()) flow.Put(source, true, TextRenderer.MeasureText(g, source.Text, source.Font, new Size(flow.Width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4), 10);
        flow.Put(licenseCap, true, this.S(20), 2);
        flow.Put(license, true, Wrap(license, 8), 10);
        flow.Put(uploadCap, true, this.S(20), 2);
        flow.Put(uploaded, true, Wrap(uploaded, 3), 8);
        flow.Put(weight, weight.Text.Length > 0, Wrap(weight, 4), 8);
        flow.Put(tech, true, Wrap(tech, 4), 6);
        using (var g = save.CreateGraphics()) { var size = TextRenderer.MeasureText(g, save.Text, save.Font, Size.Empty, TextFormatFlags.NoPrefix); flow.Put(save, save.Visible, size.Height + this.S(4), 10, Math.Min(flow.Width, size.Width + this.S(8))); }
        return flow.Y;
    }
    private int MeasureTag(Tag tag) { using var g = tag.CreateGraphics(); return TextRenderer.MeasureText(g, tag.Text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(20); }
}

/// <summary>What was checked on this computer, one line each, with a mark that never relies on colour alone.</summary>
internal sealed class CheckList : Control
{
    internal sealed record Line(string Mark, string Text, Tone Tone);
    private List<Line> lines = [];
    internal IReadOnlyList<Line> Lines => lines;
    internal CheckList(string name) { Name = name; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; AccessibleRole = AccessibleRole.List; AccessibleName = "Kết quả kiểm trên máy"; }
    internal void Set(List<Line> list) { lines = list.OrderBy(l => l.Tone == Tone.Bad ? 0 : l.Tone == Tone.Warn ? 1 : 2).ToList(); AccessibleDescription = string.Join(". ", lines.Select(l => (l.Tone == Tone.Bad ? "Không đạt: " : l.Tone == Tone.Warn ? "Lưu ý: " : "Đạt: ") + l.Text)); Invalidate(); }
    internal int Measure(int width)
    {
        if (lines.Count == 0 || !IsHandleCreated && Parent?.IsHandleCreated != true) return lines.Count * this.S(24);
        using var g = CreateGraphics(); var y = 0;
        foreach (var l in lines) y += Math.Max(this.S(22), TextRenderer.MeasureText(g, l.Text, Kit.Small, new Size(Math.Max(40, width - this.S(26)), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height) + this.S(4);
        return y;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); var y = 0;
        foreach (var l in lines)
        {
            var h = Math.Max(this.S(22), TextRenderer.MeasureText(g, l.Text, Kit.Small, new Size(Math.Max(40, Width - this.S(26)), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height);
            Kit.Draw(g, l.Mark, Kit.SmallStrong, new Rectangle(0, y, this.S(22), this.S(22)), Kit.Ink(l.Tone), TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, l.Text, Kit.Small, new Rectangle(this.S(26), y + this.S(2), Width - this.S(26), h), l.Tone == Tone.Bad ? Ui.Danger : Ui.Ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += h + this.S(4);
        }
    }
}

/// <summary>One file large, in its own window: the picture or the model with the same stage and tools.</summary>
internal sealed class MediaViewerForm : Form
{
    internal MediaStage Stage { get; } = new("mediaViewerStage") { Dock = DockStyle.Fill };
    internal MediaViewerForm(string title)
    {
        Text = title + " · Xem lớn"; Name = "mediaViewer"; StartPosition = FormStartPosition.CenterParent; MinimumSize = new Size(480, 360); KeyPreview = true; BackColor = Color.White;
        var note = new Label { Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.MiddleCenter, Font = Kit.Small, ForeColor = Ui.Muted, BackColor = Ui.Paper, UseMnemonic = false, Text = "Ảnh: nhấp đúp hoặc phím 1 xem cỡ thật, 0 vừa khung · Mô hình: kéo để xoay, lăn để phóng · B hoặc chấm góc phải đổi nền · Esc đóng" };
        Controls.Add(Stage); Controls.Add(note);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Shown += (_, _) => Stage.Focus();
    }
}
