using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>
/// One line of a card: the name, how many were ordered and came in, and the words at its end. <paramref name="Lead"/>
/// replaces "đặt N" (empty for none) and <paramref name="Fill"/> the blue of what came in, for a card that compares
/// two figures on one scale instead (Kiểm kê: the book and the count).
/// </summary>
internal sealed record ProgressLine(string Name, int Ordered, int Received, string End, Color EndInk, bool Bar, string? Lead = null, Color? Fill = null);

/// <summary>One purchase order on the board: code and state, who or what and how long, then its first lines.</summary>
/// <remarks><paramref name="MoreIsNote"/>: the last line is free text (a reason, a note) that may end in an ellipsis.</remarks>
internal sealed record ProgressCard(string Key, object Source, string Title, string Pill, Tone PillTone, string Corner, string Sub, string CornerSub, IReadOnlyList<ProgressLine> Lines, string More, bool MoreIsNote = false);

internal static class ProgressPaint
{
    /// <summary>What came in. The blue of money already paid back in Hoàn tiền, so "done" reads alike on both pages.</summary>
    internal static Color Received => LedgerPaint.Refunded;
}

/// <summary>
/// Purchase orders as cards, one under another (D46). Each card shows its first lines with a bar from nothing to what
/// was ordered, filled as far as the warehouse has received, so an order nearly in reads apart from one not started.
/// Up and down move between cards, Enter opens one; the chosen card is kept across refills by its key.
/// </summary>
internal sealed class ProgressBoard : Control
{
    /// <summary>Lines a card shows; the rest are counted on a last line.</summary>
    internal const int ShownLines = 3;
    private List<ProgressCard> cards = [];
    private readonly SlimBar bar = new();
    private int index = -1, hover = -1, offset;
    private List<int> tops = [];
    private int endRoom, orderedRoom, nameRoom;
    internal ProgressBoard(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); };
    }
    /// <summary>Raised when a card is chosen by key, arrow or click (not when a refill keeps the same one).</summary>
    internal event Action<object>? Picked;
    internal event Action<object>? Opened;
    /// <summary>True when the last choice came from the mouse; a narrow page opens the order only then, as its list did.</summary>
    internal bool ByMouse { get; private set; }
    internal IReadOnlyList<ProgressCard> Cards => cards;
    internal int Index => index;
    internal ProgressCard? Current => index >= 0 && index < cards.Count ? cards[index] : null;
    internal string? SelectedKey => Current?.Key;
    internal object? SelectedSource => Current?.Source;
    /// <summary>The card after the chosen one, else the one before: where the work goes once the chosen order leaves.</summary>
    internal string? Neighbour => index < 0 ? null : index + 1 < cards.Count ? cards[index + 1].Key : index > 0 ? cards[index - 1].Key : null;

    private int Pad => this.S(8);
    private int Gap => this.S(8);
    private int Head => this.S(24);
    private int SubRow => this.S(20);
    private int LineRow => this.S(26);
    private int MoreRow => this.S(21);
    internal int CardHeight(ProgressCard c) => this.S(10) + Head + SubRow + (c.Lines.Count > 0 ? this.S(6) + c.Lines.Count * LineRow : 0) + (c.More.Length > 0 ? MoreRow : 0) + this.S(10);
    private int ContentHeight => cards.Count == 0 ? 0 : Pad * 2 + cards.Sum(CardHeight) + (cards.Count - 1) * Gap;
    internal Rectangle CardBounds(int i) => new(Pad, tops[i] - offset, Math.Max(10, Width - Pad * 2 - (bar.Visible ? this.S(8) : 0)), CardHeight(cards[i]));

    internal void Fill(IReadOnlyList<ProgressCard> items, string? keep = null)
    {
        var key = keep ?? Current?.Key;
        cards = items.ToList();
        tops = [];
        var y = Pad;
        foreach (var c in cards) { tops.Add(y); y += CardHeight(c) + Gap; }
        // One column for the counts and one for the words at the end, as wide as the widest card needs, so the bars line up.
        orderedRoom = cards.SelectMany(c => c.Lines).Select(l => Measure(Ordered(l), Kit.Small)).DefaultIfEmpty(0).Max();
        endRoom = cards.SelectMany(c => c.Lines).Select(l => Measure(l.End, Kit.SmallStrong)).DefaultIfEmpty(0).Max();
        // Short names ("Sổ", "Đếm") leave the rest of the line to the bars.
        nameRoom = cards.SelectMany(c => c.Lines).Select(l => Measure(l.Name, Kit.Small)).DefaultIfEmpty(0).Max();
        index = key is null ? -1 : cards.FindIndex(c => c.Key == key);
        if (index < 0 && cards.Count > 0) index = 0;
        Clamp(); Reveal(); Describe(); Invalidate();
    }
    /// <summary>Chooses a card by key; false when the board does not hold it.</summary>
    internal bool SelectKey(string key, bool notify = false)
    {
        ByMouse = false;
        var i = cards.FindIndex(c => c.Key == key);
        if (i < 0) return false;
        Choose(i, notify);
        return true;
    }
    /// <summary>Chooses the card at <paramref name="i"/> the way a click does (for a narrow page: it opens the order).</summary>
    internal void ClickCard(int i) { ByMouse = true; Choose(i); }
    private void Choose(int i, bool notify = true)
    {
        if (cards.Count == 0) return;
        var before = index;
        index = Math.Clamp(i, 0, cards.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify && (before != index || ByMouse) && Current is { } c) Picked?.Invoke(c.Source);
    }
    private void Clamp()
    {
        offset = Math.Clamp(offset, 0, Math.Max(0, ContentHeight - Height));
        if (bar is null) return;
        bar.SetBounds(Width - this.S(10), 0, this.S(10), Height);
        bar.Set(ContentHeight, Height, offset);
    }
    private void Reveal()
    {
        if (Current is null || Height <= 0) return;
        var place = CardBounds(index);
        if (place.Top < 0) offset += place.Top - Pad;
        else if (place.Bottom > Height) offset += place.Bottom - Height + Pad;
        Clamp();
    }
    private void Describe() => AccessibleDescription = Current is { } c
        ? string.Join(", ", new[] { c.Title, c.Pill, c.Sub, c.Corner, c.CornerSub }.Where(x => x.Length > 0)) + ". "
          + string.Join(". ", c.Lines.Select(l => string.Join(", ", new[] { l.Name, Ordered(l), l.End }.Where(x => x.Length > 0)))) + (c.More.Length > 0 ? ". " + c.More : "")
          + $". Phiếu {index + 1} trên {cards.Count}."
        : "Không có phiếu";
    private int At(Point p) { for (var i = 0; i < cards.Count; i++) if (CardBounds(i).Contains(p)) return i; return -1; }

    // ------------------------------------------------------------------ geometry, shared by painting and the checks
    private static int Measure(string text, Font font) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    private static string Ordered(ProgressLine l) => l.Lead ?? "đặt " + Kit.N(l.Ordered);
    private Rectangle Inner(Rectangle area) => Rectangle.FromLTRB(area.Left + this.S(16), area.Top + this.S(10), area.Right - this.S(14), area.Bottom - this.S(10));
    /// <summary>Where each part of a line goes: name, count, bar (empty when the line has none) and the words at the end.</summary>
    internal (Rectangle Name, Rectangle Count, Rectangle Bar, Rectangle End) LineParts(Rectangle inner, int y, ProgressLine line, bool bars)
    {
        var gap = this.S(12);
        var end = Math.Min(endRoom, inner.Width * 3 / 10);
        var count = orderedRoom;
        // No count column, and no gap for it, when no line has one.
        var countGap = count > 0 ? gap : 0;
        var rest = Math.Max(0, inner.Width - end - count - countGap - gap * (bars ? 2 : 1));
        var name = bars ? Math.Min(Math.Clamp(rest * 45 / 100, Math.Min(rest, this.S(96)), this.S(300)), Math.Max(nameRoom + this.S(4), this.S(24))) : rest;
        var x = inner.Left;
        var a = new Rectangle(x, y, name, LineRow); x += name + gap;
        var b = new Rectangle(x, y, count, LineRow); x += count + countGap;
        var c = bars ? new Rectangle(x, y + (LineRow - this.S(8)) / 2, Math.Max(0, inner.Right - end - gap - x), this.S(8)) : Rectangle.Empty;
        var d = new Rectangle(inner.Right - end, y, end, LineRow);
        return (a, b, c, d);
    }
    /// <summary>How long the received part of a line's bar is, and the whole bar.</summary>
    internal (int Filled, int Room) BarOf(int card, int line)
    {
        var c = cards[card];
        var inner = Inner(CardBounds(card));
        var l = c.Lines[line];
        var room = LineParts(inner, 0, l, c.Lines.Any(x => x.Bar)).Bar.Width;
        if (!l.Bar || l.Ordered <= 0) return (0, room);
        var got = Math.Min(l.Received, l.Ordered);
        var filled = got <= 0 ? 0 : Math.Max(this.S(3), (int)Math.Round(room * (double)got / l.Ordered));
        return (Math.Min(filled, room), room);
    }
    /// <summary>The parts of a card that would not show whole: empty when every code, state, count and figure fits.</summary>
    internal IReadOnlyList<string> Clipped(int card)
    {
        var c = cards[card];
        var inner = Inner(CardBounds(card));
        var cut = new List<string>();
        var corner = Measure(c.Corner, Kit.Small);
        var pill = c.Pill.Length == 0 ? 0 : Measure(c.Pill, Kit.SmallStrong) + this.S(16);
        if (Measure(c.Title, Kit.Strong) + this.S(10) + pill + this.S(8) + corner > inner.Width) cut.Add("head");
        if (Measure(c.Sub, Kit.Small) + this.S(8) + Measure(c.CornerSub, Kit.Small) > inner.Width) cut.Add("sub");
        var bars = c.Lines.Any(x => x.Bar);
        foreach (var l in c.Lines)
        {
            var parts = LineParts(inner, 0, l, bars);
            if (Measure(l.End, Kit.SmallStrong) > parts.End.Width) cut.Add("end " + l.Name);
            if (Measure(Ordered(l), Kit.Small) > parts.Count.Width) cut.Add("count " + l.Name);
            if (bars && parts.Bar.Width < this.S(48)) cut.Add("bar " + l.Name);
            if (parts.Name.Width < Math.Min(this.S(72), Measure(l.Name, Kit.Small))) cut.Add("name " + l.Name);
        }
        if (!c.MoreIsNote && Measure(c.More, Kit.Small) > inner.Width) cut.Add("more");
        return cut;
    }

    // ------------------------------------------------------------------ input
    protected override void OnResize(EventArgs e) { base.OnResize(e); Clamp(); Reveal(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var page = Math.Max(1, Height / Math.Max(1, this.S(140)));
        ByMouse = false;
        switch (e.KeyCode)
        {
            case Keys.Up: Choose(index - 1); break;
            case Keys.Down: Choose(index + 1); break;
            case Keys.Home: Choose(0); break;
            case Keys.End: Choose(cards.Count - 1); break;
            case Keys.PageUp: Choose(index - page); break;
            case Keys.PageDown: Choose(index + page); break;
            case Keys.Enter: if (Current is { } c) Opened?.Invoke(c.Source); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        var i = At(e.Location);
        if (i < 0) return;
        ByMouse = true;
        if (e.Clicks == 2 && i == index && Current is { } c) { Opened?.Invoke(c.Source); return; }
        Choose(i);
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = At(e.Location); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (ContentHeight <= Height) return;
        offset -= Math.Sign(e.Delta) * this.S(72); Clamp(); Invalidate();
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ------------------------------------------------------------------ painting
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        for (var i = 0; i < cards.Count; i++)
        {
            var area = CardBounds(i);
            if (area.Bottom < 0 || area.Top > Height) continue;
            PaintCard(g, cards[i], area, i == index, i == hover, i == index && Focused && ShowFocusCues);
        }
    }
    private void PaintCard(Graphics g, ProgressCard card, Rectangle area, bool chosen, bool hovered, bool focus)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(area, this.S(8)))
        {
            using var fill = new SolidBrush(chosen ? Ui.Soft : hovered ? Ui.Paper : Ui.Surface); g.FillPath(fill, path);
            using var edge = new Pen(chosen ? Ui.Primary : hovered ? Ui.ControlBorder : Ui.Line, chosen ? 1.6f * DeviceDpi / 96f : 1f); g.DrawPath(edge, path);
            if (focus) { using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
        }
        if (chosen) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, area.Left + 1, area.Top + this.S(10), this.S(3), area.Height - this.S(20)); }
        var inner = Inner(area);
        // Head: the code, its state right after it, and how long it has waited at the right.
        var corner = Measure(card.Corner, Kit.Small);
        var pillNatural = card.Pill.Length == 0 ? 0 : Measure(card.Pill, Kit.SmallStrong) + this.S(16);
        var titleRoom = Math.Max(this.S(60), inner.Width - corner - this.S(8) - (pillNatural > 0 ? pillNatural + this.S(10) : 0));
        var title = Kit.TrimCode(g, card.Title, Kit.Strong, titleRoom);
        var titleWidth = Math.Min(titleRoom, Measure(title, Kit.Strong));
        Kit.Draw(g, title, Kit.Strong, new Rectangle(inner.Left, inner.Top, titleRoom, Head), Ui.Ink);
        if (pillNatural > 0)
        {
            var left = inner.Left + titleWidth + this.S(10);
            BoardPaint.Pill(g, this, card.Pill, card.PillTone, left, inner.Top + Head / 2, Math.Max(this.S(24), inner.Right - corner - this.S(8) - left), chosen && card.PillTone == Tone.Accent ? Ui.Surface : null);
        }
        if (corner > 0) Kit.Draw(g, card.Corner, Kit.Small, new Rectangle(inner.Right - corner, inner.Top, corner, Head), Ui.Ink, TextFormatFlags.Right);
        var y = inner.Top + Head;
        var cornerSub = Measure(card.CornerSub, Kit.Small);
        Kit.Draw(g, card.Sub, Kit.Small, new Rectangle(inner.Left, y, Math.Max(10, inner.Width - cornerSub - this.S(8)), SubRow), Ui.Muted);
        if (cornerSub > 0) Kit.Draw(g, card.CornerSub, Kit.Small, new Rectangle(inner.Right - cornerSub, y, cornerSub, SubRow), Ui.Muted, TextFormatFlags.Right);
        y += SubRow;
        if (card.Lines.Count > 0) y += this.S(6);
        var bars = card.Lines.Any(x => x.Bar);
        foreach (var line in card.Lines)
        {
            var parts = LineParts(inner, y, line, bars);
            Kit.Draw(g, line.Name, Kit.Small, parts.Name, Ui.Ink);
            Kit.Draw(g, Ordered(line), Kit.Small, parts.Count, Ui.Muted, TextFormatFlags.Right);
            if (bars && line.Bar && parts.Bar.Width > 0)
            {
                using (var rail = new SolidBrush(Ui.Line)) using (var path = FieldPaint.Shape(parts.Bar, this.S(4))) g.FillPath(rail, path);
                var got = Math.Min(line.Received, line.Ordered);
                if (got > 0 && line.Ordered > 0)
                {
                    var filled = Math.Min(parts.Bar.Width, Math.Max(this.S(3), (int)Math.Round(parts.Bar.Width * (double)got / line.Ordered)));
                    using var ink = new SolidBrush(line.Fill ?? ProgressPaint.Received);
                    using var path = FieldPaint.Shape(new Rectangle(parts.Bar.Left, parts.Bar.Top, filled, parts.Bar.Height), Math.Min(this.S(4), filled / 2));
                    g.FillPath(ink, path);
                }
            }
            Kit.Draw(g, line.End, Kit.SmallStrong, parts.End, line.EndInk, TextFormatFlags.Right);
            y += LineRow;
        }
        if (card.More.Length > 0) Kit.Draw(g, card.More, Kit.Small, new Rectangle(inner.Left, y, inner.Width, MoreRow), Ui.Muted);
        g.SmoothingMode = SmoothingMode.Default;
    }
}
