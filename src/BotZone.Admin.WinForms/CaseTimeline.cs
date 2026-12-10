using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>
/// A case's history, newest first: what each step decided, who took it and when, and what they wrote. The step still
/// to come opens the line with a hollow dot. The height follows the text, so the panel scrolls rather than cutting a note.
/// </summary>
internal sealed class CaseTimeline : Control
{
    internal sealed record Entry(string Title, string Meta, string Fact, string Body, Tone Tone, bool Pending = false);
    private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    private IReadOnlyList<Entry> entries = [];
    internal CaseTimeline(string name)
    {
        Name = name;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Surface;
        TabStop = false;
        AccessibleRole = AccessibleRole.List;
        AccessibleName = "Diễn biến hồ sơ";
    }
    internal IReadOnlyList<Entry> Entries => entries;
    internal string Plain => string.Join("\n", entries.Select(e => string.Join(" · ", new[] { e.Title, e.Meta, e.Fact, e.Body }.Where(x => x.Length > 0))));
    internal void Set(IReadOnlyList<Entry> items) { entries = items; AccessibleDescription = Plain; Invalidate(); }

    private int Rail => this.S(24);
    private int Inner(int width) => Math.Max(40, width - Rail - this.S(2));
    private static int Tall(string text, Font font, int width) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, new Size(width, 0), Wrap).Height;
    private static int Wide(string text, Font font) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
    // Who and when sit at the right of the title when both fit on one line, under it otherwise.
    private bool Beside(Entry e, int width) => e.Meta.Length == 0 || Wide(e.Title, Kit.Strong) + this.S(16) + Wide(e.Meta, Kit.Small) <= Inner(width);
    private (int Title, int Meta, int Fact, int Body) Parts(Entry e, int width)
    {
        var inner = Inner(width);
        var title = Math.Max(this.S(22), Tall(e.Title, Kit.Strong, inner));
        return (title, Beside(e, width) ? 0 : Tall(e.Meta, Kit.Small, inner), Tall(e.Fact, Kit.SmallStrong, inner), Tall(e.Body, Kit.Body, inner));
    }
    private int EntryHeight(Entry e, int width)
    {
        var (title, meta, fact, body) = Parts(e, width);
        return title + meta + (fact > 0 ? fact + this.S(2) : 0) + (body > 0 ? body + this.S(2) : 0);
    }
    private int Gap => this.S(14);
    internal int Measure(int width) => entries.Count == 0 ? 0 : entries.Sum(e => EntryHeight(e, width)) + Gap * (entries.Count - 1) + this.S(4);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (entries.Count == 0) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var inner = Inner(Width);
        var centre = this.S(8);
        var dot = this.S(12);
        var tops = new int[entries.Count];
        for (int i = 0, y = 0; i < entries.Count; i++) { tops[i] = y; y += EntryHeight(entries[i], Width) + Gap; }
        // The line joins one dot to the next; it turns dashed where it leads to the step still to come.
        for (var i = 1; i < entries.Count; i++)
        {
            using var rail = new Pen(Ui.Line, this.S(2)) { DashStyle = entries[i].Pending || entries[i - 1].Pending ? DashStyle.Dash : DashStyle.Solid };
            g.DrawLine(rail, centre, tops[i - 1] + this.S(5) + dot + this.S(3), centre, tops[i] + this.S(2));
        }
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var top = tops[i];
            var circle = new Rectangle(centre - dot / 2, top + this.S(5), dot, dot);
            if (entry.Pending)
            {
                using var fill = new SolidBrush(Ui.Surface);
                using var edge = new Pen(Kit.Ink(entry.Tone), this.S(2));
                g.FillEllipse(fill, circle);
                g.DrawEllipse(edge, circle);
            }
            else
            {
                using var fill = new SolidBrush(Kit.Ink(entry.Tone));
                g.FillEllipse(fill, circle);
            }
            var (title, meta, fact, body) = Parts(entry, Width);
            var beside = Beside(entry, Width);
            var y = top;
            var metaWidth = beside ? Wide(entry.Meta, Kit.Small) : 0;
            TextRenderer.DrawText(g, entry.Title, Kit.Strong, new Rectangle(Rail, y, inner - (metaWidth > 0 ? metaWidth + this.S(12) : 0), title), entry.Pending ? Kit.Ink(entry.Tone) : Ui.Ink, Wrap);
            if (beside && metaWidth > 0) Kit.Draw(g, entry.Meta, Kit.Small, new Rectangle(Rail + inner - metaWidth, y, metaWidth, this.S(22)), Ui.Muted, TextFormatFlags.Right);
            y += title;
            if (meta > 0) { TextRenderer.DrawText(g, entry.Meta, Kit.Small, new Rectangle(Rail, y, inner, meta), Ui.Muted, Wrap); y += meta; }
            if (fact > 0) { TextRenderer.DrawText(g, entry.Fact, Kit.SmallStrong, new Rectangle(Rail, y + this.S(2), inner, fact), entry.Pending ? Ui.Muted : Kit.Ink(entry.Tone == Tone.Neutral ? Tone.Info : entry.Tone), Wrap); y += fact + this.S(2); }
            if (body > 0) TextRenderer.DrawText(g, entry.Body, Kit.Body, new Rectangle(Rail, y + this.S(2), inner, body), entry.Pending ? Ui.Muted : Ui.Ink, Wrap);
        }
    }
}

/// <summary>One evidence photo: a square crop that opens the photo full size. Shows why it could not be read instead:
/// a short label fits the square, the full reason is its accessible description and the line above the photos.</summary>
internal sealed class PhotoThumb : Control
{
    internal const string Loading = "Đang tải…";
    private Image? image;
    private string state = Loading, label = Loading;
    internal PhotoThumb(string id, string label)
    {
        Id = id;
        Name = "returnPhoto";
        AccessibleName = label;
        AccessibleRole = AccessibleRole.PushButton;
        TabStop = true;
        Cursor = Cursors.Hand;
        BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
    }
    internal string Id { get; }
    internal Image? Image => image;
    internal string State => state;
    internal event Action<PhotoThumb>? Opened;
    /// <summary>The image is owned by the page's cache, not by this control.</summary>
    internal void Show(Image? picture, string missing, string shortLabel = "")
    {
        image = picture;
        state = missing;
        label = shortLabel.Length > 0 ? shortLabel : missing;
        AccessibleDescription = picture is null ? missing : "Bấm để xem ảnh lớn";
        Cursor = picture is null ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }
    protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); if (image is not null) Opened?.Invoke(this); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space && image is not null) { Opened?.Invoke(this); e.Handled = true; }
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(0, 0, Width - 1, Height - 1);
        using var shape = FieldPaint.Shape(box, this.S(8));
        if (image is not null)
        {
            // Cover the square: crop the longer side around the centre.
            var scale = Math.Max(Width / (float)image.Width, Height / (float)image.Height);
            var w = Width / scale;
            var h = Height / scale;
            var saved = g.Save();
            g.SetClip(shape);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(image, box, new RectangleF((image.Width - w) / 2, (image.Height - h) / 2, w, h), GraphicsUnit.Pixel);
            g.Restore(saved);
        }
        else
        {
            using var fill = new SolidBrush(Ui.Paper);
            g.FillPath(fill, shape);
            TextRenderer.DrawText(g, label, Kit.Small, Rectangle.Inflate(box, -this.S(4), -this.S(4)), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        using var edge = new Pen(Focused ? Ui.Primary : Ui.Line, Focused ? this.S(2) : 1);
        g.DrawPath(edge, shape);
    }
}

/// <summary>Evidence photos full size, one at a time. Arrow keys move between them, Esc closes.</summary>
internal sealed class PhotoViewer : Form
{
    private readonly IReadOnlyList<(Image Image, string Caption)> photos;
    private readonly PictureBox box = new() { Name = "photoViewerImage", Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(28, 28, 30) };
    private readonly Label caption = new() { Name = "photoViewerCaption", Dock = DockStyle.Bottom, Height = 36, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(28, 28, 30), Font = Kit.Small, UseMnemonic = false };
    private int index;
    internal PhotoViewer(IReadOnlyList<(Image Image, string Caption)> photos, int start, string title, Size size)
    {
        this.photos = photos;
        Text = title;
        Name = "photoViewer";
        BackColor = Color.FromArgb(28, 28, 30);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        Size = size;
        Controls.Add(box);
        Controls.Add(caption);
        Go(start);
    }
    internal int Index => index;
    private void Go(int value)
    {
        index = (value % photos.Count + photos.Count) % photos.Count;
        box.Image = photos[index].Image;
        box.AccessibleName = photos[index].Caption;
        caption.Text = $"{index + 1}/{photos.Count} · {photos[index].Caption}" + (photos.Count > 1 ? " · ← → xem ảnh khác" : "") + " · Esc đóng";
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape: Close(); return true;
            case Keys.Left: Go(index - 1); return true;
            case Keys.Right: Go(index + 1); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    // The images belong to the page that opened the viewer.
    protected override void Dispose(bool disposing) { if (disposing) box.Image = null; base.Dispose(disposing); }
}
