using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>One device on the shelf: what it is, which one, the step it waits on, and how long it has been here.</summary>
/// <param name="Title">The product, e.g. "iPhone 14".</param>
/// <param name="Line2">Which device: the end of its serial, then the customer (or the order, for the warehouse). Shorter
/// forms follow after "|", longest first; the tile draws the first that fits whole.</param>
/// <param name="Days">How long, as said on the tile ("5 ngày"), or the day a finished case closed.</param>
/// <param name="Hours">Hours at the store, for the ruler; 0 with <paramref name="Held"/> false draws no ruler.</param>
/// <param name="Held">The device is at the store; a request whose device is still with the customer has no ruler.</param>
/// <param name="Spoken">The tile read aloud.</param>
internal sealed record ShelfTile(string Key, object Source, string Title, string Line2, string Pill, Tone PillTone, string Days, double Hours, bool Held, string Spoken);

/// <summary>One level of the shelf: who holds the devices on it.</summary>
/// <param name="Who">What that holder does with them, e.g. "kiểm định, sửa, xuất máy thay".</param>
/// <param name="Note">The split by step, or how the days are counted.</param>
internal sealed record ShelfLevel(string Key, string Title, string Who, string Note, bool Mine, IReadOnlyList<ShelfTile> Tiles, string EmptyText);

/// <summary>
/// The devices of BotZone Care laid out as a shelf: one level per holder (the counter, the warehouse, the owner, the
/// counter again), the holder's name on the left of its level and its devices beside it, oldest first. Each tile carries
/// a ruler of the days the device has been at the store, on one scale for the whole shelf. Arrow keys move between tiles
/// (left and right along the order, up and down to the tile above or below); Enter opens the case.
/// </summary>
internal sealed class DeviceShelf : Control
{
    private List<ShelfLevel> levels = [];
    private readonly List<(int Level, ShelfTile Tile, Rectangle Place)> tiles = [];
    private readonly List<(ShelfLevel Level, Rectangle Label, Rectangle Area, Rectangle Whole)> bands = [];
    private readonly SlimBar bar = new();
    private int index = -1, hover = -1, offset, content;
    private double scale = 168;
    internal DeviceShelf(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); };
    }
    internal event Action? Picked;
    internal event Action? Opened;
    /// <summary>True when the last choice came from the mouse; a narrow page opens the case only then.</summary>
    internal bool ByMouse { get; private set; }
    internal IReadOnlyList<ShelfLevel> Levels => levels;
    internal ShelfTile? Current => index >= 0 && index < tiles.Count ? tiles[index].Tile : null;
    internal string CurrentLevel => index >= 0 && index < tiles.Count ? levels[tiles[index].Level].Key : "";
    /// <summary>Tiles in reading order: level by level, oldest first within a level.</summary>
    internal IReadOnlyList<ShelfTile> Tiles => tiles.Select(t => t.Tile).ToList();
    /// <summary>Hours that fill a whole ruler: the longest stay on the shelf, never under a week.</summary>
    internal double Scale => scale;
    /// <summary>Labels sit left of their level while the shelf is this wide; above it when narrower.</summary>
    internal bool Side => this.Logical(Width) >= 600;
    private int LabelWidth => this.S(this.Logical(Width) >= 760 ? 164 : 140);
    internal int TileHeight => this.S(92);
    private int TileMin => this.S(172);
    private int Gap => this.S(8);
    private int Pad => this.S(12);

    internal void Fill(IReadOnlyList<ShelfLevel> items, string? keep = null)
    {
        var key = keep ?? Current?.Key;
        levels = items.ToList();
        var held = levels.SelectMany(l => l.Tiles).Where(t => t.Held).Select(t => t.Hours).DefaultIfEmpty(0).Max();
        scale = Math.Max(168, Math.Ceiling(held / 24) * 24);
        Place();
        index = key is null ? -1 : tiles.FindIndex(t => t.Tile.Key == key);
        if (index < 0 && tiles.Count > 0) index = 0;
        Clamp(); Reveal(); Describe(); Invalidate();
    }
    /// <summary>Chooses a tile by key; false when the shelf does not hold it.</summary>
    internal bool SelectKey(string key, bool notify = true)
    {
        ByMouse = false;
        var i = tiles.FindIndex(t => t.Tile.Key == key);
        if (i < 0) return false;
        Choose(i, notify);
        return true;
    }
    /// <summary>Scrolls a level's top into view, e.g. the viewer's own level when the page opens.</summary>
    internal void ShowLevel(string key)
    {
        var band = bands.FirstOrDefault(b => b.Level.Key == key);
        if (band.Level is null) return;
        offset += Shift(band.Whole).Top; Clamp(); Invalidate();
    }
    internal Rectangle TileBounds(string key) => tiles.FirstOrDefault(t => t.Tile.Key == key) is { Tile: not null } t ? Shift(t.Place) : Rectangle.Empty;
    internal Rectangle LabelBounds(string key) => bands.FirstOrDefault(b => b.Level.Key == key) is { Level: not null } b ? Shift(b.Label) : Rectangle.Empty;
    internal Rectangle LevelBounds(string key) => bands.FirstOrDefault(b => b.Level.Key == key) is { Level: not null } b ? Shift(b.Whole) : Rectangle.Empty;
    /// <summary>Length of a tile's filled ruler and of its track, in pixels; (0, 0) when it has none.</summary>
    internal (int Filled, int Track) Ruler(string key)
    {
        var t = tiles.FirstOrDefault(x => x.Tile.Key == key);
        if (t.Tile is not { Held: true } tile) return (0, 0);
        var track = Inner(t.Place).Width;
        return ((int)Math.Round(track * Math.Clamp(tile.Hours / scale, 0, 1)), track);
    }
    /// <summary>True when a word on a tile, or a label of its level, would end in an ellipsis.</summary>
    internal bool Clipped(string key)
    {
        var t = tiles.FirstOrDefault(x => x.Tile.Key == key);
        if (t.Tile is not { } tile) return false;
        var inner = Inner(t.Place);
        var days = Measure(tile.Days, Kit.SmallStrong);
        return Measure(tile.Title, Kit.Strong) > inner.Width - days - this.S(8) || Measure(Line2(tile, inner.Width), Kit.Small) > inner.Width
            || Measure(tile.Pill, Kit.SmallStrong) + this.S(16) > inner.Width;
    }
    internal bool LabelClipped(string key)
    {
        var b = bands.FirstOrDefault(x => x.Level.Key == key);
        if (b.Level is not { } level) return false;
        var width = b.Label.Width - this.S(16);
        if (!Side) return Measure(level.Title, Kit.Section) + Measure(Count(level), Kit.SmallStrong) + (level.Mine && level.Tiles.Count > 0 ? Measure("Việc của bạn", Kit.SmallStrong) + this.S(26) : 0) + this.S(24) > width;
        // Up to two lines for the title, three for each line under it.
        int Need(string text, Font font) => TextRenderer.MeasureText(text, font, new Size(b.Label.Width - this.S(22), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        int Line(Font font) => TextRenderer.MeasureText("Ag", font).Height;
        return Need(level.Title, Kit.Section) > 2 * Line(Kit.Section) || Need(level.Who, Kit.Small) > 3 * Line(Kit.Small) || Need(level.Note, Kit.Small) > 3 * Line(Kit.Small);
    }
    /// <summary>Where each line of a level's label goes, relative to the label's top-left: title (up to two lines), count,
    /// who, note. Shared by layout and painting so the level is always tall enough for its label.</summary>
    private (Rectangle Title, Rectangle Count, Rectangle Who, Rectangle Note) LabelLines(ShelfLevel level, int width)
    {
        int Lines(string text, Font font, int most)
        {
            if (text.Length == 0) return 0;
            var line = TextRenderer.MeasureText("Ag", font).Height;
            return Math.Min(most * line, TextRenderer.MeasureText(text, font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height);
        }
        var x = this.S(14); var y = Pad;
        var title = new Rectangle(x, y, width, Math.Max(this.S(26), Lines(level.Title, Kit.Section, 2))); y = title.Bottom + this.S(4);
        var count = new Rectangle(x, y, width, this.S(level.Mine && level.Tiles.Count > 0 ? 20 + 4 + 26 : 20)); y = count.Bottom + this.S(6);
        var who = new Rectangle(x, y, width, Lines(level.Who, Kit.Small, 3)); y = who.Bottom + (who.Height > 0 ? this.S(4) : 0);
        var note = new Rectangle(x, y, width, Lines(level.Note, Kit.Small, 3));
        return (title, count, who, note);
    }
    /// <summary>The second line as drawn: the first of its forms that fits whole.</summary>
    internal string DrawnLine2(string key)
    {
        var t = tiles.FirstOrDefault(x => x.Tile.Key == key);
        return t.Tile is { } tile ? Line2(tile, Inner(t.Place).Width) : "";
    }
    private static string Line2(ShelfTile tile, int width)
    {
        var forms = tile.Line2.Split('|');
        return forms.FirstOrDefault(f => Measure(f, Kit.Small) <= width) ?? forms[^1];
    }
    private static int Measure(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    private static string Count(ShelfLevel level) => level.Tiles.Count == 0 ? "trống" : $"{Kit.N(level.Tiles.Count)} máy";
    private Rectangle Shift(Rectangle r) => new(r.X, r.Y - offset, r.Width, r.Height);
    private Rectangle Inner(Rectangle place) => Rectangle.FromLTRB(place.Left + this.S(12), place.Top + this.S(9), place.Right - this.S(10), place.Bottom - this.S(9));

    // ------------------------------------------------------------------ layout
    private void Place()
    {
        tiles.Clear(); bands.Clear();
        var right = Width - (bar.Visible ? this.S(12) : this.S(4));
        var y = 0;
        for (var l = 0; l < levels.Count; l++)
        {
            var level = levels[l];
            var top = y;
            Rectangle label, area;
            if (Side)
            {
                label = new Rectangle(0, top, LabelWidth, 0);
                area = Rectangle.FromLTRB(LabelWidth + this.S(4), top + Pad, right - Pad, top + Pad);
            }
            else
            {
                label = new Rectangle(0, top, right, this.S(44));
                area = Rectangle.FromLTRB(Pad, top + this.S(44), right - Pad, top + this.S(44));
            }
            var per = Math.Max(1, (area.Width + Gap) / (TileMin + Gap));
            var width = (area.Width - (per - 1) * Gap) / per;
            for (var i = 0; i < level.Tiles.Count; i++)
                tiles.Add((l, level.Tiles[i], new Rectangle(area.Left + i % per * (width + Gap), area.Top + i / per * (TileHeight + Gap), width, TileHeight)));
            var rows = (level.Tiles.Count + per - 1) / per;
            var body = rows == 0 ? this.S(40) : rows * TileHeight + (rows - 1) * Gap;
            area.Height = body;
            var lines = LabelLines(level, LabelWidth - this.S(22));
            var bottom = Math.Max(area.Bottom + Pad, Side ? top + lines.Note.Bottom + Pad : 0);
            if (Side) label.Height = bottom - top;
            bands.Add((level, label, area, Rectangle.FromLTRB(0, top, right, bottom)));
            y = bottom + this.S(2);
        }
        content = y;
    }
    private void Clamp()
    {
        if (bar is null) return;
        offset = Math.Clamp(offset, 0, Math.Max(0, content - Height));
        bar.SetBounds(Width - this.S(10), 0, this.S(10), Height);
        var was = bar.Visible;
        bar.Set(content, Height, offset);
        if (was != bar.Visible) { Place(); offset = Math.Clamp(offset, 0, Math.Max(0, content - Height)); bar.Set(content, Height, offset); }
    }
    private void Reveal()
    {
        if (index < 0 || index >= tiles.Count || Height <= 0) return;
        var place = Shift(tiles[index].Place);
        if (place.Top < 0) offset += place.Top - Pad;
        else if (place.Bottom > Height) offset += place.Bottom - Height + Pad;
        Clamp();
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Place(); Clamp(); Reveal(); }

    // ------------------------------------------------------------------ choosing
    private void Choose(int i, bool notify = true)
    {
        if (tiles.Count == 0) return;
        index = Math.Clamp(i, 0, tiles.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify) Picked?.Invoke();
    }
    private void Describe()
    {
        if (Current is not { } tile) { AccessibleDescription = levels.Count == 0 ? "Kệ trống" : string.Join(". ", levels.Select(l => $"{l.Title}: {Count(l)}")); return; }
        var level = levels[tiles[index].Level];
        var place = level.Tiles.ToList().FindIndex(t => t.Key == tile.Key) + 1;
        AccessibleDescription = $"{tile.Spoken}. Kệ {level.Title}, máy {place} trên {level.Tiles.Count}.";
    }
    /// <summary>The tile above or below: the nearest by its centre in the next row, crossing into the next level.</summary>
    private int Vertical(int step)
    {
        if (index < 0) return 0;
        var from = tiles[index].Place;
        var rows = tiles.Select((t, i) => (t.Place, i)).GroupBy(t => t.Place.Top).OrderBy(g => g.Key).ToList();
        var row = rows.FindIndex(g => g.Key == from.Top) + step;
        if (row < 0 || row >= rows.Count) return index;
        var center = from.Left + from.Width / 2;
        return rows[row].OrderBy(t => Math.Abs(t.Place.Left + t.Place.Width / 2 - center)).First().i;
    }
    private int At(Point p) { for (var i = 0; i < tiles.Count; i++) if (Shift(tiles[i].Place).Contains(p)) return i; return -1; }
    private int LabelAt(Point p) { for (var i = 0; i < bands.Count; i++) if (Shift(bands[i].Label).Contains(p)) return i; return -1; }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        ByMouse = false;
        var page = Math.Max(1, Height / Math.Max(1, TileHeight + Gap));
        switch (e.KeyCode)
        {
            case Keys.Left: Choose(index - 1); break;
            case Keys.Right: Choose(index + 1); break;
            case Keys.Up: Choose(Vertical(-1)); break;
            case Keys.Down: Choose(Vertical(1)); break;
            case Keys.Home: Choose(0); break;
            case Keys.End: Choose(tiles.Count - 1); break;
            case Keys.PageUp: Choose(Vertical(-page)); break;
            case Keys.PageDown: Choose(Vertical(page)); break;
            case Keys.Enter: if (Current is not null) Opened?.Invoke(); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        var i = At(e.Location);
        if (i < 0)
        {
            // The holder's name picks its oldest device.
            var l = LabelAt(e.Location);
            if (l >= 0 && tiles.FindIndex(t => levels[t.Level].Key == bands[l].Level.Key) is var first and >= 0) { ByMouse = true; Choose(first); }
            return;
        }
        ByMouse = true;
        if (e.Clicks == 2 && i == index) { Opened?.Invoke(); return; }
        Choose(i);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = At(e.Location);
        Cursor = i >= 0 || LabelAt(e.Location) >= 0 && bands[LabelAt(e.Location)].Level.Tiles.Count > 0 ? Cursors.Hand : Cursors.Default;
        if (i == hover) return; hover = i; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (content <= Height) return;
        offset -= Math.Sign(e.Delta) * this.S(72); Clamp(); Invalidate();
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ------------------------------------------------------------------ painting
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        if (levels.Count == 0) return;
        foreach (var (level, label, area, whole) in bands)
        {
            var w = Shift(whole);
            if (w.Bottom < 0 || w.Top > Height) continue;
            PaintLabel(g, level, Shift(label));
            if (level.Tiles.Count == 0) Kit.Draw(g, level.EmptyText, Kit.Small, Shift(area), Ui.Muted);
            // The shelf board under each level.
            using var board = new Pen(Ui.Line, Math.Max(1f, 2f * DeviceDpi / 96f));
            g.DrawLine(board, this.S(4), w.Bottom, w.Right - this.S(4), w.Bottom);
        }
        for (var i = 0; i < tiles.Count; i++)
        {
            var place = Shift(tiles[i].Place);
            if (place.Bottom < 0 || place.Top > Height) continue;
            PaintTile(g, tiles[i].Tile, place, i == index, i == hover, i == index && Focused && ShowFocusCues);
        }
    }
    private void PaintLabel(Graphics g, ShelfLevel level, Rectangle label)
    {
        var x = label.Left + this.S(14);
        var width = Math.Max(10, label.Width - this.S(22));
        var count = Count(level);
        if (Side)
        {
            var (title, line, who, note) = LabelLines(level, width);
            Rectangle At(Rectangle r) => new(label.Left + r.Left, label.Top + r.Top, r.Width, r.Height);
            Paragraph(g, level.Title, Kit.Section, At(title), Ui.Ink);
            var place = At(line);
            Kit.Draw(g, count, Kit.SmallStrong, new Rectangle(place.Left, place.Top, place.Width, this.S(20)), Ui.Ink);
            if (level.Mine && level.Tiles.Count > 0) BoardPaint.Pill(g, this, "Việc của bạn", Tone.Accent, x, place.Top + this.S(20 + 4 + 13), width);
            Paragraph(g, level.Who, Kit.Small, At(who), Ui.Muted);
            Paragraph(g, level.Note, Kit.Small, At(note), Ui.Muted);
            using var edge = new Pen(Ui.Line);
            g.DrawLine(edge, label.Right, label.Top + Pad, label.Right, label.Bottom - Pad);
        }
        else
        {
            var center = label.Top + label.Height / 2;
            var title = Measure(level.Title, Kit.Section);
            Kit.Draw(g, level.Title, Kit.Section, new Rectangle(x, label.Top, Math.Min(title, width), label.Height), Ui.Ink);
            var at = x + title + this.S(10);
            var c = Measure(count, Kit.SmallStrong); Kit.Draw(g, count, Kit.SmallStrong, new Rectangle(at, label.Top, c + this.S(2), label.Height), Ui.Ink); at += c + this.S(10);
            if (level.Mine && level.Tiles.Count > 0) at += BoardPaint.Pill(g, this, "Việc của bạn", Tone.Accent, at, center, label.Right - at - this.S(12)) + this.S(10);
            if (label.Right - this.S(12) - at > this.S(60)) Kit.Draw(g, level.Who, Kit.Small, new Rectangle(at, label.Top, label.Right - this.S(12) - at, label.Height), Ui.Muted);
        }
    }
    private static void Paragraph(Graphics g, string text, Font font, Rectangle area, Color color)
    {
        if (text.Length == 0 || area.Height <= 0) return;
        TextRenderer.DrawText(g, text, font, area, color, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
    private void PaintTile(Graphics g, ShelfTile tile, Rectangle area, bool chosen, bool hovered, bool focus)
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
        // Line 1: the device and how long; line 2: which one; then the step, and the ruler along the foot.
        var days = Measure(tile.Days, Kit.SmallStrong);
        Kit.Draw(g, tile.Title, Kit.Strong, new Rectangle(inner.Left, inner.Top, Math.Max(10, inner.Width - days - this.S(8)), this.S(21)), Ui.Ink);
        Kit.Draw(g, tile.Days, Kit.SmallStrong, new Rectangle(inner.Right - days, inner.Top, days, this.S(21)), tile.Held ? Ui.Ink : Ui.Muted, TextFormatFlags.Right);
        Kit.Draw(g, Line2(tile, inner.Width), Kit.Small, new Rectangle(inner.Left, inner.Top + this.S(21), inner.Width, this.S(19)), Ui.Muted);
        if (tile.Pill.Length > 0) BoardPaint.Pill(g, this, tile.Pill, tile.PillTone, inner.Left, inner.Top + this.S(52), inner.Width, chosen && tile.PillTone == Tone.Accent ? Ui.Surface : null);
        if (tile.Held)
        {
            var (filled, track) = (Math.Max(this.S(4), (int)Math.Round(inner.Width * Math.Clamp(tile.Hours / scale, 0, 1))), inner.Width);
            var y = area.Bottom - this.S(8);
            using var rail = new SolidBrush(Ui.Line);
            using var railPath = FieldPaint.Shape(new Rectangle(inner.Left, y, track, this.S(4)), this.S(2)); g.FillPath(rail, railPath);
            using var ink = new SolidBrush(ShelfPaint.Ruler);
            using var inkPath = FieldPaint.Shape(new Rectangle(inner.Left, y, filled, this.S(4)), this.S(2)); g.FillPath(ink, inkPath);
        }
        g.SmoothingMode = SmoothingMode.Default;
    }
}

internal static class ShelfPaint
{
    /// <summary>The ruler's ink: one hue for a magnitude, never a status colour; a lighter step of the brand colour than the
    /// chosen tile's marker. Checked with the dataviz palette script: lightness and chroma inside the band, 6.9:1 on white,
    /// 5.4:1 on the ruler's grey track, 5.9:1 on a chosen tile.</summary>
    internal static readonly Color Ruler = ColorTranslator.FromHtml("#963A5E");
}

/// <summary>What the ruler on a tile measures, drawn with a sample ruler: "ngày máy ở cửa hàng · đầy thước = 7 ngày".</summary>
internal sealed class RulerLegend : Control
{
    private string text = "";
    internal RulerLegend(string name)
    {
        Name = name; TabStop = false; BackColor = Ui.Paper; AccessibleRole = AccessibleRole.StaticText;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string Words { get => text; set { if (text == value) return; text = value; AccessibleName = value; Invalidate(); } }
    internal int PreferredWidth => this.S(44) + TextRenderer.MeasureText(text, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(4);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var y = Height / 2 - this.S(2);
        using (var rail = new SolidBrush(Ui.Line)) using (var path = FieldPaint.Shape(new Rectangle(0, y, this.S(36), this.S(4)), this.S(2))) g.FillPath(rail, path);
        using (var ink = new SolidBrush(ShelfPaint.Ruler)) using (var path = FieldPaint.Shape(new Rectangle(0, y, this.S(22), this.S(4)), this.S(2))) g.FillPath(ink, path);
        Kit.Draw(g, text, Kit.Small, new Rectangle(this.S(44), 0, Math.Max(10, Width - this.S(44)), Height), Ui.Muted);
    }
}
