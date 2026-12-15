using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>One product across the periods on screen (same order as the period list): quantity and line value.</summary>
internal sealed record ProductLine(string Id, string Name, decimal[] Quantity, decimal[] Amount)
{
    internal decimal[] Of(bool money) => money ? Amount : Quantity;
    internal decimal Total(bool money) => (money ? Amount : Quantity).Sum();
}

internal static class ProductLook
{
    // Checked as one categorical set with the dataviz validator on the white surface: the store's rose first, then blue,
    // teal, amber, violet. Amber is under 3:1 against white, so every value is also written in the table and the hover note.
    internal static readonly Color[] Series = [ColorTranslator.FromHtml("#B23F66"), ColorTranslator.FromHtml("#257DE0"), ColorTranslator.FromHtml("#00A383"), ColorTranslator.FromHtml("#E39A00"), ColorTranslator.FromHtml("#7A5AE0")];
    /// <summary>A product picked in the table outside the five on the chart.</summary>
    internal static readonly Color Extra = ColorTranslator.FromHtml("#4E5A6B");
    /// <summary>Strongest tint of a table cell (the largest value on screen); smaller values fade towards white.</summary>
    internal static readonly Color Heat = ColorTranslator.FromHtml("#EBC3D1");
    internal static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    internal static readonly Font Name = new("Segoe UI Semibold", 14f), Figure = new("Segoe UI Semibold", 20f);
    internal static string Count(decimal value) => value.ToString("N0", Vi);
    internal static string Money(decimal value) => value.ToString("N0", Vi) + " ₫";
    /// <summary>Short form for axes and narrow cells: 180 tr, 1,25 tỷ.</summary>
    internal static string Short(decimal value, bool money)
    {
        if (!money) return Count(value);
        var size = Math.Abs(value);
        return size >= 1_000_000_000 ? (value / 1_000_000_000).ToString("0.##", Vi) + " tỷ" : size >= 100_000_000 ? (value / 1_000_000).ToString("0", Vi) + " tr" : size >= 1_000_000 ? (value / 1_000_000).ToString("0.#", Vi) + " tr" : size >= 1000 ? (value / 1000).ToString("0.#", Vi) + " nghìn" : value.ToString("0", Vi);
    }
    /// <summary>Two or three significant figures for the twelve narrow month cells: 1,2 tỷ, 60 tr. The hover note keeps the exact value.</summary>
    internal static string Tight(decimal value)
    {
        var size = Math.Abs(value);
        return size >= 1_000_000_000 ? (value / 1_000_000_000).ToString(size >= 10_000_000_000 ? "0" : "0.#", Vi) + " tỷ" : size >= 10_000_000 ? (value / 1_000_000).ToString("0", Vi) + " tr" : size >= 1_000_000 ? (value / 1_000_000).ToString("0.#", Vi) + " tr" : (value / 1_000_000).ToString("0.##", Vi) + " tr";
    }
    internal static string Period(DateTime start, string grain) => grain switch { "year" => start.Year.ToString(CultureInfo.InvariantCulture), "month" => "T" + start.Month, _ => "Quý " + ((start.Month - 1) / 3 + 1) };
    internal static string LongPeriod(DateTime start, string grain) => grain switch { "year" => "năm " + start.Year, "month" => $"tháng {start.Month}/{start.Year}", _ => $"quý {(start.Month - 1) / 3 + 1}/{start.Year}" };
    internal static DateTime Next(DateTime start, string grain) => grain switch { "year" => start.AddYears(1), "month" => start.AddMonths(1), _ => start.AddMonths(3) };
}

/// <summary>
/// "Theo sản phẩm" in Thống kê hóa đơn: which products sell, in which period, and how much of the total they make.
/// Reads the same invoice statistics as the other tabs (grouped by product), so its numbers match them and the export.
/// </summary>
internal sealed class ProductStatsPanel : PageView
{
    private readonly Action<InvoiceQuery> drillDown;
    private readonly StepButton previous = new(false, "Năm trước") { Name = "productPrevYear" }, next = new(true, "Năm sau") { Name = "productNextYear" };
    private readonly Label yearText = new() { Name = "productYear", AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = Kit.Section, ForeColor = Ui.Ink, BackColor = Ui.Paper, UseMnemonic = false };
    private readonly SegmentTabs grain = Segments("productGrain", "Nhóm kỳ", ("month", "Tháng"), ("quarter", "Quý"), ("year", "Năm"));
    private readonly SegmentTabs measure = Segments("productMeasure", "Xếp hạng theo", ("amount", "Doanh thu"), ("quantity", "Số lượng"));
    private readonly SegmentTabs top = Segments("productTop", "Số sản phẩm trong bảng", ("5", "Top 5"), ("10", "Top 10"), ("all", "Tất cả"));
    private readonly CheckBox net = new() { Name = "productNet", Text = "Trừ hàng trả", AutoSize = true, Font = Kit.Body, ForeColor = Ui.Ink, BackColor = Ui.Paper, AccessibleName = "Trừ hàng trả lại theo chứng từ giảm", Cursor = Cursors.Hand };
    private readonly Label scope = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly ProductHeadline headline = new() { Name = "productHeadline" };
    private readonly Card tableCard = new() { Name = "productTableCard", Title = "Xếp hạng sản phẩm", BodyInset = 1 }, chartCard = new() { Name = "productChartCard", Title = "Top 5 theo kỳ", BodyInset = 8 };
    private readonly ProductRankGrid table = new();
    private readonly ProductBars chart = new();
    private readonly int thisYear = DateTime.UtcNow.AddHours(7).Year;
    private int year;
    private List<DateTime> periods = [];
    private List<ProductLine> lines = [];
    private decimal beforeQuantity, beforeAmount; private bool hasBefore;
    private ReportRequest? loaded;
    private string? picked;
    private bool arranging, focusing;
    internal IReadOnlyList<ProductLine> Lines => lines;
    internal string Grain => grain.Selected;
    internal string? Picked => picked;

    internal ProductStatsPanel(ApiClient api, Action<InvoiceQuery> drillDown) : base(api)
    {
        this.drillDown = drillDown; year = thisYear; Name = "productStats"; Dock = DockStyle.Fill; BackColor = Ui.Paper;
        HorizontalScroll.Maximum = 0; HorizontalScroll.Enabled = false; HorizontalScroll.Visible = false; AutoScroll = true;
        grain.Select("quarter", false);
        Status.AutoSize = false; Status.AutoEllipsis = true; Status.Padding = Padding.Empty; Status.Font = Kit.Small; Status.BackColor = Ui.Paper; Status.TextAlign = ContentAlignment.MiddleLeft;
        tableCard.SetBody(table); chartCard.SetBody(chart);
        if (api.Actor?.Role == "order_staff") scope.Text = "Chỉ hóa đơn do tôi phụ trách";
        scope.BackColor = Ui.Paper;
        Controls.AddRange([previous, yearText, next, grain, measure, top, net, scope, headline, tableCard, chartCard, Status]);
        previous.Click += async (_, _) => { if (year > 2020) { year--; await RefreshAsync(); } };
        next.Click += async (_, _) => { if (year < thisYear) { year++; await RefreshAsync(); } };
        grain.Changed += async _ => await RefreshAsync();
        net.CheckedChanged += async (_, _) => { if (!focusing) await RefreshAsync(); };
        measure.Changed += _ => Render();
        top.Changed += _ => Render();
        table.ProductSelected += id => { picked = id; Draw(); };
        chart.SeriesSelected += id => { picked = id; if (id is null) table.Unselect(); else table.Pick(id); Draw(); };
        table.Opened += Drill; chart.Activated += Drill;
        UpdateYear();
    }
    private static SegmentTabs Segments(string name, string label, params (string Key, string Text)[] items)
    {
        var tabs = new SegmentTabs { Name = name, AccessibleName = label, BackColor = Ui.Paper };
        foreach (var (key, text) in items) tabs.Add(key, text);
        return tabs;
    }
    private bool Money => measure.Selected != "quantity";
    private void UpdateYear()
    {
        yearText.Text = grain.Selected == "year" ? $"{year - 2}–{year}" : "Năm " + year; yearText.AccessibleName = "Kỳ đang xem: " + yearText.Text;
        previous.Enabled = year > 2020; next.Enabled = year < thisYear;
    }
    private ReportRequest Request() => new()
    {
        GroupBy = "product", ProductLevel = "model", Granularity = grain.Selected, Metric = net.Checked ? "net" : "issued",
        Query = new InvoiceQuery { FromInclusive = $"{(grain.Selected == "year" ? year - 2 : year)}-01-01", ToExclusive = $"{year + 1}-01-01" }
    };
    public override Task RefreshAsync()
    {
        Deactivate(); UpdateYear(); Rearrange();
        var request = Request();
        // Month and quarter views compare with the whole previous year; the year view already has it as a column.
        var compare = grain.Selected == "year" ? null : request with { Granularity = "year", Query = new InvoiceQuery { FromInclusive = $"{year - 1}-01-01", ToExclusive = $"{year}-01-01" } };
        return LoadLatestAsync(async token =>
        {
            var current = Api.PostAsync<InvoiceStatisticsResult>("api/admin/reports/invoices", request, token);
            var before = compare is null ? Task.FromResult<InvoiceStatisticsResult?>(null) : Api.PostAsync<InvoiceStatisticsResult?>("api/admin/reports/invoices", compare, token);
            await Task.WhenAll((Task)current, before);
            return (Now: await current, Before: await before);
        }, data => Apply(request, data.Now, data.Before));
    }
    private static DateTime Start(string period) => DateTime.ParseExact(period, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static decimal Amount(string value) => decimal.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount) ? amount : 0;
    private void Apply(ReportRequest request, InvoiceStatisticsResult now, InvoiceStatisticsResult? before)
    {
        loaded = request;
        periods = now.Rows.Select(x => Start(x.Period)).Distinct().Order().ToList();
        var index = periods.Select((value, i) => (value, i)).ToDictionary(x => x.value, x => x.i);
        lines = now.Rows.Where(x => x.DimensionId is not null).GroupBy(x => x.DimensionId!).Select(group =>
        {
            var quantity = new decimal[periods.Count]; var amount = new decimal[periods.Count];
            foreach (var row in group) { var i = index[Start(row.Period)]; quantity[i] += row.Quantity; amount[i] += Amount(row.TotalVnd); }
            return new ProductLine(group.Key, group.First().DimensionName, quantity, amount);
        }).Where(x => x.Quantity.Any(v => v != 0) || x.Amount.Any(v => v != 0)).ToList();
        if (before is not null) { hasBefore = true; beforeQuantity = before.Rows.Sum(x => (decimal)x.Quantity); beforeAmount = before.Rows.Sum(x => Amount(x.TotalVnd)); }
        else if (periods.Count >= 2) { hasBefore = true; beforeQuantity = lines.Sum(x => x.Quantity[^2]); beforeAmount = lines.Sum(x => x.Amount[^2]); }
        else hasBefore = false;
        if (picked is not null && lines.All(x => x.Id != picked)) picked = null;
        Render();
        Status.ForeColor = Ui.Muted;
        Status.Text = $"Đọc lúc {Ui.VietDate(now.ReadAt)} · {lines.Count} sản phẩm có hóa đơn trong {yearText.Text.ToLowerInvariant()}" + (net.Checked ? " · đã trừ hàng trả theo ngày chứng từ giảm" : "");
    }
    private List<ProductLine> Ranked() => lines.OrderByDescending(x => x.Total(Money)).ThenByDescending(x => x.Total(!Money)).ThenBy(x => x.Name, StringComparer.Create(ProductLook.Vi, true)).ToList();
    private Dictionary<string, Color> Colors(List<ProductLine> ranked)
    {
        // A colour belongs to the product, in rank order; a product picked below the top five gets the extra colour.
        var colors = ranked.Take(ProductLook.Series.Length).Select((x, i) => (x.Id, Color: ProductLook.Series[i])).ToDictionary(x => x.Id, x => x.Color);
        if (picked is not null && !colors.ContainsKey(picked)) colors[picked] = ProductLook.Extra;
        return colors;
    }
    private void Render()
    {
        if (loaded is null) return;
        var ranked = Ranked(); var count = top.Selected == "all" ? ranked.Count : int.Parse(top.Selected, CultureInfo.InvariantCulture); var shown = ranked.Take(count).ToList();
        var labels = periods.Select(x => ProductLook.Period(x, grain.Selected)).ToArray();
        table.Fill(shown, ranked, labels, Money, Colors(ranked), grain.Selected == "month", picked);
        tableCard.Note = $"{yearText.Text} · {(Money ? "đơn vị ₫" : "đơn vị sản phẩm")}";
        Headline(ranked, count);
        Draw(); Rearrange();
    }
    /// <summary>Redraws the chart for the current pick without reloading or refilling the table.</summary>
    private void Draw()
    {
        if (loaded is null) return;
        var ranked = Ranked(); var colors = Colors(ranked);
        var series = ranked.Take(ProductLook.Series.Length).ToList();
        if (picked is not null && series.All(x => x.Id != picked) && ranked.FirstOrDefault(x => x.Id == picked) is { } extra) series.Add(extra);
        chart.SetData(periods.Select(x => ProductLook.Period(x, grain.Selected)).ToArray(), periods.Select(x => ProductLook.LongPeriod(x, grain.Selected)).ToArray(), series.Select(x => (x, colors[x.Id])), Money, picked);
        var unit = grain.Selected switch { "month" => "tháng", "year" => "năm", _ => "quý" };
        chartCard.Title = $"Top {Math.Min(ProductLook.Series.Length, ranked.Count)} theo {unit}";
        chartCard.Note = picked is null ? "Bấm cột hoặc tên để làm nổi một sản phẩm" : "Bấm đúp cột để mở hóa đơn";
        table.Recolor(colors);
    }
    private void Headline(List<ProductLine> ranked, int count)
    {
        // The year view ranks the whole range; its figures and comparison are for the last year on screen.
        var last = grain.Selected == "year" && periods.Count > 0 ? periods.Count - 1 : -1;
        decimal Sum(bool money) => last >= 0 ? lines.Sum(x => x.Of(money)[last]) : lines.Sum(x => x.Total(money));
        var amount = Sum(true); var quantity = Sum(false);
        (string, Color?) Delta(decimal value, decimal before)
        {
            if (!hasBefore) return ("", null);
            if (before == 0) return value == 0 ? ($"Năm {year - 1} cũng chưa có", null) : ($"Năm {year - 1} chưa có hóa đơn", null);
            var change = (value - before) / Math.Abs(before) * 100;
            return Math.Abs(change) < 0.05m ? ($"Bằng năm {year - 1}", null) : ($"{(change > 0 ? "▲" : "▼")} {Math.Abs(change).ToString("0.#", ProductLook.Vi)}% so với {year - 1}", change > 0 ? Ui.Success : Ui.Danger);
        }
        var (amountDelta, amountTone) = Delta(amount, beforeAmount); var (quantityDelta, quantityTone) = Delta(quantity, beforeQuantity);
        var grand = ranked.Sum(x => x.Total(Money)); var share = grand == 0 ? 0 : ranked.Take(count).Sum(x => x.Total(Money)) / grand * 100;
        var what = Money ? "doanh thu" : "số lượng";
        var cells = new List<ProductHeadline.Cell>
        {
            new("Doanh thu năm " + year, ProductLook.Money(amount), amountDelta, amountTone),
            new("Số lượng bán năm " + year, ProductLook.Count(quantity) + " sản phẩm", quantityDelta, quantityTone),
            count < ranked.Count ? new ProductHeadline.Cell($"Top {count} chiếm", share.ToString("0.#", ProductLook.Vi) + "%", $"{what} của {ranked.Count} sản phẩm") : new ProductHeadline.Cell("Sản phẩm có bán", ProductLook.Count(ranked.Count), "trong " + yearText.Text.ToLowerInvariant())
        };
        if (ranked.FirstOrDefault() is { } leader)
        {
            var values = leader.Of(Money); var peak = Array.IndexOf(values, values.Max());
            cells.Add(new("Bán chạy nhất · theo " + what, leader.Name, $"{ProductLook.Count(leader.Total(false))} sản phẩm · mạnh nhất {ProductLook.LongPeriod(periods[peak], grain.Selected)}", null, ProductLook.Series[0], true));
        }
        else cells.Add(new("Bán chạy nhất", "—", "Chưa có hóa đơn có sản phẩm"));
        headline.Set(cells);
    }
    private void Rearrange() { if (IsHandleCreated) PerformLayout(); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (arranging || Width < 80 || Height < 80) return; arranging = true;
        try { for (var pass = 0; pass < 3; pass++) { var before = ClientSize.Width; Arrange(); if (ClientSize.Width == before) break; } } finally { arranging = false; }
        // The new minimum size is set inside this layout pass, after the base pass already sized the scroll range from the old
        // content (the quarter view is ~60 px over the window, the month view ~500 px): size it again or the page stops short.
        if (DisplayRectangle.Height < AutoScrollMinSize.Height) AdjustFormScrollbars(true);
    }
    private void Arrange()
    {
        var pad = this.S(16); var gap = this.S(12); var width = ClientSize.Width - pad * 2; var line = this.S(36);
        var y = this.S(12) + AutoScrollPosition.Y; var x = pad;
        void Place(Control control, int w, int h, int after)
        {
            if (x > pad && x + w > pad + width) { x = pad; y += line + this.S(8); }
            control.SetBounds(x, y + (line - h) / 2, w, h); x += w + after;
        }
        Place(previous, line, line, 0); Place(yearText, this.S(grain.Selected == "year" ? 116 : 96), line, 0); Place(next, line, line, gap + this.S(4));
        Place(grain, grain.PreferredWidth, line, gap); Place(measure, measure.PreferredWidth, line, gap); Place(top, top.PreferredWidth, line, gap);
        Place(net, net.GetPreferredSize(Size.Empty).Width, this.S(28), gap);
        scope.Visible = scope.Text.Length > 0; if (scope.Visible) Place(scope, TextRenderer.MeasureText(scope.Text, scope.Font).Width + this.S(8), this.S(24), 0);
        y += line + gap;
        var head = headline.HeightFor(width); headline.SetBounds(pad, y, width, head); y += head + gap;
        var footer = this.S(24); var room = ClientSize.Height - (y - AutoScrollPosition.Y) - footer - pad - gap;
        var wide = this.Logical(width) >= 1040 && periods.Count <= 4;
        if (wide)
        {
            var height = Math.Max(Math.Max(this.S(380), room), Math.Min(this.S(56) + table.ContentHeight, this.S(600))); var left = (int)(width * .57);
            tableCard.SetBounds(pad, y, left, height); chartCard.SetBounds(pad + left + gap, y, width - left - gap, height); y += height + gap;
        }
        else
        {
            var tableHeight = Math.Max(this.S(200), this.S(56) + table.ContentHeight); tableCard.SetBounds(pad, y, width, tableHeight); y += tableHeight + gap;
            var chartHeight = Math.Max(this.S(360), Math.Min(this.S(460), room - tableHeight - gap)); chartCard.SetBounds(pad, y, width, chartHeight); y += chartHeight + gap;
        }
        Status.SetBounds(pad, y, width, footer); y += footer + pad;
        var content = y - AutoScrollPosition.Y; var wanted = new Size(0, content > ClientSize.Height ? content : 0);
        if (AutoScrollMinSize != wanted) AutoScrollMinSize = wanted;
    }
    /// <summary>Opened from the best sellers of 18: that product picked, in the year the report ended, ranked as 18 ranks it
    /// (quantity after returns), and shown in the table even when it is below the top five.</summary>
    internal async Task FocusProductAsync(string productId, int forYear)
    {
        year = Math.Clamp(forYear, 2020, thisYear); measure.Select("quantity", false); focusing = true; try { net.Checked = true; } finally { focusing = false; }
        picked = productId; await RefreshAsync();
        if (picked is null) { Status.Text = $"Sản phẩm này chưa có hóa đơn trong năm {year}."; Status.ForeColor = Ui.Muted; return; }
        var rank = Ranked().FindIndex(x => x.Id == picked); var count = top.Selected == "all" ? int.MaxValue : int.Parse(top.Selected, CultureInfo.InvariantCulture);
        if (rank >= count) { top.Select(rank < 10 ? "10" : "all", false); Render(); }
        table.Pick(picked);
    }
    internal void OpenSelected() => Drill(picked ?? table.SelectedId ?? "", table.SelectedPeriod);
    private void Drill(string id, int period)
    {
        if (loaded is null || periods.Count == 0 || !Guid.TryParse(id, out var product)) { Status.Text = "Chọn một sản phẩm trong bảng hoặc biểu đồ để mở hóa đơn."; Status.ForeColor = Ui.Muted; return; }
        var start = period >= 0 && period < periods.Count ? periods[period] : periods[0]; var end = ProductLook.Next(period >= 0 && period < periods.Count ? periods[period] : periods[^1], grain.Selected);
        FilterNode filter = new InvoiceProductFilter(product, "contains");
        // Order staff see only their own invoices here, so the list opened from a cell keeps that scope too.
        if (Api.Actor is { Role: "order_staff" } me) filter = new InvoiceGroupFilter("AND", [new InvoiceRuleFilter("responsibleStaffId", "=", JsonSerializer.SerializeToElement(me.Id)), filter]);
        var lower = new DateTimeOffset(start, TimeSpan.FromHours(7)); var upper = new DateTimeOffset(end, TimeSpan.FromHours(7));
        drillDown(new InvoiceQuery { Filter = filter, FromInclusive = lower.ToString("yyyy-MM-ddTHH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture), ToExclusive = upper.ToString("yyyy-MM-ddTHH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture) });
    }
    internal async Task ExportAsync(Button button)
    {
        if (loaded is not { } request) return; using var busy = Ui.Busy(button, "Đang xuất…");
        await ExportFlow.RunAsync(FindForm()!, Api, new ExportRequest { Kind = "report", Formats = ["xlsx", "pdf"], Query = request.Query, GroupBy = "product", Granularity = request.Granularity, Metric = request.Metric, ProductLevel = "model" }, $"Theo sản phẩm · {yearText.Text} · mọi sản phẩm có hóa đơn trong kỳ, không chỉ Top {top.Selected}.");
    }
    internal void ShowInfo() => Ui.ShowInformation(FindForm(), "Thống kê theo sản phẩm",
        "Số liệu lấy từ hóa đơn đã phát hành, theo ngày hóa đơn (giờ Việt Nam). Doanh thu là giá trị dòng sản phẩm sau giảm giá, chưa gồm phí giao hàng; số lượng là số sản phẩm trên các dòng đó." +
        (net.Checked ? "\n\nĐang trừ hàng trả: chứng từ giảm trừ vào kỳ của ngày lập chứng từ, nên một kỳ có thể âm." : "\n\nChưa trừ hàng trả. Chọn Trừ hàng trả để tính sau chứng từ giảm.") +
        $"\n\nBảng xếp hạng theo {(Money ? "doanh thu" : "số lượng")} của cả kỳ đang xem. Biểu đồ vẽ 5 sản phẩm đầu bảng; chọn một sản phẩm khác trong bảng để thêm nó vào biểu đồ. Bấm đúp một ô hoặc một cột để mở các hóa đơn có sản phẩm đó trong kỳ." +
        (Api.Actor?.Role == "order_staff" ? "\n\nChỉ tính hóa đơn do bạn phụ trách." : "\n\nTính mọi hóa đơn của cửa hàng."));
}

/// <summary>Four headline figures in one band; a narrow page puts them two by two.</summary>
internal sealed class ProductHeadline : Control
{
    internal sealed record Cell(string Caption, string Value, string Sub = "", Color? SubColor = null, Color? Swatch = null, bool IsName = false);
    private List<Cell> cells = [];
    internal IReadOnlyList<Cell> Cells => cells;
    internal ProductHeadline()
    {
        DoubleBuffered = true; ResizeRedraw = true; AccessibleRole = AccessibleRole.Grouping; AccessibleName = "Tóm tắt thống kê sản phẩm"; TabStop = false;
        SetStyle(ControlStyles.Selectable, false);
    }
    internal void Set(IEnumerable<Cell> values)
    {
        cells = values.ToList(); AccessibleDescription = string.Join(". ", cells.Select(c => $"{c.Caption}: {c.Value}" + (c.Sub.Length > 0 ? ", " + c.Sub : ""))); Invalidate();
    }
    private int Columns(int width) => this.Logical(width) < 760 ? 2 : Math.Max(1, cells.Count);
    internal int HeightFor(int width) => this.S(88) * (int)Math.Ceiling(Math.Max(1, cells.Count) / (double)Columns(width));
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10))) { using var fill = new SolidBrush(Ui.Surface); using var edge = new Pen(Ui.Line); g.FillPath(fill, path); g.DrawPath(edge, path); }
        if (cells.Count == 0) return;
        var columns = Columns(Width); var rows = (int)Math.Ceiling(cells.Count / (double)columns); var w = Width / columns; var h = Height / rows;
        using var rule = new Pen(Ui.Line);
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i]; var col = i % columns; var row = i / columns; var x = col * w; var y = row * h;
            if (col > 0) g.DrawLine(rule, x, y + this.S(16), x, y + h - this.S(16));
            if (row > 0 && col == 0) g.DrawLine(rule, this.S(16), y, Width - this.S(16), y);
            var left = x + this.S(20); var inner = Math.Max(1, w - this.S(34)); var valueLeft = left;
            Kit.Draw(g, cell.Caption, Kit.Small, new Rectangle(left, y + this.S(10), inner, this.S(20)), Ui.Muted);
            if (cell.Swatch is { } swatch)
            {
                using var brush = new SolidBrush(swatch); using var mark = FieldPaint.Shape(new Rectangle(left, y + this.S(39), this.S(11), this.S(11)), this.S(3)); g.FillPath(brush, mark); valueLeft += this.S(18);
            }
            Kit.Draw(g, cell.Value, cell.IsName ? ProductLook.Name : ProductLook.Figure, new Rectangle(valueLeft, y + this.S(28), Math.Max(1, inner - (valueLeft - left)), this.S(34)), Ui.Ink);
            if (cell.Sub.Length > 0) Kit.Draw(g, cell.Sub, Kit.Small, new Rectangle(left, y + this.S(60), inner, this.S(20)), cell.SubColor ?? Ui.Muted);
        }
    }
}

/// <summary>Small square button with a chevron, for stepping the year.</summary>
internal sealed class StepButton : Control
{
    private readonly bool forward; private bool hover;
    internal StepButton(bool forward, string name)
    {
        this.forward = forward; AccessibleName = name; AccessibleRole = AccessibleRole.PushButton; TabStop = true; Cursor = Cursors.Hand; DoubleBuffered = true; ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick, true);
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Space or Keys.Enter && Enabled) { e.Handled = true; OnClick(EventArgs.Empty); return; } base.OnKeyDown(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
        var face = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(face, this.S(8)))
        {
            using var fill = new SolidBrush(hover && Enabled ? Motion.Blend(Ui.Surface, Ui.Primary, .07) : Ui.Surface); using var edge = new Pen(Focused && ShowFocusCues ? Ui.Focus : Ui.Line, Focused && ShowFocusCues ? 2f : 1f);
            g.FillPath(fill, path); g.DrawPath(edge, path);
        }
        var color = Enabled ? Ui.Ink : Motion.Blend(Ui.Muted, Ui.Surface, .55); var cx = Width / 2f; var cy = Height / 2f; var a = this.S(4.5f);
        using var pen = new Pen(color, 2f * DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        var tip = forward ? cx + a / 2 : cx - a / 2; var back = forward ? tip - a : tip + a;
        g.DrawLines(pen, [new PointF(back, cy - a), new PointF(tip, cy), new PointF(back, cy + a)]);
    }
}

/// <summary>Products by period: each cell is tinted by its value so the strong periods stand out before reading a number.</summary>
internal sealed class ProductRankGrid : DataGridView
{
    private sealed record Footer(string Label, decimal[] Values, decimal Total);
    private bool money, compact, filling; private string[] labels = []; private Dictionary<string, Color> colors = []; private decimal heatMax, totalMax, grand; private int hover = -1;
    private string empty = "Đang tải…";
    internal event Action<string?>? ProductSelected; internal event Action<string, int>? Opened;
    internal string? SelectedId => CurrentRow is { Index: >= 0, Tag: ProductLine line } ? line.Id : null;
    /// <summary>The period column the keyboard is on, or -1 for the name and total.</summary>
    internal int SelectedPeriod => CurrentCell is { ColumnIndex: var column } && Columns[column].Name.StartsWith('p') ? int.Parse(Columns[column].Name[1..], CultureInfo.InvariantCulture) : -1;
    internal int ContentHeight => ColumnHeadersHeight + Rows.Cast<DataGridViewRow>().Sum(x => x.Height) + (Rows.Count == 0 ? this.S(120) : 0);
    internal ProductRankGrid()
    {
        Name = "productRanking"; AccessibleName = "Bảng xếp hạng sản phẩm theo kỳ"; DoubleBuffered = true; ReadOnly = true; MultiSelect = false; SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = AllowUserToResizeColumns = AllowUserToOrderColumns = false;
        RowHeadersVisible = false; BackgroundColor = Ui.Surface; BorderStyle = BorderStyle.None; CellBorderStyle = DataGridViewCellBorderStyle.None; ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None; EnableHeadersVisualStyles = false;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; ColumnHeadersHeight = this.S(40); AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; StandardTab = true; ShowCellToolTips = true; Font = Kit.Body; ScrollBars = ScrollBars.Vertical;
        DefaultCellStyle = new() { BackColor = Ui.Surface, ForeColor = Ui.Ink, SelectionBackColor = Ui.Soft, SelectionForeColor = Ui.Ink };
        ColumnHeadersDefaultCellStyle = new() { BackColor = Ui.Surface, ForeColor = Ui.Muted, SelectionBackColor = Ui.Surface, SelectionForeColor = Ui.Muted, Font = Kit.SmallStrong };
    }
    private void Add(string name, string header, float weight, int minimum)
    {
        var column = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, MinimumWidth = this.S(minimum), SortMode = DataGridViewColumnSortMode.NotSortable };
        column.DefaultCellStyle.Alignment = name is "rank" ? DataGridViewContentAlignment.MiddleCenter : name is "name" ? DataGridViewContentAlignment.MiddleLeft : DataGridViewContentAlignment.MiddleRight;
        Columns.Add(column);
    }
    private string Figure(decimal value, bool exact = false) => money && !exact ? compact ? ProductLook.Tight(value) : ProductLook.Short(value, true) : ProductLook.Count(value);
    internal void Fill(IReadOnlyList<ProductLine> shown, IReadOnlyList<ProductLine> all, string[] periodLabels, bool isMoney, Dictionary<string, Color> palette, bool narrowCells, string? select)
    {
        filling = true; SuspendLayout();
        try
        {
            labels = periodLabels; money = isMoney; compact = narrowCells; colors = palette; hover = -1;
            Rows.Clear(); Columns.Clear();
            Add("rank", "#", 4, 40); Add("name", "Sản phẩm", compact ? 30 : 36, compact ? 210 : 190);
            for (var i = 0; i < labels.Length; i++) Add("p" + i, labels[i], compact ? 7 : 11, compact ? 46 : 64);
            Add("total", "Tổng", compact ? 13 : 19, money ? 118 : 72);
            heatMax = shown.SelectMany(x => x.Of(money)).Select(Math.Abs).DefaultIfEmpty(0).Max(); totalMax = shown.Select(x => Math.Abs(x.Total(money))).DefaultIfEmpty(0).Max(); grand = all.Sum(x => x.Total(money));
            for (var r = 0; r < shown.Count; r++)
            {
                var line = shown[r]; var values = line.Of(money);
                var cells = new object[Columns.Count]; cells[0] = (r + 1).ToString(CultureInfo.InvariantCulture); cells[1] = line.Name; for (var i = 0; i < labels.Length; i++) cells[2 + i] = Figure(values[i]); cells[^1] = Figure(line.Total(money), true);
                var index = Rows.Add(cells); Rows[index].Tag = line; Rows[index].Height = this.S(50);
            }
            void Total(string label, IEnumerable<ProductLine> set)
            {
                var values = Enumerable.Range(0, labels.Length).Select(i => set.Sum(x => x.Of(money)[i])).ToArray(); var sum = values.Sum();
                var cells = new object[Columns.Count]; cells[0] = ""; cells[1] = label; for (var i = 0; i < labels.Length; i++) cells[2 + i] = Figure(values[i]); cells[^1] = Figure(sum, true);
                var index = Rows.Add(cells); Rows[index].Tag = new Footer(label, values, sum); Rows[index].Height = this.S(38);
            }
            if (shown.Count > 0)
            {
                if (shown.Count < all.Count) { Total($"Tổng Top {shown.Count}", shown); Total($"Tất cả {all.Count} sản phẩm", all); }
                else Total($"Tổng {all.Count} sản phẩm", all);
            }
            empty = "Chưa có hóa đơn có sản phẩm trong kỳ này.";
            if (select is null || !Pick(select)) { ClearSelection(); CurrentCell = null; }
        }
        finally { ResumeLayout(); filling = false; }
        Invalidate();
    }
    internal void Recolor(Dictionary<string, Color> palette) { colors = palette; Invalidate(); }
    internal bool Pick(string id)
    {
        foreach (DataGridViewRow row in Rows)
            if (row.Tag is ProductLine line && line.Id == id)
            {
                if (CurrentRow?.Index != row.Index) { var keep = filling; filling = true; try { CurrentCell = row.Cells[CurrentCell?.ColumnIndex is int c and >= 0 ? c : 1]; } finally { filling = keep; } }
                return true;
            }
        if (!filling) Unselect();
        return false;
    }
    internal void Unselect() { var keep = filling; filling = true; try { ClearSelection(); CurrentCell = null; } finally { filling = keep; } Invalidate(); }
    protected override void OnCurrentCellChanged(EventArgs e)
    {
        base.OnCurrentCellChanged(e); if (filling || IsDisposed || Disposing) return;
        // A total row is not a product: the pick stays off rather than pointing at a sum.
        ProductSelected?.Invoke(SelectedId);
    }
    private void Open() { if (SelectedId is { } id) Opened?.Invoke(id, SelectedPeriod); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter && SelectedId is not null) { e.Handled = e.SuppressKeyPress = true; Open(); return; } base.OnKeyDown(e); }
    protected override bool ProcessDialogKey(Keys keyData) { if (keyData == Keys.Enter && SelectedId is not null) { Open(); return true; } return base.ProcessDialogKey(keyData); }
    protected override void OnCellDoubleClick(DataGridViewCellEventArgs e) { base.OnCellDoubleClick(e); if (e.RowIndex >= 0 && Rows[e.RowIndex].Tag is ProductLine) Open(); }
    protected override void OnCellMouseEnter(DataGridViewCellEventArgs e) { base.OnCellMouseEnter(e); if (e.RowIndex == hover) return; var old = hover; hover = e.RowIndex; if (old >= 0 && old < Rows.Count) InvalidateRow(old); if (hover >= 0 && hover < Rows.Count) InvalidateRow(hover); Cursor = hover >= 0 && hover < Rows.Count && Rows[hover].Tag is ProductLine ? Cursors.Hand : Cursors.Default; }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); var old = hover; hover = -1; if (old >= 0 && old < Rows.Count) InvalidateRow(old); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // Every row on screen: let the page scroll instead of swallowing the wheel.
        if (Rows.Count == 0 || DisplayedRowCount(false) >= Rows.Count) return;
        base.OnMouseWheel(e);
    }
    protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e)
    {
        base.OnCellToolTipTextNeeded(e); if (e.RowIndex < 0 || e.ColumnIndex < 0) return; var name = Columns[e.ColumnIndex].Name; var tag = Rows[e.RowIndex].Tag;
        decimal? value = null;
        if (name.StartsWith('p')) { var i = int.Parse(name[1..], CultureInfo.InvariantCulture); if (tag is ProductLine line) value = line.Of(money)[i]; else if (tag is Footer sum) value = sum.Values[i]; }
        else if (name == "total") { if (tag is ProductLine line) value = line.Total(money); else if (tag is Footer sum) value = sum.Total; }
        if (value is { } exact) e.ToolTipText = (tag is ProductLine product ? product.Name : (tag as Footer)?.Label) + " · " + Columns[e.ColumnIndex].HeaderText + ": " + (money ? ProductLook.Money(exact) : ProductLook.Count(exact) + " sản phẩm");
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Rows.Count == 0) Kit.Draw(e.Graphics, empty, Kit.Body, new Rectangle(0, ColumnHeadersHeight, Width, Math.Max(this.S(60), Height - ColumnHeadersHeight)), Ui.Muted, TextFormatFlags.HorizontalCenter);
    }
    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e); if (e.Handled) return; var g = e.Graphics!; var b = e.CellBounds;
        if (e.RowIndex < 0)
        {
            using (var white = new SolidBrush(Ui.Surface)) g.FillRectangle(white, b); using (var rule = new Pen(Ui.Line)) g.DrawLine(rule, b.Left, b.Bottom - 1, b.Right, b.Bottom - 1);
            if (e.ColumnIndex >= 0) { var column = Columns[e.ColumnIndex]; Kit.Draw(g, column.HeaderText, Kit.SmallStrong, Rectangle.FromLTRB(b.Left + this.S(column.Name == "name" ? 12 : 8), b.Top, b.Right - this.S(10), b.Bottom), Ui.Muted, Align(column.Name)); }
            e.Handled = true; return;
        }
        if (e.ColumnIndex < 0) return;
        var row = Rows[e.RowIndex]; var name = Columns[e.ColumnIndex].Name; var product = row.Tag as ProductLine; var footer = row.Tag as Footer; var selected = product is not null && row.Selected;
        var back = footer is not null ? Ui.Paper : selected ? Ui.Soft : e.RowIndex == hover && product is not null ? Motion.Blend(Ui.Surface, Ui.Paper, .8) : Ui.Surface;
        using (var fill = new SolidBrush(back)) g.FillRectangle(fill, b);
        if (footer is not null && e.RowIndex > 0 && Rows[e.RowIndex - 1].Tag is ProductLine) { using var strong = new Pen(Ui.ControlBorder); g.DrawLine(strong, b.Left, b.Top, b.Right, b.Top); }
        else { using var rule = new Pen(Ui.Line); g.DrawLine(rule, b.Left, b.Bottom - 1, b.Right, b.Bottom - 1); }
        var area = Rectangle.FromLTRB(b.Left + this.S(name == "name" ? 12 : 8), b.Top, b.Right - this.S(10), b.Bottom - 1);
        var strongFont = footer is not null ? Kit.Strong : Kit.Body;
        switch (name)
        {
            case "rank":
                if (product is not null) Kit.Draw(g, e.FormattedValue?.ToString() ?? "", e.RowIndex < 3 ? Kit.Strong : Kit.Body, Rectangle.FromLTRB(b.Left + this.S(2), b.Top, b.Right, b.Bottom - 1), e.RowIndex < 3 ? Ui.Ink : Ui.Muted, TextFormatFlags.HorizontalCenter);
                if (selected) { using var marker = new SolidBrush(colors.TryGetValue(product!.Id, out var own) ? own : Ui.Primary); g.FillRectangle(marker, b.Left, b.Top, this.S(3), b.Height - 1); }
                break;
            case "name":
                if (product is null) { Kit.Draw(g, footer?.Label ?? "", Kit.Strong, area, Ui.Ink); break; }
                var left = area.Left;
                if (colors.TryGetValue(product.Id, out var swatch)) { g.SmoothingMode = SmoothingMode.AntiAlias; using var brush = new SolidBrush(swatch); using var mark = FieldPaint.Shape(new Rectangle(left, b.Top + this.S(11), this.S(10), this.S(10)), this.S(3)); g.FillPath(brush, mark); g.SmoothingMode = SmoothingMode.Default; }
                left += this.S(18);
                var share = grand == 0 ? 0 : product.Total(money) / grand * 100;
                var sub = money ? $"{share.ToString("0.#", ProductLook.Vi)}% doanh thu · {ProductLook.Count(product.Total(false))} sản phẩm" : $"{share.ToString("0.#", ProductLook.Vi)}% số lượng · doanh thu {ProductLook.Short(product.Total(true), true)}";
                Kit.Draw(g, product.Name, Kit.Strong, new Rectangle(left, b.Top + this.S(5), Math.Max(1, area.Right - left), this.S(22)), Ui.Ink);
                Kit.Draw(g, sub, Kit.Small, new Rectangle(left, b.Top + this.S(26), Math.Max(1, area.Right - left), this.S(19)), Ui.Muted);
                break;
            case "total":
                {
                    var total = product?.Total(money) ?? footer!.Total; var text = e.FormattedValue?.ToString() ?? "";
                    if (product is null) { Kit.Draw(g, text, Kit.Strong, area, Ui.Ink, TextFormatFlags.Right); break; }
                    Kit.Draw(g, text, Kit.Strong, new Rectangle(area.Left, b.Top + this.S(6), area.Width, this.S(24)), Ui.Ink, TextFormatFlags.Right);
                    // How far this product is from the leader, under the number.
                    var full = Math.Max(1, area.Width - this.S(8)); var length = totalMax == 0 ? 0 : (int)(full * (float)(Math.Abs(total) / totalMax));
                    using var track = new SolidBrush(Ui.Paper); using var bar = new SolidBrush(colors.TryGetValue(product.Id, out var tone) ? tone : Motion.Blend(Ui.Primary, Ui.Surface, .45));
                    var y = b.Top + this.S(33); g.FillRectangle(track, area.Right - full, y, full, this.S(4)); g.FillRectangle(bar, area.Right - length, y, length, this.S(4));
                    break;
                }
            default:
                {
                    var i = int.Parse(name[1..], CultureInfo.InvariantCulture); var value = product?.Of(money)[i] ?? footer!.Values[i];
                    if (product is not null && value != 0 && heatMax > 0)
                    {
                        var level = (double)Math.Min(1, Math.Abs(value) / heatMax); var tint = Motion.Blend(Ui.Surface, ProductLook.Heat, .16 + .84 * level);
                        g.SmoothingMode = SmoothingMode.AntiAlias; using var brush = new SolidBrush(selected ? Motion.Blend(tint, Ui.Soft, .25) : tint); using var tile = FieldPaint.Shape(Rectangle.FromLTRB(b.Left + this.S(4), b.Top + this.S(6), b.Right - this.S(4), b.Bottom - this.S(7)), this.S(6)); g.FillPath(brush, tile); g.SmoothingMode = SmoothingMode.Default;
                    }
                    if (value == 0) Kit.Draw(g, "–", Kit.Body, area, Motion.Blend(Ui.Muted, Ui.Surface, .3), TextFormatFlags.Right);
                    else Kit.Draw(g, e.FormattedValue?.ToString() ?? "", strongFont, area, value < 0 ? Ui.Danger : Ui.Ink, TextFormatFlags.Right);
                    break;
                }
        }
        if (Focused && ShowFocusCues && CurrentCell is { } current && current.RowIndex == e.RowIndex && current.ColumnIndex == e.ColumnIndex)
        {
            using var focus = new Pen(Ui.Focus, 2f * DeviceDpi / 96f); g.DrawRectangle(focus, Rectangle.FromLTRB(b.Left + 2, b.Top + 3, b.Right - 3, b.Bottom - 4));
        }
        e.Handled = true;
    }
    private static TextFormatFlags Align(string column) => column == "rank" ? TextFormatFlags.HorizontalCenter : column == "name" ? TextFormatFlags.Left : TextFormatFlags.Right;
}

/// <summary>Grouped columns: one group per period, one column per product. Hover or the keyboard shows the exact figures.</summary>
internal sealed class ProductBars : Control
{
    private string[] labels = [], names = [];
    private List<(ProductLine Line, Color Color)> series = [];
    private bool money, keyboard; private string? highlight; private int period, slot; private (int Period, int Slot) hover = (-1, -1);
    private readonly List<(RectangleF Area, int Period, int Slot)> targets = []; private readonly List<(Rectangle Area, int Slot)> legend = []; private readonly Dictionary<(int, int), RectangleF> marks = [];
    internal event Action<string?>? SeriesSelected; internal event Action<string, int>? Activated;
    internal IReadOnlyList<(ProductLine Line, Color Color)> Series => series;
    internal string? Highlighted => highlight;
    internal ProductBars()
    {
        Name = "productChart"; AccessibleName = "Biểu đồ sản phẩm theo kỳ"; AccessibleRole = AccessibleRole.Chart; TabStop = true; BackColor = Ui.Surface; DoubleBuffered = true; ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    internal void SetData(string[] periodLabels, string[] periodNames, IEnumerable<(ProductLine, Color)> values, bool isMoney, string? picked)
    {
        labels = periodLabels; names = periodNames; series = values.ToList(); money = isMoney; highlight = series.Any(x => x.Line.Id == picked) ? picked : null;
        period = Math.Clamp(period, 0, Math.Max(0, labels.Length - 1)); slot = highlight is null ? Math.Clamp(slot, 0, Math.Max(0, series.Count - 1)) : series.FindIndex(x => x.Line.Id == highlight);
        hover = (-1, -1); Describe(); Invalidate();
    }
    private void Describe()
    {
        if (series.Count == 0 || labels.Length == 0) { AccessibleDescription = "Chưa có dữ liệu."; return; }
        var line = series[slot].Line; AccessibleDescription = $"{line.Name}, {names[period]}: {ProductLook.Count(line.Quantity[period])} sản phẩm, {ProductLook.Money(line.Amount[period])}. Mũi tên trái phải đổi kỳ, lên xuống đổi sản phẩm, Enter mở hóa đơn.";
    }
    private static (decimal Step, decimal Low, decimal High) Ticks(decimal low, decimal high, bool whole)
    {
        if (high - low <= 0) return (1, 0, 1);
        var raw = (double)(high - low) / 4; var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw))); var residual = raw / magnitude;
        var nice = residual <= 1 ? 1 : residual <= 2 ? 2 : residual <= 2.5 ? 2.5 : residual <= 5 ? 5 : 10;
        var step = (decimal)(nice * magnitude); if (whole) step = Math.Max(1, Math.Ceiling(step));
        return (step, Math.Floor(low / step) * step, Math.Ceiling(high / step) * step);
    }
    private static GraphicsPath Column(RectangleF r, float radius, bool up)
    {
        // Rounded only at the data end; the end on the baseline stays square.
        var path = new GraphicsPath(); radius = Math.Max(0, Math.Min(radius, Math.Min(r.Width / 2, r.Height)));
        if (radius < 1) { path.AddRectangle(r); return path; }
        var d = radius * 2;
        if (up) { path.AddLine(r.Left, r.Bottom, r.Left, r.Top + radius); path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90); path.AddLine(r.Right, r.Top + radius, r.Right, r.Bottom); }
        else { path.AddLine(r.Right, r.Top, r.Right, r.Bottom - radius); path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); path.AddLine(r.Left, r.Bottom - radius, r.Left, r.Top); }
        path.CloseFigure(); return path;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); targets.Clear(); legend.Clear(); marks.Clear();
        if (series.Count == 0 || labels.Length == 0) { Kit.Draw(g, "Chưa có hóa đơn có sản phẩm trong kỳ này.", Kit.Body, ClientRectangle, Ui.Muted, TextFormatFlags.HorizontalCenter); return; }
        // Legend first: its rows decide where the plot ends.
        var row = this.S(24); var items = new List<(Rectangle Area, int Slot)>(); var lx = this.S(8); var lines = 1;
        for (var s = 0; s < series.Count; s++)
        {
            var w = this.S(18) + TextRenderer.MeasureText(g, series[s].Line.Name, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width + this.S(14);
            if (lx > this.S(8) && lx + w > Width - this.S(8)) { lx = this.S(8); lines++; }
            items.Add((new Rectangle(lx, lines - 1, Math.Min(w, Width - this.S(16)), row), s)); lx += w;
        }
        var legendTop = Height - lines * row - this.S(4);
        foreach (var (area, s) in items) legend.Add((new Rectangle(area.Left, legendTop + area.Top * row, area.Width, row), s));
        var values = series.SelectMany(x => x.Line.Of(money)).ToList(); var (step, low, high) = Ticks(Math.Min(0, values.Min()), Math.Max(0, values.Max()), !money);
        var ticks = new List<decimal>(); for (var v = low; v <= high + step / 2; v += step) ticks.Add(v);
        var axis = ticks.Max(v => TextRenderer.MeasureText(g, ProductLook.Short(v, money), Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width) + this.S(10);
        var plot = Rectangle.FromLTRB(this.S(8) + axis, this.S(22), Width - this.S(12), Math.Max(this.S(60), legendTop - this.S(36)));
        float Y(decimal v) => plot.Bottom - (float)((v - low) / (high - low) * plot.Height);
        using (var grid = new Pen(Motion.Blend(Ui.Line, Ui.Surface, .3))) using (var baseline = new Pen(Ui.ControlBorder))
            foreach (var v in ticks)
            {
                var y = Y(v); g.DrawLine(v == 0 ? baseline : grid, plot.Left, y, plot.Right, y);
                Kit.Draw(g, ProductLook.Short(v, money), Kit.Small, new Rectangle(0, (int)y - this.S(10), plot.Left - this.S(8), this.S(20)), Ui.Muted, TextFormatFlags.Right);
            }
        var group = plot.Width / (float)labels.Length; var gap = Math.Max(1, this.S(2)); var count = series.Count;
        var barWidth = Math.Max(this.S(3), Math.Min(this.S(26), (group * .74f - gap * (count - 1)) / count)); var cluster = barWidth * count + gap * (count - 1);
        (int Period, int Slot) tip = hover.Period >= 0 ? hover : Focused && keyboard ? (period, slot) : (-1, -1);
        for (var p = 0; p < labels.Length; p++)
        {
            var gx = plot.Left + group * p; var start = gx + (group - cluster) / 2;
            if (tip.Period == p) { using var band = new SolidBrush(Motion.Blend(Ui.Surface, Ui.Paper, .85)); g.FillRectangle(band, gx + this.S(3), plot.Top, group - this.S(6), plot.Height); }
            for (var s = 0; s < count; s++)
            {
                var (line, color) = series[s]; var v = line.Of(money)[p]; var x = start + s * (barWidth + gap);
                var top = Y(Math.Max(v, 0)); var bottom = Y(Math.Min(v, 0)); var mark = new RectangleF(x, top, barWidth, Math.Max(0, bottom - top)); marks[(p, s)] = mark;
                var faded = highlight is not null && line.Id != highlight;
                if (mark.Height >= 1) { g.SmoothingMode = SmoothingMode.AntiAlias; using var brush = new SolidBrush(faded ? Motion.Blend(color, Ui.Surface, .68) : color); using var path = Column(mark, this.S(4), v >= 0); g.FillPath(brush, path); g.SmoothingMode = SmoothingMode.Default; }
                targets.Add((new RectangleF(x - gap / 2f, plot.Top, barWidth + gap, plot.Height), p, s));
                // Values are written only for the product in focus: a number on every column would bury the shape.
                if (line.Id == highlight && v != 0) { var label = ProductLook.Short(v, money); var ly = v >= 0 ? (int)top - this.S(20) : (int)bottom + this.S(2); Kit.Draw(g, label, Kit.SmallStrong, new Rectangle((int)(x + barWidth / 2) - this.S(50), ly, this.S(100), this.S(18)), Ui.Ink, TextFormatFlags.HorizontalCenter); }
            }
            Kit.Draw(g, labels[p], tip.Period == p ? Kit.SmallStrong : Kit.Small, new Rectangle((int)gx, plot.Bottom + this.S(8), (int)group, this.S(20)), tip.Period == p ? Ui.Ink : Ui.Muted, TextFormatFlags.HorizontalCenter);
        }
        if (Focused && keyboard && marks.TryGetValue((period, slot), out var focused))
        {
            using var ring = new Pen(Ui.Focus, 2f * DeviceDpi / 96f); var r = RectangleF.Inflate(focused, this.S(2), this.S(2)); if (r.Height < this.S(6)) r = new RectangleF(r.Left, plot.Bottom - this.S(6), r.Width, this.S(6));
            g.DrawRectangle(ring, r.Left, r.Top, r.Width, r.Height);
        }
        foreach (var (area, s) in legend)
        {
            var (line, color) = series[s]; var strong = line.Id == highlight; var faded = highlight is not null && !strong;
            g.SmoothingMode = SmoothingMode.AntiAlias; using (var brush = new SolidBrush(faded ? Motion.Blend(color, Ui.Surface, .68) : color)) using (var swatch = FieldPaint.Shape(new Rectangle(area.Left, area.Top + (row - this.S(10)) / 2, this.S(10), this.S(10)), this.S(3))) g.FillPath(brush, swatch); g.SmoothingMode = SmoothingMode.Default;
            Kit.Draw(g, line.Name, strong ? Kit.SmallStrong : Kit.Small, new Rectangle(area.Left + this.S(16), area.Top, Math.Max(1, area.Width - this.S(16)), row), faded ? Ui.Muted : Ui.Ink);
        }
        if (tip.Period >= 0 && tip.Slot < count && marks.TryGetValue(tip, out var at)) Tip(g, tip.Period, tip.Slot, at);
    }
    private void Tip(Graphics g, int p, int s, RectangleF bar)
    {
        var (line, color) = series[s]; var head = line.Name; var when = char.ToUpper(names[p][0], ProductLook.Vi) + names[p][1..];
        var detail = $"{ProductLook.Count(line.Quantity[p])} sản phẩm · {ProductLook.Money(line.Amount[p])}";
        int Measure(string text, Font font) => TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix).Width;
        var w = Math.Min(Width - this.S(8), Math.Max(Measure(head, Kit.Strong), Math.Max(Measure(when, Kit.Small), Measure(detail, Kit.Body))) + this.S(30)); var h = this.S(72);
        var x = bar.Right + this.S(10); if (x + w > Width - this.S(4)) x = bar.Left - this.S(10) - w; x = Math.Clamp(x, this.S(4), Math.Max(this.S(4), Width - w - this.S(4)));
        var y = Math.Clamp(bar.Top - this.S(12), this.S(4), Math.Max(this.S(4), Height - h - this.S(4)));
        var box = new Rectangle((int)x, (int)y, w, h); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shade = FieldPaint.Shape(new Rectangle(box.Left + this.S(1), box.Top + this.S(3), box.Width, box.Height), this.S(8))) using (var soft = new SolidBrush(Color.FromArgb(26, 0, 0, 0))) g.FillPath(soft, shade);
        using (var face = FieldPaint.Shape(box, this.S(8))) { using var fill = new SolidBrush(Ui.Surface); using var edge = new Pen(Ui.Line); g.FillPath(fill, face); g.DrawPath(edge, face); }
        using (var strip = new SolidBrush(color)) using (var path = FieldPaint.Shape(new Rectangle(box.Left + this.S(8), box.Top + this.S(12), this.S(4), box.Height - this.S(24)), this.S(2))) g.FillPath(strip, path);
        g.SmoothingMode = SmoothingMode.Default;
        var left = box.Left + this.S(20); var inner = box.Width - this.S(28);
        Kit.Draw(g, head, Kit.Strong, new Rectangle(left, box.Top + this.S(8), inner, this.S(22)), Ui.Ink);
        Kit.Draw(g, when, Kit.Small, new Rectangle(left, box.Top + this.S(29), inner, this.S(18)), Ui.Muted);
        Kit.Draw(g, detail, Kit.Body, new Rectangle(left, box.Top + this.S(47), inner, this.S(20)), Ui.Ink);
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); keyboard = false; Invalidate(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.Enter or Keys.Space || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (series.Count == 0 || labels.Length == 0) { base.OnKeyDown(e); return; }
        var before = slot;
        switch (e.KeyCode)
        {
            case Keys.Left: period--; break;
            case Keys.Right: period++; break;
            case Keys.Home: period = 0; break;
            case Keys.End: period = labels.Length - 1; break;
            case Keys.Up: slot--; break;
            case Keys.Down: slot++; break;
            case Keys.Enter or Keys.Space: e.Handled = true; Activated?.Invoke(series[slot].Line.Id, period); return;
            default: base.OnKeyDown(e); return;
        }
        e.Handled = true; keyboard = true; period = Math.Clamp(period, 0, labels.Length - 1); slot = Math.Clamp(slot, 0, series.Count - 1);
        if (e.KeyCode is Keys.Up or Keys.Down && slot != before) SeriesSelected?.Invoke(series[slot].Line.Id);
        Describe(); Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e); var hit = targets.FirstOrDefault(x => x.Area.Contains(e.Location)); var next = hit.Area.Width > 0 ? (hit.Period, hit.Slot) : (-1, -1);
        Cursor = next.Item1 >= 0 || legend.Any(x => x.Area.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
        if (next != hover) { hover = next; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hover.Period >= 0) { hover = (-1, -1); Invalidate(); } }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus(); keyboard = false;
        var hit = targets.FirstOrDefault(x => x.Area.Contains(e.Location));
        if (hit.Area.Width > 0) { period = hit.Period; slot = hit.Slot; SeriesSelected?.Invoke(series[slot].Line.Id); }
        else if (legend.FirstOrDefault(x => x.Area.Contains(e.Location)) is { Area.Width: > 0 } item)
        {
            // The legend entry of the product in focus takes the focus off again.
            var id = series[item.Slot].Line.Id; if (id == highlight) SeriesSelected?.Invoke(null); else { slot = item.Slot; SeriesSelected?.Invoke(id); }
        }
        Describe(); Invalidate();
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e); var hit = targets.FirstOrDefault(x => x.Area.Contains(e.Location));
        if (hit.Area.Width > 0 && hit.Slot < series.Count) Activated?.Invoke(series[hit.Slot].Line.Id, hit.Period);
    }
}
