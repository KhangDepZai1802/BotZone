using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BotZone.Contracts;
namespace BotZone.Infrastructure.Services;

/// <summary>
/// Module 23 · Nhật ký (D78–D79). The shop's audit events, newest first, read the way staff look for one: a period, a
/// person, a line of business, a code. Sorting comes before paging, with the event id as the tie-break, so a page never
/// repeats or skips an event when several share one timestamp. Each event carries who did it (name and role), the
/// snapshots the command stored before and after (server-chosen fields, see CommandAudit) and what it was about: the
/// record a person would name, e.g. an order code, with the id its page opens on.
/// Scope (D02, widened by D78): the owner reads everything; staff read the actions of their line of business plus every
/// event they did themselves. Nothing here writes.
/// </summary>
public static class AuditLog
{
    public sealed record Filter(string From = "", string To = "", string Actor = "", string Group = "", string Before = "");

    /// <summary>The lines of business events are grouped by. An action of none of them counts as "other".</summary>
    public static readonly (string Key, string[] Actions)[] Groups =
    [
        ("orders", ["place_order", "place_order_for_customer", "checkout", "confirm_order", "cancel_order", "shipment_event", "handoff", "inspect_failed_shipment", "finalize_failed_delivery", "create_invoice_draft"]),
        ("payments", ["start_payment", "record_payment", "execute_refund"]),
        ("after_sales", ["request_return", "approve_return_intake", "receive_return", "inspect_return", "approve_return", "resolve_return", "return_rejected_goods",
            "request_warranty", "process_warranty", "request_trade_in", "quote_trade_in", "approve_trade_in_quote", "decide_trade_in", "receive_trade_in", "inspect_trade_in",
            "trade_in_shipment", "finalize_trade_in", "return_trade_in", "resolve_trade_in_exception"]),
        ("stock", ["create_purchase", "approve_purchase", "receive_goods", "request_stock_adjustment", "approve_stock_adjustment", "save_supplier"]),
        ("catalog", ["create_product", "update_product_status", "create_variant", "update_variant", "save_category", "set_compatibility", "import_product_specifications", "create_promotion"]),
        ("content", ["save_landing", "publish_landing", "restore_landing", "preview_landing", "revoke_landing_preview", "upload_media", "update_translation"]),
        ("store", ["update_settings", "save_settings", "update_staff"]),
        ("customer", ["create_customer", "save_cart", "sync_wishlist", "save_address", "save_profile", "read_notification"]),
    ];
    static readonly string[] Known = Groups.SelectMany(g => g.Actions).ToArray();
    public static string GroupOf(string action) => Groups.FirstOrDefault(g => g.Actions.Contains(action)).Key ?? "other";

    /// <summary>D02: the actions each staff role reads, whoever did them. Unchanged; D78 adds the viewer's own events.</summary>
    public static string[] Scope(string role) => role switch
    {
        "content_staff" => ["save_landing", "publish_landing", "restore_landing", "preview_landing", "revoke_landing_preview", "upload_media", "update_translation"],
        "warehouse_staff" => ["receive_goods", "request_stock_adjustment", "handoff", "inspect_return", "receive_return", "receive_trade_in", "inspect_trade_in", "process_warranty"],
        _ => ["place_order_for_customer", "create_customer", "confirm_order", "record_payment", "shipment_event", "cancel_order", "create_invoice_draft", "approve_return_intake", "quote_trade_in"]
    };

    static readonly TimeSpan Vn = TimeSpan.FromHours(7);
    const string Source = """
        FROM audit_events e LEFT JOIN "user" u ON u.id=e.actor_user_id LEFT JOIN staff_profiles s ON s.user_id=e.actor_user_id
        """;

    public static async Task<object> Read(SqlStore sql, Actor a, string q, int page, int pageSize, Filter f)
    {
        Access.Require(a, "owner", "order_staff", "warehouse_staff", "content_staff");
        q = q.Trim(); if (q.Length > 200) q = q[..200];
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var values = new List<object?>();
        string P(object? v) { values.Add(v); return "$" + values.Count; }
        var scope = new List<string>();
        if (a.Role != "owner") scope.Add($"(e.action = ANY({P(Scope(a.Role))}) OR e.actor_user_id={P(a.Id)})");
        if (Day(f.From) is { } from) scope.Add($"e.occurred_at >= {P(new DateTimeOffset(from, Vn).UtcDateTime)}");
        if (Day(f.To) is { } to) scope.Add($"e.occurred_at < {P(new DateTimeOffset(to.AddDays(1), Vn).UtcDateTime)}");
        // The figures beside the filters: each group counts under the other filters, each person under the period.
        var period = scope.ToList();
        var who = f.Actor switch
        {
            "" => null,
            "staff" => "s.user_id IS NOT NULL",
            "customer" => "s.user_id IS NULL AND e.actor_user_id IS NOT NULL",
            "system" => "e.actor_user_id IS NULL",
            var id => $"e.actor_user_id={P(id)}"
        };
        if (who is not null) scope.Add(who);
        if (q.Length > 0) scope.Add(Search(q, await Hits(sql, q), P));
        var byGroup = scope.ToList();
        if (f.Group.Length > 0) scope.Add(f.Group == "other" ? $"NOT (e.action = ANY({P(Known)}))" : $"e.action = ANY({P(Groups.FirstOrDefault(g => g.Key == f.Group).Actions ?? [])})");
        var counted = scope.ToList();
        var offset = (page - 1) * pageSize;
        if (Guid.TryParse(f.Before, out var cursor)) { scope.Add($"(e.occurred_at,e.id) < (SELECT occurred_at,id FROM audit_events WHERE id={P(cursor)})"); offset = 0; }
        static string Where(List<string> parts) => parts.Count == 0 ? "" : " WHERE " + string.Join(" AND ", parts);
        var args = values.ToArray();

        var rows = await sql.Rows($"""
            SELECT e.id,e.actor_user_id,e.action,e.entity_type,e.entity_id,e.reason,e.occurred_at,e.correlation_id,e.before_data,e.after_data,
              COALESCE(u.name,'') actor_name,COALESCE(s.role,CASE WHEN e.actor_user_id IS NULL THEN 'system' ELSE 'customer' END) actor_role,s.staff_code actor_code
            {Source}{Where(scope)} ORDER BY e.occurred_at DESC,e.id DESC LIMIT {pageSize} OFFSET {offset}
            """, args);
        var total = await sql.One($"SELECT count(*)::int n {Source}{Where(counted)}", args);
        var groups = await sql.Rows($"SELECT e.action,count(*)::int n {Source}{Where(byGroup)} GROUP BY e.action", args);
        var people = await sql.Rows($"""
            SELECT e.actor_user_id id,COALESCE(u.name,'') name,COALESCE(s.role,CASE WHEN e.actor_user_id IS NULL THEN 'system' ELSE 'customer' END) role,s.staff_code code,count(*)::int n
            {Source}{Where(period)} GROUP BY 1,2,3,4
            """, args);
        var days = await sql.Rows($"""
            SELECT to_char(e.occurred_at AT TIME ZONE 'Asia/Ho_Chi_Minh','YYYY-MM-DD') d,count(*)::int n {Source}{Where(counted)} GROUP BY 1 ORDER BY 1 DESC LIMIT 400
            """, args);

        foreach (var row in rows) { row["group"] = GroupOf(row.S("action")); row["before_data"] = Trim(row.GetValueOrDefault("before_data")); row["after_data"] = Trim(row.GetValueOrDefault("after_data")); }
        await Subjects(sql, rows);
        var staff = people.Where(x => x.S("role") is not ("customer" or "system")).OrderByDescending(x => x.I("n")).Select(x => new { id = x.S("id"), name = x.S("name"), role = x.S("role"), code = x.S("code"), count = x.I("n") }).ToList();
        return new
        {
            rows,
            columns = rows.FirstOrDefault()?.Keys.ToArray() ?? [],
            totalCount = total.I("n"), page, pageSize,
            groups = Groups.Select(g => g.Key).Append("other").Select(k => new { key = k, count = groups.Where(x => GroupOf(x.S("action")) == k).Sum(x => x.I("n")) }).ToList(),
            actors = new
            {
                staff,
                customers = people.Where(x => x.S("role") == "customer").Sum(x => x.I("n")),
                system = people.Where(x => x.S("role") == "system").Sum(x => x.I("n"))
            },
            days = days.Select(x => new { day = x.S("d"), count = x.I("n") }).ToList(),
            scope = a.Role == "owner" ? new { all = true, actions = Array.Empty<string>(), own = false } : new { all = false, actions = Scope(a.Role), own = true }
        };
    }

    static DateTime? Day(string text) => DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? DateTime.SpecifyKind(d, DateTimeKind.Unspecified) : null;

    /// <summary>
    /// Words anywhere in the event (action, reason, person, staff code, snapshots), or the code of a record the event
    /// names only by id (<paramref name="hits"/>, see <see cref="Hits"/>), found in its entity id or snapshots.
    /// </summary>
    static string Search(string q, string[] hits, Func<object?, string> P)
    {
        var p = P(q);
        var text = $"(e.action||' '||COALESCE(e.reason,'')||' '||COALESCE(u.name,'')||' '||COALESCE(s.staff_code,'')||' '||COALESCE(e.entity_id,'')||' '||COALESCE(e.before_data::text,'')||' '||COALESCE(e.after_data::text,''))";
        if (hits.Length == 0) return $"{text} ILIKE '%'||{p}||'%'";
        var ids = "(COALESCE(e.entity_id,'')||' '||COALESCE(e.before_data::text,'')||' '||COALESCE(e.after_data::text,''))";
        return $"({text} ILIKE '%'||{p}||'%' OR EXISTS(SELECT 1 FROM unnest({P(hits)}::text[]) h(id) WHERE {ids} LIKE '%'||h.id||'%'))";
    }

    /// <summary>
    /// The ids of records whose code holds <paramref name="q"/> (an order code, a purchase code, a promotion code, a SKU or
    /// a model code), read once per request: inside the event filter they would be read again for every event.
    /// </summary>
    static async Task<string[]> Hits(SqlStore sql, string q)
    {
        if (q.Length < 3) return [];
        var rows = await sql.Rows("""
            SELECT id::text id FROM (
              (SELECT id FROM orders WHERE order_no ILIKE '%'||$1||'%' LIMIT 40)
              UNION ALL (SELECT id FROM purchase_orders WHERE code ILIKE '%'||$1||'%' LIMIT 20)
              UNION ALL (SELECT id FROM promotions WHERE code_normalized ILIKE '%'||$1||'%' LIMIT 20)
              UNION ALL (SELECT id FROM product_variants WHERE sku ILIKE '%'||$1||'%' LIMIT 20)
              UNION ALL (SELECT id FROM products WHERE model_code ILIKE '%'||$1||'%' LIMIT 20)
              UNION ALL (SELECT r.id FROM return_requests r JOIN orders o ON o.id=r.order_id WHERE o.order_no ILIKE '%'||$1||'%' LIMIT 20)
              UNION ALL (SELECT pa.id FROM payment_attempts pa JOIN orders o ON o.id=pa.order_id WHERE o.order_no ILIKE '%'||$1||'%' LIMIT 40)
              UNION ALL (SELECT sa.id FROM stock_adjustments sa JOIN inventory_lots l ON l.id=sa.lot_id JOIN product_variants v ON v.id=l.variant_id WHERE v.sku ILIKE '%'||$1||'%' LIMIT 40)
            ) h
            """, q);
        return rows.Select(r => r.S("id")).Where(x => x.Length > 0).Distinct().ToArray();
    }

    /// <summary>Large content in a snapshot (landing sections, imported specifications) is replaced by how many items it held.</summary>
    static object? Trim(object? value)
    {
        if (value is not JsonElement j || j.ValueKind != JsonValueKind.Object) return value;
        if (!j.TryGetProperty("sections", out _) && !j.TryGetProperty("specs", out _) && !j.TryGetProperty("customer_snapshot", out _) && !j.TryGetProperty("staff_snapshot", out _)) return value;
        var node = JsonNode.Parse(j.GetRawText())!.AsObject();
        foreach (var key in new[] { "sections", "specs" })
            if (node[key] is { } big) node[key] = big is JsonArray list ? $"{list.Count} mục" : big is JsonObject map ? $"{map.Count} mục" : "đã rút gọn";
        // An invoice draft copies the customer and the staff member whole; the event only needs to say whose.
        if (node["customer_snapshot"] is JsonObject customer) node["customer_snapshot"] = customer["name"]?.ToString() ?? customer["fullName"]?.ToString() ?? "đã rút gọn";
        if (node["staff_snapshot"] is JsonObject staff) node["staff_snapshot"] = staff["name"]?.ToString() ?? "đã rút gọn";
        return JsonSerializer.SerializeToElement(node);
    }

    // ------------------------------------------------------------------ what each event was about

    static string? Text(object? json, string key) => json is JsonElement j && j.ValueKind == JsonValueKind.Object && j.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static Guid? Id(string? text) => Guid.TryParse(text, out var g) ? g : null;

    /// <summary>
    /// Adds <c>subject_kind</c>, <c>subject_id</c> (the id the record's own page opens on) and <c>subject_label</c> (the code
    /// a person would name) to each row. Ids come from the stored snapshots; codes are read in a few batched lookups.
    /// </summary>
    static async Task Subjects(SqlStore sql, List<Dictionary<string, object?>> rows)
    {
        // First pass: kind, id, and a label when the snapshot already has it; "ref" holds an id that still needs a lookup.
        var plan = new List<(Dictionary<string, object?> Row, string Kind, string? Id, string? Label, string Via, Guid? Ref)>();
        foreach (var r in rows)
        {
            object? b = r.GetValueOrDefault("before_data"), x = r.GetValueOrDefault("after_data");
            string action = r.S("action"), entity = r.S("entity_id");
            (string Kind, string? Id, string? Label, string Via, Guid? Ref) s = action switch
            {
                "place_order" or "place_order_for_customer" or "checkout" => ("order", Text(x, "orderId"), Text(x, "orderNo"), "", null),
                "confirm_order" or "cancel_order" or "shipment_event" or "handoff" or "create_invoice_draft" => ("order", Text(b, "id"), Text(b, "order_no"), "", null),
                "inspect_failed_shipment" => ("order", null, null, "shipment", Id(Text(x, "shipmentId") ?? entity)),
                "finalize_failed_delivery" => ("refund", Text(x, "creditNoteId"), Text(x, "creditNoteNo"), "", null),
                "start_payment" => ("payment", Text(x, "id"), Text(b, "order_no"), "", null),
                "record_payment" => ("payment", Text(b, "id"), null, "order", Id(Text(b, "order_id"))),
                "execute_refund" => ("refund", Text(b, "id"), Text(b, "order_no"), "", null),
                "request_return" => ("return", Text(x, "returnId"), Text(b, "order_no"), "", null),
                "approve_return_intake" or "receive_return" or "inspect_return" or "approve_return" or "resolve_return" or "return_rejected_goods"
                    => ("return", Text(x, "returnId") ?? entity, null, "return", Id(Text(x, "returnId") ?? entity)),
                "request_warranty" or "process_warranty" => ("warranty", Text(x, "claimId") ?? Text(b, "id"), null, "", null),
                "request_trade_in" or "quote_trade_in" or "resolve_trade_in_exception" => ("trade_in", Text(x, "requestId") ?? entity, null, "", null),
                "receive_trade_in" or "trade_in_shipment" or "return_trade_in" when r.S("entity_type") == "trade_in" && entity.Length > 0 => ("trade_in", entity, null, "", null),
                "approve_trade_in_quote" => ("trade_in", null, null, "quote", Id(Text(x, "quoteId"))),
                "decide_trade_in" => ("trade_in", null, null, "quote_item", Id(Text(x, "quoteItemId"))),
                "inspect_trade_in" or "finalize_trade_in" or "return_trade_in" or "receive_trade_in" => ("trade_in", Text(x, "requestId"), null, "item", Id(Text(x, "itemId"))),
                "trade_in_shipment" => ("trade_in", null, null, "trade_shipment", Id(Text(x, "shipmentId"))),
                "create_purchase" => ("purchase", Text(x, "purchaseId"), Text(x, "code"), "", null),
                "approve_purchase" or "receive_goods" => ("purchase", Text(x, "purchaseId"), null, "purchase", Id(Text(x, "purchaseId"))),
                "request_stock_adjustment" or "approve_stock_adjustment" => ("stock_adjustment", Text(x, "adjustmentId"), null, "adjustment", Id(Text(x, "adjustmentId"))),
                "create_promotion" => ("promotion", Text(x, "promotionId"), null, "promotion", Id(Text(x, "promotionId"))),
                "create_customer" => ("customer", Text(x, "customerId"), Text(x, "name"), "", null),
                "update_settings" or "save_settings" => ("setting", Text(b, "key") ?? Text(x, "key"), Text(b, "key") ?? Text(x, "key"), "", null),
                "update_staff" => ("staff", Text(b, "user_id"), Text(b, "staff_code"), "", null),
                "create_product" => ("product", Text(x, "id"), null, "product", Id(Text(x, "id"))),
                "update_product_status" => ("product", Text(b, "id") ?? Text(x, "id"), Text(b, "model_code"), "", null),
                "update_translation" => ("product", Text(x, "product_id"), null, "product", Id(Text(x, "product_id"))),
                "import_product_specifications" => ("product", entity, null, "product", Id(entity)),
                "create_variant" or "update_variant" => ("product", null, Text(x, "sku") ?? Text(b, "sku"), "variant", Id(Text(x, "id") ?? Text(b, "id"))),
                "save_landing" or "publish_landing" or "restore_landing" or "preview_landing" or "revoke_landing_preview" => ("landing", "home", null, "", null),
                "upload_media" => ("media", entity.Length > 0 ? entity : Text(x, "id"), Text(x, "fileName"), "", null),
                "save_category" => ("category", Text(x, "id"), null, "category", Id(Text(x, "id"))),
                "save_supplier" => ("supplier", Text(x, "id"), null, "supplier", Id(Text(x, "id"))),
                _ => ("", null, null, "", null)
            };
            plan.Add((r, s.Kind, s.Id, s.Label, s.Via, s.Ref));
        }
        async Task<Dictionary<Guid, (string? Id, string? Label)>> Look(string via, string query)
        {
            var ids = plan.Where(p => p.Via == via && p.Ref is not null).Select(p => p.Ref!.Value).Distinct().ToArray();
            if (ids.Length == 0) return [];
            var found = await sql.Rows(query, (object)ids);
            return found.ToDictionary(x => x.G("k"), x => (x.TryGetValue("id", out var i) && i is not null ? Convert.ToString(i, CultureInfo.InvariantCulture) : null, x.S("label") is { Length: > 0 } l ? l : null));
        }
        var lookups = new Dictionary<string, Dictionary<Guid, (string? Id, string? Label)>>
        {
            ["shipment"] = await Look("shipment", "SELECT s.id k,o.id::text id,o.order_no label FROM shipments s JOIN orders o ON o.id=s.order_id WHERE s.id=ANY($1)"),
            ["order"] = await Look("order", "SELECT id k,NULL::text id,order_no label FROM orders WHERE id=ANY($1)"),
            ["return"] = await Look("return", "SELECT r.id k,NULL::text id,o.order_no label FROM return_requests r JOIN orders o ON o.id=r.order_id WHERE r.id=ANY($1)"),
            ["quote"] = await Look("quote", "SELECT id k,request_id::text id,NULL::text label FROM trade_in_quotes WHERE id=ANY($1)"),
            ["quote_item"] = await Look("quote_item", "SELECT qi.id k,q.request_id::text id,NULL::text label FROM trade_in_quote_items qi JOIN trade_in_quotes q ON q.id=qi.quote_id WHERE qi.id=ANY($1)"),
            ["item"] = await Look("item", "SELECT id k,request_id::text id,NULL::text label FROM trade_in_items WHERE id=ANY($1)"),
            ["trade_shipment"] = await Look("trade_shipment", "SELECT id k,request_id::text id,NULL::text label FROM trade_in_shipments WHERE id=ANY($1)"),
            ["purchase"] = await Look("purchase", "SELECT id k,NULL::text id,code label FROM purchase_orders WHERE id=ANY($1)"),
            ["adjustment"] = await Look("adjustment", "SELECT a.id k,NULL::text id,v.sku label FROM stock_adjustments a JOIN inventory_lots l ON l.id=a.lot_id JOIN product_variants v ON v.id=l.variant_id WHERE a.id=ANY($1)"),
            ["promotion"] = await Look("promotion", "SELECT id k,NULL::text id,code_normalized||COALESCE(' · '||NULLIF(name,''),'') label FROM promotions WHERE id=ANY($1)"),
            ["product"] = await Look("product", "SELECT id k,NULL::text id,model_code label FROM products WHERE id=ANY($1)"),
            ["variant"] = await Look("variant", "SELECT v.id k,v.product_id::text id,v.sku label FROM product_variants v WHERE v.id=ANY($1)"),
            ["category"] = await Look("category", "SELECT id k,NULL::text id,name_vi label FROM categories WHERE id=ANY($1)"),
            ["supplier"] = await Look("supplier", "SELECT id k,NULL::text id,name label FROM suppliers WHERE id=ANY($1)"),
        };
        foreach (var (row, kind, id, label, via, reference) in plan)
        {
            var (foundId, foundLabel) = via.Length > 0 && reference is { } k && lookups[via].TryGetValue(k, out var hit) ? hit : (null, null);
            row["subject_kind"] = kind.Length > 0 ? kind : null;
            row["subject_id"] = id ?? foundId;
            row["subject_label"] = label ?? foundLabel;
        }
    }
}
