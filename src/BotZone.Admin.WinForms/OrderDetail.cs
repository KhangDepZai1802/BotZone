using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>
/// One order on a page of its own (D147): what it is and where it stands at the top, the one next step with its button
/// beside the goods, and the customer, money, delivery and invoice as quieter cards on the right. The owner can take
/// every step here (D144); order staff and the warehouse see the steps of their own role.
/// </summary>
internal sealed class OrderDetailForm : Form
{
    private readonly ApiClient api; private readonly string orderId; private readonly CommandKeys keys; private readonly string role;
    private readonly CancellationTokenSource cancel = new(); private CancellationTokenSource? pendingRead; private long generation; private bool cleaned, busy;
    private readonly Button back, refresh;
    private readonly ScrollArea scroll = new(Ui.Paper);
    private readonly OrderHeadline headline = new();
    private readonly Card trackCard = new() { Name = "orderTrackCard", BodyInset = 12 };
    private readonly OrderTrack track = new();
    private readonly NextStepCard next = new();
    private readonly Card goodsCard = new() { Name = "orderGoodsCard", BodyInset = 18 };
    private readonly GoodsList goods = new();
    private readonly Card customerCard = new() { Name = "orderCustomerCard", BodyInset = 18 }, paymentCard = new() { Name = "orderPaymentCard", BodyInset = 18 }, deliveryCard = new() { Name = "orderDeliveryCard", BodyInset = 18 }, invoiceCard = new() { Name = "orderInvoiceCard", BodyInset = 18 };
    private readonly FactList customer = new("orderCustomer"), payment = new("orderPayment"), delivery = new("orderDelivery"), invoice = new("orderInvoice");
    private readonly EmptyPanel empty = new("orderDetailEmpty");
    private readonly Label loading = new BusyLabel { Text = "Đang mở đơn…", AutoSize = false, ForeColor = Ui.Muted, TextAlign = ContentAlignment.MiddleLeft, BackColor = Ui.Paper };
    private Button? invoiceButton, paymentButton;
    private OrderFacts? facts;
    private (string Text, Tone Tone)? flash;

    internal NativeCommandForm? ActiveCommand { get; private set; }
    internal Form? ActiveDialog { get; private set; }
    internal string? CurrentState { get; private set; }
    internal OrderFacts? Facts => facts;
    /// <summary>Opens the payments page on this order. Unset where the order is shown over another dialog: there is no page to go to.</summary>
    internal Func<string, Task>? OpenPayments;
    internal string StatusText => facts is null ? loading.Text : headline.Summary;
    internal NextStepCard NextStep => next;

    public OrderDetailForm(ApiClient api, string orderId)
    {
        this.api = api; this.orderId = orderId; keys = api.PendingCommands; role = api.Actor?.Role ?? "";
        Text = "Chi tiết đơn hàng"; Size = new Size(1180, 800); MinimumSize = new Size(680, 460); StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.Dpi;
        back = Ui.Button("← Sổ đơn hàng", (_, _) => Close()); back.Name = "orderDetailBack"; CancelButton = back;
        refresh = Ui.Button("Làm mới", async (_, _) => await LoadAsync()); refresh.Name = "orderDetailRefresh";
        trackCard.SetBody(track); goodsCard.Title = "Hàng trong đơn"; goodsCard.SetBody(goods);
        customerCard.Title = "Người nhận"; customerCard.SetBody(customer);
        paymentCard.Title = "Thanh toán"; paymentCard.SetBody(payment);
        deliveryCard.Title = "Giao hàng"; deliveryCard.SetBody(delivery);
        invoiceCard.Title = "Hóa đơn"; invoiceCard.SetBody(invoice);
        scroll.Body.BackColor = Ui.Paper;
        scroll.Body.Controls.AddRange([headline, trackCard, next, goodsCard, customerCard, paymentCard, deliveryCard, invoiceCard]);
        empty.Visible = false;
        Controls.AddRange([back, refresh, loading, scroll, empty]);
        scroll.Visible = false;
        Layout += (_, _) => Arrange();
        Shown += async (_, _) => { back.Text = back.AccessibleName = TopLevel ? "Đóng" : "← Sổ đơn hàng"; Arrange(); await LoadAsync(); };
        Ui.Prepare(this);
    }
    protected override void Dispose(bool disposing) { if (disposing && !cleaned) { cleaned = true; ++generation; cancel.Cancel(); pendingRead?.Cancel(); pendingRead?.Dispose(); pendingRead = null; cancel.Dispose(); } base.Dispose(disposing); }
    private IWin32Window DialogOwner => TopLevel ? this : TopLevelControl as Form ?? this;

    // ------------------------------------------------------------------ data
    internal async Task LoadAsync()
    {
        pendingRead?.Cancel(); pendingRead?.Dispose(); pendingRead = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token); var token = pendingRead.Token; var current = ++generation;
        ((BusyLabel)loading).IsBusy = true; if (facts is null) loading.Visible = true;
        try
        {
            var data = await api.GetAsync<JsonElement>("api/orders/" + orderId, token);
            if (IsDisposed || current != generation) return;
            facts = OrderFacts.From(data, role); CurrentState = facts.State;
            Bind(facts);
            loading.Visible = false; empty.Visible = false; scroll.Visible = true; Arrange();
            if (next.Buttons.FirstOrDefault(b => b is BzButton { Primary: true }) is { } primary && ContainsFocus is false) primary.Focus();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (IsDisposed || current != generation) return;
            if (facts is null) { loading.Visible = false; scroll.Visible = false; empty.Visible = true; empty.Set("Chưa mở được đơn", Ui.Error(ex), "Thử lại", () => _ = LoadAsync()); empty.BringToFront(); Arrange(); }
            else { next.Notice.Show(Ui.Error(ex) + " Bấm Làm mới để thử lại.", Tone.Bad); Arrange(); }
        }
        finally { if (!IsDisposed && current == generation) ((BusyLabel)loading).IsBusy = false; }
    }
    private void Bind(OrderFacts f)
    {
        var mine = f.Responsible.Length > 0 && f.Responsible == api.Actor?.Id;
        headline.Set(f, f.Responsible.Length == 0 ? "" : mine ? "bạn" : f.Responsible == "demo-owner" ? "chủ cửa hàng" : "nhân viên đã duyệt");
        Text = "Đơn " + f.Code;
        track.Set(f);
        var plan = Plan(f);
        next.Set(plan.Kicker, plan.Title, plan.Text, plan.Tone, plan.Meta, plan.Actions);
        if (flash is { } message) { next.Notice.Show(message.Text, message.Tone); flash = null; } else next.Notice.Show("", Tone.Info);
        goodsCard.Title = $"Hàng trong đơn ({Kit.N(f.Goods.Sum(x => x.Quantity))})";
        goods.Set(f);
        customer.Set([new FactList.Para(f.Recipient.Length > 0 ? f.Recipient : "Chưa có người nhận trong đơn", Strong: true), new FactList.Para(f.Street, Muted: true)]);
        BindPayment(f);
        BindDelivery(f);
        BindInvoice(f);
    }
    private void BindPayment(OrderFacts f)
    {
        paymentCard.Visible = f.Money;
        if (!f.Money) return;
        var items = new List<FactList.Item> { new FactList.Pair("Hình thức", OrderHeadline.Method(f.Method)) };
        var (tag, tone) = OrderHeadline.PaidTag(f);
        items.Add(new FactList.Pair("Cần thu", Ui.Money(f.CashDue.ToString()), Strong: true));
        items.Add(new FactList.Pair("Đã thu", Ui.Money(f.CashPaid.ToString())));
        if (f.Refunded > 0) items.Add(new FactList.Pair("Đã hoàn", Ui.Money(f.Refunded.ToString())));
        items.Add(new FactList.Pair("Trạng thái", tag, tone));
        if (f.Payments.Count > 0) items.AddRange(f.Payments.Select((p, i) => (FactList.Item)new FactList.Step(p.Text + " · " + p.Amount, p.At, p.Tone, i == f.Payments.Count - 1)));
        payment.Set(items);
        paymentCard.ClearAction(); paymentButton = null;
        // The payments page stays one click away for money not taken here (a transfer recorded late, a failed card).
        if (OpenPayments is { } open && f.Method is "cod" or "banking" && f.State is not ("cancelled" or "completed" or "expired") && (f.Method != "cod" || f.Delivered is not null) && !f.Paid)
        {
            paymentButton = Ui.Button("Mở trang Thanh toán", async (_, _) => await open(orderId)); paymentButton.Name = "reconcileOrderPayment"; paymentButton.AccessibleDescription = "Mở trang Thanh toán, chọn sẵn khoản của đơn này";
            paymentCard.SetAction(paymentButton);
        }
    }
    private void BindDelivery(OrderFacts f)
    {
        var items = new List<FactList.Item>();
        if (f.Tracking.Length > 0) items.Add(new FactList.Pair("Vận đơn", f.Tracking));
        if (f.Delivery.Count == 0) items.Add(new FactList.Para(f.State is "cancelled" or "expired" or "reconciliation" ? "Đơn không được giao." : "Chưa giao. Vận đơn được tạo khi bàn giao hàng.", Muted: true));
        else items.AddRange(f.Delivery.Select((e, i) => (FactList.Item)new FactList.Step(e.Title, e.At, e.Tone, i == f.Delivery.Count - 1)));
        if (f.State == "completed" && f.ReturnDays > 0 && f.Delivered is { } at) items.Add(new FactList.Para($"Khách được yêu cầu trả hàng tới {Kit.Day(at.AddDays(f.ReturnDays))}.", Muted: true));
        delivery.Set(items);
    }
    private void BindInvoice(OrderFacts f)
    {
        invoiceCard.ClearAction(); invoiceButton = null;
        invoiceCard.Visible = f.Money;
        if (!f.Money) return;
        if (f.InvoiceNo.Length > 0 && Guid.TryParse(f.InvoiceId, out var id))
        {
            invoice.Set([new FactList.Pair("Số hóa đơn", f.InvoiceNo, Strong: true), new FactList.Pair("Phát hành", Kit.Moment(f.InvoiceIssued)), new FactList.Pair("Thu tiền", f.Paid && f.CashPaid > 0 || f.CashDue <= 0 ? "Đã thu đủ" : "Chưa thu", f.Paid && f.CashPaid > 0 || f.CashDue <= 0 ? Tone.Good : Tone.Warn)]);
            invoiceButton = Ui.Button("Mở hóa đơn", async (_, _) => { using var form = new InvoiceDetailForm(api, id); await form.ShowDialogAsync(DialogOwner); }); invoiceButton.Name = "openInvoice";
            invoiceCard.SetAction(invoiceButton);
        }
        else invoice.Set([new FactList.Para(f.InvoiceLifecycle == "draft" ? "Đã có hóa đơn nháp. Hóa đơn được phát hành khi bàn giao hàng." : "Hóa đơn được phát hành tự động khi bàn giao hàng.", Muted: true)]);
    }

    // ------------------------------------------------------------------ the next step
    private sealed record StepPlan(string Kicker, string Title, string Text, Tone Tone, string Meta, IReadOnlyList<Button> Actions);
    private StepPlan Plan(OrderFacts f)
    {
        bool orders = role is "owner" or "order_staff", ships = role is "owner" or "warehouse_staff", owner = role == "owner";
        var due = Ui.Money(f.CashDue.ToString()); var total = Ui.Money(f.Total.ToString()); var method = OrderPreview.Payment(f.Method);
        var actions = new List<Button>();
        Button Add(string text, string name, Func<Button, Task> run, bool primary = false, bool danger = false)
        {
            var b = Ui.Button(text, null, primary); b.Name = name; b.Click += async (_, _) => await run(b);
            if (danger && b is BzButton bz) { bz.ForeColor = Ui.Danger; }
            actions.Add(b); return b;
        }
        void Cancel() { if (orders) Add("Hủy đơn", "cancel_order", b => Ask(b, "Hủy đơn " + f.Code + "?", f.CashPaid > 0 ? $"Hàng giữ cho đơn được trả về kho. Khách đã trả {Ui.Money(f.CashPaid.ToString())}: khoản này chuyển sang trang Hoàn tiền để hoàn lại." : "Hàng giữ cho đơn được trả về kho. Không hoàn tác được.", "", "Hủy đơn", true, "cancel_order", new { orderId }, "Đã hủy đơn. Hàng đã trả về kho."), danger: true); }
        switch (f.State)
        {
            case "pending" when f.HoldExpired:
                Cancel();
                return new("Đã quá hạn", "Đơn đã quá hạn giữ hàng", "Đơn không được duyệt kịp. Hệ thống sẽ chuyển đơn sang Hết hạn và trả hàng về kho; đơn này không duyệt được nữa.", Tone.Bad, "", actions);
            case "pending" when f.Prepaid && !f.Paid:
                if (orders && f.Method == "banking") Add($"Đã nhận {due} · Duyệt đơn", "collectAndConfirm", b => Ask(b, "Ghi nhận chuyển khoản và duyệt?", $"Chỉ xác nhận khi tài khoản cửa hàng đã nhận đủ tiền với nội dung là mã đơn {f.Code}. Đơn được duyệt ngay sau khi ghi nhận.", due, "Đã nhận tiền · Duyệt", false, async () => { await CollectAsync(f); await SendAsync("confirm_order", new { orderId }); return $"Đã ghi nhận {due} và duyệt đơn. Bước tiếp: bàn giao hàng."; }), primary: true);
                Cancel();
                return new("Chờ thanh toán", "Chờ khách thanh toán " + method, f.Method == "banking"
                        ? $"Khách chuyển khoản {due} với nội dung là mã đơn. Khi tiền đã về tài khoản cửa hàng, bấm nút bên dưới để ghi nhận và duyệt đơn trong một bước."
                        : $"Khách thanh toán {due} qua {method} trên web. Đơn sẵn sàng để duyệt ngay khi tiền về.",
                    Tone.Warn, "Hạn thanh toán " + OrderFacts.Left(f.Expires), actions);
            case "pending":
                if (!orders) return new("Chờ duyệt", "Chờ duyệt đơn", "Nhân viên đơn hoặc chủ cửa hàng duyệt trước; kho bàn giao sau khi đơn được duyệt.", Tone.Warn, "", actions);
                Add("Duyệt đơn", "confirm_order", b => RunAsync(b, "Đang duyệt…", "confirm_order", new { orderId }, owner || ships ? "Đã duyệt đơn. Bước tiếp: bàn giao hàng." : "Đã duyệt đơn. Kho sẽ bàn giao hàng."), primary: true);
                Cancel();
                return new("Bước tiếp theo", "Duyệt đơn", f.Method == "cod" ? $"Khách trả {total} khi nhận hàng. Duyệt để giữ hàng cho đơn và chuyển sang bàn giao." : $"Đã thu đủ {due} qua {method}. Duyệt để chuyển sang bàn giao.", Tone.Accent, "Giữ hàng " + OrderFacts.Left(f.Expires), actions);
            case "confirmed":
                if (ships) Add("Bàn giao hàng", "handoff", b => Ask(b, "Bàn giao đơn " + f.Code + "?", "Hàng được trừ khỏi kho, hóa đơn được phát hành và vận đơn được tạo. Sau bước này không hủy đơn được nữa.", "", "Bàn giao hàng", false, "handoff", new { orderId }, "Đã bàn giao hàng và phát hành hóa đơn. Bước tiếp: giao cho khách."), primary: true);
                Cancel();
                return ships
                    ? new("Bước tiếp theo", "Bàn giao hàng", "Lấy hàng khỏi kho, phát hành hóa đơn và tạo vận đơn" + (f.Goods.Any(g => g.Serials.Count > 0) ? " (số máy đã được giữ cho đơn)" : "") + ".", Tone.Info, "", actions)
                    : new("Chờ kho", "Chờ kho bàn giao", "Kho lấy hàng, phát hành hóa đơn và giao cho đơn vị vận chuyển. Bạn vẫn hủy được đơn cho tới lúc đó.", Tone.Info, "", actions);
            case "handed_off":
                return Delivery(f, orders, ships, owner, actions, Add);
            case "completed":
                return new("Đã xong", "Đơn đã hoàn tất", $"Đã giao {Kit.Moment(f.Delivered)} và thu đủ tiền." + (f.ReturnDays > 0 && f.Delivered is { } at ? $" Khách được yêu cầu trả hàng tới {Kit.Day(at.AddDays(f.ReturnDays))}." : ""), Tone.Good, "", actions);
            case "cancelled" or "reconciliation" when f.ToRefund > 0:
                if (owner) Add($"Hoàn {Ui.Money(f.ToRefund.ToString())} cho khách", "execute_refund", b => Ask(b, "Hoàn tiền cho khách?", "Ghi nhận đã hoàn lại cho khách khoản đã thu của đơn này.", Ui.Money(f.ToRefund.ToString()), "Đã hoàn tiền", false, "execute_refund", new { orderId, outcome = "success" }, "Đã ghi nhận hoàn tiền cho khách."), primary: true);
                return new("Cần hoàn tiền", f.State == "reconciliation" ? "Tiền về sau khi đơn hết hạn" : "Đơn đã hủy, cần hoàn tiền", $"Khách đã trả {Ui.Money(f.CashPaid.ToString())} nhưng đơn không được giao. Còn {Ui.Money(f.ToRefund.ToString())} phải hoàn" + (owner ? "." : "; chủ cửa hàng hoàn ở trang Hoàn tiền."), Tone.Bad, "", actions);
            case "cancelled":
                return new("Đã dừng", "Đơn đã hủy", f.CashPaid > 0 ? "Khoản khách đã trả đã được hoàn đủ." : "Hàng giữ cho đơn đã trả về kho.", Tone.Neutral, "", actions);
            case "expired":
                return new("Đã dừng", "Đơn đã hết hạn", "Đơn không được duyệt hoặc thanh toán kịp nên hàng đã trả về kho và đơn sẽ không được giao.", Tone.Neutral, "", actions);
            default:
                return new("Trạng thái", f.StateText, "", Tone.Neutral, "", actions);
        }
    }
    private StepPlan Delivery(OrderFacts f, bool orders, bool ships, bool owner, List<Button> actions, Func<string, string, Func<Button, Task>, bool, bool, Button> add)
    {
        var due = Ui.Money(f.CashDue.ToString());
        void Failed() { if (orders) add("Giao không thành", "shipment_event", b => Ask(b, "Ghi giao không thành công?", "Ghi lần giao này thất bại. Sau đó bạn chọn giao lại hoặc thu hồi hàng về cửa hàng.", "", "Ghi giao không thành", true, "shipment_event", new { orderId, status = "failed" }, "Đã ghi giao không thành công."), false, true); }
        switch (f.Parcel)
        {
            case "handed_off":
                if (orders) add("Bắt đầu giao", "shipment_event", b => RunAsync(b, "Đang ghi…", "shipment_event", new { orderId, status = "in_transit" }, "Đã ghi đang giao hàng."), true, false);
                Failed();
                return new("Bước tiếp theo", orders ? "Giao cho khách" : "Đã bàn giao", $"Hàng đã rời kho với vận đơn {f.Tracking}." + (orders ? " Bấm Bắt đầu giao khi đơn vị vận chuyển nhận hàng." : " Nhân viên đơn theo dõi giao hàng và thu tiền."), Tone.Accent, "", actions);
            case "in_transit":
                if (orders) add("Giao thành công", "shipment_event", b => RunAsync(b, "Đang ghi…", "shipment_event", new { orderId, status = "delivered" }, f.Method == "cod" && !f.Paid ? $"Đã ghi giao thành công. Bước tiếp: thu {due}." : "Đã ghi giao thành công. Đơn đã hoàn tất."), true, false);
                Failed();
                return new("Bước tiếp theo", "Đang giao hàng", "Khi khách đã nhận hàng, bấm Giao thành công." + (f.Method == "cod" && !f.Paid ? $" Sau đó thu {due} tiền mặt." : ""), Tone.Accent, "", actions);
            case "delivered" when !f.Paid:
                if (orders) add($"Thu {due}", "collectCod", b => Ask(b, "Ghi nhận đã thu tiền?", $"Xác nhận cửa hàng đã nhận đủ tiền mặt khách trả khi nhận hàng cho đơn {f.Code}. Đơn hoàn tất ngay sau bước này.", due, "Đã thu tiền", false, async () => { await CollectAsync(f); return $"Đã ghi nhận thu {due}. Đơn đã hoàn tất."; }), true, false);
                return new("Bước cuối", "Thu tiền khi giao", $"Khách đã nhận hàng {Kit.Moment(f.Delivered)}. Ghi nhận {due} đã thu để hoàn tất đơn.", Tone.Warn, "", actions);
            case "delivered":
                return new("Đã giao", "Đã giao thành công", "Khách đã nhận hàng. Đơn hoàn tất khi đã thu đủ tiền.", Tone.Good, "", actions);
            case "failed":
                if (orders)
                {
                    add("Giao lại", "shipment_event", b => RunAsync(b, "Đang ghi…", "shipment_event", new { orderId, status = "in_transit" }, "Đã ghi giao lại."), true, false);
                    add("Thu hồi hàng về cửa hàng", "shipment_event", b => Ask(b, "Ghi hàng đã thu hồi?", "Ghi kiện hàng đã quay về cửa hàng. Sau đó kho kiểm kiện và chủ cửa hàng chốt đơn.", "", "Đã thu hồi hàng", false, "shipment_event", new { orderId, status = "returned" }, "Đã ghi hàng thu hồi về cửa hàng."), false, false);
                }
                return new("Cần xử lý", "Giao không thành công", "Giao lại cho khách, hoặc ghi hàng đã thu hồi về cửa hàng.", Tone.Bad, "", actions);
            case "returned" when f.Inspected is null:
                if (ships) add("Kiểm kiện thu hồi", "inspect_failed_shipment", b => FormAsync(b, new ActionSpec("Kiểm kiện thu hồi", "inspect_failed_shipment", [role], _ => new() { ["shipmentId"] = f.ShipmentId },
                    [new FieldSpec("condition", "Tình trạng hàng trong kiện", FieldKind.Choice, Choices: [new("new", "Còn nguyên, bán lại được"), new("opened", "Đã mở hộp"), new("used", "Đã qua sử dụng"), new("faulty", "Bị lỗi")]), new FieldSpec("note", "Ghi chú kiểm kiện (ít nhất 5 ký tự)", FieldKind.Note)]), "Đã ghi kiểm kiện thu hồi."), true, false);
                return new("Cần xử lý", "Kiểm kiện thu hồi", ships ? "Mở kiện, ghi tình trạng hàng. Sau đó chủ cửa hàng chốt đơn và quyết định nhập lại tồn." : "Kho mở kiện và ghi tình trạng hàng; sau đó chủ cửa hàng chốt đơn.", Tone.Bad, "", actions);
            case "returned":
                if (owner) add("Chốt đơn giao không thành", "finalize_failed_delivery", b => FormAsync(b, new ActionSpec("Chốt đơn giao không thành", "finalize_failed_delivery", [role], _ => new() { ["shipmentId"] = f.ShipmentId },
                    [new FieldSpec("restock", "Nhập lại tồn bán (chỉ khi hàng còn nguyên)", FieldKind.Boolean, Required: false, Default: f.InspectedCondition == "new"), new FieldSpec("reason", "Lý do chốt (ít nhất 5 ký tự)", FieldKind.Note)]), "Đã chốt đơn giao không thành. Khoản cần hoàn (nếu có) nằm ở trang Hoàn tiền."), true, false);
                return new("Cần xử lý", "Chốt đơn giao không thành", $"Kho đã kiểm kiện: hàng {OrderFacts.Condition(f.InspectedCondition)}. " + (owner ? "Chốt để lập chứng từ giảm; chọn nhập lại tồn nếu hàng còn nguyên." : "Chủ cửa hàng chốt đơn và quyết định nhập lại tồn."), Tone.Bad, "", actions);
            case "closed":
                return new("Đã dừng", "Đã chốt giao không thành", "Chứng từ giảm đã được lập. Khoản cần hoàn (nếu có) nằm ở trang Hoàn tiền.", Tone.Neutral, "", actions);
            default:
                return new("Trạng thái", f.StateText, "", Tone.Neutral, "", actions);
        }
    }

    // ------------------------------------------------------------------ sending
    private async Task<JsonElement> SendAsync(string command, object input)
    {
        var result = await api.CommandAsync(command, input, keys.For(command, input));
        keys.Succeeded(command, input);
        return result;
    }
    /// <summary>Takes the cash of the order: a new attempt (or the one already waiting) recorded as received, for the exact sum.</summary>
    private async Task CollectAsync(OrderFacts f)
    {
        var waiting = Ui.Rows(f.Data, "attempts").LastOrDefault(a => Ui.Text(a, "status") == "pending");
        var attemptId = Ui.Text(waiting, "id"); var amount = Ui.Text(waiting, "requested_amount_vnd");
        if (attemptId.Length == 0)
        {
            var created = await SendAsync("start_payment", new Dictionary<string, object?> { ["orderId"] = orderId });
            attemptId = Ui.Text(created, "id"); amount = Ui.Text(created, "requested_amount_vnd");
        }
        if (!long.TryParse(amount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var asked) || asked != f.CashDue)
            throw new InvalidOperationException($"Số tiền cần thu đã đổi thành {Ui.Money(amount)}, khác {Ui.Money(f.CashDue.ToString())} đang hiện. Đóng hộp này và bấm Làm mới.");
        await SendAsync("record_payment", new Dictionary<string, object?> { ["attemptId"] = attemptId, ["amountVnd"] = amount, ["outcome"] = "success" });
    }
    /// <summary>A step taken at once (approve, start delivery, delivered): the button shows it is working, the card says how it went.</summary>
    private async Task RunAsync(Button button, string working, string command, object input, string done)
    {
        if (busy) return; busy = true; Lock(true);
        try
        {
            using (Ui.Busy(button, working)) await SendAsync(command, input);
            flash = (done, Tone.Good);
        }
        catch (Exception ex) { flash = (Ui.Error(ex) + (ex is HttpRequestException or OperationCanceledException ? " Chưa xác định kết quả: bấm Làm mới trước khi thử lại." : ""), Tone.Bad); }
        finally { busy = false; if (!IsDisposed) Lock(false); }
        if (!IsDisposed) await LoadAsync();
    }
    private Task Ask(Button button, string title, string text, string strong, string action, bool danger, string command, object input, string done) =>
        Ask(button, title, text, strong, action, danger, async () => { await SendAsync(command, input); return done; });
    /// <summary>A step that cannot be taken back: asked first in a small dialog that sends it and shows a refusal itself.</summary>
    private async Task Ask(Button button, string title, string text, string strong, string action, bool danger, Func<Task<string>> run)
    {
        if (busy) return; busy = true;
        try
        {
            using var dialog = new StepConfirmForm(title, text, strong, action, danger, run);
            ActiveDialog = dialog;
            if (await dialog.ShowDialogAsync(DialogOwner) == DialogResult.OK && !IsDisposed) { flash = (dialog.Result, Tone.Good); await LoadAsync(); }
        }
        finally { ActiveDialog = null; busy = false; }
    }
    /// <summary>A step that needs input (inspection, closing a failed delivery): the shared command form.</summary>
    private async Task FormAsync(Button button, ActionSpec spec, string done)
    {
        if (busy) return; busy = true;
        try
        {
            using var form = new NativeCommandForm(api, spec, facts?.Order ?? default, default);
            ActiveCommand = form;
            if (await form.ShowDialogAsync(DialogOwner) == DialogResult.OK && !IsDisposed) { flash = (done, Tone.Good); await LoadAsync(); }
        }
        catch (Exception ex) { if (!IsDisposed) Ui.ShowError(this, ex); }
        finally { ActiveCommand = null; busy = false; }
    }
    private void Lock(bool on) { foreach (var b in next.Buttons) b.Enabled = !on; refresh.Enabled = back.Enabled = !on; }

    // ------------------------------------------------------------------ layout
    private void Arrange()
    {
        if (scroll is null || ClientSize.Width < 60) return;
        var width = this.Logical(ClientSize.Width); var pad = this.S(width < 900 ? 14 : 22); var top = this.S(12);
        var b = Kit.Fit(back); back.SetBounds(pad, top, b.Width, b.Height);
        var r = Kit.Fit(refresh); refresh.SetBounds(ClientSize.Width - pad - r.Width, top, r.Width, r.Height);
        var y = top + Math.Max(b.Height, r.Height) + this.S(10);
        var area = new Rectangle(pad, y, ClientSize.Width - pad * 2 + this.S(8), ClientSize.Height - y);
        loading.SetBounds(pad, y, area.Width, this.S(32));
        empty.SetBounds(pad, y, ClientSize.Width - pad * 2, Math.Max(0, ClientSize.Height - y - pad));
        scroll.SetBounds(area.X, area.Y, area.Width, area.Height);
        if (facts is null) return;
        var w = area.Width - this.S(14); var gap = this.S(16); var x = 0;
        var cy = 0;
        headline.SetBounds(x, cy, w, headline.Measure()); cy += headline.Height + this.S(6);
        // Body = height − 24 px of insets; the steps need 78 px with their times under them.
        trackCard.SetBounds(x, cy, w, this.S(106)); cy += trackCard.Height + gap;
        var wide = this.Logical(w) >= 940;
        var side = wide ? Math.Clamp(w * 36 / 100, this.S(320), this.S(440)) : w;
        var main = wide ? w - side - gap : w;
        var left = cy; var right = cy;
        next.SetBounds(x, left, main, next.Place(main)); left += next.Height + gap;
        goodsCard.SetBounds(x, left, main, CardHeight(goodsCard, goods.Measure())); left += goodsCard.Height + gap;
        var sx = wide ? x + main + gap : x; if (!wide) right = left;
        foreach (var (card, list) in new (Card, FactList)[] { (customerCard, customer), (paymentCard, payment), (deliveryCard, delivery), (invoiceCard, invoice) })
        {
            if (!card.Visible) continue;
            var inner = side - this.S(18) * 2 - 2;
            card.SetBounds(sx, right, side, CardHeight(card, list.Measure(inner))); right += card.Height + gap;
        }
        scroll.SetHeight(Math.Max(left, right) + this.S(8));
    }
    private int CardHeight(Card card, int body) => this.S(48) + body + this.S(Math.Max(6, card.BodyInset)) + 2;
}
