using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// An order an employee places for a customer at the counter or on the phone (D157). The customer comes first, because the
/// price is theirs: the server quotes with their promotions, points and balance, exactly as the web would. The order then
/// waits for approval like any other.
/// </summary>
internal sealed class OrderCreateForm : Form
{
    internal sealed record Option(string VariantId, string Sku, string Product, string Options, int Available, long Price, long? Care)
    {
        internal string Identity => Options.Length > 0 ? Sku + " · " + Options : Sku;
    }
    internal sealed record Person(string Id, string Name, string Phone, string Email, int Orders);
    private sealed record Address(string Recipient, string Phone, string Province, string Ward, string Line)
    {
        internal string Text => $"{Recipient} · {Phone}\n{Line}, {Ward}, {Province}";
    }
    private sealed class Line(Option item)
    {
        internal Option Item { get; } = item;
        internal Panel Row = null!;
        internal Label Name = null!, Identity = null!, Total = null!, Hint = null!;
        internal TextBox Quantity = null!;
        internal Control QuantityFrame = null!;
        internal Button Remove = null!;
        internal CheckBox? Care;
        internal int Count => int.TryParse(Quantity.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
        internal bool Wrong => Count is < 1 or > MostEach || Count > Item.Available;
    }
    private const int MostEach = 100, MostLines = 30;

    private readonly ApiClient api;
    private readonly List<Person> people;
    private readonly bool peopleCut;
    private readonly List<Option> options;
    private readonly List<Line> lines = [];
    private readonly Label title = Kit.Text("Tạo đơn giúp khách", new Font("Segoe UI", 17f, FontStyle.Bold)),
        intro = Kit.Text("Đơn vào lịch sử của khách, theo giá và khuyến mãi khách đang được hưởng. Đơn tạo xong chờ duyệt như đơn đặt trên web.", Kit.Body, Ui.Muted);

    private readonly Label customerCaption = Kit.Text("Khách hàng", Kit.Strong), pickCaption = Kit.Text("Thêm sản phẩm", Kit.Strong);
    private readonly SearchField customerPick = new("orderCustomerPick", "Tìm tên, số điện thoại hoặc email");
    private readonly KitGrid customerResults = new("orderCustomerResults", "Kết quả tìm khách", headers: false, openOnClick: true, height: 48);
    private readonly Card chosen = new() { Name = "orderCustomerCard" };
    private readonly Label chosenName = Kit.Text("", Kit.Strong), chosenDetail = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Card newCard = new() { Name = "orderNewCustomer" };
    private readonly Label newHint = Kit.Text("Khách có email thì sau này tự mở được tài khoản trên web bằng “Quên mật khẩu”.", Kit.Small, Ui.Muted);
    private readonly Button newButton, changeButton, saveCustomer, cancelCustomer;

    private readonly SearchField pick = new("orderProductPick", "Tìm tên sản phẩm hoặc SKU, Enter để thêm");
    private readonly KitGrid results = new("orderProductResults", "Kết quả tìm sản phẩm", headers: false, openOnClick: true, height: 48);
    private readonly Card linesCard = new() { Title = "Hàng khách mua" };
    private readonly Panel rows = new() { Name = "orderRows", AutoScroll = true, BackColor = Ui.Surface };
    private readonly Label[] heads;
    private readonly Label emptyLines = Kit.Text("Chưa có hàng. Tìm sản phẩm ở ô trên để thêm vào đơn.", Kit.Body, Ui.Muted);

    private readonly Card sideCard = new() { Title = "Giao hàng và thanh toán" };
    private readonly ScrollArea side = new();
    private readonly Dictionary<string, (Label Caption, Control Surface, Control Input)> fields = [];
    private readonly ComboBox addressCombo = Ui.Combo(), methodCombo = Ui.Combo(new Choice("cod", "Thu tiền khi giao (COD)"), new Choice("banking", "Chuyển khoản ngân hàng")), voucherCombo = Ui.Combo();
    private readonly Label addressText = Kit.Text("", Kit.Body), methodHint = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly CheckBox saveAddress = Check("orderSaveAddress", "Lưu địa chỉ này cho khách"), usePoints = Check("orderUsePoints", ""), useCredit = Check("orderUseCredit", "");
    private readonly OrderSums sums = new();
    private readonly Notice notice = new("orderCreateNotice");
    private readonly Button submit, cancel;
    private readonly System.Windows.Forms.Timer quoting = new() { Interval = 300 }, finding = new() { Interval = 350 };

    private Person? customer;
    private List<Address> addresses = [];
    private JsonElement? quote;
    private string problem = "", quoteProblem = "", pickedVoucher = "auto", voucherGone = "";
    private int quoteRun, findRun;
    private bool filling, adding, savingCustomer, completed, arranging, pricing;
    private Dictionary<string, object?>? sentInput;

    internal bool Busy { get; private set; }
    internal bool Unknown { get; private set; }
    internal string OrderId { get; private set; } = "";
    internal string Code { get; private set; } = "";
    internal string CustomerName => customer?.Name ?? "";
    internal string Message => notice.Text;
    internal int LineCount => lines.Count;
    internal bool Pricing => pricing;
    internal long? Total => quote is { } q ? Amount(q, "totalVnd") : null;
    internal bool CanSubmit => submit.Enabled;

    internal OrderCreateForm(ApiClient api, IReadOnlyList<JsonElement> customers, bool customersCut, IReadOnlyList<JsonElement> products, string? customerId = null)
    {
        this.api = api;
        peopleCut = customersCut;
        Text = "Tạo đơn giúp khách";
        Name = "orderCreateForm";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Ui.Prepare(this);
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(Math.Min(this.S(1160), screen.Width - this.S(40)), Math.Min(this.S(780), screen.Height - this.S(56)));
        MinimumSize = new Size(this.S(940), this.S(600));
        people = customers.Select(ReadPerson).ToList();
        options = products.Where(p => Ui.Text(p, "business_status") == "active").SelectMany(p => Ui.Rows(p, "variants").Where(v => !Ui.Text(v, "active").Equals("false", StringComparison.OrdinalIgnoreCase))
                .Select(v => new Option(Ui.Text(v, "id"), Ui.Text(v, "sku"), Ui.Text(p, "name") is { Length: > 0 } name ? name : Ui.Text(p, "model_code"), PurchaseOrder.OptionText(v), Kit.Int(v, "available"), Amount(v, "priceVnd"),
                    Kit.Int(v, "standardWarrantyMonths") > 0 && Ui.Text(v, "careFeeVnd").Length > 0 ? Amount(v, "careFeeVnd") : null)))
            .Where(x => x.VariantId.Length > 0).DistinctBy(x => x.VariantId).OrderBy(x => x.Product, StringComparer.CurrentCulture).ThenBy(x => x.Sku, StringComparer.Ordinal).ToList();

        newButton = Ui.Button("Khách mới", (_, _) => StartCustomer()); newButton.Name = "orderNewCustomerButton";
        changeButton = Ui.Button("Đổi khách", (_, _) => { Choose(null); customerPick.Box.Focus(); }); changeButton.Name = "orderChangeCustomer";
        saveCustomer = Ui.Button("Thêm khách", async (_, _) => await SaveCustomerAsync(), true); saveCustomer.Name = "orderSaveCustomer";
        cancelCustomer = Ui.Button("Thôi", (_, _) => { adding = false; Evaluate(); customerPick.Box.Focus(); }); cancelCustomer.Name = "orderCancelCustomer";
        chosen.Controls.AddRange([chosenName, chosenDetail, changeButton]);
        AddField(newCard, "newName", "Tên khách", Box("orderNewName", 100));
        AddField(newCard, "newPhone", "Số điện thoại", Box("orderNewPhone", 20));
        AddField(newCard, "newEmail", "Email (không bắt buộc)", Box("orderNewEmail", 254));
        newCard.Controls.AddRange([newHint, saveCustomer, cancelCustomer]);

        customerResults.AddColumn("Name", "", 55, 160, sortable: false);
        customerResults.AddColumn("Contact", "", 45, 140, true, false);
        customerResults.Visible = false;
        customerResults.RowOpened += x => { if (x is Person p) Choose(p); };
        Dropdown(customerPick, customerResults);
        customerPick.Box.TextChanged += (_, _) => SearchPeople();
        customerPick.Submitted += () => { if (customerResults.Visible && customerResults.SelectedSource is Person p) Choose(p); };
        finding.Tick += async (_, _) => { finding.Stop(); await FindOnServerAsync(); };

        heads = [Kit.Text("Sản phẩm / SKU", Kit.SmallStrong, Ui.Muted), Kit.Text("Số lượng", Kit.SmallStrong, Ui.Muted), Kit.Text("Thành tiền", Kit.SmallStrong, Ui.Muted)];
        heads[2].TextAlign = ContentAlignment.MiddleRight;
        rows.Controls.AddRange([.. heads, emptyLines]);
        linesCard.Controls.Add(rows);
        results.AddColumn("Item", "", 60, 200, sortable: false);
        results.AddColumn("Stock", "", 40, 140, true, false);
        results.Visible = false;
        results.RowOpened += x => { if (x is Option o) Add(o); };
        Dropdown(pick, results);
        pick.Box.TextChanged += (_, _) => SearchProducts();
        pick.Submitted += () => { if (results.Visible && results.SelectedSource is Option o) Add(o); };

        addressCombo.Name = "orderAddress"; methodCombo.Name = "orderMethod"; voucherCombo.Name = "orderVoucher";
        AddField(side.Body, "address", "Giao đến", addressCombo);
        side.Body.Controls.Add(addressText);
        addressText.AutoEllipsis = false; addressText.TextAlign = ContentAlignment.TopLeft; addressText.Name = "orderAddressText";
        AddField(side.Body, "recipient", "Người nhận", Box("orderRecipient", 100));
        AddField(side.Body, "phone", "Số điện thoại nhận hàng", Box("orderPhone", 20));
        AddField(side.Body, "province", "Tỉnh / Thành phố", Box("orderProvince", 100));
        AddField(side.Body, "ward", "Phường / Xã", Box("orderWard", 100));
        AddField(side.Body, "addressLine", "Số nhà, tên đường", Box("orderAddressLine", 300));
        side.Body.Controls.Add(saveAddress);
        AddField(side.Body, "method", "Thanh toán", methodCombo);
        methodHint.AutoEllipsis = false; methodHint.TextAlign = ContentAlignment.TopLeft;
        side.Body.Controls.Add(methodHint);
        AddField(side.Body, "voucher", "Voucher", voucherCombo);
        side.Body.Controls.AddRange([usePoints, useCredit]);
        sideCard.SetBody(side);
        FillVouchers(); FillAddresses();
        addressCombo.SelectedIndexChanged += (_, _) => { if (!filling) { PrefillRecipient(); Evaluate(); Arrange(); } };
        methodCombo.SelectedIndexChanged += (_, _) => { Evaluate(); Arrange(); };
        voucherCombo.SelectedIndexChanged += (_, _) => { if (filling) return; pickedVoucher = Ui.Selected(voucherCombo); voucherGone = ""; Reprice(); };
        usePoints.CheckedChanged += (_, _) => { if (!filling) Reprice(); };
        useCredit.CheckedChanged += (_, _) => { if (!filling) Reprice(); };
        quoting.Tick += async (_, _) => { quoting.Stop(); await QuoteAsync(); };

        notice.BackColor = sums.BackColor = Ui.Paper;
        submit = Ui.Button("Tạo đơn", async (_, _) => await SubmitAsync(), true); submit.Name = "submitOrder";
        cancel = Ui.Button("Hủy", (_, _) => Close()); cancel.Name = "cancelOrder";
        CancelButton = cancel;
        Controls.AddRange([title, intro, customerCaption, customerPick, newButton, chosen, newCard, pickCaption, pick, linesCard, sideCard, sums, notice, cancel, submit, results, customerResults]);
        FormClosing += BeforeClose;
        Layout += (_, _) => Arrange();
        rows.Layout += (_, _) => ArrangeRows();
        Shown += (_, _) => (customer is null ? customerPick.Box : pick.Box).Focus();
        if (customerId is not null && people.FirstOrDefault(p => p.Id == customerId) is { } known) Choose(known);
        Evaluate();
    }

    // ------------------------------------------------------------------ small parts
    private static CheckBox Check(string name, string text) => new() { Name = name, Text = text, UseMnemonic = false, AutoSize = false, Font = Kit.Body, BackColor = Ui.Surface, ForeColor = Ui.Ink };
    private TextBox Box(string name, int most)
    {
        var box = new TextBox { Name = name, MaxLength = most };
        box.TextChanged += (_, _) => { if (!filling && submit is not null) Evaluate(); };
        return box;
    }
    private void AddField(Control parent, string key, string caption, Control input)
    {
        var label = Kit.Text(caption, Kit.Small, Ui.Muted);
        input.AccessibleName = caption;
        var surface = Ui.FrameInput(input); surface.Dock = DockStyle.None;
        fields[key] = (label, surface, input);
        parent.Controls.AddRange([label, surface]);
        if (parent == side.Body) input.Enter += (_, _) => side.Reveal(surface);
    }
    private string Typed(string key) => fields[key].Input.Text.Trim();
    private static long Amount(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static string Money(long value) => Kit.N(value) + " ₫";
    private static Person ReadPerson(JsonElement r) => new(Ui.Text(r, "id", "user_id"), Ui.Text(r, "display_name", "name"), Ui.Text(r, "phone"), Ui.Text(r, "email"), Kit.Int(r, "order_count"));
    private static string Plain(string text) => new string(text.Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
    private static string PhoneDigits(string text) { var d = new string(text.Where(char.IsAsciiDigit).ToArray()); return d.StartsWith("84", StringComparison.Ordinal) ? "0" + d[2..] : d; }
    /// <summary>A list that drops down under its search box: arrow down enters it, Escape closes it.</summary>
    private static void Dropdown(SearchField field, KitGrid list)
    {
        field.Box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Down && list.Visible && list.Rows.Count > 0) { e.Handled = e.SuppressKeyPress = true; list.Focus(); } };
        list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { e.Handled = true; field.Box.Focus(); list.Visible = false; } };
    }

    // ------------------------------------------------------------------ customer
    internal IReadOnlyList<Person> FindPeople(string query)
    {
        var words = Plain(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // A phone number matches however it was typed or stored: spaces, dots or +84.
        var digits = query.All(c => char.IsAsciiDigit(c) || c is ' ' or '.' or '-' or '+' or '(' or ')') ? PhoneDigits(query) : "";
        return words.Length == 0 ? [] : people.Where(p => digits.Length >= 3 && PhoneDigits(p.Phone).Contains(digits, StringComparison.Ordinal)
            || words.All(w => Plain(p.Name + " " + p.Phone + " " + p.Email).Contains(w, StringComparison.Ordinal))).Take(8).ToList();
    }
    private void SearchPeople()
    {
        finding.Stop();
        var query = customerPick.Box.Text.Trim(); var found = FindPeople(query);
        customerResults.Fill(found.Select(p => new KitRow(p.Id, p, new KitCell(p.Name, p.Orders > 0 ? Kit.N(p.Orders) + " đơn" : "Chưa mua", Bold: true), new KitCell(p.Phone, p.Email, Color: Ui.Muted))).ToList());
        customerResults.Visible = query.Length > 0 && found.Count > 0;
        if (customerResults.Visible) customerResults.BringToFront();
        // The page reads the first 1,000 customers; beyond that the server looks.
        if (peopleCut && query.Length >= 3 && found.Count < 8) finding.Start();
        problem = query.Length > 0 && found.Count == 0 ? $"Không tìm thấy khách “{query}”. Bấm Khách mới để thêm." : "";
        Evaluate(); Arrange();
    }
    private async Task FindOnServerAsync()
    {
        var run = ++findRun; var query = customerPick.Box.Text.Trim();
        var more = await Kit.Optional(() => Kit.AllRows(api, "customers", query, 1, CancellationToken.None));
        if (IsDisposed || run != findRun || more is null || query != customerPick.Box.Text.Trim()) return;
        var added = more.Select(ReadPerson).Where(p => people.All(x => x.Id != p.Id)).ToList();
        if (added.Count == 0) return;
        people.AddRange(added); SearchPeople(); finding.Stop();
    }
    internal void Choose(Person? person)
    {
        if (Busy || Unknown) return;
        customer = person; adding = false; problem = ""; findRun++; finding.Stop();
        filling = true; customerPick.Box.Clear(); usePoints.Checked = useCredit.Checked = false; filling = false;
        customerResults.Visible = false;
        addresses = []; pickedVoucher = "auto"; voucherGone = ""; quote = null;
        FillVouchers(); FillAddresses();
        if (person is not null) { chosenName.Text = person.Name; _ = LoadAddressesAsync(person); if (IsHandleCreated) pick.Box.Focus(); }
        Reprice(); Arrange();
    }
    private async Task LoadAddressesAsync(Person person)
    {
        try
        {
            var data = await api.GetAsync<JsonElement>("api/admin/customers/" + Uri.EscapeDataString(person.Id));
            if (IsDisposed || customer?.Id != person.Id) return;
            addresses = Ui.Rows(data, "addresses").Select(a => new Address(Ui.Text(a, "recipient"), Ui.Text(a, "phone"), Ui.Text(a, "province"), Ui.Text(a, "ward"), Ui.Text(a, "address_line"))).ToList();
            // Whatever was typed while the addresses were on their way stays.
            if (Typed("addressLine").Length == 0) FillAddresses();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or OperationCanceledException)
        {
            if (IsDisposed || customer?.Id != person.Id) return;
            problem = "Chưa đọc được địa chỉ đã lưu của khách: " + Ui.Error(ex) + " Bạn vẫn nhập địa chỉ mới được.";
        }
        Evaluate(); Arrange();
    }
    private void StartCustomer()
    {
        if (Busy || Unknown) return;
        var typed = customerPick.Box.Text.Trim(); var phone = typed.Length > 0 && typed.All(c => char.IsAsciiDigit(c) || c is ' ' or '.' or '-' or '+');
        adding = true; problem = "";
        filling = true; fields["newName"].Input.Text = phone ? "" : typed; fields["newPhone"].Input.Text = phone ? typed : ""; fields["newEmail"].Input.Text = ""; customerPick.Box.Clear(); filling = false;
        customerResults.Visible = false;
        Evaluate(); Arrange();
        fields[phone || typed.Length == 0 ? "newName" : "newPhone"].Input.Focus();
    }
    internal async Task SaveCustomerAsync()
    {
        if (savingCustomer || !saveCustomer.Enabled) return;
        var input = new Dictionary<string, object?> { ["name"] = Typed("newName"), ["phone"] = Typed("newPhone"), ["email"] = Typed("newEmail") };
        savingCustomer = true; problem = ""; Evaluate();
        try
        {
            var result = await api.CommandAsync("create_customer", input, api.PendingCommands.For("create_customer", input));
            api.PendingCommands.Succeeded("create_customer", input);
            if (IsDisposed) return;
            var person = new Person(Ui.Text(result, "customerId"), Ui.Text(result, "name"), Ui.Text(result, "phone"), Ui.Text(result, "email"), 0);
            people.Add(person); savingCustomer = false; Choose(person);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            problem = ex is HttpRequestException or OperationCanceledException ? "Chưa rõ khách đã được thêm chưa vì kết nối bị ngắt. Bấm Thêm khách lần nữa: máy chủ nhận ra lần gửi trước nên không tạo hai khách." : Ui.Error(ex);
        }
        finally { savingCustomer = false; if (!IsDisposed) { Evaluate(); Arrange(); } }
    }

    // ------------------------------------------------------------------ goods
    internal IReadOnlyList<Option> Find(string query)
    {
        var words = Plain(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? [] : options.Where(o => { var text = Plain(o.Product + " " + o.Sku + " " + o.Options); return words.All(w => text.Contains(w, StringComparison.Ordinal)); }).OrderBy(o => o.Available <= 0).Take(8).ToList();
    }
    private void SearchProducts()
    {
        var query = pick.Box.Text.Trim(); var found = Find(query);
        results.Fill(found.Select(o => { var there = lines.Any(x => x.Item.VariantId == o.VariantId); return new KitRow(o.VariantId, o, new KitCell(o.Product, o.Identity, Bold: true),
            new KitCell(Money(o.Price), there ? "Đã có trong đơn" : o.Available > 0 ? $"Còn {Kit.N(o.Available)}" : "Hết hàng", Color: there ? Ui.Primary : o.Available > 0 ? Ui.Ink : Ui.Danger)); }).ToList());
        results.Visible = query.Length > 0 && found.Count > 0;
        if (results.Visible) results.BringToFront();
        problem = query.Length > 0 && found.Count == 0 ? $"Không có hàng đang bán khớp “{query}”. Thử tên khác hoặc mã SKU." : "";
        Evaluate(); Arrange();
    }
    /// <summary>Adds a version to the order, or moves to its line when it is already there.</summary>
    internal void Add(Option o)
    {
        if (Busy || Unknown) return;
        results.Visible = false; pick.Box.Clear(); problem = "";
        if (lines.FirstOrDefault(x => x.Item.VariantId == o.VariantId) is { } existing) { existing.Quantity.Focus(); return; }
        if (o.Available <= 0) { problem = $"{o.Product} ({o.Sku}) đã hết hàng nên chưa đặt được."; Evaluate(); return; }
        if (lines.Count >= MostLines) { problem = $"Một đơn nhận tối đa {MostLines} dòng hàng."; Evaluate(); return; }
        var line = new Line(o);
        line.Row = new Panel { Name = "orderLine", BackColor = Ui.Surface, AccessibleRole = AccessibleRole.Row, AccessibleName = o.Product };
        line.Name = Kit.Text(o.Product, Kit.Strong);
        line.Identity = Kit.Text(o.Identity + " · " + Money(o.Price), Kit.Small, Ui.Muted);
        line.Quantity = new TextBox { Name = "orderQuantity", AccessibleName = "Số lượng " + o.Product, MaxLength = 3, Font = new Font("Segoe UI Semibold", 12f), TextAlign = HorizontalAlignment.Right, Text = "1" };
        line.QuantityFrame = Ui.FrameInput(line.Quantity); line.QuantityFrame.Dock = DockStyle.None;
        line.Total = Kit.Text("", Kit.Strong); line.Total.TextAlign = ContentAlignment.MiddleRight;
        line.Hint = Kit.Text("", Kit.Small, Ui.Muted);
        line.Remove = Kit.Plain("×", "Bỏ dòng " + o.Product, (_, _) => Drop(line)); line.Remove.Name = "orderRemove"; line.Remove.Font = new Font("Segoe UI", 13f);
        line.Quantity.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar);
        line.Quantity.TextChanged += (_, _) => { problem = ""; Reprice(); };
        line.Quantity.Enter += (_, _) => line.Quantity.SelectAll();
        line.Row.Controls.AddRange([line.Name, line.Identity, line.QuantityFrame, line.Hint, line.Total, line.Remove]);
        if (o.Care is { } fee)
        {
            line.Care = Check("orderCare", $"BotZone Care +{Money(fee)} mỗi máy"); line.Care.Font = Kit.Small; line.Care.AccessibleName = $"Mua BotZone Care cho {o.Product}, {Money(fee)} mỗi máy";
            line.Care.CheckedChanged += (_, _) => Reprice();
            line.Row.Controls.Add(line.Care);
        }
        lines.Add(line); rows.Controls.Add(line.Row);
        Reprice(); rows.PerformLayout(); rows.ScrollControlIntoView(line.Row); line.Quantity.Focus();
    }
    private void Drop(Line line)
    {
        if (Busy || Unknown) return;
        lines.Remove(line); line.Row.Dispose(); problem = "";
        Reprice(); rows.PerformLayout(); pick.Box.Focus();
    }
    /// <summary>Types a line's quantity as a person would; for checks.</summary>
    internal void Type(string variantId, string quantity) { if (lines.FirstOrDefault(x => x.Item.VariantId == variantId) is { } line) line.Quantity.Text = quantity; }

    // ------------------------------------------------------------------ delivery
    private void FillAddresses()
    {
        filling = true;
        addressCombo.Items.Clear();
        for (var i = 0; i < addresses.Count; i++) addressCombo.Items.Add(new Choice(i.ToString(CultureInfo.InvariantCulture), $"{addresses[i].Line}, {addresses[i].Ward}, {addresses[i].Province}"));
        addressCombo.Items.Add(new Choice("new", addresses.Count > 0 ? "Địa chỉ khác…" : "Địa chỉ mới"));
        addressCombo.SelectedIndex = 0;
        foreach (var key in new[] { "province", "ward", "addressLine" }) fields[key].Input.Text = "";
        saveAddress.Checked = addresses.Count == 0;
        PrefillRecipient(true);
        filling = false;
    }
    private void PrefillRecipient(bool replace = false)
    {
        if (replace || Typed("recipient").Length == 0) fields["recipient"].Input.Text = customer?.Name ?? "";
        if (replace || Typed("phone").Length == 0) fields["phone"].Input.Text = customer?.Phone ?? "";
    }
    private Address? Saved => int.TryParse(Ui.Selected(addressCombo), out var i) && i < addresses.Count ? addresses[i] : null;
    private Address Delivery => Saved ?? new(Typed("recipient"), Typed("phone"), Typed("province"), Typed("ward"), Typed("addressLine"));
    private string? AddressProblem()
    {
        var a = Delivery;
        var missing = new[] { (a.Recipient, "người nhận"), (a.Phone, "số điện thoại"), (a.Province, "tỉnh/thành phố"), (a.Ward, "phường/xã"), (a.Line, "số nhà, tên đường") }.Where(x => x.Item1.Trim().Length < 2).Select(x => x.Item2).ToList();
        if (missing.Count > 0) return "Địa chỉ giao còn thiếu " + string.Join(", ", missing) + ".";
        return PhoneDigits(a.Phone).Length is < 9 or > 15 ? "Số điện thoại nhận hàng phải có 9–15 chữ số." : null;
    }

    // ------------------------------------------------------------------ price
    private void FillVouchers()
    {
        filling = true;
        voucherCombo.Items.Clear();
        voucherCombo.Items.Add(new Choice("auto", "Tự chọn mã tốt nhất"));
        voucherCombo.Items.Add(new Choice("none", "Không dùng voucher"));
        if (quote is { } q)
            foreach (var o in Ui.Rows(q, "offers").Where(o => Ui.Text(o, "eligible").Equals("true", StringComparison.OrdinalIgnoreCase)))
                voucherCombo.Items.Add(new Choice(Ui.Text(o, "code"), $"{Ui.Text(o, "code")} · giảm {Money(Amount(o, "discountVnd"))}"));
        for (var i = 0; i < voucherCombo.Items.Count; i++) if (voucherCombo.Items[i] is Choice c && c.Value == pickedVoucher) voucherCombo.SelectedIndex = i;
        if (voucherCombo.SelectedIndex < 0) { voucherCombo.Items.Add(new Choice(pickedVoucher, pickedVoucher)); voucherCombo.SelectedIndex = voucherCombo.Items.Count - 1; }
        filling = false;
    }
    private object[] Goods() => lines.Select(x => (object)new Dictionary<string, object?> { ["variantId"] = x.Item.VariantId, ["quantity"] = x.Count, ["care"] = x.Care?.Checked == true }).ToArray();
    /// <summary>What was priced is out of date: nothing can be sent until the server answers again.</summary>
    private void Reprice()
    {
        if (submit is null) return;
        quoteRun++; quoting.Stop(); quote = null; quoteProblem = "";
        pricing = customer is not null && lines.Count > 0 && lines.All(x => !x.Wrong);
        if (pricing) quoting.Start();
        Evaluate(); Arrange();
    }
    private async Task QuoteAsync()
    {
        if (customer is not { } buyer || !pricing) return;
        var run = quoteRun;
        try
        {
            var data = await api.PostAsync<JsonElement>("api/admin/quote", new Dictionary<string, object?>
            {
                ["customerId"] = buyer.Id, ["items"] = Goods(), ["promotionCode"] = pickedVoucher is "auto" or "none" ? "" : pickedVoucher, ["autoPromotion"] = pickedVoucher == "auto",
                ["usePoints"] = usePoints.Checked, ["useCredit"] = useCredit.Checked
            });
            if (IsDisposed || run != quoteRun) return;
            quote = data; pricing = false; FillVouchers();
        }
        catch (Exception ex)
        {
            if (IsDisposed || run != quoteRun) return;
            pricing = false;
            if (ex is ApiException { Code: "PROMO_INVALID" or "PROMO_LIMIT" } && pickedVoucher is not ("auto" or "none"))
            {
                voucherGone = $"Mã {pickedVoucher} không còn dùng được cho đơn này. Đã chuyển sang tự chọn mã.";
                pickedVoucher = "auto"; FillVouchers(); Reprice(); return;
            }
            quoteProblem = Ui.Error(ex);
        }
        Evaluate(); Arrange();
    }

    // ------------------------------------------------------------------ state
    private void Evaluate()
    {
        if (IsDisposed || submit is null) return;
        var locked = Busy || Unknown;
        chosenDetail.Text = customer is { } c ? string.Join(" · ", new[] { c.Phone, c.Email, c.Orders > 0 ? Kit.N(c.Orders) + " đơn" : "khách mới" }.Where(x => x.Length > 0)) : "";
        var priced = quote is { } q ? Ui.Rows(q, "items").GroupBy(x => Ui.Text(x, "variantId")).ToDictionary(g => g.Key, g => g.First()) : [];
        foreach (var line in lines)
        {
            var off = 0L; var before = line.Item.Price * line.Count + (line.Care?.Checked == true ? (line.Item.Care ?? 0) * line.Count : 0);
            if (priced.TryGetValue(line.Item.VariantId, out var row)) { off = Amount(row, "saleVnd") + Amount(row, "orderDiscountVnd") + Amount(row, "voucherVnd") + Amount(row, "pointsVnd"); before = Amount(row, "grossVnd") + Amount(row, "careVnd"); }
            line.Total.Text = line.Count > 0 ? Money(before - off) : "—"; line.Total.ForeColor = line.Count > 0 ? Ui.Ink : Ui.Muted;
            line.Hint.Text = line.Count > line.Item.Available ? $"Chỉ còn {Kit.N(line.Item.Available)}" : line.Count is < 1 or > MostEach ? $"Từ 1 đến {MostEach}" : off > 0 ? "Đã giảm " + Money(off) : $"Còn {Kit.N(line.Item.Available)}";
            line.Hint.ForeColor = line.Wrong ? Ui.Danger : off > 0 ? Ui.Success : Ui.Muted;
            line.Quantity.ReadOnly = locked; line.Remove.Enabled = !locked; if (line.Care is { } care) care.Enabled = !locked;
        }
        linesCard.Title = lines.Count == 0 ? "Hàng khách mua" : $"Hàng khách mua ({Kit.N(lines.Sum(x => x.Count))} sản phẩm)";
        emptyLines.Visible = lines.Count == 0;

        var points = quote is { } p ? Amount(p, "availablePoints") : 0; var credit = quote is { } s ? Amount(s, "availableCreditVnd") : 0;
        if (quote is not null)
        {
            usePoints.Text = points > 0 ? $"Dùng điểm thưởng (khách có {Kit.N(points)} điểm)" : "Khách chưa có điểm thưởng";
            useCredit.Text = credit > 0 ? $"Trả bằng số dư mua hàng (khách có {Money(credit)})" : "Khách chưa có số dư mua hàng";
        }
        else if (customer is null || usePoints.Text.Length == 0) { usePoints.Text = "Dùng điểm thưởng"; useCredit.Text = "Trả bằng số dư mua hàng"; }
        usePoints.Enabled = !locked && (points > 0 || usePoints.Checked); useCredit.Enabled = !locked && (credit > 0 || useCredit.Checked);
        saveAddress.Enabled = !locked;
        foreach (var (_, f) in fields) f.Input.Enabled = !locked;
        customerPick.Enabled = pick.Enabled = newButton.Enabled = changeButton.Enabled = !locked;
        saveCustomer.Enabled = !savingCustomer && Typed("newName").Length >= 2 && PhoneDigits(Typed("newPhone")).Length is >= 9 and <= 15;
        saveCustomer.Text = savingCustomer ? "Đang thêm…" : "Thêm khách"; cancelCustomer.Enabled = !savingCustomer;
        methodHint.Text = Ui.Selected(methodCombo) == "cod" ? "Nhân viên giao thu tiền mặt." : "Khách chuyển khoản trong 24 giờ; nhận được tiền thì ghi nhận trong đơn rồi duyệt.";
        addressText.Text = Saved?.Text ?? "";
        sums.Set(quote, pricing);

        var wrong = lines.FirstOrDefault(x => x.Wrong);
        var delivery = AddressProblem();
        string message; Tone tone;
        if (Unknown) (message, tone) = ("Chưa rõ đơn đã được tạo chưa vì kết nối bị ngắt khi gửi. Bấm Gửi lại: máy chủ nhận ra lần gửi trước nên không tạo hai đơn. Nội dung đã khóa.", Tone.Warn);
        else if (problem.Length > 0) (message, tone) = (problem, Tone.Bad);
        else if (adding) (message, tone) = ("Nhập tên và số điện thoại rồi bấm Thêm khách. Mỗi số điện thoại chỉ thuộc một khách.", Tone.Info);
        else if (customer is null) (message, tone) = ("Chọn khách trước để tính đúng khuyến mãi, điểm và số dư của khách.", Tone.Info);
        else if (lines.Count == 0) (message, tone) = ("Tìm sản phẩm theo tên hoặc SKU rồi bấm Enter để thêm.", Tone.Info);
        else if (wrong is not null) (message, tone) = (wrong.Count > wrong.Item.Available && wrong.Count <= MostEach ? $"{wrong.Item.Product} chỉ còn {Kit.N(wrong.Item.Available)} sản phẩm." : $"Số lượng {wrong.Item.Product} cần từ 1 đến {MostEach}.", Tone.Warn);
        else if (quoteProblem.Length > 0) (message, tone) = (quoteProblem, Tone.Bad);
        else if (delivery is not null) (message, tone) = (delivery, Tone.Warn);
        else if (voucherGone.Length > 0) (message, tone) = (voucherGone, Tone.Warn);
        else (message, tone) = ("Tạo đơn sẽ giữ hàng 24 giờ và báo cho khách. Đơn nằm ở Chờ xác nhận để duyệt.", Tone.Info);
        notice.Show(message, tone);
        var can = customer is not null && !adding && lines.Count > 0 && wrong is null && quote is not null && delivery is null;
        var label = submit.Text;
        submit.Text = submit.AccessibleName = Unknown ? "Gửi lại" : can ? "Tạo đơn · " + Money(Total ?? 0) : "Tạo đơn";
        submit.Enabled = (can || Unknown) && !Busy;
        // The button carries the total, so it is measured again when that changes.
        if (submit.Text != label && IsHandleCreated) Arrange();
    }
    private Dictionary<string, object?> Input()
    {
        var q = quote!.Value; var a = Delivery;
        return new()
        {
            ["customerId"] = customer!.Id, ["items"] = Goods(), ["promotionCode"] = Ui.Text(q, "promotionCode"), ["points"] = Kit.Int(q, "pointsUsed"), ["creditVnd"] = Ui.Text(q, "creditVnd"), ["quoteHash"] = Ui.Text(q, "quoteHash"),
            ["address"] = new Dictionary<string, object?> { ["recipient"] = a.Recipient, ["phone"] = a.Phone, ["province"] = a.Province, ["ward"] = a.Ward, ["addressLine"] = a.Line, ["country"] = "VN" },
            ["method"] = Ui.Selected(methodCombo), ["saveAddress"] = Saved is null && saveAddress.Checked
        };
    }
    internal async Task SubmitAsync()
    {
        if (Busy || !submit.Enabled) return;
        var input = Unknown && sentInput is not null ? sentInput : Input();
        Busy = true; problem = ""; cancel.Focus(); Evaluate();
        using var busy = Ui.Busy(submit, "Đang tạo…");
        notice.Show("Đang tạo đơn…", Tone.Info);
        var stale = false;
        try
        {
            sentInput = input;
            // Same key for the same content: a click again after a lost reply returns the order already made.
            var result = await api.CommandAsync("place_order_for_customer", input, api.PendingCommands.For("place_order_for_customer", input));
            api.PendingCommands.Succeeded("place_order_for_customer", input);
            OrderId = Ui.Text(result, "orderId"); Code = Ui.Text(result, "orderNo");
            completed = true; Busy = false; Unknown = false;
            if (!IsDisposed) { DialogResult = DialogResult.OK; Close(); }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            if (ex is HttpRequestException or OperationCanceledException) Unknown = true;
            else
            {
                sentInput = null; Unknown = false; stale = ex is ApiException { Code: "QUOTE_CHANGED" };
                problem = stale ? "Giá hoặc khuyến mãi vừa đổi nên đơn chưa được tạo. Xem lại tổng tiền mới rồi bấm Tạo đơn." : Ui.Error(ex) + " Chưa tạo đơn; nội dung đang nhập được giữ.";
            }
        }
        finally
        {
            Busy = false;
            if (!IsDisposed && !completed) { if (stale) Reprice(); Evaluate(); Arrange(); submit.Focus(); }
        }
    }
    private void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (completed) return;
        if (Busy)
        {
            if (MessageBox.Show(this, "Đơn đang gửi. Đóng cửa sổ không hủy yêu cầu tại máy chủ; trang sẽ đọc lại danh sách.\n\nĐóng cửa sổ này?", "Đang tạo đơn", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
            else { Unknown = true; DialogResult = DialogResult.Abort; }
        }
        else if (Unknown) DialogResult = DialogResult.Abort;
        else if (lines.Count > 0 && MessageBox.Show(this, "Bỏ đơn đang lập?", "Chưa tạo đơn", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
    }

    // ------------------------------------------------------------------ layout
    private void ArrangeRows()
    {
        if (rows.Width < 100) return;
        int width = rows.ClientSize.Width, pad = this.S(16), gap = this.S(12), quantity = this.S(84), total = this.S(150), remove = this.S(36);
        var name = Math.Max(this.S(150), width - pad * 2 - quantity - total - remove - gap * 3);
        int[] lefts = [pad, pad + name + gap, pad + name + gap + quantity + gap];
        var y = -rows.VerticalScroll.Value;
        heads[0].SetBounds(lefts[0], y + this.S(4), name, this.S(22)); heads[1].SetBounds(lefts[1], y + this.S(4), quantity, this.S(22)); heads[2].SetBounds(lefts[2], y + this.S(4), total, this.S(22));
        y += this.S(30);
        emptyLines.SetBounds(pad, y + this.S(16), width - pad * 2, this.S(48));
        foreach (var line in lines)
        {
            var row = this.S(line.Care is null ? 74 : 92);
            line.Row.SetBounds(0, y, width, row);
            line.Name.SetBounds(lefts[0], this.S(8), name, this.S(24)); line.Identity.SetBounds(lefts[0], this.S(32), name, this.S(20));
            line.Care?.SetBounds(lefts[0], this.S(56), name, this.S(26));
            line.QuantityFrame.SetBounds(lefts[1], this.S(8), quantity, this.S(40));
            line.Total.SetBounds(lefts[2], this.S(14), total, this.S(26));
            line.Hint.TextAlign = ContentAlignment.MiddleRight; line.Hint.SetBounds(lefts[1], this.S(48), quantity + gap + total, this.S(20));
            line.Remove.SetBounds(width - pad - remove, this.S(10), remove, this.S(36));
            y += row;
        }
        rows.AutoScrollMinSize = new Size(0, this.S(38) + lines.Sum(x => this.S(x.Care is null ? 74 : 92)));
    }
    private int Place(string key, int x, int y, int width)
    {
        var f = fields[key]; f.Caption.Visible = f.Surface.Visible = true;
        f.Caption.SetBounds(x, y, width, this.S(20)); f.Surface.SetBounds(x, y + this.S(22), width, this.S(40));
        return y + this.S(22) + this.S(40) + this.S(7);
    }
    private int Tall(Label label, int width) => label.Text.Length == 0 ? 0 : TextRenderer.MeasureText(label.Text, label.Font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4);
    private void ArrangeSide()
    {
        int pad = this.S(16), width = side.BodyWidth - pad * 2 - this.S(6), gap = this.S(12), half = (width - gap) / 2, y = this.S(2);
        if (width < 60) return;
        y = Place("address", pad, y, width);
        var typed = Saved is null;
        foreach (var key in new[] { "recipient", "phone", "province", "ward", "addressLine" }) fields[key].Caption.Visible = fields[key].Surface.Visible = typed;
        saveAddress.Visible = typed; addressText.Visible = !typed;
        if (typed)
        {
            Place("recipient", pad, y, half); y = Place("phone", pad + half + gap, y, half);
            Place("province", pad, y, half); y = Place("ward", pad + half + gap, y, half);
            y = Place("addressLine", pad, y, width);
            saveAddress.SetBounds(pad, y - this.S(4), width, this.S(26)); y += this.S(32);
        }
        else { var h = Tall(addressText, width); addressText.SetBounds(pad, y - this.S(4), width, h); y += h + this.S(8); }
        Place("method", pad, y, half); y = Place("voucher", pad + half + gap, y, half);
        voucherCombo.DropDownWidth = methodCombo.DropDownWidth = Math.Max(half, this.S(280));
        var tall = Tall(methodHint, width); methodHint.SetBounds(pad, y - this.S(4), width, tall); y += tall + this.S(4);
        usePoints.SetBounds(pad, y - this.S(4), width, this.S(26)); useCredit.SetBounds(pad, y + this.S(24), width, this.S(26)); y += this.S(60);
        side.SetHeight(y);
    }
    private void Arrange()
    {
        if (arranging || IsDisposed || submit is null || ClientSize.Width < 100) return;
        arranging = true;
        try
        {
            int pad = this.S(24), gap = this.S(16), width = ClientSize.Width - pad * 2, y = this.S(14);
            title.SetBounds(pad - this.S(3), y, width, this.S(34)); intro.SetBounds(pad, y + this.S(36), width, this.S(24));
            y += this.S(74);
            var bottom = ClientSize.Height - this.S(16);
            var go = Kit.Fit(submit); var stop = Kit.Fit(cancel);
            submit.SetBounds(ClientSize.Width - pad - go.Width, bottom - go.Height, go.Width, go.Height);
            cancel.SetBounds(submit.Left - this.S(8) - stop.Width, bottom - go.Height, stop.Width, go.Height);
            var said = cancel.Left - pad - gap; var noticeHeight = Math.Max(go.Height, notice.Measure(said));
            notice.SetBounds(pad, bottom - noticeHeight, said, noticeHeight);
            bottom -= noticeHeight + this.S(14);

            var right = Math.Clamp((int)(width * .43f), this.S(380), this.S(520)); var left = width - right - gap; var sideX = pad + left + gap;
            var sumsHeight = sums.Measure();
            sideCard.SetBounds(sideX, y, right, Math.Max(this.S(160), bottom - sumsHeight - this.S(10) - y));
            sums.SetBounds(sideX, bottom - sumsHeight, right, sumsHeight);
            ArrangeSide();

            customerCaption.SetBounds(pad, y, left, this.S(22)); y += this.S(26);
            var picking = customer is null && !adding;
            customerPick.Visible = newButton.Visible = picking; chosen.Visible = customer is not null && !adding; newCard.Visible = adding;
            if (picking)
            {
                var add = Kit.Fit(newButton);
                customerPick.SetBounds(pad, y, left - add.Width - this.S(8), this.S(40)); newButton.SetBounds(pad + left - add.Width, y, add.Width, this.S(40));
                customerResults.SetBounds(pad, y + this.S(44), left, Math.Min(8, Math.Max(1, customerResults.Rows.Count)) * this.S(48) + 2);
                y += this.S(40);
            }
            else if (adding)
            {
                int inner = this.S(14), w = left - inner * 2, half = (w - this.S(12)) / 2, top = this.S(10);
                Place("newName", inner, top, half); top = Place("newPhone", inner + half + this.S(12), top, half); top = Place("newEmail", inner, top, half);
                newHint.AutoEllipsis = false; newHint.SetBounds(inner + half + this.S(12), top - this.S(72), half, this.S(66)); newHint.TextAlign = ContentAlignment.BottomLeft;
                var save = Kit.Fit(saveCustomer); var no = Kit.Fit(cancelCustomer);
                saveCustomer.SetBounds(inner + w - save.Width, top, save.Width, save.Height); cancelCustomer.SetBounds(saveCustomer.Left - this.S(8) - no.Width, top, no.Width, save.Height);
                newCard.SetBounds(pad, y, left, top + save.Height + this.S(12)); y += newCard.Height;
            }
            else
            {
                var change = Kit.Fit(changeButton);
                chosen.SetBounds(pad, y, left, this.S(62));
                chosenName.SetBounds(this.S(14), this.S(8), left - change.Width - this.S(40), this.S(24)); chosenDetail.SetBounds(this.S(14), this.S(32), left - change.Width - this.S(40), this.S(20));
                changeButton.SetBounds(left - change.Width - this.S(12), (this.S(62) - change.Height) / 2, change.Width, change.Height);
                y += this.S(62);
            }
            y += this.S(14);
            pickCaption.SetBounds(pad, y, left, this.S(22)); y += this.S(26);
            pick.SetBounds(pad, y, left, this.S(40));
            results.SetBounds(pad, y + this.S(44), left, Math.Min(8, Math.Max(1, results.Rows.Count)) * this.S(48) + 2);
            y += this.S(52);
            linesCard.SetBounds(pad, y, left, Math.Max(this.S(120), bottom - y));
            rows.SetBounds(this.S(2), this.S(48), linesCard.Width - this.S(4), Math.Max(this.S(40), linesCard.Height - this.S(54)));
            ArrangeRows();
        }
        finally { arranging = false; }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter)) { _ = SubmitAsync(); return true; }
        if (keyData == Keys.Escape && results.Visible) { results.Visible = false; pick.Box.Focus(); return true; }
        if (keyData == Keys.Escape && customerResults.Visible) { customerResults.Visible = false; customerPick.Box.Focus(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool disposing) { if (disposing) { quoting.Dispose(); finding.Dispose(); } base.Dispose(disposing); }
}

/// <summary>What the customer pays, line by line, as the server priced it: each promotion on its own line.</summary>
internal sealed class OrderSums : Control
{
    private static readonly Font Big = new("Segoe UI Semibold", 14f);
    private List<(string Label, string Amount, Color Color, bool Strong)> lines = [];
    internal OrderSums() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; AccessibleRole = AccessibleRole.StaticText; Name = "orderSums"; }
    internal string Summary => string.Join("; ", lines.Select(x => x.Label + " " + x.Amount));
    /// <summary>The name shown for what one promotion took off an order.</summary>
    internal static string PromotionLabel(JsonElement p) => Ui.Text(p, "kind") switch
    {
        PromotionKinds.Product => "Khuyến mãi sản phẩm · " + Ui.Text(p, "name", "code"),
        PromotionKinds.Order => "Khuyến mãi hóa đơn · " + Ui.Text(p, "name", "code"),
        _ => "Voucher · " + Ui.Text(p, "code")
    };
    internal void Set(JsonElement? quote, bool pricing)
    {
        static long L(JsonElement row, string key) => long.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        static string Money(long v) => (v < 0 ? "−" : "") + Kit.N(Math.Abs(v)) + " ₫";
        lines = [];
        if (quote is not { } q) lines.Add(("Tổng đơn", pricing ? "Đang tính…" : "—", Ui.Muted, true));
        else
        {
            lines.Add(("Tiền hàng và Care", Money(L(q, "subtotalVnd") - L(q, "shippingVnd")), Ui.Ink, false));
            var promotions = Ui.Rows(q, "promotions"); var taken = 0L;
            foreach (var p in promotions) { var off = L(p, "discountVnd"); taken += off; lines.Add((PromotionLabel(p), Money(-off), Ui.Success, false)); }
            if (L(q, "discountVnd") - taken is > 0 and var points) lines.Add(($"Điểm thưởng ({Kit.N(L(q, "pointsUsed"))} điểm)", Money(-points), Ui.Success, false));
            lines.Add(("Phí giao hàng", L(q, "shippingVnd") is > 0 and var fee ? Money(fee) : "Miễn phí", Ui.Ink, false));
            lines.Add(("Tổng đơn", Money(L(q, "totalVnd")), Ui.Ink, true));
            if (L(q, "creditVnd") is > 0 and var credit) { lines.Add(("Trả bằng số dư", Money(-credit), Ui.Success, false)); lines.Add(("Còn thu của khách", Money(L(q, "cashDueVnd")), Ui.Ink, true)); }
        }
        AccessibleName = "Tổng tiền"; AccessibleDescription = Summary; Invalidate();
    }
    internal int Measure() => lines.Sum(x => this.S(x.Strong ? 34 : 25)) + this.S(4);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); var y = this.S(2);
        foreach (var (label, amount, color, strong) in lines)
        {
            var h = this.S(strong ? 34 : 25); var font = strong ? Big : Kit.Strong;
            var w = TextRenderer.MeasureText(g, amount, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(4);
            Kit.Draw(g, label, strong ? Kit.Strong : Kit.Body, new Rectangle(0, y, Math.Max(20, Width - w - this.S(8)), h), strong ? Ui.Ink : Ui.Muted);
            Kit.Draw(g, amount, font, new Rectangle(Width - w, y, w, h), color, TextFormatFlags.Right);
            y += h;
        }
    }
}
