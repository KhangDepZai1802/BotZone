using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 02 as an order journal (D61): the states of an order with their counts on the left, the orders of the chosen
/// state day by day in the middle and the chosen order beside it. The code search reads every order the role may see,
/// not only the 200 newest (F02, D62).
/// </summary>
internal sealed class OrdersView : WorkspacePage
{
    /// <summary>The fewest characters a code search sends to the server; fewer only filter the orders already on screen.</summary>
    internal const int SearchFrom = 3;
    private const int StatePages = 10, SearchPages = 5;
    private readonly bool money, approver, warehouse, shipper;
    private readonly OrderStates states = new("orderStates");
    private readonly Card listCard = new() { Name = "orderJournalCard" };
    private readonly OrderJournal journal = new("orderJournal", "Sổ đơn hàng");
    private readonly EmptyPanel empty = new("ordersEmpty");
    private readonly SearchField search = new("orderSearch", "Tra mã đơn trong toàn bộ đơn");
    private readonly FixedHost searchHost;
    private readonly OrderPreview preview;
    private readonly Button confirm, open, handoff;
    private readonly Button? create;
    private readonly System.Windows.Forms.Timer typing = new() { Interval = 350 };
    private List<JsonElement> recent = [], stateRows = [], found = [];
    private Dictionary<string, int?> counts = [];
    private string state = "", loadedState = "", foundQuery = "", sent = "";
    private bool stateCut, foundCut, searching, confirming, detailOpen, stacked, disposing;
    private List<Control> covered = [];
    internal OrderDetailForm? ActiveDetail { get; private set; }
    /// <summary>Set by the main window for roles that may record payments.</summary>
    internal Func<string, Task>? OpenPayment;
    /// <summary>The state picked has not been read yet (the main window then refreshes on arrival).</summary>
    internal bool NeedsQueueLoad => Query.Length < SearchFrom && loadedState != state;
    internal string ActiveState => state;
    internal string Query => search.Box.Text.Trim();
    /// <summary>The query the last full search answered, and whether it stopped before the end of the matches.</summary>
    internal (string Query, bool Cut) Search => (foundQuery, foundCut);
    internal bool DetailOpen => detailOpen;

    public OrdersView(ApiClient api) : this(api, null) { }
    internal OrdersView(ApiClient api, string? queueState) : base(api, api.Actor?.Role == "warehouse_staff" ? "Phiếu xuất hàng" : "Sổ đơn hàng")
    {
        var role = api.Actor?.Role;
        money = role != "warehouse_staff";
        warehouse = role == "warehouse_staff";
        approver = role is "owner" or "order_staff";
        // The owner hands orders over too (D144): with no warehouse staff on shift the order would otherwise stop here.
        shipper = role is "owner" or "warehouse_staff";
        Subtitle = warehouse ? "Đơn chờ bàn giao theo ngày, mới nhất ở trên. Bàn giao trong chi tiết đơn; tra mã để mở đơn bất kỳ." : "Đơn theo ngày, mới nhất ở trên, với bước đơn đã đi tới. Tra mã để mở cả đơn cũ ngoài 200 đơn gần đây.";
        search.Box.AccessibleName = "Tìm mã đơn";
        search.Box.AccessibleDescription = $"Từ {SearchFrom} ký tự, tra trong toàn bộ đơn bạn được xem";
        searchHost = AddAction(new FixedHost(search, 330, 38, share: .3f) { Name = "orderSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        if (approver) { create = Ui.Button("Tạo đơn mới", async (_, _) => await CreateAsync(), true); create.Name = "createOrder"; create.AccessibleDescription = "Đặt hàng giúp khách tại quầy hoặc qua điện thoại"; AddAction(create); }
        states.Set(Items());
        states.Changed += async key => await SelectStateAsync(key);
        // The warehouse opens on its own work: the orders waiting for handoff (D61).
        if (queueState is { Length: > 0 }) state = queueState;
        else if (warehouse) state = "confirmed";
        states.Select(state);

        listCard.Controls.AddRange([journal, empty]);
        listCard.Layout += (_, _) => ArrangeList();
        journal.Picked += async x => { await PreviewAsync(x); if (stacked && journal.ByMouse) { detailOpen = true; Rearrange(); } };
        journal.Opened += async _ => await OpenAsync();
        journal.Approve += async x => await ConfirmAsync(x.Id);

        preview = new OrderPreview(api, "orderPreview");
        preview.ShowEmpty("Chưa chọn đơn", "Chọn một đơn để xem người nhận, hàng và thanh toán.");
        preview.SetBackText("← Sổ đơn");
        confirm = preview.Footer.Add(Ui.Button("Duyệt đơn", async (_, _) => { if (journal.SelectedKey is { } id) await ConfirmAsync(id); }, true));
        confirm.Name = "confirmOrder";
        handoff = preview.Footer.Add(Ui.Button("Bàn giao hàng", async (_, _) => { if (journal.SelectedKey is { } id) await HandoffAsync(id); }, true));
        handoff.Name = "handoffOrder";
        open = preview.Footer.Add(Ui.Button("Mở chi tiết", async (_, _) => await OpenAsync()));
        open.Name = "openOrderDetail";
        preview.Loaded += ShowNextStep;
        preview.BackRequested += () => { detailOpen = false; Rearrange(); journal.Focus(); };

        search.Box.TextChanged += (_, _) => { typing.Stop(); Bind(); if (Query.Length >= SearchFrom && Query != foundQuery) typing.Start(); };
        search.Submitted += async () => { typing.Stop(); if (Query.Length >= SearchFrom && Query != foundQuery) await LoadAsync(false); if (journal.Orders.Count > 0) journal.Focus(); };
        typing.Tick += async (_, _) => { typing.Stop(); await LoadAsync(false); };
        Controls.AddRange([states, listCard, preview]);
        VisibleChanged += (_, _) => { if (!base.Visible) { typing.Stop(); preview.Stop(); } };
    }

    // ------------------------------------------------------------------ states
    private List<OrderStates.Item> Items() => warehouse
        ? [new("", "Gần đây", Tone.Neutral), new("confirmed", "Chờ bàn giao", Tone.Info), new("handed_off", "Đã bàn giao", Tone.Accent), new("completed", "Hoàn tất", Tone.Good), new("cancelled", "Đã hủy", Tone.Neutral, true)]
        : [new("", "Gần đây", Tone.Neutral), new("pending", "Chờ xác nhận", Tone.Warn), new("confirmed", shipper ? "Chờ bàn giao" : "Chờ kho bàn giao", Tone.Info, false, shipper ? "Bàn giao" : "Chờ kho"), new("reconciliation", "Cần đối soát", Tone.Bad), new("handed_off", "Đã bàn giao", Tone.Accent), new("completed", "Hoàn tất", Tone.Good), new("expired", "Hết hạn", Tone.Neutral, true), new("cancelled", "Đã hủy", Tone.Neutral)];
    private string Title(string key) => key.Length == 0 ? "Đơn gần đây" : key == "reconciliation" ? "Cần kiểm tra thanh toán" : states.Items.FirstOrDefault(x => x.Key == key)?.Title ?? OrdersView.StateLabel(key);
    internal void SetState(string value) { state = value; states.Select(Query.Length > 0 ? null : value); Bind(); }
    private async Task SelectStateAsync(string key)
    {
        if (confirming) { states.Select(state); return; }
        state = key;
        sent = "";
        detailOpen = false;
        typing.Stop();
        // A state chosen while a code is typed means "show me that state": the code search ends.
        if (search.Box.TextLength > 0) search.Box.Clear();
        Bind();
        Rearrange();
        if (loadedState != state) await LoadAsync(false);
    }

    // ------------------------------------------------------------------ data
    public override Task RefreshAsync() => LoadAsync(true);
    /// <summary>
    /// Reads the 200 newest orders and the count of every state (when <paramref name="all"/> or never read), then what the
    /// screen asks for: every order matching the code typed, or every order of the state picked.
    /// </summary>
    private async Task LoadAsync(bool all)
    {
        var q = Query; var key = state; var wide = all || !HasLoaded;
        searching = q.Length >= SearchFrom;
        if (searching) Bind();
        await LoadLatestAsync(async token =>
        {
            var latest = wide ? Api.GetAsync<JsonElement>("api/orders", token) : null;
            var tally = wide ? Kit.Optional(() => Counts(token)) : null;
            bool cut = false;
            Task<List<JsonElement>>? rows = null;
            // The server matches the words anywhere in an order (its code, a state, a date), so the code is checked here
            // again; an order still being built by a customer is not an order yet and stays out, as in the newest 200.
            if (q.Length >= SearchFrom) rows = Kit.AllRows(Api, "orders", q, SearchPages, token, x => cut = x);
            else if (key.Length > 0) rows = Kit.AllRows(Api, "orders", key, StatePages, token, x => cut = x);
            await Task.WhenAll(new Task?[] { latest, tally, rows }.OfType<Task>());
            var list = rows is null ? null : (await rows).Where(x => q.Length >= SearchFrom ? Ui.Text(x, "order_no").Contains(q, StringComparison.OrdinalIgnoreCase) && Ui.Text(x, "order_status") != "building" : Ui.Text(x, "order_status") == key).DistinctBy(x => Ui.Text(x, "id")).ToList();
            return (latest: latest is null ? null : Ui.Rows(await latest, "orders"), tally: tally is null ? null : await tally, list, cut);
        }, data =>
        {
            if (data.latest is not null) recent = data.latest;
            if (data.tally is not null) counts = data.tally;
            else if (data.latest is not null) counts = counts.ToDictionary(x => x.Key, _ => (int?)null);
            counts[""] = recent.Count;
            if (data.list is not null && q.Length >= SearchFrom) { found = data.list; foundQuery = q; foundCut = data.cut; }
            else if (data.list is not null) { stateRows = data.list; loadedState = key; stateCut = data.cut; }
            else if (key.Length == 0) loadedState = "";
            states.SetCounts(counts);
            // A full refresh also reads the chosen order again: its state may have moved on.
            Bind(wide);
        });
        searching = false;
        if (!IsDisposed && HasLoadError) { Bind(); if (!HasLoaded) ShowEmpty("Chưa tải được đơn hàng", Status.Text, "Thử lại", async () => await RefreshAsync()); }
    }
    /// <summary>How many orders are in each state now, over every order the role may see.</summary>
    private async Task<Dictionary<string, int?>> Counts(CancellationToken token)
    {
        if (!warehouse)
        {
            var overview = await Api.GetAsync<JsonElement>("api/admin/overview", token);
            var all = Ui.Rows(overview, "orders").ToDictionary(x => Ui.Text(x, "order_status"), x => Kit.Int(x, "count"));
            return Items().Where(x => x.Key.Length > 0).ToDictionary(x => x.Key, x => (int?)all.GetValueOrDefault(x.Key));
        }
        // The warehouse has no order figures on its overview: ask the order list for each state's total. A state word
        // appears in no other field the warehouse receives, so the total is exact.
        var keys = Items().Where(x => x.Key.Length > 0).Select(x => x.Key).ToList();
        var totals = await Task.WhenAll(keys.Select(k => Api.GetAsync<JsonElement>($"api/admin/data/orders?q={Uri.EscapeDataString(k)}&page=1&pageSize=1", token)));
        return keys.Select((k, i) => (k, n: Kit.Int(totals[i], "totalCount"))).ToDictionary(x => x.k, x => (int?)x.n);
    }
    /// <summary>The orders for the screen as it stands, newest first. A row of the newest 200 carries more (hold and delivery times) and wins over the same order read elsewhere.</summary>
    private List<JournalOrder> Shown()
    {
        var q = Query;
        IEnumerable<JsonElement> pool;
        if (q.Length > 0)
        {
            // While the full search runs (or under three characters) the newest orders answer at once; the search adds the rest.
            var wider = foundQuery.Length > 0 && q.Contains(foundQuery, StringComparison.OrdinalIgnoreCase) ? found : [];
            pool = recent.Concat(wider).Where(x => Ui.Text(x, "order_no").Contains(q, StringComparison.OrdinalIgnoreCase));
        }
        else if (state.Length > 0) pool = loadedState == state ? recent.Where(x => Ui.Text(x, "order_status") == state).Concat(stateRows) : recent.Where(x => Ui.Text(x, "order_status") == state);
        else pool = recent;
        return pool.DistinctBy(x => Ui.Text(x, "id")).Select(JournalOrder.From).OrderByDescending(x => x.Created ?? DateTimeOffset.MinValue).ThenBy(x => x.Code, StringComparer.Ordinal).ToList();
    }
    private void Bind(bool reloadPreview = false)
    {
        if (disposing || IsDisposed) return;
        var q = Query;
        var list = Shown();
        states.Select(q.Length > 0 ? null : state);
        journal.Fill(list, money, approver);
        // The search box tells what it read: a complete search, one still on its way, or too few characters to send.
        var whole = q.Length >= SearchFrom && foundQuery == q;
        if (q.Length > 0)
        {
            listCard.Title = $"Tra mã «{(q.Length > 24 ? q[..24] + "…" : q)}»";
            listCard.SetPill(Kit.N(list.Count) + " đơn", Tone.Info);
            listCard.Note = q.Length < SearchFrom ? $"trong {Kit.N(recent.Count)} đơn gần đây · gõ từ {SearchFrom} ký tự để tra tất cả" : whole ? (foundCut ? "quá nhiều kết quả · gõ thêm ký tự" : "trong toàn bộ đơn bạn được xem") : "đang tra toàn bộ đơn…";
        }
        else
        {
            var number = state.Length == 0 ? recent.Count : states.Count(state) ?? list.Count;
            listCard.Title = Title(state);
            listCard.SetPill(Kit.N(number) + " đơn", state.Length == 0 ? Tone.Neutral : OrderPreview.ToneOf(state));
            listCard.Note = state.Length == 0 ? "200 đơn mới nhất · mới nhất ở trên" : loadedState != state ? "đang tải…" : stateCut ? $"đang hiện {Kit.N(list.Count)} đơn · tra mã để mở đơn khác" : "mới nhất ở trên";
        }
        empty.Visible = list.Count == 0 && HasLoaded;
        if (empty.Visible)
        {
            if (q.Length > 0 && (whole || q.Length < SearchFrom)) empty.Set("Không có đơn mang mã này", q.Length < SearchFrom ? $"Chưa thấy trong {Kit.N(recent.Count)} đơn gần đây. Gõ đủ {SearchFrom} ký tự trở lên để tra trong toàn bộ đơn." : "Đã tra trong toàn bộ đơn bạn được xem. Kiểm tra lại mã trên hóa đơn hoặc tin nhắn của khách.", "Xóa từ khóa", () => search.Box.Clear());
            else if (q.Length > 0) empty.Set("Đang tra mã đơn…", "Đang tìm trong toàn bộ đơn bạn được xem.");
            else empty.Set("Không có đơn " + Title(state).ToLowerInvariant(), state.Length == 0 ? "Đơn mới sẽ hiện ở đây. Bấm F5 để cập nhật." : "Nhóm này đang trống.", state.Length == 0 ? "" : "Xem đơn gần đây", state.Length == 0 ? null : async () => { states.Select(""); await SelectStateAsync(""); });
            empty.BringToFront();
        }
        if (journal.Current is { } current) { if (reloadPreview || preview.OrderId != current.Id) _ = PreviewAsync(current); }
        else { _ = preview.ShowAsync(null); preview.ShowEmpty("Chưa chọn đơn", list.Count == 0 ? "Không có đơn trong danh sách bên trái." : "Chọn một đơn để xem người nhận, hàng và thanh toán."); }
        if (sent.Length > 0) { Status.ForeColor = sentWarning ? Ui.Warning : Ui.Success; Status.Text = sent; }
        else if (!HasLoadError) { Status.ForeColor = Ui.Muted; Status.Text = (HasLoaded ? $"Cập nhật {DateTime.Now:HH:mm} · " : "") + "↑↓ chọn đơn · Enter mở chi tiết · Ctrl+F tra mã · F5 làm mới"; }
        ArrangeList();
    }
    private bool sentWarning;
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null) { empty.Set(heading, text, action, run); empty.Visible = true; empty.BringToFront(); }

    // ------------------------------------------------------------------ layout
    protected override void Arrange(Rectangle area)
    {
        // While an order is open over the page, nothing under it is laid out or reachable.
        if (ActiveDetail is not null) { foreach (var c in new Control[] { states, listCard, preview }) c.Visible = false; return; }
        var gap = this.S(Compact ? 8 : 12);
        var width = this.Logical(area.Width);
        stacked = width < 860;
        // The state column sits on the paper beside the journal; on a narrow page it folds into one button above it.
        states.Collapsed = stacked;
        var rail = stacked ? 0 : this.S(width >= 1400 ? 212 : width >= 1180 ? 204 : 172);
        // At 1536 points (1920 at 125%) a 400 panel leaves the journal room for a long code and its total on one line.
        var side = this.S(width >= 1400 ? 420 : width >= 1180 ? 400 : 350);
        var top = area.Top;
        if (stacked)
        {
            states.Visible = !detailOpen;
            states.SetBounds(area.Left, top, Math.Min(area.Width, Math.Max(this.S(200), states.CollapsedWidth)), this.S(38));
            top += this.S(38) + gap;
        }
        else
        {
            states.Visible = true;
            states.SetBounds(area.Left, area.Top, rail, Math.Min(area.Height, states.PreferredHeight));
        }
        var listLeft = stacked ? area.Left : area.Left + rail + gap;
        var listWidth = stacked ? area.Width : area.Width - rail - side - gap * 2;
        listCard.Visible = !stacked || !detailOpen;
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        listCard.SetBounds(listLeft, top, listWidth, Math.Max(this.S(120), area.Bottom - top));
        preview.SetBounds(stacked ? area.Left : area.Right - side, stacked ? area.Top : area.Top, stacked ? area.Width : side, stacked ? area.Height : area.Height);
        FitHint();
    }
    private void FitHint()
    {
        var room = search.Box.ClientSize.Width - this.S(4);
        var hint = new[] { "Tra mã đơn trong toàn bộ đơn", "Tra mã đơn", "Tìm" }.First(x => x == "Tìm" || TextRenderer.MeasureText(x, search.Box.Font).Width <= room);
        if (search.Box.PlaceholderText != hint) search.Box.PlaceholderText = hint;
    }
    private void ArrangeList()
    {
        var header = this.S(48);
        var inner = new Rectangle(this.S(2), header, listCard.Width - this.S(4), Math.Max(0, listCard.Height - header - this.S(4)));
        journal.Bounds = empty.Bounds = inner;
    }

    // ------------------------------------------------------------------ the chosen order
    private async Task PreviewAsync(JournalOrder? order)
    {
        if (disposing) return;
        if (order is null) { await preview.ShowAsync(null); return; }
        await preview.ShowAsync(order.Id);
    }
    private void ShowNextStep()
    {
        if (preview.Data is not { } data) return;
        var status = preview.State;
        var issue = status == "pending" ? ApprovalIssue(data) : null;
        var transfer = approver && AwaitsTransfer(data);
        var (text, tone) = status switch
        {
            "pending" when warehouse => ("Chờ nhân viên đơn xác nhận. Kho bàn giao sau khi đơn được xác nhận.", Tone.Info),
            "pending" when transfer => ($"Chờ khách chuyển khoản {Ui.Money(Due(data).ToString(CultureInfo.InvariantCulture))}, nội dung là mã đơn. Khi tài khoản cửa hàng đã nhận đủ tiền, bấm Đã nhận tiền · Duyệt.", Tone.Warn),
            "pending" => issue is null ? ("Đủ điều kiện duyệt. Bấm Duyệt đơn để duyệt ngay tại đây.", Tone.Good) : (issue, Tone.Warn),
            "reconciliation" => ("Tiền về sau khi đơn hết hạn. Mở chi tiết để hoàn tiền cho khách.", Tone.Bad),
            "confirmed" when shipper => ("Đơn đã duyệt. Bấm Bàn giao hàng để xuất kho, phát hành hóa đơn và tạo vận đơn.", Tone.Info),
            "confirmed" => ("Đang chờ kho bàn giao. Bạn có thể mở chi tiết để theo dõi.", Tone.Info),
            "handed_off" when warehouse => ("Kho đã bàn giao. Nhân viên đơn cập nhật giao hàng và thu tiền.", Tone.Accent),
            "handed_off" => ("Đã bàn giao. Mở chi tiết để cập nhật giao hàng và thu tiền.", Tone.Accent),
            "completed" => ("Đơn đã hoàn tất. Mở chi tiết để xem hóa đơn và lịch sử giao nhận.", Tone.Good),
            "cancelled" => ("Đơn đã hủy trước bàn giao.", Tone.Neutral),
            "expired" => ("Đơn hết hạn giữ hàng trước khi được xác nhận.", Tone.Neutral),
            _ => ("Mở chi tiết để xem đơn.", Tone.Neutral)
        };
        preview.Footer.Notice.Show(text, tone);
        // A pending order that cannot be approved yet gets no approve button at all: the notice says what it waits for.
        preview.Footer.Show(confirm, status == "pending" && approver && (issue is null || transfer));
        confirm.Text = confirm.AccessibleName = transfer ? "Đã nhận tiền · Duyệt" : "Duyệt đơn";
        confirm.Enabled = !confirming;
        preview.Footer.Show(handoff, status == "confirmed" && shipper);
        handoff.Enabled = !confirming;
        preview.Footer.Show(open, true);
        open.Text = open.AccessibleName = status switch { "reconciliation" when approver => "Hoàn tiền cho khách", "handed_off" when approver => "Cập nhật giao hàng", _ => "Mở chi tiết" };
        preview.Refit();
    }
    private async Task OpenAsync()
    {
        if (confirming || journal.SelectedKey is not { } id) return;
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); return; }
        await OpenOrder(id);
    }
    private async Task ConfirmAsync(string id)
    {
        if (confirming || !approver) return;
        confirming = true; journal.Busy = true;
        string? next = null;
        var done = false;
        using (Ui.Busy(confirm, "Đang duyệt…"))
        {
            try
            {
                // Read again so the decision uses the latest state, with the same guard as the order screen.
                var data = await Api.GetAsync<JsonElement>("api/orders/" + id);
                if (IsDisposed) return;
                var number = Ui.Text(data.GetProperty("order"), "order_no");
                if (AwaitsTransfer(data))
                {
                    // A bank transfer: the shop says the money arrived, which records it and approves in one step.
                    var due = Ui.Money(Due(data).ToString(CultureInfo.InvariantCulture));
                    using var dialog = new StepConfirmForm("Ghi nhận chuyển khoản và duyệt?", $"Chỉ xác nhận khi tài khoản cửa hàng đã nhận đủ tiền với nội dung chuyển khoản là mã đơn {number}. Đơn được duyệt ngay sau khi ghi nhận.", due, "Đã nhận tiền · Duyệt", false, async () =>
                    {
                        await CollectTransferAsync(data, id);
                        await ApproveAsync(id);
                        return "";
                    });
                    ActiveDialog = dialog;
                    try { done = await dialog.ShowDialogAsync(FindForm() ?? (IWin32Window)this) == DialogResult.OK; }
                    finally { ActiveDialog = null; }
                    if (done)
                    {
                        next = state == "pending" && Query.Length == 0 ? journal.Neighbour : id;
                        sent = $"Đã ghi nhận {due} và duyệt {number}." + (shipper ? " Bước tiếp: bàn giao hàng (nhóm Chờ bàn giao)." : " Kho sẽ bàn giao ở bước sau.");
                        sentWarning = false;
                    }
                }
                else if (ApprovalIssue(data) is { } issue) { sent = number + ": " + issue; sentWarning = true; preview.Footer.Notice.Show(issue, Tone.Bad); preview.Refit(); Status.ForeColor = Ui.Warning; Status.Text = sent; }
                else
                {
                    await ApproveAsync(id);
                    // In the pending group the order leaves the list: the work moves to the next one. Elsewhere it stays, one step further.
                    next = state == "pending" && Query.Length == 0 ? journal.Neighbour : id;
                    sent = shipper ? $"Đã duyệt {number}. Bước tiếp: bàn giao hàng (nhóm Chờ bàn giao)." : $"Đã duyệt {number}. Kho sẽ bàn giao và phát hành hóa đơn ở bước sau.";
                    sentWarning = false;
                    done = true;
                }
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                preview.Footer.Notice.Show(Ui.Error(ex) + (ex is HttpRequestException or OperationCanceledException ? " Chưa xác định kết quả, hãy làm mới trước khi thử lại." : ""), Tone.Bad);
                preview.Refit();
            }
            finally { confirming = false; if (!IsDisposed) journal.Busy = false; }
        }
        if (IsDisposed || !done) return;
        if (next is not null) journal.SelectKey(next);
        await RefreshAsync();
        if (!IsDisposed) { if (next is not null) journal.SelectKey(next, true); journal.Focus(); }
    }
    /// <summary>
    /// Hands the chosen order over from the panel (owner and warehouse, D144): asked first, since stock leaves and the
    /// invoice is issued; the order then moves to the handed-over group and the next order is chosen.
    /// </summary>
    private async Task HandoffAsync(string id)
    {
        if (confirming || !shipper) return;
        var number = preview.Code;
        confirming = true; journal.Busy = true;
        var done = false;
        try
        {
            var input = new { orderId = id };
            using var dialog = new StepConfirmForm("Bàn giao đơn " + number + "?", "Hàng được trừ khỏi kho, hóa đơn được phát hành và vận đơn được tạo. Sau bước này không hủy đơn được nữa.", "", "Bàn giao hàng", false, async () =>
            {
                var result = await Api.CommandAsync("handoff", input, Api.PendingCommands.For("handoff", input));
                Api.PendingCommands.Succeeded("handoff", input);
                return Ui.Text(result, "invoiceNo");
            });
            if (await dialog.ShowDialogAsync(FindForm() ?? (IWin32Window)this) == DialogResult.OK)
            {
                sent = $"Đã bàn giao {number}, phát hành hóa đơn {dialog.Result}. Bước tiếp: giao cho khách (mở chi tiết đơn).";
                sentWarning = false; done = true;
            }
        }
        finally { confirming = false; if (!IsDisposed) journal.Busy = false; }
        if (IsDisposed || !done) return;
        var next = state == "confirmed" && Query.Length == 0 ? journal.Neighbour : id;
        if (next is not null) journal.SelectKey(next);
        await RefreshAsync();
        if (!IsDisposed) { if (next is not null) journal.SelectKey(next, true); journal.Focus(); }
    }
    private async Task ApproveAsync(string id)
    {
        var input = new { orderId = id };
        await Api.CommandAsync("confirm_order", input, Api.PendingCommands.For("confirm_order", input));
        Api.PendingCommands.Succeeded("confirm_order", input);
    }
    /// <summary>Records the transfer of an order as received: the attempt already waiting, or a new one, for the exact sum due.</summary>
    private async Task CollectTransferAsync(JsonElement data, string id)
    {
        var waiting = Ui.Rows(data, "attempts").LastOrDefault(a => Ui.Text(a, "status") == "pending");
        var attemptId = Ui.Text(waiting, "id"); var amount = Ui.Text(waiting, "requested_amount_vnd");
        if (attemptId.Length == 0)
        {
            var start = new Dictionary<string, object?> { ["orderId"] = id };
            var created = await Api.CommandAsync("start_payment", start, Api.PendingCommands.For("start_payment", start));
            Api.PendingCommands.Succeeded("start_payment", start);
            attemptId = Ui.Text(created, "id"); amount = Ui.Text(created, "requested_amount_vnd");
        }
        if (amount != Due(data).ToString(CultureInfo.InvariantCulture))
            throw new InvalidOperationException($"Số tiền cần thu đã đổi thành {Ui.Money(amount)}. Đóng hộp này và bấm Làm mới.");
        var record = new Dictionary<string, object?> { ["attemptId"] = attemptId, ["amountVnd"] = amount, ["outcome"] = "success" };
        await Api.CommandAsync("record_payment", record, Api.PendingCommands.For("record_payment", record));
        Api.PendingCommands.Succeeded("record_payment", record);
    }
    /// <summary>The money still owed on an order before it ships: the cash planned on its units less the cash received.</summary>
    internal static decimal Due(JsonElement data)
    {
        static decimal Amount(JsonElement x, string key) => decimal.TryParse(Ui.Text(x, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        return Ui.Rows(data, "units").Sum(x => Amount(x, "cash_planned_vnd")) - Ui.Rows(data, "receipts").Where(x => Ui.Text(x, "tender_kind") == "cash_demo").Sum(x => Amount(x, "amount_vnd"));
    }
    /// <summary>A bank-transfer order still waiting for its money and still within its hold: the shop can confirm receipt.</summary>
    internal static bool AwaitsTransfer(JsonElement data)
    {
        var order = data.GetProperty("order");
        return Ui.Text(order, "order_status") == "pending" && Ui.Text(order, "payment_method") == "banking" && Due(data) > 0
            && !(DateTimeOffset.TryParse(Ui.Text(order, "expires_at"), out var expiry) && expiry <= DateTimeOffset.UtcNow);
    }
    internal static string? ApprovalIssue(JsonElement data)
    {
        var order=data.GetProperty("order");
        if(Ui.Text(order,"order_status")!="pending")return "Đơn không còn chờ duyệt.";
        if(DateTimeOffset.TryParse(Ui.Text(order,"expires_at"),out var expiry)&&expiry<=DateTimeOffset.UtcNow)return "Đã hết hạn giữ hàng. Làm mới danh sách để cập nhật.";
        if(Ui.Text(order,"payment_method")=="cod")return null;
        if(!data.TryGetProperty("units",out var units)||units.ValueKind!=JsonValueKind.Array||units.GetArrayLength()==0)return "Cần kiểm tra phân bổ thanh toán trong chi tiết đơn.";
        static decimal Amount(JsonElement x,string key)=>decimal.TryParse(Ui.Text(x,key),System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out var n)?n:0;
        var due=units.EnumerateArray().Sum(x=>Amount(x,"cash_planned_vnd"));var paid=Ui.Rows(data,"receipts").Where(x=>Ui.Text(x,"tender_kind")=="cash_demo").Sum(x=>Amount(x,"amount_vnd"));
        return due==paid?null:Ui.Text(order,"payment_method")=="banking"?"Chờ khách chuyển khoản. Khi tiền đã về, bấm Đã nhận tiền · Duyệt.":"Chờ khách thanh toán trên web. Đơn duyệt được ngay khi tiền về.";
    }
    internal static string StateLabel(string state)=>state switch{"pending"=>"Chờ xử lý","confirmed"=>"Đã xác nhận","handed_off"=>"Đã bàn giao","in_transit"=>"Đang giao","delivered"=>"Đã giao","completed"=>"Hoàn tất","reconciliation"=>"Cần kiểm tra thanh toán","cancelled"=>"Đã hủy","failed"=>"Thất bại","returned"=>"Đã thu hồi","success"=>"Thành công","expired"=>"Hết hạn",""=>"Chưa ghi nhận",_=>state};
    /// <summary>Chooses an order already in the journal and opens it; for checks and links that know the order is listed.</summary>
    internal void SelectAndOpen(string orderId)
    {
        if (!journal.SelectKey(orderId)) throw new InvalidOperationException("Order is absent from the native list or outside staff scope: " + orderId);
        _ = OpenOrder(orderId);
    }
    // Also used by links from other screens, where the order may not be in the loaded list.
    internal Task OpenOrder(string id)
    {
        if (ActiveDetail is not null) return Task.CompletedTask;
        typing.Stop();
        preview.Stop();
        var form = new OrderDetailForm(Api, id) { TopLevel = false, FormBorderStyle = FormBorderStyle.None, Dock = DockStyle.Fill };
        ActiveDetail = form;
        if (OpenPayment is { } go) form.OpenPayments = async orderId => { form.Close(); await go(orderId); };
        // The order covers the whole page; what was under it comes back as it was, the search and the chosen order included.
        covered = Controls.Cast<Control>().Where(c => c.Visible).ToList();
        foreach (var c in covered) c.Visible = false;
        Controls.Add(form); form.BringToFront();
        form.FormClosed += async (_, _) =>
        {
            ActiveDetail = null; Controls.Remove(form); form.Dispose();
            if (IsDisposed) return;
            foreach (var c in covered.Except([states, listCard, preview])) c.Visible = true;
            covered = [];
            detailOpen = false; Rearrange(); Ui.Pulse(this);
            await RefreshAsync();
            if (!IsDisposed) journal.Focus();
        };
        form.Show(); Ui.Pulse(form);
        return Task.CompletedTask;
    }
    /// <summary>The form open to place an order for a customer, if any.</summary>
    internal OrderCreateForm? ActiveCreate { get; private set; }
    /// <summary>From the customer file: the create form with that customer already chosen.</summary>
    internal Task CreateForAsync(string customerId) => CreateAsync(customerId);
    private async Task CreateAsync(string? customerId = null)
    {
        if (create is null || !create.Enabled || confirming || ActiveCreate is not null || ActiveDetail is not null) return;
        List<JsonElement> customers, products; var cut = false;
        using (Ui.Busy(create, "Đang mở…"))
        {
            try
            {
                var people = Kit.AllRows(Api, "customers", "", 10, CancellationToken.None, t => cut = t);
                var goods = Kit.AllRows(Api, "products", "", 10, CancellationToken.None);
                await Task.WhenAll(people, goods);
                customers = await people; products = await goods;
                // A customer beyond the first 1,000 is read by name of their id.
                if (customerId is not null && customers.All(x => Ui.Text(x, "id") != customerId))
                    customers.Add((await Api.GetAsync<JsonElement>("api/admin/customers/" + Uri.EscapeDataString(customerId))).GetProperty("customer"));
            }
            catch (Exception ex) { if (!IsDisposed) { Status.ForeColor = Ui.Danger; Status.Text = "Chưa mở được biểu mẫu tạo đơn: " + Ui.Error(ex); } return; }
        }
        if (IsDisposed) return;
        using var form = new OrderCreateForm(Api, customers, cut, products, customerId);
        ActiveCreate = form;
        DialogResult result;
        try { result = await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
        finally { ActiveCreate = null; }
        if (IsDisposed || result is not (DialogResult.OK or DialogResult.Abort)) return;
        // Closed while the reply was lost: the order may be there, so the list is read again and says so.
        sent = result == DialogResult.OK ? $"Đã tạo đơn {form.Code} cho {form.CustomerName}." : "Chưa rõ đơn vừa gửi đã được tạo chưa. Xem nhóm Chờ xác nhận trước khi tạo lại.";
        sentWarning = result != DialogResult.OK;
        if (result == DialogResult.OK) { await OpenOrder(form.OrderId); return; }
        state = "pending"; states.Select(state); await RefreshAsync();
    }
    /// <summary>The collect-and-approve question open over the list, if any.</summary>
    internal Form? ActiveDialog { get; private set; }
    internal override bool CanLeave() => !confirming && ActiveCreate is null && ActiveDialog is null && ActiveDetail?.ActiveCommand is null && ActiveDetail?.ActiveDialog is null;
    internal override bool HasPendingWrite => confirming || ActiveCreate is { Busy: true };
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F) && ActiveDetail is null) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == Keys.Escape && ActiveDetail is not null) { ActiveDetail.Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed && !disposing) { disposing = true; typing.Stop(); typing.Dispose(); } base.Dispose(managed); }
}
