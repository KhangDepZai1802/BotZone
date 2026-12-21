using System.Numerics;
using System.Text.Json.Nodes;
namespace BotZone.Infrastructure.Services;

/// <summary>One step of a promotion: from this many VND of goods, take off this much, never more than the cap.</summary>
internal sealed record PromotionStep(long Min, long Value, long? Cap);

/// <summary>
/// A promotion running now (D156). Three kinds: "product" lowers the price of picked goods, "order" takes money off by the
/// size of the bill, both without the customer doing anything; "voucher" is a code the customer picks.
/// </summary>
internal sealed class RunningPromotion
{
    public required Guid Id { get; init; }
    public required Guid VersionId { get; init; }
    public required string Kind { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required string DiscountType { get; init; }
    public required DateTime EndsAt { get; init; }
    public required bool AllProducts { get; init; }
    public required bool NewCustomersOnly { get; init; }
    public required int? MaxUses { get; init; }
    public required int? MaxUsesPerCustomer { get; init; }
    public required int Used { get; init; }
    public required int UsedByCustomer { get; init; }
    public required List<Dictionary<string, object?>> Targets { get; init; }
    /// <summary>Lowest step first. Only an "order" promotion has more than one.</summary>
    public required PromotionStep[] Steps { get; init; }

    public bool UsedUp => MaxUses is { } max && Used >= max;
    public bool CustomerUsedUp => MaxUsesPerCustomer is { } max && UsedByCustomer >= max;

    /// <summary>A target matches a variant by the variant, its product or its product line; an empty field matches nothing.</summary>
    public bool Covers(string variantId, string productId, string categoryId)
    {
        bool Hit(Dictionary<string, object?> t) => Same(t, "variant_id", variantId) || Same(t, "product_id", productId) || Same(t, "category_id", categoryId);
        return (AllProducts || Targets.Any(t => !t.B("excluded") && Hit(t))) && !Targets.Any(t => t.B("excluded") && Hit(t));
    }
    static bool Same(Dictionary<string, object?> target, string field, string id) => target.S(field) is { Length: > 0 } value && value == id;

    public PromotionStep? StepFor(long goods) => Steps.LastOrDefault(s => s.Min <= goods);

    /// <summary>What a step takes off an amount: never more than the cap or the amount itself.</summary>
    public long Off(PromotionStep step, long amount)
    {
        var off = DiscountType == "fixed" ? step.Value : (long)((BigInteger)amount * step.Value / 100);
        return Math.Min(amount, step.Cap is { } cap ? Math.Min(off, cap) : off);
    }
}

internal static class PromotionPricing
{
    /// <summary>
    /// Every promotion running now, by its latest version. Uses are counted for all customers and for this one.
    /// </summary>
    public static async Task<List<RunningPromotion>> Running(SqlStore sql, string? customerId, string? kind = null)
    {
        var rows = await sql.Rows("""
            SELECT * FROM (
              SELECT DISTINCT ON (p.id) v.*,p.code_normalized,p.name promotion_name,p.kind,p.active,p.max_uses,p.max_uses_per_customer,p.new_customers_only
              FROM promotions p JOIN promotion_versions v ON v.promotion_id=p.id WHERE $1='' OR p.kind=$1 ORDER BY p.id,v.version_no DESC) latest
            WHERE active AND starts_at<=now() AND ends_at>now()
            """, kind ?? "");
        if (rows.Count == 0) return [];
        var versions = rows.Select(r => r.G("id")).ToArray();
        var targets = (await sql.Rows("SELECT * FROM promotion_targets WHERE promotion_version_id=ANY($1)", (object)versions)).ToLookup(t => t.G("promotion_version_id"));
        var tiers = (await sql.Rows("SELECT * FROM promotion_tiers WHERE promotion_version_id=ANY($1) ORDER BY min_purchase_vnd", (object)versions)).ToLookup(t => t.G("promotion_version_id"));
        var uses = (await sql.Rows("""
            SELECT promotion_id,count(*)::int all_count,count(*) FILTER(WHERE customer_id=$1)::int customer_count FROM promotion_redemptions
            WHERE status='consumed' OR (status='reserved' AND expires_at>now()) GROUP BY promotion_id
            """, customerId ?? "")).ToDictionary(r => r.G("promotion_id"));
        return rows.Select(r =>
        {
            var used = uses.GetValueOrDefault(r.G("promotion_id"));
            return new RunningPromotion
            {
                Id = r.G("promotion_id"), VersionId = r.G("id"), Kind = r.S("kind"), Code = r.S("code_normalized"), Name = r.S("promotion_name"),
                DiscountType = r.S("discount_type"), EndsAt = (DateTime)r["ends_at"]!, AllProducts = r.B("all_products"), NewCustomersOnly = r.B("new_customers_only"),
                MaxUses = Limit(r, "max_uses"), MaxUsesPerCustomer = Limit(r, "max_uses_per_customer"),
                Used = used?.I("all_count") ?? 0, UsedByCustomer = used?.I("customer_count") ?? 0,
                Targets = targets[r.G("id")].ToList(),
                Steps = [Step(r), .. tiers[r.G("id")].Select(Step)]
            };
        }).ToList();
    }
    static int? Limit(Dictionary<string, object?> r, string key) => r.GetValueOrDefault(key) is null ? null : r.I(key);
    static PromotionStep Step(Dictionary<string, object?> r) => new(r.L("min_purchase_vnd"), r.L("value"), r.GetValueOrDefault("max_discount_vnd") is null ? null : r.L("max_discount_vnd"));

    /// <summary>The best product promotion for one unit at this price, or null when none lowers it.</summary>
    public static (RunningPromotion Promotion, long Off)? BestDeal(IEnumerable<RunningPromotion> running, string variantId, string productId, string categoryId, long price)
    {
        var best = running.Where(p => p.Kind == "product" && !p.UsedUp && p.Covers(variantId, productId, categoryId))
            .Select(p => (Promotion: p, Off: p.Off(p.Steps[0], price))).Where(x => x.Off > 0)
            .OrderByDescending(x => x.Off).ThenBy(x => x.Promotion.EndsAt).ThenBy(x => x.Promotion.Code, StringComparer.Ordinal).ToList();
        return best.Count == 0 ? null : best[0];
    }

    /// <summary>The best order promotion for goods of this value, or null when none is reached.</summary>
    public static (RunningPromotion Promotion, PromotionStep Step, long Off)? BestBill(IEnumerable<RunningPromotion> running, long goods)
    {
        var best = Bills(running).Select(p => (Promotion: p, Step: p.StepFor(goods))).Where(x => x.Step is not null)
            .Select(x => (x.Promotion, Step: x.Step!, Off: x.Promotion.Off(x.Step!, goods))).Where(x => x.Off > 0)
            .OrderByDescending(x => x.Off).ThenBy(x => x.Promotion.EndsAt).ThenBy(x => x.Promotion.Code, StringComparer.Ordinal).ToList();
        return best.Count == 0 ? null : best[0];
    }

    /// <summary>The nearest bill size that would take off more than now, so the shop can say how much more to buy.</summary>
    public static (RunningPromotion Promotion, PromotionStep Step, long Off)? NextBill(IEnumerable<RunningPromotion> running, long goods, long current)
    {
        var next = Bills(running).SelectMany(p => p.Steps.Where(s => s.Min > goods).Select(s => (Promotion: p, Step: s, Off: p.Off(s, s.Min)))).Where(x => x.Off > current)
            .OrderBy(x => x.Step.Min).ThenByDescending(x => x.Off).ToList();
        return next.Count == 0 ? null : next[0];
    }
    static IEnumerable<RunningPromotion> Bills(IEnumerable<RunningPromotion> running) => running.Where(p => p.Kind == "order" && !p.UsedUp && !p.CustomerUsedUp);

    /// <summary>Puts the sale price of running product promotions on the variants the storefront shows.</summary>
    public static async Task AttachSales(SqlStore sql, List<Dictionary<string, object?>> products)
    {
        var running = await Running(sql, null, "product");
        if (running.Count == 0) return;
        var categories = (await sql.Rows("SELECT id,category_id FROM products WHERE id=ANY($1)", (object)products.Select(p => p.G("id")).ToArray())).ToDictionary(r => r.S("id"), r => r.S("category_id"));
        foreach (var product in products)
        {
            if (product.GetValueOrDefault("variants") is not JsonArray variants) continue;
            foreach (var variant in variants.OfType<JsonObject>())
            {
                var price = long.Parse(variant["priceVnd"]!.GetValue<string>());
                if (BestDeal(running, variant["id"]!.GetValue<string>(), product.S("id"), categories.GetValueOrDefault(product.S("id"), ""), price) is not { } deal) continue;
                variant["salePriceVnd"] = (price - deal.Off).ToString();
                variant["saleName"] = deal.Promotion.Name;
                variant["saleEndsAt"] = deal.Promotion.EndsAt.ToUniversalTime().ToString("O");
            }
        }
    }
}
