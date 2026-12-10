using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace BotZone.Admin.WinForms;

/// <summary>One day on the reconciliation calendar: how many items of the open group fall on it, and their amount.</summary>
/// <param name="Day">The local (Vietnam) date, or null for the cell that gathers every older day.</param>
internal sealed record DayTotal(DateOnly? Day, int Count, long Amount);

/// <summary>
/// The reconciliation calendar: the last days side by side, each with the number of items of the open group that day,
/// their amount, and a column on a scale shared by every day; a first cell gathers everything older. Choosing a day shows
/// only that day in the list; choosing it again shows every day. Left and right move between days, Enter or Space
/// chooses, Escape shows every day again.
/// </summary>
internal sealed class DayStrip : Control
{
    private IReadOnlyList<DayTotal> days = [];
    private DateOnly today;
    private int index = -1, hover = -1;
    internal DayStrip(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Paper;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }
    /// <summary>Raised when the chosen day changes; null with <see cref="Older"/> false means every day.</summary>
    internal event Action? Chose;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal DateOnly? Chosen { get; private set; }
    /// <summary>True when the chosen cell is the one that gathers the older days.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Older { get; private set; }
    internal bool Filtered => Chosen is not null || Older;
    internal int PreferredHeight => this.S(96);
    internal static DateOnly Local(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(TimeSpan.FromHours(7)).DateTime);
    internal static DateOnly Today => Local(DateTimeOffset.UtcNow);
    private int MinCell => this.S(58);
    /// <summary>How many single days fit beside the gathering cell, up to fourteen.</summary>
    internal int Span => Math.Clamp(Width / MinCell - 1, 1, 14);
    /// <summary>The first day shown on its own; everything before it is gathered in the first cell.</summary>
    internal DateOnly First => today.AddDays(1 - Span);

    /// <summary>Fills the calendar from the items of the open group, by the local day each one counts from.</summary>
    internal void Fill(IEnumerable<(DateTimeOffset? At, long Amount)> items)
    {
        today = Today;
        var list = items.Where(x => x.At is not null).Select(x => (Day: Local(x.At!.Value), x.Amount)).ToList();
        all = list;
        Rebuild();
    }
    private List<(DateOnly Day, long Amount)> all = [];
    private void Rebuild()
    {
        var first = First;
        var cells = new List<DayTotal> { new(null, all.Count(x => x.Day < first), all.Where(x => x.Day < first).Sum(x => x.Amount)) };
        for (var d = first; d <= today; d = d.AddDays(1))
        {
            var on = d;
            cells.Add(new DayTotal(on, all.Count(x => x.Day == on), all.Where(x => x.Day == on).Sum(x => x.Amount)));
        }
        days = cells;
        // A chosen day that scrolled into the older cell, or that no longer has items, lets go.
        if (Chosen is { } chosen && (chosen < first || !all.Any(x => x.Day == chosen))) Chosen = null;
        if (Older && cells[0].Count == 0) Older = false;
        index = Math.Clamp(index, -1, days.Count - 1);
        Describe(); Invalidate();
    }
    internal IReadOnlyList<DayTotal> Days => days;
    /// <summary>True when an item on <paramref name="at"/> belongs to the chosen cell (always true when none is chosen).</summary>
    internal bool Holds(DateTimeOffset? at)
    {
        if (!Filtered) return true;
        if (at is null) return false;
        var day = Local(at.Value);
        return Older ? day < First : day == Chosen;
    }
    /// <summary>Chooses a day, or the older days for null, the way a click does; choosing the chosen cell again clears it.</summary>
    internal void Choose(DateOnly? day, bool notify = true)
    {
        var older = day is null;
        if (older ? Older : Chosen == day) { Chosen = null; Older = false; }
        else { Chosen = day; Older = older; }
        Describe(); Invalidate();
        if (notify) Chose?.Invoke();
    }
    internal void Reset() { Chosen = null; Older = false; Describe(); Invalidate(); }
    private static bool Choosable(DayTotal d) => d.Count > 0;
    private bool IsChosen(DayTotal d) => d.Day is null ? Older : Chosen == d.Day;

    // ------------------------------------------------------------------ geometry
    internal Rectangle CellBounds(int i)
    {
        if (days.Count == 0) return Rectangle.Empty;
        var width = Width / days.Count;
        return new Rectangle(i * width, 0, i == days.Count - 1 ? Width - i * width : width, Height);
    }
    private Rectangle Inner(Rectangle cell) => Rectangle.FromLTRB(cell.Left + this.S(5), cell.Top + this.S(8), cell.Right - this.S(5), cell.Bottom - this.S(8));
    private long Largest => days.Select(d => d.Amount).DefaultIfEmpty().Max();
    private int ColumnRoom => this.S(22);
    /// <summary>The drawn height of a day's column, for checking the shared scale.</summary>
    internal int ColumnHeight(int i) => i < 0 || i >= days.Count || days[i].Amount <= 0 || Largest <= 0 ? 0 : Math.Max(this.S(3), (int)Math.Round(ColumnRoom * (double)days[i].Amount / Largest));
    internal static string Weekday(DateOnly day) => day.DayOfWeek switch
    {
        DayOfWeek.Monday => "T2", DayOfWeek.Tuesday => "T3", DayOfWeek.Wednesday => "T4", DayOfWeek.Thursday => "T5",
        DayOfWeek.Friday => "T6", DayOfWeek.Saturday => "T7", _ => "CN"
    };
    /// <summary>The day's name, longest first after "|": "T5 26/11|26/11", "Hôm nay|09/12".</summary>
    internal string Head(DayTotal d) => d.Day is { } day ? (day == today ? $"Hôm nay|{day:dd/MM}" : $"{Weekday(day)} {day:dd/MM}|{day:dd/MM}") : "Cũ hơn";
    /// <summary>The name drawn on a cell: the longest form that fits whole.</summary>
    internal string DrawnHead(int i) => i < 0 || i >= days.Count ? "" : Fit(Head(days[i]), HeadFont(days[i]), Inner(CellBounds(i)).Width);
    private Font HeadFont(DayTotal d) => d.Day == today ? Kit.SmallStrong : Kit.Small;
    private static string Fit(string text, Font font, int width)
    {
        var forms = text.Split('|');
        return forms.FirstOrDefault(f => Measure(f, font) <= width) ?? forms[^1];
    }
    /// <summary>A short amount for a narrow cell: "1,5 tr", "69,8 tr", "530 ng".</summary>
    internal static string Brief(long amount)
    {
        var vi = CultureInfo.GetCultureInfo("vi-VN");
        if (amount <= 0) return "";
        if (amount >= 1_000_000_000) return (amount / 1e9).ToString(amount >= 10_000_000_000 ? "0" : "0.#", vi) + " tỷ";
        if (amount >= 1_000_000) return (amount / 1e6).ToString(amount >= 100_000_000 ? "0" : "0.#", vi) + " tr";
        return (amount / 1e3).ToString("0", vi) + " ng";
    }
    private static int Measure(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    /// <summary>True when a word in a cell would end cut.</summary>
    internal bool Clipped(int i)
    {
        if (i < 0 || i >= days.Count) return false;
        var inner = Inner(CellBounds(i));
        var d = days[i];
        return Measure(DrawnHead(i), HeadFont(d)) > inner.Width || Measure(Count(d), Kit.Strong) > inner.Width || Measure(Brief(d.Amount), Kit.Small) > inner.Width;
    }
    private static string Count(DayTotal d) => d.Count == 0 ? "–" : Kit.N(d.Count);

    // ------------------------------------------------------------------ choosing
    private void Describe()
    {
        var current = index >= 0 && index < days.Count ? days[index] : null;
        string Say(DayTotal d) => (d.Day is { } day ? (day == today ? "Hôm nay" : $"{Weekday(day)} {day:dd/MM}") : "Các ngày cũ hơn") + (d.Count == 0 ? ", không có khoản" : $", {Kit.N(d.Count)} khoản, {Kit.N(d.Amount)} ₫");
        AccessibleDescription = current is not null
            ? Say(current) + $". Ngày {index + 1} trên {days.Count}." + (IsChosen(current) ? " Đang chỉ xem ngày này, chọn lại để xem tất cả." : "")
            : Filtered ? "Đang chỉ xem " + (Older ? "các ngày cũ hơn" : $"ngày {Chosen:dd/MM}") + "." : "Đang xem tất cả các ngày.";
    }
    private int At(Point p) { for (var i = 0; i < days.Count; i++) if (CellBounds(i).Contains(p)) return i; return -1; }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.Enter or Keys.Space or Keys.Escape || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Left: index = Math.Max(0, index - 1); break;
            case Keys.Right: index = Math.Min(days.Count - 1, index + 1); break;
            case Keys.Home: index = 0; break;
            case Keys.End: index = days.Count - 1; break;
            case Keys.Enter or Keys.Space when index >= 0 && index < days.Count && Choosable(days[index]): Choose(days[index].Day); break;
            case Keys.Escape when Filtered: Reset(); Chose?.Invoke(); break;
            default: return;
        }
        Describe(); Invalidate();
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (index < 0 && days.Count > 0)
        {
            var chosen = days.ToList().FindIndex(IsChosen);
            index = chosen >= 0 ? chosen : days.Count - 1;
        }
        Describe(); Invalidate();
    }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var i = At(e.Location);
        if (i < 0 || !Choosable(days[i])) return;
        index = i;
        Choose(days[i].Day);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = At(e.Location);
        Cursor = i >= 0 && Choosable(days[i]) ? Cursors.Hand : Cursors.Default;
        if (i == hover) return; hover = i; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (today != default) Rebuild(); }

    // ------------------------------------------------------------------ painting
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(8))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(Ui.Line); g.DrawPath(edge, path); }
        for (var i = 0; i < days.Count; i++)
        {
            var d = days[i];
            var place = CellBounds(i);
            var face = Rectangle.FromLTRB(place.Left + this.S(3), this.S(4), place.Right - this.S(3), Height - this.S(5));
            var chosen = IsChosen(d);
            if (chosen || i == hover && Choosable(d))
            {
                using var path = FieldPaint.Shape(face, this.S(6)); using var fill = new SolidBrush(chosen ? Ui.Soft : Ui.Paper); g.FillPath(fill, path);
                if (chosen) { using var edge = new Pen(Ui.Primary, 1.6f * DeviceDpi / 96f); g.DrawPath(edge, path); }
            }
            // The gathered cell and the weeks are set apart by a rule, so the days read in weeks.
            else if (i > 0 && (d.Day is null || i == 1 || d.Day.Value.DayOfWeek == DayOfWeek.Monday)) { using var rule = new Pen(Ui.Line); g.DrawLine(rule, place.Left, this.S(12), place.Left, Height - this.S(12)); }
            if (Focused && ShowFocusCues && i == index) { using var path = FieldPaint.Shape(face, this.S(6)); using var ring = new Pen(Ui.Focus, 2f); g.DrawPath(ring, path); }
            var inner = Inner(place);
            var isToday = d.Day == today;
            var ink = d.Count == 0 ? Ui.Muted : Ui.Ink;
            Kit.Draw(g, DrawnHead(i), isToday ? Kit.SmallStrong : Kit.Small, new Rectangle(inner.Left, inner.Top, inner.Width, this.S(18)), isToday ? Ui.Primary : Ui.Muted, TextFormatFlags.HorizontalCenter);
            Kit.Draw(g, Count(d), Kit.Strong, new Rectangle(inner.Left, inner.Top + this.S(18), inner.Width, this.S(22)), ink, TextFormatFlags.HorizontalCenter);
            Kit.Draw(g, Brief(d.Amount), Kit.Small, new Rectangle(inner.Left, inner.Top + this.S(39), inner.Width, this.S(17)), Ui.Muted, TextFormatFlags.HorizontalCenter);
            var height = ColumnHeight(i);
            if (height > 0)
            {
                var width = Math.Min(this.S(18), inner.Width);
                var column = new Rectangle(inner.Left + (inner.Width - width) / 2, inner.Bottom - height, width, height);
                using var path = FieldPaint.Shape(column, this.S(3)); using var fill = new SolidBrush(ShelfPaint.Ruler); g.FillPath(fill, path);
            }
        }
        g.SmoothingMode = SmoothingMode.Default;
    }
}
