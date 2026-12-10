using System.Text.Json;

namespace BotZone.Admin.WinForms;

// Home of the order staff: pick a group of work, read the order, act, and move on to the next one.
internal sealed class OrderQueueView : WorkspacePage
{
    private static readonly (string State, string Title, string Detail)[] Queues =
    [
        ("pending", "Chờ xác nhận", "cần bạn xác nhận"),
        ("reconciliation", "Cần kiểm tra thanh toán", "tiền thu chưa khớp"),
        ("confirmed", "Chờ kho bàn giao", "kho đang chuẩn bị"),
        ("handed_off", "Đã bàn giao", "theo dõi giao hàng")
    ];
    private readonly Func<string, string?, Task> openOrders;
    private readonly StatStrip stats = new() { Name = "orderQueues" };
    private readonly Dictionary<string, StatTile> tiles = [];
    private readonly Card listCard = new();
    private readonly SearchField search = new("queueSearch", "Tìm mã đơn");
    private readonly KitGrid orders = new("queueOrders", "Đơn trong nhóm việc");
    private readonly EmptyPanel empty = new("queueEmpty");
    private readonly Button more, confirm, open;
    private readonly OrderPreview preview;
    private List<JsonElement> rows = [];
    private Dictionary<string, int> counts = [];
    private string state = "";
    private int pages = 2;
    private bool truncated, confirming, detailOpen, stacked, disposing;
    private string sent = "";

    internal string ActiveQueue => state;

    internal OrderQueueView(ApiClient api, Func<string, string?, Task> openOrders) : base(api, "Công việc đơn hàng")
    {
        this.openOrders = openOrders;
        Subtitle = "Chọn nhóm việc, xem nhanh từng đơn và xử lý ngay.";
        AddAction(Ui.Button("Đơn hàng gần đây", async (_, _) => await openOrders("", null))).Name = "openRecentOrders";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, title, _) in Queues) tiles[key] = stats.Add("openQueue_" + key, title, async () => await SelectAsync(key));
        tiles["reconciliation"].Short = "Kiểm tra thanh toán";
        orders.AddColumn("Order", "Mã đơn", 40, 190);
        orders.AddColumn("Payment", "Thanh toán", 24, 120);
        orders.AddColumn("Total", "Tổng tiền", 20, 110, true);
        orders.AddColumn("Wait", "Đã chờ", 16, 84, true);
        more = Ui.Button("Tải thêm đơn", async (_, _) => { pages += 2; await RefreshAsync(); });
        more.Name = "queueMore";
        more.Visible = false;
        listCard.Controls.AddRange([search, orders, more, empty]);
        preview = new OrderPreview(api, "orderPreview");
        preview.ShowEmpty("Chưa chọn đơn", "Chọn một đơn để xem người nhận, hàng và thanh toán.");
        confirm = preview.Footer.Add(Ui.Button("Xác nhận đơn", async (_, _) => await ConfirmAsync(), true));
        confirm.Name = "confirmOrder";
        open = preview.Footer.Add(Ui.Button("Mở chi tiết", async (_, _) => await OpenAsync()));
        open.Name = "openOrderDetail";
        preview.Loaded += ShowNextStep;
        preview.BackRequested += () => { detailOpen = false; Rearrange(); orders.Focus(); };
        orders.RowSelected += async x => await PreviewAsync(x);
        orders.RowOpened += async _ => await OpenAsync();
        orders.CellClick += (_, e) => { if (stacked && e.RowIndex >= 0) { detailOpen = true; Rearrange(); } };
        search.Box.TextChanged += (_, _) => Bind();
        search.Submitted += () => { if (orders.Rows.Count > 0) orders.Focus(); };
        Controls.AddRange([stats, listCard, preview]);
        listCard.Layout += (_, _) => ArrangeList();
        VisibleChanged += (_, _) => { if (!Visible) preview.Stop(); };
    }

    protected override void Arrange(Rectangle area)
    {
        var gap = this.S(Compact ? 8 : 12);
        var strip = stats.PreferredHeight(Compact);
        stats.SetBounds(area.Left, area.Top, area.Width, strip);
        var y = area.Top + strip + gap;
        var height = Math.Max(this.S(120), area.Bottom - y);
        stacked = this.Logical(area.Width) < 860;
        var side = this.S(this.Logical(area.Width) < 1100 ? 350 : 420);
        listCard.Visible = !stacked || !detailOpen;
        preview.Visible = !stacked || detailOpen;
        preview.SetStacked(stacked);
        listCard.SetBounds(area.Left, y, stacked ? area.Width : area.Width - side - gap, height);
        preview.SetBounds(stacked ? area.Left : area.Right - side, y, stacked ? area.Width : side, height);
        var list = this.Logical(listCard.Width);
        orders.Columns["Wait"]!.Visible = list >= 520;
    }
    private void ArrangeList()
    {
        var header = this.S(52);
        var find = Math.Min(this.S(230), Math.Max(this.S(120), listCard.Width / 3));
        search.SetBounds(listCard.Width - find - this.S(10), this.S(8), find, this.S(38));
        var footer = more.Visible ? this.S(48) : 0;
        var inner = new Rectangle(this.S(2), header, listCard.Width - this.S(4), Math.Max(0, listCard.Height - header - this.S(8) - footer));
        orders.Bounds = empty.Bounds = inner;
        var size = Kit.Fit(more);
        more.SetBounds((listCard.Width - size.Width) / 2, listCard.Height - footer + this.S(4), size.Width, size.Height);
    }

    private async Task SelectAsync(string key)
    {
        if (confirming) return;
        state = key;
        pages = 2;
        sent = "";
        search.Box.Clear();
        detailOpen = false;
        await RefreshAsync();
        if (!IsDisposed) orders.Focus();
    }
    public override async Task RefreshAsync()
    {
        var wanted = state;
        await LoadLatestAsync(async token =>
        {
            var overview = await Api.GetAsync<JsonElement>("api/admin/overview", token);
            var current = overview.GetProperty("orders").EnumerateArray().ToDictionary(x => Ui.Text(x, "order_status"), x => Kit.Int(x, "count"));
            var key = wanted.Length > 0 ? wanted : Queues.Select(x => x.State).FirstOrDefault(x => current.GetValueOrDefault(x) > 0) ?? "pending";
            var cut = false;
            // The server searches every field; an order number can also contain the state word, so match it exactly.
            var list = current.GetValueOrDefault(key) == 0 ? [] : (await Kit.AllRows(Api, "orders", key, pages, token, x => cut = x)).Where(x => Ui.Text(x, "order_status") == key).DistinctBy(x => Ui.Text(x, "id")).ToList();
            return (current, key, list, cut);
        }, data =>
        {
            counts = data.current;
            state = data.key;
            rows = data.list.OrderBy(x => Kit.When(x, "created_at")).ToList();
            truncated = data.cut;
            foreach (var (key, _, detail) in Queues)
            {
                var number = counts.GetValueOrDefault(key);
                tiles[key].Set(Kit.N(number), number == 0 ? "không có đơn" : detail, number == 0 || key is "confirmed" or "handed_off" ? Tone.Neutral : key == "reconciliation" ? Tone.Bad : Tone.Accent);
                tiles[key].Selected = key == state;
            }
            listCard.Title = Queues.First(x => x.State == state).Title;
            listCard.SetPill(Kit.N(counts.GetValueOrDefault(state)) + " đơn", OrderPreview.ToneOf(state));
            more.Visible = truncated;
            Bind();
        });
        if (HasLoadError && !HasLoaded && !IsDisposed) ShowEmpty("Chưa tải được việc đơn hàng", Status.Text, "Thử lại", async () => await RefreshAsync());
        else if (!HasLoadError && sent.Length > 0 && !IsDisposed) { Status.ForeColor = Ui.Success; Status.Text = sent; }
    }
    private void ShowEmpty(string heading, string text, string action = "", Action? run = null)
    {
        empty.Set(heading, text, action, run);
        empty.Visible = true;
        empty.BringToFront();
    }
    private void Bind()
    {
        if (disposing || state.Length == 0) return;
        var q = search.Box.Text.Trim();
        var visible = rows.Where(x => q.Length == 0 || Ui.Text(x, "order_no").Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        empty.Visible = false;
        orders.Fill(visible.Select(x =>
        {
            var created = Kit.When(x, "created_at");
            var method = Ui.Text(x, "payment_method");
            return new KitRow(Ui.Text(x, "id"), x, new KitCell(Ui.Text(x, "order_no"), "Đặt " + Kit.Moment(created), Bold: true), new KitCell(OrderPreview.Payment(method)),
                new KitCell(Ui.Money(Ui.Text(x, "total_vnd")), Bold: true, Order: decimal.TryParse(Ui.Text(x, "total_vnd"), out var value) ? value : 0), new KitCell(Kit.Waiting(created), Color: Ui.Muted, Order: created is null ? 0 : -created.Value.ToUnixTimeSeconds()));
        }).ToList());
        if (visible.Count == 0)
        {
            var title = Queues.First(x => x.State == state).Title.ToLowerInvariant();
            if (q.Length > 0) ShowEmpty("Không có mã đơn phù hợp", "Từ khóa chỉ tìm trong nhóm đang mở.", "Xóa từ khóa", () => search.Box.Clear());
            else if (counts.Values.Sum() > 0 && Queues.FirstOrDefault(x => counts.GetValueOrDefault(x.State) > 0 && x.State != state) is { State: not null } next) ShowEmpty("Đã xử lý hết " + title, "Nhóm này không còn đơn.", $"Xem {next.Title.ToLowerInvariant()} ({Kit.N(counts[next.State])})", async () => await SelectAsync(next.State));
            else ShowEmpty("Không còn đơn cần xử lý", "Đơn mới sẽ xuất hiện tại đây. Bấm F5 để cập nhật.");
        }
        Status.ForeColor = Ui.Muted;
        Status.Text = $"{Kit.N(visible.Count)} đơn, chờ lâu nhất ở trên · Cập nhật {DateTime.Now:HH:mm}" + (truncated ? " · Còn đơn chưa tải" : "") + " · ↑↓ chọn đơn · Enter mở chi tiết · F5 làm mới";
        ArrangeList();
    }
    private async Task PreviewAsync(object? source)
    {
        if (disposing) return;
        if (source is not JsonElement row)
        {
            await preview.ShowAsync(null);
            preview.ShowEmpty("Chưa chọn đơn", "Chọn một đơn để xem người nhận, hàng và thanh toán.");
            return;
        }
        await preview.ShowAsync(Ui.Text(row, "id"));
    }
    private void ShowNextStep()
    {
        if (preview.Data is not { } data) return;
        var status = preview.State;
        var issue = status == "pending" ? OrdersView.ApprovalIssue(data) : null;
        var (text, tone) = status switch
        {
            "pending" => issue is null ? ("Đủ điều kiện xác nhận đơn.", Tone.Good) : (issue, Tone.Warn),
            "reconciliation" => ("Tiền thu chưa khớp đơn. Mở chi tiết để đối soát khoản thu.", Tone.Bad),
            "confirmed" => ("Đang chờ kho bàn giao. Bạn có thể mở chi tiết để theo dõi.", Tone.Info),
            "handed_off" => ("Kho đã bàn giao. Mở chi tiết để cập nhật giao hàng và thu tiền.", Tone.Accent),
            _ => ("Đơn đã đổi trạng thái. Làm mới để cập nhật danh sách.", Tone.Warn)
        };
        preview.Footer.Notice.Show(text, tone);
        preview.Footer.Show(confirm, status == "pending" && Api.Actor?.Role is "owner" or "order_staff");
        confirm.Enabled = issue is null && !confirming;
        preview.Footer.Show(open, true);
        open.Text = open.AccessibleName = status switch { "reconciliation" => "Kiểm tra thanh toán", "handed_off" => "Cập nhật giao hàng", _ => "Mở chi tiết" };
        preview.Refit();
    }
    private async Task OpenAsync()
    {
        if (confirming || orders.SelectedKey is not { } id) return;
        if (stacked && !detailOpen) { detailOpen = true; Rearrange(); return; }
        await openOrders(state, id);
    }
    private async Task ConfirmAsync()
    {
        if (confirming || orders.SelectedKey is not { } id || Api.Actor?.Role is not ("owner" or "order_staff")) return;
        confirming = true;
        string? next = null;
        var done = false;
        using (Ui.Busy(confirm, "Đang xác nhận…"))
        {
            try
            {
                // Read again so the decision uses the latest state, with the same guard as the order screen.
                var data = await Api.GetAsync<JsonElement>("api/orders/" + id);
                if (IsDisposed) return;
                var number = Ui.Text(data.GetProperty("order"), "order_no");
                if (OrdersView.ApprovalIssue(data) is { } issue) { preview.Footer.Notice.Show(issue, Tone.Bad); preview.Refit(); }
                else
                {
                    var input = new { orderId = id };
                    await Api.CommandAsync("confirm_order", input, Api.PendingCommands.For("confirm_order", input));
                    Api.PendingCommands.Succeeded("confirm_order", input);
                    var index = orders.CurrentRow?.Index ?? 0;
                    next = index + 1 < orders.Rows.Count ? (orders.Rows[index + 1].Tag as KitRow)?.Key : index > 0 ? (orders.Rows[index - 1].Tag as KitRow)?.Key : null;
                    sent = $"Đã xác nhận {number}. Kho sẽ chuẩn bị hàng.";
                    done = true;
                }
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                preview.Footer.Notice.Show(Ui.Error(ex) + (ex is HttpRequestException or OperationCanceledException ? " Chưa xác định kết quả, hãy làm mới trước khi thử lại." : ""), Tone.Bad);
                preview.Refit();
            }
            finally { confirming = false; }
        }
        if (IsDisposed || !done) return;
        if (next is not null) orders.SelectKey(next);
        await RefreshAsync();
        if (!IsDisposed) orders.Focus();
    }
    internal override bool CanLeave() => !confirming;
    internal override bool HasPendingWrite => confirming;
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed) { if (managed) disposing = true; base.Dispose(managed); }
}
