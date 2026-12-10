using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>One public file of the library as the read returns it (MediaLibrary, D87).</summary>
internal sealed record MediaUse(string Place, string Page, int? Version, int Section, string SectionId, string Title, string Field);
internal sealed record MediaModelFacts(bool Fold, bool Color, string[] Materials, string[] Hotspots, bool MobileOver, bool LaptopOver);
internal sealed record MediaItem(string Id, string Kind, string Mime, long Size, string FileName, string Source, string License, DateTimeOffset? At, string Checksum,
    string Uploader, string UploaderRole, string UploaderCode, int? Width, int? Height, MediaModelFacts? Model, bool InUse, IReadOnlyList<MediaUse> Uses, IReadOnlyList<int> History, string Status)
{
    internal bool IsModel => Kind == "model";
    internal bool Live => Uses.Any(u => u.Place == "live");
    internal bool Draft => Uses.Any(u => u.Place == "draft");
    internal DateTime Day => At is { } at ? at.ToOffset(TimeSpan.FromHours(7)).Date : DateTime.MinValue;
    /// <summary>The file's own name; files uploaded before D87 have none and are named by kind and upload time.</summary>
    internal string Name => FileName.Length > 0 ? FileName : (IsModel ? "3D" : "Ảnh") + " tải lúc " + (At is { } at ? at.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) : "chưa rõ");
    internal bool Named => FileName.Length > 0;
    internal string Pixels => Width is > 0 && Height is > 0 ? $"{Width} × {Height}" : "";
    internal string Brief => IsModel ? "3D · " + MediaImaging.Bytes(Size) : (Pixels.Length > 0 ? Pixels + " · " : "") + MediaImaging.Bytes(Size);
    internal string Format => Mime switch { "image/png" => "PNG", "image/jpeg" => "JPEG", "image/webp" => "WebP", "model/gltf-binary" => "GLB", _ => Mime };

    internal static MediaItem From(JsonElement r)
    {
        static bool Flag(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
        static string[] Strings(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToArray() : [];
        static int? Int(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
        var mime = Ui.Text(r, "mime");
        var kind = Ui.Text(r, "kind") is { Length: > 0 } k ? k : mime == "model/gltf-binary" ? "model" : "image";
        var model = r.TryGetProperty("model", out var m) && m.ValueKind == JsonValueKind.Object ? new MediaModelFacts(Flag(m, "supportsFold"), Flag(m, "supportsColor"), Strings(m, "materials"), Strings(m, "hotspots"), Flag(m, "mobileBudgetExceeded"), Flag(m, "laptopBudgetExceeded")) : null;
        var uses = Ui.Rows(r, "uses").Select(u => new MediaUse(Ui.Text(u, "place"), Ui.Text(u, "page"), Int(u, "version"), Int(u, "section") ?? 0, Ui.Text(u, "sectionId"), Ui.Text(u, "title"), Ui.Text(u, "field"))).ToList();
        var history = r.TryGetProperty("history", out var h) && h.ValueKind == JsonValueKind.Array ? h.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number).Select(x => x.GetInt32()).ToList() : [];
        return new MediaItem(Ui.Text(r, "id"), kind, mime, long.TryParse(Ui.Text(r, "size_bytes"), out var size) ? size : 0, Ui.Text(r, "file_name"), Ui.Text(r, "source_url"), Ui.Text(r, "license_note"),
            Kit.When(r, "created_at"), Ui.Text(r, "checksum"), Ui.Text(r, "uploader_name"), Ui.Text(r, "uploader_role"), Ui.Text(r, "uploader_code"), Int(r, "width"), Int(r, "height"), model,
            r.TryGetProperty("in_use", out var iu) && iu.ValueKind == JsonValueKind.True, uses, history, Ui.Text(r, "validation_status"));
    }
}

/// <summary>A thumbnail being read, read, or that could not be read (with the reason, short and long).</summary>
internal sealed class MediaThumb
{
    internal Bitmap? Image { get; set; }
    internal bool Loading { get; set; } = true;
    internal string Problem { get; set; } = "";
    internal string Short { get; set; } = "";
}

/// <summary>
/// Module 20 (D88). The library as a contact sheet: real thumbnails in rows, newest first, under a heading per upload
/// day. Each tile shows the picture (or the 3D model, drawn), its name and size, and whether the home page uses it.
/// Arrow keys move in the grid, Enter opens the file large; the page reads more when the last row comes into view.
/// </summary>
internal sealed class MediaWall : Control
{
    private readonly SlimBar bar = new();
    private readonly Func<string, MediaThumb?> thumb;
    private List<MediaItem> items = [];
    private readonly List<(Rectangle Box, int Item, DateTime Day)> entries = [];
    private int index = -1, hover = -1, offset, columns = 1, tileWidth, tileHeight;
    internal MediaWall(string name, Func<string, MediaThumb?> thumb)
    {
        this.thumb = thumb; Name = name; AccessibleName = "Các tệp trong thư viện"; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); Visible_(); };
    }
    internal event Action<MediaItem>? Picked, Opened;
    internal event Action? NearEnd;
    /// <summary>Raised with the files whose tiles are in view, so the page reads their thumbnails first.</summary>
    internal event Action<IReadOnlyList<MediaItem>>? InView;
    internal bool ByMouse { get; private set; }
    internal IReadOnlyList<MediaItem> Items => items;
    internal MediaItem? Current => index >= 0 && index < items.Count ? items[index] : null;
    internal string? SelectedKey => Current?.Id;
    internal int Columns => columns;
    internal Rectangle TileBounds(int i) => entries.FirstOrDefault(e => e.Item == i) is { Item: >= 0 } e && i >= 0 ? new Rectangle(e.Box.X, e.Box.Y - offset, e.Box.Width, e.Box.Height) : Rectangle.Empty;

    private int Pad => this.S(14);
    private int Gap => this.S(12);
    private int HeadHeight => this.S(38);
    private int ContentHeight => entries.Count == 0 ? 0 : entries.Max(e => e.Box.Bottom) + Pad;

    internal void Fill(IReadOnlyList<MediaItem> list, string? keep = null, bool reveal = true)
    {
        var key = keep ?? Current?.Id;
        items = list.ToList();
        index = key is null ? -1 : items.FindIndex(x => x.Id == key);
        if (index < 0 && items.Count > 0) index = 0;
        Arrange(); if (reveal) Reveal(); Describe(); Invalidate(); Visible_();
    }
    internal bool SelectKey(string key, bool notify = false)
    {
        ByMouse = false;
        var i = items.FindIndex(x => x.Id == key); if (i < 0) return false;
        Choose(i, notify); return true;
    }
    internal void Refresh(string id) { var i = items.FindIndex(x => x.Id == id); if (i >= 0 && TileBounds(i) is { IsEmpty: false } box) Invalidate(box); }

    private void Arrange()
    {
        entries.Clear();
        var width = Math.Max(10, Width - Pad * 2 - this.S(6));
        var least = this.S(this.Logical(Width) < 520 ? 150 : 176);
        columns = Math.Max(1, (width + Gap) / (least + Gap));
        tileWidth = Math.Min(this.S(260), (width - Gap * (columns - 1)) / columns);
        tileHeight = tileWidth * 3 / 4 + this.S(52);
        var y = Pad;
        foreach (var day in items.Select((x, i) => (x, i)).GroupBy(p => p.x.Day))
        {
            entries.Add((new Rectangle(Pad, y, width, HeadHeight), -1, day.Key)); y += HeadHeight;
            var col = 0;
            foreach (var (_, i) in day)
            {
                if (col == columns) { col = 0; y += tileHeight + Gap; }
                entries.Add((new Rectangle(Pad + col * (tileWidth + Gap), y, tileWidth, tileHeight), i, day.Key)); col++;
            }
            y += tileHeight + Gap + this.S(4);
        }
        Clamp();
    }
    private void Clamp()
    {
        offset = Math.Clamp(offset, 0, Math.Max(0, ContentHeight - Height));
        bar.SetBounds(Width - this.S(12), 0, this.S(12), Height); bar.Set(ContentHeight, Height, offset);
    }
    private void Reveal()
    {
        if (index < 0) return; var box = entries.FirstOrDefault(e => e.Item == index).Box; if (box.IsEmpty) return;
        // The day heading of the first row stays in view with it.
        var top = box.Top - (entries.Any(e => e.Item < 0 && e.Box.Bottom == box.Top) ? HeadHeight + this.S(4) : this.S(8));
        if (top < offset) offset = Math.Max(0, top); else if (box.Bottom + this.S(8) > offset + Height) offset = box.Bottom + this.S(8) - Height;
        Clamp();
    }
    private void Visible_()
    {
        if (items.Count == 0) return;
        var shown = entries.Where(e => e.Item >= 0 && e.Box.Bottom - offset > -tileHeight && e.Box.Top - offset < Height + tileHeight).Select(e => items[e.Item]).ToList();
        if (shown.Count > 0) InView?.Invoke(shown);
        if (offset + Height >= ContentHeight - tileHeight) NearEnd?.Invoke();
    }
    private void Choose(int i, bool notify = true)
    {
        if (items.Count == 0) return;
        i = Math.Clamp(i, 0, items.Count - 1); var before = index; index = i;
        Reveal(); Describe(); Invalidate(); Visible_();
        if (notify && (before != index || ByMouse) && Current is { } item) Picked?.Invoke(item);
    }
    private void Describe()
    {
        if (Current is not { } c) { AccessibleDescription = items.Count == 0 ? "Không có tệp" : ""; return; }
        AccessibleDescription = $"{c.Name}, {(c.IsModel ? "mô hình 3D" : "ảnh " + c.Format)}, {c.Brief}" + (c.Live ? ", đang trên trang chủ" : c.Draft ? ", có trong bản nháp trang chủ" : ", chưa dùng") + $". Tệp {index + 1} trên {items.Count}.";
    }
    private int At(Point p) { foreach (var e in entries) if (e.Item >= 0 && new Rectangle(e.Box.X, e.Box.Y - offset, e.Box.Width, e.Box.Height).Contains(p)) return e.Item; return -1; }

    // ------------------------------------------------------------------ input
    protected override void OnResize(EventArgs e) { base.OnResize(e); Arrange(); Reveal(); Visible_(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); ByMouse = false;
        var rows = Math.Max(1, Height / Math.Max(1, tileHeight + Gap));
        var row = entries.FirstOrDefault(x => x.Item == index);
        int Vertical(int direction)
        {
            // Up and down keep the column, across day headings too.
            if (index < 0) return 0;
            var mine = row.Box; var candidates = entries.Where(x => x.Item >= 0 && (direction > 0 ? x.Box.Top > mine.Top : x.Box.Top < mine.Top)).ToList();
            if (candidates.Count == 0) return index;
            var line = direction > 0 ? candidates.Min(x => x.Box.Top) : candidates.Max(x => x.Box.Top);
            return candidates.Where(x => x.Box.Top == line).OrderBy(x => Math.Abs(x.Box.Left - mine.Left)).First().Item;
        }
        switch (e.KeyCode)
        {
            case Keys.Left: Choose(index - 1); break;
            case Keys.Right: Choose(index + 1); break;
            case Keys.Up: Choose(Vertical(-1)); break;
            case Keys.Down: Choose(Vertical(1)); break;
            case Keys.Home: Choose(0); break;
            case Keys.End: Choose(items.Count - 1); break;
            case Keys.PageUp: Choose(index - rows * columns); break;
            case Keys.PageDown: Choose(index + rows * columns); break;
            case Keys.Enter: if (Current is { } c) Opened?.Invoke(c); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        var i = At(e.Location); if (i < 0 || e.Button != MouseButtons.Left) return;
        ByMouse = true;
        if (e.Clicks == 2 && i == index && Current is { } c) { Opened?.Invoke(c); return; }
        Choose(i);
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = At(e.Location); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e); if (ContentHeight <= Height) return;
        offset -= Math.Sign(e.Delta) * this.S(110); Clamp(); Invalidate(); Visible_();
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ------------------------------------------------------------------ painting
    private static readonly Color Checker = ColorTranslator.FromHtml("#EEEDF0"), Plate = ColorTranslator.FromHtml("#F6F5F7");
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        foreach (var entry in entries)
        {
            var box = new Rectangle(entry.Box.X, entry.Box.Y - offset, entry.Box.Width, entry.Box.Height);
            if (box.Bottom < 0 || box.Top > Height) continue;
            if (entry.Item < 0) PaintDay(g, entry.Day, box);
            else PaintTile(g, entry.Item, box);
        }
    }
    private void PaintDay(Graphics g, DateTime day, Rectangle box)
    {
        var count = items.Count(x => x.Day == day);
        Kit.Draw(g, day == DateTime.MinValue ? "Chưa rõ ngày tải" : JournalText.Day(day), Kit.SmallStrong, new Rectangle(box.X + this.S(2), box.Y + this.S(6), box.Width - this.S(90), box.Height - this.S(10)), Ui.Muted);
        Kit.Draw(g, Kit.N(count) + " tệp", Kit.Small, new Rectangle(box.Right - this.S(100), box.Y + this.S(6), this.S(98), box.Height - this.S(10)), Ui.Muted, TextFormatFlags.Right);
        using var pen = new Pen(Ui.Line); g.DrawLine(pen, box.X, box.Bottom - this.S(4), box.Right, box.Bottom - this.S(4));
    }
    private void PaintTile(Graphics g, int i, Rectangle box)
    {
        var item = items[i]; var selected = i == index; var hot = i == hover;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1), this.S(10)))
        {
            using var fill = new SolidBrush(selected ? Ui.Soft : Ui.Surface); g.FillPath(fill, path);
            using var pen = new Pen(selected ? Ui.Primary : hot ? Ui.ControlBorder : Ui.Line, selected ? this.S(2) : 1); g.DrawPath(pen, path);
        }
        var inset = this.S(6);
        var plate = new Rectangle(box.X + inset, box.Y + inset, box.Width - inset * 2, box.Width * 3 / 4 - inset);
        var state = thumb(item.Id);
        var clip = g.Clip; using (var path = FieldPaint.Shape(plate, this.S(7))) g.SetClip(path, CombineMode.Intersect);
        if (item.IsModel || state?.Image is null) { using var back = new SolidBrush(Plate); g.FillRectangle(back, plate); }
        else PaintChecker(g, plate);
        if (state?.Image is { } image)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            // Pictures fit whole (a product shot must not lose its edges); a model's frame fills the plate.
            var fit = item.IsModel ? Cover(image.Size, plate) : Contain(image.Size, Rectangle.Inflate(plate, -this.S(6), -this.S(6)));
            g.DrawImage(image, fit);
        }
        else if (state is { Loading: false, Problem.Length: > 0 }) PaintProblem(g, plate, state.Short.Length > 0 ? state.Short : "Không đọc được");
        else Kit.Draw(g, "Đang tải…", Kit.Small, plate, Ui.Muted, TextFormatFlags.HorizontalCenter);
        g.Clip = clip;
        if (item.IsModel) Chip(g, "3D", plate.X + this.S(8), plate.Y + this.S(8), Color.FromArgb(220, 23, 23, 25), Color.White, false);
        if (item.Live) Chip(g, "Trang chủ", plate.Right - this.S(8), plate.Y + this.S(8), Ui.Primary, Color.White, true);
        else if (item.Draft) Chip(g, "Bản nháp", plate.Right - this.S(8), plate.Y + this.S(8), Kit.Back(Tone.Warn), Ui.Warning, true);
        var text = new Rectangle(box.X + this.S(10), plate.Bottom + this.S(6), box.Width - this.S(20), this.S(22));
        Kit.Draw(g, TrimName(g, item.Name, Kit.Strong, text.Width), Kit.Strong, text, item.Named ? Ui.Ink : Ui.Muted);
        Kit.Draw(g, item.Brief, Kit.Small, new Rectangle(text.X, text.Bottom, text.Width, this.S(20)), Ui.Muted);
        if (selected && Focused && ShowFocusCues) { using var path = FieldPaint.Shape(Rectangle.Inflate(box, -this.S(2), -this.S(2)), this.S(9)); using var focus = new Pen(Ui.Focus, 2); g.DrawPath(focus, path); }
    }
    private void PaintChecker(Graphics g, Rectangle area)
    {
        using var white = new SolidBrush(Color.White); g.FillRectangle(white, area);
        var cell = this.S(8); using var grey = new SolidBrush(Checker);
        for (var y = area.Top; y < area.Bottom; y += cell) for (var x = area.Left + ((y - area.Top) / cell % 2) * cell; x < area.Right; x += cell * 2) g.FillRectangle(grey, x, y, Math.Min(cell, area.Right - x), Math.Min(cell, area.Bottom - y));
    }
    private void PaintProblem(Graphics g, Rectangle area, string text)
    {
        var c = new Point(area.X + area.Width / 2, area.Y + area.Height / 2 - this.S(10)); var r = this.S(13);
        using var pen = new Pen(Ui.Danger, 1.6f * DeviceDpi / 96f); g.DrawEllipse(pen, c.X - r, c.Y - r, r * 2, r * 2); g.DrawLine(pen, c.X, c.Y - this.S(6), c.X, c.Y + this.S(2)); g.DrawLine(pen, c.X, c.Y + this.S(5), c.X, c.Y + this.S(6));
        Kit.Draw(g, text, Kit.Small, new Rectangle(area.X + this.S(6), c.Y + r + this.S(4), area.Width - this.S(12), this.S(20)), Ui.Danger, TextFormatFlags.HorizontalCenter);
    }
    private void Chip(Graphics g, string text, int x, int y, Color back, Color fore, bool right)
    {
        var width = TextRenderer.MeasureText(g, text, Kit.SmallStrong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + this.S(14);
        var area = new Rectangle(right ? x - width : x, y, width, this.S(22));
        using (var path = FieldPaint.Shape(area, this.S(6))) using (var fill = new SolidBrush(back)) g.FillPath(fill, path);
        Kit.Draw(g, text, Kit.SmallStrong, area, fore, TextFormatFlags.HorizontalCenter);
    }
    internal static Rectangle Contain(Size image, Rectangle area)
    {
        if (image.Width <= 0 || image.Height <= 0) return area;
        var scale = Math.Min(area.Width / (double)image.Width, area.Height / (double)image.Height);
        var w = (int)Math.Round(image.Width * scale); var h = (int)Math.Round(image.Height * scale);
        return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
    }
    internal static Rectangle Cover(Size image, Rectangle area)
    {
        if (image.Width <= 0 || image.Height <= 0) return area;
        var scale = Math.Max(area.Width / (double)image.Width, area.Height / (double)image.Height);
        var w = (int)Math.Round(image.Width * scale); var h = (int)Math.Round(image.Height * scale);
        return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
    }
    /// <summary>A file name that does not fit loses its middle and keeps its end, where names differ ("…-mobile.glb").</summary>
    internal static string TrimName(Graphics g, string text, Font font, int width)
    {
        int Size(string value) => TextRenderer.MeasureText(g, value, font, System.Drawing.Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        if (Size(text) <= width || text.Length < 8) return text;
        var tail = Math.Min(12, text.Length / 2);
        for (var head = text.Length - tail - 1; head > 2; head--) { var shorter = text[..head] + "…" + text[^tail..]; if (Size(shorter) <= width) return shorter; }
        for (var t = tail; t > 3; t--) { var shorter = "…" + text[^t..]; if (Size(shorter) <= width) return shorter; }
        return text;
    }
    /// <summary>For the checks: the name as drawn on tile <paramref name="i"/>, and whether it fits.</summary>
    internal (string Drawn, bool Fits) NameShown(int i)
    {
        if (i < 0 || i >= items.Count) return ("", true);
        using var g = CreateGraphics(); var width = tileWidth - this.S(20); var drawn = TrimName(g, items[i].Name, Kit.Strong, width);
        return (drawn, TextRenderer.MeasureText(g, drawn, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= width);
    }
}
