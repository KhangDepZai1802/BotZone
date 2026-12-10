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
    private readonly bool money, approver, warehouse;
    private readonly OrderStates states = new("orderStates");
    private readonly Card listCard = new() { Name = "orderJournalCard" };
    private readonly OrderJournal journal = new("orderJournal", "Sổ đơn hàng");
    private readonly EmptyPanel empty = new("ordersEmpty");
    private readonly SearchField search = new("orderSearch", "Tra mã đơn trong toàn bộ đơn");
    private readonly FixedHost searchHost;
    private readonly OrderPreview preview;
    private readonly Button confirm, open;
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
        Subtitle = warehouse ? "Đơn chờ bàn giao theo ngày, mới nhất ở trên. Bàn giao trong chi tiết đơn; tra mã để mở đơn bất kỳ." : "Đơn theo ngày, mới nhất ở trên, với bước đơn đã đi tới. Tra mã để mở cả đơn cũ ngoài 200 đơn gần đây.";
        search.Box.AccessibleName = "Tìm mã đơn";
        search.Box.AccessibleDescription = $"Từ {SearchFrom} ký tự, tra trong toàn bộ đơn bạn được xem";
        searchHost = AddAction(new FixedHost(search, 330, 38, share: .3f) { Name = "orderSearchHost" });
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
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
        confirm = preview.Footer.Add(Ui.Button("Duyệt nhanh", async (_, _) => { if (journal.SelectedKey is { } id) await ConfirmAsync(id); }, true));
        confirm.Name = "confirmOrder";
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
        : [new("", "Gần đây", Tone.Neutral), new("pending", "Chờ xác nhận", Tone.Warn), new("confirmed", "Chờ kho bàn giao", Tone.Info, false, "Chờ kho"), new("reconciliation", "Cần đối soát", Tone.Bad), new("handed_off", "Đã bàn giao", Tone.Accent), new("completed", "Hoàn tất", Tone.Good), new("expired", "Hết hạn", Tone.Neutral, true), new("cancelled", "Đã hủy", Tone.Neutral)];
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
        var (text, tone) = status switch
        {
            "pending" when warehouse => ("Chờ nhân viên đơn xác nhận. Kho bàn giao sau khi đơn được xác nhận.", Tone.Info),
            "pending" => issue is null ? ("Đủ điều kiện xác nhận đơn.", Tone.Good) : (issue, Tone.Warn),
            "reconciliation" => ("Tiền thu chưa khớp đơn. Mở chi tiết để đối soát khoản thu.", Tone.Bad),
            "confirmed" when warehouse => ("Đơn đã xác nhận, đang chờ kho bàn giao.", Tone.Info),
            "confirmed" => ("Đang chờ kho bàn giao. Bạn có thể mở chi tiết để theo dõi.", Tone.Info),
            "handed_off" when warehouse => ("Kho đã bàn giao. Nhân viên đơn cập nhật giao hàng và thu tiền.", Tone.Accent),
            "handed_off" => ("Kho đã bàn giao. Mở chi tiết để cập nhật giao hàng và thu tiền.", Tone.Accent),
            "completed" => ("Đơn đã hoàn tất. Mở chi tiết để xem hóa đơn và lịch sử giao nhận.", Tone.Good),
            "cancelled" => ("Đơn đã hủy trước bàn giao.", Tone.Neutral),
            "expired" => ("Đơn hết hạn giữ hàng trước khi được xác nhận.", Tone.Neutral),
            _ => ("Mở chi tiết để xem đơn.", Tone.Neutral)
        };
        preview.Footer.Notice.Show(text, tone);
        preview.Footer.Show(confirm, status == "pending" && approver);
        confirm.Enabled = issue is null && !confirming;
        preview.Footer.Show(open, true);
        open.Text = open.AccessibleName = status switch { "reconciliation" when approver => "Kiểm tra thanh toán", "handed_off" when approver => "Cập nhật giao hàng", "confirmed" when warehouse => "Bàn giao hàng", _ => "Mở chi tiết" };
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
                if (ApprovalIssue(data) is { } issue) { sent = number + ": " + issue; sentWarning = true; preview.Footer.Notice.Show(issue, Tone.Bad); preview.Refit(); Status.ForeColor = Ui.Warning; Status.Text = sent; }
                else
                {
                    var input = new { orderId = id };
                    await Api.CommandAsync("confirm_order", input, Api.PendingCommands.For("confirm_order", input));
                    Api.PendingCommands.Succeeded("confirm_order", input);
                    // In the pending group the order leaves the list: the work moves to the next one. Elsewhere it stays, one step further.
                    next = state == "pending" && Query.Length == 0 ? journal.Neighbour : id;
                    sent = $"Đã duyệt {number}. Kho sẽ chọn số máy, bàn giao và phát hành hóa đơn ở bước sau.";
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
    internal static string? ApprovalIssue(JsonElement data)
    {
        var order=data.GetProperty("order");
        if(Ui.Text(order,"order_status")!="pending")return "Đơn không còn chờ duyệt.";
        if(DateTimeOffset.TryParse(Ui.Text(order,"expires_at"),out var expiry)&&expiry<=DateTimeOffset.UtcNow)return "Đã hết hạn giữ hàng. Làm mới danh sách để cập nhật.";
        if(Ui.Text(order,"payment_method")=="cod")return null;
        if(!data.TryGetProperty("units",out var units)||units.ValueKind!=JsonValueKind.Array||units.GetArrayLength()==0)return "Cần kiểm tra phân bổ thanh toán trong chi tiết đơn.";
        static decimal Amount(JsonElement x,string key)=>decimal.TryParse(Ui.Text(x,key),System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out var n)?n:0;
        var due=units.EnumerateArray().Sum(x=>Amount(x,"cash_planned_vnd"));var paid=Ui.Rows(data,"receipts").Where(x=>Ui.Text(x,"tender_kind")=="cash_demo").Sum(x=>Amount(x,"amount_vnd"));
        return due==paid?null:"Chưa thu đủ tiền thanh toán trước. Mở chi tiết để đối soát.";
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
    internal override bool CanLeave() => !confirming && ActiveDetail?.ActiveCommand is null;
    internal override bool HasPendingWrite => confirming;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F) && ActiveDetail is null) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == Keys.Escape && ActiveDetail is not null) { ActiveDetail.Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed && !disposing) { disposing = true; typing.Stop(); typing.Dispose(); } base.Dispose(managed); }
}

internal sealed class OrderDetailForm:Form
{
    private readonly OrderProgress progress=new();
    private readonly ApiClient api;private readonly string orderId;private readonly FlowLayoutPanel actions=Ui.Bar();private readonly Label header=new BusyLabel{Text="Đang tải đơn…",AutoSize=true,Padding=new Padding(20,6,0,8),ForeColor=Ui.Ink};private readonly TabControl tabs=Ui.Tabs();private readonly CommandKeys keys;private readonly CancellationTokenSource cancel=new();private bool busy;
    private CancellationTokenSource? pendingRead;private long generation;private JsonElement currentOrder;private bool cleaned;
    internal NativeCommandForm? ActiveCommand{get;private set;}
    internal string? CurrentState{get;private set;}
    /// <summary>Opens the payments page on this order. Unset where the order is shown over another dialog: there is no page to go to.</summary>
    internal Func<string,Task>? OpenPayments;
    internal string StatusText=>header.Text;
    public OrderDetailForm(ApiClient api,string orderId){this.api=api;keys=api.PendingCommands;this.orderId=orderId;Text="Chi tiết / xử lý đơn";Size=new Size(1100,730);MinimumSize=new Size(680,430);AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterParent;actions.Controls.Add(Ui.Button("← Quay lại",(_,_)=>Close()));actions.Controls.Add(Ui.Button("Làm mới",async(_,_)=>await LoadAsync()));Controls.Add(Ui.Vertical(Ui.PageHeader("Chi tiết đơn hàng",""),header,progress,actions,tabs));Shown+=async(_,_)=>await LoadAsync();Ui.Prepare(this);}
    protected override void Dispose(bool disposing){if(disposing&&!cleaned){cleaned=true;++generation;cancel.Cancel();pendingRead?.Cancel();pendingRead?.Dispose();pendingRead=null;cancel.Dispose();}base.Dispose(disposing);}
    private IWin32Window DialogOwner => TopLevel ? this : TopLevelControl as Form ?? this;
    private async Task LoadAsync()
    {
        pendingRead?.Cancel();pendingRead?.Dispose();pendingRead=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);var token=pendingRead.Token;var current=++generation;((BusyLabel)header).IsBusy=true;
        try
        {
            var data=await api.GetAsync<JsonElement>("api/orders/"+orderId,token);if(IsDisposed||current!=generation)return;var order=data.GetProperty("order");currentOrder=order.Clone();var state=Ui.Text(order,"orderStatus","order_status");var role=api.Actor?.Role;
            CurrentState=state;progress.SetState(state);
            header.ForeColor=Ui.Ink;header.Text=$"{Ui.Text(order,"orderNo","order_no")} · {OrdersView.StateLabel(state)}"+(role=="warehouse_staff"?"":" · "+Ui.Money(Ui.Text(order,"totalVnd","total_vnd")));
            foreach(Control control in actions.Controls.Cast<Control>().ToArray())control.Dispose();actions.Controls.Clear();var back=Ui.Button("← Quay lại",(_,_)=>Close());actions.Controls.Add(back);CancelButton=back;actions.Controls.Add(Ui.Button("Làm mới",async(_,_)=>await LoadAsync()));
            if(role is "owner" or "order_staff")
            {
                if(state=="pending")Action("Xác nhận / nhận xử lý","confirm_order",new{orderId});
                if(state is "pending" or "confirmed")Action("Hủy trước bàn giao","cancel_order",new{orderId});
                var shipment=Ui.Rows(data,"shipments").LastOrDefault();var shipping=Ui.Text(shipment,"status");
                if(shipping is "handed_off" or "failed")Action("Đang giao demo","shipment_event",new{orderId,status="in_transit"});
                if(shipping=="in_transit")Action("Giao thành công demo","shipment_event",new{orderId,status="delivered"});
                if(shipping is "handed_off" or "in_transit")Action("Giao thất bại demo","shipment_event",new{orderId,status="failed"});
                if(shipping=="failed")Action("Hàng giao thất bại đã thu hồi","shipment_event",new{orderId,status="returned"});
                // Money is recorded on the payments page, never here: this opens it on this order's attempt or on the order itself.
                // Same checks as the server: COD only once delivered, and nothing once a receipt has paid the order.
                var method=Ui.Text(order,"paymentMethod","payment_method");var paid=Ui.Rows(data,"receipts").Any(r=>Ui.Text(r,"tender_kind")=="cash_demo");
                if(OpenPayments is {} openPayments&&method is "cod" or "banking"&&state is not("cancelled" or "completed")&&(method!="cod"||!string.IsNullOrEmpty(Ui.Text(order,"delivered_at")))&&!paid){var reconcile=Ui.Button("Đối soát khoản thu",async(_,_)=>await openPayments(orderId));reconcile.Name="reconcileOrderPayment";reconcile.AccessibleDescription="Mở trang Thanh toán, chọn sẵn khoản của đơn này";actions.Controls.Add(reconcile);}
            }
            if(role=="warehouse_staff"&&state=="confirmed")Action("Bàn giao hàng","handoff",new{orderId});
            if(role=="owner"&&state=="cancelled")Action("Hoàn tiền đơn đã hủy","execute_refund",new{orderId,outcome="success"});
            if(data.TryGetProperty("invoice",out var inv)&&inv.ValueKind==JsonValueKind.Object&&Guid.TryParse(Ui.Text(inv,"id"),out var invoiceId))actions.Controls.Add(Ui.Button("Mở hóa đơn",async(_,_)=>{using var f=new InvoiceDetailForm(api,invoiceId);await f.ShowDialogAsync(DialogOwner);}));
            BuildSections(data,order,role);
        }
        catch(OperationCanceledException){}catch(Exception ex){if(!IsDisposed&&current==generation){header.Text=Ui.Error(ex)+" Chọn Làm mới để thử lại.";header.ForeColor=Ui.Danger;}}finally{if(!IsDisposed&&current==generation)((BusyLabel)header).IsBusy=false;}
    }
    private void BuildSections(JsonElement data,JsonElement order,string? role)
    {
        var selected=tabs.SelectedTab?.Text;foreach(TabPage page in tabs.TabPages.Cast<TabPage>().ToArray())page.Dispose();tabs.TabPages.Clear();
        void Add(string title,params Control[] controls){var page=new TabPage(title);var content=Ui.Vertical(controls);content.Padding=new Padding(12);page.Controls.Add(content);tabs.TabPages.Add(page);}
        var units=Ui.Rows(data,"units");var allocations=Ui.Button($"Serial / phân bổ ({units.Count})",async(_,_)=>await OpenRecords("Serial / phân bổ từng món","units",units));allocations.Enabled=units.Count>0;
        var information=Ui.Button("Thông tin hồ sơ",async(_,_)=>{using var detail=new RecordDetailForm(order,"Thông tin đơn hàng");await detail.ShowDialogAsync(DialogOwner);});
        Add("Hàng hóa",Ui.Bar(allocations,information),OrderGrid("items",Ui.Rows(data,"items")));
        if(role!="warehouse_staff")
        {
            var receipts=Ui.Rows(data,"receipts");var attempts=Ui.Rows(data,"attempts");
            var amount=receipts.Sum(x=>decimal.TryParse(Ui.Text(x,"amount_vnd"),out var value)?value:0);
            var summary=Ui.Label(ModuleView.ValueLabel("payment_method",Ui.Text(order,"payment_method","paymentMethod"))+" · "+(receipts.Count==0?"Chưa ghi nhận khoản thu":$"{receipts.Count} khoản thu · {Ui.Money(amount.ToString(System.Globalization.CultureInfo.InvariantCulture))}"));
            var history=Ui.Button($"Lần thanh toán ({attempts.Count})",async(_,_)=>await OpenRecords("Lần thanh toán","attempts",attempts));history.Enabled=attempts.Count>0;
            var help=Ui.Button("Cách đối soát",(_,_)=>Ui.ShowInformation(DialogOwner,"Đối soát khoản thu","Khoản thu được ghi ở Đơn & thanh toán › Thanh toán mô phỏng, riêng với trạng thái giao hàng. Nút «Đối soát khoản thu» mở trang đó và chọn sẵn khoản của đơn này. Với COD, chỉ đối soát sau khi đã giao; trạng thái bàn giao không xác nhận đã thu tiền."));
            Add("Thanh toán",summary,Ui.Bar(history,help),receipts.Count>0?OrderGrid("receipts",receipts):new Panel{BackColor=Ui.Paper});
        }
        var shipments=Ui.Rows(data,"shipments");var events=shipments.SelectMany(x=>x.TryGetProperty("events",out var value)&&value.ValueKind==JsonValueKind.Array?value.EnumerateArray().Select(e=>e.Clone()):Enumerable.Empty<JsonElement>()).ToList();
        var deliveryActions=Ui.Bar();
        var delivery=Ui.Label("Chưa có địa chỉ trong hồ sơ.");
        if(order.TryGetProperty("address_snapshot",out var address)&&address.ValueKind==JsonValueKind.Object)
        {
            delivery.Text=string.Join(" · ",new[]{Ui.Text(address,"recipient","name"),Ui.Text(address,"phone")}.Where(x=>x.Length>0))+Environment.NewLine+string.Join(", ",new[]{Ui.Text(address,"addressLine","address_line","address"),Ui.Text(address,"ward"),Ui.Text(address,"province","city")}.Where(x=>x.Length>0));
            deliveryActions.Controls.Add(Ui.Button("Địa chỉ đầy đủ",async(_,_)=>{using var detail=new RecordDetailForm(address,"Địa chỉ giao hàng");await detail.ShowDialogAsync(DialogOwner);}));
        }
        if(events.Count>0)deliveryActions.Controls.Add(Ui.Button($"Lịch sử giao nhận ({events.Count})",async(_,_)=>await OpenRecords("Lịch sử giao nhận","events",events)));
        Add("Giao nhận",delivery,deliveryActions,shipments.Count>0?OrderGrid("shipments",shipments):Ui.Label("Chưa có vận đơn."));
        if(selected is not null)foreach(TabPage page in tabs.TabPages)if(page.Text==selected){tabs.SelectedTab=page;break;}
    }
    private async Task OpenRecords(string title,string kind,List<JsonElement> records)
    {
        using var dialog=new Form{Text=title,Size=new Size(940,620),MinimumSize=new Size(620,420),StartPosition=FormStartPosition.CenterParent};var close=Ui.Button("Đóng",(_,_)=>dialog.Close());dialog.CancelButton=close;var grid=OrderGrid(kind,records);
        dialog.Controls.Add(Ui.Vertical(Ui.PageHeader(title,$"{records.Count} dòng · Enter mở chi tiết",close),grid));Ui.Prepare(dialog);await dialog.ShowDialogAsync(DialogOwner);
    }
    private DataGridView OrderGrid(string kind,List<JsonElement> records)
    {
        var grid=Ui.Grid();grid.AutoGenerateColumns=true;var table=Ui.Table(records);
        if(kind=="items")
        {
            foreach(var name in new[]{"product_name","sku","options"})if(!table.Columns.Contains(name))table.Columns.Add(name);
            for(var i=0;i<records.Count;i++)if(records[i].TryGetProperty("snapshot",out var snapshot)&&snapshot.ValueKind==JsonValueKind.Object){table.Rows[i]["product_name"]=Ui.Text(snapshot,"name");table.Rows[i]["sku"]=Ui.Text(snapshot,"sku");if(snapshot.TryGetProperty("options",out var options)&&options.ValueKind==JsonValueKind.Object)table.Rows[i]["options"]=string.Join(" · ",options.EnumerateObject().Select(p=>p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False?(p.Name=="demo"?"Dữ liệu mẫu":Ui.DisplayName(p.Name))+": "+(p.Value.GetBoolean()?"Có":"Không"):p.Value.ToString()));}
        }
        if(kind=="units"&&table.Columns.Contains("identifiers"))for(var i=0;i<records.Count;i++)if(records[i].TryGetProperty("identifiers",out var identifiers)&&identifiers.ValueKind==JsonValueKind.Array)table.Rows[i]["identifiers"]=string.Join(", ",identifiers.EnumerateArray().Select(x=>Ui.Text(x,"value")));
        grid.DataBindingComplete+=(_,_)=>
        {
            foreach(DataGridViewColumn column in grid.Columns)
            {
                column.HeaderText=column.Name switch{"product_name"=>"Sản phẩm","line_no"=>"Dòng","line_type"=>"Loại dòng","unit_ordinal"=>"Món số","identifiers"=>"Số máy / IMEI","options"=>"Biến thể","unit_price_vnd"=>"Đơn giá VND","voucher_discount_vnd"=>"Giảm bằng mã ưu đãi","points_discount_vnd"=>"Giảm điểm VND","net_amount_vnd"=>"Thành tiền VND","cash_planned_vnd"=>"Tiền cần thu VND","credit_planned_vnd"=>"Số dư dự kiến sử dụng","requested_amount_vnd"=>"Số tiền đối soát VND","tracking_no"=>"Vận đơn",_=>Ui.DisplayName(column.Name)};
                column.MinimumWidth=column.Name=="product_name"?220:100;
            }
            var priority=kind=="items"?new[]{"product_name","sku","quantity","unit_price_vnd","net_amount_vnd"}:kind=="units"?new[]{"unit_ordinal","identifiers","net_amount_vnd","cash_planned_vnd","credit_planned_vnd"}:kind=="shipments"?new[]{"tracking_no","status","created_at"}:kind=="events"?new[]{"status","occurred_at","note","created_at"}:new[]{"method","status","requested_amount_vnd","amount_vnd","received_at","created_at"};
            var shown=priority.Where(name=>grid.Columns.Contains(name)&&(api.Actor?.Role!="warehouse_staff"||!name.EndsWith("_vnd"))).ToHashSet();RecordPresentation.ApplyColumns(grid,shown);
            var display=0;foreach(var name in priority)if(grid.Columns[name] is {} column)column.DisplayIndex=display++;
        };
        grid.CellFormatting+=(_,e)=>{if(e.ColumnIndex>=0&&grid.Columns[e.ColumnIndex].Name=="status"){e.Value=OrdersView.StateLabel(Convert.ToString(e.Value)??"");e.FormattingApplied=true;}else if(e.ColumnIndex>=0&&grid.Columns[e.ColumnIndex].Name=="method"){e.Value=ModuleView.ValueLabel("method",Convert.ToString(e.Value)??"");e.FormattingApplied=true;}};
        async Task OpenRow(int index){if(index<0||index>=grid.Rows.Count||grid.Rows[index].DataBoundItem is not System.Data.DataRowView row)return;var sourceIndex=table.Rows.IndexOf(row.Row);if(sourceIndex<0||sourceIndex>=records.Count)return;using var detail=new RecordDetailForm(records[sourceIndex],"Thông tin dòng");await detail.ShowDialogAsync(grid.FindForm()??DialogOwner);}
        grid.CellDoubleClick+=async(_,e)=>await OpenRow(e.RowIndex);grid.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await OpenRow(grid.CurrentRow?.Index??-1);}};
        grid.DataSource=table;grid.Disposed+=(_,_)=>table.Dispose();
        return grid;
    }
    private void Action(string label,string command,object input){var button=Ui.Button(label,async(_,_)=>await SendAsync(label,command,input),actions.Controls.Count==2);button.Name=command;actions.Controls.Add(button);}
    private async Task SendAsync(string label,string command,object input)
    {
        if(busy)return;busy=true;actions.Enabled=false;
        try{var context=JsonSerializer.Deserialize<Dictionary<string,object?>>(JsonSerializer.Serialize(input))!;var spec=new ActionSpec(label,command,[api.Actor!.Role],_=>context,[]);using var form=new NativeCommandForm(api,spec,currentOrder,default);ActiveCommand=form;if(await form.ShowDialogAsync(DialogOwner)==DialogResult.OK&&!IsDisposed)await LoadAsync();}catch(Exception ex){if(!IsDisposed)Ui.ShowError(this,ex);}finally{ActiveCommand=null;busy=false;if(!IsDisposed)actions.Enabled=true;}
    }
}
