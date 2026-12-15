using System.Drawing.Drawing2D;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>
/// One list of goods for a promotion: the goods it applies to, or the goods it leaves out. The owner picks a level
/// (product line, model or sale version), then an item, and adds it; each item shows as a chip that can be removed.
/// The server takes any mix of levels; the checkout gives a discount on a line within the applied goods and not in the
/// left-out ones.
/// </summary>
internal sealed class TargetPicker : Control
{
    internal static string KindWord(string kind) => kind switch { "category" => "Dòng", "variant" => "Phiên bản", _ => "Mẫu" };

    private readonly ComboBox kind = Ui.Combo(new Choice("category", "Dòng sản phẩm"), new Choice("product", "Mẫu sản phẩm"), new Choice("variant", "Phiên bản bán"));
    private readonly ComboBox item = Ui.Combo();
    private readonly Control kindSurface, itemSurface;
    private readonly Button add;
    private readonly Label caption, hint;
    private readonly ScopeChips chips;
    private readonly List<PromotionsView.Target> items = [];
    private JsonElement? lookups;
    private bool filling;
    private string note = "", problem = "";

    /// <summary>True for the goods left out of the discount.</summary>
    internal bool Excluded { get; }
    /// <summary>Whether an item already sits in the other list, so one item is never both applied and left out.</summary>
    internal Func<string, string, bool> TakenElsewhere = (_, _) => false;
    internal event Action? Changed;
    internal IReadOnlyList<PromotionsView.Target> Items => items;
    internal ComboBox KindBox => kind;
    internal ComboBox ItemBox => item;
    internal Button AddButton => add;
    internal ScopeChips Chips => chips;
    internal string HintText => hint.Text;

    internal TargetPicker(string name, string title, bool excluded)
    {
        Name = name; Excluded = excluded; BackColor = Ui.Surface; TabStop = false;
        caption = Kit.Text(title, Kit.Small, Ui.Muted);
        hint = Kit.Text("", Kit.Small, Ui.Muted); hint.AutoEllipsis = false;
        kind.Name = name + "Kind"; kind.AccessibleName = title + ": loại hàng";
        item.Name = name + "Item"; item.AccessibleName = title + ": chọn hàng";
        kindSurface = Ui.FrameInput(kind); kindSurface.Dock = DockStyle.None;
        itemSurface = Ui.FrameInput(item); itemSurface.Dock = DockStyle.None;
        add = Ui.Button(excluded ? "Thêm vào loại trừ" : "Thêm", (_, _) => AddPicked()); add.Name = name + "Add";
        add.AccessibleName = excluded ? "Thêm hàng vào danh sách loại trừ" : "Thêm hàng vào danh sách được giảm";
        chips = new ScopeChips(excluded) { Name = name + "Chips", AccessibleName = title };
        chips.Removed += t => { items.RemoveAll(x => x.Kind == t.Kind && x.Id == t.Id); FillItems(Ui.Selected(item)); Changed?.Invoke(); };
        kind.SelectedIndexChanged += (_, _) => { if (!filling) FillItems(""); };
        item.SelectedIndexChanged += (_, _) => { if (!filling) Refresh(); };
        item.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && add.Enabled) { e.SuppressKeyPress = true; AddPicked(); } };
        Controls.AddRange([caption, kindSurface, itemSurface, add, chips, hint]);
    }

    internal void Load(JsonElement? data, IEnumerable<PromotionsView.Target> start)
    {
        lookups = data; items.Clear(); items.AddRange(start.Select(t => t with { Excluded = Excluded }));
        filling = true; kind.SelectedIndex = Excluded ? 1 : 0; filling = false;
        FillItems("");
    }

    /// <summary>Names from the lookups for the level chosen, without the items already in this list.</summary>
    private void FillItems(string select)
    {
        var level = Ui.Selected(kind); var was = filling; filling = true;
        item.Items.Clear();
        item.Items.Add(new Choice("", level switch { "category" => "Chọn dòng sản phẩm", "variant" => "Chọn phiên bản bán", _ => "Chọn mẫu sản phẩm" }));
        if (lookups is { } data)
        {
            var names = Ui.Rows(data, "products").GroupBy(r => Ui.Text(r, "id")).ToDictionary(g => g.Key, g => Ui.Text(g.First(), "name"));
            IEnumerable<Choice> all = level switch
            {
                "category" => Ui.Rows(data, "categories").Select(r => new Choice(Ui.Text(r, "id"), Ui.Text(r, "name"))).OrderBy(x => x.Label, StringComparer.CurrentCulture),
                "variant" => Ui.Rows(data, "variants").Select(r => new Choice(Ui.Text(r, "id"), Ui.Text(r, "name") + (names.TryGetValue(Ui.Text(r, "product_id"), out var n) ? " · " + n : ""))).OrderBy(x => x.Label, StringComparer.Ordinal),
                _ => names.Select(x => new Choice(x.Key, x.Value)).OrderBy(x => x.Label, StringComparer.CurrentCulture)
            };
            item.Items.AddRange(all.Where(c => c.Value.Length > 0 && !items.Any(t => t.Kind == level && t.Id == c.Value)).Cast<object>().ToArray());
        }
        var index = 0;
        for (var i = 0; i < item.Items.Count; i++) if ((item.Items[i] as Choice)?.Value == select && select.Length > 0) index = i;
        item.SelectedIndex = item.Items.Count > 0 ? index : -1;
        filling = was;
        Refresh();
    }

    private void AddPicked()
    {
        if (item.SelectedItem is not Choice { Value.Length: > 0 } c) return;
        var level = Ui.Selected(kind);
        if (TakenElsewhere(level, c.Value)) { Refresh(); return; }
        items.Add(new(level, c.Value, c.Label, Excluded));
        FillItems("");
        item.Focus();
        Changed?.Invoke();
    }

    /// <summary>The add button and the line under the list, from what is picked and what the page found wrong.</summary>
    internal new void Refresh()
    {
        var level = Ui.Selected(kind);
        var picked = item.SelectedItem as Choice;
        var clash = picked is { Value.Length: > 0 } && TakenElsewhere(level, picked.Value);
        add.Enabled = Enabled && picked is { Value.Length: > 0 } && !clash;
        note = clash ? (Excluded ? "Mục này đang ở danh sách được giảm. Bỏ nó ở đó trước nếu muốn loại trừ." : "Mục này đang ở danh sách loại trừ. Bỏ nó ở đó trước nếu muốn áp dụng.")
            : Excluded ? "Hàng ở đây không được giảm, kể cả khi thuộc dòng hoặc mẫu được giảm." : "Giỏ có hàng thuộc một trong các mục này thì được giảm.";
        chips.Set(items);
        ShowHint();
    }

    /// <summary>A problem from the page's checks replaces the usual line, in red.</summary>
    internal void SetProblem(string text) { problem = text; ShowHint(); }
    private void ShowHint()
    {
        hint.Text = problem.Length > 0 ? problem : note;
        hint.ForeColor = problem.Length > 0 ? Ui.Danger : note.StartsWith("Mục này đang", StringComparison.Ordinal) ? Ui.Warning : Ui.Muted;
        PerformLayout(); Parent?.PerformLayout();
    }

    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); kind.Enabled = item.Enabled = chips.Enabled = Enabled; Refresh(); }

    private static int Tall(string text, int width) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, Kit.Small, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;

    /// <summary>Height for <paramref name="width"/>: caption, the picking row (one line when it fits), the chips, the hint.</summary>
    internal int Measure(int width)
    {
        var oneRow = this.Logical(width) >= 600;
        var pick = oneRow ? this.S(42) : this.S(42) * 2 + this.S(8);
        return this.S(22) + pick + this.S(10) + chips.Measure(width) + this.S(6) + Tall(hint.Text, width);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var w = ClientSize.Width; if (w <= 0) return;
        var y = 0;
        caption.SetBounds(0, y, w, this.S(22)); y += this.S(22);
        var a = Kit.Fit(add); var gap = this.S(8);
        if (this.Logical(w) >= 600)
        {
            var kw = this.S(170); var iw = Math.Max(this.S(120), w - kw - a.Width - gap * 2);
            kindSurface.SetBounds(0, y, kw, this.S(42));
            itemSurface.SetBounds(kw + gap, y, iw, this.S(42));
            add.SetBounds(kw + gap + iw + gap, y + (this.S(42) - a.Height) / 2, a.Width, a.Height);
            y += this.S(42);
        }
        else
        {
            kindSurface.SetBounds(0, y, w, this.S(42)); y += this.S(42) + gap;
            itemSurface.SetBounds(0, y, Math.Max(this.S(80), w - a.Width - gap), this.S(42));
            add.SetBounds(w - a.Width, y + (this.S(42) - a.Height) / 2, a.Width, a.Height);
            y += this.S(42);
        }
        y += this.S(10);
        var ch = chips.Measure(w); chips.SetBounds(0, y, w, ch); y += ch + this.S(6);
        hint.SetBounds(0, y, w, Tall(hint.Text, w));
    }
}

/// <summary>The chosen goods as chips. A click on the cross, or Delete on the focused chip, removes it.</summary>
internal sealed class ScopeChips : Control
{
    private List<PromotionsView.Target> items = [];
    private List<Rectangle> boxes = [];
    private int focused = -1, hover = -1; private bool hoverCross;
    private readonly bool excluded;
    internal event Action<PromotionsView.Target>? Removed;
    internal IReadOnlyList<PromotionsView.Target> Items => items;

    internal ScopeChips(bool excluded)
    {
        this.excluded = excluded;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Ui.Surface; TabStop = true; AccessibleRole = AccessibleRole.List;
    }

    internal static string Label(PromotionsView.Target t) => TargetPicker.KindWord(t.Kind) + ": " + t.Name;

    internal void Set(IEnumerable<PromotionsView.Target> list)
    {
        items = list.Where(t => t.Excluded == excluded).ToList();
        if (focused >= items.Count) focused = items.Count - 1;
        TabStop = items.Count > 0;
        Describe(); Place(Width); Invalidate();
    }

    private void Describe() => AccessibleDescription = items.Count == 0 ? (excluded ? "Không loại trừ mục nào." : "Chưa có mục nào.")
        : string.Join(", ", items.Select(Label)) + (focused >= 0 ? $". Đang chọn {Label(items[focused])}, bấm Delete để bỏ." : ". Mũi tên trái phải để chọn, Delete để bỏ.");

    private int ChipHeight => this.S(30);
    private int Cross => this.S(22);

    /// <summary>Lays the chips out in rows for <paramref name="width"/>; returns the height.</summary>
    private int Place(int width)
    {
        boxes = [];
        if (width <= 0) return 0;
        int x = 0, y = 0, gap = this.S(8);
        foreach (var t in items)
        {
            var text = TextRenderer.MeasureText(Label(t), Kit.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            var w = Math.Min(width, text + this.S(14) + Cross + this.S(6));
            if (x > 0 && x + w > width) { x = 0; y += ChipHeight + gap; }
            boxes.Add(new Rectangle(x, y, w, ChipHeight)); x += w + gap;
        }
        return items.Count == 0 ? this.S(26) : y + ChipHeight;
    }
    internal int Measure(int width) => Place(width) + this.S(2);
    protected override void OnResize(EventArgs e) { base.OnResize(e); Place(Width); }

    private Rectangle CrossOf(Rectangle chip) => new(chip.Right - Cross - this.S(4), chip.Top + (chip.Height - Cross) / 2, Cross, Cross);
    private int At(Point p) { for (var i = 0; i < boxes.Count; i++) if (boxes[i].Contains(p)) return i; return -1; }

    private void Remove(int index)
    {
        if (index < 0 || index >= items.Count || !Enabled) return;
        var t = items[index];
        focused = items.Count == 1 ? -1 : Math.Min(index, items.Count - 2);
        Removed?.Invoke(t);
        if (items.Count == 0 && Parent is { } p) p.SelectNextControl(this, false, true, true, true);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Home or Keys.End || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (items.Count == 0) return;
        int? to = e.KeyCode switch { Keys.Left => focused - 1, Keys.Right => focused + 1, Keys.Home => 0, Keys.End => items.Count - 1, _ => null };
        if (to is { } i) { focused = Math.Clamp(i, 0, items.Count - 1); Describe(); Invalidate(); e.Handled = true; }
        else if (e.KeyCode is Keys.Delete or Keys.Back) { e.Handled = e.SuppressKeyPress = true; Remove(Math.Max(0, focused)); }
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); if (focused < 0 && items.Count > 0) focused = 0; Describe(); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = At(e.Location); var onCross = i >= 0 && CrossOf(boxes[i]).Contains(e.Location);
        if (i == hover && onCross == hoverCross) return;
        hover = i; hoverCross = onCross; Cursor = onCross && Enabled ? Cursors.Hand : Cursors.Default; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; hoverCross = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); if (!Enabled) return;
        var i = At(e.Location); if (i < 0) return;
        if (CrossOf(boxes[i]).Contains(e.Location)) { Remove(i); return; }
        Focus(); focused = i; Describe(); Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        if (items.Count == 0)
        {
            Kit.Draw(g, excluded ? "Không loại trừ mục nào." : "Chưa có mục nào. Chọn loại hàng, chọn hàng rồi bấm Thêm.", Kit.Small, new Rectangle(0, 0, Width, this.S(26)), Ui.Muted);
            return;
        }
        var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        var tone = excluded ? Tone.Bad : Tone.Accent;
        for (var i = 0; i < items.Count && i < boxes.Count; i++)
        {
            var r = boxes[i]; var current = Focused && i == focused;
            using (var path = FieldPaint.Shape(r, this.S(15)))
            {
                using (var fill = new SolidBrush(Enabled ? Kit.Back(tone) : Ui.Paper)) g.FillPath(fill, path);
                using var edge = new Pen(current ? Ui.Focus : i == hover ? Kit.Ink(tone) : Kit.Back(tone), current ? 2f * DeviceDpi / 96f : 1f); g.DrawPath(edge, path);
            }
            var text = new Rectangle(r.Left + this.S(12), r.Top, r.Width - this.S(12) - Cross - this.S(6), r.Height);
            Kit.Draw(g, Label(items[i]), Kit.Small, text, Enabled ? Kit.Ink(tone) : Ui.Muted);
            var x = CrossOf(r);
            if (i == hover && hoverCross && Enabled) using (var back = new SolidBrush(Color.FromArgb(40, Kit.Ink(tone)))) g.FillEllipse(back, x);
            var c = this.S(4); var mid = new Point(x.Left + x.Width / 2, x.Top + x.Height / 2);
            using var pen = new Pen(Enabled ? Kit.Ink(tone) : Ui.Muted, 1.6f * DeviceDpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, mid.X - c, mid.Y - c, mid.X + c, mid.Y + c); g.DrawLine(pen, mid.X + c, mid.Y - c, mid.X - c, mid.Y + c);
        }
        g.SmoothingMode = mode;
    }
}
