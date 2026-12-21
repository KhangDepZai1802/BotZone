using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Báo cáo hoạt động (18). One report at a time, each on its own board: stock now, margin, best sellers, promotions, trade-ins
/// and Care. Stock is a snapshot, so it has no period; the other reports read the period chosen here. The detail table keeps
/// every column the API returns for the role, for checking a figure against its rows.
/// </summary>
internal sealed class OperationalReportsView : WorkspacePage
{
    private static readonly (string Key, string Label, string Brief, string Title)[] All =
    [
        ("inventory", "Tồn kho", "Tồn kho", "Tồn kho"), ("margin", "Lãi gộp", "Lãi gộp", "Lãi gộp hàng bán"), ("top_products", "Sản phẩm bán chạy", "Bán chạy", "Sản phẩm bán chạy"),
        ("promotions", "Hiệu quả khuyến mãi", "Khuyến mãi", "Hiệu quả khuyến mãi"), ("trade_in", "Thu cũ", "Thu cũ", "Thu cũ / cấp số dư"), ("warranty", "Bảo hành", "Bảo hành", "Bảo hành mở rộng (Care)"),
    ];
    private readonly Actor actor;
    private readonly SegmentTabs kinds = new() { Name = "reportKinds", AccessibleName = "Loại báo cáo", BackColor = Ui.Paper };
    private readonly SegmentTabs view = new() { Name = "reportView", AccessibleName = "Cách xem", BackColor = Ui.Paper };
    // The same choice on the period line, for a page too narrow to hold it beside the title.
    private readonly SegmentTabs viewInline = new() { Name = "reportViewInline", AccessibleName = "Cách xem", BackColor = Ui.Paper, Visible = false };
    private bool viewInlined;
    private readonly DateTimePicker from = new BzDateTimePicker { Name = "reportFrom", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Value = new DateTime(2024, 1, 1), AccessibleName = "Từ ngày" };
    private readonly DateTimePicker to = new BzDateTimePicker { Name = "reportTo", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Value = new DateTime(2026, 12, 31), AccessibleName = "Đến ngày" };
    private readonly Control fromFrame, toFrame;
    private readonly Label periodCaption = Kit.Text("Kỳ", Kit.SmallStrong, Ui.Muted), dash = Kit.Text("–", Kit.Body, Ui.Muted);
    private readonly Notice snapshot = new("snapshotNote");
    private readonly SearchField search = new("reportSearch", "Tìm sản phẩm, mã, trạng thái…");
    private readonly DataGridView grid = Ui.Grid();
    private readonly BindingSource binding = new();
    private readonly Panel body = new() { Name = "reportBody", BackColor = Ui.Paper };
    private readonly EmptyPanel empty = new("reportEmpty");
    private readonly Dictionary<string, ReportBoard> boards = [];
    private readonly Dictionary<string, HashSet<string>> columnsByReport = [];
    private readonly System.Windows.Forms.Timer debounce = new() { Interval = 350 };
    private readonly Action<string, int>? openProductPeriods;
    private readonly Func<string, string, Task>? openRecord;
    private string reportInfo = "Chưa tải báo cáo.";
    private ReportData? loaded;
    internal ReportData? Loaded => loaded;
    internal ReportBoard? Board => loaded is null ? null : boards.GetValueOrDefault(loaded.Kind);

    public OperationalReportsView(ApiClient api, Actor actor, Action<string, int>? openProductPeriods = null, Func<string, string, Task>? openRecord = null) : base(api, "Báo cáo hoạt động")
    {
        this.actor = actor; this.openProductPeriods = openProductPeriods; this.openRecord = openRecord;
        foreach (var item in All.Where(x => Allowed(actor.Role, x.Key))) { var tab = kinds.Add(item.Key, item.Label); tab.Spoken = item.Title; }
        kinds.Visible = kinds.Items.Count > 1;
        foreach (var strip in new[] { view, viewInline }) { strip.Add("board", "Trực quan"); strip.Add("table", "Bảng chi tiết"); }
        fromFrame = Ui.FrameInput(from); toFrame = Ui.FrameInput(to); fromFrame.Dock = toFrame.Dock = DockStyle.None; fromFrame.MinimumSize = toFrame.MinimumSize = Size.Empty; dash.AutoEllipsis = false; dash.TextAlign = ContentAlignment.MiddleCenter;
        search.Box.TextChanged += (_, _) => { Deactivate(); debounce.Stop(); debounce.Start(); }; search.Submitted += async () => { debounce.Stop(); await RefreshAsync(); };
        debounce.Tick += async (_, _) => { debounce.Stop(); await RefreshAsync(); };
        AddAction(view);
        AddAction(new FixedHost(search, 300, 38, share: .2f) { Name = "reportSearchHost" });
        AddAction(Ui.MenuButton("Thao tác", ("Cột hiển thị", async () => await ChooseColumnsAsync()), ("Thông tin báo cáo", () => Ui.ShowInformation(FindForm(), "Thông tin báo cáo", reportInfo))));
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        grid.AutoGenerateColumns = true; grid.DataSource = binding; grid.Name = "reportTable"; grid.Visible = false;
        grid.CellFormatting += (_, e) => { if (e.Value is string text && grid.Columns[e.ColumnIndex].DataPropertyName.EndsWith("vnd", StringComparison.OrdinalIgnoreCase)) { e.Value = Ui.Money(text); e.FormattingApplied = true; } };
        body.Controls.Add(grid); body.Controls.Add(empty);
        Controls.AddRange([kinds, periodCaption, fromFrame, dash, toFrame, snapshot, viewInline, body]);
        kinds.Changed += async _ => { Present(); await RefreshAsync(); };
        view.Changed += key => { viewInline.Select(key, false); Present(); }; viewInline.Changed += key => { view.Select(key, false); Present(); };
        foreach (var date in new[] { from, to }) date.ValueChanged += (_, _) => { if (!PeriodReport) return; Deactivate(); debounce.Stop(); debounce.Start(); };
        VisibleChanged += (_, _) => { if (!Visible) debounce.Stop(); };
        snapshot.Show("Tồn hiện tại, không theo ngày", Tone.Info); Present();
    }
    private static bool Allowed(string role, string kind) => role == "owner" || role == "warehouse_staff" && kind == "inventory" || role == "order_staff" && kind == "promotions";
    private string Kind => kinds.Selected;
    /// <summary>Stock is the shop as it is now: a period would not change it, so the page offers none (F18).</summary>
    internal bool PeriodReport => Kind is not ("inventory" or "");
    internal IReadOnlyList<string> ReportKinds => kinds.Items.Select(x => x.Key).ToList();
    internal async Task SelectReportAsync(string value)
    {
        if (kinds.Items.All(x => x.Key != value)) throw new InvalidOperationException("Vai trò không có báo cáo đã chọn.");
        if (Kind == value) { await RefreshAsync(); return; }
        kinds.Select(value, false); Present(); await RefreshAsync();
    }
    private ReportBoard BoardFor(string kind)
    {
        if (boards.TryGetValue(kind, out var board)) return board;
        board = kind switch
        {
            "inventory" => new StockBoard(), "margin" => new MarginBoard(), "top_products" => new BestSellerBoard(openProductPeriods), "promotions" => new PromotionBoard(),
            "trade_in" => new TradeInBoard(openRecord), _ => new CareBoard()
        };
        boards[kind] = board; board.Visible = false; body.Controls.Add(board); return board;
    }
    /// <summary>Puts the right controls on screen for the report and view chosen, before and after a load.</summary>
    private void Present()
    {
        var table = view.Selected == "table"; var current = loaded is not null && loaded.Kind == Kind ? loaded : null; var nothing = current is { Rows.Count: 0 };
        foreach (var pair in boards) pair.Value.Visible = !table && !nothing && pair.Key == Kind && current is not null;
        grid.Visible = table && !nothing && current is not null; empty.Visible = nothing;
        if (nothing) empty.Set(PeriodReport ? "Không có dữ liệu trong kỳ" : "Không có tồn phù hợp", search.Box.TextLength > 0 ? "Không có dòng nào khớp từ khóa. Xóa từ khóa để xem cả báo cáo." : PeriodReport ? "Đổi kỳ để xem các tháng có phát sinh." : "Chưa có lô nào trong kho.", search.Box.TextLength > 0 ? "Xóa từ khóa" : "", () => search.Box.Clear());
        Subtitle = Definition(Kind);
        foreach (var control in new Control[] { periodCaption, fromFrame, dash, toFrame }) control.Visible = PeriodReport;
        snapshot.Visible = !PeriodReport && Kind.Length > 0;
        Rearrange();
    }
    public override Task RefreshAsync()
    {
        Deactivate();
        if (Kind.Length == 0) { Status.Text = "Vai trò hiện tại không có báo cáo nghiệp vụ này."; return Task.CompletedTask; }
        if (PeriodReport && from.Value.Date > to.Value.Date) { Status.Text = "Ngày kết thúc phải bằng hoặc sau ngày bắt đầu."; Status.ForeColor = Ui.Danger; to.Focus(); return Task.CompletedTask; }
        var kind = Kind; var first = from.Value.Date; var last = to.Value.Date;
        // The stock read takes no period; the API still asks for one, so it gets the default window and the page shows none.
        var url = $"api/admin/reports/operations?kind={Uri.EscapeDataString(kind)}" + (PeriodReport ? $"&from={first:yyyy-MM-dd}&to={last.AddDays(1):yyyy-MM-dd}" : "") + $"&q={Uri.EscapeDataString(search.Box.Text.Trim())}";
        return LoadLatestAsync(token => Api.GetAsync<JsonElement>(url, token), data => Apply(kind, data, first, last));
    }
    private void Apply(string kind, JsonElement data, DateTime first, DateTime last)
    {
        var rows = Ui.Rows(data); var readAt = DateTimeOffset.TryParse(Ui.Text(data, "readAt"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : (DateTimeOffset?)null;
        loaded = new ReportData(kind, rows, readAt, actor.Role == "owner", first, last);
        var position = binding.Position; var previous = binding.DataSource as System.Data.DataTable; binding.DataSource = Ui.Table(rows); previous?.Dispose(); if (position >= 0 && position < rows.Count) binding.Position = position;
        FormatTable(kind);
        if (rows.Count > 0) BoardFor(kind).Show(loaded);
        snapshot.Show("Tồn hiện tại, không theo ngày" + (readAt is { } moment ? " · đọc lúc " + Kit.Moment(moment) : ""), Tone.Info);
        var period = PeriodReport ? $"Kỳ {first:dd/MM/yyyy} – {last:dd/MM/yyyy} (giờ Việt Nam)." : "Ảnh chụp tồn tại lúc đọc; đổi ngày không làm đổi số tồn.";
        reportInfo = $"{Definition(kind)}\n\n{period}\n{rows.Count:N0} dòng · Dữ liệu đọc lúc {(readAt is { } r ? Ui.VietDate(r) : "—")}.\nPhạm vi theo quyền tài khoản. Tối đa 10.000 dòng trong một lần tải.";
        Status.ForeColor = Ui.Muted; Status.Text = rows.Count == 0 ? "" : $"{rows.Count:N0} dòng · đọc lúc {(readAt is { } s ? Kit.Moment(s) : "—")}" + (rows.Count >= 10000 ? " · đã chạm giới hạn 10.000 dòng" : "");
        Present();
    }
    private void FormatTable(string kind)
    {
        var visible = columnsByReport.GetValueOrDefault(kind); var core = CoreColumns(kind).ToHashSet();
        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.HeaderText = Labels.GetValueOrDefault(column.Name, RecordPresentation.Label(column.Name)); column.MinimumWidth = 110; column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            column.FillWeight = column.Name is "name" or "product_name" ? 35 : 18; column.Visible = visible?.Contains(column.Name) ?? core.Contains(column.Name);
            if (column.Name is "available" or "reserved" or "quarantine" or "net_quantity" or "sold_quantity" or "returned_quantity" or "consumed" or "released" or "item_count") column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        if (grid.Columns["product_name"] is { } productName) { productName.MinimumWidth = (int)Math.Round(240 * DeviceDpi / 96f); productName.DefaultCellStyle.WrapMode = DataGridViewTriState.True; }
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells;
    }
    private async Task ChooseColumnsAsync()
    {
        if (view.Selected != "table") { view.Select("table"); Present(); }
        if (await FinancePanels.ChooseColumnsAsync(FindForm()!, grid, "Cột báo cáo", [])) columnsByReport[Kind] = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).Select(c => c.Name).ToHashSet();
    }
    protected override void Arrange(Rectangle area)
    {
        var x = area.Left; var y = area.Top; var line = this.S(40); var gap = this.S(10);
        void Place(Control control, int width, int height, int after)
        {
            if (x > area.Left && x + width > area.Right) { x = area.Left; y += line + this.S(8); }
            control.SetBounds(x, y + (line - height) / 2, width, height); x += width + after;
        }
        var caption = TextRenderer.MeasureText(periodCaption.Text, periodCaption.Font).Width + this.S(4); var date = this.S(this.Logical(area.Width) < 1100 ? 136 : 150);
        var beside = PeriodReport ? caption + date * 2 + this.S(30) : TextRenderer.MeasureText(snapshot.Text, snapshot.Font).Width + this.S(30);
        // On a narrow page the report names shorten (each still says its full name aloud) so the period stays on the same line.
        if (kinds.Visible) { Brief(false); if (kinds.PreferredWidth + this.S(18) + beside > area.Width) Brief(true); Place(kinds, Math.Min(area.Width, kinds.PreferredWidth), this.S(36), this.S(18)); }
        if (PeriodReport)
        {
            var need = caption + date * 2 + this.S(22);
            if (x > area.Left && x + need > area.Right) { x = area.Left; y += line + this.S(8); }
            Place(periodCaption, caption, this.S(24), this.S(6)); Place(fromFrame, date, line, this.S(2)); Place(dash, this.S(20), this.S(24), this.S(2)); Place(toFrame, date, line, this.S(18));
        }
        else if (snapshot.Visible) { var width = Math.Min(area.Width, TextRenderer.MeasureText(snapshot.Text, snapshot.Font).Width + this.S(30)); Place(snapshot, width, this.S(34), this.S(18)); }
        if (viewInlined) { Place(viewInline, viewInline.PreferredWidth, this.S(36), 0); viewInline.Left = Math.Max(viewInline.Left, area.Right - viewInline.Width); }
        y += line + gap;
        body.SetBounds(area.Left, y, area.Width, Math.Max(this.S(120), area.Bottom - y));
        foreach (Control child in body.Controls) child.SetBounds(0, 0, body.Width, body.Height);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        // Below this width the title, search and the view choice do not share one line: the choice moves to the period line.
        var inline = this.Logical(Width) < 900;
        if (inline != viewInlined) { viewInlined = inline; view.Visible = !inline; viewInline.Visible = inline; }
        base.OnLayout(e);
    }
    private void Brief(bool on)
    {
        foreach (var tab in kinds.Items) { var item = All.First(x => x.Key == tab.Key); var text = on ? item.Brief : item.Label; if (tab.Text != text) { tab.Text = text; tab.Describe(); } }
        kinds.PerformLayout();
    }
    private static string[] CoreColumns(string kind) => kind switch
    {
        "inventory" => ["product_name", "sku", "available", "reserved", "quarantine", "stock_value_vnd"],
        "margin" or "top_products" => ["name", "sold_quantity", "returned_quantity", "net_quantity", "product_net_vnd", "cost_vnd", "gross_margin_vnd"],
        "promotions" => ["code_normalized", "consumed", "reserved", "released", "consumed_discount_vnd"],
        "trade_in" => ["created_at", "reception_method", "state", "item_count", "issued_credit_vnd"],
        "warranty" => ["sku", "state", "created_at", "replacement_cost_vnd", "credit_note_vnd"], _ => []
    };
    private string Definition(string report) => report switch
    {
        "inventory" => actor.Role == "warehouse_staff" ? "Số hàng có thể bán, đang giữ cho đơn và chờ kiểm tra ngay lúc này. Nhân viên kho chỉ xem số lượng." : "Số hàng có thể bán, đang giữ cho đơn và chờ kiểm tra ngay lúc này; giá trị tồn theo giá vốn nhập.",
        "margin" => "Doanh thu sau chứng từ giảm trừ giá vốn sau hàng trả về tồn. Chi phí đổi máy Care trình bày riêng. Chưa trừ chi phí vận hành.",
        "top_products" => "Xếp hạng theo số bán sau khi trừ hàng trả, theo ngày hóa đơn và ngày chứng từ giảm trong kỳ.",
        "promotions" => "Lượt dùng khuyến mãi của các đơn tạo trong kỳ: đã dùng, đang giữ cho đơn chưa xong, đã trả lại.",
        "trade_in" => "Hồ sơ thu cũ tạo trong kỳ, theo bước đang đứng; số dư đã cấp và phí vận đơn thuộc hồ sơ.",
        "warranty" => "Hồ sơ Care tạo trong kỳ, theo kết quả; chi phí đổi máy và chứng từ giảm theo mã phiên bản.", _ => ""
    };
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase) { ["model_code"] = "Mẫu sản phẩm", ["received_at"] = "Nhập lúc", ["unit_cost_vnd"] = "Giá vốn đơn vị", ["stock_value_vnd"] = "Giá trị tồn", ["net_quantity"] = "Bán sau trả", ["sold_quantity"] = "Số bán", ["returned_quantity"] = "Số trả", ["product_net_vnd"] = "Doanh thu ròng", ["care_replacement_cost_vnd"] = "Chi phí đổi Care", ["code_normalized"] = "Mã ưu đãi", ["consumed"] = "Đã dùng", ["released"] = "Đã trả", ["consumed_discount_vnd"] = "Giảm giá đã dùng", ["reception_method"] = "Tiếp nhận", ["created_at"] = "Tạo lúc", ["item_count"] = "Số món", ["issued_credit_vnd"] = "Số dư đã cấp", ["freight_vnd"] = "Phí vận đơn", ["replacement_cost_vnd"] = "Chi phí thay thế", ["credit_note_vnd"] = "Chứng từ giảm", ["damage_kind"] = "Loại hư hỏng", ["sku"] = "Mã phiên bản", ["name"] = "Sản phẩm", ["product_name"] = "Sản phẩm", ["available"] = "Có thể bán", ["reserved"] = "Đang giữ", ["quarantine"] = "Chờ kiểm tra", ["cost_vnd"] = "Giá vốn", ["gross_margin_vnd"] = "Lãi gộp", ["state"] = "Trạng thái", ["customer_id"] = "Khách hàng" };
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) { if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; } return base.ProcessCmdKey(ref msg, keyData); }
    protected override void Dispose(bool disposing) { if (disposing) { debounce.Dispose(); (binding.DataSource as System.Data.DataTable)?.Dispose(); binding.Dispose(); } base.Dispose(disposing); }
}
