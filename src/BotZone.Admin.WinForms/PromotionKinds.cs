using System.Globalization;

namespace BotZone.Admin.WinForms;

/// <summary>
/// The three kinds of promotion (D156). By order size and by product work on their own at the checkout; a voucher is a
/// code the customer picks. An order can use one of each, in this sequence: product, order, voucher.
/// </summary>
internal static class PromotionKinds
{
    internal const string Order = "order", Voucher = "voucher", Product = "product";
    internal static readonly (string Key, string Text, string Spoken)[] Filter =
        [("all", "Tất cả loại", "Tất cả loại khuyến mãi"), (Order, "Theo hóa đơn", "Khuyến mãi theo mức hóa đơn"), (Voucher, "Voucher", "Khuyến mãi theo voucher"), (Product, "Theo sản phẩm", "Khuyến mãi theo sản phẩm")];
    internal static string Name(string kind) => kind switch { Order => "Theo hóa đơn", Product => "Theo sản phẩm", _ => "Voucher" };
    /// <summary>What the kind does, for the owner choosing one.</summary>
    internal static string Explain(string kind) => kind switch
    {
        Order => "Tiền hàng đạt mức nào thì giỏ tự giảm theo mức đó. Khách không cần nhập mã.",
        Product => "Hạ giá bán của hàng được chọn; web hiện giá gốc gạch ngang. Khách không cần nhập mã.",
        _ => "Khách chọn mã khi thanh toán. Mỗi đơn dùng một voucher, cộng thêm được với hai loại kia."
    };
    /// <summary>Automatic promotions still need a code of their own for reports; customers never type it.</summary>
    internal static bool Automatic(string kind) => kind is Order or Product;
    internal static string SuggestCode(string kind, IReadOnlyCollection<string> taken, DateTime today)
    {
        if (!Automatic(kind)) return "";
        var stem = (kind == Order ? "HD-" : "SP-") + today.ToString("yyMMdd", CultureInfo.InvariantCulture);
        for (var n = 1; ; n++) if ($"{stem}-{n}" is var code && !taken.Contains(code)) return code;
    }
}

/// <summary>The steps of an order promotion: from this much, take off this much. One row per step, lowest first.</summary>
internal sealed class TierEditor : Control
{
    /// <summary>A row as typed.</summary>
    internal sealed record Row(string Min, string Value, string Cap);
    private const int Most = 10;
    private sealed record Line(TextBox Min, TextBox Value, TextBox Cap, Control MinSurface, Control ValueSurface, Control CapSurface, Button Remove);
    private readonly List<Line> lines = [];
    private readonly Label minCaption = Kit.Text("Hóa đơn từ · ₫", Kit.Small, Ui.Muted), valueCaption = Kit.Text("Giảm", Kit.Small, Ui.Muted), capCaption = Kit.Text("Tối đa · ₫", Kit.Small, Ui.Muted), hint = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly Button add;
    private bool percent, filling;
    internal event Action? Changed;
    internal event Action<Control>? Entered;
    internal IReadOnlyList<Row> Rows => lines.Select(l => new Row(l.Min.Text, l.Value.Text, l.Cap.Text)).ToList();
    internal Button AddButton => add;
    internal string HintText => hint.Text;

    internal TierEditor()
    {
        Name = "promotionTiers"; BackColor = Ui.Surface; TabStop = false; AccessibleName = "Các mức hóa đơn"; AccessibleRole = AccessibleRole.Grouping;
        hint.AutoEllipsis = false;
        add = Ui.Button("+ Thêm mức", (_, _) => { AddLine(new("", "", "")); lines[^1].Min.Focus(); Changed?.Invoke(); }); add.Name = "promotionTierAdd";
        Controls.AddRange([minCaption, valueCaption, capCaption, hint, add]);
    }

    internal void Load(IEnumerable<Row> rows)
    {
        filling = true;
        foreach (var l in lines.ToList()) Drop(l);
        foreach (var r in rows.DefaultIfEmpty(new("", "", ""))) AddLine(r);
        filling = false; Renumber(); PerformLayout();
    }
    internal void SetPercent(bool on)
    {
        if (percent == on && valueCaption.Text != "Giảm") return;
        percent = on; valueCaption.Text = on ? "Giảm · %" : "Giảm · ₫"; Renumber(); PerformLayout();
    }
    internal void SetHint(string text, bool bad) { hint.Text = text; hint.ForeColor = bad ? Ui.Danger : Ui.Muted; }
    internal void FocusFirst() => lines[0].Min.Focus();

    private void AddLine(Row row)
    {
        TextBox Box(string text) { var b = new TextBox { Text = text, TextAlign = HorizontalAlignment.Right }; b.TextChanged += (_, _) => { if (!filling) Changed?.Invoke(); }; return b; }
        Control Frame(TextBox b) { var s = Ui.FrameInput(b); s.Dock = DockStyle.None; b.Enter += (_, _) => Entered?.Invoke(s); return s; }
        var min = Box(row.Min); var value = Box(row.Value); var cap = Box(row.Cap); cap.PlaceholderText = "Không giới hạn";
        Line line = null!;
        var remove = Ui.Button("Bỏ", (_, _) => { var i = lines.IndexOf(line); Drop(line); Renumber(); lines[Math.Min(i, lines.Count - 1)].Min.Focus(); Changed?.Invoke(); });
        line = new(min, value, cap, Frame(min), Frame(value), Frame(cap), remove);
        lines.Add(line); Controls.AddRange([line.MinSurface, line.ValueSurface, line.CapSurface, remove]);
        Renumber();
    }
    private void Drop(Line l) { lines.Remove(l); foreach (var c in new Control[] { l.MinSurface, l.ValueSurface, l.CapSurface, l.Remove }) { Controls.Remove(c); c.Dispose(); } }
    private void Renumber()
    {
        var tab = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i]; var n = $"Mức {i + 1}: ";
            l.Min.Name = "tierMin" + i; l.Value.Name = "tierValue" + i; l.Cap.Name = "tierCap" + i; l.Remove.Name = "tierRemove" + i;
            l.Min.AccessibleName = n + "hóa đơn từ (đồng)"; l.Value.AccessibleName = n + (percent ? "giảm (phần trăm)" : "giảm (đồng)"); l.Cap.AccessibleName = n + "giảm tối đa (đồng)"; l.Remove.AccessibleName = $"Bỏ mức {i + 1}";
            l.CapSurface.Visible = percent; l.Remove.Visible = lines.Count > 1;
            foreach (var c in new Control[] { l.MinSurface, l.ValueSurface, l.CapSurface, l.Remove }) c.TabIndex = tab++;
        }
        capCaption.Visible = percent; add.TabIndex = tab; add.Enabled = Enabled && lines.Count < Most;
    }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Renumber(); }

    private static int Tall(string text, int width) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, Kit.Small, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
    internal int Measure(int width) => this.S(24) + lines.Count * this.S(50) + this.S(44) + Tall(hint.Text, width);
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (ClientSize.Width <= 0 || lines.Count == 0) return;
        var gap = this.S(8); var bin = Kit.Fit(lines[0].Remove); var columns = percent ? 3 : 2;
        var each = Math.Min(this.S(220), (ClientSize.Width - bin.Width - gap * columns) / columns);
        int X(int column) => column * (each + gap);
        minCaption.SetBounds(0, 0, each, this.S(22)); valueCaption.SetBounds(X(1), 0, each, this.S(22)); capCaption.SetBounds(X(2), 0, each, this.S(22));
        var y = this.S(24);
        foreach (var l in lines)
        {
            l.MinSurface.SetBounds(0, y, each, this.S(42)); l.ValueSurface.SetBounds(X(1), y, each, this.S(42)); l.CapSurface.SetBounds(X(2), y, each, this.S(42));
            l.Remove.SetBounds(X(columns), y + (this.S(42) - bin.Height) / 2, bin.Width, bin.Height); y += this.S(50);
        }
        var a = Kit.Fit(add); add.SetBounds(0, y, a.Width, a.Height); y += this.S(44);
        hint.SetBounds(0, y, ClientSize.Width, Tall(hint.Text, ClientSize.Width));
    }
}
