using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>One order as the journal shows it. Fields the read did not send stay empty and are simply not drawn.</summary>
internal sealed record JournalOrder(string Id, JsonElement Source, string Code, string State, DateTimeOffset? Created, DateTimeOffset? Expires, DateTimeOffset? Delivered, string Method, string Total, bool AwaitingPayment = false)
{
    internal static JournalOrder From(JsonElement row) => new(Ui.Text(row, "id"), row, Ui.Text(row, "order_no"), Ui.Text(row, "order_status"),
        Kit.When(row, "created_at"), Kit.When(row, "expires_at"), Kit.When(row, "delivered_at"), Ui.Text(row, "payment_method"), Ui.Text(row, "total_vnd"), Ui.Text(row, "awaiting_payment") is "true" or "True");
    /// <summary>The calendar day in the shop's time zone (UTC+7), which is the day staff talk about.</summary>
    internal DateTime Day => Created is { } at ? at.ToOffset(TimeSpan.FromHours(7)).Date : DateTime.MinValue;
}

internal static class JournalText
{
    private static readonly string[] Weekdays = ["Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"];
    internal static DateTime Today => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
    internal static string Day(DateTime day)
    {
        if (day == DateTime.MinValue) return "Chưa rõ ngày đặt";
        var date = Weekdays[(int)day.DayOfWeek] + " " + day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return day == Today ? "Hôm nay · " + date : day == Today.AddDays(-1) ? "Hôm qua · " + date : date;
    }
    /// <summary>Where the order stands, in the words of the order pages, with the time left on a pending order's hold.</summary>
    internal static string State(JournalOrder o, bool withHold = true)
    {
        var text = Label(o);
        return withHold && Hold(o) is { Length: > 0 } hold ? text + " · " + hold : text;
    }
    /// <summary>The state in the short words of the state column ("Cần đối soát"); the panel beside gives the long form.</summary>
    internal static string Label(JournalOrder o) => o.State == "handed_off" && o.Delivered is not null ? "Đã giao" : o.State == "reconciliation" ? "Cần đối soát" : o.State == "pending" && o.AwaitingPayment ? "Chờ thanh toán" : OrderPreview.Label(o.State);
    /// <summary>How long a pending order still holds its goods; empty when the read did not say.</summary>
    internal static string Hold(JournalOrder o)
    {
        if (o.State != "pending" || o.Expires is not { } until) return "";
        var left = until - DateTimeOffset.UtcNow;
        return left <= TimeSpan.Zero ? "quá hạn giữ hàng" : left.TotalMinutes < 60 ? $"giữ hàng còn {Math.Max(1, (int)left.TotalMinutes)} phút" : left.TotalHours < 24 ? $"giữ hàng còn {(int)left.TotalHours} giờ" : $"giữ hàng tới {Kit.Moment(until)}";
    }
    internal static Tone StateTone(JournalOrder o) => o.State == "pending" && o.Expires is { } until && until <= DateTimeOffset.UtcNow ? Tone.Bad : OrderPreview.ToneOf(o.State);
    /// <summary>The four steps of an order and how far this one went: steps done, the step it waits at (-1 for none) and whether it left the flow.</summary>
    internal static (int Done, int Current, bool Left) Track(JournalOrder o) => o.State switch
    {
        "pending" or "reconciliation" => (0, 0, false),
        "confirmed" => (1, 1, false),
        "handed_off" => o.Delivered is null ? (2, 2, false) : (3, 3, false),
        "completed" => (4, -1, false),
        _ => (0, -1, true)
    };
    internal static readonly string[] Steps = ["Xác nhận", "Chuẩn bị", "Giao hàng", "Hoàn tất"];
}

/// <summary>
/// Orders as a journal (D61): one day under another, newest first, one line per order with its time, code, a small line of
/// the four steps (Xác nhận · Chuẩn bị · Giao hàng · Hoàn tất) filled as far as the order went, its state and its value.
/// Up and down move between orders (day headings are skipped), Enter opens one, a pending order has its own quick
/// approval on the line. The chosen order is kept across refills by its id.
/// </summary>
internal sealed class OrderJournal : Control
{
    private readonly SlimBar bar = new();
    private List<JournalOrder> orders = [];
    // Each entry is a day heading (Order = -1) or an order line.
    private readonly List<(int Top, int Height, int Order, DateTime Day, int Count)> entries = [];
    private readonly List<int> orderEntry = [];
    private int index = -1, hover = -1, hoverChip = -1, hoverTrack = -1, offset, codeNatural, stateNatural, totalNatural;
    private readonly ToolTip tip = new() { InitialDelay = 350, ReshowDelay = 100 };
    private bool money, approve;
    internal OrderJournal(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); };
    }
    internal event Action<JournalOrder>? Picked, Opened, Approve;
    internal bool ByMouse { get; private set; }
    /// <summary>While true the quick approvals are drawn greyed and do nothing (an approval is on its way).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Busy { get => busy; set { busy = value; Invalidate(); } }
    private bool busy;
    internal IReadOnlyList<JournalOrder> Orders => orders;
    internal int Index => index;
    internal JournalOrder? Current => index >= 0 && index < orders.Count ? orders[index] : null;
    internal string? SelectedKey => Current?.Id;
    /// <summary>The order after the chosen one, else the one before: where the work goes once the chosen order leaves the list.</summary>
    internal string? Neighbour => index < 0 ? null : index + 1 < orders.Count ? orders[index + 1].Id : index > 0 ? orders[index - 1].Id : null;
    internal int DayCount => entries.Count(e => e.Order < 0);

    private int Pad => this.S(6);
    private int RowHeight => this.S(46);
    /// <summary>A pending order the viewer may approve takes a second line: the quick approval and how long the goods are held.</summary>
    private int ActionHeight => this.S(36);
    private int HeadHeight => this.S(36);
    private int ContentHeight => entries.Count == 0 ? 0 : entries[^1].Top + entries[^1].Height + Pad;

    internal void Fill(IReadOnlyList<JournalOrder> items, bool showMoney, bool canApprove, string? keep = null)
    {
        var key = keep ?? Current?.Id;
        money = showMoney; approve = canApprove;
        orders = items.ToList();
        entries.Clear(); orderEntry.Clear();
        var y = Pad;
        foreach (var day in orders.Select((o, i) => (o, i)).GroupBy(x => x.o.Day))
        {
            var count = day.Count();
            entries.Add((y, HeadHeight, -1, day.Key, count)); y += HeadHeight;
            foreach (var (o, i) in day) { var h = RowHeight + (CanApprove(o) ? ActionHeight : 0); orderEntry.Add(entries.Count); entries.Add((y, h, i, day.Key, 0)); y += h; }
        }
        using (var g = CreateGraphics())
        {
            codeNatural = orders.Select(o => Measure(g, o.Code, Kit.Strong)).DefaultIfEmpty(0).Max();
            stateNatural = orders.Select(o => Measure(g, JournalText.Label(o), Kit.SmallStrong)).DefaultIfEmpty(0).Max();
            totalNatural = orders.Select(o => o.Total.Length > 0 ? Measure(g, Ui.Money(o.Total), Kit.Strong) : 0).DefaultIfEmpty(0).Max();
        }
        index = key is null ? -1 : orders.FindIndex(o => o.Id == key);
        if (index < 0 && orders.Count > 0) index = 0;
        Clamp(); Reveal(); Describe(); Invalidate();
    }
    /// <summary>Chooses an order by id; false when the journal does not hold it.</summary>
    internal bool SelectKey(string key, bool notify = false)
    {
        ByMouse = false;
        var i = orders.FindIndex(o => o.Id == key);
        if (i < 0) return false;
        Choose(i, notify);
        return true;
    }
    private void Choose(int i, bool notify = true)
    {
        if (orders.Count == 0) return;
        var before = index;
        index = Math.Clamp(i, 0, orders.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify && (before != index || ByMouse) && Current is { } o) Picked?.Invoke(o);
    }
    private void Clamp()
    {
        offset = Math.Clamp(offset, 0, Math.Max(0, ContentHeight - Height));
        bar.SetBounds(Width - this.S(10), 0, this.S(10), Height);
        bar.Set(ContentHeight, Height, offset);
    }
    private void Reveal()
    {
        if (Current is null || Height <= 0) return;
        var place = RowBounds(index);
        // The day heading stays pinned on top, so a line just under it still counts as hidden.
        if (place.Top < HeadHeight) offset += place.Top - HeadHeight;
        else if (place.Bottom > Height) offset += place.Bottom - Height + Pad;
        Clamp();
    }
    private void Describe() => AccessibleDescription = Current is { } o
        ? string.Join(", ", new[] { o.Code, JournalText.State(o), "đặt " + Kit.Moment(o.Created), money && o.Total.Length > 0 ? Ui.Money(o.Total) : "", money && o.Method.Length > 0 ? OrderPreview.Payment(o.Method) : "" }.Where(x => x.Length > 0))
          + $". Đơn {index + 1} trên {orders.Count}." + (CanApprove(o) ? $" Có nút {ChipLabel(o)}." : "")
        : "Không có đơn";

    // ------------------------------------------------------------------ geometry, shared by painting and the checks
    private static int Measure(Graphics g, string text, Font font) => text.Length == 0 ? 0 : TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    internal Rectangle RowBounds(int order) { var e = entries[orderEntry[order]]; return new Rectangle(Pad, e.Top - offset, Math.Max(10, Width - Pad * 2 - (bar.Visible ? this.S(8) : 0)), e.Height); }
    // Only where approval can work (D145): a pending order not past its hold whose prepaid money has arrived, or a bank
    // transfer the shop confirms on receipt, which records the money and approves in one step.
    private bool CanApprove(JournalOrder o) => approve && o.State == "pending" && (!o.AwaitingPayment || o.Method == "banking") && !(o.Expires is { } until && until <= DateTimeOffset.UtcNow);
    internal const string ChipText = "Duyệt";
    internal const string CollectChipText = "Nhận tiền & duyệt";
    internal static string ChipLabel(JournalOrder o) => o.AwaitingPayment ? CollectChipText : ChipText;
    /// <summary>The approve button of a line, as wide as its own words.</summary>
    internal Rectangle ChipBounds(int order)
    {
        var area = Parts(RowBounds(order)).Chip;
        return area with { Width = Math.Min(area.Width, TextRenderer.MeasureText(ChipLabel(orders[order]), Kit.SmallStrong).Width + this.S(24)) };
    }
    /// <summary>
    /// Where each part of a line goes for this width. The time, code, steps and state always show, the code whole while
    /// it fits; then the value and the payment method while there is room, else the panel beside gives them. The quick
    /// approval sits on its own second line, under the code.
    /// </summary>
    internal (Rectangle Time, Rectangle Code, Rectangle Track, Rectangle State, Rectangle Chip, Rectangle Method, Rectangle Total) Parts(Rectangle row)
    {
        var inner = Rectangle.FromLTRB(row.Left + this.S(14), row.Top, row.Right - this.S(12), row.Top + RowHeight);
        var gap = this.S(10);
        int time = this.S(40), track = this.S(60), codeLeast = this.S(124), method = this.S(112);
        // The value column is as wide as the longest value listed, so a wide order code does not push every value off.
        var total = Math.Clamp(totalNatural + this.S(6), this.S(72), this.S(116));
        // The state keeps the width of the longest state on screen, so no state is ever cut for a value.
        var stateLeast = Math.Clamp(stateNatural + this.S(4), this.S(72), this.S(150));
        var room = inner.Width - (time + gap + codeLeast + gap + track + gap + stateLeast);
        var codeWant = Math.Max(codeLeast, codeNatural + this.S(4));
        var code = codeLeast + Math.Clamp(room, 0, codeWant - codeLeast); room -= code - codeLeast;
        var withTotal = money && room >= total + gap; if (withTotal) room -= total + gap;
        var withMethod = money && room >= method + gap + this.S(40); if (withMethod) room -= method + gap;
        var x = inner.Left;
        var a = new Rectangle(x, inner.Top, time, inner.Height); x += time + gap;
        var b = new Rectangle(x, inner.Top, code, inner.Height); x += code + gap;
        var c = new Rectangle(x, inner.Top, track, inner.Height); x += track + gap;
        var right = inner.Right;
        var t = withTotal ? new Rectangle(right - total, inner.Top, total, inner.Height) : Rectangle.Empty; if (withTotal) right -= total + gap;
        var m = withMethod ? new Rectangle(right - method, inner.Top, method, inner.Height) : Rectangle.Empty; if (withMethod) right -= method + gap;
        var d = new Rectangle(x, inner.Top, Math.Max(this.S(40), right - x), inner.Height);
        var chip = TextRenderer.MeasureText(CollectChipText, Kit.SmallStrong).Width + this.S(24);
        var h = approve ? new Rectangle(b.Left, inner.Bottom - this.S(6), chip, this.S(30)) : Rectangle.Empty;
        return (a, b, c, d, h, m, t);
    }
    /// <summary>What on a line would not show whole: empty when the time, code, state and value of the order all fit.</summary>
    internal IReadOnlyList<string> Clipped(int order)
    {
        using var g = CreateGraphics();
        var o = orders[order]; var p = Parts(RowBounds(order)); var cut = new List<string>();
        var code = Kit.TrimCode(g, o.Code, Kit.Strong, p.Code.Width);
        if (Measure(g, code, Kit.Strong) > p.Code.Width) cut.Add("code");
        if (Measure(g, Kit.Moment(o.Created)[..5], Kit.Small) > p.Time.Width) cut.Add("time");
        if (Measure(g, JournalText.Label(o), Kit.SmallStrong) > p.State.Width) cut.Add("state");
        if (p.Total.Width > 0 && Measure(g, Ui.Money(o.Total), Kit.Strong) > p.Total.Width) cut.Add("total");
        if (CanApprove(o) && ChipBounds(order).Right > RowBounds(order).Right - this.S(12)) cut.Add("chip");
        return cut;
    }
    private int At(Point p) { for (var i = 0; i < orders.Count; i++) if (RowBounds(i).Contains(p)) return i; return -1; }

    // ------------------------------------------------------------------ input
    protected override void OnResize(EventArgs e) { base.OnResize(e); Clamp(); Reveal(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var page = Math.Max(1, Height / Math.Max(1, RowHeight) - 1);
        ByMouse = false;
        switch (e.KeyCode)
        {
            case Keys.Up: Choose(index - 1); break;
            case Keys.Down: Choose(index + 1); break;
            case Keys.Home: Choose(0); break;
            case Keys.End: Choose(orders.Count - 1); break;
            case Keys.PageUp: Choose(index - page); break;
            case Keys.PageDown: Choose(index + page); break;
            case Keys.Enter: if (Current is { } o) Opened?.Invoke(o); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        var i = At(e.Location);
        if (i < 0 || e.Button != MouseButtons.Left) return;
        ByMouse = true;
        if (CanApprove(orders[i]) && ChipBounds(i).Contains(e.Location))
        {
            Choose(i);
            if (!busy) Approve?.Invoke(orders[i]);
            return;
        }
        if (e.Clicks == 2 && i == index && Current is { } o) { Opened?.Invoke(o); return; }
        Choose(i);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = At(e.Location);
        var chip = i >= 0 && CanApprove(orders[i]) && ChipBounds(i).Contains(e.Location) ? i : -1;
        var track = i >= 0 && Parts(RowBounds(i)).Track.Contains(e.Location) ? i : -1;
        if (track != hoverTrack) { hoverTrack = track; tip.SetToolTip(this, track >= 0 ? Steps(orders[track]) : ""); }
        if (i == hover && chip == hoverChip) return;
        hover = i; hoverChip = chip; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = hoverChip = hoverTrack = -1; tip.SetToolTip(this, ""); Invalidate(); }
    /// <summary>The steps in words, as the small line draws them.</summary>
    internal static string Steps(JournalOrder o)
    {
        var (done, current, left) = JournalText.Track(o);
        if (left) return "Đơn đã dừng trước khi hoàn tất: " + OrderPreview.Label(o.State).ToLowerInvariant();
        return string.Join(" → ", JournalText.Steps.Select((name, s) => s < done && s != current ? name + " ✓" : s == current ? name + " (đang ở đây)" : name));
    }
    protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (ContentHeight <= Height) return;
        offset -= Math.Sign(e.Delta) * this.S(92); Clamp(); Invalidate();
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ------------------------------------------------------------------ painting
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        foreach (var entry in entries)
        {
            var top = entry.Top - offset;
            if (top + entry.Height < 0 || top > Height) continue;
            if (entry.Order < 0) PaintDay(g, entry.Day, entry.Count, top);
            else PaintOrder(g, entry.Order);
        }
        // The day of the first line in view stays on top, so a long day never loses its date.
        var first = entries.FirstOrDefault(x => x.Top - offset + x.Height > HeadHeight);
        if (first.Height > 0 && offset > 0 && entries.FirstOrDefault(x => x.Order < 0 && x.Day == first.Day) is { Height: > 0 } head && head.Top - offset < 0)
        {
            var next = entries.FirstOrDefault(x => x.Order < 0 && x.Top > head.Top);
            var y = next.Height > 0 ? Math.Min(0, next.Top - offset - HeadHeight) : 0;
            using (var white = new SolidBrush(Ui.Surface)) g.FillRectangle(white, 0, y, Width - (bar.Visible ? this.S(10) : 0), HeadHeight);
            PaintDay(g, head.Day, head.Count, y);
            using var line = new Pen(Ui.Line); g.DrawLine(line, Pad, y + HeadHeight - 1, Width - Pad - (bar.Visible ? this.S(10) : 0), y + HeadHeight - 1);
        }
    }
    private void PaintDay(Graphics g, DateTime day, int count, int top)
    {
        var left = Pad + this.S(14); var right = Width - Pad - this.S(12) - (bar.Visible ? this.S(8) : 0);
        var text = JournalText.Day(day); var tally = Kit.N(count) + " đơn";
        var w = Measure(g, text, Kit.SmallStrong); var t = Measure(g, tally, Kit.Small);
        var band = new Rectangle(left, top + this.S(8), right - left, HeadHeight - this.S(8));
        Kit.Draw(g, text, Kit.SmallStrong, new Rectangle(band.Left, band.Top, Math.Min(w, band.Width - t - this.S(12)), band.Height), day == JournalText.Today ? Ui.Primary : Ui.Ink);
        Kit.Draw(g, tally, Kit.Small, new Rectangle(band.Right - t, band.Top, t, band.Height), Ui.Muted, TextFormatFlags.Right);
        var from = band.Left + w + this.S(10); var to = band.Right - t - this.S(10);
        if (to - from > this.S(16)) { using var rule = new Pen(Ui.Line); var y = band.Top + band.Height / 2; g.DrawLine(rule, from, y, to, y); }
    }
    private void PaintOrder(Graphics g, int i)
    {
        var o = orders[i]; var row = RowBounds(i); var chosen = i == index; var hovered = i == hover;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (chosen || hovered)
        {
            using var path = FieldPaint.Shape(Rectangle.Inflate(row, 0, -this.S(2)), this.S(7));
            using var fill = new SolidBrush(chosen ? Ui.Soft : Ui.Paper); g.FillPath(fill, path);
            if (chosen && Focused && ShowFocusCues) { using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
        }
        if (chosen) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, row.Left + 1, row.Top + this.S(10), this.S(3), row.Height - this.S(20)); }
        else { using var rule = new Pen(Ui.Line); g.DrawLine(rule, row.Left + this.S(14), row.Bottom - 1, row.Right - this.S(12), row.Bottom - 1); }
        var p = Parts(row);
        var muted = o.State is "cancelled" or "expired";
        Kit.Draw(g, o.Created is { } at ? at.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm", CultureInfo.InvariantCulture) : "—", Kit.Small, p.Time, Ui.Muted);
        Kit.Draw(g, Kit.TrimCode(g, o.Code, Kit.Strong, p.Code.Width), Kit.Strong, p.Code, muted ? Ui.Muted : Ui.Ink);
        PaintTrack(g, o, p.Track);
        var tone = JournalText.StateTone(o);
        var second = CanApprove(o);
        Kit.Draw(g, JournalText.State(o, !second), Kit.SmallStrong, p.State, muted ? Ui.Muted : Kit.Ink(tone));
        if (p.Method.Width > 0) Kit.Draw(g, o.Method.Length > 0 ? OrderPreview.Payment(o.Method) : "", Kit.Small, p.Method, Ui.Muted, TextFormatFlags.Right);
        if (p.Total.Width > 0) Kit.Draw(g, o.Total.Length > 0 ? Ui.Money(o.Total) : "", Kit.Strong, p.Total, muted ? Ui.Muted : Ui.Ink, TextFormatFlags.Right);
        if (second)
        {
            var chip = ChipBounds(i);
            PaintChip(g, chip, ChipLabel(o), i == hoverChip);
            var hold = JournalText.Hold(o);
            if (hold.Length > 0) Kit.Draw(g, hold, Kit.Small, Rectangle.FromLTRB(chip.Right + this.S(12), p.Chip.Top, row.Right - this.S(12), p.Chip.Bottom), tone == Tone.Bad ? Ui.Danger : Ui.Muted);
        }
        g.SmoothingMode = SmoothingMode.Default;
    }
    /// <summary>The four steps as dots on a line: filled up to where the order is, a ring where it waits, grey when it left the flow.</summary>
    private void PaintTrack(Graphics g, JournalOrder o, Rectangle area)
    {
        var (done, current, left) = JournalText.Track(o);
        var ink = left ? ColorTranslator.FromHtml("#B9B9BE") : o.State == "completed" ? Ui.Success : o.State == "reconciliation" ? Ui.Danger : Ui.Primary;
        var d = this.S(9); var step = (area.Width - d) / 3f; var y = area.Top + area.Height / 2;
        var future = ColorTranslator.FromHtml("#C4C4CA");
        using var grey = new Pen(future, this.S(2)); using var full = new Pen(ink, this.S(2));
        if (left) grey.DashPattern = [2f, 2f];
        for (var s = 1; s < 4; s++) g.DrawLine(s < done || s == current ? full : grey, area.Left + d / 2f + step * (s - 1), y, area.Left + d / 2f + step * s, y);
        for (var s = 0; s < 4; s++)
        {
            var c = new RectangleF(area.Left + step * s, y - d / 2f, d, d);
            if (s < done) { using var fill = new SolidBrush(ink); g.FillEllipse(fill, c); }
            else if (s == current) { var r = RectangleF.Inflate(c, this.S(1.5f), this.S(1.5f)); using var fill = new SolidBrush(Ui.Surface); g.FillEllipse(fill, r); using var ring = new Pen(ink, this.S(2.2f)); g.DrawEllipse(ring, r); }
            else { using var fill = new SolidBrush(left ? Ui.Surface : future); g.FillEllipse(fill, c); if (left) { using var edge = new Pen(ink, 1.2f); g.DrawEllipse(edge, c); } }
        }
    }
    private void PaintChip(Graphics g, Rectangle area, string label, bool hot)
    {
        using var path = FieldPaint.Shape(area, this.S(6));
        using var fill = new SolidBrush(busy ? Ui.Paper : hot ? Ui.Primary : Ui.Surface); g.FillPath(fill, path);
        using var edge = new Pen(busy ? Ui.Line : Ui.Primary, 1.2f); g.DrawPath(edge, path);
        Kit.Draw(g, label, Kit.SmallStrong, area, busy ? Ui.Muted : hot ? Color.White : Ui.Primary, TextFormatFlags.HorizontalCenter);
    }
}

/// <summary>
/// The states of an order as a column beside the journal (D61), each with how many orders are in it now; "Gần đây" is the
/// 200 newest. Up and down change the state. On a narrow page the column folds into one button that opens the same list.
/// </summary>
internal sealed class OrderStates : Control
{
    internal sealed record Item(string Key, string Title, Tone Tone, bool Divider = false, string Short = "");
    private List<Item> items = [];
    private Dictionary<string, int?> counts = [];
    private string? selected = "";
    private int hover = -1;
    private bool collapsed;
    private readonly ContextMenuStrip menu = new() { ShowImageMargin = false, Font = Kit.Body };
    private readonly string unit;
    /// <param name="label">What the column is called aloud; <paramref name="unit"/> is what its figures count (module 23 reuses it for lines of business).</param>
    internal OrderStates(string name, string label = "Trạng thái đơn", string unit = "đơn")
    {
        Name = name; AccessibleName = label; this.unit = unit; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Paper;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }
    internal event Action<string>? Changed;
    internal IReadOnlyList<Item> Items => items;
    /// <summary>The state shown, "" for the newest orders, null while a code search shows orders of every state.</summary>
    internal string? Selected => selected;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Collapsed { get => collapsed; set { if (collapsed == value) return; collapsed = value; Invalidate(); } }
    internal int? Count(string key) => counts.GetValueOrDefault(key);
    internal void Set(IReadOnlyList<Item> list) { items = list.ToList(); Invalidate(); }
    internal void SetCounts(Dictionary<string, int?> values) { counts = values; Describe(); Invalidate(); }
    internal void Select(string? key) { selected = key; Describe(); Invalidate(); }
    private void Describe()
    {
        var current = items.FirstOrDefault(x => x.Key == selected);
        AccessibleDescription = current is null ? "Đang tra mã đơn trong mọi trạng thái" : current.Title + " " + Figure(current.Key) + " " + unit;
    }
    private string Figure(string key) => counts.GetValueOrDefault(key) is { } n ? Kit.N(n) : "—";
    private int ItemHeight => this.S(40);
    internal Rectangle ItemBounds(int i)
    {
        var y = this.S(2);
        for (var k = 0; k < i; k++) y += ItemHeight + (items[k + 1].Divider ? this.S(17) : 0);
        if (items[i].Divider) y += this.S(17);
        return new Rectangle(0, y, Width - 1, ItemHeight);
    }
    internal int PreferredHeight => items.Count == 0 ? 0 : ItemBounds(items.Count - 1).Bottom + this.S(4);
    /// <summary>
    /// Width the collapsed button needs for its label. Measured on this control's own device: the screen's default device
    /// can be at 96 DPI while the window is drawn at 120 (125%), which made the label short by a quarter and cut it.
    /// </summary>
    internal int CollapsedWidth
    {
        get
        {
            var text = Label(items.FirstOrDefault(x => x.Key == selected));
            if (!IsHandleCreated) return TextRenderer.MeasureText(text, Kit.Strong).Width + this.S(48);
            using var g = CreateGraphics();
            return TextRenderer.MeasureText(g, text, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(48);
        }
    }
    private string Label(Item? current) => current is null ? "Mọi trạng thái" : current.Title + " · " + Figure(current.Key);
    private void Pick(int i) { if (i < 0 || i >= items.Count) return; var key = items[i].Key; if (key == selected) return; selected = key; Describe(); Invalidate(); Changed?.Invoke(key); }
    private int At(Point p) { if (collapsed) return -1; for (var i = 0; i < items.Count; i++) if (ItemBounds(i).Contains(p)) return i; return -1; }
    private void OpenMenu()
    {
        menu.Items.Clear();
        foreach (var item in items)
        {
            if (item.Divider) menu.Items.Add(new ToolStripSeparator());
            var entry = new ToolStripMenuItem(item.Title + "   " + Figure(item.Key)) { Checked = item.Key == selected, Tag = item.Key };
            entry.Click += (_, _) => Pick(items.FindIndex(x => x.Key == (string)entry.Tag!));
            menu.Items.Add(entry);
        }
        menu.Show(this, new Point(0, Height));
    }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.Enter or Keys.Space || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var at = items.FindIndex(x => x.Key == selected);
        switch (e.KeyCode)
        {
            case Keys.Up: Pick(Math.Max(0, at - 1)); break;
            case Keys.Down: Pick(Math.Min(items.Count - 1, at + 1)); break;
            case Keys.Home: Pick(0); break;
            case Keys.End: Pick(items.Count - 1); break;
            case Keys.Enter or Keys.Space: if (collapsed) OpenMenu(); else return; break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (collapsed) { OpenMenu(); return; } Pick(At(e.Location)); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = At(e.Location); if (i == hover) return; hover = i; Cursor = i >= 0 || collapsed ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (collapsed)
        {
            var box = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = FieldPaint.Shape(box, this.S(8))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(Focused ? Ui.Focus : Ui.ControlBorder, Focused ? 2 : 1); g.DrawPath(edge, path); }
            Kit.Draw(g, Label(items.FirstOrDefault(x => x.Key == selected)), Kit.Strong, Rectangle.FromLTRB(this.S(14), 0, Width - this.S(32), Height), Ui.Ink);
            using var pen = new Pen(Ui.Muted, 1.6f * DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var cx = Width - this.S(18); var cy = Height / 2; var a = this.S(4);
            g.DrawLines(pen, [new Point(cx - a, cy - a / 2), new Point(cx, cy + a / 2), new Point(cx + a, cy - a / 2)]);
            return;
        }
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i]; var area = ItemBounds(i); var on = item.Key == selected;
            if (item.Divider) { using var rule = new Pen(Ui.Line); g.DrawLine(rule, this.S(12), area.Top - this.S(9), Width - this.S(12), area.Top - this.S(9)); }
            if (on || i == hover)
            {
                using var path = FieldPaint.Shape(area, this.S(8));
                using var fill = new SolidBrush(on ? Ui.Soft : ColorTranslator.FromHtml("#EDEDEF")); g.FillPath(fill, path);
                if (on && Focused && ShowFocusCues) { using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
            }
            if (on) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, area.Left + 1, area.Top + this.S(9), this.S(3), area.Height - this.S(18)); }
            var dot = this.S(8); var cy = area.Top + area.Height / 2;
            var mark = new Rectangle(area.Left + this.S(14), cy - dot / 2, dot, dot);
            if (item.Key.Length > 0) { using var fill = new SolidBrush(item.Key is "cancelled" or "expired" ? ColorTranslator.FromHtml("#B9B9BE") : Kit.Ink(item.Tone)); g.FillEllipse(fill, mark); }
            else { using var ring = new Pen(on ? Ui.Primary : Ui.Muted, 1.6f * DeviceDpi / 96f); g.DrawEllipse(ring, Rectangle.Inflate(mark, this.S(1), this.S(1))); }
            var figure = Figure(item.Key); var fw = TextRenderer.MeasureText(g, figure, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width;
            var textLeft = area.Left + this.S(30);
            var font = on ? Kit.Strong : Kit.Body; var room = area.Right - fw - this.S(18) - textLeft;
            var title = item.Short.Length > 0 && TextRenderer.MeasureText(g, item.Title, font, Size.Empty, TextFormatFlags.NoPrefix).Width > room ? item.Short : item.Title;
            Kit.Draw(g, title, font, Rectangle.FromLTRB(textLeft, area.Top, area.Right - fw - this.S(18), area.Bottom), on ? Ui.Primary : Ui.Ink);
            Kit.Draw(g, figure, Kit.SmallStrong, Rectangle.FromLTRB(area.Right - fw - this.S(12), area.Top, area.Right - this.S(12), area.Bottom), on ? Ui.Primary : Ui.Muted, TextFormatFlags.Right);
        }
    }
    protected override void Dispose(bool disposing) { if (disposing) menu.Dispose(); base.Dispose(disposing); }
}
