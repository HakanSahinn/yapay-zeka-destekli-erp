import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {readFileSync} from 'node:fs';
import {access,mkdtemp,readFile,rm} from 'node:fs/promises';
import {basename,dirname,join,resolve} from 'node:path';
import {tmpdir} from 'node:os';
import {setTimeout as delay} from 'node:timers/promises';

const ui=new URL(process.env.ERP_BROWSER_UI);
const api=new URL(process.env.ERP_CLIENT_TEST_API);
assert.equal(ui.origin,'https://localhost:7043');
assert.equal(api.hostname,'localhost');
assert.equal(api.protocol,'https:');
assert.notEqual(ui.origin,api.origin);
const {username,password}=JSON.parse(readFileSync(0,'utf8'));
const edge=process.env.ERP_EDGE_PATH||join(process.env['ProgramFiles(x86)'],'Microsoft','Edge','Application','msedge.exe');
await access(edge);
const root=resolve(tmpdir());
const profile=await mkdtemp(join(root,'erp-browser-test-'));
assert.equal(dirname(resolve(profile)),root);
assert.match(basename(profile),/^erp-browser-test-[a-zA-Z0-9]+$/);
let processError, socket;
const browser=spawn(edge,['--headless=new','--no-first-run','--disable-background-networking',
 '--remote-debugging-address=127.0.0.1','--remote-debugging-port=0','--user-data-dir='+profile,'about:blank'],
 {stdio:'ignore',windowsHide:true});
browser.on('error',error=>{processError=error;});

const deadline=Date.now()+110000;
async function until(label, callback, timeout=20000) {
 const limit=Math.min(Date.now()+timeout,deadline);
 while(Date.now()<limit) {
  if(processError)throw processError;
  const value=await callback();
  if(value)return value;
  await delay(100);
 }
 throw new Error('Browser check timed out: '+label);
}

let nextId=0;
const pending=new Map();
let proxyError, authorization;
const mutations=[];
const cancelled=new Set();
function cdp(method,params={}) { 
 if(socket?.readyState!==WebSocket.OPEN)return Promise.reject(new Error('Edge session is closed'));
 return new Promise((resolve,reject)=>{
  const id=++nextId;
  const timeout=setTimeout(()=>{
   pending.delete(id);
   reject(new Error('DevTools timeout: '+method));
  },12000);
  pending.set(id,{resolve,reject,timeout,method});
  socket.send(JSON.stringify({id,method,params}));
 });
}
// Ekran değişince sayfa bekleyen okumayı iptal eder; tarayıcı iptali bildirdiyse yanıtın ulaşmaması hata değildir.
async function abandoned(method,networkId) {
 for(let attempt=0;method==='GET'&&attempt<20;attempt++){
  if(cancelled.has(networkId))return true;
  await delay(50);
 }
 return false;
}
async function proxy({requestId,request,networkId}) {
 try {
  const source=new URL(request.url);
  assert.equal(source.origin,ui.origin);
  assert(source.pathname.startsWith('/api/'));
  const target=new URL(api.origin);
  target.pathname=source.pathname;
  target.search=source.search;
  const incoming=new Headers(request.headers);
  const headers=new Headers();
  for(const key of ['Authorization','Content-Type','X-Change-Reason']){
   const value=incoming.get(key);
   if(value)headers.set(key,value);
  }
  let body;
  if(request.postData!==undefined||request.hasPostData)body=request.postData??(await cdp('Network.getRequestPostData',{requestId:networkId})).postData;
  const response=await fetch(target,{method:request.method,headers,body,redirect:'error',signal:AbortSignal.timeout(12000)});
  if(source.pathname==='/api/session'&&response.ok)authorization=headers.get('Authorization');
  const bytes=Buffer.from(await response.arrayBuffer());
  if(request.method==='POST'&&source.pathname.startsWith('/api/invoices'))
   mutations.push({path:source.pathname,status:response.status});
  const type=response.headers.get('content-type');
  await cdp('Fetch.fulfillRequest',{requestId,responseCode:response.status,
   responseHeaders:type?[{name:'Content-Type',value:type}]:[],body:bytes.toString('base64')});
 } catch(error) {
  if(await abandoned(request.method,networkId))return;
  proxyError=error;
  await cdp('Fetch.failRequest',{requestId,errorReason:'Failed'}).catch(()=>{});
 }
}

async function page(fn,...args) {
 if(proxyError)throw proxyError;
 const source='('+String(fn)+')('+args.map(value=>JSON.stringify(value)).join(',')+')';
 try {
  const result=await cdp('Runtime.evaluate',{expression:source,returnByValue:true,awaitPromise:true});
  if(result.exceptionDetails)throw new Error('Browser action failed');
  return result.result.value;
 } catch(error) {
  if(/Runtime.evaluate.*(context|navigated)/i.test(error.message))return false;
  throw error;
 }
}
async function click(text,selector='button') {
 await until('click '+text,()=>page((text,selector)=>{
  const element=[...document.querySelectorAll(selector)].find(node=>node.textContent.trim()===text&&!node.disabled);
  if(!element)return false;
  element.click();
  return true;
 },text,selector));
}
async function fill(label,value) {
 await until('fill '+label,()=>page((label,value)=>{
  const input=[...document.querySelectorAll('dialog[open] label')].find(node=>node.querySelector('span')?.textContent===label)?.querySelector('input');
  if(!input)return false;
  Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(input,value);
  input.dispatchEvent(new Event('input',{bubbles:true}));
  return true;
 },label,value));
}
async function choose(label,id) {
 await until('choose '+label,()=>page((label,id)=>{
  const select=[...document.querySelectorAll('dialog[open] label')].find(node=>node.querySelector('span')?.textContent===label)?.querySelector('select');
  if(!select||![...select.options].some(option=>option.value===id))return false;
  select.value=id;
  select.dispatchEvent(new Event('change',{bubbles:true}));
  return true;
 },label,id));
}
async function read(path) {
 const response=await fetch(new URL(path,api),{headers:{Authorization:authorization},
  redirect:'error',signal:AbortSignal.timeout(12000)});
 assert.equal(response.status,200,'isolated ledger read');
 return response.json();
}

try {
 const port=await until('Edge debug port',async()=>{
  try{return Number((await readFile(join(profile,'DevToolsActivePort'),'utf8')).split(/\r?\n/)[0]);}
  catch(error){if(error.code!=='ENOENT')throw error;return false;}
 });
 const targets=await (await fetch('http://127.0.0.1:'+port+'/json/list',{signal:AbortSignal.timeout(3000)})).json();
 const endpoint=targets.find(target=>target.type==='page')?.webSocketDebuggerUrl;
 assert(endpoint,'Edge page target');
 socket=new WebSocket(endpoint);
 await new Promise((resolve,reject)=>{
  const timeout=setTimeout(()=>reject(new Error('Edge session connection timeout')),5000);
  socket.addEventListener('open',()=>{clearTimeout(timeout);resolve();},{once:true});
  socket.addEventListener('error',()=>{clearTimeout(timeout);reject(new Error('Edge session connection failed'));},{once:true});
 });
 socket.addEventListener('close',()=>{
  for(const command of pending.values()){
   clearTimeout(command.timeout);
   command.reject(new Error('Edge session closed: '+command.method));
  }
  pending.clear();
 });
 socket.addEventListener('message',event=>{
  const message=JSON.parse(event.data);
  if(message.method==='Fetch.requestPaused'){void proxy(message.params);return;}
  if(message.method==='Network.loadingFailed'&&message.params.canceled){cancelled.add(message.params.requestId);return;}
  const command=pending.get(message.id);
  if(!command)return;
  clearTimeout(command.timeout);
  pending.delete(message.id);
  if(message.error)command.reject(new Error(command.method+' '+message.error.message));
  else command.resolve(message.result);
 });
 await cdp('Network.enable');
 await cdp('Fetch.enable',{patterns:[{urlPattern:ui.origin+'/api/*',requestStage:'Request'}]});
 await cdp('Page.navigate',{url:ui.href});
 await click('Güvenli giriş');
 await until('Keycloak login form',()=>page(()=>{
  return location.origin==='https://localhost:8443'&&!!document.querySelector('#username')&&!!document.querySelector('#password');
 }));
 await page((user,secret)=>{
  document.querySelector('#username').value=user;
  document.querySelector('#password').value=secret;
  document.querySelector('#kc-login').click();
 },username,password);
 await until('authenticated ERP workspace',async()=>authorization&&await page(()=>location.origin==='https://localhost:7043'&&!!document.querySelector('nav a[href="/invoices"]')),35000);
 const session=await read('/api/session');
 assert(session.roles.includes('Operator'),'browser signed in with the Operator role');
 for(const width of [360,768,1440]) {
  await cdp('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:false});
  await until('workspace layout at '+width,()=>page(()=>{
   const search=document.querySelector('button[aria-label="Global arama"]');
   const alerts=document.querySelector('button[aria-label="Bildirimler"]');
   return search?.getBoundingClientRect().width>30&&
    alerts?.getBoundingClientRect().right<=innerWidth&&document.documentElement.scrollWidth<=innerWidth;
  }));
 }
 const product=(await read('/api/products?search=DEMO-P1')).items.find(item=>item.code==='DEMO-P1');
 const account=(await read('/api/accounts?search=DEMO-CARI')).items.find(item=>item.code==='DEMO-CARI');
 assert(product?.currentStock>=2,'isolated sale fixture stock');
 assert(account,'isolated sale fixture customer');

 await click('Faturalar','nav a');
 await click('Yeni fatura');
 await fill('Cari ara',account.code);
 await choose('Cari',account.id);
 await fill('Ürün 1 ara',product.code);
 await choose('Ürün 1',product.id);
 const ledgerQuery='?pageSize=100&from='+encodeURIComponent(new Date(Date.now()-120000).toISOString());
 const number='BROWSER-'+Date.now();
 await fill('Fatura numarası',number);
 await fill('Miktar','2');
 await fill('Birim fiyat','100');
 await click('Taslağı kaydet','dialog[open] button');
 await click('Onayla','dialog[open] button');
 await click('İşlemi doğrula','dialog[open] button');
 await until('posted invoice in UI',()=>page(()=>document.querySelector('dialog[open] .detail-meta .badge')?.textContent==='Onaylı'));
 assert.equal(mutations.length,2);
 assert(mutations.every(item=>item.status>=200&&item.status<300));
 const invoice=(await read('/api/invoices?search='+number)).items.find(item=>item.number===number);
 assert.equal(invoice.grandTotal,240);
 assert.equal((await read('/api/products/'+product.id)).currentStock,product.currentStock-2);
 const postedAccount=await read('/api/accounts/'+account.id);
 assert.equal(Math.round(postedAccount.currentBalance*100)-Math.round(account.currentBalance*100),24000);

 await click('Faturayı iptal et','dialog[open] button');
 await click('İşlemi doğrula','dialog[open] button');
 await until('cancelled invoice in UI',()=>page(()=>document.querySelector('dialog[open] .detail-meta .badge')?.textContent==='İptal'));
 assert.equal(mutations.length,3);
 assert.equal((await read('/api/products/'+product.id)).currentStock,product.currentStock);
 assert.equal((await read('/api/accounts/'+account.id)).currentBalance,account.currentBalance);
 const stockLedger=await read('/api/v2/products/'+product.id+'/movements'+ledgerQuery);
 const accountLedger=await read('/api/v2/accounts/'+account.id+'/statement'+ledgerQuery);
 for(const [ledger,delta] of [[stockLedger,-2],[accountLedger,240]]){
  const entries=ledger.movements.items.filter(row=>row.sourceId===invoice.id);
  const original=entries.find(row=>!row.reversalOfId);
  const reversal=entries.find(row=>row.reversalOfId===original?.id);
  assert.equal(original?.delta,delta);
  assert.equal(reversal?.delta,-delta);
 }
 console.log('PASS: Edge + Keycloak Operator + React sale, stock and account posting/reversal on isolated LocalDB.');
} finally {
 if(socket?.readyState===WebSocket.OPEN) {
  socket.send(JSON.stringify({id:++nextId,method:'Browser.close'}));
 }
 if(browser.exitCode===null&&browser.pid) {
  for(let attempt=0;attempt<20&&browser.exitCode===null;attempt++)await delay(100);
  if(browser.exitCode===null)browser.kill();
 }
 await rm(profile,{recursive:true,force:true,maxRetries:10,retryDelay:100});
}

