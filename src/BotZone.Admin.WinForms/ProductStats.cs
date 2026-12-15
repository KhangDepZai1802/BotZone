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
    /// <summary>Last year beside this year over time: a grey that reads as background to the store's rose.</summary>
    internal static readonly Color Previous = ColorTranslator.FromHtml("#A9AEB8");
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

/// <summary>What a statistics tab is about: the store over time, each staff member, or each product.</summary>
internal enum StatsSubject { Period, Staff, Product }

/// <summary>
/// One tab of Thống kê hóa đơn. "Theo thời gian" sets each month of the year beside the same month a year earlier;
/// "Theo nhân viên" and "Theo sản phẩm" rank who or what sells, by period. All three read the same invoice statistics,
/// so their totals agree with each other, with the custom report and with the export.
/// </summary>
internal sealed class ProductStatsPanel : PageView
{
    private readonly StatsSubject subject;
    private readonly Action<InvoiceQuery> drillDown;
    private readonly StepButton previous = new(false, "Năm trước"), next = new(true, "Năm sau");
    private readonly Label yearText = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = Kit.Section, ForeColor = Ui.Ink, BackColor = Ui.Paper, UseMnemonic = false };
    private readonly SegmentTabs grain, measure, top;
    private readonly CheckBox net = new() { Text = "Trừ hàng trả", AutoSize = true, Font = Kit.Body, ForeColor = Ui.Ink, BackColor = Ui.Paper, AccessibleName = "Trừ hàng trả lại theo chứng từ giảm", Cursor = Cursors.Hand };
    private readonly Label scope = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly ProductHeadline headline = new();
    private readonly Card tableCard = new() { BodyInset = 1 }, chartCard = new() { BodyInset = 8 };
    private readonly ProductRankGrid table = new();
    private readonly ProductBars chart = new();
    private readonly DateTime today = DateTime.UtcNow.AddHours(7).Date;
    private readonly int thisYear;
    private int year;
    private List<DateTime> periods = [];
    private List<ProductLine> lines = [];
    private (decimal Amount, decimal Units, decimal Invoices) totals, before;
    /// <summary>Over time, the period still running in the same days of the year before (count, amount), to set the running period against.</summary>
    private (decimal Count, decimal Amount)? runningBefore;
    private bool hasBefore, sameSpan;
    private ReportRequest? loadedRequest;
    private InvoiceStatisticsResult? result;
    private string? picked;
    private bool arranging, focusing;
    internal IReadOnlyList<ProductLine> Lines => lines;
    internal string Grain => grain.Selected;
    internal string? Picked => picked;
    internal StatsSubject Subject => subject;
    internal ReportRequest? LoadedRequest => loadedRequest;

    internal ProductStatsPanel(ApiClient api, Action<InvoiceQuery> drillDown, StatsSubject subject = StatsSubject.Product) : base(api)
    {
        this.subject = subject; this.drillDown = drillDown; thisYear = today.Year; year = thisYear;
        Name = Key + "Stats"; Dock = DockStyle.Fill; BackColor = Ui.Paper;
        previous.Name = Key + "PrevYear"; next.Name = Key + "NextYear"; yearText.Name = Key + "Year"; net.Name = Key + "Net";
        grain = Segments(Key + "Grain", "Nhóm kỳ", ("month", "Tháng"), ("quarter", "Quý"), ("year", "Năm"));
        measure = Segments(Key + "Measure", IsPeriod ? "Chỉ tiêu" : "Xếp hạng theo", ("amount", "Doanh thu"), ("quantity", IsProduct ? "Số lượng" : "Số hóa đơn"));
        top = Segments(Key + "Top", "Số sản phẩm trong bảng", ("5", "Top 5"), ("10", "Top 10"), ("all", "Tất cả"));
        // Scrolling lays the page out, so it is switched on only once the controls it places exist.
        HorizontalScroll.Maximum = 0; HorizontalScroll.Enabled = false; HorizontalScroll.Visible = false; AutoScroll = true;
        headline.Name = Key + "Headline"; tableCard.Name = Key + "TableCard"; chartCard.Name = Key + "ChartCard"; table.Name = Key + "Ranking"; chart.Name = Key + "Chart";
        headline.AccessibleName = subject switch { StatsSubject.Period => "Tóm tắt doanh thu của cửa hàng", StatsSubject.Staff => "Tóm tắt doanh số nhân viên", _ => "Tóm tắt thống kê sản phẩm" };
        tableCard.Title = subject switch { StatsSubject.Period => "Từng kỳ so với năm trước", StatsSubject.Staff => "Doanh số theo nhân viên", _ => "Xếp hạng sản phẩm" };
        table.AccessibleName = subject switch { StatsSubject.Period => "Bảng doanh thu từng kỳ của năm này và năm trước", StatsSubject.Staff => "Bảng doanh số nhân viên theo kỳ", _ => "Bảng xếp hạng sản phẩm theo kỳ" };
        chart.AccessibleName = subject switch { StatsSubject.Period => "Biểu đồ so sánh từng kỳ với năm trước", StatsSubject.Staff => "Biểu đồ doanh số nhân viên theo kỳ", _ => "Biểu đồ sản phẩm theo kỳ" };
        chart.Unit = Unit; chart.Empty = table.Empty = IsProduct ? "Chưa có hóa đơn có sản phẩm trong kỳ này." : "Chưa có hóa đơn trong kỳ này.";
        // Over time the month is the natural step (a year has twelve, set beside last year's); people and products read best by quarter.
        grain.Select(IsPeriod ? "month" : "quarter", false);
        Status.AutoSize = false; Status.AutoEllipsis = true; Status.Padding = Padding.Empty; Status.Font = Kit.Small; Status.BackColor = Ui.Paper; Status.TextAlign = ContentAlignment.MiddleLeft;
        tableCard.SetBody(table); chartCard.SetBody(chart);
        if (api.Actor?.Role == "order_staff") scope.Text = "Chỉ hóa đơn do tôi phụ trách";
        scope.BackColor = Ui.Paper;
        Controls.AddRange([previous, yearText, next, grain, measure, top, net, scope, headline, tableCard, chartCard, Status]);
        top.Visible = IsProduct;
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
    private bool IsProduct => subject == StatsSubject.Product;
    private bool IsPeriod => subject == StatsSubject.Period;
    private string Key => subject switch { StatsSubject.Period => "period", StatsSubject.Staff => "staff", _ => "product" };
    /// <summary>What the count measure counts: products sold, or invoices.</summary>
    private string Unit => IsProduct ? "sản phẩm" : "hóa đơn";
    private static SegmentTabs Segments(string name, string label, params (string Key, string Text)[] items)
    {
        var tabs = new SegmentTabs { Name = name, AccessibleName = label, BackColor = Ui.Paper };
        foreach (var (key, text) in items) tabs.Add(key, text);
        return tabs;
    }
    private bool Money => measure.Selected != "quantity";
    /// <summary>The year view shows the store's whole life so far (four years); the other views one year, or two over time.</summary>
    private int First => grain.Selected == "year" ? year - 3 : IsPeriod ? year - 1 : year;
    private string Unit2(string grainKey) => grainKey switch { "month" => "tháng", "year" => "năm", _ => "quý" };
    private void UpdateYear()
    {
        yearText.Text = grain.Selected == "year" ? $"{year - 3}–{year}" : "Năm " + year; yearText.AccessibleName = "Kỳ đang xem: " + yearText.Text;
        previous.Enabled = year > 2020; next.Enabled = year < thisYear;
    }
    private ReportRequest Request() => new()
    {
        GroupBy = Key, ProductLevel = "model", Granularity = grain.Selected, Metric = net.Checked ? "net" : "issued",
        Query = new InvoiceQuery { FromInclusive = $"{First}-01-01", ToExclusive = $"{year + 1}-01-01" }
    };
    public override Task RefreshAsync()
    {
        Deactivate(); UpdateYear(); Rearrange();
        var request = Request();
        // The year so far is set against the same days of the year before; a past year against the whole year before.
        sameSpan = year == thisYear;
        var end = sameSpan ? today.AddYears(-1).AddDays(1) : new DateTime(year, 1, 1);
        // Over time the comparison keeps the grain, so the running month can be set against the same days of last year's month.
        var compare = request with { Granularity = IsPeriod && grain.Selected != "year" ? grain.Selected : "year", Query = new InvoiceQuery { FromInclusive = $"{year - 1}-01-01", ToExclusive = end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) } };
        return LoadLatestAsync(async token =>
        {
            var current = Api.PostAsync<InvoiceStatisticsResult>("api/admin/reports/invoices", request, token);
            var earlier = Api.PostAsync<InvoiceStatisticsResult>("api/admin/reports/invoices", compare, token);
            await Task.WhenAll(current, earlier);
            return (Now: await current, Before: await earlier);
        }, data => Apply(request, data.Now, data.Before));
    }
    private static DateTime Start(string period) => DateTime.ParseExact(period, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static decimal Amount(string value) => decimal.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount) ? amount : 0;
    private decimal Count(InvoiceStatisticDto row) => IsProduct ? row.Quantity : row.InvoiceCount;
    private void Apply(ReportRequest request, InvoiceStatisticsResult now, InvoiceStatisticsResult earlier)
    {
        loadedRequest = request; result = now;
        if (IsPeriod && grain.Selected != "year")
        {
            // Twelve months (or four quarters) of this year, each beside the same one a year earlier; this year stops at the current period.
            var step = grain.Selected == "month" ? 1 : 3; var lastMonth = year == thisYear ? (today.Month - 1) / step * step + 1 : 13 - step;
            periods = Enumerable.Range(0, (lastMonth - 1) / step + 1).Select(i => new DateTime(year, 1 + i * step, 1)).ToList();
            ProductLine Of(int y)
            {
                var count = new decimal[periods.Count]; var amount = new decimal[periods.Count];
                foreach (var row in now.Rows) { var at = Start(row.Period); var i = (at.Month - 1) / step; if (at.Year == y && i < periods.Count) { count[i] += Count(row); amount[i] += Amount(row.TotalVnd); } }
                return new ProductLine(y.ToString(CultureInfo.InvariantCulture), "Năm " + y, count, amount);
            }
            var older = Of(year - 1);
            lines = older.Amount.Any(v => v != 0) || older.Quantity.Any(v => v != 0) ? [Of(year), older] : [Of(year)];
        }
        else
        {
            periods = now.Rows.Select(x => Start(x.Period)).Distinct().Order().ToList();
            var index = periods.Select((value, i) => (value, i)).ToDictionary(x => x.value, x => x.i);
            if (IsPeriod)
            {
                var count = new decimal[periods.Count]; var amount = new decimal[periods.Count];
                foreach (var row in now.Rows) { var i = index[Start(row.Period)]; count[i] += Count(row); amount[i] += Amount(row.TotalVnd); }
                lines = periods.Count == 0 ? [] : [new ProductLine("store", "Cửa hàng", count, amount)];
            }
            else
                lines = now.Rows.Where(x => x.DimensionId is not null).GroupBy(x => x.DimensionId!).Select(group =>
                {
                    var count = new decimal[periods.Count]; var amount = new decimal[periods.Count];
                    foreach (var row in group) { var i = index[Start(row.Period)]; count[i] += Count(row); amount[i] += Amount(row.TotalVnd); }
                    return new ProductLine(group.Key, group.First().DimensionName, count, amount);
                }).Where(x => x.Quantity.Any(v => v != 0) || x.Amount.Any(v => v != 0)).ToList();
        }
        // A product line is counted once per product, so the headline adds the product rows; invoices are counted per staff member or period.
        (decimal, decimal, decimal) Sum(IEnumerable<InvoiceStatisticDto> rows)
        {
            var set = rows.Where(x => !IsProduct || x.DimensionId is not null).ToList();
            return (set.Sum(x => Amount(x.TotalVnd)), set.Sum(x => (decimal)x.Quantity), set.Sum(x => (decimal)x.InvoiceCount));
        }
        totals = Sum(now.Rows.Where(x => Start(x.Period).Year == year)); before = Sum(earlier.Rows); hasBefore = true;
        runningBefore = null;
        if (IsPeriod && grain.Selected != "year" && sameSpan && periods.Count > 0)
        {
            var month = periods[^1].Month; var same = earlier.Rows.Where(x => Start(x.Period).Month == month).ToList();
            runningBefore = (same.Sum(Count), same.Sum(x => Amount(x.TotalVnd)));
        }
        if (picked is not null && lines.All(x => x.Id != picked)) picked = null;
        Render();
        Status.ForeColor = Ui.Muted;
        var what = subject switch
        {
            StatsSubject.Period => $"{ProductLook.Count(totals.Invoices)} hóa đơn trong năm {year}",
            StatsSubject.Staff => $"{lines.Count} nhân viên có hóa đơn trong {yearText.Text.ToLowerInvariant()}",
            _ => $"{lines.Count} sản phẩm có hóa đơn trong {yearText.Text.ToLowerInvariant()}"
        };
        Status.Text = $"Đọc lúc {Ui.VietDate(now.ReadAt)} · {what}" + (sameSpan ? $" · so sánh với cùng kỳ năm {year - 1} (1/1–{today.AddYears(-1):d/M})" : "") + (net.Checked ? " · đã trừ hàng trả theo ngày chứng từ giảm" : "");
    }
    private List<ProductLine> Ranked() => IsPeriod ? lines.ToList() : lines.OrderByDescending(x => x.Total(Money)).ThenByDescending(x => x.Total(!Money)).ThenBy(x => x.Name, StringComparer.Create(ProductLook.Vi, true)).ToList();
    private Dictionary<string, Color> Colors(List<ProductLine> ranked)
    {
        // Over time this year is the store's rose and last year a quiet grey: the eye goes to now, the grey gives the measure.
        if (IsPeriod) return ranked.Select((x, i) => (x.Id, Color: i == 0 ? ProductLook.Series[0] : ProductLook.Previous)).ToDictionary(x => x.Id, x => x.Color);
        // A colour belongs to the line, in rank order; a line picked below the top five gets the extra colour.
        var colors = ranked.Take(ProductLook.Series.Length).Select((x, i) => (x.Id, Color: ProductLook.Series[i])).ToDictionary(x => x.Id, x => x.Color);
        if (picked is not null && !colors.ContainsKey(picked)) colors[picked] = ProductLook.Extra;
        return colors;
    }
    private string Sub(ProductLine line, bool money, decimal grand)
    {
        var share = (grand == 0 ? 0 : line.Total(money) / grand * 100).ToString("0.#", ProductLook.Vi);
        switch (subject)
        {
            case StatsSubject.Period:
                {
                    var invoices = line.Total(false); var average = invoices == 0 ? 0 : line.Total(true) / invoices;
                    return $"{ProductLook.Count(invoices)} hóa đơn · TB {ProductLook.Short(average, true)}/hóa đơn";
                }
            case StatsSubject.Staff:
                return money ? $"{share}% doanh thu · {ProductLook.Count(line.Total(false))} hóa đơn" : $"{share}% số hóa đơn · doanh thu {ProductLook.Short(line.Total(true), true)}";
            default:
                return money ? $"{share}% doanh thu · {ProductLook.Count(line.Total(false))} sản phẩm" : $"{share}% số lượng · doanh thu {ProductLook.Short(line.Total(true), true)}";
        }
    }
    /// <summary>Over time the last row of the table says how each period moved against the year before.</summary>
    private ProductRankGrid.Change? Changes()
    {
        if (!IsPeriod || lines.Count == 0) return null;
        decimal? Rate(decimal now, decimal then) => then == 0 ? null : (now - then) / Math.Abs(then) * 100;
        var whole = Rate(Money ? totals.Amount : totals.Invoices, Money ? before.Amount : before.Invoices);
        var running = year == thisYear ? periods.Count - 1 : -1;
        if (grain.Selected == "year")
        {
            // Each year against the one before; the running year against the same days of the year before.
            var values = lines[0].Of(Money); var rates = new decimal?[values.Length];
            for (var i = 1; i < values.Length; i++) rates[i] = i == running ? whole : Rate(values[i], values[i - 1]);
            return new("So với năm trước", rates, null, -1);
        }
        if (lines.Count < 2) return new($"So với năm {year - 1}", new decimal?[periods.Count], whole, -1);
        var current = lines[0].Of(Money); var earlier = lines[1].Of(Money);
        var byPeriod = current.Select((v, i) => Rate(v, earlier[i])).ToArray();
        // The running period against the same days of the year before, not against that whole period.
        if (running >= 0) byPeriod[running] = runningBefore is { } partial ? Rate(current[running], Money ? partial.Amount : partial.Count) : null;
        return new($"So với năm {year - 1}", byPeriod, whole, running);
    }
    private void Render()
    {
        if (loadedRequest is null) return;
        var ranked = Ranked(); var count = !IsProduct || top.Selected == "all" ? ranked.Count : int.Parse(top.Selected, CultureInfo.InvariantCulture); var shown = ranked.Take(count).ToList();
        var labels = periods.Select(x => ProductLook.Period(x, grain.Selected)).ToArray();
        var grand = ranked.Sum(x => x.Total(Money));
        var words = new ProductRankGrid.Words(subject switch { StatsSubject.Period => "Năm", StatsSubject.Staff => "Nhân viên", _ => "Sản phẩm" }, IsPeriod && grain.Selected != "year" ? "Cả năm" : "Tổng", !IsPeriod, Unit, IsProduct ? "sản phẩm" : "nhân viên", line => Sub(line, Money, grand));
        table.Fill(shown, ranked, labels, Money, Colors(ranked), grain.Selected == "month", picked, words, Changes());
        tableCard.Note = $"{yearText.Text} · {(Money ? "đơn vị ₫" : "đơn vị " + Unit)}";
        Headline(ranked, count);
        Draw(); Rearrange();
    }
    /// <summary>Redraws the chart for the current pick without reloading or refilling the table.</summary>
    private void Draw()
    {
        if (loadedRequest is null) return;
        var ranked = Ranked(); var colors = Colors(ranked);
        var series = ranked.Take(ProductLook.Series.Length).ToList();
        if (picked is not null && series.All(x => x.Id != picked) && ranked.FirstOrDefault(x => x.Id == picked) is { } extra) series.Add(extra);
        // Over time the two bars of a period are two years, so the period is named without its year.
        var names = periods.Select(x => IsPeriod && grain.Selected != "year" ? (grain.Selected == "month" ? "tháng " + x.Month : "quý " + ((x.Month - 1) / 3 + 1)) : ProductLook.LongPeriod(x, grain.Selected)).ToArray();
        // The period still running says so in the hover note: its bar is short because it is not over, not because it sold less.
        if (year == thisYear && names.Length > 0 && periods[^1] <= today && ProductLook.Next(grain.Selected == "year" ? new DateTime(periods[^1].Year, 1, 1) : periods[^1], grain.Selected) > today) names[^1] += $" (đến {today:d/M})";
        chart.SetData(periods.Select(x => ProductLook.Period(x, grain.Selected)).ToArray(), names, series.Select(x => (x, colors[x.Id])), Money, picked);
        var unit = Unit2(grain.Selected);
        chartCard.Title = subject switch
        {
            StatsSubject.Period => grain.Selected == "year" ? "Doanh thu từng năm" : lines.Count > 1 ? $"Từng {unit}: năm {year} so với {year - 1}" : $"Từng {unit} năm {year}",
            StatsSubject.Staff => $"Từng nhân viên theo {unit}",
            _ => $"Top {Math.Min(ProductLook.Series.Length, ranked.Count)} theo {unit}"
        };
        chartCard.Note = picked is null ? (IsPeriod ? "Bấm cột để làm nổi một năm" : "Bấm cột hoặc tên để làm nổi một " + (IsProduct ? "sản phẩm" : "nhân viên")) : "Bấm đúp cột để mở hóa đơn";
        table.Recolor(colors);
    }
    private void Headline(List<ProductLine> ranked, int count)
    {
        var against = sameSpan ? $"cùng kỳ {year - 1}" : (year - 1).ToString(CultureInfo.InvariantCulture);
        (string, Color?) Delta(decimal value, decimal earlier)
        {
            if (!hasBefore) return ("", null);
            if (earlier == 0) return value == 0 ? ($"Năm {year - 1} cũng chưa có", null) : ($"Năm {year - 1} chưa có hóa đơn", null);
            var change = (value - earlier) / Math.Abs(earlier) * 100;
            return Math.Abs(change) < 0.05m ? ($"Bằng {against}", null) : ($"{(change > 0 ? "▲" : "▼")} {Math.Abs(change).ToString("0.#", ProductLook.Vi)}% so với {against}", change > 0 ? Ui.Success : Ui.Danger);
        }
        var title = $"Doanh thu năm {year}" + (sameSpan ? " (đến nay)" : "");
        var (amountDelta, amountTone) = Delta(totals.Amount, before.Amount);
        var cells = new List<ProductHeadline.Cell> { new(title, ProductLook.Money(totals.Amount), amountDelta, amountTone) };
        var what = Money ? "doanh thu" : IsProduct ? "số lượng" : "số hóa đơn";
        if (IsProduct)
        {
            var (quantityDelta, quantityTone) = Delta(totals.Units, before.Units);
            cells.Add(new($"Số lượng bán năm {year}", ProductLook.Count(totals.Units) + " sản phẩm", quantityDelta, quantityTone));
            var grand = ranked.Sum(x => x.Total(Money)); var share = grand == 0 ? 0 : ranked.Take(count).Sum(x => x.Total(Money)) / grand * 100;
            cells.Add(count < ranked.Count ? new ProductHeadline.Cell($"Top {count} chiếm", share.ToString("0.#", ProductLook.Vi) + "%", $"{what} của {ranked.Count} sản phẩm") : new ProductHeadline.Cell("Sản phẩm có bán", ProductLook.Count(ranked.Count), "trong " + yearText.Text.ToLowerInvariant()));
        }
        else
        {
            var (invoiceDelta, invoiceTone) = Delta(totals.Invoices, before.Invoices);
            cells.Add(new($"Số hóa đơn năm {year}", ProductLook.Count(totals.Invoices) + " hóa đơn", invoiceDelta, invoiceTone));
            decimal Average((decimal Amount, decimal Units, decimal Invoices) x) => x.Invoices == 0 ? 0 : Math.Round(x.Amount / x.Invoices);
            var (averageDelta, averageTone) = Delta(Average(totals), Average(before));
            cells.Add(new("Giá trị trung bình mỗi hóa đơn", ProductLook.Money(Average(totals)), averageDelta, averageTone));
        }
        if (IsPeriod)
        {
            // The strongest period of the year on screen (the year view: the strongest year).
            var values = lines.FirstOrDefault()?.Of(Money) ?? []; var peak = values.Length == 0 ? -1 : Array.IndexOf(values, values.Max());
            if (peak >= 0 && values[peak] != 0)
            {
                var name = grain.Selected switch { "year" => "Năm " + periods[peak].Year, "month" => "Tháng " + periods[peak].Month, _ => "Quý " + ((periods[peak].Month - 1) / 3 + 1) };
                var line = lines[0]; var detail = $"{ProductLook.Short(line.Amount[peak], true)} · {ProductLook.Count(line.Quantity[peak])} hóa đơn";
                cells.Add(new($"{char.ToUpper(Unit2(grain.Selected)[0], ProductLook.Vi)}{Unit2(grain.Selected)[1..]} mạnh nhất · theo {what}", name, detail, null, ProductLook.Series[0], true));
            }
            else cells.Add(new("Kỳ mạnh nhất", "—", "Chưa có hóa đơn"));
        }
        else if (ranked.FirstOrDefault() is { } leader)
        {
            var values = leader.Of(Money); var peak = Array.IndexOf(values, values.Max());
            var grand = ranked.Sum(x => x.Total(Money)); var share = (grand == 0 ? 0 : leader.Total(Money) / grand * 100).ToString("0.#", ProductLook.Vi);
            var detail = IsProduct ? $"{ProductLook.Count(leader.Total(false))} sản phẩm · mạnh nhất {ProductLook.LongPeriod(periods[peak], grain.Selected)}" : $"{share}% {what} · {ProductLook.Count(leader.Total(false))} hóa đơn";
            cells.Add(new((IsProduct ? "Bán chạy nhất" : "Dẫn đầu") + " · theo " + what, leader.Name, detail, null, ProductLook.Series[0], true));
        }
        else cells.Add(new(IsProduct ? "Bán chạy nhất" : "Dẫn đầu", "—", "Chưa có hóa đơn trong kỳ"));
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
        Place(grain, grain.PreferredWidth, line, gap); Place(measure, measure.PreferredWidth, line, gap); if (IsProduct) Place(top, top.PreferredWidth, line, gap);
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
            // Over time the chart says it first (two years, month by month) and the table gives the figures under it.
            var tableHeight = Math.Max(this.S(IsPeriod ? 150 : 200), this.S(56) + table.ContentHeight);
            var chartHeight = Math.Max(this.S(360), Math.Min(this.S(460), room - tableHeight - gap));
            if (IsPeriod) { chartCard.SetBounds(pad, y, width, chartHeight); y += chartHeight + gap; tableCard.SetBounds(pad, y, width, tableHeight); y += tableHeight + gap; }
            else { tableCard.SetBounds(pad, y, width, tableHeight); y += tableHeight + gap; chartCard.SetBounds(pad, y, width, chartHeight); y += chartHeight + gap; }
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
        var pick = IsPeriod ? "Chọn một năm hoặc một ô trong bảng để mở hóa đơn." : $"Chọn một {(IsProduct ? "sản phẩm" : "nhân viên")} trong bảng hoặc biểu đồ để mở hóa đơn.";
        if (loadedRequest is null || periods.Count == 0 || id.Length == 0) { Status.Text = pick; Status.ForeColor = Ui.Muted; return; }
        var inRange = period >= 0 && period < periods.Count;
        DateTime start, end; FilterNode? filter = null;
        if (IsPeriod && grain.Selected != "year" && int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lineYear))
        {
            // A cell of last year's row opens last year's month, not this year's.
            start = inRange ? new DateTime(lineYear, periods[period].Month, 1) : new DateTime(lineYear, 1, 1);
            end = inRange ? ProductLook.Next(start, grain.Selected) : new DateTime(lineYear + 1, 1, 1);
        }
        else
        {
            start = inRange ? periods[period] : periods[0]; end = ProductLook.Next(inRange ? periods[period] : periods[^1], grain.Selected);
            if (IsProduct) { if (!Guid.TryParse(id, out var product)) { Status.Text = pick; Status.ForeColor = Ui.Muted; return; } filter = new InvoiceProductFilter(product, "contains"); }
            else if (!IsPeriod) filter = new InvoiceRuleFilter("responsibleStaffId", "=", JsonSerializer.SerializeToElement(id));
        }
        // Order staff see only their own invoices here, so the list opened from a cell keeps that scope too.
        if (Api.Actor is { Role: "order_staff" } me)
        {
            FilterNode mine = new InvoiceRuleFilter("responsibleStaffId", "=", JsonSerializer.SerializeToElement(me.Id));
            filter = filter is null ? mine : new InvoiceGroupFilter("AND", [mine, filter]);
        }
        var lower = new DateTimeOffset(start, TimeSpan.FromHours(7)); var upper = new DateTimeOffset(end, TimeSpan.FromHours(7));
        drillDown(new InvoiceQuery { Filter = filter, FromInclusive = lower.ToString("yyyy-MM-ddTHH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture), ToExclusive = upper.ToString("yyyy-MM-ddTHH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture) });
    }
    internal async Task ExportAsync(Button button)
    {
        if (loadedRequest is not { } request) return; using var busy = Ui.Busy(button, "Đang xuất…");
        var note = subject switch { StatsSubject.Period => $"Theo thời gian · {yearText.Text}", StatsSubject.Staff => $"Theo nhân viên · {yearText.Text} · mọi nhân viên có hóa đơn trong kỳ.", _ => $"Theo sản phẩm · {yearText.Text} · mọi sản phẩm có hóa đơn trong kỳ, không chỉ Top {top.Selected}." };
        await ExportFlow.RunAsync(FindForm()!, Api, new ExportRequest { Kind = "report", Formats = ["xlsx", "pdf"], Query = request.Query, GroupBy = Key, Granularity = request.Granularity, Metric = request.Metric, ProductLevel = "model" }, note);
    }
    internal void ShowInfo()
    {
        var source = "Số liệu lấy từ hóa đơn đã phát hành, theo ngày hóa đơn (giờ Việt Nam). ";
        var body = subject switch
        {
            StatsSubject.Period => source + "Doanh thu là tổng giá trị hóa đơn, gồm phí giao hàng. Mỗi tháng (hoặc quý) của năm đang xem đặt cạnh cùng tháng năm trước; dòng cuối bảng là mức tăng giảm. Năm đang chạy so với cùng số ngày của năm trước. Bấm đúp một ô hoặc một cột để mở các hóa đơn của kỳ đó.",
            StatsSubject.Staff => source + "Mỗi hóa đơn tính cho nhân viên phụ trách đơn. Doanh thu là tổng giá trị hóa đơn, gồm phí giao hàng; Số hóa đơn là số hóa đơn nhân viên đó phụ trách. Bấm đúp một ô hoặc một cột để mở các hóa đơn của nhân viên trong kỳ.",
            _ => source + "Doanh thu là giá trị dòng sản phẩm sau giảm giá, chưa gồm phí giao hàng; số lượng là số sản phẩm trên các dòng đó. Bảng xếp hạng theo " + (Money ? "doanh thu" : "số lượng") + " của cả kỳ đang xem. Biểu đồ vẽ 5 sản phẩm đầu bảng; chọn một sản phẩm khác trong bảng để thêm nó vào biểu đồ. Bấm đúp một ô hoặc một cột để mở các hóa đơn có sản phẩm đó trong kỳ."
        };
        Ui.ShowInformation(FindForm(), subject switch { StatsSubject.Period => "Thống kê theo thời gian", StatsSubject.Staff => "Thống kê theo nhân viên", _ => "Thống kê theo sản phẩm" },
            body + (net.Checked ? "\n\nĐang trừ hàng trả: chứng từ giảm trừ vào kỳ của ngày lập chứng từ, nên một kỳ có thể âm." : "\n\nChưa trừ hàng trả. Chọn Trừ hàng trả để tính sau chứng từ giảm.") +
            (Api.Actor?.Role == "order_staff" ? "\n\nChỉ tính hóa đơn do bạn phụ trách." : "\n\nTính mọi hóa đơn của cửa hàng."));
    }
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
    /// <summary>The words of one tab: the name and total column headers, whether rows are ranked, what a count counts, and the line under each name.</summary>
    internal sealed record Words(string NameHeader, string TotalHeader, bool Rank, string Unit, string Many, Func<ProductLine, string> Sub);
    /// <summary>The last row over time: each period's change in per cent against the year before (null: nothing to set it against).
    /// <paramref name="Running"/> is the period still running, which is not set against a whole one.</summary>
    internal sealed record Change(string Label, decimal?[] Values, decimal? Total, int Running);
    private bool money, compact, filling; private string[] labels = []; private Dictionary<string, Color> colors = []; private decimal heatMax, totalMax, grand; private int hover = -1;
    private Words words = new("Sản phẩm", "Tổng", true, "sản phẩm", "sản phẩm", _ => "");
    private string empty = "Đang tải…";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal string Empty { get; set; } = "Chưa có hóa đơn trong kỳ này.";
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
    internal void Fill(IReadOnlyList<ProductLine> shown, IReadOnlyList<ProductLine> all, string[] periodLabels, bool isMoney, Dictionary<string, Color> palette, bool narrowCells, string? select, Words text, Change? change = null)
    {
        filling = true; SuspendLayout();
        try
        {
            labels = periodLabels; money = isMoney; compact = narrowCells; colors = palette; hover = -1; words = text;
            Rows.Clear(); Columns.Clear();
            if (words.Rank) Add("rank", "#", 4, 40);
            Add("name", words.NameHeader, (compact ? 30 : 36) + (words.Rank ? 0 : 4), compact ? 210 : 190);
            for (var i = 0; i < labels.Length; i++) Add("p" + i, labels[i], compact ? 7 : 11, compact ? 46 : 64);
            Add("total", words.TotalHeader, compact ? 13 : 19, money ? 118 : 72);
            var offset = words.Rank ? 2 : 1;
            heatMax = shown.SelectMany(x => x.Of(money)).Select(Math.Abs).DefaultIfEmpty(0).Max(); totalMax = shown.Select(x => Math.Abs(x.Total(money))).DefaultIfEmpty(0).Max(); grand = all.Sum(x => x.Total(money));
            for (var r = 0; r < shown.Count; r++)
            {
                var line = shown[r]; var values = line.Of(money);
                var cells = new object[Columns.Count]; if (words.Rank) cells[0] = (r + 1).ToString(CultureInfo.InvariantCulture); cells[offset - 1] = line.Name; for (var i = 0; i < labels.Length; i++) cells[offset + i] = Figure(values[i]); cells[^1] = Figure(line.Total(money), true);
                var index = Rows.Add(cells); Rows[index].Tag = line; Rows[index].Height = this.S(50);
            }
            void Total(string label, IEnumerable<ProductLine> set)
            {
                var values = Enumerable.Range(0, labels.Length).Select(i => set.Sum(x => x.Of(money)[i])).ToArray(); var sum = values.Sum();
                var cells = new object[Columns.Count]; if (words.Rank) cells[0] = ""; cells[offset - 1] = label; for (var i = 0; i < labels.Length; i++) cells[offset + i] = Figure(values[i]); cells[^1] = Figure(sum, true);
                var index = Rows.Add(cells); Rows[index].Tag = new Footer(label, values, sum); Rows[index].Height = this.S(38);
            }
            if (shown.Count > 0 && change is not null)
            {
                var cells = new object[Columns.Count]; cells[offset - 1] = change.Label; for (var i = 0; i < labels.Length; i++) cells[offset + i] = ""; cells[^1] = "";
                var index = Rows.Add(cells); Rows[index].Tag = change; Rows[index].Height = this.S(40);
            }
            else if (shown.Count > 0)
            {
                if (shown.Count < all.Count) { Total($"Tổng Top {shown.Count}", shown); Total($"Tất cả {all.Count} {words.Many}", all); }
                else Total($"Tổng {all.Count} {words.Many}", all);
            }
            empty = Empty;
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
        if (tag is Change change && name.StartsWith('p')) { var at = int.Parse(name[1..], CultureInfo.InvariantCulture); if (at == change.Running) e.ToolTipText = Columns[e.ColumnIndex].HeaderText + " chưa hết kỳ: so với cùng số ngày của kỳ này năm trước."; return; }
        decimal? value = null;
        if (name.StartsWith('p')) { var i = int.Parse(name[1..], CultureInfo.InvariantCulture); if (tag is ProductLine line) value = line.Of(money)[i]; else if (tag is Footer sum) value = sum.Values[i]; }
        else if (name == "total") { if (tag is ProductLine line) value = line.Total(money); else if (tag is Footer sum) value = sum.Total; }
        if (value is { } exact) e.ToolTipText = (tag is ProductLine product ? product.Name : (tag as Footer)?.Label) + " · " + Columns[e.ColumnIndex].HeaderText + ": " + (money ? ProductLook.Money(exact) : ProductLook.Count(exact) + " " + words.Unit);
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
        if (Rows[e.RowIndex].Tag is Change change) { PaintChange(g, b, Columns[e.ColumnIndex].Name, change); e.Handled = true; return; }
        var row = Rows[e.RowIndex]; var name = Columns[e.ColumnIndex].Name; var product = row.Tag as ProductLine; var footer = row.Tag as Footer; var selected = product is not null && row.Selected;
        var back = footer is not null ? Ui.Paper : selected ? Ui.Soft : e.RowIndex == hover && product is not null ? Motion.Blend(Ui.Surface, Ui.Paper, .8) : Ui.Surface;
        using (var fill = new SolidBrush(back)) g.FillRectangle(fill, b);
        if (selected && !words.Rank && name == "name") { using var marker = new SolidBrush(colors.TryGetValue(product!.Id, out var own) ? own : Ui.Primary); g.FillRectangle(marker, b.Left, b.Top, this.S(3), b.Height - 1); }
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
                var sub = words.Sub(product);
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
    private void PaintChange(Graphics g, Rectangle b, string name, Change change)
    {
        using (var fill = new SolidBrush(Ui.Paper)) g.FillRectangle(fill, b);
        using (var strong = new Pen(Ui.ControlBorder)) g.DrawLine(strong, b.Left, b.Top, b.Right, b.Top);
        var area = Rectangle.FromLTRB(b.Left + this.S(name == "name" ? 12 : 8), b.Top, b.Right - this.S(10), b.Bottom - 1);
        if (name == "name") { Kit.Draw(g, change.Label, Kit.Strong, area, Ui.Ink); return; }
        if (name == "rank") return;
        var index = name == "total" ? -1 : int.Parse(name[1..], CultureInfo.InvariantCulture);
        var value = index < 0 ? change.Total : change.Values[index];
        if (value is not { } rate) { Kit.Draw(g, "–", Kit.Body, area, Motion.Blend(Ui.Muted, Ui.Surface, .3), TextFormatFlags.Right); return; }
        var flat = Math.Abs(rate) < 0.05m; var text = flat ? "0%" : $"{(rate > 0 ? "▲" : "▼")} {Math.Abs(rate).ToString(Math.Abs(rate) >= 100 || compact ? "0" : "0.#", ProductLook.Vi)}%";
        Kit.Draw(g, text, Kit.SmallStrong, area, flat ? Ui.Muted : rate > 0 ? Ui.Success : Ui.Danger, TextFormatFlags.Right);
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
    /// <summary>What the count of a line counts (sản phẩm, hóa đơn), and the sentence for an empty period.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal string Unit { get; set; } = "sản phẩm";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal string Empty { get; set; } = "Chưa có hóa đơn trong kỳ này.";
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
        var line = series[slot].Line; AccessibleDescription = $"{line.Name}, {names[period]}: {ProductLook.Count(line.Quantity[period])} {Unit}, {ProductLook.Money(line.Amount[period])}. Mũi tên trái phải đổi kỳ, lên xuống đổi dòng, Enter mở hóa đơn.";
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
        if (series.Count == 0 || labels.Length == 0) { Kit.Draw(g, Empty, Kit.Body, ClientRectangle, Ui.Muted, TextFormatFlags.HorizontalCenter); return; }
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
        var detail = $"{ProductLook.Count(line.Quantity[p])} {Unit} · {ProductLook.Money(line.Amount[p])}";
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
