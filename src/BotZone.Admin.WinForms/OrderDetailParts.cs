using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

// Painted parts of the order detail page (D147). Each one measures itself for a width, so the page lays them out top-down
// and the scroll area knows the full height. Text is measured with the control's own Graphics: measuring without one
// counts at 96 DPI and comes out a quarter short at 125 %.

/// <summary>The order's code, state, when and how it was placed, and the money on the right.</summary>
internal sealed class OrderHeadline : Control
{
    private OrderFacts? facts; private string staff = "";
    private static readonly Font CodeFont = new("Segoe UI Semibold", 17f), TotalFont = new("Segoe UI Semibold", 18f);
    internal OrderHeadline() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Paper; TabStop = false; AccessibleRole = AccessibleRole.StaticText; Name = "orderHeadline"; }
    internal void Set(OrderFacts value, string responsible) { facts = value; staff = responsible; AccessibleName = Summary; Invalidate(); }
    /// <summary>The headline as one line of text; the warehouse's has no amount.</summary>
    internal string Summary => facts is null ? "" : $"{facts.Code} · {facts.StateText}" + (facts.Money ? " · " + Ui.Money(facts.Total.ToString()) : "");
    internal int Measure() => this.S(78);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (facts is null) return;
        var right = Width;
        if (facts.Money)
        {
            var amount = Ui.Money(facts.Total.ToString());
            // Measured with the same padding Kit.Draw uses, or the last digits fall off as "…".
            var w = TextRenderer.MeasureText(g, amount, TotalFont, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(4);
            Kit.Draw(g, "Tổng đơn", Kit.Small, new Rectangle(right - w - this.S(40), 0, w + this.S(40), this.S(22)), Ui.Muted, TextFormatFlags.Right);
            Kit.Draw(g, amount, TotalFont, new Rectangle(right - w, this.S(20), w, this.S(36)), Ui.Ink, TextFormatFlags.Right);
            var (text, tone) = PaidTag(facts);
            Kit.Pill(g, this, text, tone, right, this.S(64), rightAligned: true);
            right -= Math.Max(w, this.S(150)) + this.S(24);
        }
        var codeWidth = Math.Min(TextRenderer.MeasureText(g, facts.Code, CodeFont, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(4), right - this.S(140));
        Kit.Draw(g, Kit.TrimCode(g, facts.Code, CodeFont, codeWidth), CodeFont, new Rectangle(0, this.S(4), codeWidth, this.S(38)), Ui.Ink);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Kit.Pill(g, this, facts.StateText, facts.StateTone, codeWidth + this.S(12), this.S(24));
        var meta = new List<string> { "Đặt lúc " + Kit.Moment(facts.Created) };
        if (facts.Money) meta.Add(Method(facts.Method));
        if (facts.PlacedBy.Length > 0) meta.Add(facts.PlacedBy + " đặt giúp khách");
        if (staff.Length > 0) meta.Add("Phụ trách: " + staff);
        Kit.Draw(g, string.Join("   ·   ", meta), Kit.Body, new Rectangle(0, this.S(46), Math.Max(this.S(60), right), this.S(26)), Ui.Muted);
    }
    internal static string Method(string method) => method switch { "cod" => "Thu tiền khi giao (COD)", "banking" => "Chuyển khoản ngân hàng", _ => OrderPreview.Payment(method) };
    internal static (string, Tone) PaidTag(OrderFacts f) =>
        f.State is "cancelled" or "reconciliation" or "expired" && f.CashPaid > 0 ? (f.ToRefund > 0 ? "Còn phải hoàn " + Ui.Money(f.ToRefund.ToString()) : "Đã hoàn đủ", f.ToRefund > 0 ? Tone.Bad : Tone.Neutral)
        : f.Paid && f.CashPaid > 0 ? ("Đã thu đủ", Tone.Good)
        : f.CashDue <= 0 ? ("Trả bằng số dư", Tone.Good)
        : f.Method == "cod" ? (f.State is "cancelled" or "expired" ? "Không thu" : "Thu khi giao", Tone.Neutral)
        : f.State is "cancelled" or "expired" ? ("Không thu", Tone.Neutral) : ("Chưa thanh toán", Tone.Warn);
}

/// <summary>The five steps of an order with the time each was reached; an order that left the flow ends on its own mark.</summary>
internal sealed class OrderTrack : Control
{
    private OrderFacts? facts;
    internal OrderTrack() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Graphic; Name = "orderTrack"; }
    internal void Set(OrderFacts value) { facts = value; var steps = Steps(); AccessibleName = "Các bước của đơn"; AccessibleDescription = string.Join(" → ", steps.Select(s => s.Name + (s.Done ? " ✓" : ""))); Invalidate(); }
    private List<(string Name, string When, bool Done, bool Current, bool End)> Steps()
    {
        if (facts is null) return [];
        var (done, left) = facts.Progress;
        string T(DateTimeOffset? at) => at is null ? "" : at.Value.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd/MM");
        var all = new List<(string Name, string When)> { ("Đặt hàng", T(facts.Created)), ("Duyệt đơn", ""), ("Bàn giao", T(facts.HandedOff)), ("Giao hàng", T(facts.Delivered)), ("Hoàn tất", facts.State == "completed" ? T(new[] { facts.Delivered, facts.Collected }.Max()) : "") };
        if (!left) return all.Select((s, i) => (s.Name, s.When, i < done, i == done, false)).ToList();
        var steps = all.Take(done).Select(s => (s.Name, s.When, true, false, false)).ToList();
        steps.Add((facts.StateText, "", false, true, true));
        return steps;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (facts is null) return; g.SmoothingMode = SmoothingMode.AntiAlias;
        var steps = Steps(); var n = Math.Max(5, steps.Count); var cell = Width / (float)n; var y = this.S(18); var d = this.S(24);
        var ink = facts.State == "completed" ? Ui.Success : Ui.Primary;
        var end = facts.State is "cancelled" or "expired" ? Ui.Muted : Ui.Danger;
        using var future = new Pen(Ui.Line, this.S(2)); using var reached = new Pen(ink, this.S(2));
        for (var i = 1; i < steps.Count; i++) g.DrawLine(steps[i].Done || steps[i].Current ? reached : future, cell * (i - .5f) + d / 2f + this.S(4), y, cell * (i + .5f) - d / 2f - this.S(4), y);
        for (var i = 0; i < steps.Count; i++)
        {
            var s = steps[i]; var x = cell * (i + .5f); var circle = new RectangleF(x - d / 2f, y - d / 2f, d, d);
            var color = s.End ? end : ink;
            using (var fill = new SolidBrush(s.Done ? color : s.Current ? Kit.Back(s.End ? Tone.Bad : Tone.Accent) : Ui.Surface)) g.FillEllipse(fill, circle);
            using (var edge = new Pen(s.Done || s.Current ? color : Ui.ControlBorder, this.S(s.Current ? 2 : 1))) g.DrawEllipse(edge, circle);
            Kit.Draw(g, s.Done ? "✓" : s.End ? "!" : (i + 1).ToString(), Kit.SmallStrong, Rectangle.Round(circle), s.Done ? Color.White : s.Current ? color : Ui.Muted, TextFormatFlags.HorizontalCenter);
            Kit.Draw(g, s.Name, s.Current ? Kit.SmallStrong : Kit.Small, new Rectangle((int)(cell * i), y + this.S(17), (int)cell, this.S(22)), s.Current ? color : s.Done ? Ui.Ink : Ui.Muted, TextFormatFlags.HorizontalCenter);
            if (s.When.Length > 0) Kit.Draw(g, s.When, Kit.Small, new Rectangle((int)(cell * i), y + this.S(37), (int)cell, this.S(20)), Ui.Muted, TextFormatFlags.HorizontalCenter);
        }
    }
}

/// <summary>The goods of the order, with the device numbers handed over, and the sums under them.</summary>
internal sealed class GoodsList : Control
{
    private OrderFacts? facts;
    internal GoodsList() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Table; Name = "orderGoods"; }
    internal void Set(OrderFacts value) { facts = value; AccessibleName = "Hàng trong đơn"; AccessibleDescription = string.Join("; ", value.Goods.Select(x => $"{x.Name} × {x.Quantity}" + (value.Money ? " " + Ui.Money(x.Net.ToString()) : "") + (x.Serials.Count > 0 ? " số máy " + string.Join(", ", x.Serials) : ""))); Invalidate(); }
    private int RowHeight(OrderFacts.Line line) => this.S(line.Serials.Count > 0 ? 70 : 52);
    private List<(string Label, long Value, bool Strong)> Sums()
    {
        if (facts is not { Money: true } f) return [];
        var sums = new List<(string, long, bool)> { ("Tạm tính", f.Subtotal, false) };
        foreach (var (label, amount) in f.Promotions) sums.Add((label, -amount, false));
        if (f.Voucher - f.Promotions.Sum(x => x.Amount) is > 0 and var other) sums.Add(("Khuyến mãi", -other, false));
        if (f.Points > 0) sums.Add(("Giảm bằng điểm", -f.Points, false));
        sums.Add(("Phí giao hàng", f.Shipping, false));
        sums.Add(("Tổng đơn", f.Total, true));
        if (f.CreditUsed > 0) { sums.Add(("Trả bằng số dư", -f.CreditUsed, false)); sums.Add(("Còn thu bằng tiền", f.CashDue, true)); }
        return sums;
    }
    internal int Measure() => facts is null ? 0 : this.S(34) + facts.Goods.Sum(RowHeight) + (facts.Money ? this.S(14) + Sums().Sum(s => this.S(s.Strong ? 34 : 26)) : 0) + this.S(4);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (facts is null) return;
        var money = facts.Money; var qty = this.S(64); var unit = money ? this.S(118) : 0; var amount = money ? this.S(124) : 0;
        var right = Width; var amountX = right - amount; var unitX = amountX - unit; var qtyX = (money ? unitX : right) - qty; var name = qtyX - this.S(12);
        Kit.Draw(g, "Sản phẩm", Kit.SmallStrong, new Rectangle(0, 0, name, this.S(28)), Ui.Muted);
        Kit.Draw(g, "SL", Kit.SmallStrong, new Rectangle(qtyX, 0, qty, this.S(28)), Ui.Muted, TextFormatFlags.HorizontalCenter);
        if (money) { Kit.Draw(g, "Đơn giá", Kit.SmallStrong, new Rectangle(unitX, 0, unit, this.S(28)), Ui.Muted, TextFormatFlags.Right); Kit.Draw(g, "Thành tiền", Kit.SmallStrong, new Rectangle(amountX, 0, amount, this.S(28)), Ui.Muted, TextFormatFlags.Right); }
        using var rule = new Pen(Ui.Line);
        var y = this.S(32); g.DrawLine(rule, 0, y - 1, right, y - 1);
        foreach (var line in facts.Goods)
        {
            var h = RowHeight(line);
            Kit.Draw(g, line.Name, Kit.Strong, new Rectangle(0, y + this.S(6), name, this.S(24)), Ui.Ink);
            Kit.Draw(g, line.Sub, Kit.Small, new Rectangle(0, y + this.S(28), name, this.S(20)), Ui.Muted);
            if (line.Serials.Count > 0) Kit.Draw(g, "Số máy: " + string.Join(", ", line.Serials), Kit.Small, new Rectangle(0, y + this.S(47), name, this.S(20)), Kit.Blue);
            Kit.Draw(g, "× " + line.Quantity, Kit.Body, new Rectangle(qtyX, y + this.S(6), qty, this.S(24)), Ui.Ink, TextFormatFlags.HorizontalCenter);
            if (money)
            {
                Kit.Draw(g, Ui.Money(line.Unit.ToString()), Kit.Body, new Rectangle(unitX, y + this.S(6), unit, this.S(24)), Ui.Muted, TextFormatFlags.Right);
                Kit.Draw(g, Ui.Money(line.Net.ToString()), Kit.Strong, new Rectangle(amountX, y + this.S(6), amount, this.S(24)), Ui.Ink, TextFormatFlags.Right);
            }
            y += h; g.DrawLine(rule, 0, y - 1, right, y - 1);
        }
        if (!money) return;
        y += this.S(14);
        var block = Math.Min(right, this.S(500)); var left = right - block;
        foreach (var (label, value, strong) in Sums())
        {
            var h = this.S(strong ? 34 : 26);
            if (strong) { g.DrawLine(rule, left, y + this.S(2), right, y + this.S(2)); y += this.S(4); h -= this.S(4); }
            var text = (value < 0 ? "− " : "") + Ui.Money(Math.Abs(value).ToString());
            // The amount takes what it needs; the rest goes to the label, which may carry a promotion's name.
            var font = strong ? Kit.Section : Kit.Body; var figure = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(4);
            Kit.Draw(g, label, strong ? Kit.Strong : Kit.Body, new Rectangle(left, y, block - figure - this.S(12), h), strong ? Ui.Ink : Ui.Muted);
            Kit.Draw(g, text, font, new Rectangle(right - figure, y, figure, h), value < 0 ? Ui.Success : Ui.Ink, TextFormatFlags.Right);
            y += h;
        }
    }
}

/// <summary>Short facts as label/value lines, paragraphs and a timeline, inside a titled card.</summary>
internal sealed class FactList : Control
{
    internal abstract record Item;
    internal sealed record Pair(string Label, string Value, Tone? Tone = null, bool Strong = false) : Item;
    internal sealed record Para(string Text, bool Muted = false, bool Strong = false) : Item;
    internal sealed record Step(string Title, DateTimeOffset? At, Tone Tone, bool Last) : Item;
    private List<Item> items = [];
    internal FactList(string name) { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Grouping; Name = name; }
    internal void Set(IEnumerable<Item> value) { items = value.ToList(); AccessibleDescription = string.Join("; ", items.Select(i => i switch { Pair p => p.Label + ": " + p.Value, Para p => p.Text, Step s => s.Title + " " + Kit.Moment(s.At), _ => "" })); Invalidate(); }
    internal IReadOnlyList<Item> Items => items;
    private int Wrap(Graphics g, string text, Font font, int width) => TextRenderer.MeasureText(g, text.Length == 0 ? " " : text, font, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
    internal int Measure(int width)
    {
        using var g = CreateGraphics(); var y = 0;
        foreach (var item in items) y += item switch { Pair => this.S(30), Para p => Wrap(g, p.Text, p.Strong ? Kit.Strong : Kit.Body, width) + this.S(8), Step => this.S(40), _ => 0 };
        return y;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var y = 0; var w = Width;
        foreach (var item in items)
        {
            switch (item)
            {
                case Pair p:
                    {
                        var lw = Math.Min(w / 2, TextRenderer.MeasureText(g, p.Label, Kit.Body, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(8));
                        Kit.Draw(g, p.Label, Kit.Body, new Rectangle(0, y, lw, this.S(30)), Ui.Muted);
                        if (p.Tone is { } tone) Kit.Pill(g, this, p.Value, tone, w, y + this.S(15), rightAligned: true);
                        else Kit.Draw(g, p.Value, p.Strong ? Kit.Strong : Kit.Body, new Rectangle(lw, y, w - lw, this.S(30)), Ui.Ink, TextFormatFlags.Right);
                        y += this.S(30); break;
                    }
                case Para p:
                    {
                        var font = p.Strong ? Kit.Strong : Kit.Body; var h = Wrap(g, p.Text, font, w);
                        TextRenderer.DrawText(g, p.Text, font, new Rectangle(0, y, w, h), p.Muted ? Ui.Muted : Ui.Ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
                        y += h + this.S(8); break;
                    }
                case Step s:
                    {
                        var dot = this.S(10); var cx = this.S(6);
                        if (!s.Last) { using var line = new Pen(Ui.Line, this.S(2)); g.DrawLine(line, cx, y + this.S(14) + dot / 2, cx, y + this.S(40) + this.S(9)); }
                        using (var fill = new SolidBrush(Kit.Ink(s.Tone))) g.FillEllipse(fill, cx - dot / 2, y + this.S(9), dot, dot);
                        Kit.Draw(g, s.Title, Kit.Body, new Rectangle(this.S(22), y, w - this.S(22), this.S(26)), Ui.Ink);
                        Kit.Draw(g, Kit.Moment(s.At), Kit.Small, new Rectangle(this.S(22), y + this.S(20), w - this.S(22), this.S(18)), Ui.Muted);
                        y += this.S(40); break;
                    }
            }
        }
    }
}

/// <summary>
/// The one thing to do next on the order, with its button first and quieter ones after it; a line under the buttons says
/// what the last action did.
/// </summary>
internal sealed class NextStepCard : Panel
{
    private string kicker = "", title = "", text = "", meta = ""; private Tone tone = Tone.Accent;
    private readonly List<Button> buttons = [];
    internal Notice Notice { get; } = new("orderStepNotice");
    private static readonly Font TitleFont = new("Segoe UI Semibold", 14f);
    internal NextStepCard() { Name = "orderNextStep"; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping; Controls.Add(Notice); }
    internal string TitleText => title;
    internal string BodyText => text;
    internal IReadOnlyList<Button> Buttons => buttons;
    internal void Set(string kickerText, string heading, string body, Tone kind, string side, IEnumerable<Button> actions)
    {
        kicker = kickerText; title = heading; text = body; tone = kind; meta = side; AccessibleName = heading; AccessibleDescription = body;
        foreach (var b in buttons) { Controls.Remove(b); b.Dispose(); }
        buttons.Clear(); buttons.AddRange(actions); Controls.AddRange(buttons.ToArray()); Invalidate();
    }
    private int Inner => Width - this.S(28) - this.S(24);
    private int TextHeight(Graphics g, int width) => TextRenderer.MeasureText(g, text.Length == 0 ? " " : text, Kit.Body, new Size(Math.Max(40, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
    /// <summary>Places the buttons for this width and returns the card's height.</summary>
    internal int Place(int width)
    {
        using var g = CreateGraphics();
        var inner = width - this.S(28) - this.S(24); var left = this.S(28);
        var y = this.S(16) + this.S(22) + this.S(34) + (text.Length > 0 ? TextHeight(g, inner) + this.S(12) : 0);
        var x = left; var row = 0;
        foreach (var b in buttons)
        {
            var size = Kit.Fit(b); size.Height = this.S(40);
            if (x > left && x + size.Width > left + inner) { x = left; y += this.S(48); }
            b.SetBounds(x, y, size.Width, size.Height); x += size.Width + this.S(10); row = 1;
        }
        if (row > 0) y += this.S(48);
        var note = Notice.Text.Length > 0 ? Notice.Measure(inner) : 0;
        Notice.Visible = note > 0;
        if (note > 0) { Notice.SetBounds(left, y + this.S(2), inner, note); y += note + this.S(10); }
        return y + this.S(10);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics; using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) g.FillRectangle(outside, ClientRectangle);
        if (Width < 8 || Height < 8) return; g.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(box, this.S(10))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(Kit.Ink(tone) is var c && tone == Tone.Neutral ? Ui.Line : Color.FromArgb(110, c)); g.DrawPath(edge, path); }
        using (var bar = FieldPaint.Shape(new Rectangle(this.S(10), this.S(14), this.S(5), Height - this.S(28)), this.S(2))) { using var fill = new SolidBrush(Kit.Ink(tone)); g.FillPath(fill, bar); }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); var g = e.Graphics; var left = this.S(28); var inner = Inner;
        var metaWidth = meta.Length == 0 ? 0 : TextRenderer.MeasureText(g, meta, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(8);
        Kit.Draw(g, kicker.ToUpperInvariant(), Kit.SmallStrong, new Rectangle(left, this.S(16), inner - metaWidth, this.S(22)), Kit.Ink(tone));
        if (metaWidth > 0) Kit.Draw(g, meta, Kit.Small, new Rectangle(left + inner - metaWidth, this.S(16), metaWidth, this.S(22)), tone == Tone.Bad ? Ui.Danger : Ui.Muted, TextFormatFlags.Right);
        Kit.Draw(g, title, TitleFont, new Rectangle(left, this.S(38), inner, this.S(34)), Ui.Ink);
        if (text.Length > 0) TextRenderer.DrawText(g, text, Kit.Body, new Rectangle(left, this.S(74), inner, TextHeight(g, inner)), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
    }
}

/// <summary>
/// Asks before a step that cannot be taken back (hand over, cancel, collect) and sends it itself, so a refusal is shown
/// here and the person can read it before closing.
/// </summary>
internal sealed class StepConfirmForm : Form
{
    private readonly Label heading, body, emphasis, status;
    private readonly Button submit, cancel;
    private readonly Func<Task<string>> send;
    private bool submitting;
    internal string SubmissionStatus => status.Text;
    internal string Result { get; private set; } = "";
    internal StepConfirmForm(string title, string text, string strong, string action, bool danger, Func<Task<string>> run)
    {
        send = run; Name = "orderStepConfirm"; Text = title; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.Dpi;
        heading = Kit.Text(title, new Font("Segoe UI Semibold", 14f)); body = Kit.Text(text, Kit.Body, Ui.Muted); body.AutoEllipsis = false; body.TextAlign = ContentAlignment.TopLeft;
        emphasis = Kit.Text(strong, new Font("Segoe UI Semibold", 15f), danger ? Ui.Danger : Ui.Ink); emphasis.Visible = strong.Length > 0;
        status = Kit.Text("", Kit.Small, Ui.Danger); status.AutoEllipsis = false; status.TextAlign = ContentAlignment.TopLeft;
        submit = Ui.Button(action, async (_, _) => await SubmitAsync(), true); submit.Name = "submit";
        cancel = Ui.Button("Để sau", (_, _) => Close()); cancel.Name = "cancel";
        AcceptButton = submit; CancelButton = cancel;
        Controls.AddRange([heading, body, emphasis, status, submit, cancel]);
        ClientSize = new Size(560, 260);
        Load += (_, _) => Arrange(); Layout += (_, _) => Arrange();
        Shown += (_, _) => submit.Focus();
        FormClosing += (_, e) => { if (submitting) e.Cancel = true; };
        Ui.Prepare(this); BackColor = Ui.Surface;
    }
    private void Arrange()
    {
        if (heading is null) return;
        using var g = CreateGraphics(); var pad = this.S(26); var w = ClientSize.Width - pad * 2; var y = this.S(22);
        heading.SetBounds(pad, y, w, this.S(34)); y += this.S(40);
        var h = TextRenderer.MeasureText(g, body.Text, body.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height; body.SetBounds(pad, y, w, h + this.S(2)); y += h + this.S(10);
        if (emphasis.Visible) { emphasis.SetBounds(pad, y, w, this.S(32)); y += this.S(40); }
        var sh = status.Text.Length == 0 ? 0 : TextRenderer.MeasureText(g, status.Text, status.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(6);
        status.Visible = sh > 0; status.SetBounds(pad, y, w, sh); y += sh + this.S(8);
        var s1 = Kit.Fit(submit); var s2 = Kit.Fit(cancel); var x = ClientSize.Width - pad;
        submit.SetBounds(x - s1.Width, y, s1.Width, this.S(40)); x -= s1.Width + this.S(10);
        cancel.SetBounds(x - s2.Width, y + (this.S(40) - s2.Height) / 2, s2.Width, s2.Height);
        var want = y + this.S(40) + this.S(22);
        if (ClientSize.Height != want) ClientSize = new Size(ClientSize.Width, want);
    }
    private async Task SubmitAsync()
    {
        if (submitting) return; submitting = true; status.Text = ""; cancel.Enabled = false;
        using (Ui.Busy(submit, "Đang gửi…"))
        {
            try { Result = await send(); DialogResult = DialogResult.OK; submitting = false; Close(); return; }
            catch (Exception ex) { status.ForeColor = Ui.Danger; status.Text = Ui.Error(ex) + (ex is HttpRequestException or OperationCanceledException ? " Chưa xác định kết quả: đóng hộp này và bấm Làm mới trước khi thử lại." : ""); }
            finally { submitting = false; if (!IsDisposed) cancel.Enabled = true; }
        }
        PerformLayout();
    }
}
