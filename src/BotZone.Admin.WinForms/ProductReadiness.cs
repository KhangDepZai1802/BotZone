using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>
/// How one condition for opening a model for sale stands. Colour is never the only sign: every mark has its own shape
/// (filled tick, dot, cross) and a word, and a missing condition also gets an outline (the warning and danger inks are
/// close for red-green colour blindness).
/// </summary>
internal enum Readiness { Done, Draft, Missing, Low, Plain, Off }

/// <param name="Brief">A shorter word for a narrow column, e.g. "Đủ" for "Đã xuất bản" (the legend's word).</param>
/// <param name="SubBrief">Shorter second lines for a narrow column, longest first and split by "|", e.g. "từ 35.000.000 ₫|từ 35 triệu" for a price range; when none fits the line is left out there.</param>
internal sealed record ReadyCell(string Text, string Sub, Readiness Mark, Tone? Pill = null, string Brief = "", string SubBrief = "");
internal sealed record ReadyRow(string Key, object Source, string Group, string Name, string Code, IReadOnlyList<ReadyCell> Cells, string Spoken);
internal sealed record ReadyGroup(string Key, string Title, string Note, bool Mine, int Count);
internal sealed record ReadyColumn(string Key, string Header, string Short, float Weight, int Minimum);

internal static class ReadyPaint
{
    /// <summary>The 16-point mark drawn before a condition's word.</summary>
    internal static void Mark(Graphics g, Control owner, Readiness mark, int x, int centerY)
    {
        var d = owner.S(16); var box = new RectangleF(x, centerY - d / 2f, d, d);
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        var width = 1.7f * owner.DeviceDpi / 96f;
        switch (mark)
        {
            case Readiness.Done:
            {
                using var fill = new SolidBrush(Ui.Success); g.FillEllipse(fill, box);
                using var tick = new Pen(Color.White, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(tick, [new PointF(box.Left + d * .27f, box.Top + d * .52f), new(box.Left + d * .44f, box.Top + d * .69f), new(box.Left + d * .74f, box.Top + d * .35f)]);
                break;
            }
            case Readiness.Missing:
            {
                using var fill = new SolidBrush(Ui.Danger); g.FillEllipse(fill, box);
                using var cross = new Pen(Color.White, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                var a = d * .32f; var b = d * .68f;
                g.DrawLine(cross, box.Left + a, box.Top + a, box.Left + b, box.Top + b); g.DrawLine(cross, box.Left + b, box.Top + a, box.Left + a, box.Top + b);
                break;
            }
            case Readiness.Draft or Readiness.Low:
            {
                // A ring with a dot: "started, not finished". Low stock uses the same shape, it never blocks a sale.
                using var ring = new Pen(Ui.Warning, width); g.DrawEllipse(ring, RectangleF.Inflate(box, -width / 2, -width / 2));
                using var dot = new SolidBrush(Ui.Warning); var r = d * .22f; g.FillEllipse(dot, box.Left + d / 2f - r, box.Top + d / 2f - r, r * 2, r * 2);
                break;
            }
            case Readiness.Off:
            {
                using var dash = new Pen(Ui.Muted, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(dash, box.Left + d * .3f, box.Top + d / 2f, box.Right - d * .3f, box.Top + d / 2f);
                break;
            }
        }
        g.SmoothingMode = mode;
    }
    internal static Color Ink(Readiness mark) => mark switch { Readiness.Missing => Ui.Danger, Readiness.Draft or Readiness.Low => Ui.Warning, Readiness.Off => Ui.Muted, _ => Ui.Ink };
}

/// <summary>
/// The catalogue as a readiness table: one row per model, one column per condition for opening it for sale, rows grouped
/// by where the model waits. A condition that blocks the sale is outlined and tinted, a draft is tinted, a done one
/// carries a tick. Up/Down choose a model, Enter or a click opens it; the chosen model is kept across refills by key.
/// </summary>
internal sealed class ReadinessMatrix : Control
{
    private readonly List<ReadyColumn> columns = [];
    private readonly HashSet<string> hidden = [];
    private readonly Dictionary<string, (string Text, Tone Tone)> badges = [];
    private readonly SlimBar bar = new();
    private List<ReadyGroup> groups = [];
    private List<ReadyRow> rows = [];
    // Each line is a group band (Row = -1) or a model row, with its top inside the scrolling content.
    private readonly List<(int Top, int Height, ReadyGroup? Group, int Row)> lines = [];
    private int index = -1, hover = -1, offset, content;

    internal ReadinessMatrix(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.Table; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); };
    }
    internal event Action<ReadyRow?>? Picked;
    internal event Action<ReadyRow>? Opened;
    internal IReadOnlyList<ReadyRow> Rows => rows;
    internal IReadOnlyList<ReadyGroup> Groups => groups;
    internal IReadOnlyList<ReadyColumn> Columns => columns;
    internal ReadyRow? Current => index >= 0 && index < rows.Count ? rows[index] : null;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string EmptyText { get; set; } = "Không có mẫu";
    internal void AddColumn(string key, string header, string brief, float weight, int minimum) => columns.Add(new(key, header, brief, weight, minimum));
    /// <summary>Takes a column off on a narrow page, or puts it back.</summary>
    internal void ShowColumn(string key, bool on) { if (on ? hidden.Remove(key) : hidden.Add(key)) Invalidate(); }
    internal bool ColumnShown(string key) => !hidden.Contains(key);
    /// <summary>A count beside a column's header: how many shown models are short of that condition.</summary>
    internal void SetBadge(string key, string text, Tone tone) { if (text.Length == 0) badges.Remove(key); else badges[key] = (text, tone); Invalidate(); }
    internal (string Text, Tone Tone) Badge(string key) => badges.GetValueOrDefault(key, ("", Tone.Neutral));
    /// <summary>
    /// The badge as drawn: the full words when they fit beside the header inside its column, else the number alone, else
    /// nothing. It never runs into the next column's header.
    /// </summary>
    internal string FittedBadge(string key)
    {
        if (!badges.TryGetValue(key, out var badge) || hidden.Contains(key)) return "";
        var cell = ColumnBounds(key);
        var narrow = columns.Any(c => !hidden.Contains(c.Key) && ColumnBounds(c.Key).Width < TextRenderer.MeasureText(c.Header, Kit.SmallStrong).Width + this.S(44));
        var column = columns.First(c => c.Key == key);
        var header = narrow && column.Short.Length > 0 ? column.Short : column.Header;
        var x = cell.Left + (column == columns[0] ? 0 : this.S(8)) + TextRenderer.MeasureText(header, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(6);
        foreach (var text in new[] { badge.Text, badge.Text.Split(' ')[0] })
            if (x + TextRenderer.MeasureText(text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(16) <= cell.Right - this.S(6)) return text;
        return "";
    }

    private int HeaderHeight => this.S(40);
    private int RowHeight => this.S(54);
    private int BandHeight => this.S(40);
    private int Side => this.S(16);
    private int BarRoom => bar.Visible ? this.S(10) : 0;

    internal void Fill(IReadOnlyList<ReadyGroup> bands, IReadOnlyList<ReadyRow> items, string? keep = null)
    {
        var key = keep ?? Current?.Key;
        groups = bands.ToList(); rows = items.ToList();
        lines.Clear();
        var y = 0;
        foreach (var group in groups)
        {
            var members = rows.Select((r, i) => (r, i)).Where(x => x.r.Group == group.Key).ToList();
            if (members.Count == 0) continue;
            lines.Add((y, BandHeight, group, -1)); y += BandHeight;
            foreach (var (_, i) in members) { lines.Add((y, RowHeight, null, i)); y += RowHeight; }
        }
        content = y;
        index = key is null ? -1 : rows.FindIndex(r => r.Key == key);
        if (index < 0 && lines.FirstOrDefault(l => l.Row >= 0) is { Height: > 0 } first) index = first.Row;
        Clamp(); Reveal(); Describe(); Invalidate();
    }
    /// <summary>Chooses a model by key; false when the table does not show it.</summary>
    internal bool SelectKey(string key, bool notify = false)
    {
        var i = rows.FindIndex(r => r.Key == key);
        if (i < 0) return false;
        Choose(i, notify);
        return true;
    }
    /// <summary>The model shown after <paramref name="key"/>, or before it when it is the last one.</summary>
    internal string? Neighbour(string key)
    {
        var order = lines.Where(l => l.Row >= 0).Select(l => rows[l.Row].Key).ToList();
        var at = order.IndexOf(key);
        return at < 0 ? null : at + 1 < order.Count ? order[at + 1] : at > 0 ? order[at - 1] : null;
    }
    /// <summary>Where a column is drawn, in this control's coordinates; empty when it is hidden.</summary>
    internal Rectangle ColumnBounds(string key)
    {
        var shown = columns.Where(c => !hidden.Contains(c.Key)).ToList();
        var x = Side; var room = Math.Max(10, Width - Side * 2 - BarRoom);
        var minimum = shown.Sum(c => this.S(c.Minimum)); var weight = shown.Sum(c => c.Weight);
        var spare = Math.Max(0, room - minimum);
        foreach (var column in shown)
        {
            var width = this.S(column.Minimum) + (int)(spare * column.Weight / Math.Max(1, weight));
            if (column.Key == key) return new Rectangle(x, 0, column == shown[^1] ? Side + room - x : width, Height);
            x += width;
        }
        return Rectangle.Empty;
    }
    internal Rectangle RowBounds(int row) => lines.FirstOrDefault(l => l.Row == row) is var line && line.Height > 0 ? new Rectangle(0, HeaderHeight + line.Top - offset, Width - BarRoom, line.Height) : Rectangle.Empty;

    private void Choose(int i, bool notify = true)
    {
        if (rows.Count == 0) return;
        index = Math.Clamp(i, 0, rows.Count - 1);
        Reveal(); Describe(); Invalidate();
        if (notify) Picked?.Invoke(Current);
    }
    /// <summary>Moves by <paramref name="step"/> rows in the order they are drawn, skipping the group bands.</summary>
    private void Step(int step)
    {
        var order = lines.Where(l => l.Row >= 0).Select(l => l.Row).ToList();
        if (order.Count == 0) return;
        var at = order.IndexOf(index);
        Choose(order[Math.Clamp(at < 0 ? 0 : at + step, 0, order.Count - 1)]);
    }
    private void Clamp()
    {
        var view = Math.Max(0, Height - HeaderHeight);
        offset = Math.Clamp(offset, 0, Math.Max(0, content - view));
        if (bar is null) return;
        bar.SetBounds(Width - this.S(10), HeaderHeight, this.S(10), view);
        bar.Set(content, view, offset);
    }
    private void Reveal()
    {
        if (Current is null || Height <= HeaderHeight) return;
        var at = lines.FindIndex(l => l.Row == index);
        if (at < 0) return;
        var view = Height - HeaderHeight;
        // The first model of a group brings its band into view with it.
        var top = at > 0 && lines[at - 1].Row < 0 ? lines[at - 1].Top : lines[at].Top;
        var bottom = lines[at].Top + lines[at].Height;
        if (top < offset) offset = top;
        else if (bottom > offset + view) offset = bottom - view;
        Clamp();
    }
    private void Describe() => AccessibleDescription = Current is { } r ? $"{r.Spoken}. Mẫu {lines.Where(l => l.Row >= 0).Select(l => l.Row).ToList().IndexOf(index) + 1} trên {rows.Count}. Enter để mở." : EmptyText;
    private int At(Point p)
    {
        if (p.Y < HeaderHeight) return -1;
        var y = p.Y - HeaderHeight + offset;
        foreach (var line in lines) if (line.Row >= 0 && y >= line.Top && y < line.Top + line.Height) return line.Row;
        return -1;
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Clamp(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var page = Math.Max(1, (Height - HeaderHeight) / Math.Max(1, RowHeight) - 1);
        switch (e.KeyCode)
        {
            case Keys.Up: Step(-1); break;
            case Keys.Down: Step(1); break;
            case Keys.Home: Step(-rows.Count); break;
            case Keys.End: Step(rows.Count); break;
            case Keys.PageUp: Step(-page); break;
            case Keys.PageDown: Step(page); break;
            case Keys.Enter: if (Current is { } row) Opened?.Invoke(row); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        if (e.Button != MouseButtons.Left) return;
        var i = At(e.Location);
        if (i < 0) return;
        Choose(i);
        // A row is a link to the model's page: one click opens it.
        if (Current is { } row) Opened?.Invoke(row);
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = At(e.Location); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (content <= Height - HeaderHeight) return;
        offset -= Math.Sign(e.Delta) * this.S(64); Clamp(); Invalidate();
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Fill(groups, rows); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        PaintHeader(g);
        var view = new Rectangle(0, HeaderHeight, Width, Math.Max(0, Height - HeaderHeight));
        if (rows.Count == 0)
        {
            TextRenderer.DrawText(g, EmptyText, Kit.Small, Rectangle.Inflate(view, -this.S(14), -this.S(14)), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter);
            return;
        }
        g.SetClip(view);
        foreach (var line in lines)
        {
            var area = new Rectangle(0, HeaderHeight + line.Top - offset, Width - BarRoom, line.Height);
            if (area.Bottom < view.Top || area.Top > view.Bottom) continue;
            if (line.Group is { } group) PaintBand(g, group, area);
            else PaintRow(g, rows[line.Row], area, line.Row == index, line.Row == hover);
        }
        g.ResetClip();
    }
    private void PaintHeader(Graphics g)
    {
        var narrow = columns.Any(c => !hidden.Contains(c.Key) && ColumnBounds(c.Key).Width < TextRenderer.MeasureText(c.Header, Kit.SmallStrong).Width + this.S(44));
        foreach (var column in columns.Where(c => !hidden.Contains(c.Key)))
        {
            var cell = ColumnBounds(column.Key);
            var text = narrow && column.Short.Length > 0 ? column.Short : column.Header;
            var x = cell.Left + (column == columns[0] ? 0 : this.S(8));
            var width = TextRenderer.MeasureText(g, text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width;
            Kit.Draw(g, text, Kit.SmallStrong, new Rectangle(x, 0, Math.Min(width, cell.Right - x), HeaderHeight), Ui.Muted);
            if (FittedBadge(column.Key) is { Length: > 0 } fitted) Kit.Pill(g, this, fitted, badges[column.Key].Tone, x + width + this.S(6), HeaderHeight / 2);
        }
        using var line = new Pen(Ui.Line); g.DrawLine(line, 0, HeaderHeight - 1, Width, HeaderHeight - 1);
    }
    private void PaintBand(Graphics g, ReadyGroup group, Rectangle area)
    {
        using (var fill = new SolidBrush(Ui.Paper)) g.FillRectangle(fill, area.Left, area.Top + this.S(6), area.Width, area.Height - this.S(6));
        var y = area.Top + this.S(6) + (area.Height - this.S(6)) / 2;
        var x = Side;
        var title = TextRenderer.MeasureText(g, group.Title, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix).Width;
        Kit.Draw(g, group.Title, Kit.Strong, new Rectangle(x, y - this.S(12), title, this.S(24)), Ui.Ink); x += title + this.S(8);
        var count = Kit.N(group.Count) + " mẫu";
        var width = TextRenderer.MeasureText(g, count, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width;
        Kit.Draw(g, count, Kit.Small, new Rectangle(x, y - this.S(11), width, this.S(22)), Ui.Muted); x += width + this.S(10);
        if (group.Mine) x += Kit.Pill(g, this, "Việc của bạn", Tone.Accent, x, y) + this.S(10);
        if (group.Note.Length > 0 && area.Right - x > this.S(60)) Kit.Draw(g, group.Note, Kit.Small, new Rectangle(x, y - this.S(11), area.Right - x - Side, this.S(22)), Ui.Muted);
    }
    private void PaintRow(Graphics g, ReadyRow row, Rectangle area, bool chosen, bool hovered)
    {
        var focused = chosen && Focused;
        using (var fill = new SolidBrush(focused ? Ui.Soft : hovered ? Ui.Paper : chosen ? Motion.Blend(Ui.Surface, Ui.Soft, .5) : Ui.Surface)) g.FillRectangle(fill, area);
        using (var line = new Pen(Ui.Line)) g.DrawLine(line, area.Left, area.Bottom - 1, area.Right, area.Bottom - 1);
        if (chosen) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, area.Left, area.Top, this.S(3), area.Height - 1); }
        var shown = columns.Where(c => !hidden.Contains(c.Key)).ToList();
        for (var c = 0; c < columns.Count; c++)
        {
            if (hidden.Contains(columns[c].Key)) continue;
            var column = ColumnBounds(columns[c].Key);
            var cell = new Rectangle(column.Left, area.Top, column.Width, area.Height - 1);
            if (c == 0) PaintName(g, row, cell);
            else if (c - 1 < row.Cells.Count) PaintCell(g, row.Cells[c - 1], cell, chosen);
        }
        if (focused && ShowFocusCues) { using var pen = new Pen(Ui.Focus); g.DrawRectangle(pen, area.Left, area.Top, area.Width - 1, area.Height - 2); }
    }
    private void PaintName(Graphics g, ReadyRow row, Rectangle cell)
    {
        var inner = Rectangle.FromLTRB(cell.Left, cell.Top, cell.Right - this.S(8), cell.Bottom);
        var top = cell.Top + (cell.Height - this.S(40)) / 2;
        Kit.Draw(g, row.Name, Kit.Strong, new Rectangle(inner.Left, top, inner.Width, this.S(21)), Ui.Ink);
        Kit.Draw(g, row.Code, Kit.Small, new Rectangle(inner.Left, top + this.S(21), inner.Width, this.S(19)), Ui.Muted);
    }
    /// <summary>The cell's words as drawn: its short word when the full one would be cut.</summary>
    private string Words(ReadyCell value, int width)
    {
        var font = value.Mark == Readiness.Plain ? Kit.Strong : value.Mark is Readiness.Missing or Readiness.Draft ? Kit.SmallStrong : Kit.Small;
        return value.Brief.Length > 0 && TextRenderer.MeasureText(value.Text, font, Size.Empty, TextFormatFlags.NoPrefix).Width > width ? value.Brief : value.Text;
    }
    /// <summary>The second line as drawn: whole, its short form, or not at all when the column is too narrow for either
    /// (the record page has it).</summary>
    private static string SubWords(ReadyCell value, Font font, int width)
    {
        bool Fits(string words) => TextRenderer.MeasureText(words, font, Size.Empty, TextFormatFlags.NoPrefix).Width <= width;
        if (value.Sub.Length == 0 || Fits(value.Sub)) return value.Sub;
        return value.SubBrief.Split('|', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(Fits) ?? "";
    }
    /// <summary>The second line drawn in one cell of a row, for the checks.</summary>
    internal string DrawnSub(int row, int cell)
    {
        if (row < 0 || row >= rows.Count || cell < 0 || cell >= rows[row].Cells.Count) return "";
        var value = rows[row].Cells[cell]; var column = ColumnBounds(columns[cell + 1].Key);
        return SubWords(value, Kit.Small, SubRoom(value, column));
    }
    private int SubRoom(ReadyCell value, Rectangle column)
    {
        var face = Rectangle.FromLTRB(column.Left + this.S(4), 0, column.Right - this.S(6), 1);
        if (value.Pill is not null) return face.Width - this.S(4);
        var x = face.Left + this.S(8) + (value.Mark != Readiness.Plain && value.Text != "—" ? this.S(22) : 0);
        return Math.Max(10, face.Right - x - this.S(6));
    }
    /// <summary>The words drawn in one cell of a row, for the checks: the short word on a narrow column.</summary>
    internal string DrawnText(int row, int cell)
    {
        if (row < 0 || row >= rows.Count || cell < 0 || cell >= rows[row].Cells.Count) return "";
        var value = rows[row].Cells[cell];
        if (value.Pill is not null) return value.Text;
        var column = ColumnBounds(columns[cell + 1].Key);
        var x = column.Left + this.S(12) + (value.Mark != Readiness.Plain && value.Text != "—" ? this.S(22) : 0);
        return Words(value, Math.Max(10, column.Right - this.S(6) - x - this.S(6)));
    }
    /// <summary>True when the words drawn in a cell are wider than its room, i.e. they end in an ellipsis.</summary>
    internal bool Clipped(int row, int cell)
    {
        if (row < 0 || row >= rows.Count || cell < 0 || cell >= rows[row].Cells.Count || hidden.Contains(columns[cell + 1].Key)) return false;
        var value = rows[row].Cells[cell];
        var column = ColumnBounds(columns[cell + 1].Key);
        var sub = DrawnSub(row, cell);
        if (sub.Length > 0 && TextRenderer.MeasureText(sub, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width > SubRoom(value, column)) return true;
        if (value.Pill is not null) return TextRenderer.MeasureText(value.Text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(16) > column.Width - this.S(14);
        var x = column.Left + this.S(12) + (value.Mark != Readiness.Plain && value.Text != "—" ? this.S(22) : 0);
        var font = value.Mark == Readiness.Plain ? Kit.Strong : value.Mark is Readiness.Missing or Readiness.Draft ? Kit.SmallStrong : Kit.Small;
        return TextRenderer.MeasureText(DrawnText(row, cell), font, Size.Empty, TextFormatFlags.NoPrefix).Width > column.Right - this.S(6) - x - this.S(6);
    }
    private void PaintCell(Graphics g, ReadyCell value, Rectangle cell, bool chosen)
    {
        var face = Rectangle.FromLTRB(cell.Left + this.S(4), cell.Top + this.S(6), cell.Right - this.S(6), cell.Bottom - this.S(5));
        if (value.Pill is { } tone)
        {
            value = value with { Sub = SubWords(value, Kit.Small, face.Width - this.S(4)) };
            var stack = value.Sub.Length > 0;
            var center = stack ? face.Top + this.S(13) : face.Top + face.Height / 2;
            var clip = g.Save(); g.SetClip(face, CombineMode.Intersect);
            Kit.Pill(g, this, value.Text, tone, face.Left + this.S(4), center, back: chosen && tone == Tone.Accent ? Ui.Surface : null);
            g.Restore(clip);
            if (stack) Kit.Draw(g, value.Sub, Kit.Small, new Rectangle(face.Left + this.S(4), center + this.S(13), face.Width - this.S(4), this.S(19)), value.Sub == "việc của bạn" ? Ui.Primary : Ui.Muted);
            return;
        }
        var tint = value.Mark switch { Readiness.Missing => Kit.Back(Tone.Bad), Readiness.Draft => Kit.Back(Tone.Warn), _ => Color.Empty };
        if (tint != Color.Empty)
        {
            var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = FieldPaint.Shape(face, this.S(7)); using var fill = new SolidBrush(tint); g.FillPath(fill, path);
            if (value.Mark == Readiness.Missing) { using var edge = new Pen(Motion.Blend(Ui.Danger, Ui.Surface, .35), 1f * DeviceDpi / 96f); g.DrawPath(edge, path); }
            g.SmoothingMode = mode;
        }
        var x = face.Left + this.S(8);
        value = value with { Sub = SubWords(value, Kit.Small, Math.Max(10, face.Right - x - (value.Mark != Readiness.Plain && value.Text != "—" ? this.S(22) : 0) - this.S(6))) };
        // A blank fact ("—") is only text: a dash mark beside it would read twice.
        if (value.Mark != Readiness.Plain && value.Text != "—") { ReadyPaint.Mark(g, this, value.Mark, x, face.Top + (value.Sub.Length > 0 ? this.S(12) : face.Height / 2)); x += this.S(22); }
        var width = Math.Max(10, face.Right - x - this.S(6));
        var ink = ReadyPaint.Ink(value.Mark);
        var font = value.Mark is Readiness.Missing or Readiness.Draft ? Kit.SmallStrong : Kit.Small;
        value = value with { Text = Words(value, width) };
        if (value.Sub.Length > 0)
        {
            Kit.Draw(g, value.Text, value.Mark == Readiness.Plain ? Kit.Strong : font, new Rectangle(x, face.Top + this.S(2), width, this.S(20)), ink);
            Kit.Draw(g, value.Sub, Kit.Small, new Rectangle(x, face.Top + this.S(21), width, this.S(18)), value.Sub.StartsWith("đang sửa", StringComparison.Ordinal) ? Ui.Primary : Ui.Muted);
        }
        else Kit.Draw(g, value.Text, value.Mark == Readiness.Plain ? Kit.Strong : font, new Rectangle(x, face.Top, width, face.Height), ink);
    }
}

/// <summary>What the three marks of the readiness table mean, drawn with the same marks.</summary>
internal sealed class ReadyLegend : Control
{
    private static readonly (Readiness Mark, string Text)[] Items = [(Readiness.Done, "Đủ"), (Readiness.Draft, "Nháp, chưa xuất bản"), (Readiness.Missing, "Thiếu, chặn mở bán")];
    internal ReadyLegend() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; BackColor = Ui.Paper; AccessibleRole = AccessibleRole.StaticText; AccessibleName = "Chú giải: " + string.Join(", ", Items.Select(x => x.Text)); }
    internal int PreferredWidth => Items.Sum(x => this.S(22) + TextRenderer.MeasureText(x.Text, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(16));
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper);
        var x = Math.Max(0, Width - PreferredWidth) + this.S(8);
        foreach (var (mark, text) in Items)
        {
            ReadyPaint.Mark(g, this, mark, x, Height / 2); x += this.S(22);
            var width = TextRenderer.MeasureText(g, text, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width;
            Kit.Draw(g, text, Kit.Small, new Rectangle(x, 0, width + this.S(2), Height), Ui.Muted); x += width + this.S(16);
        }
    }
}

/// <summary>Read-only text of the other language beside the editor: grey, borderless, so it never reads as a field to type in.</summary>
internal sealed class ReferenceText : Panel
{
    internal TextBox Box { get; }
    internal event Action? Chosen;
    internal ReferenceText(string name, string label, bool multiline)
    {
        DoubleBuffered = true; BackColor = Ui.Surface;
        Box = new TextBox { Name = name, AccessibleName = label, ReadOnly = true, TabStop = false, BorderStyle = BorderStyle.None, BackColor = Ui.Paper, ForeColor = Ui.Ink, Font = Kit.Body, Multiline = multiline, WordWrap = true, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None, PlaceholderText = "Chưa có", Cursor = Cursors.Hand };
        Controls.Add(Box);
        // Clicking the other language's text switches the editor to it.
        Box.MouseDown += (_, _) => Chosen?.Invoke(); MouseDown += (_, _) => Chosen?.Invoke(); Cursor = Cursors.Hand;
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (Box is null) return;
        var h = Box.Multiline ? Math.Max(this.S(24), Height - this.S(16)) : Box.PreferredHeight;
        Box.SetBounds(this.S(12), Math.Max(2, (Height - h) / 2), Math.Max(20, Width - this.S(24)), h);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = FieldPaint.Shape(new Rectangle(1, 1, Width - 3, Height - 3), this.S(10)); using var fill = new SolidBrush(Ui.Paper); e.Graphics.FillPath(fill, path);
    }
}
