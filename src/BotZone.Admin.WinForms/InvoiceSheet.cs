using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

internal static class InvoiceText
{
    private static readonly TimeSpan Vn = TimeSpan.FromHours(7);
    internal static string Payment(string state) => state switch { "paid" => "Đã thu đủ", "partially_paid" => "Thu một phần", "refunded" => "Đã hoàn", "partially_refunded" => "Hoàn một phần", "unpaid" => "Chưa thu", _ => state };
    internal static Tone PaymentTone(string state) => state switch { "paid" => Tone.Good, "partially_paid" or "unpaid" => Tone.Warn, "partially_refunded" => Tone.Info, _ => Tone.Neutral };
    internal static string Tender(string kind) => kind switch { "cash_demo" => "Tiền đã thu", "store_credit" => "Số dư mua hàng", "banking" => "Chuyển khoản", "momo" => "MoMo", "visa" => "Thẻ Visa", "cod" => "Thu tiền khi giao", _ => kind };
    internal static string State(string state) => state switch
    {
        "success" => "Thành công", "failed" => "Thất bại", "pending" => "Đang chờ", "completed" => "Đã xong", "issued" => "Đã phát hành",
        "consumed" => "Đã dùng", "void" or "voided" or "cancelled" => "Đã hủy", "expired" => "Hết hạn", _ => ModuleView.ValueLabel("status", state)
    };
    internal static Tone StateTone(string state) => state switch { "success" or "completed" or "consumed" => Tone.Good, "failed" or "void" or "voided" or "cancelled" or "expired" => Tone.Bad, "pending" => Tone.Warn, _ => Tone.Info };
    internal static long L(string? value) => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
    internal static long L(JsonElement row, string key) => L(Ui.Text(row, key));
    internal static string Money(long value) => Ui.Money(value.ToString(CultureInfo.InvariantCulture));
    internal static string Minus(long value) => value == 0 ? Money(0) : "−" + Money(Math.Abs(value));
    internal static DateTimeOffset Local(DateTimeOffset at) => at.ToOffset(Vn);
    internal static string Clock(DateTimeOffset? at) => at is { } a ? Local(a).ToString("HH:mm", CultureInfo.InvariantCulture) : "";
    internal static string Date(DateTimeOffset? at) => at is { } a ? Local(a).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "";
    /// <summary>"Trời Đêm · 512GB": the words a variant is sold under, without flags such as fixture: true.</summary>
    internal static string Variant(JsonElement variant) => variant.ValueKind != JsonValueKind.Object ? ""
        : string.Join(" · ", variant.EnumerateObject().Where(p => p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number).Select(p => p.Value.ToString()).Where(x => x.Length > 0));
}

/// <summary>
/// One invoice as a sheet of paper, read top to bottom (D107): who and when, the items first, the totals, a bar of what
/// was collected and given back, then every receipt, credit note, refund and payment attempt in time order. Drawn, with
/// its own scroll bar; the same sheet sits in the invoice page and in the invoice dialog other pages open.
/// </summary>
internal sealed class InvoiceSheet : Control
{
    private readonly SlimBar bar = new();
    private InvoiceDetailDto? data;
    private int offset, content;
    private readonly Dictionary<string, Rectangle> regions = [];

    internal InvoiceSheet(string name)
    {
        Name = name; AccessibleName = "Hóa đơn"; AccessibleRole = AccessibleRole.Document; TabStop = true; BackColor = Ui.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        bar.BackColor = Ui.Surface; Controls.Add(bar); bar.Moved += y => { offset = y; Invalidate(); };
    }

    internal InvoiceDetailDto? Data => data;
    /// <summary>Where each part of the sheet sits, in the sheet's own coordinates before scrolling; the checks read the order.</summary>
    internal IReadOnlyDictionary<string, Rectangle> Regions => regions;
    internal int ContentHeight => content;
    internal int Offset => offset;
    /// <summary>How many receipts, credit notes, refunds and payment attempts the sheet lists, and the payment sentence under the bar.</summary>
    internal int MoveCount { get; private set; }
    internal string Verdict { get; private set; } = "";

    internal void Set(InvoiceDetailDto? invoice, bool keepPlace = false)
    {
        var same = keepPlace && data is not null && invoice is not null && data.Invoice.Id == invoice.Invoice.Id;
        data = invoice; if (!same) offset = 0;
        if (invoice is null) { AccessibleName = "Hóa đơn"; AccessibleDescription = ""; }
        else
        {
            var inv = invoice.Invoice;
            AccessibleName = "Hóa đơn " + inv.InvoiceNo;
            AccessibleDescription = string.Join(". ", new[] { inv.CustomerName, InvoiceText.Payment(inv.PaymentStatus), "giá trị " + Ui.Money(inv.GrandTotalVnd), Kit.N(invoice.Items.Count) + " dòng hàng" });
        }
        Measure(); Invalidate();
    }

    private void Measure()
    {
        if (!IsHandleCreated || Width < 40) return;
        using var g = CreateGraphics();
        content = data is null ? 0 : Render(g, false);
        Clamp();
    }
    private void Clamp()
    {
        offset = Math.Clamp(offset, 0, Math.Max(0, content - Height));
        bar.SetBounds(Width - this.S(12), 0, this.S(12), Height); bar.Set(content, Height, offset);
    }
    internal void ScrollTo(int y) { offset = y; Clamp(); Invalidate(); }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Measure(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Measure(); }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); ScrollTo(offset - Math.Sign(e.Delta) * this.S(64)); if (e is HandledMouseEventArgs h) h.Handled = true; }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var step = this.S(48); var page = Math.Max(step, Height - this.S(60));
        int? to = e.KeyCode switch { Keys.Up => offset - step, Keys.Down => offset + step, Keys.PageUp => offset - page, Keys.PageDown => offset + page, Keys.Home => 0, Keys.End => content, _ => null };
        if (to is { } y) { ScrollTo(y); e.Handled = true; }
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        if (data is null) return;
        Render(g, true);
        if (Focused && ShowFocusCues) { using var pen = new Pen(Ui.Primary, Math.Max(1f, this.S(1.5f))); g.DrawRectangle(pen, 1, 1, Width - 3, Height - 3); }
    }

    private static readonly Font Title = new("Segoe UI Semibold", 15f), Big = new("Segoe UI Semibold", 13f);
    private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

    /// <summary>Lays the sheet out for the current width and, when <paramref name="paint"/>, draws it. Returns the height it needs.</summary>
    private int Render(Graphics g, bool paint)
    {
        regions.Clear();
        var d = data!; var inv = d.Invoice;
        var pad = this.S(22); var left = pad; var right = Width - pad - this.S(8); var width = Math.Max(this.S(120), right - left);
        var narrow = this.Logical(width) < 520; var low = this.Logical(Height) < 460;
        // Painting draws everything moved up by the scroll offset (TextRenderer ignores a Graphics transform); regions stay unscrolled.
        var shift = paint ? offset : 0;
        var y = this.S(16) - shift;
        void Region(string key, Rectangle r) => regions[key] = r with { Y = r.Y + shift };
        int Text(string text, Font font, Rectangle area, Color color, TextFormatFlags align = TextFormatFlags.Left)
        {
            if (text.Length == 0) return 0;
            var h = TextRenderer.MeasureText(g, text, font, new Size(Math.Max(1, area.Width), int.MaxValue), Wrap | align).Height;
            if (paint) TextRenderer.DrawText(g, text, font, new Rectangle(area.Left, area.Top, area.Width, h), color, Wrap | align);
            return h;
        }
        int W(string text, Font font) => text.Length == 0 ? 0 : TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        void Line(int at) { if (paint) { using var pen = new Pen(Ui.Line); g.DrawLine(pen, left, at, right, at); } }
        void Caption(string text) { Text(text, Kit.SmallStrong, new Rectangle(left, y, width, this.S(20)), Ui.Muted); y += this.S(24); }

        // Head: the number and its state, the value on the right, then when, which order and who answers for it.
        var head = y;
        var value = Ui.Money(inv.GrandTotalVnd); var vw = W(value, Big);
        var pill = inv.Lifecycle == "draft" ? "Bản nháp" : InvoiceText.Payment(inv.PaymentStatus); var pillTone = inv.Lifecycle == "draft" ? Tone.Warn : InvoiceText.PaymentTone(inv.PaymentStatus);
        var pw = W(pill, Kit.SmallStrong) + this.S(24);
        var titleRoom = Math.Max(this.S(60), width - vw - this.S(24) - pw - this.S(10));
        var tw = Math.Min(W(inv.InvoiceNo ?? "", Title), titleRoom);
        if (paint)
        {
            Kit.Draw(g, inv.InvoiceNo ?? "", Title, new Rectangle(left, y, tw, this.S(32)), Ui.Ink);
            Kit.Pill(g, this, pill, pillTone, left + tw + this.S(10), y + this.S(16));
            Kit.Draw(g, value, Big, new Rectangle(right - vw, y + this.S(1), vw, this.S(28)), Ui.Ink, TextFormatFlags.Right);
        }
        y += this.S(32);
        var caption = "giá trị hóa đơn"; var cw = W(caption, Kit.Small);
        if (paint) Kit.Draw(g, caption, Kit.Small, new Rectangle(right - cw, y - this.S(2), cw, this.S(18)), Ui.Muted, TextFormatFlags.Right);
        var staffCode = Ui.Text(inv.StaffSnapshot, "staffCode", "staff_code");
        var when = inv.IssuedAt is { } at ? "Phát hành " + InvoiceText.Clock(at) + " · " + JournalText.Day(InvoiceText.Local(at).Date) : "Chưa phát hành";
        var meta = string.Join(" · ", new[] { when, inv.OrderNo.Length > 0 ? "đơn " + inv.OrderNo : "", inv.StaffName.Length > 0 ? "phụ trách " + inv.StaffName + (staffCode.Length > 0 ? " (" + staffCode + ")" : "") : "" }.Where(x => x.Length > 0));
        var gapAround = this.S(low ? 8 : 14);
        y += Text(meta, Kit.Small, new Rectangle(left, y, Math.Max(this.S(60), width - cw - this.S(16)), 0), Ui.Muted) + gapAround;
        Region("head", Rectangle.FromLTRB(left, head, right, y));
        Line(y); y += gapAround;

        // Who bought, and where it went.
        var parties = y;
        var email = Ui.Text(inv.CustomerSnapshot, "email"); var phone = Ui.Text(inv.CustomerSnapshot, "phone");
        var recipient = Ui.Text(inv.AddressSnapshot, "recipient", "name"); var recipientPhone = Ui.Text(inv.AddressSnapshot, "phone");
        var address = string.Join(", ", new[] { Ui.Text(inv.AddressSnapshot, "addressLine", "address_line", "address"), Ui.Text(inv.AddressSnapshot, "ward"), Ui.Text(inv.AddressSnapshot, "province", "city") }.Where(x => x.Length > 0));
        int Party(Rectangle col, string label, string name, string line1, string line2)
        {
            var top = col.Top;
            top += Text(label, Kit.SmallStrong, new Rectangle(col.Left, top, col.Width, 0), Ui.Muted) + this.S(4);
            top += Text(name.Length > 0 ? name : "—", Kit.Strong, new Rectangle(col.Left, top, col.Width, 0), Ui.Ink) + this.S(2);
            top += Text(line1, Kit.Small, new Rectangle(col.Left, top, col.Width, 0), Ui.Ink);
            top += Text(line2, Kit.Small, new Rectangle(col.Left, top, col.Width, 0), Ui.Muted);
            return top - col.Top;
        }
        var buyer = string.Join(" · ", new[] { email, phone }.Where(x => x.Length > 0));
        if (low)
        {
            // Short of height: one line each, so the items come into view sooner.
            int Inline(string label, string text)
            {
                var lw = this.S(narrow ? 0 : 74);
                if (paint && !narrow) Kit.Draw(g, label, Kit.SmallStrong, new Rectangle(left, y + this.S(1), lw, this.S(20)), Ui.Muted);
                return Text(narrow ? label + "  " + text : text, Kit.Small, new Rectangle(left + lw, y, width - lw, 0), Ui.Ink) + this.S(4);
            }
            y += Inline("KHÁCH", string.Join(" · ", new[] { inv.CustomerName, buyer }.Where(x => x.Length > 0)));
            y += Inline("GIAO TỚI", string.Join(" · ", new[] { recipient, recipientPhone, address }.Where(x => x.Length > 0)));
            y -= this.S(6);
        }
        else if (narrow)
        {
            y += Party(new Rectangle(left, y, width, 0), "KHÁCH HÀNG", inv.CustomerName, buyer, "") + this.S(12);
            y += Party(new Rectangle(left, y, width, 0), "GIAO TỚI", recipient + (recipientPhone.Length > 0 ? " · " + recipientPhone : ""), address, "");
        }
        else
        {
            var half = (width - this.S(24)) / 2;
            var a = Party(new Rectangle(left, y, half, 0), "KHÁCH HÀNG", inv.CustomerName, buyer, "");
            var b = Party(new Rectangle(left + half + this.S(24), y, half, 0), "GIAO TỚI", recipient + (recipientPhone.Length > 0 ? " · " + recipientPhone : ""), address, "");
            y += Math.Max(a, b);
        }
        y += low ? gapAround : this.S(16);
        Region("parties", Rectangle.FromLTRB(left, parties, right, y));
        Line(y); y += gapAround;

        // The items, first of everything that has a number: what was sold, how many, at what price.
        var itemsTop = y;
        if (!low) Caption("CÁC MÓN · " + Kit.N(d.Items.Count) + " dòng");
        var amountCol = this.S(130); var priceCol = narrow ? 0 : this.S(120); var qtyCol = narrow ? 0 : this.S(44);
        var nameRight = right - amountCol - priceCol - qtyCol - this.S(narrow ? 12 : 16);
        if (paint)
        {
            Kit.Draw(g, low ? "Các món · " + Kit.N(d.Items.Count) + " dòng" : "Mặt hàng", low ? Kit.SmallStrong : Kit.Small, new Rectangle(left, y, nameRight - left, this.S(20)), Ui.Muted);
            if (!narrow)
            {
                Kit.Draw(g, "SL", Kit.Small, new Rectangle(right - amountCol - priceCol - qtyCol, y, qtyCol, this.S(20)), Ui.Muted, TextFormatFlags.Right);
                Kit.Draw(g, "Đơn giá", Kit.Small, new Rectangle(right - amountCol - priceCol, y, priceCol, this.S(20)), Ui.Muted, TextFormatFlags.Right);
            }
            Kit.Draw(g, "Thành tiền", Kit.Small, new Rectangle(right - amountCol, y, amountCol, this.S(20)), Ui.Muted, TextFormatFlags.Right);
        }
        y += this.S(24); Line(y); y += this.S(10);
        // What later documents did to each line: credit notes by invoice line, store credit planned by order line.
        var noted = new Dictionary<string, (int Quantity, List<string> Codes)>();
        foreach (var note in d.CreditNotes)
        {
            var code = Ui.Text(note, "credit_note_no");
            if (note.TryGetProperty("items", out var lines) && lines.ValueKind == JsonValueKind.Array)
                foreach (var line in lines.EnumerateArray())
                {
                    var id = Ui.Text(line, "invoiceItemId", "invoice_item_id"); if (id.Length == 0) continue;
                    var entry = noted.TryGetValue(id, out var e) ? e : (0, new List<string>());
                    noted[id] = (entry.Item1 + Kit.Int(line, "quantity"), entry.Item2.Contains(code) ? entry.Item2 : [.. entry.Item2, code]);
                }
        }
        var credit = d.Units.GroupBy(u => Ui.Text(u, "order_item_id")).ToDictionary(x => x.Key, x => x.Sum(u => InvoiceText.L(u, "credit_planned_vnd")));
        foreach (var item in d.Items.OrderBy(i => i.LineNo))
        {
            var child = item.LineType == "warranty" || item.ParentInvoiceItemId is not null;
            var x = left + (child ? this.S(18) : 0);
            if (child && paint) Kit.Draw(g, "↳", Kit.Small, new Rectangle(left, y, this.S(18), this.S(22)), Ui.Muted);
            var top = y;
            var nameHeight = Text(item.Name, Kit.Strong, Rectangle.FromLTRB(x, y, nameRight, y), Ui.Ink);
            if (paint)
            {
                Kit.Draw(g, Ui.Money(item.NetAmountVnd), Kit.Strong, new Rectangle(right - amountCol, y, amountCol, this.S(22)), Ui.Ink, TextFormatFlags.Right);
                if (!narrow)
                {
                    Kit.Draw(g, Kit.N(item.Quantity), Kit.Body, new Rectangle(right - amountCol - priceCol - qtyCol, y, qtyCol, this.S(22)), Ui.Ink, TextFormatFlags.Right);
                    Kit.Draw(g, Ui.Money(item.UnitPriceVnd), Kit.Body, new Rectangle(right - amountCol - priceCol, y, priceCol, this.S(22)), Ui.Ink, TextFormatFlags.Right);
                }
            }
            y += Math.Max(nameHeight, this.S(22));
            var detail = Rectangle.FromLTRB(x, y, narrow ? right : nameRight, y);
            var kind = item.LineType == "warranty" ? "Bảo hành mở rộng" : "";
            var first = string.Join(" · ", new[] { narrow ? Kit.N(item.Quantity) + " × " + Ui.Money(item.UnitPriceVnd) : "", kind, InvoiceText.Variant(item.Variant), item.Sku }.Where(s => s.Length > 0));
            y += Text(first, Kit.Small, detail with { Y = y }, Ui.Muted);
            if (item.Serials.Count > 0) y += Text("Số máy / IMEI: " + string.Join(", ", item.Serials), Kit.Small, detail with { Y = y }, Ui.Muted);
            var voucher = InvoiceText.L(item.VoucherDiscountVnd); var points = InvoiceText.L(item.PointsDiscountVnd);
            var paidByCredit = credit.TryGetValue(item.OrderItemId.ToString(), out var c) ? c : 0;
            var money = string.Join(" · ", new[] { voucher > 0 ? "khuyến mãi " + InvoiceText.Minus(voucher) : "", points > 0 ? "giảm điểm " + InvoiceText.Minus(points) : "", paidByCredit > 0 ? "trả bằng số dư " + InvoiceText.Money(paidByCredit) : "" }.Where(s => s.Length > 0));
            if (money.Length > 0) y += Text(char.ToUpper(money[0], CultureInfo.GetCultureInfo("vi-VN")) + money[1..], Kit.Small, detail with { Y = y }, Ui.Success);
            if (noted.TryGetValue(item.Id.ToString(), out var n) && n.Quantity > 0)
                y += Text($"Đã lập chứng từ giảm cho {Kit.N(Math.Min(n.Quantity, item.Quantity))}/{Kit.N(item.Quantity)} · {string.Join(", ", n.Codes)}", Kit.Small, detail with { Y = y }, Ui.Warning);
            y += this.S(10);
            Region("item:" + item.LineNo, Rectangle.FromLTRB(left, top, right, y));
            Line(y); y += this.S(10);
        }
        if (d.Items.Count == 0) { y += Text("Hóa đơn chưa có dòng hàng.", Kit.Small, new Rectangle(left, y, width, 0), Ui.Muted) + this.S(10); }
        Region("items", Rectangle.FromLTRB(left, itemsTop, right, y));

        // Totals, right-aligned under the amounts: before discount, the discount and its codes, the invoice, what credit notes took off.
        var totalsTop = y;
        var boxWidth = Math.Min(width, this.S(380)); var boxLeft = right - boxWidth;
        var codes = d.Promotions.Select(p => Ui.Text(p, "kind") is "order" or "product" ? Ui.Text(p, "name", "code_normalized") : "mã " + Ui.Text(p, "code_normalized")).Where(x => x is not ("" or "mã ")).Distinct().ToList();
        var discount = InvoiceText.L(inv.DiscountTotalVnd); var notes = InvoiceText.L(inv.CreditNoteTotalVnd);
        void Total(string label, string amount, Font font, Color color, int gapAfter = 6)
        {
            var aw = W(amount, font);
            var h = Text(label, font == Kit.Strong || font == Big ? Kit.Strong : Kit.Body, new Rectangle(boxLeft, y, Math.Max(this.S(40), boxWidth - aw - this.S(12)), 0), font == Big ? Ui.Ink : Ui.Muted);
            if (paint) Kit.Draw(g, amount, font, new Rectangle(right - aw, y - (font == Big ? this.S(3) : 0), aw, Math.Max(h, this.S(24))), color, TextFormatFlags.Right);
            y += Math.Max(h, this.S(22)) + this.S(gapAfter);
        }
        Total("Trước giảm", Ui.Money(inv.SubtotalVnd), Kit.Body, Ui.Ink);
        if (discount > 0) Total("Giảm giá" + (codes.Count > 0 ? " · " + string.Join(", ", codes) : ""), InvoiceText.Minus(discount), Kit.Body, Ui.Success);
        Total("Tổng hóa đơn", Ui.Money(inv.GrandTotalVnd), Big, Ui.Ink, notes > 0 ? 6 : 2);
        if (notes > 0)
        {
            Total("Chứng từ giảm", InvoiceText.Minus(notes), Kit.Body, Ui.Warning);
            Total("Sau điều chỉnh", Ui.Money(inv.NetVnd), Kit.Strong, Ui.Ink, 2);
        }
        y += this.S(12);
        Region("totals", Rectangle.FromLTRB(boxLeft, totalsTop, right, y));
        Line(y); y += this.S(14);

        // Payment: one bar of the invoice value; what was collected and kept, what was given back, what is still owed.
        var payTop = y;
        Caption("THANH TOÁN");
        var received = InvoiceText.L(inv.ReceivedVnd); var refunded = InvoiceText.L(inv.RefundedVnd); var net = InvoiceText.L(inv.NetVnd); var grand = InvoiceText.L(inv.GrandTotalVnd);
        var kept = received - refunded; var owed = Math.Max(0, net - kept);
        var scale = Math.Max(1, Math.Max(grand, received));
        var track = new Rectangle(left, y, width, this.S(10));
        if (paint)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var back = new SolidBrush(Ui.Paper)) using (var path = FieldPaint.Shape(track, track.Height / 2)) g.FillPath(back, path);
            int X(long v) => track.Left + (int)Math.Round((double)Math.Clamp(v, 0, scale) / scale * track.Width);
            var state = g.Save();
            using (var clip = FieldPaint.Shape(track, track.Height / 2)) g.SetClip(clip);
            if (kept > 0) using (var b = new SolidBrush(Ui.Success)) g.FillRectangle(b, Rectangle.FromLTRB(track.Left, track.Top, X(kept), track.Bottom));
            if (refunded > 0) using (var b = new HatchBrush(HatchStyle.WideUpwardDiagonal, Ui.Success, Kit.Back(Tone.Good))) g.FillRectangle(b, Rectangle.FromLTRB(X(Math.Max(0, kept)), track.Top, X(received), track.Bottom));
            if (owed > 0) using (var b = new SolidBrush(Kit.Back(Tone.Warn))) g.FillRectangle(b, Rectangle.FromLTRB(X(Math.Max(0, kept)), track.Top, X(Math.Max(0, kept) + owed), track.Bottom));
            g.Restore(state);
            if (notes > 0 && net < scale) { var mx = X(net); using var pen = new Pen(Ui.Ink, Math.Max(1f, this.S(1.5f))); g.DrawLine(pen, mx, track.Top - this.S(3), mx, track.Bottom + this.S(3)); }
            g.SmoothingMode = SmoothingMode.Default;
        }
        y = track.Bottom + this.S(10);
        var legend = new List<(string Text, Color Mark, bool Hatch)> { ("Đã thu " + InvoiceText.Money(received), Ui.Success, false) };
        if (refunded > 0) legend.Add(("Đã hoàn " + InvoiceText.Money(refunded), Ui.Success, true));
        if (owed > 0) legend.Add(("Chưa thu " + InvoiceText.Money(owed), Ui.Warning, false));
        if (notes > 0 && net < scale) legend.Add(("Vạch: sau điều chỉnh " + InvoiceText.Money(net), Ui.Ink, false));
        var lx = left; var ly = y; var lh = this.S(22);
        foreach (var (text, mark, hatch) in legend)
        {
            var tw2 = W(text, Kit.Small) + this.S(18);
            if (lx > left && lx + tw2 > right) { lx = left; ly += lh; }
            if (paint)
            {
                var sq = new Rectangle(lx, ly + this.S(6), this.S(10), this.S(10));
                if (hatch) { using var b = new HatchBrush(HatchStyle.WideUpwardDiagonal, mark, Kit.Back(Tone.Good)); g.FillRectangle(b, sq); }
                else if (mark == Ui.Ink) { using var p = new Pen(Ui.Ink, Math.Max(1f, this.S(1.5f))); g.DrawLine(p, sq.Left + sq.Width / 2, sq.Top - this.S(2), sq.Left + sq.Width / 2, sq.Bottom + this.S(2)); }
                else { using var b = new SolidBrush(mark == Ui.Warning ? Kit.Back(Tone.Warn) : mark); g.FillRectangle(b, sq); if (mark == Ui.Warning) { using var p = new Pen(Ui.Warning); g.DrawRectangle(p, sq); } }
                Kit.Draw(g, text, Kit.Small, new Rectangle(lx + this.S(16), ly, tw2, lh), Ui.Ink);
            }
            lx += tw2 + this.S(14);
        }
        y = ly + lh + this.S(2);
        var balance = kept - net;
        var verdict = inv.Lifecycle == "draft" ? ("Bản nháp: chưa thu tiền theo hóa đơn này.", Ui.Muted)
            : balance > 0 ? ($"Còn phải hoàn {InvoiceText.Money(balance)}: đã giảm {InvoiceText.Money(notes)} nhưng mới hoàn {InvoiceText.Money(refunded)}.", Ui.Warning)
            : balance < 0 ? (received == 0 ? "Chưa thu tiền theo hóa đơn này." : $"Còn phải thu {InvoiceText.Money(-balance)} so với giá trị sau điều chỉnh.", Ui.Warning)
            : ("Tiền thu và tiền hoàn đã khớp với giá trị sau điều chỉnh.", Ui.Success);
        Verdict = verdict.Item1;
        y += Text(verdict.Item1, Kit.Small, new Rectangle(left, y, width, 0), verdict.Item2) + this.S(14);
        Region("payment", Rectangle.FromLTRB(left, payTop, right, y));
        Line(y); y += this.S(14);

        // Money and documents in time order.
        var movesTop = y;
        var notesById = d.CreditNotes.ToDictionary(n => Ui.Text(n, "id"), n => Ui.Text(n, "credit_note_no"));
        var moves = new List<(DateTimeOffset? At, string Title, string Code, string Line, string Amount, Color AmountColor, string State, Tone StateTone)>();
        foreach (var a in d.Attempts)
            moves.Add((Kit.When(a, "created_at"), "Yêu cầu thanh toán", "", InvoiceText.Tender(Ui.Text(a, "method")), InvoiceText.Money(InvoiceText.L(a, "requested_amount_vnd")), Ui.Muted, InvoiceText.State(Ui.Text(a, "status")), InvoiceText.StateTone(Ui.Text(a, "status"))));
        foreach (var r in d.Receipts)
            moves.Add((Kit.When(r, "received_at"), "Thu tiền", "", InvoiceText.Tender(Ui.Text(r, "tender_kind")), "+" + InvoiceText.Money(InvoiceText.L(r, "amount_vnd")), Ui.Success, "", Tone.Neutral));
        foreach (var n in d.CreditNotes)
        {
            var from = Ui.Text(n, "return_request_id").Length > 0 ? "từ hồ sơ trả hàng" : Ui.Text(n, "warranty_claim_id").Length > 0 ? "từ hồ sơ BotZone Care" : Ui.Text(n, "shipment_id").Length > 0 ? "từ vận đơn" : "";
            moves.Add((Kit.When(n, "issued_at"), "Chứng từ giảm", Ui.Text(n, "credit_note_no"), string.Join(" · ", new[] { Ui.Text(n, "reason"), from }.Where(x => x.Length > 0)), InvoiceText.Minus(InvoiceText.L(n, "total_vnd")), Ui.Warning, InvoiceText.State(Ui.Text(n, "status")), InvoiceText.StateTone(Ui.Text(n, "status"))));
        }
        foreach (var r in d.Refunds)
        {
            var tenders = r.TryGetProperty("allocations", out var al) && al.ValueKind == JsonValueKind.Array ? al.EnumerateArray().Select(x => InvoiceText.Tender(Ui.Text(x, "tenderKind", "tender_kind"))).Where(x => x.Length > 0).Distinct().ToList() : [];
            var forNote = notesById.TryGetValue(Ui.Text(r, "credit_note_id"), out var cn) && cn.Length > 0 ? "cho " + cn : "";
            moves.Add((Kit.When(r, "completed_at") ?? Kit.When(r, "created_at"), "Hoàn tiền", "", string.Join(" · ", new[] { string.Join(", ", tenders), forNote }.Where(x => x.Length > 0)), InvoiceText.Minus(InvoiceText.L(r, "amount_vnd")), Ui.Ink, InvoiceText.State(Ui.Text(r, "status")), InvoiceText.StateTone(Ui.Text(r, "status"))));
        }
        MoveCount = moves.Count;
        Caption("DÒNG TIỀN VÀ CHỨNG TỪ · " + Kit.N(moves.Count));
        if (moves.Count == 0) y += Text("Chưa có yêu cầu thanh toán, khoản thu hay chứng từ nào.", Kit.Small, new Rectangle(left, y, width, 0), Ui.Muted) + this.S(8);
        var timeCol = this.S(narrow ? 0 : 92);
        foreach (var m in moves.OrderBy(m => m.At ?? DateTimeOffset.MaxValue))
        {
            var top = y; var x = left + timeCol + (narrow ? 0 : this.S(12));
            var aw = W(m.Amount, Kit.Strong);
            if (paint)
            {
                if (!narrow)
                {
                    Kit.Draw(g, InvoiceText.Clock(m.At), Kit.SmallStrong, new Rectangle(left, y, timeCol, this.S(20)), Ui.Ink);
                    Kit.Draw(g, InvoiceText.Date(m.At), Kit.Small, new Rectangle(left, y + this.S(20), timeCol, this.S(20)), Ui.Muted);
                }
                Kit.Draw(g, m.Amount, Kit.Strong, new Rectangle(right - aw, y, aw, this.S(22)), m.AmountColor, TextFormatFlags.Right);
            }
            var titleRoom2 = Math.Max(0, right - aw - this.S(14) - x);
            var t2 = Math.Min(W(m.Title, Kit.Strong), titleRoom2);
            if (paint)
            {
                Kit.Draw(g, m.Title, Kit.Strong, new Rectangle(x, y, t2, this.S(22)), Ui.Ink);
                var codeRoom = titleRoom2 - t2 - this.S(10);
                if (m.Code.Length > 0 && codeRoom > this.S(40)) Kit.Draw(g, Kit.TrimCode(g, m.Code, Kit.Body, codeRoom), Kit.Body, new Rectangle(x + t2 + this.S(10), y, codeRoom, this.S(22)), Ui.Primary);
            }
            y += this.S(22);
            var pillW = m.State.Length > 0 ? W(m.State, Kit.SmallStrong) + this.S(24) : 0;
            var lineText = (narrow && m.At is not null ? InvoiceText.Clock(m.At) + " " + InvoiceText.Date(m.At) + (m.Line.Length > 0 ? " · " : "") : "") + m.Line;
            var lh2 = Text(lineText, Kit.Small, new Rectangle(x, y, Math.Max(this.S(40), right - x - (pillW > 0 ? pillW + this.S(12) : 0)), 0), Ui.Muted);
            if (paint && pillW > 0) Kit.Pill(g, this, m.State, m.StateTone, right, y + this.S(10), rightAligned: true);
            y += Math.Max(Math.Max(lh2, pillW > 0 ? this.S(22) : 0), narrow ? 0 : this.S(20)) + this.S(10);
            if (!narrow) y = Math.Max(y, top + this.S(48));
        }
        Region("moves", Rectangle.FromLTRB(left, movesTop, right, y));

        // The small print: the rate the order was priced at, and when this sheet was read.
        y += this.S(6); Line(y); y += this.S(10);
        var rate = InvoiceText.L(inv.ExchangeRateVnd);
        var foot = string.Join(" · ", new[] { rate > 0 ? "Tỷ giá lúc mua " + InvoiceText.Money(rate) + " / USD" : "", "Đọc lúc " + InvoiceText.Clock(d.ReadAt) + " " + InvoiceText.Date(d.ReadAt) }.Where(x => x.Length > 0));
        y += Text(foot, Kit.Small, new Rectangle(left, y, width, 0), Ui.Muted) + this.S(18);
        return y + shift;
    }

    protected override void Dispose(bool disposing) { if (disposing) bar.Dispose(); base.Dispose(disposing); }
}
