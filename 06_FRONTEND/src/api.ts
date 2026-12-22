import {formatInstant,startOfDay} from './business-day';

type Renewal=()=>Promise<string|undefined>;
const noRenewal:Renewal=async()=>undefined;
let token:()=>string|undefined=()=>undefined;
let renew=noRenewal;
let pending:Promise<string|undefined>|undefined;

export function setTokenProvider(provider:()=>string|undefined,renewal=noRenewal){token=provider;renew=renewal;pending=undefined;}

/** Aynı anda gönderilen istekler tek bir yenilemeyi paylaşır. */
function renewOnce(){
 if(pending)return pending;
 const current=renew().finally(()=>{if(pending===current)pending=undefined;});
 return pending=current;
}
async function accessToken(){
 const current=token();
 if(current)return current;
 let renewed:string|undefined;
 try{renewed=await renewOnce();}
 catch{throw new ApiError(503,'Oturum yenilenemedi: kimlik sunucusuna ulaşılamıyor. Formunuz korunuyor; birazdan tekrar deneyin.');}
 if(renewed)return renewed;
 window.dispatchEvent(new Event('erp-expired'));
 throw new ApiError(401,'Oturumunuz sona erdi. Yeniden giriş yapın.');
}
export class ApiError extends Error {constructor(public status:number,message:string,public traceId?:string,public retryAfter?:string){
 super(message);
 this.name='ApiError';
}}
export async function requestJson<T>(path:string,options:RequestInit={},authenticated=true,timeoutMs=70000):Promise<T>{
 if(!/^\/api(?:\/|\?|$)|^\/health\/(?:live|ready)(?:\?|$)/.test(path)||path.includes('#')||path.includes('\\'))
  throw new ApiError(400,'API adresi geçersiz.');
 if(!Number.isFinite(timeoutMs)||timeoutMs<=0)throw new ApiError(400,'İstek zaman sınırı geçersiz.');
 const access=authenticated?await accessToken():undefined;
 const headers=new Headers(options.headers);
 if(options.body!==undefined&&!headers.has('Content-Type'))headers.set('Content-Type','application/json');
 if(access)headers.set('Authorization','Bearer '+access);else headers.delete('Authorization');
 const controller=new AbortController();let timedOut=false;
 const abort=()=>controller.abort(options.signal?.reason);
 if(options.signal?.aborted)abort();else options.signal?.addEventListener('abort',abort,{once:true});
 const timer=setTimeout(()=>{timedOut=true;controller.abort();},timeoutMs);
 try{
  const response=await fetch(path,{...options,signal:controller.signal,redirect:'error',credentials:'omit',headers});
  if(response.status===401&&authenticated)window.dispatchEvent(new Event('erp-expired'));
  const trace=response.headers.get('X-Trace-Id')||undefined;
  if(!response.ok){
   let detail='',problemTrace:string|undefined;
   try{
    const problem=await response.json();
    detail=typeof problem.detail==='string'?problem.detail:'';
    problemTrace=typeof problem.traceId==='string'?problem.traceId:undefined;
   }catch{}
   const messages:Record<number,string>={
    400:'Alanları ve filtreleri kontrol edin.',
    401:'Oturumunuz sona erdi. Yeniden giriş yapın.',
    403:'Bu işlem için yetkiniz yok.',
    404:'Kayıt bulunamadı.',
    409:'Kayıt değişmiş veya işlem mevcut verilerle çakışıyor. Güncel kaydı yükleyin.',
    422:'İşlem için yeterli veya geçerli veri yok.',
    429:'Çok fazla istek gönderildi. Bir süre bekleyin.',
    502:'Sunucudan geçersiz yanıt alındı.',
    503:'Sunucu şu anda yanıt veremiyor. Tekrar deneyin.'
   };
   // Sunucu nedeni açıkladıysa genel çakışma metni yanıltıcı olur; yalnızca nedeni göster.
   const message=detail&&[404,409,422].includes(response.status)
    ?detail
    :(messages[response.status]||'İşlem tamamlanamadı.')+(detail?' '+detail:'');
   throw new ApiError(response.status,message,trace||problemTrace,response.headers.get('Retry-After')||undefined);
  }
  if(response.status===204)return undefined as T;
  try{
   return await response.json() as T;
  }catch(error){if(controller.signal.aborted)throw error;throw new ApiError(502,'Sunucudan geçersiz JSON yanıtı alındı.',trace);}
 }catch(error){
  if(options.signal?.aborted)throw error;
  if(timedOut)throw new ApiError(504,'İstek zaman sınırını aştı. Yazma işlemini tekrarlamadan önce kaydı kontrol edin.');
  if(error instanceof ApiError)throw error;
  throw new ApiError(0,'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin; yazma işlemini tekrarlamadan önce kaydı kontrol edin.');
 }finally{clearTimeout(timer);options.signal?.removeEventListener('abort',abort);}
}
export const api=<T>(path:string,options:RequestInit={})=>requestJson<T>('/api'+path,options);
export const money=(n:number)=>new Intl.NumberFormat('tr-TR',{minimumFractionDigits:2,maximumFractionDigits:2}).format(n);
export const qty=(n:number)=>new Intl.NumberFormat('tr-TR',{maximumFractionDigits:4}).format(n);
export const date=(s:string)=>formatInstant(s,{dateStyle:'medium'});
export function range(from:string,to:string){return {from:from?startOfDay(from):'',to:to?startOfDay(to):''};}
export function query(values:Record<string,string|number|boolean|undefined>){
 const p=new URLSearchParams();
 Object.entries(values).forEach(([k,v])=>{if(v!==undefined&&v!=='')p.set(k,String(v));});
 return '?'+p;
}
