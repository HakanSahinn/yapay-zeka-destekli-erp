import {useEffect,useState} from 'react';
import {Link} from 'react-router-dom';
import {CalendarClock,ChevronRight,Download,FilePenLine,PackageMinus,Plus,Truck,type LucideIcon} from 'lucide-react';
import {Badge,type BadgeTone} from '@/components/ui/badge';
import {Button} from '@/components/ui/button';
import {Sheet,SheetContent,SheetDescription,SheetHeader,SheetTitle} from '@/components/ui/sheet';
import {Table,TableBody,TableCell,TableHead,TableHeader,TableRow} from '@/components/ui/table';
import {cn} from '@/lib/utils';
import {money,qty} from './api';
import {businessDay,formatDay} from './business-day';
import {coverDays,coverText,MonthlySales,StockRunout} from './Charts';
import {useEndpoint} from './components';
import {
 csvCell,
 currency,
 dashboardData,
 demoDay,
 shortDate,
 type DashboardData,
 type DashboardOrder,
 type OrderStatus
} from './dashboard-data';
import {previewCards,previewOverview} from './master-preview';
import type {Card} from './types';
import {controlClass,EmptyRows,Figures,LoadingRows,SearchBox,Segmented,WorkbenchNotice,WorkbenchPager,WorkbenchTitle} from './Workbench';

type Filter='Tümü'|OrderStatus;
const queryStatus={Tümü:undefined,Beklemede:'pending',Gecikti:'critical',Tamamlandı:'completed',İptal:'cancelled'} as const;
const tones:Record<OrderStatus,BadgeTone>={Tamamlandı:'good',Beklemede:'info',Gecikti:'bad',İptal:'neutral'};
const pageSize=6;

export function DashboardContent({data,error,revision,preview,canWrite,search,setSearch,retry}:{
 data?:DashboardData;error:string;revision:number;preview:boolean;canWrite:boolean;
 search:string;setSearch:(search:string)=>void;retry:()=>void;
}){
 const live=useEndpoint('getOverview',{},revision,!preview),overview=preview?previewOverview:live.data;
 const today=preview?demoDay:businessDay(),failure=error||live.error;
 const overdue=(amount:{count:number;total:number})=>amount.count
  ?<strong className="font-semibold text-bad">{currency(amount.total)} vadesi geçti</strong>:'Vadesi geçen yok';
 return <>
  <WorkbenchTitle title="Genel bakış" description={formatDay(today,{day:'numeric',month:'long',year:'numeric',weekday:'long'})}>
   {canWrite&&<>
    <Button asChild variant="outline"><Link to="/orders?new=1"><Plus aria-hidden/>Yeni sipariş</Link></Button>
    <Button asChild><Link to="/invoices?new=1"><Plus aria-hidden/>Yeni fatura</Link></Button>
   </>}
  </WorkbenchTitle>
  {failure&&<WorkbenchNotice error message={'Veriler yüklenemedi. '+failure} retry={retry}/>}
  {!data?!error&&<LoadingRows text="İşletme verileri yükleniyor…"/>:<>
   <Figures items={[
    {
     label:formatDay(today,{month:'long'})+' cirosu',value:currency(data.revenue),
     note:`İlk ${Number(today.slice(8))} gün, KDV dahil`
    },
    {label:'Açık alacak',value:overview?currency(overview.receivables):'—',note:overdue(data.overdueReceivables)},
    {label:'Açık borç',value:overview?currency(overview.payables):'—',note:overdue(data.overduePayables)},
    {label:'Kritik stok',value:data.criticalStock.toLocaleString('tr-TR')+' ürün',note:'Emniyet stoğuna eşit veya altında'}
   ]}/>
   <div className="split">
    <section className="panel" aria-labelledby="sales-title">
     <div className="panel-head"><h2 id="sales-title">Aylık satışlar</h2><p>Onaylı satış faturaları, KDV dahil</p></div>
     <div className="panel-body"><MonthlySales months={data.monthlySales} today={today}/></div>
    </section>
    <Todo data={data} drafts={overview?.draftInvoiceCount??0} preview={preview}/>
   </div>
   <Runout today={today} revision={revision} preview={preview} quiet={!!failure}/>
   <Orders data={data} revision={revision} preview={preview} search={search} setSearch={setSearch}/>
  </>}
 </>;
}

function Todo({data,drafts,preview}:{data:DashboardData;drafts:number;preview:boolean}){
 const {criticalStock,overdueOrders,overdueReceivables,overduePayables}=data;
 const jobs:{count:number;text:string;note:string;to:string;icon:LucideIcon;tone:string}[]=[
  {
   count:overdueOrders,text:overdueOrders+' siparişin teslim tarihi geçti',note:'Tedarikçiyle görüşün veya mal kabul yapın',
   to:'/orders?overdue=1',icon:Truck,tone:'text-bad'
  },
  {
   count:criticalStock,text:criticalStock+' ürün kritik stokta',note:'Emniyet stoğunun altına inmeden sipariş verin',
   to:'/products?critical=1',icon:PackageMinus,tone:'text-bad'
  },
  {
   count:overdueReceivables.count,text:overdueReceivables.count+' alacağın vadesi geçti',
   note:currency(overdueReceivables.total)+' tahsil edilmedi',to:'/finance/invoices?overdue=1&type=1',icon:CalendarClock,tone:'text-warn'
  },
  {
   count:overduePayables.count,text:overduePayables.count+' borcun vadesi geçti',
   note:currency(overduePayables.total)+' ödenmedi',to:'/finance/invoices?overdue=1&type=2',icon:CalendarClock,tone:'text-warn'
  },
  {
   count:drafts,text:drafts+' fatura taslağı onay bekliyor',note:'Onaylanana kadar stok ve bakiye değişmez',
   to:'/invoices?status=1',icon:FilePenLine,tone:'text-ink-3'
  }
 ];
 const waiting=jobs.filter(job=>job.count>0);
 return <section className="panel" aria-labelledby="todo-title">
  <div className="panel-head"><h2 id="todo-title">Bugün yapılacaklar</h2></div>
  {waiting.length
   ?<ul className="todo">{waiting.map(job=><li key={job.text}>
    <Link to={preview?'/design'+(job.to.startsWith('/products')?'/products':''):job.to}>
     <job.icon size={20} className={job.tone} aria-hidden/><strong>{job.text}</strong><small>{job.note}</small>
     <ChevronRight size={18} aria-hidden/>
    </Link>
   </li>)}</ul>
   :<p className="panel-body text-ink-3">Bekleyen iş yok.</p>}
 </section>;
}

function Runout({today,revision,preview,quiet}:{today:string;revision:number;preview:boolean;quiet:boolean}){
 const [chosen,setChosen]=useState('');
 const state=useEndpoint('listProducts',{query:{outlook:true,sort:'coverage',pageSize}},revision,!preview);
 const products:Card[]=preview?previewCards('products','','coverage',false,undefined,1,pageSize).items:state.data?.items??[];
 const product=products.find(item=>item.id===chosen)??products[0];
 if(!product){
  if(state.error)return quiet?null:<WorkbenchNotice error message={'Stok görünümü yüklenemedi. '+state.error} retry={state.reload}/>;
  return state.loading?<div className="panel mb-5"><LoadingRows text="Stok görünümü yükleniyor…"/></div>:null;
 }
 return <section className="panel runout" aria-labelledby="runout-title">
  <div className="min-w-0">
   <div className="panel-head"><h2 id="runout-title">{product.name}: stok ne zaman biter?</h2></div>
   <div className="panel-body">
    <StockRunout name={product.name} unit={product.unit!} stock={product.currentStock!} limit={product.criticalStock!}
     average={product.averageDailySales} history={product.dailyStock!} today={today}/>
    <div className="legend mt-3">
     <span><i/>Gerçekleşen stok</span><span><i className="dashed"/>Son 30 günün ortalama satışıyla beklenen</span>
    </div>
   </div>
  </div>
  <div className="runout-list" role="group" aria-label="Önce bitecek ürünler">
   {products.map(item=>{
    const days=coverDays(item.currentStock!,item.averageDailySales);
    return <button key={item.id} type="button" aria-pressed={item===product} onClick={()=>setChosen(item.id)}>
     <strong>{item.name}</strong>
     <strong className={days===null?'text-ink-3':days<=7?'text-bad':undefined}>{coverText(days,item.currentStock)}</strong>
     <small>{item.code}</small><small>{qty(item.currentStock!)} {item.unit!.toLocaleLowerCase('tr-TR')}</small>
    </button>;
   })}
  </div>
 </section>;
}

function Orders({data,revision,preview,search,setSearch}:{
 data:DashboardData;revision:number;preview:boolean;search:string;setSearch:(search:string)=>void;
}){
 const [filter,setFilter]=useState<Filter>('Tümü'),
  [sort,setSort]=useState<'date'|'amount'>('date'),
  [page,setPage]=useState(1),
  [selected,setSelected]=useState<DashboardOrder>(),
  [exported,setExported]=useState(0);
 useEffect(()=>setPage(1),[search,filter,sort]);
 const custom=!preview&&(page!==1||!!search.trim()||filter!=='Tümü'||sort!=='date');
 const queried=useEndpoint(
  'getDashboard',
  {query:{page,pageSize,search:search.trim(),status:queryStatus[filter],sort}},
  revision,
  custom
 );
 const result=custom?queried.data&&dashboardData(queried.data):data;
 const needle=search.toLocaleLowerCase('tr-TR');
 const matching=preview
  ?data.orders.filter(order=>(filter==='Tümü'||order.status===filter)
   &&`${order.number} ${order.company} ${order.description}`.toLocaleLowerCase('tr-TR').includes(needle))
   .sort((first,second)=>sort==='amount'?second.amount-first.amount:second.date.localeCompare(first.date))
  :result?.orders??[];
 const total=preview?matching.length:result?.total,pages=Math.max(1,Math.ceil((total??0)/pageSize));
 const visible=preview?matching.slice((page-1)*pageSize,page*pageSize):matching;
 useEffect(()=>{if(total!==undefined&&page>pages)setPage(pages);},[total,page,pages]);
 function download(){
  const rows=[
   ['Sipariş no','Firma','Beklenen tarih','Tutar TRY','Durum'],
   ...matching.map(order=>[order.number,order.company,order.date,order.amount,order.status])
  ];
  const url=URL.createObjectURL(new Blob(
   ['\uFEFF'+rows.map(row=>row.map(csvCell).join(';')).join('\r\n')],{type:'text/csv;charset=utf-8;'}
  ));
  const link=document.createElement('a');
  link.href=url;
  link.download='rota-siparisler.csv';
  link.click();
  URL.revokeObjectURL(url);
  setExported(matching.length);
 }
 const counts=data.orderCounts;
 return <section className="panel" aria-labelledby="orders-title">
  <div className="panel-head">
   <h2 id="orders-title">Satın alma siparişleri</h2>
   <Button variant="outline" size="sm" disabled={!matching.length} onClick={download}>
    <Download aria-hidden/>{preview?'Dışa aktar':'Sayfayı dışa aktar'}
   </Button>
  </div>
  <div className="toolbar">
   <SearchBox label="Siparişlerde ara" placeholder="Sipariş no veya firma" value={search} onChange={setSearch}/>
   <Segmented label="Sipariş durumu" value={filter} onChange={setFilter} options={[
    {value:'Tümü',label:'Tümü'},
    {value:'Beklemede',label:'Beklemede',count:counts.pending},
    {value:'Gecikti',label:'Gecikti',count:counts.critical},
    {value:'Tamamlandı',label:'Tamamlandı',count:counts.completed},
    {value:'İptal',label:'İptal',count:counts.cancelled}
   ]}/>
   <select aria-label="Sipariş sıralaması" className={cn(controlClass,'sm:ml-auto')} value={sort}
    onChange={event=>setSort(event.target.value as 'date'|'amount')}>
    <option value="date">Beklenen tarih</option>
    <option value="amount">Tutar</option>
   </select>
  </div>
  {exported>0&&<div className="px-5"><WorkbenchNotice message={exported+' sipariş CSV olarak indirildi.'}/></div>}
  {custom&&queried.error&&<div className="px-5"><WorkbenchNotice error message={queried.error} retry={queried.reload}/></div>}
  {custom&&queried.loading&&<LoadingRows text="Siparişler yükleniyor…"/>}
  {visible.length>0&&<Table aria-labelledby="orders-title">
   <TableHeader><TableRow>
    <TableHead>Sipariş no</TableHead><TableHead>Firma</TableHead><TableHead className="narrow-hide">Beklenen tarih</TableHead>
    <TableHead className="text-right">Tutar</TableHead><TableHead>Durum</TableHead>
   </TableRow></TableHeader>
   <TableBody>{visible.map(order=><TableRow key={order.id}>
    <TableCell className="whitespace-nowrap">
     <button type="button" className="text-link" aria-label={order.number+' detayları'} onClick={()=>setSelected(order)}>{order.number}</button>
    </TableCell>
    <TableCell>{order.company}<small className="block text-[13px] text-ink-3">{order.description}</small></TableCell>
    <TableCell className="narrow-hide whitespace-nowrap">{shortDate(order.date)}</TableCell>
    <TableCell className="text-right whitespace-nowrap">{money(order.amount)} TL</TableCell>
    <TableCell><Badge variant={tones[order.status]}>{order.status}</Badge></TableCell>
   </TableRow>)}</TableBody>
  </Table>}
  {result&&!visible.length&&<EmptyRows title="Eşleşen sipariş bulunamadı" text="Arama sözcüğünü veya durum filtresini değiştirin."
   clear={()=>{setSearch('');setFilter('Tümü');}}/>}
  {total!==undefined&&<WorkbenchPager page={page} size={pageSize} total={total} set={setPage}/>}
  <Sheet open={!!selected} onOpenChange={open=>{if(!open)setSelected(undefined);}}>
   <SheetContent>
    <SheetHeader>
     <SheetTitle>Sipariş {selected?.number}</SheetTitle>
     <SheetDescription>{preview?'Örnek kayıt':'Satın alma siparişi'}</SheetDescription>
    </SheetHeader>
    {selected&&<div className="space-y-6 p-5">
     <dl className="details">
      <dt>Firma</dt><dd>{selected.company}</dd>
      <dt>İçerik</dt><dd>{selected.description}</dd>
      <dt>Beklenen tarih</dt><dd>{shortDate(selected.date)}</dd>
      <dt>Tutar, KDV dahil</dt><dd>{money(selected.amount)} TL</dd>
      <dt>Durum</dt><dd><Badge variant={tones[selected.status]}>{selected.status}</Badge></dd>
     </dl>
     {!preview&&<Button asChild variant="outline"><Link to={'/orders/'+selected.id}>Siparişi aç</Link></Button>}
    </div>}
   </SheetContent>
  </Sheet>
 </section>;
}
