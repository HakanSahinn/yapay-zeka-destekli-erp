import {useEffect,useRef,useState} from 'react';
import {Link,useSearchParams} from 'react-router-dom';
import {FilePenLine,LoaderCircle,Plus,RotateCcw,Trash2} from 'lucide-react';
import {Badge,type BadgeTone} from '@/components/ui/badge';
import {Button} from '@/components/ui/button';
import {Input} from '@/components/ui/input';
import {Table,TableBody,TableCell,TableHead,TableHeader,TableRow} from '@/components/ui/table';
import {cn} from '@/lib/utils';
import {money,qty} from './api';
import {businessDay} from './business-day';
import {coverDays,coverText,StockRunout} from './Charts';
import {Editor,Result,useAction,useEndpoint} from './components';
import {currency,demoDay} from './dashboard-data';
import {previewCards,previewOverview} from './master-preview';
import {erp} from './services';
import {accountTypes,type AccountType,type Card,type Page} from './types';
import {
 ControlField,
 controlClass,
 EmptyRows,
 Figures,
 LedgerNote,
 SearchBox,
 Segmented,
 WorkbenchNotice,
 WorkbenchPager,
 WorkbenchTitle
} from './Workbench';

type Kind='products'|'accounts';
type Critical='all'|'critical'|'enough';
const productSorts={
 coverage:{label:'Önce bitecek olan',sort:'coverage',desc:false},
 code:{label:'Ürün kodu',sort:'code',desc:false},
 name:{label:'Ürün adı',sort:'name',desc:false},
 stock:{label:'Stok miktarı',sort:'stock',desc:true}
} as const;
const accountSorts={
 code:{label:'Cari kodu',sort:'code',desc:false},
 name:{label:'Cari adı',sort:'name',desc:false},
 receivable:{label:'En yüksek alacak',sort:'balance',desc:true},
 payable:{label:'En yüksek borç',sort:'balance',desc:false}
} as const;

export function Masters({kind,canWrite,preview=false}:{kind:Kind;canWrite:boolean;preview?:boolean}){
 const product=kind==='products',writable=canWrite&&!preview;
 const [params]=useSearchParams();
 const [search,setSearch]=useState(''),
  [productSort,setProductSort]=useState<keyof typeof productSorts>('coverage'),
  [accountSort,setAccountSort]=useState<keyof typeof accountSorts>('code'),
  [critical,setCritical]=useState<Critical>(product&&params.get('critical')==='1'?'critical':'all'),
  [archived,setArchived]=useState(false),
  [accountType,setAccountType]=useState<AccountType>(),
  [page,setPage]=useState(1),
  [size,setSize]=useState(15),
  [rev,setRev]=useState(0);
 const [archive,setArchive]=useState<Card>(),
  [edit,setEdit]=useState<Card|null|undefined>(),
  [detailBusy,setDetailBusy]=useState(''),
  [detailError,setDetailError]=useState(''),
  [notice,setNotice]=useState('');
 const pending=useRef<AbortController|null>(null);
 useEffect(()=>()=>pending.current?.abort(),[]);
 const order=product?productSorts[productSort]:accountSorts[accountSort];
 const common={search,desc:order.desc,page,pageSize:size,archived:archived||undefined};
 const criticalOnly=archived||critical==='all'?undefined:critical==='critical';
 const live=useEndpoint<'listProducts'|'listAccounts'>(
  product?'listProducts':'listAccounts',
  product
   ?{query:{...common,sort:productSorts[productSort].sort,criticalOnly,outlook:true}}
   :{query:{...common,sort:accountSorts[accountSort].sort,type:accountType}},
  rev,
  !preview
 );
 const summary=useEndpoint('getOverview',{},rev,!preview);
 const state:{data?:Page<Card>;error?:string;loading:boolean;reload:()=>void}=preview
  ?{data:previewCards(kind,search,order.sort,order.desc,criticalOnly,page,size),loading:false,reload:()=>{}}
  :live;
 const overview=preview?previewOverview:summary.data;
 const amount=(value:number|undefined)=>value===undefined?'—':currency(value);
 function filter(change:()=>void){change();setPage(1);}
 function clear(){filter(()=>{setSearch('');setCritical('all');setAccountType(undefined);});}
 function saved(message:string){setEdit(undefined);setArchive(undefined);setNotice(message);setRev(n=>n+1);}
 async function openEdit(card:Card){
  pending.current?.abort();
  const controller=new AbortController();
  pending.current=controller;
  setDetailBusy(card.id);
  setDetailError('');
  try{
   const current=await (product
    ?erp.getProduct({path:{id:card.id}},{signal:controller.signal})
    :erp.getAccount({path:{id:card.id}},{signal:controller.signal}));
   if(!controller.signal.aborted)setEdit(current);
  }
  catch(error){if(!controller.signal.aborted)setDetailError(error instanceof Error?error.message:'Kart ayrıntısı alınamadı.');}
  finally{if(!controller.signal.aborted)setDetailBusy('');}
 }
 const actions=(card:Card)=><div className="flex justify-end gap-1.5">
  {!archived&&<Button asChild variant="outline" size="sm">
   <Link to={(preview?'/design':'')+'/statements/'+kind+'/'+card.id}>Ekstre</Link>
  </Button>}
  {writable&&!archived&&<Button variant="ghost" size="icon-sm" aria-label="Düzenle" title="Düzenle" disabled={!!detailBusy}
   onClick={()=>void openEdit(card)}>
   {detailBusy===card.id?<LoaderCircle className="animate-spin"/>:<FilePenLine/>}
  </Button>}
  {writable&&(archived
   ?<Button variant="outline" size="sm" onClick={()=>setArchive(card)}><RotateCcw/>Geri al</Button>
   :<Button variant="ghost" size="icon-sm" aria-label="Sil" title="Sil" onClick={()=>setArchive(card)}><Trash2/></Button>)}
 </div>;
 return <>
  <WorkbenchTitle
   title={product?'Stok':'Cariler'}
   description={product
    ?overview?`${qty(overview.productCount)} aktif ürün, ${qty(overview.criticalProductCount)} tanesi kritik stokta.`:'Ürünler ve stok durumu.'
    :'Müşteriler, tedarikçiler ve güncel bakiyeleri.'}>
   {writable&&!archived&&<Button onClick={()=>{setDetailError('');setEdit(null);}}><Plus aria-hidden/>{product?'Yeni ürün':'Yeni cari'}</Button>}
  </WorkbenchTitle>
  {!state.error&&summary.error&&!preview&&
   <div role="status" className="panel mb-5 flex flex-wrap items-center justify-between gap-3 px-5 py-3">
    <span>Özet verileri alınamadı. Kart listesini kullanmaya devam edebilirsiniz.</span>
    <Button variant="outline" size="sm" onClick={summary.reload}>Özeti yenile</Button>
   </div>}
  {!product&&<Figures items={[
   {label:'Aktif cari',value:overview?qty(overview.accountCount):'—',note:'Müşteri ve tedarikçi kartları'},
   {label:'Alacaklarımız',value:amount(overview?.receivables),note:'Bize borçlu carilerin toplamı'},
   {label:'Borçlarımız',value:amount(overview?.payables),note:'Bizden alacaklı carilerin toplamı'}
  ]}/>}
  {notice&&<WorkbenchNotice message={notice}/>}
  {detailError&&<WorkbenchNotice message={detailError} error/>}
  <section className="panel" aria-label={product?'Ürün kartları':'Cari hesap kartları'}>
   <div className="toolbar">
    <SearchBox label="Ara" placeholder="Kod veya ad yazın" value={search} onChange={value=>filter(()=>setSearch(value))}/>
    {product
     ?!archived&&<Segmented label="Stok durumu" value={critical} onChange={value=>filter(()=>setCritical(value))} options={[
      {value:'all',label:'Tümü',count:overview?.productCount},
      {value:'critical',label:'Kritik',count:overview?.criticalProductCount},
      {value:'enough',label:'Yeterli',count:overview&&overview.productCount-overview.criticalProductCount}
     ]}/>
     :!preview&&<select aria-label="Cari türü" className={controlClass} value={accountType??''}
      onChange={event=>filter(()=>setAccountType(event.target.value?Number(event.target.value) as AccountType:undefined))}>
      <option value="">Tüm cariler</option>
      <option value="1">Müşteri</option>
      <option value="2">Tedarikçi</option>
     </select>}
    <select aria-label="Sıralama" className={cn(controlClass,'sm:ml-auto')} value={product?productSort:accountSort}
     onChange={event=>filter(()=>product
      ?setProductSort(event.target.value as keyof typeof productSorts)
      :setAccountSort(event.target.value as keyof typeof accountSorts))}>
     {Object.entries(product?productSorts:accountSorts).map(([key,item])=><option key={key} value={key}>{item.label}</option>)}
    </select>
    {!preview&&<select aria-label="Kart durumu" className={controlClass} value={String(archived)}
     onChange={event=>filter(()=>setArchived(event.target.value==='true'))}>
     <option value="false">Aktif kartlar</option>
     <option value="true">Silinen kartlar</option>
    </select>}
   </div>
   <Result state={state}>{state.data&&<>
    {state.data.items.length?product
     ?<Products items={state.data.items} archived={archived} today={preview?demoDay:businessDay()} actions={actions}/>
     :<Accounts items={state.data.items} archived={archived} actions={actions}/>
     :<EmptyRows clear={clear}/>}
    <WorkbenchPager page={page} size={size} total={state.data.totalCount} set={setPage} setSize={value=>filter(()=>setSize(value))}/>
   </>}</Result>
  </section>
  {product
   ?<div className="legend mt-4">
    <span><i/>Gerçekleşen stok</span><span><i className="dashed"/>Ortalama satışla beklenen</span><span><i className="limit"/>Emniyet stoğu</span>
   </div>
   :<LedgerNote>Bakiyeler onaylı fatura, tahsilat ve ödemelerden oluşur.</LedgerNote>}
  {archive&&<ArchiveCard card={archive} product={product} archived={archived} close={()=>setArchive(undefined)}
   saved={message=>{setPage(1);saved(message);}}/>}
  {edit!==undefined&&<MasterEditor key={edit?.id||'new'} product={product} value={edit} close={()=>setEdit(undefined)}
   saved={()=>saved(product?'Ürün kartı kaydedildi.':'Cari hesap kartı kaydedildi.')}/>}
 </>;
}

type RowProps={items:Card[];archived:boolean;actions:(card:Card)=>React.ReactNode};
function Products({items,archived,actions,today}:RowProps&{today:string}){
 return <Table>
  <TableHeader><TableRow>
   <TableHead>Ürün</TableHead>
   <TableHead className="text-right">Mevcut stok</TableHead>
   <TableHead className="narrow-hide text-right">Emniyet stoğu</TableHead>
   <TableHead className="narrow-hide">Son 30 gün ve beklenen</TableHead>
   <TableHead className="text-right">Kaç gün yeter</TableHead>
   <TableHead>Durum</TableHead>
   <TableHead><span className="sr-only">İşlemler</span></TableHead>
  </TableRow></TableHeader>
  <TableBody>{items.map(card=>{
   const stock=card.currentStock!,limit=card.criticalStock!,days=coverDays(stock,card.averageDailySales);
   const [label,tone]:[string,BadgeTone]=archived?['Silindi','neutral']:limit<=0?['Eşik yok','neutral']:stock<=limit?['Kritik','bad']:['Yeterli','good'];
   return <TableRow key={card.id}>
    <TableCell className="min-w-44"><strong className="font-semibold">{card.name}</strong><small className="block text-[13px] text-ink-3">{card.code}</small></TableCell>
    <TableCell className="text-right">
     <strong className="font-semibold">{qty(stock)}</strong>
     <small className="block text-[13px] text-ink-3">{card.unit!.toLocaleLowerCase('tr-TR')}</small>
    </TableCell>
    <TableCell className="narrow-hide text-right">{qty(limit)}</TableCell>
    <TableCell className="narrow-hide">{card.dailyStock&&<div className="w-[196px]">
     <StockRunout small name={card.name} unit={card.unit!} stock={stock} limit={limit} average={card.averageDailySales}
      history={card.dailyStock} today={today}/>
    </div>}</TableCell>
    <TableCell className={cn('text-right font-semibold whitespace-nowrap',days===null&&'font-normal text-ink-3',days!==null&&days<=7&&'text-bad')}>
     {coverText(days,stock)}
    </TableCell>
    <TableCell><Badge variant={tone}>{label}</Badge></TableCell>
    <TableCell>{actions(card)}</TableCell>
   </TableRow>;
  })}</TableBody>
 </Table>;
}

function Accounts({items,archived,actions}:RowProps){
 return <Table>
  <TableHeader><TableRow>
   <TableHead>Cari</TableHead>
   <TableHead>Tür</TableHead>
   <TableHead className="narrow-hide">İletişim</TableHead>
   <TableHead className="text-right">Bakiye (TL)</TableHead>
   <TableHead>Durum</TableHead>
   <TableHead><span className="sr-only">İşlemler</span></TableHead>
  </TableRow></TableHeader>
  <TableBody>{items.map(card=>{
   const balance=card.currentBalance!;
   const [label,tone]:[string,BadgeTone]=archived?['Silindi','neutral']
    :balance>0?['Bize borçlu','info']:balance<0?['Bizden alacaklı','warn']:['Dengede','neutral'];
   return <TableRow key={card.id}>
    <TableCell className="min-w-44"><strong className="font-semibold">{card.name}</strong><small className="block text-[13px] text-ink-3">{card.code}</small></TableCell>
    <TableCell>{card.type?accountTypes[card.type]:'Belirtilmemiş'}</TableCell>
    <TableCell className="narrow-hide">
     <span className="block">{card.phone||'—'}</span>
     {card.email&&<small className="block max-w-[220px] truncate text-[13px] text-ink-3" title={card.email}>{card.email}</small>}
    </TableCell>
    <TableCell className="text-right font-semibold whitespace-nowrap">{money(balance)}</TableCell>
    <TableCell><Badge variant={tone}>{label}</Badge></TableCell>
    <TableCell>{actions(card)}</TableCell>
   </TableRow>;
  })}</TableBody>
 </Table>;
}

function MasterEditor({product,value,close,saved}:{product:boolean;value:Card|null;close:()=>void;saved:()=>void}){
 const action=useAction();
 function submit(form:HTMLFormElement){
  const fields=new FormData(form);
  const text=(name:string)=>String(fields.get(name)??'').trim(),optional=(name:string)=>text(name)||null;
  void action.run(async()=>{
   const base={code:text('code'),name:text('name')};
   if(product){
    const data={...base,unit:text('unit'),criticalStock:Number(text('criticalStock'))};
    if(value)await erp.updateProduct({path:{id:value.id},body:{value:data,rowVersion:value.rowVersion}});
    else await erp.createProduct({body:data});
   }
   else{
    const data={
     ...base,
     type:(Number(text('type'))||null) as AccountType|null,
     taxNumber:optional('taxNumber'),
     phone:optional('phone'),
     email:optional('email'),
     address:optional('address')
    };
    if(value)await erp.updateAccount({path:{id:value.id},body:{value:data,rowVersion:value.rowVersion}});
    else await erp.createAccount({body:data});
   }
   saved();
  });
 }
 return <Editor
  title={value?product?'Ürünü düzenle':'Cariyi düzenle':product?'Yeni ürün':'Yeni cari'}
  description={product
   ?'Stok miktarı fatura ve mal kabullerle değişir, bu formdan değiştirilemez.'
   :'Bakiye fatura, tahsilat ve ödemelerle değişir, bu formdan değiştirilemez.'}
  close={close} action={action} submit={submit} submitLabel="Kaydet" busyLabel="Kaydediliyor…">
  <ControlField label="Kod">
   <Input name="code" defaultValue={value?.code} maxLength={50} required placeholder={product?'Örn. STK-1001':'Örn. CAR-1001'}/>
  </ControlField>
  <ControlField label="Ad">
   <Input name="name" defaultValue={value?.name} maxLength={200} required placeholder={product?'Ürün adı':'Firma veya kişi adı'}/>
  </ControlField>
  {product
   ?<div className="grid gap-5 sm:grid-cols-2">
    <ControlField label="Birim">
     <Input name="unit" list="product-units" defaultValue={value?.unit||'ADET'} maxLength={20} required/>
    </ControlField>
    <ControlField label="Emniyet stoğu" hint="Stok bu miktara inince ürün kritik sayılır">
     <Input name="criticalStock" type="number" min="0" max="99999999999999" step="0.0001" defaultValue={value?.criticalStock??0} required/>
    </ControlField>
    <datalist id="product-units">
     {['ADET','KUTU','KOLİ','PAKET','TAKIM','KG','LİTRE','METRE'].map(unit=><option key={unit} value={unit}/>)}
    </datalist>
   </div>
   :<AccountFields value={value}/>}
 </Editor>;
}

function AccountFields({value}:{value:Card|null}){
 return <>
  <div className="grid gap-5 sm:grid-cols-2">
   <ControlField label="Tür">
    <select name="type" required={!value} defaultValue={value?.type??''} className={controlClass}>
     <option value="">{value?'Belirtilmemiş':'Seçin'}</option>
     {Object.entries(accountTypes).map(([key,label])=><option key={key} value={key}>{label}</option>)}
    </select>
   </ControlField>
   <ControlField label="Vergi / T.C. kimlik no">
    <Input
     name="taxNumber"
     defaultValue={value?.taxNumber??''}
     inputMode="numeric"
     pattern="[0-9]{10,11}"
     title="10 haneli vergi numarası veya 11 haneli T.C. kimlik numarası"
     maxLength={11}/>
   </ControlField>
   <ControlField label="Telefon"><Input name="phone" type="tel" defaultValue={value?.phone??''} maxLength={30}/></ControlField>
   <ControlField label="E-posta"><Input name="email" type="email" defaultValue={value?.email??''} maxLength={254}/></ControlField>
  </div>
  <ControlField label="Adres">
   <textarea name="address" defaultValue={value?.address??''} maxLength={500} rows={3} className={controlClass+' h-auto! resize-y py-2 pr-3'}/>
  </ControlField>
 </>;
}

function ArchiveCard({card,product,archived,close,saved}:{
 card:Card;product:boolean;archived:boolean;close:()=>void;saved:(message:string)=>void;
}){
 const action=useAction();
 const submit=()=>void action.run(async()=>{
  if(archived){
   const payload={path:{id:card.id},body:{archived:false,rowVersion:card.rowVersion}};
   await (product?erp.archiveProduct(payload):erp.archiveAccount(payload));
   saved('Kart geri alındı.');
   return;
  }
  const target={path:{id:card.id},query:{rowVersion:card.rowVersion}};
  await (product?erp.deleteProduct(target):erp.deleteAccount(target));
  saved('Kart silindi.');
 });
 return <Editor title={archived?'Kartı geri al':'Kartı sil'} description={card.code+' · '+card.name} close={close} action={action}
  submit={submit} submitLabel={archived?'Geri al':'Sil'} danger={!archived}>
  <p>{archived
   ?'Kart yeniden aktif listede görünür ve belgelerde seçilebilir.'
   :(product?'Stoku sıfır olan ve':'Bakiyesi sıfır olan ve')+
    ' hiçbir belgede kullanılmamış kart silinebilir. Kart listelerden kalkar; Silinen kartlar listesinden geri alınabilir.'}</p>
 </Editor>;
}
