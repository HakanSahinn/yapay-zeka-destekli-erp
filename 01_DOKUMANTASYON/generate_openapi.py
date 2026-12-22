"""Maintain the reviewed ERP v1 contract without adding a runtime dependency.

Run from any directory. --check only verifies that the committed JSON is current.
Phase10Checks verifies routes, policies, DTOs and HTTP samples.
"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
S = {}
def ref(name): return {'$ref': '#/components/schemas/' + name}
def string(**kw): return {'type': 'string', **kw}
def number(**kw): return {'type': 'number', 'format': 'decimal', **kw}
def integer(**kw): return {'type': 'integer', 'format': 'int32', **kw}
def array(item, **kw): return {'type':'array','items':item,**kw}
def obj(name, fields, required=None):
    S[name]={'type':'object','properties':fields,'required':list(fields) if required is None else required}
    return ref(name)
uuid=string(format='uuid')
timestamp=string(format='date-time')
version=string(format='byte',minLength=12,maxLength=12,description='SQL rowversion: exactly 8 bytes, represented as base64. Opaque concurrency token; not a date or number.',example='AAAAAAAAAAE=')
code=string(minLength=1,maxLength=50)
name=string(minLength=1,maxLength=200)
obj('ProductWrite',{'code':code,'name':name,'unit':string(minLength=1,maxLength=20),'criticalStock':number(minimum=0,maximum=99999999999999,multipleOf=.0001)})
obj('ProductView',{'id':uuid,**S['ProductWrite']['properties'],'currentStock':number(),'rowVersion':version,
    'averageDailySales':number(nullable=True,description='Average over the 30 days ending yesterday. Null unless outlook=true.'),
    'dailyStock':array(number(),nullable=True,description='End-of-day stock for the 30 days ending today, oldest first. Null unless outlook=true.')})
S['AccountType']=integer(enum=[1,2,3],nullable=True,description='1 Customer; 2 Supplier; 3 Both. Null when the card predates this field.')
contact={'type':ref('AccountType'),'taxNumber':string(nullable=True,maxLength=11,description='10 digits (tax number) or 11 digits (national ID).'),
         'phone':string(nullable=True,maxLength=30),'email':string(nullable=True,maxLength=254),'address':string(nullable=True,maxLength=500)}
obj('AccountWrite',{'code':code,'name':name,**contact},required=['code','name'])
obj('AccountView',{'id':uuid,'code':code,'name':name,'currentBalance':number(),'rowVersion':version,**contact})
for label in ['Product','Account']:
    obj(label+'Edit',{'value':ref(label+'Write'),'rowVersion':version})
S['InvoiceType']=integer(enum=[1,2],description='1 Sale; 2 Purchase. JSON uses numbers, not enum names.')
S['InvoiceStatus']=integer(enum=[1,2,3],description='1 Draft; 2 Posted; 3 Cancelled.')
obj('LineWrite',{'productId':uuid,'quantity':number(exclusiveMinimum=True,minimum=0,maximum=1000000000,multipleOf=.0001),
                 'unitPrice':number(minimum=0,maximum=1000000000,multipleOf=.0001),'taxRate':number(minimum=0,maximum=100,multipleOf=.01)})
obj('InvoiceWrite',{'number':code,'idempotencyKey':string(minLength=1,maxLength=100),'accountId':uuid,'type':ref('InvoiceType'),
                    'invoiceDate':timestamp,'items':array(ref('LineWrite'),minItems=1,maxItems=500)})
obj('InvoiceEdit',{'value':ref('InvoiceWrite'),'rowVersion':version})
obj('VersionWrite',{'rowVersion':version})
obj('LineView',{**S['LineWrite']['properties'],'lineNumber':integer(),'netAmount':number(),'taxAmount':number(),'totalAmount':number()})
obj('InvoiceView',{'id':uuid,'number':code,'accountId':uuid,'type':ref('InvoiceType'),'status':ref('InvoiceStatus'),
                   'invoiceDate':timestamp,'netTotal':number(),'taxTotal':number(),'grandTotal':number(),'rowVersion':version,
                   'items':array(ref('LineView')),'idempotencyKey':string()})
obj('InvoiceSummary',{'id':uuid,'number':code,'accountId':uuid,'accountName':name,'type':ref('InvoiceType'),
                      'status':ref('InvoiceStatus'),'invoiceDate':timestamp,'grandTotal':number(),'rowVersion':version})
obj('MovementView',{'id':uuid,'invoiceId':uuid,'invoiceNumber':string(),'occurredAt':timestamp,'delta':number(),
                    'reversalOfId':{**uuid,'nullable':True}})
for label in ['ProductView','AccountView','InvoiceSummary','MovementView']:
    obj('Page'+label,{'items':array(ref(label)),'page':integer(),'pageSize':integer(),'totalCount':integer()})
obj('StatementView',{'entityId':uuid,'from':{**timestamp,'nullable':True},'to':{**timestamp,'nullable':True},
                     'opening':number(),'change':number(),'closing':number(),'movements':ref('PageMovementView')})
obj('OverviewView',{**{key:integer() for key in ['productCount','accountCount','criticalProductCount','draftInvoiceCount','postedInvoiceCount','cancelledInvoiceCount']},
                    **{key:number() for key in ['postedSalesTotal','postedPurchasesTotal','receivables','payables']}})
obj('MrpInput',{'productId':uuid,'leadTimeDays':integer(minimum=1,maximum=30),'confirmedIncomingQuantity':number(minimum=0,maximum=1000000000000,multipleOf=.0001)})
obj('MrpRequest',{'items':array(ref('MrpInput'),minItems=1,maxItems=10,description='Product IDs must be unique; incoming quantities are explicit planner input.')})
obj('DailyQuantity',{'date':string(format='date'),'quantity':number()})
obj('MrpSuggestion',{'productId':uuid,'overdueIncomingQuantity':number(nullable=True,description='Unreceived overdue orders, including those excluded by the planner.'),'code':string(),'leadTimeDays':integer(),**{key:number() for key in ['currentStock','safetyStock','confirmedIncomingQuantity','predictedDemand','suggestedPurchaseQuantity']},
                     'selectedModel':string(enum=['xgboost','seasonal_naive']),'selectedModelTestMae':{'type':'number','format':'double'},'baselineTestMae':{'type':'number','format':'double'},
                     'modelUnderperformsBaseline':{'type':'boolean'},'stockRowVersion':version,
                     **{key:{'type':'number','format':'double'} for key in ['selectedModelTestRmse','baselineTestRmse']},
                     **{key:{'type':'number','format':'double','nullable':True} for key in ['selectedModelTestMapePercent','baselineTestMapePercent']},
                     'recentSales':array(ref('DailyQuantity'),description='Posted sales of the 60 days ending yesterday; days without sales are zero.'),
                     'dailyForecast':array(ref('DailyQuantity'),description='30 days starting on planningDate. The first leadTimeDays add up to predictedDemand.')})
obj('MrpResult',{'generatedAt':timestamp,'planningDate':string(format='date'),'incomingQuantitySource':string(enum=['planner_input']),'suggestions':array(ref('MrpSuggestion')),
    'skipped':array(ref('MrpSkipped'),description='Products without enough sales history; no silent zero demand.')})
obj('MrpSkipped',{'productId':uuid,'code':string(),'reason':string()})
obj('Session',{'subject':uuid,'name':string(),'tenantId':uuid,'roles':array(string())})
obj('Health',{'status':string(enum=['alive'])})
obj('ProblemDetails',{'type':string(),'title':string(),'status':integer(),'detail':string(nullable=True),'instance':string(nullable=True),'traceId':string()},required=['type','title','status'])
for schema_name, defaults in [('ProductWrite', ['criticalStock']), ('LineWrite', ['unitPrice','taxRate']), ('MrpInput', ['confirmedIncomingQuantity'])]:
    for field in defaults:
        S[schema_name]['required'].remove(field)
        S[schema_name]['properties'][field]['default']=0

def param(name,schema,where='query',required=False,description=''):
    return {'name':name,'in':where,'required':required,'schema':schema,**({'description':description} if description else {})}
def paging(sorts):
    return [param('page',integer(minimum=1,default=1)),param('pageSize',integer(minimum=1,maximum=100,default=25)),
            param('search',string(maxLength=200)),param('sort',string(enum=sorts) if sorts else string(nullable=True,enum=[None])),param('desc',{'type':'boolean','default':False})]
dates=[param('from',timestamp,description='Inclusive lower bound. Supply ISO 8601 with Z or explicit offset.'),param('to',timestamp,description='Exclusive upper bound; must be later than from if both supplied.')]
statement=[param('desc',{'type':'boolean','default':False}),param('page',integer(minimum=1,default=1)),param('pageSize',integer(minimum=1,maximum=100,default=25)),*dates]
paths={}

S['CashTransactionType']=integer(enum=[1,2],description='1 Collection reduces account balance; 2 Payment increases account balance.')
obj('CashTransactionWrite',{'number':code,'idempotencyKey':string(minLength=1,maxLength=100),'accountId':uuid,
    'type':ref('CashTransactionType'),'transactionDate':timestamp,'amount':number(minimum=0,exclusiveMinimum=True,maximum=9999999999999999.99,multipleOf=.01),
    'description':string(nullable=True,maxLength=500)},required=['number','idempotencyKey','accountId','type','transactionDate','amount'])
obj('CashTransactionEdit',{'value':ref('CashTransactionWrite'),'rowVersion':version})
obj('CashTransactionView',{'id':uuid,'availableAmount':number(nullable=True,description='Unallocated amount on posted list rows.'),**S['CashTransactionWrite']['properties'],'status':ref('InvoiceStatus'),'rowVersion':version})
obj('AccountMovementV2',{'id':uuid,'sourceType':string(enum=['Invoice','CashTransaction']),'sourceId':uuid,'sourceNumber':string(),
    'invoiceId':{**uuid,'nullable':True},'cashTransactionId':{**uuid,'nullable':True},'occurredAt':timestamp,'delta':number(),'reversalOfId':{**uuid,'nullable':True}})
for label in ['CashTransactionView','AccountMovementV2']:
    obj('Page'+label,{'items':array(ref(label)),'page':integer(),'pageSize':integer(),'totalCount':integer()})
obj('AccountStatementV2',{**S['StatementView']['properties'],'movements':ref('PageAccountMovementV2')})
def operation(path,method,identifier,response,body=None,parameters=None,write=False,public=False,description=''):
    error={'description':'Business/validation errors may contain application/problem+json. Authentication, model binding, routing or middleware errors may have an empty body; do not require JSON on every failure.',
           'content':{'application/problem+json':{'schema':ref('ProblemDetails')}}}
    responses={'200':{'description':'Success. Mutations return the persisted representation; creation is 200, not 201.','content':{'application/json':{'schema':ref(response)}}}}
    for status in (['500'] if public else ['400','401','403','404','409','500']): responses[status]=error
    if identifier=='suggestMrp':
        for status in ['422','502','503']: responses[status]=error
    entry={'operationId':identifier,'summary':identifier,'description':description,'tags':['Planning' if 'mrp' in path else 'System' if public or path.endswith('session') else 'Invoices' if 'invoices' in path else 'Products' if 'products' in path else 'Accounts'],
           'security':[] if public else [{'bearerAuth':[]}], 'x-required-roles':[] if public else ['Admin','Operator'] if write else ['Admin','Operator','Viewer'], 'responses':responses}
    params=([param('id',uuid,'path',True)] if '{id}' in path else [])+(parameters or [])
    if params: entry['parameters']=params
    if body: entry['requestBody']={'required':True,'content':{'application/json':{'schema':ref(body)}}}
    paths.setdefault(path,{})[method]=entry
operation('/health/live','get','getLiveness','Health',public=True,description='Process liveness only; not a SQL/identity/AI readiness check.')
operation('/api/session','get','getSession','Session')
operation('/api/products','get','listProducts','PageProductView',parameters=paging(['code','name','stock','criticalStock','coverage'])+[param('criticalOnly',{'type':'boolean'},description='true: threshold > 0 and stock <= threshold; false: all others; omitted: all.'),
    param('outlook',{'type':'boolean'},description='true: fills averageDailySales and dailyStock.')])
operation('/api/accounts','get','listAccounts','PageAccountView',parameters=paging(['code','name','balance'])+[param('includeUntyped',{'type':'boolean','default':False})])
operation('/api/invoices','get','listInvoices','PageInvoiceSummary',parameters=paging(['number','date','total','status'])+[param('accountId',uuid),param('type',ref('InvoiceType')),param('status',ref('InvoiceStatus')),*dates])
for resource,label in [('products','Product'),('accounts','Account')]:
    operation('/api/'+resource+'/{id}','get','get'+label,label+'View')
    operation('/api/'+resource,'post','create'+label,label+'View',body=label+'Write',write=True,description='No creation idempotency key for master cards. Duplicate code returns 409; codes remain reserved after soft delete.')
    operation('/api/'+resource+'/{id}','put','update'+label,label+'View',body=label+'Edit',write=True,description='Full card update with current rowVersion; balances cannot be set from DTOs.')
operation('/api/products/{id}/movements','get','getStockStatement','StatementView',parameters=statement)
operation('/api/accounts/{id}/statement','get','getAccountStatement','StatementView',parameters=statement)
operation('/api/overview','get','getOverview','OverviewView')
operation('/api/invoices/{id}','get','getInvoice','InvoiceView')
operation('/api/invoices','post','createInvoice','InvoiceView',body='InvoiceWrite',write=True,description='Idempotency key is a BODY property scoped to tenant. Same key + same payload returns same invoice; different payload is 409. Draft has no ledger effect.')
operation('/api/invoices/{id}','put','updateInvoice','InvoiceView',body='InvoiceEdit',write=True,description='Draft only; replaces ALL lines atomically. Preserve creation idempotencyKey. Current header rowVersion is required.')
for action in ['post','cancel']:
    operation('/api/invoices/{id}/'+action,'post',action+'Invoice','InvoiceView',body='VersionWrite',write=True,description='Current rowVersion required. Cancellation preserves records and reverses posted movements. Business/concurrency conflicts return 409; fetch current state before retrying.')
operation('/api/mrp/suggestions','post','suggestMrp','MrpResult',body='MrpRequest',write=True,description='Read-only planning, despite POST. No invoice/order/stock mutation. At most 10 unique products, 1..30 lead days. ceil4(max(0,demand+safety-stock-incoming)); changed stock snapshot/day gives 409. Errors never become zero demand. No automatic retry.')
doc={'openapi':'3.0.3','info':{'title':'Rota ERP API','version':'1.0.0','description':'Reviewed v1 business contract. JWT roles and GUID sub/tenant_id required. Tenant is never accepted from body/query. Numbers are JSON numbers backed by .NET decimal; client decimal precision needs care. Optional UI endpoints and /openapi/v1.json hosting are outside this business contract.'},
     'servers':[{'url':'/','description':'Same-origin API; local development uses https://localhost:7043'}],
     'security':[{'bearerAuth':[]}], 'paths':paths,'components':{'securitySchemes':{'bearerAuth':{'type':'http','scheme':'bearer','bearerFormat':'JWT','description':'Obtain token through configured HTTPS OIDC authorization code + S256 PKCE. Do not send tenant service secrets or passwords to this API.'}},'schemas':S}}
operation('/api/cash-transactions','get','listCashTransactions','PageCashTransactionView',parameters=paging(['number','date','amount','status'])+[param('availableOnly',{'type':'boolean','default':False}),param('accountId',uuid),param('type',ref('CashTransactionType')),param('status',ref('InvoiceStatus')),*dates])
operation('/api/cash-transactions','post','createCashTransaction','CashTransactionView',body='CashTransactionWrite',write=True,description='Draft; tenant-scoped idempotency key. No balance effect until posting.')
operation('/api/cash-transactions/{id}','get','getCashTransaction','CashTransactionView')
operation('/api/cash-transactions/{id}','put','updateCashTransaction','CashTransactionView',body='CashTransactionEdit',write=True,description='Draft only; preserve idempotency key and supply current rowVersion.')
for action in ['post','cancel']:
    operation('/api/cash-transactions/{id}/'+action,'post',action+'CashTransaction','CashTransactionView',body='VersionWrite',write=True,description='Atomic account ledger and balance update. Cancellation creates exact reversal; no stock effect. Same-state retries return existing result.')
operation('/api/v2/accounts/{id}/statement','get','getAccountStatementV2','AccountStatementV2',parameters=statement,description='All invoice and cash movements; occurredAt range [from,to), opening before from. Totals cover all rows, independent of page.')
paths['/api/accounts/{id}/statement']['get']['description']='Legacy invoice-only shape. Accounts with any cash-source movement return explanatory 409; use v2 even when cash postings have been reversed.'
doc['info']['version']='1.1.0'
from extend_contract import extend
extend(globals())

destination=ROOT/'01_DOKUMANTASYON/OpenApi.v1.json'
text=json.dumps(doc,ensure_ascii=False,indent=2)+'\n'
if '--check' in sys.argv[1:]:
    if not destination.is_file() or destination.read_text(encoding='utf-8')!=text:
        raise SystemExit('OpenApi.v1.json is stale; run generate_openapi.py and commit the output')
    print('OpenAPI contract matches its generator')
    sys.exit()
destination.write_text(text,encoding='utf-8')
print(f'Wrote {sum(len(v) for v in paths.values())} operations, {len(S)} schemas: {destination}')
