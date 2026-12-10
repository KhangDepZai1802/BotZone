namespace BotZone.Admin.WinForms;

/// <summary>Message and actions of the record on screen. Pinned, so it never scrolls out of reach.</summary>
internal sealed class ActionFooter : Panel
{
    private readonly List<(Button Button, bool Shown)> buttons = [];
    internal Notice Notice { get; }
    internal ActionFooter(string name) { BackColor = Ui.Surface; Notice = new Notice(name + "Notice"); Controls.Add(Notice); }
    private Control? editor;
    private Func<int, int>? editorHeight;
    /// <summary>Optional input kept beside the actions it feeds, e.g. the note a decision needs.</summary>
    internal void SetEditor(Control control, Func<int, int> height) { editor = control; editorHeight = height; Controls.Add(control); }
    /// <summary>False when the panel is too short: the page then shows the editor with the scrolling facts.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool EditorPinned { get; set; } = true;
    internal T Add<T>(T button) where T : Button { button.Margin = Padding.Empty; buttons.Add((button, false)); button.Visible = false; Controls.Add(button); return button; }
    internal void Show(Button button, bool on)
    {
        var index = buttons.FindIndex(x => x.Button == button);
        buttons[index] = (button, on);
        button.Visible = on;
    }
    internal bool IsShown(Button button) => buttons.Any(x => x.Button == button && x.Shown);
    /// <summary>0 stretches each row of buttons to the full width (a side panel); otherwise no button is wider than this, in logical pixels (a full page).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int MaxButtonWidth { get; set; }
    private bool divider;
    /// <summary>A hairline on top while the facts above run on under the footer, so a cut line reads as "more below".</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Divider { get => divider; set { if (divider == value) return; divider = value; Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (!divider) return; using var pen = new Pen(Ui.Line); e.Graphics.DrawLine(pen, 0, 0, Width, 0); }
    internal int Place(int width, bool apply)
    {
        var pad = this.S(16);
        var inner = Math.Max(60, width - pad * 2);
        var gap = this.S(8);
        var row = this.S(40);
        var y = this.S(8);
        var note = Notice.Measure(inner);
        if (note > 0) { if (apply) Notice.SetBounds(pad, y, inner, note); y += note + gap; }
        if (EditorPinned && editor is { Visible: true } && editorHeight is not null) { var high = editorHeight(inner); if (apply) editor.SetBounds(pad, y, inner, high); y += high + gap; }
        var shown = buttons.Where(x => x.Shown).Select(x => x.Button).ToList();
        // Greedy rows; each row is stretched to the full width so targets stay large.
        for (var i = 0; i < shown.Count;)
        {
            var line = new List<Button> { shown[i++] };
            while (i < shown.Count && line.Append(shown[i]).Sum(x => Kit.Fit(x).Width) + gap * line.Count <= inner) line.Add(shown[i++]);
            var total = line.Sum(x => Kit.Fit(x).Width);
            var left = pad;
            foreach (var button in line)
            {
                var last = button == line[^1];
                var part = last ? pad + inner - left : (inner - gap * (line.Count - 1)) * Kit.Fit(button).Width / total;
                if (MaxButtonWidth > 0) part = Math.Min(part, Math.Max(Kit.Fit(button).Width, this.S(MaxButtonWidth)));
                if (apply) button.SetBounds(left, y, part, row);
                left += part + gap;
            }
            y += row + gap;
        }
        return note == 0 && shown.Count == 0 && !(EditorPinned && editor is { Visible: true }) ? 0 : y;
    }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (Notice is not null && Width > 40) Place(Width, true); }
}

/// <summary>Detail column: scrolling facts above, pinned actions below, or one empty state.</summary>
internal class SidePanel : Card
{
    private readonly Button back;
    private bool arranging, record;
    internal ScrollArea Facts { get; } = new();
    internal ActionFooter Footer { get; }
    internal EmptyPanel Empty { get; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    /// <summary>Places the fact controls for this width and returns the height they used.</summary>
    internal Func<int, int>? Body { get; set; }
    internal event Action? BackRequested;

    internal SidePanel(string name)
    {
        Name = name;
        Footer = new ActionFooter(name);
        Empty = new EmptyPanel(name + "Empty");
        back = Ui.Button("← Danh sách", (_, _) => BackRequested?.Invoke());
        back.Name = name + "Back";
        back.Visible = false;
        Controls.AddRange([back, Facts, Footer, Empty]);
        Facts.Scrolled += () => Footer.Divider = Facts.MoreBelow;
        ShowRecord(false);
    }
    internal bool HasRecord => record;
    /// <summary>Names where the back button returns to, e.g. a catalogue instead of a list.</summary>
    internal void SetBackText(string text) { back.Text = back.AccessibleName = text; PerformLayout(); }
    private bool stacked;
    internal void SetStacked(bool value) { if (stacked == value) return; stacked = value; back.Visible = value; PerformLayout(); }
    internal void ShowRecord(bool on)
    {
        record = on;
        Facts.Visible = Footer.Visible = on;
        Empty.Visible = !on;
        PerformLayout();
    }
    internal void ShowEmpty(string heading, string text, string action = "", Action? run = null) { Empty.Set(heading, text, action, run); ShowRecord(false); }
    internal void Refit() { if (IsHandleCreated) PerformLayout(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); PerformLayout(); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (arranging || Footer is null || Empty is null || !IsHandleCreated || Width < 60 || Height < 60) return;
        arranging = true;
        try
        {
            var inner = new Rectangle(1, this.S(6), Width - 2, Height - this.S(12));
            var top = inner.Top;
            if (stacked) { var size = Kit.Fit(back); back.SetBounds(this.S(16), top + this.S(2), size.Width, size.Height); top += size.Height + this.S(8); }
            Empty.SetBounds(inner.Left, top, inner.Width, Math.Max(0, inner.Bottom - top));
            if (!record) return;
            var footer = Footer.Place(inner.Width, false);
            Footer.SetBounds(inner.Left, inner.Bottom - footer, inner.Width, footer);
            Footer.Place(inner.Width, true);
            Facts.SetBounds(inner.Left, top, inner.Width, Math.Max(0, inner.Bottom - footer - top));
            if (Body is not null) Facts.SetHeight(Body(inner.Width));
        }
        finally { arranging = false; }
    }

    /// <summary>Simple top-down placement used by the pages that fill a side panel.</summary>
    internal sealed class Flow(Control owner, int width, float top = 8)
    {
        internal int Pad { get; } = owner.S(16);
        internal int Width { get; } = Math.Max(60, width - owner.S(16) * 2);
        internal int Y { get; private set; } = owner.S(top);
        internal void Put(Control control, bool show, int height, float after = 8, int width = 0)
        {
            control.Visible = show;
            if (!show) return;
            control.SetBounds(Pad, Y, width > 0 ? width : Width, height);
            Y += height + owner.S(after);
        }
        /// <summary>A label on the left and a short control on the right of one line.</summary>
        internal void Pair(Control left, Control right, int rightWidth, int height, float after = 8)
        {
            left.Visible = right.Visible = true;
            right.SetBounds(Pad + Width - rightWidth, Y, rightWidth, height);
            left.SetBounds(Pad, Y, Math.Max(owner.S(40), Width - rightWidth - owner.S(8)), height);
            Y += height + owner.S(after);
        }
        internal int Wrap(Label label, int lines = 99)
        {
            var one = TextRenderer.MeasureText("Ag", label.Font).Height;
            var height = TextRenderer.MeasureText(label.Text.Length == 0 ? " " : label.Text, label.Font, new Size(Width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            return Math.Min(height, one * lines) + owner.S(4);
        }
        internal void Gap(float value) => Y += owner.S(value);
        /// <summary>Moves on by a height already in pixels, after controls placed side by side by the caller.</summary>
        internal void Skip(int pixels) => Y += Math.Max(0, pixels);
    }
}
