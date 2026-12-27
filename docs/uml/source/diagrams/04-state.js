chapter(4, 'State chart diagrams', 'State chart diagram', [
  'A state chart (state machine diagram in UML 2) shows the **life of one object**: the states it can be in and the events that move it to the next state.',
  'BotZone stores the state of every business object in the database, and a CHECK constraint lists the allowed values. The state names below are these stored values. An arrow is labelled `event [condition] / action`; the event is usually the name of the API command that triggers it.',
  'Refused changes return the error `STATE_CONFLICT`, so an object can never take a path that is not drawn here.'],
  () => stm({ name: 'Notation', gx: 120, gy: 30, margin: 16, nodes: { i: { type: 'start' }, a: { name: 'state', do: ['entry / action on entering'] }, b: { name: 'next state' }, e: { type: 'end' }, n: { type: 'note', name: 'dot = start, ring = end of the object’s life' } }, grid: { i: [0, 0], a: [1, 0], b: [2, 0], e: [3, 0], n: [1, 1] }, edges: ['i > a : created', 'a > b : event [condition] / action', 'b > e'] }));
const st = (title, uc, text, points, src, spec) => fig({ title, uc, text, points, src, max: 1.1, draw: () => stm({ name: title.replace(/ \(.*/, ''), ...spec }) });
const S0 = { type: 'start' }, E0 = { type: 'end' };

st('Order', ['UC-05', 'UC-06', 'UC-13'], 'The central state machine of the shop.',
  ['Only a _pending_ order can expire. The worker checks every 10 seconds.', 'Money that arrives late never revives an order. It waits in _reconciliation_ until it is refunded.', 'A handed-over order cannot be cancelled any more; problems are solved by a failed-delivery case or a return.', 'An order with a failed delivery stays _handed_off_ and is corrected by a credit note.'],
  '`orders.order_status`, `CommerceService.Place / Handle / Expire / Complete`',
  { gx: 118, gy: 78, nodes: { i: S0, building: { tint: 'grey', do: ['lines are being saved'] }, pending: { do: ['entry / reserve stock', 'entry / hold benefits'], tint: 'amber' }, confirmed: { do: ['entry / spend benefits'] }, handed_off: { do: ['entry / issue invoice', 'entry / create shipment'] }, completed: { tint: 'green' }, expired: { tint: 'grey', do: ['entry / release stock, benefits'] }, reconciliation: { tint: 'violet', do: ['entry / release stock, benefits'] }, cancelled: { tint: 'rose', do: ['entry / release stock', 'entry / restore points'] }, e1: E0, e2: E0 },
    grid: { i: [0, 0], building: [1, 0], pending: [2, 0], confirmed: [3, 0], handed_off: [4, 0], completed: [4, 1], e1: [4, 2], expired: [1, 1], reconciliation: [2, 1], cancelled: [2, 2], e2: [1, 2] },
    edges: ['i > building : place_order', 'building > pending : saved', 'pending > confirmed : confirm_order [COD or fully paid]', 'confirmed > handed_off : handoff', 'handed_off > completed : [delivered and receipts = total]', 'completed > e1', 'pending > expired : time over [no receipt]', 'pending > reconciliation : late payment, or time over [receipt exists]', 'expired > reconciliation : late payment', 'reconciliation > cancelled : cancel_order, or all money refunded', 'pending > cancelled : cancel_order', 'confirmed > cancelled : cancel_order', 'expired > cancelled : cancel_order', 'cancelled > e2'] });

st('Payment attempt', ['UC-06', 'UC-14'], 'One try to pay an order with one method and a fixed amount.',
  ['A failed attempt is final; the customer starts a new one.', 'A successful attempt always has a payment receipt.', 'An attempt for an expired order is recorded, but marked for reconciliation.'],
  '`payment_attempts.status`, `CommerceService.Payment`',
  { gx: 150, gy: 60, nodes: { i: S0, pending: { tint: 'amber', do: ['method and amount are fixed'] }, success: { tint: 'green', do: ['entry / write receipt'] }, failed: { tint: 'rose' }, cancelled: { tint: 'grey' }, expired: { tint: 'grey' }, reconciliation: { tint: 'violet', do: ['entry / write receipt'] }, e: E0 },
    grid: { i: [0, 2], pending: [1, 2], success: [2, 0], reconciliation: [2, 1], failed: [2, 2], cancelled: [2, 3], expired: [2, 4], e: [3, 2] },
    edges: ['i > pending : start_payment', 'pending > success : record_payment(success) [in time] @TR>L', 'pending > reconciliation : record_payment(success) [order expired] @RT>L', 'pending > failed : record_payment(failed) @R>L', 'pending > cancelled : record_payment(cancelled) @RB>L', 'pending > expired : record_payment(expired) @BR>L', 'success > e @R>T', 'reconciliation > e @R>TL', 'failed > e @R>L', 'cancelled > e @R>BL', 'expired > e @R>B'] });

st('Shipment', ['UC-13'], 'The parcel of one order, from the counter to the customer or back.',
  ['A failed delivery may be tried again.', 'A returned parcel is inspected by the warehouse or the Owner; then the Owner closes the case.', 'The states are entered by staff; there is no live link to a carrier.'],
  '`shipments.status`, `CommerceService.Shipment`, `InspectFailedShipment`, `CloseFailedShipment`',
  { gx: 140, gy: 84, nodes: { i: S0, handed_off: { do: ['entry / tracking number'] }, in_transit: {}, delivered: { tint: 'green', do: ['entry / start Care', 'entry / complete paid order'] }, failed: { tint: 'rose' }, returned: { tint: 'amber', do: ['inspect_failed_shipment /', 'goods to quarantine'] }, e1: E0, e2: E0 },
    grid: { i: [0, 0], handed_off: [1, 0], in_transit: [2, 0], delivered: [3, 0], e1: [4, 0], failed: [2, 1], returned: [3, 1], e2: [4, 1] },
    edges: ['i > handed_off : handoff', 'handed_off > in_transit : shipment_event', 'in_transit > delivered : shipment_event', 'handed_off > failed : shipment_event', 'in_transit > failed : not delivered @B>T', 'failed > in_transit : try again @R>B', 'failed > returned : sent back', 'delivered > e1', 'returned > e2 : finalize_failed_delivery [inspected] / credit note'] });

st('Invoice and credit note', ['UC-13', 'UC-15', 'UC-17'], 'Two documents with almost the same short life. Once issued, neither can be changed.',
  ['A database trigger refuses changes of an issued invoice.', 'A correction is a new credit note that refers to the invoice.', 'The draft invoice exists in the API (`create_invoice_draft`), but the Windows application has no button for it; normally the invoice is issued directly at handover.'],
  '`invoices.status`, `credit_notes.status`, `CommerceService.Invoice`, `AfterSalesService.Credit`',
  { gx: 170, gy: 70, nodes: { i: S0, draft: { tint: 'grey', name: 'Invoice: draft' }, issued: { tint: 'green', name: 'Invoice: issued', do: ['entry / number BZ-HD-…', 'content is frozen'] }, e: E0, j: S0, cd: { name: 'Credit note: draft', tint: 'grey' }, ci: { name: 'Credit note: issued', tint: 'green', do: ['entry / number CN-…', 'content is frozen'] }, f: E0 },
    grid: { i: [0, 0], draft: [1, 0], issued: [2, 0], e: [3, 0], j: [0, 1], cd: [1, 1], ci: [2, 1], f: [3, 1] },
    edges: ['i > draft : create_invoice_draft', 'draft > issued : handoff', 'i > issued : handoff [no draft] @T>T', 'issued > e : kept forever', 'j > cd : return, Care or failed delivery approved', 'cd > ci : amounts written', 'ci > f : kept forever'] });

st('Purchase order', ['UC-11'], 'A purchase order needs an approval and then collects one or more receipts.',
  ['Goods can only be received after the approval.', '`part_received` repeats itself until the last line is complete.', 'The database also knows the value _cancelled_, but no command uses it yet. It is therefore not drawn.'],
  '`purchase_orders.status`, `InventoryService`',
  { gx: 150, gy: 80, nodes: { i: S0, draft: { tint: 'grey' }, approved: {}, part_received: { tint: 'amber', do: ['stock of received lines', 'can be sold'] }, received: { tint: 'green' }, e: E0 },
    grid: { i: [0, 0], draft: [1, 0], approved: [2, 0], received: [3, 0], e: [4, 0], part_received: [2.5, 1] },
    edges: ['i > draft : create_purchase', 'draft > approved : approve_purchase [Owner]', 'approved > received : receive_goods [all lines complete]', 'approved > part_received : receive_goods [some missing] @B>L', 'part_received > part_received : receive_goods [still missing] @RB>', 'part_received > received : receive_goods [complete] @RT>B', 'received > e'] });

st('Stock adjustment', ['UC-12'], 'A counted difference waits for a decision by a second person.',
  ['The Owner who decides can never be the requester (`SEPARATION_OF_DUTIES`).', 'Nothing happens to the stock before the state _approved_.'],
  '`stock_adjustments.status`, `InventoryService.ApproveAdjustment`',
  { gx: 170, gy: 60, nodes: { i: S0, requested: { tint: 'amber', do: ['stock unchanged'] }, approved: { tint: 'green', do: ['entry / correct lot and devices', 'entry / write stock movement'] }, rejected: { tint: 'rose', do: ['stock unchanged'] }, e: E0 },
    grid: { i: [0, .5], requested: [1, .5], approved: [2, 0], rejected: [2, 1], e: [3, .5] },
    edges: ['i > requested : request_stock_adjustment', 'requested > approved : approve [other person, stock sufficient] @TR>L', 'requested > rejected : reject [other person] @BR>L', 'approved > e @R>T', 'rejected > e @R>B'] });

st('Inventory unit (single device)', ['UC-11', 'UC-12', 'UC-13', 'UC-17', 'UC-18'], 'Where a device with its own serial number is, from receipt to sale and possibly back.',
  ['Only _available_ devices can be sold.', 'Nothing returns from quarantine to stock without a decision.', 'Each change is also written to the stock movements.', 'The condition (new, opened, used, faulty) is a separate attribute.'],
  '`inventory_units.custody_status`, `CommerceService.Reserve / Release / Handoff`, `AfterSalesService`',
  { gx: 150, gy: 92, nodes: { i: S0, available: { tint: 'green' }, reserved: { tint: 'amber' }, shipped: { do: ['device is with the customer'] }, quarantine: { tint: 'rose', do: ['not for sale'] }, service: { tint: 'violet', do: ['in Care repair'] } },
    grid: { i: [0, 0], available: [1, 0], reserved: [2, 0], shipped: [3, 0], quarantine: [1, 1], service: [3, 1] },
    edges: ['i > available : receive_goods', 'available > reserved : place_order @R>L', 'reserved > available : order cancelled or expired @B>BR', 'reserved > shipped : handoff', 'available > shipped : Care replacement @T>T', 'available > quarantine : adjustment −1 @BL>TL', 'quarantine > available : restock [new], adjustment +1 @T>B', 'shipped > quarantine : return, trade-in or failed parcel received @B>R', 'quarantine > shipped : refused goods sent back @RB>BL', 'shipped > service : Care: receive @B>T', 'service > shipped : Care: close @R>R', 'service > quarantine : replaced [faulty] @B>B'] });

st('Return request', ['UC-09', 'UC-17'], 'The return passes from Order Staff to the warehouse to the Owner.',
  ['The first _rejected_ at intake needs no goods; after an inspection the goods are sent back once.', 'If there is nothing to refund, the case closes right after the approval.', 'Allowed reasons: defective or wrong item, within 14 days after delivery.'],
  '`return_requests.state`, `AfterSalesService`',
  { gx: 128, gy: 84, nodes: { i: S0, requested: { tint: 'amber' }, approved: { do: ['customer sends goods'] }, received: { do: ['entry / goods to quarantine'] }, inspected: { do: ['waits for the Owner'] }, credited: { tint: 'violet', do: ['entry / credit note', 'entry / restore points'] }, closed: { tint: 'green' }, rejected: { tint: 'rose', do: ['resolve_return / send goods back', '[goods arrived, only once]'] }, e1: E0, e2: E0 },
    grid: { i: [0, 0], requested: [1, 0], approved: [2, 0], received: [3, 0], inspected: [3, 1], credited: [2, 1], closed: [1, 1], e1: [0, 1], rejected: [2, 2], e2: [1, 2] },
    edges: ['i > requested : request_return', 'requested > approved : approve_return_intake(yes)', 'requested > rejected : approve_return_intake(no) @B>L', 'approved > received : receive_return', 'received > inspected : inspect_return(eligible)', 'approved > inspected : inspect_return [parcel not recorded before] @B>T', 'received > rejected : inspect_return(not eligible) @R>R', 'inspected > credited : approve_return', 'credited > closed : execute_refund, or nothing to refund', 'closed > e1', 'rejected > e2'] });

st('Trade-in request', ['UC-09', 'UC-18'], 'The state of the request is calculated from its devices and parcels after every step.',
  ['A quote is valid for at most 30 days. After that staff contact the customer and quote again.', '_exception_ stands for a lost or damaged parcel. When the parcel is corrected, the Owner ends the exception and the state is calculated again, here shown as the usual _requested_.', 'The request is _completed_ when at least one device was bought and no device is open, _returned_ when all devices went back.'],
  '`trade_in_requests.state`, `AfterSalesService.RefreshTradeState`',
  { gx: 128, gy: 84, nodes: { i: S0, requested: { tint: 'amber' }, received: {}, inspected: {}, quoted: { do: ['customer decides per device'] }, contact_pending: { tint: 'grey' }, completed: { tint: 'green', do: ['entry / store credit'] }, returned: { tint: 'rose' }, exception: { tint: 'violet', do: ['parcel lost or damaged'] }, e1: E0 },
    grid: { i: [0, 0], requested: [1, 0], received: [2, 0], inspected: [3, 0], quoted: [3, 1], contact_pending: [2, 1], completed: [3, 2], returned: [2, 2], exception: [1, 1], e1: [1, 2] },
    edges: ['i > requested : request_trade_in', 'requested > received : receive_trade_in', 'received > inspected : inspect_trade_in', 'inspected > quoted : quote_trade_in', 'quoted > contact_pending : quote expired @TL>TR', 'contact_pending > quoted : quote_trade_in (new version) @R>L', 'quoted > completed : finalize_trade_in [accepted]', 'quoted > returned : return_trade_in or parcel delivered [all rejected] @B>R', 'requested > exception : trade_in_shipment (exception) @B>T', 'exception > requested : resolve_trade_in_exception @L>L', 'quoted > exception : return parcel lost @BL>B', 'completed > e1 @B>B', 'returned > e1'] });

st('Trade-in item (device)', ['UC-09', 'UC-18'], 'Each device in a request is quoted and decided on its own.',
  ['A new quote moves an accepted or rejected device back to _quoted_: the customer has to decide again.', 'Only accepted devices bring store credit.'],
  '`trade_in_items.state`, `AfterSalesTradeIn.cs`',
  { gx: 140, gy: 74, nodes: { i: S0, requested: { tint: 'amber' }, received: {}, inspected: { do: ['grade, tests, activation lock'] }, quoted: {}, accepted: { tint: 'green' }, rejected: { tint: 'rose' }, completed: { tint: 'green', do: ['entry / add store credit'] }, returned: { tint: 'grey', do: ['device handed back'] }, e: E0 },
    grid: { i: [0, 0], requested: [1, 0], received: [2, 0], inspected: [3, 0], quoted: [3, 1.5], accepted: [2, 1], rejected: [2, 2], completed: [1, 1], returned: [1, 2], e: [0, 1.5] },
    edges: ['i > requested : request_trade_in', 'requested > received : receive_trade_in', 'received > inspected : inspect_trade_in', 'inspected > quoted : quote_trade_in', 'quoted > accepted : decide(accept) @TL>R', 'quoted > rejected : decide(reject) @BL>R', 'accepted > quoted : new quote @T>T', 'rejected > quoted : new quote @B>B', 'accepted > completed : finalize_trade_in', 'rejected > returned : return_trade_in', 'completed > e @L>T', 'returned > e @L>B'] });

st('Warranty claim (BotZone Care)', ['UC-09', 'UC-18'], 'A claim can end in five ways: repaired, replaced, refunded, or rejected before or after the inspection.',
  ['Accidental and liquid damage is rejected when the claim is made.', 'A refund is only possible if no device of the same SKU is in stock.', 'Order Staff close the claim when the customer has the device or the money.'],
  '`warranty_claims.state`, `AfterSalesService.ProcessWarranty`',
  { gx: 120, gy: 84, nodes: { i: S0, requested: { tint: 'amber' }, received: { do: ['device in service'] }, inspected: {}, repairing: {}, repaired: { tint: 'green' }, replace: { tint: 'amber', do: ['waits for the Owner'] }, replaced: { tint: 'green' }, refund: { tint: 'violet', do: ['entry / credit note'] }, refunded: { tint: 'green' }, rejected: { tint: 'rose' }, closed: { tint: 'grey' }, e: E0 },
    grid: { i: [0, 0], requested: [1, 0], received: [2, 0], inspected: [3, 0], repairing: [4, 0], repaired: [4, 1], replace: [3, 1], replaced: [3, 2], refund: [2, 1], refunded: [2, 2], rejected: [1, 1], closed: [2, 3], e: [3, 3] },
    edges: ['i > requested : request_warranty [hardware]', 'i > rejected : [accident or liquid] @B>L', 'requested > received : receive', 'received > inspected : inspect', 'received > rejected : reject @B>R', 'inspected > repairing : repair', 'repairing > repaired : repaired', 'inspected > replace : unrepairable', 'repairing > replace : unrepairable @BL>R', 'replace > replaced : approve_replace, then replace', 'replace > refund : refund [no stock]', 'refund > refunded : execute_refund', 'repaired > closed : close @B>R', 'replaced > closed : close @B>T', 'refunded > closed : close', 'rejected > closed : close @B>L', 'closed > e'] });

st('Care entitlement', ['UC-05', 'UC-13', 'UC-18'], 'The Care contract that was sold together with one device.',
  ['The entitlement starts on the day the standard warranty ends and lasts 12 months.', 'The attribute `used` turns true when the first repair starts. From then on a return no longer refunds the Care fee.', 'After the end date the entitlement stays _active_ in the table; claims are refused by the date check. The value _expired_ exists in the database but is never set.'],
  '`warranty_entitlements.state`, `CommerceService.Entitlements`',
  { gx: 160, gy: 80, nodes: { i: S0, pending: { tint: 'amber', do: ['device not delivered yet'] }, active: { tint: 'green', do: ['start = end of warranty', 'end = start + 12 months', 'replace / take over new device'] }, refunded: { tint: 'violet' }, cancelled: { tint: 'rose' }, e: E0 },
    grid: { i: [0, 0], pending: [1, 0], active: [2, 0], refunded: [3, 0], cancelled: [2, 1], e: [3, 1] },
    edges: ['i > pending : handoff', 'pending > active : parcel delivered', 'active > refunded : device returned [not used], or refund instead of replacement', 'pending > cancelled : failed delivery closed @B>L', 'active > cancelled : device returned [used]', 'refunded > e', 'cancelled > e'] });

st('Product on the storefront', ['UC-10', 'UC-02'], 'Two independent regions decide together whether customers can see a product.',
  ['The Owner controls the left region, Content Staff the right one, separately for Vietnamese and English.', 'A product is visible when it is _active_ **and** the text of the chosen language is _published_ **and** its category is active.', 'The Owner may choose any status at any time; the drawn arrows are the usual path.'],
  '`products.business_status` (`update_product_status`), `product_translations.content_status` (`update_translation`)',
  { gx: 96, gy: 60, lw: 104, nodes: { i: S0, draft: { tint: 'grey' }, active: { tint: 'green' }, discontinued: { tint: 'amber', name: 'discontinued' }, archived: { tint: 'rose' }, j: S0, td: { name: 'draft', tint: 'grey' }, tp: { name: 'published', tint: 'green' } },
    groups: { A: { name: 'Region 1: business status (Owner)', of: ['i', 'draft', 'active', 'discontinued', 'archived'], dash: 1, fill: '#fbfcfe', tint: 'grey', pad: 22, top: 40 }, B: { name: 'Region 2: text per language (Content Staff)', of: ['j', 'td', 'tp'], dash: 1, fill: '#fbfcfe', tint: 'grey', pad: 34, top: 40 } },
    grid: { i: [0, 0], draft: [1, 0], active: [2, 0], discontinued: [2, 1], archived: [1, 1], j: [4, 0], td: [5, 0], tp: [5, 1] },
    edges: ['i > draft : create_product', 'draft > active : on sale', 'active > discontinued : no longer sold @B>T', 'discontinued > active : back on sale @R>R', 'discontinued > archived : hide', 'draft > archived : drop', 'j > td : create_product', 'td > tp : publish text @B>T', 'tp > td : back to draft @R>R'] });

st('Home page draft and preview', ['UC-21'], 'The draft is edited for ever; each publication freezes a copy of it. The preview grant lives for ten minutes.',
  ['`save_landing` and `publish_landing` compare the revision number and refuse an outdated one.', 'Restoring takes an old version, checks it and publishes it as a new version.', 'A preview can be revoked at any time.'],
  '`landing_drafts`, `landing_versions`, `landing_publications`, `landing_preview_grants`',
  { gx: 150, gy: 76, nodes: { i: S0, draft: { name: 'Draft (revision n)', do: ['save_landing / n = n + 1'], tint: 'amber' }, live: { name: 'Version live', tint: 'green', do: ['shown to all visitors'] }, old: { name: 'Older version', tint: 'grey', do: ['kept in the history'] }, j: S0, issued: { name: 'Preview issued', do: ['one-time code'] }, open: { name: 'Preview open', tint: 'violet', do: ['browser holds a cookie'] }, gone: { name: 'Preview ended', tint: 'rose' }, e: E0 },
    grid: { i: [0, 0], draft: [1, 0], live: [2, 0], old: [3, 0], j: [0, 1], issued: [1, 1], open: [2, 1], gone: [3, 1], e: [4, 1] },
    edges: ['i > draft : first edit', 'draft > live : publish_landing / copy as new version', 'live > old : newer version published @R>L', 'old > live : restore_landing / as new version @T>T', 'j > issued : preview_landing', 'issued > open : redeem code', 'open > gone : 10 minutes over, or revoked', 'issued > gone : 10 minutes over, or revoked @B>B', 'gone > e'] });

st('Voucher use and held benefits', ['UC-05', 'UC-13', 'UC-16'], 'What an order takes from the customer’s benefits is first held and only later spent.',
  ['The same pattern holds for vouchers (`promotion_redemptions`), points and store credit (`benefit_holds`) and stock (`inventory_reservations`).', 'A released voucher use can be used again and no longer counts towards the limits.'],
  '`CommerceService.Reserve / Consume / Release`',
  { gx: 160, gy: 66, nodes: { i: S0, reserved: { name: 'reserved / active', tint: 'amber', do: ['counts towards the limits'] }, consumed: { tint: 'green' }, released: { tint: 'grey' }, e: E0 },
    grid: { i: [0, .5], reserved: [1, .5], consumed: [2, 0], released: [2, 1], e: [3, .5] },
    edges: ['i > reserved : place_order', 'reserved > consumed : payment received or order confirmed @TR>L', 'reserved > released : order cancelled, expired or paid too late @BR>L', 'consumed > e @R>T', 'released > e @R>B'] });

st('Outbox event', ['UC-01', 'UC-05'], 'Mails and notifications are jobs with a lease, so none is lost when the mail server or the API stops.',
  ['If the API stops while an event is _processing_, the lease ends after 2 minutes and the job is taken again.', 'Waiting time after a failure: 30 s, 60 s, 120 s, 240 s.', 'Failed events stay in the table so that they can be examined.'],
  '`outbox_events.status`, `LocalWorker`',
  { gx: 170, gy: 86, nodes: { i: S0, pending: { tint: 'amber', do: ['waits for next_attempt_at'] }, processing: { do: ['entry / attempts + 1', 'lease 2 minutes'] }, completed: { tint: 'green' }, failed: { tint: 'rose' }, e1: E0, e2: E0 },
    grid: { i: [0, 0], pending: [1, 0], processing: [2, 0], completed: [3, 0], failed: [2, 1], e1: [4, 0], e2: [3, 1] },
    edges: ['i > pending : saved together with the business change', 'pending > processing : worker takes it', 'processing > pending : error [attempts < 5] / wait longer @B>B', 'processing > completed : sent', 'processing > failed : error [5th attempt]', 'processing > processing : lease over [attempts < 5] @RT>', 'completed > e1', 'failed > e2'] });

st('User account and session', ['UC-01', 'UC-22'], 'The account and its sessions are separate objects. Locking an account and ending a session are different things.',
  ['A lock ends by itself after 15 minutes.', 'A session is never extended; after 8 hours the user signs in again.', 'Changing the password, a role change or switching off the account ends all sessions.'],
  '`user.lockout_end`, `staff_profiles.active`, `auth_sessions`',
  { gx: 128, gy: 72, nodes: { i: S0, un: { name: 'Active, email not verified', tint: 'amber' }, ok: { name: 'Active, email verified', tint: 'green' }, lock: { name: 'Locked', tint: 'rose', do: ['for 15 minutes'] }, off: { name: 'Staff account off', tint: 'grey' }, j: S0, se: { name: 'Session active', tint: 'green', do: ['checked on every request'] }, rv: { name: 'Session revoked', tint: 'rose' }, ex: { name: 'Session expired', tint: 'grey' }, e: E0 },
    grid: { i: [0, 0], un: [1, 0], ok: [2, 0], lock: [2, 1], off: [3, 0], j: [0, 2], se: [1, 2], rv: [2, 2], ex: [2, 3], e: [3, 2] },
    edges: ['i > un : register', 'un > ok : verify-email', 'un > lock : 5 wrong passwords @B>L', 'ok > lock : 5 wrong passwords @B>T', 'lock > ok : 15 minutes over @R>RB', 'ok > off : update_staff(active = no) @R>L', 'off > ok : update_staff(active = yes) @T>T', 'j > se : login', 'se > rv : logout, password or role changed', 'se > ex : 8 hours over @B>L', 'rv > e', 'ex > e @R>B'] });
