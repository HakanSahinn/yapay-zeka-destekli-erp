import {expect,it,vi} from 'vitest';
import {businessDay} from './business-day';
import {erp} from './services';
import {setTokenProvider} from './api';

it.skipIf(!process.env.ERP_CLIENT_TEST_API)('typed client completes real OIDC/procurement/payment/period workflow in disposable SQL',async()=>{
 const base=process.env.ERP_CLIENT_TEST_API!;const original=globalThis.fetch;
 vi.stubGlobal('fetch',(path:string,init:RequestInit)=>original(base+path,init));
 const roles:Record<string,string>={
  Admin:process.env.ERP_CLIENT_TEST_ADMIN!,
  Operator:process.env.ERP_CLIENT_TEST_OPERATOR!,
  Viewer:process.env.ERP_CLIENT_TEST_VIEWER!
 };
 const role=(name:string)=>setTokenProvider(()=>roles[name]);
 const now=new Date().toISOString(),productId=process.env.ERP_CLIENT_TEST_PRODUCT!;
 expect((await erp.getReadiness()).status).toBe('ready');expect((await erp.getLiveness()).status).toBe('alive');
 for(const name of Object.keys(roles)){role(name);expect((await erp.getSession()).roles).toContain(name);}
 role('Viewer');const account=(await erp.listAccounts({query:{pageSize:1,type:2,includeUntyped:true}})).items[0];
 const beforeBalance=account.currentBalance,beforeStock=(await erp.getProduct({path:{id:productId}})).currentStock;
 const orderBody={
  number:'CLIENT-ORDER',
  idempotencyKey:'CLIENT-ORDER',
  accountId:account.id,
  expectedAt:now,
  items:[{productId,quantity:3,unitPrice:10,taxRate:0}]
 };
 await expect(erp.createPurchaseOrder({body:orderBody})).rejects.toMatchObject({status:403});
 await expect(erp.listAuditEvents()).rejects.toMatchObject({status:403});
 role('Operator');let order=await erp.createPurchaseOrder({body:orderBody});expect(order.status).toBe(1);
 expect((await erp.createPurchaseOrder({body:orderBody})).id).toBe(order.id);
 order=await erp.postPurchaseOrder({path:{id:order.id},body:{rowVersion:order.rowVersion}});
 let receipt=await erp.receiveGoods({
  body:{
   number:'CLIENT-RECEIPT',
   idempotencyKey:'CLIENT-RECEIPT',
   purchaseOrderId:order.id,
   receivedAt:now,
   items:[{purchaseOrderItemId:order.items[0].id,quantity:1}]
  }
 });
 expect((await erp.getProduct({path:{id:productId}})).currentStock).toBe(beforeStock+1);
 expect((await erp.listGoodsReceipts({query:{purchaseOrderId:order.id}})).items[0].id).toBe(receipt.id);
 expect((await erp.listPurchaseOrders({query:{search:'CLIENT-ORDER'}})).totalCount).toBe(1);
 const plan=await erp.suggestMrpFromOrders({body:{items:[{productId,leadTimeDays:7}]}});
 expect(plan.incomingQuantitySource).toBe('open_purchase_orders');expect(plan.suggestions[0].confirmedIncomingQuantity).toBe(2);
 let invoice=await erp.invoiceGoodsReceipt({
  path:{id:receipt.id},
  body:{number:'CLIENT-INVOICE',idempotencyKey:'CLIENT-INVOICE',invoiceDate:now}
 });
 expect(invoice.goodsReceiptId).toBe(receipt.id);
 await expect(erp.postInvoice({path:{id:invoice.id},body:{rowVersion:'AAAAAAAAAAA='}})).rejects.toMatchObject({status:409});
 invoice=await erp.postInvoice({path:{id:invoice.id},body:{rowVersion:invoice.rowVersion}});
 expect((await erp.getProduct({path:{id:productId}})).currentStock).toBe(beforeStock+1);
 await erp.setInvoiceDueDate({path:{id:invoice.id},body:{dueDate:businessDay(now),invoiceRowVersion:invoice.rowVersion}});
 invoice=await erp.getInvoice({path:{id:invoice.id}});
 expect((await erp.listOpenInvoices({query:{search:'CLIENT-INVOICE'}})).items[0].outstanding).toBe(10);
 let cash=await erp.createCashTransaction({
  body:{number:'CLIENT-PAYMENT',idempotencyKey:'CLIENT-PAYMENT',accountId:account.id,type:2,transactionDate:now,amount:10}
 });
 cash=await erp.updateCashTransaction({
  path:{id:cash.id},
  body:{
   rowVersion:cash.rowVersion,
   value:{
    number:cash.number,
    idempotencyKey:cash.idempotencyKey,
    accountId:account.id,
    type:2,
    transactionDate:now,
    amount:10,
    description:'Client integration'
   }
  }
 });
 cash=await erp.postCashTransaction({path:{id:cash.id},body:{rowVersion:cash.rowVersion}});
 const allocation=await erp.allocatePayment(
  {body:{idempotencyKey:'CLIENT-ALLOCATION',invoiceId:invoice.id,cashTransactionId:cash.id,amount:10}},
  {reason:'Client integration allocation'}
 );
 expect((await erp.getAccount({path:{id:account.id}})).currentBalance).toBe(beforeBalance);
 expect((await erp.listOpenInvoices({query:{search:'CLIENT-INVOICE'}})).totalCount).toBe(0);
 const settled=await erp.listOpenInvoices({query:{search:'CLIENT-INVOICE',includeSettled:true,type:2}});
 expect(settled.items[0]).toMatchObject({id:invoice.id,allocated:10,outstanding:0,daysOverdue:0});
 expect((await erp.listCashTransactions({query:{search:'CLIENT-PAYMENT',availableOnly:true}})).totalCount).toBe(0);
 expect((await erp.listInvoiceAllocations({path:{id:invoice.id}})).items[0].id).toBe(allocation.id);
 expect((await erp.listCashTransactions({query:{search:'CLIENT-PAYMENT'}})).totalCount).toBe(1);
 const statement=await erp.getAccountStatementV2({path:{id:account.id},query:{pageSize:100,from:now}});
 const recent=await erp.getAccountStatementV2({path:{id:account.id},query:{pageSize:100,from:now,desc:true}});
 expect(recent.movements.items).toEqual([...statement.movements.items].reverse());
 expect(statement.movements.items.some(x=>x.sourceType==='CashTransaction'&&x.sourceId===cash.id)).toBe(true);
 expect((await erp.getStockStatementV2({path:{id:productId},query:{from:now,pageSize:100}})).movements.items.some(x=>
  x.sourceType==='GoodsReceipt'&&x.sourceId===receipt.id)).toBe(true);
 await expect(erp.getStockStatement({path:{id:productId}})).rejects.toMatchObject({status:409});
 role('Admin');
 const audit=await erp.listAuditEvents({query:{entityType:'PaymentAllocation',entityId:allocation.id}});
 expect(audit.items[0].reason).toBe('Client integration allocation');
 expect(audit.items[0].createdBy).toBeTruthy();
 expect(JSON.parse(audit.items[0].changesJson).$actor.New).toBeTruthy();
 await erp.reverseAllocation({path:{id:allocation.id},body:{rowVersion:allocation.rowVersion}},{reason:'Reverse integration allocation'});
 await erp.cancelCashTransaction({path:{id:cash.id},body:{rowVersion:cash.rowVersion}});
 await erp.cancelInvoice({path:{id:invoice.id},body:{rowVersion:invoice.rowVersion}});
 receipt=await erp.getGoodsReceipt({path:{id:receipt.id}});
 await erp.cancelGoodsReceipt({path:{id:receipt.id},body:{rowVersion:receipt.rowVersion}});
 order=await erp.getPurchaseOrder({path:{id:order.id}});
 await erp.cancelPurchaseOrder({path:{id:order.id},body:{rowVersion:order.rowVersion}});
 expect((await erp.getProduct({path:{id:productId}})).currentStock).toBe(beforeStock);
 expect((await erp.getAccount({path:{id:account.id}})).currentBalance).toBe(beforeBalance);
 const yesterday=new Date(Date.now()-86400000).toISOString();
 role('Operator');
 await expect(erp.closeFinancialPeriod({body:{closedThrough:businessDay(yesterday),reason:'Test'}})).rejects.toMatchObject({status:403});
 role('Admin');
 expect((await erp.getFinancialPeriod()).closedThrough).toBeNull();
 await erp.closeFinancialPeriod({body:{closedThrough:businessDay(yesterday),reason:'Disposable client test'}});
 const draft=await erp.createInvoice({
  body:{
   number:'CLIENT-CLOSED',
   idempotencyKey:'CLIENT-CLOSED',
   accountId:account.id,
   type:2,
   invoiceDate:yesterday,
   items:[{productId,quantity:1,unitPrice:1,taxRate:0}]
  }
 });
 await expect(erp.postInvoice({path:{id:draft.id},body:{rowVersion:draft.rowVersion}})).rejects.toMatchObject({status:409});
 const product=await erp.createProduct({body:{code:'CLIENT-PRODUCT',name:'Client product',unit:'EA',criticalStock:0}});
 expect((await erp.updateProduct({
  path:{id:product.id},
  body:{rowVersion:product.rowVersion,value:{code:product.code,name:'Updated product',unit:product.unit,criticalStock:1}}
 })).name).toBe('Updated product');
 const created=await erp.createAccount({body:{code:'CLIENT-ACCOUNT',name:'Client account',type:1,phone:'02125551212'}});
 const updated=await erp.updateAccount({
  path:{id:created.id},body:{rowVersion:created.rowVersion,value:{code:created.code,name:'Updated account'}}
 },{reason:'İletişim bilgisi değişmedi.'});
 expect(updated).toMatchObject({name:'Updated account',phone:'02125551212',type:1});
 const cleared=await erp.updateAccount({
  path:{id:created.id},body:{rowVersion:updated.rowVersion,value:{code:created.code,name:updated.name,phone:null}}
 });
 expect(cleared).toMatchObject({phone:null,type:1});
 role('Admin');
 const cardAudit=await erp.listAuditEvents({query:{entityId:created.id}});
 expect((await erp.listOpenInvoices({query:{overdueOnly:true,type:2}})).items.every(x=>x.daysOverdue>0&&x.type===2)).toBe(true);
 expect(cardAudit.items.some(x=>x.reason==='İletişim bilgisi değişmedi.')).toBe(true);
},120000);
