"""Real-role end-to-end checks for the backend extensions; disposable candidate DB only."""
from datetime import datetime,timedelta,timezone
def run(api,dev,tokens,manifest,cfg,check,expect,headers):
    product=manifest['products'][0]
    account=dev.request(api+'/api/accounts?pageSize=1',headers=headers('Viewer'))['items'][0]
    accountid=account['id'];before_balance=account['currentBalance']
    stock=lambda:dev.request(api+'/api/products/'+product,headers=headers('Viewer'))['currentStock']
    before_stock=stock();now=datetime.now(timezone.utc).isoformat()
    payload={'number':'REAL-ORDER','idempotencyKey':'REAL-ORDER','accountId':accountid,'expectedAt':now,'items':[{'productId':product,'quantity':3,'unitPrice':10,'taxRate':0}]}
    expect('/api/purchase-orders',403,payload,'Viewer')
    order=dev.request(api+'/api/purchase-orders',payload,headers('Operator'))
    check(order['status']==1,'real Operator creates immutable draft order')
    order=dev.request(api+'/api/purchase-orders/'+order['id']+'/post',{'rowVersion':order['rowVersion']},headers('Operator'))
    r={'number':'REAL-RECEIPT','idempotencyKey':'REAL-RECEIPT','purchaseOrderId':order['id'],'receivedAt':now,'items':[{'purchaseOrderItemId':order['items'][0]['id'],'quantity':1}]}
    expect('/api/goods-receipts',403,r,'Viewer')
    receipt=dev.request(api+'/api/goods-receipts',r,headers('Operator'))
    check(stock()==before_stock+1,'real receipt adds stock')
    mrp=dev.request(api+'/api/mrp/from-orders',{'items':[{'productId':product,'leadTimeDays':7}]},headers('Operator'))
    check(mrp['incomingQuantitySource']=='open_purchase_orders' and mrp['suggestions'][0]['confirmedIncomingQuantity']==2,'real MRP derives remaining two units from open order')
    invoice=dev.request(api+'/api/goods-receipts/'+receipt['id']+'/invoice',{'number':'REAL-RECEIPT-INVOICE','idempotencyKey':'REAL-RECEIPT-INVOICE','invoiceDate':now},headers('Operator'))
    invoice=dev.request(api+'/api/invoices/'+invoice['id']+'/post',{'rowVersion':invoice['rowVersion']},headers('Operator'))
    check(stock()==before_stock+1,'real receipt invoice never duplicates stock')
    c=dev.request(api+'/api/cash-transactions',{'number':'REAL-RECEIPT-PAY','idempotencyKey':'REAL-RECEIPT-PAY','accountId':accountid,'type':2,'transactionDate':now,'amount':10,'description':'Isolated E2E'},headers('Operator'))
    c=dev.request(api+'/api/cash-transactions/'+c['id']+'/post',{'rowVersion':c['rowVersion']},headers('Operator'))
    allocation=dev.request(api+'/api/payment-allocations',{'idempotencyKey':'REAL-ALLOCATION','invoiceId':invoice['id'],'cashTransactionId':c['id'],'amount':10},headers('Operator'))
    check(dev.request(api+'/api/accounts/'+accountid,headers=headers('Viewer'))['currentBalance']==before_balance,'real allocation does not double-change balance')
    expect('/api/audit-events',403,role='Operator')
    audit=dev.request(api+'/api/audit-events?entityType=PaymentAllocation',headers=headers('Admin'))
    check(audit['totalCount']==1 and audit['items'][0]['createdBy'] is not None,'Admin reads actor-attributed audit')
    dev.request(api+'/api/payment-allocations/'+allocation['id']+'/reverse',{'rowVersion':allocation['rowVersion']},{**headers('Admin'),'X-Change-Reason':'E2E reversal'})
    dev.request(api+'/api/cash-transactions/'+c['id']+'/cancel',{'rowVersion':c['rowVersion']},headers('Admin'))
    dev.request(api+'/api/invoices/'+invoice['id']+'/cancel',{'rowVersion':invoice['rowVersion']},headers('Admin'))
    receipt=dev.request(api+'/api/goods-receipts/'+receipt['id'],headers=headers('Viewer'))
    dev.request(api+'/api/goods-receipts/'+receipt['id']+'/cancel',{'rowVersion':receipt['rowVersion']},headers('Admin'))
    order=dev.request(api+'/api/purchase-orders/'+order['id'],headers=headers('Viewer'))
    dev.request(api+'/api/purchase-orders/'+order['id']+'/cancel',{'rowVersion':order['rowVersion']},headers('Admin'))
    check(stock()==before_stock and dev.request(api+'/api/accounts/'+accountid,headers=headers('Viewer'))['currentBalance']==before_balance,'whole procurement/payment workflow reverses to original ledger totals')
    period={'closedThrough':(datetime.now(timezone.utc).date()-timedelta(days=1)).isoformat(),'reason':'Isolated E2E closure'}
    expect('/api/financial-period/close',403,period,'Operator')
    closed=dev.request(api+'/api/financial-period/close',period,headers('Admin'))
    check(closed['closedThrough']==period['closedThrough'],'real Admin closes only disposable tenant period')
    draft=dev.request(api+'/api/invoices',{'number':'CLOSED-PERIOD','idempotencyKey':'CLOSED-PERIOD','accountId':accountid,'type':2,'invoiceDate':(datetime.now(timezone.utc)-timedelta(days=1)).isoformat(),'items':[{'productId':product,'quantity':1,'unitPrice':1,'taxRate':0}]},headers('Operator'))
    expect('/api/invoices/'+draft['id']+'/post',409,{'rowVersion':draft['rowVersion']},'Operator')
    check(dev.request(api+'/health/ready')['status']=='ready','SQL and AI readiness with actual candidate services')
