chapter(3, 'Collaboration diagrams', 'Collaboration diagram', [
  'A collaboration diagram (called **communication diagram** since UML 2) shows the same kind of interaction as a sequence diagram, but puts the **links between the objects** first. The order of the messages is given by their numbers: 1.2.1 is the first message sent while 1.2 is carried out.',
  'This chapter shows the ten flows in which the most objects work together. The objects are instances of the real classes, for example `:CommerceService` or `:InventoryUnit`.'],
  () => communication({ name: 'Notation', scale: [230, 96], nodes: ['a|a|Actor|0|0', 'b|b|:Screen|1|0', 'c|c|:Service|2.1|0', 'e|e|:Entity|3.2|0'], msgs: `a>b : 1 action
b>c : 1.1 call(arguments)
c>c : 1.1.1 own work
c>e : 1.1.2 read or change
c-->b : 1.2 result` }));
const cm = (title, uc, text, points, src, nodes, msgs, o = {}) => fig({ title, uc, text, points, src, max: 1.06, draw: () => communication({ name: title, nodes, msgs, ...o }) });

cm('Sign in', ['UC-01'], 'Objects that take part when a customer or staff member signs in.',
  ['`CustomerAuthentication` decides, `UserManager` (ASP.NET Core Identity) checks the password and counts failures.', 'The session is an own object, so it can be ended from the server.', 'The staff profile gives the role; without one the actor is a customer.'],
  '`CustomerAuthentication.Login`',
  ['u|a|Customer / Staff|0|1', 'p|b|:SignInPage|1|1', 'c|c|:Customer-\\nAuthentication|2.15|1', 'm|c|:UserManager|2.15|0', 'us|e|:User|3.4|0', 's|e|:StaffProfile|3.4|1', 'a|e|:AuthSession|2.15|2'], `
u>p : 1 submit(email, password)
p>c : 1.1 login(email, password, clientType)
c>m : 1.1.1 find user, check lockout and password
m>us : 1.1.2 read hash, failed count
c>s : 1.1.3 read role and active
c>m : 1.1.4 reset failed count
c>a : 1.1.5 create, expires in 8 h
c-->p : 1.2 cookie + actor
p-->u : 1.3 start page`, { scale: [230, 180] });

cm('Place order', ['UC-05'], 'Placing an order touches many kinds of objects in one transaction.',
  ['`CommerceService` is the only object that knows prices, stock and benefits at the same time.', 'Reservation and holds are separate objects, so that they can be released when the order expires.', 'If one message fails, all changes are undone.'],
  '`CommerceService.Place`, `Build`, `Reserve`',
  ['u|a|Customer|0|1', 'p|b|:CheckoutPage|1|1', 'k|c|:CommandService|1.9|0', 'c|c|:CommerceService|2.6|1.15', 'v|e|:ProductVariant|2.9|0', 'pp|c|:PromotionPricing|4.1|0.3', 'o|e|:Order|4.1|1.15', 'i|e|:InventoryUnit|4.1|2', 'r|e|:PromotionRedemption|2.9|2.35', 'h|e|:BenefitHold|1.6|2.2', 'ca|e|:Cart|0.7|2'], `
u>p : 1 confirm order
p>k : 1.1 place_order(input, quoteHash, key)
k>c : 1.2 Place(actor, input, key)
c>v : 1.2.1 read price and stock
c>pp : 1.2.2 running promotions
c>o : 1.2.3 [quoteHash unchanged] create, pending
c>i : 1.2.4 reserve, oldest first
c>r : 1.2.5 reserve voucher use
c>h : 1.2.6 hold points and credit
c>ca : 1.2.7 clear
k-->p : 1.3 order number`, { scale: [212, 182] });

cm('Confirm order', ['UC-13'], 'The confirmation checks the money and turns the held benefits into used ones.',
  ['For cash on delivery the receipt check is skipped.', 'After the confirmation the voucher, the points and the store credit are spent.', 'The person who confirms becomes responsible for the order.'],
  '`CommerceService.Handle("confirm_order")`, `Consume`',
  ['u|a|Order Staff|0|1', 'p|b|:OrderDetailForm|1|1', 'k|c|:CommandService|2.1|1', 'c|c|:CommerceService|3.3|1', 'o|e|:Order|3.3|0', 'r|e|:PaymentReceipt|4.4|0.3', 'h|e|:BenefitHold|4.4|1.4', 'l|e|:LoyaltyEntry|4.1|2.1', 's|e|:StoreCreditEntry|3|2.1', 'a|e|:AuditEvent|2.1|2'], `
u>p : 1 press "Confirm"
p>k : 1.1 confirm_order(orderId)
k>c : 1.2 Handle(command)
c>o : 1.2.1 lock, check pending and not expired
c>r : 1.2.2 sum of receipts
c>h : 1.2.3 consume
c>l : 1.2.4 redeem points
c>s : 1.2.5 spend credit
c>o : 1.2.6 status = confirmed
k>a : 1.3 write event
k-->p : 1.4 confirmed`, { scale: [212, 172] });

cm('Hand over to carrier', ['UC-13', 'UC-15'], 'The moment when goods, invoice and parcel leave the shop together.',
  ['The devices that were reserved at order time are the ones that ship.', 'The invoice copies names, prices and serial numbers, so later changes in the catalogue do not touch it.', 'A Care entitlement is created as _pending_ and becomes active after delivery.'],
  '`CommerceService.Handoff`, `Invoice`, `Entitlements`',
  ['u|a|Warehouse Staff|0|1', 'p|b|:OrdersView|1|1', 'c|c|:CommerceService|2.3|1', 'o|e|:Order|2.3|0', 'a|e|:InventoryAllocation|3.6|0.1', 'i|e|:InventoryUnit|3.9|0.8', 'm|e|:StockMovement|3.9|1.5', 'v|e|:Invoice|3.3|2.1', 's|e|:Shipment|2.1|2.1', 'w|e|:Warranty-\\nEntitlement|0.9|2'], `
u>p : 1 press "Hand over"
p>c : 1.1 handoff(orderId)
c>o : 1.1.1 lock, must be confirmed
c>a : 1.1.2 state = shipped
c>i : 1.1.3 custody = shipped
c>m : 1.1.4 write "ship"
c>v : 1.1.5 issue BZ-HD-…
c>s : 1.1.6 create, handed_off
c>w : 1.1.7 create, pending
c>o : 1.1.8 status = handed_off
c-->p : 1.2 invoice and tracking no.`, { scale: [225, 177] });

cm('Record payment', ['UC-06', 'UC-14'], 'One attempt leads to at most one receipt; the receipt is divided over the order lines.',
  ['The same objects serve MoMo, Visa, bank transfer and cash on delivery.', 'An attempt that is already closed cannot be recorded again.', 'If the goods are delivered and the order is fully paid, it is completed at once.'],
  '`CommerceService.Payment`, `Receipt`, `Complete`',
  ['u|a|Order Staff /\\nCustomer|0|1', 'p|b|:PaymentsView /\\n:OrderPayment|1.05|1', 'c|c|:CommerceService|2.4|1', 'a|e|:PaymentAttempt|2.4|0', 'e|e|:PaymentEvent|3.7|0.2', 'r|e|:PaymentReceipt|3.8|1', 't|e|:OrderTender-\\nAllocation|3.7|1.9', 'o|e|:Order|2.4|2'], `
u>p : 1 confirm payment
p>c : 1.1 start_payment(orderId)
c>a : 1.1.1 create, pending
p>c : 1.2 record_payment(attemptId, amount)
c>a : 1.2.1 lock, check amount
c>e : 1.2.2 write outcome
c>a : 1.2.3 status = success
c>r : 1.2.4 create
c>t : 1.2.5 divide over lines
c>o : 1.2.6 Complete() if delivered
c-->p : 1.3 result`, { scale: [225, 177] });

cm('Receive goods', ['UC-11'], 'A goods receipt creates the stock objects that all later steps work with.',
  ['A lot keeps the unit cost of its purchase line.', 'A device (inventory unit) exists only for serialized products and has up to two IMEIs and one serial number.', 'Every change in quantity leaves a stock movement.'],
  '`InventoryService.ReceiveGoods`',
  ['u|a|Warehouse Staff|0|1', 'p|b|:PurchaseReceiveForm|1.1|1', 'c|c|:InventoryService|2.5|1', 'o|e|:PurchaseOrder|2.5|0', 'g|e|:GoodsReceipt|3.7|0.1', 'l|e|:InventoryLot|3.9|0.8', 'i|e|:InventoryUnit|3.9|1.5', 'd|e|:InventoryIdentifier|3.3|2.1', 'm|e|:StockMovement|2|2.1'], `
u>p : 1 enter quantities, scan IMEI
p>c : 1.1 receive_goods(purchaseId, lines)
c>o : 1.1.1 lock, must be approved, check rest
c>g : 1.1.2 create GR-… with lines
c>l : 1.1.3 create with unit cost
c>i : 1.1.4 create, available
c>d : 1.1.5 add serial and IMEI
c>m : 1.1.6 write "receive"
c>o : 1.1.7 received or part_received
c-->p : 1.2 receipt number`, { scale: [225, 177] });

cm('Approve return and refund', ['UC-17'], 'From an inspected return to money back at its original source.',
  ['The credit note corrects the invoice, which itself never changes.', 'The refund looks up how the order was paid and uses the same way back.', 'Restocking is only possible for devices in new condition.'],
  '`AfterSalesService.ApproveReturn`, `Credit`, `Refund`',
  ['u|a|Owner|0|1', 'p|b|:RefundsView|1|1', 'c|c|:AfterSalesService|2.4|1', 'r|e|:ReturnRequest|2.4|0', 'n|e|:CreditNote|3.7|0.1', 'i|e|:InventoryUnit|3.9|0.8', 'l|e|:LoyaltyEntry|3.9|1.5', 'f|e|:Refund|3.4|2.1', 's|e|:StoreCreditEntry|2.1|2.1', 'm|e|:Notification|0.95|2'], `
u>p : 1 approve
p>c : 1.1 approve_return(returnId, restock)
c>r : 1.1.1 lock, must be inspected
c>n : 1.1.2 create CN-… with units
c>i : 1.1.3 custody = available [restock]
c>l : 1.1.4 restore and reverse points
u>p : 2 refund
p>c : 2.1 execute_refund(creditNoteId)
c>f : 2.1.1 create with allocations
c>s : 2.1.2 give credit back [paid by credit]
c>r : 2.1.3 state = closed
c>m : 2.1.4 tell the customer`, { scale: [225, 182] });

cm('Trade-in quote and decision', ['UC-18', 'UC-09'], 'Staff and customer work on the same quote from two different applications.',
  ['The quote is versioned. The decision names the version, so an outdated page cannot accept a new price.', 'The credit entry changes the balance of the store credit account.', 'After every step the request state is calculated again from its devices.'],
  '`QuoteTradeIn`, `DecideTradeIn`, `FinalizeTradeIn`, `RefreshTradeState`',
  ['s|a|Order Staff|0|0', 'v|b|:TradeInView|1.1|0', 'k|a|Customer|0|2', 'w|b|:AccountPage|1.1|2', 'c|c|:AfterSalesService|2.5|1', 'q|e|:TradeInQuote|2.8|0', 'i|e|:TradeInItem|3.9|0.6', 'r|e|:TradeInRequest|3.9|1.4', 'e|e|:StoreCreditEntry|2.8|2', 'n|e|:Notification|1.2|1'], `
s>v : 1 enter price
v>c : 1.1 quote_trade_in(prices, expiresAt)
c>q : 1.1.1 create version n
c>n : 1.1.2 tell the customer
k>w : 2 accept or reject
w>c : 2.1 decide_trade_in(quoteId, version)
c>q : 2.1.1 check version and expiry
c>i : 2.1.2 accepted or rejected
s>v : 3 finish
v>c : 3.1 finalize_trade_in(requestId)
c>e : 3.1.1 add credit
c>i : 3.1.2 completed
c>r : 3.1.3 RefreshTradeState()`, { scale: [225, 197] });

cm('Preview and publish home page', ['UC-21'], 'The draft, the preview grant and the published version are three different objects.',
  ['The preview page only ever receives the draft, never the live page.', 'The publication points to the version that is live; a new publication replaces it.'],
  '`LandingService`',
  ['s|a|Content Staff|0|1', 'v|b|:LandingView|1|1', 'c|c|:LandingService|2.4|1', 'd|e|:LandingDraft|2.4|0', 'g|e|:LandingPreviewGrant|3.7|0.3', 'n|e|:LandingVersion|3.8|1.2', 'p|e|:LandingPublication|3.3|2', 'm|e|:MediaAsset|2|2', 'w|b|:PreviewPage|1|0'], `
s>v : 1 edit blocks
v>c : 1.1 save_landing(sections, revision)
c>d : 1.1.1 compare revision, save
s>v : 2 preview
v>c : 2.1 preview_landing(revision)
c>g : 2.1.1 create, 10 minutes
v>w : 2.2 open one-time link
w>c : 2.2.1 redeem(code), read draft
s>v : 3 publish
v>c : 3.1 publish_landing(revision)
c>n : 3.1.1 create version n
c>p : 3.1.2 make version n live
c>m : 3.1.3 mark media as used`, { scale: [230, 192] });

cm('Search and export invoices', ['UC-15', 'UC-20'], 'The filter object travels from the form to the SQL builder without ever becoming SQL text in the client.',
  ['The same `InvoiceQuery` serves the list, the statistics and the export.', 'The export stores a snapshot, so the file can be downloaded again with the same content.'],
  '`InvoiceQueryService`, `InvoicePredicateBuilder`, `InvoiceExportService`',
  ['s|a|Order Staff /\\nOwner|0|1', 'v|b|:InvoicesView|1|1', 'd|b|:FilterDialog|1|0', 'f|e|:FilterNode|2.4|0', 'q|c|:InvoiceQueryService|2.4|1', 'b|c|:InvoicePredicate-\\nBuilder|3.8|0.4', 'i|e|:Invoice|3.8|1.4', 'x|c|:InvoiceExportService|2.1|2', 'e|e|:InvoiceExport|3.5|2.1'], `
s>v : 1 search
v>d : 1.1 open
d>f : 1.1.1 build rule tree
v>q : 1.2 ListInvoicesAsync(query)
q>b : 1.2.1 Validate and Build(filter)
b>f : 1.2.2 walk the tree
q>i : 1.2.3 read page and totals
q-->v : 1.3 InvoiceListResult
s>v : 2 export
v>x : 2.1 CreateAsync(request)
x>q : 2.1.1 Snapshot(query)
x>e : 2.1.2 save files, ready
x-->v : 2.2 download links`, { scale: [230, 192] });
