using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BotZone.Admin.WinForms;

/// <summary>One line of a purchase order as the server counts it: ordered, taken in by earlier receipts, still to come.</summary>
internal sealed record PurchaseLine(string Id, string VariantId, string Sku, string Product, string Options, bool Serialized, bool Active, int Ordered, int Received, int Remaining, long? UnitCost)
{
    internal long? Value => UnitCost * Ordered;
    internal string Unit => Serialized ? "máy" : "cái";
    internal string Identity => Options.Length > 0 ? Sku + " · " + Options : Sku;
    internal static PurchaseLine Read(JsonElement x) => new(Ui.Text(x, "id"), Ui.Text(x, "variantId"), Ui.Text(x, "sku"), Ui.Text(x, "product"), PurchaseOrder.OptionText(x), Ui.Text(x, "tracking") == "serialized",
        !Ui.Text(x, "active").Equals("false", StringComparison.OrdinalIgnoreCase), Kit.Int(x, "ordered"), Kit.Int(x, "received"), Kit.Int(x, "remaining"), long.TryParse(Ui.Text(x, "unitCostVnd"), NumberStyles.None, CultureInfo.InvariantCulture, out var cost) ? cost : null);
}

/// <summary>What one receipt took in for one line: the quantity, the lot it made and the serials recorded.</summary>
internal sealed record ReceiptPart(string ItemId, int Quantity, string LotId, IReadOnlyList<string> Serials);

internal sealed record PurchaseReceipt(string Id, string No, string By, string ByRole, DateTimeOffset? At, IReadOnlyList<ReceiptPart> Parts)
{
    internal int Quantity => Parts.Sum(x => x.Quantity);
    internal static PurchaseReceipt Read(JsonElement x) => new(Ui.Text(x, "id"), Ui.Text(x, "no"), Ui.Text(x, "by"), Ui.Text(x, "byRole"), Kit.When(x, "at"),
        Ui.Rows(x, "lines").Select(p => new ReceiptPart(Ui.Text(p, "itemId"), Kit.Int(p, "qty"), Ui.Text(p, "lotId"), p.TryGetProperty("serials", out var s) && s.ValueKind == JsonValueKind.Array ? s.EnumerateArray().Select(v => v.GetString() ?? "").Where(v => v.Length > 0).ToList() : [])).ToList());
}

/// <summary>A purchase order as the D21 read returns it.</summary>
internal sealed class PurchaseOrder
{
    internal PurchaseOrder(JsonElement row)
    {
        Row = row;
        Id = Ui.Text(row, "id");
        Code = Ui.Text(row, "code");
        Status = Ui.Text(row, "status");
        Supplier = Ui.Text(row, "supplier");
        SupplierCode = Ui.Text(row, "supplier_code");
        SupplierActive = !Ui.Text(row, "supplier_active").Equals("false", StringComparison.OrdinalIgnoreCase);
        Created = Kit.When(row, "created_at");
        CreatedBy = Ui.Text(row, "created_by");
        CreatedByRole = Ui.Text(row, "created_by_role");
        ApprovedBy = Ui.Text(row, "approved_by");
        ApprovedByRole = Ui.Text(row, "approved_by_role");
        Approved = Kit.When(row, "approved_at");
        ReadAt = Kit.When(row, "read_at");
        // Devices first, as the receipt form scans them first; the server's order within each kind is kept.
        Lines = Ui.Rows(row, "lines").Select(PurchaseLine.Read).OrderByDescending(x => x.Serialized).ToList();
        Receipts = Ui.Rows(row, "receipts").Select(PurchaseReceipt.Read).OrderBy(x => x.At).ToList();
    }
    internal JsonElement Row { get; }
    internal string Id { get; }
    internal string Code { get; }
    internal string Status { get; }
    internal string Supplier { get; }
    internal string SupplierCode { get; }
    internal bool SupplierActive { get; }
    /// <summary>SKUs of the order's lines that were stopped after drafting; the server refuses to approve such a draft (D141).</summary>
    internal IReadOnlyList<string> StoppedSkus => Lines.Where(l => !l.Active).Select(l => l.Sku).Distinct().ToList();
    internal DateTimeOffset? Created { get; }
    internal string CreatedBy { get; }
    internal string CreatedByRole { get; }
    internal string ApprovedBy { get; }
    internal string ApprovedByRole { get; }
    internal DateTimeOffset? Approved { get; }
    internal DateTimeOffset? ReadAt { get; }
    internal IReadOnlyList<PurchaseLine> Lines { get; }
    internal IReadOnlyList<PurchaseReceipt> Receipts { get; }

    /// <summary>An API from before D21 returns the bare order, without its lines.</summary>
    internal static bool Current(JsonElement row) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty("lines", out var lines) && lines.ValueKind == JsonValueKind.Array;
    internal static string OptionText(JsonElement x) => x.TryGetProperty("options", out var o) && o.ValueKind == JsonValueKind.Object
        ? string.Join(" · ", o.EnumerateObject().Select(p => p.Value.ToString()).Where(v => v.Length > 0)) : "";

    internal int Ordered => Lines.Sum(x => x.Ordered);
    internal int Received => Lines.Sum(x => Math.Min(x.Received, x.Ordered));
    internal int Remaining => Lines.Sum(x => x.Remaining);
    internal long? Value => Lines.Count > 0 && Lines.All(x => x.UnitCost is not null) ? Lines.Sum(x => x.Value ?? 0) : null;
    internal long? ReceivedValue => Lines.Count > 0 && Lines.All(x => x.UnitCost is not null) ? Lines.Sum(x => (x.UnitCost ?? 0) * Math.Min(x.Received, x.Ordered)) : null;
    internal bool Receivable => Status is "approved" or "part_received" && ApprovedBy.Length > 0 && Remaining > 0;
    /// <summary>Every line received, yet the server still has the order open: nothing to receive, and no command closes it.</summary>
    internal bool Unclosed => Status is "approved" or "part_received" && Lines.Count > 0 && Remaining == 0;
    internal DateTimeOffset? LastReceipt => Receipts.LastOrDefault()?.At;
    /// <summary>The queue on the page: waiting for the owner, for the warehouse, or finished.</summary>
    internal string Queue => Status switch { "draft" => "approve", "approved" or "part_received" => "receive", _ => "done" };
    /// <summary>Since when the order has waited for its next step.</summary>
    internal DateTimeOffset? Since => Status switch { "draft" => Created, "approved" or "part_received" => LastReceipt ?? Approved ?? Created, _ => LastReceipt ?? Approved ?? Created };
    // Led by the device line, which is what the order is about, rather than by the first name in the alphabet.
    internal string Products => Lines.Count == 0 ? "Chưa có dòng hàng" : Lines.OrderByDescending(x => x.Serialized).ThenByDescending(x => x.Ordered).First().Product + (Lines.Count > 1 ? $" và {Kit.N(Lines.Count - 1)} mặt hàng khác" : "");
    internal string Count => string.Join(" · ", new[]
    {
        Lines.Where(x => x.Serialized).Sum(x => x.Ordered) is var devices and > 0 ? Kit.N(devices) + " máy" : "",
        Lines.Where(x => !x.Serialized).Sum(x => x.Ordered) is var pieces and > 0 ? Kit.N(pieces) + " phụ kiện" : "",
        Kit.N(Lines.Count) + " dòng"
    }.Where(x => x.Length > 0));
    internal string ShortCode => Code.Split('-') is { Length: > 2 } parts ? parts[^1] : Code;
    internal IEnumerable<string> Serials => Receipts.SelectMany(r => r.Parts).SelectMany(p => p.Serials);

    internal static (string Text, Tone Tone) StateLabel(string status, int received = 0) => status switch
    {
        "draft" => ("Chờ chủ duyệt", Tone.Accent),
        "approved" => (received > 0 ? "Nhận dở" : "Chờ nhận hàng", Tone.Info),
        "part_received" => ("Nhận dở", Tone.Warn),
        "received" => ("Đã nhận đủ", Tone.Good),
        "cancelled" => ("Đã hủy", Tone.Neutral),
        _ => (status, Tone.Neutral)
    };
    internal (string Text, Tone Tone) State => Unclosed ? ("Đủ hàng, chưa đóng", Tone.Warn) : StateLabel(Status, Received);
    internal static string Role(string role) => role switch { "owner" => "Chủ cửa hàng", "warehouse_staff" => "Nhân viên kho", "order_staff" => "Nhân viên đơn", "content_staff" => "Nhân viên nội dung", _ => "" };
}

/// <summary>Serial and IMEI as <c>receive_goods</c> reads them: the same prefixes, case and format rules.</summary>
internal static class SerialRule
{
    /// <summary>The value the server stores, or the reason it would refuse it.</summary>
    internal static (string Value, string Problem) Normalize(string raw)
    {
        var value = raw.Trim().ToUpperInvariant();
        var imei = value.StartsWith("IMEI:", StringComparison.Ordinal);
        if (imei) value = value[5..].Trim();
        else if (value.StartsWith("SN:", StringComparison.Ordinal)) value = value[3..].Trim();
        else if (Regex.IsMatch(value, "^[0-9]{15}$")) imei = true;
        if (imei) return Regex.IsMatch(value, "^[0-9]{15}$") ? (value, "") : (value, "IMEI cần đúng 15 chữ số");
        return Regex.IsMatch(value, "^[A-Z0-9][A-Z0-9_-]{4,79}$") ? (value, "") : (value, value.Length < 5 ? "Số máy quá ngắn (cần 5–80 ký tự)" : "Số máy chỉ gồm chữ, số, gạch ngang, gạch dưới");
    }
    /// <summary>Codes pasted or scanned in one go: one per line, or separated by commas, semicolons or tabs.</summary>
    internal static IEnumerable<string> Split(string text) => text.Split(['\r', '\n', ',', ';', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
