using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>
/// The audit trail as a journal (D79): one day under another, newest first. Each event takes two lines: the time to the
/// second, what was done and on which record, then who did it and why; what it ended in sits on the right. The day
/// heading counts every event of that day under the filters, not only the ones loaded. Up and down move between events
/// (headings are skipped), Enter opens the record. The chosen event is kept across refills by its id.
/// </summary>
internal sealed class AuditJournal : Control
{
    private readonly SlimBar bar = new();
    private List<AuditEvent> events = [];
    private Dictionary<DateTime, int> dayTotals = [];
    private readonly List<(int Top, int Height, int Event, DateTime Day)> entries = [];
    private readonly List<int> eventEntry = [];
    private int index = -1, hover = -1, offset, outcomeNatural;
    internal AuditJournal(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); ReachedEnd(); };
    }
    internal event Action<AuditEvent>? Picked, Opened;
    /// <summary>Raised when the last event comes into view, so the page can read the next ones.</summary>
    internal event Action? NearEnd;
    internal bool ByMouse { get; private set; }
    internal IReadOnlyList<AuditEvent> Items => events;
    internal int Index => index;
    internal AuditEvent? Current => index >= 0 && index < events.Count ? events[index] : null;
    internal string? SelectedKey => Current?.Id;
    internal int DayCount => entries.Count(e => e.Event < 0);

    private int Pad => this.S(6);
    private int RowHeight => this.S(58);
    private int HeadHeight => this.S(36);
    private int ContentHeight => entries.Count == 0 ? 0 : entries[^1].Top + entries[^1].Height + Pad;

    /// <param name="reveal">False when events were added below (loading further): the view stays where the reader scrolled.</param>
    internal void Fill(IReadOnlyList<AuditEvent> items, Dictionary<DateTime, int> totals, string? keep = null, bool reveal = true)
    {
        var key = keep ?? Current?.Id;
        events = items.ToList(); dayTotals = totals;
        entries.Clear(); eventEntry.Clear();
        var y = Pad;
        foreach (var day in events.Select((e, i) => (e, i)).GroupBy(x => x.e.Day))
        {
            entries.Add((y, HeadHeight, -1, day.Key)); y += HeadHeight;
            foreach (var (_, i) in day) { eventEntry.Add(entries.Count); entries.Add((y, RowHeight, i, day.Key)); y += RowHeight; }
        }
        using (var g = CreateGraphics()) outcomeNatural = events.Select(e => Measure(g, AuditText.Outcome(e).Text, Kit.SmallStrong)).DefaultIfEmpty(0).Max();
        index = key is null ? -1 : events.FindIndex(e => e.Id == key);
        if (index < 0 && events.Count > 0) index = 0;
        Clamp(); if (reveal) Reveal(); Describe(); Invalidate();
    }
    internal bool SelectKey(string key, bool notify = false)
    {
        ByMouse = false;
        var i = events.FindIndex(e => e.Id == key);
        if (i < 0) return false;
        Choose(i, notify);
        return true;
    }
    private void Choose(int i, bool notify = true)
    {
        if (events.Count == 0) return;
        var before = index;
        index = Math.Clamp(i, 0, events.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify && (before != index || ByMouse) && Current is { } e) Picked?.Invoke(e);
        if (index == events.Count - 1) NearEnd?.Invoke();
    }
    private void Clamp()
    {
        offset = Math.Clamp(offset, 0, Math.Max(0, ContentHeight - Height));
        bar.SetBounds(Width - this.S(10), 0, this.S(10), Height);
        bar.Set(ContentHeight, Height, offset);
    }
    private void ReachedEnd() { if (events.Count > 0 && offset + Height >= ContentHeight - RowHeight) NearEnd?.Invoke(); }
    private void Reveal()
    {
        if (Current is null || Height <= 0) return;
        var place = RowBounds(index);
        if (place.Top < HeadHeight) offset += place.Top - HeadHeight;
        else if (place.Bottom > Height) offset += place.Bottom - Height + Pad;
        Clamp();
    }
    private void Describe() => AccessibleDescription = Current is { } e
        ? string.Join(", ", new[] { AuditText.Action(e), AuditText.SubjectText(e), AuditText.Actor(e), Kit.Moment(e.At), AuditText.Outcome(e).Text }.Where(x => x.Length > 0)) + $". Sự kiện {index + 1} trên {events.Count}."
        : "Không có sự kiện";

    // ------------------------------------------------------------------ geometry, shared by painting and the checks
    private static int Measure(Graphics g, string text, Font font) => text.Length == 0 ? 0 : TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    internal Rectangle RowBounds(int i) { var e = entries[eventEntry[i]]; return new Rectangle(Pad, e.Top - offset, Math.Max(10, Width - Pad * 2 - this.S(8)), e.Height); }
    /// <summary>Where each part of an event goes: time on the left, two lines in the middle, the outcome on the right while it fits.</summary>
    internal (Rectangle Time, Rectangle Top, Rectangle Bottom, Rectangle Outcome) Parts(Rectangle row)
    {
        var inner = Rectangle.FromLTRB(row.Left + this.S(14), row.Top + this.S(8), row.Right - this.S(12), row.Bottom - this.S(8));
        var gap = this.S(12); var time = this.S(62);
        var outcome = outcomeNatural == 0 ? 0 : Math.Clamp(outcomeNatural + this.S(4), this.S(60), this.S(150));
        var withOutcome = outcome > 0 && inner.Width - time - gap - outcome - gap >= this.S(200);
        var right = withOutcome ? inner.Right - outcome - gap : inner.Right;
        var mid = inner.Left + time + gap;
        var half = inner.Height / 2;
        return (new Rectangle(inner.Left, inner.Top, time, half), Rectangle.FromLTRB(mid, inner.Top, right, inner.Top + half), Rectangle.FromLTRB(mid, inner.Top + half, inner.Right, inner.Bottom),
            withOutcome ? new Rectangle(inner.Right - outcome, inner.Top, outcome, half) : Rectangle.Empty);
    }
    /// <summary>What on a line would not show whole: the action label and the time must; the record code is shortened in the middle only when the line has no room for it.</summary>
    internal IReadOnlyList<string> Clipped(int i)
    {
        using var g = CreateGraphics();
        var e = events[i]; var p = Parts(RowBounds(i)); var cut = new List<string>();
        if (Measure(g, AuditText.Clock(e.At), Kit.Small) > p.Time.Width) cut.Add("time");
        if (Measure(g, AuditText.Action(e), Kit.Strong) > p.Top.Width) cut.Add("action");
        var outcome = AuditText.Outcome(e).Text;
        if (p.Outcome.Width > 0 && Measure(g, outcome, Kit.SmallStrong) > p.Outcome.Width) cut.Add("outcome");
        // The code is shortened only when the line has no room for it: measured here from the row itself, not from the paint.
        // Each inset is scaled on its own, as Parts does: S(14 + 12 + 62 + 12) is one pixel short of them at 125 %.
        var subject = AuditText.SubjectText(e); var aw = Math.Min(Measure(g, AuditText.Action(e), Kit.Strong), p.Top.Width);
        var row = RowBounds(i); var free = row.Width - this.S(14) - this.S(12) - this.S(62) - this.S(12) - aw - this.S(10) - (p.Outcome.Width > 0 && outcome.Length > 0 ? Measure(g, outcome, Kit.SmallStrong) + this.S(16) : 0);
        if (subject.Length > 0 && Measure(g, subject, Kit.Body) <= free && SubjectRoom(g, e, p, aw) < Measure(g, subject, Kit.Body)) cut.Add("subject");
        return cut;
    }
    /// <summary>
    /// Room for the record code after the action. The outcome column is as wide as the widest outcome so they line up;
    /// a shorter outcome leaves the rest of its space to the code.
    /// </summary>
    private int SubjectRoom(Graphics g, AuditEvent ev, (Rectangle Time, Rectangle Top, Rectangle Bottom, Rectangle Outcome) p, int actionWidth)
    {
        var said = AuditText.Outcome(ev).Text;
        var edge = p.Outcome.Width == 0 ? p.Top.Right : said.Length == 0 ? p.Outcome.Right : Math.Max(p.Top.Right, p.Outcome.Right - Measure(g, said, Kit.SmallStrong) - this.S(16));
        return edge - p.Top.Left - actionWidth - this.S(10);
    }
    private int At(Point p) { for (var i = 0; i < events.Count; i++) if (RowBounds(i).Contains(p)) return i; return -1; }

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
            case Keys.End: Choose(events.Count - 1); break;
            case Keys.PageUp: Choose(index - page); break;
            case Keys.PageDown: Choose(index + page); break;
            case Keys.Enter: if (Current is { } ev) Opened?.Invoke(ev); break;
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
        if (e.Clicks == 2 && i == index && Current is { } ev) { Opened?.Invoke(ev); return; }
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
            if (entry.Event < 0) PaintDay(g, entry.Day, top);
            else PaintEvent(g, entry.Event);
        }
        // The day of the first line in view stays on top, so a long day never loses its date.
        var first = entries.FirstOrDefault(x => x.Top - offset + x.Height > HeadHeight);
        if (first.Height > 0 && offset > 0 && entries.FirstOrDefault(x => x.Event < 0 && x.Day == first.Day) is { Height: > 0 } head && head.Top - offset < 0)
        {
            var next = entries.FirstOrDefault(x => x.Event < 0 && x.Top > head.Top);
            var y = next.Height > 0 ? Math.Min(0, next.Top - offset - HeadHeight) : 0;
            using (var white = new SolidBrush(Ui.Surface)) g.FillRectangle(white, 0, y, Width - this.S(10), HeadHeight);
            PaintDay(g, head.Day, y);
            using var line = new Pen(Ui.Line); g.DrawLine(line, Pad, y + HeadHeight - 1, Width - Pad - this.S(10), y + HeadHeight - 1);
        }
    }
    internal string DayTally(DateTime day) => Kit.N(dayTotals.TryGetValue(day, out var n) ? n : events.Count(x => x.Day == day)) + " sự kiện";
    private void PaintDay(Graphics g, DateTime day, int top)
    {
        var left = Pad + this.S(14); var right = Width - Pad - this.S(20);
        var text = JournalText.Day(day == DateTime.MinValue ? DateTime.MinValue : day); var tally = DayTally(day);
        if (day == DateTime.MinValue) text = "Chưa rõ ngày";
        var w = Measure(g, text, Kit.SmallStrong); var t = Measure(g, tally, Kit.Small);
        var band = new Rectangle(left, top + this.S(8), right - left, HeadHeight - this.S(8));
        Kit.Draw(g, text, Kit.SmallStrong, new Rectangle(band.Left, band.Top, Math.Min(w, band.Width - t - this.S(12)), band.Height), day == JournalText.Today ? Ui.Primary : Ui.Ink);
        Kit.Draw(g, tally, Kit.Small, new Rectangle(band.Right - t, band.Top, t, band.Height), Ui.Muted, TextFormatFlags.Right);
        var from = band.Left + w + this.S(10); var to = band.Right - t - this.S(10);
        if (to - from > this.S(16)) { using var rule = new Pen(Ui.Line); var y = band.Top + band.Height / 2; g.DrawLine(rule, from, y, to, y); }
    }
    private void PaintEvent(Graphics g, int i)
    {
        var ev = events[i]; var row = RowBounds(i); var chosen = i == index; var hovered = i == hover;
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
        var p = Parts(row);
        Kit.Draw(g, AuditText.Clock(ev.At), Kit.Small, p.Time, Ui.Muted);
        // Line one: the action, then the record it was about; the code gives way in the middle before the action does.
        var action = AuditText.Action(ev); var aw = Math.Min(Measure(g, action, Kit.Strong), p.Top.Width);
        Kit.Draw(g, action, Kit.Strong, new Rectangle(p.Top.Left, p.Top.Top, aw, p.Top.Height), Ui.Ink);
        var subject = AuditText.SubjectText(ev);
        var room = SubjectRoom(g, ev, p, aw);
        // Short of room, the code alone: the action already names the kind of record ("Duyệt điều chỉnh tồn AIRTAG1-DEMO").
        if (Measure(g, subject, Kit.Body) > room && ev.SubjectKind != "setting" && AuditText.SubjectCode(ev) is { Length: > 0 } code) subject = code;
        if (subject.Length > 0 && room > this.S(40))
            Kit.Draw(g, Kit.TrimCode(g, subject, Kit.Body, room), Kit.Body, new Rectangle(p.Top.Left + aw + this.S(10), p.Top.Top, room, p.Top.Height), Ui.Primary);
        // Line two: who, then the reason they gave.
        var who = AuditText.Actor(ev);
        var line = ev.Reason.Length > 0 ? who + "  ·  “" + ev.Reason.ReplaceLineEndings(" ") + "”" : who;
        Kit.Draw(g, line, Kit.Small, p.Bottom, Ui.Muted);
        if (p.Outcome.Width > 0)
        {
            var (text, tone) = AuditText.Outcome(ev);
            if (text.Length > 0) Kit.Draw(g, text, Kit.SmallStrong, p.Outcome, tone == Tone.Neutral ? Ui.Muted : Kit.Ink(tone), TextFormatFlags.Right);
        }
    }
}

/// <summary>The fields an event changed: old → new, then what it produced, then how things stood before. Drawn, with every line read aloud.</summary>
internal sealed class ChangeList : Control
{
    private List<AuditChange> lines = [];
    internal ChangeList(string name)
    {
        Name = name; AccessibleRole = AccessibleRole.List; AccessibleName = "Thay đổi"; BackColor = Ui.Surface; TabStop = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    internal IReadOnlyList<AuditChange> Lines => lines;
    internal void Set(List<AuditChange> changes)
    {
        lines = changes;
        AccessibleDescription = string.Join("; ", lines.Select(Spoken));
        Invalidate();
    }
    internal static string Spoken(AuditChange c) => c.Kind switch { "changed" => $"{c.Field}: {c.Old} thành {c.New}", "result" => $"{c.Field}: {c.New}", _ => $"{c.Field} lúc trước: {c.Old}" };
    private static string Caption(string kind) => kind switch { "changed" => "Đã đổi", "result" => "Kết quả ghi lại", _ => "Lúc trước" };
    private int Label(int width) => Math.Clamp(width * 38 / 100, this.S(96), this.S(170));
    private static TextFormatFlags Wrap => TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    private int LineHeight(Graphics? g, AuditChange c, int width)
    {
        var valueWidth = Math.Max(40, width - Label(width) - this.S(10));
        var value = TextRenderer.MeasureText(Value(c), Kit.Small, new Size(valueWidth, 0), Wrap).Height;
        var field = TextRenderer.MeasureText(c.Field, Kit.Small, new Size(Label(width), 0), Wrap).Height;
        return Math.Max(value, field) + this.S(8);
    }
    private static string Value(AuditChange c) => c.Kind == "changed" ? c.Old + "  →  " + c.New : c.Kind == "result" ? c.New : c.Old;
    /// <summary>The height the list needs at this width, captions included.</summary>
    internal int Measure(int width)
    {
        if (lines.Count == 0) return 0;
        var h = 0; string? kind = null;
        foreach (var c in lines) { if (c.Kind != kind) { h += this.S(kind is null ? 22 : 30); kind = c.Kind; } h += LineHeight(null, c, width); }
        return h;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        var y = 0; string? kind = null; var label = Label(Width);
        foreach (var c in lines)
        {
            if (c.Kind != kind)
            {
                if (kind is not null) y += this.S(8);
                Kit.Draw(g, Caption(c.Kind).ToUpperInvariant(), Kit.SmallStrong, new Rectangle(0, y, Width, this.S(20)), Ui.Muted);
                y += this.S(22); kind = c.Kind;
            }
            var h = LineHeight(g, c, Width);
            TextRenderer.DrawText(g, c.Field, Kit.Small, new Rectangle(0, y + this.S(3), label, h), Ui.Muted, Wrap);
            var area = new Rectangle(label + this.S(10), y + this.S(3), Width - label - this.S(10), h);
            if (c.Kind == "changed")
            {
                // Old value muted, the new one in ink, so the eye lands on what it is now.
                var old = c.Old + "  →  ";
                var ow = TextRenderer.MeasureText(g, old, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width - this.S(6);
                var whole = TextRenderer.MeasureText(g, old + c.New, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width;
                if (whole <= area.Width)
                {
                    TextRenderer.DrawText(g, old, Kit.Small, area, Ui.Muted, Wrap);
                    TextRenderer.DrawText(g, c.New, Kit.SmallStrong, new Rectangle(area.Left + ow, area.Top, area.Width - ow, area.Height), Ui.Ink, Wrap);
                }
                else TextRenderer.DrawText(g, Value(c), Kit.Small, area, Ui.Ink, Wrap);
            }
            else TextRenderer.DrawText(g, Value(c), c.Kind == "result" ? Kit.SmallStrong : Kit.Small, area, c.Kind == "result" ? Ui.Ink : Ui.Muted, Wrap);
            y += h;
        }
    }
}
