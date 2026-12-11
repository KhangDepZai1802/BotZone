using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>
/// A drawn list in the style of the journals of 02 and 23: optional group headings (a day, a letter) between rows that
/// keep their place on top while scrolling, one chosen row with a soft fill and a burgundy marker, hover, wheel, a slim
/// scroll bar and the keys a list needs (Up, Down, Page Up/Down, Home, End, Enter). The chosen row is kept across
/// refills by its key. Subclasses draw one row and say what it reads aloud.
/// </summary>
internal abstract class LedgerList<T> : Control where T : class
{
    private readonly SlimBar bar = new();
    private List<T> items = [];
    private readonly List<(int Top, int Height, int Item, string Head)> entries = [];
    private readonly List<int> itemEntry = [];
    private int index = -1, hover = -1, offset;

    protected LedgerList(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); ReachedEnd(); };
    }

    internal event Action<T>? Picked, Opened;
    /// <summary>Raised when the last row comes into view, so the page can read the next ones.</summary>
    internal event Action? NearEnd;
    internal bool ByMouse { get; private set; }
    internal IReadOnlyList<T> Items => items;
    internal int Index => index;
    internal T? Current => index >= 0 && index < items.Count ? items[index] : null;
    internal int GroupCount => entries.Count(e => e.Item < 0);

    protected abstract string KeyOf(T item);
    /// <summary>The heading a row sits under; rows in a run with the same heading share it. Null: no headings.</summary>
    protected virtual string? GroupOf(T item) => null;
    /// <summary>The text on the right of a heading, e.g. how many rows it holds.</summary>
    protected virtual string GroupNote(string head, IReadOnlyList<T> rows) => "";
    protected virtual bool GroupIsToday(string head) => false;
    protected abstract int RowHeight { get; }
    protected virtual int HeadHeight => this.S(36);
    protected int Pad => this.S(6);
    protected abstract void PaintRow(Graphics g, T item, Rectangle row, bool chosen);
    protected abstract string Spoken(T item);
    private int ContentHeight => entries.Count == 0 ? 0 : entries[^1].Top + entries[^1].Height + Pad;

    /// <param name="reveal">False when rows were added below (reading further): the view stays where the reader scrolled.</param>
    internal void Fill(IReadOnlyList<T> list, string? keep = null, bool reveal = true)
    {
        var key = keep ?? (Current is { } c ? KeyOf(c) : null);
        items = list.ToList(); entries.Clear(); itemEntry.Clear();
        var y = Pad; string? head = null;
        for (var i = 0; i < items.Count; i++)
        {
            var group = GroupOf(items[i]);
            if (group is not null && group != head) { entries.Add((y, HeadHeight, -1, group)); y += HeadHeight; head = group; }
            itemEntry.Add(entries.Count); entries.Add((y, RowHeight, i, head ?? "")); y += RowHeight;
        }
        index = key is null ? -1 : items.FindIndex(x => KeyOf(x) == key);
        if (index < 0 && items.Count > 0) index = 0;
        if (reveal && keep is null && index == 0) offset = 0;
        Clamp(); if (reveal) Reveal(); Describe(); Invalidate();
    }
    internal bool SelectKey(string key, bool notify = false)
    {
        ByMouse = false;
        var i = items.FindIndex(x => KeyOf(x) == key);
        if (i < 0) return false;
        Choose(i, notify); return true;
    }
    internal void ToTop() { offset = 0; Clamp(); Invalidate(); }
    private void Choose(int i, bool notify = true)
    {
        if (items.Count == 0) return;
        var before = index;
        index = Math.Clamp(i, 0, items.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify && (before != index || ByMouse) && Current is { } item) Picked?.Invoke(item);
        if (index == items.Count - 1) NearEnd?.Invoke();
    }
    private void Clamp()
    {
        offset = Math.Clamp(offset, 0, Math.Max(0, ContentHeight - Height));
        bar.SetBounds(Width - this.S(10), 0, this.S(10), Height);
        bar.Set(ContentHeight, Height, offset);
    }
    private void ReachedEnd() { if (items.Count > 0 && offset + Height >= ContentHeight - RowHeight) NearEnd?.Invoke(); }
    private bool HasHeads => entries.Count > 0 && entries[0].Item < 0;
    private void Reveal()
    {
        if (Current is null || Height <= 0) return;
        var place = RowBounds(index); var top = HasHeads ? HeadHeight : 0;
        if (place.Top < top) offset += place.Top - top;
        else if (place.Bottom > Height) offset += place.Bottom - Height + Pad;
        Clamp();
    }
    private void Describe() => AccessibleDescription = Current is { } item ? Spoken(item) + $". Dòng {index + 1} trên {items.Count}." : "Danh sách trống";

    // ------------------------------------------------------------------ geometry, shared by painting and the checks
    internal Rectangle RowBounds(int i) { var e = entries[itemEntry[i]]; return new Rectangle(Pad, e.Top - offset, Math.Max(10, Width - Pad * 2 - this.S(8)), e.Height); }
    internal int At(Point p)
    {
        for (var i = 0; i < items.Count; i++) { var r = RowBounds(i); if (r.Contains(p)) return i; if (r.Top > p.Y) break; }
        return -1;
    }
    protected static int Measure(Graphics g, string text, Font font) => text.Length == 0 ? 0 : TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;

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
            case Keys.End: Choose(items.Count - 1); break;
            case Keys.PageUp: Choose(index - page); break;
            case Keys.PageDown: Choose(index + page); break;
            case Keys.Enter: if (Current is { } item) Opened?.Invoke(item); break;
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
        if (e.Clicks == 2 && i == index && Current is { } item) { Opened?.Invoke(item); return; }
        Choose(i);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = At(e.Location);
        if (i == hover) return;
        hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (ContentHeight <= Height) return;
        offset -= Math.Sign(e.Delta) * this.S(96); Clamp(); Invalidate(); ReachedEnd();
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
            if (entry.Item < 0) PaintHead(g, entry.Head, top);
            else PaintChosen(g, entry.Item);
        }
        // The heading of the first row in view stays on top, so a long day never loses its date.
        if (!HasHeads || offset <= 0) return;
        var first = entries.FirstOrDefault(x => x.Top - offset + x.Height > HeadHeight);
        if (first.Height == 0) return;
        var head = entries.LastOrDefault(x => x.Item < 0 && x.Top <= first.Top);
        if (head.Height == 0 || head.Top - offset >= 0) return;
        var next = entries.FirstOrDefault(x => x.Item < 0 && x.Top > head.Top);
        var y = next.Height > 0 ? Math.Min(0, next.Top - offset - HeadHeight) : 0;
        using (var white = new SolidBrush(Ui.Surface)) g.FillRectangle(white, 0, y, Width - this.S(10), HeadHeight);
        PaintHead(g, head.Head, y);
        using var line = new Pen(Ui.Line); g.DrawLine(line, Pad, y + HeadHeight - 1, Width - Pad - this.S(10), y + HeadHeight - 1);
    }
    private void PaintHead(Graphics g, string head, int top)
    {
        var left = Pad + this.S(14); var right = Width - Pad - this.S(20);
        var rows = entries.Where(x => x.Item >= 0 && x.Head == head).Select(x => items[x.Item]).ToList();
        var note = GroupNote(head, rows);
        var w = Measure(g, head, Kit.SmallStrong); var t = Measure(g, note, Kit.Small);
        var band = new Rectangle(left, top + this.S(8), right - left, HeadHeight - this.S(8));
        Kit.Draw(g, head, Kit.SmallStrong, new Rectangle(band.Left, band.Top, Math.Min(w, Math.Max(0, band.Width - t - this.S(12))), band.Height), GroupIsToday(head) ? Ui.Primary : Ui.Ink);
        if (t > 0) Kit.Draw(g, note, Kit.Small, new Rectangle(band.Right - t, band.Top, t, band.Height), Ui.Muted, TextFormatFlags.Right);
        var from = band.Left + w + this.S(10); var to = band.Right - t - this.S(10);
        if (to - from > this.S(16)) { using var rule = new Pen(Ui.Line); var y = band.Top + band.Height / 2; g.DrawLine(rule, from, y, to, y); }
    }
    private void PaintChosen(Graphics g, int i)
    {
        var row = RowBounds(i); var chosen = i == index; var hovered = i == hover;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (chosen || hovered)
        {
            using var path = FieldPaint.Shape(Rectangle.Inflate(row, 0, -this.S(2)), this.S(7));
            using var fill = new SolidBrush(chosen ? Ui.Soft : Ui.Paper); g.FillPath(fill, path);
            if (chosen && Focused && ShowFocusCues) { using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
        }
        if (chosen) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, row.Left + 1, row.Top + this.S(10), this.S(3), row.Height - this.S(20)); }
        else { using var rule = new Pen(Ui.Line); g.DrawLine(rule, row.Left + this.S(14), row.Bottom - 1, row.Right - this.S(12), row.Bottom - 1); }
        g.SmoothingMode = SmoothingMode.Default;
        PaintRow(g, items[i], row, chosen);
    }
}
