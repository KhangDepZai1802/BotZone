chapter(6, 'Class diagrams', 'Class diagram', [
  'A class diagram shows the **building blocks** of the program: classes with their attributes and operations and the relations between them.',
  'Figure 6.1 is the domain model in business words. The next figures show the entity classes of the backend in detail, one figure per subject area. Their attributes and relations are read from the C# source, so they are the real ones. The last figures show the classes that do the work: services, invoice filter and the Windows application.',
  'To keep the entity figures readable, the key attribute `id` and the foreign keys that are already drawn as a line are left out. Entity classes have no operations of their own; the operations are in the service classes. A grey class belongs to another figure.'],
  () => graph({ tag: 'class', name: 'Notation', gx: 118, gy: 26, margin: 18, stretch: false, nodes: { A: { name: 'Class', a: ['+ attribute: type', '+ optional: type [0..1]'], m: ['+ operation(): type'] }, B: { name: 'Part', a: ['+ attribute: type'] }, C: { name: 'OtherClass', tint: 'grey' }, D: { name: 'AbstractClass', abstract: 1 }, E: { name: 'Subclass' } }, cols: [['A'], ['B', 'C'], ['D'], ['E']], edges: ['A *-- B : is part of|1|*', 'A -- C : association|0..1|*', 'D <|-- E : is a kind of', 'E ..> C : uses @B>R'] }));

// Entity figures: attributes, relations and multiplicities come from MODEL (the C# source).
const FKX = { 'GoodsReceiptItem.GoodsReceipt': 'ReceiptId', 'InvoiceItem.InvoiceItemNavigation': 'ParentInvoiceItemId', 'OrderItem.OrderItemNavigation': 'ParentItemId', 'LandingPublication.LandingVersion': 'VersionId', 'StockMovement.InventoryLot': 'LotId', 'StockMovement.InventoryUnit': 'UnitId', 'TradeInQuoteItem.TradeInItem': 'ItemId', 'TradeInQuoteItem.TradeInQuote': 'QuoteId', 'InvoiceItem.ProductVariant': 'VariantId', 'OrderItem.ProductVariant': 'VariantId', 'ProductMedium.ProductVariant': 'VariantId', 'TradeInItem.ProductVariant': 'VariantId' };
const SKIPNAV = new Set(['Invoice.OrderNavigation']), MANY = new Set(['Address.User']);
const lc = s => s[0].toLowerCase() + s.slice(1);
function fkOf(c, n) { const ids = MODEL[c].attrs.map(a => a.name), k = FKX[`${c}.${n.name}`]; if (k) return k; const b = n.name.replace(/Navigation$/, ''); return [n.name + 'Id', b, b + 'Id'].find(v => ids.includes(v)) || null; }
/** o: main (columns of ids; a leading "~" marks a grey class), whole {child: parent}, hide [Class.nav], hint {'Child.nav': '@..'}, role {'Child.nav': label}, extra [edges] */
function entities(o) {
  const nodes = {}, grey = new Set(), all = o.cols ? o.cols.flat() : Object.keys(o.grid), used = new Set(), edges = [], fkDrawn = {};
  const clean = s => s.replace('~', ''); for (const r of all) if (r[0] === '~') grey.add(clean(r));
  const ids = all.map(clean); const hide = new Set(o.hide || []);
  for (const c of ids) if (!MODEL[c]) warn('no such entity ' + c);
  for (const c of ids) for (const n of MODEL[c]?.navs || []) {
    const key = `${c}.${n.name}`; if (!ids.includes(n.type) || SKIPNAV.has(key) || (grey.has(c) && grey.has(n.type))) continue; const fk = fkOf(c, n); if (!fk || hide.has(key)) continue;
    used.add(key); (fkDrawn[c] ||= new Set()).add(fk); const f = MODEL[c].attrs.find(a => a.name === fk), opt = n.opt || f.opt;
    const back = MODEL[n.type].navs.filter(b => b.type === c && !fkOf(n.type, b)), same = MODEL[c].navs.filter(b => b.type === n.type && !SKIPNAV.has(`${c}.${b.name}`));
    const one = !MANY.has(key) && (same.length > 1 ? back.some(b => b.name.endsWith(n.name)) : back.length > 0), part = o.whole?.[c] === n.type || o.whole?.[c] === n.name;
    const base = n.name.replace(/Navigation$/, ''), role = o.role?.[key] ?? (base === n.type || n.type.endsWith(base) || ['ProductVariant', 'OrderItem', 'InvoiceItem'].includes(base) ? '' : lc(base));
    edges.push(`${n.type} ${part ? '*--' : '--'} ${c} : ${role}|${opt ? '0..1' : '1'}|${one ? '0..1' : '*'} ${o.hint?.[key] || ''}`.trim());
  }
  for (const k of Object.keys(o.hint || {})) if (!used.has(k)) warn('hint without relation ' + k);
  for (const c of ids) nodes[c] = grey.has(c) ? { name: c, tint: 'grey', minh: o.tall?.[c] } : { name: c, tint: o.tint || 'blue', st: o.st?.[c], a: MODEL[c].attrs.filter(a => a.name !== 'Id' && !fkDrawn[c]?.has(a.name) && !(o.drop || []).includes(`${c}.${a.name}`)).map(a => `+ ${lc(a.name)}: ${a.type.replace('DateTimeOffset', 'DateTime')}${a.opt ? ' [0..1]' : ''}`) };
  for (const [c, add] of Object.entries(o.add || {})) nodes[c].a.unshift(...add);
  const place = o.cols ? { cols: o.cols.map(c => c.map(clean)) } : { grid: Object.fromEntries(Object.entries(o.grid).map(([k, v]) => [clean(k), v])) };
  return graph({ tag: 'class', name: o.name, nodes, ...place, gx: o.gx ?? 74, gy: o.gy ?? 26, margin: 16, edges: [...edges, ...(o.extra || [])], groups: o.groups, maxStretch: o.maxStretch ?? 60, bend: o.bend, lw: o.lw, stretch: o.stretch });
}
const ef = (title, uc, text, points, src, spec) => fig({ title, uc, text, points, src, max: 1.05, draw: () => (Array.isArray(spec) ? spec : [spec]).map(s => entities({ name: title, ...s })) });

fig({
  title: 'Domain model', uc: ['UC-01', 'UC-04', 'UC-05', 'UC-06', 'UC-10', 'UC-11', 'UC-13', 'UC-14', 'UC-15', 'UC-16', 'UC-17', 'UC-18', 'UC-21'], kind: 'Class diagram (domain model)', max: 1.05,
  text: 'The most important things of the shop and how they belong together, without technical details.',
  points: ['The order is the centre: payment, parcel, invoice, return and Care all start from it.', 'Goods can be followed from the supplier to the single device that a customer bought.', 'The detailed classes are shown in the figures 6.2 to 6.13.'],
  src: '`src/BotZone.Infrastructure/Data/Entities`',
  draw: () => { const n = (name, tint, a) => ({ name, tint, a, minw: 104 }); return graph({ tag: 'class', name: 'BotZone domain model', gx: 84, gy: [34, 52, 34, 34], margin: 18, stretch: false, maxStretch: 0, nodes: {
    Cat: n('Category', 'green'), Prod: n('Product', 'green', ['name (VI, EN)', 'status']), Var: n('Product variant', 'green', ['SKU', 'price', 'options']), Promo: n('Promotion', 'violet', ['kind', 'value', 'period']),
    Cart: n('Cart', 'blue'), Cust: n('Customer', 'amber', ['name', 'phone', 'points', 'store credit']), Staff: n('Staff member', 'amber', ['code', 'role']),
    Item: n('Order item', 'blue', ['quantity', 'price', 'discounts']), Order: n('Order', 'blue', ['number', 'status', 'payment method', 'total']), Pay: n('Payment receipt', 'teal', ['amount', 'method']), Ship: n('Shipment', 'teal', ['tracking number', 'status']),
    Inv: n('Invoice', 'teal', ['number', 'total']), CN: n('Credit note', 'rose', ['number', 'total']), Ref: n('Refund', 'rose', ['amount', 'status']), Ret: n('Return request', 'rose', ['reason', 'state']),
    Care: n('Care entitlement', 'violet', ['start', 'end', 'used']), Claim: n('Warranty claim', 'violet', ['damage', 'state']), TI: n('Trade-in request', 'violet', ['reception', 'state']), Dev: n('Device (inventory unit)', 'grey', ['serial / IMEI', 'condition', 'custody']), Lot: n('Inventory lot', 'grey', ['cost', 'quantity']), PO: n('Purchase order', 'grey', ['number', 'status']), Sup: n('Supplier', 'grey', ['name', 'contact']) },
    grid: { Cat: [0, 0], Prod: [1, 0], Var: [2, 0], Lot: [3, 0], PO: [4, 0], Sup: [5, 0], Promo: [0, 1], Item: [2, 1], Dev: [3, 1], TI: [4, 1], Cart: [0, 2], Order: [2, 2], Care: [3, 2], Claim: [4, 2], Cust: [0, 3], Pay: [2, 3], Ship: [3, 3], Ret: [4, 3], Staff: [0, 4], Inv: [2, 4], CN: [3, 4], Ref: [4, 4] },
    edges: ['Cat -- Prod : groups|1|*', 'Prod *-- Var : is sold as|1|*', 'Lot -- Var : holds|*|1', 'PO -- Lot : delivers|1|*', 'Sup -- PO : receives|1|*', 'Var -- Item : is ordered in|0..1|* @B>T', 'Order *-- Item : consists of|1|1..* @T>B', 'Lot *-- Dev : contains|1|*', 'Item -- Dev : is filled with|0..1|*', 'TI -- Dev : brings in|0..1|*', 'Promo -- Item : lowers price of|*|*', 'Cart -- Var : contains|*|* @R>L', 'Cust -- Cart : has|1|0..1 @T>B', 'Cust -- Order : places|1|* @R>L', 'Staff -- Order : is responsible for|0..1|* @R>LB', 'Order -- Care : may include|1|*', 'Care -- Claim : is used by|1|*', 'Order -- Pay : is paid by|1|*', 'Order -- Ship : is sent in|1|* @RB>LT', 'Order -- Ret : may lead to|1|* @RB>TL', 'Order -- Inv : is billed by|1|0..1 @LB>L', 'Inv -- CN : is corrected by|1|*', 'CN -- Ref : is paid back by|0..1|*', 'Ret -- CN : leads to|0..1|* @LB>TR'] }); },
});

ef('Accounts, benefits and cart', ['UC-01', 'UC-03', 'UC-04', 'UC-08', 'UC-19', 'UC-22'], 'A user is either a customer or a staff member. The profile class decides which.',
  ['The one-to-one classes keep the balance; their entry classes keep every single change.', '`User` inherits the sign-in attributes (email, password hash, lock) from ASP.NET Core Identity.', 'The wishlist is a direct many-to-many relation (table `wishlists`).'],
  '`User.cs`, `CustomerProfile.cs`, `StaffProfile.cs`, `Cart.cs`, `LoyaltyAccount.cs`, `IdentityMapping.cs`',
  { gx: [72, 78, 72], gy: 26, cols: [['StaffProfile', 'CustomerProfile', 'Address', 'AuthSession'], ['User', '~Product', 'Notification'], ['LoyaltyAccount', 'StoreCreditAccount', 'Cart'], ['LoyaltyEntry', 'StoreCreditEntry', 'CartItem', '~ProductVariant']], add: { User: ['+ email: string', '+ emailConfirmed: bool', '+ passwordHash: string [0..1]', '+ lockoutEnd: DateTime [0..1]', '+ accessFailedCount: int'] },
    whole: { StaffProfile: 'User', CustomerProfile: 'User', LoyaltyEntry: 'User', StoreCreditEntry: 'User', CartItem: 'Cart', LoyaltyAccount: 'User', StoreCreditAccount: 'User' }, drop: ['AuthSession.UserId'], role: { 'LoyaltyEntry.User': '', 'StoreCreditEntry.User': '', 'Notification.RecipientUser': 'recipient', 'Cart.Customer': '' }, extra: ['User -- AuthSession : |1|* @LB>R', 'User -- Product : wishlist|*|*'], hide: ['Cart.AppliedPromotionVersion'] });

ef('Product catalogue', ['UC-02', 'UC-03', 'UC-10'], 'A product has texts in two languages, several variants, pictures and technical attributes.',
  ['Price, SKU and warranty belong to the variant, because each colour and storage size has its own.', '`trackingMode` decides whether single devices with serial numbers or only quantities are managed.', '`VariantStock` is a database view: stock on hand minus reserved goods.'],
  '`Product.cs`, `ProductVariant.cs`, `ProductTranslation.cs`, `ProductMedium.cs`, `VariantStock.cs`',
  { gx: 84, tint: 'green', cols: [['Category', 'AttributeDefinition', 'ProductAttributeValue'], ['Product', 'ProductTranslation', 'VariantAttributeValue'], ['ProductVariant', 'VariantStock', 'ProductMedium', 'MediaAsset']], st: { VariantStock: 'view' }, whole: { ProductTranslation: 'Product', ProductVariant: 'Product', ProductAttributeValue: 'Product', VariantAttributeValue: 'Variant', ProductMedium: 'Product' },
    drop: ['VariantStock.VariantId'], role: { 'ProductMedium.Media': '', 'ProductAttributeValue.Attribute': '', 'VariantAttributeValue.Attribute': '' }, extra: ['ProductVariant -- VariantStock : |1|1', 'Product -- Product : fits to|*|* @T>L'], hide: [] });

ef('Order', ['UC-04', 'UC-05', 'UC-13'], 'The order with its lines. Every single piece of a line has its own amounts.',
  ['`OrderItemUnitAmount` makes exact partial returns possible: each piece knows its price, discount, points and money.', 'Care is a line of its own that points to the device line as its parent.', 'Address and policy are copied into the order; later changes do not alter old orders.'],
  '`Order.cs`, `OrderItem.cs`, `OrderItemUnitAmount.cs`, `OrderAdjustment.cs`, `BenefitHold.cs`',
  { gx: [116, 92, 92], cols: [['~User', '~StaffProfile', 'BenefitHold', '~Promotion'], ['Order', 'PromotionRedemption'], ['OrderItem', 'OrderAdjustment'], ['~Product', '~ProductVariant', 'OrderItemUnitAmount']], whole: { OrderItem: 'Order', OrderItemUnitAmount: 'OrderItem', OrderAdjustment: 'OrderItem' }, hide: ['PromotionRedemption.PromotionVersion', 'PromotionRedemption.Customer', 'BenefitHold.Customer'], role: { 'OrderItem.OrderItemNavigation': 'parent', 'OrderItemUnitAmount.ParentUnitAmount': 'parent', 'Order.ResponsibleStaff': 'responsible', 'Order.PlacedByStaff': 'placed by' }, tall: { StaffProfile: 72 }, hint: { 'OrderItem.OrderItemNavigation': '@L>T', 'OrderItemUnitAmount.ParentUnitAmount': '@R>B' } });

ef('Payment and delivery', ['UC-06', 'UC-13', 'UC-14', 'UC-17'], 'Money and parcels of an order.',
  ['An attempt is the intention to pay, a receipt is money that really arrived. A receipt can exist without an attempt (store credit).', 'Receipts and refunds are divided over the single pieces of the order.', 'A repeated delivery refers to the failed one with `retryOf`.'],
  '`PaymentAttempt.cs`, `PaymentReceipt.cs`, `OrderTenderAllocation.cs`, `Refund.cs`, `Shipment.cs`',
  { gx: 104, gy: 44, tint: 'teal', cols: [['Shipment', 'ShipmentEvent'], ['~Order', 'PaymentAttempt', 'PaymentEvent'], ['PaymentReceipt', 'OrderTenderAllocation', '~OrderItemUnitAmount'], ['Refund', 'RefundAllocation', '~CreditNote']], whole: { ShipmentEvent: 'Shipment', PaymentEvent: 'PaymentAttempt', OrderTenderAllocation: 'Receipt', RefundAllocation: 'Refund' }, hide: ['CreditNote.Shipment'], role: { 'Shipment.RetryOfNavigation': 'retry of' }, hint: { 'Shipment.RetryOfNavigation': '@L>T' } });

ef('Invoices and credit notes', ['UC-07', 'UC-15', 'UC-17'], 'The invoice copies the order. Credit notes correct it without changing it.',
  ['Customer, staff and product names are stored as snapshots, so an old invoice always looks the same.', 'A credit note has exactly one cause: a return, a Care case or a failed delivery.', '`InvoiceExport` stores the query, the total and the check values of the created files.'],
  '`Invoice.cs`, `InvoiceItem.cs`, `CreditNote.cs`, `CreditNoteItem.cs`, `InvoiceExport.cs`',
  { gx: 96, tint: 'teal', cols: [['~Order', 'Invoice'], ['~OrderItem', 'InvoiceItem', 'InvoiceExport'], ['~ReturnRequest', '~WarrantyClaim', '~Shipment', 'CreditNote', 'CreditNoteItem'], ['~OrderItemUnitAmount', 'CreditNoteItemUnit']], whole: { InvoiceItem: 'Invoice', CreditNoteItem: 'CreditNote', CreditNoteItemUnit: 'CreditNoteItem' }, role: { 'InvoiceItem.InvoiceItemNavigation': 'parent' }, hint: { 'InvoiceItem.InvoiceItemNavigation': '@R>T' } });

ef('Promotions', ['UC-05', 'UC-16'], 'A promotion keeps its name and limits; the values are in versions.',
  ['`kind` is voucher, order discount or product discount.', 'Tiers are used by the order discount: the bill amount decides the value.', 'Targets name the products a promotion is for, or the ones it excludes.', 'Every use is stored as a redemption with the version that was valid at that time.'],
  '`Promotion.cs`, `PromotionVersion.cs`, `PromotionTier.cs`, `PromotionTarget.cs`, `PromotionRedemption.cs`',
  { gx: 100, tint: 'violet', cols: [['Promotion', '~User', '~Order'], ['PromotionVersion', 'PromotionRedemption'], ['PromotionTier', 'PromotionTarget', '~Cart'], ['~Category', '~Product', '~ProductVariant']], whole: { PromotionVersion: 'Promotion', PromotionTier: 'PromotionVersion', PromotionTarget: 'PromotionVersion' }, hide: ['Cart.Customer'], role: { 'Cart.AppliedPromotionVersion': 'chosen voucher' } });

ef('Purchasing and stock', ['UC-11', 'UC-12'], 'From the supplier to the lots on the shelf.',
  ['Each received line creates one lot with its own purchase price. Goods are sold from the oldest lot first.', '`qtyReserved` is never larger than `qtyOnHand`.', 'Movements are only added, never changed; together they explain the present stock.'],
  '`PurchaseOrder.cs`, `GoodsReceipt.cs`, `InventoryLot.cs`, `StockMovement.cs`, `StockAdjustment.cs`',
  { gx: 92, tint: 'amber', cols: [['Supplier', 'PurchaseOrder', 'GoodsReceipt'], ['~ProductVariant', 'PurchaseOrderItem', 'GoodsReceiptItem'], ['Warehouse', 'InventoryLot'], ['StockMovement', 'StockAdjustment']], whole: { PurchaseOrderItem: 'PurchaseOrder', GoodsReceiptItem: 'GoodsReceipt' } });

ef('Devices, reservations and quarantine', ['UC-05', 'UC-12', 'UC-13', 'UC-17', 'UC-18'], 'How a single device or piece is connected with the order that uses it.',
  ['A reservation protects a quantity, an allocation names the exact lot and device.', 'The identifier class holds serial number and IMEI; each value exists only once.', '`InventoryQuarantine` is used for goods without serial numbers; devices use `custodyStatus`.'],
  '`InventoryUnit.cs`, `InventoryIdentifier.cs`, `InventoryReservation.cs`, `InventoryAllocation.cs`, `IdentityMapping.cs`',
  { gx: 110, tint: 'amber', drop: ['InventoryQuarantine.LotId', 'InventoryQuarantine.OrderItemUnitAmountId'], cols: [['~ProductVariant', 'InventoryLot', '~StockMovement'], ['InventoryUnit', 'InventoryIdentifier', 'InventoryQuarantine'], ['InventoryReservation', '~OrderItem', 'InventoryAllocation', '~OrderItemUnitAmount']], whole: { InventoryUnit: 'Lot', InventoryIdentifier: 'InventoryUnit' }, extra: ['InventoryLot -- InventoryQuarantine : |1|*', 'OrderItemUnitAmount -- InventoryQuarantine : |1|*'] });

ef('Returns', ['UC-09', 'UC-17'], 'A return names the order lines and the exact pieces that come back.',
  ['Photos are stored as private media files (table `return_evidence`).', 'The credit note refers to the return, so the money can be followed back to its reason.', '`feeVnd` is reserved for a return fee.'],
  '`ReturnRequest.cs`, `ReturnItem.cs`, `ReturnItemUnit.cs`',
  { gx: 118, gy: 44, tint: 'rose', cols: [['~Order', '~MediaAsset', '~User'], ['ReturnRequest', '~CreditNote'], ['~OrderItem', 'ReturnItem'], ['~OrderItemUnitAmount', 'ReturnItemUnit', '~InventoryUnit']], whole: { ReturnItem: 'ReturnRequest', ReturnItemUnit: 'ReturnItem' }, extra: ['ReturnRequest -- MediaAsset : evidence|*|*'], role: { 'ReturnRequest.InspectedByNavigation': 'inspected by' } });

ef('Trade-in', ['UC-09', 'UC-18'], 'A trade-in request with devices, inspections, quotes and parcels.',
  ['A quote has several versions; the newest one counts.', 'An accepted device becomes a device of the shop and stays in quarantine.', 'The store credit entry refers to the device and the quote line it was paid for.'],
  '`TradeInRequest.cs`, `TradeInItem.cs`, `TradeInInspection.cs`, `TradeInQuote.cs`, `TradeInShipment.cs`',
  { gx: 92, tint: 'violet', cols: [['~User', 'TradeInRequest', 'TradeInShipment'], ['TradeInItem', 'TradeInQuote'], ['TradeInInspection', 'TradeInQuoteItem'], ['~StaffProfile', '~MediaAsset', '~InventoryUnit', 'StoreCreditEntry', '~Product']], whole: { TradeInItem: 'TradeInRequest', TradeInQuote: 'TradeInRequest', TradeInShipment: 'TradeInRequest', TradeInInspection: 'TradeInItem', TradeInQuoteItem: 'TradeInQuote' }, extra: ['TradeInInspection -- MediaAsset : evidence|*|*'], hide: ['TradeInQuote.ApprovedByNavigation', 'TradeInQuote.QuotedByNavigation'], role: { 'TradeInInspection.InspectorStaff': 'inspector', 'StoreCreditEntry.QuoteItem': '' } });

ef('BotZone Care', ['UC-09', 'UC-18'], 'The Care plan, the right a customer bought and the claims against it.',
  ['The plan version keeps fee, term and conditions of the day of purchase.', 'An entitlement belongs to exactly one sold piece.', 'After a replacement the entitlement points to the new device.'],
  '`WarrantyPlan.cs`, `WarrantyEntitlement.cs`, `WarrantyClaim.cs`, `WarrantyEvent.cs`, `WarrantyReplacement.cs`',
  { gx: 100, gy: 60, tint: 'violet', cols: [['WarrantyPlan', 'WarrantyPlanVersion'], ['~OrderItemUnitAmount', 'WarrantyEntitlement', '~MediaAsset'], ['WarrantyClaim', 'WarrantyEvent'], ['~User', 'WarrantyReplacement', '~InventoryUnit']], whole: { WarrantyPlanVersion: 'WarrantyPlan', WarrantyEvent: 'WarrantyClaim' }, extra: ['WarrantyClaim -- MediaAsset : evidence|*|*'], role: { 'WarrantyReplacement.OldUnit': 'old', 'WarrantyReplacement.NewUnit': 'new' } });

ef('Content and system records', ['UC-20', 'UC-21', 'UC-22'], 'Home page versions on the left, technical records on the right.',
  ['Publishing copies the draft into a version and writes a publication; the newest publication is live.', 'Audit events can only be added.', '`IdempotencyRecord` stores the answer of each command, `OutboxEvent` the mails and notifications still to send.'],
  '`LandingPage.cs`, `LandingVersion.cs`, `AuditEvent.cs`, `OutboxEvent.cs`, `AppSetting.cs`',
  { gx: 84, gy: 30, drop: ['LandingPreviewGrant.PageId'], role: { 'SettingVersion.KeyNavigation': '' }, tint: 'teal', cols: [['LandingPage', 'LandingDraft', 'LandingPreviewGrant'], ['LandingVersion', 'LandingPublication', 'MediaAsset'], ['AppSetting', 'SettingVersion', 'IdempotencyRecord', 'SchemaMigration'], ['AuditEvent', 'OutboxEvent']], whole: { LandingDraft: 'LandingPage', LandingVersion: 'LandingPage', SettingVersion: 'AppSetting' }, extra: ['LandingPage -- LandingPreviewGrant : |1|* @L>L', 'LandingVersion -- MediaAsset : uses|*|*'] });

fig({
  title: 'Backend services', uc: ['UC-05', 'UC-06', 'UC-11', 'UC-12', 'UC-13', 'UC-14', 'UC-17', 'UC-18', 'UC-19', 'UC-20', 'UC-21', 'UC-23'], max: 1.05, page: 'land',
  text: 'The classes that do the work of the API. Only the public operations are shown.',
  points: ['`CommandService` receives every change. It checks the role and the key, opens one transaction and passes the command to the right service.', '`ReadService` and the two other read classes only read.', 'All services use `SqlStore`, which holds the database context and the transaction. `LocalWorker` runs in the background.'],
  src: '`src/BotZone.Infrastructure/Services`, `src/BotZone.Api`',
  draw: () => graph({ tag: 'class', name: 'Backend services', gx: 78, gy: 30, margin: 16, maxStretch: 40, nodes: {
    CA: { name: 'CustomerAuthentication', st: 'static', tint: 'amber', m: ['+ Login(…): IResult', '+ Register(…)'] }, LW: { name: 'LocalWorker', st: 'background service', tint: 'teal', m: ['# ExecuteAsync(token)'] },
    CS: { name: 'CommandService', st: 'control', tint: 'violet', m: ['+ Execute(actor, request): object', '- Permission(role, command)'] }, AC: { name: 'Access', st: 'static', tint: 'grey', m: ['+ Require(actor, roles…)', '+ Ensure(condition, code, …)'] },
    CO: { name: 'CommerceService', tint: 'blue', m: ['+ Quote(actor, input): object', '+ QuoteForCustomer(staff, input)', '+ Handle(actor, command, input, key)', '+ Order(actor, id)', '+ Receipt(orderId, kind, eventKey)', '+ Invoice(order, actor, issue)', '+ Release(id, expired)', '+ RestorePoints(id)', '+ Expire()'] },
    AS: { name: 'AfterSalesService', tint: 'blue', m: ['+ Handle(actor, command, input, key)', '+ ExpireTradeInQuotes()'] }, IS: { name: 'InventoryService', tint: 'blue', m: ['+ Handle(actor, command, input, key)'] },
    LS: { name: 'LandingService', tint: 'blue', m: ['+ AdminLanding(actor)', '+ AdminLandingVersion(actor, id)', '+ Handle(actor, command, input, key)', '+ RedeemPreview(code)', '+ ReadPreview(token)'] }, MS: { name: 'MediaService', tint: 'blue', m: ['+ Upload(actor, file, visibility, …)', '+ Download(id, actor)', '+ ValidateImage(bytes)', '+ ValidateGlb(bytes)'] },
    PP: { name: 'PromotionPricing', st: 'static', tint: 'grey', m: ['+ Running(sql, customer, kind)', '+ BestDeal(…)', '+ BestBill(…)', '+ AttachSales(sql, products)'] },
    SQ: { name: 'SqlStore', tint: 'green', m: ['+ Exec(sql, values…): int', '+ Rows(sql, values…): List', '+ One(sql, values…)', '+ Optional(sql, values…)', '+ Transaction(actor, action)'] }, DB: { name: 'BotZoneDbContext', tint: 'green' },
    RS: { name: 'ReadService', tint: 'blue', m: ['+ Catalogue(locale, q, category, slug)', '+ Landing()', '+ Cart(actor)', '+ Orders(actor)', '+ OrderDetail(actor, id)', '+ Account(actor, locale)', '+ Overview(actor)', '+ AdminData(actor, module, …)', '+ Lookups(actor)'] }, CR: { name: 'CustomerReadService', tint: 'blue', m: ['+ Detail(actor, userId)'] }, OR: { name: 'OperationalReportsService', tint: 'blue', m: ['+ Read(actor, kind, from, to, q)'] } },
    cols: [['AC', 'CS', 'LW'], ['IS', 'AS', 'CO', 'LS'], ['PP', 'SQ', 'MS'], ['CA', 'DB', 'RS', 'CR', 'OR']],
    edges: ['CS ..> AC', 'CS --> IS', 'CS --> AS', 'CS --> CO', 'CS --> LS', 'AS --> CO', 'LW --> CO', 'LW --> AS', 'CO ..> PP', 'IS --> SQ', 'AS --> SQ', 'CO --> SQ', 'LS --> SQ', 'LS --> MS', 'MS --> SQ', 'SQ --> DB', 'CA ..> DB', 'RS --> SQ', 'CR --> SQ', 'OR --> SQ'] }),
});

fig({
  title: 'Invoice query, filter and export', uc: ['UC-07', 'UC-15', 'UC-20'], max: 1.05,
  text: 'The filter of the invoice list is a tree. It is an example of the Composite pattern.',
  points: ['A group or a negation contains other filter nodes, a rule compares one field with a value.', 'The builder checks the tree (at most 4 levels and 30 conditions) and turns it into SQL with parameters.', 'List, statistics and export share the same query, so their totals always agree.'],
  src: '`src/BotZone.Contracts/Invoices.cs`, `src/BotZone.Infrastructure/Invoices`',
  draw: () => graph({ tag: 'class', name: 'Invoice query, filter and export', gx: 74, gy: 40, margin: 16, stretch: false, maxStretch: 40, nodes: {
    ES: { name: 'InvoiceExportService', tint: 'blue', m: ['+ CreateAsync(request, actor)', '+ DownloadAsync(id, format, actor)'] }, QS: { name: 'InvoiceQueryService', tint: 'blue', m: ['+ ListInvoicesAsync(query, actor)', '+ GetInvoiceDetailAsync(id, actor)', '+ GetInvoiceStatisticsAsync(request, actor)', '+ CreateInvoiceExportAsync(request, actor)', '+ DownloadExportAsync(id, format, actor)'] }, PB: { name: 'InvoicePredicateBuilder', st: 'static', tint: 'grey', m: ['+ Validate(query): InvoiceQuery', '+ Build(query, actor, …): InvoicePredicate'] },
    IP: { name: 'InvoicePredicate', st: 'record', a: ['+ where: string', '+ orderBy: string', '+ parameters: SqlParameters'] },
    ER: { name: 'ExportRequest', st: 'record', a: ['+ formats: List<string>', '+ kind: string', '+ locale: string'] }, RR: { name: 'ReportRequest', st: 'record', a: ['+ groupBy: string', '+ granularity: string', '+ metric: string', '+ dimensionId: string [0..1]', '+ productLevel: string'] },
    Q: { name: 'InvoiceQuery', st: 'record', tint: 'green', a: ['+ fromInclusive: string [0..1]', '+ toExclusive: string [0..1]', '+ lifecycle: string [0..1]', '+ quickSearch: string [0..1]', '+ page: int', '+ pageSize: int'] }, S: { name: 'InvoiceSort', st: 'record', a: ['+ field: string', '+ direction: string'] },
    F: { name: 'FilterNode', st: 'record', abstract: 1, tint: 'violet' }, G: { name: 'InvoiceGroupFilter', tint: 'violet', a: ['+ logic: string (AND, OR)'] }, N: { name: 'InvoiceNotFilter', tint: 'violet' }, R: { name: 'InvoiceRuleFilter', tint: 'violet', a: ['+ field: string', '+ op: string', '+ value: JsonElement'] }, U: { name: 'InvoiceNullFilter', tint: 'violet', a: ['+ field: string', '+ isNull: bool'] }, P: { name: 'InvoiceProductFilter', tint: 'violet', a: ['+ productId: Guid', '+ mode: string'] } },
    cols: [['ES', 'QS', 'PB', 'IP'], ['ER', 'RR', 'Q', 'S'], ['F'], ['G', 'N', 'R', 'U', 'P']], gx: [84, 116, 96],
    edges: ['ES --> QS', 'QS ..> PB', 'PB ..> IP : creates', 'ES ..> ER', 'QS ..> RR', 'QS ..> Q', 'ER o-- Q : query|*|0..1 @R>T', 'RR *-- Q : query|1|1', 'Q *-- S : sort|1|*', 'Q *-- F : filter|1|0..1', 'F <|-- G', 'F <|-- N', 'F <|-- R', 'F <|-- U', 'F <|-- P', 'G *-- F : children|0..1|* @T>T', 'N *-- F : child|0..1|1 @L>LTB'] }),
});

fig({
  title: 'Windows admin application', uc: ['UC-10', 'UC-11', 'UC-12', 'UC-13', 'UC-14', 'UC-15', 'UC-16', 'UC-17', 'UC-18', 'UC-19', 'UC-20', 'UC-21', 'UC-22', 'UC-23'], max: 1.05,
  text: 'The class structure of the application for staff.',
  points: ['`MainForm` shows one page at a time. All pages inherit loading, error display and the check for unsaved input from `PageView`.', '`WorkspacePage` adds the common layout; 25 pages inherit from it. They are grouped here by subject.', 'Only `ApiClient` speaks with the server. It keeps cookie, protection token and the keys of unfinished commands.'],
  src: '`src/BotZone.Admin.WinForms`',
  draw: () => graph({ tag: 'class', name: 'Windows admin application', gx: 60, gy: 44, margin: 16, stretch: false, nodes: {
    LF: { name: 'LoginForm', tint: 'amber' }, MF: { name: 'MainForm', tint: 'amber', a: ['- modules: Module[*]', '- page: PageView'], m: ['+ NavigateAsync(module, …)'] }, RF: { name: 'SessionRecoveryForm', tint: 'amber' },
    API: { name: 'ApiClient', tint: 'green', a: ['+ baseUri: Uri', '+ actor: Actor [0..1]', '+ pendingCommands: CommandKeys'], m: ['+ LoginAsync(email, password): Actor', '+ SessionAsync(): Actor [0..1]', '+ LogoutAsync()', '+ GetAsync(route)', '+ PostAsync(route, body)', '+ CommandAsync(command, input, key)', '+ UploadPublicAsync(…)', '+ DownloadAsync(route, filename)'] },
    PV: { name: 'PageView', abstract: 1, tint: 'violet', a: ['# api: ApiClient', '~ hasLoaded: bool'], m: ['+ RefreshAsync()', '~ CanLeave(): bool', '~ CanClose(): bool', '# LoadLatestAsync(fetch, apply)'] }, WP: { name: 'WorkspacePage', abstract: 1, tint: 'violet', a: ['~ heading: string'], m: ['# AddAction(control)', '# Arrange(area)'] },
    RV: { name: 'ReportsView', tint: 'blue' }, MV: { name: 'ModuleView', tint: 'blue' }, PS: { name: 'ProductStatsPanel', tint: 'blue' },
    A: { name: 'Work start\n(3 classes)', tint: 'blue', a: ['OverviewView', 'WarehouseHomeView', 'ContentHomeView'] }, B: { name: 'Sales\n(5 classes)', tint: 'blue', a: ['OrdersView', 'OrderQueueView', 'PaymentsView', 'InvoicesView', 'CustomersView'] }, C: { name: 'Goods\n(6 classes)', tint: 'blue', a: ['ProductsView', 'CategoriesView', 'SuppliersView', 'PurchasesView', 'InventoryView', 'StockCountsView'] }, D: { name: 'After-sales\n(4 classes)', tint: 'blue', a: ['ReturnsView', 'RefundsView', 'TradeInView', 'CareView'] }, E: { name: 'Content, system\n(7 classes)', tint: 'blue', a: ['PromotionsView', 'LandingView', 'MediaView', 'StaffView', 'SettingsView', 'AuditView', 'OperationalReportsView'] },
    DF: { name: 'Dialog forms', tint: 'amber', a: ['OrderDetailForm', 'OrderCreateForm', 'InvoiceDetailForm', 'PurchaseCreateForm', 'PurchaseReceiveForm', 'StockCountForm', 'TradeInspectionForm', 'TradeQuoteForm', 'NativeCommandForm', 'FilterDialog', 'StepConfirmForm'] } },
    grid: { LF: [0, 0], MF: [1, 0], RF: [2, 0], API: [0, 1], PV: [1, 1], DF: [3, .5], RV: [2, 1, 0, -58], MV: [2, 1], PS: [2, 1, 0, 58], WP: [1, 2], A: [0, 3], B: [1, 3, -76], C: [1, 3, 84], D: [2, 3], E: [3, 3] }, gx: [64, 78, 64], gy: [40, 40, 56],
    edges: ['LF ..> API', 'MF --> LF : opens', 'MF ..> RF : session lost', 'MF o--> PV : shows|1|0..1', 'PV --> API : uses|*|1', 'PV <|-- WP', 'PV <|-- RV', 'PV <|-- MV', 'PV <|-- PS', 'WP <|-- A @B>T', 'WP <|-- B @B>T', 'WP <|-- C @B>T', 'WP <|-- D @B>T', 'WP <|-- E @B>T', 'WP ..> DF : opens @R>B'] }),
});
