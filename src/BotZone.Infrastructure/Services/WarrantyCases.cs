namespace BotZone.Infrastructure.Services;

/// <summary>
/// What the admin reads about each BotZone Care case (D16). The case comes with the device and its order, the Care
/// dates, every step that was taken (who, when, and the note the customer received), the customer's photos, the device
/// swap, the Care credit note and how many of the same version are still for sale. Whether the owner approved a swap is
/// worked out by <see cref="Approved"/>, the same SQL <c>process_warranty</c> checks before the warehouse may hand one
/// over, so the page offers the step exactly when the server will take it. No amounts and no customer names: the
/// warehouse reads this too. Only the owner and the warehouse get the units that could replace the device.
/// </summary>
public static class WarrantyCases
{
    /// <summary>Whether an owner approved swapping the device of the claim <paramref name="claim"/> (an SQL expression).</summary>
    public static string Approved(string claim)=>$"EXISTS(SELECT 1 FROM warranty_events ae JOIN staff_profiles ap ON ap.user_id=ae.actor_id WHERE ae.claim_id={claim} AND ae.event='replace_approved' AND ap.role='owner')";

    static string Serial(string unit)=>$"(SELECT string_agg(ii.normalized_value,', ' ORDER BY ii.kind,ii.normalized_value) FROM inventory_identifiers ii WHERE ii.inventory_unit_id={unit})";

    /// <summary>One row per claim for <paramref name="role"/>; the read keeps the claim's own columns and its <c>variant_id</c>.</summary>
    public static string Query(string role)
    {
        // Units the warehouse may hand over, as process_warranty takes them: same version, new, in stock; the oldest
        // lot first, then by serial so the list reads like the shelf. A quantity item names its lots instead. Read only
        // while a swap can still happen.
        var candidates=role is "owner" or "warehouse_staff"?$"""
            ,CASE WHEN c.state='replace' THEN CASE WHEN v.tracking_mode='serialized' THEN COALESCE((SELECT jsonb_agg(x ORDER BY x.received_at,x.serial,x.id) FROM (
                SELECT un.id,{Serial("un.id")} serial,l.id lot_id,l.received_at,1 qty FROM inventory_units un JOIN inventory_lots l ON l.id=un.lot_id
                WHERE l.variant_id=i.variant_id AND un.condition_status='new' AND un.custody_status='available' ORDER BY l.received_at,serial,un.id LIMIT 30) x),'[]'::jsonb)
              ELSE COALESCE((SELECT jsonb_agg(x ORDER BY x.received_at,x.id) FROM (
                SELECT l.id,NULL::text serial,l.id lot_id,l.received_at,(l.qty_on_hand-l.qty_reserved)::int qty FROM inventory_lots l
                WHERE l.variant_id=i.variant_id AND l.qty_on_hand>l.qty_reserved ORDER BY l.received_at,l.id LIMIT 30) x),'[]'::jsonb) END
              ELSE '[]'::jsonb END candidates
            """:"";
        return $"""
            SELECT c.*,i.variant_id,i.order_id,o.order_no,o.customer_id,v.sku,v.tracking_mode,COALESCE(i.snapshot->>'name','') product_name,
              COALESCE(i.snapshot->'options',jsonb_build_object()) options,e.starts_on,e.ends_on,e.state entitlement_state,e.used,
              {Serial("e.inventory_unit_id")} serial,COALESCE(s.available,0)::int available,{Approved("c.id")} approved,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('event',we.event,'by',we.actor_id,'role',COALESCE(sp.role,CASE WHEN we.actor_id=o.customer_id THEN 'customer' ELSE '' END),
                  'at',we.created_at,'note',COALESCE(j.v->>'note',we.note),'unitId',j.v->>'replacementUnitId','lotId',j.v->>'replacementLotId',
                  'serial',(SELECT string_agg(ii.normalized_value,', ' ORDER BY ii.kind,ii.normalized_value) FROM inventory_identifiers ii WHERE ii.inventory_unit_id::text=j.v->>'replacementUnitId'))
                  ORDER BY we.created_at,we.id)
                FROM warranty_events we LEFT JOIN staff_profiles sp ON sp.user_id=we.actor_id
                LEFT JOIN LATERAL (SELECT CASE WHEN we.event='replace_approved' AND pg_input_is_valid(we.note,'jsonb') THEN we.note::jsonb END v) j ON TRUE
                WHERE we.claim_id=c.id),'[]'::jsonb) history,
              COALESCE((SELECT jsonb_agg(jsonb_build_object('id',m.id,'mime',m.mime,'byCustomer',m.owner_user_id=o.customer_id,'at',m.created_at) ORDER BY m.created_at)
                FROM warranty_evidence ev JOIN media_assets m ON m.id=ev.media_id WHERE ev.claim_id=c.id),'[]'::jsonb) evidence,
              (SELECT jsonb_build_object('at',r.created_at,'oldSerial',{Serial("r.old_unit_id")},'newSerial',{Serial("r.new_unit_id")},'oldLotId',r.old_lot_id,'newLotId',r.new_lot_id)
                FROM warranty_replacements r WHERE r.claim_id=c.id) replacement,
              cn.id credit_note_id,cn.credit_note_no{candidates}
            FROM warranty_claims c
            JOIN warranty_entitlements e ON e.id=c.entitlement_id
            JOIN order_item_unit_amounts u ON u.id=e.order_item_unit_amount_id
            JOIN order_items i ON i.id=u.order_item_id
            JOIN orders o ON o.id=i.order_id
            JOIN product_variants v ON v.id=i.variant_id
            LEFT JOIN variant_stock s ON s.variant_id=v.id
            LEFT JOIN LATERAL (SELECT x.id,x.credit_note_no FROM credit_notes x WHERE x.warranty_claim_id=c.id ORDER BY x.status='issued' DESC,x.issued_at DESC NULLS LAST LIMIT 1) cn ON TRUE
            """;
    }
}
