import {useEffect, useState, type ReactNode} from 'react';
import {Link} from 'react-router-dom';
import {Bell} from 'lucide-react';
import {Button} from '@/components/ui/button';
import {Sheet,SheetContent,SheetDescription,SheetHeader,SheetTitle,SheetTrigger} from '@/components/ui/sheet';
import {useEndpoint} from './components';
import {qty} from './api';
import {shortDate} from './dashboard-data';
import {WorkbenchNotice} from './Workbench';

type Alert = {key:string; title:string; text:string; href:string};
const pageSize=8;

function readKeys(storageKey:string) {
 try {
  const stored:unknown=JSON.parse(localStorage.getItem(storageKey)||'[]');
  return Array.isArray(stored) ? stored.filter((value):value is string=>typeof value==='string') : [];
 } catch {
  return [];
 }
}

export function Notifications({scope,critical,overdue,preview=false}:{
 scope:string; critical?:number; overdue?:number; preview?:boolean;
}) {
 const storageKey='erp.notification-reads.v1.'+scope;
 const [open,setOpen]=useState(false);
 const [stockPage,setStockPage]=useState(1);
 const [orderPage,setOrderPage]=useState(1);
 const [read,setRead]=useState(()=>preview?[]:readKeys(storageKey));
 const stock=useEndpoint('listStockAlerts',{query:{open:true,page:stockPage,pageSize}},0,open&&!preview);
 const orders=useEndpoint('getDashboard',{query:{status:'critical',page:orderPage,pageSize}},0,open&&!preview);
 const stockAlerts=stock.data?.items.map(item=>({
  key:'stock-alert:'+item.id,title:item.productCode+' · '+item.productName,
  text:qty(item.currentStock)+' '+item.unit+' mevcut · Eşik '+qty(item.criticalStock)+' · Alarm '+shortDate(item.raisedAt),
  href:'/statements/products/'+encodeURIComponent(item.productId)
 }));
 const orderAlerts=orders.data?.orders.items.map(item=>({
  key:'purchase:'+item.id+':'+item.expectedAt,title:item.number+' · '+item.accountName,
  text:'Beklenen teslim '+shortDate(item.expectedAt),
  href:'/orders/'+encodeURIComponent(item.id)
 }));
 const stockCount=stock.data?.totalCount;
 const orderCount=orders.data?.orders.totalCount;
 useEffect(()=>{
  if(stockCount!==undefined && stockPage>Math.max(1,Math.ceil(stockCount/pageSize)))
   setStockPage(Math.max(1,Math.ceil(stockCount/pageSize)));
 },[stockCount,stockPage]);
 useEffect(()=>{
  if(orderCount!==undefined && orderPage>Math.max(1,Math.ceil(orderCount/pageSize)))
   setOrderPage(Math.max(1,Math.ceil(orderCount/pageSize)));
 },[orderCount,orderPage]);
 function mark(key:string) {
  const next=[...new Set([...read.filter(item=>item!==key),...readKeys(storageKey).filter(item=>item!==key),key])].slice(-1000);
  setRead(next);
  try {localStorage.setItem(storageKey,JSON.stringify(next));} catch {}
 }
 function rows(items:Alert[]|undefined) {
  return items?.length ? <ul className="divide-y">
   {items.map(item=><li key={item.key} className="flex items-start justify-between gap-3 py-3">
    <div className="min-w-0">
     <Link to={item.href} onClick={()=>{mark(item.key);setOpen(false);}} className="text-link">{item.title}</Link>
     <p className="mt-0.5 text-[13px] text-ink-3">{item.text}</p>
    </div>
    {read.includes(item.key) ? <span className="py-1.5 text-[13px] text-ink-3">Okundu</span> :
     <Button variant="outline" size="sm" onClick={()=>mark(item.key)}>Okundu işaretle</Button>}
   </li>)}
  </ul> : <p className="py-2 text-ink-3">Aktif uyarı bulunmuyor.</p>;
 }
 const waiting=(critical??0)+(overdue??0);
 return <Sheet open={open} onOpenChange={setOpen}>
  <SheetTrigger asChild>
   <button type="button" className="icon-button" aria-label="Bildirimler">
    <Bell size={19} aria-hidden/>{waiting>0&&<span className="count-pill" aria-hidden>{waiting>99?'99+':waiting}</span>}
   </button>
  </SheetTrigger>
  <SheetContent>
   <SheetHeader>
    <SheetTitle>Bildirimler</SheetTitle>
    <SheetDescription>{preview?'Örnek operasyon uyarısı.':'Kritik stok ve geciken satın alma siparişleri.'}</SheetDescription>
   </SheetHeader>
   <div className="flex-1 space-y-6 overflow-y-auto p-5">
   {preview ? <p>{critical??0} ürün kritik stok seviyesinde.</p> :
    <>
     <AlertGroup label="Kritik stok" page={stockPage} total={stockCount} setPage={setStockPage} state={stock}>
      {rows(stockAlerts)}
     </AlertGroup>
     <AlertGroup label="Geciken siparişler" page={orderPage} total={orderCount} setPage={setOrderPage} state={orders}>
      {rows(orderAlerts)}
     </AlertGroup>
    </>}
   </div>
  </SheetContent>
 </Sheet>;
}

function AlertGroup({label,page,total,setPage,state,children}:{
 label:string;page:number;total?:number;setPage:(page:number)=>void;
 state:{loading:boolean;error?:string;reload:()=>void};children:ReactNode;
}) {
 return <section aria-label={label}>
  <h3 className="text-base font-bold">{label}{total!==undefined&&' ('+total+')'}</h3>
  {state.loading?<p className="py-2 text-ink-3" role="status">Bildirimler yükleniyor…</p> :
   state.error?<div className="pt-2"><WorkbenchNotice message={state.error} error retry={state.reload}/></div>:<>
    {children}
    {((total??0)>pageSize||page>1)&&<div className="flex justify-end gap-2 pt-2">
     <Button variant="outline" size="sm" disabled={page===1} onClick={()=>setPage(page-1)}>Önceki</Button>
     <Button variant="outline" size="sm" disabled={page*pageSize>=(total??0)} onClick={()=>setPage(page+1)}>Sonraki</Button>
    </div>}
   </>}
 </section>;
}

