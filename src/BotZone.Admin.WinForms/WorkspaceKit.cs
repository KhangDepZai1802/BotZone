using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

// Building blocks for the task-first screens (home pages and inventory).
// Every size is expressed in logical pixels and scaled by the control's own DPI.
internal enum Tone { Neutral, Accent, Good, Warn, Bad, Info }

internal static class Kit
{
    internal static readonly Color Blue = ColorTranslator.FromHtml("#2459B8"), Available = ColorTranslator.FromHtml("#2E8B63"), Held = Blue, Check = ColorTranslator.FromHtml("#C9851A");
    internal static int S(this Control control, float logical) => (int)Math.Round(logical * control.DeviceDpi / 96f);
    internal static int Logical(this Control control, int physical) => (int)(physical * 96f / Math.Max(96, control.DeviceDpi));
    internal static Color Ink(Tone tone) => tone switch { Tone.Accent => Ui.Primary, Tone.Good => Ui.Success, Tone.Warn => Ui.Warning, Tone.Bad => Ui.Danger, Tone.Info => Blue, _ => Ui.Muted };
    internal static Color Back(Tone tone) => tone switch { Tone.Accent => Ui.Soft, Tone.Good => ColorTranslator.FromHtml("#EAF3EE"), Tone.Warn => ColorTranslator.FromHtml("#FBF2DF"), Tone.Bad => ColorTranslator.FromHtml("#FBECEE"), Tone.Info => ColorTranslator.FromHtml("#EDF2FC"), _ => ColorTranslator.FromHtml("#F1F1F3") };
    internal static readonly Font Body = new("Segoe UI", 10.5f), Small = new("Segoe UI", 9.5f), Strong = new("Segoe UI Semibold", 10.5f), Section = new("Segoe UI Semibold", 12f), SmallStrong = new("Segoe UI Semibold", 9.5f), Figure = new("Segoe UI Semibold", 19f), CompactFigure = new("Segoe UI Semibold", 14.5f), Code = new("Consolas", 11f);
    internal static string N(decimal value) => value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
    internal static int Int(JsonElement row, string key) => int.TryParse(Ui.Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    internal static DateTimeOffset? When(JsonElement row, string key) => DateTimeOffset.TryParse(Ui.Text(row, key), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value) ? value : null;
    internal static string Day(DateTimeOffset? at) => at is null ? "Chưa rõ ngày" : at.Value.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy");
    internal static string Moment(DateTimeOffset? at) => at is null ? "Chưa rõ thời gian" : at.Value.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd/MM/yyyy");
    internal static string Waiting(DateTimeOffset? since)
    {
        if (since is null) return "";
        var span = DateTimeOffset.UtcNow - since.Value;
        return span.TotalMinutes < 1 ? "vừa xong" : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} phút" : span.TotalDays < 1 ? $"{(int)span.TotalHours} giờ" : $"{(int)span.TotalDays} ngày";
    }
    internal static string ShortId(string id) => Guid.TryParse(id, out var value) ? value.ToString("N")[..8].ToUpperInvariant() : id;
    internal static Label Text(string text, Font? font = null, Color? color = null) => new() { Text = text, UseMnemonic = false, AutoSize = false, AutoEllipsis = true, Font = font ?? Body, ForeColor = color ?? Ui.Ink, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty };
    internal static void Draw(Graphics g, string text, Font font, Rectangle area, Color color, TextFormatFlags align = TextFormatFlags.Left) =>
        TextRenderer.DrawText(g, text, font, area, color, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping | align);
    // A record code differs at its end, so a code that does not fit loses its middle instead.
    internal static string TrimCode(Graphics g, string text, Font font, int width)
    {
        const int tail = 8;
        if (text.Length <= tail + 6 || !char.IsAsciiLetterOrDigit(text[^1]) || !System.Text.RegularExpressions.Regex.IsMatch(text, "[A-Z]{2,}-[0-9]{6,}[0-9A-Z-]*$")) return text;
        int Size(string value) => TextRenderer.MeasureText(g, value, font, System.Drawing.Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        if (Size(text) <= width) return text;
        for (var head = text.Length - tail - 1; head > 5; head--) { var shorter = text[..head] + "…" + text[^tail..]; if (Size(shorter) <= width) return shorter; }
        return text;
    }
    // Natural button size. AutoSize buttons only grow, so a button stretched once would never shrink again.
    internal static Size Fit(Button button)
    {
        if (button.AutoSize) button.AutoSize = false;
        var text = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty, TextFormatFlags.NoPrefix);
        return new Size(Math.Max(button.S(72), text.Width + button.S(30)), button is BzButton { Primary: true } ? button.S(40) : Math.Max(button.S(34), text.Height + button.S(14)));
    }
    internal static Button Plain(string text, string name, EventHandler click) { var button = Ui.Button(text, click); button.AccessibleName = name; button.AutoSize = false; button.MinimumSize = Size.Empty; button.Margin = Padding.Empty; button.Padding = Padding.Empty; button.Font = Small; return button; }
    internal static void Tick(Graphics g, Control owner, Rectangle area, bool on, bool locked)
    {
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; var d = owner.S(18); var box = new Rectangle(area.Left, area.Top + (area.Height - d) / 2, d, d);
        using (var path = FieldPaint.Shape(box, owner.S(4))) { using var fill = new SolidBrush(on ? locked ? Ui.Muted : Ui.Primary : Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(on ? locked ? Ui.Muted : Ui.Primary : Ui.ControlBorder); g.DrawPath(edge, path); }
        if (on) { using var tick = new Pen(Color.White, 2f * owner.DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; g.DrawLines(tick, [new PointF(box.Left + d * .25f, box.Top + d * .52f), new(box.Left + d * .43f, box.Top + d * .7f), new(box.Left + d * .76f, box.Top + d * .32f)]); }
        g.SmoothingMode = mode;
    }
    internal static int Pill(Graphics g, Control owner, string text, Tone tone, int x, int centerY, bool rightAligned = false, Color? back = null)
    {
        var width = TextRenderer.MeasureText(g, text, SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + owner.S(16); var height = owner.S(24);
        var area = new Rectangle(rightAligned ? x - width : x, centerY - height / 2, width, height);
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(area, owner.S(6))) using (var fill = new SolidBrush(back ?? Back(tone))) g.FillPath(fill, path);
        g.SmoothingMode = mode;
        Draw(g, text, SmallStrong, area, Ink(tone), TextFormatFlags.HorizontalCenter);
        return width;
    }
    internal static void Chevron(Graphics g, Control owner, int right, int centerY, Color color)
    {
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; var a = owner.S(4);
        using var pen = new Pen(color, 1.6f * owner.DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLines(pen, [new Point(right - a, centerY - a), new Point(right, centerY), new Point(right - a, centerY + a)]); g.SmoothingMode = mode;
    }
    internal static async Task<List<JsonElement>> AllRows(ApiClient api, string module, string query, int maxPages, CancellationToken token, Action<bool>? truncated = null)
    {
        var rows = new List<JsonElement>();
        for (var page = 1; ; page++)
        {
            var data = await api.GetAsync<JsonElement>($"api/admin/data/{module}?q={Uri.EscapeDataString(query)}&page={page}&pageSize=100", token);
            rows.AddRange(Ui.Rows(data)); var total = Int(data, "totalCount");
            if (page * 100 >= total) { truncated?.Invoke(false); return rows; }
            if (page >= maxPages) { truncated?.Invoke(true); return rows; }
        }
    }
    // A secondary block may fail alone. Null means "not loaded", which must never be shown as zero.
    internal static async Task<T?> Optional<T>(Func<Task<T>> read) where T : class
    {
        try { return await read(); }
        catch (ApiException ex) when (ex.Status != 401) { return null; }
        catch (HttpRequestException) { return null; }
    }
}

/// <summary>White rounded surface with an optional title row and one body control.</summary>
internal class Card : Panel
{
    private string title = "", note = "", pill = ""; private Tone tone = Tone.Accent; private Control? body; private Button? action;
    internal Card() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Title { get => title; set { title = value; AccessibleName = value; PerformLayout(); Invalidate(); } }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Note { get => note; set { note = value; Invalidate(); } }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int BodyInset { get; set; } = 1;
    internal string PillText => pill;
    internal void SetPill(string text, Tone kind = Tone.Accent) { pill = text; tone = kind; AccessibleDescription = text; Invalidate(); }
    internal T SetBody<T>(T control) where T : Control { body = control; Controls.Add(control); PerformLayout(); return control; }
    internal void SetAction(Button button) { action = button; button.Margin = Padding.Empty; Controls.Add(button); button.BringToFront(); PerformLayout(); }
    /// <summary>Takes the header button away again (disposing it), for cards whose action depends on the record shown.</summary>
    internal void ClearAction() { if (action is null) return; Controls.Remove(action); action.Dispose(); action = null; PerformLayout(); Invalidate(); }
    private int HeaderHeight => title.Length == 0 ? 0 : this.S(48);
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); var inset = this.S(BodyInset) + 1;
        if (action is not null) { var size = Kit.Fit(action); action.SetBounds(Width - size.Width - this.S(10), (HeaderHeight - size.Height) / 2 + this.S(2), size.Width, size.Height); }
        body?.SetBounds(inset, Math.Max(inset, HeaderHeight), Math.Max(0, Width - inset * 2), Math.Max(0, Height - Math.Max(inset, HeaderHeight) - this.S(Math.Max(6, BodyInset)) - 1));
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle);
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10)); using var fill = new SolidBrush(Ui.Surface); using var border = new Pen(Ui.Line);
        e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); if (title.Length == 0) return;
        var y = HeaderHeight / 2 + this.S(2); var right = (action?.Left ?? Width - this.S(8)) - this.S(8);
        var width = TextRenderer.MeasureText(e.Graphics, title, Kit.Section, Size.Empty, TextFormatFlags.NoPrefix).Width;
        Kit.Draw(e.Graphics, title, Kit.Section, new Rectangle(this.S(16), y - this.S(16), Math.Min(width, right - this.S(16)), this.S(32)), Ui.Ink);
        var x = this.S(16) + width + this.S(4); if (pill.Length > 0 && x < right - this.S(40)) x += Kit.Pill(e.Graphics, this, pill, tone, x, y) + this.S(8);
        if (note.Length > 0 && right - x > this.S(60)) Kit.Draw(e.Graphics, note, Kit.Small, new Rectangle(x, y - this.S(14), right - x, this.S(28)), Ui.Muted, TextFormatFlags.Right);
    }
}

/// <summary>One clickable figure inside a <see cref="StatStrip"/>.</summary>
internal sealed class StatTile : Button
{
    private string caption, value = "—", detail = ""; private Tone tone; private bool hover, selected, compact;
    internal StatTile(string name, string caption)
    {
        Name = name; this.caption = caption; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; BackColor = Ui.Surface; Cursor = Cursors.Hand; TabStop = true; Describe();
    }
    internal string Value => value; internal string Caption => caption;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    /// <summary>Used only where the full caption does not fit.</summary>
    internal string Short { get; set; } = "";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Selected { get => selected; set { selected = value; Describe(); Invalidate(); } }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Compact { get => compact; set { compact = value; Invalidate(); } }
    internal void Set(string newValue, string newDetail, Tone newTone = Tone.Neutral) { value = newValue; detail = newDetail; tone = newTone; Describe(); Invalidate(); }
    private void Describe() { AccessibleName = caption + ": " + value; AccessibleDescription = detail + (selected ? ". Đang lọc theo mục này." : ""); Text = caption; }
    private string Fitted(Graphics g, int width) => Short.Length > 0 && TextRenderer.MeasureText(g, caption, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width > width ? Short : caption;
    // A long amount steps down in size instead of being cut.
    private Font Fits(Graphics g, Font wanted, int width, params Font[] smaller)
    {
        foreach (var font in smaller.Prepend(wanted)) if (TextRenderer.MeasureText(g, value, font, Size.Empty, TextFormatFlags.NoPrefix).Width <= width + this.S(6)) return font;
        return smaller[^1];
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Ui.Surface); g.SmoothingMode = SmoothingMode.AntiAlias;
        var face = Rectangle.Inflate(ClientRectangle, -this.S(4), -this.S(4));
        if (selected || hover) { using var path = FieldPaint.Shape(face, this.S(8)); using var fill = new SolidBrush(selected ? Ui.Soft : Ui.Paper); g.FillPath(fill, path); }
        if (selected) { using var bar = new SolidBrush(Ui.Primary); g.FillRectangle(bar, face.Left + this.S(12), face.Bottom - this.S(3), face.Width - this.S(24), this.S(3)); }
        var left = this.S(18); var width = Width - left - this.S(14); var color = !Enabled ? Ui.Muted : tone is Tone.Neutral ? Ui.Ink : Kit.Ink(tone);
        if (compact)
        {
            Kit.Draw(g, Fitted(g, width), Kit.Small, new Rectangle(left, this.S(8), width, this.S(20)), Ui.Muted);
            Kit.Draw(g, value, Fits(g, Kit.CompactFigure, width, Kit.Section, Kit.Strong), new Rectangle(left - 2, this.S(27), width + this.S(8), this.S(30)), color);
        }
        else
        {
            Kit.Draw(g, Fitted(g, width - this.S(16)), Kit.Small, new Rectangle(left, this.S(10), width - this.S(16), this.S(20)), Ui.Muted);
            Kit.Draw(g, value, Fits(g, Kit.Figure, width, Kit.CompactFigure, Kit.Section), new Rectangle(left - this.S(2), this.S(29), width, this.S(36)), color);
            Kit.Draw(g, detail, Kit.Small, new Rectangle(left, this.S(65), width, this.S(20)), Ui.Muted);
            if (hover) Kit.Chevron(g, this, Width - this.S(18), this.S(23), Ui.Muted);
        }
        if (Focused && ShowFocusCues) { using var path = FieldPaint.Shape(face, this.S(8)); using var pen = new Pen(Ui.Focus, 2); g.DrawPath(pen, path); }
    }
}

/// <summary>A single card holding 3-5 figures. Each figure is a filter or a link.</summary>
internal sealed class StatStrip : Panel
{
    private readonly List<StatTile> tiles = [];
    internal IReadOnlyList<StatTile> Tiles => tiles;
    internal StatStrip() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; }
    internal StatTile Add(string name, string caption, Action open)
    {
        var tile = new StatTile(name, caption); tile.Click += (_, _) => open(); tiles.Add(tile); Controls.Add(tile); return tile;
    }
    internal int PreferredHeight(bool compact) => this.S(compact ? 66 : 96);
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (tiles.Count == 0) return; var compact = Height < this.S(90); var inset = this.S(6); var width = (Width - inset * 2) / (float)tiles.Count;
        for (var i = 0; i < tiles.Count; i++) { var x = inset + (int)(i * width); tiles[i].Compact = compact; tiles[i].SetBounds(x + (i > 0 ? 1 : 0), 2, (int)(inset + (i + 1) * width) - x - (i > 0 ? 1 : 0), Math.Max(0, Height - 5)); }
        Invalidate();
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle); if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10)); using var fill = new SolidBrush(Ui.Surface); using var border = new Pen(Ui.Line); e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
    }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); using var divider = new Pen(Ui.Line); foreach (var tile in tiles.Skip(1)) e.Graphics.DrawLine(divider, tile.Left - 1, this.S(18), tile.Left - 1, Height - this.S(18)); }
}

/// <summary>Pill tabs with an optional count. Native radio buttons keep arrow-key navigation.</summary>
internal sealed class SegmentTabs : Panel
{
    private readonly List<Segment> items = []; private bool changing;
    internal event Action<string>? Changed;
    internal SegmentTabs() { DoubleBuffered = true; BackColor = Ui.Paper; AccessibleRole = AccessibleRole.PageTabList; }
    internal string Selected => items.FirstOrDefault(x => x.Checked)?.Key ?? "";
    internal Segment Add(string key, string text)
    {
        var item = new Segment(key, text) { Checked = items.Count == 0 }; items.Add(item); Controls.Add(item);
        item.CheckedChanged += (_, _) => { if (item.Checked && !changing) Changed?.Invoke(key); }; item.SizeNeeded += () => { PerformLayout(); Parent?.PerformLayout(this, "Text"); }; return item;
    }
    internal void Select(string key, bool notify = true) { var item = items.FirstOrDefault(x => x.Key == key); if (item is null || item.Checked) return; changing = !notify; try { item.Checked = true; } finally { changing = false; } }
    // A custom choice outside the tabs leaves none selected; the first one stays reachable by Tab.
    internal void Clear() { changing = true; try { foreach (var item in items) item.Checked = false; if (items.FirstOrDefault(x => x.Shown) is { } first) first.TabStop = true; } finally { changing = false; } }
    /// <summary>Takes a choice off the strip without leaving its gap, or puts it back; every choice is shown by default.</summary>
    internal void Show(string key, bool on) { if (items.FirstOrDefault(x => x.Key == key) is not { } item || item.Shown == on) return; item.Shown = on; item.Visible = on; PerformLayout(); }
    internal void SetCount(string key, int? count, bool more = false) => items.FirstOrDefault(x => x.Key == key)?.SetCount(count, more);
    /// <summary>Marks a choice that holds work of the reader's own with a small dot, said aloud too.</summary>
    internal void SetMark(string key, bool on) => items.FirstOrDefault(x => x.Key == key)?.SetMark(on);
    internal IReadOnlyList<Segment> Items => items;
    internal int PreferredWidth => items.Where(x => x.Shown).Sum(x => x.Measure() + this.S(4));
    /// <summary>-1: each tab at its own width. Otherwise the tabs share the whole width evenly with this logical gap, so they can head columns.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int SpreadGap { get; set; } = -1;
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (SpreadGap >= 0 && items.Count(x => x.Shown) is var count and > 0)
        {
            var space = this.S(SpreadGap); var each = (Width - space * (count - 1)) / count; var at = 0;
            foreach (var item in items.Where(x => x.Shown)) { item.SetBounds(at, 0, Math.Max(10, each), Height); at += each + space; }
            return;
        }
        // Too narrow for every tab: squeeze their padding evenly rather than cut the last one off.
        var gap = this.S(4); var shown = items.Where(x => x.Shown).ToList(); var natural = Math.Max(1, shown.Sum(x => x.Measure()));
        var scale = Width > 0 && natural + gap * Math.Max(0, shown.Count - 1) > Width ? Math.Max(0, Width - gap * Math.Max(0, shown.Count - 1)) / (float)natural : 1f;
        var left = 0;
        foreach (var item in shown) { var width = (int)(item.Measure() * scale); item.SetBounds(left, 0, width, Height); left += width + gap; }
    }

    internal sealed class Segment : RadioButton
    {
        private bool hover; private string count = "";
        internal string Key { get; } internal event Action? SizeNeeded;
        /// <summary>False while the strip leaves this choice out (see <see cref="SegmentTabs.Show"/>).</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool Shown { get; set; } = true;
        internal Segment(string key, string text)
        {
            Key = key; Name = "segment_" + key; Text = text; AccessibleName = text; Appearance = Appearance.Button; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        internal string CountText => count;
        private bool marked;
        internal bool Marked => marked;
        /// <summary>The full name said aloud while the tab shows a shorter one; empty to say what is shown.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal string Spoken { get; set; } = "";
        internal void SetCount(int? value, bool more) { count = value is null ? "" : Kit.N(value.Value) + (more ? "+" : ""); Describe(); SizeNeeded?.Invoke(); Invalidate(); }
        internal void SetMark(bool on) { if (marked == on) return; marked = on; Describe(); SizeNeeded?.Invoke(); Invalidate(); }
        internal void Describe() => AccessibleName = (Spoken.Length > 0 ? Spoken : Text) + (count.Length > 0 ? " " + count : "") + (marked ? ", có việc của bạn" : "");
        private int Dot => marked ? this.S(10) : 0;
        internal int Measure() => TextRenderer.MeasureText(Text, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix).Width + Dot + (count.Length > 0 ? TextRenderer.MeasureText(count, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(14) : 0) + this.S(22);
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        // A radio button that gains focus without the mouse "clicks" itself. When a button being disabled while it sends
        // hands focus on to a choice, that would change the answer silently, and a retry would send something else. On
        // focus, only an arrow key chooses; a click and Space still do.
        private bool entering;
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern short GetKeyState(int key);
        private static bool Arrow => new[] { Keys.Left, Keys.Right, Keys.Up, Keys.Down }.Any(k => GetKeyState((int)k) < 0);
        protected override void OnEnter(EventArgs e) { entering = true; try { base.OnEnter(e); } finally { entering = false; } }
        protected override void OnClick(EventArgs e) { if (entering && !Arrow) return; base.OnClick(e); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); TabStop = Checked; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; var face = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Checked || hover) { using var path = FieldPaint.Shape(face, this.S(8)); using var fill = new SolidBrush(Checked ? Ui.Soft : Motion.Blend(Parent?.BackColor ?? Ui.Paper, Ui.Primary, .05)); g.FillPath(fill, path); }
            // A choice the case does not allow fades, so it never reads as one more option.
            var color = !Enabled ? Motion.Blend(Ui.Muted, Parent?.BackColor ?? Ui.Paper, .55) : Checked ? Ui.Primary : Ui.Muted; var text = TextRenderer.MeasureText(g, Text, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix).Width;
            var badgeWidth = count.Length > 0 ? Math.Max(TextRenderer.MeasureText(g, count, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(8), this.S(24)) : 0;
            // Squeezed tabs centre their content in what is left; at full size this is the usual inset.
            var inset = Width >= Measure() ? this.S(11) : Math.Max(this.S(2), (Width - text - Dot - (badgeWidth > 0 ? this.S(4) + badgeWidth : 0)) / 2);
            Kit.Draw(g, Text, Kit.Strong, new Rectangle(inset, 0, text, Height), color);
            if (marked) { var d = this.S(6); using var dot = new SolidBrush(Ui.Primary); g.FillEllipse(dot, inset + text + this.S(2), Height / 2 - this.S(9), d, d); }
            if (count.Length > 0)
            {
                var badge = new Rectangle(inset + text + Dot + this.S(4), (Height - this.S(22)) / 2, badgeWidth, this.S(22));
                using var path = FieldPaint.Shape(badge, this.S(11)); using var fill = new SolidBrush(Checked ? Ui.Primary : Ui.Line); g.FillPath(fill, path); Kit.Draw(g, count, Kit.SmallStrong, badge, Checked ? Color.White : Ui.Ink, TextFormatFlags.HorizontalCenter);
            }
            if (Focused && ShowFocusCues) { using var path = FieldPaint.Shape(face, this.S(8)); using var pen = new Pen(Ui.Focus, 2); g.DrawPath(pen, path); }
        }
    }
}

/// <summary>Text shown in a <see cref="KitGrid"/> cell. Sorting uses the real value, not the text.</summary>
internal sealed record KitCell(string Main, string Sub = "", Tone? Pill = null, Color? Color = null, bool Bold = false, IComparable? Order = null, bool Mono = false, float? Meter = null, bool Stack = false, KitBar? Bar = null) : IComparable
{
    public int CompareTo(object? other) => other is not KitCell cell ? 1 : Order is not null && cell.Order is not null ? Order.CompareTo(cell.Order) : string.Compare(Main, cell.Main, StringComparison.CurrentCultureIgnoreCase);
    public override string ToString() => Sub.Length > 0 ? Main + " · " + Sub : Main;
}
internal sealed record KitRow(string Key, object Source, params KitCell[] Cells);
/// <summary>A bar under a cell's text: parts laid end to end from the left, on a scale shared by the whole list, with a
/// surface gap between parts. <paramref name="Scale"/> is the value that fills the column.</summary>
internal sealed record KitBar(long Scale, params (long Value, Color Color)[] Parts)
{
    /// <summary>Pixel lengths of the parts in a column <paramref name="room"/> wide; a part above zero is never thinner than
    /// <paramref name="least"/>, so a small amount still shows.</summary>
    internal int[] Lengths(int room, int least) => Parts.Select(p => p.Value <= 0 || Scale <= 0 ? 0 : Math.Max(least, (int)Math.Round(room * (double)p.Value / Scale))).ToArray();
}

/// <summary>Thin scroll bar. Keyboard and wheel scrolling stay with the list it belongs to.</summary>
internal sealed class SlimBar : Control
{
    private int total, page, position, grab = -1; private bool hover;
    internal event Action<int>? Moved;
    internal SlimBar() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.ScrollBar; Visible = false; }
    internal void Set(int all, int visible, int at) { total = all; page = Math.Max(1, visible); position = Math.Clamp(at, 0, Math.Max(0, all - page)); var show = all > visible && Height > 10;
        // Visible reads false while a parent is hidden, so compare with the bar's own state: a list filled out of sight
        // and then given room would otherwise keep a bar it no longer needs.
        if (wanted != show || Visible != show) { wanted = show; Visible = show; } Invalidate(); }
    private bool wanted;
    private Rectangle Thumb { get { var height = Math.Max(this.S(28), Height * page / Math.Max(1, total)); var top = total <= page ? 0 : (Height - height) * position / (total - page); var width = this.S(hover || grab >= 0 ? 8 : 5); return new Rectangle(Width - width - this.S(2), top, width, height); } }
    private void MoveTo(int y) { var height = Thumb.Height; if (Height <= height) return; Moved?.Invoke(Math.Clamp((int)Math.Round((y - Math.Max(0, grab)) * (total - page) / (double)(Height - height)), 0, total - page)); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return; var thumb = Thumb; if (e.Y >= thumb.Top && e.Y < thumb.Bottom) { grab = e.Y - thumb.Top; Invalidate(); } else Moved?.Invoke(Math.Clamp(position + (e.Y < thumb.Top ? -page : page), 0, Math.Max(0, total - page))); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (grab >= 0) MoveTo(e.Y); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); grab = -1; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; var thumb = Thumb; if (thumb.Width < 2 || thumb.Height < 2) return; using var path = FieldPaint.Shape(thumb, thumb.Width / 2); using var fill = new SolidBrush(hover || grab >= 0 ? Ui.Muted : ColorTranslator.FromHtml("#C9C5C7")); e.Graphics.FillPath(fill, path); }
}

/// <summary>Scrolling column of controls with the same thin scroll bar as the lists.</summary>
internal sealed class ScrollArea : Panel
{
    private readonly SlimBar bar = new(); private int offset;
    internal Panel Body { get; } = new() { BackColor = Ui.Surface };
    internal ScrollArea(Color? back = null) { BackColor = Body.BackColor = bar.BackColor = back ?? Ui.Surface; Controls.Add(bar); Controls.Add(Body); bar.Moved += x => Go(x); Body.ControlAdded += (_, e) => e.Control!.Enter += (_, _) => Reveal(e.Control); }
    internal int BodyWidth => Math.Max(20, Width - this.S(4));
    /// <summary>Raised after every move or resize, so a pinned neighbour can show that more lies below.</summary>
    internal event Action? Scrolled;
    internal bool MoreBelow => Body.Height - offset > Height + 1;
    internal void SetHeight(int height) { Body.SetBounds(0, -offset, Width, height); Go(offset); }
    internal void ToTop() => Go(0);
    private void Go(int value) { offset = Math.Clamp(value, 0, Math.Max(0, Body.Height - Height)); if (Body.Top != -offset) Body.Top = -offset; bar.SetBounds(Width - this.S(12), 0, this.S(12), Height); bar.Set(Body.Height, Height, offset); bar.BringToFront(); Scrolled?.Invoke(); }
    /// <summary>Scrolls just enough to show <paramref name="control"/>, which may sit deep inside one of the body's children.</summary>
    internal void Reveal(Control control)
    {
        var place = control.Parent == Body ? control.Bounds : Body.RectangleToClient(control.Parent!.RectangleToScreen(control.Bounds));
        RevealArea(place);
    }
    /// <summary>Scrolls just enough to show <paramref name="place"/>, given in the body's coordinates (an item drawn inside one control).</summary>
    internal void RevealArea(Rectangle place)
    {
        if (place.Top < offset) Go(place.Top - this.S(8)); else if (place.Bottom > offset + Height) Go(Math.Min(place.Top - this.S(8), place.Bottom - Height + this.S(8)));
    }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Go(offset - Math.Sign(e.Delta) * this.S(64)); if (e is HandledMouseEventArgs handled) handled.Handled = true; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (Body is not null) { Body.Width = Width; Go(offset); } }
}

/// <summary>Read-only list with two-line cells, stable selection across refresh/sort and real keyboard support.</summary>
internal sealed class KitGrid : DataGridView
{
    private readonly SlimBar bar = new(); private bool filling, oneClick; private int hoverRow = -1; private string? selected; private int rowHeight = 56;
    internal event Action<object?>? RowSelected; internal event Action<object>? RowOpened;
    internal bool IsFilling => filling;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Flush { get; set; } // text lines up with the surrounding panel
    /// <summary>A list only read, never acted on: no hover, no current row, no focus stop, so nothing on it looks clickable.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Passive { get => passive; set { passive = value; TabStop = !value; } }
    private bool passive;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int LogicalRowHeight { get => rowHeight; set { rowHeight = value; RowTemplate.Height = this.S(value); } }
    internal KitGrid(string name, string label, bool headers = true, bool openOnClick = false, int height = 56)
    {
        Name = name; AccessibleName = label; oneClick = openOnClick; DoubleBuffered = true; ReadOnly = true; MultiSelect = false; SelectionMode = DataGridViewSelectionMode.FullRowSelect; AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = AllowUserToResizeColumns = false;
        RowHeadersVisible = false; ColumnHeadersVisible = headers; BackgroundColor = Ui.Surface; BorderStyle = BorderStyle.None; GridColor = Ui.Line; CellBorderStyle = DataGridViewCellBorderStyle.None; ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None; EnableHeadersVisualStyles = false; ScrollBars = ScrollBars.None; Controls.Add(bar); bar.Moved += row => { if (row < RowCount) FirstDisplayedScrollingRowIndex = row; };
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; ColumnHeadersHeight = this.S(38); LogicalRowHeight = height; AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; StandardTab = true; ShowCellToolTips = true; Font = Kit.Body;
        ColumnHeadersDefaultCellStyle = new() { BackColor = Ui.Surface, ForeColor = Ui.Muted, SelectionBackColor = Ui.Surface, SelectionForeColor = Ui.Muted, Font = Kit.SmallStrong, Padding = new Padding(this.S(10), 0, this.S(6), 0), WrapMode = DataGridViewTriState.False };
        DefaultCellStyle = new() { BackColor = Ui.Surface, ForeColor = Ui.Ink, SelectionBackColor = Ui.Soft, SelectionForeColor = Ui.Ink };
    }
    internal DataGridViewColumn AddColumn(string name, string header, float weight, int minimum, bool right = false, bool sortable = true)
    {
        var column = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, MinimumWidth = this.S(minimum), ValueType = typeof(KitCell), SortMode = sortable && ColumnHeadersVisible ? DataGridViewColumnSortMode.Automatic : DataGridViewColumnSortMode.NotSortable };
        column.DefaultCellStyle.Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
        column.HeaderCell.Style.Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
        Columns.Add(column); return column;
    }
    internal string? SelectedKey => CurrentRow is { Index: >= 0, Tag: KitRow row } ? row.Key : null;
    internal object? SelectedSource => CurrentRow is { Index: >= 0, Tag: KitRow row } ? row.Source : null;
    internal void Fill(IReadOnlyList<KitRow> rows, string? select = null)
    {
        var key = select ?? selected ?? SelectedKey; var scroll = FirstDisplayedScrollingRowIndex; var sort = SortedColumn; var order = SortOrder;
        filling = true; SuspendLayout();
        try
        {
            Rows.Clear();
            foreach (var row in rows) { var index = Rows.Add(row.Cells.Cast<object>().ToArray()); Rows[index].Tag = row; Rows[index].Height = this.S(rowHeight); }
            if (sort is not null && order != SortOrder.None) base.Sort(sort, order == SortOrder.Ascending ? System.ComponentModel.ListSortDirection.Ascending : System.ComponentModel.ListSortDirection.Descending);
            if (scroll >= 0 && scroll < Rows.Count) FirstDisplayedScrollingRowIndex = scroll;
            if (!Choose(key) && Rows.Count > 0) CurrentCell = Rows[0].Cells[FirstColumn];
            // The scroll kept from the last fill may belong to another list (a queue switch), and choosing a row that is
            // already current does not scroll to it, so bring the chosen row into view here.
            if (CurrentCell is { } current && FirstDisplayedScrollingRowIndex >= 0 && (current.RowIndex < FirstDisplayedScrollingRowIndex || current.RowIndex >= FirstDisplayedScrollingRowIndex + Math.Max(1, DisplayedRowCount(false))))
                FirstDisplayedScrollingRowIndex = current.RowIndex;
        }
        finally { ResumeLayout(); filling = false; }
        UpdateBar(); selected = SelectedKey; RowSelected?.Invoke(SelectedSource);
    }
    private int Headers => ColumnHeadersVisible ? ColumnHeadersHeight : 0;
    private void UpdateBar()
    {
        if (IsDisposed || Disposing || bar is null) return; var row = Math.Max(1, this.S(rowHeight)); var fits = Math.Max(1, (Height - Headers) / row);
        bar.SetBounds(Width - this.S(12), Headers, this.S(12), Math.Max(0, Height - Headers)); bar.Set(RowCount, fits, Math.Max(0, FirstDisplayedScrollingRowIndex)); if (bar.Visible) bar.BringToFront();
    }
    protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); UpdateBar(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateBar(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        var row = Math.Max(1, this.S(rowHeight)); var fits = Math.Max(1, (Height - Headers) / row); if (RowCount <= fits || FirstDisplayedScrollingRowIndex < 0) return; // the parent may scroll instead
        var target = Math.Clamp(FirstDisplayedScrollingRowIndex - Math.Sign(e.Delta) * 2, 0, RowCount - fits); if (target != FirstDisplayedScrollingRowIndex) FirstDisplayedScrollingRowIndex = target; UpdateBar(); if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    private int FirstColumn => Columns.Cast<DataGridViewColumn>().First(x => x.Visible).Index;
    private int LastColumn => Columns.Cast<DataGridViewColumn>().Last(x => x.Visible).Index;
    private bool Choose(string? key)
    {
        if (key is null) return false;
        foreach (DataGridViewRow row in Rows) if (row.Tag is KitRow item && item.Key == key) { CurrentCell = row.Cells[FirstColumn]; return true; }
        return false;
    }
    internal bool SelectKey(string key) { var found = Choose(key); if (found) { selected = key; } return found; }
    public override void Sort(DataGridViewColumn column, System.ComponentModel.ListSortDirection direction) { var key = SelectedKey; filling = true; try { base.Sort(column, direction); Choose(key); } finally { filling = false; } }
    protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e) { var key = SelectedKey; filling = true; try { base.OnColumnHeaderMouseClick(e); Choose(key); } finally { filling = false; } }
    protected override void OnCurrentCellChanged(EventArgs e) { base.OnCurrentCellChanged(e); if (filling || IsDisposed || Disposing) return; if (SelectedKey == selected) return; selected = SelectedKey; RowSelected?.Invoke(SelectedSource); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter && SelectedSource is { } item) { e.Handled = e.SuppressKeyPress = true; RowOpened?.Invoke(item); return; } base.OnKeyDown(e); }
    protected override bool ProcessDialogKey(Keys keyData) { if (keyData == Keys.Enter && SelectedSource is { } item) { RowOpened?.Invoke(item); return true; } return base.ProcessDialogKey(keyData); }
    protected override void OnCellClick(DataGridViewCellEventArgs e) { base.OnCellClick(e); if (oneClick && !passive && e.RowIndex >= 0 && Rows[e.RowIndex].Tag is KitRow row) RowOpened?.Invoke(row.Source); }
    protected override void OnCellDoubleClick(DataGridViewCellEventArgs e) { base.OnCellDoubleClick(e); if (!oneClick && e.RowIndex >= 0 && Rows[e.RowIndex].Tag is KitRow row) RowOpened?.Invoke(row.Source); }
    protected override void OnCellMouseEnter(DataGridViewCellEventArgs e) { base.OnCellMouseEnter(e); if (passive || e.RowIndex == hoverRow) return; var old = hoverRow; hoverRow = e.RowIndex; if (old >= 0 && old < Rows.Count) InvalidateRow(old); if (hoverRow >= 0) InvalidateRow(hoverRow); Cursor = oneClick && hoverRow >= 0 ? Cursors.Hand : Cursors.Default; }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); var old = hoverRow; hoverRow = -1; if (old >= 0 && old < Rows.Count) InvalidateRow(old); }
    protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e) { base.OnCellToolTipTextNeeded(e); if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && Rows[e.RowIndex].Cells[e.ColumnIndex].Value is KitCell cell && cell.Pill is null) e.ToolTipText = cell.Sub.Length > 0 ? cell.Main + "\n" + cell.Sub : cell.Main; }
    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e); if (e.Handled) return; var g = e.Graphics!;
        if (e.RowIndex < 0)
        {
            using var white = new SolidBrush(Ui.Surface); g.FillRectangle(white, e.CellBounds); using var line = new Pen(Ui.Line); g.DrawLine(line, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
            if (e.ColumnIndex >= 0)
            {
                var column = Columns[e.ColumnIndex]; var right = column.DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight; var first = column.Index == FirstColumn;
                var text = column.HeaderText + (SortedColumn == column ? SortOrder == SortOrder.Ascending ? "  ↑" : "  ↓" : "");
                Kit.Draw(g, text, Kit.SmallStrong, new Rectangle(e.CellBounds.Left + this.S(first ? 16 : 10), e.CellBounds.Top, e.CellBounds.Width - this.S(first ? 22 : 20), e.CellBounds.Height), SortedColumn == column ? Ui.Primary : Ui.Muted, right ? TextFormatFlags.Right : TextFormatFlags.Left);
            }
            e.Handled = true; return;
        }
        if (e.ColumnIndex < 0 || e.Value is not KitCell cell) return;
        // oneClick lists are links: the current row is marked only while the list has keyboard focus.
        var current = !passive && (e.State & DataGridViewElementStates.Selected) != 0 && (!oneClick || Focused); var bounds = e.CellBounds;
        using (var fill = new SolidBrush(current ? Ui.Soft : e.RowIndex == hoverRow ? Ui.Paper : Ui.Surface)) g.FillRectangle(fill, bounds);
        using (var line = new Pen(Ui.Line)) if (e.RowIndex < Rows.Count - 1 || ColumnHeadersVisible) g.DrawLine(line, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
        var leading = e.ColumnIndex == FirstColumn; var trailing = e.ColumnIndex == LastColumn; if (leading && current && !oneClick) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, bounds.Left, bounds.Top, this.S(3), bounds.Height - 1); }
        var alignRight = Columns[e.ColumnIndex].DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight; var before = this.S(leading ? Flush ? 0 : 16 : 10); var after = this.S(leading ? 6 : trailing && Flush ? 0 : 10) + (bar.Visible && trailing ? this.S(6) : 0); var area = new Rectangle(bounds.Left + before, bounds.Top, Math.Max(1, bounds.Width - before - after), bounds.Height - 1);
        var flags = alignRight ? TextFormatFlags.Right : TextFormatFlags.Left; var ink = cell.Color ?? Ui.Ink; var font = cell.Mono ? Kit.Code : cell.Bold ? Kit.Strong : Kit.Body;
        if (cell.Main is "☑" or "☐") Kit.Tick(g, this, area, cell.Main == "☑", cell.Color is not null);
        else if (cell.Main == "›") Kit.Chevron(g, this, area.Right - this.S(2), bounds.Top + bounds.Height / 2, e.RowIndex == hoverRow ? Ui.Primary : Ui.Muted);
        else if (cell.Pill is { } tone && cell.Main.Length > 0)
        {
            // Stack puts the sub line under the pill, for lists where it says who acts next.
            var clip = g.Save(); g.SetClip(Rectangle.Intersect(bounds, e.ClipBounds), CombineMode.Intersect); var stack = cell.Stack && cell.Sub.Length > 0;
            var center = stack ? bounds.Top + (bounds.Height - this.S(44)) / 2 + this.S(12) : bounds.Top + bounds.Height / 2; Kit.Pill(g, this, cell.Main, tone, alignRight ? area.Right : area.Left, center, alignRight, current && tone == Tone.Accent ? Ui.Surface : null);
            if (stack) Kit.Draw(g, Kit.TrimCode(g, cell.Sub, Kit.Small, area.Width), Kit.Small, new Rectangle(area.Left, center + this.S(14), area.Width, this.S(19)), Ui.Muted, flags);
            g.Restore(clip);
        }
        else if (cell.Bar is { } parts)
        {
            // The amount on the first line, its note beside it while both fit; the bar under them.
            var line = new Rectangle(area.Left, bounds.Top + bounds.Height / 2 - this.S(20), area.Width, this.S(22));
            Kit.Draw(g, Kit.TrimCode(g, cell.Main, font, area.Width), font, line, ink, TextFormatFlags.Left);
            var main = TextRenderer.MeasureText(g, cell.Main, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            var sub = cell.Sub.Length > 0 ? TextRenderer.MeasureText(g, cell.Sub, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width : 0;
            if (sub > 0 && main + this.S(8) + sub <= area.Width) Kit.Draw(g, cell.Sub, Kit.Small, new Rectangle(area.Left + main + this.S(8), line.Top + this.S(2), sub, line.Height - this.S(2)), Ui.Muted);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var x = area.Left; var gap = this.S(2); var lengths = parts.Lengths(area.Width, this.S(3));
            for (var i = 0; i < lengths.Length; i++)
            {
                if (lengths[i] <= 0) continue;
                var width = Math.Min(lengths[i], area.Right - x); if (width <= 0) break;
                using var path = FieldPaint.Shape(new Rectangle(x, bounds.Top + bounds.Height / 2 + this.S(7), width, this.S(6)), this.S(3)); using var fill = new SolidBrush(parts.Parts[i].Color); g.FillPath(fill, path);
                x += width + gap;
            }
            g.SmoothingMode = SmoothingMode.Default;
        }
        else if (cell.Meter is { } level)
        {
            Kit.Draw(g, cell.Main, font, new Rectangle(area.Left, bounds.Top + bounds.Height / 2 - this.S(20), area.Width, this.S(22)), ink, flags);
            g.SmoothingMode = SmoothingMode.AntiAlias; var meter = new Rectangle(area.Left, bounds.Top + bounds.Height / 2 + this.S(6), area.Width, this.S(5));
            using var track = new SolidBrush(Kit.Back(Tone.Warn)); using var bar = new SolidBrush(level <= 0 ? Ui.Danger : Kit.Check); using (var path = FieldPaint.Shape(meter, this.S(3))) g.FillPath(track, path);
            var filled = (int)(meter.Width * Math.Clamp(level, 0, 1)); if (filled > this.S(4)) { using var path = FieldPaint.Shape(new Rectangle(meter.Left, meter.Top, filled, meter.Height), this.S(3)); g.FillPath(bar, path); }
            g.SmoothingMode = SmoothingMode.Default;
        }
        else if (cell.Sub.Length > 0)
        {
            var top = bounds.Top + (bounds.Height - this.S(40)) / 2; Kit.Draw(g, Kit.TrimCode(g, cell.Main, font, area.Width), font, new Rectangle(area.Left, top, area.Width, this.S(21)), ink, flags); Kit.Draw(g, Kit.TrimCode(g, cell.Sub, Kit.Small, area.Width), Kit.Small, new Rectangle(area.Left, top + this.S(21), area.Width, this.S(19)), Ui.Muted, flags);
        }
        else Kit.Draw(g, Kit.TrimCode(g, cell.Main, font, area.Width), font, area, ink, flags);
        if (Focused && CurrentRow?.Index == e.RowIndex && ShowFocusCues)
        {
            // Drawn cell by cell, so the outline spans the whole row.
            using var focus = new Pen(Ui.Focus); var bottom = bounds.Bottom - 2; g.DrawLine(focus, bounds.Left, bounds.Top, bounds.Right, bounds.Top); g.DrawLine(focus, bounds.Left, bottom, bounds.Right, bottom);
            if (leading) g.DrawLine(focus, bounds.Left, bounds.Top, bounds.Left, bottom);
            if (trailing) g.DrawLine(focus, bounds.Right - 1, bounds.Top, bounds.Right - 1, bottom);
        }
        e.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); ColumnHeadersHeight = this.S(38); LogicalRowHeight = rowHeight; foreach (DataGridViewRow row in Rows) row.Height = this.S(rowHeight); UpdateBar(); }
}

/// <summary>Search box with a visible scan hint and one-click clear.</summary>
internal sealed class SearchField : Panel
{
    private readonly bool scan; private readonly Button clear; private bool hover;
    internal TextBox Box { get; }
    internal event Action? Submitted;
    internal SearchField(string name, string placeholder, bool scan = false)
    {
        this.scan = scan; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; Cursor = Cursors.IBeam;
        Box = new TextBox { Name = name, BorderStyle = BorderStyle.None, PlaceholderText = placeholder, AccessibleName = placeholder, Font = Kit.Body, BackColor = Ui.Surface, ForeColor = Ui.Ink };
        clear = new Button { Name = name + "Clear", Text = "×", AccessibleName = "Xóa từ khóa", FlatStyle = FlatStyle.Flat, Visible = false, TabStop = false, Cursor = Cursors.Hand, BackColor = Ui.Surface, ForeColor = Ui.Muted, Font = new Font("Segoe UI", 12f) }; clear.FlatAppearance.BorderSize = 0;
        Controls.Add(Box); Controls.Add(clear); clear.Click += (_, _) => { Box.Clear(); Box.Focus(); };
        Box.TextChanged += (_, _) => clear.Visible = Box.TextLength > 0; Box.GotFocus += (_, _) => Invalidate(); Box.LostFocus += (_, _) => Invalidate(); MouseDown += (_, _) => Box.Focus(); Box.MouseEnter += (_, _) => { hover = true; Invalidate(); }; Box.MouseLeave += (_, _) => { hover = false; Invalidate(); };
        Box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submitted?.Invoke(); } else if (e.KeyCode == Keys.Escape && Box.TextLength > 0) { e.SuppressKeyPress = true; Box.Clear(); } };
    }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); var h = Box.PreferredHeight; Box.SetBounds(this.S(42), (Height - h) / 2, Math.Max(20, Width - this.S(42) - this.S(38)), h); clear.SetBounds(Width - this.S(36), this.S(4), this.S(32), Height - this.S(8)); }
    protected override void OnPaintBackground(PaintEventArgs e) { using var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper); e.Graphics.FillRectangle(outside, ClientRectangle); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; using (var path = FieldPaint.Shape(new Rectangle(1, 1, Width - 3, Height - 3), this.S(8))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var pen = new Pen(Box.Focused ? Ui.Focus : hover ? Ui.ControlBorder : Ui.Line, Box.Focused ? 2 : 1); g.DrawPath(pen, path); }
        var x = this.S(14); var y = Height / 2; using var stroke = new Pen(Box.Focused ? Ui.Primary : Ui.Muted, 1.6f * DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        if (scan) { var r = new Rectangle(x, y - this.S(8), this.S(18), this.S(16)); var c = this.S(4); g.DrawLines(stroke, [new Point(r.Left, r.Top + c), new(r.Left, r.Top), new(r.Left + c, r.Top)]); g.DrawLines(stroke, [new Point(r.Right - c, r.Top), new(r.Right, r.Top), new(r.Right, r.Top + c)]); g.DrawLines(stroke, [new Point(r.Left, r.Bottom - c), new(r.Left, r.Bottom), new(r.Left + c, r.Bottom)]); g.DrawLines(stroke, [new Point(r.Right - c, r.Bottom), new(r.Right, r.Bottom), new(r.Right, r.Bottom - c)]); for (var i = 0; i < 3; i++) g.DrawLine(stroke, r.Left + this.S(5 + i * 4), r.Top + this.S(4), r.Left + this.S(5 + i * 4), r.Bottom - this.S(4)); }
        else { var d = this.S(11); g.DrawEllipse(stroke, x, y - this.S(7), d, d); g.DrawLine(stroke, x + d - this.S(1), y + this.S(3), x + d + this.S(4), y + this.S(8)); }
    }
}

/// <summary>One stock total split into parts, always with written values.</summary>
internal sealed class StockBar : Control
{
    private (string Label, int Value, Color Color)[] parts = [];
    internal StockBar() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Chart; TabStop = false; }
    internal void Set(params (string Label, int Value, Color Color)[] values) { parts = values; AccessibleName = "Tồn theo trạng thái"; AccessibleDescription = string.Join(", ", values.Select(x => x.Label + " " + x.Value)); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (parts.Length == 0) return; g.SmoothingMode = SmoothingMode.AntiAlias; var total = parts.Sum(x => Math.Max(0, x.Value)); var bar = new Rectangle(0, this.S(2), Width - 1, this.S(10));
        using (var shape = FieldPaint.Shape(bar, this.S(5)))
        {
            using (var empty = new SolidBrush(Ui.Line)) g.FillPath(empty, shape); g.SetClip(shape);
            var x = (float)bar.Left; foreach (var part in parts.Where(p => p.Value > 0)) { var width = total == 0 ? 0 : bar.Width * part.Value / (float)total; using var fill = new SolidBrush(part.Color); g.FillRectangle(fill, x, bar.Top, width, bar.Height); x += width; using var gap = new SolidBrush(BackColor); g.FillRectangle(gap, x - this.S(2), bar.Top, this.S(2), bar.Height); }
            g.ResetClip();
        }
        var cell = Width / (float)parts.Length; var oneLine = Height < this.S(60);
        // On one line the space goes to the longer label first, so no figure is cut at the edge.
        int Need((string Label, int Value, Color Color) part) => this.S(13) + TextRenderer.MeasureText(g, part.Label, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width + TextRenderer.MeasureText(g, Kit.N(part.Value), Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPrefix).Width;
        var spare = oneLine ? Math.Max(0, (Width - parts.Sum(Need)) / Math.Max(1, parts.Length - 1)) : 0; var next = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            var left = oneLine ? next : (int)(i * cell); if (oneLine) next += Need(parts[i]) + spare; using var dot = new SolidBrush(parts[i].Color); g.FillEllipse(dot, left, this.S(29), this.S(8), this.S(8));
            if (oneLine)
            {
                var label = TextRenderer.MeasureText(g, parts[i].Label, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width; Kit.Draw(g, parts[i].Label, Kit.Small, new Rectangle(left + this.S(13), this.S(23), label, this.S(20)), Ui.Muted);
                Kit.Draw(g, Kit.N(parts[i].Value), Kit.SmallStrong, new Rectangle(left + this.S(12) + label, this.S(23), Width - left - label - this.S(12), this.S(20)), parts[i].Value == 0 ? Ui.Muted : Ui.Ink); continue;
            }
            Kit.Draw(g, parts[i].Label, Kit.Small, new Rectangle(left + this.S(13), this.S(23), (int)cell - this.S(14), this.S(20)), Ui.Muted); Kit.Draw(g, Kit.N(parts[i].Value), Kit.CompactFigure, new Rectangle(left - this.S(2), this.S(43), (int)cell, this.S(28)), parts[i].Value == 0 ? Ui.Muted : Ui.Ink);
        }
    }
}

internal sealed record TrendPoint(string Axis, string Full, decimal Value, string Detail, string Key = "");

/// <summary>Single-series columns. The selected column is always spelled out, so hover is never the only way to read a value.</summary>
internal sealed class TrendChart : Control
{
    private List<TrendPoint> points = []; private readonly List<Rectangle> hits = []; private int selection = -1, hover = -1; private string message = "Đang tải…";
    internal event Action<TrendPoint>? Opened;
    internal IReadOnlyList<TrendPoint> Points => points;
    internal TrendChart() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = Ui.Surface; TabStop = true; AccessibleRole = AccessibleRole.Chart; Cursor = Cursors.Default; }
    internal void Set(IEnumerable<TrendPoint> values, string emptyMessage) { points = values.ToList(); message = emptyMessage; selection = points.FindLastIndex(x => x.Value != 0); if (selection < 0) selection = points.Count - 1; hover = -1; Describe(); Invalidate(); }
    private void Describe() => AccessibleDescription = points.Count == 0 ? message : points[Math.Max(0, selection)].Full + ": " + Ui.Money(points[Math.Max(0, selection)].Value.ToString(CultureInfo.InvariantCulture)) + ". Mũi tên để xem từng cột, Enter để mở hóa đơn.";
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Home or Keys.End || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (points.Count == 0) return;
        if (e.KeyCode is Keys.Left or Keys.Right or Keys.Home or Keys.End) { selection = Math.Clamp(e.KeyCode switch { Keys.Left => selection - 1, Keys.Right => selection + 1, Keys.Home => 0, _ => points.Count - 1 }, 0, points.Count - 1); hover = -1; Describe(); Invalidate(); e.Handled = true; }
        else if (e.KeyCode is Keys.Enter or Keys.Space && selection >= 0) { e.Handled = true; Opened?.Invoke(points[selection]); }
    }
    private int At(Point p) => hits.FindIndex(x => x.Contains(p));
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var index = At(e.Location); if (index == hover) return; hover = index; Cursor = index >= 0 && points[index].Value != 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); var index = At(e.Location); if (index < 0) return; if (selection == index && e.Clicks == 2) { Opened?.Invoke(points[index]); return; } selection = index; Describe(); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    private static decimal Step(decimal max) { if (max <= 0) return 1; var raw = max / 3; var power = (decimal)Math.Pow(10, Math.Floor(Math.Log10((double)raw))); foreach (var m in new[] { 1m, 2m, 2.5m, 5m, 10m }) if (m * power >= raw) return m * power; return 10 * power; }
    private static string Axis(decimal v) => Math.Abs(v) >= 1_000_000_000 ? (v / 1_000_000_000).ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + " tỷ" : Math.Abs(v) >= 1_000_000 ? (v / 1_000_000).ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + " tr" : Math.Abs(v) >= 1000 ? (v / 1000).ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + " k" : v.ToString("0");
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); hits.Clear(); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (points.Count == 0 || points.All(x => x.Value == 0)) { Kit.Draw(g, points.Count == 0 ? message : "Chưa có hóa đơn phát hành trong kỳ này.", Kit.Body, ClientRectangle, Ui.Muted, TextFormatFlags.HorizontalCenter); return; }
        var active = hover >= 0 ? hover : selection; var point = points[active];
        Kit.Draw(g, point.Full, Kit.Small, new Rectangle(this.S(16), this.S(2), Width / 2, this.S(22)), Ui.Muted); Kit.Draw(g, Ui.Money(point.Value.ToString(CultureInfo.InvariantCulture)) + (point.Detail.Length > 0 ? "  ·  " + point.Detail : ""), Kit.Strong, new Rectangle(this.S(16), this.S(22), Width - this.S(32), this.S(24)), Ui.Ink);
        var plot = new Rectangle(this.S(58), this.S(58), Math.Max(10, Width - this.S(76)), Math.Max(this.S(40), Height - this.S(58) - this.S(32)));
        var high = points.Max(x => x.Value); var low = Math.Min(0, points.Min(x => x.Value)); var step = Step(high - low); var top = Math.Ceiling(high / step) * step; var bottom = low < 0 ? Math.Floor(low / step) * step : 0; if (top == bottom) top = bottom + step;
        float Y(decimal v) => plot.Bottom - (float)((v - bottom) / (top - bottom)) * plot.Height;
        using (var grid = new Pen(Ui.Line)) for (var v = bottom; v <= top; v += step) { var y = (int)Y(v); g.SmoothingMode = SmoothingMode.None; g.DrawLine(grid, plot.Left, y, plot.Right, y); g.SmoothingMode = SmoothingMode.AntiAlias; Kit.Draw(g, Axis(v), Kit.Small, new Rectangle(0, y - this.S(11), plot.Left - this.S(8), this.S(22)), Ui.Muted, TextFormatFlags.Right); }
        var slot = plot.Width / (float)points.Count; var width = Math.Max(2, Math.Min(this.S(24), slot - Math.Max(2, slot * .28f))); var every = Math.Max(1, (int)Math.Ceiling(this.S(52) / slot));
        for (var i = 0; i < points.Count; i++)
        {
            var center = plot.Left + slot * (i + .5f); hits.Add(new Rectangle((int)(center - slot / 2), plot.Top, (int)Math.Ceiling(slot), plot.Height + this.S(28)));
            var y = Y(points[i].Value); var zero = Y(0); var column = RectangleF.FromLTRB(center - width / 2, Math.Min(y, zero), center + width / 2, Math.Max(y, zero));
            if (i == active) { using var band = new SolidBrush(Color.FromArgb(18, Ui.Primary)); g.FillRectangle(band, center - slot / 2, plot.Top, slot, plot.Height); }
            if (column.Height >= 1) { using var fill = new SolidBrush(i == active ? Ui.Primary : ColorTranslator.FromHtml("#A68A97")); using var shape = Round(column, Math.Min(this.S(4), width / 2), points[i].Value >= 0); g.FillPath(fill, shape); }
            if (i % every == 0 && (points.Count - 1 - i >= every * .6 || i == points.Count - 1) || i == points.Count - 1) Kit.Draw(g, points[i].Axis, Kit.Small, new Rectangle((int)center - this.S(40), plot.Bottom + this.S(6), this.S(80), this.S(20)), i == active ? Ui.Ink : Ui.Muted, TextFormatFlags.HorizontalCenter);
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3));
    }
    private static GraphicsPath Round(RectangleF r, float radius, bool up)
    {
        var path = new GraphicsPath(); var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height * 2)); if (d < 1) { path.AddRectangle(r); return path; }
        if (up) { path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90); path.AddLine(r.Right, r.Bottom, r.Left, r.Bottom); }
        else { path.AddLine(r.Left, r.Top, r.Right, r.Top); path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); }
        path.CloseFigure(); return path;
    }
}

/// <summary>Where the record is now and who acts next. Steps come from the real state, not a percentage.</summary>
internal sealed class StepStrip : Control
{
    private string[] steps = []; private int active = -1; private Tone tone = Tone.Accent;
    internal StepStrip() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Graphic; }
    internal void Set(int current, Tone kind, params string[] names) { steps = names; active = current; tone = kind; AccessibleName = "Các bước"; AccessibleDescription = current >= 0 && current < names.Length ? "Đang ở bước: " + names[current] : "Ngoài quy trình thông thường"; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); if (steps.Length == 0) return; g.SmoothingMode = SmoothingMode.AntiAlias; var cell = Width / (float)steps.Length; var y = this.S(14); var d = this.S(22);
        using var line = new Pen(Ui.Line, this.S(2)); using var done = new Pen(Kit.Ink(tone), this.S(2));
        for (var i = 1; i < steps.Length; i++) g.DrawLine(i <= active ? done : line, cell * (i - .5f) + d / 2f + this.S(4), y, cell * (i + .5f) - d / 2f - this.S(4), y);
        for (var i = 0; i < steps.Length; i++)
        {
            var x = cell * (i + .5f); var circle = new RectangleF(x - d / 2f, y - d / 2f, d, d); using var fill = new SolidBrush(i == active ? Kit.Ink(tone) : i < active ? Kit.Back(tone) : Ui.Paper); g.FillEllipse(fill, circle); using var edge = new Pen(i <= active ? Kit.Ink(tone) : Ui.Line); g.DrawEllipse(edge, circle);
            Kit.Draw(g, i < active ? "✓" : (i + 1).ToString(), Kit.SmallStrong, Rectangle.Round(circle), i == active ? Color.White : i < active ? Kit.Ink(tone) : Ui.Muted, TextFormatFlags.HorizontalCenter);
            Kit.Draw(g, steps[i], i == active ? Kit.SmallStrong : Kit.Small, new Rectangle((int)(cell * i), y + this.S(15), (int)cell, this.S(22)), i == active ? Kit.Ink(tone) : Ui.Muted, TextFormatFlags.HorizontalCenter);
        }
    }
}

/// <summary>Inline message bound to the record on screen; text wraps and is exposed to screen readers.</summary>
internal sealed class Notice : Label
{
    private Tone tone = Tone.Info;
    internal Notice(string name) { Name = name; AutoSize = false; UseMnemonic = false; Font = Kit.Small; Visible = false; BackColor = Ui.Surface; TextAlign = ContentAlignment.MiddleLeft; AccessibleRole = AccessibleRole.StatusBar; SetStyle(ControlStyles.ResizeRedraw, true); }
    internal void Show(string text, Tone kind) { tone = kind; Text = text; ForeColor = Kit.Ink(kind); Visible = text.Length > 0; Invalidate(); }
    internal int Measure(int width) => Text.Length == 0 ? 0 : TextRenderer.MeasureText(Text, Font, new Size(Math.Max(40, width - this.S(24)), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(16);
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(8))) using (var fill = new SolidBrush(Kit.Back(tone))) e.Graphics.FillPath(fill, path);
        TextRenderer.DrawText(e.Graphics, Text, Font, Rectangle.Inflate(ClientRectangle, -this.S(12), -this.S(4)), ForeColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
    }
}

/// <summary>Standalone status tag; the same shape as the tags inside lists.</summary>
internal sealed class Tag : Control
{
    private Tone tone;
    internal Tag(string name) { Name = name; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.StaticText; }
    internal void Set(string text, Tone kind) { Text = text; AccessibleName = text; tone = kind; Invalidate(); }
    internal int Measure() => Text.Length == 0 ? 0 : TextRenderer.MeasureText(Text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(18);
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); if (Text.Length > 0) Kit.Pill(e.Graphics, this, Text, tone, 0, Height / 2); }
}

/// <summary>Empty/error state with the one action that helps.</summary>
internal sealed class EmptyPanel : Panel
{
    private readonly Label title = Kit.Text("", Kit.Section), guidance = Kit.Text("", Kit.Body, Ui.Muted); private readonly Button action;
    private Action? run;
    internal EmptyPanel(string name) { Name = name; BackColor = Ui.Surface; Visible = false; action = Ui.Button("", (_, _) => run?.Invoke()); action.Name = name + "Action"; action.Visible = false; title.TextAlign = guidance.TextAlign = ContentAlignment.MiddleCenter; guidance.AutoEllipsis = false; Controls.AddRange([title, guidance, action]); }
    internal string TitleText => title.Text;
    internal void Set(string heading, string text, string actionText = "", Action? command = null) { title.Text = heading; guidance.Text = text; action.Text = action.AccessibleName = actionText; action.Visible = actionText.Length > 0; run = command; PerformLayout(); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (title is null) return; var width = Math.Max(60, Width - this.S(48)); var body = TextRenderer.MeasureText(guidance.Text, guidance.Font, new Size(width, 0), TextFormatFlags.WordBreak).Height; var button = action.Text.Length > 0 ? Kit.Fit(action) : Size.Empty; var y = Math.Max(this.S(8), (Height - this.S(30) - body - (button.Height > 0 ? button.Height + this.S(14) : 0)) / 2);
        title.SetBounds(this.S(24), y, width, this.S(30)); guidance.SetBounds(this.S(24), y + this.S(30), width, body + this.S(4)); if (button.Height > 0) action.SetBounds((Width - button.Width) / 2, y + this.S(44) + body, button.Width, button.Height);
    }
}

/// <summary>Page with a title row, right-hand actions and a manual responsive layout below it.</summary>
internal abstract class WorkspacePage : PageView
{
    private readonly Label heading = Kit.Text("", new Font("Segoe UI", 20f, FontStyle.Bold)), subtitle = Kit.Text("", Kit.Body, Ui.Muted);
    private readonly List<Control> actions = []; private bool arranging; private Rectangle arranged; private bool dirty = true;
    protected WorkspacePage(ApiClient api, string title) : base(api)
    {
        Dock = DockStyle.Fill; BackColor = Ui.Paper; heading.Text = title; heading.AutoEllipsis = true; heading.AccessibleRole = AccessibleRole.StaticText; Status.AutoSize = false; Status.AutoEllipsis = true; Status.Padding = Padding.Empty; Status.Font = Kit.Small; Status.TextAlign = ContentAlignment.MiddleLeft;
        Controls.Add(heading); Controls.Add(subtitle); Controls.Add(Status);
        Status.TextChanged += (_, _) => Status.AccessibleDescription = Status.Text;
    }
    internal string Heading => heading.Text;
    protected string Subtitle { get => subtitle.Text; set { subtitle.Text = value; } }
    protected bool Compact => this.Logical(Height) < 560;
    protected bool Narrow => this.Logical(Width) < 1000;
    protected T AddAction<T>(T control) where T : Control { control.Margin = Padding.Empty; actions.Add(control); Controls.Add(control); return control; }
    protected void Rearrange() { dirty = true; PerformLayout(); }
    protected abstract void Arrange(Rectangle area);
    // The first layout waits for the handle: the page is fully built and its real DPI is known.
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Rearrange(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Rearrange(); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (!IsHandleCreated || arranging || heading is null || Width < 50 || Height < 50) return; if (!dirty && arranged == ClientRectangle && e.AffectedControl != this && e.AffectedControl is not null && e.AffectedProperty is not ("Visible" or "Text")) return;
        arranging = true;
        try
        {
            dirty = false; arranged = ClientRectangle; var pad = this.S(Compact ? 14 : 22); var width = Width - pad * 2; var x = Width - pad; var top = this.S(Compact ? 8 : 16); var row = this.S(40);
            foreach (var item in actions.AsEnumerable().Reverse().Where(c => c.Visible)) { var size = item is SegmentTabs tabs ? new Size(tabs.PreferredWidth, this.S(36)) : item is Button command ? Kit.Fit(command) : item.GetPreferredSize(Size.Empty); x -= size.Width; item.SetBounds(x, top + (row - size.Height) / 2, size.Width, size.Height); x -= this.S(8); }
            heading.SetBounds(pad - this.S(3), top, Math.Max(this.S(120), x - pad), row); var y = top + row;
            subtitle.Visible = !Compact && subtitle.Text.Length > 0; if (subtitle.Visible) { subtitle.SetBounds(pad, y - this.S(2), width, this.S(24)); y += this.S(24); }
            y += this.S(Compact ? 6 : 10); var footer = this.S(26); Status.SetBounds(pad, Height - footer - this.S(Compact ? 2 : 6), width, footer);
            Arrange(Rectangle.FromLTRB(pad, y, Width - pad, Height - footer - this.S(Compact ? 4 : 10)));
        }
        finally { arranging = false; }
    }
    protected static Button QuietRefresh(EventHandler click) { var button = Ui.Button("Làm mới", click); button.Name = "refreshPage"; return button; }
}
