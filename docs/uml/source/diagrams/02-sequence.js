chapter(2, 'Sequence diagrams', 'Sequence diagram', [
  'A sequence diagram shows **in which order** the objects of the system exchange messages to carry out one use case. Time runs from top to bottom.',
  'There is at least one sequence diagram per use case. The lifelines carry the real names from the source code: web components, Windows forms, the services of the API and the database.',
  'A return arrow may go straight back to the screen when the objects in between only pass the result on. "ok" marks a write that succeeded.',
  'Two things happen in every diagram and are therefore drawn only once, in Figure 2.1: the storefront reaches the API through a proxy (`src/lib/api-proxy.ts`), and every change goes through `CommandService.Execute`, which checks the role, protects against double clicks and writes the audit log.'],
  () => sequence({ name: 'Notation', parts: ['a|a|Actor', 'b|b|Screen', 'c|c|Service', 'e|d|Data store'], min: 150, steps: `a > b : call (waits for the answer)
b > c : call with (arguments)
c > c : work inside one object
alt condition
c > e : read or write
e --> c : return
else other condition
c --> b : return
end
b --> a : visible result` }));

const sq = (code, title, text, points, src, parts, steps, o = {}) => fig({ title: code ? `${code} ${title}` : title, uc: code ? [code] : [], text, points, src, max: 1.06, ...o, draw: () => [190, 160, 138].map(wrap => o.wrap && wrap !== 190 ? null : sequence({ name: `${code ? code + ' ' : ''}${title}`, parts, steps, wrap, ...o })).filter(Boolean) });

sq('', 'How every command is executed', 'The common path of all changes in BotZone. The following figures show it as one short call to `CommandService`.',
  ['The key is a UUID made by the client. Sending the same request twice returns the stored result and changes nothing.', 'All writes of a command are one database transaction: either everything is saved or nothing.', 'An advisory lock lets commands run one after another, so two staff members cannot sell the same device.', 'The services are asked in turn; the first one that knows the command answers.'],
  '`CommandService.Execute`, `SqlStore.Transaction`, `Program.cs`',
  ['u|b|Client\\n(web or Windows)', 'ep|b|API endpoint\\n(Program.cs)', 'c|c|CommandService', 's|c|Domain service', 'q|c|SqlStore', 'd|d|PostgreSQL'], `
u > ep : POST /api/commands {command, key, input}
ep > ep : check session cookie and CSRF token
ep > c : Execute(actor, request)
c > q : Transaction(actor, work)
q > d : BEGIN, take lock, check session again
d --> q : ok
c > c : Permission(command, role)
c > q : find idempotency record (scope, key)
q --> c : record or nothing
alt same key, same request
c > c : take the stored result
else same key, different request
c > c : refuse with 409 IDEMPOTENCY_CONFLICT
else new key
c > s : Handle(actor, command, input, key)
s > q : read, check rules, write
q --> s : rows
s --> c : result
c > q : insert idempotency record and audit event
end
q > d : COMMIT, or ROLLBACK after an error
d --> q : ok
q --> c : done
c --> ep : result or error
ep --> u : JSON result or error code`);

sq('UC-01', 'Sign In', 'The same endpoint serves the web and the Windows application. The error text never says which part was wrong.',
  ['Five failed attempts lock the account for 15 minutes.', '`clientType` is `web` or `winforms`; the Windows application only lets active staff in.', 'The cookie only holds the session number. The session itself is a row in `auth_sessions` that can be revoked.'],
  '`CustomerAuthentication.Login`, `LoginForm`, `auth-page.tsx`',
  ['a|a|Customer or staff', 'u|b|Sign-in page /\\nLoginForm', 'l|c|Customer-\\nAuthentication', 'm|c|UserManager', 'd|d|PostgreSQL'], `
a > u : enter email and password
u > l : POST /api/auth/login(email, password, clientType)
l > m : FindByEmailAsync(email)
m > d : read user
d --> m : row or nothing
m --> l : user
l > m : IsLockedOutAsync, CheckPasswordAsync
m --> l : result
alt unknown user, locked or wrong password
l > m : AccessFailedAsync(user)
m > d : count failure, lock after the 5th
d --> m : ok
l --> u : 401 LOGIN_FAILED
u --> a : "Email or password is wrong, or the account is locked"
else staff account switched off, or customer in the Windows app
l --> u : 403 FORBIDDEN
else accepted
l > m : ResetAccessFailedCountAsync(user)
l > d : insert auth_sessions (expires in 8 hours)
d --> l : session id
l --> u : session cookie + actor {name, role}
u --> a : start page of the role
end`);

sq('UC-01', 'Register and Verify Email', 'A new account is usable for shopping at once; the verified email is needed later for after-sales requests.',
  ['The account, the customer profile, the store credit account, the points account and the mail job are saved together.', 'The mail is not sent by the request itself. It waits in the outbox until the background worker sends it, and is tried again if the mail server is down.', 'The link carries a token that is valid for 30 minutes.'],
  '`CustomerAuthentication.Register`, `AuthEndpoints.Mail`, `LocalWorker`',
  ['a|a|Guest', 'u|b|Register page', 'r|c|Customer-\\nAuthentication', 'd|d|PostgreSQL', 'w|w|LocalWorker', 'm|x|Mail server'], `
a > u : enter name, email, phone, password, address
u > r : POST /api/auth/register(...)
r > r : validate name, email, phone, address
alt email already used or password too short
r --> u : 400 with reason
else valid
r > d : insert user, profile, credit and points accounts
r > d : insert outbox event "verify-email"
d --> r : committed
r --> u : registered, verification needed
u --> a : "Check your mailbox"
end
loop every 10 seconds
w > d : lease next outbox event
d --> w : mail to send
w > m : send mail with one-time link
m --> w : accepted
w > d : mark event completed
end
m ->> a : mail with link
a > u : open link (userId, token)
u > r : POST /api/auth/verify-email
r > d : ConfirmEmailAsync
d --> r : ok
r --> u : verified
u --> a : "Email verified"`);

sq('UC-02', 'Search & Filter Products', 'The page asks for the published catalogue once and narrows it in the browser while the visitor filters.',
  ['`AttachSales` adds the price of a running product promotion.', 'Only active products with a published text in the chosen language are returned.', 'Sorting and paging need no new request.'],
  '`ReadService.Catalogue`, `PromotionPricing.AttachSales`, `Catalogue` in `storefront.tsx`',
  ['a|a|Guest', 'u|b|Products page', 'p|p|API proxy', 'r|c|ReadService', 'k|c|PromotionPricing', 'd|d|PostgreSQL'], `
a > u : open /products?category=iphone
u > p : GET /api/catalogue
p > r : Catalogue(locale, q, category)
r > d : read active, published products and variant stock
d --> r : products
r > k : AttachSales(products)
k > d : read running product promotions
d --> k : promotions
k --> r : sale prices
r --> p : product list
p --> u : JSON
u --> a : product cards, prices, stock
loop while the visitor refines the list
a > u : type keyword, choose stock filter, price order or page
u > u : filter, sort and page the list
alt nothing matches
u --> a : "No product found" and a reset button
else products found
u --> a : updated list
end
end`);

sq('UC-03', 'View, Compare & Save Products', 'Product details come from the API; comparison and wishlist live in the browser until the visitor signs in.',
  ['The slug in the address identifies the product, for example `iphone-18-pro`.', 'The comparison table refuses a fourth product.', '`sync_wishlist` replaces the saved list with the current one.'],
  '`ProductDetail`, `client.tsx`, `ReadService.Catalogue(slug)`',
  ['a|a|Guest / Customer', 'u|b|ProductDetail', 's|b|Store context\\n(client.tsx)', 'r|c|ReadService', 'c|c|CommandService', 'd|d|PostgreSQL'], `
a > u : open /products/{slug}
u > r : GET /api/catalogue/{slug}
r > d : read product, variants, media, compatible items
d --> r : rows
alt not found or not published
r --> u : 404
u --> a : "Product not found"
else found
r --> u : product details
u --> a : photos, variants, price, stock
end
opt compare
a > u : press "Compare"
u > s : add product (at most 3)
s --> u : comparison list
u --> a : comparison table
end
opt save to wishlist
a > u : press the heart
u > s : toggle product
s > s : save list in the browser
opt signed in
s > c : sync_wishlist(productIds)
c > d : replace wishlist rows
d --> c : ok
c --> s : saved
end
u --> a : heart filled
end`);

sq('UC-04', 'Manage Shopping Cart', 'Every change updates the browser first. For a signed-in customer it is then saved and priced by the server.',
  ['A guest cart exists only in the browser; its total is calculated there.', 'After sign-in the two carts are merged once. For each variant the larger quantity is kept.', 'The server returns the discounts, shipping and the amount to pay.'],
  '`client.tsx`, `Cart` in `commerce.tsx`, `CommerceService.Quote`',
  ['a|a|Guest / Customer', 'u|b|Cart page', 's|b|Store context\\n(client.tsx)', 'c|c|CommandService', 'q|c|CommerceService', 'd|d|PostgreSQL'], `
a > u : add variant, change quantity, Care or remove
u > s : update line
alt quantity above stock
s > s : reduce to available stock
s --> u : corrected line and message
else in stock
s > s : save cart in the browser
s --> u : new line
end
opt signed in
opt first load after sign-in
s > q : GET /api/cart
q --> s : saved cart
s > s : merge, keep the larger quantity
end
s > c : save_cart(items, promotionCode)
c > d : replace cart items
d --> c : ok
c --> s : saved
u > q : POST /api/quote(items)
q > d : read prices, stock, promotions
d --> q : rows
q --> u : lines, discounts, shipping, total
end
u --> a : updated cart and total`);

sq('UC-05', 'Place Order (Checkout)', 'The quote and the order are calculated by the same method. The hash proves that the customer agreed to exactly these amounts.',
  ['`Build()` applies product sale, order discount, voucher, points, Care, shipping and store credit in this order.', 'Stock is reserved first in, first out: single devices for serialized goods, lot quantities for the rest.', 'If the connection breaks, the page sends the same key again and receives the same order.', 'For MoMo, Visa and bank transfer the order page then shows the payment panel (UC-06).'],
  '`CommerceService.Quote / Build / Place / Reserve`, `commerce.tsx`',
  ['a|a|Customer', 'u|b|Checkout page', 'c|c|CommandService', 'q|c|CommerceService', 'd|d|PostgreSQL'], `
a > u : press "Checkout"
u > q : POST /api/quote(items, benefits)
q > q : Build(): price, promotions, shipping
q > d : read variants, stock, promotions, balances
d --> q : rows
q --> u : quote, offers, quoteHash
u --> a : best voucher preselected, total
a > u : confirm address, method and benefits
u > c : place_order(input, quoteHash, key)
c > q : Place(actor, input, key)
q > q : Build() again
alt out of stock
q --> u : 409 STOCK_CONFLICT
u --> a : which line is short
else hash differs
q --> u : 409 QUOTE_CHANGED
u --> a : new total to confirm
else unchanged
q > d : insert order, items, unit amounts (pending)
q > d : Reserve(): devices, lots, movements
q > d : hold voucher, points, credit
q > d : clear cart, add notification to outbox
d --> q : saved
q --> c : order number BZyyMMdd-nnn
c --> u : order created
u --> a : order page with next step
end`);

sq('UC-06', 'Pay Order (simulated gateway)', 'The customer pays by MoMo or Visa on the order page. The result comes from a simulation inside the API.',
  ['The payment attempt fixes method and amount before the money moves.', 'A refusal closes the attempt, not the order.', 'If the hold time is over, the money is still recorded, but the order goes to _reconciliation_ so that staff can refund it.'],
  '`OrderPayment` in `checkout-parts.tsx`, `CommerceService.Payment`',
  ['a|a|Customer', 'u|b|OrderPayment', 'c|c|CommandService', 'q|c|CommerceService', 'd|d|PostgreSQL'], `
u --> a : amount and minutes left
a > u : confirm MoMo or enter card
u > c : start_payment(orderId)
c > q : Payment(start)
q > d : insert payment_attempts (pending)
d --> q : attempt id
q --> u : attempt, requested amount
u > c : record_payment(attemptId, outcome, amount)
c > c : customer may only pay MoMo or Visa of own order
c > q : Payment(record)
q > d : lock order and attempt, add payment event
alt declined
q > d : attempt = failed
q --> u : failed
u --> a : "Payment declined, try again"
else paid in time
q > d : attempt = success, insert receipt
q > q : Consume(): spend held benefits
q --> u : success
u --> a : "Payment received"
else paid too late
q > d : insert receipt, release stock
q > d : order and attempt = reconciliation
q --> u : reconciliation
u --> a : "The shop will contact you"
end`);

sq('UC-07', 'Track Orders & Invoices', 'Reading never changes data. The service checks the owner of the order before it returns a row.',
  ['An order of another customer looks like an order that does not exist.', 'The invoice exists from the moment of handover.', 'The export files are created on request and downloaded through the API.'],
  '`ReadService.Orders / OrderDetail`, `InvoiceQueryService`, `InvoiceExportService`',
  ['a|a|Customer', 'u|b|Orders page', 'r|c|ReadService', 'i|c|InvoiceQueryService', 'x|c|InvoiceExportService', 'd|d|PostgreSQL'], `
a > u : open "My orders"
u > r : GET /api/orders
r > d : read orders of this customer
d --> r : orders
r --> u : list with states
u --> a : order list
a > u : choose an order
u > r : GET /api/orders/{id}
r > d : read order where customer = actor
alt not found or not own order
r --> u : 404 NOT_FOUND
else own order
d --> r : items, payments, shipment, events
r --> u : order detail
u --> a : timeline, amounts, tracking number
end
opt invoice issued
a > u : open invoice
u > i : GET /api/invoices/{id}
i > d : read invoice, items, credit notes
d --> i : rows
i --> u : InvoiceDetailDto
a > u : download
u > x : POST /api/invoices/exports(xlsx, pdf)
x > i : Snapshot(invoice)
i --> x : fixed data
x > d : save export (ready)
x --> u : download links
u --> a : Excel and PDF files
end`);

sq('UC-08', 'Manage Customer Account', 'One page shows the whole account; each form saves with its own command.',
  ['Setting a default address clears the mark on the previous one in the same transaction.', 'An address of another customer cannot be changed: the row is locked with the user id.', 'Tier and points are calculated by the server.'],
  '`ReadService.Account`, `CommandService.Profile`, `account-services.tsx`',
  ['a|a|Customer', 'u|b|Account page', 'r|c|ReadService', 'c|c|CommandService', 'd|d|PostgreSQL'], `
a > u : open "My account"
u > r : GET /api/account
r > d : read profile, addresses, points, credit, notifications
d --> r : rows
r --> u : account data, tier
u --> a : account page
opt change name or phone
a > u : edit and save
u > c : save_profile(name, phone)
c > c : check length of name and phone
c > d : update user and customer profile
d --> c : ok
c --> u : saved
end
opt add or change address
a > u : enter address, mark as default
u > c : save_address(id?, fields, isDefault)
alt field missing
c --> u : 400 VALIDATION_ERROR
u --> a : message at the form
else complete
c > d : clear old default, save address
d --> c : ok
c --> u : address id
end
end
opt open a notification
a > u : choose notification
u > c : read_notification(id)
c > d : set read_at
d --> c : ok
end
u --> a : updated page`);

sq('UC-09', 'Request After-sales Service (return)', 'A return request with photos. Trade-in and Care requests follow the same pattern with other checks.',
  ['Photos are uploaded first as private files and then linked to the request.', 'The units that may be returned are counted: units already in an open return are refused.', 'The request starts in the state _requested_ and waits for Order Staff (UC-17).'],
  '`MediaService.Upload`, `AfterSalesService.RequestReturn`',
  ['a|a|Customer', 'u|b|Order page', 'm|c|MediaService', 'c|c|CommandService', 'f|c|AfterSalesService', 'd|d|PostgreSQL'], `
a > u : choose items, reason, note and photos
loop for each photo (at most 6)
u > m : POST /api/media (private)
m > m : ValidateImage(): type, size, content
m > d : insert media asset
d --> m : id
m --> u : media id
end
u > c : request_return(orderId, units, reason, evidence)
c > f : RequestReturn(actor, input)
f > d : read order, shipment, units
d --> f : rows
alt email not verified
f --> u : 409 STATE_CONFLICT (verify email first)
else not delivered, too late or already returned
f --> u : 409 with reason
u --> a : why it is not possible
else allowed
f > d : insert return request, items, units
f > d : link photos, add notification
d --> f : saved
f --> c : returnId, state = requested
c --> u : created
u --> a : case in "After-sales"
end`);

sq('UC-10', 'Manage Products', 'The Owner creates the product and its variants, Content Staff write and publish the texts, the Owner puts it on sale.',
  ['A new product is a draft, so customers cannot see it yet.', '`updatedAt` of the text is sent back with the save. If somebody else saved in between, the API refuses it.', 'The product appears on the web when status, text and category are all ready.'],
  '`CatalogueCommands.cs`, `ProductsView`',
  ['o|a|Owner', 's|a|Content Staff', 'u|b|ProductsView', 'c|c|CommandService', 'd|d|PostgreSQL'], `
o > u : enter names VI / EN, category, source
u > c : create_product(...)
c > d : insert product (draft) and two draft texts
d --> c : product id
c --> u : created
o > u : enter SKU, colour, price, warranty, Care fee
u > c : create_variant(...)
c > d : read product, SKU already used?
alt SKU already used
c --> u : 409 with reason
else free
c > d : insert variant
d --> c : variant id
c --> u : created
end
s > u : write description and SEO title
u > c : update_translation(locale, text, status, expected version)
alt text changed by somebody else
c --> u : 409 CONTENT_CONFLICT
u --> s : show the newer text
else unchanged
c > d : save text, status = published
d --> c : ok
c --> u : saved
end
o > u : set product active
u > c : update_product_status(active)
c > d : update product
d --> c : ok
c --> u : on sale`);

sq('UC-11', 'Manage Suppliers & Purchasing', 'From the order at the supplier to devices on the shelf.',
  ['Two people are involved: the Owner approves, Warehouse Staff receive.', 'Serial numbers and IMEIs must be new in the whole system.', 'Each line of a receipt becomes a stock lot with its own unit cost.'],
  '`InventoryService.CreatePurchase / ApprovePurchase / ReceiveGoods`',
  ['w|a|Warehouse Staff', 'o|a|Owner', 'u|b|PurchasesView', 'c|c|CommandService', 'i|c|InventoryService', 'd|d|PostgreSQL'], `
w > u : choose supplier, SKUs, quantities, prices
u > c : create_purchase(supplierId, lines)
c > i : CreatePurchase(actor, input)
i > d : insert PO (draft) and lines
d --> i : PO number
i --> u : created
o > u : check and approve
u > c : approve_purchase(purchaseId)
c > i : ApprovePurchase(actor, input)
i > d : state = approved
d --> i : ok
i --> u : approved
w > u : count goods, scan serial / IMEI
u > c : receive_goods(purchaseId, lines, serials)
c > i : ReceiveGoods(actor, input, key)
i > d : lock order, read remaining quantities
d --> i : lines
alt too many, serial missing or already known
i --> u : 409 with reason
u --> w : line to correct
else correct
i > d : insert receipt and receipt lines
i > d : insert lots, devices, identifiers
i > d : insert stock movements "receive"
i > d : state = received or part_received
d --> i : ok
i --> u : receipt number
u --> w : stock increased
end`);

sq('UC-12', 'Manage Stock & Adjustments', 'A stock count that does not match becomes a request; only the Owner can turn it into a correction.',
  ['The request stores the counted difference and the reason, but the stock stays as it is.', 'The approver must be another person than the requester.', 'For serialized goods the Owner picks the exact devices: a missing one goes to quarantine, a found one returns to available.'],
  '`InventoryService.RequestAdjustment / ApproveAdjustment`, `StockCountForm`',
  ['w|a|Warehouse Staff', 'o|a|Owner', 'u|b|StockCountsView', 'c|c|CommandService', 'i|c|InventoryService', 'd|d|PostgreSQL'], `
w > u : open stock of a variant
u > d : GET /api/admin/data/inventory (through ReadService)
d --> u : lots, devices, quantities
w > u : enter counted difference and reason
u > c : request_stock_adjustment(lotId, delta, reason)
c > i : RequestAdjustment(actor, input)
i > d : insert adjustment (requested)
d --> i : id
i --> u : waiting for approval
o > u : open request
u > c : approve_stock_adjustment(id, approve, reason, devices)
c > i : ApproveAdjustment(actor, input)
i > d : lock adjustment, lot and device
d --> i : rows
alt requester = approver
i --> u : 403 SEPARATION_OF_DUTIES
else stock too low or reserved
i --> u : 409 STOCK_SHORT / STOCK_RESERVED
else rejected
i > d : state = rejected
i --> u : closed, stock unchanged
else approved
i > d : change lot quantity or device state
i > d : insert stock movement "adjustment"
i > d : state = approved
i --> u : stock corrected
end
u --> o : result`);

sq('UC-13', 'Process Orders', 'The normal path of an order from confirmation to completion.',
  ['The Owner may do all steps; otherwise Order Staff and Warehouse Staff share them.', 'The handover is one transaction: stock leaves, the invoice is issued and the parcel is created together.', 'The order completes itself as soon as it is delivered and fully paid.'],
  '`CommerceService.Handle / Handoff / Shipment / Complete`, `OrderDetailForm`',
  ['s|a|Order Staff', 'w|a|Warehouse Staff', 'u|b|OrdersView', 'c|c|CommandService', 'q|c|CommerceService', 'd|d|PostgreSQL'], `
s > u : open waiting order, press "Confirm"
u > c : confirm_order(orderId)
c > q : Handle(confirm_order)
q > d : lock order, sum receipts
alt expired, or prepaid order not fully paid
q --> u : 409 STATE_CONFLICT
u --> s : what is missing
else ready
q > q : Consume(): spend held benefits
q > d : status = confirmed, responsible staff
q --> u : confirmed
end
w > u : pack goods, press "Hand over"
u > c : handoff(orderId)
c > q : Handoff(actor, order)
q > d : devices and lots shipped, movements "ship"
q > d : issue invoice BZ-HD-…
q > d : insert shipment and tracking number
q > d : status = handed_off
q --> u : invoice and tracking number
loop until delivered or failed
s > u : enter carrier news
u > c : shipment_event(orderId, status)
c > q : Shipment(actor, order, status)
q > d : insert event, update shipment
opt delivered
q > d : start Care entitlements
q > q : Complete(): delivered and paid?
q > d : status = completed
end
q --> u : new state
end`);

sq('UC-14', 'Record Payments', 'Cash that the carrier collected is written down and completes the order.',
  ['A bank transfer follows the same calls, but before confirmation and without the delivery check.', 'The receipt is split over the order lines, so that a later refund knows how much belongs to each unit.', 'The amount cannot be edited: it must equal the open total.'],
  '`CommerceService.Payment / Receipt`, `PaymentsView`',
  ['s|a|Order Staff / Owner', 'u|b|PaymentsView', 'c|c|CommandService', 'q|c|CommerceService', 'd|d|PostgreSQL'], `
s > u : open order "waiting for cash"
u > c : start_payment(orderId, cod)
c > q : Payment(start)
q > d : insert payment attempt (pending)
d --> q : attempt
q --> u : amount to collect
s > u : confirm money received
u > c : record_payment(attemptId, success, amount)
c > q : Payment(record)
q > d : lock order, attempt, shipment
d --> q : rows
alt parcel not delivered yet
q --> u : 409 STATE_CONFLICT
else amount differs from total
q --> u : 409 with reason
else correct
q > d : attempt = success, payment event
q > q : Receipt(orderId, cash)
q > d : insert receipt and tender allocations
q > q : Complete(orderId)
q > d : status = completed
q --> u : payment recorded
u --> s : order completed
end`);

sq('UC-15', 'Manage Invoices', 'A filter is an object tree that the server checks and compiles into parameterised SQL before it runs.',
  ['`FilterNode` is a composite: groups with AND / OR, NOT, and single rules.', 'Unknown fields or operators, more than 4 levels or 30 conditions are refused. A filter can never contain SQL of its own.', 'The export repeats the same query and stores the rows as a snapshot.'],
  '`InvoiceQueryService`, `InvoicePredicateBuilder`, `InvoiceExportService`',
  ['s|a|Order Staff / Owner', 'u|b|InvoicesView', 'i|c|InvoiceQueryService', 'p|c|InvoicePredicate-\\nBuilder', 'x|c|InvoiceExportService', 'd|d|PostgreSQL'], `
s > u : set period, text and filter group
u > i : POST …/invoices/search (InvoiceQuery)
i > p : Validate(filter)
alt unknown field, operator or too deep
p --> i : error
i --> u : 400 VALIDATION_ERROR
u --> s : rule to correct
else valid
i > p : Build(filter)
p --> i : predicate
i > d : read page of invoices and totals
d --> i : rows
i --> u : InvoiceListResult
u --> s : list, count, sums
end
s > u : open invoice
u > i : GET /api/invoices/{id}
i > d : read invoice, items, credit notes, refunds
d --> i : rows
i --> u : InvoiceDetailDto
opt export
s > u : choose Excel and / or PDF
u > x : POST …/invoices/exports (ExportRequest)
x > i : Snapshot(query)
i --> x : rows
x > x : write XLSX (ClosedXML), PDF (MigraDoc)
x > d : save export, status = ready
x --> u : InvoiceExportResult
u --> s : save file
end`, { wrap: 124, min: 84 });

sq('UC-16', 'Manage Promotions', 'Saving a promotion creates a new version. A running order keeps the version it was priced with.',
  ['The code identifies the promotion; a second save with the same code revises it.', 'Tiers are only allowed for the kind _order_, targets decide which products count.', 'The next quote of any customer already uses the new version.'],
  '`CommandService.Promotion` in `PromotionCommands.cs`, `PromotionPricing.Running`',
  ['o|a|Owner', 'u|b|PromotionsView', 'c|c|CommandService', 'd|d|PostgreSQL', 'q|c|CommerceService', 'k|a|Customer'], `
o > u : choose kind, value, dates, limits, products
u > u : preview effect
u > c : create_promotion(kind, value, tiers, targets, limits)
c > c : check value, dates, tiers and limits
alt not valid
c --> u : 400 with field
u --> o : field to correct
else valid
c > d : insert or update promotion
c > d : insert promotion version
c > d : insert tiers and targets
d --> c : ok
c --> u : version number
u --> o : promotion listed as running or planned
end
k > q : POST /api/quote(items)
q > d : Running(customer): dates, limits, usage
d --> q : promotions with steps
q > q : apply product sale, order tier, best voucher
q --> k : new price and offers`);

sq('UC-17', 'Handle Returns & Refunds', 'Three roles handle one return, each with its own command and check.',
  ['Received goods go into quarantine and cannot be sold.', 'Points used for the order come back; points earned with it are taken away.', 'A refund can never be larger than the money received for these units.'],
  '`AfterSalesService`, `AfterSalesFinance.Credit / Refund`, `ReturnsView`, `RefundsView`',
  ['s|a|Order Staff', 'w|a|Warehouse Staff', 'o|a|Owner', 'u|b|ReturnsView', 'f|c|AfterSalesService', 'd|d|PostgreSQL'], `
s > u : check request and photos
u > f : approve_return_intake(accept, note)
f > d : state = approved or rejected
f --> u : customer is told what to do
w > u : parcel arrived
u > f : receive_return(returnId)
f > d : state = received, devices to quarantine
f --> u : received
w > u : enter condition and result
u > f : inspect_return(eligible, condition)
alt not eligible
f > d : state = rejected
f --> u : goods can be sent back (resolve_return)
else eligible
f > d : state = inspected
f --> u : waiting for the Owner
o > u : approve, restock yes / no
u > f : approve_return(returnId, restock)
f > f : Credit(): net amount per unit
f > d : insert credit note, state = credited
f > d : restock new goods, restore points
f --> u : amount to refund
o > u : pay back
u > f : execute_refund(creditNoteId)
f > d : insert refund and allocations
f > d : store credit back, state = closed
f > d : insert notification
f --> u : refunded
end`);

sq('UC-18', 'Handle Trade-ins', 'The offer is binding only for one quote version; a new or expired quote must be accepted again.',
  ['The settings hold a price cap per product. Above the cap, or without one, the quote waits for the Owner.', 'An expired quote moves the request to `contact_pending`.', 'The credit can be used for the next order but is never paid out in cash.'],
  '`AfterSalesTradeIn.cs`, `TradeInView`, `account-services.tsx`',
  ['k|a|Customer', 'w|a|Warehouse Staff', 's|a|Order Staff', 'u|b|TradeInView /\\nweb account', 'f|c|AfterSalesService', 'd|d|PostgreSQL'], `
k > u : describe device, shop or post
u > f : request_trade_in(items, reception)
f > d : insert request and items (requested)
f --> u : request number
w > u : device arrived
u > f : receive_trade_in(requestId)
f > d : state = received
f --> u : received
w > u : enter grade, tests, activation lock
u > f : inspect_trade_in(items)
f > d : insert inspections, device to quarantine
f --> u : inspected
s > u : enter price and expiry date
u > f : quote_trade_in(prices, expiresAt)
f > d : insert quote version
alt price above cap, or no cap set
f --> u : waiting for the Owner (approve_trade_in_quote)
else within cap
f > d : insert notification
f --> u : customer can decide
end
k > u : accept or reject each device
u > f : decide_trade_in(quoteId, version, decisions)
alt version old or expired
f --> u : 409, ask for a new quote
else valid
f > d : item = accepted or rejected
f --> u : decision saved
end
s > u : finish
u > f : finalize_trade_in(requestId)
f > d : add store credit for accepted devices
f > d : state = completed
f --> u : credit booked`, { tight: true });

sq('UC-18', 'Handle BotZone Care', 'A Care claim that ends with a repair or, if that is impossible, with a replacement or a refund.',
  ['The claim is refused at once if the damage is accidental or by liquid.', 'The replacement must be the same SKU and in stock; its serial number takes over the entitlement.', 'Each step adds a line to `warranty_events`, which the customer can follow.'],
  '`AfterSalesWarranty.ProcessWarranty / ReplaceWarranty`, `CareView`',
  ['s|a|Order Staff', 'w|a|Warehouse Staff', 'o|a|Owner', 'u|b|CareView', 'f|c|AfterSalesService', 'd|d|PostgreSQL'], `
s > u : customer hands over the device
u > f : process_warranty(receive)
f > d : state = received, device to service
f --> u : received
w > u : enter diagnosis
u > f : process_warranty(inspect)
f > d : state = inspected
f --> u : hardware fault confirmed
alt repairable
w > u : repair device
u > f : process_warranty(repair), then (repaired)
f > d : state = repairing, then repaired
f --> u : ready for pick-up
else not repairable
w > u : mark as not repairable
u > f : process_warranty(unrepairable)
f > d : state = replace
f --> u : replacement needed
alt same SKU in stock
o > u : approve replacement
u > f : process_warranty(approve_replace)
f > d : insert claim event
f --> u : approved
w > u : scan new device
u > f : process_warranty(replace, serial)
f > d : new device shipped, old one to quarantine
f > d : state = replaced
f --> u : new device handed out
else none in stock
o > u : refund instead
u > f : process_warranty(refund)
f > d : credit note, state = refund, later refunded
f --> u : amount to refund
end
end
s > u : hand back and close
u > f : process_warranty(close)
f > d : state = closed
f --> u : claim closed`, { tight: true });

sq('UC-19', 'Manage Customers & Loyalty', 'Staff look up or create a customer; the worker adds loyalty points without anybody pressing a button.',
  ['One phone number belongs to one customer.', 'A new customer has no password. With an email they can open the account on the web through "Forgot password".', 'Points are booked once per order, after the return period of 14 days.'],
  '`CustomerAccounts.Create`, `CustomerReadService.Detail`, `LocalWorker`',
  ['s|a|Order Staff / Owner', 'u|b|CustomersView', 'r|c|CustomerReadService', 'c|c|CommandService', 'w|w|LocalWorker', 'd|d|PostgreSQL'], `
s > u : search by name, phone or email
u > r : GET /api/admin/data/customers?q=
r > d : read customers
d --> r : rows
r --> u : list
alt customer found
s > u : open customer
u > r : Detail(actor, userId)
r > d : read orders, invoices, points, credit, cases
d --> r : rows
r --> u : customer 360° view
else not found
s > u : enter name, phone, email
u > c : create_customer(name, phone, email?)
c > d : phone or email already used?
alt already used
c --> u : 409 CUSTOMER_EXISTS / EMAIL_IN_USE
u --> s : use the existing customer
else free
c > d : insert user, profile, points, credit
c --> u : customer created
end
end
loop every 10 seconds
w > d : completed orders past 14 days, no open return
d --> w : orders
w > d : insert loyalty entries "earn"
end`);

sq('UC-20', 'View Statistics & Reports', 'Two services deliver figures: invoice statistics and operational reports.',
  ['Reports read inside one read-only snapshot, so all numbers belong to the same moment.', 'The role decides which reports can be asked for, not only which tabs are visible.', 'A double click on a figure opens the invoices behind it (UC-15).'],
  '`InvoiceQueryService.GetInvoiceStatisticsAsync`, `OperationalReportsService.Read`',
  ['a|a|Staff', 'u|b|ReportsView', 'i|c|InvoiceQueryService', 'o|c|OperationalReports-\\nService', 'd|d|PostgreSQL'], `
a > u : choose period, grouping, measures
u > i : POST /api/admin/reports/invoices(ReportRequest)
i > i : Order Staff: limit to own invoices
i > d : sum issued, adjustments, net, receipts, refunds
d --> i : groups
i --> u : InvoiceStatisticsResult
u --> a : figures, table and chart
opt look behind a figure
a > u : double click a row
u > u : open InvoicesView with this filter
end
a > u : open operational report
u > o : GET /api/admin/reports/operations?kind=
o > o : Access.Require(role for this kind)
alt role not allowed
o --> u : 403 FORBIDDEN
else allowed
o > d : BEGIN read only, repeatable read
o > d : read stock, margin, promotions, …
d --> o : rows
o --> u : report rows and totals
u --> a : report
end`);

sq('UC-21', 'Manage Home Page & Media', 'Draft, preview and publication are three separate steps, so an unfinished page can never go live by accident.',
  ['`expectedRevision` protects against two editors overwriting each other.', 'The preview link is stored as a hash, works once and lasts 10 minutes.', 'Publishing checks that every linked product and picture exists.'],
  '`LandingService.Handle / IssuePreview / RedeemPreview`, `LandingView`',
  ['s|a|Content Staff', 'u|b|LandingView', 'l|c|LandingService', 'd|d|PostgreSQL', 'b|b|Preview page\\n(browser)'], `
s > u : edit blocks in Vietnamese and English
u > l : save_landing(sections, expectedRevision)
l > l : ValidateSections()
alt saved by somebody else
l --> u : 409 STATE_CONFLICT
u --> s : compare with the newer draft
else ok
l > d : update draft, revision + 1
l --> u : new revision
end
opt preview
s > u : press "Preview"
u > l : preview_landing(revision)
l > d : insert preview grant (10 minutes)
l --> u : one-time link
u > b : open link in browser
b > l : POST /api/landing/preview/redeem(code)
l > d : mark code as used
l --> b : preview cookie
b > l : GET /api/landing/preview
l --> b : draft content
b --> s : real page with the draft
end
s > u : press "Publish"
u > l : publish_landing(expectedRevision)
l > l : ValidateSections(publishing)
l > d : insert landing version and publication
l > d : link used media, revision + 1
l --> u : version number
u --> s : page is live`);

sq('UC-22', 'Administer Staff, Settings & Audit', 'Sensitive changes need a reason and are visible in the audit log.',
  ['Changing a role ends the running sessions, so new rights apply at the next sign-in.', 'A settings page that was opened before somebody else saved cannot overwrite the newer values.', 'The audit event is written in the same transaction as the change.'],
  '`update_staff`, `save_settings`, `AuditLog`',
  ['o|a|Owner', 'u|b|StaffView /\\nSettingsView', 'c|c|CommandService', 'd|d|PostgreSQL', 'v|b|AuditView'], `
o > u : change role or switch account off, reason
u > c : update_staff(userId, role, active, reason)
c > d : lock staff profile, count active owners
d --> c : rows
alt last active Owner
c --> u : 409 STATE_CONFLICT
u --> o : one Owner must remain
else allowed
c > d : save staff profile
c > d : revoke all sessions of this person
c > d : insert audit event with reason
c --> u : saved, sessions ended
end
o > u : change order policy, rate or price list
u > c : save_settings(key, value, expectedVersion, reason)
c > c : ValidateSetting(key, value)
alt newer version exists
c --> u : 409 SETTINGS_CONFLICT
u --> o : reload and compare
else current
c > d : update setting, version + 1
c > d : insert setting version and audit event
c --> u : new version
end
o > v : open audit log, choose filter
v > d : GET /api/admin/data/audit (through ReadService)
d --> v : who, what, when, before, after, reason
v --> o : audit list`);

sq('UC-23', 'View Dashboard & Work Queue', 'The first screen after sign-in depends on the role.',
  ['One request brings all figures and tasks for the role.', 'Every task carries the module and the filter that it opens.', 'A failed request keeps the old figures on the screen and offers a retry.'],
  '`MainForm.NavigateAsync`, `ReadService.Overview`, `OverviewView`, `OrderQueueView`',
  ['a|a|Staff', 'f|b|MainForm', 'v|b|Home view\\nof the role', 'r|c|ReadService', 'd|d|PostgreSQL'], `
a > f : signed in
f > f : choose module by role
f > v : NavigateAsync("overview" or "orders")
v > r : GET /api/admin/overview
r > r : Access: staff only
r > d : count open orders, approvals, stock, returns
d --> r : rows for this role
r --> v : figures and tasks
alt Owner
v --> a : decisions, open orders by next step, sales
else Order Staff
v --> a : order queue by next step
else Warehouse Staff
v --> a : receive, hand over, inspect
else Content Staff
v --> a : missing texts, unpublished changes
end
a > v : click a task
v > f : open module with filter
f --> a : right screen, right rows`);

fig({ title: 'Background worker', uc: [], max: 1.06, src: '`LocalWorker.cs`, `CommerceService.Expire`, `AfterSalesService.ExpireTradeInQuotes`',
  text: 'Work that nobody starts by hand. It runs inside the API process every 10 seconds.',
  points: ['Expired orders give their stock and benefits back.', 'An outbox event is leased for 2 minutes, so a crash does not lose or duplicate it.', 'After a failure the waiting time doubles (30 s, 60 s, …, at most 1 hour). After 5 attempts the event is marked as failed.'],
  draw: () => sequence({ name: 'Background worker', parts: ['w|w|LocalWorker', 'q|c|CommerceService', 'f|c|AfterSalesService', 'd|d|PostgreSQL', 'm|x|Mail server'], steps: `
loop every 10 seconds
w > q : Expire()
q > d : pending orders past expires_at
d --> q : orders
q > d : release stock and benefits, state = expired
q --> w : done
w > d : book loyalty points of finished orders
w > f : ExpireTradeInQuotes()
f > d : quotes past expiry: contact_pending
f --> w : done
loop up to 10 outbox events
w > d : lease next event (status = processing)
d --> w : event
alt type = email
w > m : send mail
m --> w : accepted or error
else type = notification
w > d : insert notification
end
alt success
w > d : status = completed
else error
w > d : status = pending, wait longer; failed after 5 attempts
end
end
end` }) });
