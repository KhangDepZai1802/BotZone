using System.Text.Json;
using BotZone.Contracts;
namespace BotZone.Infrastructure.Services;

public sealed partial class CommandService
{
    /// <summary>
    /// Saves a new version of a promotion (D156). A voucher keeps every rule it had. A product promotion is a price cut per
    /// unit on picked goods; an order promotion has one step in the version and up to nine higher ones in promotion_tiers.
    /// </summary>
    async Task<object> Promotion(Actor a, JsonElement p)
    {
        Access.Require(a, "owner");
        string code = p.Text("code").Trim().ToUpperInvariant(), type = p.Text("discountType"), name = p.Text("name", "").Trim();
        var value = p.Money("value"); var min = p.Money("minPurchaseVnd"); var cap = Cap(p);
        Access.Ensure(code.Length is >= 2 and <= 40 && type is "fixed" or "percentage" && Fits(type, value), "VALIDATION_ERROR", "Mã hoặc mức giảm không hợp lệ.", 400);
        Access.Ensure(DateTimeOffset.TryParse(p.Text("startsAt"), out var start) & DateTimeOffset.TryParse(p.Text("endsAt"), out var end) && end > start, "VALIDATION_ERROR", "Thời gian không hợp lệ.", 400);
        Access.Ensure(name.Length <= 120, "VALIDATION_ERROR", "Tên chương trình tối đa 120 ký tự.", 400);

        // A code never changes kind: its past orders were priced by the rules of the kind it had.
        var saved = await sql.Optional("SELECT kind,name FROM promotions WHERE code_normalized=$1 FOR UPDATE", code);
        var kind = p.Text("kind", saved?.S("kind") ?? "voucher");
        Access.Ensure(kind is "voucher" or "order" or "product", "VALIDATION_ERROR", "Loại khuyến mãi không hợp lệ.", 400);
        Access.Ensure(saved is null || saved.S("kind") == kind, "STATE_CONFLICT", $"Mã {code} đang là {KindName(saved?.S("kind"))}. Hãy dùng mã khác.");
        // Customers never see the code of an automatic promotion, so its name has to say why the price is lower.
        // A new version sent without a name keeps the saved one.
        Access.Ensure(kind == "voucher" || (name.Length > 0 ? name : saved?.S("name") ?? "").Length >= 2, "VALIDATION_ERROR", "Cần tên chương trình để khách biết vì sao được giảm.", 400);

        var all = p.Bool("allProducts", true); var picked = PickedGoods(p, all);
        int? max = p.Int("maxUses") > 0 ? p.Int("maxUses") : null, perCustomer = p.Int("maxUsesPerCustomer") > 0 ? p.Int("maxUsesPerCustomer") : null;
        var newOnly = p.Bool("newCustomersOnly"); var tiers = Tiers(p, type, value, min);
        Access.Ensure(kind == "voucher" || !newOnly, "VALIDATION_ERROR", "Chỉ voucher mới giới hạn khách mua lần đầu.", 400);
        Access.Ensure(kind == "order" || tiers.Length == 0, "VALIDATION_ERROR", "Chỉ khuyến mãi theo hóa đơn mới có nhiều mức.", 400);
        if (kind == "product")
        {
            Access.Ensure(!all, "VALIDATION_ERROR", "Khuyến mãi theo sản phẩm cần chọn hàng được giảm.", 400);
            Access.Ensure(min == 0 && perCustomer is null, "VALIDATION_ERROR", "Khuyến mãi theo sản phẩm không đặt mức hóa đơn tối thiểu hay lượt mỗi khách.", 400);
        }
        if (kind == "order")
        {
            Access.Ensure(all && picked.Length == 0, "VALIDATION_ERROR", "Khuyến mãi theo hóa đơn áp dụng cho mọi sản phẩm.", 400);
            Access.Ensure(min > 0, "VALIDATION_ERROR", "Mức hóa đơn phải lớn hơn 0.", 400);
        }

        var promo = await sql.One("""
            INSERT INTO promotions(code_normalized,active,max_uses,max_uses_per_customer,name,new_customers_only,kind) VALUES($1,$2,$3,$4,$5,$6,$7)
            ON CONFLICT(code_normalized) DO UPDATE SET active=excluded.active,new_customers_only=excluded.new_customers_only,max_uses=excluded.max_uses,
              max_uses_per_customer=excluded.max_uses_per_customer,name=CASE WHEN excluded.name<>'' THEN excluded.name ELSE promotions.name END RETURNING id
            """, code, p.Bool("active", true), max, perCustomer, name, newOnly, kind);
        var version = await sql.One("""
            INSERT INTO promotion_versions(promotion_id,version_no,discount_type,value,max_discount_vnd,min_purchase_vnd,starts_at,ends_at,all_products)
            SELECT $1,COALESCE(max(version_no),0)+1,$2,$3,$4,$5,$6,$7,$8 FROM promotion_versions WHERE promotion_id=$1 RETURNING id,version_no
            """, promo.G("id"), type, value, cap, min, start.UtcDateTime, end.UtcDateTime, all);
        foreach (var t in picked)
            await sql.Exec("INSERT INTO promotion_targets(promotion_version_id,variant_id,product_id,category_id,excluded) VALUES($1,$2,$3,$4,$5)", version.G("id"), t.Variant, t.Product, t.Category, t.Excluded);
        foreach (var t in tiers)
            await sql.Exec("INSERT INTO promotion_tiers(promotion_version_id,min_purchase_vnd,value,max_discount_vnd) VALUES($1,$2,$3,$4)", version.G("id"), t.Min, t.Value, t.Cap);
        return new { promotionId = promo.G("id"), versionId = version.G("id"), version = version.I("version_no"), kind };
    }

    static bool Fits(string type, long value) => value > 0 && (type != "percentage" || value <= 100);
    static long? Cap(JsonElement p) => p.TryGetProperty("maxDiscountVnd", out var cap) && cap.ValueKind != JsonValueKind.Null ? p.Money("maxDiscountVnd") : null;
    static string KindName(string? kind) => kind switch { "order" => "khuyến mãi theo hóa đơn", "product" => "khuyến mãi theo sản phẩm", _ => "voucher" };

    static (Guid? Variant, Guid? Product, Guid? Category, bool Excluded)[] PickedGoods(JsonElement p, bool all)
    {
        var targets = p.TryGetProperty("targets", out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().ToArray() : [];
        Access.Ensure(targets.Length <= 200, "VALIDATION_ERROR", "Tối đa 200 mục trong phạm vi.", 400);
        var picked = targets.Select(t => (Variant: t.MaybeId("variantId"), Product: t.MaybeId("productId"), Category: t.MaybeId("categoryId"), Excluded: t.Bool("excluded"))).ToArray();
        Access.Ensure(picked.All(t => new[] { t.Variant, t.Product, t.Category }.Count(x => x.HasValue) == 1), "VALIDATION_ERROR", "Mỗi target chỉ chọn một loại.", 400);
        Access.Ensure(all ? picked.All(t => t.Excluded) : picked.Any(t => !t.Excluded), "VALIDATION_ERROR", "Chọn phạm vi nhất quán.", 400);
        Access.Ensure(picked.Select(t => (t.Variant, t.Product, t.Category)).Distinct().Count() == picked.Length, "VALIDATION_ERROR", "Một mục chỉ được chọn một lần: hoặc áp dụng, hoặc loại trừ.", 400);
        return picked;
    }

    /// <summary>The steps above the first one. Each needs a bigger bill and takes off more, or it could never matter.</summary>
    static PromotionStep[] Tiers(JsonElement p, string type, long value, long min)
    {
        if (!p.TryGetProperty("tiers", out var list) || list.ValueKind == JsonValueKind.Null) return [];
        Access.Ensure(list.ValueKind == JsonValueKind.Array && list.GetArrayLength() <= 9, "VALIDATION_ERROR", "Tối đa 10 mức hóa đơn.", 400);
        var tiers = list.EnumerateArray().Select(t => new PromotionStep(t.Money("minPurchaseVnd"), t.Money("value"), Cap(t))).ToArray();
        var last = new PromotionStep(min, value, null);
        foreach (var tier in tiers)
        {
            Access.Ensure(Fits(type, tier.Value) && tier.Cap is null or > 0, "VALIDATION_ERROR", "Mức giảm của từng mức hóa đơn không hợp lệ.", 400);
            Access.Ensure(tier.Min > last.Min && tier.Value > last.Value, "VALIDATION_ERROR", "Mức hóa đơn sau phải cao hơn và giảm nhiều hơn mức trước.", 400);
            last = tier;
        }
        return tiers;
    }
}
