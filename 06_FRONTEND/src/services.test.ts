import {beforeEach,describe,expect,it,vi} from 'vitest';
import {readFileSync} from 'node:fs';
import {resolve} from 'node:path';
import {api,ApiError,requestJson,setTokenProvider} from './api';
import {erp,callOperation,operationPath,type OperationArguments,type OperationId} from './services';
import {operations} from './generated/api-contract';

const document=JSON.parse(readFileSync(resolve(process.cwd(),'../01_DOKUMANTASYON/OpenApi.v1.json'),'utf8'));
const json=(body:unknown,status=200,headers:Record<string,string>={})=>
 new Response(JSON.stringify(body),{status,headers:{'Content-Type':'application/json',...headers}});
const uuid='11111111-1111-4111-8111-111111111111';
function example(schema:any):unknown{
 if(schema.$ref)return example(document.components.schemas[schema.$ref.split('/').pop()]);
 if(schema.enum)return schema.enum[0];
 if(schema.type==='object')
  return Object.fromEntries(Object.entries(schema.properties||{}).filter(([key])=>(schema.required||[]).includes(key)).map(([key,value])=>
   [key,example(value)]));
 if(schema.type==='array')return [example(schema.items)];
 if(schema.type==='boolean')return false;
 if(schema.type==='integer'||schema.type==='number')return schema.minimum||1;
 if(schema.format==='uuid')return uuid;
 if(schema.format==='byte')return 'AAAAAAAAAAE=';
 if(schema.format==='date')return '2026-11-21';
 if(schema.format==='date-time')return '2026-11-22T00:00:00Z';
 return 'VALUE';
}
beforeEach(()=>{setTokenProvider(()=>'memory-token');vi.stubGlobal('fetch',vi.fn(async()=>json({ok:true})));});
describe('OpenAPI operation integration',()=>{
 for(const [path,methods] of Object.entries(document.paths) as [string,Record<string,any>][]){
  for(const [method,operation] of Object.entries(methods)){
  it(operation.operationId+' sends current path, method, parameters, body and auth',async()=>{
   const id=operation.operationId as OperationId;
   const args:any={};const expectedQuery=new URLSearchParams();
   for(const parameter of operation.parameters
    ||[]){
     const value=example(parameter.schema);
     (args[parameter.in]??={})[parameter.name]=value;
     if(parameter.in==='query'&&value!==null&&value!==undefined&&value!=='')expectedQuery.set(parameter.name,String(value));
    }
   if(operation.requestBody)args.body=example(operation.requestBody.content['application/json'].schema);
   await callOperation(id,args);
   const [url,init]=(globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls[0];
   expect(url).toBe(path.replaceAll('{id}',uuid)+(expectedQuery.size?'?'+expectedQuery.toString():''));
   expect(init.method).toBe(method.toUpperCase());expect(init.credentials).toBe('omit');expect(init.redirect).toBe('error');
   expect(new Headers(init.headers).get('Authorization')).toBe(operation.security?.length?'Bearer memory-token':null);
   expect(init.body).toBe(args.body===undefined?undefined:JSON.stringify(args.body));
   expect(operations[id].roles).toEqual(operation['x-required-roles']||[]);
  });
 }}
 it('covers every operation and generated method',()=>{
  expect(Object.keys(erp).sort()).toEqual(Object.keys(operations).sort());
  expect(Object.keys(erp)).toHaveLength(57);
 });
 it('preserves Header instances and replaces caller Authorization',async()=>{
  await api('/products',{headers:new Headers({'X-Change-Reason':'Correction',Authorization:'wrong'})});
  const headers=new Headers((globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls[0][1].headers);
  expect(headers.get('X-Change-Reason')).toBe('Correction');
  expect(headers.get('Authorization')).toBe('Bearer memory-token');
 });
 it('public readiness does not require or send token',async()=>{
  setTokenProvider(()=>undefined);
  await erp.getReadiness();
  expect(new Headers((globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls[0][1].headers).has('Authorization')).toBe(false);
 });
 it('retains problem trace and Retry-After without automatic write retries',async()=>{
  vi.stubGlobal(
   'fetch',
   vi.fn(async()=>json({detail:'Conflict',traceId:'problem-trace'},409,{'X-Trace-Id':'header-trace','Retry-After':'5'}))
  );
  await expect(erp.postInvoice({path:{id:uuid},body:{rowVersion:'AAAAAAAAAAE='}})).rejects.toMatchObject({
   status:409,
   traceId:'header-trace',
   retryAfter:'5'
  });
  expect(globalThis.fetch).toHaveBeenCalledTimes(1);
 });
 it('passes audit reason and stable idempotency payload on user retry',async()=>{
  const args={
   body:{number:'PAY',idempotencyKey:'stable-key',accountId:uuid,type:2 as const,transactionDate:'2026-11-22T00:00:00Z',amount:1}
  };
  await erp.createCashTransaction(args,{reason:'Payment'});
  await erp.createCashTransaction(args,{reason:'Payment'});
  const calls=(globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls;
  expect(calls[0][1].body).toBe(calls[1][1].body);
  expect(new Headers(calls[0][1].headers).get('X-Change-Reason')).toBe('Payment');
 });
 it('rejects oversized reason before sending a write',async()=>{
  await expect(erp.closeFinancialPeriod(
   {body:{closedThrough:'2026-11-21',reason:'closure'}},
   {reason:'x'.repeat(501)}
  )).rejects.toMatchObject({
   status:400
  });
  expect(globalThis.fetch).not.toHaveBeenCalled();
 });
 it('encodes path IDs and preserves false and zero query values',()=>{
  expect(operationPath('getProduct',{path:{id:'a/b?x'}})).toBe('/api/products/a%2Fb%3Fx');
  expect(operationPath(
   'listProducts',
   {query:{page:0,criticalOnly:false,search:'% &'}}
  )).toBe('/api/products?page=0&search=%25+%26&criticalOnly=false');
 });
 it('blocks an off-origin request without exposing token',async()=>{
  await expect(requestJson('https://outside.example/api')).rejects.toMatchObject({status:400});
  expect(globalThis.fetch).not.toHaveBeenCalled();
 });
 it('converts connection failures to an actionable error without retry',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>{throw new TypeError('private network internals');}));
  await expect(erp.getOverview()).rejects.toMatchObject({status:0});
  expect(globalThis.fetch).toHaveBeenCalledTimes(1);
 });
 it('preserves caller abort without turning it into session expiry',async()=>{
  const controller=new AbortController();
  controller.abort();
  vi.stubGlobal('fetch',vi.fn(async()=>{throw new DOMException('Aborted','AbortError');}));
  await expect(erp.getOverview({},{signal:controller.signal})).rejects.toMatchObject({name:'AbortError'});
 });
 it('bounds requests and reports ambiguous write completion on timeout',async()=>{
  vi.stubGlobal(
   'fetch',
   vi.fn((_url:string,options:RequestInit)=>
    new Promise((_resolve,reject)=>options.signal!.addEventListener('abort',()=>reject(new DOMException('Aborted','AbortError')))))
  );
  await expect(erp.postInvoice({path:{id:uuid},body:{rowVersion:'AAAAAAAAAAE='}},{timeoutMs:10})).rejects.toMatchObject({status:504});
  expect(globalThis.fetch).toHaveBeenCalledTimes(1);
 });
 it('rejects malformed successful JSON instead of returning false success',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>new Response('<html>unexpected</html>',{status:200})));
  await expect(erp.getOverview()).rejects.toMatchObject({status:502});
 });
 it('handles empty error responses and avoids rendering HTML internals',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>new Response('<html>private</html>',{status:500})));
  await expect(erp.getOverview()).rejects.toThrow('İşlem tamamlanamadı.');
 });
 it('handles a successful empty response',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>new Response(null,{status:204})));
  await expect(api('/products')).resolves.toBeUndefined();
 });
 it('uses current v2 statement endpoints',async()=>{
  await erp.getAccountStatementV2({path:{id:uuid}});
  await erp.getStockStatementV2({path:{id:uuid}});
  const calls=(globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls;
  expect(calls.map(c=>c[0])).toEqual(['/api/v2/accounts/'+uuid+'/statement','/api/v2/products/'+uuid+'/movements']);
 });
});
