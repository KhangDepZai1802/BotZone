using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 22 · Cài đặt cửa hàng (D66–D69). The four policies a customer meets. Each one is edited in place, beside a
/// preview of what the customer will see. A save names the version it was edited from, and the server writes only if
/// that is still the current version (D04), so two owners never overwrite each other. The history column says who
/// changed what, and why.
/// </summary>
internal sealed class SettingsView : WorkspacePage
{
    internal sealed record Policy(string Kind, string Key, string Title, string Verb, string[] Fields);
    internal sealed record Revision(string Key, int Version, JsonElement Value, JsonElement? Previous, DateTimeOffset? At, string By, string Reason);
    internal sealed record Setting(string Key, int Version, JsonElement Value, IReadOnlyList<Revision> History);
    internal sealed record Change(string Field, string Before, string After);

    /// <summary>One policy being edited: the version the save is checked against, and what that version held.</summary>
    internal sealed class Draft(Policy policy, Setting from)
    {
        internal Policy Policy { get; } = policy;
        internal Setting Base { get; set; } = from;
        internal Dictionary<string, string> Origin { get; set; } = Read(from, policy);
        /// <summary>A newer version that changed what is being edited to something else; the owner decides.</summary>
        internal Setting? Theirs { get; set; }
        internal string[] Conflicts { get; set; } = [];
        internal string Note { get; set; } = "";
        internal Tone NoteTone { get; set; } = Tone.Info;
    }

    internal static readonly Policy[] Policies =
    [
        new("shipping", "commerce", "Giao hàng", "Sửa phí giao hàng", ["shippingVnd", "freeShippingVnd"]),
        new("returns", "commerce", "Trả hàng", "Sửa thời hạn trả hàng", ["returnDays"]),
        new("points", "commerce", "Điểm thưởng", "Sửa cách tích và đổi điểm", ["pointsPerVnd", "pointValueVnd", "maxPointsPercent"]),
        new("currency", "exchangeRateVnd", "Quy đổi giá hiển thị", "Sửa tỷ giá", ["exchangeRateVnd"]),
    ];
    private static readonly string[] CommerceFields = ["shippingVnd", "freeShippingVnd", "returnDays", "pointsPerVnd", "pointValueVnd", "maxPointsPercent"];

    internal static string FieldName(string field) => field switch
    {
        "shippingVnd" => "Phí giao", "freeShippingVnd" => "Miễn phí giao từ", "returnDays" => "Thời hạn trả hàng",
        "pointsPerVnd" => "Chi tiêu để tích 1 điểm", "pointValueVnd" => "Giá trị 1 điểm", "maxPointsPercent" => "Trần giảm bằng điểm",
        "exchangeRateVnd" => "1 đô la Mỹ bằng", _ => field
    };
    internal static string Unit(string field) => field switch { "returnDays" => "ngày", "maxPointsPercent" => "%", _ => "₫" };
    internal static string Display(string field, string raw) => raw.Length == 0 ? "chưa có" : field switch { "returnDays" => raw + " ngày", "maxPointsPercent" => raw + "%", _ => Ui.Money(raw) };
    /// <summary>What the owner typed, without the separators and units people naturally add (35.000 ₫, 14 ngày).</summary>
    /// <summary>A stored value as it is typed: money with thousands separators (35.000), days and percent as they are.</summary>
    internal static string Typing(string field, string raw) => Unit(field) == "₫" && long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) : raw;
    internal static string Clean(string typed) => new(typed.Where(c => char.IsAsciiDigit(c) || c == '-').ToArray());
    internal static string Value(string key, JsonElement value, string field) =>
        key == "exchangeRateVnd" ? value.ValueKind switch { JsonValueKind.String => value.GetString() ?? "", JsonValueKind.Number => value.ToString(), _ => "" } : Ui.Text(value, field);
    internal static Dictionary<string, string> Read(Setting setting, Policy policy) => policy.Fields.ToDictionary(f => f, f => Value(setting.Key, setting.Value, f));

    /// <summary>The same limits as the server (ValidateSetting), said where the number is typed.</summary>
    internal static string? Problem(string field, string typed)
    {
        var raw = Clean(typed);
        if (raw.Length == 0) return "Nhập một số.";
        if (!long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) return "Nhập số nguyên không âm.";
        return field switch
        {
            "shippingVnd" or "freeShippingVnd" when n > 1_000_000_000 => "Tối đa 1.000.000.000 ₫.",
            "pointsPerVnd" or "pointValueVnd" when n is < 1 or > 1_000_000_000 => "Từ 1 ₫ đến 1.000.000.000 ₫.",
            "maxPointsPercent" when n > 100 => "Từ 0 đến 100%.",
            "returnDays" when n is < 1 or > 365 => "Từ 1 đến 365 ngày.",
            "exchangeRateVnd" when n is < 1 or >= 10_000_000 => "Từ 1 ₫ đến dưới 10.000.000 ₫.",
            _ => null
        };
    }
    internal static string? ReasonProblem(string reason) => reason.Trim().Length switch { 0 => "Cần lý do để lưu.", < 5 => "Lý do cần ít nhất 5 ký tự.", > 2000 => "Lý do tối đa 2.000 ký tự.", _ => null };

    /// <summary>
    /// Fields that a newer version changed to something other than what is typed here. Only those need a decision; a
    /// change elsewhere (another policy of the same key, or the very value typed here) is kept without asking.
    /// </summary>
    internal static string[] Clashes(Policy policy, IReadOnlyDictionary<string, string> origin, IReadOnlyDictionary<string, string> theirs, IReadOnlyDictionary<string, string> typed) =>
        policy.Fields.Where(f => theirs[f] != origin[f] && theirs[f] != Clean(typed[f])).ToArray();

    /// <summary>The whole value to write: the version the save is checked against, with this policy's fields replaced.</summary>
    internal static object Payload(Policy policy, Setting against, IReadOnlyDictionary<string, string> typed)
    {
        if (policy.Key == "exchangeRateVnd") return Clean(typed["exchangeRateVnd"]);
        var value = new Dictionary<string, object?>();
        if (against.Value.ValueKind == JsonValueKind.Object) foreach (var p in against.Value.EnumerateObject()) value[p.Name] = p.Value.Clone();
        foreach (var f in policy.Fields) value[f] = f is "returnDays" or "maxPointsPercent" ? long.Parse(Clean(typed[f]), CultureInfo.InvariantCulture) : Clean(typed[f]);
        return value;
    }

    internal static List<Change> Diff(string key, JsonElement? before, JsonElement after)
    {
        var fields = key == "exchangeRateVnd" ? ["exchangeRateVnd"] : CommerceFields;
        var result = new List<Change>();
        if (before is not { } old) return result;
        foreach (var f in fields) { string a = Value(key, old, f), b = Value(key, after, f); if (a != b) result.Add(new(f, a, b)); }
        return result;
    }
    internal static JsonElement? Before(Setting setting, Revision revision) => revision.Previous ?? setting.History.FirstOrDefault(x => x.Version == revision.Version - 1)?.Value;
    /// <summary>The policies of a key that a list of changes touches, in page order.</summary>
    internal static string Touched(string key, IEnumerable<Change> changes)
    {
        var fields = changes.Select(c => c.Field).ToHashSet();
        var titles = Policies.Where(p => p.Key == key && p.Fields.Any(fields.Contains)).Select(p => p.Title).ToArray();
        return titles.Length > 0 ? string.Join(", ", titles) : key == "exchangeRateVnd" ? "Quy đổi giá hiển thị" : "Chính sách đơn hàng";
    }

    internal static Setting Parse(JsonElement row)
    {
        var key = Ui.Text(row, "id", "key");
        var history = new List<Revision>();
        if (row.TryGetProperty("history", out var h) && h.ValueKind == JsonValueKind.Array)
            foreach (var r in h.EnumerateArray())
                history.Add(new(key, Kit.Int(r, "version_no"), r.TryGetProperty("value", out var v) ? v.Clone() : default,
                    r.TryGetProperty("previous", out var p) && p.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) ? p.Clone() : null,
                    Kit.When(r, "changed_at"), Ui.Text(r, "changed_by"), Ui.Text(r, "reason")));
        return new(key, Kit.Int(row, "version"), row.TryGetProperty("value", out var value) ? value.Clone() : default, history.OrderByDescending(x => x.Version).ToList());
    }

    private readonly Dictionary<string, Setting> settings = [];
    private readonly List<PolicyCard> cards = [];
    private readonly ScrollArea board = new(Ui.Paper);
    private readonly Notice banner = new("settingsBanner");
    private readonly Card historyCard = new() { Title = "Lịch sử thay đổi", Name = "settingsHistory" };
    private readonly ScrollArea historyScroll = new();
    private readonly HistoryList history = new() { Name = "settingsHistoryList" };
    private readonly EmptyPanel empty = new("settingsEmpty");
    private Draft? draft;
    private bool saving, outdated, wide;

    internal Draft? Editing => draft;
    internal IReadOnlyDictionary<string, Setting> Current => settings;
    internal bool Outdated => outdated;
    internal bool Wide => wide;
    internal IReadOnlyList<PolicyCard> Cards => cards;
    internal HistoryList History => history;

    internal SettingsView(ApiClient api) : base(api, "Cài đặt cửa hàng")
    {
        Subtitle = "Bốn chính sách khách gặp khi mua. Mỗi lần lưu là một bản mới, ghi người sửa và lý do.";
        AddAction(QuietRefresh(async (_, _) => await RefreshAsync()));
        board.Body.BackColor = Ui.Paper;
        board.Body.Controls.Add(banner);
        foreach (var policy in Policies) { var card = new PolicyCard(this, policy); cards.Add(card); board.Body.Controls.Add(card); }
        historyCard.Note = "12 bản gần nhất mỗi mục"; historyCard.BodyInset = 14;
        historyCard.SetBody(historyScroll); historyScroll.Body.Controls.Add(history);
        Controls.Add(board); Controls.Add(historyCard); Controls.Add(empty);
    }

    public override Task RefreshAsync() => LoadLatestAsync(t => Api.GetAsync<JsonElement>("api/admin/data/settings?page=1&pageSize=20", t), Apply);

    private void Apply(JsonElement data)
    {
        var rows = Ui.Rows(data);
        settings.Clear();
        foreach (var row in rows) { var s = Parse(row); if (s.Key.Length > 0) settings[s.Key] = s; }
        // A server before D66 neither returns the history nor checks the version on save: editing could overwrite
        // another owner's change without a word, so the page only shows the policies.
        outdated = rows.Count > 0 && rows.All(r => !r.TryGetProperty("history", out _));
        banner.Show(outdated ? "Cần cập nhật API cho Cài đặt cửa hàng. API đang chạy bản cũ nên chưa trả lịch sử thay đổi và chưa chặn ghi đè khi hai phiên cùng sửa. Trang chỉ cho xem. Chạy lại API từ mã nguồn hiện tại rồi bấm Làm mới." : "", Tone.Warn);
        var any = Policies.Any(p => settings.ContainsKey(p.Key));
        empty.Visible = !any;
        if (!any) empty.Set("Chưa có thiết lập cửa hàng", "Máy chủ chưa có chính sách giao hàng, trả hàng, điểm thưởng hay tỷ giá. Chạy dữ liệu khởi tạo rồi bấm Làm mới.", "Làm mới", () => _ = RefreshAsync());
        if (draft is not null && !settings.ContainsKey(draft.Policy.Key)) { CardOf(draft.Policy).Close(); draft = null; }
        if (draft is not null && !saving) Reconcile(draft, settings[draft.Policy.Key], CardOf(draft.Policy).Typed);
        history.Set(Revisions(), outdated);
        Sync();
        if (outdated) { Status.ForeColor = Ui.Warning; Status.Text = "API bản cũ: chưa kiểm phiên bản khi ghi cài đặt (D66)."; }
        else if (!saving) { Status.ForeColor = Ui.Muted; Status.Text = any ? "Đã cập nhật lúc " + DateTimeOffset.Now.ToString("HH:mm") + "." : ""; }
        Rearrange();
    }

    /// <summary>Every saved version of the policies on this page, newest first, with what it changed.</summary>
    private List<HistoryList.Entry> Revisions()
    {
        var list = new List<HistoryList.Entry>();
        foreach (var setting in settings.Values.Where(s => Policies.Any(p => p.Key == s.Key)))
            foreach (var revision in setting.History)
            {
                var before = Before(setting, revision);
                var changes = Diff(setting.Key, before, revision.Value);
                List<string> lines = before is null ? ["Bản cũ nhất còn lưu. Chưa có bản trước để so."]
                    : changes.Count == 0 ? ["Lưu lại, không đổi giá trị."]
                    : changes.Select(c => $"{FieldName(c.Field)}: {Display(c.Field, c.Before)} → {Display(c.Field, c.After)}").ToList();
                list.Add(new(setting.Key, revision.Version, before is null || changes.Count == 0 ? (setting.Key == "exchangeRateVnd" ? "Quy đổi giá hiển thị" : "Chính sách đơn hàng") : Touched(setting.Key, changes),
                    revision.At, lines, revision.By.Length > 0 ? revision.By : "Không rõ người sửa", revision.Reason, changes.Count > 0));
            }
        return list.OrderByDescending(x => x.At ?? DateTimeOffset.MinValue).ThenByDescending(x => x.Version).ToList();
    }

    /// <summary>The last time this policy's own values changed, not merely the last save of its key.</summary>
    private string LastChange(Policy policy, Setting setting)
    {
        foreach (var revision in setting.History)
        {
            var changes = Diff(setting.Key, Before(setting, revision), revision.Value);
            if (changes.Any(c => policy.Fields.Contains(c.Field))) return $"Đổi {Kit.Day(revision.At)} · {revision.By}";
        }
        if (setting.History.Count == 0) return outdated ? "Cần API mới để xem lần đổi gần nhất" : "Chưa có lần lưu nào được ghi lại";
        var oldest = setting.History[^1];
        // The oldest saved version with nothing before it: the value has held since then. Otherwise only the shown saves are known.
        return Before(setting, oldest) is null ? $"Không đổi từ {Kit.Day(oldest.At)}" : $"Không đổi trong {setting.History.Count} lần lưu gần nhất";
    }

    internal void Reveal(Control control) { if (control.Visible) board.Reveal(control); }
    private PolicyCard CardOf(Policy policy) => cards.First(c => c.Policy == policy);

    /// <summary>Puts every card in step with the data and with the one being edited.</summary>
    private void Sync()
    {
        foreach (var card in cards)
        {
            card.Visible = settings.TryGetValue(card.Policy.Key, out var s);
            if (s is null) continue;
            var blocked = outdated ? "API bản cũ chưa kiểm phiên bản khi ghi. Chỉ xem được." : draft is not null && draft.Policy != card.Policy ? $"Đang sửa {draft.Policy.Title}. Lưu hoặc hủy trước." : "";
            card.ShowCurrent(s, LastChange(card.Policy, s), blocked);
            if (draft?.Policy == card.Policy) card.Update(draft, saving);
        }
    }

    internal void Open(PolicyCard card)
    {
        if (draft is not null || saving || outdated || !settings.TryGetValue(card.Policy.Key, out var setting)) return;
        draft = new Draft(card.Policy, setting);
        card.Open(draft);
        Sync(); Rearrange(); board.Reveal(card); card.FocusFirst();
        Status.ForeColor = Ui.Muted; Status.Text = $"Đang sửa {card.Policy.Title} từ bản {setting.Version}. Chưa ghi gì cho tới khi bấm Lưu.";
    }

    internal void Cancel()
    {
        if (draft is null || saving) return;
        var card = CardOf(draft.Policy); draft = null; card.Close();
        Sync(); Rearrange(); card.FocusEdit();
        Status.ForeColor = Ui.Muted; Status.Text = $"Đã hủy sửa {card.Policy.Title}. Không ghi gì.";
    }

    internal void Typed() { if (draft is not null) CardOf(draft.Policy).Update(draft, saving); }

    /// <summary>Takes the newer version for the fields in conflict; the rest of what was typed stays to be saved.</summary>
    internal void TakeTheirs()
    {
        if (draft is not { Theirs: { } theirs } d || saving) return;
        var card = CardOf(d.Policy); var values = Read(theirs, d.Policy); var taken = d.Conflicts.Select(FieldName).ToArray();
        card.Fill(d.Conflicts.ToDictionary(f => f, f => values[f]));
        d.Base = theirs; d.Origin = values; d.Theirs = null; d.Conflicts = [];
        if (d.Policy.Fields.All(f => Clean(card.Typed[f]) == values[f]))
        {
            draft = null; card.Close(); Sync(); Rearrange(); card.FocusEdit();
            Status.ForeColor = Ui.Muted; Status.Text = $"Đã lấy {d.Policy.Title} theo bản {theirs.Version}. Không còn gì để lưu.";
            return;
        }
        d.Note = $"Đã lấy {string.Join(", ", taken)} theo bản {theirs.Version}. Phần còn lại bạn sửa vẫn giữ, chưa ghi gì."; d.NoteTone = Tone.Info;
        Status.ForeColor = Ui.Muted; Status.Text = $"Đang sửa {d.Policy.Title} từ bản {theirs.Version}. Chưa ghi gì cho tới khi bấm Lưu.";
        card.Update(d, saving); Rearrange(); card.FocusFirst();
    }

    /// <summary>
    /// A newer version arrived while editing. If it left this policy's fields alone, or set them to what is typed here,
    /// the edit moves onto it. Otherwise the owner sees both values and decides (D04).
    /// </summary>
    private static bool Reconcile(Draft d, Setting latest, IReadOnlyDictionary<string, string> typed)
    {
        if (latest.Version == d.Base.Version) return true;
        var theirs = Read(latest, d.Policy);
        var clashes = Clashes(d.Policy, d.Origin, theirs, typed);
        var by = latest.History.FirstOrDefault(x => x.Version == latest.Version);
        var who = by is null ? "Phiên khác" : $"{by.By} ({Kit.Moment(by.At)})";
        if (clashes.Length > 0)
        {
            d.Theirs = latest; d.Conflicts = clashes;
            d.Note = $"{who} vừa lưu bản {latest.Version} và đổi đúng chỗ bạn sửa, nên chưa ghi gì. " +
                string.Join("; ", clashes.Select(f => $"{FieldName(f)}: bản {latest.Version} là {Display(f, theirs[f])}, bạn nhập {Display(f, Clean(typed[f]))}")) +
                $". Giữ bản của bạn, hoặc lấy theo bản {latest.Version}.";
            d.NoteTone = Tone.Warn;
            return false;
        }
        var other = Diff(latest.Key, d.Base.Value, latest.Value).Where(c => !d.Policy.Fields.Contains(c.Field)).ToList();
        d.Note = $"{who} vừa lưu bản {latest.Version}" + (other.Count > 0 ? $" (đổi {Touched(latest.Key, other)})" : "") + ". Phần bạn đang sửa không bị ảnh hưởng; khi lưu, phần kia được giữ.";
        d.NoteTone = Tone.Info; d.Base = latest; d.Origin = theirs; d.Theirs = null; d.Conflicts = [];
        return true;
    }

    internal async Task SaveAsync()
    {
        if (draft is not { } d || saving) return;
        var card = CardOf(d.Policy);
        if (!card.CanSave(d)) return;
        // "Lưu bản của tôi" after a conflict: the newer version is now the one the save is checked against.
        if (d.Theirs is { } theirs) { d.Base = theirs; d.Origin = Read(theirs, d.Policy); d.Theirs = null; d.Conflicts = []; }
        var typed = card.Typed.ToDictionary(x => x.Key, x => x.Value); var reason = card.Reason; var moved = "";
        saving = true; d.Note = "";
        var done = false;
        try
        {
            using (Ui.Busy(card.SaveButton, "Đang lưu…"))
            {
                card.Update(d, true);
                for (var attempt = 0; ; attempt++)
                {
                    var input = new Dictionary<string, object?> { ["key"] = d.Policy.Key, ["value"] = Payload(d.Policy, d.Base, typed), ["reason"] = reason, ["expectedVersion"] = d.Base.Version };
                    try
                    {
                        await Api.CommandAsync("update_settings", input, Api.PendingCommands.For("update_settings", input));
                        Api.PendingCommands.Succeeded("update_settings", input);
                        done = true; break;
                    }
                    catch (ApiException ex) when (ex.Code == "SETTINGS_CONFLICT" && attempt < 3)
                    {
                        var fresh = await Api.GetAsync<JsonElement>("api/admin/data/settings?page=1&pageSize=20");
                        if (IsDisposed) return;
                        Apply(fresh);
                        if (draft != d || !settings.TryGetValue(d.Policy.Key, out var latest)) return;
                        if (!Reconcile(d, latest, typed)) { Status.ForeColor = Ui.Warning; Status.Text = $"{d.Policy.Title}: bản {latest.Version} vừa được lưu ở phiên khác, cùng chỗ bạn sửa, nên chưa ghi gì."; return; }
                        moved = d.Note;
                        if (d.Policy.Fields.All(f => Clean(typed[f]) == d.Origin[f]))
                        {
                            draft = null; card.Close(); saving = false; Sync(); Rearrange(); card.FocusEdit();
                            Status.ForeColor = Ui.Muted; Status.Text = $"Phiên khác vừa lưu đúng giá trị bạn nhập cho {d.Policy.Title} ở bản {latest.Version}. Không cần lưu thêm.";
                            return;
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            var unknown = ex is HttpRequestException or OperationCanceledException;
            d.Note = unknown ? "Chưa rõ kết quả vì kết nối bị ngắt khi gửi. Giá trị bạn nhập vẫn giữ. Bấm Lưu lại với cùng nội dung vẫn an toàn: máy chủ nhận ra yêu cầu cũ. Bấm Làm mới để xem đã lưu chưa."
                : Ui.Error(ex) + " Giá trị bạn nhập vẫn giữ.";
            d.NoteTone = unknown ? Tone.Warn : Tone.Bad;
            Status.ForeColor = Ui.Warning; Status.Text = unknown ? $"{d.Policy.Title}: chưa rõ kết quả lưu." : $"{d.Policy.Title}: chưa lưu được. {Ui.Error(ex)}";
        }
        finally
        {
            saving = false;
            if (!IsDisposed && draft == d) { card.Update(d, false); Rearrange(); if (!done) card.FocusSave(); }
        }
        if (!done || IsDisposed) return;
        draft = null; card.Close();
        await RefreshAsync();
        if (IsDisposed) return;
        var version = settings.TryGetValue(d.Policy.Key, out var now) ? now.Version : d.Base.Version + 1;
        Status.ForeColor = Ui.Success;
        Status.Text = (d.Policy.Key == "exchangeRateVnd"
            ? $"Đã lưu tỷ giá thành bản {version}. Giá quy đổi sang đô la dùng tỷ giá mới; giá bán và hóa đơn vẫn tính bằng đồng."
            : $"Đã lưu {d.Policy.Title} thành bản {version}. Đơn đặt từ bây giờ theo chính sách mới; đơn đã đặt giữ chính sách lúc đặt.")
            + (moved.Length > 0 ? " " + moved.Split(". ")[0] + "; phần đó được giữ." : "");
        Ui.Pulse(card); card.FocusEdit();
    }

    protected override void Arrange(Rectangle area)
    {
        empty.Bounds = area;
        board.Visible = historyCard.Visible = !empty.Visible;
        if (empty.Visible) return;
        var gap = this.S(16);
        wide = this.Logical(area.Width) >= 1100;
        if (wide)
        {
            if (historyCard.Parent != this) Controls.Add(historyCard);
            var side = this.S(Math.Clamp(this.Logical(area.Width) * 30 / 100, 330, 420));
            historyCard.SetBounds(area.Right - side, area.Top, side, area.Height);
            board.SetBounds(area.Left, area.Top, area.Width - side - gap, area.Height);
        }
        else
        {
            if (historyCard.Parent != board.Body) board.Body.Controls.Add(historyCard);
            board.Bounds = area;
        }
        var width = board.Width - this.S(16);
        var y = 0;
        if (banner.Visible) { var h = banner.Measure(width); banner.SetBounds(0, 0, width, h); y = h + gap; }
        var columns = this.Logical(width) >= 760 ? 2 : 1; var column = columns == 2 ? (width - gap) / 2 : width;
        var col = 0; var row = 0;
        foreach (var card in cards.Where(c => c.Visible))
        {
            if (card.Editing)
            {
                if (col > 0) { y += row + gap; col = 0; row = 0; }
                var h = card.Arrange(width, false); card.SetBounds(0, y, width, h); y += h + gap; continue;
            }
            var height = this.S(256);
            card.SetBounds(col * (column + gap), y, column, height); row = Math.Max(row, height);
            if (++col == columns) { y += row + gap; col = 0; row = 0; }
        }
        if (col > 0) y += row + gap;
        if (!wide)
        {
            var h = this.S(48) + history.Measure(width - this.S(30) - this.S(16)) + this.S(16); historyCard.SetBounds(0, y, width, h); y += h + gap;
        }
        board.SetHeight(Math.Max(0, y - gap));
        var listWidth = Math.Max(this.S(120), historyScroll.Width - this.S(16));
        var listHeight = history.Measure(listWidth);
        history.SetBounds(0, 0, listWidth, listHeight); historyScroll.SetHeight(listHeight);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S) && draft is not null) { _ = SaveAsync(); return true; }
        if (keyData == Keys.Escape && draft is { } d && !saving && !CardOf(d.Policy).Dirty(d)) { Cancel(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal override bool CanLeave() => !saving;
    internal override bool HasPendingWrite => saving;
    /// <summary>A draft survives moving between pages; closing the app would lose it, so ask first.</summary>
    internal override bool CanClose()
    {
        if (!CanLeave()) return false;
        if (draft is not { } d || !CardOf(d.Policy).Dirty(d)) return true;
        return MessageBox.Show(FindForm(), $"{d.Policy.Title} đang sửa chưa lưu.\n\nThoát và bỏ thay đổi này?", "Cài đặt chưa lưu", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    /// <summary>One policy: what customers see now. In edit mode the same card widens into the editor beside its preview.</summary>
    internal sealed class PolicyCard : Panel
    {
        private readonly SettingsView view;
        internal Policy Policy { get; }
        internal PolicyDiagram Diagram { get; }
        private readonly Label note = Kit.Text("", Kit.Small, Ui.Muted), preview = Kit.Text("Khách sẽ thấy", Kit.SmallStrong, Ui.Muted), changes = Kit.Text("", Kit.Small, Ui.Primary),
            gate = Kit.Text("", Kit.Small, Ui.Muted), reasonCaption = Kit.Text("Lý do thay đổi", Kit.Small, Ui.Muted), reasonHint = Kit.Text("", Kit.Small, Ui.Muted);
        private readonly Button edit, cancel, take, save;
        private readonly Dictionary<string, (Label Caption, TextBox Box, Control Surface, Label Hint)> inputs = [];
        private readonly TextBox reason = new() { Name = "settingsReason", Multiline = true, AccessibleName = "Lý do thay đổi", Height = 48 };
        private readonly Control reasonSurface;
        private readonly Notice notice;
        private string pill = ""; private Tone pillTone = Tone.Neutral; private bool filling;
        internal bool Editing { get; private set; }
        internal Button EditButton => edit;
        internal Button SaveButton => save;
        internal Button TakeButton => take;
        internal Button CancelButton => cancel;
        internal string NoteText => note.Text;
        internal string Pill => pill;
        internal string Changes => changes.Text;
        internal string Gate => gate.Text;
        internal string NoticeText => notice.Visible ? notice.Text : "";
        internal string Hint(string field) => inputs[field].Hint.Text;
        internal TextBox Box(string field) => inputs[field].Box;
        internal TextBox ReasonBox => reason;

        internal PolicyCard(SettingsView view, Policy policy)
        {
            this.view = view; Policy = policy; Name = "policy_card_" + policy.Kind; DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Surface;
            AccessibleRole = AccessibleRole.Grouping; AccessibleName = policy.Title;
            Diagram = new PolicyDiagram(policy.Kind) { Name = "policy_" + policy.Kind };
            edit = Ui.Button(policy.Verb, (_, _) => view.Open(this)); edit.Name = "edit_" + policy.Kind;
            cancel = Ui.Button("Hủy", (_, _) => view.Cancel()); cancel.Name = "settingsCancel";
            take = Ui.Button("Lấy theo bản mới", (_, _) => view.TakeTheirs()); take.Name = "settingsTake";
            save = Ui.Button("Lưu bản mới", async (_, _) => await view.SaveAsync(), true); save.Name = "settingsSave";
            notice = new Notice("settingsNotice");
            note.TextAlign = ContentAlignment.MiddleLeft; changes.AutoEllipsis = false; gate.TextAlign = ContentAlignment.MiddleRight; gate.AutoEllipsis = true;
            foreach (var field in policy.Fields)
            {
                var box = new TextBox { Name = field, TextAlign = HorizontalAlignment.Right, AccessibleName = FieldName(field) + " (" + Unit(field) + ")", Width = 160 };
                var surface = Ui.FrameInput(box); surface.Dock = DockStyle.None;
                var caption = Kit.Text(FieldName(field) + " · " + Unit(field), Kit.Small, Ui.Muted);
                var hint = Kit.Text("", Kit.Small, Ui.Muted); hint.AutoEllipsis = false;
                box.TextChanged += (_, _) => { if (!filling) view.Typed(); };
                inputs[field] = (caption, box, surface, hint);
                Controls.Add(caption); Controls.Add(surface); Controls.Add(hint);
            }
            reason.PlaceholderText = "Ví dụ: " + policy.Kind switch { "shipping" => "theo bảng phí mới của đơn vị giao hàng", "returns" => "kéo dài thời hạn trả dịp lễ cuối năm", "points" => "tăng ưu đãi cho khách mua thường xuyên", _ => "theo tỷ giá bán của ngân hàng hôm nay" };
            reasonSurface = Ui.FrameInput(reason); reasonSurface.Dock = DockStyle.None; reasonHint.AutoEllipsis = false;
            reason.TextChanged += (_, _) => { if (!filling) view.Typed(); };
            Controls.AddRange([Diagram, note, edit, preview, changes, reasonCaption, reasonSurface, reasonHint, notice, gate, cancel, take, save]);
            // The editor can be taller than the page: whatever gets focus scrolls into view, not just the card's top.
            foreach (var c in inputs.Values.Select(x => (Control)x.Box).Append(reason).Append(cancel).Append(take).Append(save)) c.Enter += (_, _) => view.Reveal(c);
            SetEditing(false);
        }

        internal IReadOnlyDictionary<string, string> Typed => inputs.ToDictionary(x => x.Key, x => x.Value.Box.Text.Trim());
        internal string Reason => reason.Text.Trim();
        internal bool Dirty(Draft d) => Policy.Fields.Any(f => Clean(inputs[f].Box.Text) != d.Origin[f]) || Reason.Length > 0;
        internal bool CanSave(Draft d) => Editing && Policy.Fields.All(f => Problem(f, inputs[f].Box.Text) is null) && ReasonProblem(reason.Text) is null
            && (d.Theirs is { } theirs ? Policy.Fields.Any(f => Clean(inputs[f].Box.Text) != Read(theirs, Policy)[f]) : Policy.Fields.Any(f => Clean(inputs[f].Box.Text) != d.Origin[f]));

        private void SetEditing(bool on)
        {
            Editing = on;
            note.Visible = edit.Visible = !on;
            preview.Visible = changes.Visible = reasonCaption.Visible = reasonSurface.Visible = reasonHint.Visible = gate.Visible = cancel.Visible = save.Visible = on;
            foreach (var (caption, _, surface, hint) in inputs.Values) caption.Visible = surface.Visible = hint.Visible = on;
            take.Visible = false; if (!on) notice.Show("", Tone.Info);
        }

        internal void ShowCurrent(Setting setting, string last, string blocked)
        {
            if (!Editing)
            {
                Diagram.Set(Read(setting, Policy));
                pill = $"Bản {setting.Version}"; pillTone = Tone.Neutral;
            }
            note.Text = last;
            edit.Enabled = blocked.Length == 0; edit.AccessibleDescription = blocked.Length > 0 ? blocked : $"{Policy.Title}, bản {setting.Version}. {last}";
            AccessibleDescription = $"Bản {setting.Version}. {last}. {Diagram.AccessibleDescription}";
            Invalidate();
        }

        internal void Open(Draft d)
        {
            Fill(d.Origin); filling = true; reason.Text = ""; filling = false;
            SetEditing(true); Update(d, false);
        }
        internal void Close() { SetEditing(false); Invalidate(); }
        internal void Fill(IReadOnlyDictionary<string, string> values) { filling = true; foreach (var (field, value) in values) inputs[field].Box.Text = Typing(field, value); filling = false; }
        internal void FocusFirst() { var box = inputs[Policy.Fields[0]].Box; box.Focus(); box.SelectAll(); }
        internal void FocusEdit() { if (edit.Visible && edit.Enabled) edit.Focus(); }
        internal void FocusSave() { if (save.Enabled) save.Focus(); else reason.Focus(); }

        /// <summary>Preview, changes, hints, notice and buttons from what is typed. Called on every keystroke.</summary>
        internal void Update(Draft d, bool saving)
        {
            var typed = Policy.Fields.ToDictionary(f => f, f => Clean(inputs[f].Box.Text));
            var shown = Policy.Fields.ToDictionary(f => f, f => Problem(f, inputs[f].Box.Text) is null ? typed[f] : d.Origin[f]);
            Diagram.Set(shown);
            var theirs = d.Theirs is { } t ? Read(t, Policy) : null;
            // Against what customers see now: the newer version while in conflict, the opened one otherwise.
            var live = theirs ?? d.Origin;
            var list = Policy.Fields.Where(f => typed[f] != live[f] && Problem(f, inputs[f].Box.Text) is null).Select(f => $"{FieldName(f)}: {Display(f, live[f])}{(theirs is not null ? $" (bản {d.Theirs!.Version})" : "")} → {Display(f, typed[f])}").ToList();
            changes.Text = list.Count > 0 ? string.Join("\n", list) : "Chưa đổi gì. Khách vẫn thấy như hiện tại.";
            changes.ForeColor = list.Count > 0 ? Ui.Primary : Ui.Muted;
            foreach (var f in Policy.Fields)
            {
                var hint = inputs[f].Hint; var problem = Problem(f, inputs[f].Box.Text);
                if (problem is not null) { hint.Text = problem; hint.ForeColor = Ui.Danger; }
                else if (theirs is not null && d.Conflicts.Contains(f)) { hint.Text = $"Bản {d.Theirs!.Version}: {Display(f, theirs[f])} · bạn mở từ {Display(f, d.Origin[f])}"; hint.ForeColor = Ui.Warning; }
                else { hint.Text = $"Đang áp dụng: {Display(f, d.Origin[f])}"; hint.ForeColor = Ui.Muted; }
                inputs[f].Box.Enabled = !saving;
            }
            reason.Enabled = !saving;
            var why = ReasonProblem(reason.Text);
            reasonHint.Text = why is not null && reason.Text.Trim().Length > 0 ? why : "Ghi vào lịch sử thay đổi, cùng tên bạn.";
            reasonHint.ForeColor = why is not null && reason.Text.Trim().Length > 0 ? Ui.Danger : Ui.Muted;
            notice.Show(d.Note, d.NoteTone);
            var conflict = d.Theirs is not null;
            take.Visible = conflict; take.Text = take.AccessibleName = conflict ? $"Lấy theo bản {d.Theirs!.Version}" : "Lấy theo bản mới";
            save.Text = save.AccessibleName = conflict ? "Lưu bản của tôi" : "Lưu bản mới";
            var ready = CanSave(d);
            gate.Text = saving ? "" : Policy.Fields.Any(f => Problem(f, inputs[f].Box.Text) is not null) ? "Sửa số chưa hợp lệ để lưu."
                : list.Count == 0 && !conflict ? "Chưa đổi gì để lưu." : why is not null ? why : "";
            save.Enabled = ready && !saving; take.Enabled = cancel.Enabled = !saving;
            pill = conflict ? $"Bản {d.Theirs!.Version} vừa được lưu" : $"Đang sửa từ bản {d.Base.Version}"; pillTone = conflict ? Tone.Warn : Tone.Accent;
            PerformLayout(); Invalidate();
        }

        private static int Tall(string text, Font font, int width) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;

        /// <summary>Lays out the editor for <paramref name="width"/> and returns its height; places controls only when <paramref name="apply"/>.</summary>
        internal int Arrange(int width, bool apply)
        {
            void Place(Control c, int x, int y, int w, int h) { if (apply) c.SetBounds(x, y, Math.Max(0, w), Math.Max(0, h)); }
            int pad = this.S(18), gap = this.S(20), top = this.S(52);
            var two = this.Logical(width) >= 720;
            var leftW = two ? (width - pad * 2 - gap) * 42 / 100 : width - pad * 2;
            var rightX = two ? pad + leftW + gap : pad; var rightW = two ? width - rightX - pad : width - pad * 2;
            var ly = top;
            Place(preview, pad, ly, leftW, this.S(22)); ly += this.S(26);
            Place(Diagram, pad, ly, Math.Min(leftW, this.S(560)), this.S(156)); ly += this.S(164);
            var ch = Tall(changes.Text, Kit.Small, leftW); Place(changes, pad, ly, leftW, ch); ly += ch;
            var ry = two ? top : ly + this.S(16);
            var fieldColumns = Policy.Fields.Length > 1 && this.Logical(rightW) >= 440 ? 2 : 1; var fw = (rightW - (fieldColumns - 1) * this.S(16)) / fieldColumns;
            var rowTop = ry; var rowH = 0;
            for (var i = 0; i < Policy.Fields.Length; i++)
            {
                var col = i % fieldColumns; if (col == 0 && i > 0) { rowTop += rowH + this.S(10); rowH = 0; }
                var (caption, _, surface, hint) = inputs[Policy.Fields[i]]; var x = rightX + col * (fw + this.S(16));
                var fieldW = Math.Min(fw, this.S(fieldColumns == 1 ? 320 : 280));
                Place(caption, x, rowTop, fw, this.S(22)); Place(surface, x, rowTop + this.S(22), fieldW, this.S(42));
                var hh = Tall(hint.Text, Kit.Small, fw); Place(hint, x, rowTop + this.S(68), fw, hh); rowH = Math.Max(rowH, this.S(68) + hh);
            }
            ry = rowTop + rowH + this.S(14);
            Place(reasonCaption, rightX, ry, rightW, this.S(22)); ry += this.S(22);
            Place(reasonSurface, rightX, ry, rightW, this.S(64)); ry += this.S(68);
            var rh = Tall(reasonHint.Text, Kit.Small, rightW); Place(reasonHint, rightX, ry, rightW, rh); ry += rh + this.S(12);
            if (notice.Visible) { var nh = notice.Measure(rightW); Place(notice, rightX, ry, rightW, nh); ry += nh + this.S(12); }
            var right = rightX + rightW; var buttonH = this.S(40);
            foreach (var b in new[] { save, take, cancel }.Where(b => b.Visible)) { var size = Kit.Fit(b); right -= size.Width; Place(b, right, ry + (buttonH - size.Height) / 2, size.Width, size.Height); right -= this.S(8); }
            Place(gate, rightX, ry, Math.Max(0, right - rightX - this.S(4)), buttonH);
            ry += buttonH;
            return Math.Max(ly, ry) + pad;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Diagram is null || Width < 40) return;
            if (Editing) { Arrange(Width, true); return; }
            int pad = this.S(18), footer = this.S(52);
            Diagram.SetBounds(pad, this.S(52), Width - pad * 2, Height - this.S(52) - footer);
            var size = Kit.Fit(edit); var y = Height - footer + (footer - size.Height) / 2 - this.S(4);
            edit.SetBounds(Width - pad - size.Width, y, size.Width, size.Height);
            note.SetBounds(pad, y, Math.Max(0, edit.Left - pad - this.S(12)), size.Height);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var outside = new SolidBrush(Parent?.BackColor ?? Ui.Paper)) e.Graphics.FillRectangle(outside, ClientRectangle);
            if (Width < 4 || Height < 4) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = FieldPaint.Shape(new Rectangle(0, 0, Width - 1, Height - 1), this.S(10)); using var fill = new SolidBrush(Ui.Surface); using var border = new Pen(Editing ? Ui.Focus : Ui.Line, Editing ? this.S(1.5f) : 1);
            e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var pad = this.S(18); var y = this.S(28);
            using var title = new Font("Segoe UI Semibold", 14f);
            var width = TextRenderer.MeasureText(e.Graphics, Policy.Title, title, Size.Empty, TextFormatFlags.NoPrefix).Width;
            Kit.Draw(e.Graphics, Policy.Title, title, new Rectangle(pad - this.S(2), y - this.S(18), Math.Min(width, Width - pad * 2), this.S(36)), Ui.Ink);
            if (pill.Length > 0 && pad + width + this.S(80) < Width) Kit.Pill(e.Graphics, this, pill, pillTone, pad + width + this.S(6), y);
        }
    }

    /// <summary>The saved versions as a timeline: what changed, who saved it, when and why.</summary>
    internal sealed class HistoryList : Control
    {
        internal sealed record Entry(string Key, int Version, string Title, DateTimeOffset? At, IReadOnlyList<string> Lines, string By, string Reason, bool Changed);
        private List<Entry> entries = []; private bool outdated;
        internal IReadOnlyList<Entry> Entries => entries;
        internal HistoryList() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Surface; AccessibleRole = AccessibleRole.List; AccessibleName = "Lịch sử thay đổi"; TabStop = false; }
        internal void Set(List<Entry> list, bool old)
        {
            entries = list; outdated = old;
            AccessibleDescription = entries.Count == 0 ? Empty : string.Join(". ", entries.Take(5).Select(Speak));
            Invalidate();
        }
        private string Empty => outdated ? "API bản cũ chưa trả lịch sử thay đổi." : "Chưa có lần lưu nào được ghi lại.";
        private static string Speak(Entry x) => $"{x.Title}, bản {x.Version}, {Kit.Moment(x.At)}. {string.Join(". ", x.Lines)}. {x.By}" + (x.Reason.Length > 0 ? $": {x.Reason}" : "");
        private string Who(Entry x) => x.Reason.Length > 0 ? $"{x.By}: “{x.Reason}”" : x.By;
        private static int TextHeight(string text, Font font, int width) => TextRenderer.MeasureText(text, font, new Size(Math.Max(20, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        private int EntryHeight(Entry x, int width)
        {
            var inner = width - this.S(28);
            return this.S(24) + x.Lines.Sum(l => TextHeight(l, Kit.Small, inner)) + this.S(2) + TextHeight(Who(x), Kit.Small, inner) + this.S(18);
        }
        internal int Measure(int width) => entries.Count == 0 ? this.S(48) : entries.Sum(x => EntryHeight(x, width)) + this.S(8);
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
            if (entries.Count == 0) { Kit.Draw(g, Empty, Kit.Small, new Rectangle(this.S(4), 0, Width - this.S(8), this.S(40)), outdated ? Ui.Warning : Ui.Muted); return; }
            var y = this.S(4); var inner = Width - this.S(28); var x0 = this.S(28);
            using var rail = new Pen(Ui.Line, this.S(2));
            for (var i = 0; i < entries.Count; i++)
            {
                var item = entries[i]; var h = EntryHeight(item, Width);
                if (i < entries.Count - 1) g.DrawLine(rail, this.S(8), y + this.S(14), this.S(8), y + h + this.S(6));
                using (var dot = new SolidBrush(item.Changed ? Ui.Primary : Ui.ControlBorder)) g.FillEllipse(dot, this.S(3), y + this.S(6), this.S(10), this.S(10));
                var when = Kit.Moment(item.At); var whenW = TextRenderer.MeasureText(g, when, Kit.Small, Size.Empty, TextFormatFlags.NoPrefix).Width;
                // The version always shows; a long list of policies gives way first.
                const TextFormatFlags one = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                var suffix = $"· bản {item.Version}"; var suffixW = TextRenderer.MeasureText(g, suffix, Kit.SmallStrong, Size.Empty, one).Width;
                var room = Math.Max(20, inner - whenW - this.S(8)); var titleW = Math.Min(TextRenderer.MeasureText(g, item.Title, Kit.SmallStrong, Size.Empty, one).Width, Math.Max(this.S(40), room - suffixW));
                Kit.Draw(g, item.Title, Kit.SmallStrong, new Rectangle(x0, y, titleW, this.S(22)), Ui.Ink);
                Kit.Draw(g, suffix, Kit.SmallStrong, new Rectangle(x0 + titleW - this.S(4), y, suffixW, this.S(22)), Ui.Ink);
                Kit.Draw(g, when, Kit.Small, new Rectangle(Width - whenW - this.S(2), y, whenW, this.S(22)), Ui.Muted);
                var ly = y + this.S(24);
                foreach (var line in item.Lines)
                {
                    var lh = TextHeight(line, Kit.Small, inner);
                    TextRenderer.DrawText(g, line, Kit.Small, new Rectangle(x0, ly, inner, lh), item.Changed ? Ui.Ink : Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    ly += lh;
                }
                ly += this.S(2); var who = Who(item); var wh = TextHeight(who, Kit.Small, inner);
                TextRenderer.DrawText(g, who, Kit.Small, new Rectangle(x0, ly, inner, wh), Ui.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                y += h;
            }
        }
    }
}

/// <summary>A policy drawn the way a customer meets it: a big figure and the rule around it.</summary>
internal sealed class PolicyDiagram : Control
{
    private readonly string kind;
    private Dictionary<string, string> values = [];
    internal PolicyDiagram(string kind)
    {
        this.kind = kind; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Surface; AccessibleRole = AccessibleRole.Graphic; TabStop = false;
        AccessibleName = kind switch { "shipping" => "Phí giao và ngưỡng miễn phí", "returns" => "Thời hạn trả hàng", "points" => "Cách tích và đổi điểm", _ => "Tỷ giá hiển thị" };
    }
    internal IReadOnlyDictionary<string, string> Values => values;
    internal void Set(IReadOnlyDictionary<string, string> next)
    {
        values = next.ToDictionary(x => x.Key, x => x.Value);
        AccessibleDescription = kind switch
        {
            "shipping" => $"Phí {Money("shippingVnd")}. Miễn phí từ {Money("freeShippingVnd")}",
            "returns" => $"Thời hạn {V("returnDays")} ngày kể từ khi nhận hàng, theo điều kiện trả hàng.",
            "points" => $"Mỗi {Money("pointsPerVnd")} tích 1 điểm. 1 điểm đổi {Money("pointValueVnd")}. Giảm tối đa {V("maxPointsPercent")}% giá trị hàng.",
            _ => $"1 đô la Mỹ tương đương {Money("exchangeRateVnd")}. Giá và hóa đơn tính bằng đồng Việt Nam."
        };
        Invalidate();
    }
    private string V(string key) => values.GetValueOrDefault(key, "");
    private int S(float n) => (int)(n * DeviceDpi / 96f);
    private string Money(string key) => Ui.Money(V(key));
    private static void TextAt(Graphics g, string text, float size, Color color, Rectangle area, bool bold = false, TextFormatFlags alignment = TextFormatFlags.Left)
    { using var font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular); TextRenderer.DrawText(g, text, font, area, color, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | alignment); }
    private void Box(Graphics g, Rectangle r, Color color)
    {
        var radius = S(10); using var path = new GraphicsPath(); path.AddArc(r.X, r.Y, radius * 2, radius * 2, 180, 90); path.AddArc(r.Right - radius * 2, r.Y, radius * 2, radius * 2, 270, 90); path.AddArc(r.Right - radius * 2, r.Bottom - radius * 2, radius * 2, radius * 2, 0, 90); path.AddArc(r.X, r.Bottom - radius * 2, radius * 2, radius * 2, 90, 90); path.CloseFigure(); using var brush = new SolidBrush(color); g.FillPath(brush, path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var width = ClientSize.Width; var half = (width - S(30)) / 2; using var line = new Pen(Ui.Primary, S(2)); using var dot = new SolidBrush(Ui.Primary);
        if (kind == "shipping")
        {
            TextAt(g, Money("shippingVnd"), 26, Ui.Primary, new Rectangle(0, 0, width, S(46)), true);
            TextAt(g, "phí giao cho đơn dưới ngưỡng miễn phí", 10, Ui.Muted, new Rectangle(0, S(45), width, S(24)));
            Box(g, new Rectangle(0, S(82), half, S(68)), Ui.Paper); Box(g, new Rectangle(half + S(30), S(82), half, S(68)), Ui.Soft);
            TextAt(g, "Dưới " + Money("freeShippingVnd"), 10, Ui.Muted, new Rectangle(S(12), S(86), half - S(24), S(26)));
            TextAt(g, Money("shippingVnd"), 14, Ui.Ink, new Rectangle(S(12), S(112), half - S(24), S(30)), true);
            TextAt(g, "Từ " + Money("freeShippingVnd"), 10, Ui.Primary, new Rectangle(half + S(42), S(86), half - S(24), S(26)));
            TextAt(g, "Miễn phí", 14, Ui.Primary, new Rectangle(half + S(42), S(112), half - S(24), S(30)), true);
        }
        else if (kind == "returns")
        {
            TextAt(g, V("returnDays") + " ngày", 26, Ui.Primary, new Rectangle(0, 0, width, S(46)), true);
            TextAt(g, "kể từ ngày khách nhận hàng", 10, Ui.Muted, new Rectangle(0, S(45), width, S(24)));
            var y = S(102); var left = S(16); var right = width - S(24); g.DrawLine(line, left, y, right, y); g.FillEllipse(dot, left - S(5), y - S(5), S(10), S(10)); g.FillEllipse(dot, right - S(5), y - S(5), S(10), S(10));
            TextAt(g, "Nhận hàng", 10, Ui.Ink, new Rectangle(0, y + S(12), width / 2, S(26))); TextAt(g, "Hết thời hạn", 10, Ui.Ink, new Rectangle(width / 2, y + S(12), width / 2, S(26)), false, TextFormatFlags.Right);
        }
        else if (kind == "points")
        {
            TextAt(g, "Giảm tối đa " + V("maxPointsPercent") + "%", 24, Ui.Primary, new Rectangle(0, 0, width, S(44)), true);
            TextAt(g, "giá trị hàng khi dùng điểm", 10, Ui.Muted, new Rectangle(0, S(44), width, S(24)));
            Box(g, new Rectangle(0, S(80), half, S(70)), Ui.Paper); Box(g, new Rectangle(half + S(30), S(80), half, S(70)), Ui.Soft);
            TextAt(g, "Chi tiêu " + Money("pointsPerVnd"), 10, Ui.Muted, new Rectangle(S(12), S(84), half - S(24), S(26))); TextAt(g, "Tích 1 điểm", 14, Ui.Ink, new Rectangle(S(12), S(110), half - S(24), S(30)), true);
            TextAt(g, "Đổi 1 điểm", 10, Ui.Primary, new Rectangle(half + S(42), S(84), half - S(24), S(26))); TextAt(g, Money("pointValueVnd"), 14, Ui.Primary, new Rectangle(half + S(42), S(110), half - S(24), S(30)), true);
            using var arrow = new Pen(Ui.Muted, S(1.5f)); var x = half + S(8); var ay = S(115); g.DrawLine(arrow, x, ay, x + S(14), ay); g.DrawLines(arrow, [new Point(x + S(9), ay - S(4)), new Point(x + S(14), ay), new Point(x + S(9), ay + S(4))]);
        }
        else
        {
            Box(g, new Rectangle(0, S(10), half, S(92)), Ui.Paper); Box(g, new Rectangle(half + S(30), S(10), half, S(92)), Ui.Soft);
            TextAt(g, "Đô la Mỹ", 10, Ui.Muted, new Rectangle(S(12), S(18), half - S(24), S(26))); TextAt(g, "1 USD", 23, Ui.Ink, new Rectangle(S(12), S(48), half - S(24), S(44)), true);
            TextAt(g, "Đồng Việt Nam", 10, Ui.Primary, new Rectangle(half + S(42), S(18), half - S(24), S(26))); TextAt(g, Money("exchangeRateVnd"), 23, Ui.Primary, new Rectangle(half + S(42), S(48), half - S(24), S(44)), true);
            using var equals = new Pen(Ui.Muted, S(1.5f)); g.DrawLine(equals, half + S(9), S(52), half + S(21), S(52)); g.DrawLine(equals, half + S(9), S(58), half + S(21), S(58));
            TextAt(g, "Giá bán và hóa đơn vẫn tính bằng đồng Việt Nam.", 10, Ui.Muted, new Rectangle(0, S(116), width, S(30)));
        }
    }
}
