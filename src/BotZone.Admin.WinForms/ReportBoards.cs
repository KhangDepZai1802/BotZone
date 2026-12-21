using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

// Báo cáo hoạt động (18): each report answers its own question, so each has its own board. The boards only read the rows the
// report API returns for the period and the role; nothing here computes a figure the server did not give.
internal sealed record ReportData(string Kind, IReadOnlyList<JsonElement> Rows, DateTimeOffset? ReadAt, bool Owner, DateTime From, DateTime To);

internal abstract class ReportBoard : Panel
{
    private bool arranging;
    protected ReportBoard(string name)
    {
        Name = name; BackColor = Ui.Paper; DoubleBuffered = true;
        // A short window scrolls the board as a whole, so a list never shrinks below a few rows; it never scrolls sideways.
        AutoScroll = true;
    }
    internal abstract void Show(ReportData data);
    /// <summary>Places the children from <paramref name="top"/> (the scroll offset) in a client area this wide and high; returns the content height.</summary>
    protected abstract int Arrange(int top, int width, int height);
    protected void Arrange() => PerformLayout();
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent); if (arranging || Width < 40 || Height < 40) return; arranging = true;
        try
        {
            for (var pass = 0; pass < 3; pass++)
            {
                var before = ClientSize.Width; var content = Arrange(AutoScrollPosition.Y, ClientSize.Width, ClientSize.Height);
                var wanted = new Size(0, content > ClientSize.Height + 1 ? content : 0); if (AutoScrollMinSize != wanted) AutoScrollMinSize = wanted;
                // The scroll range is measured before the children move; measure it again so a board that now fits drops its bar.
                AdjustFormScrollbars(true);
                if (ClientSize.Width == before) break;
            }
        }
        finally { arranging = false; }
    }
    protected int Gap => this.S(12);
    /// <summary>Hides the columns named, in order, while the visible ones need more than <paramref name="width"/>; shows them again when there is room.
    /// Only those are touched: a column hidden for another reason (money for a role) stays hidden.</summary>
    protected void FitColumns(DataGridView grid, int width, params string[] drop)
    {
        foreach (var name in drop) if (grid.Columns[name] is { Tag: "narrow" } column) { column.Visible = true; column.Tag = null; }
        foreach (var name in drop)
        {
            if (grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).Sum(c => c.MinimumWidth) + this.S(16) <= width) break;
            if (grid.Columns[name] is { Visible: true } column) { column.Visible = false; column.Tag = "narrow"; }
        }
    }
    protected bool Wide => this.Logical(ClientSize.Width) >= 900;
    protected bool Low => this.Logical(Height) < 520;
    protected static decimal Number(JsonElement row, string key) => InsightCards.Number(row, key);
    protected static string Money(decimal value) => ProductLook.Money(value);
    protected static string Short(decimal value) => ProductLook.Short(value, true);
}

internal static class ReportPaint
{
    internal static readonly Color Returned = ColorTranslator.FromHtml("#C9637E"), Cost = ColorTranslator.FromHtml("#8C8F99"), Profit = ColorTranslator.FromHtml("#2E8B63"), Loss = ColorTranslator.FromHtml("#C0392B"), Care = ColorTranslator.FromHtml("#B07A1E");
    internal static void Bar(Graphics g, Control owner, RectangleF area, Color color, float radius = 3)
    {
        if (area.Width < 1 || area.Height < 1) return; var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(Rectangle.Round(area), owner.S(Math.Min(radius, area.Height / 2)))) using (var fill = new SolidBrush(color)) g.FillPath(fill, path);
        g.SmoothingMode = mode;
    }
    internal static int Width(Graphics g, string text, Font font) => TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
}

/// <summary>Items painted by the board that owns them, one column (a list) or several (cards), with selection, keyboard and a thin scroll bar.</summary>
internal sealed class PaintedList : Control
{
    private readonly SlimBar bar = new(); private int offset, hover = -1, selected = -1, count; private string empty = "";
    internal event Action<int>? Selected; internal event Action<int>? Opened;
    internal Action<Graphics, Rectangle, int, bool, bool>? Painter; internal Func<int, string>? Spoken; internal Func<int, string>? Key;
    internal int Count => count; internal int SelectedIndex => selected;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal int ItemHeight { get; set; } = 56;
    /// <summary>0 lays items out as a list; otherwise as many columns of cards at least this wide as fit.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal int CardWidth { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal int Spacing { get; set; }
    internal PaintedList(string name, string label)
    {
        Name = name; AccessibleName = label; AccessibleRole = AccessibleRole.List; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Controls.Add(bar); bar.Moved += row => ScrollTo(row * Step);
    }
    internal void Set(int items, string emptyText, string? keep = null)
    {
        var key = keep ?? (selected >= 0 && selected < count ? Key?.Invoke(selected) : null);
        count = items; empty = emptyText; hover = -1; selected = -1;
        if (key is not null && Key is not null) for (var i = 0; i < count; i++) if (Key(i) == key) { selected = i; break; }
        if (selected < 0 && count > 0) selected = 0;
        offset = 0; Reveal(); Describe(); Invalidate(); if (selected >= 0) Selected?.Invoke(selected);
    }
    internal void Choose(int index) { if (count == 0) return; index = Math.Clamp(index, 0, count - 1); if (index == selected) return; selected = index; Reveal(); Describe(); Invalidate(); Selected?.Invoke(selected); }
    internal void Redraw() { Describe(); Invalidate(); }
    private int Columns => CardWidth <= 0 ? 1 : Math.Max(1, (Room + this.S(Spacing)) / (this.S(CardWidth) + this.S(Spacing)));
    private int Room => Math.Max(10, Width - this.S(14));
    private int Step => this.S(ItemHeight) + this.S(Spacing);
    internal int ContentHeight => count == 0 ? this.S(96) : (int)Math.Ceiling(count / (double)Columns) * Step - this.S(Spacing);
    internal Rectangle ItemBounds(int index)
    {
        var columns = Columns; var gap = this.S(Spacing); var width = CardWidth <= 0 ? Room : (Room - gap * (columns - 1)) / columns;
        return new Rectangle((index % columns) * (width + gap), (index / columns) * Step - offset, width, this.S(ItemHeight));
    }
    private void ScrollTo(int to) { offset = Math.Clamp(to, 0, Math.Max(0, ContentHeight - Height)); UpdateBar(); Invalidate(); }
    private void UpdateBar() { bar.SetBounds(Width - this.S(12), 0, this.S(12), Height); bar.Set((int)Math.Ceiling(ContentHeight / (double)Math.Max(1, Step)), Math.Max(1, Height / Math.Max(1, Step)), offset / Math.Max(1, Step)); }
    private void Reveal() { if (selected < 0) { UpdateBar(); return; } var box = ItemBounds(selected); if (box.Top < 0) ScrollTo(offset + box.Top); else if (box.Bottom > Height) ScrollTo(offset + box.Bottom - Height); else UpdateBar(); }
    private void Describe() => AccessibleDescription = count == 0 ? empty : selected >= 0 ? $"{selected + 1}/{count}: {Spoken?.Invoke(selected)}" : "";
    private int At(Point p) { for (var i = 0; i < count; i++) if (ItemBounds(i).Contains(p)) return i; return -1; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); ScrollTo(offset); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (count == 0) return; var columns = Columns; var page = Math.Max(1, Height / Math.Max(1, Step)) * columns;
        int? next = e.KeyCode switch { Keys.Up => selected - columns, Keys.Down => selected + columns, Keys.Left => columns > 1 ? selected - 1 : null, Keys.Right => columns > 1 ? selected + 1 : null, Keys.Home => 0, Keys.End => count - 1, Keys.PageUp => selected - page, Keys.PageDown => selected + page, _ => null };
        if (next is int to) { Choose(to); e.Handled = true; }
        else if (e.KeyCode is Keys.Enter or Keys.Space && selected >= 0) { e.Handled = e.SuppressKeyPress = true; Opened?.Invoke(selected); }
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var at = At(e.Location); if (at == hover) return; hover = at; Cursor = at >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); var at = At(e.Location); if (at >= 0) Choose(at); }
    protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); var at = At(e.Location); if (at >= 0) Opened?.Invoke(at); }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (ContentHeight <= Height) return; ScrollTo(offset - Math.Sign(e.Delta) * Step); if (e is HandledMouseEventArgs handled) handled.Handled = true; }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        if (count == 0) { Kit.Draw(g, empty, Kit.Body, new Rectangle(this.S(16), 0, Width - this.S(32), Math.Min(Height, this.S(96))), Ui.Muted, TextFormatFlags.HorizontalCenter); return; }
        for (var i = 0; i < count; i++)
        {
            var box = ItemBounds(i); if (box.Bottom < 0 || box.Top > Height) continue;
            Painter?.Invoke(g, box, i, i == selected, i == hover);
            if (i == selected && Focused && ShowFocusCues) { g.SmoothingMode = SmoothingMode.AntiAlias; using var path = FieldPaint.Shape(Rectangle.Inflate(box, -1, -1), this.S(8)); using var pen = new Pen(Ui.Focus, 2); g.DrawPath(pen, path); g.SmoothingMode = SmoothingMode.Default; }
        }
    }
}

// ───────────────────────────── Tồn kho ─────────────────────────────

internal sealed record StockLine(string Sku, string Name, int Available, int Reserved, int Quarantine, int Lots, decimal Value);

/// <summary>Stock now: one bar for the whole shop, then one line per SKU split into sellable, held for orders and waiting for a check.</summary>
internal sealed class StockBoard : ReportBoard
{
    private readonly Card summary = new() { Name = "stockSummaryCard", Title = "Tồn hiện tại", BodyInset = 12 }, listCard = new() { Name = "stockListCard", Title = "Theo mã phiên bản", BodyInset = 1 };
    private readonly StockBar totals = new() { Name = "stockTotals" };
    private readonly SegmentTabs filter = new() { Name = "stockFilter", AccessibleName = "Lọc mã phiên bản", BackColor = Ui.Paper };
    private readonly KitGrid grid = new("stockLines", "Tồn theo mã phiên bản", height: 58);
    private List<StockLine> lines = []; private bool owner;
    internal IReadOnlyList<StockLine> Lines => lines;
    internal StockBoard() : base("stockBoard")
    {
        summary.SetBody(totals); listCard.SetBody(grid);
        filter.Add("all", "Tất cả"); filter.Add("out", "Hết hàng có thể bán"); filter.Add("check", "Có hàng chờ kiểm tra"); filter.Changed += _ => Fill();
        grid.AddColumn("name", "Sản phẩm", 30, 180); grid.AddColumn("split", "Tồn theo trạng thái", 34, 200, sortable: false);
        grid.AddColumn("available", "Có thể bán", 11, 100, true); grid.AddColumn("reserved", "Đang giữ", 10, 80, true); grid.AddColumn("quarantine", "Chờ kiểm tra", 11, 92, true); grid.AddColumn("value", "Giá trị tồn", 14, 120, true);
        Controls.AddRange([summary, filter, listCard]);
    }
    /// <summary>One line per SKU: lots of one SKU add up; two variants with the same product name stay apart.
    /// A lot counts while it still holds stock: years of sold-out receipts are history, not stock.</summary>
    internal static List<StockLine> Group(IEnumerable<JsonElement> rows) => rows.GroupBy(x => Ui.Text(x, "sku")).Select(g =>
    {
        var name = g.Select(x => Ui.Text(x, "product_name")).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";
        return new StockLine(g.Key, name.Length == 0 ? "Chưa có tên sản phẩm" : name, g.Sum(x => Kit.Int(x, "available")), g.Sum(x => Kit.Int(x, "reserved")), g.Sum(x => Kit.Int(x, "quarantine")), g.Count(Holds), g.Sum(x => Number(x, "stock_value_vnd")));
    }).OrderBy(x => x.Name, StringComparer.Create(ProductLook.Vi, true)).ThenBy(x => x.Sku, StringComparer.Ordinal).ToList();
    internal static bool Holds(JsonElement lot) => Kit.Int(lot, "available") + Kit.Int(lot, "reserved") + Kit.Int(lot, "quarantine") > 0;
    internal override void Show(ReportData data)
    {
        owner = data.Owner; lines = Group(data.Rows);
        var available = lines.Sum(x => x.Available); var reserved = lines.Sum(x => x.Reserved); var quarantine = lines.Sum(x => x.Quarantine);
        totals.Set(("Có thể bán", available, Kit.Available), ("Đang giữ cho đơn", reserved, Kit.Held), ("Chờ kiểm tra", quarantine, Kit.Check));
        summary.Note = $"{lines.Count} mã · {data.Rows.Count(Holds)} lô còn hàng";
        if (owner) summary.SetPill("Giá trị tồn " + Short(lines.Sum(x => x.Value)), Tone.Neutral); else summary.SetPill("", Tone.Neutral);
        grid.Columns["value"]!.Visible = owner;
        filter.SetCount("all", lines.Count); filter.SetCount("out", lines.Count(x => x.Available == 0)); filter.SetCount("check", lines.Count(x => x.Quarantine > 0));
        Fill(); Arrange();
    }
    private void Fill()
    {
        Func<StockLine, bool> keep = filter.Selected switch { "out" => x => x.Available == 0, "check" => x => x.Quarantine > 0, _ => _ => true };
        var shown = lines.Where(keep).ToList();
        var scale = Math.Max(1, lines.Select(x => x.Available + x.Reserved + x.Quarantine).DefaultIfEmpty(0).Max());
        grid.Fill(shown.Select(x => new KitRow(x.Sku, x,
            new KitCell(x.Name, x.Sku + (x.Lots > 0 ? $" · {x.Lots} lô" : " · hết hàng"), Bold: true),
            new KitCell(x.Available == 0 ? "Hết hàng có thể bán" : $"{Kit.N(x.Available)} có thể bán", x.Reserved + x.Quarantine > 0 ? $"giữ {Kit.N(x.Reserved)} · chờ kiểm {Kit.N(x.Quarantine)}" : "", Color: x.Available == 0 ? Ui.Danger : null, Order: x.Available, Bar: new KitBar(scale, (x.Available, Kit.Available), (x.Reserved, Kit.Held), (x.Quarantine, Kit.Check))),
            new KitCell(Kit.N(x.Available), Order: x.Available, Bold: true, Color: x.Available == 0 ? Ui.Danger : null), new KitCell(Kit.N(x.Reserved), Order: x.Reserved, Color: x.Reserved == 0 ? Ui.Muted : null),
            new KitCell(Kit.N(x.Quarantine), Order: x.Quarantine, Color: x.Quarantine == 0 ? Ui.Muted : Kit.Check), new KitCell(owner ? Money(x.Value) : "", Order: x.Value))).ToList());
        note = shown.Count == lines.Count ? $"{lines.Count} mã" : $"{shown.Count} / {lines.Count} mã"; Arrange();
    }
    private string note = "";
    protected override int Arrange(int top, int width, int height)
    {
        var head = this.S(Low ? 100 : 118); summary.SetBounds(0, top, width, head); var y = head + Gap;
        // A short window moves the filter into the list's own header (its counts stand in for the note), so the list keeps
        // its rows; a tall one gives the filter its own line.
        var inside = Low && width >= filter.PreferredWidth + this.S(260); listCard.Note = inside ? "" : note; filter.BackColor = inside ? Ui.Surface : Ui.Paper;
        if (inside) filter.SetBounds(width - filter.PreferredWidth - this.S(14), top + y + this.S(6), filter.PreferredWidth, this.S(36));
        else { filter.SetBounds(0, top + y, Math.Min(width, filter.PreferredWidth), this.S(36)); y += this.S(36) + this.S(8); }
        var list = Math.Max(this.S(inside ? 220 : 300), height - y); listCard.SetBounds(0, top + y, width, list); FitColumns(grid, width, "reserved", "quarantine"); return y + list;
    }
}

// ───────────────────────────── Lãi gộp ─────────────────────────────

internal sealed record MarginLine(string Id, string Name, string Model, int Sold, int Returned, int Net, decimal Revenue, decimal Cost, decimal Margin, decimal Care)
{
    internal static MarginLine From(JsonElement x) => new(Ui.Text(x, "id"), Ui.Text(x, "name"), Ui.Text(x, "model_code"), Kit.Int(x, "sold_quantity"), Kit.Int(x, "returned_quantity"), Kit.Int(x, "net_quantity"), InsightCards.Number(x, "product_net_vnd"), InsightCards.Number(x, "cost_vnd"), InsightCards.Number(x, "gross_margin_vnd"), InsightCards.Number(x, "care_replacement_cost_vnd"));
    internal decimal? Rate => Revenue == 0 ? null : Margin / Revenue * 100;
}

/// <summary>From revenue to gross margin for the whole shop, then which products earn it and which lose it.</summary>
internal sealed class MarginBoard : ReportBoard
{
    private readonly Card bridgeCard = new() { Name = "marginBridgeCard", Title = "Từ doanh thu đến lãi gộp", BodyInset = 12 }, listCard = new() { Name = "marginListCard", Title = "Lãi gộp theo sản phẩm", BodyInset = 1 };
    private readonly MarginBridge bridge = new();
    private readonly PaintedList list = new("marginLines", "Lãi gộp theo sản phẩm") { ItemHeight = 58 };
    private List<MarginLine> lines = []; private decimal scale = 1;
    internal IReadOnlyList<MarginLine> Lines => lines; internal MarginBridge Bridge => bridge;
    internal MarginBoard() : base("marginBoard")
    {
        bridgeCard.SetBody(bridge); listCard.SetBody(list); Controls.AddRange([bridgeCard, listCard]);
        list.Key = i => lines[i].Id; list.Spoken = i => { var x = lines[i]; return $"{x.Name}: lãi gộp {Money(x.Margin)}, doanh thu {Money(x.Revenue)}, giá vốn {Money(x.Cost)}"; };
        list.Painter = PaintLine;
    }
    internal override void Show(ReportData data)
    {
        lines = data.Rows.Select(MarginLine.From).OrderByDescending(x => x.Margin).ThenBy(x => x.Name, StringComparer.Create(ProductLook.Vi, true)).ToList();
        scale = Math.Max(1, lines.Select(x => Math.Abs(x.Margin)).DefaultIfEmpty(0).Max());
        bridge.Set(lines.Sum(x => x.Revenue), lines.Sum(x => x.Cost), lines.Sum(x => x.Care));
        var losing = lines.Count(x => x.Margin < 0);
        listCard.Note = losing > 0 ? $"{lines.Count} sản phẩm · {losing} lỗ" : $"{lines.Count} sản phẩm";
        list.Set(lines.Count, "Không có hàng bán, hàng trả hay xuất kho trong kỳ."); Arrange();
    }
    private void PaintLine(Graphics g, Rectangle box, int i, bool selected, bool hover)
    {
        var x = lines[i]; using (var fill = new SolidBrush(selected ? Ui.Soft : hover ? Ui.Paper : Ui.Surface)) g.FillRectangle(fill, box);
        using (var line = new Pen(Ui.Line)) g.DrawLine(line, box.Left, box.Bottom - 1, box.Right, box.Bottom - 1);
        if (selected) { using var marker = new SolidBrush(Ui.Primary); g.FillRectangle(marker, box.Left, box.Top, list.S(3), box.Height - 1); }
        var pad = list.S(16); var name = (int)(box.Width * .3); var figures = Math.Max(list.S(170), (int)(box.Width * .26)); var chart = new Rectangle(box.Left + pad + name, box.Top, box.Width - pad * 2 - name - figures - list.S(12), box.Height);
        Kit.Draw(g, x.Name, Kit.Strong, new Rectangle(box.Left + pad, box.Top + list.S(8), name - list.S(8), list.S(22)), Ui.Ink);
        Kit.Draw(g, $"{x.Model} · bán {Kit.N(x.Sold)} · trả {Kit.N(x.Returned)}", Kit.Small, new Rectangle(box.Left + pad, box.Top + list.S(30), name - list.S(8), list.S(20)), Ui.Muted);
        // Profit grows right from the axis, loss left; the axis sits in the middle only when some product loses.
        var signed = lines.Any(l => l.Margin < 0); var zero = signed ? chart.Left + chart.Width / 2f : chart.Left; var half = signed ? chart.Width / 2f : chart.Width;
        var length = (float)(Math.Abs(x.Margin) / scale) * half; var barTop = box.Top + box.Height / 2f - list.S(7);
        using (var track = new SolidBrush(Ui.Paper)) g.FillRectangle(track, chart.Left, barTop, chart.Width, list.S(14));
        if (length > 0) ReportPaint.Bar(g, list, new RectangleF(x.Margin < 0 ? zero - Math.Max(list.S(3), length) : zero, barTop, Math.Max(list.S(3), length), list.S(14)), x.Margin < 0 ? ReportPaint.Loss : ReportPaint.Profit);
        if (signed) { using var axis = new Pen(Ui.ControlBorder); g.DrawLine(axis, zero, box.Top + list.S(10), zero, box.Bottom - list.S(10)); }
        var right = new Rectangle(box.Right - pad - figures, box.Top + list.S(8), figures, list.S(22));
        Kit.Draw(g, (x.Margin > 0 ? "+" : "") + Money(x.Margin), Kit.Strong, right, x.Margin < 0 ? ReportPaint.Loss : x.Margin > 0 ? Ui.Success : Ui.Muted, TextFormatFlags.Right);
        Kit.Draw(g, $"DT {Short(x.Revenue)} · GV {Short(x.Cost)}" + (x.Rate is { } rate ? $" · {rate.ToString("0.#", ProductLook.Vi)}%" : ""), Kit.Small, new Rectangle(right.Left - list.S(40), right.Bottom, figures + list.S(40), list.S(20)), Ui.Muted, TextFormatFlags.Right);
    }
    protected override int Arrange(int top, int width, int height)
    {
        if (Wide) { var tall = Math.Max(height, this.S(340)); var left = (int)(width * .36); bridgeCard.SetBounds(0, top, left, tall); listCard.SetBounds(left + Gap, top, width - left - Gap, tall); return tall; }
        var head = this.S(330); bridgeCard.SetBounds(0, top, width, head); var list = Math.Max(this.S(320), height - head - Gap); listCard.SetBounds(0, top + head + Gap, width, list); return head + Gap + list;
    }
}

/// <summary>Revenue, minus cost, equals gross margin; the Care replacement cost is shown apart, as the report keeps it apart.</summary>
internal sealed class MarginBridge : Control
{
    private decimal revenue, cost, care;
    internal (decimal Revenue, decimal Cost, decimal Margin, decimal Care) Figures => (revenue, cost, revenue - cost, care);
    internal MarginBridge() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Chart; AccessibleName = "Từ doanh thu đến lãi gộp"; }
    internal void Set(decimal net, decimal costs, decimal careCost)
    {
        revenue = net; cost = costs; care = careCost;
        AccessibleDescription = $"Doanh thu ròng {ProductLook.Money(revenue)}, giá vốn {ProductLook.Money(cost)}, lãi gộp {ProductLook.Money(revenue - cost)}. Chi phí đổi Care {ProductLook.Money(care)}, trình bày riêng."; Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); var margin = revenue - cost;
        var low = Math.Min(0, Math.Min(margin, revenue)); var high = Math.Max(Math.Max(revenue, 0), Math.Max(margin, care)); if (high == low) high = low + 1;
        var row = Math.Min(this.S(66), Math.Max(this.S(46), (Height - this.S(58)) / 4)); var plot = new Rectangle(this.S(4), 0, Width - this.S(8), Height);
        float X(decimal v) => plot.Left + (float)((v - low) / (high - low)) * plot.Width;
        void Step(int index, string caption, string brief, decimal from, decimal to, string value, Color color, Color ink, bool outline = false)
        {
            // The amount keeps its place; a narrow card says the step in fewer words instead of running into it.
            var y = index * row + this.S(4); var room = plot.Width - TextRenderer.MeasureText(g, value, Kit.Strong, Size.Empty, TextFormatFlags.NoPrefix).Width - this.S(10);
            var text = TextRenderer.MeasureText(g, caption, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width <= room ? caption : brief;
            Kit.Draw(g, text, Kit.Small, new Rectangle(plot.Left, y, Math.Max(1, room), this.S(20)), Ui.Muted, TextFormatFlags.EndEllipsis);
            Kit.Draw(g, value, Kit.Strong, new Rectangle(plot.Left, y, plot.Width, this.S(20)), ink, TextFormatFlags.Right);
            var left = X(Math.Min(from, to)); var right = X(Math.Max(from, to)); var bar = new RectangleF(left, y + this.S(24), Math.Max(this.S(3), right - left), this.S(18));
            if (outline) { g.SmoothingMode = SmoothingMode.AntiAlias; using var path = FieldPaint.Shape(Rectangle.Round(bar), this.S(3)); using var pen = new Pen(color, 1.5f * DeviceDpi / 96f) { DashStyle = DashStyle.Dash }; g.DrawPath(pen, path); g.SmoothingMode = SmoothingMode.Default; }
            else ReportPaint.Bar(g, this, bar, color);
        }
        Step(0, "Doanh thu ròng (sau chứng từ giảm)", "Doanh thu ròng", 0, revenue, ProductLook.Money(revenue), Ui.Primary, Ui.Ink);
        Step(1, "− Giá vốn hàng bán (sau hàng trả về tồn)", "− Giá vốn (sau hàng trả)", revenue, margin, "− " + ProductLook.Money(cost), ReportPaint.Cost, Ui.Ink);
        Step(2, "= Lãi gộp", "= Lãi gộp", 0, margin, ProductLook.Money(margin), margin < 0 ? ReportPaint.Loss : ReportPaint.Profit, margin < 0 ? ReportPaint.Loss : Ui.Success);
        Step(3, "Chi phí đổi máy Care · trình bày riêng, chưa trừ", "Đổi máy Care · chưa trừ", 0, care, ProductLook.Money(care), ReportPaint.Care, Ui.Ink, true);
        if (low < 0) { using var axis = new Pen(Ui.ControlBorder) { DashStyle = DashStyle.Dot }; g.DrawLine(axis, X(0), 0, X(0), row * 4); }
        var rate = revenue == 0 ? "Chưa có doanh thu trong kỳ" : $"Biên lãi gộp {(margin / revenue * 100).ToString("0.#", ProductLook.Vi)}% doanh thu ròng";
        Kit.Draw(g, rate, Kit.SmallStrong, new Rectangle(plot.Left, row * 4 + this.S(10), plot.Width, this.S(22)), margin < 0 ? ReportPaint.Loss : Ui.Ink);
        Kit.Draw(g, "Chưa trừ chi phí vận hành; không phải lợi nhuận cuối cùng.", Kit.Small, new Rectangle(plot.Left, row * 4 + this.S(32), plot.Width, this.S(20)), Ui.Muted);
    }
}

// ───────────────────────────── Sản phẩm bán chạy ─────────────────────────────

/// <summary>Who sells most after returns: the first three on a podium, every product ranked below, and the way to its periods in 17.</summary>
internal sealed class BestSellerBoard : ReportBoard
{
    private readonly Podium podium = new();
    private readonly Card rankCard = new() { Name = "bestRankCard", Title = "Xếp hạng theo số bán sau trả", BodyInset = 1 };
    private readonly KitGrid grid = new("bestSellers", "Xếp hạng sản phẩm bán chạy", height: 58);
    private readonly Button periods;
    private readonly Action<string, int>? openPeriods;
    private List<MarginLine> ranked = []; private int idle; private DateTime to;
    internal IReadOnlyList<MarginLine> Ranked => ranked; internal int Idle => idle; internal Button PeriodsButton => periods;
    internal BestSellerBoard(Action<string, int>? open) : base("bestSellerBoard")
    {
        openPeriods = open;
        periods = Ui.Button("Xem theo kỳ", (_, _) => OpenSelected()); periods.Name = "bestOpenPeriods"; periods.AccessibleDescription = "Mở tab Theo sản phẩm của Thống kê hóa đơn, chọn sẵn sản phẩm này"; periods.Visible = open is not null;
        rankCard.SetBody(grid); rankCard.SetAction(periods); Controls.AddRange([podium, rankCard]);
        grid.AddColumn("rank", "#", 5, 44, sortable: false); grid.AddColumn("name", "Sản phẩm", 26, 170, sortable: false); grid.AddColumn("flow", "Bán · trả", 30, 170, sortable: false);
        grid.AddColumn("revenue", "Doanh thu ròng", 15, 128, true, false); grid.AddColumn("cost", "Giá vốn", 13, 108, true, false); grid.AddColumn("margin", "Lãi gộp", 15, 136, true, false);
        grid.RowSelected += source => { if (source is MarginLine line) podium.Pick(line.Id); periods.Enabled = source is MarginLine; };
        grid.RowOpened += _ => OpenSelected();
        podium.Picked += id => grid.SelectKey(id); podium.Opened += _ => OpenSelected();
    }
    /// <summary>The ranking: products sold or returned in the period, by sold after returns, then by sold, revenue and name.</summary>
    internal static List<MarginLine> Rank(IEnumerable<JsonElement> rows) => rows.Select(MarginLine.From).Where(x => x.Sold != 0 || x.Returned != 0)
        .OrderByDescending(x => x.Net).ThenByDescending(x => x.Sold).ThenByDescending(x => x.Revenue).ThenBy(x => x.Name, StringComparer.Create(ProductLook.Vi, true)).ToList();
    internal override void Show(ReportData data)
    {
        to = data.To; ranked = Rank(data.Rows); idle = data.Rows.Count - ranked.Count;
        var scale = Math.Max(1, ranked.Select(x => Math.Max(x.Sold, x.Returned)).DefaultIfEmpty(0).Max());
        podium.Set(ranked.Take(3).ToList(), scale);
        grid.Fill(ranked.Select((x, i) => new KitRow(x.Id, x,
            new KitCell((i + 1).ToString(CultureInfo.InvariantCulture), Bold: true, Color: i < 3 ? Podium.Medal(i) : Ui.Muted),
            new KitCell(x.Name, x.Model, Bold: true),
            new KitCell($"{Kit.N(x.Net)} sau trả", $"bán {Kit.N(x.Sold)} · trả {Kit.N(x.Returned)}", Bold: true, Bar: new KitBar(scale, (Math.Max(0, x.Net), Ui.Primary), (x.Returned, ReportPaint.Returned))),
            new KitCell(Money(x.Revenue)), new KitCell(Money(x.Cost), Color: Ui.Muted),
            new KitCell((x.Margin > 0 ? "+" : "") + Money(x.Margin), x.Rate is { } rate ? rate.ToString("0.#", ProductLook.Vi) + "%" : "", Color: x.Margin < 0 ? ReportPaint.Loss : x.Margin > 0 ? Ui.Success : Ui.Muted))).ToList());
        rankCard.Note = idle > 0 ? $"{ranked.Count} sản phẩm có bán · {idle} chỉ có xuất kho, xem ở Lãi gộp" : $"{ranked.Count} sản phẩm có bán";
        periods.Enabled = grid.SelectedSource is MarginLine; Arrange();
    }
    internal void OpenSelected() { if (grid.SelectedSource is MarginLine line) openPeriods?.Invoke(line.Id, to.Year); }
    protected override int Arrange(int top, int width, int height)
    {
        var head = ranked.Count == 0 ? 0 : this.S(Low ? 104 : 176); podium.Visible = head > 0; podium.SetBounds(0, top, width, Math.Max(1, head));
        var y = head > 0 ? head + Gap : 0; var list = Math.Max(this.S(Low ? 230 : 300), height - y); rankCard.SetBounds(0, top + y, width, list); FitColumns(grid, width, "cost", "revenue"); return y + list;
    }
}

/// <summary>The three best sellers as cards, each with its sold · returned bar on the scale of the ranking below.</summary>
internal sealed class Podium : Control
{
    private List<MarginLine> top = []; private long scale = 1; private int picked = -1, hover = -1;
    internal event Action<string>? Picked; internal event Action<string>? Opened;
    internal static Color Medal(int rank) => rank switch { 0 => ColorTranslator.FromHtml("#B8860B"), 1 => ColorTranslator.FromHtml("#5E7A99"), _ => ColorTranslator.FromHtml("#A0522D") };
    internal IReadOnlyList<MarginLine> Leaders => top;
    internal Podium() { Name = "bestPodium"; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Paper; AccessibleRole = AccessibleRole.Grouping; AccessibleName = "Ba sản phẩm bán chạy nhất"; }
    internal void Set(List<MarginLine> lines, long max) { top = lines; scale = max; picked = top.Count > 0 ? 0 : -1; AccessibleDescription = string.Join("; ", top.Select((x, i) => $"Hạng {i + 1}: {x.Name}, {x.Net} sản phẩm sau trả")); Invalidate(); }
    internal void Pick(string id) { var index = top.FindIndex(x => x.Id == id); if (index == picked) return; picked = index; Invalidate(); }
    private Rectangle Card(int i) { var gap = this.S(12); var width = (Width - gap * 2) / 3; return new Rectangle(i * (width + gap), 0, width, Height - 1); }
    private int At(Point p) { for (var i = 0; i < top.Count; i++) if (Card(i).Contains(p)) return i; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var at = At(e.Location); if (at == hover) return; hover = at; Cursor = at >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); var at = At(e.Location); if (at < 0) return; picked = at; Invalidate(); Picked?.Invoke(top[at].Id); }
    protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); var at = At(e.Location); if (at >= 0) Opened?.Invoke(top[at].Id); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var compact = this.Logical(Height) < 166;
        for (var i = 0; i < top.Count; i++)
        {
            var x = top[i]; var box = Card(i); var pad = this.S(16);
            using (var path = FieldPaint.Shape(box, this.S(10))) { using var fill = new SolidBrush(i == picked ? Ui.Soft : i == hover ? Motion.Blend(Ui.Surface, Ui.Primary, .03) : Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(i == picked ? Ui.Primary : Ui.Line, i == picked ? 1.6f * DeviceDpi / 96f : 1); g.DrawPath(edge, path); }
            if (this.Logical(Height) < 120) { Tight(g, x, i, box, pad); continue; }
            var badge = new Rectangle(box.Left + pad, box.Top + this.S(14), this.S(30), this.S(30)); using (var medal = new SolidBrush(Medal(i))) g.FillEllipse(medal, badge);
            Kit.Draw(g, (i + 1).ToString(CultureInfo.InvariantCulture), Kit.Strong, badge, Color.White, TextFormatFlags.HorizontalCenter);
            var text = badge.Right + this.S(10); var room = box.Right - pad - text;
            Kit.Draw(g, x.Name, Kit.Section, new Rectangle(text, box.Top + this.S(10), room, this.S(24)), Ui.Ink);
            Kit.Draw(g, x.Model, Kit.Small, new Rectangle(text, box.Top + this.S(32), room, this.S(18)), Ui.Muted);
            var figureTop = box.Top + this.S(compact ? 54 : 62); var figure = Kit.N(x.Net); var figureWidth = ReportPaint.Width(g, figure, Kit.Figure);
            Kit.Draw(g, figure, Kit.Figure, new Rectangle(box.Left + pad - this.S(2), figureTop, figureWidth + this.S(4), this.S(36)), Ui.Ink);
            Kit.Draw(g, "sản phẩm sau trả", Kit.Small, new Rectangle(box.Left + pad + figureWidth + this.S(6), figureTop + this.S(10), box.Width - pad * 2 - figureWidth, this.S(22)), Ui.Muted);
            var bar = new RectangleF(box.Left + pad, figureTop + this.S(42), box.Width - pad * 2, this.S(8)); using (var track = new SolidBrush(Ui.Paper)) g.FillRectangle(track, bar);
            var net = bar.Width * Math.Max(0, x.Net) / scale; var back = bar.Width * x.Returned / scale;
            if (net > 0) ReportPaint.Bar(g, this, new RectangleF(bar.Left, bar.Top, Math.Max(this.S(3), net), bar.Height), Ui.Primary);
            if (back > 0) ReportPaint.Bar(g, this, new RectangleF(bar.Left + net + this.S(2), bar.Top, Math.Max(this.S(3), back), bar.Height), ReportPaint.Returned);
            var line = $"Bán {Kit.N(x.Sold)} · trả {Kit.N(x.Returned)}"; var margin = (x.Margin > 0 ? "Lãi gộp +" : "Lãi gộp ") + ProductLook.Short(x.Margin, true);
            Kit.Draw(g, line, Kit.Small, new Rectangle(box.Left + pad, (int)bar.Bottom + this.S(6), box.Width / 2, this.S(20)), Ui.Muted);
            Kit.Draw(g, margin, Kit.SmallStrong, new Rectangle(box.Left + box.Width / 2, (int)bar.Bottom + this.S(6), box.Width / 2 - pad, this.S(20)), x.Margin < 0 ? ReportPaint.Loss : Ui.Success, TextFormatFlags.Right);
        }
    }
    /// <summary>A short window: rank and name with the margin on one line, the figure with sold · returned on the next, then the bar.</summary>
    private void Tight(Graphics g, MarginLine x, int i, Rectangle box, int pad)
    {
        var badge = new Rectangle(box.Left + pad, box.Top + this.S(10), this.S(24), this.S(24)); using (var medal = new SolidBrush(Medal(i))) g.FillEllipse(medal, badge);
        Kit.Draw(g, (i + 1).ToString(CultureInfo.InvariantCulture), Kit.SmallStrong, badge, Color.White, TextFormatFlags.HorizontalCenter);
        // The name has the first line to itself; the figure, what it is made of (when there is room) and the margin share the second.
        var text = badge.Right + this.S(8); Kit.Draw(g, x.Name, Kit.Strong, new Rectangle(text, box.Top + this.S(10), Math.Max(1, box.Right - pad - text), this.S(24)), Ui.Ink);
        var figureTop = box.Top + this.S(38); var figure = Kit.N(x.Net); var figureWidth = ReportPaint.Width(g, figure, Kit.Figure);
        Kit.Draw(g, figure, Kit.Figure, new Rectangle(box.Left + pad - this.S(2), figureTop, figureWidth + this.S(4), this.S(36)), Ui.Ink);
        var margin = (x.Margin > 0 ? "+" : "") + ProductLook.Short(x.Margin, true); var marginWidth = ReportPaint.Width(g, margin, Kit.SmallStrong);
        Kit.Draw(g, margin, Kit.SmallStrong, new Rectangle(box.Right - pad - marginWidth, figureTop + this.S(10), marginWidth, this.S(22)), x.Margin < 0 ? ReportPaint.Loss : Ui.Success, TextFormatFlags.Right);
        var left = box.Left + pad + figureWidth + this.S(6); var room = box.Right - pad - marginWidth - this.S(8) - left;
        var detail = $"sau trả · bán {Kit.N(x.Sold)} · trả {Kit.N(x.Returned)} · lãi gộp"; if (ReportPaint.Width(g, detail, Kit.Small) > room) detail = $"sau trả · lãi gộp"; if (ReportPaint.Width(g, detail, Kit.Small) > room) detail = "sau trả";
        Kit.Draw(g, detail, Kit.Small, new Rectangle(left, figureTop + this.S(10), Math.Max(1, room), this.S(22)), Ui.Muted);
        var bar = new RectangleF(box.Left + pad, box.Bottom - this.S(16), box.Width - pad * 2, this.S(6)); using (var track = new SolidBrush(Ui.Paper)) g.FillRectangle(track, bar);
        var net = bar.Width * Math.Max(0, x.Net) / scale; var back = bar.Width * x.Returned / scale;
        if (net > 0) ReportPaint.Bar(g, this, new RectangleF(bar.Left, bar.Top, Math.Max(this.S(3), net), bar.Height), Ui.Primary);
        if (back > 0) ReportPaint.Bar(g, this, new RectangleF(bar.Left + net + this.S(2), bar.Top, Math.Max(this.S(3), back), bar.Height), ReportPaint.Returned);
    }
}

// ───────────────────────────── Hiệu quả ưu đãi ─────────────────────────────

internal sealed record PromotionLine(string Id, string Code, int Consumed, int Reserved, int Released, decimal Discount)
{
    internal string Kind { get; init; } = PromotionKinds.Voucher;
    internal string Name { get; init; } = "";
    /// <summary>A voucher is known by its code; an automatic promotion by its name, since nobody types its code.</summary>
    internal string Title => PromotionKinds.Automatic(Kind) && Name.Length > 0 ? Name : Code;
    internal int Total => Consumed + Reserved + Released;
}

/// <summary>One card per code: how many uses stuck, how many are held by open orders and how many came back, and the discount it gave.</summary>
internal sealed class PromotionBoard : ReportBoard
{
    private readonly Card card = new() { Name = "promotionCard", Title = "Khuyến mãi", BodyInset = 12 };
    private readonly PaintedList codes = new("promotionCodes", "Khuyến mãi") { ItemHeight = 128, CardWidth = 272, Spacing = 12 };
    private List<PromotionLine> lines = [];
    internal IReadOnlyList<PromotionLine> Lines => lines;
    internal PromotionBoard() : base("promotionBoard")
    {
        card.SetBody(codes); Controls.Add(card);
        codes.Key = i => lines[i].Id; codes.Painter = PaintCode;
        codes.Spoken = i => { var x = lines[i]; return $"{x.Title}, {PromotionKinds.Name(x.Kind)}: {x.Consumed} lượt dùng, giảm {Money(x.Discount)}, đang giữ {x.Reserved}, đã trả lại {x.Released}"; };
    }
    internal override void Show(ReportData data)
    {
        lines = data.Rows.Select(x => new PromotionLine(Ui.Text(x, "id"), Ui.Text(x, "code_normalized"), Kit.Int(x, "consumed"), Kit.Int(x, "reserved"), Kit.Int(x, "released"), Number(x, "consumed_discount_vnd")) { Kind = Ui.Text(x, "kind") is { Length: > 0 } kind ? kind : PromotionKinds.Voucher, Name = Ui.Text(x, "name") })
            .OrderByDescending(x => x.Consumed).ThenByDescending(x => x.Discount).ThenByDescending(x => x.Total).ThenBy(x => x.Code, StringComparer.Ordinal).ToList();
        card.Note = $"{Kit.N(lines.Sum(x => x.Consumed))} lượt dùng · giảm {Money(lines.Sum(x => x.Discount))} · {Kit.N(lines.Sum(x => x.Reserved))} đang giữ · {Kit.N(lines.Sum(x => x.Released))} đã trả lại";
        codes.Set(lines.Count, "Không có khuyến mãi nào trong kỳ."); Arrange();
    }
    private void PaintCode(Graphics g, Rectangle box, int i, bool selected, bool hover)
    {
        var x = lines[i]; var quiet = x.Total == 0; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = FieldPaint.Shape(Rectangle.Inflate(box, -1, -1), codes.S(10))) { using var fill = new SolidBrush(selected ? Ui.Soft : hover ? Ui.Paper : Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(selected ? Ui.Primary : Ui.Line); g.DrawPath(edge, path); }
        var pad = codes.S(14); var ring = codes.S(62); var circle = new Rectangle(box.Right - pad - ring, box.Top + pad, ring, ring);
        // The ring is the share of this code's uses in the period that stuck; held and returned uses complete it.
        var thick = codes.S(8); var arc = Rectangle.Inflate(circle, -thick / 2, -thick / 2);
        using (var track = new Pen(Ui.Line, thick)) g.DrawEllipse(track, arc);
        float start = -90; foreach (var (value, color) in new[] { (x.Consumed, Ui.Success), (x.Reserved, Kit.Held), (x.Released, ReportPaint.Cost) })
        { if (x.Total == 0 || value == 0) continue; var sweep = 360f * value / x.Total; using var pen = new Pen(color, thick); g.DrawArc(pen, arc, start, Math.Max(2, sweep - (sweep < 360 ? 3 : 0))); start += sweep; }
        Kit.Draw(g, x.Total == 0 ? "—" : $"{x.Consumed * 100 / x.Total}%", Kit.SmallStrong, circle, quiet ? Ui.Muted : Ui.Ink, TextFormatFlags.HorizontalCenter);
        var left = box.Left + pad; var room = circle.Left - left - codes.S(8);
        Kit.Draw(g, x.Title, x.Title == x.Code ? Kit.Code : Kit.Strong, new Rectangle(left, box.Top + codes.S(10), room, codes.S(24)), quiet ? Ui.Muted : Ui.Ink);
        Kit.Draw(g, quiet ? "Chưa có lượt nào" : $"{Kit.N(x.Consumed)} lượt dùng", Kit.Section, new Rectangle(left, box.Top + codes.S(38), room, codes.S(28)), quiet ? Ui.Muted : x.Consumed > 0 ? Ui.Success : Ui.Ink);
        Kit.Draw(g, PromotionKinds.Name(x.Kind) + (x.Discount > 0 ? " · giảm " + Money(x.Discount) : " · chưa giảm tiền"), Kit.Small, new Rectangle(left, box.Top + codes.S(70), box.Width - pad * 2, codes.S(20)), x.Discount > 0 ? Ui.Ink : Ui.Muted);
        var at = left; var y = box.Top + codes.S(94);
        foreach (var (caption, value, color) in new[] { ("Đang giữ", x.Reserved, Kit.Held), ("Đã trả lại", x.Released, ReportPaint.Cost) })
        {
            var text = $"{caption} {Kit.N(value)}"; using (var dot = new SolidBrush(color)) g.FillEllipse(dot, at, y + codes.S(6), codes.S(8), codes.S(8));
            var width = ReportPaint.Width(g, text, Kit.Small); Kit.Draw(g, text, Kit.Small, new Rectangle(at + codes.S(12), y, width + codes.S(4), codes.S(20)), Ui.Muted); at += codes.S(12) + width + codes.S(14);
        }
        g.SmoothingMode = SmoothingMode.Default;
    }
    protected override int Arrange(int top, int width, int height) { var tall = Math.Max(height, this.S(320)); card.SetBounds(0, top, width, tall); return tall; }
}

// ───────────────────────────── Thu cũ ─────────────────────────────

internal sealed record TradeReportRow(string Id, string Customer, string Method, string State, DateTimeOffset? Created, int Items, decimal Credit, decimal Freight);

/// <summary>Where the trade-ins of the period stand along the way to a credit, and the cases of the step picked.</summary>
internal sealed class TradeInBoard : ReportBoard
{
    internal static readonly (string State, string Label)[] MainPath = [("requested", "Khách gửi yêu cầu"), ("received", "Đã nhận máy"), ("inspected", "Đã kiểm định"), ("quoted", "Đã báo giá"), ("contact_pending", "Chờ liên hệ lại"), ("completed", "Hoàn tất, đã cấp số dư")];
    internal static readonly (string State, string Label)[] ExitPath = [("returned", "Đã trả lại máy"), ("exception", "Cần kiểm tra thêm")];
    private readonly Card stageCard = new() { Name = "tradeStageCard", Title = "Hồ sơ theo bước", BodyInset = 8 }, listCard = new() { Name = "tradeListCard", Title = "Hồ sơ trong kỳ", BodyInset = 1 };
    private readonly StageRail rail = new();
    private readonly KitGrid grid = new("tradeCases", "Hồ sơ thu cũ trong kỳ", height: 56);
    private readonly Func<string, string, Task>? openRecord;
    private List<TradeReportRow> cases = [];
    internal IReadOnlyList<TradeReportRow> Cases => cases; internal StageRail Rail => rail;
    internal TradeInBoard(Func<string, string, Task>? open) : base("tradeInBoard")
    {
        openRecord = open; stageCard.SetBody(rail); listCard.SetBody(grid); Controls.AddRange([stageCard, listCard]);
        grid.AddColumn("created", "Tạo lúc", 14, 110); grid.AddColumn("case", "Hồ sơ", 16, 120); grid.AddColumn("method", "Tiếp nhận", 13, 110); grid.AddColumn("state", "Bước", 17, 140);
        grid.AddColumn("items", "Số món", 8, 70, true); grid.AddColumn("credit", "Số dư đã cấp", 15, 120, true); grid.AddColumn("freight", "Phí vận đơn", 13, 104, true);
        rail.Changed += _ => Fill(); grid.RowOpened += source => { if (source is TradeReportRow item && openRecord is not null) _ = openRecord("trade_ins", item.Id); };
    }
    internal override void Show(ReportData data)
    {
        cases = data.Rows.Select(x => new TradeReportRow(Ui.Text(x, "id"), Ui.Text(x, "customer_id"), Ui.Text(x, "reception_method"), Ui.Text(x, "state"), Kit.When(x, "created_at"), Kit.Int(x, "item_count"), Number(x, "issued_credit_vnd"), Number(x, "freight_vnd")))
            .OrderByDescending(x => x.Created).ToList();
        rail.Set(MainPath.Select(p => (p.State, p.Label, cases.Count(c => c.State == p.State))).ToList(), ExitPath.Select(p => (p.State, p.Label, cases.Count(c => c.State == p.State))).ToList());
        stageCard.Note = $"Tại cửa hàng {cases.Count(x => x.Method == "store")} · Gửi từ xa {cases.Count(x => x.Method == "remote")}";
        stageCard.SetPill(cases.Count == 0 ? "" : $"Đã cấp {Short(cases.Sum(x => x.Credit))} · phí vận đơn {Short(cases.Sum(x => x.Freight))}", Tone.Good);
        Fill(); Arrange();
    }
    private void Fill()
    {
        var step = rail.Selected; var shown = step is null ? cases : cases.Where(x => x.State == step).ToList();
        grid.Fill(shown.Select(x => new KitRow(x.Id, x,
            new KitCell(Kit.Day(x.Created), Kit.Waiting(x.Created) is { Length: > 0 } ago ? ago + " trước" : "", Order: x.Created),
            new KitCell(Kit.ShortId(x.Id), x.Customer, Mono: true),
            new KitCell(ModuleView.ValueLabel("reception_method", x.Method)),
            new KitCell(Label(x.State), Pill: x.State switch { "completed" => Tone.Good, "returned" => Tone.Neutral, "exception" => Tone.Bad, "contact_pending" => Tone.Warn, _ => Tone.Info }),
            new KitCell(Kit.N(x.Items), Order: x.Items), new KitCell(x.Credit == 0 ? "—" : Money(x.Credit), Order: x.Credit, Color: x.Credit > 0 ? Ui.Success : Ui.Muted), new KitCell(x.Freight == 0 ? "—" : Money(x.Freight), Order: x.Freight, Color: x.Freight == 0 ? Ui.Muted : null))).ToList());
        listCard.Title = step is null ? "Hồ sơ trong kỳ" : "Hồ sơ · " + Label(step); listCard.Note = step is null ? $"{cases.Count} hồ sơ · bấm đúp để mở" : $"{shown.Count} / {cases.Count} hồ sơ · bấm lại bước để bỏ lọc";
    }
    internal static string Label(string state) => MainPath.Concat(ExitPath).FirstOrDefault(x => x.State == state).Label ?? ModuleView.ValueLabel("state", state);
    protected override int Arrange(int top, int width, int height)
    {
        var head = this.S(Low ? 172 : 236); stageCard.SetBounds(0, top, width, head); var list = Math.Max(this.S(Low ? 160 : 300), height - head - Gap); listCard.SetBounds(0, top + head + Gap, width, list); FitColumns(grid, width, "method", "items", "freight"); return head + Gap + list;
    }
}

/// <summary>Steps of a process as one rail: each step its count and a column scaled to the busiest step; side exits after a divider. A step can be picked to filter.</summary>
internal sealed class StageRail : Control
{
    private List<(string Key, string Label, int Count)> path = [], off = []; private int selected = -1, hover = -1, cursor;
    internal event Action<string?>? Changed;
    internal string? Selected => selected < 0 ? null : All[selected].Key;
    private List<(string Key, string Label, int Count)> All => path.Concat(off).ToList();
    internal IReadOnlyList<(string Key, string Label, int Count)> Steps => All;
    internal StageRail() { Name = "tradeStages"; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); TabStop = true; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.PageTabList; AccessibleName = "Hồ sơ theo bước"; }
    internal void Set(List<(string, string, int)> main, List<(string, string, int)> exits)
    {
        var key = Selected; path = main; off = exits; selected = key is null ? -1 : All.FindIndex(x => x.Key == key); cursor = Math.Clamp(cursor, 0, Math.Max(0, All.Count - 1)); Describe(); Invalidate();
    }
    internal void Select(string? key) { selected = key is null ? -1 : All.FindIndex(x => x.Key == key); Describe(); Invalidate(); Changed?.Invoke(Selected); }
    private void Describe() => AccessibleDescription = string.Join(", ", All.Select(x => $"{x.Label} {x.Count}")) + (Selected is null ? "" : $". Đang lọc: {All[selected].Label}.");
    private Rectangle Slot(int i)
    {
        var divider = off.Count > 0 ? this.S(28) : 0; var cell = (Width - divider) / (float)Math.Max(1, All.Count);
        var x = i < path.Count ? cell * i : cell * i + divider; return new Rectangle((int)x, 0, (int)cell, Height);
    }
    private int At(Point p) { for (var i = 0; i < All.Count; i++) if (Slot(i).Contains(p)) return i; return -1; }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Home or Keys.End || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (All.Count == 0) return;
        if (e.KeyCode is Keys.Left or Keys.Right or Keys.Home or Keys.End) { cursor = Math.Clamp(e.KeyCode switch { Keys.Left => cursor - 1, Keys.Right => cursor + 1, Keys.Home => 0, _ => All.Count - 1 }, 0, All.Count - 1); AccessibleDescription = $"{All[cursor].Label}: {All[cursor].Count} hồ sơ. Enter để lọc."; Invalidate(); e.Handled = true; }
        else if (e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = e.SuppressKeyPress = true; Select(selected == cursor ? null : All[cursor].Key); }
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var at = At(e.Location); if (at == hover) return; hover = at; Cursor = at >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); var at = At(e.Location); if (at < 0) return; cursor = at; Select(selected == at ? null : All[at].Key); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); var all = All; if (all.Count == 0) return; var max = Math.Max(1, all.Max(x => x.Count));
        var column = Math.Max(this.S(24), Height - this.S(84)); var baseLine = this.S(8) + column;
        using (var floor = new Pen(Ui.Line)) g.DrawLine(floor, 0, baseLine, Width, baseLine);
        for (var i = 0; i < all.Count; i++)
        {
            var slot = Slot(i); var step = all[i]; var exit = i >= path.Count; var active = i == selected; var color = exit ? ReportPaint.Cost : i == path.Count - 1 ? ReportPaint.Profit : Kit.Blue;
            if (active || i == hover) { g.SmoothingMode = SmoothingMode.AntiAlias; using var path2 = FieldPaint.Shape(Rectangle.Inflate(slot, -this.S(3), 0), this.S(8)); using var fill = new SolidBrush(active ? Ui.Soft : Ui.Paper); g.FillPath(fill, path2); g.SmoothingMode = SmoothingMode.Default; }
            var width = Math.Min(this.S(54), slot.Width - this.S(28)); var height = step.Count == 0 ? 0 : Math.Max(this.S(4), column * step.Count / (float)max);
            if (height > 0) ReportPaint.Bar(g, this, new RectangleF(slot.Left + (slot.Width - width) / 2f, baseLine - height, width, height), active ? Ui.Primary : color, 4);
            Kit.Draw(g, Kit.N(step.Count), Kit.CompactFigure, new Rectangle(slot.Left, baseLine + this.S(4), slot.Width, this.S(30)), step.Count == 0 ? Ui.Muted : Ui.Ink, TextFormatFlags.HorizontalCenter);
            Kit.Draw(g, step.Label, active ? Kit.SmallStrong : Kit.Small, new Rectangle(slot.Left + this.S(4), baseLine + this.S(34), slot.Width - this.S(8), this.S(36)), active ? Ui.Primary : Ui.Muted, TextFormatFlags.HorizontalCenter);
            if (!exit && i < path.Count - 1) Kit.Chevron(g, this, slot.Right + this.S(2), baseLine + this.S(18), Ui.ControlBorder);
            if (Focused && ShowFocusCues && i == cursor) { using var pen = new Pen(Ui.Focus, 2); g.DrawRectangle(pen, Rectangle.Inflate(slot, -this.S(4), -this.S(1))); }
        }
        if (off.Count > 0) { var x = Slot(path.Count).Left - this.S(14); using var pen = new Pen(Ui.Line) { DashStyle = DashStyle.Dash }; g.DrawLine(pen, x, this.S(8), x, Height - this.S(8)); }
    }
}

// ───────────────────────────── Bảo hành mở rộng ─────────────────────────────

internal sealed record CareReportRow(string Id, string State, string Damage, string Sku, DateTimeOffset? Created, decimal Replacement, decimal Credit);

/// <summary>How the Care claims of the period ended, and which SKUs cost the shop replacements or credit notes.</summary>
internal sealed class CareBoard : ReportBoard
{
    internal static readonly (string Key, string Label, string[] States, Color Color)[] Outcomes =
    [
        ("open", "Đang xử lý", ["requested", "received", "inspected", "repairing", "replace", "refund"], Kit.Blue),
        ("repaired", "Đã sửa xong", ["repaired"], ReportPaint.Profit),
        ("replaced", "Đã đổi máy", ["replaced"], Ui.Primary),
        ("refunded", "Đã hoàn tiền", ["refunded"], ReportPaint.Care),
        ("rejected", "Từ chối", ["rejected"], ReportPaint.Loss),
        ("closed", "Đã đóng", ["closed"], ReportPaint.Cost),
    ];
    private readonly Card outcomeCard = new() { Name = "careOutcomeCard", Title = "Hồ sơ kết thúc ra sao", BodyInset = 12 }, costCard = new() { Name = "careCostCard", Title = "Chi phí theo mã phiên bản", BodyInset = 1 };
    private readonly OutcomeRing ring = new();
    private readonly KitGrid grid = new("careCosts", "Chi phí Care theo mã phiên bản", height: 58);
    private List<CareReportRow> cases = [];
    internal IReadOnlyList<CareReportRow> Cases => cases; internal OutcomeRing Ring => ring;
    internal CareBoard() : base("careBoard")
    {
        outcomeCard.SetBody(ring); costCard.SetBody(grid); Controls.AddRange([outcomeCard, costCard]);
        grid.AddColumn("sku", "Mã phiên bản", 26, 150); grid.AddColumn("claims", "Hồ sơ", 32, 190); grid.AddColumn("cost", "Chi phí cửa hàng", 42, 190, sortable: false);
    }
    internal override void Show(ReportData data)
    {
        cases = data.Rows.Select(x => new CareReportRow(Ui.Text(x, "id"), Ui.Text(x, "state"), Ui.Text(x, "damage_kind"), Ui.Text(x, "sku"), Kit.When(x, "created_at"), Number(x, "replacement_cost_vnd"), Number(x, "credit_note_vnd"))).ToList();
        var openSteps = new[] { ("requested", "chờ nhận"), ("received", "chờ kiểm"), ("inspected", "chờ quyết"), ("repairing", "đang sửa"), ("replace", "chờ đổi"), ("refund", "chờ hoàn") }.Select(s => (s.Item2, cases.Count(c => c.State == s.Item1))).Where(s => s.Item2 > 0);
        ring.Set(Outcomes.Select(o => (o.Label, cases.Count(c => o.States.Contains(c.State)), o.Color, o.Key == "open" ? string.Join(" · ", openSteps.Select(s => $"{s.Item1} {s.Item2}")) : "")).ToList(),
            string.Join(" · ", cases.GroupBy(x => x.Damage).OrderByDescending(x => x.Count()).Select(x => $"{ModuleView.ValueLabel("damage_kind", x.Key)} {x.Count()}")));
        var bySku = cases.GroupBy(x => x.Sku).Select(g => (Sku: g.Key, Count: g.Count(), Outcomes: string.Join(" · ", Outcomes.Select(o => (o.Label, n: g.Count(c => o.States.Contains(c.State)))).Where(o => o.n > 0).OrderByDescending(o => o.n).Take(2).Select(o => $"{o.n} {o.Label.ToLowerInvariant()}")), Replacement: g.Sum(x => x.Replacement), Credit: g.Sum(x => x.Credit)))
            .OrderByDescending(x => x.Replacement + x.Credit).ThenByDescending(x => x.Count).ThenBy(x => x.Sku, StringComparer.Ordinal).ToList();
        var scale = (long)Math.Max(1, bySku.Select(x => x.Replacement + x.Credit).DefaultIfEmpty(0).Max());
        grid.Fill(bySku.Select(x => new KitRow(x.Sku, x,
            new KitCell(x.Sku, Bold: true), new KitCell($"{x.Count} hồ sơ", x.Outcomes, Order: x.Count),
            new KitCell(x.Replacement + x.Credit == 0 ? "Chưa tốn chi phí" : Money(x.Replacement + x.Credit), x.Replacement + x.Credit == 0 ? "" : $"đổi máy {Short(x.Replacement)} · chứng từ giảm {Short(x.Credit)}", Color: x.Replacement + x.Credit == 0 ? Ui.Muted : null, Bold: x.Replacement + x.Credit > 0, Order: x.Replacement + x.Credit, Bar: new KitBar(scale, ((long)x.Replacement, Ui.Primary), ((long)x.Credit, ReportPaint.Care))))).ToList());
        costCard.Note = $"Đổi máy {Short(cases.Sum(x => x.Replacement))} · chứng từ giảm {Short(cases.Sum(x => x.Credit))}";
        outcomeCard.Note = $"{cases.Count} hồ sơ tạo trong kỳ"; Arrange();
    }
    protected override int Arrange(int top, int width, int height)
    {
        if (Wide) { var tall = Math.Max(height, this.S(Low ? 340 : 440)); var left = (int)(width * (this.Logical(width) < 1200 ? .45 : .4)); outcomeCard.SetBounds(0, top, left, tall); costCard.SetBounds(left + Gap, top, width - left - Gap, tall); return tall; }
        var head = this.S(330); outcomeCard.SetBounds(0, top, width, head); var list = Math.Max(this.S(300), height - head - Gap); costCard.SetBounds(0, top + head + Gap, width, list); return head + Gap + list;
    }
}

/// <summary>A ring of outcomes with the total in the middle and a written legend: every share has its number in words too.</summary>
internal sealed class OutcomeRing : Control
{
    private List<(string Label, int Count, Color Color, string Detail)> parts = []; private string footer = "";
    internal IReadOnlyList<(string Label, int Count, Color Color, string Detail)> Parts => parts;
    internal OutcomeRing() { Name = "careOutcomes"; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Chart; AccessibleName = "Hồ sơ Care theo kết quả"; }
    internal void Set(List<(string, int, Color, string)> values, string damage) { parts = values; footer = damage; AccessibleDescription = string.Join(", ", parts.Select(x => $"{x.Label} {x.Count}")) + (footer.Length > 0 ? ". Loại hư hỏng: " + footer : ""); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var total = parts.Sum(x => x.Count);
        var side = this.Logical(Width) >= 400; var diameter = Math.Min(this.S(176), side ? Math.Min(Width * 2 / 5, Height - this.S(40)) : Math.Min(Width - this.S(20), this.S(150)));
        var circle = new Rectangle(this.S(6), this.S(6), diameter, diameter); var thick = Math.Max(this.S(14), diameter / 6); var arc = Rectangle.Inflate(circle, -thick / 2, -thick / 2);
        using (var track = new Pen(Ui.Line, thick)) g.DrawEllipse(track, arc);
        float start = -90; foreach (var part in parts) { if (total == 0 || part.Count == 0) continue; var sweep = 360f * part.Count / total; using var pen = new Pen(part.Color, thick); g.DrawArc(pen, arc, start, sweep - (sweep < 360 ? 1.5f : 0)); start += sweep; }
        Kit.Draw(g, Kit.N(total), Kit.Figure, new Rectangle(circle.Left, circle.Top + diameter / 2 - this.S(26), diameter, this.S(34)), Ui.Ink, TextFormatFlags.HorizontalCenter);
        Kit.Draw(g, "hồ sơ", Kit.Small, new Rectangle(circle.Left, circle.Top + diameter / 2 + this.S(6), diameter, this.S(20)), Ui.Muted, TextFormatFlags.HorizontalCenter);
        var left = side ? circle.Right + this.S(22) : this.S(6); var y = side ? this.S(4) : circle.Bottom + this.S(12); var width = Width - left - this.S(6);
        foreach (var part in parts)
        {
            using (var dot = new SolidBrush(part.Color)) g.FillEllipse(dot, left, y + this.S(7), this.S(10), this.S(10));
            Kit.Draw(g, part.Label, Kit.Body, new Rectangle(left + this.S(18), y, width - this.S(70), this.S(24)), part.Count == 0 ? Ui.Muted : Ui.Ink);
            Kit.Draw(g, Kit.N(part.Count), Kit.Strong, new Rectangle(left, y, width, this.S(24)), part.Count == 0 ? Ui.Muted : Ui.Ink, TextFormatFlags.Right);
            y += this.S(24);
            if (part.Detail.Length > 0)
            {
                var room = new Size(Math.Max(40, width - this.S(18)), 0); var height = TextRenderer.MeasureText(g, part.Detail, Kit.Small, room, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                TextRenderer.DrawText(g, part.Detail, Kit.Small, new Rectangle(left + this.S(18), y - this.S(2), room.Width, height), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix); y += height;
            }
            y += this.S(6);
        }
        if (footer.Length > 0) { var at = Math.Max(y + this.S(8), side ? circle.Bottom + this.S(16) : y); Kit.Draw(g, "Loại hư hỏng", Kit.SmallStrong, new Rectangle(this.S(6), at, Width - this.S(12), this.S(20)), Ui.Muted); Kit.Draw(g, footer, Kit.Small, new Rectangle(this.S(6), at + this.S(20), Width - this.S(12), this.S(20)), Ui.Ink); }
    }
}
