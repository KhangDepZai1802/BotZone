using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// A new purchase order, saved as a draft for the owner to approve. Products are found by name or SKU, each line takes a
/// quantity and the unit cost on the supplier's invoice, and the form keeps the total in view. The owner also sees the
/// cost of the latest lot of each version; the warehouse types the cost but does not read it back afterwards.
/// </summary>
internal sealed class PurchaseCreateForm : Form
{
    internal sealed record Option(string VariantId, string Sku, string Product, string Options, bool Serialized, int Available, string Status, long? LastCost, DateTimeOffset? LastAt)
    {
        internal string Identity => Options.Length > 0 ? Sku + " · " + Options : Sku;
    }
    private sealed class Line(Option item)
    {
        internal Option Item { get; } = item;
        internal Panel Row = null!;
        internal Label Name = null!, Identity = null!, Total = null!, Hint = null!;
        internal TextBox Quantity = null!, Cost = null!;
        internal Control QuantityFrame = null!, CostFrame = null!;
        internal Button Remove = null!;
        internal Button? UseLast;
        internal int? Count => int.TryParse(new string(Quantity.Text.Where(char.IsAsciiDigit).ToArray()), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
        internal long? Price => long.TryParse(new string(Cost.Text.Where(char.IsAsciiDigit).ToArray()), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    private readonly ApiClient api;
    private readonly bool owner;
    private readonly List<Option> options;
    private readonly List<Line> lines = [];
    private readonly Label title = Kit.Text("Tạo phiếu nhập", new Font("Segoe UI", 17f, FontStyle.Bold)), who = Kit.Text("", Kit.Strong), identity = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly StepStrip steps = new();
    private readonly Label supplierCaption = Kit.Text("Nhà cung cấp", Kit.Strong), pickCaption = Kit.Text("Thêm sản phẩm", Kit.Strong);
    private readonly ComboBox supplier;
    private readonly SearchField pick = new("purchasePick", "Tìm tên sản phẩm hoặc SKU, Enter để thêm");
    private readonly KitGrid results = new("purchasePickResults", "Kết quả tìm sản phẩm", headers: false, openOnClick: true, height: 48);
    private readonly Card linesCard = new() { Title = "Hàng trong phiếu" };
    private readonly Panel rows = new() { Name = "purchaseRows", AutoScroll = true, BackColor = Ui.Surface };
    private readonly Label[] heads;
    private readonly Label emptyLines = Kit.Text("Chưa có dòng hàng. Tìm sản phẩm ở ô trên để thêm vào phiếu.", Kit.Body, Ui.Muted);
    private readonly CountFigures figures = new() { Name = "purchaseTotals" };
    private readonly Notice notice = new("purchaseCreateNotice");
    private readonly Button submit, cancel;
    private bool dirty, completed, arranging;
    private string problem = "";
    private Dictionary<string, object?>? sentInput;

    internal bool Busy { get; private set; }
    internal bool Unknown { get; private set; }
    internal string PurchaseId { get; private set; } = "";
    internal string Code { get; private set; } = "";
    internal int Quantity => lines.Sum(x => x.Count ?? 0);
    internal long Total => lines.Sum(x => (long)(x.Count ?? 0) * (x.Price ?? 0));
    internal string Message => notice.Text;
    internal int LineCount => lines.Count;

    internal PurchaseCreateForm(ApiClient api, string role, IReadOnlyList<JsonElement> suppliers, IReadOnlyList<JsonElement> products, IReadOnlyList<JsonElement> lots, string? supplierId = null)
    {
        this.api = api;
        owner = role == "owner";
        Text = "Tạo phiếu nhập";
        Name = "purchaseCreateForm";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Ui.Prepare(this);
        ClientSize = new Size(this.S(1000), this.S(700));
        MinimumSize = new Size(this.S(860), this.S(560));
        // The latest lot of each version gives the owner the last cost paid; the warehouse gets no costs back (D21).
        var last = lots.Where(x => Ui.Text(x, "unit_cost_vnd").Length > 0).GroupBy(x => Ui.Text(x, "variant_id")).ToDictionary(g => g.Key, g => g.OrderByDescending(x => Kit.When(x, "received_at")).First());
        options = products.SelectMany(model => Ui.Rows(model, "variants").Where(v => !Ui.Text(v, "active").Equals("false", StringComparison.OrdinalIgnoreCase)).Select(v =>
        {
            var lot = last.GetValueOrDefault(Ui.Text(v, "id"));
            return new Option(Ui.Text(v, "id"), Ui.Text(v, "sku"), Ui.Text(model, "name") is { Length: > 0 } name ? name : Ui.Text(model, "model_code"), PurchaseOrder.OptionText(v), Ui.Text(v, "trackingMode") == "serialized",
                Kit.Int(v, "available"), Ui.Text(model, "business_status"), lot.ValueKind == JsonValueKind.Object && long.TryParse(Ui.Text(lot, "unit_cost_vnd"), out var cost) ? cost : null, lot.ValueKind == JsonValueKind.Object ? Kit.When(lot, "received_at") : null);
        })).Where(x => x.VariantId.Length > 0).DistinctBy(x => x.VariantId).OrderBy(x => x.Product, StringComparer.CurrentCulture).ThenBy(x => x.Sku, StringComparer.Ordinal).ToList();
        who.Text = owner ? "Phiếu nháp: bạn duyệt ở trang Nhập hàng thì kho mới nhận được hàng." : "Phiếu nháp chờ chủ cửa hàng duyệt. Kho nhận hàng sau khi phiếu được duyệt.";
        identity.Text = owner ? "Giá nhập theo hóa đơn nhà cung cấp; gợi ý là giá của lô nhập gần nhất." : "Giá nhập theo hóa đơn nhà cung cấp. Sau khi tạo, chỉ chủ cửa hàng xem lại được giá nhập.";
        steps.BackColor = Ui.Paper;
        steps.Set(0, Tone.Accent, "Lập phiếu", "Chủ duyệt", "Kho nhận");
        supplier = Ui.Combo(suppliers.Select(x => new Choice(Ui.Text(x, "id"), Ui.Text(x, "name"))).Where(x => x.Value.Length > 0).ToArray());
        supplier.Name = "purchaseSupplier";
        if (supplierId is not null) for (var i = 0; i < supplier.Items.Count; i++) if (supplier.Items[i] is Choice c && c.Value == supplierId) { supplier.SelectedIndex = i; break; }
        supplier.AccessibleName = "Nhà cung cấp";
        supplier.Margin = Padding.Empty;
        supplier.SelectedIndexChanged += (_, _) => Changed();
        heads = [Kit.Text("Sản phẩm / SKU", Kit.SmallStrong, Ui.Muted), Kit.Text("Số lượng", Kit.SmallStrong, Ui.Muted), Kit.Text("Giá nhập mỗi cái", Kit.SmallStrong, Ui.Muted), Kit.Text("Thành tiền", Kit.SmallStrong, Ui.Muted)];
        heads[3].TextAlign = ContentAlignment.MiddleRight;
        foreach (var head in heads) rows.Controls.Add(head);
        rows.Controls.Add(emptyLines);
        linesCard.Controls.Add(rows);
        results.AddColumn("Item", "", 60, 200, sortable: false);
        results.AddColumn("Stock", "", 40, 140, true, false);
        results.Visible = false;
        results.RowOpened += x => { if (x is Option o) Add(o); };
        results.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { e.Handled = true; pick.Box.Focus(); results.Visible = false; } };
        pick.Box.TextChanged += (_, _) => Search();
        pick.Submitted += () => { if (results.Visible && results.SelectedSource is Option o) Add(o); };
        pick.Box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Down && results.Visible && results.Rows.Count > 0) { e.Handled = e.SuppressKeyPress = true; results.Focus(); } };
        figures.BackColor = notice.BackColor = Ui.Paper;
        submit = Ui.Button("Tạo phiếu nháp", async (_, _) => await SubmitAsync(), true);
        submit.Name = "submitPurchase";
        cancel = Ui.Button("Hủy", (_, _) => Close());
        cancel.Name = "cancelPurchase";
        CancelButton = cancel;
        Controls.AddRange([title, who, identity, steps, supplierCaption, supplier, pickCaption, pick, linesCard, figures, notice, cancel, submit, results]);
        Shown += (_, _) => pick.Box.Focus();
        FormClosing += BeforeClose;
        Layout += (_, _) => Arrange();
        rows.Layout += (_, _) => ArrangeRows();
        dirty = false;
        Evaluate();
    }

    // ------------------------------------------------------------------ picking
    private static string Plain(string text) => new string(text.Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
    internal IReadOnlyList<Option> Find(string query)
    {
        var words = Plain(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? [] : options.Where(o => { var text = Plain(o.Product + " " + o.Sku + " " + o.Options); return words.All(w => text.Contains(w, StringComparison.Ordinal)); }).Take(8).ToList();
    }
    private void Search()
    {
        var found = Find(pick.Box.Text);
        results.Fill(found.Select(o => new KitRow(o.VariantId, o, new KitCell(o.Product, o.Identity, Bold: true),
            new KitCell(lines.Any(x => x.Item.VariantId == o.VariantId) ? "Đã có trong phiếu" : (o.Serialized ? "Theo số máy" : "Theo số lượng"), $"Còn bán {Kit.N(o.Available)}" + (o.Status is "active" or "" ? "" : " · chưa mở bán"), Color: lines.Any(x => x.Item.VariantId == o.VariantId) ? Ui.Primary : Ui.Muted))).ToList());
        results.Visible = pick.Box.TextLength > 0;
        if (results.Visible) results.BringToFront();
        problem = pick.Box.TextLength > 0 && found.Count == 0 ? $"Không tìm thấy “{pick.Box.Text.Trim()}”. Thử tên khác hoặc mã SKU." : "";
        Evaluate();
        Arrange();
    }
    /// <summary>Adds a version to the order, or moves to its line when it is already there.</summary>
    internal void Add(Option o)
    {
        if (Busy || Unknown) return;
        results.Visible = false;
        pick.Box.Clear();
        problem = "";
        if (lines.FirstOrDefault(x => x.Item.VariantId == o.VariantId) is { } existing) { notice.Show($"{o.Product} ({o.Sku}) đã có trong phiếu. Sửa số lượng ở dòng đó.", Tone.Info); existing.Quantity.Focus(); return; }
        if (lines.Count >= 100) { problem = "Một phiếu nhận tối đa 100 dòng hàng."; Evaluate(); return; }
        var line = new Line(o);
        line.Row = new Panel { Name = "purchaseLine", BackColor = Ui.Surface, AccessibleRole = AccessibleRole.Row, AccessibleName = o.Product };
        line.Name = Kit.Text(o.Product, Kit.Strong);
        line.Identity = Kit.Text(o.Identity + " · " + (o.Serialized ? "theo số máy" : "theo số lượng"), Kit.Small, Ui.Muted);
        line.Quantity = new TextBox { Name = "purchaseQuantity", AccessibleName = "Số lượng " + o.Product, MaxLength = 5, Font = new Font("Segoe UI Semibold", 12f), TextAlign = HorizontalAlignment.Right, Text = "1" };
        line.Cost = new TextBox { Name = "purchaseCost", AccessibleName = "Giá nhập mỗi cái của " + o.Product + ", đồng", MaxLength = 15, Font = new Font("Segoe UI Semibold", 12f), TextAlign = HorizontalAlignment.Right };
        line.QuantityFrame = Ui.FrameInput(line.Quantity); line.QuantityFrame.Dock = DockStyle.None;
        line.CostFrame = Ui.FrameInput(line.Cost); line.CostFrame.Dock = DockStyle.None;
        line.Total = Kit.Text("", Kit.Strong);
        line.Total.TextAlign = ContentAlignment.MiddleRight;
        line.Hint = Kit.Text("", Kit.Small, Ui.Muted);
        line.Remove = Kit.Plain("×", "Bỏ dòng " + o.Product, (_, _) => Drop(line));
        line.Remove.Name = "purchaseRemove";
        line.Remove.Font = new Font("Segoe UI", 13f);
        foreach (var box in new[] { line.Quantity, line.Cost })
        {
            box.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar);
            box.TextChanged += (_, _) => Changed();
            box.Enter += (_, _) => box.SelectAll();
        }
        line.Cost.Leave += (_, _) => { if (line.Price is { } v) line.Cost.Text = Kit.N(v); };
        line.Row.Controls.AddRange([line.Name, line.Identity, line.QuantityFrame, line.CostFrame, line.Hint, line.Total, line.Remove]);
        if (owner && o.LastCost is { } lastCost)
        {
            line.Hint.Text = $"Lô gần nhất {Kit.N(lastCost)} ₫ · {Kit.Day(o.LastAt)}";
            line.UseLast = Kit.Plain("Dùng", "Dùng giá lô gần nhất cho " + o.Product, (_, _) => { line.Cost.Text = Kit.N(lastCost); line.Cost.Focus(); });
            line.UseLast.Name = "purchaseUseLast";
            line.UseLast.Font = Kit.Small;
            line.Row.Controls.Add(line.UseLast);
        }
        lines.Add(line);
        rows.Controls.Add(line.Row);
        Changed();
        rows.ScrollControlIntoView(line.Row);
        line.Quantity.Focus();
    }
    private void Drop(Line line)
    {
        if (Busy || Unknown) return;
        lines.Remove(line);
        line.Row.Dispose();
        Changed();
        pick.Box.Focus();
    }
    /// <summary>Types a line's quantity and unit cost as a person would; for checks.</summary>
    internal void Type(string variantId, string quantity, string cost)
    {
        if (lines.FirstOrDefault(x => x.Item.VariantId == variantId) is not { } line) return;
        line.Quantity.Text = quantity;
        line.Cost.Text = cost;
    }

    // ------------------------------------------------------------------ state
    private void Changed()
    {
        if (IsDisposed || submit is null) return;
        dirty = true;
        Evaluate();
        if (IsHandleCreated) { Arrange(); rows.PerformLayout(); }
    }
    private void Evaluate()
    {
        foreach (var line in lines)
        {
            var count = line.Count ?? 0;
            line.Total.Text = line.Price is { } price && count > 0 ? Kit.N(price * count) + " ₫" : "—";
            line.Total.ForeColor = line.Price is null || count == 0 ? Ui.Muted : Ui.Ink;
            line.Quantity.ReadOnly = line.Cost.ReadOnly = Busy || Unknown;
            line.Remove.Enabled = !Busy && !Unknown;
            if (line.UseLast is { } use) use.Enabled = !Busy && !Unknown;
            if (!owner || line.Item.LastCost is null) line.Hint.Text = line.Price == 0 ? "Giá 0 ₫: lô sẽ có giá vốn 0" : "";
            line.Hint.ForeColor = line.Price == 0 ? Ui.Warning : Ui.Muted;
        }
        linesCard.Title = $"Hàng trong phiếu ({Kit.N(lines.Count)} dòng)";
        emptyLines.Visible = lines.Count == 0;
        var quantity = Quantity;
        figures.Set(("Sản phẩm", Kit.N(quantity), quantity > 0 ? Ui.Ink : Ui.Muted), ("Dòng hàng", Kit.N(lines.Count), lines.Count > 0 ? Ui.Ink : Ui.Muted), ("Tổng giá nhập", Kit.N(Total) + " ₫", Total > 0 ? Ui.Primary : Ui.Muted));
        var noQuantity = lines.Where(x => x.Count is null or <= 0 or > 10000).ToList();
        var noCost = lines.Where(x => x.Price is null).ToList();
        string message; Tone tone;
        if (Unknown) (message, tone) = ("Chưa rõ phiếu đã được tạo chưa vì kết nối bị ngắt khi gửi. Bấm Gửi lại: cùng nội dung nên máy chủ nhận ra lần gửi trước và không tạo hai phiếu. Nội dung đã khóa.", Tone.Warn);
        else if (problem.Length > 0) (message, tone) = (problem, Tone.Bad);
        else if (supplier.SelectedItem is null) (message, tone) = ("Chưa có nhà cung cấp đang hoạt động. Thêm hoặc mở lại nhà cung cấp ở trang Nhà cung cấp.", Tone.Bad);
        else if (lines.Count == 0) (message, tone) = ("Tìm sản phẩm theo tên hoặc SKU rồi bấm Enter để thêm dòng. Mỗi phiên bản chỉ một dòng.", Tone.Info);
        else if (noQuantity.Count > 0) (message, tone) = ($"Số lượng của {string.Join(", ", noQuantity.Select(x => x.Item.Product))} cần từ 1 đến 10.000.", Tone.Warn);
        else if (noCost.Count > 0) (message, tone) = ($"Nhập giá nhập cho {string.Join(", ", noCost.Select(x => x.Item.Product))}.", Tone.Warn);
        else (message, tone) = ((owner ? "Phiếu lưu ở trạng thái nháp; bạn duyệt ở trang Nhập hàng." : "Phiếu chờ chủ cửa hàng duyệt; chủ thấy từng dòng và giá nhập trước khi duyệt.") + " Tồn chỉ tăng khi kho nhận hàng.", Tone.Info);
        notice.Show(message, tone);
        var can = supplier.SelectedItem is not null && lines.Count > 0 && noQuantity.Count == 0 && noCost.Count == 0;
        submit.Text = submit.AccessibleName = Unknown ? "Gửi lại · tạo phiếu nháp" : can ? $"Tạo phiếu nháp · {Kit.N(quantity)} sản phẩm" : "Tạo phiếu nháp";
        submit.Enabled = (can || Unknown) && !Busy;
        supplier.Enabled = pick.Enabled = !Busy && !Unknown;
    }
    private Dictionary<string, object?> Input() => new()
    {
        ["supplierId"] = (supplier.SelectedItem as Choice)?.Value,
        ["items"] = lines.Select(x => new Dictionary<string, object?> { ["variantId"] = x.Item.VariantId, ["quantity"] = x.Count ?? 0, ["unitCostVnd"] = (x.Price ?? 0).ToString(CultureInfo.InvariantCulture) }).ToArray()
    };
    internal async Task SubmitAsync()
    {
        if (Busy || !submit.Enabled) return;
        var input = Unknown && sentInput is not null ? sentInput : Input();
        Busy = true;
        problem = "";
        cancel.Focus();
        Evaluate();
        using var busy = Ui.Busy(submit, "Đang tạo…");
        notice.Show("Đang tạo phiếu…", Tone.Info);
        try
        {
            sentInput = input;
            // Same key for the same content: a click again after a lost reply returns the draft already made.
            var result = await api.CommandAsync("create_purchase", input, api.PendingCommands.For("create_purchase", input));
            api.PendingCommands.Succeeded("create_purchase", input);
            PurchaseId = Ui.Text(result, "purchaseId");
            Code = Ui.Text(result, "code");
            completed = true;
            Busy = false;
            Unknown = false;
            if (!IsDisposed) { DialogResult = DialogResult.OK; Close(); }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            Busy = false;
            if (ex is HttpRequestException or OperationCanceledException) Unknown = true;
            else { sentInput = null; problem = Ui.Error(ex) + " Chưa tạo phiếu; nội dung đang nhập được giữ."; }
        }
        finally
        {
            Busy = false;
            if (!IsDisposed && !completed) { Evaluate(); submit.Focus(); }
        }
    }
    private void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (completed) return;
        if (Busy)
        {
            if (MessageBox.Show(this, "Phiếu đang gửi. Đóng cửa sổ không hủy yêu cầu tại máy chủ; trang sẽ đọc lại danh sách.\n\nĐóng cửa sổ này?", "Đang tạo phiếu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
            else Unknown = true;
        }
        else if (Unknown) DialogResult = DialogResult.Abort;
        else if (dirty && lines.Count > 0 && MessageBox.Show(this, "Bỏ phiếu nhập đang lập?", "Chưa tạo phiếu", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
    }

    // ------------------------------------------------------------------ layout
    private void ArrangeRows()
    {
        if (rows.Width < 100) return;
        var width = rows.ClientSize.Width;
        var pad = this.S(16);
        var gap = this.S(12);
        var quantity = this.S(96);
        var cost = this.S(200);
        var total = this.S(150);
        var remove = this.S(36);
        var name = Math.Max(this.S(160), width - pad * 2 - quantity - cost - total - remove - gap * 4);
        int[] lefts = [pad, pad + name + gap, pad + name + gap + quantity + gap, pad + name + gap + quantity + gap + cost + gap];
        var y = -rows.VerticalScroll.Value;
        heads[0].SetBounds(lefts[0], y + this.S(4), name, this.S(22));
        heads[1].SetBounds(lefts[1], y + this.S(4), quantity, this.S(22));
        heads[2].SetBounds(lefts[2], y + this.S(4), cost, this.S(22));
        heads[3].SetBounds(lefts[3], y + this.S(4), total, this.S(22));
        y += this.S(30);
        emptyLines.SetBounds(pad, y + this.S(16), width - pad * 2, this.S(48));
        var row = this.S(78);
        foreach (var line in lines)
        {
            line.Row.SetBounds(0, y, width, row);
            line.Name.SetBounds(lefts[0], this.S(10), name, this.S(24));
            line.Identity.SetBounds(lefts[0], this.S(34), name, this.S(20));
            line.QuantityFrame.SetBounds(lefts[1], this.S(8), quantity, this.S(40));
            line.CostFrame.SetBounds(lefts[2], this.S(8), cost, this.S(40));
            // The hint runs under the quantity and the cost, with its button right after the text, so it is never cut.
            var use = line.UseLast is { } button ? Kit.Fit(button).Width : 0;
            var room = quantity + gap + cost + gap + total - (use > 0 ? use + this.S(8) : 0);
            var said = Math.Min(room, line.Hint.GetPreferredSize(Size.Empty).Width + this.S(4));
            line.Hint.SetBounds(lefts[1], this.S(50), said, this.S(20));
            line.UseLast?.SetBounds(lefts[1] + said + this.S(8), this.S(46), use, this.S(28));
            line.Total.SetBounds(lefts[3], this.S(14), total, this.S(26));
            line.Remove.SetBounds(width - pad - remove, this.S(10), remove, this.S(36));
            y += row;
        }
        rows.AutoScrollMinSize = new Size(0, this.S(30) + lines.Count * row + this.S(8));
    }
    private void Arrange()
    {
        if (arranging || IsDisposed || submit is null || ClientSize.Width < 100) return;
        arranging = true;
        try
        {
            var pad = this.S(24);
            var width = ClientSize.Width - pad * 2;
            var y = this.S(14);
            var head = (int)(width * .6f);
            title.SetBounds(pad - this.S(3), y, head, this.S(34));
            who.SetBounds(pad, y + this.S(36), head, this.S(24));
            identity.SetBounds(pad, y + this.S(60), head, this.S(20));
            steps.SetBounds(pad + head, y + this.S(16), width - head, this.S(54));
            y += this.S(94);
            var left = Math.Min(this.S(340), width / 3);
            supplierCaption.SetBounds(pad, y, left, this.S(22));
            pickCaption.SetBounds(pad + left + this.S(16), y, width - left - this.S(16), this.S(22));
            y += this.S(26);
            supplier.SetBounds(pad, y + this.S(2), left, this.S(36));
            pick.SetBounds(pad + left + this.S(16), y, width - left - this.S(16), this.S(40));
            y += this.S(52);
            var bottom = ClientSize.Height - this.S(16);
            var submitSize = Kit.Fit(submit);
            var cancelSize = Kit.Fit(cancel);
            submit.SetBounds(ClientSize.Width - pad - submitSize.Width, bottom - submitSize.Height, submitSize.Width, submitSize.Height);
            cancel.SetBounds(submit.Left - this.S(8) - cancelSize.Width, bottom - submitSize.Height, cancelSize.Width, submitSize.Height);
            bottom -= submitSize.Height + this.S(12);
            var noticeHeight = notice.Measure(width);
            notice.SetBounds(pad, bottom - noticeHeight, width, noticeHeight);
            bottom -= noticeHeight + this.S(8);
            figures.SetBounds(pad, bottom - this.S(44), width, this.S(44));
            bottom -= this.S(44) + this.S(12);
            linesCard.SetBounds(pad, y, width, Math.Max(this.S(120), bottom - y));
            rows.SetBounds(this.S(2), this.S(48), linesCard.Width - this.S(4), Math.Max(this.S(40), linesCard.Height - this.S(54)));
            // The matches drop down over the lines, under the search box.
            results.SetBounds(pick.Left, pick.Bottom + this.S(4), pick.Width, Math.Min(8, Math.Max(1, results.Rows.Count)) * this.S(48) + 2);
            ArrangeRows();
        }
        finally { arranging = false; }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter)) { _ = SubmitAsync(); return true; }
        if (keyData == Keys.Escape && results.Visible) { results.Visible = false; pick.Box.Focus(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
