using System.Text.Json;
using System.Text.Json.Nodes;

namespace BotZone.Infrastructure.Services;

/// <summary>
/// What the admin reads about each trade-in request (D19). The request comes with its items (the device, the serial the
/// customer gave, what the customer declared, the latest inspection with its photos, the latest offer and whether the
/// customer took it, whether its credit was granted), every quote version (who quoted and approved it, when, until when
/// it holds), the parcels both ways and the steps written to the audit trail with their notes. The owner and the order
/// staff also get the amounts: each offer, each credit and the price cap of the trade-in policy, worked out by
/// <see cref="Cap"/>, the same rule <c>quote_trade_in</c> uses to decide whether a quote needs the owner's approval.
/// The warehouse gets no amounts and not the owner's reason for approving a price.
/// </summary>
public static class TradeInCases
{
    /// <summary>
    /// The policy's cap for one item, or null when the policy names no positive price for its version or its model.
    /// <c>quote_trade_in</c> asks the owner to approve any offer above the cap, and every offer of an item with no cap.
    /// </summary>
    public static long? Cap(JsonElement policy,string variantId,string productId,int qty)
    {
        if(policy.ValueKind!=JsonValueKind.Object||!policy.TryGetProperty("prices",out var prices)||prices.ValueKind!=JsonValueKind.Object)return null;
        foreach(var code in new[]{variantId,productId})
            if(prices.TryGetProperty(code,out var v)&&long.TryParse(v.ToString(),out var value)&&value>0)return checked(value*qty);
        return null;
    }

    /// <summary>One row per request for <paramref name="role"/>.</summary>
    public static string Query(string role)
    {
        var money=role is "owner" or "order_staff";
        string Amount(string field,string column)=>money?$"'{field}',{column}::text,":"";
        return $"""
            SELECT r.id,r.customer_id,r.reception_method,r.state,r.created_at,now() read_at,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('id',i.id,'code',i.internal_code,'productId',i.product_id,'product',COALESCE(pt.name,p.slug),
                  'variantId',i.variant_id,'sku',v.sku,'options',COALESCE(v.options,jsonb_build_object()),'tracking',COALESCE(v.tracking_mode,''),'qty',i.qty,
                  'identifier',i.identifier,'soldHere',i.inventory_unit_id IS NOT NULL,'state',i.state,'declared',i.condition_snapshot,
                  'inspection',(SELECT jsonb_build_object('id',x.id,'at',x.inspected_at,'by',x.inspector_staff_id,'condition',x.assessed_condition)
                    FROM trade_in_inspections x WHERE x.item_id=i.id ORDER BY x.inspected_at DESC,x.id DESC LIMIT 1),
                  'inspections',(SELECT count(*)::int FROM trade_in_inspections x WHERE x.item_id=i.id),
                  'photos',COALESCE((SELECT jsonb_agg(jsonb_build_object('id',m.id,'mime',m.mime,'at',m.created_at,'by',m.owner_user_id,'byCustomer',m.owner_user_id=r.customer_id,'inspectionId',x.id) ORDER BY m.created_at,m.id)
                    FROM trade_in_inspections x JOIN trade_in_evidence ev ON ev.inspection_id=x.id JOIN media_assets m ON m.id=ev.media_id WHERE x.item_id=i.id),'[]'::jsonb),
                  'offer',(SELECT jsonb_build_object('quoteId',q.id,'quoteItemId',qi.id,'version',q.version_no,{Amount("offeredVnd","qi.offered_vnd")}'decision',qi.decision,'decidedAt',qi.decided_at)
                    FROM trade_in_quote_items qi JOIN trade_in_quotes q ON q.id=qi.quote_id WHERE qi.item_id=i.id ORDER BY q.version_no DESC LIMIT 1),
                  'credit',(SELECT jsonb_build_object({Amount("vnd","ce.delta_vnd")}'at',ce.created_at) FROM store_credit_entries ce WHERE ce.trade_in_item_id=i.id AND ce.kind='trade_in'))
                  ORDER BY i.internal_code,i.id)
                FROM trade_in_items i JOIN products p ON p.id=i.product_id
                LEFT JOIN product_translations pt ON pt.product_id=p.id AND pt.locale='vi'
                LEFT JOIN product_variants v ON v.id=i.variant_id
                WHERE i.request_id=r.id),'[]'::jsonb) items,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('id',q.id,'version',q.version_no,'expiresAt',q.expires_at,'expired',q.expires_at<=now(),
                  'quotedBy',q.quoted_by,'approvedBy',q.approved_by,
                  'quotedAt',(SELECT min(e.occurred_at) FROM audit_events e WHERE e.entity_type='command' AND e.action='quote_trade_in' AND e.after_data->>'quoteId'=q.id::text),
                  'approvedAt',(SELECT max(e.occurred_at) FROM audit_events e WHERE e.entity_type='trade_in' AND e.action='approve_trade_in_quote' AND e.entity_id=r.id::text AND e.after_data->>'quoteId'=q.id::text),
                  'items',COALESCE((SELECT jsonb_agg(jsonb_build_object('id',qi.id,'itemId',qi.item_id,{Amount("offeredVnd","qi.offered_vnd")}'decision',qi.decision,'decidedAt',qi.decided_at) ORDER BY qi.id)
                    FROM trade_in_quote_items qi WHERE qi.quote_id=q.id),'[]'::jsonb))
                  ORDER BY q.version_no DESC)
                FROM trade_in_quotes q WHERE q.request_id=r.id),'[]'::jsonb) quotes,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('id',s.id,'direction',s.direction,'trackingNo',s.tracking_no,'state',s.state) ORDER BY s.direction,s.tracking_no)
                FROM trade_in_shipments s WHERE s.request_id=r.id),'[]'::jsonb) shipments,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('action',e.action,'by',e.actor_user_id,'role',COALESCE(sp.role,''),'at',e.occurred_at,
                  'note',{(money?"COALESCE(e.reason,'')":"CASE WHEN e.action='approve_trade_in_quote' THEN '' ELSE COALESCE(e.reason,'') END")},'data',e.after_data) ORDER BY e.occurred_at,e.id)
                FROM audit_events e LEFT JOIN staff_profiles sp ON sp.user_id=e.actor_user_id
                WHERE e.entity_type='trade_in' AND e.entity_id=r.id::text),'[]'::jsonb) history
            FROM trade_in_requests r
            """;
    }

    /// <summary>Adds each item's price cap for the owner and the order staff; the warehouse reads no amounts.</summary>
    public static async Task Attach(SqlStore sql,List<Dictionary<string,object?>> rows,string role)
    {
        if(rows.Count==0||role is not ("owner" or "order_staff"))return;
        var setting=await sql.Optional("SELECT value FROM app_settings WHERE key='tradeIn'");
        var policy=setting?.J("value")??JsonSerializer.SerializeToElement(new{});
        foreach(var row in rows)
        {
            if(row.GetValueOrDefault("items") is not JsonElement items||items.ValueKind!=JsonValueKind.Array)continue;
            var list=JsonNode.Parse(items.GetRawText())!.AsArray();
            foreach(var node in list.OfType<JsonObject>())
            {
                long? cap;
                try{cap=Cap(policy,node["variantId"]?.GetValue<string?>()??"",node["productId"]?.GetValue<string>()??"",node["qty"]?.GetValue<int>()??1);}
                catch(OverflowException){cap=null;}
                node["capVnd"]=cap?.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            row["items"]=JsonSerializer.SerializeToElement(list);
        }
    }
}
