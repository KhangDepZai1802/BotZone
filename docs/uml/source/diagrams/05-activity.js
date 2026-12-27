chapter(5, 'Activity diagrams', 'Activity diagram', [
  'An activity diagram shows the **work steps** of a process and who does them. Each vertical lane (swimlane) belongs to one person or one part of the system. An arrow that crosses a lane border is a handover.',
  'Every use case has its own activity diagram. The first two figures of the chapter show the whole order process from purchase to after-sales, so that the single diagrams can be placed in the larger picture.',
  'Steps in the lane "BotZone API" are carried out inside one database transaction per command.'],
  () => activity({ name: 'Notation', laneMin: 210, lanes: ['Lane of person A', 'Lane of person B', 'Lane of the system'], gy: 18, nodes: `s start 0 0
a act 0 1 Action
d dec 1 1 Decision?
b act 2 1 Next action
k bar 2 2
x act 2.25 3 Parallel step
y act 2.75 3 Parallel step
j bar 2 4
z end 1 4`, edges: `s > a > d
d > b : [condition]
d > z : [else]
b > k
k > x > j
k > y > j
j > z` }));
const ac = (code, title, text, points, src, spec) => fig({ title: code ? `${code} ${title}` : title, uc: code ? [code] : [], text, points, src, max: 1.06, draw: () => activity({ name: `${code ? code + ' ' : ''}${title}`, ...spec }) });
const L3 = ['Customer', 'Storefront', 'BotZone API'];

ac('', 'Order process from cart to completion', 'The main process of the shop with everybody who takes part in it.',
  ['Prepaid orders (MoMo, Visa, bank transfer) are paid before the confirmation, cash-on-delivery orders after the delivery.', 'The Owner may take over every step of Order Staff and Warehouse Staff.', 'The detailed steps are shown in the diagrams of UC-05, UC-06, UC-13 and UC-14.'],
  '`CommerceService`',
  { laneMin: 190, lanes: ['Customer', 'Order Staff', 'Warehouse Staff', 'Carrier (outside)'], nodes: `s start 0 0
a act 0 1 Fill cart and place order
m dec 0 2 Prepaid method?
p act 0 3 Pay before the hold time ends
c act 1 3 Confirm order
h act 2 3 Pack goods, hand over, issue invoice
t act 3 3 Transport parcel
q dec 3 4 Delivered?
f act 2 5 Inspect returned parcel
g act 0 4 Receive goods
o dec 1 5 Cash on delivery?
r act 1 6 Record collected cash
e act 1 7 Order completes itself
z end 0 7
x act 2 6 Close case, credit note, refund (Owner)
y end 2 7`, edges: `s > a > m
m > p : [yes]
m > c : [no]
p > c > h > t > q
q > g : [yes]
q > f : [no] @B>R
f > x > y
g > o @B>L
o > r : [yes]
o > e : [no] @R>R
r > e > z` });

ac('', 'After-sales overview', 'Which way a customer’s problem takes after the delivery.',
  ['The date and the kind of problem decide which case is opened.', 'All three cases end with a clear result for the customer: money, store credit or a working device.'],
  '`AfterSalesService`',
  { lanes: ['Customer', 'BotZone API', 'Staff'], laneMin: 230, nodes: `s start 0 0
a act 0 1 Open the delivered order or "After-sales"
d dec 0 2 What is needed?
r act 0 3 Ask for a return
v1 dec 1 3 Verified email, within 14 days, defective or wrong?
rp act 2 3 Return case: intake, inspect, credit, refund
x1 flowend 1 4
t act 0 5 Offer a used device
v2 dec 1 5 Verified email?
tp act 2 5 Trade-in case: inspect, quote, decide, credit
x2 flowend 1 6
c act 0 7 Report a hardware fault
v3 dec 1 7 Verified email, Care active?
cp act 2 7 Care case: inspect, repair, replace or refund
x3 flowend 1 8
y end 2 8`, edges: `s > a > d
d > r : [give goods back]
d > t : [sell old device] @L>L %0.6
d > c : [repair after warranty] @R>R %0.75
r > v1
v1 > rp : [yes]
v1 > x1 : [no: refused]
t > v2
v2 > tp : [yes]
v2 > x2 : [no: refused]
c > v3
v3 > cp : [yes]
v3 > x3 : [no: refused]
rp > y @R>R
tp > y @R>R
cp > y` });

ac('UC-01', 'Authenticate Account', 'Signing in, with the ways out for a new visitor and for a forgotten password.',
  ['The system does not say whether the email or the password was wrong.', 'The customer returns to the page from which the sign-in was opened.', 'Staff in the Windows application follow the right lane in the same way, without registration.'],
  '`CustomerAuthentication.Login / Register`, `AuthEndpoints`',
  { lanes: ['User', 'Sign-in page', 'BotZone API'], nodes: `s start 0 0
a dec 0 1 Account exists?
r act 0 2 Enter name, email, phone, address, password
c act 2 2 Create account, queue verification mail
l act 0 3 Enter email and password
v dec 2 3 Known, not locked, password right?
f act 2 4 Count failure, lock for 15 min after the 5th
m act 1 4 Show general error message
g dec 0 4 Password forgotten?
p act 0 5 Ask for reset link and set new password
q act 2 5 Change password, end all sessions
w dec 2 6 Staff account active, right application?
n act 1 6 Show "no access"
o act 2 7 Open 8-hour session
h act 1 7 Open start page of the role
z end 0 7
y end 0 6`, edges: `s > a
a > r : [no]
a > l : [yes] @L>L
r > c
c > l
l > v
v > f : [no]
v > w : [yes] @R>R
f > m > g
g > l : [no]
g > p : [yes]
p > q
q > l @L>R
w > n : [no]
n > y
w > o : [yes]
o > h > z` });

ac('UC-02', 'Search & Filter Products', 'The visitor narrows the list until a product is found.',
  ['The catalogue is loaded once per visit of the page.', 'An empty result offers to remove the filters.'], '`ReadService.Catalogue`, `Catalogue` in `storefront.tsx`',
  { lanes: ['Guest', 'Products page', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Open products or choose a category
b act 1 1 Ask for the catalogue
c act 2 1 Read active, published products with stock and sale price
d act 1 2 Show cards, 12 or 6 per page
e dec 0 2 Right product on the page?
f act 0 3 Type keyword, choose filter, sorting or page
g act 1 3 Filter, sort and page the list
h dec 1 4 Any match?
i act 1 5 Show "nothing found" and a reset button
k act 0 5 Open product
z end 0 6`, edges: `s > a > b > c > d > e
e > f : [no]
e > k : [yes] @L>L
f > g > h
h > d : [yes] @R>R
h > i : [no]
i > f @L>R
k > z` });

ac('UC-03', 'View, Compare & Save Products', 'What a visitor can do on a product page.',
  ['The three actions are optional and can be repeated in any order.', 'After sign-in the wishlist of the browser is saved in the account.'], '`ProductDetail`, `client.tsx`, `sync_wishlist`',
  { lanes: ['Guest / Customer', 'Product page', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Open product
b act 1 1 Ask for product by its address name
c dec 2 1 Published?
d act 1 2 Show photos, variants, price, stock
n act 2 3 Answer 404
y flowend 2 4
o act 0 2 Choose colour and storage
w dec 0 3 Next step?
p act 1 3 Add to comparison
q dec 1 4 Already three?
r act 1 5 Show comparison table
t act 1 6 Save to wishlist in the browser
u dec 1 7 Signed in?
v act 2 7 Save wishlist to account
x act 0 7 Add to cart (UC-04)
z end 0 8`, edges: `s > a > b > c
c > d : [yes] @B>R
c > n : [no] @R>R
n > y
d > o > w
w > p : [compare]
w > t : [save] @B>L
w > x : [buy] @L>L
p > q
q > r : [no]
q > w : [yes: remove one first] @L>B
t > u
u > v : [yes]
u > z : [no]
v > z @B>R
x > z
r > z @R>R` });

ac('UC-04', 'Manage Shopping Cart', 'Changing the cart and, for signed-in customers, keeping it on the server.',
  ['The stock limit is checked at each change and again at checkout.', 'Merging takes the larger quantity per variant, so signing in never doubles the cart.'], '`client.tsx`, `save_cart`, `CommerceService.Quote`',
  { lanes: ['Guest / Customer', 'Cart (browser)', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Add variant, change quantity or Care, remove line
b dec 1 1 Quantity within stock?
c act 1 2 Reduce to available stock and tell the visitor
d act 1 3 Save cart in the browser
e dec 1 4 Signed in?
g dec 1 5 First load after sign-in?
m act 2 5 Read saved cart
n act 1 6 Merge: larger quantity wins
h act 2 6 Save cart to account
i act 2 7 Price cart: promotions, shipping, benefits
k act 1 8 Show lines and total
l act 1 7 Add up prices in the browser
q dec 0 8 Continue?
z end 0 9`, edges: `s > a > b
b > c : [no]
b > d : [yes] @R>R
c > d > e
e > g : [yes]
e > l : [no] @L>L
g > m : [yes]
m > n
g > h : [no]
n > h
h > i > k
l > k > q
q > a : [change more] @L>L
q > z : [checkout, UC-05]` });

ac('UC-05', 'Place Order (Checkout)', 'From the cart to a saved order.',
  ['The customer confirms a total that the server has calculated and will calculate again.', 'Reserving, holding and clearing the cart happen together or not at all.'], '`CommerceService.Quote / Place`',
  { lanes: L3, nodes: `s start 0 0
a act 0 1 Press "Checkout"
b dec 1 1 Signed in?
l act 0 2 Sign in (UC-01)
q act 2 2 Calculate quote: offers, points, credit, shipping, hash
c act 1 3 Show total, best voucher preselected
d act 0 3 Enter address, choose method and benefits
e act 0 4 Confirm order
f act 2 4 Validate address, calculate again
g dec 2 5 Stock enough?
h act 1 5 Show missing stock
i dec 2 6 Quote unchanged?
j act 1 6 Show new total
k act 2 7 Save order as pending
m bar 2 8
n act 2.18 9 Reserve goods
o act 2.5 9 Hold benefits
p act 2.82 9 Clear cart
r bar 2 10
t act 1 11 Show order number and next step
z end 0 11`, edges: `s > a > b
b > l : [no] @B>T
l > q @R>L
b > q : [yes] @R>T
q > c @B>R
c > d > e > f > g
g > h : [no]
h > d
g > i : [yes]
i > j : [no]
j > d
i > k : [yes]
k > m
m > n > r
m > o > r
m > p > r
r > t @B>R
t > z` });

ac('UC-06', 'Pay Order (simulated gateway)', 'Paying a waiting order, with the case that the money comes too late.',
  ['The gateway for MoMo and Visa is a simulation in the API.', 'Bank transfers are checked by staff, who compare the bank account with the order.'], '`CommerceService.Payment`',
  { lanes: ['Customer', 'Order page', 'BotZone API', 'Order Staff / Owner'], nodes: `s start 0 0
a act 1 0 Show amount and remaining time
m dec 0 1 Method?
c act 0 2 Confirm MoMo or enter card
o act 1 2 Open payment attempt
r act 2 2 Record result of the simulated gateway
d dec 2 3 Accepted?
f act 1 3 Show "declined, try again"
t dec 2 4 Order still pending?
b act 0 5 Transfer money at the bank
k act 3 5 See money on the account, confirm receipt
y act 2 6 Write receipt, spend held benefits
v act 1 6 Show "payment received"
z end 0 6
x act 2 7 Write receipt, order to reconciliation
w act 3 7 Owner refunds the customer (UC-17)
e end 3 8`, edges: `s > a
a > m @B>R
m > c : [MoMo / Visa]
m > b : [bank transfer] @L>L
c > o > r > d
d > f : [no]
f > c @L>B
d > t : [yes]
b > k
k > t @T>R
t > y : [yes]
t > x : [no] @L>L
y > v > z
x > w > e` });

ac('UC-07', 'Track Orders & Invoices', 'The customer opens an order and acts on it depending on its state.',
  ['The buttons shown depend on the state of the order.', 'Cancelling a paid order asks the Owner for a refund.'], '`ReadService.OrderDetail`, `cancel_order`, `InvoiceExportService`',
  { lanes: ['Customer', 'Orders page', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Open "My orders"
b act 2 1 Read orders of this customer
c act 1 2 Show list with states
d act 0 2 Choose order
e dec 2 3 Belongs to customer?
n act 1 3 Show "not found"
x flowend 0 3
f act 1 4 Show timeline, amounts, tracking number
g dec 0 5 What next?
z0 end 1 5
h act 0 6 Cancel order
i dec 2 6 Handed over already?
k act 1 7 Show that it is too late
z1 end 0 7
j act 2 8 Release stock and benefits, tell the Owner if paid
r act 1 8 Show order as cancelled
l act 0 9 Open invoice
m act 1 9 Show invoice
o act 0 10 Ask for Excel / PDF
p act 2 10 Create files from a snapshot
q act 1 11 Offer download
z end 0 11`, edges: `s > a > b
b > c @B>R
c > d
d > e @B>T
e > n : [no]
n > x
e > f : [yes] @B>R
f > g @L>T
g > z0 : [nothing]
g > h : [cancel]
g > l : [invoice] @L>L
h > i
i > k : [yes] @B>R
i > j : [no] @R>R
k > z1
j > r
r > z1 @L>B
l > m
m > o @B>T
o > p
p > q @B>R
q > z` });

ac('UC-08', 'Manage Customer Account', 'Each part of the account is saved on its own.',
  ['Messages about wrong input appear next to the field.', 'Exactly one address can be the default.'], '`save_profile`, `save_address`, `sync_wishlist`, `read_notification`',
  { lanes: ['Customer', 'Account page', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Open "My account"
b act 2 1 Read profile, addresses, points, credit, notifications
c act 1 2 Show account
i act 1 3 Mark wrong field
d dec 0 3 What to do?
e act 0 4 Edit name or phone, add or change address
h dec 2 4 Input valid?
j act 2 5 Save data, keep exactly one default address
g act 0 6 Open notification
l act 2 6 Mark as read
m act 1 7 Show saved data
z end 0 7`, edges: `s > a > b
b > c @B>R
c > d @L>T
d > e : [change data]
d > g : [read message] @L>L
e > h
h > i : [no] @T>R
i > d
h > j : [yes]
g > l
j > m @L>T
l > m @B>R
m > z` });

ac('UC-09', 'Request After-sales Service', 'How a return, trade-in or Care request is created. The handling by staff follows in UC-17 and UC-18.',
  ['The three kinds of request share the form, the photo upload and the verified email.', 'The customer sees every later step of the case in the account.'], '`RequestReturn`, `RequestTradeIn`, `RequestWarranty`, `MediaService`',
  { lanes: L3, nodes: `s start 0 0
a act 0 1 Open "After-sales" or a delivered order
b dec 1 1 Email verified?
c act 0 2 Verify email (UC-01)
d act 0 3 Choose return, trade-in or Care and describe it
e dec 0 4 Add photos?
f act 0 5 Choose up to 6 photos
g act 2 5 Check type and size, store privately
h act 1 6 Send request
i dec 2 6 Rules of this kind fulfilled?
j act 1 7 Show reason: too late, already open, not covered
y end 0 7
k act 2 8 Save request as requested, link photos
l act 1 8 Show case in the account
z end 0 8`, edges: `s > a > b
b > c : [no]
c > d
b > d : [yes]
d > e
e > f : [yes]
e > h : [no] @R>T
f > g
g > h @B>T
h > i
i > j : [no] @B>R
j > y
i > k : [yes] @R>R
k > l > z` });

ac('UC-10', 'Manage Products', 'Owner and Content Staff prepare a product in parallel; it goes on sale when both are ready.',
  ['Prices and stock are the Owner’s work, texts the work of Content Staff.', 'Stock itself comes from a purchase (UC-11).'], '`CatalogueCommands.cs`, `update_translation`',
  { lanes: ['Owner', 'BotZone API', 'Content Staff'], laneMin: 210, nodes: `s start 0 0
a act 0 1 Create product with category and names
b act 1 1 Save product and two texts as drafts
k bar 1 2
c act 0 3 Create variants: SKU, price, warranty, Care fee
t act 2 3 Write description and SEO title in VI and EN
d dec 1 3 SKU unique?
n act 0 4 Correct the SKU
u act 2 4 Publish text
e act 1 5 Save variant
v dec 1 6 Text changed by someone else?
w act 2 6 Look at the newer text
f act 1 7 Save text as published
j bar 1 8
g act 0 9 Set product active
h act 1 9 Show product on the storefront
z end 2 9`, edges: `s > a > b > k
k > c
k > t
c > d
d > n : [no] @B>R
n > c @T>B
d > e : [yes] @R>R
t > u
u > v @L>T
v > w : [yes]
w > u @R>R
v > f : [no]
e > j @L>T
f > j
j > g > h > z` });

ac('UC-11', 'Manage Suppliers & Purchasing', 'The way of new goods into the stock.',
  ['A receipt with a wrong or repeated serial number is refused as a whole, nothing is saved.', 'The order stays open until everything has arrived.'], '`InventoryService`',
  { lanes: ['Warehouse Staff', 'BotZone API', 'Owner'], laneMin: 206, nodes: `s start 0 0
a dec 0 1 Supplier known?
b act 0 2 Enter supplier
c act 0 3 Enter SKUs, quantities, purchase prices
d act 1 3 Save purchase order as draft
e dec 2 3 Approve?
x flowend 2 4
f act 1 4 Set order to approved
g act 0 5 Count delivered goods, scan serial / IMEI
h dec 1 5 Quantities and serials right?
i act 0 6 Correct the line
j act 1 6 Create receipt, lots, devices, movements
k dec 1 7 Everything received?
l act 1 8 Set order to received
m act 0 7 Wait for the rest
z end 0 8`, edges: `s > a
a > b : [no]
a > c : [yes] @L>L
b > c > d > e
e > x : [not now]
e > f : [yes]
f > g > h
h > i : [no]
i > g
h > j : [yes]
j > k
k > m : [no]
m > g @L>L
k > l : [yes]
l > z` });

ac('UC-12', 'Manage Stock & Adjustments', 'From a counted difference to a corrected stock.',
  ['Two different people are needed.', 'Reserved goods can never be adjusted away.'], '`InventoryService.RequestAdjustment / ApproveAdjustment`',
  { lanes: ['Warehouse Staff', 'BotZone API', 'Owner'], laneMin: 206, nodes: `s start 0 0
a act 0 1 Open stock of a variant
b act 1 1 Show lots, devices and quantities
c act 0 2 Count goods on the shelf
d dec 0 3 Difference?
z end 0 4
e act 0 5 Enter difference and reason
f act 1 5 Save request, stock unchanged
g act 2 5 Check request
h dec 2 6 Approve?
i act 1 6 Close as rejected
j act 2 7 Choose devices (serialized goods)
k dec 1 7 Other person, stock not below reserved?
l act 1 8 Correct lot and devices, write movement
m act 0 7 Show reason, request stays open
y end 0 8`, edges: `s > a > b > c > d
d > z : [no]
d > e : [yes] @L>L
e > f > g > h
h > i : [no]
i > y @L>R
h > j : [yes]
j > k
k > m : [no]
k > l : [yes]
l > y` });

ac('UC-13', 'Process Orders', 'Normal handling of one order by the shop.',
  ['The queue shows for each order the one next step.', 'A prepaid order without money cannot be confirmed; the button offers to record the receipt first.', 'The next figure shows what happens when a delivery fails.'], '`confirm_order`, `handoff`, `shipment_event`',
  { lanes: ['Order Staff / Owner', 'BotZone API', 'Warehouse Staff / Owner'], laneMin: 212, nodes: `s start 0 0
a act 0 1 Choose waiting order
b dec 0 2 Can the order be delivered?
c act 0 3 Cancel order with reason
d act 1 3 Release stock and benefits
x end 1 4
e dec 0 4 COD or money received?
f act 0 5 Record payment (UC-14)
g act 0 6 Confirm order
h act 1 6 Spend benefits, set to confirmed
i act 2 6 Pick and pack reserved devices
j act 2 7 Hand over to carrier
k act 1 7 Ship stock, issue invoice, create parcel
l act 0 7 Enter carrier news
m dec 0 8 Delivered?
n act 0 9 Handle failed delivery
o act 1 8 Start Care, complete paid order
z end 1 9`, edges: `s > a > b
b > c : [no]
c > d > x
b > e : [yes] @R>R
e > f : [no]
f > g
e > g : [yes] @L>L
g > h > i > j > k > l > m
m > o : [yes]
m > n : [no]
o > z
n > z` });

ac('UC-13', 'Failed delivery', 'What happens when the carrier cannot deliver the parcel.',
  ['The order stays _handed_off_; the credit note cancels its value.', 'Only goods in new condition go back into the normal stock.', 'If the order was prepaid, the refund follows as in UC-17.'], '`InspectFailedShipment`, `CloseFailedShipment`',
  { lanes: ['Order Staff', 'Warehouse Staff / Owner', 'Owner', 'BotZone API'], laneMin: 190, nodes: `s start 0 0
a act 0 1 Record failed delivery
b dec 0 2 Try again?
c act 0 3 Set parcel back to in transit
z1 end 0 4
d act 0 5 Record parcel as returned
e act 1 5 Inspect goods and note condition
f act 3 5 Put goods in quarantine
g act 2 6 Close case, decide on restock
h dec 3 6 Condition new and restock chosen?
i act 3 7 Put goods back in stock
j act 3 8 Issue credit note, cancel Care, close parcel
k dec 2 9 Money received before?
z end 3 9
l act 2 10 Refund customer`, edges: `s > a > b
b > c : [yes]
c > z1
b > d : [no] @L>L
d > e > f
f > g @B>T
g > h
h > i : [yes]
h > j : [no] @R>R
i > j
j > k @L>T
k > z : [no]
k > l : [yes]
l > z @R>B` });

ac('UC-14', 'Record Payments', 'Writing down a bank transfer or collected cash.',
  ['The same steps serve both methods; only the check differs.', 'If the order had expired, the money is kept for reconciliation.'], '`CommerceService.Payment / Receipt`',
  { lanes: ['Order Staff / Owner', 'BotZone API'], laneMin: 330, nodes: `s start 0 0
a act 0 1 Open waiting payment
b dec 0 2 Money really received?
x flowend 0 3
c act 0 4 Confirm receipt for the shown amount
d dec 1 4 COD: parcel delivered?
e act 0 5 See reason and wait
f dec 1 5 Amount equals open total?
g dec 1 6 Order still valid?
h act 1 7 Write receipt, divide over lines
i act 1 8 Release stock, order to reconciliation
j dec 0 7 Delivered already?
k act 0 8 Order completes itself
l act 0 9 Continue with confirmation (UC-13)
z end 1 9`, edges: `s > a > b
b > x : [no]
b > c : [yes] @L>L
c > d
d > e : [no]
d > f : [yes or prepaid]
f > e : [no]
f > g : [yes]
g > h : [yes]
g > i : [no] @R>R
h > j
j > k : [yes]
j > l : [no] @L>L
k > z @R>L
l > z
i > z` });

ac('UC-15', 'Manage Invoices', 'Search, look at and export invoices.',
  ['Warehouse and Content Staff have no access to invoices.', 'The export uses exactly the filter of the list.'], '`InvoiceQueryService`, `InvoiceExportService`',
  { lanes: ['Order Staff / Owner', 'Invoices screen', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Set period, status and text
b dec 0 2 More complex rule?
c act 1 2 Open filter dialog, build AND / OR / NOT groups
d act 1 3 Send query
e dec 2 3 Filter valid?
f act 1 4 Show rule to correct
g act 2 5 Compile to SQL, read page and totals
h act 1 5 Show list, count, sums
i dec 0 5 What next?
j act 0 6 Open invoice
k act 2 6 Read items, credit notes, refunds
l act 1 7 Show invoice details
y end 0 7
m act 0 8 Choose Excel and / or PDF
n act 2 8 Take snapshot, create files
o act 1 9 Save file on the computer
z end 0 9`, edges: `s > a > b
b > c : [yes]
c > d
b > d : [no]
d > e
e > f : [no] @B>R
f > a @L>R
e > g : [yes] @R>R
g > h > i
i > j : [look]
i > m : [export] @L>L
j > k
k > l @B>R
l > y
m > n
n > o @B>R
o > z` });

ac('UC-16', 'Manage Promotions', 'Creating or revising a promotion.',
  ['The preview uses the same rules as the shop, so the Owner sees the effect before saving.', 'A stopped promotion stays visible in old orders.'], '`PromotionCommands.cs`, `PromotionsView`',
  { laneMin: 200, lanes: ['Owner', 'Promotions screen', 'BotZone API'], nodes: `s start 0 0
a act 0 1 New promotion or revise one
b dec 0 2 Kind?
v act 0 3 Voucher: code, value, minimum order
o act 0 4 Order discount: up to 10 bill tiers
p act 0 5 Product discount: value, products
c act 1 4 Enter dates and limits
d act 1 5 Show effect on example amounts
e dec 0 6 Satisfied?
f act 1 6 Send promotion
g dec 2 6 Values, dates, limits valid?
h act 1 7 Mark wrong field
i act 2 8 Save new version with tiers and targets
j act 2 9 Use it in every new quote
z end 1 9`, edges: `s > a > b
b > v : [voucher]
b > o : [order] @L>L
b > p : [product] @R>R %0.12
v > c @R>T
o > c
p > c @R>L
c > d
d > e @B>T
e > a : [no] @L>L
e > f : [yes]
f > g
g > h : [no] @B>R
h > e @L>B
g > i : [yes] @R>R
i > j > z` });

ac('UC-17', 'Handle Returns & Refunds', 'The complete handling of a return with four responsible parties.',
  ['A refused parcel goes back to the customer with a tracking number.', 'The refund follows the original way of payment.'], '`AfterSalesService`, `AfterSalesFinance`',
  { lanes: ['Order Staff', 'Warehouse Staff', 'Owner', 'BotZone API'], laneMin: 184, nodes: `s start 0 0
a act 0 1 Check reason and photos
b dec 0 2 Accept request?
n act 0 3 Refuse with a note
c act 1 2 Receive parcel
q act 3 2 Put goods in quarantine
d act 1 3 Inspect goods
e dec 1 4 Eligible?
f act 0 4 Send goods back, note tracking number
z1 end 0 5
g act 2 4 Approve return
h act 3 4 Issue credit note, restore points
i dec 3 5 New condition and restock chosen?
j act 3 6 Put goods back in stock
k dec 2 6 Anything to refund?
l act 2 7 Execute refund
m act 3 7 Pay back to original source, notify customer
o act 3 8 Close case
z end 3 9`, edges: `s > a > b
b > c : [yes]
b > n : [no]
n > z1 @L>L
c > q
q > d @B>R
d > e
e > f : [no]
f > z1
e > g : [yes]
g > h > i
i > j : [yes]
i > k : [no] @L>T
j > k
k > l : [yes]
k > o : [no] @L>L
l > m > o > z` });

ac('UC-18', 'Handle Trade-ins', 'Buying a used device from a customer.',
  ['For a device sent by post the parcels are tracked in both directions and photos are required.', 'If the customer does not answer in time, staff contact them and quote again.'], '`AfterSalesTradeIn.cs`',
  { lanes: ['Customer', 'Warehouse Staff', 'Order Staff', 'Owner'], laneMin: 184, nodes: `s start 0 0
a act 0 1 Describe device, choose shop or post
b act 0 2 Bring or send device
c act 1 2 Receive device
d act 1 3 Check grade, functions, activation lock
e act 2 3 Enter price and expiry date
f dec 2 4 Above price cap or no cap?
g act 3 4 Approve quote
h dec 0 5 Accept price in time?
l act 2 5 Contact customer
i act 1 6 Give device back
y end 2 6
j act 2 7 Finish trade-in
k act 2 8 Book store credit for the customer
z end 3 8`, edges: `s > a > b > c > d > e > f
f > g : [yes]
g > h @B>T
f > h : [no] @L>T
h > l : [no answer]
l > e @R>R
h > i : [rejected] @B>L
h > j : [accepted] @L>L
i > y
j > k > z` });

ac('UC-18', 'Handle BotZone Care', 'Repair, replacement or refund of a device under Care.',
  ['The Owner is only needed when the device cannot be repaired.', 'The customer sees each step in the account.'], '`AfterSalesWarranty.cs`',
  { lanes: ['Order Staff', 'Warehouse Staff', 'Owner', 'BotZone API'], laneMin: 184, nodes: `s start 0 0
a act 0 1 Receive device from customer
b act 3 1 Move device to service
c act 1 2 Inspect fault
d dec 1 3 Covered hardware fault?
r act 2 3 Reject claim with reason
e dec 1 4 Repairable?
f act 1 5 Repair and test device
g dec 2 4 Same SKU in stock?
h act 2 5 Approve replacement
i act 1 6 Hand out new device
j act 3 7 Move old device to quarantine, Care to new device
k act 2 8 Refund net price
l act 3 8 Issue credit note and refund
m act 0 9 Return device or explain result, close claim
z end 0 10`, edges: `s > a > b
b > c @B>R
c > d
d > r : [no]
d > e : [yes]
e > f : [yes]
e > g : [no]
g > h : [yes]
g > k : [no] @R>R
h > i @B>R
i > j @B>L
k > l
f > m @L>T
j > m @R>R
l > m @B>R
r > m @R>R
m > z` });

ac('UC-19', 'Manage Customers & Loyalty', 'Helping a customer at the counter; booking points in the background.',
  ['The search accepts name, phone or email.', 'The right lane runs by itself; no staff member books points by hand.'], '`CustomerAccounts.Create`, `LocalWorker`',
  { lanes: ['Order Staff / Owner', 'BotZone API', 'Background worker'], laneMin: 214, nodes: `s start 0 0
t time 2 0 Every 10 seconds
a act 0 1 Search customer
b dec 1 1 Found?
w act 2 1 Find completed orders, 14 days after delivery
c act 0 2 Enter name, phone, optional email
d dec 1 2 Phone and email unused?
x dec 2 2 Open return?
e act 0 3 Use the customer that exists
y act 2 3 Book points: net amount × tier factor
f act 1 4 Create customer with points and credit account
q flowend 2 4
g act 1 5 Show orders, points, credit, cases
h dec 0 5 Order for the customer?
i act 0 6 Place order (UC-05)
z end 1 6`, edges: `s > a > b
b > c : [no]
b > g : [yes] @R>R
c > d
d > e : [no] @B>R
d > f : [yes] @R>R
e > g @B>T
f > g > h
h > i : [yes]
h > z : [no] @L>B
i > z
t > w > x
x > q : [yes] @R>R
x > y : [no]
y > q` });

ac('UC-20', 'View Statistics & Reports', 'Choosing a report, reading it and going down to the single invoice.',
  ['The figures always show the period they belong to.', 'Order Staff get the same screen, limited to their own invoices.'], '`ReportsView`, `OperationalReportsView`',
  { lanes: ['Staff', 'Reports screen', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Open statistics or operational reports
b act 1 1 Show the tabs allowed for the role
c act 0 2 Choose period, grouping and measures
d dec 2 2 Role allowed?
n act 1 3 Show "no access"
y flowend 0 3
e dec 2 4 Order Staff?
f act 2 5 Limit to own invoices
g act 2 6 Calculate from one read-only snapshot
h act 1 6 Show totals, table and chart
i dec 0 6 What next?
j act 1 7 Open the invoices behind a figure, or export to Excel / PDF
z end 0 8`, edges: `s > a > b
b > c @B>T
c > d @R>L
d > n : [no] @B>R
n > y
d > e : [yes] @R>R
e > f : [yes]
e > g : [no] @R>R
f > g > h > i
i > c : [other period] @L>L
i > j : [details] @T>T
i > z : [done] @B>T
j > z @B>R` });

ac('UC-21', 'Manage Home Page & Media', 'Editing, previewing and publishing the home page.',
  ['The draft can be saved as often as needed without changing the live page.', 'A picture must be uploaded before a block can use it.'], '`LandingService`, `MediaService`',
  { lanes: ['Content Staff', 'BotZone API', 'Storefront'], laneMin: 214, nodes: `s start 0 0
a act 0 1 Open draft of the home page
b dec 0 2 New picture needed?
c act 0 3 Upload picture or 3D model
d act 1 3 Check type and size, store file
e act 0 4 Edit blocks in VI and EN
f dec 1 4 Newer draft saved by someone else?
g act 0 5 Compare and take over changes
h act 1 6 Save draft, revision + 1
i act 0 6 Open preview
j act 1 7 Create one-time link, 10 minutes
k act 2 7 Show draft as a real page
l dec 0 8 Page right?
m act 0 9 Publish
n act 1 9 Check blocks, create new version
o act 2 9 Show new home page to all visitors
z end 2 10`, edges: `s > a > b
b > c : [yes]
b > e : [no] @L>L
c > d
d > e @B>T
e > f
f > g : [yes] @B>R
g > e @T>B
f > h : [no] @R>R
h > i
i > j @B>L
j > k
k > l @B>R
l > e : [no] @L>L
l > m : [yes]
m > n > o > z` });

ac('UC-22', 'Administer Staff, Settings & Audit', 'Changing a role or a business rule, both with a reason and a trace.',
  ['A settings change is valid for new quotes at once; existing orders keep their amounts.', 'The audit log cannot be changed, not even by the Owner: the table refuses updates and deletions.'], '`update_staff`, `save_settings`, `audit_events`',
  { lanes: ['Owner', 'BotZone API'], laneMin: 330, nodes: `s start 0 0
a dec 0 1 What to do?
b act 0 2 Change role or switch account off, give reason
c dec 1 2 Another active Owner remains?
x1 flowend 1.91 2
e act 1 3 Save profile, end sessions of this person
d act 0 4 Change policy, exchange rate, shop data or trade-in prices, give reason
f dec 1 4 Values valid and version current?
x2 flowend 1.91 4
h act 1 5 Save setting as new version
i act 1 6 Write audit event
j act 0 7 Filter by person, action, date
k act 1 7 Show who changed what, before and after
z end 0 8`, edges: `s > a
a > b : [staff]
a > d : [settings] @L>L
a > j : [audit log] @R>R
b > c
c > x1 : [no: refused]
c > e : [yes]
e > i @L>L
d > f
f > x2 : [no: reload]
f > h : [yes]
h > i > k
j > k
k > z @B>R` });

ac('UC-23', 'View Dashboard & Work Queue', 'From sign-in to the first piece of work.',
  ['Every role has its own start screen.', 'After finishing a task the list is loaded again.'], '`MainForm.NavigateAsync`, `ReadService.Overview`',
  { lanes: ['Staff', 'Windows application', 'BotZone API'], nodes: `s start 0 0
a act 0 1 Sign in (UC-01)
b act 1 1 Choose start screen by role
c act 2 1 Collect figures and open tasks for the role
d dec 1 2 Answer received?
e act 1 3 Keep old data, offer retry
f act 1 4 Show figures and tasks, grouped by next step
g dec 0 5 Task waiting?
h act 0 6 Choose task
i act 1 6 Open the screen with the right filter
j act 0 7 Do the work (UC-10 to UC-22)
z end 0 8`, edges: `s > a > b > c
c > d @B>R
d > e : [no]
e > c @R>B
d > f : [yes] @L>L
f > g @B>R
g > h : [yes]
g > z : [no] @L>L
h > i
i > j @B>R
j > c : [next task] @B>R` });

ac('', 'Background worker', 'The jobs that run without a user.',
  ['The worker is part of the API process and starts with it.', 'Business jobs run in one transaction; every mail or notification has its own.'], '`LocalWorker.cs`',
  { lanes: ['Background worker', 'Mail server'], laneMin: [520, 170], nodes: `t time 0 0 Every 10 seconds
a act 0 1 Expire pending orders, release stock and benefits
b act 0 2 Book loyalty points of finished orders
c act 0 3 Mark expired trade-in quotes
d dec 0 4 Outbox event waiting? (at most 10 per run)
z end 0.14 5
e act 0 5 Lease event for 2 minutes
f dec 0 6 Kind?
g act 1 6 Send mail
h act 0 7 Write notification for the customer
i dec 0 8 Successful?
j act 0 9 Mark as completed
k dec 0.79 8 5th attempt?
l act 0.79 9 Mark as failed
m act 0.79 7 Try later: 30 s, 60 s, 120 s …`, edges: `t > a > b > c > d
d > z : [no] @L>T
d > e : [yes]
e > f
f > g : [email]
f > h : [notification]
h > i
g > i @B>T
i > j : [yes]
i > k : [no]
k > l : [yes]
k > m : [no] @T>B
j > d @L>L
m > d @R>R
l > d @R>R` });
