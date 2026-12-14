using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 08 · Nhà cung cấp (D130–D133). A directory of suppliers on the left; on the right the file of the one chosen:
/// how to reach them, what is still open with them (drafts waiting for the owner, orders waiting for goods), what came in
/// month by month, and the latest orders, each opening on the purchases page. The change opens in place of the head of
/// the file with every field in view, and says before the save what stopping a supplier does to its open orders.
/// Reads are the existing suppliers and purchases reads; the write is the existing <c>save_supplier</c>.
/// </summary>
internal sealed class SuppliersView : WorkspacePage
{
    internal sealed record Supplier(string Id, string Code, string Name, string Contact, bool Active);
    internal sealed record Target(string Code, string Name, string Contact, bool Active);
    /// <summary>Everything the purchases read says about one supplier.</summary>
    internal sealed record Ledger(IReadOnlyList<PurchaseOrder> Orders, bool Detailed)
    {
        internal int Total => Orders.Count;
        internal List<PurchaseOrder> Drafts => Orders.Where(o => o.Status == "draft").ToList();
        internal List<PurchaseOrder> Receiving => Orders.Where(o => o.Receivable).ToList();
        internal List<PurchaseOrder> Unclosed => Orders.Where(o => o.Unclosed).ToList();
        internal List<PurchaseOrder> Open => Orders.Where(o => o.Queue != "done").OrderBy(o => o.Status == "draft" ? 0 : 1).ThenBy(o => o.Since ?? DateTimeOffset.MaxValue).ToList();
        internal List<PurchaseOrder> Done => Orders.Where(o => o.Queue == "done").OrderByDescending(o => o.LastReceipt ?? o.Created ?? DateTimeOffset.MinValue).ToList();
        internal DateTimeOffset? First => Orders.Select(o => o.Created).Where(x => x is not null).DefaultIfEmpty(null).Min();
        internal DateTimeOffset? LastReceipt => Orders.Select(o => o.LastReceipt).Where(x => x is not null).DefaultIfEmpty(null).Max();
        internal long? ReceivedValue => Orders.Count == 0 ? 0 : Orders.All(o => o.ReceivedValue is not null) ? Orders.Sum(o => o.ReceivedValue ?? 0) : null;
        internal long? WaitingValue => Orders.Where(o => o.Receivable).ToList() is var r && r.All(o => o.Lines.All(l => l.UnitCost is not null)) ? r.Sum(o => o.Lines.Sum(l => (l.UnitCost ?? 0) * l.Remaining)) : null;
        internal DateTimeOffset? LastActivity => new[] { LastReceipt, Orders.Select(o => o.Created).Where(x => x is not null).DefaultIfEmpty(null).Max() }.Where(x => x is not null).DefaultIfEmpty(null).Max();
        /// <summary>Units received in each of the last twelve months, oldest first, in shop time.</summary>
        internal (DateTime Month, int Units)[] Months(DateTimeOffset now)
        {
            var local = now.ToOffset(TimeSpan.FromHours(7)); var start = new DateTime(local.Year, local.Month, 1).AddMonths(-11);
            var months = Enumerable.Range(0, 12).Select(i => (start.AddMonths(i), 0)).ToArray();
            foreach (var r in Orders.SelectMany(o => o.Receipts))
            {
                if (r.At is not { } at) continue; var d = at.ToOffset(TimeSpan.FromHours(7));
                var i = (d.Year - start.Year) * 12 + d.Month - start.Month; if (i is >= 0 and < 12) months[i].Item2 += r.Quantity;
            }
            return months;
        }
    }

    internal sealed class Draft(Supplier? supplier)
    {
        internal Supplier? Base { get; set; } = supplier;
        internal string Id { get; } = supplier?.Id ?? Guid.NewGuid().ToString();
        internal bool Active { get; set; } = supplier?.Active ?? true;
        internal string Note { get; set; } = "";
        internal Tone NoteTone { get; set; } = Tone.Info;
        internal bool IsNew => Base is null;
    }

    internal static string Normal(string code) => code.Trim().ToUpperInvariant();
    internal static string Plain(string text) => new string(text.Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
    internal static bool Matches(Supplier s, string query) { var q = Plain(query.Trim()); return q.Length == 0 || Plain(s.Name).Contains(q) || Plain(s.Code).Contains(q) || Plain(s.Contact).Contains(q); }
    internal static string? CodeProblem(string typed, string id, IEnumerable<Supplier> all)
    {
        var code = Normal(typed);
        if (code.Length is < 2 or > 40) return "Mã nhà cung cấp cần từ 2 đến 40 ký tự.";
        var other = all.FirstOrDefault(s => s.Id != id && Normal(s.Code) == code);
        return other is null ? null : $"Mã {code} đang là của {other.Name}.";
    }
    internal static string? NameProblem(string typed) { var n = typed.Trim(); return n.Length == 0 ? "Nhập tên nhà cung cấp." : n.Length > 200 ? $"Tên tối đa 200 ký tự (đang {n.Length})." : null; }
    internal static string? ContactProblem(string typed) => typed.Trim().Length > 500 ? $"Thông tin liên hệ tối đa 500 ký tự (đang {typed.Trim().Length})." : null;
    internal static string? NameTwin(string typed, string id, IEnumerable<Supplier> all) { var n = Plain(typed.Trim()); return n.Length == 0 ? null : all.FirstOrDefault(s => s.Id != id && Plain(s.Name.Trim()) == n) is { } twin ? $"Đã có nhà cung cấp cùng tên: {twin.Code}{(twin.Active ? "" : " (đã ngừng)")}. Kiểm lại trước khi thêm." : null; }
    internal static bool Same(Supplier s, Target t) => s.Code == Normal(t.Code) && s.Name == t.Name.Trim() && s.Contact == t.Contact.Trim() && s.Active == t.Active;
    internal static List<string> ChangeLines(Supplier? before, Target t)
    {
        if (before is null) return [$"Thêm {Normal(t.Code)} · {t.Name.Trim()}" + (t.Active ? "" : ", đang ngừng giao dịch")];
        var lines = new List<string>();
        if (before.Name != t.Name.Trim()) lines.Add($"Tên: {before.Name} → {t.Name.Trim()}");
        if (before.Code != Normal(t.Code)) lines.Add($"Mã: {before.Code} → {Normal(t.Code)}");
        if (before.Contact != t.Contact.Trim()) lines.Add(t.Contact.Trim().Length == 0 ? "Xóa thông tin liên hệ" : "Đổi thông tin liên hệ");
        if (before.Active != t.Active) lines.Add(t.Active ? "Giao dịch lại" : "Ngừng giao dịch");
        return lines;
    }
    /// <summary>What the save does to purchasing, said before it (create_purchase and approve_purchase refuse an inactive supplier; receive_goods does not look).</summary>
    internal static (string Text, Tone Tone) Impact(Supplier? before, Target t, Ledger? ledger, bool owner)
    {
        var name = t.Name.Trim().Length > 0 ? t.Name.Trim() : Normal(t.Code);
        if (before is null)
            return t.Active ? ("Lưu xong, nhà cung cấp có ngay trong ô chọn khi lập phiếu nhập.", Tone.Info) : ("Đang ngừng giao dịch: chưa chọn được khi lập phiếu nhập cho tới khi giao dịch lại.", Tone.Info);
        if (before.Active && !t.Active)
        {
            var parts = new List<string> { $"Ngừng giao dịch: {name} biến khỏi ô chọn khi lập phiếu nhập." };
            if (ledger is null) parts.Add("Chưa đọc được phiếu nhập nên chưa biết phiếu nào đang mở. Phiếu nháp của nhà cung cấp đã ngừng không duyệt được; phiếu đã duyệt vẫn nhận hàng.");
            else
            {
                var drafts = ledger.Drafts; var receiving = ledger.Receiving;
                if (drafts.Count > 0) parts.Add($"{Kit.N(drafts.Count)} phiếu nháp ({Codes(drafts)}) sẽ không duyệt được cho tới khi giao dịch lại" + (owner ? "." : "; chủ cửa hàng sẽ không duyệt được."));
                if (receiving.Count > 0) parts.Add($"{Kit.N(receiving.Count)} phiếu đã duyệt ({Codes(receiving)}) vẫn nhận hàng bình thường.");
                if (drafts.Count + receiving.Count == 0) parts.Add("Không có phiếu nào đang mở.");
            }
            parts.Add("Phiếu và lô đã nhận không đổi.");
            return (string.Join(" ", parts), ledger?.Drafts.Count > 0 ? Tone.Bad : Tone.Warn);
        }
        if (!before.Active && t.Active)
            return ($"Giao dịch lại: {name} có lại trong ô chọn khi lập phiếu nhập" + (ledger?.Drafts.Count > 0 ? $"; {Kit.N(ledger.Drafts.Count)} phiếu nháp duyệt được trở lại." : "."), Tone.Good);
        if (before.Code != Normal(t.Code) || before.Name != t.Name.Trim())
            return ((before.Name != t.Name.Trim() ? "Tên" : "Mã") + (before.Name != t.Name.Trim() && before.Code != Normal(t.Code) ? " và mã" : "") + $" mới hiện ở mọi phiếu nhập của nhà cung cấp này, cả {Kit.N(ledger?.Total ?? 0)} phiếu cũ.", Tone.Info);
        if (!t.Active) return ("Đang ngừng giao dịch: không lập được phiếu nhập mới, phiếu nháp không duyệt được; phiếu đã duyệt vẫn nhận hàng.", Tone.Info);
        return ("", Tone.Info);
    }
    internal static string Codes(IEnumerable<PurchaseOrder> orders) { var list = orders.Select(o => o.Code).ToList(); return string.Join(", ", list.Take(3)) + (list.Count > 3 ? $" và {list.Count - 3} phiếu khác" : ""); }
    /// <summary>The contact note split into the parts a person reaches for: e-mail, phone, web, anything else as a note.</summary>
    internal static List<(string Label, string Value)> ContactLines(string contact)
    {
        var result = new List<(string, string)>();
        foreach (var raw in Regex.Split(contact, @"\r?\n|;|\s·\s"))
        {
            var part = raw.Trim(); if (part.Length == 0) continue;
            var label = Regex.IsMatch(part, @"^[^@\s]+@[^@\s]+\.[^@\s]+$") ? "Email" : Regex.IsMatch(part, @"^\+?[0-9][0-9 .\-()]{7,}$") ? "Điện thoại" : Regex.IsMatch(part, @"^(https?://|www\.)", RegexOptions.IgnoreCase) ? "Web" : "Ghi chú";
            result.Add((label, part));
        }
        return result;
    }
    internal static Supplier Read(JsonElement row) => new(Ui.Text(row, "id"), Ui.Text(row, "code"), Ui.Text(row, "name"), Ui.Text(row, "contact"), !Ui.Text(row, "active").Equals("false", StringComparison.OrdinalIgnoreCase));
    internal static string Monogram(string name) => PersonTile.Initials(name.Trim().Length > 0 ? name : "?");
    internal static string Summary(Ledger? l, bool date = true)
    {
        if (l is null) return "Chưa đọc được phiếu nhập";
        if (l.Total == 0) return "Chưa có phiếu nhập";
        var open = l.Open.Count;
        return (open > 0 ? $"{Kit.N(open)} phiếu đang mở" : $"{Kit.N(l.Total)} phiếu, đã xong hết") + (date && l.LastReceipt is { } at ? " · nhận gần nhất " + Kit.Day(at) : "");
    }

    private readonly Actor actor;
    private readonly Func<string, string, Task>? openRecord;
    private readonly Func<string, Task>? createPurchase;
    private readonly List<Supplier> suppliers = [];
    private List<PurchaseOrder>? orders;
    private bool detailed = true, truncated;
    private readonly SearchField search = new("supplierSearch", "Tìm tên, mã, liên hệ");
    private readonly SegmentTabs tabs = new() { Name = "supplierTabs", AccessibleName = "Lọc nhà cung cấp" };
    private readonly ScrollArea directory = new(Ui.Paper);
    private readonly Dictionary<string, SupplierCard> cards = [];
    private readonly ScrollArea file = new(Ui.Paper);
    private readonly SupplierHead head;
    private readonly Notice fileNotice = new("supplierNotice");
    private readonly SupplierFigures figures = new() { Name = "supplierFigures" };
    private readonly MonthBars months = new() { Name = "supplierMonths" };
    private readonly Card openCard = new() { Title = "Phiếu đang mở", Name = "supplierOpenCard", BodyInset = 10 }, doneCard = new() { Title = "Phiếu đã xong gần đây", Name = "supplierDoneCard", BodyInset = 10 };
    private readonly OrderLines openList = new() { Name = "supplierOpen" }, doneList = new() { Name = "supplierDone" };
    private readonly SupplierEditor editor;
    private readonly EmptyPanel empty = new("supplierEmpty");
    private readonly Button create;
    private Draft? draft;
    private string selected = "", state = "active";
    private bool saving, stacked, fileOpen;

    internal IReadOnlyList<Supplier> Suppliers => suppliers;
    internal IReadOnlyList<PurchaseOrder>? Orders => orders;
    internal bool Detailed => detailed;
    internal Draft? Editing => draft;
    internal SupplierEditor Editor => editor;
    internal SupplierHead Head => head;
    internal SupplierFigures Figures => figures;
    internal MonthBars MonthChart => months;
    internal OrderLines OpenList => openList;
    internal OrderLines DoneList => doneList;
    internal Notice FileNotice => fileNotice;
    internal IReadOnlyDictionary<string, SupplierCard> Cards => cards;
    internal SearchField Search => search;
    internal SegmentTabs Tabs => tabs;
    internal ScrollArea Directory => directory;
    internal ScrollArea FileArea => file;
    internal string Selected => selected;
    internal string State => state;
    internal bool Stacked => stacked;
    internal bool FileOpen => fileOpen;
    internal Button CreateButton => create;
    internal bool Owner => actor.Role == "owner";
    internal override Control? FirstFocus => search.Box;

    internal SuppliersView(ApiClient api, Actor actor, Func<string, string, Task>? openRecord = null, Func<string, Task>? createPurchase = null) : base(api, "Nhà cung cấp")
    {
        this.actor = actor; this.openRecord = openRecord; this.createPurchase = createPurchase;
        Subtitle = "Ai đang giao hàng, phiếu nào còn chờ, liên hệ khi cần gọi. Ngừng giao dịch thì không lập phiếu nhập mới với nhà cung cấp đó.";
        create = AddAction(Ui.Button("Thêm nhà cung cấp", (_, _) => OpenNew(), true)); create.Name = "supplierCreate";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        foreach (var (key, text) in new[] { ("active", "Đang giao dịch"), ("stopped", "Đã ngừng"), ("all", "Tất cả") }) tabs.Add(key, text).Name = "supplierTab_" + key;
        tabs.Changed += key => { state = key; Rearrange(); };
        search.Box.TextChanged += (_, _) => Rearrange();
        search.Submitted += () => { if (cards.Values.Where(c => c.Visible).OrderBy(c => c.Top).FirstOrDefault() is { } first) Choose(first.Supplier, true); };
        directory.Body.BackColor = Ui.Paper; file.Body.BackColor = Ui.Paper;
        head = new SupplierHead(this) { Name = "supplierHead" };
        editor = new SupplierEditor(this) { Name = "supplierEditor", Visible = false };
        openCard.SetBody(openList); doneCard.SetBody(doneList);
        openList.Opened += o => _ = OpenOrderAsync(o.Id); doneList.Opened += o => _ = OpenOrderAsync(o.Id);
        file.Body.Controls.AddRange([head, editor, fileNotice, figures, months, openCard, doneCard]);
        Controls.AddRange([search, tabs, directory, file, empty]);
    }

    public override Task RefreshAsync() => LoadLatestAsync(ReadAll, Apply);
    private async Task<(List<JsonElement> Suppliers, List<JsonElement>? Orders, bool More)> ReadAll(CancellationToken token)
    {
        var more = false;
        var list = Kit.AllRows(Api, "suppliers", "", 10, token);
        var purchases = Kit.Optional(() => Kit.AllRows(Api, "purchases", "", 20, token, t => more = t));
        await Task.WhenAll((Task)list, purchases);
        return (await list, await purchases, more);
    }

    private void Apply((List<JsonElement> Suppliers, List<JsonElement>? Orders, bool More) data)
    {
        suppliers.Clear(); suppliers.AddRange(data.Suppliers.Select(Read).Where(s => s.Id.Length > 0));
        truncated = data.More;
        if (data.Orders is { } rows) { detailed = rows.Count == 0 || rows.Any(PurchaseOrder.Current); orders = rows.Select(r => new PurchaseOrder(r)).ToList(); }
        else orders = null;
        // Busiest first: open work, then the latest activity.
        suppliers.Sort((a, b) =>
        {
            if (a.Active != b.Active) return a.Active ? -1 : 1;
            var la = LedgerOf(a); var lb = LedgerOf(b);
            var open = (lb?.Open.Count ?? 0).CompareTo(la?.Open.Count ?? 0); if (open != 0) return open;
            var last = (lb?.LastActivity ?? DateTimeOffset.MinValue).CompareTo(la?.LastActivity ?? DateTimeOffset.MinValue); if (last != 0) return last;
            return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
        });
        foreach (var gone in cards.Keys.Except(suppliers.Select(s => s.Id)).ToList()) { directory.Body.Controls.Remove(cards[gone]); cards[gone].Dispose(); cards.Remove(gone); }
        foreach (var s in suppliers)
        {
            if (!cards.TryGetValue(s.Id, out var card)) { card = new SupplierCard(this) { Name = "supplier_" + s.Code }; cards[s.Id] = card; directory.Body.Controls.Add(card); }
            card.Name = "supplier_" + s.Code; card.Set(s, LedgerOf(s), s.Id == selected);
        }
        if (state == "active" && suppliers.Count > 0 && suppliers.All(s => !s.Active)) { state = "all"; tabs.Select("all", false); }
        if (draft is { IsNew: false } d)
        {
            var fresh = suppliers.FirstOrDefault(s => s.Id == d.Id);
            if (fresh is null) { draft = null; editor.Close(); Status.ForeColor = Ui.Warning; Status.Text = "Nhà cung cấp đang sửa không còn trên máy chủ. Chưa ghi gì."; }
            else if (!saving) Reconcile(d, fresh);
        }
        if (selected.Length == 0 || suppliers.All(s => s.Id != selected)) selected = suppliers.FirstOrDefault(s => Shows(s))?.Id ?? suppliers.FirstOrDefault()?.Id ?? "";
        empty.Visible = suppliers.Count == 0 && draft is null;
        if (empty.Visible) empty.Set("Chưa có nhà cung cấp", "Thêm nhà cung cấp đầu tiên để lập phiếu nhập hàng.", "Thêm nhà cung cấp", OpenNew);
        ShowFile();
        if (draft is not null) editor.Update(draft, saving);
        if (!saving && draft?.Note.Length is null or 0)
        {
            Status.ForeColor = Ui.Muted;
            Status.Text = suppliers.Count == 0 ? "" : $"{suppliers.Count} nhà cung cấp · {suppliers.Count(s => s.Active)} đang giao dịch" + (orders is null ? " · chưa đọc được phiếu nhập" : $" · {Kit.N(orders.Count(o => o.Queue != "done"))} phiếu đang mở") + (truncated ? " (đọc 2.000 phiếu gần nhất)" : "") + $" · cập nhật lúc {DateTimeOffset.Now:HH:mm}.";
        }
        Rearrange();
    }

    internal Ledger? LedgerOf(Supplier s) => orders is null ? null : new Ledger(orders.Where(o => o.SupplierCode.Length > 0 ? o.SupplierCode == s.Code : o.Supplier == s.Name).ToList(), detailed);
    private bool Shows(Supplier s) => (state == "all" || (state == "active") == s.Active) && Matches(s, search.Box.Text);
    internal Supplier? Current => suppliers.FirstOrDefault(s => s.Id == selected);

    private void ShowFile()
    {
        var s = Current; var ledger = s is null ? null : LedgerOf(s);
        head.Set(s, ledger);
        var notes = new List<(string, Tone)>();
        if (s is { Active: false }) notes.Add(($"Đã ngừng giao dịch: không lập được phiếu nhập mới với nhà cung cấp này; phiếu nháp không duyệt được" + (ledger?.Drafts.Count > 0 ? $" ({Kit.N(ledger.Drafts.Count)} phiếu đang nháp)" : "") + "; phiếu đã duyệt vẫn nhận hàng" + (ledger?.Receiving.Count > 0 ? $" ({Kit.N(ledger.Receiving.Count)} phiếu đang chờ hàng)." : ".") + " Muốn lập phiếu mới thì chọn Sửa thông tin, đổi sang Đang giao dịch.", Tone.Warn));
        if (orders is null) notes.Add(("Chưa đọc được phiếu nhập, nên chưa biết phiếu nào đang mở. Thông tin nhà cung cấp vẫn sửa được. Bấm Làm mới để thử lại.", Tone.Warn));
        else if (!detailed) notes.Add(("API đang chạy bản cũ nên chưa đọc được dòng hàng và lần nhận của phiếu nhập: số sản phẩm và hàng nhận theo tháng chưa có. Chạy lại API từ mã nguồn hiện tại rồi bấm Làm mới.", Tone.Warn));
        fileNotice.Show(string.Join("\n", notes.Select(n => n.Item1)), notes.Count == 0 ? Tone.Info : notes.Any(n => n.Item2 == Tone.Bad) ? Tone.Bad : Tone.Warn);
        figures.Set(ledger, detailed, Owner);
        months.Set(ledger is not null && detailed ? ledger.Months(DateTimeOffset.UtcNow) : null);
        var open = ledger?.Open ?? []; var done = ledger?.Done.Take(8).ToList() ?? [];
        openList.Set(open, ledger is null ? "Chưa đọc được phiếu nhập." : "Không có phiếu nào đang mở với nhà cung cấp này.", detailed);
        doneList.Set(done, ledger is null ? "Chưa đọc được phiếu nhập." : "Chưa có phiếu nào nhận đủ.", detailed);
        openCard.Note = open.Count > 0 ? $"{Kit.N(open.Count)} phiếu · bấm để mở ở Nhập hàng" : "";
        doneCard.Note = ledger is { } l && l.Done.Count > done.Count ? $"8 / {Kit.N(l.Done.Count)} phiếu · xem hết ở Nhập hàng" : done.Count > 0 ? $"{Kit.N(done.Count)} phiếu" : "";
        foreach (var (id, card) in cards) card.Selected = id == selected;
    }

    private void Reconcile(Draft d, Supplier fresh)
    {
        var old = d.Base!; d.Base = fresh;
        if (old == fresh) return;
        var lines = ChangeLines(old, new Target(fresh.Code, fresh.Name, fresh.Contact, fresh.Active));
        if (Same(fresh, Chosen(d))) { d.Note = $"Phiên khác vừa lưu đúng thay đổi bạn đang soạn ({string.Join("; ", lines)}). Không cần lưu thêm."; d.NoteTone = Tone.Good; return; }
        d.Note = $"Phiên khác vừa đổi nhà cung cấp này: {string.Join("; ", lines)}. Phần đang soạn của bạn vẫn giữ, chưa ghi gì. Xem lại rồi bấm Lưu."; d.NoteTone = Tone.Warn;
    }

    internal Target Chosen(Draft d) => new(editor.Code, editor.NameText, editor.Contact, d.Active);
    internal bool Dirty(Draft d) => d.Base is null ? editor.Code.Trim().Length + editor.NameText.Trim().Length + editor.Contact.Trim().Length > 0 : !Same(d.Base, Chosen(d));
    internal string? Gate(Draft d)
    {
        var t = Chosen(d);
        if ((CodeProblem(t.Code, d.Id, suppliers) ?? NameProblem(t.Name) ?? ContactProblem(t.Contact)) is not null) return "Sửa các ô báo đỏ để lưu.";
        if (d.Base is not null && Same(d.Base, t)) return "Chưa đổi gì để lưu.";
        return null;
    }

    internal void Choose(Supplier s, bool focusFile = false)
    {
        if (saving) return;
        if (draft is { } d && d.Id != s.Id && Dirty(d))
        {
            Status.ForeColor = Ui.Warning; Status.Text = d.IsNew ? "Đang thêm nhà cung cấp. Lưu hoặc hủy trước khi chọn nhà cung cấp khác." : $"Đang sửa {d.Base!.Name}. Lưu hoặc hủy trước khi chọn nhà cung cấp khác.";
            fileOpen = true; Rearrange(); file.Reveal(editor); Ui.Pulse(editor); return;
        }
        if (draft is not null && draft.Id != s.Id) { draft = null; editor.Close(); }
        selected = s.Id; fileOpen = true; file.ToTop(); ShowFile(); Rearrange();
        Status.ForeColor = Ui.Muted; Status.Text = $"Đang xem {s.Name}.";
        if (focusFile || stacked) head.FocusFirst();
    }

    internal void Back()
    {
        if (draft is { } d && Dirty(d)) { Status.ForeColor = Ui.Warning; Status.Text = "Đang có thay đổi chưa lưu. Lưu hoặc hủy trước khi quay về danh sách."; Ui.Pulse(editor); return; }
        if (draft is not null) { draft = null; editor.Close(); }
        fileOpen = false; Rearrange();
        if (cards.TryGetValue(selected, out var card) && card.Visible) { directory.Reveal(card); card.Focus(); } else search.Box.Focus();
    }

    internal void Edit()
    {
        if (saving || Current is not { } s) return;
        if (draft?.Id != s.Id) { draft = new Draft(s); editor.Open(draft); }
        Status.ForeColor = Ui.Muted; Status.Text = $"Đang sửa {s.Name}. Chưa ghi gì cho tới khi bấm Lưu.";
        fileOpen = true; Rearrange(); file.ToTop(); editor.FocusFirst();
    }

    internal void OpenNew()
    {
        if (saving) return;
        if (draft is { } d && Dirty(d)) { Status.ForeColor = Ui.Warning; Status.Text = "Đang có thay đổi chưa lưu. Lưu hoặc hủy trước khi thêm nhà cung cấp."; fileOpen = true; Rearrange(); Ui.Pulse(editor); return; }
        draft = new Draft(null); editor.Open(draft); empty.Visible = false; fileOpen = true;
        Status.ForeColor = Ui.Muted; Status.Text = "Thêm nhà cung cấp. Chưa ghi gì cho tới khi bấm Thêm nhà cung cấp.";
        Rearrange(); file.ToTop(); editor.FocusFirst();
    }

    internal void Cancel()
    {
        if (draft is null || saving) return;
        var wasNew = draft.IsNew; draft = null; editor.Close(); empty.Visible = suppliers.Count == 0;
        Status.ForeColor = Ui.Muted; Status.Text = "Đã đóng, không ghi gì.";
        if (wasNew && stacked && Current is null) fileOpen = false;
        Rearrange(); head.FocusFirst();
    }

    internal void Typed() { if (draft is not null) { editor.Update(draft, saving); Rearrange(); } }
    internal void Pick(bool active) { if (draft is null || saving) return; draft.Active = active; editor.Update(draft, saving); Rearrange(); }

    internal async Task OpenOrderAsync(string id) { if (openRecord is not null) await openRecord("purchases", id); }
    internal async Task CreatePurchaseAsync() { if (createPurchase is not null && Current is { Active: true } s) await createPurchase(s.Id); }
    internal bool CanCreatePurchase => createPurchase is not null;

    internal async Task SaveAsync()
    {
        if (draft is not { } d || saving || Gate(d) is not null) return;
        var t = Chosen(d); var before = d.Base;
        var input = new Dictionary<string, object?> { ["id"] = d.Id, ["code"] = Normal(t.Code), ["name"] = t.Name.Trim(), ["contact"] = t.Contact.Trim(), ["active"] = t.Active };
        var what = string.Join("; ", ChangeLines(before, t));
        saving = true; d.Note = ""; var done = false;
        try
        {
            using (Ui.Busy(editor.SaveButton, d.IsNew ? "Đang thêm…" : "Đang lưu…"))
            {
                editor.Update(d, true);
                // save_supplier checks the lengths (D140) but no version and no unique code before the database. Read again just before
                // sending, so a change made in another session or a reply lost earlier is seen first.
                var fresh = await ReadAll(CancellationToken.None);
                if (IsDisposed) return;
                saving = false; Apply(fresh); saving = true;
                if (draft != d) return;
                var now = suppliers.FirstOrDefault(s => s.Id == d.Id);
                if (now is not null && Same(now, t))
                {
                    Api.PendingCommands.Succeeded("save_supplier", input);
                    saving = false; Closed(d.Id);
                    Status.ForeColor = Ui.Success; Status.Text = $"{now.Name} đã đúng như bạn soạn (lần lưu trước đã tới máy chủ). Không gửi thêm.";
                    return;
                }
                if (!d.IsNew && before is not null && now != before || Gate(d) is not null)
                {
                    Status.ForeColor = Ui.Warning; Status.Text = Gate(d) is { } g ? $"{g} {editor.FirstProblem}" : "Nhà cung cấp vừa được đổi ở phiên khác. Xem lại rồi bấm Lưu lần nữa.";
                    return;
                }
                await Api.CommandAsync("save_supplier", input, Api.PendingCommands.For("save_supplier", input));
                Api.PendingCommands.Succeeded("save_supplier", input);
                done = true;
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            var unknown = ex is HttpRequestException or OperationCanceledException;
            d.Note = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Phần đang soạn vẫn giữ. Bấm Lưu lại vẫn an toàn: trang đọc lại trước, và cùng một yêu cầu thì máy chủ không ghi hai lần."
                : ex is ApiException { Code: "STATE_CONFLICT" } ? "Máy chủ từ chối vì mã này vừa được một nhà cung cấp khác dùng. Trang đọc lại danh sách; đổi mã rồi lưu lại."
                : Ui.Error(ex) + " Phần đang soạn vẫn giữ.";
            d.NoteTone = unknown ? Tone.Warn : Tone.Bad;
            Status.ForeColor = Ui.Warning; Status.Text = unknown ? "Chưa rõ kết quả lưu nhà cung cấp." : "Chưa lưu được nhà cung cấp. " + Ui.Error(ex);
            if (ex is ApiException { Code: "STATE_CONFLICT" }) { saving = false; try { Apply(await ReadAll(CancellationToken.None)); } catch (Exception) { } }
        }
        finally
        {
            saving = false;
            if (!IsDisposed && draft == d) { editor.Update(d, false); Rearrange(); if (!done) editor.FocusSave(); }
        }
        if (!done || IsDisposed) return;
        Closed(d.Id);
        await RefreshAsync();
        if (IsDisposed) return;
        selected = d.Id;
        if (suppliers.FirstOrDefault(s => s.Id == d.Id) is { } saved && !Shows(saved)) { state = "all"; tabs.Select("all", false); search.Box.Clear(); }
        ShowFile(); Rearrange();
        Status.ForeColor = Ui.Success; Status.Text = (d.IsNew ? "Đã thêm nhà cung cấp: " : "Đã lưu: ") + what + ".";
        if (cards.TryGetValue(d.Id, out var card)) { directory.Reveal(card); Ui.Pulse(card); }
        head.FocusFirst();
    }

    private void Closed(string id)
    {
        draft = null; editor.Close(); selected = id; ShowFile(); Rearrange();
    }

    /// <summary>From another page (the audit log): show this supplier's file.</summary>
    internal async Task FocusAsync(string id)
    {
        if (!HasLoaded || suppliers.All(s => s.Id != id)) await RefreshAsync();
        if (suppliers.FirstOrDefault(s => s.Id == id) is { } s) { if (!Shows(s)) { state = "all"; tabs.Select("all", false); search.Box.Clear(); } Choose(s, true); }
    }

    protected override void Arrange(Rectangle area)
    {
        empty.Bounds = area; foreach (var c in new Control[] { search, tabs, directory, file }) c.Visible = !empty.Visible; if (empty.Visible) return;
        stacked = this.Logical(area.Width) < 900;
        var gap = this.S(16);
        var listW = stacked ? area.Width : Math.Clamp(area.Width * 34 / 100, this.S(320), this.S(400));
        var showList = !stacked || !fileOpen; var showFile = !stacked || fileOpen;
        search.Visible = tabs.Visible = directory.Visible = showList; file.Visible = showFile;
        if (showList)
        {
            // Counts on the tabs while they fit: the one on "Tất cả" goes first, then the others.
            tabs.SetCount("active", suppliers.Count(s => s.Active)); tabs.SetCount("stopped", suppliers.Count(s => !s.Active)); tabs.SetCount("all", suppliers.Count);
            if (tabs.PreferredWidth > listW) tabs.SetCount("all", null);
            if (tabs.PreferredWidth > listW) tabs.SetCount("stopped", null);
            if (tabs.PreferredWidth > listW) tabs.SetCount("active", null);
            search.SetBounds(area.X, area.Y, listW, this.S(42));
            var ty = area.Y + this.S(50); tabs.SetBounds(area.X, ty, Math.Min(listW, tabs.PreferredWidth), this.S(36));
            var dy = ty + this.S(44); directory.SetBounds(area.X, dy, listW, area.Bottom - dy);
            var cw = directory.Width - this.S(14); var y = 0; var h = this.S(98); var shown = 0;
            foreach (var s in suppliers)
            {
                var card = cards[s.Id]; var keep = Shows(s) || s.Id == selected && draft?.Id == s.Id;
                card.Visible = keep; if (!keep) continue;
                card.SetBounds(0, y, cw, h); y += h + this.S(8); shown++;
            }
            noneShown = shown == 0;
            directory.SetHeight(Math.Max(0, y)); directory.Body.Invalidate();
        }
        if (showFile)
        {
            var fx = stacked ? area.X : area.X + listW + gap; file.SetBounds(fx, area.Y, area.Right - fx, area.Height);
            var w = file.Width - this.S(16); var y = 0;
            head.Stacked = stacked;
            var editing = draft is not null && (draft.IsNew || draft.Id == selected);
            editor.Visible = editing; head.Visible = !editing && Current is not null;
            if (editing) { var eh = editor.Arrange(w, true); editor.SetBounds(0, y, w, eh); y += eh + gap; }
            else if (head.Visible) { var hh = head.Measure(w); head.SetBounds(0, y, w, hh); y += hh + gap; }
            var showRest = Current is not null && !(draft?.IsNew ?? false);
            fileNotice.Visible = showRest && fileNotice.Text.Length > 0; figures.Visible = months.Visible = openCard.Visible = doneCard.Visible = showRest;
            if (showRest)
            {
                if (fileNotice.Visible) { var nh = fileNotice.Measure(w); fileNotice.SetBounds(0, y, w, nh); y += nh + gap; }
                var fh = figures.Measure(w); figures.SetBounds(0, y, w, fh); y += fh + gap;
                var mh = this.S(170); months.SetBounds(0, y, w, mh); y += mh + gap;
                var oh = this.S(56) + openList.Measure(w - this.S(22)); openCard.SetBounds(0, y, w, oh); y += oh + gap;
                var dh = this.S(56) + doneList.Measure(w - this.S(22)); doneCard.SetBounds(0, y, w, dh); y += dh + gap;
            }
            file.SetHeight(Math.Max(0, y - gap));
        }
    }
    private bool noneShown;
    internal bool NoneShown => noneShown;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        directory.Body.Paint -= PaintNone; directory.Body.Paint += PaintNone;
    }
    private void PaintNone(object? sender, PaintEventArgs e)
    {
        if (!noneShown) return;
        TextRenderer.DrawText(e.Graphics, search.Box.TextLength > 0 ? $"Không có nhà cung cấp nào khớp “{search.Box.Text.Trim()}”." : state == "stopped" ? "Không có nhà cung cấp nào đã ngừng." : "Chưa có nhà cung cấp nào đang giao dịch.", Kit.Body, new Rectangle(this.S(4), this.S(8), directory.Width - this.S(24), this.S(60)), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S) && draft is not null) { _ = SaveAsync(); return true; }
        if (keyData == (Keys.Control | Keys.F)) { if (stacked && fileOpen) Back(); search.Box.Focus(); search.Box.SelectAll(); return true; }
        if (keyData == (Keys.Control | Keys.N)) { OpenNew(); return true; }
        if (keyData == Keys.Escape && draft is { } d && !saving && !Dirty(d)) { Cancel(); return true; }
        if (keyData == Keys.Escape && draft is null && stacked && fileOpen) { Back(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal override bool CanLeave() => !saving;
    internal override bool HasPendingWrite => saving;
    internal override bool CanClose()
    {
        if (!CanLeave()) return false;
        if (draft is not { } d || !Dirty(d)) return true;
        return MessageBox.Show(FindForm(), (d.IsNew ? "Nhà cung cấp mới" : $"Thay đổi của {d.Base!.Name}") + " chưa lưu.\n\nThoát và bỏ thay đổi này?", "Nhà cung cấp chưa lưu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }
}

/// <summary>One supplier in the directory: monogram, name, code and contact, and what is open with them.</summary>
internal sealed class SupplierCard : Control
{
    private readonly SuppliersView view; private bool hover, selected; private SuppliersView.Ledger? ledger;
    internal SuppliersView.Supplier Supplier { get; private set; } = null!;
    internal string SummaryText => SuppliersView.Summary(ledger);
    internal SupplierCard(SuppliersView view)
    {
        this.view = view; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Ui.Paper; TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.ListItem;
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool Selected { get => selected; set { if (selected == value) return; selected = value; Invalidate(); } }
    internal void Set(SuppliersView.Supplier s, SuppliersView.Ledger? l, bool isSelected)
    {
        Supplier = s; ledger = l; selected = isSelected;
        AccessibleName = $"{s.Name}, {s.Code}"; AccessibleDescription = (s.Active ? "Đang giao dịch. " : "Đã ngừng giao dịch. ") + SummaryText + ". Enter để mở hồ sơ.";
        Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) view.Choose(Supplier); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = e.SuppressKeyPress = true; view.Choose(Supplier, true); }
        else if (e.KeyCode is Keys.Up or Keys.Down)
        {
            var list = view.Cards.Values.Where(c => c.Visible).OrderBy(c => c.Top).ToList(); var i = list.IndexOf(this) + (e.KeyCode == Keys.Down ? 1 : -1);
            if (i >= 0 && i < list.Count) { list[i].Focus(); view.Directory.Reveal(list[i]); if (!view.Stacked) view.Choose(list[i].Supplier); e.Handled = true; }
        }
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Supplier is null) return;
        var s = Supplier; var box = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(box, this.S(10)))
        {
            using var fill = new SolidBrush(selected ? Ui.Soft : hover ? ColorTranslator.FromHtml("#FBFBFC") : Ui.Surface); g.FillPath(fill, path);
            using var edge = new Pen(selected ? Ui.Primary : Focused && ShowFocusCues ? Ui.Focus : Ui.Line, selected ? this.S(1.5f) : 1); g.DrawPath(edge, path);
        }
        var d = this.S(42); var mono = new Rectangle(this.S(14), this.S(14), d, d);
        var color = s.Active ? Ui.Primary : Ui.ControlBorder;
        using (var path = FieldPaint.Shape(mono, this.S(10))) { using var fill = new SolidBrush(s.Active ? Color.FromArgb(30, color) : Ui.Paper); g.FillPath(fill, path); }
        Kit.Draw(g, SuppliersView.Monogram(s.Name), Kit.Strong, mono, s.Active ? Ui.Primary : Ui.Muted, TextFormatFlags.HorizontalCenter);
        var x = mono.Right + this.S(12); var right = Width - this.S(12);
        var tag = 0; if (!s.Active) tag = Kit.Pill(g, this, "Đã ngừng", Tone.Neutral, right, this.S(24), true, selected ? Ui.Surface : null) + this.S(6);
        Kit.Draw(g, s.Name, Kit.Strong, new Rectangle(x - this.S(3), this.S(12), right - x - tag, this.S(24)), s.Active ? Ui.Ink : Ui.Muted);
        var contact = SuppliersView.ContactLines(s.Contact).FirstOrDefault().Value ?? "";
        Kit.Draw(g, s.Code + (contact.Length > 0 ? " · " + contact : ""), Kit.Small, new Rectangle(x - this.S(3), this.S(36), right - x, this.S(20)), Ui.Muted);
        var open = ledger?.Open.Count ?? 0; var waiting = ledger?.Receiving.Count ?? 0;
        var line = SummaryText; var font = open > 0 ? Kit.SmallStrong : Kit.Small;
        if (TextFit.Line(g, line, font) > right - x + this.S(3)) line = SuppliersView.Summary(ledger, false);
        Kit.Draw(g, line, open > 0 ? Kit.SmallStrong : Kit.Small, new Rectangle(x - this.S(3), this.S(64), right - x, this.S(22)), waiting > 0 ? Kit.Blue : open > 0 ? Ui.Primary : Ui.Muted);
        if (Focused && ShowFocusCues) { using var focus = new Pen(Ui.Focus) { DashStyle = DashStyle.Dot }; g.DrawRectangle(focus, Rectangle.Inflate(box, -3, -3)); }
    }
}

/// <summary>The head of the file: who the supplier is, how to reach them, and what can be done from here.</summary>
internal sealed class SupplierHead : Panel
{
    private readonly SuppliersView view;
    private readonly Button back, edit, purchase, copy;
    private readonly Label reason = Kit.Text("", Kit.Small, Ui.Muted);
    private SuppliersView.Supplier? supplier; private SuppliersView.Ledger? ledger;
    private List<(string Label, string Value)> contact = [];
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] internal bool Stacked { get; set; }
    internal Button EditButton => edit;
    internal Button PurchaseButton => purchase;
    internal Button BackButton => back;
    internal Button CopyButton => copy;
    internal string ReasonText => reason.Visible ? reason.Text : "";
    internal IReadOnlyList<(string Label, string Value)> Contact => contact;
    internal SupplierHead(SuppliersView view)
    {
        this.view = view; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping;
        back = Ui.Button("← Nhà cung cấp", (_, _) => view.Back()); back.Name = "supplierBack";
        edit = Ui.Button("Sửa thông tin", (_, _) => view.Edit()); edit.Name = "supplierEdit";
        purchase = Ui.Button("Lập phiếu nhập", async (_, _) => await view.CreatePurchaseAsync(), true); purchase.Name = "supplierPurchase";
        copy = Kit.Plain("Chép liên hệ", "Chép thông tin liên hệ", (_, _) => { if (supplier?.Contact.Length > 0) { try { Clipboard.SetText(supplier.Contact); copy!.Text = "Đã chép"; } catch (System.Runtime.InteropServices.ExternalException) { } } });
        copy.Name = "supplierCopy";
        reason.AutoEllipsis = false;
        var i = 0; foreach (var b in new[] { back, purchase, edit, copy }) b.TabIndex = i++;
        Controls.AddRange([back, edit, purchase, copy, reason]);
    }
    internal void Set(SuppliersView.Supplier? s, SuppliersView.Ledger? l)
    {
        supplier = s; ledger = l; contact = s is null ? [] : SuppliersView.ContactLines(s.Contact);
        copy.Text = "Chép liên hệ"; copy.Visible = contact.Count > 0;
        purchase.Visible = view.CanCreatePurchase; purchase.Enabled = s is { Active: true };
        reason.Text = "";
        reason.Visible = reason.Text.Length > 0;
        AccessibleName = s is null ? "" : $"{s.Name}, {s.Code}"; AccessibleDescription = string.Join(". ", contact.Select(c => c.Label + ": " + c.Value));
        PerformLayout(); Invalidate();
    }
    internal void FocusFirst() { if (Stacked && back.Visible) back.Focus(); else if (purchase.Visible && purchase.Enabled) purchase.Focus(); else edit.Focus(); }
    private int Pad => this.S(20);
    private int Top0 => Stacked ? this.S(56) : this.S(18);
    private int ContactTop => Top0 + this.S(76);
    internal int Measure(int width)
    {
        var y = ContactTop + Math.Max(1, contact.Count) * this.S(24) + this.S(8);
        if (copy.Visible) y += this.S(30);
        if (this.Logical(width) < 760) y += this.S(52);
        if (reason.Visible) y += TextFit.Wrap(this, reason.Text, Kit.Small, width - Pad * 2) + this.S(6);
        return y + this.S(12);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (back is null) return;
        back.Visible = Stacked;
        if (Stacked) { var bs = Kit.Fit(back); back.SetBounds(Pad - this.S(6), this.S(12), bs.Width, bs.Height); }
        var narrow = this.Logical(Width) < 760;
        var right = Width - Pad; var bandY = narrow ? Height - this.S(12) - this.S(40) - (reason.Visible ? TextFit.Wrap(this, reason.Text, Kit.Small, Width - Pad * 2) + this.S(6) : 0) : Top0 + this.S(4);
        foreach (var b in new[] { purchase, edit }.Where(b => b.Visible)) { var size = Kit.Fit(b); right -= size.Width; b.SetBounds(right, bandY + (this.S(40) - size.Height) / 2, size.Width, size.Height); right -= this.S(8); }
        var cy = ContactTop + Math.Max(1, contact.Count) * this.S(24) + this.S(4);
        if (copy.Visible) { var cs = TextRenderer.MeasureText(copy.Text, copy.Font); copy.SetBounds(Pad + this.S(92), cy, cs.Width + this.S(20), this.S(28)); }
        if (reason.Visible) { var rh = TextFit.Wrap(this, reason.Text, Kit.Small, Width - Pad * 2); reason.SetBounds(Pad, Height - this.S(12) - rh, Width - Pad * 2, rh); }
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle);
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10)); using var fill = new SolidBrush(Ui.Surface); using var border = new Pen(Ui.Line);
        e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (supplier is not { } s) return;
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var d = this.S(60); var mono = new Rectangle(Pad, Top0, d, d);
        using (var path = FieldPaint.Shape(mono, this.S(14))) { using var fill = new SolidBrush(s.Active ? Ui.Primary : Ui.ControlBorder); g.FillPath(fill, path); }
        using (var big = new Font("Segoe UI Semibold", 15f)) Kit.Draw(g, SuppliersView.Monogram(s.Name), big, mono, Color.White, TextFormatFlags.HorizontalCenter);
        var x = mono.Right + this.S(16); var narrow = this.Logical(Width) < 760;
        var right = narrow ? Width - Pad : new[] { edit, purchase }.Where(b => b.Visible).Select(b => b.Left).DefaultIfEmpty(Width - Pad).Min() - this.S(12);
        using (var title = new Font("Segoe UI Semibold", 16f)) Kit.Draw(g, s.Name, title, new Rectangle(x - this.S(3), Top0 - this.S(2), Math.Max(10, right - x), this.S(34)), s.Active ? Ui.Ink : Ui.Muted);
        var px = x; px += Kit.Pill(g, this, s.Code, Tone.Neutral, px, Top0 + this.S(46)) + this.S(6);
        px += Kit.Pill(g, this, s.Active ? "Đang giao dịch" : "Đã ngừng giao dịch", s.Active ? Tone.Good : Tone.Neutral, px, Top0 + this.S(46)) + this.S(6);
        if (ledger is { Total: > 0 } l && l.First is { } first && px + this.S(160) < Width - Pad) Kit.Draw(g, "Nhập từ " + Kit.Day(first), Kit.Small, new Rectangle(px + this.S(4), Top0 + this.S(34), Width - Pad - px, this.S(24)), Ui.Muted);
        var y = ContactTop;
        if (contact.Count == 0) Kit.Draw(g, "Chưa có thông tin liên hệ. Sửa thông tin để thêm email, số điện thoại hay người phụ trách.", Kit.Small, new Rectangle(Pad, y, Width - Pad * 2, this.S(22)), Ui.Muted);
        foreach (var (label, value) in contact)
        {
            Kit.Draw(g, label, Kit.Small, new Rectangle(Pad, y, this.S(88), this.S(22)), Ui.Muted);
            Kit.Draw(g, value, label == "Ghi chú" ? Kit.Body : Kit.Strong, new Rectangle(Pad + this.S(90), y - this.S(1), Width - Pad * 2 - this.S(90), this.S(24)), Ui.Ink);
            y += this.S(24);
        }
    }
}

/// <summary>Four figures about the supplier: orders, what is open, what came in this year, and its value (owner) or last receipt.</summary>
internal sealed class SupplierFigures : Control
{
    private List<(string Caption, string Value, string Sub, Color Color)> cells = [];
    internal IReadOnlyList<(string Caption, string Value, string Sub, Color Color)> Cells => cells;
    internal SupplierFigures() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Paper; TabStop = false; AccessibleRole = AccessibleRole.Grouping; AccessibleName = "Số liệu nhà cung cấp"; }
    internal void Set(SuppliersView.Ledger? l, bool detailed, bool owner)
    {
        var none = "—";
        if (l is null) { cells = [("Phiếu nhập", none, "Chưa đọc được phiếu nhập", Ui.Muted)]; AccessibleDescription = "Chưa đọc được phiếu nhập"; Invalidate(); return; }
        var now = DateTimeOffset.UtcNow; var units = detailed ? l.Months(now).Sum(m => m.Units) : (int?)null;
        var open = l.Open; var openParts = new[] { l.Drafts.Count > 0 ? $"{Kit.N(l.Drafts.Count)} chờ duyệt" : "", l.Receiving.Count > 0 ? $"{Kit.N(l.Receiving.Count)} chờ nhận" : "", l.Unclosed.Count > 0 ? $"{Kit.N(l.Unclosed.Count)} đủ hàng chưa đóng" : "" }.Where(x => x.Length > 0);
        cells =
        [
            ("Phiếu nhập", Kit.N(l.Total), l.First is { } f ? "từ " + Kit.Day(f) : "chưa có phiếu nào", Ui.Ink),
            ("Đang mở", Kit.N(open.Count), open.Count == 0 ? "không còn phiếu chờ" : string.Join(" · ", openParts), open.Count > 0 ? Ui.Primary : Ui.Ink),
            ("Nhận trong 12 tháng", units is null ? none : Kit.N(units.Value), units is null ? "API bản cũ chưa có lần nhận" : "sản phẩm" + (l.LastReceipt is { } last ? " · gần nhất " + Kit.Day(last) : ""), Ui.Ink),
            owner ? ("Giá trị đã nhận", l.ReceivedValue is { } v ? Kit.N(v) + " ₫" : none, l.WaitingValue is { } w && w > 0 ? "còn chờ nhận " + Kit.N(w) + " ₫" : detailed ? "theo giá nhập từng dòng" : "API bản cũ chưa có giá nhập", Ui.Ink)
                : ("Lần nhận gần nhất", l.LastReceipt is { } at ? Kit.Day(at) : none, l.LastReceipt is null ? "chưa nhận lần nào" : Kit.Waiting(l.LastReceipt) + " trước", Ui.Ink)
        ];
        AccessibleDescription = string.Join(". ", cells.Select(c => $"{c.Caption}: {c.Value}, {c.Sub}"));
        Invalidate();
    }
    private int Columns(int width) => this.Logical(width) >= 760 ? 4 : 2;
    internal int Measure(int width) => ((cells.Count + Columns(width) - 1) / Columns(width)) * this.S(118) - this.S(8) + this.S(4);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
        var cols = Columns(Width); var gap = this.S(10); var w = (Width - gap * (cols - 1)) / cols; var h = this.S(110);
        for (var i = 0; i < cells.Count; i++)
        {
            var (caption, value, sub, color) = cells[i]; var r = new Rectangle(i % cols * (w + gap), i / cols * (h + this.S(8)), w - 1, h - 1);
            using (var path = FieldPaint.Shape(r, this.S(10))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(Ui.Line); g.DrawPath(edge, path); }
            var pad = this.S(14);
            Kit.Draw(g, caption, Kit.Small, new Rectangle(r.X + pad, r.Y + this.S(8), r.Width - pad * 2, this.S(20)), Ui.Muted);
            Kit.Draw(g, value, Kit.CompactFigure, new Rectangle(r.X + pad - this.S(2), r.Y + this.S(28), r.Width - pad * 2, this.S(32)), color);
            TextRenderer.DrawText(g, sub, Kit.Small, new Rectangle(r.X + pad, r.Y + this.S(62), r.Width - pad * 2, this.S(40)), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }
}

/// <summary>Units received per month over the last twelve months, every column labelled.</summary>
internal sealed class MonthBars : Control
{
    private (DateTime Month, int Units)[]? months;
    internal IReadOnlyList<(DateTime Month, int Units)>? Months => months;
    internal MonthBars() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Paper; TabStop = false; AccessibleRole = AccessibleRole.Chart; AccessibleName = "Hàng nhận theo tháng"; }
    internal void Set((DateTime Month, int Units)[]? values)
    {
        months = values;
        AccessibleDescription = values is null ? "Chưa có dữ liệu lần nhận." : string.Join(", ", values.Where(m => m.Units > 0).Select(m => $"tháng {m.Month:MM/yyyy}: {m.Units}")) is { Length: > 0 } t ? t : "Chưa nhận hàng trong 12 tháng qua.";
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Ui.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = FieldPaint.Shape(box, this.S(10))) { using var fill = new SolidBrush(Ui.Surface); g.FillPath(fill, path); using var edge = new Pen(Ui.Line); g.DrawPath(edge, path); }
        var pad = this.S(16);
        Kit.Draw(g, "Hàng nhận theo tháng", Kit.Section, new Rectangle(pad - this.S(2), this.S(10), Width - pad * 2, this.S(26)), Ui.Ink);
        if (months is null) { Kit.Draw(g, "Chưa đọc được lần nhận hàng.", Kit.Small, new Rectangle(pad, this.S(40), Width - pad * 2, Height - this.S(50)), Ui.Muted, TextFormatFlags.HorizontalCenter); return; }
        var total = months.Sum(m => m.Units);
        Kit.Draw(g, total == 0 ? "Chưa nhận hàng trong 12 tháng qua" : $"{Kit.N(total)} sản phẩm trong 12 tháng", Kit.Small, new Rectangle(pad, this.S(10), Width - pad * 2, this.S(26)), Ui.Muted, TextFormatFlags.Right);
        var top = this.S(48); var bottom = Height - this.S(30); var max = Math.Max(1, months.Max(m => m.Units));
        var slot = (Width - pad * 2) / (float)months.Length; var barW = Math.Max(this.S(6), (int)(slot * .56f));
        using var axis = new Pen(Ui.Line); g.DrawLine(axis, pad, bottom, Width - pad, bottom);
        for (var i = 0; i < months.Length; i++)
        {
            var (month, units) = months[i]; var cx = pad + (int)(slot * i + slot / 2);
            var h = units == 0 ? 0 : Math.Max(this.S(3), (int)((bottom - top - this.S(20)) * units / (double)max));
            var current = i == months.Length - 1;
            if (h > 0) { using var b = new SolidBrush(current ? Ui.Primary : Kit.Blue); using var path = FieldPaint.Shape(new Rectangle(cx - barW / 2, bottom - h, barW, h + this.S(4)), this.S(3)); g.SetClip(new Rectangle(0, 0, Width, bottom)); g.FillPath(b, path); g.ResetClip(); }
            if (units > 0) Kit.Draw(g, Kit.N(units), Kit.SmallStrong, new Rectangle(cx - (int)slot / 2, bottom - h - this.S(20), (int)slot, this.S(18)), Ui.Ink, TextFormatFlags.HorizontalCenter);
            var label = month.Month == 1 || i == 0 ? $"T{month.Month}/{month:yy}" : $"T{month.Month}";
            Kit.Draw(g, label, current ? Kit.SmallStrong : Kit.Small, new Rectangle(cx - (int)slot / 2 - this.S(6), bottom + this.S(4), (int)slot + this.S(12), this.S(20)), current ? Ui.Primary : Ui.Muted, TextFormatFlags.HorizontalCenter);
        }
    }
}

/// <summary>Purchase orders as rows: code, state, what it is for, how much is left, since when; Enter or a click opens it.</summary>
internal sealed class OrderLines : Control
{
    private List<PurchaseOrder> items = []; private string emptyText = ""; private bool detailed = true; private int hover = -1, current = -1;
    internal event Action<PurchaseOrder>? Opened;
    internal IReadOnlyList<PurchaseOrder> Items => items;
    internal string EmptyText => emptyText;
    internal OrderLines() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = Ui.Surface; TabStop = true; AccessibleRole = AccessibleRole.List; }
    internal void Set(IEnumerable<PurchaseOrder> orders, string empty, bool isDetailed)
    {
        items = orders.ToList(); emptyText = empty; detailed = isDetailed; current = items.Count > 0 ? Math.Clamp(current, 0, items.Count - 1) : -1; hover = -1; TabStop = items.Count > 0;
        AccessibleDescription = items.Count == 0 ? empty : string.Join(". ", items.Take(6).Select(Speak));
        Invalidate();
    }
    private int RowH => this.S(detailed ? 56 : 40);
    internal int Measure(int width) => items.Count == 0 ? this.S(30) : items.Count * RowH;
    internal static string Progress(PurchaseOrder o) => o.Lines.Count == 0 ? "" : o.Unclosed ? $"đủ {Kit.N(o.Ordered)}/{Kit.N(o.Ordered)}" : o.Queue == "receive" ? $"còn {Kit.N(o.Remaining)}/{Kit.N(o.Ordered)}" : $"{Kit.N(o.Ordered)} sản phẩm";
    internal static string When(PurchaseOrder o) => o.Queue == "done" ? "nhận đủ " + Kit.Day(o.LastReceipt ?? o.Created) : o.Status == "draft" ? "lập " + Kit.Day(o.Created) : "chờ " + Kit.Waiting(o.Since);
    private string Speak(PurchaseOrder o) => $"{o.Code}, {o.State.Text}, {(detailed ? o.Products + ", " + Progress(o) + ", " : "")}{When(o)}";
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (items.Count == 0) return;
        if (e.KeyCode is Keys.Up or Keys.Down) { var next = current + (e.KeyCode == Keys.Down ? 1 : -1); if (next >= 0 && next < items.Count) { current = next; AccessibleDescription = Speak(items[current]) + ". Enter để mở ở Nhập hàng."; Invalidate(); e.Handled = true; } }
        else if (e.KeyCode is Keys.Enter or Keys.Space && current >= 0) { e.Handled = e.SuppressKeyPress = true; Opened?.Invoke(items[current]); }
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var i = items.Count == 0 ? -1 : Math.Min(items.Count - 1, e.Y / Math.Max(1, RowH)); if (i == hover) return; hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (items.Count == 0) return; var i = Math.Min(items.Count - 1, e.Y / Math.Max(1, RowH)); Focus(); current = i; Invalidate(); if (e.Button == MouseButtons.Left) Opened?.Invoke(items[i]); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); if (current < 0 && items.Count > 0) current = 0; Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (items.Count == 0) { Kit.Draw(g, emptyText, Kit.Small, new Rectangle(this.S(6), 0, Width - this.S(12), Height), Ui.Muted); return; }
        using var line = new Pen(Ui.Line);
        for (var i = 0; i < items.Count; i++)
        {
            var o = items[i]; var r = new Rectangle(0, i * RowH, Width, RowH);
            if (i == hover || Focused && i == current) { using var path = FieldPaint.Shape(Rectangle.Inflate(r, 0, -this.S(2)), this.S(6)); using var fill = new SolidBrush(Ui.Paper); g.FillPath(fill, path); if (Focused && i == current && ShowFocusCues) { using var edge = new Pen(Ui.Focus); g.DrawPath(edge, path); } }
            else if (i > 0) g.DrawLine(line, this.S(6), r.Top, Width - this.S(6), r.Top);
            var pad = this.S(10); var right = Width - pad;
            var when = When(o); var ww = TextFit.Line(g, when, Kit.Small);
            var top = detailed ? r.Top + this.S(6) : r.Top + (RowH - this.S(24)) / 2;
            Kit.Draw(g, when, Kit.Small, new Rectangle(right - ww, top, ww, this.S(24)), Ui.Muted); right -= ww + this.S(10);
            var progress = detailed ? Progress(o) : ""; var pw = progress.Length > 0 ? TextFit.Line(g, progress, Kit.SmallStrong) : 0;
            if (pw > 0) { Kit.Draw(g, progress, Kit.SmallStrong, new Rectangle(right - pw, top, pw, this.S(24)), o.Receivable ? Kit.Blue : Ui.Ink); right -= pw + this.S(10); }
            var (state, tone) = o.State;
            var codeW = Math.Min(Math.Max(this.S(80), right - pad - this.S(140)), TextFit.Line(g, o.Code, Kit.Strong));
            Kit.Draw(g, Kit.TrimCode(g, o.Code, Kit.Strong, codeW), Kit.Strong, new Rectangle(pad - this.S(3), top, codeW, this.S(24)), Ui.Ink);
            if (pad + codeW + this.S(100) < right) Kit.Pill(g, this, state, tone, pad + codeW + this.S(6), top + this.S(12));
            if (detailed) Kit.Draw(g, o.Products + " · " + o.Count, Kit.Small, new Rectangle(pad - this.S(3), top + this.S(24), Width - pad * 2, this.S(20)), Ui.Muted);
        }
    }
}

/// <summary>The change for one supplier, in place of the head of its file: every field in view, what stopping does, save.</summary>
internal sealed class SupplierEditor : Panel
{
    private readonly SuppliersView view;
    private readonly Label codeCaption = Kit.Text("Mã nhà cung cấp", Kit.SmallStrong, Ui.Muted), nameCaption = Kit.Text("Tên nhà cung cấp", Kit.SmallStrong, Ui.Muted), contactCaption = Kit.Text("Thông tin liên hệ", Kit.SmallStrong, Ui.Muted),
        codeHint = Kit.Text("", Kit.Small, Ui.Muted), nameHint = Kit.Text("", Kit.Small, Ui.Muted), contactHint = Kit.Text("", Kit.Small, Ui.Muted), stateCaption = Kit.Text("Giao dịch", Kit.SmallStrong, Ui.Muted),
        changes = Kit.Text("", Kit.Small, Ui.Muted), gate = Kit.Text("", Kit.Small, Ui.Muted);
    private readonly TextBox code = new() { Name = "supplierCode", AccessibleName = "Mã nhà cung cấp", CharacterCasing = CharacterCasing.Upper }, name = new() { Name = "supplierName", AccessibleName = "Tên nhà cung cấp" },
        contact = new() { Name = "supplierContact", AccessibleName = "Thông tin liên hệ", Multiline = true, AcceptsReturn = true, Height = 66, ScrollBars = ScrollBars.None };
    private readonly Control codeSurface, nameSurface, contactSurface;
    private readonly ChoiceTile onTile, offTile;
    private readonly Notice impact = new("supplierImpact"), note = new("supplierNote");
    private readonly Button cancel, save;
    private string title = ""; private bool filling, built, isNew;
    private int dividerY;

    internal Button SaveButton => save;
    internal Button CancelButton => cancel;
    internal TextBox CodeBox => code;
    internal TextBox NameBox => name;
    internal TextBox ContactBox => contact;
    internal string Code => code.Text;
    internal string NameText => name.Text;
    internal string Contact => contact.Text;
    internal string CodeHint => codeHint.Text;
    internal string NameHint => nameHint.Text;
    internal string ContactHint => contactHint.Text;
    internal string ImpactText => impact.Visible ? impact.Text : "";
    internal Tone ImpactTone { get; private set; }
    internal string NoteText => note.Visible ? note.Text : "";
    internal string GateText => gate.Text;
    internal string ChangesText => changes.Text;
    internal string TitleText => title;
    internal ChoiceTile ActiveChoice => onTile;
    internal ChoiceTile StopChoice => offTile;
    internal IReadOnlyList<Control> Fields => [codeSurface, nameSurface, contactSurface, onTile, offTile, save, cancel];
    internal string FirstProblem => new[] { codeHint, nameHint, contactHint }.FirstOrDefault(l => l.ForeColor == Ui.Danger)?.Text ?? "";

    internal SupplierEditor(SuppliersView view)
    {
        this.view = view; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Grouping;
        code.Width = 120; name.Width = 120; contact.Width = 120;
        codeSurface = Ui.FrameInput(code); nameSurface = Ui.FrameInput(name); contactSurface = Ui.FrameInput(contact);
        foreach (var s in new[] { codeSurface, nameSurface, contactSurface }) s.Dock = DockStyle.None;
        code.PlaceholderText = "Ví dụ: NCC-FPT"; name.PlaceholderText = "Tên trên hóa đơn của nhà cung cấp"; contact.PlaceholderText = "Mỗi dòng một mục: email, số điện thoại, người phụ trách…";
        foreach (var box in new[] { code, name, contact }) box.TextChanged += (_, _) => { if (!filling) view.Typed(); };
        onTile = new ChoiceTile("on", "Đang giao dịch", "Chọn được khi lập phiếu nhập") { Name = "supplierActive", Tag = "trade", Accent = Kit.Available };
        offTile = new ChoiceTile("off", "Ngừng giao dịch", "Không lập phiếu mới, không duyệt phiếu nháp") { Name = "supplierStop", Tag = "trade", Accent = Ui.Danger };
        onTile.Click += (_, _) => view.Pick(true); offTile.Click += (_, _) => view.Pick(false);
        cancel = Ui.Button("Hủy", (_, _) => view.Cancel()); cancel.Name = "supplierCancel";
        save = Ui.Button("Lưu thay đổi", async (_, _) => await view.SaveAsync(), true); save.Name = "supplierSave";
        foreach (var l in new[] { codeHint, nameHint, contactHint, changes }) l.AutoEllipsis = false;
        var i = 0; foreach (var c in new Control[] { codeSurface, nameSurface, contactSurface, onTile, offTile, cancel, save }) c.TabIndex = i++;
        Controls.AddRange([codeCaption, codeSurface, codeHint, nameCaption, nameSurface, nameHint, contactCaption, contactSurface, contactHint, stateCaption, onTile, offTile, impact, note, changes, gate, cancel, save]);
        built = true;
    }
    internal void Open(SuppliersView.Draft d)
    {
        filling = true; code.Text = d.Base?.Code ?? ""; name.Text = d.Base?.Name ?? ""; contact.Text = (d.Base?.Contact ?? "").Replace("\r\n", "\n").Replace("\n", Environment.NewLine); filling = false;
        isNew = d.IsNew; Visible = true; Update(d, false);
    }
    internal void Close() { Visible = false; }
    internal void FocusFirst() { var target = isNew ? code : name; target.Focus(); target.SelectAll(); }
    internal void FocusSave() { if (save.Enabled) save.Focus(); else (new[] { code, name, contact }.FirstOrDefault(b => b.Enabled) ?? (Control)cancel).Focus(); }
    private static void Hint(Label label, string? problem, string text, bool warn = false) { label.Text = problem ?? text; label.ForeColor = problem is not null ? Ui.Danger : warn ? Ui.Warning : Ui.Muted; }

    internal void Update(SuppliersView.Draft d, bool saving)
    {
        var s = d.Base; var t = view.Chosen(d); var all = view.Suppliers; var ledger = s is null ? null : view.LedgerOf(s);
        title = d.IsNew ? "Thêm nhà cung cấp" : "Sửa nhà cung cấp · " + s!.Code; AccessibleName = title;
        Hint(codeHint, SuppliersView.CodeProblem(t.Code, d.Id, all), s is not null && s.Code != SuppliersView.Normal(t.Code) ? $"Đang là {s.Code}. Mã mới hiện trên mọi phiếu nhập của nhà cung cấp này." : "Chữ in hoa, 2–40 ký tự, không trùng nhà cung cấp khác.", s is not null && s.Code != SuppliersView.Normal(t.Code));
        var twin = SuppliersView.NameTwin(t.Name, d.Id, all);
        Hint(nameHint, SuppliersView.NameProblem(t.Name), twin ?? "Hiện ở ô chọn khi lập phiếu nhập và trên từng phiếu.", twin is not null);
        var lines = SuppliersView.ContactLines(t.Contact);
        Hint(contactHint, SuppliersView.ContactProblem(t.Contact), lines.Count == 0 ? "Không bắt buộc. Kho dùng khi cần gọi hỏi hàng." : "Trang hiểu là: " + string.Join(" · ", lines.Select(l => l.Label + " " + l.Value)));
        onTile.Current = s?.Active == true; offTile.Current = s is { Active: false }; onTile.On = d.Active; offTile.On = !d.Active;
        stateCaption.Text = s is null ? "Giao dịch" : "Giao dịch · đang " + (s.Active ? "giao dịch" : "ngừng");
        var (text, tone) = SuppliersView.Impact(s, t, ledger, view.Owner); impact.Show(text, tone); ImpactTone = tone;
        note.Show(d.Note, d.NoteTone);
        changes.Text = s is not null && SuppliersView.Same(s, t) ? "" : "Khi lưu: " + string.Join("; ", SuppliersView.ChangeLines(s, t)) + ".";
        foreach (var box in new[] { code, name, contact }) box.Enabled = !saving;
        onTile.Enabled = offTile.Enabled = !saving;
        save.Text = save.AccessibleName = d.IsNew ? "Thêm nhà cung cấp" : s!.Active && !d.Active ? "Lưu và ngừng giao dịch" : !s.Active && d.Active ? "Lưu và giao dịch lại" : "Lưu thay đổi";
        var blocked = view.Gate(d); gate.Text = saving ? "" : blocked ?? "";
        save.Enabled = blocked is null && !saving; cancel.Enabled = !saving;
        PerformLayout(); Invalidate();
    }

    internal int Arrange(int width, bool apply)
    {
        void Place(Control c, int x, int y, int w, int h) { if (apply) c.SetBounds(x, y, Math.Max(0, w), Math.Max(0, h)); }
        int Wrap(Label l, int x, int y, int w) { var h = TextFit.Wrap(this, l.Text, Kit.Small, w); Place(l, x, y, w, h); return h; }
        int pad = this.S(18), gap = this.S(18), top = this.S(58), field = this.S(42);
        var inner = width - pad * 2; var pair = this.Logical(inner) >= 560;
        var codeW = pair ? Math.Min(this.S(240), inner * 36 / 100) : inner; var nameX = pair ? pad + codeW + gap : pad; var nameW = pair ? width - pad - nameX : inner;
        var y = top;
        Place(codeCaption, pad, y, codeW, this.S(20)); if (pair) Place(nameCaption, nameX, y, nameW, this.S(20)); y += this.S(22);
        Place(codeSurface, pad, y, codeW, field); if (pair) Place(nameSurface, nameX, y, nameW, field); y += field + this.S(4);
        if (pair) { var h1 = TextFit.Wrap(this, codeHint.Text, Kit.Small, codeW); var h2 = TextFit.Wrap(this, nameHint.Text, Kit.Small, nameW); Place(codeHint, pad, y, codeW, h1); Place(nameHint, nameX, y, nameW, h2); y += Math.Max(h1, h2) + this.S(12); }
        else
        {
            y += Wrap(codeHint, pad, y, inner) + this.S(12);
            Place(nameCaption, pad, y, inner, this.S(20)); y += this.S(22);
            Place(nameSurface, pad, y, inner, field); y += field + this.S(4);
            y += Wrap(nameHint, pad, y, inner) + this.S(12);
        }
        Place(contactCaption, pad, y, inner, this.S(20)); y += this.S(22);
        Place(contactSurface, pad, y, inner, this.S(84)); y += this.S(88);
        y += Wrap(contactHint, pad, y, inner) + this.S(12);
        Place(stateCaption, pad, y, inner, this.S(20)); y += this.S(24);
        var tileW = (inner - this.S(8)) / 2;
        if (this.Logical(tileW) >= 320) { Place(onTile, pad, y, tileW, this.S(54)); Place(offTile, pad + tileW + this.S(8), y, tileW, this.S(54)); y += this.S(62); }
        else { Place(onTile, pad, y, inner, this.S(54)); y += this.S(58); Place(offTile, pad, y, inner, this.S(54)); y += this.S(62); }
        if (impact.Visible) { var ih = impact.Measure(inner); Place(impact, pad, y, inner, ih); y += ih + this.S(8); } else Place(impact, pad, y, inner, 0);
        if (note.Visible) { var nh = note.Measure(inner); Place(note, pad, y, inner, nh); y += nh + this.S(8); } else Place(note, pad, y, inner, 0);
        if (apply) dividerY = y + this.S(4);
        y += this.S(16);
        var buttonsW = Kit.Fit(save).Width + Kit.Fit(cancel).Width + this.S(8);
        var rowWide = this.Logical(width) >= 640;
        var textW = rowWide ? inner - buttonsW - this.S(16) : inner;
        var ch = changes.Text.Length > 0 ? TextFit.Wrap(this, changes.Text, Kit.Small, textW) : 0; Place(changes, pad, y, textW, ch);
        var gh = gate.Text.Length > 0 ? this.S(20) : 0;
        gate.TextAlign = ContentAlignment.MiddleLeft;
        if (rowWide)
        {
            Place(gate, pad, y + ch, textW, gh);
            var right = width - pad; var bh = this.S(40);
            foreach (var b in new[] { save, cancel }) { var size = Kit.Fit(b); right -= size.Width; Place(b, right, y + (bh - size.Height) / 2, size.Width, size.Height); right -= this.S(8); }
            return Math.Max(y + ch + gh, y + bh) + pad;
        }
        y += ch + (ch > 0 ? this.S(4) : 0); Place(gate, pad, y, inner, gh); y += gh + (gh > 0 ? this.S(4) : 0);
        var rx = width - pad;
        foreach (var b in new[] { save, cancel }) { var size = Kit.Fit(b); rx -= size.Width; Place(b, rx, y, size.Width, size.Height); rx -= this.S(8); }
        return y + this.S(40) + pad;
    }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (built && Width > 40 && Visible) Arrange(Width, true); }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle);
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10)); using var fill = new SolidBrush(Ui.Surface); using var border = new Pen(Ui.Focus, this.S(1.5f));
        e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; var pad = this.S(18);
        using var font = new Font("Segoe UI Semibold", 14f);
        Kit.Draw(g, title, font, new Rectangle(pad - this.S(2), this.S(10), Width - pad * 2, this.S(36)), Ui.Ink);
        if (dividerY > 0) { using var line = new Pen(Ui.Line); g.DrawLine(line, pad, dividerY, Width - pad, dividerY); }
    }
}
