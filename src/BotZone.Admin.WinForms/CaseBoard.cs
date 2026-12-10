using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>One case on a <see cref="BoardLane"/>: a code, how long it has waited, two short lines and the step it is at.</summary>
internal sealed record BoardCard(string Key, object Source, string Title, string Corner, string Line2, string Line3, string Pill, Tone PillTone, string Chip = "");

/// <summary>
/// A column of cases at one step of a process, drawn as cards. Arrow keys move inside the column (up/down) and ask the
/// board for the next column (left/right); Enter opens the case. The chosen card is kept across refills by its key.
/// </summary>
internal sealed class BoardLane : Control
{
    private List<BoardCard> cards = [];
    private readonly SlimBar bar = new();
    private int index = -1, hover = -1, offset, density;
    private bool active;
    internal BoardLane(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); };
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Key { get; init; } = "";
    internal event Action<BoardLane>? Picked;
    /// <summary>True when the last choice came from the mouse; a narrow page opens the case only then, as its list did.</summary>
    internal bool ByMouse { get; private set; }
    internal event Action<BoardLane>? Opened;
    internal event Action<BoardLane, int>? Across;
    internal IReadOnlyList<BoardCard> Cards => cards;
    internal BoardCard? Current => index >= 0 && index < cards.Count ? cards[index] : null;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string EmptyText { get; set; } = "Không có hồ sơ";
    /// <summary>0 and 1: code, who and how long, step; 2: code and step only, for short or narrow columns.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Density { get => density; set { if (density == value) return; density = value; Clamp(); Invalidate(); } }
    /// <summary>The column whose case is on screen; only it marks its chosen card.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Active { get => active; set { if (active == value) return; active = value; Invalidate(); } }
    internal int CardHeight => this.S(density < 2 ? 90 : 66);
    private int Pad => this.S(7);
    private int Gap => this.S(7);
    private int ContentHeight => cards.Count == 0 ? 0 : Pad * 2 + cards.Count * CardHeight + (cards.Count - 1) * Gap;
    internal Rectangle CardBounds(int i) => new(Pad, Pad + i * (CardHeight + Gap) - offset, Math.Max(10, Width - Pad * 2 - (bar.Visible ? this.S(8) : 0)), CardHeight);

    internal void Fill(IReadOnlyList<BoardCard> items, string? keep = null)
    {
        var key = keep ?? Current?.Key;
        cards = items.ToList();
        index = key is null ? -1 : cards.FindIndex(c => c.Key == key);
        if (index < 0 && cards.Count > 0) index = 0;
        Clamp(); Reveal(); Describe(); Invalidate();
    }
    /// <summary>Chooses a card by key; false when the column does not hold it.</summary>
    internal bool Select(string key, bool notify = true)
    {
        ByMouse = false;
        var i = cards.FindIndex(c => c.Key == key);
        if (i < 0) return false;
        Choose(i, notify);
        return true;
    }
    private void Choose(int i, bool notify = true)
    {
        if (cards.Count == 0) return;
        index = Math.Clamp(i, 0, cards.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify) Picked?.Invoke(this);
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
        ? string.Join(", ", new[] { c.Title, c.Line2, c.Line3, c.Pill, c.Chip, c.Corner }.Where(x => x.Length > 0)) + $". Hồ sơ {index + 1} trên {cards.Count}."
        : EmptyText;
    private int At(Point p) { for (var i = 0; i < cards.Count; i++) if (CardBounds(i).Contains(p)) return i; return -1; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Clamp(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var page = Math.Max(1, Height / Math.Max(1, CardHeight + Gap));
        ByMouse = false;
        switch (e.KeyCode)
        {
            case Keys.Up: Choose(index - 1); break;
            case Keys.Down: Choose(index + 1); break;
            case Keys.Home: Choose(0); break;
            case Keys.End: Choose(cards.Count - 1); break;
            case Keys.PageUp: Choose(index - page); break;
            case Keys.PageDown: Choose(index + page); break;
            case Keys.Left: Across?.Invoke(this, -1); break;
            case Keys.Right: Across?.Invoke(this, 1); break;
            case Keys.Enter: if (Current is not null) Opened?.Invoke(this); break;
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
        if (e.Clicks == 2 && i == index) { Opened?.Invoke(this); return; }
        Choose(i);
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = At(e.Location); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (ContentHeight <= Height) return;
        offset -= Math.Sign(e.Delta) * this.S(64); Clamp(); Invalidate();
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        if (cards.Count == 0)
        {
            TextRenderer.DrawText(g, EmptyText, Kit.Small, new Rectangle(this.S(14), this.S(14), Math.Max(10, Width - this.S(28)), Math.Max(10, Height - this.S(20))), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3));
            return;
        }
        for (var i = 0; i < cards.Count; i++)
        {
            var area = CardBounds(i);
            if (area.Bottom < 0 || area.Top > Height) continue;
            PaintCard(g, cards[i], area, i == index && active, i == hover, i == index && Focused && ShowFocusCues);
        }
    }
    private void PaintCard(Graphics g, BoardCard card, Rectangle area, bool chosen, bool hovered, bool focus)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(area, this.S(8)))
        {
            using var fill = new SolidBrush(chosen ? Ui.Soft : hovered ? Ui.Paper : Ui.Surface); g.FillPath(fill, path);
            using var edge = new Pen(chosen ? Ui.Primary : hovered ? Ui.ControlBorder : Ui.Line, chosen ? 1.6f * DeviceDpi / 96f : 1f); g.DrawPath(edge, path);
            if (focus) { using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
        }
        if (chosen) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, area.Left + 1, area.Top + this.S(10), this.S(3), area.Height - this.S(20)); }
        var inner = Rectangle.FromLTRB(area.Left + this.S(11), area.Top + this.S(8), area.Right - this.S(9), area.Bottom - this.S(8));
        // The code has a line of its own: it is what people read out and search for.
        Kit.Draw(g, Kit.TrimCode(g, card.Title, Kit.Strong, inner.Width), Kit.Strong, new Rectangle(inner.Left, inner.Top, inner.Width, this.S(22)), Ui.Ink);
        var corner = card.Corner.Length == 0 ? 0 : TextRenderer.MeasureText(g, card.Corner, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        var y = inner.Top + this.S(23);
        if (density < 2)
        {
            // Who and how long share a line; the time wins when the line is short, the name ends in an ellipsis.
            Kit.Draw(g, card.Line2, Kit.Small, new Rectangle(inner.Left, y, Math.Max(10, inner.Width - corner - this.S(6)), this.S(19)), Ui.Muted);
            if (corner > 0) Kit.Draw(g, card.Corner, Kit.Small, new Rectangle(inner.Right - corner, y, corner, this.S(19)), Ui.Muted, TextFormatFlags.Right);
            y += this.S(19);
        }
        var center = inner.Bottom - this.S(12);
        var tight = density == 2 && corner > 0 ? corner + this.S(8) : 0;
        if (card.Pill.Length > 0) BoardPaint.Pill(g, this, card.Pill, card.PillTone, inner.Left, center, inner.Width - tight, chosen && card.PillTone == Tone.Accent ? Ui.Surface : null);
        if (tight > 0) Kit.Draw(g, card.Corner, Kit.Small, new Rectangle(inner.Right - corner, center - this.S(10), corner, this.S(20)), Ui.Muted, TextFormatFlags.Right);
        g.SmoothingMode = SmoothingMode.Default;
    }
}

internal static class BoardPaint
{
    /// <summary>A status tag that never grows past <paramref name="most"/>: a long state is shortened, never drawn over its neighbour.</summary>
    internal static int Pill(Graphics g, Control owner, string text, Tone tone, int x, int centerY, int most, Color? back = null)
    {
        var natural = TextRenderer.MeasureText(g, text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + owner.S(16);
        var width = Math.Min(Math.Max(owner.S(24), most), natural);
        var area = new Rectangle(x, centerY - owner.S(12), width, owner.S(24));
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(area, owner.S(6))) using (var fill = new SolidBrush(back ?? Kit.Back(tone))) g.FillPath(fill, path);
        g.SmoothingMode = mode;
        Kit.Draw(g, text, Kit.SmallStrong, width < natural ? Rectangle.Inflate(area, -owner.S(6), 0) : area, Kit.Ink(tone), TextFormatFlags.HorizontalCenter);
        return width;
    }
    internal static void Step(Graphics g, Control owner, string number, Point center, bool strong)
    {
        var d = owner.S(24); var circle = new Rectangle(center.X - d / 2, center.Y - d / 2, d, d);
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(strong ? Ui.Primary : Ui.Paper)) g.FillEllipse(fill, circle);
        using (var edge = new Pen(strong ? Ui.Primary : Ui.ControlBorder)) g.DrawEllipse(edge, circle);
        g.SmoothingMode = mode;
        Kit.Draw(g, number, Kit.SmallStrong, circle, strong ? Color.White : Ui.Ink, TextFormatFlags.HorizontalCenter);
    }
}

/// <summary>
/// Head of one column: the step's number and name, who takes it (or "Việc của bạn"), how many cases wait and since when.
/// A button, so it can be reached and pressed like the figures it replaces.
/// </summary>
internal sealed class LaneHead : Button
{
    private readonly string number, title;
    private string value = "—", who = "", detail = "";
    private bool mine, active, hover;
    internal LaneHead(string name, string number, string title)
    {
        Name = name; this.number = number; this.title = title; Text = title;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; BackColor = Ui.Surface; Cursor = Cursors.Hand; TabStop = true; Describe();
    }
    internal string Title => title;
    internal string Value => value;
    internal string Who => who;
    internal string Detail => detail;
    internal bool Mine => mine;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Active { get => active; set { if (active == value) return; active = value; Describe(); Invalidate(); } }
    internal void Set(string newValue, string newWho, string newDetail, bool isMine) { value = newValue; who = newWho; detail = newDetail; mine = isMine; Describe(); Invalidate(); }
    private void Describe() { AccessibleName = $"Bước {number}, {title}: {value} hồ sơ"; AccessibleDescription = string.Join(". ", new[] { mine ? "Việc của bạn" : who, detail, active ? "Đang xem cột này" : "" }.Where(x => x.Length > 0)); }
    internal static int Preferred(Control owner, bool compact) => owner.S(66);
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Ui.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        var face = Rectangle.Inflate(ClientRectangle, -this.S(4), -this.S(4));
        if (hover) { using var path = FieldPaint.Shape(face, this.S(8)); using var fill = new SolidBrush(Ui.Paper); g.FillPath(fill, path); }
        // Line 1: the step and how many cases stand in it. Line 2: who takes it. How long the oldest has waited is on its
        // card, the first in the column, and in the accessible description.
        BoardPaint.Step(g, this, number, new Point(this.S(24), this.S(21)), mine);
        var right = Width - this.S(12);
        var figure = TextRenderer.MeasureText(g, value, Kit.CompactFigure, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(g, value, Kit.CompactFigure, new Rectangle(right - figure - this.S(2), this.S(5), figure + this.S(4), this.S(32)), mine && value != "0" ? Ui.Primary : Ui.Ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        var left = this.S(42);
        Kit.Draw(g, title, Kit.Section, new Rectangle(left, this.S(7), Math.Max(10, right - figure - this.S(6) - left), this.S(28)), Ui.Ink);
        var x = this.S(12);
        if (mine) BoardPaint.Pill(g, this, "Việc của bạn", Tone.Accent, x, this.S(46), right - x);
        else Kit.Draw(g, who, Kit.Small, new Rectangle(x, this.S(36), right - x, this.S(20)), Ui.Muted);
        if (active) { using var bar = new SolidBrush(Ui.Primary); g.FillRectangle(bar, this.S(12), Height - this.S(3), Width - this.S(24), this.S(3)); }
        if (Focused && ShowFocusCues) { using var path = FieldPaint.Shape(face, this.S(8)); using var pen = new Pen(Ui.Focus, 2); g.DrawPath(pen, path); }
    }
}

/// <summary>One branch of the last column (for example "Chứng từ" or "Từ chối"), a pill with its count.</summary>
internal sealed class LaneTab : Button
{
    private string count = "—", detail = "";
    private bool active, hover, mine;
    internal LaneTab(string name, string title)
    {
        Name = name; Text = title;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; BackColor = Ui.Surface; Cursor = Cursors.Hand; TabStop = true; Describe();
    }
    internal string Value => count;
    internal string Detail => detail;
    internal bool Mine => mine;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Active { get => active; set { if (active == value) return; active = value; Describe(); Invalidate(); } }
    internal void Set(string value, string text, bool isMine) { count = value; detail = text; mine = isMine; Describe(); Invalidate(); }
    private void Describe() { AccessibleName = $"{Text}: {count} hồ sơ"; AccessibleDescription = string.Join(". ", new[] { detail, active ? "Đang xem nhánh này" : "" }.Where(x => x.Length > 0)); }
    internal int Measure() => TextRenderer.MeasureText(Text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + Math.Max(this.S(24), TextRenderer.MeasureText(count, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(8)) + this.S(16);
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        var face = new Rectangle(0, 0, Width - 1, Height - 1);
        if (active || hover) { using var path = FieldPaint.Shape(face, this.S(8)); using var fill = new SolidBrush(active ? Ui.Soft : Ui.Paper); g.FillPath(fill, path); }
        var text = TextRenderer.MeasureText(g, Text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width;
        var badge = Math.Max(this.S(24), TextRenderer.MeasureText(g, count, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(8));
        var inset = Math.Max(this.S(4), Math.Min(this.S(8), (Width - text - badge - this.S(4)) / 2));
        Kit.Draw(g, Text, Kit.SmallStrong, new Rectangle(inset, 0, Math.Max(10, Width - inset - badge - this.S(6)), Height), active ? Ui.Primary : Ui.Ink);
        var box = new Rectangle(Math.Min(Width - badge - this.S(4), inset + text + this.S(4)), (Height - this.S(22)) / 2, badge, this.S(22));
        using (var path = FieldPaint.Shape(box, this.S(11))) { using var fill = new SolidBrush(active ? Ui.Primary : mine ? Ui.Soft : Ui.Line); g.FillPath(fill, path); }
        Kit.Draw(g, count, Kit.SmallStrong, box, active ? Color.White : mine ? Ui.Primary : Ui.Ink, TextFormatFlags.HorizontalCenter);
        if (Focused && ShowFocusCues) { using var path = FieldPaint.Shape(face, this.S(8)); using var pen = new Pen(Ui.Focus, 2); g.DrawPath(pen, path); }
    }
}

/// <summary>Head of the last column: the step and its branches side by side, and the active branch's own line.</summary>
internal sealed class BranchHead : Panel
{
    private readonly string number, title;
    private readonly List<LaneTab> tabs = [];
    internal BranchHead(string name, string number, string title)
    {
        Name = name; this.number = number; this.title = title; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface;
        AccessibleRole = AccessibleRole.Grouping; AccessibleName = $"Bước {number}, {title}";
    }
    internal IReadOnlyList<LaneTab> Tabs => tabs;
    internal LaneTab Add(LaneTab tab) { tabs.Add(tab); Controls.Add(tab); return tab; }
    internal void Refresh(bool active) { this.active = active; PerformLayout(); Invalidate(); }
    private bool active;
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (tabs.Count == 0) return;
        var left = this.S(8); var room = Width - left - this.S(8);
        var widths = tabs.Select(t => t.Measure()).ToArray(); var total = widths.Sum() + this.S(4) * (tabs.Count - 1);
        var scale = total > room ? Math.Max(0.4f, room / (float)total) : 1f;
        var x = left;
        for (var i = 0; i < tabs.Count; i++) { var w = (int)(widths[i] * scale); tabs[i].SetBounds(x, this.S(34), w, this.S(26)); x += w + this.S(4); }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        BoardPaint.Step(g, this, number, new Point(this.S(24), this.S(21)), tabs.Any(t => t.Mine && t.Value != "0"));
        Kit.Draw(g, title, Kit.Section, new Rectangle(this.S(42), this.S(7), Math.Max(10, Width - this.S(54)), this.S(28)), Ui.Ink);
        if (active) { using var bar = new SolidBrush(Ui.Primary); g.FillRectangle(bar, this.S(12), Height - this.S(3), Width - this.S(24), this.S(3)); }
    }
}

/// <summary>
/// Columns of a process, left to right, with an arrow from each step to the next. Narrow boards put the columns two by
/// two rather than shrink a card below what its code needs.
/// </summary>
internal sealed class CaseBoard : Panel
{
    internal sealed record Column(Control Head, BoardLane Lane);
    private readonly List<Column> columns = [];
    private readonly List<Rectangle> places = [];
    private int active = -1, perRow;
    internal CaseBoard(string name) { Name = name; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Paper; AccessibleRole = AccessibleRole.Grouping; }
    internal IReadOnlyList<Column> Columns => columns;
    internal IReadOnlyList<Rectangle> Places => places;
    /// <summary>Columns side by side in one row; fewer than all means the board wrapped.</summary>
    internal int PerRow => perRow;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Compact { get; set; }
    /// <summary>Narrowest column that still shows a card's code and step in full.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int MinimumColumn { get; init; } = 172;
    private readonly List<float> weights = [];
    /// <summary>A column with more to show (e.g. the outcomes) may be wider than the steps before it.</summary>
    internal void Add(Control head, BoardLane lane, float weight = 1f) { columns.Add(new(head, lane)); weights.Add(weight); Controls.Add(head); Controls.Add(lane); }
    internal void SetActive(int index) { if (active == index) return; active = index; Invalidate(); }
    private int GapX => this.S(20);
    private int GapY => this.S(10);
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        places.Clear();
        if (columns.Count == 0 || Width < 20 || Height < 20) return;
        var n = columns.Count;
        // One row while the narrowest column keeps its minimum; otherwise two by two, every column equal.
        var unit = (Width - (n - 1) * GapX) / weights.Sum();
        perRow = unit * weights.Min() >= this.S(MinimumColumn) ? n : Math.Max(1, (n + 1) / 2);
        var rows = (n + perRow - 1) / perRow;
        var height = (Height - GapY * (rows - 1)) / rows;
        var head = LaneHead.Preferred(this, Compact || rows > 1);
        var x = 0;
        for (var i = 0; i < n; i++)
        {
            if (i % perRow == 0) x = 0;
            var width = perRow == n ? (i == n - 1 ? Width - x : (int)(unit * weights[i])) : (Width - GapX * (perRow - 1)) / perRow;
            var place = new Rectangle(x, i / perRow * (height + GapY), width, height);
            x += width + GapX;
            places.Add(place);
            columns[i].Head.SetBounds(place.Left + 1, place.Top + 1, place.Width - 2, head);
            columns[i].Lane.SetBounds(place.Left + 1, place.Top + head + 2, place.Width - 2, Math.Max(0, place.Height - head - this.S(8)));
            columns[i].Lane.Density = place.Width < this.S(150) || columns[i].Lane.Height < this.S(2 * 90 + 3 * 7) ? 2 : 0;
        }
        Invalidate();
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) g.FillRectangle(outside, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (var i = 0; i < places.Count; i++)
        {
            var place = places[i];
            using var path = FieldPaint.Shape(new Rectangle(place.Left, place.Top, place.Width - 1, place.Height - 1), this.S(10));
            using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path);
            using var edge = new Pen(i == active ? Motion.Blend(Ui.Primary, Ui.Surface, .45) : Ui.Line); g.DrawPath(edge, path);
            var line = columns[i].Head.Bottom;
            using var divider = new Pen(Ui.Line); g.DrawLine(divider, place.Left + this.S(12), line, place.Right - this.S(12), line);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Ui.ControlBorder, 1.6f * DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        // The hand-over from one step to the next, at the height of the step numbers.
        for (var i = 0; i + 1 < places.Count; i++)
        {
            var from = places[i]; var to = places[i + 1];
            if (from.Top != to.Top) continue;
            var y = from.Top + this.S(25); var x1 = from.Right + this.S(6); var x2 = to.Left - this.S(6);
            g.DrawLine(pen, x1, y, x2, y);
            g.DrawLines(pen, [new Point(x2 - this.S(5), y - this.S(5)), new Point(x2, y), new Point(x2 - this.S(5), y + this.S(5))]);
        }
    }
}

/// <summary>Holds a control in the page's title row at a fixed logical size (the row asks each action for its size).</summary>
internal sealed class FixedHost : Panel
{
    private readonly int width, height; private int least; private float share;
    /// <param name="share">When above 0, the width gives way on a narrow page, down to this share of the page and no less than <paramref name="least"/>, so the page title keeps its words.</param>
    internal FixedHost(Control content, int width, int height, float share = 0, int least = 160) { this.width = width; this.height = height; this.share = share; this.least = least; BackColor = Ui.Paper; content.Dock = DockStyle.Fill; Controls.Add(content); }
    /// <summary>Changes how far the width gives way, for a page that knows its own narrow breakpoint.</summary>
    internal void GiveWay(float share, int least) { if (this.share == share && this.least == least) return; this.share = share; this.least = least; Parent?.PerformLayout(this, "Bounds"); }
    public override Size GetPreferredSize(Size proposedSize) => new(share > 0 && Parent is { Width: > 0 } page ? Math.Min(this.S(width), Math.Max(this.S(least), (int)(page.Width * share))) : this.S(width), this.S(height));
}
