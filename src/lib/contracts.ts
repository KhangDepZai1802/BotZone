export type MoneyVnd = string;
export type Role = 'customer'|'owner'|'order_staff'|'warehouse_staff'|'content_staff';
export type Actor = {id:string; name:string; email:string; role:Role; verified:boolean};
export type Locale = 'vi'|'en';
export type ProductPhoto = {path:string;alt:string;variantColors:string[];framingScale?:number};
export type TechnicalSpecifications = {verifiedAt:string;sources:Array<{title:string;url:string}>;groups:Array<{id:string;label:string;items:Array<{id:string;label:string;value:string}>}>;highlightIds:string[]};
export type Product = {id:string;slug:string;modelCode:string;category:string;name:string;description:string;sourceUrl:string;specs:Record<string,string>;technicalSpecs?:TechnicalSpecifications;poster:string;photos?:ProductPhoto[];variants:Variant[];compatibleProducts?:string[]};
export type Variant = {id:string;sku:string;options:Record<string,string>;optionLabels?:Record<string,string>;priceVnd:MoneyVnd;/** Set while a product promotion lowers the price. */salePriceVnd?:MoneyVnd;saleName?:string;saleEndsAt?:string;available:number;trackingMode:'serialized'|'quantity';careFeeVnd:MoneyVnd|null;standardWarrantyMonths:number;active:boolean};
export type CartItem = {variantId:string;quantity:number;care:boolean};
export type Quote = {items:Array<{variantId:string;name:string;quantity:number;grossVnd:MoneyVnd;saleVnd:MoneyVnd;orderDiscountVnd:MoneyVnd;voucherVnd:MoneyVnd;pointsVnd:MoneyVnd;netVnd:MoneyVnd;careVnd:MoneyVnd}>;subtotalVnd:MoneyVnd;discountVnd:MoneyVnd;shippingVnd:MoneyVnd;totalVnd:MoneyVnd;creditVnd:MoneyVnd;cashDueVnd:MoneyVnd;pointsUsed:number;quoteHash:string;promotions:AppliedPromotion[];nextOrderDiscount?:NextOrderDiscount|null;promotionCode?:string;offers?:Offer[];availablePoints?:number;availableCreditVnd?:MoneyVnd;pointValueVnd?:MoneyVnd;maxPointsPercent?:number};
// The three kinds of promotion (D156): a lower price on picked goods, money off by the size of the bill, and the code the customer picked.
export type PromotionKind = 'product'|'order'|'voucher';
export type AppliedPromotion = {kind:PromotionKind;code:string;name:string;discountVnd:MoneyVnd};
export type NextOrderDiscount = {name:string;minPurchaseVnd:MoneyVnd;shortfallVnd:MoneyVnd;discountType:'fixed'|'percentage';value:string;discountVnd:MoneyVnd};
// A running voucher worked out on the customer's cart (D150). reason says why it cannot be used: first-order only, no product in scope, below the minimum, used up by this customer, or used up overall.
export type Offer = {code:string;name:string;discountType:'fixed'|'percentage';value:string;maxDiscountVnd:MoneyVnd|null;minPurchaseVnd:MoneyVnd;endsAt:string;newCustomersOnly?:boolean;eligible:boolean;reason:''|'new'|'scope'|'min'|'used'|'exhausted';discountVnd:MoneyVnd;eligibleSubtotalVnd:MoneyVnd;shortfallVnd:MoneyVnd;variantIds:string[]};
export type Address = {recipient:string;phone:string;province:string;ward:string;addressLine:string;country:'VN'};
export type PaymentMethod = 'cod'|'banking'|'momo'|'visa';
export type InvoiceField = 'invoiceNo'|'issuedAt'|'grandTotalVnd'|'discountTotalVnd'|'responsibleStaffId'|'customerId'|'lifecycle'|'paymentStatus';
export type InvoiceSortField = 'issuedAt'|'invoiceNo'|'grandTotalVnd';
export type FilterNode = {kind:'rule';field:InvoiceField;op:'>'|'<'|'='|'<>'|'>='|'<=';value:string|number|boolean}|{kind:'group';logic:'AND'|'OR';children:FilterNode[]}|{kind:'not';child:FilterNode}|{kind:'null';field:'issuedAt'|'invoiceNo'|'responsibleStaffId';isNull:boolean}|{kind:'product';productId:string;mode:'contains'|'not_contains'};
export type InvoiceQuery = {filter?:FilterNode;fromInclusive?:string;toExclusive?:string;sort:Array<{field:InvoiceSortField;direction:'asc'|'desc'}>;page:number;pageSize:number;lifecycle?:'draft'|'issued'};
export type InvoiceListItem = {id:string;invoiceNo:string|null;orderId:string;issuedAt:string|null;customerName:string;staffName:string;responsibleStaffId:string|null;itemCount:number;subtotalVnd:MoneyVnd;discountTotalVnd:MoneyVnd;grandTotalVnd:MoneyVnd;creditNoteTotalVnd:MoneyVnd;netVnd:MoneyVnd;paymentStatus:string};
export type InvoiceListResult = {items:InvoiceListItem[];matchedCount:number;matchedTotalVnd:MoneyVnd;readAt:string;page:number;pageSize:number};
export type LandingSection = {id:string;type:'hero'|'duo'|'collection'|'benefits';title:{vi:string;en:string};subtitle:{vi:string;en:string};productSlug:string;poster:string;model:string;colors:string[];preset:'float'|'rotate'|'fold';camera:number;tilt:number;light:number;speed:number;fold:number};
export type LandingDocument = {revision:number;sections:LandingSection[]};
export type ApiError = {error:{code:string;message:string}};
