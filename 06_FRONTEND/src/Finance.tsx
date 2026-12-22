import {useEffect,useState} from 'react';
import {Link, useParams, useSearchParams} from 'react-router-dom';
import {Plus} from 'lucide-react';
import {Badge} from '@/components/ui/badge';
import {Button} from '@/components/ui/button';
import {Input} from '@/components/ui/input';
import {Table, TableBody, TableCell, TableHead, TableHeader, TableRow} from '@/components/ui/table';
import {date, money, range} from './api';
import {businessDay, formatInstant, startOfDay} from './business-day';
import {Badge as Status, Editor, Result, useAction, useEndpoint} from './components';
import {CardName, CardPicker, useRequestKey} from './Procurement';
import {erp, type Schemas} from './services';
import {ControlField, EmptyRows, SearchBox, Segmented, WorkbenchNotice, WorkbenchPager, WorkbenchTitle, controlClass} from './Workbench';

type Cash = Schemas['CashTransactionView'];
type OpenInvoice = Schemas['OpenInvoiceView'];
const size=20;
const url='/finance/cash';
const currency=(value:number)=>money(value)+' TL';
const cashType=(value:1|2)=>value===1?'Tahsilat':'Ödeme';

export function Finance({canWrite, admin, me=''}: {canWrite:boolean;admin:boolean;me?:string}) {
 const {section='cash'}=useParams();
 const [params]=useSearchParams();
 const cashId=params.get('documentId')??'';
 if(!['cash','invoices','period','audit'].includes(section)||section==='audit'&&!admin)
  return <WorkbenchNotice error message="Bu finans ekranı erişilebilir değil."/>;
 return <>
  {section==='cash'&&<CashList key={cashId} canWrite={canWrite} selectedId={cashId}/>}
  {section==='invoices'&&<OpenInvoices key={params.toString()} canWrite={canWrite}/>}
  {section==='period'&&<FinancialPeriod admin={admin}/>}
  {section==='audit'&&admin&&<AuditList me={me}/>}
 </>;
}

function CashList({canWrite,selectedId}: {canWrite:boolean;selectedId:string}) {
 const [page,setPage]=useState(1);
 const [search,setSearch]=useState('');
 const [type,setType]=useState<'0'|'1'|'2'>('0');
 const [id,setId]=useState(selectedId);
 const [create,setCreate]=useState(false);
 const [revision,setRevision]=useState(0);
 const [notice,setNotice]=useState('');
 const list=useEndpoint(
  'listCashTransactions',
  {query:{page,pageSize:size,search:search.trim(),type:type==='0'?undefined:Number(type) as 1|2,sort:'date',desc:true}},
  revision
 );
 function updated(message:string){setNotice(message);setRevision(x=>x+1);}
 return <>
  <WorkbenchTitle title="Tahsilat ve ödeme" description="Müşterilerden alınan ve tedarikçilere yapılan ödemeler. Onaylanan belge cari bakiyeye işlenir.">
   {canWrite&&<Button onClick={()=>setCreate(true)}><Plus aria-hidden/>Yeni tahsilat / ödeme</Button>}
  </WorkbenchTitle>
  {notice&&<WorkbenchNotice message={notice}/>}
  <section className="panel" aria-label="Tahsilat ve ödeme listesi">
   <div className="toolbar">
    <SearchBox label="Belge ara" placeholder="Belge numarası yazın" value={search} onChange={value=>{setSearch(value);setPage(1);}}/>
    <Segmented label="Belge türü" value={type} onChange={value=>{setType(value);setPage(1);}} options={[
     {value:'0',label:'Tümü'},{value:'1',label:'Tahsilat'},{value:'2',label:'Ödeme'}
    ]}/>
   </div>
   <Result state={list}>{list.data&&<>
    {list.data.items.length?<Table aria-label="Tahsilat ve ödemeler">
     <TableHeader>
      <TableRow>
       <TableHead>Belge</TableHead>
       <TableHead>Tarih</TableHead>
       <TableHead>Tür</TableHead>
       <TableHead className="text-right">Tutar</TableHead>
       <TableHead>Durum</TableHead>
      </TableRow>
     </TableHeader>
     <TableBody>{list.data.items.map(cash=><TableRow key={cash.id}>
      <TableCell><button type="button" className="text-link whitespace-nowrap" onClick={()=>setId(cash.id)}>{cash.number}</button></TableCell>
      <TableCell className="whitespace-nowrap">{date(cash.transactionDate)}</TableCell><TableCell>{cashType(cash.type)}</TableCell>
      <TableCell className="text-right font-semibold whitespace-nowrap">{currency(cash.amount)}</TableCell>
      <TableCell><Status status={cash.status}/></TableCell>
     </TableRow>)}</TableBody>
    </Table>:<EmptyRows/>}
    <WorkbenchPager page={page} size={size} total={list.data.totalCount} set={setPage}/>
   </>}</Result>
  </section>
  {create&&
   <CashForm close={()=>setCreate(false)} saved={value=>{setCreate(false);setId(value.id);updated('Belge taslak olarak oluşturuldu.');}}/>}
  {id&&<CashDetails key={id} id={id} canWrite={canWrite} close={()=>setId('')} updated={updated}/>}
 </>;
}

function CashDetails({id,canWrite,close,updated}: {id:string;canWrite:boolean;close:()=>void;updated:(message:string)=>void}) {
 const detail=useEndpoint('getCashTransaction',{path:{id}});
 const action=useAction();
 const [mode,setMode]=useState<'view'|'edit'|'post'|'cancel'>('view');
 const cash=detail.data;
 if(cash&&mode==='edit')
  return <CashForm
   value={cash}
   close={()=>setMode('view')}
   saved={()=>{detail.reload();setMode('view');updated('Belge taslağı güncellendi.');}}/>;
 const change=()=>void action.run(async()=>{
  if(!cash)return;
  const value={path:{id},body:{rowVersion:cash.rowVersion}};
  await (mode==='post'?erp.postCashTransaction(value):erp.cancelCashTransaction(value));
  updated(mode==='post'?'Belge onaylandı.':'Belge iptal edildi.');
  close();
 });
 const confirm=mode==='post'||mode==='cancel';
 return <Editor title={cash?.number??'Tahsilat / ödeme belgesi'}
  description={mode==='post'
   ?'Onay cari bakiyeye hareket işler.'
   :mode==='cancel'?'İptal, onaylı cari hareketi ters kayıtla kapatır.':'Belgeyi ve cari bağlantısını inceleyin.'}
  close={close} action={action} submit={change} danger={mode==='cancel'}
  submitLabel={mode==='post'?'Onayı doğrula':mode==='cancel'?'İptali doğrula':undefined}
  reload={()=>{setMode('view');detail.reload();}}>
  <Result state={detail}>{cash&&<>
   <dl className="details">
    <dt>Cari</dt><dd><CardName id={cash.accountId}/></dd><dt>Tür</dt><dd>{cashType(cash.type)}</dd>
    <dt>Tutar</dt><dd>{currency(cash.amount)}</dd><dt>Tarih</dt><dd>{date(cash.transactionDate)}</dd>
    <dt>Durum</dt><dd><Status status={cash.status}/></dd>
    {cash.description&&<><dt>Açıklama</dt><dd>{cash.description}</dd></>}
   </dl>
   <Link to={'/statements/accounts/'+cash.accountId} className="text-link">Cari ekstresini aç</Link>
   {canWrite&&!confirm&&<div className="flex flex-wrap gap-2">
    {cash.status===1&&
     <>
      <Button type="button" variant="outline" onClick={()=>setMode('edit')}>Taslağı düzenle</Button>
      <Button type="button" onClick={()=>setMode('post')}>Onayla</Button>
     </>}
    {cash.status!==3&&<Button type="button" variant="outline" onClick={()=>setMode('cancel')}>Belgeyi iptal et</Button>}
   </div>}
  </>}</Result>
 </Editor>;
}

function CashForm({value,close,saved}: {value?:Cash;close:()=>void;saved:(value:Cash)=>void}) {
 const [number,setNumber]=useState(value?.number??'');
 const [accountId,setAccount]=useState(value?.accountId??'');
 const [type,setType]=useState<1|2>(value?.type??1);
 const [original]=useState(()=>value?businessDay(value.transactionDate):'');
 const [day,setDay]=useState(original);
 const [amount,setAmount]=useState(value?String(value.amount):'');
 const [description,setDescription]=useState(value?.description??'');
 const action=useAction();
 const requestKey=useRequestKey();
 function submit(){void action.run(async()=>{
  if(!number.trim())throw new Error('Belge numarası girin.');
  const body={number:number.trim(),accountId,type,transactionDate:value&&day===original?value.transactionDate:startOfDay(day),
   amount:Number(amount),description:description.trim()||null};
  const dto={...body,idempotencyKey:value?.idempotencyKey??requestKey(body)};
  saved(await (value
   ?erp.updateCashTransaction({path:{id:value.id},body:{value:dto,rowVersion:value.rowVersion}})
   :erp.createCashTransaction({body:dto})));
 });}
 return <Editor title={value?'Finans taslağını düzenle':'Yeni tahsilat / ödeme'} description="Taslak onaylanana kadar cari bakiye değişmez."
  close={close} action={action} submit={submit} submitLabel="Taslağı kaydet">
  <ControlField label="Belge numarası">
   <Input required maxLength={50} value={number} onChange={e=>setNumber(e.target.value)}/>
  </ControlField>
  {value?<CardName id={accountId}/>:<CardPicker label="Cari hesap" value={accountId} onChange={setAccount}/>}
  <div className="grid gap-5 sm:grid-cols-3">
   <ControlField label="Tür">
    <select className={controlClass} value={type} onChange={e=>setType(Number(e.target.value) as 1|2)}>
     <option value={1}>Tahsilat</option>
     <option value={2}>Ödeme</option>
    </select>
   </ControlField>
   <ControlField label="İşlem tarihi"><Input required type="date" value={day} onChange={e=>setDay(e.target.value)}/></ControlField>
   <ControlField label="Tutar (TL)">
    <Input required type="number" min="0.01" step="0.01" value={amount} onChange={e=>setAmount(e.target.value)}/>
   </ControlField>
  </div>
  <ControlField label="Açıklama"><Input maxLength={500} value={description} onChange={e=>setDescription(e.target.value)}/></ControlField>
 </Editor>;
}

function OpenInvoices({canWrite}:{canWrite:boolean}) {
 const [params,setParams]=useSearchParams();
 const type=params.get('type')==='1'?1:params.get('type')==='2'?2:undefined;
 const overdueOnly=params.get('overdue')==='1';
 const includeSettled=params.get('all')==='1'&&!overdueOnly;
 const [search,setSearch]=useState(params.get('number')??'');
 const [page,setPage]=useState(1);
 const [mode,setMode]=useState<'allocations'|'due'>();
 const [invoice,setInvoice]=useState<OpenInvoice>();
 const [notice,setNotice]=useState('');
 const list=useEndpoint('listOpenInvoices',{query:{search:search.trim(),page,pageSize:size,sort:'number',desc:true,
  includeSettled,overdueOnly,type}});
 useEffect(()=>{
  if(list.data&&page>1&&list.data.items.length===0)setPage(Math.max(1,Math.ceil(list.data.totalCount/size)));
 },[list.data,page]);
 const close=()=>{setInvoice(undefined);setMode(undefined);};
 const saved=(message:string)=>{setNotice(message);list.reload();};
 return <>
  <WorkbenchTitle title={overdueOnly?(type===1?'Gecikmiş alacaklar':'Gecikmiş borçlar'):includeSettled?'Tüm onaylı faturalar':'Açık faturalar'}
   description="Ödemeleri faturalarla eşleyin. Tam ödenen faturaların eşlemelerini Tümü sekmesinden inceleyebilir ve geri alabilirsiniz."/>
  {notice&&<WorkbenchNotice message={notice}/>}
  <section className="panel" aria-label="Açık fatura listesi">
   <div className="toolbar">
    {overdueOnly?<Button variant="outline" onClick={()=>setParams({})}>Gecikme filtresini kaldır</Button>:
     <Segmented label="Ödeme durumu" value={includeSettled?'all':'open'}
      onChange={value=>setParams({...search.trim()?{number:search.trim()}:{},...value==='all'?{all:'1'}:{}})}
      options={[{value:'open',label:'Açık'},{value:'all',label:'Tümü'}]}/>}
    <SearchBox label="Fatura numarası" placeholder="Fatura numarası yazın" value={search} onChange={value=>{setSearch(value);setPage(1);}}/>
   </div>
   <Result state={list}>{list.data&&<>
    {list.data.items.length?<Table aria-label={includeSettled?"Tüm onaylı faturalar":"Açık faturalar"}>
     <TableHeader>
      <TableRow>
       <TableHead>Fatura</TableHead>
       <TableHead>Vade</TableHead>
       <TableHead className="narrow-hide text-right">Toplam</TableHead>
       <TableHead className="narrow-hide text-right">Eşlenen</TableHead>
       <TableHead className="text-right">Kalan</TableHead>
       <TableHead><span className="sr-only">İşlemler</span></TableHead>
      </TableRow>
     </TableHeader>
     <TableBody>{list.data.items.map(row=><TableRow key={row.id}>
      <TableCell>
       <Link className="text-link whitespace-nowrap" to={'/invoices?documentId='+row.id}>{row.number}</Link>
       <small className="block text-[13px] text-ink-3">{row.type===1?'Satış':'Satın alma'}</small>
      </TableCell>
      <TableCell className="whitespace-nowrap">
       {date(row.dueDate)}{row.daysOverdue>0&&<small className="block text-[13px] font-semibold text-bad">{row.daysOverdue} gün gecikmiş</small>}
      </TableCell>
      <TableCell className="narrow-hide text-right whitespace-nowrap">{currency(row.total)}</TableCell>
      <TableCell className="narrow-hide text-right whitespace-nowrap">{currency(row.allocated)}</TableCell>
      <TableCell className="text-right font-semibold whitespace-nowrap">{currency(row.outstanding)}</TableCell>
      <TableCell>
       <div className="flex justify-end gap-1.5">
        <Button variant="outline" size="sm" onClick={()=>{setInvoice(row);setMode('allocations');}}>Eşlemeler</Button>
        {canWrite&&row.outstanding>0&&<Button variant="ghost" size="sm" onClick={()=>{setInvoice(row);setMode('due');}}>Vade</Button>}
       </div>
      </TableCell>
     </TableRow>)}</TableBody>
    </Table>:<EmptyRows title="Fatura bulunamadı." text="Aramayı veya ödeme durumu filtresini değiştirin."/>}
    <WorkbenchPager page={page} size={size} total={list.data.totalCount} set={setPage}/>
   </>}</Result>
  </section>
  {invoice&&mode==='due'&&<DueDateForm invoice={invoice} close={close} saved={()=>{saved('Fatura vadesi güncellendi.');close();}}/>}
  {invoice&&mode==='allocations'&&<AllocationPanel invoice={invoice} canWrite={canWrite} close={close} changed={saved}/>}
 </>;
}

function DueDateForm({invoice,close,saved}: {invoice:OpenInvoice;close:()=>void;saved:()=>void}) {
 const [day,setDay]=useState(invoice.dueDate);
 const action=useAction();
 const submit=()=>void action.run(async()=>{
  await erp.setInvoiceDueDate({path:{id:invoice.id},body:{dueDate:day,invoiceRowVersion:invoice.rowVersion}});
  saved();
 });
 return <Editor
  title="Vade tarihini değiştir"
  description={invoice.number}
  action={action}
  close={close}
  submit={submit}
  submitLabel="Vadeyi kaydet">
  <ControlField label="Vade tarihi"><Input required type="date" value={day} onChange={e=>setDay(e.target.value)}/></ControlField>
 </Editor>;
}

function AllocationPanel({
 invoice,
 canWrite,
 close,
 changed
}: {invoice:OpenInvoice;canWrite:boolean;close:()=>void;changed:(message:string)=>void}) {
 const [page,setPage]=useState(1);
 const [newLink,setNewLink]=useState(false);
 const [cashPage,setCashPage]=useState(1);
 const [reverse,setReverse]=useState<Schemas['AllocationView']>();
 const [search,setSearch]=useState('');
 const [cashId,setCash]=useState('');
 const [amount,setAmount]=useState('');
 const action=useAction();
 const requestKey=useRequestKey();
 const allocations=useEndpoint('listInvoiceAllocations',{path:{id:invoice.id},query:{page,pageSize:size,desc:true}});
 const documents=useEndpoint(
  'listCashTransactions',
  {query:{accountId:invoice.accountId,status:2,type:invoice.type,availableOnly:true,page:cashPage,search:search.trim(),pageSize:20,sort:'date',desc:true}},
  0,
  newLink
 );
 const selected=documents.data?.items.find(x=>x.id===cashId);
 const limit=Math.min(invoice.outstanding,selected?.availableAmount??selected?.amount??0);
 function submit(){void action.run(async()=>{
  if(reverse){
   await erp.reverseAllocation({path:{id:reverse.id},body:{rowVersion:reverse.rowVersion}});
   changed('Eşleme geri alındı.');
  }else if(newLink){
   if(!cashId||!Number.isFinite(Number(amount))||Number(amount)<=0)throw new Error('Ödeme belgesini ve pozitif tutarı girin.');
   if(!selected||Number(amount)>limit)throw new Error('Eşlenebilecek en yüksek tutar '+currency(limit)+'.');
   const body={invoiceId:invoice.id,cashTransactionId:cashId,amount:Number(amount)};
   await erp.allocatePayment({body:{...body,idempotencyKey:requestKey(body)}});
   changed('Ödeme eşlendi.');
  }
  close();
 });}
 return <Editor title={reverse?'Eşlemeyi geri al':newLink?'Yeni ödeme eşlemesi':'Fatura eşlemeleri'}
  description={invoice.number+' · '+(reverse?currency(reverse.amount):'Açık tutar '+currency(invoice.outstanding))}
  close={close} action={action} submit={submit} submitLabel={reverse?'Geri almayı doğrula':newLink?'Eşlemeyi kaydet':undefined}>
  {newLink&&<>
   <ControlField label="Ödeme belgesi ara">
    <Input maxLength={200} value={search} onChange={e=>{setSearch(e.target.value);setCash('');setCashPage(1);setAmount('');}}/>
   </ControlField>
   {documents.error&&<WorkbenchNotice message={documents.error} error retry={documents.reload}/>}
   <ControlField label="Uyumlu onaylı belge"><select className={controlClass} required value={cashId} onChange={e=>{
     setCash(e.target.value);
     const cash=documents.data?.items.find(x=>x.id===e.target.value);
     setAmount(cash?String(Math.min(invoice.outstanding,cash.availableAmount??cash.amount)):'');
    }}>
    <option value="">{documents.loading?'Aranıyor…':'Belge seçin'}</option>
    {documents.data?.items.map(cash=><option key={cash.id} value={cash.id}>{cash.number} · Kullanılabilir {currency(cash.availableAmount??cash.amount)}</option>)}
   </select></ControlField>
   {documents.data&&documents.data.totalCount>20&&<WorkbenchPager page={cashPage} size={20} total={documents.data.totalCount}
    set={next=>{setCashPage(next);setCash('');setAmount('');}}/>}
   {documents.data?.totalCount===0&&<p role="status">Kullanılabilir ödeme belgesi bulunamadı.</p>}
   <ControlField label="Eşlenecek tutar (TL)">
    <Input required min="0.01" max={limit} disabled={!selected} step="0.01" type="number" value={amount} onChange={e=>setAmount(e.target.value)}/>
   </ControlField>
  </>}
  {!newLink&&!reverse&&<>
   {canWrite&&invoice.outstanding>0&&<Button type="button" onClick={()=>setNewLink(true)}><Plus aria-hidden/>Yeni eşleme</Button>}
   <Result state={allocations}>{allocations.data&&<>
    <div className="-mx-5">
    {allocations.data.items.length?<Table aria-label="Ödeme eşlemeleri">
     <TableHeader>
      <TableRow>
       <TableHead>Belge</TableHead><TableHead className="text-right">Tutar</TableHead><TableHead>Durum</TableHead>
       <TableHead><span className="sr-only">İşlem</span></TableHead>
      </TableRow>
     </TableHeader>
     <TableBody>{allocations.data.items.map(row=><TableRow key={row.id}>
      <TableCell><Link className="text-link" to={url+'?documentId='+row.cashTransactionId}>Ödeme belgesi</Link></TableCell>
      <TableCell className="text-right whitespace-nowrap">{currency(row.amount)}</TableCell>
      <TableCell><Badge variant={row.isReversed?'neutral':'good'}>{row.isReversed?'Geri alındı':'Etkin'}</Badge></TableCell>
      <TableCell>
       {canWrite&&!row.isReversed&&<Button type="button" variant="outline" size="sm" onClick={()=>setReverse(row)}>Geri al</Button>}
      </TableCell>
     </TableRow>)}</TableBody>
    </Table>:<EmptyRows title="Bu faturaya eşlenmiş ödeme yok." text="Onaylı bir tahsilat veya ödeme belgesini faturaya eşleyebilirsiniz."/>}
    <WorkbenchPager page={page} size={size} total={allocations.data.totalCount} set={setPage}/>
    </div>
   </>}</Result>
  </>}
 </Editor>;
}

function FinancialPeriod({admin}:{admin:boolean}) {
 const state=useEndpoint('getFinancialPeriod',{});
 const [editing,setEditing]=useState(false);
 const [day,setDay]=useState('');
 const [reason,setReason]=useState('');
 const [confirmed,setConfirmed]=useState(false);
 const [notice,setNotice]=useState('');
 const action=useAction();
 const submit=()=>void action.run(async()=>{
  if(!confirmed||!reason.trim())throw new Error('Tarihi doğrulayın ve kapanış gerekçesi girin.');
  const result=await erp.closeFinancialPeriod({body:{closedThrough:day,reason:reason.trim()}});
  setEditing(false);
  setNotice('Dönem '+date(result.closedThrough!)+' tarihine kadar kapatıldı.');
  state.reload();
 });
 return <>
  <WorkbenchTitle title="Dönem kapanışı" description="Kapatılan dönemdeki belgeler değiştirilemez ve o döneme yeni belge işlenemez.">
   {admin&&state.data&&
    <Button variant="outline" onClick={()=>{setDay('');setReason('');setConfirmed(false);setEditing(true);}}>Dönemi kapat</Button>}
  </WorkbenchTitle>
  {notice&&<WorkbenchNotice message={notice}/>}
  <section className="panel" aria-label="Dönem durumu">
   <Result state={state}>{state.data&&<div className="px-5 py-5">
    <p className="font-semibold">
     {state.data.closedThrough?date(state.data.closedThrough)+' ve öncesi kapalı.':'Kayıtlı dönem kapanışı bulunmuyor.'}
    </p>
    {!admin&&<p className="mt-1 text-ink-3">Dönemi yalnızca yönetici kapatabilir.</p>}
   </div>}</Result>
  </section>
  {editing&&
   <Editor title="Finans dönemini kapat" description="Seçilen gün dahil belgeler kilitlenir. Kapanış tarihi daha sonra geriye alınamaz."
   action={action} submit={submit} close={()=>setEditing(false)} submitLabel="Kapanışı uygula" danger>
   <ControlField label="Kapanış tarihi">
    <Input required type="date" value={day} onChange={e=>{setDay(e.target.value);setConfirmed(false);}}/>
   </ControlField>
   <ControlField label="Gerekçe"><Input required maxLength={500} value={reason} onChange={e=>setReason(e.target.value)}/></ControlField>
   <label className="flex items-center gap-2.5">
    <input type="checkbox" className="size-4 accent-brand" required checked={confirmed} onChange={e=>setConfirmed(e.target.checked)}/>
    Dönemin kilitleneceğini onaylıyorum
   </label>
  </Editor>}
 </>;
}

const recordTypes:Record<string,string>={
 Product:'Ürün',Account:'Cari hesap',Invoice:'Fatura',InvoiceItem:'Fatura satırı',InvoiceTerm:'Fatura vadesi',
 StockMovement:'Stok hareketi',AccountMovement:'Cari hareket',StockAlert:'Stok alarmı',CashTransaction:'Tahsilat / ödeme',
 PaymentAllocation:'Ödeme eşleme',PurchaseOrder:'Satın alma siparişi',PurchaseOrderItem:'Sipariş satırı',
 GoodsReceipt:'Mal kabul',GoodsReceiptItem:'Mal kabul satırı',FinancialControl:'Mali dönem'
};

function auditActor(row:Schemas['AuditView'],me:string){
 const fallback=row.createdBy===me&&me?'Siz':row.createdBy??'—';
 try{
  const actor=JSON.parse(row.changesJson)?.$actor?.New;
  return typeof actor==='string'&&actor?(row.createdBy===me?actor+' (Siz)':actor):fallback;
 }catch{return fallback;}
}

function AuditList({me}:{me:string}){
 const [page,setPage]=useState(1);
 const [entityType,setType]=useState('');
 const [from,setFrom]=useState('');
 const [to,setTo]=useState('');
 const valid=!from||!to||from<to;
 const list=useEndpoint(
  'listAuditEvents',
  {query:{page,pageSize:size,entityType:entityType||undefined,...(valid?range(from,to):{})}},
  0,
  valid
 );
 return <>
  <WorkbenchTitle title="İşlem geçmişi" description="Kimin, ne zaman, hangi kaydı oluşturduğu veya değiştirdiği. Bu kayıtlar silinemez."/>
  <section className="panel" aria-label="İşlem listesi">
   <div className="toolbar labelled">
    <ControlField label="Kayıt türü">
     <select className={controlClass} value={entityType} onChange={e=>{setType(e.target.value);setPage(1);}}>
      <option value="">Tümü</option>
      {Object.entries(recordTypes).map(([value,label])=><option key={value} value={value}>{label}</option>)}
     </select>
    </ControlField>
    <ControlField label="Başlangıç (dahil)">
     <Input type="date" value={from} onChange={e=>{setFrom(e.target.value);setPage(1);}}/>
    </ControlField>
    <ControlField label="Bitiş (hariç)"><Input type="date" value={to} onChange={e=>{setTo(e.target.value);setPage(1);}}/></ControlField>
   </div>
   {!valid?<div className="p-5 pt-0"><WorkbenchNotice message="Bitiş başlangıçtan sonra olmalıdır." error/></div>:<Result state={list}>{list.data&&<>
    {list.data.items.length?<Table aria-label="Denetim kayıtları">
     <TableHeader>
      <TableRow>
       <TableHead>Zaman</TableHead>
       <TableHead>Kayıt türü</TableHead>
       <TableHead>İşlem</TableHead>
       <TableHead>Kullanıcı</TableHead>
       <TableHead>Gerekçe ve ayrıntı</TableHead>
      </TableRow>
     </TableHeader>
     <TableBody>{list.data.items.map(row=><TableRow key={row.id}>
      <TableCell className="whitespace-nowrap">{date(row.createdAt)} {formatInstant(row.createdAt,{timeStyle:'medium'})}</TableCell>
      <TableCell>{recordTypes[row.entityType]??row.entityType}</TableCell>
      <TableCell>{({Added:'Oluşturma',Modified:'Güncelleme',Deleted:'Silme'} as Record<string,string>)[row.action]??row.action}</TableCell>
      <TableCell title={row.createdBy??undefined}>{auditActor(row,me)}</TableCell>
      <TableCell>
       <details>
        <summary className="cursor-pointer font-semibold text-brand">Ayrıntılar</summary>
        <p className="mt-2 max-w-sm">{row.reason??'Gerekçe belirtilmedi.'}</p>
        <p className="mt-1 text-[13px] text-ink-3">Kayıt {row.entityId}</p>
        <pre className="mt-2 max-w-sm rounded-md bg-canvas p-3 font-sans text-[13px] break-all whitespace-pre-wrap">{row.changesJson}</pre>
       </details>
      </TableCell>
     </TableRow>)}</TableBody>
    </Table>:entityType||from||to?<EmptyRows/>:
     <EmptyRows title="Henüz işlem kaydı yok." text="Kartlar ve belgeler eklendikçe veya değiştikçe burada listelenir."/>}
    <WorkbenchPager page={page} size={size} total={list.data.totalCount} set={setPage}/>
   </>}</Result>}
  </section>
 </>;
}
