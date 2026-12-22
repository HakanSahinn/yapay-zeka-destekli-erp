import {useRef, useState} from 'react';
import {PackageCheck, Plus} from 'lucide-react';
import {Link, useNavigate, useParams, useSearchParams} from 'react-router-dom';
import {Badge} from '@/components/ui/badge';
import {Button} from '@/components/ui/button';
import {Input} from '@/components/ui/input';
import {Table, TableBody, TableCell, TableHead, TableHeader, TableRow} from '@/components/ui/table';
import {date, qty} from './api';
import {businessDay, startOfDay} from './business-day';
import {Badge as Status, Editor, Result, useAction, useEndpoint} from './components';
import {erp, type Schemas} from './services';
import {
 ControlField,
 EmptyRows,
 LoadingRows,
 SearchBox,
 WorkbenchNotice,
 WorkbenchPager,
 WorkbenchTitle,
 controlClass
} from './Workbench';

type Order = Schemas['OrderView'];
type Receipt = Schemas['ReceiptView'];
type Kind = 'orders' | 'receipts';
const orderPath = '/orders';
const receiptPath = '/orders/receipts';
const size = 20;
const guid = /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i;

/** Onaylı bir siparişin kalan miktarı bitince belge tamamlanmış sayılır. */
function DocumentStatus({document}: {document: Order | Receipt}) {
 if (document.status !== 2 || !('expectedAt' in document)) return <Status status={document.status}/>;
 const complete = document.items.every(line => line.remainingQuantity === 0);
 return <Badge variant={complete ? 'good' : 'info'}>{complete ? 'Tamamlandı' : 'Onaylı'}</Badge>;
}

export function ProcurementList({kind, canWrite}: {kind: Kind; canWrite: boolean}) {
 const [params] = useSearchParams();
 const orderId = kind === 'receipts' ? params.get('purchaseOrderId') ?? '' : '';
 return <DocumentList key={kind + orderId + params.get('overdue')} kind={kind} canWrite={canWrite} orderId={orderId}/>;
}

function DocumentList({kind, canWrite, orderId}: {kind: Kind; canWrite: boolean; orderId: string}) {
 const navigate = useNavigate();
 const [params, setParams] = useSearchParams();
 const [page, setPage] = useState(1);
 const [search, setSearch] = useState('');
 const [desc, setDesc] = useState(true);
 const [creating, setCreating] = useState(params.get('new') === '1');
 const orders = kind === 'orders';
 const overdueOnly = orders && params.get('overdue') === '1';
 const query = {page, pageSize:size, search:search.trim(), sort:'number' as const, desc, ...(overdueOnly?{overdueOnly}:{})};
 const filterValid = !orderId || guid.test(orderId);
 const result = useEndpoint(orders ? 'listPurchaseOrders' : 'listGoodsReceipts',
  {query:orders ? query : {...query, purchaseOrderId:orderId || undefined}}, 0, orders || filterValid);
 const related = useEndpoint('getPurchaseOrder', {path:{id:orderId}}, 0, !orders && !!orderId && filterValid);
 function stopCreating() {
  setCreating(false);
  if (params.has('new')) setParams({}, {replace:true});
 }
 return <>
  <WorkbenchTitle title={orders ? 'Satın alma siparişleri' : 'Mal kabuller'}
   description={orders
    ? 'Sipariş oluşturun, onaylayın ve teslim alınan kalemleri izleyin.'
    : 'Depoya giren malları ve bağlı siparişleri inceleyin. Yeni kabul, onaylı siparişin sayfasından yapılır.'}>
   {orders && canWrite && <Button onClick={() => setCreating(true)}><Plus aria-hidden/>Yeni sipariş</Button>}
  </WorkbenchTitle>
  {overdueOnly && <p className="mb-4 flex flex-wrap items-center gap-3">
   Yalnızca teslimatı gecikmiş açık siparişler gösteriliyor.
   <Link to="/orders" className="text-link">Tüm siparişler</Link>
  </p>}
  {!orders && orderId && <p className="mb-4 flex flex-wrap items-center gap-3">
   <span>{related.data ? 'Yalnızca ' + related.data.number + ' siparişinin kabulleri gösteriliyor.' : 'Sipariş filtresi açık.'}</span>
   <Link to={receiptPath} className="text-link">Tüm mal kabuller</Link>
  </p>}
  <section className="panel" aria-label={orders ? 'Sipariş listesi' : 'Mal kabul listesi'}>
   <div className="toolbar">
    <SearchBox label="Belge numarası" placeholder="Belge numarası yazın" value={search} onChange={value => {setSearch(value); setPage(1);}}/>
    <select aria-label="Sıralama" className={controlClass + ' sm:ml-auto'} value={String(desc)}
     onChange={event => {setDesc(event.target.value === 'true'); setPage(1);}}>
     <option value="true">Numara Z–A</option><option value="false">Numara A–Z</option>
    </select>
   </div>
   {!orders && !filterValid ? <div className="p-5 pt-0"><WorkbenchNotice message="Sipariş filtresi geçersiz." error/></div> :
    <Result state={result}>{result.data && <>
     {result.data.items.length ? <Table aria-label={orders ? 'Satın alma siparişleri' : 'Mal kabuller'}>
      <TableHeader>
       <TableRow>
        <TableHead>Belge no</TableHead>
        <TableHead>{orders ? 'Beklenen teslim' : 'Kabul tarihi'}</TableHead>
        <TableHead className="text-right">Kalem</TableHead>
        <TableHead>Durum</TableHead>
       </TableRow>
      </TableHeader>
      <TableBody>{result.data.items.map(document => <TableRow key={document.id}>
       <TableCell>
        <Link className="text-link whitespace-nowrap" to={(orders ? orderPath : receiptPath) + '/' + document.id}>{document.number}</Link>
       </TableCell>
       <TableCell className="whitespace-nowrap">{date('expectedAt' in document ? document.expectedAt : document.receivedAt)}</TableCell>
       <TableCell className="text-right">{document.items.length}</TableCell>
       <TableCell><DocumentStatus document={document}/></TableCell>
      </TableRow>)}</TableBody>
     </Table> : <EmptyRows clear={search ? () => {setSearch(''); setPage(1);} : undefined}/>}
     <WorkbenchPager page={page} size={size} total={result.data.totalCount} set={setPage}/>
    </>}</Result>}
  </section>
  {orders && canWrite && creating && <NewOrder close={stopCreating} done={order => navigate(orderPath + '/' + order.id)}/>}
 </>;
}

export function CardName({id, product = false}: {id: string; product?: boolean}) {
 const card = useEndpoint(product ? 'getProduct' : 'getAccount', {path:{id}});
 if (card.data) return <span>{card.data.code} · {card.data.name}</span>;
 return <span className="text-ink-3" title={id}>{card.loading ? 'Yükleniyor…' : 'Kart bilgisi alınamadı'}</span>;
}

export function ProcurementDetail({kind, canWrite}: {kind: Kind; canWrite: boolean}) {
 const {id = ''} = useParams();
 const base = kind === 'orders' ? orderPath : receiptPath;
 if (!guid.test(id))
  return <><Link to={base} className="text-link">Listeye dön</Link><WorkbenchNotice message="Belge kimliği geçersiz." error/></>;
 return <DocumentDetail key={kind + id} id={id} kind={kind} canWrite={canWrite}/>;
}

type Mode = 'edit' | 'approve' | 'cancel' | 'receive' | 'invoice';
function DocumentDetail({kind, id, canWrite}: {kind: Kind; id: string; canWrite: boolean}) {
 const [mode, setMode] = useState<Mode>();
 const [notice, setNotice] = useState('');
 const result = useEndpoint(kind === 'orders' ? 'getPurchaseOrder' : 'getGoodsReceipt', {path:{id}});
 const back = kind === 'orders' ? orderPath : receiptPath;
 const document = result.data;
 if (result.loading) return <LoadingRows/>;
 if (result.error || !document)
  return <>
   <Link to={back} className="text-link">Listeye dön</Link>
   <WorkbenchNotice message={result.error ?? 'Belge bulunamadı.'} error retry={result.reload}/>
  </>;
 const order = 'expectedAt' in document ? document : undefined;
 const receipt = 'purchaseOrderId' in document ? document : undefined;
 const canReceive = order?.status === 2 && order.items.some(line => line.remainingQuantity > 0);
 function done(message: string) {setMode(undefined); setNotice(message); result.reload();}
 return <>
  <WorkbenchTitle title={document.number} back={back}
   description={order ? 'Satın alma siparişi · Beklenen teslim ' + date(order.expectedAt) : 'Mal kabul · ' + date(receipt!.receivedAt)}>
   {canWrite && document.status !== 3 && <Button variant="outline" onClick={() => setMode('cancel')}>Belgeyi iptal et</Button>}
   {canWrite && order?.status === 1 && <Button variant="outline" onClick={() => setMode('edit')}>Taslağı düzenle</Button>}
   {canWrite && order?.status === 1 && <Button onClick={() => setMode('approve')}>Siparişi onayla</Button>}
   {canWrite && canReceive && <Button onClick={() => setMode('receive')}><PackageCheck aria-hidden/>Mal kabul yap</Button>}
   {canWrite && receipt?.status === 2 && <Button onClick={() => setMode('invoice')}>Fatura taslağı oluştur</Button>}
  </WorkbenchTitle>
  {notice && <WorkbenchNotice message={notice}/>}
  <section className="panel" aria-label="Belge">
   <div className="flex flex-wrap items-center gap-x-6 gap-y-3 px-5 py-4">
    <DocumentStatus document={document}/><CardName id={document.accountId}/>
    {order && <Link className="text-link" to={receiptPath + '?purchaseOrderId=' + order.id}>Bağlı mal kabuller</Link>}
    {receipt && <Link className="text-link" to={orderPath + '/' + receipt.purchaseOrderId}>Bağlı sipariş</Link>}
   </div>
   <Table aria-label="Belge kalemleri">
    <TableHeader>
     <TableRow><TableHead>Ürün</TableHead><TableHead className="text-right">{order ? 'Sipariş miktarı' : 'Kabul miktarı'}</TableHead>
     {order &&
      <>
       <TableHead className="text-right">Teslim alınan</TableHead>
       <TableHead className="text-right">Kalan</TableHead>
       <TableHead className="text-right">Birim fiyat (TL)</TableHead>
       <TableHead className="text-right">KDV (%)</TableHead>
      </>}
    </TableRow></TableHeader>
    <TableBody>{document.items.map(line => <TableRow key={line.id}>
     <TableCell><CardName product id={line.productId}/></TableCell><TableCell className="text-right">{qty(line.quantity)}</TableCell>
     {'remainingQuantity' in line &&
      <>
       <TableCell className="text-right">{qty(line.receivedQuantity)}</TableCell>
       <TableCell className="text-right font-medium">{qty(line.remainingQuantity)}</TableCell>
      <TableCell className="text-right">{qty(line.unitPrice)}</TableCell>
       <TableCell className="text-right">{qty(line.taxRate)}</TableCell>
      </>}
    </TableRow>)}</TableBody>
   </Table>
  </section>
  {mode === 'edit' && order && <NewOrder value={order} close={() => setMode(undefined)} done={() => done('Sipariş taslağı güncellendi.')}/>}
  {mode === 'receive' && order && <ReceiveOrder order={order} close={() => setMode(undefined)}/>}
  {mode === 'invoice' && receipt && <ReceiptInvoice receipt={receipt} close={() => setMode(undefined)}/>}
  {(mode === 'approve' || mode === 'cancel') &&
   <ChangeStatus
    document={document}
    mode={mode}
    close={() => setMode(undefined)}
    done={done}
    reload={() => {setMode(undefined); result.reload();}}/>}
 </>;
}

export function useRequestKey() {
 const keys = useRef(new Map<string, string>());
 return (body: object) => {
  const content = JSON.stringify(body);
  let key = keys.current.get(content);
  if (!key) {key = crypto.randomUUID(); keys.current.set(content, key);}
  return key;
 };
}

function DocumentFields({number, setNumber, day, setDay, dateLabel}: {
 number: string; setNumber: (value: string) => void; day: string; setDay: (value: string) => void; dateLabel: string;
}) {
 return <div className="grid gap-5 sm:grid-cols-2">
  <ControlField label="Belge numarası">
   <Input required maxLength={50} value={number} onChange={event => setNumber(event.target.value)}/>
  </ControlField>
  <ControlField label={dateLabel}>
   <Input required type="date" min="1900-01-01" max="9999-12-31" value={day} onChange={event => setDay(event.target.value)}/>
  </ControlField>
 </div>;
}

export function CardPicker({
 label,
 product = false,
 accountType,
 value,
 onChange
}: {label: string; product?: boolean; accountType?: 1|2; value: string; onChange: (id: string) => void}) {
 const [search, setSearch] = useState('');
 const result = useEndpoint(product ? 'listProducts' : 'listAccounts', {query:{pageSize:20, search:search.trim(),...(accountType?{type:accountType,includeUntyped:true}:{})}});
 const selected = useEndpoint(
  product ? 'getProduct' : 'getAccount',
  {path:{id:value}},
  0,
  !!value && !result.data?.items.some(x => x.id === value)
 );
 const options = result.data?.items ?? [];
 return <div className="@container"><div className="grid gap-5 @md:grid-cols-2">
  <ControlField label={label + ' ara'}>
   <Input maxLength={200} placeholder="Kod veya ad yazın" value={search} onChange={event => setSearch(event.target.value)}/>
  </ControlField>
  <ControlField label={label}><select className={controlClass} required value={value} onChange={event => onChange(event.target.value)}>
   <option value="">{result.loading ? 'Aranıyor…' : 'Seçin'}</option>
   {value && !options.some(x => x.id === value) &&
    <option value={value}>{selected.data ? selected.data.code + ' · ' + selected.data.name : 'Seçili kart'}</option>}
   {options.map(card => <option key={card.id} value={card.id}>{card.code} · {card.name}</option>)}
  </select></ControlField>
  {result.error && <div className="@md:col-span-2"><WorkbenchNotice message={result.error} error retry={result.reload}/></div>}
 </div></div>;
}

type DraftLine = {id: string; productId: string; quantity: string; unitPrice: string; taxRate: string};
const newLine = (): DraftLine => ({id:crypto.randomUUID(), productId:'', quantity:'1', unitPrice:'0', taxRate:'0'});

function NewOrder({close, done, value}: {close: () => void; done: (order: Order) => void; value?: Order}) {
 const [number, setNumber] = useState(value?.number??'');
 const [originalDay] = useState(()=>value?businessDay(value.expectedAt):'');
 const [day, setDay] = useState(originalDay);
 const [accountId, setAccountId] = useState(value?.accountId??'');
 const [lines, setLines] = useState(()=>
  value
   ?value.items.map(line=>({...line,quantity:String(line.quantity),unitPrice:String(line.unitPrice),taxRate:String(line.taxRate)}))
   :[newLine()]);
 const action = useAction();
 const requestKey = useRequestKey();
 function change(id: string, patch: Partial<DraftLine>) {
  setLines(values => values.map(line => line.id === id ? {...line, ...patch} : line));
 }
 function submit() {void action.run(async () => {
  if (!number.trim()) throw new Error('Belge numarası girin.');
  if (new Set(lines.map(line => line.productId)).size !== lines.length) throw new Error('Her ürün siparişe yalnızca bir kez eklenebilir.');
  const items = lines.map(({productId, quantity, unitPrice, taxRate}) =>
   ({productId, quantity:Number(quantity), unitPrice:Number(unitPrice), taxRate:Number(taxRate)}));
  const expectedAt=value&&day===originalDay?value.expectedAt:startOfDay(day);
  const body={number:number.trim(),expectedAt,items};
  if(value) done(await erp.updatePurchaseOrder({path:{id:value.id},body:{...body,rowVersion:value.rowVersion}}));
  else {
   const create={...body,accountId};
   done(await erp.createPurchaseOrder({body:{...create,idempotencyKey:requestKey(create)}}));
  }
 });}
 return <Editor
  title={value?"Sipariş taslağını düzenle":"Yeni satın alma siparişi"}
  description={value?"Teslim tarihini ve sipariş kalemlerini güncelleyin.":"Tedarikçiyi, teslim tarihini ve sipariş kalemlerini girin."}
  close={close}
  action={action}
  submit={submit}
  submitLabel={value?"Taslağı kaydet":"Taslağı oluştur"}>
  <DocumentFields {...{number, setNumber, day, setDay}} dateLabel="Beklenen teslim tarihi"/>
  {value
   ?<p><CardName id={accountId}/></p>
   :<CardPicker accountType={2} label="Tedarikçi cari hesabı" value={accountId} onChange={setAccountId}/>}
  {lines.map((line, index) => <fieldset key={line.id} className="space-y-4 border-t pt-4 [&>:not(legend)]:clear-both">
   <legend className="float-left mb-3 w-full font-semibold">Kalem {index + 1}</legend>
   <CardPicker label={'Ürün ' + (index + 1)} product value={line.productId} onChange={productId => change(line.id, {productId})}/>
   <div className="grid grid-cols-3 gap-3">
    <ControlField label="Miktar">
     <Input
      type="number"
      required
      min="0.0001"
      max="1000000000"
      step="0.0001"
      value={line.quantity}
      onChange={event => change(line.id, {quantity:event.target.value})}/>
    </ControlField>
    <ControlField label="Birim fiyat">
     <Input
      type="number"
      required
      min="0"
      max="1000000000"
      step="0.0001"
      value={line.unitPrice}
      onChange={event => change(line.id, {unitPrice:event.target.value})}/>
    </ControlField>
    <ControlField label="KDV (%)">
     <Input
      type="number"
      required
      min="0"
      max="100"
      step="0.01"
      value={line.taxRate}
      onChange={event => change(line.id, {taxRate:event.target.value})}/>
    </ControlField>
   </div>
   {lines.length > 1 &&
    <Button type="button" variant="ghost" onClick={() => setLines(values => values.filter(value => value.id !== line.id))}>
     Kalem {index + 1} kaldır
    </Button>}
  </fieldset>)}
  <Button type="button" variant="outline" disabled={lines.length >= 100} onClick={() => setLines(values => [...values, newLine()])}>
   <Plus/>
   Kalem ekle
  </Button>
 </Editor>;
}
function ReceiveOrder({order, close}: {order: Order; close: () => void}) {
 const navigate = useNavigate();
 const [number, setNumber] = useState('');
 const [day, setDay] = useState('');
 const [amounts, setAmounts] = useState<Record<string, string>>({});
 const action = useAction();
 const requestKey = useRequestKey();
 const lines = order.items.filter(line => line.remainingQuantity > 0);
 function submit() {void action.run(async () => {
  if (!number.trim()) throw new Error('Belge numarası girin.');
  const items = lines.flatMap(line =>
   Number(amounts[line.id]) > 0 ? [{purchaseOrderItemId:line.id, quantity:Number(amounts[line.id])}] : []);
  if (!items.length) throw new Error('En az bir kalem için kabul miktarı girin.');
  const body = {number:number.trim(), purchaseOrderId:order.id, receivedAt:startOfDay(day), items};
  const receipt = await erp.receiveGoods({body:{...body, idempotencyKey:requestKey(body)}});
  navigate(receiptPath + '/' + receipt.id);
 });}
 return <Editor
  title="Mal kabul yap"
  description={order.number + ' siparişine stok girişi kaydedin. Teslim alınmayan kalemleri boş bırakın.'}
  close={close} action={action} submit={submit} submitLabel="Mal kabulü kaydet">
  <DocumentFields {...{number, setNumber, day, setDay}} dateLabel="Kabul tarihi"/>
  {lines.map((line, index) => <div key={line.id} className="grid items-end gap-3 border-t pt-4 sm:grid-cols-2">
   <div className="min-w-0 break-words">
    <CardName product id={line.productId}/>
    <p className="text-[13px] text-ink-3">Kalan {qty(line.remainingQuantity)}</p>
   </div>
   <ControlField label={'Kabul miktarı · ' + (index + 1)}>
    <Input type="number" min="0" max={line.remainingQuantity} step="0.0001" value={amounts[line.id] ?? ''}
    onChange={event => setAmounts(previous => ({...previous, [line.id]:event.target.value}))}/></ControlField>
  </div>)}
 </Editor>;
}
function ReceiptInvoice({receipt, close}: {receipt: Receipt; close: () => void}) {
 const navigate = useNavigate();
 const [number, setNumber] = useState('');
 const [day, setDay] = useState('');
 const action = useAction();
 const requestKey = useRequestKey();
 function submit() {void action.run(async () => {
  if (!number.trim()) throw new Error('Belge numarası girin.');
  const body = {number:number.trim(), invoiceDate:startOfDay(day)};
  const invoice = await erp.invoiceGoodsReceipt({path:{id:receipt.id}, body:{...body, idempotencyKey:requestKey(body)}});
  navigate('/invoices?documentId=' + invoice.id);
 });}
 return <Editor
  title="Alış faturası taslağı"
  description={receipt.number + ' mal kabulünün kalemleriyle bağlantılı bir alış faturası oluşturun.'}
  action={action} close={close} submit={submit} submitLabel="Taslağı oluştur">
  <DocumentFields {...{number, setNumber, day, setDay}} dateLabel="Fatura tarihi"/>
 </Editor>;
}
function ChangeStatus({document, mode, close, done, reload}: {
 document: Order | Receipt; mode: 'approve' | 'cancel'; close: () => void; done: (text: string) => void; reload: () => void;
}) {
 const action = useAction();
 const approve = mode === 'approve';
 const order = 'expectedAt' in document;
 function submit() {void action.run(async () => {
  const args = {path:{id:document.id}, body:{rowVersion:document.rowVersion}};
  if (approve) await erp.postPurchaseOrder(args);
  else if (order) await erp.cancelPurchaseOrder(args);
  else await erp.cancelGoodsReceipt(args);
  done(approve ? 'Sipariş onaylandı.' : 'Belge iptal edildi.');
 });}
 return <Editor title={approve ? 'Siparişi onayla' : 'Belgeyi iptal et'}
  description={approve
   ? document.number + ' siparişi mal kabule açılır.'
   : document.number + (order ? ' siparişi iptal edilir.' : ' mal kabulü iptal edilir ve stok girişi ters kayıtla kapatılır.')}
  close={close} action={action} submit={submit} reload={reload} danger={!approve}
  submitLabel={approve ? 'Siparişi onayla' : 'İptali onayla'}/>
}