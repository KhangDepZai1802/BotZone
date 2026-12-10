using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 20 (D88). The light table: one file shown large, the way the storefront will show it. A picture fits the
/// frame or shows at 100 % (drag to look around), on white, dark or a checkerboard that reveals transparency. A 3D model
/// is drawn by <see cref="GlbRenderer"/>: drag to turn it, wheel to come closer, double-click or 0 to return; the arrow
/// keys turn it too. Frames are drawn off the UI thread; while dragging, without supersampling.
/// </summary>
internal sealed class MediaStage : Control
{
    internal enum Showing { Empty, Loading, Image, Model, Problem }
    private Showing mode = Showing.Empty;
    private Bitmap? image, frame;
    private GlbScene? scene;
    private string title = "", detail = "";
    private string backdrop = "light";
    private bool actual;
    private Point pan, grab = new(-1, -1), panStart;
    private GlbRenderer.View view = GlbRenderer.View.ThreeQuarter, start = GlbRenderer.View.ThreeQuarter;
    private int generation, rendering;
    private bool dragging, again;
    private readonly System.Windows.Forms.Timer settle = new() { Interval = 160 };
    internal MediaStage(string name)
    {
        Name = name; TabStop = true; AccessibleRole = AccessibleRole.Graphic; AccessibleName = "Xem trước";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        settle.Tick += (_, _) => { settle.Stop(); dragging = false; Draw(); };
    }
    internal Showing Mode => mode;
    internal Bitmap? Picture => image;
    internal GlbScene? Scene => scene;
    internal Bitmap? Frame => frame;
    internal int Frames { get; private set; }
    internal long LastRenderMs { get; private set; }
    internal string ProblemTitle => mode == Showing.Problem ? title : "";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Backdrop { get => backdrop; set { if (backdrop == value) return; backdrop = value; Invalidate(); Describe(); if (mode == Showing.Model) Draw(); } }
    /// <summary>The backdrops offered for what is shown: a checkerboard only reveals transparency in a picture.</summary>
    internal string[] Backdrops => mode switch { Showing.Image => ["light", "dark", "checker"], Showing.Model => ["light", "dark"], _ => [] };
    internal static string BackdropName(string key) => key switch { "dark" => "Nền tối", "checker" => "Ô caro (thấy phần trong suốt)", _ => "Nền trắng" };
    /// <summary>The backdrop swatches sit in the stage's bottom-right corner, last one rightmost.</summary>
    internal Rectangle SwatchBounds(int index)
    {
        var size = this.S(22); var gap = this.S(6); var margin = this.S(10); var count = Backdrops.Length;
        return new Rectangle(Width - margin - (count - index) * size - (count - index - 1) * gap, Height - margin - size, size, size);
    }
    private int SwatchAt(Point p) { for (var i = 0; i < Backdrops.Length; i++) if (Rectangle.Inflate(SwatchBounds(i), this.S(3), this.S(3)).Contains(p)) return i; return -1; }
    private readonly ToolTip tip = new() { InitialDelay = 300, ShowAlways = true };
    private int hoverSwatch = -1;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Actual { get => actual; set { actual = value; pan = Point.Empty; Invalidate(); Describe(); } }
    internal GlbRenderer.View ViewAngle => view;
    internal event Action? Changed;

    internal void ShowEmpty(string heading, string text) { Release(); mode = Showing.Empty; title = heading; detail = text; Describe(); Invalidate(); }
    internal void ShowLoading(string text) { Release(); mode = Showing.Loading; title = text; detail = ""; Describe(); Invalidate(); }
    internal void ShowProblem(string heading, string text) { Release(); mode = Showing.Problem; title = heading; detail = text; Describe(); Invalidate(); Changed?.Invoke(); }
    /// <summary>Takes ownership of <paramref name="bitmap"/>.</summary>
    internal void ShowImage(Bitmap bitmap) { Release(); image = bitmap; mode = Showing.Image; actual = false; pan = Point.Empty; Describe(); Invalidate(); Changed?.Invoke(); }
    internal void ShowModel(GlbScene model, GlbRenderer.View? angle = null)
    {
        Release(); scene = model; mode = Showing.Model; if (backdrop == "checker") backdrop = "light"; start = view = angle ?? GlbRenderer.View.ThreeQuarter; Describe(); Draw(); Changed?.Invoke();
    }
    internal void Turn(GlbRenderer.View angle) { if (mode != Showing.Model) return; view = angle; Draw(); Describe(); }
    private void Release()
    {
        generation++; settle.Stop(); dragging = false;
        image?.Dispose(); image = null; frame?.Dispose(); frame = null; scene = null; Frames = 0;
    }
    private void Describe()
    {
        AccessibleDescription = mode switch
        {
            Showing.Image when image is not null => $"Ảnh {image.Width} × {image.Height} điểm, {(actual ? "cỡ thật" : "vừa khung")}, {BackdropName(backdrop).ToLowerInvariant()}. Phím B đổi nền.",
            Showing.Model when scene is not null => $"Mô hình 3D, {Kit.N(scene.TriangleCount)} tam giác, {BackdropName(backdrop).ToLowerInvariant()}. Phím mũi tên để xoay, cộng trừ để phóng, 0 về góc đầu, B đổi nền.",
            Showing.Problem => title + ". " + detail,
            _ => title
        };
    }

    // ------------------------------------------------------------------ 3D frames
    private void Draw()
    {
        if (mode != Showing.Model || scene is null || Width < 20 || Height < 20 || !IsHandleCreated) return;
        if (rendering > 0) { again = true; return; }
        var model = scene; var angle = view; var size = ClientSize; var mine = generation; var quick = dragging;
        var (top, bottom) = backdrop == "dark" ? (Color.FromArgb(46, 45, 50), Color.FromArgb(24, 23, 27)) : (Color.FromArgb(250, 249, 251), Color.FromArgb(232, 230, 235));
        rendering++;
        Task.Run(() => { var watch = Stopwatch.StartNew(); var bitmap = GlbRenderer.Render(model, size.Width, size.Height, angle, quick ? 1 : 2, top, bottom); return (bitmap, watch.ElapsedMilliseconds); })
            .ContinueWith(t =>
            {
                rendering--;
                if (IsDisposed || t.IsFaulted) { if (t.IsCompletedSuccessfully) t.Result.bitmap.Dispose(); return; }
                var (bitmap, ms) = t.Result;
                if (mine != generation) bitmap.Dispose();
                else { frame?.Dispose(); frame = bitmap; Frames++; LastRenderMs = ms; Invalidate(); }
                if (again) { again = false; Draw(); }
            }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    /// <summary>Waits for the frame being drawn, for the checks.</summary>
    internal async Task Settled() { for (var i = 0; i < 100 && (rendering > 0 || again || settle.Enabled); i++) await Task.Delay(30); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (mode == Showing.Model) Draw(); }
    // A stage filled before its window exists (the large view) draws its first frame once it has a handle.
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (mode == Showing.Model) BeginInvoke(Draw); }

    // ------------------------------------------------------------------ input
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.B && Backdrops is { Length: > 0 } list) { Backdrop = list[(Array.IndexOf(list, backdrop) + 1) % list.Length]; e.Handled = true; Changed?.Invoke(); return; }
        if (mode == Showing.Model)
        {
            var step = MathF.PI / 12;
            switch (e.KeyCode)
            {
                case Keys.Left: view = view with { Yaw = view.Yaw - step }; break;
                case Keys.Right: view = view with { Yaw = view.Yaw + step }; break;
                case Keys.Up: view = view with { Pitch = Math.Clamp(view.Pitch - step, -1.4f, 1.4f) }; break;
                case Keys.Down: view = view with { Pitch = Math.Clamp(view.Pitch + step, -1.4f, 1.4f) }; break;
                case Keys.Add or Keys.Oemplus: view = view with { Zoom = Math.Min(4, view.Zoom * 1.15f) }; break;
                case Keys.Subtract or Keys.OemMinus: view = view with { Zoom = Math.Max(.5f, view.Zoom / 1.15f) }; break;
                case Keys.D0 or Keys.NumPad0: view = start; break;
                default: return;
            }
            e.Handled = true; Draw(); Describe(); Changed?.Invoke();
        }
        else if (mode == Showing.Image && e.KeyCode is Keys.D0 or Keys.NumPad0 or Keys.D1 or Keys.NumPad1) { Actual = e.KeyCode is Keys.D1 or Keys.NumPad1; e.Handled = true; Changed?.Invoke(); }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        if (e.Button != MouseButtons.Left) return;
        if (SwatchAt(e.Location) is var hit and >= 0) { Backdrop = Backdrops[hit]; Changed?.Invoke(); return; }
        if (e.Clicks == 2) { if (mode == Showing.Model) { view = start; Draw(); Changed?.Invoke(); } else if (mode == Showing.Image) { Actual = !actual; Changed?.Invoke(); } return; }
        grab = e.Location; panStart = pan;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var over = grab.X < 0 ? SwatchAt(e.Location) : -1;
        if (over != hoverSwatch) { hoverSwatch = over; Invalidate(); if (over >= 0) tip.Show(BackdropName(Backdrops[over]), this, SwatchBounds(over).Left, SwatchBounds(over).Top - this.S(26), 1800); else tip.Hide(this); }
        Cursor = over >= 0 ? Cursors.Hand : mode == Showing.Model || mode == Showing.Image && actual && Overflows ? (grab.X >= 0 ? Cursors.SizeAll : Cursors.Hand) : Cursors.Default;
        if (grab.X < 0 || e.Button != MouseButtons.Left) return;
        if (mode == Showing.Model)
        {
            var dx = e.X - grab.X; var dy = e.Y - grab.Y; grab = e.Location;
            view = view with { Yaw = view.Yaw + dx * .011f, Pitch = Math.Clamp(view.Pitch + dy * .011f, -1.4f, 1.4f) };
            dragging = true; settle.Stop(); settle.Start(); Draw();
        }
        else if (mode == Showing.Image && actual) { pan = new Point(panStart.X + e.X - grab.X, panStart.Y + e.Y - grab.Y); Invalidate(); }
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); grab = new Point(-1, -1); if (mode == Showing.Model) Changed?.Invoke(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (mode != Showing.Model) return;
        view = view with { Zoom = Math.Clamp(view.Zoom * (e.Delta > 0 ? 1.12f : 1 / 1.12f), .5f, 4f) };
        dragging = true; settle.Stop(); settle.Start(); Draw();
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hoverSwatch >= 0) { hoverSwatch = -1; tip.Hide(this); Invalidate(); } }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    private bool Overflows => image is not null && (image.Width > ClientSize.Width || image.Height > ClientSize.Height);

    // ------------------------------------------------------------------ painting
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var area = ClientRectangle;
        var dark = backdrop == "dark";
        if (mode == Showing.Model && frame is not null) g.DrawImageUnscaled(frame, 0, 0);
        else if (mode == Showing.Image && backdrop == "checker") Checker(g, area);
        else { using var back = new SolidBrush(dark ? Color.FromArgb(30, 29, 33) : mode == Showing.Image ? Color.White : ColorTranslator.FromHtml("#F6F5F7")); g.FillRectangle(back, area); }
        switch (mode)
        {
            case Showing.Image when image is not null:
                g.InterpolationMode = actual ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (actual)
                {
                    var x = (Width - image.Width) / 2 + pan.X; var y = (Height - image.Height) / 2 + pan.Y;
                    if (image.Width > Width) x = Math.Clamp(x, Width - image.Width, 0); if (image.Height > Height) y = Math.Clamp(y, Height - image.Height, 0);
                    g.DrawImage(image, new Rectangle(x, y, image.Width, image.Height));
                }
                else
                {
                    // A small picture is never blown up: it shows at its own size, centred, so blur is not mistaken for the file.
                    var box = MediaWall.Contain(image.Size, Rectangle.Inflate(area, -this.S(16), -this.S(16)));
                    if (box.Width > image.Width) box = new Rectangle((Width - image.Width) / 2, (Height - image.Height) / 2, image.Width, image.Height);
                    g.DrawImage(image, box);
                }
                break;
            case Showing.Model when frame is null:
                Kit.Draw(g, "Đang dựng mô hình…", Kit.Body, area, Ui.Muted, TextFormatFlags.HorizontalCenter);
                break;
            case Showing.Empty or Showing.Loading:
                var lines = new Rectangle(this.S(20), Height / 2 - this.S(26), Width - this.S(40), this.S(28));
                Kit.Draw(g, title, mode == Showing.Empty ? Kit.Section : Kit.Body, lines, dark ? Color.Gainsboro : Ui.Muted, TextFormatFlags.HorizontalCenter);
                if (detail.Length > 0) TextRenderer.DrawText(g, detail, Kit.Small, new Rectangle(lines.X, lines.Bottom + this.S(2), lines.Width, this.S(44)), Ui.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                break;
            case Showing.Problem:
                var c = new Point(Width / 2, Height / 2 - this.S(34)); var r = this.S(18);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Ui.Danger, 2f * DeviceDpi / 96f)) { g.DrawEllipse(pen, c.X - r, c.Y - r, r * 2, r * 2); g.DrawLine(pen, c.X, c.Y - this.S(8), c.X, c.Y + this.S(3)); g.DrawLine(pen, c.X, c.Y + this.S(7), c.X, c.Y + this.S(8)); }
                Kit.Draw(g, title, Kit.Strong, new Rectangle(this.S(16), c.Y + r + this.S(8), Width - this.S(32), this.S(26)), Ui.Danger, TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, detail, Kit.Small, new Rectangle(this.S(24), c.Y + r + this.S(36), Width - this.S(48), Math.Max(this.S(20), Height - (c.Y + r + this.S(40)))), Ui.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                break;
        }
        Swatches(g);
        using (var edge = new Pen(dark ? Color.FromArgb(60, 58, 64) : ColorTranslator.FromHtml("#E6E5E9"))) g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
        if (Focused && ShowFocusCues) { using var focus = new Pen(Ui.Focus, 2); g.DrawRectangle(focus, 1, 1, Width - 3, Height - 3); }
    }
    private void Swatches(Graphics g)
    {
        var list = Backdrops; if (list.Length == 0 || Width < this.S(120) || Height < this.S(80)) return;
        var mode0 = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        for (var i = 0; i < list.Length; i++)
        {
            var r = SwatchBounds(i); var chosen = list[i] == backdrop;
            using (var halo = new SolidBrush(Color.FromArgb(chosen || i == hoverSwatch ? 235 : 190, 255, 255, 255))) g.FillEllipse(halo, Rectangle.Inflate(r, this.S(3), this.S(3)));
            using (var clip = new GraphicsPath())
            {
                clip.AddEllipse(r); var old = g.Clip; g.SetClip(clip, CombineMode.Intersect);
                if (list[i] == "checker") { using var w = new SolidBrush(Color.White); g.FillRectangle(w, r); var cell = Math.Max(2, r.Width / 4); using var grey = new SolidBrush(ColorTranslator.FromHtml("#C9C7CE")); for (var y = 0; y < r.Height; y += cell) for (var x = (y / cell % 2) * cell; x < r.Width; x += cell * 2) g.FillRectangle(grey, r.X + x, r.Y + y, cell, cell); }
                else { using var fill = new SolidBrush(list[i] == "dark" ? Color.FromArgb(30, 29, 33) : Color.White); g.FillRectangle(fill, r); }
                g.Clip = old;
            }
            using var ring = new Pen(chosen ? Ui.Primary : Color.FromArgb(150, 120, 118, 126), (chosen ? 2.2f : 1f) * DeviceDpi / 96f);
            g.DrawEllipse(ring, chosen ? Rectangle.Inflate(r, this.S(1), this.S(1)) : r);
        }
        g.SmoothingMode = mode0;
    }
    private void Checker(Graphics g, Rectangle area)
    {
        using var white = new SolidBrush(Color.White); g.FillRectangle(white, area);
        var cell = this.S(10); using var grey = new SolidBrush(ColorTranslator.FromHtml("#E6E5E9"));
        for (var y = 0; y < area.Height; y += cell) for (var x = (y / cell % 2) * cell; x < area.Width; x += cell * 2) g.FillRectangle(grey, x, y, cell, cell);
    }
    /// <summary>The share of the picture's own size it is drawn at when it fits the frame (100 = cỡ thật).</summary>
    internal int FitPercent => image is null ? 100 : actual ? 100 : (int)Math.Round(Math.Min(1, Math.Min((Width - this.S(32)) / (double)image.Width, (Height - this.S(32)) / (double)image.Height)) * 100);
    protected override void Dispose(bool disposing) { if (disposing) { Release(); settle.Dispose(); tip.Dispose(); } base.Dispose(disposing); }
}
