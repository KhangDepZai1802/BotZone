using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>The invoices, newest first under day headings that carry the day's count and value; by value or number without headings.</summary>
internal sealed class InvoiceLedger(string name) : LedgerList<InvoiceListItemDto>(name, "Sổ hóa đơn")
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool ByDay { get; set; } = true;
    protected override string KeyOf(InvoiceListItemDto item) => item.Id.ToString();
    protected override int RowHeight => this.S(60);
    internal static DateTime Day(InvoiceListItemDto i) => i.IssuedAt is { } at ? InvoiceText.Local(at).Date : DateTime.MinValue;
    protected override string? GroupOf(InvoiceListItemDto item) => !ByDay ? null : Day(item) == DateTime.MinValue ? "Chưa phát hành" : JournalText.Day(Day(item));
    protected override bool GroupIsToday(string head) => head.StartsWith("Hôm nay", StringComparison.Ordinal);
    protected override string GroupNote(string head, IReadOnlyList<InvoiceListItemDto> rows) => Kit.N(rows.Count) + " hóa đơn · " + InvoiceText.Money(rows.Sum(r => InvoiceText.L(r.GrandTotalVnd)));
    internal static string Second(InvoiceListItemDto i)
    {
        var notes = InvoiceText.L(i.CreditNoteTotalVnd);
        return string.Join(" · ", new[] { Kit.N(i.ItemCount) + " món", i.StaffName, notes > 0 ? "đã giảm " + InvoiceText.Money(notes) : "" }.Where(x => x.Length > 0));
    }
    protected override string Spoken(InvoiceListItemDto i) => string.Join(", ", new[] { i.InvoiceNo ?? "", i.CustomerName, Ui.Money(i.GrandTotalVnd), InvoiceText.Payment(i.PaymentStatus), Second(i), Kit.Moment(i.IssuedAt) }.Where(x => x.Length > 0));
    internal (Rectangle Time, Rectangle Top, Rectangle Bottom) Parts(Rectangle row)
    {
        var inner = Rectangle.FromLTRB(row.Left + this.S(14), row.Top + this.S(9), row.Right - this.S(12), row.Bottom - this.S(9));
        var time = this.S(ByDay ? 46 : 86); var half = inner.Height / 2; var mid = inner.Left + time + this.S(12);
        return (new Rectangle(inner.Left, inner.Top, time, inner.Height), Rectangle.FromLTRB(mid, inner.Top, inner.Right, inner.Top + half), Rectangle.FromLTRB(mid, inner.Top + half, inner.Right, inner.Bottom));
    }
    protected override void PaintRow(Graphics g, InvoiceListItemDto i, Rectangle row, bool chosen)
    {
        var p = Parts(row); var half = p.Time.Height / 2;
        Kit.Draw(g, InvoiceText.Clock(i.IssuedAt), Kit.Small, new Rectangle(p.Time.Left, p.Time.Top, p.Time.Width, half), Ui.Muted);
        if (!ByDay) Kit.Draw(g, InvoiceText.Date(i.IssuedAt), Kit.Small, new Rectangle(p.Time.Left, p.Time.Top + half, p.Time.Width, half), Ui.Muted);
        var amount = Ui.Money(i.GrandTotalVnd); var aw = Measure(g, amount, Kit.Strong);
        Kit.Draw(g, amount, Kit.Strong, new Rectangle(p.Top.Right - aw, p.Top.Top, aw, p.Top.Height), Ui.Ink, TextFormatFlags.Right);
        var room = Math.Max(0, p.Top.Width - aw - this.S(14));
        var code = i.InvoiceNo ?? ""; var cw = Math.Min(Measure(g, code, Kit.Strong), room);
        Kit.Draw(g, code, Kit.Strong, new Rectangle(p.Top.Left, p.Top.Top, cw, p.Top.Height), Ui.Ink);
        var nameRoom = room - cw - this.S(10);
        if (nameRoom > this.S(30)) Kit.Draw(g, i.CustomerName, Kit.Body, new Rectangle(p.Top.Left + cw + this.S(10), p.Top.Top, nameRoom, p.Top.Height), Ui.Ink);
        var pill = Kit.Pill(g, this, InvoiceText.Payment(i.PaymentStatus), InvoiceText.PaymentTone(i.PaymentStatus), p.Bottom.Right, p.Bottom.Top + p.Bottom.Height / 2, rightAligned: true);
        Kit.Draw(g, Second(i), Kit.Small, new Rectangle(p.Bottom.Left, p.Bottom.Top, Math.Max(0, p.Bottom.Width - pill - this.S(12)), p.Bottom.Height), Ui.Muted);
    }
}

/// <summary>
/// Module 03 · Hóa đơn (D107). The invoice ledger on the left: a period (today, 7 days, this month or chosen days), issued
/// or draft, a search by number or customer, the count and value of everything matched, then the invoices under their days,
/// read 50 at a time as the reader scrolls. The chosen invoice on the right as a sheet: items first, totals, what was
/// collected and given back. The advanced AND/OR filter stays one button away. Below 900 points the ledger stands alone.
/// </summary>
internal sealed class InvoicesView : WorkspacePage
{
    private const int PageRows = 50;
    private static List<InvoiceSort> Newest => [new("issuedAt", "desc")];
    private readonly SearchField search = new("invoiceSearch", "Mã hóa đơn hoặc tên khách");
    private readonly SegmentTabs periods = new() { Name = "invoicePeriod", AccessibleName = "Kỳ phát hành" };
    private readonly SegmentTabs lifecycle = new() { Name = "invoiceLifecycle", AccessibleName = "Vòng đời hóa đơn" };
    private readonly Panel range = new() { Name = "invoiceRange", Visible = false };
    private readonly Label rangeFrom = Kit.Text("Từ", Kit.Body, Ui.Muted), rangeTo = Kit.Text("đến", Kit.Body, Ui.Muted), rangeNote = Kit.Text("", Kit.Small, Ui.Danger);
    private readonly BzDateTimePicker fromPick = new() { Name = "invoiceFrom", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", AccessibleName = "Từ ngày" };
    private readonly BzDateTimePicker toPick = new() { Name = "invoiceTo", Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", AccessibleName = "Đến ngày" };
    private readonly Control fromFrame, toFrame;
    private readonly Button rangeApply, rangeClose, actions, editFilter, export, sort, clearFilter, back, openOrder, exportOne;
    private readonly Card listCard = new() { Name = "invoiceListCard", AccessibleName = "Sổ hóa đơn" };
    private readonly Label tally = Kit.Text("", Kit.Section), worth = Kit.Text("", Kit.Section), filterLine = Kit.Text("", Kit.Small);
    private readonly InvoiceLedger ledger = new("invoiceLedger");
    private readonly EmptyPanel listEmpty = new("invoiceListEmpty");
    private readonly Label more = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Card sheetCard = new() { Name = "invoiceSheetCard" };
    private readonly InvoiceSheet sheet = new("invoiceSheet");
    private readonly EmptyPanel sheetEmpty = new("invoiceSheetEmpty");
    private readonly System.Windows.Forms.Timer typing = new() { Interval = 350 }, picking = new() { Interval = 180 };
    private InvoiceQuery query;
    private InvoiceListResult? result;
    private List<InvoiceListItemDto> loaded = [];
    private int pages = 1, generation;
    private string period = "all";
    private bool stacked, detailOpen, rangeOpen, loadingMore, disposing, fresh;
    private CancellationTokenSource? sheetRead;
    private Guid shownId;

    public InvoicesView(ApiClient api, InvoiceQuery? initial = null) : base(api, "Hóa đơn")
    {
        query = (initial ?? new InvoiceQuery { Lifecycle = "issued" }) with { Page = 1, PageSize = PageRows };
        if (string.IsNullOrEmpty(query.Lifecycle)) query = query with { Lifecycle = "issued" };
        // Without a sort the server orders by id, which is no order a person reads: newest issued first unless asked otherwise.
        if (query.Sort.Count == 0) query = query with { Sort = Newest };
        Subtitle = "Hóa đơn của cả cửa hàng: các món, tiền đã thu, chứng từ giảm và hoàn tiền.";
        search.Box.Text = query.QuickSearch ?? "";
        AddAction(new FixedHost(search, 320, 38, share: .3f) { Name = "invoiceSearchHost" });
        export = Ui.Button("Xuất danh sách", async (_, _) => await ExportAsync()); export.Name = "invoiceExport"; export.Enabled = false;
        AddAction(export);
        // The AND/OR filter is for the rare question; it waits in the menu and, once set, shows on the ledger with Sửa and Bỏ lọc.
        actions = Ui.MenuButton("Thao tác", ("Bộ lọc nâng cao…", () => _ = FilterAsync()), ("Chế độ xem đã lưu…", () => _ = SavedViewsAsync()), ("Xóa mọi bộ lọc", () => _ = ClearAllAsync()), ("Làm mới", () => _ = RefreshAsync()));
        actions.Name = "invoiceActions"; AddAction(actions);

        foreach (var (key, text) in new[] { ("all", "Tất cả"), ("today", "Hôm nay"), ("7", "7 ngày"), ("month", "Tháng này"), ("pick", "Chọn ngày…") }) periods.Add(key, text);
        periods.Changed += key => { if (key == "pick") OpenRange(); else SetPeriod(key); };
        periods.Items.First(x => x.Key == "pick").Click += (_, _) => { if (periods.Selected == "pick" && !rangeOpen) OpenRange(); };
        foreach (var (key, text) in new[] { ("issued", "Đã phát hành"), ("draft", "Bản nháp") }) lifecycle.Add(key, text);
        lifecycle.Select(query.Lifecycle == "draft" ? "draft" : "issued", false);
        lifecycle.Changed += key => { query = query with { Lifecycle = key }; _ = Reload(); };
        foreach (var p in new[] { fromPick, toPick }) { p.MinDate = new DateTime(2020, 1, 1); p.MaxDate = JournalText.Today.AddDays(1).AddTicks(-1); p.Value = JournalText.Today; p.ValueChanged += (_, _) => rangeNote.Text = ""; }
        fromFrame = Ui.FrameInput(fromPick); toFrame = Ui.FrameInput(toPick); fromFrame.Dock = toFrame.Dock = DockStyle.None; fromFrame.MinimumSize = toFrame.MinimumSize = Size.Empty;
        rangeApply = Ui.Button("Xem các ngày này", (_, _) => ApplyRange(), true); rangeApply.Name = "invoiceRangeApply";
        rangeClose = Ui.Button("Bỏ", (_, _) => { rangeOpen = false; rangeNote.Text = ""; periods.Select(period, false); Rearrange(); }); rangeClose.Name = "invoiceRangeClose";
        range.Controls.AddRange([rangeFrom, fromFrame, rangeTo, toFrame, rangeApply, rangeClose, rangeNote]);
        range.Layout += (_, _) => ArrangeRange();
        ShowPeriod();

        sort = Ui.MenuButton("Mới nhất", ("Mới nhất", () => SetSort("issuedAt", "desc")), ("Cũ nhất", () => SetSort("issuedAt", "asc")), ("Giá trị lớn nhất", () => SetSort("grandTotalVnd", "desc")), ("Giá trị nhỏ nhất", () => SetSort("grandTotalVnd", "asc")), ("Theo số hóa đơn", () => SetSort("invoiceNo", "asc")));
        sort.Name = "invoiceSort"; ShowSort();
        clearFilter = Ui.Button("Bỏ lọc", async (_, _) => { query = query with { Filter = null }; await Reload(); }); clearFilter.Name = "invoiceClearFilter";
        editFilter = Ui.Button("Sửa", async (_, _) => await FilterAsync()); editFilter.Name = "invoiceEditFilter"; editFilter.AccessibleName = "Sửa bộ lọc nâng cao";
        tally.Name = "invoiceTally"; worth.Name = "invoiceWorth"; worth.TextAlign = ContentAlignment.MiddleRight; filterLine.Name = "invoiceFilterLine"; filterLine.AutoEllipsis = true; more.Name = "invoiceMore";
        listCard.SetBody(new Panel { BackColor = Ui.Surface }).Controls.AddRange([sort, tally, worth, filterLine, editFilter, clearFilter, ledger, listEmpty, more]);
        listCard.Layout += (_, _) => ArrangeList();
        ledger.Picked += _ => { if (!stacked) { picking.Stop(); picking.Start(); } };
        ledger.Opened += i => { if (stacked) { detailOpen = true; Rearrange(); _ = LoadSheetAsync(i.Id); } else { picking.Stop(); if (i.Id != shownId) _ = LoadSheetAsync(i.Id); sheet.Focus(); } };
        ledger.NearEnd += () => _ = LoadMoreAsync();
        picking.Tick += async (_, _) => { picking.Stop(); if (ledger.Current is { } i && i.Id != shownId) await LoadSheetAsync(i.Id); };

        back = Ui.Button("← Hóa đơn", (_, _) => { detailOpen = false; Rearrange(); ledger.Focus(); }); back.Name = "invoiceBack";
        openOrder = Ui.Button("Mở đơn", async (_, _) => await OpenOrderAsync()); openOrder.Name = "invoiceOpenOrder";
        exportOne = Ui.Button("Xuất PDF / Excel", async (_, _) => await ExportOneAsync(), true); exportOne.Name = "invoiceExportOne";
        sheetCard.Controls.AddRange([back, sheet, sheetEmpty, openOrder, exportOne]);
        sheetCard.Layout += (_, _) => ArrangeSheet();
        sheetEmpty.Set("Chọn một hóa đơn", "Các món, tổng tiền, tiền đã thu và chứng từ giảm của hóa đơn hiện ở đây.");
        ShowSheet(false);
        Controls.AddRange([periods, lifecycle, range, listCard, sheetCard]);

        search.Box.TextChanged += (_, _) => { typing.Stop(); typing.Start(); };
        search.Submitted += async () => { typing.Stop(); await SearchAsync(); };
        typing.Tick += async (_, _) => { typing.Stop(); await SearchAsync(); };
    }

    internal override Control? FirstFocus => search.Box;
    public InvoiceListResult? CurrentResult => result is null ? null : result with { Items = loaded, Page = 1, PageSize = loaded.Count };
    internal IReadOnlyList<InvoiceListItemDto> Loaded => loaded;
    internal Guid ShownId => shownId;
    internal bool Stacked => stacked;
    internal string Period => period;

    // ---- Reading -------------------------------------------------------------------------------------------------

    private Task SearchAsync()
    {
        var text = search.Box.Text.Trim();
        if (text == (query.QuickSearch ?? "")) return Task.CompletedTask;
        query = query with { QuickSearch = text.Length == 0 ? null : text };
        return Reload();
    }
    /// <summary>A new question: back to the first 50 and the top of the ledger.</summary>
    private Task Reload() { pages = 1; fresh = true; ledger.ToTop(); return RefreshAsync(); }

    /// <summary>Reads again as many pages as are shown, so a refresh keeps the reader's place.</summary>
    public override Task RefreshAsync()
    {
        var request = query with { Page = 1, PageSize = PageRows }; var wanted = pages; var asked = ++generation;
        return LoadLatestAsync(async token =>
        {
            var first = await Api.PostAsync<InvoiceListResult>("api/admin/invoices/search", request, token);
            var all = new List<InvoiceListItemDto>(first.Items);
            for (var page = 2; page <= wanted && all.Count < first.MatchedCount; page++)
                all.AddRange((await Api.PostAsync<InvoiceListResult>("api/admin/invoices/search", request with { Page = page }, token)).Items);
            return (first, all);
        }, data =>
        {
            if (asked != generation) return;
            result = data.first; loaded = Distinct(data.all); pages = Math.Max(1, (loaded.Count + PageRows - 1) / PageRows);
            Show();
        });
    }
    private async Task LoadMoreAsync()
    {
        if (loadingMore || result is null || loaded.Count >= result.MatchedCount || IsDisposed) return;
        loadingMore = true; var asked = generation; var request = query with { Page = pages + 1, PageSize = PageRows };
        more.Text = "Đang đọc thêm…";
        try
        {
            var next = await Api.PostAsync<InvoiceListResult>("api/admin/invoices/search", request);
            if (IsDisposed || asked != generation) return;
            loaded = Distinct([.. loaded, .. next.Items]); pages++;
            Show(reveal: false);
        }
        catch (Exception ex) { if (!IsDisposed) more.Text = "Chưa đọc thêm được: " + Ui.Error(ex); }
        finally { loadingMore = false; }
    }
    private static List<InvoiceListItemDto> Distinct(IEnumerable<InvoiceListItemDto> rows) { var seen = new HashSet<Guid>(); return rows.Where(r => seen.Add(r.Id)).ToList(); }

    private void Show(bool reveal = true)
    {
        if (result is null) return;
        ledger.ByDay = (query.Sort.FirstOrDefault()?.Field ?? "issuedAt") == "issuedAt";
        // A new question starts at its first invoice; a refresh or more rows keep the one being read.
        var keep = fresh ? loaded.FirstOrDefault()?.Id.ToString() : shownId == Guid.Empty ? null : shownId.ToString();
        fresh = false;
        ledger.Fill(loaded, keep, reveal);
        var none = loaded.Count == 0;
        ledger.Visible = !none; listEmpty.Visible = none;
        if (none)
        {
            var narrowed = query.Filter is not null || !string.IsNullOrEmpty(query.QuickSearch) || query.FromInclusive is not null;
            listEmpty.Set(narrowed ? "Không có hóa đơn khớp" : query.Lifecycle == "draft" ? "Không có bản nháp" : "Chưa có hóa đơn",
                narrowed ? "Đổi kỳ, từ khóa hay bộ lọc nâng cao để xem thêm." : "Hóa đơn được lập khi đơn được xác nhận thanh toán.",
                narrowed ? "Xóa mọi bộ lọc" : "", () => _ = ClearAllAsync());
        }
        tally.Text = Kit.N(result.MatchedCount) + " hóa đơn";
        worth.Text = Ui.Money(result.MatchedTotalVnd);
        listCard.Note = "";
        var described = query.Filter is null ? "" : FilterDialog.Describe(query.Filter);
        filterLine.Text = described.Length == 0 ? "" : "Bộ lọc nâng cao: " + described;
        more.Text = loaded.Count < result.MatchedCount ? $"Đã hiện {Kit.N(loaded.Count)}/{Kit.N(result.MatchedCount)} · cuộn xuống để xem thêm" : loaded.Count > PageRows ? $"Đã hiện cả {Kit.N(loaded.Count)} hóa đơn" : "";
        export.Enabled = result.MatchedCount > 0;
        Status.Text = $"Đọc lúc {InvoiceText.Clock(result.ReadAt)}" + (PeriodText() is { Length: > 0 } p ? " · kỳ " + p : "") + (string.IsNullOrEmpty(query.QuickSearch) ? "" : $" · tìm “{query.QuickSearch}”");
        Status.ForeColor = Ui.Muted;
        if (!stacked && ledger.Current is null && loaded.Count > 0) ledger.SelectKey(loaded[0].Id.ToString());
        if (ledger.Current is { } current) { if (current.Id != shownId) _ = LoadSheetAsync(current.Id); else _ = LoadSheetAsync(current.Id, quiet: true); }
        else if (!none && stacked) { } else if (none) { shownId = Guid.Empty; sheet.Set(null); ShowSheet(false); }
        Rearrange();
    }

    private async Task LoadSheetAsync(Guid id, bool quiet = false)
    {
        sheetRead?.Cancel(); sheetRead?.Dispose(); sheetRead = new(); var token = sheetRead.Token;
        if (!quiet && id != shownId) { openOrder.Enabled = exportOne.Enabled = false; }
        try
        {
            var data = await Api.GetAsync<InvoiceDetailDto>("api/invoices/" + id, token);
            if (IsDisposed || token.IsCancellationRequested) return;
            var same = id == shownId; shownId = id;
            sheet.Set(data, keepPlace: same);
            var orderNo = data.Invoice.OrderNo;
            openOrder.Text = openOrder.AccessibleName = orderNo.Length == 0 ? "Mở đơn" : "Mở đơn " + (orderNo.Length > 26 ? orderNo[..10] + "…" + orderNo[^12..] : orderNo);
            openOrder.Enabled = exportOne.Enabled = true;
            ShowSheet(true);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (IsDisposed || token.IsCancellationRequested) return;
            if (id != shownId) { ShowSheet(false); sheetEmpty.Set("Chưa mở được hóa đơn", Ui.Error(ex), "Thử lại", () => _ = LoadSheetAsync(id)); }
        }
    }
    private void ShowSheet(bool on)
    {
        sheet.Visible = openOrder.Visible = exportOne.Visible = on; sheetEmpty.Visible = !on;
        ArrangeSheet();
    }

    // ---- Period ---------------------------------------------------------------------------------------------------

    private static string Iso(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    /// <summary>Reads a bound the server accepts (a VN day, or an instant) back as the VN day it falls in.</summary>
    private static DateTime? DayOf(string? bound, bool exclusive)
    {
        if (string.IsNullOrEmpty(bound)) return null;
        if (DateTime.TryParseExact(bound, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return exclusive ? day.AddDays(-1) : day;
        if (!DateTimeOffset.TryParse(bound, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)) return null;
        var local = InvoiceText.Local(at);
        return exclusive && local.TimeOfDay == TimeSpan.Zero ? local.Date.AddDays(-1) : local.Date;
    }
    /// <summary>Names the period the query holds: one of the presets when it matches one, otherwise chosen days.</summary>
    private void ShowPeriod()
    {
        var today = JournalText.Today;
        var (from, to) = (query.FromInclusive, query.ToExclusive);
        period = from is null && to is null ? "all"
            : from == Iso(today) && to == Iso(today.AddDays(1)) ? "today"
            : from == Iso(today.AddDays(-6)) && to == Iso(today.AddDays(1)) ? "7"
            : from == Iso(new DateTime(today.Year, today.Month, 1)) && to == Iso(today.AddDays(1)) ? "month" : "pick";
        var pick = periods.Items.First(x => x.Key == "pick");
        pick.Text = period == "pick" ? PeriodText() : "Chọn ngày…"; pick.Describe();
        periods.Select(period, false);
    }
    private string PeriodText()
    {
        var a = DayOf(query.FromInclusive, false); var b = DayOf(query.ToExclusive, true);
        if (a is null && b is null) return "";
        string S(DateTime d) => d.ToString(d.Year == JournalText.Today.Year ? "dd/MM" : "dd/MM/yyyy", CultureInfo.InvariantCulture);
        return a is { } x && b is { } y ? (x == y ? S(x) : S(x) + " – " + S(y)) : a is { } only ? "từ " + S(only) : "đến " + S(b!.Value);
    }
    private void SetPeriod(string key, DateTime? start = null, DateTime? end = null)
    {
        var today = JournalText.Today;
        (string? From, string? To) bounds = key switch
        {
            "today" => (Iso(today), Iso(today.AddDays(1))),
            "7" => (Iso(today.AddDays(-6)), Iso(today.AddDays(1))),
            "month" => (Iso(new DateTime(today.Year, today.Month, 1)), Iso(today.AddDays(1))),
            "pick" when start is { } s => (Iso(s), Iso((end ?? s).AddDays(1))),
            _ => (null, null)
        };
        query = query with { FromInclusive = bounds.From, ToExclusive = bounds.To };
        rangeOpen = false; rangeNote.Text = "";
        ShowPeriod(); Rearrange(); _ = Reload();
    }
    private void OpenRange()
    {
        var a = DayOf(query.FromInclusive, false); var b = DayOf(query.ToExclusive, true);
        (fromPick.Value, toPick.Value) = period == "pick" && a is { } x && b is { } y ? (Clamp(x), Clamp(y)) : (JournalText.Today.AddDays(-6), JournalText.Today);
        rangeOpen = true; rangeNote.Text = ""; Rearrange(); fromPick.Focus();
        DateTime Clamp(DateTime d) => d < fromPick.MinDate ? fromPick.MinDate : d > fromPick.MaxDate ? JournalText.Today : d;
    }
    private void ApplyRange()
    {
        var (a, b) = (fromPick.Value.Date, toPick.Value.Date);
        if (a > b) { rangeNote.Text = "Ngày đầu phải trước hoặc bằng ngày cuối."; toPick.Focus(); return; }
        SetPeriod("pick", a, b);
    }

    // ---- Sort, filter, views ---------------------------------------------------------------------------------------

    private static readonly (string Field, string Direction, string Label)[] Sorts = [("issuedAt", "desc", "Mới nhất"), ("issuedAt", "asc", "Cũ nhất"), ("grandTotalVnd", "desc", "Giá trị lớn nhất"), ("grandTotalVnd", "asc", "Giá trị nhỏ nhất"), ("invoiceNo", "asc", "Theo số hóa đơn"), ("invoiceNo", "desc", "Theo số hóa đơn (ngược)")];
    private void ShowSort()
    {
        var s = query.Sort.FirstOrDefault();
        var label = s is null ? "Mới nhất" : Sorts.FirstOrDefault(x => x.Field == s.Field && x.Direction == s.Direction).Label ?? "Mới nhất";
        sort.Text = label + " ▾"; sort.AccessibleName = "Sắp xếp: " + label;
    }
    private void SetSort(string field, string direction)
    {
        query = query with { Sort = [new(field, direction)] };
        ShowSort(); ArrangeList(); _ = Reload();
    }
    private async Task FilterAsync()
    {
        using var busy = Ui.Busy(actions, "Đang tải lựa chọn…");
        try
        {
            var lookups = await Api.GetAsync<JsonElement>("api/admin/lookups"); if (IsDisposed) return;
            using var dialog = new FilterDialog(query.Filter, lookups);
            if (await dialog.ShowDialogAsync(FindForm() ?? (IWin32Window)this) == DialogResult.OK && !IsDisposed) { query = query with { Filter = dialog.Filter }; await Reload(); }
        }
        catch (Exception ex) { if (!IsDisposed) { Status.Text = Ui.Error(ex); Status.ForeColor = Ui.Danger; } }
    }
    private async Task ClearAllAsync()
    {
        typing.Stop(); search.Box.Text = ""; typing.Stop();
        query = new InvoiceQuery { Lifecycle = query.Lifecycle ?? "issued", Page = 1, PageSize = PageRows, Sort = Newest };
        rangeOpen = false; ShowPeriod(); ShowSort(); await Reload();
    }
    private async Task SavedViewsAsync()
    {
        using var dialog = new InvoiceViewsDialog(Api.Actor?.Id ?? "anonymous", query);
        if (await dialog.ShowDialogAsync(FindForm() ?? (IWin32Window)this) != DialogResult.OK || IsDisposed || dialog.SelectedQuery is null) return;
        query = dialog.SelectedQuery with { Page = 1, PageSize = PageRows };
        if (string.IsNullOrEmpty(query.Lifecycle)) query = query with { Lifecycle = "issued" };
        if (query.Sort.Count == 0) query = query with { Sort = Newest };
        typing.Stop(); search.Box.Text = query.QuickSearch ?? ""; typing.Stop();
        lifecycle.Select(query.Lifecycle == "draft" ? "draft" : "issued", false);
        rangeOpen = false; ShowPeriod(); ShowSort(); await Reload();
    }

    // ---- Commands ------------------------------------------------------------------------------------------------

    private async Task ExportAsync()
    {
        if (result is null) return;
        using var busy = Ui.Busy(export, "Đang xuất file…");
        await ExportFlow.RunAsync(FindForm()!, Api, new ExportRequest { Query = query with { Page = 1 }, Formats = ["xlsx", "pdf"], Kind = "list" },
            $"Toàn bộ kết quả: {result.MatchedCount:N0} hóa đơn · {Ui.Money(result.MatchedTotalVnd)}, không chỉ những dòng đang hiện.");
    }
    private async Task ExportOneAsync()
    {
        if (sheet.Data is not { } d) return;
        using var busy = Ui.Busy(exportOne, "Đang xuất…");
        await ExportFlow.RunAsync(FindForm()!, Api, new ExportRequest { InvoiceId = d.Invoice.Id, Kind = "detail", Formats = ["xlsx", "pdf"] }, $"Hóa đơn {d.Invoice.InvoiceNo} · giá trị {Ui.Money(d.Invoice.GrandTotalVnd)}");
    }
    private bool openingOrder;
    private async Task OpenOrderAsync()
    {
        if (sheet.Data is not { } d || openingOrder) return; openingOrder = true;
        try { using var form = new OrderDetailForm(Api, d.Invoice.OrderId.ToString()); await form.ShowDialogAsync(FindForm() ?? (IWin32Window)this); }
        catch (Exception ex) { if (!IsDisposed) Ui.ShowError(FindForm(), ex); }
        finally { openingOrder = false; }
    }

    // ---- Layout --------------------------------------------------------------------------------------------------

    protected override void Arrange(Rectangle area)
    {
        var width = this.Logical(area.Width); var gap = this.S(Compact ? 8 : 14);
        var was = stacked; stacked = width < 900;
        if (was && !stacked) detailOpen = false;
        back.Visible = stacked;
        var showList = !stacked || !detailOpen;
        var listWidth = stacked ? area.Width : this.S(width >= 1300 ? 560 : width >= 1100 ? 500 : 440);
        // One row across the page: the period on the left, issued or draft on the right; the ledger and the sheet start under it.
        var top = area.Top;
        var p = new Size(periods.PreferredWidth, this.S(36)); var l = new Size(lifecycle.PreferredWidth, this.S(36));
        periods.Visible = lifecycle.Visible = showList;
        if (showList)
        {
            if (p.Width + gap + l.Width <= area.Width) { periods.SetBounds(area.Left, top, p.Width, p.Height); lifecycle.SetBounds(area.Right - l.Width, top, l.Width, l.Height); top += p.Height + this.S(8); }
            else { periods.SetBounds(area.Left, top, Math.Min(p.Width, area.Width), p.Height); top += p.Height + this.S(4); lifecycle.SetBounds(area.Left, top, Math.Min(l.Width, area.Width), l.Height); top += l.Height + this.S(8); }
        }
        range.Visible = showList && rangeOpen;
        if (range.Visible) { range.SetBounds(area.Left, top, area.Width, this.S(38)); top += this.S(38) + this.S(8); }
        listCard.Visible = showList; sheetCard.Visible = !stacked || detailOpen;
        if (stacked)
        {
            listCard.SetBounds(area.Left, top, area.Width, Math.Max(this.S(120), area.Bottom - top));
            sheetCard.SetBounds(area.Left, area.Top, area.Width, area.Height);
        }
        else
        {
            listCard.SetBounds(area.Left, top, listWidth, Math.Max(this.S(120), area.Bottom - top));
            sheetCard.SetBounds(area.Left + listWidth + gap, top, area.Width - listWidth - gap, Math.Max(this.S(120), area.Bottom - top));
        }
        ArrangeList(); ArrangeSheet();
    }
    private void ArrangeRange()
    {
        var h = this.S(38); var x = 0; var gap = this.S(8);
        void Put(Control c, int w) { c.SetBounds(x, 0, w, h); x += w + gap; }
        using var g = range.CreateGraphics();
        int Word(Label l) => TextRenderer.MeasureText(g, l.Text, l.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(4);
        rangeFrom.TextAlign = rangeTo.TextAlign = rangeNote.TextAlign = ContentAlignment.MiddleLeft;
        Put(rangeFrom, Word(rangeFrom)); Put(fromFrame, this.S(150)); Put(rangeTo, Word(rangeTo)); Put(toFrame, this.S(150));
        Put(rangeApply, Kit.Fit(rangeApply).Width); Put(rangeClose, Math.Max(this.S(64), Kit.Fit(rangeClose).Width));
        rangeNote.SetBounds(x, 0, Math.Max(0, range.Width - x), h);
    }
    private void ArrangeList()
    {
        if (listCard.Controls.Count == 0 || listCard.Controls.OfType<Panel>().FirstOrDefault(c => c.Controls.Contains(ledger)) is not { } body) return;
        var w = body.Width; var pad = this.S(16); var y = this.S(10);
        // The count and value of everything matched, with the order on the right.
        var s = Kit.Fit(sort);
        sort.SetBounds(w - this.S(12) - s.Width, y + (this.S(36) - s.Height) / 2, s.Width, s.Height);
        using (var g = body.CreateGraphics())
        {
            int M(Label x) => TextRenderer.MeasureText(g, x.Text, x.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.S(6);
            var room = Math.Max(0, sort.Left - pad - this.S(12));
            var tw = Math.Min(M(tally), room); var ww = Math.Min(M(worth), Math.Max(0, room - tw - this.S(14)));
            tally.SetBounds(pad, y + this.S(3), tw, this.S(30)); worth.SetBounds(pad + tw + this.S(14), y + this.S(3), ww, this.S(30));
            worth.TextAlign = ContentAlignment.MiddleLeft; worth.ForeColor = Ui.Primary;
        }
        y += this.S(44);
        var filtered = filterLine.Text.Length > 0;
        filterLine.Visible = clearFilter.Visible = editFilter.Visible = filtered;
        if (filtered)
        {
            var size = Kit.Fit(clearFilter); var edit = Kit.Fit(editFilter);
            clearFilter.SetBounds(w - this.S(12) - size.Width, y, size.Width, size.Height);
            editFilter.SetBounds(clearFilter.Left - this.S(6) - edit.Width, y, edit.Width, size.Height);
            filterLine.SetBounds(pad, y, Math.Max(0, editFilter.Left - pad - this.S(8)), size.Height); filterLine.TextAlign = ContentAlignment.MiddleLeft;
            y += size.Height + this.S(6);
        }
        var foot = more.Text.Length > 0 ? this.S(28) : 0;
        more.Visible = foot > 0; more.TextAlign = ContentAlignment.MiddleLeft;
        ledger.SetBounds(0, y, w, Math.Max(0, body.Height - y - foot)); listEmpty.Bounds = ledger.Bounds;
        if (foot > 0) more.SetBounds(pad, body.Height - foot, Math.Max(0, w - pad * 2), foot);
    }
    private void ArrangeSheet()
    {
        if (sheetCard.Width < 60 || sheetCard.Height < 60) return;
        var inner = Rectangle.FromLTRB(this.S(4), this.S(6), sheetCard.Width - this.S(4), sheetCard.Height - this.S(6));
        var y = inner.Top;
        if (stacked) { var size = Kit.Fit(back); back.SetBounds(this.S(14), y + this.S(4), size.Width, size.Height); y += size.Height + this.S(8); }
        sheetEmpty.SetBounds(inner.Left, y, inner.Width, Math.Max(0, inner.Bottom - y));
        var foot = this.S(56); var footTop = inner.Bottom - foot;
        var e = Kit.Fit(exportOne); var o = Kit.Fit(openOrder);
        exportOne.SetBounds(inner.Right - this.S(14) - e.Width, footTop + (foot - e.Height) / 2, e.Width, e.Height);
        openOrder.SetBounds(exportOne.Left - this.S(8) - o.Width, footTop + (foot - o.Height) / 2, o.Width, o.Height);
        sheet.SetBounds(inner.Left, y, inner.Width, Math.Max(0, footTop - y));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == Keys.Escape && stacked && detailOpen) { detailOpen = false; Rearrange(); ledger.Focus(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool managed)
    {
        if (managed && !disposing) { disposing = true; typing.Stop(); typing.Dispose(); picking.Stop(); picking.Dispose(); sheetRead?.Cancel(); sheetRead?.Dispose(); }
        base.Dispose(managed);
    }
}

internal sealed class InvoiceViewsDialog : Form
{
    private readonly ListBox views=new(){Dock=DockStyle.Fill,DisplayMember=nameof(SavedView.Name),AccessibleName="Chế độ xem đã lưu",BorderStyle=BorderStyle.None};
    private readonly TextBox name=new(){Dock=DockStyle.Top,MaxLength=64,AccessibleName="Tên chế độ xem"};
    private readonly Label status=Ui.Label("Lưu kỳ, từ khóa, bộ lọc nâng cao và cách sắp xếp trên máy này, riêng cho tài khoản của bạn.");
    private readonly List<SavedView> saved=[];
    private readonly string filename;
    private readonly InvoiceQuery current;
    internal InvoiceQuery? SelectedQuery{get;private set;}
    // HiddenColumns is kept so views saved by the old grid still read.
    private sealed record SavedView(string Name,InvoiceQuery Query,List<string>? HiddenColumns=null);
    internal InvoiceViewsDialog(string actorId,InvoiceQuery current)
    {
        this.current=current;
        var account=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(actorId)))[..24];
        filename=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BotZone","views","invoices-"+account+".json");
        Text="Chế độ xem hóa đơn";Size=new Size(620,560);MinimumSize=new Size(480,420);StartPosition=FormStartPosition.CenterParent;
        var apply=Ui.Button("Áp dụng",(_,_)=>{SelectedQuery=(views.SelectedItem as SavedView)?.Query;DialogResult=DialogResult.OK;Close();},true);
        Button? save=null;save=Ui.Button("Lưu chế độ hiện tại",async(_,_)=>{if(string.IsNullOrWhiteSpace(name.Text)){status.Text="Nhập tên cho chế độ xem.";status.ForeColor=Ui.Danger;name.Focus();return;}using var busy=Ui.Busy(save!,"Đang lưu…");try{var label=name.Text.Trim();var existing=saved.FindIndex(v=>v.Name.Equals(label,StringComparison.CurrentCultureIgnoreCase));var item=new SavedView(label,current with { Page=1 });if(existing>=0)saved[existing]=item;else saved.Add(item);await WriteAsync();if(IsDisposed)return;Bind();status.ForeColor=Ui.Muted;status.Text="Đã lưu chế độ xem trên máy này.";}catch(Exception ex){if(!IsDisposed){status.Text=Ui.Error(ex);status.ForeColor=Ui.Danger;}}});
        var remove=Ui.Button("Xóa chế độ đã chọn",async(_,_)=>{if(views.SelectedItem is not SavedView selected)return;try{saved.Remove(selected);await WriteAsync();if(!IsDisposed)Bind();}catch(Exception ex){if(!IsDisposed){status.Text=Ui.Error(ex);status.ForeColor=Ui.Danger;}}});
        var close=Ui.Button("Hủy",(_,_)=>Close());AcceptButton=apply;CancelButton=close;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(20)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));for(var i=2;i<5;i++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(Ui.PageHeader("Chế độ xem","Quyền dữ liệu luôn được API kiểm tra lại."),0,0);layout.Controls.Add(views,0,1);layout.Controls.Add(Ui.Field("Tên chế độ mới / thay thế",name),0,2);layout.Controls.Add(status,0,3);layout.Controls.Add(Ui.Bar(apply,save,remove,close),0,4);Controls.Add(layout);Ui.Prepare(this);
        views.SelectedIndexChanged+=(_,_)=>{if(views.SelectedItem is SavedView selected)name.Text=selected.Name;};
        Shown+=async(_,_)=>{try{if(File.Exists(filename)){var items=JsonSerializer.Deserialize<List<SavedView>>(await File.ReadAllTextAsync(filename),ApiClient.Json);if(IsDisposed)return;if(items is not null)saved.AddRange(items);Bind();}}catch(Exception ex){if(!IsDisposed){status.Text="Chưa đọc được chế độ đã lưu: "+Ui.Error(ex);status.ForeColor=Ui.Danger;}}};
    }
    private void Bind(){views.DataSource=null;views.DataSource=saved.ToList();views.DisplayMember=nameof(SavedView.Name);views.SelectedIndex=-1;}
    private async Task WriteAsync(){Directory.CreateDirectory(Path.GetDirectoryName(filename)!);var temporary=filename+"."+Guid.NewGuid().ToString("N")+".tmp";try{await File.WriteAllTextAsync(temporary,JsonSerializer.Serialize(saved,ApiClient.Json));File.Move(temporary,filename,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}}
}

internal static class ExportFlow
{
    public static async Task RunAsync(IWin32Window owner, ApiClient api, ExportRequest request, string? scope = null)
    { using var progress = new ExportProgressForm(api, request, scope); await progress.ShowDialogAsync(owner); }
}

internal sealed class ExportProgressForm : Form
{
    private readonly ApiClient api;
    private readonly ExportRequest request;
    private readonly CancellationTokenSource cancellation = new();
    private readonly Label status = Ui.Label("Excel và PDF dùng cùng dữ liệu và quyền. Chọn Tạo file để bắt đầu.");
    private readonly FlowLayoutPanel files = Ui.Bar();
    private readonly Button create, close;
    private bool working, resourcesDisposed;

    public ExportProgressForm(ApiClient api, ExportRequest request, string? scope = null)
    {
        this.api = api; this.request = request;
        Text = "Xuất chứng từ BotZone"; StartPosition = FormStartPosition.CenterParent; Size = new Size(840, 560); MinimumSize = new Size(600, 460); AutoScaleMode = AutoScaleMode.Dpi;
        create = Ui.Button("&Tạo Excel / PDF", async (_, _) => await GenerateAsync(), true); close = Ui.Button("Đóng (Esc)", (_, _) => Close()); AcceptButton=create;CancelButton = close;
        var description = Ui.Label(scope ?? (request.Kind == "detail" ? "Chỉ hóa đơn đang xem và các dòng chứng từ liên quan." : "Báo cáo đang hiển thị: cùng kỳ, chỉ tiêu và bộ lọc đã áp dụng.")); description.MaximumSize = new Size(680, 0);
        var note = Ui.Label("Dữ liệu được chốt lại tại thời điểm tạo file. Số lượng, tổng và thời điểm chính thức sẽ hiển thị sau khi API hoàn tất."); note.ForeColor = Ui.Muted; note.MaximumSize = new Size(680, 0);
        var content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var list = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 }; list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var control in new Control[] { description, note }) { list.RowStyles.Add(new RowStyle(SizeType.AutoSize)); list.Controls.Add(control, 0, list.RowCount++); } content.Controls.Add(list);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(20) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));for(var i=2;i<5;i++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        status.BackColor=Ui.Soft;status.Padding=new Padding(12);status.Dock=DockStyle.Top;status.MaximumSize=new Size(740,0);
        layout.Controls.Add(Ui.PageHeader("Xuất chứng từ", "Chọn nơi lưu sau khi file được tạo thành công."), 0, 0); layout.Controls.Add(content, 0, 1);layout.Controls.Add(status,0,2);layout.Controls.Add(files,0,3); layout.Controls.Add(Ui.Bar(create, close), 0, 4); Controls.Add(layout);
        FormClosed += (_, _) => { if(!resourcesDisposed)cancellation.Cancel(); }; Ui.Prepare(this);
    }
    private async Task GenerateAsync()
    {
        if (working) return; working = true; using var busy = Ui.Busy(create, "Đang tạo file…"); status.Text = "Đang đọc dữ liệu và tạo Excel / PDF…"; status.ForeColor = Ui.Muted;
        try
        {
            var result = await api.PostAsync<InvoiceExportResult>("api/invoices/exports", request, cancellation.Token); if (IsDisposed) return;
            status.Text = $"{result.RowCount:N0} hóa đơn · {Ui.Money(result.TotalVnd)}\nDữ liệu lúc {Ui.VietDate(result.ReadAt)}. Chọn từng định dạng để lưu.";
            foreach (var (format, url) in result.Links)
            { Button? save = null; save = Ui.Button("Lưu " + format.ToUpperInvariant(), async (_, _) => await SaveAsync(save!, format, url, result.ExportId)); files.Controls.Add(save); }
            AcceptButton=null;create.Visible = false;files.Controls.OfType<Button>().FirstOrDefault()?.Focus();
        }
        catch (OperationCanceledException) { if (!IsDisposed) status.Text = "Đã ngừng chờ. File chưa được lưu trên máy."; }
        catch (Exception ex) { if (!IsDisposed) { status.Text = Ui.Error(ex); status.ForeColor = Ui.Danger; } }
        finally { working = false; }
    }
    private async Task SaveAsync(Button button, string format, string url, Guid exportId)
    {
        using var save = new SaveFileDialog { Title = "Lưu " + format.ToUpperInvariant(), Filter = format == "pdf" ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx", DefaultExt = format, AddExtension = true, FileName = $"BotZone-{exportId}.{format}", OverwritePrompt = true };
        if (save.ShowDialog(this) != DialogResult.OK) return; using var busy = Ui.Busy(button, "Đang lưu file…");
        try
        {
            await api.DownloadAsync(url, save.FileName, cancellation.Token); if (IsDisposed) return; status.Text = "Đã lưu " + save.FileName; var filename = save.FileName;
            files.Controls.Add(Ui.Button("Mở " + format.ToUpperInvariant(), (_, _) => Open(filename))); files.Controls.Add(Ui.Button("Mở thư mục", (_, _) => Open(Path.GetDirectoryName(filename)!)));
        }
        catch (Exception ex) { if (!IsDisposed) { status.Text = Ui.Error(ex); status.ForeColor = Ui.Danger; } }
    }
    private void Open(string filename)
    {
        try { var application=DocumentLauncher.Open(filename);status.ForeColor=Ui.Muted;status.Text=$"Đã lưu tại {filename}\nĐã gửi yêu cầu mở bằng {application}."; }
        catch(Exception ex){status.ForeColor=Ui.Danger;status.Text=$"Tệp đã lưu tại {filename}\n{ex.Message}";}
    }
    protected override void Dispose(bool disposing) { if (disposing&&!resourcesDisposed) { resourcesDisposed=true;cancellation.Cancel(); cancellation.Dispose(); } base.Dispose(disposing); }
}

