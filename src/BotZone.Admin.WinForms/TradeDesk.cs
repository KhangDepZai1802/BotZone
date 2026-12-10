using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>One trade-in request in the strip above the desk.</summary>
/// <param name="Title">Who: the customer, or the devices where the role may not see names. Shorter forms follow after
/// "|", longest first, as for <paramref name="Line2"/>.</param>
/// <param name="Line2">The devices and how they came. Shorter forms follow after "|", longest first; the chip draws the
/// first that fits whole.</param>
/// <param name="Age">How long it has waited at this step, or the day it finished.</param>
/// <param name="Spoken">The chip read aloud.</param>
internal sealed record StripChip(string Key, object Source, string Title, string Line2, string Pill, Tone PillTone, string Age, string Spoken);

/// <summary>
/// A thin strip of requests, side by side: the reader's own work first, then the longest waiting. It scrolls sideways
/// when the requests do not fit; arrows at its ends say there is more and move it a page. Left and right choose; Enter
/// opens the case.
/// </summary>
internal sealed class CaseStrip : Control
{
    private List<StripChip> chips = [];
    private int index = -1, hover = -1, offset;
    internal CaseStrip(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Paper;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }
    internal event Action? Picked;
    internal event Action? Opened;
    internal bool ByMouse { get; private set; }
    internal IReadOnlyList<StripChip> Chips => chips;
    internal StripChip? Current => index >= 0 && index < chips.Count ? chips[index] : null;
    internal int PreferredHeight => this.S(84);
    internal int ChipWidth => this.S(236);
    private int Gap => this.S(8);
    private int Edge => this.S(30);
    private int Content => chips.Count == 0 ? 0 : chips.Count * (ChipWidth + Gap) - Gap;
    /// <summary>The strip holds more requests than it shows.</summary>
    internal bool More => Content > Width;
    internal bool MoreLeft => More && offset > 0;
    internal bool MoreRight => More && offset < Content - Width;

    internal void Fill(IReadOnlyList<StripChip> items, string? keep = null)
    {
        var key = keep ?? Current?.Key;
        chips = items.ToList();
        index = key is null ? -1 : chips.FindIndex(c => c.Key == key);
        if (index < 0 && chips.Count > 0) index = 0;
        if (index <= 0) offset = 0;
        Clamp(); Reveal(); Describe(); Invalidate();
    }
    /// <summary>Chooses a request by key; false when the strip does not hold it.</summary>
    internal bool SelectKey(string key, bool notify = true)
    {
        ByMouse = false;
        var i = chips.FindIndex(c => c.Key == key);
        if (i < 0) return false;
        Choose(i, notify);
        return true;
    }
    internal Rectangle ChipBounds(string key) => chips.FindIndex(c => c.Key == key) is var i and >= 0 ? Place(i) : Rectangle.Empty;
    /// <summary>True when a word on the chip would end in an ellipsis.</summary>
    internal bool Clipped(string key)
    {
        var i = chips.FindIndex(c => c.Key == key);
        if (i < 0) return false;
        var chip = chips[i];
        var inner = Inner(Place(i));
        var age = Measure(chip.Age, Kit.SmallStrong);
        return Measure(Title(chip, inner.Width - age - this.S(8)), Kit.Strong) > inner.Width - age - this.S(8) || Measure(Line2(chip, inner.Width), Kit.Small) > inner.Width
            || Measure(chip.Pill, Kit.SmallStrong) + this.S(16) > inner.Width;
    }
    internal string DrawnLine2(string key) => chips.FindIndex(c => c.Key == key) is var i and >= 0 ? Line2(chips[i], Inner(Place(i)).Width) : "";
    internal string DrawnTitle(string key) => chips.FindIndex(c => c.Key == key) is var i and >= 0 ? Title(chips[i], Inner(Place(i)).Width - Measure(chips[i].Age, Kit.SmallStrong) - this.S(8)) : "";
    private static string Line2(StripChip chip, int width) => Fit(chip.Line2, Kit.Small, width);
    private static string Title(StripChip chip, int width) => Fit(chip.Title, Kit.Strong, width);
    private static string Fit(string text, Font font, int width)
    {
        var forms = text.Split('|');
        return forms.FirstOrDefault(f => Measure(f, font) <= width) ?? forms[^1];
    }
    private static int Measure(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    private Rectangle Place(int i) => new(i * (ChipWidth + Gap) - offset, 0, ChipWidth, Height - 1);
    private Rectangle Inner(Rectangle place) => Rectangle.FromLTRB(place.Left + this.S(12), place.Top + this.S(9), place.Right - this.S(10), place.Bottom - this.S(9));
    private void Clamp() => offset = Math.Clamp(offset, 0, Math.Max(0, Content - Width));
    // Keeps the chosen request clear of the arrows at either end.
    private void Reveal()
    {
        if (index < 0 || Width <= 0) return;
        var place = Place(index);
        var left = More && index > 0 ? Edge : 0;
        var right = Width - (More && index < chips.Count - 1 ? Edge : 0);
        if (place.Left < left) offset -= left - place.Left;
        else if (place.Right > right) offset += place.Right - right;
        Clamp();
    }
    private void Scroll(int pixels) { offset += pixels; Clamp(); Invalidate(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Clamp(); Reveal(); }

    // ------------------------------------------------------------------ choosing
    private void Choose(int i, bool notify = true)
    {
        if (chips.Count == 0) return;
        index = Math.Clamp(i, 0, chips.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify) Picked?.Invoke();
    }
    private void Describe() => AccessibleDescription = Current is { } chip ? $"{chip.Spoken}. Hồ sơ {index + 1} trên {chips.Count}." : "Không có hồ sơ";
    private int At(Point p) { for (var i = 0; i < chips.Count; i++) if (Place(i).Contains(p)) return i; return -1; }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        ByMouse = false;
        switch (e.KeyCode)
        {
            case Keys.Left: Choose(index - 1); break;
            case Keys.Right: Choose(index + 1); break;
            case Keys.Home: Choose(0); break;
            case Keys.End: Choose(chips.Count - 1); break;
            case Keys.Enter: if (Current is not null) Opened?.Invoke(); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        // The arrows at the ends move the strip a page; they never choose the request beneath them.
        if (MoreLeft && e.X < Edge) { Scroll(-(Width - Edge * 2)); return; }
        if (MoreRight && e.X > Width - Edge) { Scroll(Width - Edge * 2); return; }
        var i = At(e.Location);
        if (i < 0) return;
        ByMouse = true;
        if (e.Clicks == 2 && i == index) { Opened?.Invoke(); return; }
        Choose(i);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var edge = MoreLeft && e.X < Edge || MoreRight && e.X > Width - Edge;
        var i = edge ? -1 : At(e.Location);
        Cursor = i >= 0 || edge ? Cursors.Hand : Cursors.Default;
        if (i == hover) return; hover = i; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!More) return;
        Scroll(-Math.Sign(e.Delta) * (ChipWidth + Gap));
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ------------------------------------------------------------------ painting
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        for (var i = 0; i < chips.Count; i++)
        {
            var place = Place(i);
            if (place.Right < 0 || place.Left > Width) continue;
            PaintChip(g, chips[i], place, i == index, i == hover, i == index && Focused && ShowFocusCues);
        }
        if (MoreLeft) PaintEdge(g, true);
        if (MoreRight) PaintEdge(g, false);
    }
    private void PaintChip(Graphics g, StripChip chip, Rectangle area, bool chosen, bool hovered, bool focus)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(area, this.S(8)))
        {
            using var fill = new SolidBrush(chosen ? Ui.Soft : Ui.Surface); g.FillPath(fill, path);
            using var edge = new Pen(chosen ? Ui.Primary : hovered ? Ui.ControlBorder : Ui.Line, chosen ? 1.6f * DeviceDpi / 96f : 1f); g.DrawPath(edge, path);
            if (focus) { using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
        }
        if (chosen) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, area.Left + 1, area.Top + this.S(10), this.S(3), area.Height - this.S(20)); }
        var inner = Inner(area);
        var age = Measure(chip.Age, Kit.SmallStrong);
        Kit.Draw(g, Title(chip, inner.Width - age - this.S(8)), Kit.Strong, new Rectangle(inner.Left, inner.Top, Math.Max(10, inner.Width - age - this.S(8)), this.S(21)), Ui.Ink);
        Kit.Draw(g, chip.Age, Kit.SmallStrong, new Rectangle(inner.Right - age, inner.Top, age, this.S(21)), Ui.Muted, TextFormatFlags.Right);
        Kit.Draw(g, Line2(chip, inner.Width), Kit.Small, new Rectangle(inner.Left, inner.Top + this.S(21), inner.Width, this.S(19)), Ui.Muted);
        if (chip.Pill.Length > 0) BoardPaint.Pill(g, this, chip.Pill, chip.PillTone, inner.Left, inner.Top + this.S(52), inner.Width, chosen && chip.PillTone == Tone.Accent ? Ui.Surface : null);
        g.SmoothingMode = SmoothingMode.Default;
    }
    // A fade over the cut-off chip and a round arrow: more requests lie that way.
    private void PaintEdge(Graphics g, bool left)
    {
        var band = left ? new Rectangle(0, 0, Edge + this.S(8), Height) : new Rectangle(Width - Edge - this.S(8), 0, Edge + this.S(8), Height);
        using (var fade = new LinearGradientBrush(new Rectangle(band.X - 1, 0, band.Width + 2, Height), left ? BackColor : Color.FromArgb(0, BackColor), left ? Color.FromArgb(0, BackColor) : BackColor, LinearGradientMode.Horizontal))
            g.FillRectangle(fade, band);
        var d = this.S(26);
        var circle = new Rectangle(left ? this.S(2) : Width - d - this.S(2), Height / 2 - d / 2, d, d);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(Ui.Surface)) g.FillEllipse(fill, circle);
        using (var edge = new Pen(Ui.ControlBorder)) g.DrawEllipse(edge, circle);
        var c = new Point(circle.Left + d / 2, circle.Top + d / 2); var s = this.S(4);
        using (var pen = new Pen(Ui.Ink, Math.Max(1.5f, 1.6f * DeviceDpi / 96f)))
            g.DrawLines(pen, left ? new Point[] { new(c.X + s / 2, c.Y - s), new(c.X - s / 2, c.Y), new(c.X + s / 2, c.Y + s) } : new Point[] { new(c.X - s / 2, c.Y - s), new(c.X + s / 2, c.Y), new(c.X - s / 2, c.Y + s) });
        g.SmoothingMode = SmoothingMode.Default;
    }
}

/// <summary>
/// One device on the desk: what it is, what the customer declared beside what the warehouse found, both notes, and for
/// those who price, where the offer stands against the trade-in price cap. Choosing it shows its photos beside the desk.
/// </summary>
internal sealed class DeviceSheet : Panel
{
    internal string Key { get; }
    internal Label Head { get; } = Kit.Text("", Kit.Strong);
    internal Label Sub { get; } = Kit.Text("", Kit.Small, Ui.Muted);
    internal Label Note { get; } = Kit.Text("", Kit.Small, Ui.Ink);
    internal FactTable Compare { get; } = new("tradeCompare");
    internal PriceRuler Price { get; } = new("tradePrice");
    private string pill = ""; private Tone tone;
    private bool chosen, marked;
    internal event Action<DeviceSheet>? Picked;
    internal DeviceSheet(string key)
    {
        Key = key; Name = "tradeDevice"; BackColor = Ui.Surface; TabStop = true; AccessibleRole = AccessibleRole.Grouping;
        SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        foreach (var label in new[] { Head, Sub, Note }) { label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
        Controls.AddRange([Head, Sub, Price, Compare, Note]);
        foreach (Control c in Controls) c.MouseDown += (_, _) => Pick();
    }
    internal string PillText => pill;
    internal void SetPill(string text, Tone kind) { pill = text; tone = kind; Invalidate(); }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Chosen { get => chosen; set { if (chosen == value) return; chosen = value; Invalidate(); } }
    /// <summary>More than one device on the desk: the chosen one carries the marker.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Marked { get => marked; set { if (marked == value) return; marked = value; Invalidate(); } }
    private int PillWidth => pill.Length == 0 ? 0 : TextRenderer.MeasureText(pill, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(16);
    /// <summary>Lays the sheet out for this width and returns its height.</summary>
    internal int Arrange(int width)
    {
        var pad = this.S(16);
        var inner = Math.Max(60, width - pad * 2);
        int Wrap(Label label, int lines, int room)
        {
            var one = TextRenderer.MeasureText("Ag", label.Font).Height;
            var height = TextRenderer.MeasureText(label.Text.Length == 0 ? " " : label.Text, label.Font, new Size(room, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            return Math.Min(height, one * lines) + this.S(2);
        }
        var y = this.S(12);
        var headRoom = inner - (pill.Length > 0 ? PillWidth + this.S(10) : 0);
        var head = Math.Max(this.S(24), Wrap(Head, 2, headRoom));
        Head.SetBounds(pad, y, headRoom, head); y += head;
        Sub.Visible = Sub.Text.Length > 0;
        if (Sub.Visible) { var h = Wrap(Sub, 2, inner); Sub.SetBounds(pad, y, inner, h); y += h; }
        y += this.S(8);
        // The price first: where the offer stands against the cap is what the desk decides; the comparison is why.
        if (Price.Visible) { var h = Price.Measure(); Price.SetBounds(pad, y, inner, h); y += h + this.S(8); }
        Compare.Visible = Compare.Facts.Count > 0;
        if (Compare.Visible) { var h = Compare.Measure(); Compare.SetBounds(pad, y, inner, h); y += h + this.S(8); }
        Note.Visible = Note.Text.Length > 0;
        if (Note.Visible) { var h = Wrap(Note, 6, inner); Note.SetBounds(pad, y, inner, h); y += h + this.S(8); }
        return y + this.S(4);
    }
    private void Pick() { if (!Focused && CanFocus) Focus(); else Picked?.Invoke(this); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); Picked?.Invoke(this); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Pick(); }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Surface)) g.FillRectangle(outside, ClientRectangle);
        if (Width < 4 || Height < 4) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var face = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(face, this.S(10)))
        {
            using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path);
            var strong = chosen && marked;
            using var edge = new Pen(strong ? Ui.Primary : Ui.Line, strong ? 1.6f * DeviceDpi / 96f : 1f); g.DrawPath(edge, path);
            if (Focused && ShowFocusCues) { using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
        }
        if (chosen && marked) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, 1, this.S(12), this.S(3), Height - this.S(24)); }
        if (pill.Length > 0) BoardPaint.Pill(g, this, pill, tone, Width - this.S(16) - PillWidth, this.S(12) + this.S(12), PillWidth);
        g.SmoothingMode = SmoothingMode.Default;
    }
}

/// <summary>
/// Where an offer stands against the trade-in price cap: a thin track from nothing to the largest amount on the desk,
/// filled up to the offer, a tick at the cap, and the part above the cap in amber. The amounts and what they mean are
/// written above and below the track, so nothing rests on colour alone.
/// </summary>
internal sealed class PriceRuler : Control
{
    private string lead = "", status = "";
    private long? offer, cap;
    private long scale = 1;
    private Tone tone;
    internal PriceRuler(string name)
    {
        Name = name; TabStop = false; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Graphic;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    internal long? Offer => offer;
    internal long? Cap => cap;
    internal long Range => scale;
    internal string Lead => lead;
    internal string Status => status;
    /// <param name="leadText">What the amount on the left is: "Báo giá", "Đã cấp số dư".</param>
    /// <param name="range">The amount at the end of the track, shared by every device on the desk.</param>
    internal void Set(string leadText, long? amount, long? ceiling, long range, string words, Tone kind)
    {
        lead = leadText; offer = amount; cap = ceiling; scale = Math.Max(1, range); status = words; tone = kind;
        AccessibleName = string.Join(". ", new[] { LeftText(0), RightText(0), status }.Where(x => x.Length > 0));
        Invalidate();
    }
    internal int Measure() => this.S(status.Length > 0 ? 68 : 46);
    private static string Vnd(long value) => Kit.N(value) + " ₫";
    // Longest form first; the narrower forms drop the words, never the amounts.
    private string LeftText(int form) => offer is { } v ? form == 0 ? $"{lead} {Vnd(v)}" : Vnd(v) : form == 0 ? "Chưa báo giá" : "Chưa có giá";
    private string RightText(int form) => cap is { } c ? form == 0 ? $"Giá trần {Vnd(c)}" : $"trần {Vnd(c)}" : form == 0 ? "Chưa có giá trần" : "Chưa có trần";
    private static int Wide(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    private int Form => Enumerable.Range(0, 2).FirstOrDefault(f => Wide(LeftText(f), Kit.SmallStrong) + Wide(RightText(f), Kit.Small) + this.S(16) <= Width, 1);
    internal string DrawnLeft => LeftText(Form);
    internal string DrawnRight => RightText(Form);
    /// <summary>True when the two amounts or the sentence under the track would be cut.</summary>
    internal bool Clipped => Wide(LeftText(1), Kit.SmallStrong) + Wide(RightText(1), Kit.Small) + this.S(16) > Width || Wide(status, Kit.Small) > Width;
    private Rectangle Track => new(0, this.S(30), Math.Max(1, Width - 1), this.S(6));
    private int At(long value) => Track.Left + (int)Math.Round(Track.Width * Math.Clamp(value / (double)scale, 0, 1));
    /// <summary>Where the offer ends and the cap stands on the track, and its length, in pixels; -1 where there is none.</summary>
    internal (int Offer, int Cap, int Track) Marks => (offer is { } v ? At(v) - Track.Left : -1, cap is { } c ? At(c) - Track.Left : -1, Track.Width);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        var form = Form;
        var right = RightText(form);
        var rightWidth = Wide(right, Kit.Small);
        Kit.Draw(g, LeftText(form), Kit.SmallStrong, new Rectangle(0, 0, Math.Max(10, Width - rightWidth - this.S(12)), this.S(22)), offer is null ? Ui.Muted : Ui.Ink);
        Kit.Draw(g, right, Kit.Small, new Rectangle(Width - rightWidth, 0, rightWidth, this.S(22)), Ui.Muted, TextFormatFlags.Right);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = Track;
        using (var rail = new SolidBrush(Ui.Line)) using (var path = FieldPaint.Shape(track, this.S(3))) g.FillPath(rail, path);
        if (offer is { } v && v > 0)
        {
            var within = cap is { } c0 ? Math.Min(v, c0) : v;
            var end = At(within);
            if (end > track.Left) using (var ink = new SolidBrush(ShelfPaint.Ruler)) using (var path = FieldPaint.Shape(Rectangle.FromLTRB(track.Left, track.Top, Math.Max(track.Left + this.S(4), end), track.Bottom), this.S(3))) g.FillPath(ink, path);
            // Above the cap: amber, after a surface gap at the cap so the two parts never read as one bar.
            if (cap is { } c1 && v > c1)
            {
                var from = At(c1) + this.S(2);
                var to = Math.Max(from + this.S(4), At(v));
                using var over = new SolidBrush(DeskPaint.OverCap);
                using var path = FieldPaint.Shape(Rectangle.FromLTRB(from, track.Top, to, track.Bottom), this.S(3));
                g.FillPath(over, path);
            }
        }
        g.SmoothingMode = SmoothingMode.Default;
        if (cap is { } c)
        {
            var x = Math.Min(At(c), Width - this.S(2));
            using var tick = new SolidBrush(Ui.Ink);
            g.FillRectangle(tick, x - this.S(1), track.Top - this.S(6), this.S(2), track.Height + this.S(12));
        }
        if (status.Length > 0) Kit.Draw(g, status, Kit.Small, new Rectangle(0, this.S(44), Width, this.S(22)), tone == Tone.Neutral ? Ui.Muted : Kit.Ink(tone));
    }
}

internal static class DeskPaint
{
    /// <summary>The part of an offer above the cap. Checked with the dataviz palette script beside <see cref="ShelfPaint.Ruler"/>:
    /// lightness and chroma inside the band, ΔE 17.4 to it (14.6 for red-green colour blindness), 4.5:1 on white and
    /// 3.5:1 on the grey track. Always named in words under the track ("Vượt trần …").</summary>
    internal static readonly Color OverCap = ColorTranslator.FromHtml("#A66A00");
}
