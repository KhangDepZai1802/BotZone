using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace BotZone.Admin.WinForms;

/// <summary>A row of the page outline: a draft block, or a block customers still see that the draft no longer has.</summary>
internal sealed record OutlineItem(string Key, int Number, string Title, string Kind, bool Complete, string Pill, Tone PillTone, bool Removed, bool Problem);

/// <summary>The blocks in page order, each with its kind, whether both languages are written, and how it stands against the live page.</summary>
internal sealed class BlockOutline(string name) : LedgerList<OutlineItem>(name, "Các khối của trang chủ")
{
    protected override string KeyOf(OutlineItem item) => item.Key;
    protected override int RowHeight => this.S(60);
    protected override string? GroupOf(OutlineItem item) => item.Removed ? "Đã bỏ khỏi bản nháp" : null;
    protected override string GroupNote(string head, IReadOnlyList<OutlineItem> rows) => "khách vẫn thấy";
    protected override string Spoken(OutlineItem o) => string.Join(", ", new[] { $"Khối {o.Number}", o.Title, o.Kind, o.Removed ? "" : o.Complete ? "đủ Việt và Anh" : "cần hoàn thiện", o.Pill }.Where(x => x.Length > 0));
    internal (Rectangle Number, Rectangle Title, Rectangle Second, Rectangle Pill) Parts(Rectangle row)
    {
        var inner = Rectangle.FromLTRB(row.Left + this.S(12), row.Top + this.S(9), row.Right - this.S(10), row.Bottom - this.S(9));
        var number = this.S(26); var half = inner.Height / 2; var left = inner.Left + number;
        return (new Rectangle(inner.Left, inner.Top, number, half), Rectangle.FromLTRB(left, inner.Top, inner.Right, inner.Top + half), Rectangle.FromLTRB(left, inner.Top + half, inner.Right, inner.Bottom), Rectangle.FromLTRB(left, inner.Top + half, inner.Right, inner.Bottom));
    }
    protected override void PaintRow(Graphics g, OutlineItem o, Rectangle row, bool chosen)
    {
        var p = Parts(row);
        Kit.Draw(g, o.Number.ToString("00"), Kit.SmallStrong, p.Number, chosen ? Ui.Primary : Ui.Muted);
        if (o.Removed)
        {
            Kit.Draw(g, o.Title, Kit.Body, p.Title, Ui.Muted);
            var w = Math.Min(Measure(g, o.Title, Kit.Body), p.Title.Width); using (var strike = new Pen(Ui.Muted)) g.DrawLine(strike, p.Title.Left, p.Title.Top + p.Title.Height / 2 + 1, p.Title.Left + w, p.Title.Top + p.Title.Height / 2 + 1);
        }
        else Kit.Draw(g, o.Title, Kit.Strong, p.Title, Ui.Ink);
        var pill = o.Pill.Length > 0 ? Kit.Pill(g, this, o.Pill, o.PillTone, p.Pill.Right, p.Pill.Top + p.Pill.Height / 2, rightAligned: true) : 0;
        var second = o.Removed ? o.Kind : o.Kind + " · " + (o.Complete ? "VI / EN" : "Cần hoàn thiện");
        Kit.Draw(g, second, Kit.Small, new Rectangle(p.Second.Left, p.Second.Top, Math.Max(0, p.Second.Width - (pill > 0 ? pill + this.S(8) : 0)), p.Second.Height), !o.Removed && !o.Complete ? Ui.Warning : Ui.Muted);
    }
}

/// <summary>Published versions, newest first; the one customers see is marked.</summary>
internal sealed record LandingVersion(string Id, int Number, DateTimeOffset? At, string By, bool Live);
internal sealed class VersionList(string name) : LedgerList<LandingVersion>(name, "Phiên bản đã xuất bản")
{
    protected override string KeyOf(LandingVersion item) => item.Id;
    protected override int RowHeight => this.S(58);
    protected override string Spoken(LandingVersion v) => string.Join(", ", new[] { "Phiên bản " + v.Number, v.Live ? "khách đang xem" : "", Kit.Moment(v.At), "xuất bản bởi " + v.By }.Where(x => x.Length > 0));
    protected override void PaintRow(Graphics g, LandingVersion v, Rectangle row, bool chosen)
    {
        var inner = Rectangle.FromLTRB(row.Left + this.S(14), row.Top + this.S(8), row.Right - this.S(12), row.Bottom - this.S(8)); var half = inner.Height / 2;
        var top = new Rectangle(inner.Left, inner.Top, inner.Width, half); var bottom = new Rectangle(inner.Left, inner.Top + half, inner.Width, half);
        var pill = v.Live ? Kit.Pill(g, this, "Khách đang xem", Tone.Good, top.Right, top.Top + top.Height / 2, rightAligned: true) : 0;
        Kit.Draw(g, "Phiên bản " + v.Number, Kit.Strong, new Rectangle(top.Left, top.Top, top.Width - pill - this.S(8), top.Height), chosen ? Ui.Primary : Ui.Ink);
        Kit.Draw(g, Kit.Moment(v.At) + " · " + (v.By.Length > 0 ? v.By : "—"), Kit.Small, bottom, Ui.Muted);
    }
}

/// <summary>
/// The line under the page title: the draft on screen and the version customers see, side by side, with what separates them.
/// The history button sits at its right end because restoring changes the whole page, not one block.
/// </summary>
internal sealed class VersionStrip : Control
{
    internal Button History { get; }
    private string draft = "", draftNote = "", live = "", liveNote = "", pill = ""; private Tone tone = Tone.Neutral;
    internal VersionStrip(Button history)
    {
        // BackColor is the card's own white, so the history button inside rounds its corners on white; outside the rounded edge the page shows.
        Name = "landingVersions"; History = history; BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Grouping; AccessibleName = "Bản nháp và bản khách đang xem";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Controls.Add(history);
    }
    internal string Pill => pill;
    internal Tone PillTone => tone;
    internal string Draft => draft + (draftNote.Length > 0 ? " · " + draftNote : "");
    internal string Live => live + (liveNote.Length > 0 ? " · " + liveNote : "");
    internal void Set(string draftText, string draftDetail, string liveText, string liveDetail, string state, Tone kind)
    {
        draft = draftText; draftNote = draftDetail; live = liveText; liveNote = liveDetail; pill = state; tone = kind;
        AccessibleDescription = $"Bản nháp {Draft}. {state}. Khách đang xem {Live}."; Invalidate();
    }
    internal (Rectangle Draft, Rectangle Pill, Rectangle Live) Parts()
    {
        var size = Kit.Fit(History); var right = Width - size.Width - this.S(4);
        var half = Math.Max(0, (right - this.S(16)) / 2);
        return (new Rectangle(this.S(16), 0, half, Height), Rectangle.Empty, new Rectangle(this.S(16) + half + this.S(8), 0, Math.Max(0, right - half - this.S(32)), Height));
    }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); var size = Kit.Fit(History); History.SetBounds(Width - size.Width - this.S(8), (Height - size.Height) / 2, size.Width, size.Height); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(Ui.Line); g.DrawPath(edge, path); }
        var p = Parts(); var narrow = this.Logical(Width) < 760; var top = Height / 2 - this.S(19); var line = this.S(19);
        // Draft on the left: the label, the revision and when it was saved, then the state pill.
        Kit.Draw(g, "BẢN NHÁP", Kit.SmallStrong, new Rectangle(p.Draft.Left, top, p.Draft.Width, line), Ui.Muted);
        var dw = TextRenderer.MeasureText(g, draft, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        Kit.Draw(g, draft, Kit.Strong, new Rectangle(p.Draft.Left, top + line, Math.Min(dw, p.Draft.Width), line + this.S(2)), Ui.Ink);
        var x = p.Draft.Left + dw + this.S(8);
        if (!narrow && draftNote.Length > 0) { var nw = Math.Min(TextRenderer.MeasureText(g, draftNote, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width, Math.Max(0, p.Draft.Right - x)); Kit.Draw(g, draftNote, Kit.Small, new Rectangle(x, top + line, nw, line + this.S(2)), Ui.Muted); x += nw + this.S(10); }
        if (pill.Length > 0)
        {
            var pw = TextRenderer.MeasureText(g, pill, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(16);
            // Short of room the pill takes the label's place on the first line rather than being cut.
            if (x + pw > p.Draft.Right) Kit.Pill(g, this, pill, tone, p.Draft.Left + this.S(78), top + line / 2);
            else Kit.Pill(g, this, pill, tone, x, top + line + line / 2 + this.S(1));
        }
        // Live on the right, after a thin divider.
        using (var divider = new Pen(Ui.Line)) g.DrawLine(divider, p.Live.Left - this.S(10), this.S(10), p.Live.Left - this.S(10), Height - this.S(10));
        Kit.Draw(g, "KHÁCH ĐANG XEM", Kit.SmallStrong, new Rectangle(p.Live.Left, top, p.Live.Width, line), Ui.Muted);
        var lw = TextRenderer.MeasureText(g, live, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        Kit.Draw(g, live, Kit.Strong, new Rectangle(p.Live.Left, top + line, Math.Min(lw, p.Live.Width), line + this.S(2)), Ui.Ink);
        if (liveNote.Length > 0 && p.Live.Width - lw > this.S(60)) Kit.Draw(g, liveNote, Kit.Small, new Rectangle(p.Live.Left + lw + this.S(8), top + line, p.Live.Width - lw - this.S(8), line + this.S(2)), Ui.Muted);
    }
}

/// <summary>A collapsed group of fields: one line that says what is inside and opens it.</summary>
internal sealed class FoldHeader : Button
{
    private bool open, hover;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Detail { get; set; } = "";
    internal event Action? Toggled;
    internal FoldHeader(string name, string text)
    {
        Name = name; Text = text; AccessibleName = text; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; UseMnemonic = false; TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Click += (_, _) => { Open = !Open; Toggled?.Invoke(); };
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Open { get => open; set { if (open == value) return; open = value; AccessibleDescription = value ? "Đang mở" : "Đang đóng"; Invalidate(); } }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Surface); g.SmoothingMode = SmoothingMode.AntiAlias; var face = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(face, this.S(8))) { using var fill = new SolidBrush(hover ? Motion.Blend(Ui.Paper, Ui.Primary, .04) : Ui.Paper); g.FillPath(fill, path); }
        var a = this.S(4); var cx = this.S(18); var cy = Height / 2;
        using (var pen = new Pen(Ui.Primary, 1.6f * DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLines(pen, open ? new Point[] { new(cx - a, cy - a / 2), new(cx, cy + a / 2), new(cx + a, cy - a / 2) } : new Point[] { new(cx - a / 2, cy - a), new(cx + a / 2, cy), new(cx - a / 2, cy + a) });
        var tw = TextRenderer.MeasureText(g, Text, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix).Width; var left = this.S(32);
        Kit.Draw(g, Text, Kit.Strong, new Rectangle(left, 0, Math.Min(tw, Width - left - this.S(8)), Height), Ui.Primary);
        if (Detail.Length > 0 && Width - left - tw > this.S(80)) Kit.Draw(g, Detail, Kit.Small, new Rectangle(left + tw + this.S(10), 0, Width - left - tw - this.S(20), Height), Ui.Muted);
        if (Focused && ShowFocusCues) { using var path = FieldPaint.Shape(face, this.S(8)); using var pen = new Pen(Ui.Focus, 2); g.DrawPath(pen, path); }
    }
}

/// <summary>
/// A drawing of one block the way the storefront lays it out (LandingRenderer and globals.css), on a laptop or on a
/// 390-point phone screen: the light hero, the dark Duo band, the collection with its chips and cards, the three
/// benefits. The phone drawing uses the storefront's own phone sizes (title 49, description 12), so the words read at
/// their real size; the laptop drawing keeps the composition. What the editor writes is the full-ink title and
/// description and the picture; the rest is the template's own. It is a sketch for judging length and balance, not the
/// 3D scene: "Xem trên web" opens the real preview.
/// </summary>
internal sealed class BlockPreview : Control
{
    private LandingSection? block; private string locale = "vi", empty = "", device = "laptop"; private int number = 1; private Image? poster; private string posterState = "";
    private IReadOnlyList<string> categories = [];
    private readonly Dictionary<string, RectangleF> areas = [];
    private string highlight = "", hover = "";
    internal event Action<string>? AreaClicked;
    internal BlockPreview(string name)
    {
        Name = name; BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.Graphic; AccessibleName = "Xem trước khối";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    internal LandingSection? Block => block;
    internal string Locale => locale;
    internal string Device => device;
    internal string Empty => empty;
    /// <summary>The parts the editor writes, in the drawing's own units (1000 wide on a laptop, 390 on a phone); the checks read them.</summary>
    internal IReadOnlyDictionary<string, RectangleF> Areas => areas;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Highlight { get => highlight; set { if (highlight == value) return; highlight = value; Invalidate(); } }
    internal void Show(LandingSection? section, int index, string language, string screen, Image? picture, string pictureState, IReadOnlyList<string> groups, string message = "")
    {
        block = section; number = index + 1; locale = language; device = screen; poster = picture; posterState = pictureState; categories = groups; empty = section is null ? message : "";
        AccessibleDescription = section is null ? message : $"{LandingText.Kind(section.Type)}, {(screen == "phone" ? "điện thoại" : "laptop")}: {section.Text("title", language)}. {(section.ShowsText ? section.Text("subtitle", language) : "")}"; Invalidate();
    }
    private bool Phone => device == "phone";
    private float Units => Phone ? 390f : 1000f;
    /// <summary>Height of the drawing in the drawing's units: each kind keeps the proportions it has on that screen.</summary>
    private float UnitHeight => block is null ? 0 : Phone ? block.Type switch { "hero" => 650, "duo" => 640, "collection" => 860, _ => 360 } : block.Type switch { "hero" => 640, "duo" => 540, "collection" => 720, _ => 330 };
    /// <summary>Where the drawing sits in the control: full width on a laptop, a centred phone no wider than 380 points.</summary>
    internal RectangleF Canvas(int width)
    {
        if (block is null) return new RectangleF(0, 0, width - 1, this.S(140));
        var w = Phone ? Math.Min(width - this.S(24), this.S(380)) : width - 1f; var scale = w / Units;
        return new RectangleF(Phone ? (width - w) / 2f : 0, Phone ? this.S(12) : 0, w, UnitHeight * scale);
    }
    internal int HeightFor(int width) { var c = Canvas(width); return (int)Math.Ceiling(c.Bottom + (Phone && block is not null ? this.S(12) : 0)) + 1; }
    private string T(string vi, string en) => locale == "en" ? en : vi;
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var at = Hit(e.Location); if (at != hover) { hover = at; Cursor = at.Length > 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hover.Length > 0) { hover = ""; Invalidate(); } }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); var at = Hit(e.Location); if (at.Length > 0) AreaClicked?.Invoke(at); }
    private string Hit(Point p)
    {
        var c = Canvas(Width); var scale = c.Width / Units; if (scale <= 0) return "";
        foreach (var (key, r) in areas) if (new RectangleF(c.X + r.X * scale, c.Y + r.Y * scale, r.Width * scale, r.Height * scale).Contains(p)) return key;
        return "";
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); areas.Clear();
        if (block is null)
        {
            using var dash = new Pen(Ui.Line) { DashStyle = DashStyle.Dash }; var box = Rectangle.Round(Canvas(Width)); box.Width -= 1;
            g.DrawRectangle(dash, box); TextRenderer.DrawText(g, empty, Kit.Body, Rectangle.Inflate(box, -this.S(16), -this.S(8)), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return;
        }
        var canvas = Canvas(Width); var scale = canvas.Width / Units; if (scale <= 0) return;
        var radius = Phone ? this.S(26) : this.S(10); var frame = Rectangle.Round(canvas);
        var state = g.Save();
        using (var clip = FieldPaint.Shape(frame, radius)) g.SetClip(clip);
        g.TranslateTransform(canvas.X, canvas.Y); g.ScaleTransform(scale, scale);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        switch (block.Type) { case "hero": Hero(g); break; case "duo": Duo(g); break; case "collection": Collection(g); break; default: Benefits(g); break; }
        foreach (var (key, r) in areas) if (key == highlight || key == hover)
        {
            using var pen = new Pen(key == highlight ? Ui.Primary : Color.FromArgb(150, Ui.Primary), 2.2f / Math.Max(.2f, scale) * (DeviceDpi / 96f)) { DashStyle = key == highlight ? DashStyle.Solid : DashStyle.Dash };
            using var path = FieldPaint.Shape(Rectangle.Round(RectangleF.Inflate(r, Phone ? 5 : 8, Phone ? 4 : 6)), Phone ? 8 : 10); g.DrawPath(pen, path);
        }
        g.Restore(state); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var edge = new Pen(Phone ? ColorTranslator.FromHtml("#2B2B30") : Ui.Line, Phone ? this.S(3) : 1)) using (var path = FieldPaint.Shape(frame, radius)) g.DrawPath(edge, path);
    }
    // --- the four templates ---
    private static Font F(float px, FontStyle style = FontStyle.Regular, string family = "Segoe UI") => new(family, px, style, GraphicsUnit.Pixel);
    private static Font Semi(float px) => F(px, FontStyle.Regular, "Segoe UI Semibold");
    private static readonly Color Page = ColorTranslator.FromHtml("#F5F4F4"), Dark = ColorTranslator.FromHtml("#131316"), Fixed = ColorTranslator.FromHtml("#6A6769"), Eyebrow = ColorTranslator.FromHtml("#744354"), Black = ColorTranslator.FromHtml("#151517"), CardFill = ColorTranslator.FromHtml("#F5F5F6");
    private static readonly StringFormat AlignCenter = new() { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord }, AlignLeft = new() { Trimming = StringTrimming.EllipsisWord }, AlignRight = new() { Alignment = StringAlignment.Far };
    private RectangleF Write(Graphics g, string text, Font font, Color color, RectangleF box, StringFormat format, string area = "", int lines = 3)
    {
        if (area is "title" or "subtitle" && text.Trim().Length == 0) { text = (area == "title" ? "Chưa có tiêu đề " : "Chưa có mô tả ") + (locale == "en" ? "tiếng Anh" : "tiếng Việt"); color = Ui.Danger; }
        var size = g.MeasureString(text.Length == 0 ? " " : text, font, (int)box.Width, format); var h = Math.Min(size.Height, font.GetHeight(g) * lines + 1);
        var place = new RectangleF(box.X, box.Y, box.Width, h);
        using (var brush = new SolidBrush(color)) g.DrawString(text, font, brush, place, format);
        if (area.Length > 0) { var w = Math.Min(size.Width, box.Width); var x = format.Alignment == StringAlignment.Center ? box.X + (box.Width - w) / 2 : format.Alignment == StringAlignment.Far ? box.Right - w : box.X; areas[area] = new RectangleF(x, box.Y, w, h); }
        return place;
    }
    private static void Middle(Graphics g, string text, Font font, Color color, RectangleF box) { using var brush = new SolidBrush(color); g.DrawString(text, font, brush, box, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter }); }
    private void Picture(Graphics g, RectangleF box, bool dark)
    {
        areas["poster"] = box;
        if (poster is null) { using var dash = new Pen(dark ? Color.FromArgb(80, 255, 255, 255) : Ui.Line, 2) { DashStyle = DashStyle.Dash }; g.DrawRectangle(dash, box.X, box.Y, box.Width, box.Height); using var font = F(Phone ? 12 : 14); Middle(g, posterState, font, dark ? Color.FromArgb(180, 255, 255, 255) : Ui.Muted, box); return; }
        var ratio = Math.Min(box.Width / poster.Width, box.Height / poster.Height); var w = poster.Width * ratio; var h = poster.Height * ratio;
        g.DrawImage(poster, box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
    }
    private static float Span(Graphics g, string text, Font font, float pad) => g.MeasureString(text, font).Width + pad * 2;
    private void Cta(Graphics g, string text, Font font, float x, float y, float height, float pad, Color back, Color ink, string area = "", Color? edge = null)
    {
        var box = new RectangleF(x, y, Span(g, text, font, pad), height);
        using (var path = FieldPaint.Shape(Rectangle.Round(box), (int)(height / 2))) { using var fill = new SolidBrush(back); g.FillPath(fill, path); if (edge is { } line) { using var pen = new Pen(line); g.DrawPath(pen, path); } }
        Middle(g, text, font, ink, box);
        if (area.Length > 0) areas[area] = box;
    }
    private void Hero(Graphics g)
    {
        g.Clear(Page); var w = Units; var h = UnitHeight; var p = Phone;
        using var small = F(p ? 8 : 12); using var eyebrow = Semi(p ? 8 : 12); using var title = Semi(p ? 49 : 72); using var body = F(p ? 12 : 17); using var button = Semi(p ? 10 : 14);
        var side = p ? 18f : 40f; var top = p ? 24f : 28f;
        Write(g, T("BỘ SƯU TẬP BOTZONE / 2026", "BOTZONE COLLECTION / 2026"), small, Fixed, new(side, top, w / 2, 20), AlignLeft);
        if (!p) Write(g, T("CÔNG NGHỆ. CHẠM ĐẾN CẢM HỨNG.", "TECHNOLOGY. MEET INSPIRATION."), small, Fixed, new(w / 2, top, w / 2 - side, 20), AlignRight);
        Write(g, "IPHONE 18 PRO MAX · BURGUNDY", eyebrow, Eyebrow, new(side, top + (p ? 42 : 46), w - side * 2, 20), AlignCenter);
        var t = Write(g, block!.Text("title", locale), title, Ui.Ink, new(side, top + (p ? 64 : 70), w - side * 2, p ? 170 : 170), AlignCenter, "title", p ? 3 : 2);
        var s = Write(g, block.Text("subtitle", locale), body, Ui.Ink, new((w - (p ? 270 : 640)) / 2, t.Bottom + (p ? 12 : 14), p ? 270 : 640, p ? 70 : 60), AlignCenter, "subtitle", p ? 3 : 2);
        var first = T("Khám phá ngay  ↗", "Discover now  ↗"); var second = T("Xem tất cả iPhone  ›", "Explore all iPhone  ›"); var bh = p ? 34f : 44f; var bp = p ? 16f : 22f;
        var total = Span(g, first, button, bp) + 10 + Span(g, second, button, bp); var x = (w - total) / 2; var by = s.Bottom + (p ? 14 : 18);
        Cta(g, first, button, x, by, bh, bp, Black, Color.White, "product"); Cta(g, second, button, x + Span(g, first, button, bp) + 10, by, bh, bp, Color.Transparent, Ui.Ink, "", Ui.Line);
        var pictureTop = by + bh + (p ? 18 : 22); Picture(g, new RectangleF(p ? 30 : 260, pictureTop, p ? w - 60 : 480, Math.Max(50, h - pictureTop - (p ? 40 : 46))), false);
        using (var dot = new SolidBrush(Ui.Primary)) g.FillEllipse(dot, side, h - (p ? 24 : 31), p ? 6 : 7, p ? 6 : 7);
        Write(g, T("Burgundy · Màu sắc mang dấu ấn của bạn", "Burgundy · A color that is yours"), small, Fixed, new(side + 12, h - (p ? 28 : 36), w * .6f, 20), AlignLeft);
        if (!p) Write(g, T("CUỘN ĐỂ KHÁM PHÁ  ↓", "SCROLL TO EXPLORE  ↓"), small, Fixed, new(w / 2 - 130, h - 36, 260, 20), AlignCenter);
        Write(g, number.ToString("00"), small, Fixed, new(w - side - 60, h - (p ? 28 : 36), 60, 20), AlignRight);
    }
    private void Duo(Graphics g)
    {
        g.Clear(Dark); var w = Units; var h = UnitHeight; var p = Phone; var grey = ColorTranslator.FromHtml("#A8A8B1");
        using var eyebrow = Semi(p ? 8 : 12); using var title = F(p ? 44 : 52); using var body = F(p ? 12 : 16); using var button = Semi(p ? 10 : 14);
        if (p)
        {
            Write(g, "IPHONE DUO", eyebrow, grey, new(24, 45, w - 48, 16), AlignCenter);
            var t = Write(g, block!.Text("title", locale), title, Color.White, new((w - 290) / 2, 66, 290, 180), AlignCenter, "title", 3);
            var s = Write(g, block.Text("subtitle", locale), body, ColorTranslator.FromHtml("#B4B4BE"), new((w - 300) / 2, t.Bottom + 14, 300, 70), AlignCenter, "subtitle", 3);
            var text = T("Khám phá iPhone Duo  ↗", "Discover iPhone Duo  ↗"); var bw = Span(g, text, button, 17);
            Cta(g, text, button, (w - bw) / 2, s.Bottom + 18, 38, 17, Color.White, Ui.Ink, "product");
            var pictureTop = s.Bottom + 74; Picture(g, new RectangleF(24, pictureTop, w - 48, Math.Max(60, h - pictureTop - 24)), true);
            return;
        }
        var top = Math.Max(44, h / 2 - 160);
        Write(g, "IPHONE DUO", eyebrow, grey, new(60, top, 400, 20), AlignLeft);
        var lt = Write(g, block!.Text("title", locale), title, Color.White, new(60, top + 36, 420, 200), AlignLeft, "title", 3);
        var ls = Write(g, block.Text("subtitle", locale), body, ColorTranslator.FromHtml("#B4B4BE"), new(60, lt.Bottom + 20, 380, 100), AlignLeft, "subtitle", 3);
        Cta(g, T("Khám phá iPhone Duo  ↗", "Discover iPhone Duo  ↗"), button, 60, ls.Bottom + 28, 44, 22, Color.White, Ui.Ink, "product");
        Picture(g, new RectangleF(500, 50, 450, h - 100), true);
    }
    private void Collection(Graphics g)
    {
        g.Clear(Color.White); var w = Units; var h = UnitHeight; var p = Phone; var side = p ? 18f : 50f;
        using var eyebrow = Semi(p ? 9 : 12); using var title = Semi(p ? 30 : 40); using var body = F(p ? 13 : 16); using var chipFont = F(p ? 11 : 13); using var link = Semi(p ? 13 : 15); using var big = Semi(p ? 16 : 20);
        Write(g, T("TUYỂN CHỌN BOTZONE", "THE BOTZONE EDIT"), eyebrow, Eyebrow, new(side, p ? 35 : 40, w * .6f, 20), AlignLeft);
        var t = Write(g, block!.Text("title", locale), title, Ui.Ink, new(side, p ? 58 : 66, p ? w - side * 2 : 620, 120), AlignLeft, "title", 3);
        var s = Write(g, block.Text("subtitle", locale), body, Ui.Muted, new(side, t.Bottom + 8, p ? w - side * 2 : 600, 70), AlignLeft, "subtitle", 3);
        var y = s.Bottom + (p ? 14 : 24);
        if (p) { Write(g, T("Tất cả sản phẩm  ↗", "All products  ↗"), link, Ui.Ink, new(side, y, w - side * 2, 20), AlignLeft); y += 34; }
        else Write(g, T("Tất cả sản phẩm  ↗", "All products  ↗"), link, Ui.Ink, new(700, 72, 250, 24), AlignRight);
        var x = side; var ch = p ? 30f : 34f;
        foreach (var (chip, i) in new[] { T("Dành cho bạn", "For you") }.Concat(categories.Take(6)).Select((c, i) => (c, i)))
        {
            var cw = Span(g, chip, chipFont, 14); if (x + cw > w - side) break; var box = new RectangleF(x, y, cw, ch);
            using (var path = FieldPaint.Shape(Rectangle.Round(box), (int)(ch / 2))) { using var fill = new SolidBrush(i == 0 ? Black : CardFill); g.FillPath(fill, path); }
            Middle(g, chip, chipFont, i == 0 ? Color.White : Ui.Ink, box); x += cw + 8;
        }
        y += ch + (p ? 18 : 24);
        var columns = p ? 2 : 4; var gap = p ? 10f : 16f; var card = (w - side * 2 - gap * (columns - 1)) / columns; var cardHeight = p ? 150f : Math.Max(90, h - y - 170);
        for (var i = 0; i < 4; i++)
        {
            var box = new RectangleF(side + i % columns * (card + gap), y + i / columns * (cardHeight + gap), card, cardHeight);
            using (var path = FieldPaint.Shape(Rectangle.Round(box), 14)) { using var fill = new SolidBrush(CardFill); g.FillPath(fill, path); }
            if (i == 0) Middle(g, T("Sản phẩm lấy từ danh mục", "From the catalogue"), chipFont, Ui.Muted, RectangleF.Inflate(box, -8, 0));
        }
        y += (p ? 2 : 1) * (cardHeight + gap);
        var heads = new[] { T("Cũ với bạn. Mới với tương lai.", "Your next chapter starts here."), T("An tâm hơn. Dùng lâu hơn.", "A little more care. A lot more peace.") };
        for (var i = 0; i < 2; i++)
        {
            var box = p ? new RectangleF(side, y + i * 106, w - side * 2, 96) : new RectangleF(side + i * ((w - side * 2 - gap) / 2 + gap), y, (w - side * 2 - gap) / 2, Math.Max(50, h - y - 26));
            using (var path = FieldPaint.Shape(Rectangle.Round(box), 14)) { using var fill = new SolidBrush(CardFill); g.FillPath(fill, path); }
            Write(g, i == 0 ? T("THU CŨ ĐỔI MỚI BOTZONE", "BOTZONE TRADE IN") : "BOTZONE CARE", eyebrow, Fixed, new(box.X + 18, box.Y + 14, box.Width - 36, 18), AlignLeft);
            Write(g, heads[i], big, Fixed, new(box.X + 18, box.Y + 36, box.Width - 36, 56), AlignLeft, "", 2);
        }
    }
    private void Benefits(Graphics g)
    {
        g.Clear(Color.White); var w = Units; var h = UnitHeight; var p = Phone; var side = p ? 18f : 50f;
        using var head = Semi(p ? 15 : 24); using var body = F(p ? 12 : 19);
        var items = new[] { (T("Sản phẩm Apple mới", "New Apple products"), T("Cấu hình và tình trạng kho rõ ràng, sẵn sàng cho lựa chọn của bạn.", "Clear configurations and stock availability, ready for your choice.")),
            (T("Giao hàng trong Việt Nam", "Delivery across Vietnam"), T("Miễn phí từ 2.000.000 ₫ giá hàng sau ưu đãi.", "Free delivery on eligible products from 2,000,000 ₫ after discounts.")),
            (T("Đồng hành sau mua", "Care beyond checkout"), T("Trả hàng lỗi hoặc giao sai trong 14 ngày từ khi nhận.", "Return faulty or incorrect items within 14 days of delivery.")) };
        var each = p ? w - side * 2 : (w - side * 2 - 32) / 3; var y0 = p ? 30f : Math.Max(40, h / 2 - 60);
        for (var i = 0; i < 3; i++)
        {
            var x = p ? side : side + i * (each + 16); var y = p ? y0 + i * 104 : y0;
            var icon = p ? 30f : 40f; using (var ring2 = new Pen(Fixed, 2)) g.DrawEllipse(ring2, x, y, icon, icon);
            Write(g, items[i].Item1, head, Fixed, new(x + icon + 14, y, each - icon - 18, p ? 24 : 34), AlignLeft, "", 1);
            Write(g, items[i].Item2, body, Fixed, new(x + icon + 14, y + (p ? 26 : 36), each - icon - 18, p ? 70 : 100), AlignLeft, "", 3);
        }
    }
}

/// <summary>What differs in the chosen block: one row per field, the live value struck through above the draft's.</summary>
internal sealed class DraftChanges : Control
{
    private IReadOnlyList<FieldChange> rows = []; private string heading = "", note = "";
    internal DraftChanges(string name)
    {
        Name = name; BackColor = Ui.Surface; TabStop = false; AccessibleRole = AccessibleRole.List; AccessibleName = "Khác bản đang hiện";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    internal IReadOnlyList<FieldChange> Rows => rows;
    internal string Heading => heading;
    internal string Note => note;
    internal void Set(string head, string text, IReadOnlyList<FieldChange> changes)
    {
        heading = head; note = text; rows = changes; AccessibleDescription = string.Join(". ", new[] { head, text }.Concat(changes.Select(c => $"{c.Label}: {c.Live} thành {c.Draft}")).Where(x => x.Length > 0)); Invalidate();
    }
    private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    private static string Shown(string value) => value.Trim().Length == 0 ? "(trống)" : value.Trim();
    internal int Measure(int width)
    {
        if (width < 40) return 0; var w = width - this.S(16); var h = this.S(30);
        // Measured on the control's own device: without a Graphics TextRenderer measures at 96 DPI and the rows come out short at 125 %.
        using var g = CreateGraphics();
        if (note.Length > 0) h += TextRenderer.MeasureText(g, note, Kit.Small, new Size(w, 0), Wrap).Height + this.S(6);
        foreach (var c in rows) h += this.S(26) + TextRenderer.MeasureText(g, Shown(c.Live), Kit.Small, new Size(w - this.S(14), 0), Wrap).Height + TextRenderer.MeasureText(g, Shown(c.Draft), Kit.Small, new Size(w - this.S(14), 0), Wrap).Height + this.S(12);
        return h;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); var w = Width - this.S(16); var y = 0;
        Kit.Draw(g, heading, Kit.Section, new Rectangle(0, y, Width, this.S(28)), Ui.Ink); y += this.S(30);
        if (note.Length > 0) { var h = TextRenderer.MeasureText(g, note, Kit.Small, new Size(w, 0), Wrap).Height; TextRenderer.DrawText(g, note, Kit.Small, new Rectangle(0, y, w, h), Ui.Muted, Wrap); y += h + this.S(6); }
        foreach (var c in rows)
        {
            Kit.Draw(g, c.Label, Kit.SmallStrong, new Rectangle(0, y, w, this.S(24)), Ui.Ink); y += this.S(26);
            var live = Shown(c.Live); var lh = TextRenderer.MeasureText(g, live, Kit.Small, new Size(w - this.S(14), 0), Wrap).Height;
            var draft = Shown(c.Draft); var dh = TextRenderer.MeasureText(g, draft, Kit.Small, new Size(w - this.S(14), 0), Wrap).Height;
            g.SetClip(new Rectangle(0, y, Width, lh + dh + this.S(4)), CombineMode.Replace);
            using (var bar = new SolidBrush(Ui.Line)) g.FillRectangle(bar, 0, y, this.S(3), lh);
            TextRenderer.DrawText(g, live, Kit.Small, new Rectangle(this.S(12), y, w - this.S(14), lh), Ui.Muted, Wrap);
            using (var strike = new Pen(Color.FromArgb(140, Ui.Muted))) { var lw = Math.Min(TextRenderer.MeasureText(g, live, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width, w - this.S(14)); if (lh <= this.S(24)) g.DrawLine(strike, this.S(12), y + lh / 2, this.S(12) + lw, y + lh / 2); }
            using (var bar = new SolidBrush(Ui.Primary)) g.FillRectangle(bar, 0, y + lh + this.S(2), this.S(3), dh);
            TextRenderer.DrawText(g, draft, Kit.Small, new Rectangle(this.S(12), y + lh + this.S(2), w - this.S(14), dh), Ui.Ink, Wrap);
            g.ResetClip(); y += lh + dh + this.S(12);
        }
    }
}

/// <summary>
/// One published version, block by block, against the page customers see now (D125). Shown in the history dialog once a
/// version is picked, so the reader sees what a restore would bring back before doing it.
/// </summary>
internal sealed class VersionDetail : Panel
{
    internal sealed record Block(Label Head, Tag Pill, BlockPreview Preview, DraftChanges Changes);
    private readonly Label heading = Kit.Text("", Kit.Section), summary = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly SegmentTabs language = new() { Name = "landingVersionLanguage", AccessibleName = "Ngôn ngữ xem trước", BackColor = Ui.Surface };
    private readonly ScrollArea scroll = new();
    private readonly EmptyPanel empty = new("landingVersionEmpty");
    private readonly List<Block> parts = [];
    private readonly List<Label> gone = [];
    private IReadOnlyList<LandingSection> sections = [];
    private LandingComparison? comparison;
    private Func<string, (Image? Picture, string State)> picture = _ => (null, "");
    private IReadOnlyList<string> groups = [];
    internal VersionDetail()
    {
        Name = "landingVersionDetail"; BackColor = Ui.Surface;
        summary.AutoEllipsis = false; summary.TextAlign = ContentAlignment.TopLeft;
        language.Add("vi", "Việt").AccessibleName = "Tiếng Việt"; language.Add("en", "Anh").AccessibleName = "Tiếng Anh"; language.Select("vi", false);
        language.Changed += _ => Redraw();
        Controls.AddRange([heading, summary, language, scroll, empty]);
        empty.Visible = true;
    }
    internal string Heading => heading.Text;
    internal string Summary => summary.Text;
    internal string Message => empty.Visible ? empty.TitleText + " · " + messageText : "";
    private string messageText = "";
    internal IReadOnlyList<LandingSection> Sections => sections;
    internal LandingComparison? Comparison => comparison;
    internal IReadOnlyList<Block> Blocks => parts;
    internal IReadOnlyList<string> Gone => gone.Select(x => x.Text).ToList();
    internal string Language => language.Selected;
    internal void ShowMessage(string title, string text)
    {
        Clear(); sections = []; comparison = null; heading.Text = summary.Text = "";
        messageText = text; empty.Set(title, text); empty.Visible = true; heading.Visible = summary.Visible = language.Visible = scroll.Visible = false; PerformLayout();
    }
    internal void ShowVersion(string head, string note, IReadOnlyList<LandingSection> blocks, LandingComparison compared, Func<string, (Image?, string)> art, IReadOnlyList<string> names)
    {
        Clear(); sections = blocks; comparison = compared; picture = art; groups = names;
        heading.Text = head; summary.Text = note; empty.Visible = false; heading.Visible = summary.Visible = language.Visible = scroll.Visible = true;
        var body = scroll.Body;
        for (var i = 0; i < blocks.Count; i++)
        {
            var b = blocks[i]; var state = compared.Of(b.Id);
            var title = Kit.Text($"{i + 1:00} · {LandingText.Title(b)} · {LandingText.ShortKind(b.Type)}", Kit.Strong); title.Name = "landingVersionBlock";
            var pill = new Tag("landingVersionPill");
            var (text, tone) = !compared.LiveKnown ? ("", Tone.Neutral) : state is null || state.IsNew ? ("Khách chưa thấy khối này", Tone.Info) : state.Changes.Count > 0 ? ($"Khác {state.Changes.Count} mục", Tone.Accent) : state.Moved ? ("Đổi chỗ", Tone.Neutral) : ("Như trang khách xem", Tone.Good);
            pill.Set(text, tone);
            var view = new BlockPreview("landingVersionPreview");
            var changes = new DraftChanges("landingVersionChanges");
            if (state is { IsNew: false } && compared.LiveKnown)
                changes.Set(state.Changes.Count > 0 ? "Khác trang khách đang xem" : "", state.Moved ? $"Khách đang thấy khối này ở vị trí {state.LiveIndex + 1:00}." : state.Changes.Count > 0 ? "Gạch ngang: khách đang xem. Bên dưới: phiên bản này." : "", state.Changes);
            parts.Add(new(title, pill, view, changes)); body.Controls.AddRange([title, pill, view, changes]);
        }
        foreach (var (block, index) in compared.Removed)
        {
            var line = Kit.Text($"{index + 1:00} · {LandingText.Title(block)} · {LandingText.ShortKind(block.Type)}: khách đang thấy khối này, phiên bản này không có. Khôi phục sẽ bỏ nó khỏi trang.", Kit.Small, Ui.Danger);
            line.Name = "landingVersionGone"; line.AutoEllipsis = false; line.TextAlign = ContentAlignment.TopLeft; gone.Add(line); body.Controls.Add(line);
        }
        Redraw(); scroll.ToTop();
    }
    /// <summary>Draws the previews again: another language, or a picture that has just arrived.</summary>
    internal void Redraw()
    {
        for (var i = 0; i < parts.Count && i < sections.Count; i++)
        {
            var b = sections[i]; Image? image = null; var state = "";
            if (b.ShowsScene) (image, state) = picture(b.Poster);
            parts[i].Preview.Show(b, i, language.Selected, "laptop", image, state, groups);
        }
        PerformLayout();
    }
    private void Clear()
    {
        foreach (var p in parts) { p.Head.Dispose(); p.Pill.Dispose(); p.Preview.Dispose(); p.Changes.Dispose(); }
        foreach (var g in gone) g.Dispose();
        parts.Clear(); gone.Clear();
    }
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var w = ClientSize.Width; if (w < this.S(80)) return;
        empty.SetBounds(0, 0, w, ClientSize.Height);
        if (empty.Visible) return;
        var tabs = language.PreferredWidth; language.SetBounds(w - tabs, 0, tabs, this.S(36));
        heading.SetBounds(0, 0, Math.Max(0, w - tabs - this.S(12)), this.S(34));
        using var g = CreateGraphics();
        var sh = summary.Text.Length == 0 ? 0 : TextRenderer.MeasureText(g, summary.Text, summary.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4);
        summary.SetBounds(0, this.S(38), w, sh);
        var top = this.S(38) + sh + this.S(10);
        scroll.SetBounds(0, top, w, Math.Max(this.S(60), ClientSize.Height - top));
        var bw = scroll.BodyWidth - this.S(8); var y = 0;
        foreach (var p in parts)
        {
            var pw = p.Pill.Measure(); p.Pill.SetBounds(bw - pw, y + this.S(2), pw, this.S(26));
            p.Head.SetBounds(0, y, Math.Max(0, bw - pw - this.S(10)), this.S(30)); y += this.S(36);
            // What differs first, then the block itself: the reader looks for the change, the picture confirms it.
            var ch = p.Changes.Rows.Count > 0 || p.Changes.Note.Length > 0 ? p.Changes.Measure(bw) : 0;
            p.Changes.Visible = ch > 0; p.Changes.SetBounds(0, y, bw, ch); y += ch + this.S(ch > 0 ? 6 : 0);
            var vw = Math.Min(bw, this.S(460)); var vh = p.Preview.HeightFor(vw); p.Preview.SetBounds(0, y, vw, vh); y += vh + this.S(24);
        }
        foreach (var l in gone)
        {
            var lh = TextRenderer.MeasureText(g, l.Text, l.Font, new Size(bw, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4);
            l.SetBounds(0, y, bw, lh); y += lh + this.S(8);
        }
        scroll.SetHeight(y + this.S(8));
    }
}
