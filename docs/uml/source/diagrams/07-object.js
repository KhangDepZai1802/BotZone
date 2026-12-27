chapter(7, 'Object diagrams', 'Object diagram', [
  'An object diagram is a **photograph of the running system**: it shows real objects with their values at one moment. It uses the classes of chapter 6.',
  'The first four figures show data that exists in the BotZone database (the demo data of the project; phone numbers and addresses are left out). The last figure shows an object tree in the memory of the API.',
  'The title of an object is written `name: Class` and underlined. A line between two objects is a link, that is an instance of an association.'],
  () => graph({ tag: 'object', name: 'Notation', gx: 130, gy: 26, margin: 18, stretch: false, nodes: { A: { name: 'order: Order', obj: 1, a: ['orderStatus = "completed"', 'totalVnd = 30 200 000'] }, B: { name: 'invoice: Invoice', obj: 1, a: ['lifecycle = "issued"'] } }, cols: [['A'], ['B']], edges: ['A -- B : link'] }));
const O = (name, tint, a) => ({ name, obj: 1, tint, a });
const of = (title, uc, text, points, src, spec) => fig({ title, uc, text, points, src, max: 1.05, draw: () => graph({ tag: 'object', name: title, margin: 18, stretch: false, ...spec }) });

of('A completed order', ['UC-05', 'UC-06', 'UC-13', 'UC-14', 'UC-15', 'UC-16'], 'Order BZ261022-006 on 24 October 2026, after the delivery.',
  ['Total: 31 700 000 − 2 000 000 (voucher) + 500 000 (Care) = 30 200 000 VND. Attempt, receipt and invoice show the same amount.', 'The payment came less than five minutes after the order, inside the 15 minutes for card payments.', 'The Care line refers to the device line as its parent. Its entitlement starts one year later, when the standard warranty ends.'],
  'tables `orders`, `order_items`, `payment_receipts`, `shipments`, `invoices`',
  { gx: 74, gy: 30, maxStretch: 60, nodes: {
    cu: O('customer: User', 'amber', ['name = "Đỗ Thanh Khang"']), st: O('nv01: StaffProfile', 'amber', ['staffCode = "NV01"', 'role = "order_staff"']), pr: O('lendoi18: Promotion', 'violet', ['codeNormalized = "LENDOI18"', 'kind = "voucher"']), rd: O('use: PromotionRedemption', 'violet', ['amountVnd = 2 000 000', 'status = "consumed"']),
    o: O('order: Order', 'blue', ['orderNo = "BZ261022-006"', 'orderStatus = "completed"', 'paymentMethod = "visa"', 'totalVnd = 30 200 000', 'createdAt = 2026-10-22 11:08', 'expiresAt = 2026-10-22 11:23', 'deliveredAt = 2026-10-24']),
    l1: O('line1: OrderItem', 'blue', ['lineType = "product"', 'snapshot = "iPhone 18 Pro, Burgundy, 256GB"', 'quantity = 1', 'unitPriceVnd = 31 700 000', 'voucherDiscountVnd = 2 000 000', 'netAmountVnd = 29 700 000']), l2: O('line2: OrderItem', 'blue', ['lineType = "warranty"', 'snapshot = "BotZone Care · iPhone 18 Pro"', 'quantity = 1', 'netAmountVnd = 500 000']),
    at: O('attempt: PaymentAttempt', 'teal', ['method = "visa"', 'status = "success"', 'requestedAmountVnd = 30 200 000']), rc: O('receipt: PaymentReceipt', 'teal', ['tenderKind = "cash_demo"', 'amountVnd = 30 200 000', 'receivedAt = 2026-10-22 11:12:58']), sh: O('parcel: Shipment', 'teal', ['trackingNo = "GHN8497606587"', 'status = "delivered"']),
    iv: O('invoice: Invoice', 'green', ['invoiceNo = "BZ-HD-2026-00796"', 'lifecycle = "issued"', 'issuedAt = 2026-10-23', 'subtotalVnd = 32 200 000', 'discountTotalVnd = 2 000 000', 'grandTotalVnd = 30 200 000']), en: O('care: WarrantyEntitlement', 'rose', ['state = "active"', 'startsOn = 2027-10-24', 'endsOn = 2028-10-24', 'used = false']), pv: O('plan: WarrantyPlanVersion', 'rose', ['versionNo = 1', 'termMonths = 12', 'feeVnd = 500 000']) },
    cols: [['cu', 'st', 'pr', 'rd'], ['iv', 'o', 'sh'], ['at', 'rc', 'l1'], ['pv', 'en', 'l2']],
    edges: ['cu -- o : customer', 'st -- o : responsible', 'pr -- rd', 'rd -- o', 'iv -- o', 'o -- sh', 'o -- at', 'at -- rc', 'o -- rc', 'o -- l1', 'l1 -- l2 : parent', 'o -- l2 : @RB>B', 'l2 -- en', 'en -- pv'] });

of('The way of one device', ['UC-11', 'UC-12', 'UC-13'], 'Where the device of order BZ261022-006 came from.',
  ['Following the links from right to left leads from the sold device back to the supplier.', 'All 21 devices of this delivery are sold, so the lot shows `qtyOnHand = 0`.', 'The purchase price is stored in the lot; the profit of the order can be calculated from it.'],
  'tables `purchase_orders`, `goods_receipts`, `inventory_lots`, `inventory_units`, `inventory_allocations`',
  { gx: 74, gy: 36, nodes: {
    su: O('minhPhat: Supplier', 'amber', ['code = "NCC-MINHPHAT"']), po: O('order: PurchaseOrder', 'amber', ['code = "PO-202610-02"', 'status = "received"', 'createdAt = 2026-09-20']), pi: O('poLine: PurchaseOrderItem', 'amber', ['quantity = 21', 'unitCostVnd = 28 890 000']), gr: O('receipt: GoodsReceipt', 'amber', ['receiptNo = "GR-202610-02"', 'receivedAt = 2026-09-28']), gi: O('grLine: GoodsReceiptItem', 'amber', ['receivedQty = 21', 'unitCostVnd = 28 890 000']),
    wh: O('main: Warehouse', 'grey', ['code = "MAIN"']), lo: O('lot: InventoryLot', 'green', ['unitCostVnd = 28 890 000', 'qtyOnHand = 0', 'qtyReserved = 0']), va: O('variant: ProductVariant', 'blue', ['options = "Burgundy, 256GB"', 'priceVnd = 31 700 000', 'trackingMode = "serialized"']),
    un: O('device: InventoryUnit', 'green', ['conditionStatus = "new"', 'custodyStatus = "shipped"']), se: O('serial: InventoryIdentifier', 'green', ['kind = "serial"', 'normalizedValue = "2JZG0AYXRX"']), im: O('imei: InventoryIdentifier', 'green', ['kind = "imei"', 'normalizedValue = "356727377636566"']), mv: O('out: StockMovement', 'rose', ['kind = "ship"', 'quantityDelta = −1', 'createdAt = 2026-10-23']), al: O('allocation: InventoryAllocation', 'violet', ['state = "shipped"', 'costVnd = 28 890 000']), li: O('line1: OrderItem', 'blue', ['order = BZ261022-006']) },
    cols: [['su', 'po', 'gr'], ['va', 'pi', 'gi'], ['wh', 'lo', 'mv'], ['se', 'un', 'im'], ['li', 'al']],
    edges: ['su -- po', 'po -- pi', 'po -- gr', 'gr -- gi', 'pi -- gi', 'pi -- va', 'gi -- lo', 'wh -- lo', 'va -- lo', 'lo -- un', 'un -- se', 'un -- im', 'lo -- mv', 'un -- mv', 'un -- al', 'al -- li'] });

of('A completed trade-in', ['UC-09', 'UC-18', 'UC-19'], 'A customer sold a used phone to the shop at the counter on 30 October 2026.',
  ['One request, one device, one inspection and one accepted quote.', 'The credit of 3 150 000 VND was booked on the store credit account. The customer has spent a part of it since; 450 000 VND are left.', 'Reception in the shop needs no parcel objects.'],
  'tables `trade_in_requests`, `trade_in_items`, `trade_in_quotes`, `store_credit_entries`',
  { gx: 84, gy: 40, nodes: {
    cu: O('customer: User', 'amber', ['name = "Nguyễn Minh Anh"']), ac: O('credit: StoreCreditAccount', 'green', ['balanceVnd = 450 000']), en: O('booking: StoreCreditEntry', 'green', ['kind = "trade_in"', 'deltaVnd = +3 150 000']),
    rq: O('request: TradeInRequest', 'violet', ['receptionMethod = "store"', 'state = "completed"', 'createdAt = 2026-10-30']), it: O('phone: TradeInItem', 'violet', ['internalCode = "DEMO-TI-001"', 'identifier = "000TRADEINP13001"', 'state = "completed"']), ins: O('check: TradeInInspection', 'violet', ['assessedCondition: grade = "B"', 'hardware = passed', 'activationLock = false']),
    qu: O('quote: TradeInQuote', 'blue', ['versionNo = 1']), qi: O('offer: TradeInQuoteItem', 'blue', ['offeredVnd = 3 150 000', 'decision = "accepted"']), st: O('nv01: StaffProfile', 'amber', ['staffCode = "NV01"', 'role = "order_staff"']) },
    grid: { cu: [0, 0], rq: [1, 0], qu: [2, 0], st: [3, 0], it: [1, 1], qi: [2, 1], ac: [0, 1], en: [2, 2], ins: [1, 2] },
    edges: ['cu -- rq', 'cu -- ac', 'rq -- it', 'rq -- qu', 'qu -- st : quoted and approved by', 'qu -- qi', 'it -- qi', 'it -- ins', 'qi -- en', 'ac -- en : @B>L', 'it -- en : @RB>TL'] });

of('Home page versions', ['UC-21'], 'The home page on 13 November 2026 after two publications.',
  ['The draft and the live version are separate objects, so editing never changes the live page.', 'Version 2 is live because its publication is the newest one.', 'Version 1 is still complete and could be restored.'],
  'tables `landing_drafts`, `landing_versions`, `landing_publications`',
  { gx: 104, gy: 44, nodes: {
    pg: O('home: LandingPage', 'blue', ['slug = "home"']), dr: O('draft: LandingDraft', 'amber', ['revision = 3', 'sections = [hero, duo, collection, benefits]']), v1: O('v1: LandingVersion', 'grey', ['versionNo = 1', 'createdAt = 2026-11-13 08:20']), v2: O('v2: LandingVersion', 'green', ['versionNo = 2', 'createdAt = 2026-11-13 11:12']),
    p1: O('first: LandingPublication', 'grey', ['publishedAt = 2026-11-13 08:20']), p2: O('current: LandingPublication', 'green', ['publishedAt = 2026-11-13 11:12']), ed: O('cms01: StaffProfile', 'amber', ['staffCode = "CMS01"', 'role = "content_staff"']) },
    grid: { ed: [0, 0], dr: [1, 0], pg: [0, 1], v1: [1, 1], p1: [2, 1], v2: [1, 2], p2: [2, 2] },
    edges: ['ed -- dr : last edited by', 'pg -- dr : @R>L', 'pg -- v1', 'pg -- v2 : @B>L', 'v1 -- p1', 'v2 -- p2'] });

of('Filter tree of an invoice search', ['UC-15'], 'The objects behind the filter “issued AND (total ≥ 20 000 000 OR NOT paid)” in October 2026.',
  ['The dialog of the Windows application sends this tree as JSON; the API creates these objects from it.', 'The tree has three levels below the query and five conditions and groups, well inside the limits (4 levels, 30 conditions).', 'Each object is translated into one part of the SQL condition.'],
  '`src/BotZone.Contracts/Invoices.cs`, `InvoicePredicateBuilder`',
  { gx: 74, gy: 44, nodes: {
    q: O('query: InvoiceQuery', 'green', ['fromInclusive = "2026-10-01"', 'toExclusive = "2026-11-01"', 'page = 1', 'pageSize = 20']), so: O('newest: InvoiceSort', 'green', ['field = "issuedAt"', 'direction = "desc"']), g1: O('all: InvoiceGroupFilter', 'violet', ['logic = "AND"']), r1: O('issued: InvoiceRuleFilter', 'blue', ['field = "lifecycle"', 'op = "="', 'value = "issued"']), g2: O('any: InvoiceGroupFilter', 'violet', ['logic = "OR"']),
    r2: O('large: InvoiceRuleFilter', 'blue', ['field = "grandTotalVnd"', 'op = ">="', 'value = "20000000"']), n: O('not: InvoiceNotFilter', 'violet', []), r3: O('paid: InvoiceRuleFilter', 'blue', ['field = "paymentStatus"', 'op = "="', 'value = "paid"']) },
    grid: { q: [0, 0], so: [0, 1], g1: [1, 0], r1: [1, 1], g2: [2, 0], r2: [2, 1], n: [3, 0], r3: [3, 1] },
    edges: ['q -- g1 : filter', 'q -- so : sort', 'g1 -- r1 : child', 'g1 -- g2 : child', 'g2 -- r2 : child', 'g2 -- n : child', 'n -- r3 : child'] });
