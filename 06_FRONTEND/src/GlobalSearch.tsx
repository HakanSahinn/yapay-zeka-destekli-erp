import {useEffect, useRef, useState} from 'react';
import {Link} from 'react-router-dom';
import {Search} from 'lucide-react';
import {Input} from '@/components/ui/input';
import {Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle, SheetTrigger} from '@/components/ui/sheet';
import {erp} from './services';
import {WorkbenchNotice} from './Workbench';

type Result = {label:string; detail?:string; href:string};
type Group = {label:string; items:Result[]};

async function findRecords(search:string, signal:AbortSignal) {
 const args = {query:{search, pageSize:5}};
 const options = {signal};
 const [products, accounts, orders, invoices, receipts] = await Promise.allSettled([
  erp.listProducts(args, options),
  erp.listAccounts(args, options),
  erp.getDashboard(args, options),
  erp.listInvoices(args, options),
  erp.listGoodsReceipts(args, options)
 ]);
 const group = <T,>(label:string, rows:PromiseSettledResult<{items:T[]}>, map:(item:T)=>Result):Group =>
  ({label, items:rows.status==='fulfilled' ? rows.value.items.map(map) : []});
 return {
  failed:[products, accounts, orders, invoices, receipts].filter(row=>row.status==='rejected').length,
  groups:[
   group('Ürünler', products, item=>({label:item.name, detail:item.code, href:'/statements/products/'+encodeURIComponent(item.id)})),
   group('Cari hesaplar', accounts, item=>({label:item.name, detail:item.code, href:'/statements/accounts/'+encodeURIComponent(item.id)})),
   group('Satın alma siparişleri', orders.status==='fulfilled' ? {status:'fulfilled',value:orders.value.orders} : orders,
    item=>({label:item.number, detail:item.accountName, href:'/orders/'+encodeURIComponent(item.id)})),
   group('Faturalar', invoices, item=>
    ({label:item.number, detail:item.accountName, href:'/invoices?documentId='+encodeURIComponent(item.id)})),
   group('Mal kabul', receipts, item=>({label:item.number, href:'/orders/receipts/'+encodeURIComponent(item.id)}))
  ]
 };
}

export function GlobalSearch() {
 const input = useRef<HTMLInputElement>(null);
 const [open, setOpen] = useState(false);
 const [text, setText] = useState('');
 const [revision, setRevision] = useState(0);
 const [response, setResponse] = useState<{search:string; result:Awaited<ReturnType<typeof findRecords>>}>();
 const search = text.trim();
 function setVisible(value:boolean) {
  setOpen(value);
  if(!value) {
   setText('');
   setResponse(undefined);
  }
 }
 useEffect(()=>{
  function shortcut(event:KeyboardEvent) {
   if((event.metaKey || event.ctrlKey) && event.key.toLowerCase()==='k' &&
      !document.querySelector('[role="dialog"]')) {
    event.preventDefault();
    setOpen(true);
   }
  }
  window.addEventListener('keydown',shortcut);
  return ()=>window.removeEventListener('keydown',shortcut);
 },[]);
 useEffect(()=>{
  if(!open || search.length<2)return;
  const controller = new AbortController();
  const delay = window.setTimeout(()=>{
   void findRecords(search,controller.signal).then(result=>{
    if(!controller.signal.aborted)setResponse({search,result});
   });
  },250);
  return ()=>{
   window.clearTimeout(delay);
   controller.abort();
  };
 },[open,search,revision]);
 const result = response?.search===search ? response.result : undefined;
 const groups = result?.groups.filter(group=>group.items.length);
 return <Sheet open={open} onOpenChange={setVisible}>
  <SheetTrigger asChild>
   <button type="button" className="search-button" aria-label="Global arama">
    <Search size={17} className="shrink-0" aria-hidden/><span>Ürün, cari veya belge ara</span><kbd>Ctrl K</kbd>
   </button>
  </SheetTrigger>
  <SheetContent onOpenAutoFocus={event=>{event.preventDefault();input.current?.focus();}}>
   <SheetHeader>
    <SheetTitle>Global arama</SheetTitle>
    <SheetDescription>Ürün, cari, sipariş, fatura ve mal kabul kayıtlarında ara.</SheetDescription>
   </SheetHeader>
   <div className="flex-1 space-y-5 overflow-y-auto p-5">
   <Input ref={input} aria-label="ERP kayıtlarında ara" maxLength={200} value={text}
    placeholder="Ad, kod veya belge numarası"
    onChange={event=>{if(event.target.value.trim()!==search)setResponse(undefined);setText(event.target.value);}}/>
   {search.length<2 ? <p className="text-ink-3">En az iki karakter yazın.</p> :
    !result ? <p role="status" className="text-ink-3">Kayıtlar aranıyor…</p> :
    <>
     {result.failed>0 &&
      <WorkbenchNotice error message={result.failed===5?'Arama yapılamadı.':'Bazı modüllerin sonuçları alınamadı.'}
       retry={()=>{setResponse(undefined);setRevision(value=>value+1);}}/>}
     {!groups?.length && result.failed===0 && <p role="status" className="text-ink-3">Eşleşen kayıt bulunamadı.</p>}
     {groups?.map(group=><section key={group.label} aria-label={group.label}>
      <h3 className="mb-1 text-[13px] font-semibold text-ink-3">{group.label}</h3>
      <ul className="-mx-2.5">
       {group.items.map(item=><li key={item.href}>
        <Link
         to={item.href}
         onClick={()=>setVisible(false)}
         className="block rounded-md px-2.5 py-2 hover:bg-canvas">
         <span className="block truncate font-semibold">{item.label}</span>
         {item.detail&&<span className="block truncate text-[13px] text-ink-3">{item.detail}</span>}
        </Link>
       </li>)}
      </ul>
     </section>)}
    </>}
   </div>
  </SheetContent>
 </Sheet>;
}

