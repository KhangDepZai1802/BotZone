namespace BotZone.Infrastructure.Services;

/// <summary>
/// What may still go back to a customer, worked out the way <c>execute_refund</c> pays it. A case is an issued credit
/// note, or an order cancelled, expired or paid too late that has receipts and no issued invoice. The read and the
/// command build their sums from the same SQL, so the amount the admin shows is the amount the command refunds.
/// </summary>
public static class RefundCases
{
    /// <summary>What one tender allocation can still give back: what it took, less what refunds that did not fail returned.</summary>
    static string Remaining(string a)=>$"({a}.amount_vnd-COALESCE((SELECT sum(ra.amount_vnd) FROM refund_allocations ra JOIN refunds rf ON rf.id=ra.refund_id WHERE ra.payment_receipt_id={a}.receipt_id AND ra.order_item_unit_amount_id={a}.order_item_unit_amount_id AND rf.status<>'failed'),0))";

    /// <summary>Whether an allocation paid for a unit of the credit note; without a credit note every allocation of the order counts.</summary>
    static string Covers(string a,string creditNote)=>$"({creditNote} IS NULL OR EXISTS(SELECT 1 FROM credit_note_item_units cu JOIN credit_note_items ci ON ci.id=cu.credit_note_item_id WHERE ci.credit_note_id={creditNote} AND cu.order_item_unit_amount_id={a}.order_item_unit_amount_id))";

    /// <summary>The allocations <c>execute_refund</c> draws on: $1 the order, $2 the credit note or null.</summary>
    public static readonly string Funds=$"SELECT a.receipt_id,a.order_item_unit_amount_id,r.tender_kind,{Remaining("a")} remaining FROM order_tender_allocations a JOIN payment_receipts r ON r.id=a.receipt_id WHERE r.order_id=$1 AND {Covers("a","$2::uuid")} ORDER BY a.order_item_unit_amount_id,a.receipt_id";

    /// <summary>
    /// One row per case, for the owner and order staff. <c>remaining_vnd</c> is what the next refund will pay, split into
    /// store credit (<c>remaining_credit_vnd</c>) and simulated money. <c>refunds</c> lists every try, failed ones
    /// included, with who made it and when; a failed refund has no completion time, so its time is that of its command.
    /// <c>no_refund</c> is the owner's confirmation that closed a case with nothing to refund (D14).
    /// </summary>
    public static readonly string Query=$"""
        WITH tried AS MATERIALIZED (
          -- The audit log has no index on its action, so each part of it is read once here, not once per case.
          SELECT correlation_id,min(occurred_at) at FROM audit_events WHERE action='execute_refund' GROUP BY correlation_id
        ), confirmed AS MATERIALIZED (
          SELECT e.after_data->>'closedReturnId' return_id,e.after_data->>'closedClaimId' claim_id,
            jsonb_build_object('by',e.actor_user_id,'byName',eu.name,'at',e.occurred_at) mark,e.occurred_at
          FROM audit_events e LEFT JOIN "user" eu ON eu.id=e.actor_user_id
          WHERE e.action='execute_refund' AND e.entity_type='command' AND e.after_data->>'status'='no_payment_to_refund'
            AND (e.after_data->>'closedReturnId' IS NOT NULL OR e.after_data->>'closedClaimId' IS NOT NULL)
        )
        SELECT c.id,c.kind,c.credit_note_id,c.credit_note_no,c.order_id,o.order_no,o.order_status,o.payment_method,o.customer_id,
          COALESCE(cp.display_name,'') customer_name,c.credit_vnd,c.opened_at,c.reason,c.invoice_id,c.approved_by,ab.name approved_by_name,
          c.return_request_id,c.warranty_claim_id,c.shipment_id,rr.state return_state,rr.reason return_reason,wc.state claim_state,
          COALESCE(f.paid,0)::bigint paid_vnd,COALESCE(f.remaining,0)::bigint remaining_vnd,COALESCE(f.remaining_credit,0)::bigint remaining_credit_vnd,
          COALESCE(rf.refunded,0)::bigint refunded_vnd,COALESCE(rf.failed,0)::int failed_count,COALESCE(rf.list,'[]'::jsonb) refunds,
          (SELECT k.mark FROM confirmed k WHERE k.return_id=c.return_request_id::text OR k.claim_id=c.warranty_claim_id::text
            ORDER BY k.occurred_at DESC LIMIT 1) no_refund
        FROM (
          SELECT cn.id::text id,'credit_note'::text kind,cn.id credit_note_id,cn.credit_note_no,cn.order_id,cn.total_vnd credit_vnd,cn.issued_at opened_at,cn.reason,
            cn.invoice_id,cn.approved_by_user_id approved_by,cn.return_request_id,cn.warranty_claim_id,cn.shipment_id
          FROM credit_notes cn WHERE cn.status='issued'
          UNION ALL
          SELECT 'order:'||o0.id::text,'order',NULL::uuid,NULL::text,o0.id,NULL::bigint,(SELECT max(pr.received_at) FROM payment_receipts pr WHERE pr.order_id=o0.id),NULL::text,
            NULL::uuid,NULL::text,NULL::uuid,NULL::uuid,NULL::uuid
          FROM orders o0 WHERE o0.order_status IN('cancelled','expired','reconciliation') AND EXISTS(SELECT 1 FROM payment_receipts pr WHERE pr.order_id=o0.id)
            AND NOT EXISTS(SELECT 1 FROM invoices i WHERE i.order_id=o0.id AND i.lifecycle='issued')
        ) c
        JOIN orders o ON o.id=c.order_id
        LEFT JOIN customer_profiles cp ON cp.user_id=o.customer_id
        LEFT JOIN "user" ab ON ab.id=c.approved_by
        LEFT JOIN return_requests rr ON rr.id=c.return_request_id
        LEFT JOIN warranty_claims wc ON wc.id=c.warranty_claim_id
        LEFT JOIN LATERAL (
          SELECT sum(x.amount_vnd) paid,sum(GREATEST(x.owed,0)) remaining,sum(GREATEST(x.owed,0)) FILTER(WHERE x.tender_kind='store_credit') remaining_credit
          FROM (SELECT a.amount_vnd,r.tender_kind,{Remaining("a")} owed FROM order_tender_allocations a JOIN payment_receipts r ON r.id=a.receipt_id
                WHERE r.order_id=c.order_id AND {Covers("a","c.credit_note_id")}) x
        ) f ON TRUE
        LEFT JOIN LATERAL (
          SELECT sum(r.amount_vnd) FILTER(WHERE r.status='completed') refunded,count(*) FILTER(WHERE r.status='failed') failed,
            jsonb_agg(jsonb_build_object('id',r.id,'status',r.status,'amountVnd',r.amount_vnd::text,'by',r.approved_by,'byName',u.name,'at',COALESCE(r.completed_at,ae.at),
              'creditVnd',(SELECT COALESCE(sum(ra.amount_vnd),0)::text FROM refund_allocations ra JOIN payment_receipts p ON p.id=ra.payment_receipt_id WHERE ra.refund_id=r.id AND p.tender_kind='store_credit'))
              ORDER BY COALESCE(r.completed_at,ae.at),r.id) list
          FROM refunds r LEFT JOIN "user" u ON u.id=r.approved_by
          LEFT JOIN tried ae ON ae.correlation_id=r.idempotency_key
          WHERE r.order_id=c.order_id AND r.credit_note_id IS NOT DISTINCT FROM c.credit_note_id
        ) rf ON TRUE
        """;
}
