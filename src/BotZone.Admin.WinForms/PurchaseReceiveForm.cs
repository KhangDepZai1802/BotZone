using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// One receipt against an approved purchase order. Each line still to come shows what was ordered, what earlier receipts
/// took in and what is left; the warehouse scans a serial per device or types the quantity of an accessory. A line left
/// empty is not received this time, which is different from receiving 0. Scans are checked at once: the server's format,
/// a code scanned twice, a serial already in stock, more devices than are left. The server checks everything again.
/// </summary>
internal sealed class PurchaseReceiveForm : Form
{
    private sealed class Line
    {
        internal Line(PurchaseLine source) { Source = source; }
        internal PurchaseLine Source { get; set; }
        internal readonly List<string> Serials = [];
        internal Panel Row = null!;
        internal Label Name = null!, Identity = null!, Ordered = null!, Received = null!, Left = null!, Result = null!;
        internal TextBox? Box;
        internal Control? Frame;
        internal Button? Fill;
        internal FlowLayoutPanel? Chips;
        internal int? Typed => Box is null ? null : int.TryParse(new string(Box.Text.Where(char.IsAsciiDigit).ToArray()), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
        internal int Quantity => Source.Serialized ? Serials.Count : Typed ?? 0;
        internal bool Over => Quantity > Source.Remaining;
    }

    private readonly ApiClient api;
    private readonly IReadOnlySet<string> known;
    private readonly Func<string, Task<PurchaseOrder?>> reload;
    private readonly Func<IReadOnlyList<string>, Task<IReadOnlyDictionary<string, string>>> locate;
    // Codes the server refused as already recorded, with where they were found: a purchase code, or "" for stock.
    private readonly Dictionary<string, string> taken = new(StringComparer.Ordinal);
    private PurchaseOrder order;
    private readonly List<Line> lines = [];
    private readonly Label title = Kit.Text("", new Font("Segoe UI", 17f, FontStyle.Bold)), who = Kit.Text("", Kit.Strong), identity = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly StepStrip steps = new();
    private readonly Label scanCaption = Kit.Text("", Kit.Strong), scanHint = Kit.Text("Quét liên tục, mỗi mã một máy. Dán cả danh sách bằng Ctrl+V. Enter chỉ ghi mã vào dòng, không gửi phiếu.", Kit.Small, Ui.Muted);
    private readonly SearchField scanField = new("receiveScan", "Quét serial / IMEI rồi Enter", scan: true);
    private TextBox scan => scanField.Box;
    private bool Scanning => lines.Any(x => x.Source.Serialized);
    private readonly Button add;
    private readonly Notice scanNotice = new("receiveScanNotice");
    private readonly Card linesCard = new() { Title = "Hàng cần nhận" };
    private readonly Panel rows = new() { Name = "receiveRows", AutoScroll = true, BackColor = Ui.Surface };
    private readonly Label[] heads = [Kit.Text("Sản phẩm / SKU", Kit.SmallStrong, Ui.Muted), Kit.Text("Đặt", Kit.SmallStrong, Ui.Muted), Kit.Text("Đã nhận", Kit.SmallStrong, Ui.Muted), Kit.Text("Còn", Kit.SmallStrong, Ui.Muted), Kit.Text("Nhận lần này", Kit.SmallStrong, Ui.Muted), Kit.Text("Kết quả", Kit.SmallStrong, Ui.Muted)];
    private readonly CountFigures figures = new() { Name = "receiveFigures" };
    private readonly Notice notice = new("receiveNotice");
    private readonly Button submit, cancel;
    private Line? active;
    private bool dirty, completed, arranging;
    private string problem = "";

    internal bool Busy { get; private set; }
    /// <summary>The connection dropped while sending: the receipt may or may not be recorded, and the content is locked.</summary>
    internal bool Unknown { get; private set; }
    internal int Quantity => lines.Sum(x => x.Quantity);
    internal int LeftAfter => lines.Sum(x => Math.Max(0, x.Source.Remaining - x.Quantity));
    internal string ReceiptNo { get; private set; } = "";
    internal string Status { get; private set; } = "";
    internal string ActiveLine => active?.Source.Id ?? "";
    internal string ScanMessage => scanNotice.Text;
    internal string Message => notice.Text;
    internal IReadOnlyList<string> SerialsOf(string lineId) => lines.FirstOrDefault(x => x.Source.Id == lineId)?.Serials ?? [];

    internal IReadOnlyCollection<string> Taken => taken.Keys;
    internal PurchaseReceiveForm(ApiClient api, PurchaseOrder order, IReadOnlySet<string> known, Func<string, Task<PurchaseOrder?>> reload, Func<IReadOnlyList<string>, Task<IReadOnlyDictionary<string, string>>> locate)
    {
        this.api = api;
        this.order = order;
        this.known = known;
        this.reload = reload;
        this.locate = locate;
        Text = "Nhận hàng";
        Name = "purchaseReceiveForm";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Ui.Prepare(this);
        var open = order.Lines.Count(x => x.Remaining > 0);
        // Room for one row of scanned codes under each machine line, so the first scan does not push the last line out of view.
        var scanned = order.Lines.Count(x => x.Remaining > 0 && x.Serialized);
        ClientSize = new Size(this.S(1000), this.S(Math.Min(720, 470 + open * 86 + scanned * 42)));
        MinimumSize = new Size(this.S(860), this.S(560));
        steps.BackColor = Ui.Paper;
        scan.MaxLength = 4000;
        add = Ui.Button("Ghi nhận mã", (_, _) => { Take(scan.Text); scan.Focus(); });
        add.Name = "receiveAdd";
        scanField.Submitted += () => Take(scan.Text);
        scanNotice.BackColor = notice.BackColor = Ui.Paper;
        foreach (var head in heads) rows.Controls.Add(head);
        linesCard.Controls.Add(rows);
        figures.BackColor = Ui.Paper;
        submit = Ui.Button("Xác nhận nhận hàng", async (_, _) => await SubmitAsync(), true);
        submit.Name = "submitReceipt";
        cancel = Ui.Button("Hủy", (_, _) => Close());
        cancel.Name = "cancelReceipt";
        CancelButton = cancel;
        Controls.AddRange([title, who, identity, steps, scanCaption, scanField, add, scanHint, scanNotice, linesCard, figures, notice, cancel, submit]);
        Build();
        Shown += (_, _) => FocusStart();
        FormClosing += BeforeClose;
        Layout += (_, _) => Arrange();
        rows.Layout += (_, _) => ArrangeRows();
        dirty = false;
        Evaluate();
    }

    // ------------------------------------------------------------------ lines
    private void Build()
    {
        title.Text = "Nhận hàng " + order.Code;
        who.Text = order.Supplier;
        identity.Text = $"Lần nhận thứ {Kit.N(order.Receipts.Count + 1)} · đã nhận {Kit.N(order.Received)}/{Kit.N(order.Ordered)} · còn thiếu {Kit.N(order.Remaining)}";
        var keep = lines.ToDictionary(x => x.Source.Id);
        foreach (var line in lines) rows.Controls.Remove(line.Row);
        lines.Clear();
        foreach (var source in order.Lines.Where(x => x.Remaining > 0))
        {
            var line = keep.TryGetValue(source.Id, out var old) ? old : Create(source);
            line.Source = source;
            lines.Add(line);
            rows.Controls.Add(line.Row);
        }
        foreach (var gone in keep.Values.Where(x => !lines.Contains(x))) gone.Row.Dispose();
        linesCard.Title = $"Hàng cần nhận ({Kit.N(lines.Count)} dòng)";
        if (active is null || !lines.Contains(active)) active = lines.FirstOrDefault(x => x.Source.Serialized && x.Serials.Count < x.Source.Remaining) ?? lines.FirstOrDefault(x => x.Source.Serialized);
        Reflect();
    }
    private Line Create(PurchaseLine source)
    {
        var line = new Line(source);
        line.Row = new Panel { Name = "receiveLine", BackColor = Ui.Surface, AccessibleRole = AccessibleRole.Row, AccessibleName = source.Product, Cursor = source.Serialized ? Cursors.Hand : Cursors.Default };
        line.Name = Kit.Text(source.Product, Kit.Strong);
        line.Identity = Kit.Text(source.Identity, Kit.Small, Ui.Muted);
        line.Ordered = Kit.Text("", Kit.Body);
        line.Received = Kit.Text("", Kit.Body);
        line.Left = Kit.Text("", Kit.Strong);
        line.Result = Kit.Text("", Kit.SmallStrong);
        foreach (var label in new[] { line.Ordered, line.Received, line.Left }) label.TextAlign = ContentAlignment.MiddleRight;
        line.Row.Controls.AddRange([line.Name, line.Identity, line.Ordered, line.Received, line.Left, line.Result]);
        if (source.Serialized)
        {
            line.Chips = new FlowLayoutPanel { Name = "receiveChips", WrapContents = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty, AccessibleName = "Số máy đã quét cho " + source.Product };
            line.Row.Controls.Add(line.Chips);
            void Pick(object? sender, EventArgs e) { if (Busy || Unknown) return; active = line; Reflect(); scan.Focus(); }
            line.Row.Click += Pick;
            foreach (Control c in line.Row.Controls) if (c is Label) c.Click += Pick;
        }
        else
        {
            line.Box = new TextBox { Name = "receiveQuantity", AccessibleName = "Số nhận lần này của " + source.Product, MaxLength = 6, Font = new Font("Segoe UI Semibold", 12f), TextAlign = HorizontalAlignment.Right };
            line.Frame = Ui.FrameInput(line.Box); line.Frame.Dock = DockStyle.None;
            line.Box.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar);
            line.Box.TextChanged += (_, _) => Changed();
            line.Box.Enter += (_, _) => line.Box.SelectAll();
            line.Fill = Kit.Plain("", "Nhận đủ phần còn của " + source.Product, (_, _) => { line.Box.Text = Kit.N(line.Source.Remaining); line.Box.Focus(); });
            line.Fill.Name = "receiveFill";
            line.Fill.Font = Kit.Small;
            line.Row.Controls.AddRange([line.Frame, line.Fill]);
        }
        return line;
    }
    // Rows say what each line will do; the active device line is marked, and its chips list the codes scanned.
    private void Reflect()
    {
        foreach (var line in lines)
        {
            var s = line.Source;
            line.Ordered.Text = Kit.N(s.Ordered);
            line.Received.Text = Kit.N(Math.Min(s.Received, s.Ordered));
            line.Left.Text = Kit.N(s.Remaining);
            line.Left.ForeColor = Ui.Warning;
            if (line.Fill is { } fill) { fill.Text = $"Nhận đủ {Kit.N(s.Remaining)}"; fill.Enabled = !Busy && !Unknown; }
            if (line.Box is { } box) box.ReadOnly = Busy || Unknown;
            var q = line.Quantity;
            (line.Result.Text, line.Result.ForeColor) = s.Serialized
                ? q == 0 ? ("Chưa quét", Ui.Muted) : q == s.Remaining ? ($"Đủ {Kit.N(q)} máy", Ui.Success) : ($"{Kit.N(q)}/{Kit.N(s.Remaining)} máy", Ui.Warning)
                : line.Typed is null ? ("Chưa nhập", Ui.Muted) : q == 0 ? ("Không nhận lần này", Ui.Muted) : q > s.Remaining ? ($"Vượt phần còn {Kit.N(q - s.Remaining)}", Ui.Danger) : q == s.Remaining ? ("Đủ phần còn", Ui.Success) : ($"Còn thiếu {Kit.N(s.Remaining - q)} sau lần này", Ui.Warning);
            var on = line == active;
            line.Row.BackColor = on ? Ui.Soft : Ui.Surface;
            foreach (Control c in line.Row.Controls) if (c is Label or FlowLayoutPanel) c.BackColor = line.Row.BackColor;
            line.Row.AccessibleDescription = $"Đặt {s.Ordered}, đã nhận {s.Received}, còn {s.Remaining}. {line.Result.Text}" + (on ? ". Đang quét cho dòng này" : "");
            if (line.Chips is { } chips)
            {
                chips.SuspendLayout();
                while (chips.Controls.Count > line.Serials.Count) chips.Controls[^1].Dispose();
                for (var i = 0; i < line.Serials.Count; i++)
                {
                    var code = line.Serials[i];
                    var clash = taken.TryGetValue(code, out var place);
                    var name = "Bỏ số máy " + code + (!clash ? "" : place!.Length > 0 ? ", đã nhận theo " + place : ", đã có trong kho");
                    if (i < chips.Controls.Count && chips.Controls[i] is Button existing && (string)existing.Tag! == code) { existing.Enabled = !Busy && !Unknown; existing.ForeColor = clash ? Ui.Danger : Ui.Ink; existing.AccessibleName = name; continue; }
                    while (chips.Controls.Count > i) chips.Controls[^1].Dispose();
                    var chip = Kit.Plain(code + "  ×", name, (_, _) => Remove(line, code));
                    chip.ForeColor = clash ? Ui.Danger : Ui.Ink;
                    chip.Name = "receiveChip";
                    chip.Tag = code;
                    chip.Font = Kit.Code;
                    chip.Margin = new Padding(0, 0, this.S(6), this.S(6));
                    chip.Size = new Size(Kit.Fit(chip).Width, this.S(30));
                    chip.Enabled = !Busy && !Unknown;
                    chips.Controls.Add(chip);
                }
                chips.ResumeLayout();
            }
        }
        scanField.Visible = add.Visible = scanHint.Visible = scanCaption.Visible = Scanning;
        scan.ReadOnly = Busy || Unknown;
        add.Enabled = !Busy && !Unknown;
        scanCaption.Text = active is { } a ? $"Serial / IMEI cho {a.Source.Product} · {Kit.N(a.Serials.Count)}/{Kit.N(a.Source.Remaining)}" : "Serial / IMEI";
        if (IsHandleCreated) { Arrange(); rows.PerformLayout(); }
    }
    private void Remove(Line line, string code)
    {
        if (Busy || Unknown) return;
        line.Serials.Remove(code);
        active = line;
        scanNotice.Show($"Đã bỏ {code} khỏi {line.Source.Product}.", Tone.Info);
        Changed();
        scan.Focus();
    }

    /// <summary>Takes one scan, or a pasted list, for the line being scanned; returns how many codes were added.</summary>
    internal int Take(string text)
    {
        if (Busy || Unknown) return 0;
        var codes = SerialRule.Split(text).ToList();
        scan.Clear();
        if (codes.Count == 0) return 0;
        var added = 0;
        var refused = new List<string>();
        foreach (var raw in codes)
        {
            if (active is null || !active.Source.Serialized) { refused.Add("Không có dòng máy nào cần quét số máy."); break; }
            if (active.Serials.Count >= active.Source.Remaining)
            {
                // A full line hands the scanner to the next device line that still needs codes.
                var next = lines.FirstOrDefault(x => x.Source.Serialized && x.Serials.Count < x.Source.Remaining);
                if (next is null) { refused.Add($"Đã đủ số máy cho mọi dòng; {raw} chưa được ghi."); break; }
                active = next;
            }
            var (value, error) = SerialRule.Normalize(raw);
            var owner = lines.FirstOrDefault(x => x.Serials.Contains(value));
            var reason = error.Length > 0 ? $"{raw}: {error}."
                : owner is not null ? $"{value} đã quét cho {owner.Source.Product}."
                : order.Serials.Contains(value) ? $"{value} đã nhận ở lần nhận trước của phiếu này."
                : taken.TryGetValue(value, out var place) ? place.Length > 0 ? $"{value} đã nhận theo {place}." : $"{value} đã có trong kho. Kiểm tra nguồn hàng trước khi nhận."
                : known.Contains(value) ? $"{value} đã có trong kho. Kiểm tra nguồn hàng trước khi nhận."
                : "";
            if (reason.Length > 0) { refused.Add(reason); continue; }
            active.Serials.Add(value);
            added++;
        }
        if (active is { } current && current.Serials.Count >= current.Source.Remaining && lines.FirstOrDefault(x => x.Source.Serialized && x.Serials.Count < x.Source.Remaining) is { } following && following != current)
        {
            active = following;
            refused.Insert(0, $"Đủ {Kit.N(current.Source.Remaining)} máy cho {current.Source.Product}. Đang quét cho {following.Source.Product}.");
            scanNotice.Show(string.Join(" ", refused), refused.Count > 1 ? Tone.Warn : Tone.Info);
        }
        else if (refused.Count > 0)
        {
            System.Media.SystemSounds.Exclamation.Play();
            scanNotice.Show((added > 0 ? $"Đã ghi {Kit.N(added)} mã. " : "Chưa ghi mã. ") + string.Join(" ", refused.Take(3)) + (refused.Count > 3 ? $" Và {Kit.N(refused.Count - 3)} mã khác bị bỏ." : ""), Tone.Bad);
        }
        else scanNotice.Show(added == 1 ? $"Đã ghi {active!.Serials[^1]} cho {active.Source.Product}." : $"Đã ghi {Kit.N(added)} mã cho {active!.Source.Product}.", Tone.Good);
        if (added > 0 || refused.Count > 0) Changed();
        return added;
    }
    internal void Choose(string lineId) { if (lines.FirstOrDefault(x => x.Source.Id == lineId) is { } line) { active = line; Reflect(); } }
    internal void Type(string lineId, string value) { if (lines.FirstOrDefault(x => x.Source.Id == lineId)?.Box is { } box) box.Text = value; }

    // ------------------------------------------------------------------ state
    private void FocusStart()
    {
        if (active is not null && Scanning) scan.Focus();
        else if (lines.FirstOrDefault(x => x.Box is not null)?.Box is { } box) box.Focus();
    }
    private void Changed()
    {
        if (IsDisposed || submit is null) return;
        dirty = true;
        // An edit answers a refusal, except a code the server refused that is still in the receipt.
        if (!lines.SelectMany(x => x.Serials).Any(taken.ContainsKey)) problem = "";
        Reflect();
        Evaluate();
    }
    private void Evaluate()
    {
        var quantity = Quantity;
        var over = lines.Where(x => x.Over).ToList();
        var clash = lines.SelectMany(x => x.Serials).Count(taken.ContainsKey);
        var devices = lines.Where(x => x.Source.Serialized).Sum(x => x.Quantity);
        var pieces = lines.Where(x => !x.Source.Serialized).Sum(x => x.Quantity);
        var left = LeftAfter;
        figures.Set(("Nhận lần này", Kit.N(quantity), quantity > 0 ? Ui.Primary : Ui.Muted), ("Còn thiếu sau lần này", Kit.N(left), left > 0 ? Ui.Warning : Ui.Success), ("Phiếu sau lần này", quantity == 0 ? "—" : left == 0 ? "Đủ hàng" : "Vẫn mở", quantity == 0 ? Ui.Muted : left == 0 ? Ui.Success : Ui.Ink));
        var what = string.Join(", ", new[] { devices > 0 ? Kit.N(devices) + " máy" : "", pieces > 0 ? Kit.N(pieces) + " phụ kiện" : "" }.Where(x => x.Length > 0));
        string message; Tone tone;
        if (Unknown) (message, tone) = ("Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Bấm Gửi lại: cùng nội dung nên máy chủ nhận ra lần gửi trước và không ghi hai lần. Nội dung đã khóa để giữ đúng lần gửi này; đóng cửa sổ thì trang đọc lại phiếu.", Tone.Warn);
        else if (problem.Length > 0) (message, tone) = (problem, Tone.Bad);
        else if (lines.Count == 0) (message, tone) = ("Phiếu không còn dòng nào cần nhận.", Tone.Neutral);
        else if (over.Count > 0) (message, tone) = ($"{string.Join(", ", over.Select(x => x.Source.Product))}: số nhận vượt phần còn trên phiếu. Sửa lại trước khi xác nhận.", Tone.Bad);
        else if (quantity == 0) (message, tone) = ("Quét số máy hoặc nhập số lượng cho các dòng nhận lần này. Dòng để trống không được ghi.", Tone.Info);
        else (message, tone) = ($"Lần này nhận {what}. " + (left == 0 ? "Sau lần này phiếu đủ hàng. " : $"Sau lần này còn thiếu {Kit.N(left)}: " + string.Join(", ", lines.Where(x => x.Source.Remaining - x.Quantity > 0).Select(x => $"{x.Source.Product} {Kit.N(x.Source.Remaining - x.Quantity)}")) + "; phiếu vẫn mở để nhận tiếp. ")
            + "Mỗi dòng tạo một lô trong Kho & thiết bị và bán được ngay.", Tone.Info);
        notice.Show(message, tone);
        var can = quantity > 0 && over.Count == 0 && lines.Count > 0 && clash == 0;
        submit.Text = submit.AccessibleName = Unknown ? $"Gửi lại · nhận {Kit.N(quantity)} sản phẩm" : can ? $"Xác nhận nhận {Kit.N(quantity)} sản phẩm" : clash > 0 ? $"Bỏ {Kit.N(clash)} mã trùng để xác nhận" : "Xác nhận nhận hàng";
        submit.Enabled = (can || Unknown) && !Busy;
        steps.Set(quantity == 0 ? 0 : 1, Tone.Accent, "Quét hoặc nhập số", "Kiểm phần còn", "Xác nhận");
        if (IsHandleCreated) Arrange();
    }
    private Dictionary<string, object?>? sentInput;
    private Dictionary<string, object?> Input() => new()
    {
        ["purchaseId"] = order.Id,
        ["items"] = lines.Where(x => x.Quantity > 0).Select(x =>
        {
            var item = new Dictionary<string, object?> { ["purchaseOrderItemId"] = x.Source.Id, ["quantity"] = x.Quantity };
            if (x.Source.Serialized) item["serials"] = x.Serials.ToArray();
            return item;
        }).ToArray()
    };
    internal async Task SubmitAsync()
    {
        if (Busy || !submit.Enabled) return;
        // After a lost reply the same input goes again, so the same key: the server returns the receipt it recorded.
        var input = Unknown && sentInput is not null ? sentInput : Input();
        Busy = true;
        problem = "";
        cancel.Focus();
        scanNotice.Show("", Tone.Info);
        Reflect();
        using var busy = Ui.Busy(submit, "Đang ghi…");
        notice.Show("Đang ghi lần nhận…", Tone.Info);
        Arrange();
        try
        {
            sentInput = input;
            var result = await api.CommandAsync("receive_goods", input, api.PendingCommands.For("receive_goods", input));
            api.PendingCommands.Succeeded("receive_goods", input);
            ReceiptNo = Ui.Text(result, "receiptNo");
            Status = Ui.Text(result, "status");
            completed = true;
            Busy = false;
            Unknown = false;
            if (!IsDisposed) { DialogResult = DialogResult.OK; Close(); }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            if (ex is HttpRequestException or OperationCanceledException) { Busy = false; Unknown = true; Reflect(); Evaluate(); return; }
            Unknown = false;
            sentInput = null;
            if (ex is ApiException { Code: "RECEIPT_EXCEEDS_PURCHASE" or "PURCHASE_STATE" } stale)
            {
                // Another session received against this order: read it again and keep what is still possible.
                PurchaseOrder? fresh = null;
                try { fresh = await reload(order.Id); } catch (Exception) { }
                if (IsDisposed) return;
                if (fresh is not null) { order = fresh; Build(); }
                problem = fresh is null ? Ui.Error(stale) + " Chưa ghi gì. Đóng cửa sổ và làm mới phiếu."
                    : !fresh.Receivable ? (fresh.Status == "received" ? "Phiếu vừa được nhận đủ ở phiên khác. Chưa ghi gì từ cửa sổ này." : "Phiếu không còn ở trạng thái nhận hàng. Chưa ghi gì.")
                    : $"Phiếu vừa được nhận ở phiên khác: cột Đã nhận và Còn đã cập nhật (đã nhận {Kit.N(fresh.Received)}/{Kit.N(fresh.Ordered)}). Chưa ghi gì. Kiểm lại số lần này rồi xác nhận.";
            }
            else if (ex is ApiException { Code: "DUPLICATE_IDENTIFIER" } duplicate)
            {
                // The server does not say which code it refused, so look each scanned code up: a receipt of an order, or stock.
                notice.Show("Máy chủ báo có số máy đã tồn tại. Đang tìm mã trùng…", Tone.Warn);
                IReadOnlyDictionary<string, string> found = new Dictionary<string, string>();
                try { found = await locate(lines.SelectMany(x => x.Serials).ToList()); } catch (Exception) { }
                if (IsDisposed) return;
                foreach (var (code, place) in found) taken[code] = place;
                if (found.Count > 0) scanNotice.Show("", Tone.Info);
                problem = found.Count == 0 ? Ui.Error(duplicate) + " Kiểm tra lại các số máy vừa quét, bỏ mã đã có rồi xác nhận lại. Chưa ghi gì."
                    : "Chưa ghi gì: " + string.Join("; ", found.Select(x => x.Value.Length > 0 ? $"{x.Key} vừa được nhận theo {x.Value}" : $"{x.Key} đã có trong kho")) + ". Bấm × trên mã tô đỏ để bỏ, kiểm tra máy đó rồi xác nhận lại.";
            }
            else problem = Ui.Error(ex) + " Chưa ghi gì; nội dung đang nhập được giữ.";
            Busy = false;
            Reflect();
            Evaluate();
        }
        finally
        {
            Busy = false;
            if (!IsDisposed && !completed) { Reflect(); Evaluate(); submit.Focus(); }
        }
    }
    private void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (completed) return;
        if (Busy)
        {
            if (MessageBox.Show(this, "Lần nhận đang gửi. Đóng cửa sổ không hủy yêu cầu tại máy chủ; trang sẽ đọc lại phiếu.\n\nĐóng cửa sổ này?", "Đang ghi lần nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
            else Unknown = true;
        }
        else if (Unknown) { DialogResult = DialogResult.Abort; }
        else if (dirty && Quantity > 0 && MessageBox.Show(this, "Bỏ các số máy và số lượng đang nhập?", "Chưa ghi lần nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
    }

    // ------------------------------------------------------------------ layout
    private int Column(int index, int width) => index switch { 1 => this.S(60), 2 => this.S(76), 3 => this.S(60), 4 => this.S(200), 5 => this.S(170), _ => Math.Max(this.S(160), width - this.S(60 + 76 + 60 + 200 + 170) - this.S(16) * 2 - this.S(12) * 5) };
    private int RowHeight(Line line, int width)
    {
        var chips = line.Chips is { } c && line.Serials.Count > 0 ? c.GetPreferredSize(new Size(Math.Max(this.S(100), width - this.S(32)), 0)).Height + this.S(4) : 0;
        return this.S(64) + chips;
    }
    private void ArrangeRows()
    {
        if (rows.Width < 100) return;
        var width = rows.ClientSize.Width;
        var pad = this.S(16);
        var gap = this.S(12);
        var x = pad;
        var lefts = new int[6];
        for (var i = 0; i < 6; i++) { lefts[i] = x; x += Column(i, width) + gap; }
        var y = -rows.VerticalScroll.Value;
        for (var i = 0; i < 6; i++) { heads[i].SetBounds(lefts[i], y + this.S(4), Column(i, width), this.S(22)); heads[i].TextAlign = i is 1 or 2 or 3 ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft; }
        y += this.S(30);
        var total = this.S(30);
        foreach (var line in lines)
        {
            var height = RowHeight(line, width);
            line.Row.SetBounds(0, y, width, height);
            line.Name.SetBounds(lefts[0], this.S(10), Column(0, width), this.S(24));
            line.Identity.SetBounds(lefts[0], this.S(34), Column(0, width), this.S(20));
            line.Ordered.SetBounds(lefts[1], this.S(18), Column(1, width), this.S(24));
            line.Received.SetBounds(lefts[2], this.S(18), Column(2, width), this.S(24));
            line.Left.SetBounds(lefts[3], this.S(18), Column(3, width), this.S(24));
            if (line.Frame is { } frame && line.Fill is { } fill)
            {
                var size = Kit.Fit(fill);
                frame.SetBounds(lefts[4], this.S(12), this.S(84), this.S(40));
                fill.SetBounds(lefts[4] + this.S(92), this.S(16), Math.Min(size.Width, Column(4, width) - this.S(92)), this.S(32));
            }
            line.Result.SetBounds(lefts[5], this.S(20), Column(5, width), this.S(22));
            if (line.Chips is { } chips) chips.SetBounds(pad, this.S(60), width - pad * 2, Math.Max(0, height - this.S(62)));
            y += height;
            total += height;
        }
        rows.AutoScrollMinSize = new Size(0, total + this.S(4));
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
            var head = (int)(width * .56f);
            title.SetBounds(pad - this.S(3), y, head, this.S(34));
            who.SetBounds(pad, y + this.S(36), head, this.S(24));
            identity.SetBounds(pad, y + this.S(60), head, this.S(20));
            steps.SetBounds(pad + head, y + this.S(16), width - head, this.S(54));
            y += this.S(92);
            if (Scanning)
            {
                scanCaption.SetBounds(pad, y, width, this.S(24));
                y += this.S(26);
                var addSize = Kit.Fit(add);
                scanField.SetBounds(pad, y, width - addSize.Width - this.S(10), this.S(44));
                add.SetBounds(pad + width - addSize.Width, y + (this.S(44) - addSize.Height) / 2, addSize.Width, addSize.Height);
                y += this.S(48);
                var hint = scanNotice.Text.Length > 0 ? scanNotice.Measure(width) : 0;
                if (hint > 0) { scanNotice.SetBounds(pad, y, width, hint); y += hint + this.S(4); scanHint.Visible = false; }
                else { scanHint.Visible = true; scanHint.SetBounds(pad, y, width, this.S(20)); y += this.S(24); }
                y += this.S(6);
            }
            else scanNotice.Visible = false;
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
            ArrangeRows();
        }
        finally { arranging = false; }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter)) { _ = SubmitAsync(); return true; }
        // A pasted list of codes goes through the same checks as scans, one code at a time.
        if (keyData == (Keys.Control | Keys.V) && scan.Focused && !scan.ReadOnly)
        {
            var text = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            if (text.IndexOfAny(['\r', '\n', ',', ';', '\t']) >= 0) { Take(scan.Text + text); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
