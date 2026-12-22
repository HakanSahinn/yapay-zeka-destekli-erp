import {useState} from 'react';
import {Link,useSearchParams} from 'react-router-dom';
import {Plus,Trash2} from 'lucide-react';
import {Button} from '@/components/ui/button';
import {Input} from '@/components/ui/input';
import {Table,TableBody,TableCell,TableHead,TableHeader,TableRow} from '@/components/ui/table';
import {date,money,range,qty} from './api';
import {businessDateTime,instantOf} from './business-day';
import {Badge,Dialog,Result,useAction,useEndpoint} from './components';
import {CardName,CardPicker} from './Procurement';
import {erp,type Schemas} from './services';
import type {Invoice,Line} from './types';
import {ControlField,controlClass,EmptyRows,SearchBox,Segmented,WorkbenchNotice,WorkbenchPager,WorkbenchTitle} from './Workbench';

const directPurchase='Bu mallar için mal kabul kaydı varsa faturayı mal kabul ekranından oluşturun; aksi halde stok iki kez artar.';
const sorts={
 newest:{label:'Yeniden eskiye',sort:'date',desc:true},
 oldest:{label:'Eskiden yeniye',sort:'date',desc:false},
 number:{label:'Fatura numarası',sort:'number',desc:true},
 total:{label:'En yüksek tutar',sort:'total',desc:true}
} as const;

export function Invoices({canWrite}:{canWrite:boolean}){
 const [parameters,setParameters]=useSearchParams();
 const [search,setSearch]=useState(''),
  [status,setStatus]=useState<'0'|'1'|'2'|'3'>(parameters.get('status')==='1'?'1':'0'),
  [type,setType]=useState(''),
  [from,setFrom]=useState(''),
  [to,setTo]=useState(''),
  [sort,setSort]=useState<keyof typeof sorts>('newest'),
  [page,setPage]=useState(1),
  [rev,setRev]=useState(0),
  [localDetail,setLocalDetail]=useState(''),
  [editing,setEditing]=useState<Invoice|null|undefined>();
 const detail=parameters.get('documentId')||localDetail;
 const adding=canWrite&&parameters.get('new')==='1';
 const editor=editing!==undefined?editing:adding?null:undefined;
 /** Adresle açılan pencere kapanınca aynı adres pencereyi yeniden açmasın. */
 function clearLink(){
  if(!parameters.has('documentId')&&!parameters.has('new'))return;
  const query=new URLSearchParams(parameters);
  query.delete('documentId');
  query.delete('new');
  setParameters(query,{replace:true});
 }
 function show(id:string,edit?:Invoice){clearLink();setLocalDetail(id);setEditing(edit);}
 function filter(change:()=>void){change();setPage(1);}
 const state=useEndpoint('listInvoices',{query:{
  search,
  status:status==='0'?undefined:Number(status) as Schemas['InvoiceStatus'],
  type:type?Number(type) as Schemas['InvoiceType']:undefined,
  ...range(from,to),
  sort:sorts[sort].sort,
  desc:sorts[sort].desc,
  page,
  pageSize:15
 }},rev);
 return <>
  <WorkbenchTitle title="Faturalar" description="Satış ve satın alma faturaları. Onaylanan fatura stok ve cari hareketlerini oluşturur.">
   {canWrite&&<Button onClick={()=>setEditing(null)}><Plus aria-hidden/>Yeni fatura</Button>}
  </WorkbenchTitle>
  <section className="panel" aria-label="Fatura listesi">
   <div className="toolbar">
    <SearchBox label="Ara" placeholder="Fatura no veya cari" value={search} onChange={value=>filter(()=>setSearch(value))}/>
    <Segmented label="Durum" value={status} onChange={value=>filter(()=>setStatus(value))} options={[
     {value:'0',label:'Tümü'},{value:'1',label:'Taslak'},{value:'2',label:'Onaylı'},{value:'3',label:'İptal'}
    ]}/>
    <select aria-label="Sıralama" className={controlClass+' sm:ml-auto'} value={sort}
     onChange={e=>filter(()=>setSort(e.target.value as keyof typeof sorts))}>
     {Object.entries(sorts).map(([key,item])=><option key={key} value={key}>{item.label}</option>)}
    </select>
   </div>
   <div className="toolbar labelled pt-0!">
    <ControlField label="Tür">
     <select className={controlClass} value={type} onChange={e=>filter(()=>setType(e.target.value))}>
      <option value="">Tümü</option>
      <option value="1">Satış</option>
      <option value="2">Satın alma</option>
     </select>
    </ControlField>
    <ControlField label="Başlangıç (dahil)"><Input type="date" value={from} onChange={e=>filter(()=>setFrom(e.target.value))}/></ControlField>
    <ControlField label="Bitiş (hariç)"><Input type="date" value={to} onChange={e=>filter(()=>setTo(e.target.value))}/></ControlField>
   </div>
   <Result state={state}>{state.data&&<>
    {state.data.items.length?<Table aria-label="Faturalar">
     <TableHeader><TableRow>
      <TableHead>Fatura</TableHead>
      <TableHead>Tarih</TableHead>
      <TableHead className="narrow-hide">Tür</TableHead>
      <TableHead className="text-right">Toplam (TL)</TableHead>
      <TableHead>Durum</TableHead>
      <TableHead><span className="sr-only">İşlem</span></TableHead>
     </TableRow></TableHeader>
     <TableBody>{state.data.items.map(x=><TableRow key={x.id}>
      <TableCell className="min-w-44"><strong className="font-semibold">{x.number}</strong><small className="block text-[13px] text-ink-3">{x.accountName}</small></TableCell>
      <TableCell className="whitespace-nowrap">{date(x.invoiceDate)}</TableCell>
      <TableCell className="narrow-hide">{x.type===1?'Satış':'Satın alma'}</TableCell>
      <TableCell className="text-right font-semibold whitespace-nowrap">{money(x.grandTotal)}</TableCell>
      <TableCell><Badge status={x.status}/></TableCell>
      <TableCell className="text-right"><Button variant="outline" size="sm" onClick={()=>show(x.id)}>İncele</Button></TableCell>
     </TableRow>)}</TableBody>
    </Table>:<EmptyRows clear={()=>filter(()=>{setSearch('');setStatus('0');setType('');setFrom('');setTo('');})}/>}
    <WorkbenchPager page={page} size={15} total={state.data.totalCount} set={setPage}/>
   </>}</Result>
  </section>
  {detail&&<InvoiceDetail key={detail} id={detail} canWrite={canWrite} close={()=>show('')} changed={()=>setRev(n=>n+1)} edit={x=>show('',x)}/>}
  {editor!==undefined&&<InvoiceEditor value={editor} close={()=>show('')} saved={id=>{setRev(n=>n+1);show(id);}}/>}
 </>;
}

function InvoiceDetail({id,canWrite,close,changed,edit}:{
 id:string;canWrite:boolean;close:()=>void;changed:()=>void;edit:(x:Invoice)=>void;
}){
 const state=useEndpoint('getInvoice',{path:{id}}),action=useAction();
 const [confirm,setConfirm]=useState<''|'post'|'cancel'>('');
 const x=state.data;
 const apply=()=>void action.run(async()=>{
  const input={path:{id},body:{rowVersion:x!.rowVersion}};
  await (confirm==='post'?erp.postInvoice(input):erp.cancelInvoice(input));
  setConfirm('');
  state.reload();
  changed();
 });
 return <Dialog title={x?'Fatura '+x.number:'Fatura ayrıntısı'} close={()=>{if(!action.busy)close();}}>
  <Result state={state}>{x&&<>
   <div className="detail-meta">
    <Badge status={x.status}/>
    <span>{date(x.invoiceDate)} · {x.type===1?'Satış':'Satın alma'}</span>
    <CardName id={x.accountId}/>
    <Link className="text-link" to={'/statements/accounts/'+x.accountId} onClick={close}>Cari ekstresi</Link>
   </div>
   <div className="-mx-5"><Table aria-label="Fatura satırları">
    <TableHeader><TableRow>
     <TableHead>Ürün</TableHead>
     <TableHead className="text-right">Miktar</TableHead>
     <TableHead className="text-right">Birim fiyat</TableHead>
     <TableHead className="text-right">Vergi %</TableHead>
     <TableHead className="text-right">Toplam</TableHead>
    </TableRow></TableHeader>
    <TableBody>{x.items.map((l,i)=><TableRow key={i}>
     <TableCell className="min-w-40"><CardName id={l.productId} product/></TableCell>
     <TableCell className="text-right">{qty(l.quantity)}</TableCell>
     <TableCell className="text-right">{l.unitPrice.toLocaleString('tr-TR',{minimumFractionDigits:2,maximumFractionDigits:4})}</TableCell>
     <TableCell className="text-right">{qty(l.taxRate)}</TableCell>
     <TableCell className="text-right">{money(l.totalAmount!)}</TableCell>
    </TableRow>)}</TableBody>
   </Table></div>
   <dl className="details mt-4 ml-auto w-full max-w-xs">
    <dt>Net</dt><dd>{money(x.netTotal)}</dd>
    <dt>Vergi</dt><dd>{money(x.taxTotal)}</dd>
    <dt className="font-semibold text-ink!">Genel toplam (TL)</dt><dd className="font-bold!">{money(x.grandTotal)}</dd>
   </dl>
   {action.error&&<div className="mt-5"><WorkbenchNotice message={action.error} error/></div>}
   {x.status===2&&<Link className="text-link mt-4 inline-block" to={'/finance/invoices?all=1&number='+encodeURIComponent(x.number)}>
    Ödeme eşlemelerini görüntüle
   </Link>}
   {canWrite&&x.status!==3&&(confirm
    ?<div className="mt-5 border-t pt-5">
     <p>{confirm==='post'
      ?x.goodsReceiptId
       ?'Fatura onaylanacak; mal kabulde oluşan stok tekrarlanmaz, cari hareketi oluşur.'
       :x.type===2
        ?'Fatura onaylanacak; stok artacak ve cari hareketi oluşacak. '+directPurchase
        :'Fatura onaylanacak; stok ve cari hareketleri oluşacak.'
      :'Fatura iptal edilecek; onaylıysa ters hareketler oluşacak.'}</p>
     <div className="mt-4 flex flex-wrap justify-end gap-2.5">
      <Button variant="outline" disabled={action.busy} onClick={()=>setConfirm('')}>Vazgeç</Button>
      <Button variant={confirm==='cancel'?'destructive':'default'} disabled={action.busy} onClick={apply}>
       {action.busy?'İşleniyor…':'İşlemi doğrula'}
      </Button>
     </div>
    </div>
    :<div className="mt-5 flex flex-wrap justify-end gap-2.5 border-t pt-5">
     <Button variant="outline" onClick={()=>setConfirm('cancel')}>Faturayı iptal et</Button>
     {x.status===1&&!x.goodsReceiptId&&<Button variant="outline" onClick={()=>edit(x)}>Taslağı düzenle</Button>}
     {x.status===1&&<Button onClick={()=>setConfirm('post')}>Onayla</Button>}
    </div>)}
  </>}</Result>
 </Dialog>;
}

export function InvoiceEditor({value,close,saved}:{value:Invoice|null;close:()=>void;saved:(id:string)=>void}){
 const action=useAction();
 const [number,setNumber]=useState(value?.number||'WEB-'+Date.now()),
  [key]=useState(value?.idempotencyKey||crypto.randomUUID()),
  [account,setAccount]=useState(value?.accountId||''),
  [type,setType]=useState<Schemas['InvoiceType']>(value?.type||1),
  [when,setWhen]=useState(businessDateTime(value?.invoiceDate));
 const [lines,setLines]=useState<Line[]>(value?.items.map(x=>({...x}))||[{productId:'',quantity:1,unitPrice:0,taxRate:20}]);
 function update(i:number,patch:Partial<Line>){setLines(old=>old.map((l,n)=>n===i?{...l,...patch}:l));}
 function save(){void action.run(async()=>{
  const data:Schemas['InvoiceWrite']={
   number,
   idempotencyKey:key,
   accountId:account,
   type:type as Schemas['InvoiceType'],
   invoiceDate:instantOf(when),
   items:lines.map(({productId,quantity,unitPrice,taxRate})=>({productId,quantity,unitPrice,taxRate}))
  };
  const result=await (value
   ?erp.updateInvoice({path:{id:value.id},body:{value:data,rowVersion:value.rowVersion}})
   :erp.createInvoice({body:data}));
  saved(result.id);
 });}
 const amount=(i:number,label:string,field:'quantity'|'unitPrice'|'taxRate',limits:{min:string;max:string;step:string})=>
  <ControlField label={label}>
   <Input type="number" required {...limits} value={lines[i][field]} onChange={e=>update(i,{[field]:Number(e.target.value)})}/>
  </ControlField>;
 return <Dialog title={value?'Taslak faturayı düzenle':'Yeni taslak fatura'} close={()=>{if(!action.busy)close();}}>
  <form onSubmit={e=>{e.preventDefault();save();}}>
   <fieldset disabled={action.busy} className="space-y-5">
    <div className="grid gap-5 sm:grid-cols-3">
     <ControlField label="Fatura numarası">
      <Input required value={number} maxLength={50} onChange={e=>setNumber(e.target.value)}/>
     </ControlField>
     <ControlField label="Tür">
      <select className={controlClass} value={type} onChange={e=>{setType(Number(e.target.value) as Schemas['InvoiceType']);if(!value)setAccount('');}}>
       <option value={1}>Satış</option>
       <option value={2}>Satın alma</option>
      </select>
     </ControlField>
     <ControlField label="Fatura tarihi ve saati">
      <Input type="datetime-local" step="1" required value={when} onChange={e=>setWhen(e.target.value)}/>
     </ControlField>
    </div>
    {value
     ?<p><span className="text-ink-3">Cari: </span><CardName id={account}/></p>
     :<CardPicker accountType={type} value={account} onChange={setAccount} label="Cari"/>}
    <h3 className="border-t pt-5 text-base font-bold">Fatura satırları</h3>
    {lines.map((line,i)=><div className="space-y-4 border-b pb-5" key={i}>
     <CardPicker product value={line.productId} onChange={productId=>update(i,{productId})} label={'Ürün '+(i+1)}/>
     <div className="grid grid-cols-[1fr_1fr] items-end gap-4 sm:grid-cols-[1fr_1fr_1fr_auto]">
      {amount(i,'Miktar','quantity',{min:'0.0001',max:'1000000000',step:'0.0001'})}
      {amount(i,'Birim fiyat','unitPrice',{min:'0',max:'1000000000',step:'0.0001'})}
      {amount(i,'Vergi %','taxRate',{min:'0',max:'100',step:'0.01'})}
      <Button type="button" variant="ghost" size="icon" disabled={lines.length<=1} title="Satırı kaldır"
       aria-label={'Satır '+(i+1)+' kaldır'} onClick={()=>setLines(old=>old.filter((_,n)=>n!==i))}><Trash2/></Button>
     </div>
    </div>)}
    <Button type="button" variant="outline" disabled={lines.length>=500}
     onClick={()=>setLines(old=>[...old,{productId:'',quantity:1,unitPrice:0,taxRate:20}])}><Plus aria-hidden/>Satır ekle</Button>
    <div className="space-y-1 text-ink-3">
     {type===2&&<p>{directPurchase}</p>}
     <p>Taslak stok ve bakiye değiştirmez. Kesin toplamlar kayıtta sunucuda hesaplanır.</p>
    </div>
    {action.error&&<WorkbenchNotice message={action.error} error/>}
    <div className="flex flex-wrap justify-end gap-2.5 border-t pt-5">
     <Button type="button" variant="outline" onClick={close}>Vazgeç</Button>
     <Button type="submit">{action.busy?'Kaydediliyor…':'Taslağı kaydet'}</Button>
    </div>
   </fieldset>
  </form>
 </Dialog>;
}
