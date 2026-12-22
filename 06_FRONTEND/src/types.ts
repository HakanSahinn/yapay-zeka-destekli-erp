export type AccountType=1|2|3;
export const accountTypes:Record<AccountType,string>={1:'Müşteri',2:'Tedarikçi',3:'Müşteri ve tedarikçi'};
export type Card = {
 id:string;
 code:string;
 name:string;
 rowVersion:string;
 unit?:string;
 criticalStock?:number;
 currentStock?:number;
 averageDailySales?:number|null;
 dailyStock?:number[]|null;
 currentBalance?:number;
 type?:AccountType|null;taxNumber?:string|null;phone?:string|null;email?:string|null;address?:string|null};
export type Page<T>={items:T[];page:number;pageSize:number;totalCount:number};
export type Line={
 productId:string;
 quantity:number;
 unitPrice:number;
 taxRate:number;
 lineNumber?:number;
 netAmount?:number;
 taxAmount?:number;
 totalAmount?:number
};
export type Invoice={
 id:string;
 number:string;
 idempotencyKey:string;
 accountId:string;
 accountName?:string;
 type:1|2;
 status:number;
 invoiceDate:string;
 grandTotal:number;
 netTotal:number;
 taxTotal:number;
 rowVersion:string;
 goodsReceiptId?:string|null;
 items:Line[]
};
export type Session={subject:string;name:string;tenantId:string;roles:string[]};
export type Overview={
 productCount:number;
 accountCount:number;
 criticalProductCount:number;
 draftInvoiceCount:number;
 postedInvoiceCount:number;
 cancelledInvoiceCount:number;
 postedSalesTotal:number;
 postedPurchasesTotal:number;
 receivables:number;
 payables:number
};
export type Statement=import('./services').Schemas['AccountStatementV2']|import('./services').Schemas['StockStatementV2'];
export type Mrp={
 generatedAt:string;
 planningDate:string;
 suggestions:{
  productId:string;
  code:string;
  leadTimeDays:number;
  currentStock:number;
  safetyStock:number;
  confirmedIncomingQuantity:number;
  predictedDemand:number;
  suggestedPurchaseQuantity:number;
  selectedModel:string;
  selectedModelTestMae:number;
  baselineTestMae:number;
  modelUnderperformsBaseline:boolean
 }[]
};
