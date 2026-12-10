using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

// Read-only summary of one order beside a work list. Money is shown only to roles that receive it.
internal sealed class OrderPreview : SidePanel
{
    private readonly ApiClient api;
    private readonly bool money;
    private readonly Label code = Kit.Text("", new Font("Segoe UI Semibold", 13f)), when = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label person = Kit.Text("", Kit.Strong), address = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Label itemsTitle = Kit.Text("", Kit.Strong), totalCaption = Kit.Text("Tổng tiền", Kit.Strong), total = Kit.Text("", Kit.Section);
    private readonly Tag state = new("orderState"), paid = new("orderPaid");
    private readonly StepStrip steps = new();
    private readonly KitGrid items = new("orderItems", "Hàng trong đơn", headers: false, openOnClick: true, height: 46) { Flush = true };
    private readonly Label loading = new BusyLabel { Text = "Đang mở đơn…", AutoSize = false, ForeColor = Ui.Muted, TextAlign = ContentAlignment.MiddleLeft };
    private CancellationTokenSource? read;
    private bool closed, loaded;

    internal string? OrderId { get; private set; }
    internal JsonElement? Data { get; private set; }
    internal string State => Data is { } data ? Ui.Text(data.GetProperty("order"), "order_status") : "";
    internal string Code => code.Text;
    internal event Action? Loaded;

    internal OrderPreview(ApiClient api, string name) : base(name)
    {
        this.api = api;
        money = api.Actor?.Role != "warehouse_staff";
        foreach (var label in new[] { address, code }) { label.AutoEllipsis = true; label.TextAlign = ContentAlignment.TopLeft; }
        total.TextAlign = ContentAlignment.MiddleRight;
        items.AddColumn("Product", "", 68, 120, sortable: false);
        items.AddColumn("Quantity", "", 10, 56, true, false);
        if (money) items.AddColumn("Amount", "", 22, 112, true, false);
        Facts.Body.Controls.AddRange([loading, code, when, state, steps, person, address, itemsTitle, items, totalCaption, total, paid]);
        Body = Arrange;
    }
    internal async Task ShowAsync(string? id)
    {
        read?.Cancel();
        read?.Dispose();
        read = new();
        var token = read.Token;
        var same = id == OrderId && loaded;
        OrderId = id;
        if (id is null) { Data = null; loaded = false; ShowRecord(false); return; }
        if (!same)
        {
            Data = null;
            loaded = false;
            foreach (var button in Footer.Controls.OfType<Button>()) Footer.Show(button, false);
            Footer.Notice.Show("", Tone.Info);
            ((BusyLabel)loading).IsBusy = true;
            ShowRecord(true);
        }
        try
        {
            var data = await api.GetAsync<JsonElement>("api/orders/" + id, token);
            if (token.IsCancellationRequested || closed || IsDisposed) return;
            Data = data;
            loaded = true;
            Bind(data);
            Loaded?.Invoke();
            ShowRecord(true);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested || closed || IsDisposed) return;
            Data = null;
            loaded = false;
            ShowEmpty("Chưa mở được đơn", Ui.Error(ex), "Thử lại", async () => await ShowAsync(id));
        }
        finally { if (!closed && !IsDisposed && !token.IsCancellationRequested) ((BusyLabel)loading).IsBusy = false; }
    }
    private static decimal Amount(JsonElement row, string key) => decimal.TryParse(Ui.Text(row, key), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : 0;
    internal static string Payment(string method) => method switch { "momo" => "MoMo", "visa" => "Thẻ Visa", "mastercard" => "Thẻ Mastercard", "paypal" => "PayPal", "zalopay" => "ZaloPay", "vnpay" => "VNPAY", _ => ModuleView.ValueLabel("payment_method", method) };
    internal static Tone ToneOf(string value) => value switch { "pending" => Tone.Warn, "reconciliation" => Tone.Bad, "confirmed" => Tone.Info, "handed_off" => Tone.Accent, "completed" => Tone.Good, _ => Tone.Neutral };
    internal static string Label(string value) => value switch { "pending" => "Chờ xác nhận", "confirmed" => "Chờ kho bàn giao", _ => OrdersView.StateLabel(value) };
    private void Bind(JsonElement data)
    {
        var order = data.GetProperty("order");
        var status = Ui.Text(order, "order_status");
        var created = Kit.When(order, "created_at");
        code.Text = Ui.Text(order, "order_no");
        when.Text = $"Đặt {Kit.Moment(created)}";
        state.Set(Label(status), ToneOf(status));
        steps.Set(status switch { "pending" => 0, "confirmed" => 1, "handed_off" => 2, "completed" => 3, _ => -1 }, status == "completed" ? Tone.Good : Tone.Accent, "Xác nhận", "Chuẩn bị", "Giao hàng", "Hoàn tất");
        var to = order.TryGetProperty("address_snapshot", out var value) ? value : default;
        person.Text = string.Join(" · ", new[] { Ui.Text(to, "recipient", "name"), Ui.Text(to, "phone") }.Where(x => x.Length > 0));
        address.Text = string.Join(", ", new[] { Ui.Text(to, "addressLine", "address_line", "address"), Ui.Text(to, "ward"), Ui.Text(to, "province", "city") }.Where(x => x.Length > 0));
        var lines = Ui.Rows(data, "items").Select(x => (row: x, snapshot: x.TryGetProperty("snapshot", out var s) && s.ValueKind == JsonValueKind.Object ? s : x))
            .Select(x => (x.row, sku: Ui.Text(x.snapshot, "sku"), name: Ui.Text(x.snapshot, "name", "product_name"))).ToList();
        var goods = lines.Where(x => x.sku != "shipping").ToList();
        itemsTitle.Text = $"Hàng trong đơn ({Kit.N(goods.Sum(x => Kit.Int(x.row, "quantity")))})";
        items.Fill((money ? lines : goods).Select((x, i) =>
        {
            var cells = new List<KitCell> { new(x.name.Length > 0 ? x.name : x.sku, x.sku == "shipping" ? "Phí dịch vụ" : x.sku, Bold: x.sku != "shipping"), new(x.sku == "shipping" ? "" : "× " + Ui.Text(x.row, "quantity")) };
            if (money) cells.Add(new(Ui.Money(Ui.Text(x.row, "net_amount_vnd"))));
            return new KitRow(i.ToString(), x.row, cells.ToArray());
        }).ToList());
        if (!money) return;
        total.Text = Ui.Money(Ui.Text(order, "total_vnd"));
        var method = Ui.Text(order, "payment_method");
        when.Text += " · " + Payment(method);
        var due = Ui.Rows(data, "units").Sum(x => Amount(x, "cash_planned_vnd"));
        var received = Ui.Rows(data, "receipts").Where(x => Ui.Text(x, "tender_kind") == "cash_demo").Sum(x => Amount(x, "amount_vnd"));
        if (due > 0 && received == due) paid.Set("Đã thu đủ", Tone.Good);
        else if (method == "cod") paid.Set("Thu khi giao", Tone.Neutral);
        else if (received > 0) paid.Set("Thu chưa khớp", Tone.Bad);
        else paid.Set("Chưa thu tiền", Tone.Warn);
    }
    private int Arrange(int width)
    {
        var flow = new Flow(this, width);
        flow.Put(loading, !loaded, this.S(28));
        var show = loaded;
        flow.Put(code, show, this.S(28), 0);
        state.Visible = when.Visible = show;
        if (show) flow.Pair(when, state, Math.Min(flow.Width, state.Measure()), this.S(26), 10);
        // On a short screen the goods and the total come first; the tag above already names the step.
        var tight = Facts.Height < this.S(300);
        flow.Put(steps, show && !tight, this.S(54), 8);
        if (!tight) PutPerson();
        flow.Put(itemsTitle, show && !tight, this.S(26), 2);
        flow.Put(items, show, Math.Max(1, items.Rows.Count) * this.S(46) + 2, 8);
        totalCaption.Visible = total.Visible = paid.Visible = show && money;
        if (show && money) PutTotal();
        if (tight) PutPerson();
        return flow.Y;

        void PutPerson()
        {
            flow.Put(person, show && person.Text.Length > 0, this.S(24), 0);
            flow.Put(address, show && address.Text.Length > 0, flow.Wrap(address, 2), 10);
        }
        void PutTotal()
        {
            var caption = TextRenderer.MeasureText(totalCaption.Text, totalCaption.Font).Width;
            paid.SetBounds(flow.Pad + caption + this.S(6), flow.Y + this.S(1), paid.Measure(), this.S(26));
            totalCaption.SetBounds(flow.Pad, flow.Y, caption, this.S(28));
            total.SetBounds(paid.Right, flow.Y, Math.Max(this.S(40), flow.Pad + flow.Width - paid.Right), this.S(28));
            flow.Gap(34);
        }
    }
    internal void Stop() => read?.Cancel();
    protected override void Dispose(bool managed)
    {
        if (managed && !closed) { closed = true; read?.Cancel(); read?.Dispose(); read = null; }
        base.Dispose(managed);
    }
}
