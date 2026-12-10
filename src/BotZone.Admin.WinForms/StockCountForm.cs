namespace BotZone.Admin.WinForms;

// The warehouse enters what was counted. The difference sent to the server is calculated here,
// and the same request_stock_adjustment command still waits for the owner.
internal sealed class StockCountForm : Form
{
    private sealed class Serial(StockUnit unit, bool seen)
    {
        internal StockUnit Unit => unit;
        internal bool Seen { get; set; } = seen;
        internal bool Locked => unit.Custody == "reserved";
        internal KitRow Row => new(unit.Id, this, new KitCell(Seen ? "☑" : "☐", Color: Locked ? Ui.Muted : null), new KitCell(unit.Serial, Mono: true, Color: Locked ? Ui.Muted : null), State);
        private KitCell State => Locked ? new("Đang giữ cho đơn", "", Tone.Info) : InBook(unit) ? Seen ? new("Đã thấy", "", Tone.Good) : new("Không thấy", "", Tone.Bad) : Seen ? new("Tìm lại được", "", Tone.Good) : new("Đã tách khỏi tồn", "", Tone.Neutral);
    }

    private readonly ApiClient api;
    private readonly StockLot lot;
    private readonly bool serialized;
    private readonly int expected;
    private readonly List<StockUnit> units;
    private readonly List<StockCount> waiting;
    private List<Serial> ticks = [];
    private readonly Label title = Kit.Text("Kiểm kê lô hàng", new Font("Segoe UI", 17f, FontStyle.Bold)), product = Kit.Text("", Kit.Strong), identity = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly StepStrip steps = new();
    private readonly Card figures = new(), serials = new();
    private static readonly Font Big = new("Segoe UI Semibold", 22f);
    private readonly Label bookCaption = Kit.Text("Theo sổ", Kit.Small, Ui.Muted), countCaption = Kit.Text("Đếm được", Kit.Small, Ui.Muted), diffCaption = Kit.Text("Chênh lệch", Kit.Small, Ui.Muted);
    private readonly Label book = Kit.Text("", Big), counted = Kit.Text("", Big), diff = Kit.Text("", Big);
    private readonly TextBox number = new() { Name = "countedQuantity", AccessibleName = "Số lượng đếm được", Font = Big, TextAlign = HorizontalAlignment.Center, BorderStyle = BorderStyle.None, MaxLength = 6, BackColor = Ui.Surface, ForeColor = Ui.Ink };
    private readonly Button less, more, restart, submit, cancel;
    private readonly SearchField scan = new("countScan", "Quét serial để đánh dấu đã thấy", true);
    private readonly KitGrid list = new("countSerials", "Số máy trong lô", headers: false, openOnClick: true, height: 42);
    private readonly Label reasonCaption = Kit.Text("Lý do *", Kit.Strong), listNote = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly TextBox reason = new() { Name = "reason", AccessibleName = "Lý do kiểm kê", Multiline = true, AcceptsReturn = true, MaxLength = 1500, Font = Kit.Body };
    private readonly Control reasonFrame;
    private readonly List<Button> picks = [];
    private readonly Notice notice = new("countNotice");
    private bool dirty, completed, arranging;

    internal bool Submitting { get; private set; }
    internal string ChangeText => StockCount.Signed(Delta) + " cho " + lot.Code;

    internal StockCountForm(ApiClient api, StockItem item, StockLot lot, List<StockUnit> lotUnits, List<StockCount> pending)
    {
        this.api = api;
        this.lot = lot;
        waiting = pending;
        units = lotUnits.Where(x => InBook(x) || x.Custody == "quarantine").OrderBy(Rank).ThenBy(x => x.Serial, StringComparer.OrdinalIgnoreCase).ToList();
        serialized = lotUnits.Count > 0;
        expected = lot.OnHand;
        Text = "Đề nghị kiểm kê";
        Name = "stockCountForm";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Ui.Prepare(this);
        ClientSize = new Size(this.S(serialized ? 960 : 780), this.S(serialized ? 540 : 500));
        MinimumSize = new Size(this.S(serialized ? 860 : 720), this.S(470));
        product.Text = item.Name;
        identity.Text = $"SKU {item.Sku} · {lot.Code} · nhận {Kit.Day(lot.Received)}";
        steps.BackColor = Ui.Paper;
        steps.Set(0, Tone.Accent, "Kho đếm và gửi", "Chủ cửa hàng duyệt", "Cập nhật tồn");
        book.Text = Kit.N(expected);
        number.Text = expected.ToString();
        foreach (var label in new[] { bookCaption, countCaption, diffCaption, book, counted, diff }) label.TextAlign = ContentAlignment.MiddleCenter;
        less = Kit.Plain("−", "Bớt 1", (_, _) => Step(-1));
        more = Kit.Plain("+", "Thêm 1", (_, _) => Step(1));
        less.Font = more.Font = new Font("Segoe UI", 14f);
        less.Name = "countLess";
        more.Name = "countMore";
        number.Visible = less.Visible = more.Visible = !serialized;
        counted.Visible = serialized;
        figures.Controls.AddRange([bookCaption, book, countCaption, counted, less, number, more, diffCaption, diff]);

        restart = Ui.Button("Đếm lại từ đầu", (_, _) => { ResetTicks(false); Changed(); scan.Box.Focus(); });
        restart.Name = "countRestart";
        restart.Font = Kit.Small;
        serials.Title = "Số máy trong lô";
        listNote.Text = "Bấm vào máy không thấy, hoặc Đếm lại từ đầu rồi quét từng máy.";
        list.AddColumn("Seen", "", 8, 44);
        list.AddColumn("Serial", "", 52, 150);
        list.AddColumn("State", "", 40, 136, true);
        list.RowOpened += x => Toggle((Serial)x);
        serials.Controls.AddRange([scan, list, listNote]);
        serials.SetAction(restart);
        serials.Visible = serialized;
        ResetTicks(true);

        foreach (var text in serialized ? new[] { "Thiếu máy khi đếm", "Tìm thấy lại máy đã tách" } : new[] { "Thiếu hàng khi đếm", "Tìm thấy thêm hàng", "Hàng hỏng, vỡ", "Nhập sai số lượng" })
        {
            var pick = Kit.Plain(text, text, (sender, _) => { reason.Text = ((Button)sender!).Text; reason.Focus(); reason.SelectionStart = reason.TextLength; });
            pick.Name = "reasonPick";
            picks.Add(pick);
        }
        reasonFrame = Ui.FrameInput(reason);
        reasonFrame.Dock = DockStyle.None;
        submit = Ui.Button("Gửi đề nghị", async (_, _) => await SubmitAsync(), true);
        submit.Name = "submitCount";
        cancel = Ui.Button("Hủy", (_, _) => Close());
        cancel.Name = "cancelCount";
        CancelButton = cancel;
        notice.BackColor = Ui.Paper;
        Controls.AddRange([title, product, identity, steps, figures, serials, reasonCaption, reasonFrame, notice, cancel, submit]);
        Controls.AddRange(picks.ToArray<Control>());
        number.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar);
        number.KeyDown += (_, e) => { if (e.KeyCode is Keys.Up or Keys.Down) { e.Handled = true; Step(e.KeyCode == Keys.Up ? 1 : -1); } };
        number.TextChanged += (_, _) => Changed();
        reason.TextChanged += (_, _) => Changed();
        scan.Submitted += Scan;
        Shown += (_, _) => { if (serialized) scan.Box.Focus(); else { number.Focus(); number.SelectAll(); } };
        FormClosing += BeforeClose;
        Layout += (_, _) => Arrange();
        Evaluate();
    }

    // Only devices counted in the lot balance are expected; separated devices can only be found again.
    private static bool InBook(StockUnit unit) => unit.Custody == "reserved" || unit.Custody == "available" && unit.Condition == "new";
    private static int Rank(StockUnit unit) => unit.Custody switch { "available" => 0, "reserved" => 1, _ => 2 };
    private void ResetTicks(bool present)
    {
        ticks = units.Select(x => new Serial(x, InBook(x) && (present || x.Custody == "reserved"))).ToList();
        list.Fill(ticks.Select(x => x.Row).ToList());
    }
    private void Toggle(Serial serial)
    {
        if (Submitting) return;
        if (serial.Locked) { Say("Máy đang giữ cho đơn. Xử lý ở đơn hàng trước khi kiểm kê.", Ui.Warning); return; }
        serial.Seen = !serial.Seen;
        Redraw(serial);
        Changed();
    }
    private void Redraw(Serial serial)
    {
        foreach (DataGridViewRow row in list.Rows)
        {
            if (row.Tag is not KitRow current || current.Key != serial.Unit.Id) continue;
            var next = serial.Row;
            row.Tag = next;
            for (var i = 0; i < next.Cells.Length; i++) row.Cells[i].Value = next.Cells[i];
            return;
        }
    }
    private void Say(string text, Color color) { listNote.ForeColor = color; listNote.Text = text; }
    private void Scan()
    {
        var code = new string(scan.Box.Text.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (code.Length == 0) return;
        static string Plain(string value) => value.Replace("-", "");
        var serial = ticks.FirstOrDefault(x => x.Unit.Serial.Split(", ").Any(s => Plain(s).Equals(Plain(code), StringComparison.OrdinalIgnoreCase)));
        if (serial is null) { Say("Không có số máy này trong lô: " + code, Ui.Danger); scan.Box.SelectAll(); scan.Box.Focus(); return; }
        Say((serial.Seen ? "Máy này đã được đánh dấu: " : "Đã thấy: ") + serial.Unit.Serial, serial.Seen ? Ui.Muted : Ui.Success);
        if (!serial.Seen) { serial.Seen = true; Redraw(serial); Changed(); }
        list.SelectKey(serial.Unit.Id);
        scan.Box.Clear();
        scan.Box.Focus();
    }
    private void Step(int by) { number.Text = Math.Max(0, (Entered ?? expected) + by).ToString(); number.Focus(); number.SelectAll(); }
    private int? Entered => int.TryParse(number.Text, out var value) ? value : null;
    private List<StockUnit> Missing => ticks.Where(x => InBook(x.Unit) && !x.Seen).Select(x => x.Unit).ToList();
    private List<StockUnit> Found => ticks.Where(x => !InBook(x.Unit) && x.Seen).Select(x => x.Unit).ToList();
    private bool Mixed => serialized && Missing.Count > 0 && Found.Count > 0;
    private bool Valid => serialized || Entered is not null;
    private int Delta => serialized ? Found.Count - Missing.Count : (Entered ?? expected) - expected;
    private bool CanSend => Valid && !Mixed && Delta != 0 && Math.Abs(Delta) <= 10000;

    private void Changed()
    {
        if (IsDisposed || submit is null) return;
        dirty = true;
        Evaluate();
    }
    private void Evaluate()
    {
        var delta = Delta;
        counted.Text = Kit.N(expected + delta);
        diff.Text = Mixed || !Valid ? "?" : StockCount.Signed(delta);
        diff.ForeColor = Mixed || !Valid ? Ui.Warning : delta < 0 ? Ui.Danger : delta > 0 ? Ui.Success : Ui.Muted;
        diff.AccessibleName = "Chênh lệch " + diff.Text;
        submit.Text = submit.AccessibleName = CanSend ? $"Gửi đề nghị {StockCount.Signed(delta)}" : "Gửi đề nghị";
        var already = waiting.Count == 0 ? "" : $"Lô này đã có {waiting.Count} đề nghị chờ duyệt ({string.Join(", ", waiting.Select(x => x.Change))}). Chỉ gửi thêm nếu đây là chênh lệch khác.";
        if (!Valid) notice.Show("Nhập số lượng đếm được.", Tone.Warn);
        else if (Mixed) notice.Show("Đang có cả máy thiếu và máy tìm lại. Gửi từng đề nghị riêng để chủ cửa hàng duyệt đúng số máy.", Tone.Warn);
        else if (Math.Abs(delta) > 10000) notice.Show("Chênh lệch mỗi đề nghị tối đa 10.000.", Tone.Bad);
        else if (expected + delta < lot.Reserved) notice.Show($"Số đếm thấp hơn {Kit.N(lot.Reserved)} sản phẩm đang giữ cho đơn. Chủ cửa hàng chưa duyệt được cho tới khi xử lý đơn đang giữ.", Tone.Warn);
        else if (already.Length > 0) notice.Show(already, Tone.Warn);
        else if (delta == 0) notice.Show("Số đếm khớp sổ, chưa có gì để gửi.", Tone.Neutral);
        else notice.Show($"Sau khi duyệt, lô này còn {Kit.N(expected + delta)} sản phẩm (hiện tại {Kit.N(expected)}).", Tone.Info);
        submit.Enabled = CanSend && !Submitting;
        Arrange();
    }
    private void Lock(bool locked) { foreach (var control in new Control[] { number, less, more, list, reason, scan, restart }.Concat(picks)) control.Enabled = !locked; }
    internal async Task SubmitAsync()
    {
        if (Submitting || !CanSend) return;
        var text = reason.Text.Trim();
        if (text.Length < 5) { notice.Show("Nhập lý do từ 5 ký tự, hoặc chọn một lý do có sẵn.", Tone.Bad); Arrange(); reason.Focus(); return; }
        var touched = Missing.Count > 0 ? Missing : Found;
        if (serialized && touched.Count > 0)
        {
            var codes = string.Join(", ", touched.Select(x => x.Serial.Split(", ")[0]));
            if (codes.Length > 440) codes = codes[..430] + "…";
            text += (Missing.Count > 0 ? "\nSố máy không thấy: " : "\nSố máy tìm lại: ") + codes;
        }
        var input = new { lotId = lot.Id, quantityDelta = Delta, reason = text };
        Submitting = true;
        using var busy = Ui.Busy(submit, "Đang gửi…");
        Lock(true);
        notice.Show("Đang gửi, vui lòng chờ xác nhận…", Tone.Info);
        Arrange();
        try
        {
            // Same idempotency key while the content is unchanged: a retry cannot create a second request.
            await api.CommandAsync("request_stock_adjustment", input, api.PendingCommands.For("request_stock_adjustment", input));
            api.PendingCommands.Succeeded("request_stock_adjustment", input);
            completed = true;
            Submitting = false;
            if (!IsDisposed) { DialogResult = DialogResult.OK; Close(); }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            notice.Show(Ui.Error(ex) + (ex is HttpRequestException or OperationCanceledException ? " Chưa xác định kết quả. Kiểm tra Phiếu kiểm kê trước khi gửi lại; nội dung đang nhập được giữ." : " Nội dung đang nhập được giữ."), Tone.Bad);
        }
        finally
        {
            Submitting = false;
            if (!IsDisposed) { Lock(false); submit.Enabled = CanSend; Arrange(); }
        }
    }
    private void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (completed) return;
        if (Submitting)
        {
            if (MessageBox.Show(this, "Đề nghị đang gửi. Đóng cửa sổ không hủy yêu cầu tại máy chủ. Sau đó hãy xem lại Phiếu kiểm kê.\n\nĐóng cửa sổ này?", "Đang gửi đề nghị", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
        }
        else if (dirty && (Delta != 0 || reason.TextLength > 0) && MessageBox.Show(this, "Bỏ số đếm và lý do đang nhập?", "Chưa gửi đề nghị", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
    }
    private void Arrange()
    {
        if (arranging || IsDisposed || submit is null || ClientSize.Width < 100) return;
        arranging = true;
        try
        {
            var pad = this.S(24);
            var gap = this.S(16);
            var width = ClientSize.Width - pad * 2;
            var y = this.S(14);
            // Identity on the left, who acts next on the right.
            var head = (int)(width * (serialized ? .5f : .46f));
            title.SetBounds(pad - this.S(3), y, head, this.S(34));
            product.SetBounds(pad, y + this.S(36), head, this.S(24));
            identity.SetBounds(pad, y + this.S(60), head, this.S(20));
            steps.SetBounds(pad + head, y + this.S(16), width - head, this.S(54));
            y += this.S(92);
            var bottom = ClientSize.Height - this.S(16);
            var submitSize = Kit.Fit(submit);
            var cancelSize = Kit.Fit(cancel);
            submit.SetBounds(ClientSize.Width - pad - submitSize.Width, bottom - submitSize.Height, submitSize.Width, submitSize.Height);
            cancel.SetBounds(submit.Left - this.S(8) - cancelSize.Width, bottom - submitSize.Height, cancelSize.Width, submitSize.Height);
            bottom -= submitSize.Height + this.S(12);

            var left = pad;
            var column = width;
            if (serialized)
            {
                var side = (int)(width * .54f);
                serials.SetBounds(pad, y, side, bottom - y);
                scan.SetBounds(this.S(14), this.S(50), side - this.S(28), this.S(40));
                listNote.SetBounds(this.S(16), serials.Height - this.S(32), side - this.S(32), this.S(24));
                list.SetBounds(this.S(2), this.S(96), side - this.S(4), Math.Max(this.S(20), serials.Height - this.S(132)));
                left += side + gap;
                column -= side + gap;
            }
            figures.SetBounds(left, y, column, this.S(96));
            var third = column / 3;
            bookCaption.SetBounds(2, this.S(12), third - 4, this.S(20));
            book.SetBounds(2, this.S(34), third - 4, this.S(48));
            countCaption.SetBounds(third, this.S(12), third, this.S(20));
            counted.SetBounds(third, this.S(34), third, this.S(48));
            var key = this.S(44);
            less.SetBounds(third + (third - key * 2 - this.S(96)) / 2, this.S(36), key, key);
            number.SetBounds(less.Right + this.S(4), this.S(36) + (key - number.PreferredHeight) / 2, this.S(88), number.PreferredHeight);
            more.SetBounds(number.Right + this.S(4), this.S(36), key, key);
            diffCaption.SetBounds(third * 2, this.S(12), third - 4, this.S(20));
            diff.SetBounds(third * 2, this.S(34), third - 4, this.S(48));
            y += this.S(96) + this.S(14);

            reasonCaption.SetBounds(left, y, column, this.S(24));
            y += this.S(28);
            var x = left;
            var pickHeight = picks.Max(item => Kit.Fit(item).Height);
            foreach (var pick in picks)
            {
                var size = Kit.Fit(pick);
                if (x > left && x + size.Width > left + column) { x = left; y += pickHeight + this.S(6); }
                pick.SetBounds(x, y, size.Width, pickHeight);
                x += size.Width + this.S(6);
            }
            y += pickHeight + this.S(8);
            var note = notice.Measure(column);
            notice.SetBounds(left, bottom - note, column, note);
            reasonFrame.SetBounds(left, y, column, Math.Max(this.S(48), bottom - note - this.S(10) - y));
        }
        finally { arranging = false; }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter)) { _ = SubmitAsync(); return true; }
        if (keyData == Keys.Space && list.Focused && list.SelectedSource is Serial serial) { Toggle(serial); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
