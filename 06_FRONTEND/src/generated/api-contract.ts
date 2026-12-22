export type Schemas = {
  "ProductWrite": { "code": string; "name": string; "unit": string; "criticalStock"?: number };
  "ProductView": { "id": string; "code": string; "name": string; "unit": string; "criticalStock": number; "currentStock": number; "rowVersion": string; "averageDailySales": number | null; "dailyStock": Array<number> | null };
  "AccountType": 1 | 2 | 3 | null;
  "AccountWrite": { "code": string; "name": string; "type"?: Schemas["AccountType"]; "taxNumber"?: string | null; "phone"?: string | null; "email"?: string | null; "address"?: string | null };
  "AccountView": { "id": string; "code": string; "name": string; "currentBalance": number; "rowVersion": string; "type": Schemas["AccountType"]; "taxNumber": string | null; "phone": string | null; "email": string | null; "address": string | null };
  "ProductEdit": { "value": Schemas["ProductWrite"]; "rowVersion": string };
  "AccountEdit": { "value": Schemas["AccountWrite"]; "rowVersion": string };
  "InvoiceType": 1 | 2;
  "InvoiceStatus": 1 | 2 | 3;
  "LineWrite": { "productId": string; "quantity": number; "unitPrice"?: number; "taxRate"?: number };
  "InvoiceWrite": { "number": string; "idempotencyKey": string; "accountId": string; "type": Schemas["InvoiceType"]; "invoiceDate": string; "items": Array<Schemas["LineWrite"]> };
  "InvoiceEdit": { "value": Schemas["InvoiceWrite"]; "rowVersion": string };
  "VersionWrite": { "rowVersion": string };
  "LineView": { "productId": string; "quantity": number; "unitPrice": number; "taxRate": number; "lineNumber": number; "netAmount": number; "taxAmount": number; "totalAmount": number };
  "InvoiceView": { "id": string; "number": string; "accountId": string; "type": Schemas["InvoiceType"]; "status": Schemas["InvoiceStatus"]; "invoiceDate": string; "netTotal": number; "taxTotal": number; "grandTotal": number; "rowVersion": string; "items": Array<Schemas["LineView"]>; "idempotencyKey": string; "goodsReceiptId": string | null };
  "InvoiceSummary": { "id": string; "number": string; "accountId": string; "accountName": string; "type": Schemas["InvoiceType"]; "status": Schemas["InvoiceStatus"]; "invoiceDate": string; "grandTotal": number; "rowVersion": string };
  "MovementView": { "id": string; "invoiceId": string; "invoiceNumber": string; "occurredAt": string; "delta": number; "reversalOfId": string | null };
  "PageProductView": { "items": Array<Schemas["ProductView"]>; "page": number; "pageSize": number; "totalCount": number };
  "PageAccountView": { "items": Array<Schemas["AccountView"]>; "page": number; "pageSize": number; "totalCount": number };
  "PageInvoiceSummary": { "items": Array<Schemas["InvoiceSummary"]>; "page": number; "pageSize": number; "totalCount": number };
  "PageMovementView": { "items": Array<Schemas["MovementView"]>; "page": number; "pageSize": number; "totalCount": number };
  "StatementView": { "entityId": string; "from": string | null; "to": string | null; "opening": number; "change": number; "closing": number; "movements": Schemas["PageMovementView"] };
  "OverviewView": { "productCount": number; "accountCount": number; "criticalProductCount": number; "draftInvoiceCount": number; "postedInvoiceCount": number; "cancelledInvoiceCount": number; "postedSalesTotal": number; "postedPurchasesTotal": number; "receivables": number; "payables": number };
  "MrpInput": { "productId": string; "leadTimeDays": number; "confirmedIncomingQuantity"?: number };
  "MrpRequest": { "items": Array<Schemas["MrpInput"]> };
  "DailyQuantity": { "date": string; "quantity": number };
  "MrpSuggestion": { "productId": string; "overdueIncomingQuantity": number | null; "code": string; "leadTimeDays": number; "currentStock": number; "safetyStock": number; "confirmedIncomingQuantity": number; "predictedDemand": number; "suggestedPurchaseQuantity": number; "selectedModel": "xgboost" | "seasonal_naive"; "selectedModelTestMae": number; "baselineTestMae": number; "modelUnderperformsBaseline": boolean; "stockRowVersion": string; "selectedModelTestRmse": number; "baselineTestRmse": number; "selectedModelTestMapePercent": number | null; "baselineTestMapePercent": number | null; "recentSales": Array<Schemas["DailyQuantity"]>; "dailyForecast": Array<Schemas["DailyQuantity"]> };
  "MrpResult": { "generatedAt": string; "planningDate": string; "incomingQuantitySource": "planner_input" | "open_purchase_orders"; "suggestions": Array<Schemas["MrpSuggestion"]>; "skipped": Array<Schemas["MrpSkipped"]> };
  "MrpSkipped": { "productId": string; "code": string; "reason": string };
  "Session": { "subject": string; "name": string; "tenantId": string; "roles": Array<string> };
  "Health": { "status": "alive" };
  "ProblemDetails": { "type": string; "title": string; "status": number; "detail"?: string | null; "instance"?: string | null; "traceId"?: string };
  "CashTransactionType": 1 | 2;
  "CashTransactionWrite": { "number": string; "idempotencyKey": string; "accountId": string; "type": Schemas["CashTransactionType"]; "transactionDate": string; "amount": number; "description"?: string | null };
  "CashTransactionEdit": { "value": Schemas["CashTransactionWrite"]; "rowVersion": string };
  "CashTransactionView": { "id": string; "availableAmount": number | null; "number": string; "idempotencyKey": string; "accountId": string; "type": Schemas["CashTransactionType"]; "transactionDate": string; "amount": number; "description": string | null; "status": Schemas["InvoiceStatus"]; "rowVersion": string };
  "AccountMovementV2": { "id": string; "sourceType": "Invoice" | "CashTransaction"; "sourceId": string; "sourceNumber": string; "invoiceId": string | null; "cashTransactionId": string | null; "occurredAt": string; "delta": number; "reversalOfId": string | null };
  "PageCashTransactionView": { "items": Array<Schemas["CashTransactionView"]>; "page": number; "pageSize": number; "totalCount": number };
  "PageAccountMovementV2": { "items": Array<Schemas["AccountMovementV2"]>; "page": number; "pageSize": number; "totalCount": number };
  "AccountStatementV2": { "entityId": string; "from": string | null; "to": string | null; "opening": number; "change": number; "closing": number; "movements": Schemas["PageAccountMovementV2"] };
  "PurchaseOrderWrite": { "number": string; "idempotencyKey": string; "accountId": string; "expectedAt": string; "items": Array<Schemas["LineWrite"]> };
  "OrderLineView": { "id": string; "productId": string; "quantity": number; "unitPrice": number; "taxRate": number; "receivedQuantity": number; "remainingQuantity": number };
  "OrderView": { "id": string; "number": string; "idempotencyKey": string; "accountId": string; "expectedAt": string; "status": Schemas["InvoiceStatus"]; "rowVersion": string; "items": Array<Schemas["OrderLineView"]> };
  "PageOrderView": { "items": Array<Schemas["OrderView"]>; "page": number; "pageSize": number; "totalCount": number };
  "ReceiptLineWrite": { "purchaseOrderItemId": string; "quantity": number };
  "ReceiptWrite": { "number": string; "idempotencyKey": string; "purchaseOrderId": string; "receivedAt": string; "items": Array<Schemas["ReceiptLineWrite"]> };
  "ReceiptLineView": { "id": string; "purchaseOrderItemId": string; "productId": string; "quantity": number };
  "ReceiptView": { "id": string; "number": string; "idempotencyKey": string; "purchaseOrderId": string; "accountId": string; "receivedAt": string; "status": Schemas["InvoiceStatus"]; "rowVersion": string; "items": Array<Schemas["ReceiptLineView"]> };
  "ReceiptInvoiceWrite": { "number": string; "idempotencyKey": string; "invoiceDate": string };
  "PageReceiptView": { "items": Array<Schemas["ReceiptView"]>; "page": number; "pageSize": number; "totalCount": number };
  "OrderMrpInput": { "productId": string; "leadTimeDays": number };
  "OrderMrpRequest": { "items": Array<Schemas["OrderMrpInput"]>; "includeOverdue"?: boolean };
  "StockMovementV2": { "id": string; "sourceType": "Invoice" | "GoodsReceipt"; "sourceId": string; "sourceNumber": string; "occurredAt": string; "delta": number; "reversalOfId": string | null };
  "PageStockMovementV2": { "items": Array<Schemas["StockMovementV2"]>; "page": number; "pageSize": number; "totalCount": number };
  "StockStatementV2": { "entityId": string; "from": string | null; "to": string | null; "opening": number; "change": number; "closing": number; "movements": Schemas["PageStockMovementV2"] };
  "AllocationWrite": { "idempotencyKey": string; "invoiceId": string; "cashTransactionId": string; "amount": number };
  "AllocationView": { "id": string; "idempotencyKey": string; "invoiceId": string; "cashTransactionId": string; "accountId": string; "amount": number; "isReversed": boolean; "reversedAt": string | null; "rowVersion": string };
  "DueDateWrite": { "dueDate": string; "invoiceRowVersion": string };
  "OpenInvoiceView": { "id": string; "number": string; "accountId": string; "type": Schemas["InvoiceType"]; "dueDate": string; "total": number; "allocated": number; "outstanding": number; "daysOverdue": number; "rowVersion": string };
  "PeriodWrite": { "closedThrough": string; "reason": string };
  "PeriodView": { "closedThrough": string | null };
  "AuditView": { "id": string; "entityType": string; "entityId": string; "action": string; "changesJson": string; "reason": string | null; "traceId": string | null; "createdAt": string; "createdBy": string | null };
  "PageAllocationView": { "items": Array<Schemas["AllocationView"]>; "page": number; "pageSize": number; "totalCount": number };
  "PageOpenInvoiceView": { "items": Array<Schemas["OpenInvoiceView"]>; "page": number; "pageSize": number; "totalCount": number };
  "PageAuditView": { "items": Array<Schemas["AuditView"]>; "page": number; "pageSize": number; "totalCount": number };
  "ReadinessView": { "status": "ready" | "unavailable"; "database": boolean; "ai": boolean };
  "ArchiveWrite": { "archived": boolean; "rowVersion": string };
  "PurchaseOrderEdit": { "number": string; "expectedAt": string; "items": Array<Schemas["LineWrite"]>; "rowVersion": string };
  "DashboardOrderView": { "id": string; "number": string; "accountName": string; "expectedAt": string; "amount": number; "itemCount": number; "status": "completed" | "pending" | "critical" | "cancelled" };
  "PageDashboardOrderView": { "items": Array<Schemas["DashboardOrderView"]>; "page": number; "pageSize": number; "totalCount": number };
  "DashboardView": { "monthlyRevenue": number; "activeOrders": number; "criticalStock": number; "overdueOrders": number; "orders": Schemas["PageDashboardOrderView"]; "orderCounts": Schemas["DashboardOrderCounts"]; "monthlySales": Array<Schemas["MonthlySale"]>; "overdueReceivables": Schemas["OverdueTotal"]; "overduePayables": Schemas["OverdueTotal"] };
  "MonthlySale": { "month": string; "total": number };
  "OverdueTotal": { "count": number; "total": number };
  "DashboardOrderCounts": { "completed": number; "pending": number; "critical": number; "cancelled": number };
  "AssistantAvailability": { "enabled": boolean };
  "AssistantQuestion": { "question": string };
  "AssistantAnswer": { "answer": string; "model": string };
  "StockAlertView": { "id": string; "productId": string; "productCode": string; "productName": string; "unit": string; "stockAtAlert": number; "criticalStock": number; "currentStock": number; "raisedAt": string; "resolvedAt": string | null };
  "PageStockAlertView": { "items": Array<Schemas["StockAlertView"]>; "page": number; "pageSize": number; "totalCount": number };
};
export const operations = {
  "getLiveness": {"path": "/health/live", "method": "GET", "authenticated": false, "query": [], "roles": []},
  "getSession": {"path": "/api/session", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "listProducts": {"path": "/api/products", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc", "criticalOnly", "outlook", "archived"], "roles": ["Admin", "Operator", "Viewer"]},
  "createProduct": {"path": "/api/products", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "listAccounts": {"path": "/api/accounts", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc", "includeUntyped", "archived", "type"], "roles": ["Admin", "Operator", "Viewer"]},
  "createAccount": {"path": "/api/accounts", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "listInvoices": {"path": "/api/invoices", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc", "accountId", "type", "status", "from", "to"], "roles": ["Admin", "Operator", "Viewer"]},
  "createInvoice": {"path": "/api/invoices", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "getProduct": {"path": "/api/products/{id}", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "updateProduct": {"path": "/api/products/{id}", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "deleteProduct": {"path": "/api/products/{id}", "method": "DELETE", "authenticated": true, "query": ["rowVersion"], "roles": ["Admin", "Operator"]},
  "getAccount": {"path": "/api/accounts/{id}", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "updateAccount": {"path": "/api/accounts/{id}", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "deleteAccount": {"path": "/api/accounts/{id}", "method": "DELETE", "authenticated": true, "query": ["rowVersion"], "roles": ["Admin", "Operator"]},
  "getStockStatement": {"path": "/api/products/{id}/movements", "method": "GET", "authenticated": true, "query": ["desc", "page", "pageSize", "from", "to"], "roles": ["Admin", "Operator", "Viewer"]},
  "getAccountStatement": {"path": "/api/accounts/{id}/statement", "method": "GET", "authenticated": true, "query": ["desc", "page", "pageSize", "from", "to"], "roles": ["Admin", "Operator", "Viewer"]},
  "getOverview": {"path": "/api/overview", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "getInvoice": {"path": "/api/invoices/{id}", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "updateInvoice": {"path": "/api/invoices/{id}", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "postInvoice": {"path": "/api/invoices/{id}/post", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "cancelInvoice": {"path": "/api/invoices/{id}/cancel", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "suggestMrp": {"path": "/api/mrp/suggestions", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "listCashTransactions": {"path": "/api/cash-transactions", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc", "availableOnly", "accountId", "type", "status", "from", "to"], "roles": ["Admin", "Operator", "Viewer"]},
  "createCashTransaction": {"path": "/api/cash-transactions", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "getCashTransaction": {"path": "/api/cash-transactions/{id}", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "updateCashTransaction": {"path": "/api/cash-transactions/{id}", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "postCashTransaction": {"path": "/api/cash-transactions/{id}/post", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "cancelCashTransaction": {"path": "/api/cash-transactions/{id}/cancel", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "getAccountStatementV2": {"path": "/api/v2/accounts/{id}/statement", "method": "GET", "authenticated": true, "query": ["desc", "page", "pageSize", "from", "to"], "roles": ["Admin", "Operator", "Viewer"]},
  "listPurchaseOrders": {"path": "/api/purchase-orders", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc", "overdueOnly"], "roles": ["Admin", "Operator", "Viewer"]},
  "createPurchaseOrder": {"path": "/api/purchase-orders", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "getPurchaseOrder": {"path": "/api/purchase-orders/{id}", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "updatePurchaseOrder": {"path": "/api/purchase-orders/{id}", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "postPurchaseOrder": {"path": "/api/purchase-orders/{id}/post", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "cancelPurchaseOrder": {"path": "/api/purchase-orders/{id}/cancel", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "receiveGoods": {"path": "/api/goods-receipts", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "listGoodsReceipts": {"path": "/api/goods-receipts", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc", "purchaseOrderId"], "roles": ["Admin", "Operator", "Viewer"]},
  "getGoodsReceipt": {"path": "/api/goods-receipts/{id}", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "cancelGoodsReceipt": {"path": "/api/goods-receipts/{id}/cancel", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "invoiceGoodsReceipt": {"path": "/api/goods-receipts/{id}/invoice", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "getStockStatementV2": {"path": "/api/v2/products/{id}/movements", "method": "GET", "authenticated": true, "query": ["desc", "page", "pageSize", "from", "to"], "roles": ["Admin", "Operator", "Viewer"]},
  "suggestMrpFromOrders": {"path": "/api/mrp/from-orders", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "listInvoiceAllocations": {"path": "/api/invoices/{id}/allocations", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc"], "roles": ["Admin", "Operator", "Viewer"]},
  "listOpenInvoices": {"path": "/api/open-invoices", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "desc", "overdueOnly", "type", "includeSettled"], "roles": ["Admin", "Operator", "Viewer"]},
  "getFinancialPeriod": {"path": "/api/financial-period", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "allocatePayment": {"path": "/api/payment-allocations", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "reverseAllocation": {"path": "/api/payment-allocations/{id}/reverse", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "setInvoiceDueDate": {"path": "/api/invoices/{id}/due-date", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "closeFinancialPeriod": {"path": "/api/financial-period/close", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin"]},
  "listAuditEvents": {"path": "/api/audit-events", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "entityType", "entityId", "from", "to"], "roles": ["Admin"]},
  "getReadiness": {"path": "/health/ready", "method": "GET", "authenticated": false, "query": [], "roles": []},
  "archiveProduct": {"path": "/api/products/{id}/archive", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "archiveAccount": {"path": "/api/accounts/{id}/archive", "method": "PUT", "authenticated": true, "query": [], "roles": ["Admin", "Operator"]},
  "getDashboard": {"path": "/api/dashboard", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "sort", "status"], "roles": ["Admin", "Operator", "Viewer"]},
  "getAssistantStatus": {"path": "/api/assistant/status", "method": "GET", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "askAssistant": {"path": "/api/assistant/chat", "method": "POST", "authenticated": true, "query": [], "roles": ["Admin", "Operator", "Viewer"]},
  "listStockAlerts": {"path": "/api/stock-alerts", "method": "GET", "authenticated": true, "query": ["page", "pageSize", "search", "open"], "roles": ["Admin", "Operator", "Viewer"]},
} as const;
export type OperationId = keyof typeof operations;
export type OperationArguments = {
  "getLiveness": {  };
  "getSession": {  };
  "listProducts": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "code" | "name" | "stock" | "criticalStock" | "coverage"; "desc"?: boolean; "criticalOnly"?: boolean; "outlook"?: boolean; "archived"?: boolean } };
  "createProduct": { body: Schemas["ProductWrite"] };
  "listAccounts": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "code" | "name" | "balance"; "desc"?: boolean; "includeUntyped"?: boolean; "archived"?: boolean; "type"?: Schemas["AccountType"] } };
  "createAccount": { body: Schemas["AccountWrite"] };
  "listInvoices": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "number" | "date" | "total" | "status"; "desc"?: boolean; "accountId"?: string; "type"?: Schemas["InvoiceType"]; "status"?: Schemas["InvoiceStatus"]; "from"?: string; "to"?: string } };
  "createInvoice": { body: Schemas["InvoiceWrite"] };
  "getProduct": { path: { "id": string } };
  "updateProduct": { path: { "id": string }; body: Schemas["ProductEdit"] };
  "deleteProduct": { path: { "id": string }; query: { "rowVersion": string } };
  "getAccount": { path: { "id": string } };
  "updateAccount": { path: { "id": string }; body: Schemas["AccountEdit"] };
  "deleteAccount": { path: { "id": string }; query: { "rowVersion": string } };
  "getStockStatement": { path: { "id": string }; query?: { "desc"?: boolean; "page"?: number; "pageSize"?: number; "from"?: string; "to"?: string } };
  "getAccountStatement": { path: { "id": string }; query?: { "desc"?: boolean; "page"?: number; "pageSize"?: number; "from"?: string; "to"?: string } };
  "getOverview": {  };
  "getInvoice": { path: { "id": string } };
  "updateInvoice": { path: { "id": string }; body: Schemas["InvoiceEdit"] };
  "postInvoice": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "cancelInvoice": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "suggestMrp": { body: Schemas["MrpRequest"] };
  "listCashTransactions": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "number" | "date" | "amount" | "status"; "desc"?: boolean; "availableOnly"?: boolean; "accountId"?: string; "type"?: Schemas["CashTransactionType"]; "status"?: Schemas["InvoiceStatus"]; "from"?: string; "to"?: string } };
  "createCashTransaction": { body: Schemas["CashTransactionWrite"] };
  "getCashTransaction": { path: { "id": string } };
  "updateCashTransaction": { path: { "id": string }; body: Schemas["CashTransactionEdit"] };
  "postCashTransaction": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "cancelCashTransaction": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "getAccountStatementV2": { path: { "id": string }; query?: { "desc"?: boolean; "page"?: number; "pageSize"?: number; "from"?: string; "to"?: string } };
  "listPurchaseOrders": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "number"; "desc"?: boolean; "overdueOnly"?: boolean } };
  "createPurchaseOrder": { body: Schemas["PurchaseOrderWrite"] };
  "getPurchaseOrder": { path: { "id": string } };
  "updatePurchaseOrder": { path: { "id": string }; body: Schemas["PurchaseOrderEdit"] };
  "postPurchaseOrder": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "cancelPurchaseOrder": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "receiveGoods": { body: Schemas["ReceiptWrite"] };
  "listGoodsReceipts": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "number"; "desc"?: boolean; "purchaseOrderId"?: string } };
  "getGoodsReceipt": { path: { "id": string } };
  "cancelGoodsReceipt": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "invoiceGoodsReceipt": { path: { "id": string }; body: Schemas["ReceiptInvoiceWrite"] };
  "getStockStatementV2": { path: { "id": string }; query?: { "desc"?: boolean; "page"?: number; "pageSize"?: number; "from"?: string; "to"?: string } };
  "suggestMrpFromOrders": { body: Schemas["OrderMrpRequest"] };
  "listInvoiceAllocations": { path: { "id": string }; query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: null | null; "desc"?: boolean } };
  "listOpenInvoices": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "number"; "desc"?: boolean; "overdueOnly"?: boolean; "type"?: Schemas["InvoiceType"]; "includeSettled"?: boolean } };
  "getFinancialPeriod": {  };
  "allocatePayment": { body: Schemas["AllocationWrite"] };
  "reverseAllocation": { path: { "id": string }; body: Schemas["VersionWrite"] };
  "setInvoiceDueDate": { path: { "id": string }; body: Schemas["DueDateWrite"] };
  "closeFinancialPeriod": { body: Schemas["PeriodWrite"] };
  "listAuditEvents": { query?: { "page"?: number; "pageSize"?: number; "entityType"?: string; "entityId"?: string; "from"?: string; "to"?: string } };
  "getReadiness": {  };
  "archiveProduct": { path: { "id": string }; body: Schemas["ArchiveWrite"] };
  "archiveAccount": { path: { "id": string }; body: Schemas["ArchiveWrite"] };
  "getDashboard": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "sort"?: "date" | "amount"; "status"?: "completed" | "pending" | "critical" | "cancelled" } };
  "getAssistantStatus": {  };
  "askAssistant": { body: Schemas["AssistantQuestion"] };
  "listStockAlerts": { query?: { "page"?: number; "pageSize"?: number; "search"?: string; "open"?: boolean } };
};
export type OperationResponses = {
  "getLiveness": Schemas["Health"];
  "getSession": Schemas["Session"];
  "listProducts": Schemas["PageProductView"];
  "createProduct": Schemas["ProductView"];
  "listAccounts": Schemas["PageAccountView"];
  "createAccount": Schemas["AccountView"];
  "listInvoices": Schemas["PageInvoiceSummary"];
  "createInvoice": Schemas["InvoiceView"];
  "getProduct": Schemas["ProductView"];
  "updateProduct": Schemas["ProductView"];
  "deleteProduct": Schemas["ProductView"];
  "getAccount": Schemas["AccountView"];
  "updateAccount": Schemas["AccountView"];
  "deleteAccount": Schemas["AccountView"];
  "getStockStatement": Schemas["StatementView"];
  "getAccountStatement": Schemas["StatementView"];
  "getOverview": Schemas["OverviewView"];
  "getInvoice": Schemas["InvoiceView"];
  "updateInvoice": Schemas["InvoiceView"];
  "postInvoice": Schemas["InvoiceView"];
  "cancelInvoice": Schemas["InvoiceView"];
  "suggestMrp": Schemas["MrpResult"];
  "listCashTransactions": Schemas["PageCashTransactionView"];
  "createCashTransaction": Schemas["CashTransactionView"];
  "getCashTransaction": Schemas["CashTransactionView"];
  "updateCashTransaction": Schemas["CashTransactionView"];
  "postCashTransaction": Schemas["CashTransactionView"];
  "cancelCashTransaction": Schemas["CashTransactionView"];
  "getAccountStatementV2": Schemas["AccountStatementV2"];
  "listPurchaseOrders": Schemas["PageOrderView"];
  "createPurchaseOrder": Schemas["OrderView"];
  "getPurchaseOrder": Schemas["OrderView"];
  "updatePurchaseOrder": Schemas["OrderView"];
  "postPurchaseOrder": Schemas["OrderView"];
  "cancelPurchaseOrder": Schemas["OrderView"];
  "receiveGoods": Schemas["ReceiptView"];
  "listGoodsReceipts": Schemas["PageReceiptView"];
  "getGoodsReceipt": Schemas["ReceiptView"];
  "cancelGoodsReceipt": Schemas["ReceiptView"];
  "invoiceGoodsReceipt": Schemas["InvoiceView"];
  "getStockStatementV2": Schemas["StockStatementV2"];
  "suggestMrpFromOrders": Schemas["MrpResult"];
  "listInvoiceAllocations": Schemas["PageAllocationView"];
  "listOpenInvoices": Schemas["PageOpenInvoiceView"];
  "getFinancialPeriod": Schemas["PeriodView"];
  "allocatePayment": Schemas["AllocationView"];
  "reverseAllocation": Schemas["AllocationView"];
  "setInvoiceDueDate": Schemas["OpenInvoiceView"];
  "closeFinancialPeriod": Schemas["PeriodView"];
  "listAuditEvents": Schemas["PageAuditView"];
  "getReadiness": Schemas["ReadinessView"];
  "archiveProduct": Schemas["ProductView"];
  "archiveAccount": Schemas["AccountView"];
  "getDashboard": Schemas["DashboardView"];
  "getAssistantStatus": Schemas["AssistantAvailability"];
  "askAssistant": Schemas["AssistantAnswer"];
  "listStockAlerts": Schemas["PageStockAlertView"];
};
