using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>A photo the warehouse attaches to an inspection. It is read on this PC, sent to the private media library
/// tied to the trade-in request, then listed with the inspection. The page keeps it per device until the inspection is
/// recorded, so closing and reopening the form neither loses it nor uploads it twice.</summary>
internal sealed class EvidenceUpload(string path, byte[] bytes)
{
    internal const int Limit = 5 * 1024 * 1024;
    internal string Path { get; } = path;
    internal string Name => System.IO.Path.GetFileName(Path);
    internal byte[]? Bytes { get; set; } = bytes;
    internal Image? Preview { get; set; }
    internal string Id { get; set; } = "";
    internal string Problem { get; set; } = "";
    /// <summary>The upload failed on the way (connection), not because the server refused the file: trying again may work.</summary>
    internal bool Retry { get; set; }
    internal bool Uploading { get; set; }
    internal bool Done => Id.Length > 0;
}

/// <summary>A photo on the inspection form: its preview, whether it reached the server, and a way to drop it.</summary>
internal sealed class EvidenceTile : Control
{
    internal EvidenceUpload Upload { get; }
    internal event Action<EvidenceTile>? Removed, Retried, Opened;
    internal EvidenceTile(EvidenceUpload upload)
    {
        Upload = upload;
        Name = "tradeEvidence";
        TabStop = true;
        BackColor = Ui.Surface;
        AccessibleRole = AccessibleRole.PushButton;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        Refresh(upload);
    }
    private string Status => Upload.Uploading ? "Đang tải lên…" : Upload.Done ? "Đã tải lên" : Upload.Problem.Length > 0 ? Upload.Problem : "Chờ tải lên";
    private Tone StatusTone => Upload.Uploading ? Tone.Info : Upload.Done ? Tone.Good : Upload.Problem.Length > 0 ? Tone.Bad : Tone.Neutral;
    internal void Refresh(EvidenceUpload _)
    {
        AccessibleName = "Ảnh " + Upload.Name + ": " + Status;
        AccessibleDescription = Upload.Uploading ? "" : Upload.Retry ? "Enter để thử tải lại, Delete để bỏ ảnh" : Upload.Preview is not null ? "Enter để xem lớn, Delete để bỏ ảnh" : "Delete để bỏ ảnh";
        Cursor = Upload.Uploading ? Cursors.WaitCursor : Cursors.Hand;
        Invalidate();
    }
    private Rectangle Cross => new(Width - this.S(26), this.S(4), this.S(22), this.S(22));
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        Focus();
        if (Upload.Uploading) return;
        if (Cross.Contains(e.Location)) Removed?.Invoke(this);
        else if (Upload.Retry) Retried?.Invoke(this);
        else if (Upload.Preview is not null) Opened?.Invoke(this);
    }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space or Keys.Delete || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!Upload.Uploading && e.KeyCode == Keys.Delete) { Removed?.Invoke(this); e.Handled = true; }
        else if (!Upload.Uploading && e.KeyCode is Keys.Enter or Keys.Space) { if (Upload.Retry) Retried?.Invoke(this); else if (Upload.Preview is not null) Opened?.Invoke(this); e.Handled = true; }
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
        var band = this.S(Upload.Problem.Length > 0 && !Upload.Uploading ? 38 : 24);
        if (Upload.Preview is { } image)
        {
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
            TextRenderer.DrawText(g, Upload.Name, Kit.Small, new Rectangle(this.S(6), this.S(6), Width - this.S(12), Height - band - this.S(8)), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
        // The status sits on a band across the bottom, so it reads over any photo.
        var strip = new Rectangle(1, Height - band - 1, Width - 2, band);
        var clip = g.Save();
        g.SetClip(shape);
        using (var back = new SolidBrush(Color.FromArgb(235, Kit.Back(StatusTone)))) g.FillRectangle(back, strip);
        g.Restore(clip);
        TextRenderer.DrawText(g, Status, Kit.Small, Rectangle.Inflate(strip, -this.S(4), 0), Kit.Ink(StatusTone), TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        if (!Upload.Uploading)
        {
            var cross = Cross;
            using (var fill = new SolidBrush(Color.FromArgb(225, Ui.Ink))) g.FillEllipse(fill, cross);
            using var pen = new Pen(Color.White, this.S(1.6f));
            var inset = this.S(7);
            g.DrawLine(pen, cross.Left + inset, cross.Top + inset, cross.Right - inset, cross.Bottom - inset);
            g.DrawLine(pen, cross.Right - inset, cross.Top + inset, cross.Left + inset, cross.Bottom - inset);
        }
        using var edge = new Pen(Focused ? Ui.Primary : Upload.Problem.Length > 0 && !Upload.Uploading ? Ui.Danger : Ui.Line, Focused ? this.S(2) : 1);
        g.DrawPath(edge, shape);
    }
}

// The warehouse records what it found on one device: whether it works, its screen, battery, activation lock, whether
// the serial matches, and a grade; with photos of how it arrived, which a parcel sent from afar must have. What the
// customer declared stays beside it, and every answer that disagrees is marked, so the person quoting sees it at once.
internal sealed class TradeInspectionForm : Form
{
    private readonly ApiClient api;
    private readonly TradeCase request;
    private readonly TradeItem item;
    private readonly List<EvidenceUpload> uploads;
    private readonly Label title = Kit.Text("Kiểm định thu cũ", new Font("Segoe UI", 17f, FontStyle.Bold)), product = Kit.Text("", Kit.Strong), identity = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly StepStrip steps = new();
    // The comparison needs no heading: its columns already say "Khách khai" and "Kho kiểm".
    private readonly Card compareCard = new(), photosCard = new(), checkCard = new() { Title = "Kết quả kiểm định" };
    private readonly FactTable compare = new("inspectCompare");
    private readonly Label said = Kit.Text("", Kit.Small, Ui.Muted), photoHint = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly FlowLayoutPanel tiles = new() { Name = "inspectPhotos", WrapContents = true, AutoScroll = true, BackColor = Ui.Surface, Margin = Padding.Empty, Padding = Padding.Empty, AllowDrop = true };
    private readonly SegmentTabs working = new() { Name = "inspectWorking", AccessibleName = "Hoạt động" }, screen = new() { Name = "inspectScreen", AccessibleName = "Màn hình" },
        locked = new() { Name = "inspectLock", AccessibleName = "Khóa kích hoạt iCloud" }, matches = new() { Name = "inspectSerial", AccessibleName = "Số máy" }, grade = new() { Name = "inspectGrade", AccessibleName = "Phân loại" };
    private readonly Label workingCaption = Kit.Text("Hoạt động *", Kit.Strong), screenCaption = Kit.Text("Màn hình *", Kit.Strong), batteryCaption = Kit.Text("Pin", Kit.Strong),
        lockCaption = Kit.Text("Khóa iCloud *", Kit.Strong), matchCaption = Kit.Text("Số máy *", Kit.Strong), gradeCaption = Kit.Text("Phân loại *", Kit.Strong), gradeHint = Kit.Text("", Kit.Small, Ui.Muted),
        noteCaption = Kit.Text("Ghi chú kho", Kit.Strong), batteryHint = Kit.Text("", Kit.Small, Ui.Muted), percent = Kit.Text("%", Kit.Body, Ui.Muted);
    private readonly TextBox battery = new() { Name = "inspectBattery", AccessibleName = "Pin, phần trăm", MaxLength = 3, Font = Kit.Body, TextAlign = HorizontalAlignment.Center };
    private readonly TextBox note = new() { Name = "inspectNote", AccessibleName = "Ghi chú kho", Multiline = true, AcceptsReturn = true, MaxLength = 900, Font = Kit.Body };
    private readonly Control batteryFrame, noteFrame;
    private readonly Button addPhotos, submit, cancel;
    private readonly Notice notice = new("inspectNotice");
    private bool dirty, completed, arranging, pumping;

    internal bool Busy { get; private set; }
    internal int PhotoCount { get; private set; }

    internal TradeInspectionForm(ApiClient api, TradeCase request, TradeItem item, List<EvidenceUpload> kept)
    {
        this.api = api;
        this.request = request;
        this.item = item;
        uploads = kept;
        Text = "Kiểm định thu cũ";
        Name = "tradeInspectForm";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        Ui.Prepare(this);
        ClientSize = new Size(this.S(1060), this.S(660));
        MinimumSize = new Size(this.S(940), this.S(600));
        product.Text = item.Product + (item.Sku.Length > 0 && item.Sku != item.Product ? " · " + item.Sku : "");
        identity.Text = string.Join(" · ", new[] { item.Identity, TradeLabels.Method(request.Method), "mã món " + (item.Code.Split('-').LastOrDefault() ?? item.Code) }.Where(x => x.Length > 0));
        steps.BackColor = Ui.Paper;
        steps.Set(1, Tone.Accent, "Nhận máy", "Kiểm định", "Báo giá", "Khách chọn");

        foreach (var (key, text) in new[] { ("working", "Bình thường"), ("damaged", "Có lỗi"), ("not_working", "Không lên nguồn") }) working.Add(key, text);
        foreach (var (key, text) in new[] { ("intact", "Nguyên vẹn"), ("scratched", "Trầy xước"), ("cracked", "Nứt vỡ") }) screen.Add(key, text);
        foreach (var (key, text) in new[] { ("clear", "Đã gỡ"), ("locked", "Còn khóa") }) locked.Add(key, text);
        foreach (var (key, text) in new[] { ("yes", "Khớp"), ("no", "Không khớp") }) matches.Add(key, text);
        foreach (var key in new[] { "A", "B", "C", "D" }) grade.Add(key, "Loại " + key);
        foreach (var tabs in new[] { working, screen, locked, matches, grade }) { tabs.BackColor = Ui.Surface; tabs.Clear(); tabs.Changed += _ => Changed(); }
        matchCaption.Visible = matches.Visible = item.Identifier.Length > 0;
        matchCaption.Text = "Số máy *";
        var declaredBattery = Ui.Text(item.Declared, "battery");
        batteryHint.Text = declaredBattery.Length > 0 ? "Khách khai " + TradeLabels.Battery(declaredBattery) + " · để trống nếu máy không đo được" : "Để trống nếu máy không đo được";
        battery.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar);
        battery.TextChanged += (_, _) => Changed();
        note.TextChanged += (_, _) => Changed();
        batteryFrame = Ui.FrameInput(battery); batteryFrame.Dock = DockStyle.None;
        noteFrame = Ui.FrameInput(note); noteFrame.Dock = DockStyle.None;
        note.PlaceholderText = "Lỗi, trầy, phụ kiện kèm theo… Người báo giá đọc ghi chú này.";
        said.AutoEllipsis = false;
        said.TextAlign = ContentAlignment.TopLeft;
        var notes = Ui.Text(item.Declared, "notes").Trim();
        said.Text = notes.Length > 0 ? $"Khách ghi: «{notes}»" : "Khách không ghi thêm.";
        compareCard.Controls.AddRange([compare, said]);
        checkCard.Controls.AddRange([workingCaption, working, screenCaption, screen, batteryCaption, batteryFrame, percent, batteryHint, lockCaption, locked, matchCaption, matches, gradeCaption, grade, gradeHint, noteCaption, noteFrame]);

        photosCard.Title = request.Remote ? "Ảnh tình trạng khi nhận *" : "Ảnh tình trạng";
        addPhotos = Ui.Button("Thêm ảnh", (_, _) => PickPhotos());
        addPhotos.Name = "inspectAddPhotos";
        addPhotos.Font = Kit.Small;
        photosCard.SetAction(addPhotos);
        photoHint.AutoEllipsis = false;
        photoHint.TextAlign = ContentAlignment.TopLeft;
        photoHint.Text = (request.Remote ? "Chụp hộp, hai mặt máy, số máy. " : "") + "Kéo thả ảnh vào đây · JPG, PNG, WebP · tối đa 5 MB, 6 ảnh · khách cũng xem được ảnh.";
        percent.AutoEllipsis = false;
        // A choice not made yet still reads as a choice: each group sits in a light outline.
        checkCard.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var tabs in new[] { working, screen, locked, matches, grade }.Where(x => x.Visible && x.Width > 0))
            {
                var outline = Rectangle.Inflate(new Rectangle(tabs.Left, tabs.Top, Math.Min(tabs.Width, tabs.PreferredWidth) - this.S(4), tabs.Height), this.S(2), this.S(2));
                using var shape = FieldPaint.Shape(outline, this.S(10));
                using var pen = new Pen(tabs.Selected.Length == 0 ? Ui.Line : Motion.Blend(Ui.Line, Ui.Primary, .25));
                e.Graphics.DrawPath(pen, shape);
            }
        };
        photosCard.Controls.AddRange([tiles, photoHint]);
        photosCard.AllowDrop = true;
        foreach (var target in new Control[] { photosCard, tiles })
        {
            target.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true && !Busy ? DragDropEffects.Copy : DragDropEffects.None;
            target.DragDrop += async (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] files) await AddAsync(files); };
        }

        submit = Ui.Button("Ghi kết quả kiểm định", async (_, _) => await SubmitAsync(), true);
        submit.Name = "submitInspection";
        cancel = Ui.Button("Hủy", (_, _) => Close());
        cancel.Name = "cancelInspection";
        CancelButton = cancel;
        notice.BackColor = Ui.Paper;
        Controls.AddRange([title, product, identity, steps, compareCard, photosCard, checkCard, notice, cancel, submit]);
        foreach (var upload in uploads) AddTile(upload);
        Shown += (_, _) => { working.Focus(); if (uploads.Any(x => !x.Done && !x.Uploading && x.Problem.Length == 0)) _ = PumpAsync(); };
        FormClosing += BeforeClose;
        Layout += (_, _) => Arrange();
        Evaluate();
    }

    // ------------------------------------------------------------------ answers
    private int? Battery => battery.TextLength == 0 ? null : int.TryParse(battery.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : -1;
    private bool Off => working.Selected is "damaged" or "not_working" || screen.Selected == "cracked" || locked.Selected == "locked" || matches.Selected == "no" || grade.Selected is "C" or "D";
    private List<string> Missing()
    {
        var missing = new List<string>();
        if (working.Selected.Length == 0) missing.Add("hoạt động");
        if (screen.Selected.Length == 0) missing.Add("màn hình");
        if (locked.Selected.Length == 0) missing.Add("khóa iCloud");
        if (matches.Visible && matches.Selected.Length == 0) missing.Add("số máy");
        if (grade.Selected.Length == 0) missing.Add("phân loại");
        return missing;
    }
    private List<EvidenceUpload> Sent => uploads.Where(x => x.Done).ToList();
    private void Changed()
    {
        if (IsDisposed || submit is null) return;
        dirty = true;
        Evaluate();
    }
    private void Compare()
    {
        var d = item.Declared;
        static int? Percent(string text) => int.TryParse(new string(text.Where(char.IsAsciiDigit).ToArray()), out var n) && n is >= 0 and <= 100 ? n : null;
        var declaredWorking = Ui.Text(d, "condition");
        var batteryNow = Battery is { } b and >= 0 and <= 100 ? b : (int?)null;
        var batteryDiffers = batteryNow is { } found && Percent(Ui.Text(d, "battery")) is { } told && Math.Abs(found - told) >= 5;
        // Only what the customer could declare; the lock and the grade are the warehouse's alone, on the right.
        var facts = new List<FactTable.Fact>
        {
            new("Hoạt động", TradeLabels.WorkingShort(declaredWorking), TradeLabels.WorkingShort(working.Selected), working.Selected is "damaged" or "not_working" ? Tone.Warn : Tone.Neutral, working.Selected.Length > 0 && declaredWorking.Length > 0 && working.Selected != declaredWorking),
            new("Pin", TradeLabels.Battery(Ui.Text(d, "battery")), batteryNow is { } p ? p + "%" : "", batteryDiffers ? Tone.Warn : Tone.Neutral, batteryDiffers),
            new("Màn hình", Ui.Text(d, "screen"), TradeLabels.Screen(screen.Selected), screen.Selected == "cracked" ? Tone.Warn : Tone.Neutral)
        };
        if (item.Identifier.Length > 0) facts.Add(new("Số máy", item.Identifier, matches.Selected switch { "yes" => "Khớp", "no" => "Không khớp", _ => "" }, matches.Selected == "no" ? Tone.Bad : matches.Selected == "yes" ? Tone.Good : Tone.Neutral, matches.Selected == "no"));
        if (Ui.Text(d, "components") is { Length: > 0 } parts) facts.Add(new("Linh kiện", parts, ""));
        compare.Set(facts, "Khách khai", "Kho kiểm");
        checkCard.Invalidate();
    }
    private void Evaluate()
    {
        Compare();
        gradeHint.Text = grade.Selected switch
        {
            "A" => "Như mới: không trầy, pin tốt, đủ chức năng.",
            "B" => "Trầy nhẹ khi dùng bình thường, đủ chức năng.",
            "C" => "Trầy nhiều hoặc móp, vẫn đủ chức năng.",
            "D" => "Có lỗi chức năng: cần sửa trước khi bán lại.",
            _ => "A như mới · B trầy nhẹ · C trầy nhiều, móp · D lỗi chức năng"
        };
        noteCaption.Text = Off ? "Ghi chú kho *" : "Ghi chú kho";
        var missing = Missing();
        var uploading = uploads.Count(x => x.Uploading || !x.Done && x.Problem.Length == 0);
        var failed = uploads.Count(x => x.Problem.Length > 0);
        var differs = compare.Facts.Where(x => x.Differs).Select(x => x.Label.ToLowerInvariant()).ToList();
        photosCard.SetPill(uploads.Count == 0 ? request.Remote ? "Bắt buộc" : "Không bắt buộc" : $"{Kit.N(Sent.Count)}/{Kit.N(uploads.Count)} đã tải lên", uploads.Count == 0 ? request.Remote ? Tone.Warn : Tone.Neutral : failed > 0 ? Tone.Bad : uploading > 0 ? Tone.Info : Tone.Good);
        addPhotos.Enabled = !Busy && uploads.Count < 6;
        string text; Tone tone; var can = false;
        if (missing.Count > 0) (text, tone) = ("Chọn " + string.Join(", ", missing) + ".", Tone.Warn);
        else if (Battery is { } b && (b < 0 || b > 100)) (text, tone) = ("Pin nhập từ 0 đến 100, hoặc để trống.", Tone.Bad);
        else if (Off && note.Text.Trim().Length < 5) (text, tone) = ("Máy có điểm cần lưu ý: ghi rõ trong Ghi chú kho (từ 5 ký tự) để người báo giá hiểu.", Tone.Warn);
        else if (uploading > 0) (text, tone) = ($"Đang tải {Kit.N(uploading)} ảnh lên. Ghi được khi ảnh tải xong.", Tone.Info);
        else if (failed > 0) (text, tone) = ($"{Kit.N(failed)} ảnh chưa tải lên được. Bấm vào ảnh để thử lại, hoặc bấm × để bỏ.", Tone.Bad);
        else if (request.Remote && Sent.Count == 0) (text, tone) = ("Kiện gửi từ xa cần ít nhất một ảnh tình trạng khi nhận. Bấm Thêm ảnh hoặc kéo thả ảnh vào khung ảnh.", Tone.Warn);
        else
        {
            can = true;
            var left = request.ToInspect.Count(x => x.Id != item.Id);
            text = $"Ghi kết quả cho {item.Product}" + (Sent.Count > 0 ? $" kèm {Kit.N(Sent.Count)} ảnh" : "") + ". "
                + (differs.Count > 0 ? $"Khác lời khách ở {string.Join(", ", differs)}: người báo giá sẽ thấy dấu ≠. " : "")
                + (left > 0 ? $"Sau đó còn {Kit.N(left)} máy chờ kiểm định." : "Sau đó hồ sơ chờ báo giá.");
            tone = differs.Count > 0 ? Tone.Warn : Tone.Info;
        }
        notice.Show(text, tone);
        submit.Enabled = can && !Busy;
        Arrange();
    }

    // ------------------------------------------------------------------ photos
    private void PickPhotos()
    {
        if (Busy || uploads.Count >= 6) return;
        using var dialog = new OpenFileDialog { Title = "Chọn ảnh tình trạng máy", Filter = "Ảnh (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp", Multiselect = true, RestoreDirectory = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _ = AddAsync(dialog.FileNames);
    }
    internal async Task AddAsync(IEnumerable<string> files)
    {
        if (Busy) return;
        var skipped = 0;
        foreach (var file in files)
        {
            if (uploads.Count >= 6) { skipped++; continue; }
            if (uploads.Any(x => string.Equals(x.Path, file, StringComparison.OrdinalIgnoreCase))) continue;
            byte[] bytes;
            string problem = "";
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists) continue;
                if (info.Length > EvidenceUpload.Limit) { bytes = []; problem = $"Ảnh {Kit.N(Math.Round(info.Length / 1048576m, 1))} MB, quá 5 MB"; }
                else if (info.Length == 0) { bytes = []; problem = "Tệp rỗng"; }
                else bytes = await File.ReadAllBytesAsync(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { bytes = []; problem = "Không mở được tệp"; }
            if (IsDisposed) return;
            var upload = new EvidenceUpload(file, bytes) { Problem = problem };
            if (problem.Length == 0)
            {
                (upload.Preview, var readable) = Decode(bytes);
                if (!readable) { upload.Problem = "Không đọc được ảnh"; upload.Bytes = null; }
            }
            else upload.Bytes = null;
            uploads.Add(upload);
            AddTile(upload);
            dirty = true;
        }
        if (skipped > 0) MessageBox.Show(this, $"Mỗi lần kiểm định nhận tối đa 6 ảnh. {Kit.N(skipped)} ảnh chưa được thêm.", "Đủ 6 ảnh", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Evaluate();
        await PumpAsync();
    }
    /// <summary>A small preview, turned upright as the camera recorded. WebP has no decoder here: it is sent without one.</summary>
    private (Image? Preview, bool Readable) Decode(byte[] bytes)
    {
        var webp = bytes.Length > 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F' && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P';
        try
        {
            using var stream = new MemoryStream(bytes);
            using var image = Image.FromStream(stream);
            if (image.RawFormat.Guid != System.Drawing.Imaging.ImageFormat.Jpeg.Guid && image.RawFormat.Guid != System.Drawing.Imaging.ImageFormat.Png.Guid) return (null, webp);
            var side = this.S(320);
            var scale = Math.Min(1f, side / (float)Math.Max(image.Width, image.Height));
            var preview = new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
            if (image.PropertyIdList.Contains(0x0112))
            {
                var turn = image.GetPropertyItem(0x0112)?.Value is { Length: > 0 } value ? value[0] : 1;
                preview.RotateFlip(turn switch { 3 => RotateFlipType.Rotate180FlipNone, 6 => RotateFlipType.Rotate90FlipNone, 8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone });
            }
            return (preview, true);
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException) { return (null, webp); }
    }
    private void AddTile(EvidenceUpload upload)
    {
        var tile = new EvidenceTile(upload) { Size = new Size(this.S(96), this.S(96)), Margin = new Padding(0, 0, this.S(8), this.S(8)) };
        tile.Removed += Remove;
        tile.Retried += t => { t.Upload.Problem = ""; t.Upload.Retry = false; t.Refresh(t.Upload); Evaluate(); _ = PumpAsync(); };
        tile.Opened += Open;
        tiles.Controls.Add(tile);
    }
    private void Remove(EvidenceTile tile)
    {
        if (Busy || tile.Upload.Uploading) return;
        uploads.Remove(tile.Upload);
        tile.Upload.Preview?.Dispose();
        var index = tiles.Controls.IndexOf(tile);
        tile.Dispose();
        dirty = true;
        Evaluate();
        if (tiles.Controls.Count > 0) tiles.Controls[Math.Min(index, tiles.Controls.Count - 1)].Focus(); else addPhotos.Focus();
    }
    private void Open(EvidenceTile tile)
    {
        var readable = tiles.Controls.OfType<EvidenceTile>().Where(t => t.Upload.Preview is not null).ToList();
        var start = readable.IndexOf(tile);
        if (start < 0) return;
        using var viewer = new PhotoViewer(readable.Select(t => (t.Upload.Preview!, t.Upload.Name)).ToList(), start, item.Product + " · ảnh kiểm định", new Size(Width * 4 / 5, Height * 4 / 5));
        viewer.ShowDialog(this);
        if (!tile.IsDisposed) tile.Focus();
    }
    // One photo at a time, in the order they were added: each to the private library, tied to this request.
    private async Task PumpAsync()
    {
        if (pumping) return;
        pumping = true;
        try
        {
            while (uploads.FirstOrDefault(x => !x.Done && !x.Uploading && x.Problem.Length == 0 && x.Bytes is not null) is { } next)
            {
                next.Uploading = true;
                Redraw(next);
                Evaluate();
                try
                {
                    var result = await api.UploadEvidenceAsync(next.Bytes!, next.Name, "trade_in", request.Id);
                    next.Id = Ui.Text(result, "id");
                    if (next.Id.Length == 0) { next.Problem = "Máy chủ chưa trả mã ảnh"; next.Retry = true; }
                    else next.Bytes = null;
                }
                catch (ApiException ex) { next.Problem = ex.Message; next.Retry = ex.Status >= 500; }
                catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException) { next.Problem = "Mất kết nối khi tải lên. Bấm để thử lại"; next.Retry = true; }
                finally { next.Uploading = false; }
                if (IsDisposed) return;
                Redraw(next);
                Evaluate();
            }
        }
        finally { pumping = false; }
    }
    private void Redraw(EvidenceUpload upload) { foreach (var tile in tiles.Controls.OfType<EvidenceTile>().Where(t => t.Upload == upload)) tile.Refresh(upload); }

    // ------------------------------------------------------------------ submit
    private Dictionary<string, object?> Input()
    {
        var condition = new Dictionary<string, object?>
        {
            ["condition"] = working.Selected,
            ["powersOn"] = working.Selected != "not_working",
            ["screen"] = screen.Selected,
            ["activationLock"] = locked.Selected == "locked",
            ["grade"] = grade.Selected
        };
        if (Battery is { } b and >= 0 and <= 100) condition["battery"] = b + "%";
        if (matches.Visible) condition["identifierMatches"] = matches.Selected == "yes";
        if (note.Text.Trim() is { Length: > 0 } text) condition["note"] = text;
        return new() { ["itemId"] = item.Id, ["condition"] = condition, ["evidenceIds"] = Sent.Select(x => x.Id).ToArray() };
    }
    private void Lock(bool on)
    {
        foreach (var control in new Control[] { working, screen, locked, matches, grade, battery, note, addPhotos, tiles }) control.Enabled = !on;
        if (!on) addPhotos.Enabled = uploads.Count < 6;
    }
    internal async Task SubmitAsync()
    {
        if (Busy || !submit.Enabled) return;
        var input = Input();
        Busy = true;
        // Inputs lock before the button does, so focus leaving the button never lands on a choice.
        cancel.Focus();
        Lock(true);
        using var busy = Ui.Busy(submit, "Đang ghi…");
        notice.Show("Đang ghi kết quả kiểm định…", Tone.Info);
        Arrange();
        try
        {
            // Same key while the answers are unchanged: pressing again after a lost reply cannot record a second inspection.
            await api.CommandAsync("inspect_trade_in", input, api.PendingCommands.For("inspect_trade_in", input));
            api.PendingCommands.Succeeded("inspect_trade_in", input);
            PhotoCount = Sent.Count;
            completed = true;
            Busy = false;
            foreach (var upload in uploads) upload.Preview?.Dispose();
            uploads.Clear();
            if (!IsDisposed) { DialogResult = DialogResult.OK; Close(); }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            var unknown = ex is HttpRequestException or OperationCanceledException;
            notice.Show(unknown
                ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Bấm ghi lần nữa với cùng nội dung vẫn an toàn: máy chủ nhận ra yêu cầu cũ và không ghi hai lần."
                : Ui.Error(ex) + " Nội dung và ảnh đang có được giữ.", unknown ? Tone.Warn : Tone.Bad);
        }
        finally
        {
            Busy = false;
            if (!IsDisposed && !completed) { Lock(false); submit.Enabled = true; submit.Focus(); Arrange(); }
        }
    }
    private void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (completed) return;
        if (Busy)
        {
            if (MessageBox.Show(this, "Kết quả kiểm định đang gửi. Đóng cửa sổ không hủy yêu cầu tại máy chủ; xem lại hồ sơ sau khi đóng.\n\nĐóng cửa sổ này?", "Đang ghi kiểm định", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
        }
        else if (dirty && (Missing().Count < (matches.Visible ? 5 : 4) || note.TextLength > 0 || battery.TextLength > 0)
            && MessageBox.Show(this, "Bỏ kết quả đang nhập?" + (uploads.Count > 0 ? " Ảnh đã chọn được giữ cho lần mở sau." : ""), "Chưa ghi kiểm định", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
    }

    // ------------------------------------------------------------------ layout
    private void Arrange()
    {
        if (arranging || IsDisposed || submit is null || ClientSize.Width < 100) return;
        arranging = true;
        try
        {
            var pad = this.S(24);
            var gap = this.S(16);
            var width = ClientSize.Width - pad * 2;
            var y = this.S(14);
            var head = (int)(width * .52f);
            title.SetBounds(pad - this.S(3), y, head, this.S(34));
            product.SetBounds(pad, y + this.S(36), head, this.S(24));
            identity.SetBounds(pad, y + this.S(60), head, this.S(20));
            steps.SetBounds(pad + head, y + this.S(16), width - head, this.S(54));
            y += this.S(92);
            var bottom = ClientSize.Height - this.S(16);
            var submitSize = Kit.Fit(submit);
            var cancelSize = Kit.Fit(cancel);
            submit.SetBounds(ClientSize.Width - pad - submitSize.Width, bottom - submitSize.Height, submitSize.Width, submitSize.Height);
            cancel.SetBounds(submit.Left - this.S(8) - cancelSize.Width, bottom - submitSize.Height, cancelSize.Width, submitSize.Height);
            var noticeHeight = notice.Measure(submit.Left - this.S(8) - cancelSize.Width - this.S(16) - pad);
            notice.SetBounds(pad, bottom - Math.Max(submitSize.Height, noticeHeight) + Math.Max(0, submitSize.Height - noticeHeight) / 2, cancel.Left - this.S(16) - pad, noticeHeight);
            bottom -= Math.Max(submitSize.Height, noticeHeight) + this.S(12);

            // Left: the customer's word beside the findings, then the photos. Right: the checklist.
            var left = (int)(width * .42f);
            var inner = left - this.S(32);
            var saidHeight = Math.Min(this.S(44), TextRenderer.MeasureText(said.Text, said.Font, new Size(inner, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4));
            var hintHeight = TextRenderer.MeasureText(photoHint.Text, photoHint.Font, new Size(inner, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + this.S(4);
            // The photos keep a full row of tiles with their status; the comparison takes what is left above them.
            var photosMin = this.S(50 + 96 + 8 + 10) + hintHeight;
            var compareHeight = Math.Min(this.S(12) + compare.Measure() + this.S(6) + saidHeight + this.S(10), Math.Max(this.S(120), bottom - y - gap - photosMin));
            compareCard.SetBounds(pad, y, left, compareHeight);
            compare.SetBounds(this.S(12), this.S(12), left - this.S(24), Math.Min(compare.Measure(), compareHeight - this.S(24)));
            said.SetBounds(this.S(16), compare.Bottom + this.S(6), inner, saidHeight);
            said.Visible = said.Bottom <= compareHeight - this.S(4);
            var photosTop = y + compareHeight + gap;
            photosCard.SetBounds(pad, photosTop, left, Math.Max(this.S(150), bottom - photosTop));
            photoHint.SetBounds(this.S(16), photosCard.Height - hintHeight - this.S(10), inner, hintHeight);
            tiles.SetBounds(this.S(16), this.S(50), left - this.S(24), Math.Max(this.S(40), photoHint.Top - this.S(56)));

            var x = pad + left + gap;
            var column = width - left - gap;
            checkCard.SetBounds(x, y, column, bottom - y);
            var caption = this.S(118);
            var field = column - caption - this.S(32);
            var row = this.S(16) + this.S(40);
            void Line(Label label, Control control, int width)
            {
                if (!control.Visible) return;
                label.SetBounds(this.S(16), row + this.S(6), caption, this.S(24));
                control.SetBounds(this.S(16) + caption, row, Math.Min(field, width), this.S(36));
                row += this.S(36 + 12);
            }
            Line(workingCaption, working, working.PreferredWidth);
            Line(screenCaption, screen, screen.PreferredWidth);
            batteryCaption.SetBounds(this.S(16), row + this.S(6), caption, this.S(24));
            batteryFrame.SetBounds(this.S(16) + caption, row, this.S(72), this.S(36));
            percent.SetBounds(batteryFrame.Right + this.S(4), row, this.S(24), this.S(36));
            batteryHint.SetBounds(percent.Right + this.S(6), row, Math.Max(this.S(40), field - this.S(106)), this.S(36));
            row += this.S(36 + 12);
            Line(lockCaption, locked, locked.PreferredWidth);
            Line(matchCaption, matches, matches.PreferredWidth);
            Line(gradeCaption, grade, grade.PreferredWidth);
            gradeHint.SetBounds(this.S(16) + caption, row - this.S(8), field, this.S(22));
            row += this.S(20);
            noteCaption.SetBounds(this.S(16), row, caption + field, this.S(24));
            row += this.S(28);
            noteFrame.SetBounds(this.S(16), row, column - this.S(32), Math.Max(this.S(48), checkCard.Height - row - this.S(16)));
        }
        finally { arranging = false; }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter)) { _ = SubmitAsync(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool disposing)
    {
        // Previews still on the page's list belong to it until the inspection is recorded.
        if (disposing) foreach (var tile in tiles.Controls.OfType<EvidenceTile>().ToList()) tile.Dispose();
        base.Dispose(disposing);
    }
}

// The order staff or the owner price each device still open on the request. The cap set by the owner says, before
// anything is sent, whether the quote goes to the customer at once or waits for the owner's approval: an owner's own
// quote never waits. Every version replaces the previous one, and the customer then decides again on each device.
internal sealed class TradeQuoteForm : Form
{
    private sealed class Line(TradeItem item, TextBox box, Control frame, Label cap, Label found, Label status, Button useCap)
    {
        internal TradeItem Item { get; } = item;
        internal TextBox Box { get; } = box;
        internal Control Frame { get; } = frame;
        internal Label Cap { get; } = cap;
        internal Label Found { get; } = found;
        internal Label Status { get; } = status;
        internal Button UseCap { get; } = useCap;
        internal long? Amount => long.TryParse(new string(Box.Text.Where(char.IsAsciiDigit).ToArray()), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
        internal bool Above => Amount is { } v && (Item.CapVnd is null || v > Item.CapVnd);
    }

    private readonly ApiClient api;
    private readonly TradeCase request;
    private readonly bool owner;
    private readonly List<Line> lines = [];
    private readonly Label title = Kit.Text("", new Font("Segoe UI", 17f, FontStyle.Bold)), who = Kit.Text("", Kit.Strong), identity = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly StepStrip steps = new();
    private readonly Card itemsCard = new() { Title = "Giá từng máy" };
    private readonly Panel rows = new() { Name = "quoteRows", AutoScroll = true, BackColor = Ui.Surface };
    private readonly Label expiryCaption = Kit.Text("Hạn khách trả lời", Kit.Strong), expiryText = Kit.Text("", Kit.Small, Ui.Muted), totalCaption = Kit.Text("Tổng báo giá", Kit.Small, Ui.Muted), total = Kit.Text("", new Font("Segoe UI Semibold", 19f));
    private readonly SegmentTabs expiry = new() { Name = "quoteExpiry", AccessibleName = "Hạn khách trả lời" };
    private readonly Button submit, cancel;
    private readonly Notice notice = new("quoteNotice");
    private DateTimeOffset expiresAt;
    private bool dirty, completed, arranging;

    internal bool Busy { get; private set; }
    internal int Version { get; private set; }
    internal long Total => lines.Sum(x => x.Amount ?? 0);
    internal bool NeedsOwner { get; private set; }

    internal TradeQuoteForm(ApiClient api, TradeCase request, string role, string customer)
    {
        this.api = api;
        this.request = request;
        owner = role == "owner";
        Text = request.Quoted ? "Báo giá lại" : "Lập báo giá";
        Name = "tradeQuoteForm";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Ui.Prepare(this);
        var open = request.Items.Where(x => x.State is not ("completed" or "returned" or "exception")).ToList();
        ClientSize = new Size(this.S(940), this.S(Math.Min(660, 380 + open.Count * 92)));
        MinimumSize = new Size(this.S(860), this.S(500));
        title.Text = request.Quoted ? $"Báo giá lại · phiên bản {request.Version + 1}" : "Lập báo giá thu cũ";
        who.Text = customer;
        identity.Text = string.Join(" · ", new[] { TradeLabels.Method(request.Method), $"{Kit.N(open.Count)} máy cần báo giá", request.Quoted ? $"báo giá v{request.Version} " + (request.LatestExpired ? "đã hết hạn" : request.LatestApproved ? "đang chờ khách" : "đang chờ chủ duyệt") : "" }.Where(x => x.Length > 0));
        steps.BackColor = Ui.Paper;
        steps.Set(1, Tone.Accent, "Kiểm định", "Báo giá", owner ? "Có hiệu lực" : "Duyệt giá", "Khách chọn");

        foreach (var x in open)
        {
            var box = new TextBox { Name = "quoteAmount", AccessibleName = "Giá đề nghị cho " + x.Product + ", đồng", MaxLength = 15, Font = new Font("Segoe UI Semibold", 12f), TextAlign = HorizontalAlignment.Right };
            var frame = Ui.FrameInput(box); frame.Dock = DockStyle.None;
            var cap = Kit.Text(x.CapVnd is { } c ? "Giá trần " + Kit.N(c) + " ₫" : "Chưa có giá trần", Kit.Small, x.CapVnd is null ? Ui.Warning : Ui.Muted);
            var found = Kit.Text(string.Join(" · ", new[] { x.Identity, TradeLabels.Found(x) }.Where(s => s.Length > 0)), Kit.Small, Ui.Muted);
            var status = Kit.Text("", Kit.Small, Ui.Muted);
            var useCap = Kit.Plain("Theo giá trần", "Điền giá trần cho " + x.Product, (_, _) => { });
            useCap.Name = "quoteUseCap";
            useCap.Visible = x.CapVnd is not null;
            var line = new Line(x, box, frame, cap, found, status, useCap);
            useCap.Click += (_, _) => { line.Box.Text = Kit.N(x.CapVnd ?? 0); line.Box.Focus(); line.Box.SelectAll(); };
            // Re-quoting starts from the last offer; a first quote starts empty, so no price is sent without a decision.
            if (x.OfferVnd is { } previous) box.Text = Kit.N(previous);
            box.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar);
            box.TextChanged += (_, _) => Changed();
            box.Leave += (_, _) => { if (line.Amount is { } v) box.Text = Kit.N(v); };
            box.Enter += (_, _) => box.SelectAll();
            var name = Kit.Text(x.Product, Kit.Strong);
            name.Tag = line;
            rows.Controls.AddRange([name, found, cap, useCap, frame, status]);
            lines.Add(line);
        }
        foreach (var (key, text) in new[] { ("3", "3 ngày"), ("7", "7 ngày"), ("14", "14 ngày"), ("30", "30 ngày") }) expiry.Add(key, text);
        expiry.Select("7", false);
        expiry.Changed += _ => { Deadline(); Changed(); };
        Deadline();
        itemsCard.Controls.Add(rows);
        submit = Ui.Button("Gửi báo giá", async (_, _) => await SubmitAsync(), true);
        submit.Name = "submitQuote";
        cancel = Ui.Button("Hủy", (_, _) => Close());
        cancel.Name = "cancelQuote";
        CancelButton = cancel;
        notice.BackColor = Ui.Paper;
        expiryText.AutoEllipsis = false;
        Controls.AddRange([title, who, identity, steps, itemsCard, expiryCaption, expiry, expiryText, totalCaption, total, notice, cancel, submit]);
        Shown += (_, _) => { if (lines.FirstOrDefault() is { } first) { first.Box.Focus(); first.Box.SelectAll(); } };
        FormClosing += BeforeClose;
        Layout += (_, _) => Arrange();
        rows.Layout += (_, _) => ArrangeRows();
        dirty = false;
        Evaluate();
    }

    // The deadline is fixed when it is chosen, not when sending: a retry after a lost reply sends the same quote.
    private void Deadline()
    {
        var days = int.TryParse(expiry.Selected, out var n) ? n : 7;
        var now = DateTimeOffset.UtcNow;
        expiresAt = days >= 30 ? now.AddDays(30).AddMinutes(-15) : now.AddDays(days);
        expiresAt = new DateTimeOffset(expiresAt.Year, expiresAt.Month, expiresAt.Day, expiresAt.Hour, expiresAt.Minute, 0, TimeSpan.Zero);
        expiryText.Text = "Đến " + expiresAt.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd/MM/yyyy") + ".\nQuá hạn: hồ sơ về Báo giá.";
    }
    private void Changed()
    {
        if (IsDisposed || submit is null) return;
        dirty = true;
        Evaluate();
    }
    private void Evaluate()
    {
        foreach (var line in lines)
        {
            var amount = line.Amount;
            var (text, color) = amount switch
            {
                null => ("Nhập giá đề nghị", Ui.Muted),
                <= 0 => ("Giá phải lớn hơn 0", Ui.Danger),
                _ when line.Item.CapVnd is null => ("Chưa có giá trần", Ui.Warning),
                _ when amount > line.Item.CapVnd => ($"Vượt trần {Kit.N(amount.Value - line.Item.CapVnd!.Value)} ₫", Ui.Warning),
                _ => ("Trong giá trần", Ui.Success)
            };
            line.Status.Text = text;
            line.Status.ForeColor = color;
        }
        total.Text = Kit.N(Total) + " ₫";
        var missing = lines.Count(x => x.Amount is null or <= 0);
        var above = lines.Where(x => x.Above).ToList();
        NeedsOwner = !owner && above.Count > 0;
        var replacing = request.Quoted && !request.LatestExpired ? $"Báo giá v{request.Version} được thay; " + (request.LatestApproved ? "khách phải chọn lại từng máy theo phiên bản mới. " : "phiên bản chờ duyệt không còn hiệu lực. ") : "";
        string message; Tone tone;
        if (lines.Count == 0) (message, tone) = ("Không còn máy nào cần báo giá.", Tone.Neutral);
        else if (missing > 0) (message, tone) = (missing == lines.Count ? "Nhập giá đề nghị cho từng máy." : $"Còn {Kit.N(missing)} máy chưa có giá. Mỗi phiên bản báo giá cần đủ các máy chưa hoàn tất.", Tone.Warn);
        else if (Total > 2_000_000_000) (message, tone) = ("Tổng báo giá vượt 2 tỷ đồng. Kiểm tra lại số đã nhập.", Tone.Bad);
        else if (NeedsOwner) (message, tone) = (replacing + $"{string.Join(", ", above.Select(x => x.Item.Product))} " + (above.Any(x => x.Item.CapVnd is null) && above.All(x => x.Item.CapVnd is null) ? "chưa có giá trần" : "vượt giá trần") + ", nên báo giá chờ chủ cửa hàng duyệt. Khách chưa thấy giá cho tới khi được duyệt.", Tone.Warn);
        else (message, tone) = (replacing + (owner ? "Báo giá của chủ cửa hàng có hiệu lực ngay" : "Mọi máy trong giá trần nên báo giá có hiệu lực ngay") + ": khách nhận thông báo và chọn đồng ý hoặc từ chối từng máy trên web.", replacing.Length > 0 ? Tone.Warn : Tone.Info);
        notice.Show(message, tone);
        var can = lines.Count > 0 && missing == 0 && Total <= 2_000_000_000;
        submit.Text = submit.AccessibleName = !can ? "Gửi báo giá" : NeedsOwner ? $"Gửi chủ duyệt {Kit.N(Total)} ₫" : $"Gửi báo giá {Kit.N(Total)} ₫";
        submit.Enabled = can && !Busy;
        Arrange();
    }
    internal async Task SubmitAsync()
    {
        if (Busy || !submit.Enabled) return;
        var input = new Dictionary<string, object?>
        {
            ["requestId"] = request.Id,
            ["items"] = lines.Select(x => new Dictionary<string, object?> { ["itemId"] = x.Item.Id, ["offeredVnd"] = x.Amount?.ToString(CultureInfo.InvariantCulture) }).ToArray(),
            ["expiresAt"] = expiresAt.ToString("o", CultureInfo.InvariantCulture)
        };
        Busy = true;
        cancel.Focus();
        foreach (var line in lines) { line.Box.ReadOnly = true; line.UseCap.Enabled = false; }
        expiry.Enabled = false;
        using var busy = Ui.Busy(submit, "Đang gửi…");
        notice.Show("Đang gửi báo giá…", Tone.Info);
        Arrange();
        try
        {
            // Same key while the prices and deadline are unchanged: a retry cannot create a second version.
            var result = await api.CommandAsync("quote_trade_in", input, api.PendingCommands.For("quote_trade_in", input));
            api.PendingCommands.Succeeded("quote_trade_in", input);
            Version = Kit.Int(result, "version");
            NeedsOwner = TradeCase.Flag(result, "requiresOwnerApproval");
            completed = true;
            Busy = false;
            if (!IsDisposed) { DialogResult = DialogResult.OK; Close(); }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            var unknown = ex is HttpRequestException or OperationCanceledException;
            notice.Show(unknown
                ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Bấm gửi lại với cùng giá và hạn vẫn an toàn: máy chủ nhận ra yêu cầu cũ và không tạo thêm phiên bản."
                : Ui.Error(ex) + " Giá đang nhập được giữ.", unknown ? Tone.Warn : Tone.Bad);
        }
        finally
        {
            Busy = false;
            if (!IsDisposed && !completed)
            {
                foreach (var line in lines) { line.Box.ReadOnly = false; line.UseCap.Enabled = true; }
                expiry.Enabled = true;
                submit.Enabled = true;
                submit.Focus();
                Arrange();
            }
        }
    }
    private void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (completed) return;
        if (Busy)
        {
            if (MessageBox.Show(this, "Báo giá đang gửi. Đóng cửa sổ không hủy yêu cầu tại máy chủ; xem lại hồ sơ sau khi đóng.\n\nĐóng cửa sổ này?", "Đang gửi báo giá", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
        }
        else if (dirty && MessageBox.Show(this, "Bỏ báo giá đang nhập?", "Chưa gửi báo giá", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
    }
    private void ArrangeRows()
    {
        if (rows.Width < 100) return;
        var width = rows.ClientSize.Width;
        var pad = this.S(16);
        var amount = this.S(190);
        var middle = this.S(180);
        var text = Math.Max(this.S(120), width - pad * 2 - amount - middle - this.S(24));
        var y = -rows.VerticalScroll.Value + this.S(4);
        foreach (var name in rows.Controls.OfType<Label>().Where(x => x.Tag is Line).ToList())
        {
            var line = (Line)name.Tag!;
            name.SetBounds(pad, y + this.S(8), text, this.S(24));
            line.Found.SetBounds(pad, y + this.S(34), text, this.S(20));
            line.Cap.SetBounds(pad + text + this.S(12), y + this.S(10), middle, this.S(20));
            var link = Kit.Fit(line.UseCap);
            line.UseCap.SetBounds(pad + text + this.S(12), y + this.S(36), link.Width, this.S(30));
            line.Frame.SetBounds(width - pad - amount, y + this.S(6), amount, this.S(40));
            line.Status.SetBounds(width - pad - amount, y + this.S(50), amount, this.S(20));
            y += this.S(84);
        }
    }
    private void Arrange()
    {
        if (arranging || IsDisposed || submit is null || ClientSize.Width < 100) return;
        arranging = true;
        try
        {
            var pad = this.S(24);
            var width = ClientSize.Width - pad * 2;
            var y = this.S(14);
            var head = (int)(width * .5f);
            title.SetBounds(pad - this.S(3), y, head, this.S(34));
            who.SetBounds(pad, y + this.S(36), head, this.S(24));
            identity.SetBounds(pad, y + this.S(60), head, this.S(20));
            steps.SetBounds(pad + head, y + this.S(16), width - head, this.S(54));
            y += this.S(92);
            var bottom = ClientSize.Height - this.S(16);
            var submitSize = Kit.Fit(submit);
            var cancelSize = Kit.Fit(cancel);
            submit.SetBounds(ClientSize.Width - pad - submitSize.Width, bottom - submitSize.Height, submitSize.Width, submitSize.Height);
            cancel.SetBounds(submit.Left - this.S(8) - cancelSize.Width, bottom - submitSize.Height, cancelSize.Width, submitSize.Height);
            bottom -= submitSize.Height + this.S(12);
            var noticeHeight = notice.Measure(width);
            notice.SetBounds(pad, bottom - noticeHeight, width, noticeHeight);
            bottom -= noticeHeight + this.S(12);
            // Deadline on the left, the total on the right, just above the message.
            var strip = this.S(62);
            expiryCaption.SetBounds(pad, bottom - strip, this.S(150), this.S(24));
            expiry.SetBounds(pad, bottom - strip + this.S(26), Math.Min(expiry.PreferredWidth, width / 2), this.S(36));
            var totalWidth = Math.Min(this.S(320), width / 3);
            totalCaption.SetBounds(pad + width - totalWidth, bottom - strip, totalWidth, this.S(20));
            totalCaption.TextAlign = total.TextAlign = ContentAlignment.MiddleRight;
            total.SetBounds(pad + width - totalWidth, bottom - strip + this.S(20), totalWidth, this.S(42));
            expiryText.SetBounds(expiry.Right + this.S(12), bottom - strip + this.S(24), Math.Max(this.S(60), pad + width - totalWidth - expiry.Right - this.S(24)), this.S(40));
            bottom -= strip + this.S(12);
            itemsCard.SetBounds(pad, y, width, Math.Max(this.S(120), bottom - y));
            rows.SetBounds(this.S(2), this.S(48), itemsCard.Width - this.S(4), Math.Max(this.S(40), itemsCard.Height - this.S(54)));
            rows.AutoScrollMinSize = new Size(0, lines.Count * this.S(84) + this.S(8));
            ArrangeRows();
        }
        finally { arranging = false; }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter)) { _ = SubmitAsync(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
