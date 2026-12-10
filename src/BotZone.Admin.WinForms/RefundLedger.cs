using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>The two inks of the refund ledger. Checked as a pair with the dataviz palette script: lightness and chroma inside
/// the band, ΔE 21.4 apart (12.8 for red-green colour blindness), both above 3:1 on white. Every bar is written out in words
/// beside it, so neither ink carries meaning alone.</summary>
internal static class LedgerPaint
{
    /// <summary>Money still owed to the customer: the same ink as the magnitude ruler of Care.</summary>
    internal static Color Owed => ShelfPaint.Ruler;
    /// <summary>Money already given back.</summary>
    internal static readonly Color Refunded = ColorTranslator.FromHtml("#2E78B0");
}

/// <summary>One source of refunds in the band: what it adds up to in the open group.</summary>
/// <param name="Key">The source label, as the ledger names it; empty for the cell that gathers the sources that do not fit.</param>
/// <param name="Note">Said under the amount when there is no amount, e.g. "chờ xác nhận".</param>
internal sealed record BandSource(string Key, string Title, long Amount, int Count, string Note);

/// <summary>
/// The band above the ledger: the total of the open group, then one cell per source with its amount and a bar on a scale
/// shared by every cell. Choosing a cell shows only that source in the ledger; choosing it again shows them all. Left and
/// right move between cells; Enter or Space chooses.
/// </summary>
internal sealed class SourceBand : Control
{
    private IReadOnlyList<BandSource> sources = [];
    private string caption = "", figure = "", sub = "";
    private Color ink = LedgerPaint.Owed;
    private bool bars = true;
    private int index = -1, hover = -1;
    internal SourceBand(string name)
    {
        Name = name; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Paper;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }
    /// <summary>Raised with the chosen source, or "" when the ledger shows them all again.</summary>
    internal event Action<string>? Chose;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string Chosen { get; private set; } = "";
    internal string Caption => caption;
    internal string Figure => figure;
    internal string Sub => sub;
    internal Color Ink => ink;
    internal bool Bars => bars;
    internal IReadOnlyList<BandSource> Sources => sources;
    internal int PreferredHeight => this.S(84);
    private int Pad => this.S(14);
    private int HeroWidth => Math.Min(this.S(this.Logical(Width) < 760 ? 176 : 240), Width / 2);
    private int MinCell => this.S(128);

    internal void Fill(string caption, string figure, string sub, IReadOnlyList<BandSource> items, Color ink, bool bars)
    {
        this.caption = caption; this.figure = figure; this.sub = sub; this.ink = ink; this.bars = bars;
        sources = items.ToList();
        if (Chosen.Length > 0 && !sources.Any(s => s.Key == Chosen)) Chosen = "";
        index = Math.Clamp(index, -1, Cells.Count - 1);
        Describe(); Invalidate();
    }
    /// <summary>Chooses a source (or "" for all) the way a click does.</summary>
    internal void Choose(string key, bool notify = true)
    {
        Chosen = Chosen == key ? "" : key;
        Describe(); Invalidate();
        if (notify) Chose?.Invoke(Chosen);
    }
    internal void Reset() { Chosen = ""; Describe(); Invalidate(); }
    /// <summary>A cell can be chosen when the group has more than one source; the gathered cell never can.</summary>
    private bool Choosable(BandSource s) => s.Key.Length > 0 && sources.Count > 1;

    // ------------------------------------------------------------------ geometry
    /// <summary>The cells drawn, left to right; sources that do not fit are gathered in a last cell.</summary>
    internal IReadOnlyList<(BandSource Source, Rectangle Bounds)> Cells
    {
        get
        {
            if (sources.Count == 0 || Width <= 0) return [];
            var left = HeroWidth;
            var room = Width - left;
            var fits = Math.Max(1, room / MinCell);
            var shown = sources.Count <= fits ? sources.ToList() : sources.Take(fits - 1).ToList();
            if (sources.Count > fits)
            {
                var rest = sources.Skip(fits - 1).ToList();
                shown.Add(new BandSource("", $"{rest.Count} nguồn khác", rest.Sum(x => x.Amount), rest.Sum(x => x.Count), ""));
            }
            var width = room / shown.Count;
            return shown.Select((s, i) => (s, new Rectangle(left + i * width, 0, i == shown.Count - 1 ? Width - left - i * width : width, Height))).ToList();
        }
    }
    internal Rectangle HeroBounds => new(0, 0, HeroWidth, Height);
    private Rectangle Inner(Rectangle cell) => Rectangle.FromLTRB(cell.Left + Pad, cell.Top + this.S(10), cell.Right - this.S(12), cell.Bottom - this.S(10));
    private long Largest => Cells.Count == 0 ? 0 : Cells.Max(c => c.Source.Amount);
    /// <summary>The drawn length of a cell's bar, for checking the shared scale.</summary>
    internal int BarWidth(string key)
    {
        var cell = Cells.FirstOrDefault(c => c.Source.Key == key);
        return cell.Source is null || !bars ? 0 : Bar(BarRoom(key), cell.Source.Amount);
    }
    // The count sits at the end of the bar's line; every bar leaves room for the widest count, so all share one scale.
    private int CountRoom => Cells.Select(c => Measure(Count(c.Source), Kit.Small)).DefaultIfEmpty().Max() + this.S(8);
    private int SharedRoom => Cells.Count == 0 ? 0 : Math.Max(0, Cells.Min(c => Inner(c.Bounds).Width) - CountRoom);
    internal int BarRoom(string key) => Cells.Any(c => c.Source.Key == key) ? SharedRoom : 0;
    private int Bar(int room, long amount) => amount <= 0 || Largest <= 0 ? 0 : Math.Max(this.S(3), (int)Math.Round(room * (double)amount / Largest));
    private string Count(BandSource s) => Kit.N(s.Count) + " khoản";
    private static int Measure(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    private static string Fit(string text, Font font, int width)
    {
        var forms = text.Split('|');
        return forms.FirstOrDefault(f => Measure(f, font) <= width) ?? forms[^1];
    }
    internal static readonly Font FigureFont = new("Segoe UI Semibold", 15f);
    internal string DrawnSub => Fit(sub, Kit.Small, Inner(HeroBounds).Width);
    /// <summary>True when a word in the cell (or the total, for "") would end cut.</summary>
    internal bool Clipped(string key)
    {
        if (key == "#hero")
        {
            var w = Inner(HeroBounds).Width;
            return Measure(caption, Kit.SmallStrong) > w || Measure(figure, FigureFont) > w || Measure(DrawnSub, Kit.Small) > w;
        }
        var cell = Cells.FirstOrDefault(c => c.Source.Key == key);
        if (cell.Source is null) return false;
        var inner = Inner(cell.Bounds);
        return Measure(cell.Source.Title, Kit.Strong) > inner.Width || Measure(Amount(cell.Source), Kit.Strong) > inner.Width || Measure(Count(cell.Source), Kit.Small) > inner.Width;
    }
    private static string Amount(BandSource s) => s.Amount > 0 || s.Note.Length == 0 ? Kit.N(s.Amount) + " ₫" : s.Note;

    // ------------------------------------------------------------------ choosing
    private void Describe()
    {
        AccessibleName = $"{caption} {figure}. {sub.Split('|')[0]}";
        var cells = Cells;
        var current = index >= 0 && index < cells.Count ? cells[index].Source : null;
        AccessibleDescription = current is null
            ? Chosen.Length > 0 ? $"Đang chỉ xem nguồn {Chosen}." : "Theo nguồn: " + string.Join(", ", sources.Select(s => $"{s.Title} {Amount(s)}, {Count(s)}"))
            : $"{current.Title}, {Amount(current)}, {Count(current)}. Nguồn {index + 1} trên {cells.Count}." + (current.Key == Chosen && Chosen.Length > 0 ? " Đang chỉ xem nguồn này, chọn lại để xem tất cả." : "");
    }
    private int At(Point p) { var cells = Cells; for (var i = 0; i < cells.Count; i++) if (cells[i].Bounds.Contains(p)) return i; return -1; }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.Enter or Keys.Space or Keys.Escape || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var cells = Cells;
        switch (e.KeyCode)
        {
            case Keys.Left: index = Math.Max(0, index - 1); break;
            case Keys.Right: index = Math.Min(cells.Count - 1, index + 1); break;
            case Keys.Home: index = 0; break;
            case Keys.End: index = cells.Count - 1; break;
            case Keys.Enter or Keys.Space when index >= 0 && index < cells.Count && Choosable(cells[index].Source): Choose(cells[index].Source.Key); break;
            case Keys.Escape when Chosen.Length > 0: Choose(Chosen); break;
            default: return;
        }
        Describe(); Invalidate();
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); if (index < 0 && Cells.Count > 0) index = Math.Max(0, Cells.ToList().FindIndex(c => c.Source.Key == Chosen)); Describe(); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var i = At(e.Location);
        if (i < 0) return;
        var cell = Cells[i].Source;
        if (!Choosable(cell)) return;
        index = i;
        Choose(cell.Key);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = At(e.Location);
        Cursor = i >= 0 && Choosable(Cells[i].Source) ? Cursors.Hand : Cursors.Default;
        if (i == hover) return; hover = i; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); index = Math.Min(index, Cells.Count - 1); }

    // ------------------------------------------------------------------ painting
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var frame = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(frame, this.S(8))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(Ui.Line); g.DrawPath(edge, path); }
        var hero = Inner(HeroBounds);
        Kit.Draw(g, caption, Kit.SmallStrong, new Rectangle(hero.Left, hero.Top, hero.Width, this.S(19)), Ui.Muted);
        Kit.Draw(g, figure, FigureFont, new Rectangle(hero.Left, hero.Top + this.S(18), hero.Width, this.S(30)), Ui.Ink);
        Kit.Draw(g, DrawnSub, Kit.Small, new Rectangle(hero.Left, hero.Bottom - this.S(19), hero.Width, this.S(19)), Ui.Muted);
        var cells = Cells;
        for (var i = 0; i < cells.Count; i++)
        {
            var (s, place) = cells[i];
            var chosen = s.Key.Length > 0 && s.Key == Chosen;
            var face = Rectangle.FromLTRB(place.Left + this.S(4), this.S(5), place.Right - (i == cells.Count - 1 ? this.S(5) : this.S(4)), Height - this.S(6));
            if (chosen || i == hover && Choosable(s))
            {
                using var path = FieldPaint.Shape(face, this.S(6)); using var fill = new SolidBrush(chosen ? Ui.Soft : Ui.Paper); g.FillPath(fill, path);
                if (chosen) { using var edge = new Pen(Ui.Primary, 1.6f * DeviceDpi / 96f); g.DrawPath(edge, path); }
            }
            else { using var divider = new Pen(Ui.Line); g.DrawLine(divider, place.Left, this.S(14), place.Left, Height - this.S(14)); }
            if (Focused && ShowFocusCues && i == index) { using var path = FieldPaint.Shape(face, this.S(6)); using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
            var inner = Inner(place);
            // The source, its amount, then the bar on the shared scale with the count at the end of its line.
            Kit.Draw(g, s.Title, Kit.Strong, new Rectangle(inner.Left, inner.Top, inner.Width, this.S(21)), Ui.Ink);
            var amount = Amount(s);
            Kit.Draw(g, amount, s.Amount > 0 ? Kit.Strong : Kit.Small, new Rectangle(inner.Left, inner.Top + this.S(21), inner.Width, this.S(21)), s.Amount > 0 ? Ui.Ink : Ui.Muted);
            var line = new Rectangle(inner.Left, inner.Bottom - this.S(19), inner.Width, this.S(19));
            var length = bars ? Bar(SharedRoom, s.Amount) : 0;
            if (length > 0)
            {
                var bar = new Rectangle(inner.Left, line.Top + line.Height / 2 - this.S(3), length, this.S(6));
                using var path = FieldPaint.Shape(bar, this.S(3)); using var fill = new SolidBrush(ink); g.FillPath(fill, path);
            }
            var count = Count(s);
            var countLeft = bars ? inner.Left + length + this.S(8) : inner.Left;
            Kit.Draw(g, count, Kit.Small, new Rectangle(countLeft, line.Top, Math.Max(10, inner.Right - countLeft), line.Height), Ui.Muted);
        }
        g.SmoothingMode = SmoothingMode.Default;
    }
}

/// <summary>What the bars in the ledger mean, drawn with the same inks: "▬ còn hoàn ▬ đã hoàn · dài theo số khách đã trả".</summary>
internal sealed class LedgerLegend : Control
{
    internal LedgerLegend(string name)
    {
        Name = name; TabStop = false; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = "Chú giải thanh: màu đậm là còn hoàn, màu xanh là đã hoàn, thanh dài theo số khách đã trả";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
    }
    private static readonly (string Text, Func<Color> Ink)[] Parts = [("Còn hoàn", () => LedgerPaint.Owed), ("Đã hoàn", () => LedgerPaint.Refunded)];
    private const string Note = "dài theo số khách đã trả";
    private static int Measure(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    private int Swatch => this.S(16);
    /// <summary>The full legend's width; the scale note goes first when space runs short.</summary>
    internal int PreferredWidth => Parts.Sum(k => Swatch + this.S(6) + Measure(k.Text, Kit.Small) + this.S(14)) + Measure(Note, Kit.Small);
    internal int ShortWidth => Parts.Sum(k => Swatch + this.S(6) + Measure(k.Text, Kit.Small) + this.S(14)) - this.S(14);
    internal bool ShowsScale => Width >= PreferredWidth;
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var x = Math.Max(0, Width - (ShowsScale ? PreferredWidth : ShortWidth));
        foreach (var (text, color) in Parts)
        {
            var bar = new Rectangle(x, Height / 2 - this.S(3), Swatch, this.S(6));
            using (var path = FieldPaint.Shape(bar, this.S(3))) { using var fill = new SolidBrush(color()); g.FillPath(fill, path); }
            x += Swatch + this.S(6);
            var w = Measure(text, Kit.Small);
            Kit.Draw(g, text, Kit.Small, new Rectangle(x, 0, w, Height), Ui.Muted);
            x += w + this.S(14);
        }
        if (ShowsScale) Kit.Draw(g, Note, Kit.Small, new Rectangle(x, 0, Measure(Note, Kit.Small), Height), Ui.Muted);
        g.SmoothingMode = SmoothingMode.Default;
    }
}
