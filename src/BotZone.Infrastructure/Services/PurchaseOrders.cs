namespace BotZone.Infrastructure.Services;

/// <summary>
/// What the admin reads about each purchase order (D21). The order comes with its lines (the product, the SKU, how it is
/// tracked, how many were ordered, how many earlier receipts took in and how many are still to come, worked out from
/// <c>goods_receipt_items</c> the way <c>receive_goods</c> does), every receipt (who received it, when, and for each line the
/// quantity, the lot it made and the serials it recorded), and who drafted and approved it and when. Only the owner gets
/// the unit cost, as with lots on the stock screen.
/// </summary>
public static class PurchaseOrders
{
    /// <summary>One row per purchase order for <paramref name="role"/>.</summary>
    public static string Query(string role)
    {
        var cost = role == "owner" ? "'unitCostVnd',i.unit_cost_vnd::text," : "";
        return $"""
            SELECT p.id,p.code,p.status,s.name supplier,s.code supplier_code,s.active supplier_active,p.created_at,now() read_at,
              p.created_by,(SELECT sp.role FROM staff_profiles sp WHERE sp.user_id=p.created_by) created_by_role,
              p.approved_by,(SELECT sp.role FROM staff_profiles sp WHERE sp.user_id=p.approved_by) approved_by_role,
              (SELECT max(e.occurred_at) FROM audit_events e WHERE e.entity_type='command' AND e.action='approve_purchase' AND e.after_data->>'purchaseId'=p.id::text) approved_at,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('id',i.id,'variantId',i.variant_id,'sku',v.sku,'product',COALESCE(t.name,v.sku),'options',COALESCE(v.options,jsonb_build_object()),
                  'tracking',v.tracking_mode,'active',v.active,'ordered',i.quantity,'received',r.qty,{cost}'remaining',GREATEST(0,i.quantity-r.qty))
                  ORDER BY COALESCE(t.name,v.sku),v.sku,i.id)
                FROM purchase_order_items i JOIN product_variants v ON v.id=i.variant_id
                LEFT JOIN product_translations t ON t.product_id=v.product_id AND t.locale='vi'
                CROSS JOIN LATERAL (SELECT COALESCE(sum(g.received_qty),0)::int qty FROM goods_receipt_items g WHERE g.purchase_order_item_id=i.id) r
                WHERE i.purchase_order_id=p.id),'[]'::jsonb) lines,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('id',g.id,'no',g.receipt_no,'by',g.received_by,'byRole',(SELECT sp.role FROM staff_profiles sp WHERE sp.user_id=g.received_by),'at',g.received_at,
                  'lines',COALESCE((SELECT jsonb_agg(jsonb_build_object('itemId',gi.purchase_order_item_id,'qty',gi.received_qty,'lotId',l.id,
                      'serials',COALESCE((SELECT jsonb_agg(ii.normalized_value ORDER BY ii.normalized_value) FROM inventory_units u JOIN inventory_identifiers ii ON ii.inventory_unit_id=u.id WHERE u.lot_id=l.id),'[]'::jsonb))
                      ORDER BY gi.id)
                    FROM goods_receipt_items gi LEFT JOIN inventory_lots l ON l.receipt_item_id=gi.id WHERE gi.receipt_id=g.id),'[]'::jsonb))
                  ORDER BY g.received_at,g.id)
                FROM goods_receipts g WHERE g.purchase_order_id=p.id),'[]'::jsonb) receipts
            FROM purchase_orders p JOIN suppliers s ON s.id=p.supplier_id
            """;
    }
}
