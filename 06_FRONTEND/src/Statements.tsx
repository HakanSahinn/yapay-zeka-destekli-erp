import {useState} from 'react';
import {Link,useParams} from 'react-router-dom';
import {Badge} from '@/components/ui/badge';
import {Button} from '@/components/ui/button';
import {Input} from '@/components/ui/input';
import {Table,TableBody,TableCell,TableHead,TableHeader,TableRow} from '@/components/ui/table';
import {date,qty,range} from './api';
import {formatInstant} from './business-day';
import {Result,useEndpoint} from './components';
import {previewAccounts,previewProducts,previewStatement} from './master-preview';
import type {Card,Statement} from './types';
import {controlClass,ControlField,EmptyRows,Figures,LedgerNote,WorkbenchNotice,WorkbenchPager,WorkbenchTitle} from './Workbench';

const sources={
 Invoice:{label:'Fatura',path:'/invoices?documentId='},
 CashTransaction:{label:'Tahsilat / ödeme',path:'/finance/cash?documentId='},
 GoodsReceipt:{label:'Mal kabul',path:'/orders/receipts/'}
};

const lira=new Intl.NumberFormat('tr-TR',{style:'currency',currency:'TRY'});
export function StatementPage({preview=false}:{preview?:boolean}){
 const {kind,id}=useParams();
 if((kind!=='products'&&kind!=='accounts')||!id)return <WorkbenchNotice error message="Ekstre türü geçersiz."/>;
 return <StatementContent key={kind+id} kind={kind} id={id} preview={preview}/>;
}

function StatementContent({kind,id,preview}:{kind:'products'|'accounts';id:string;preview:boolean}){
 const product=kind==='products';
 const [desc,setDesc]=useState(!preview);
 const [from,setFrom]=useState(''),[to,setTo]=useState(''),[page,setPage]=useState(1);
 const validDates=!from||!to||from<to;
 const liveCard=useEndpoint(product?'getProduct':'getAccount',{path:{id}},0,!preview);
 const liveStatement=useEndpoint(
  product?'getStockStatementV2':'getAccountStatementV2',
  {path:{id},query:{...(validDates?range(from,to):{}),page,pageSize:20,desc}},
  0,
  !preview&&validDates
 );
 const card:Card|undefined=preview?(product?previewProducts:previewAccounts).find(c=>c.id===id):liveCard.data;
 const data:Statement|undefined=preview?(card&&validDates?previewStatement(card,product,from,to,page):undefined):liveStatement.data;
 const state={
  loading:!preview&&(liveCard.loading||liveStatement.loading),
  error:preview?(!card?'Örnek kart bulunamadı.':undefined):liveCard.error||liveStatement.error,
  reload(){liveCard.reload();liveStatement.reload();}
 };
 const unit=card?.unit?.toLocaleLowerCase('tr-TR')??'';
 const format=(value:number)=>product?qty(value):lira.format(value);
 const total=(value:number|undefined)=>value===undefined?'—':format(value)+(product?' '+unit:'');
 return <>
  <WorkbenchTitle back={(preview?'/design':'')+'/'+kind} title={card?.name||'Ekstre'}
   description={card?card.code+(product?' · Stok ekstresi':' · Cari hesap ekstresi'):'Kart bilgileri yükleniyor…'}/>
  <Figures items={[
   {label:'Devir',value:total(data?.opening),note:from?date(from)+' öncesindeki hareketler':'Seçilen dönemden önce'},
   {label:'Dönem hareketi',value:total(data?.change),note:'Tarih aralığındaki net değişim'},
   {label:'Kapanış',value:total(data?.closing),note:'Devir ve dönem hareketinin toplamı'}
  ]}/>
  <section className="panel" aria-label="Hareket listesi">
   <div className="toolbar labelled">
    <ControlField label="Başlangıç (dahil)"><Input type="date" value={from} onChange={e=>{setFrom(e.target.value);setPage(1);}}/></ControlField>
    <ControlField label="Bitiş (hariç)"><Input type="date" value={to} onChange={e=>{setTo(e.target.value);setPage(1);}}/></ControlField>
    {!preview&&<ControlField label="Sıralama">
     <select className={controlClass} value={desc?'desc':'asc'} onChange={e=>{setDesc(e.target.value==='desc');setPage(1);}}>
      <option value="desc">Yeniden eskiye</option><option value="asc">Eskiden yeniye</option>
     </select>
    </ControlField>}
    {(from||to)&&<Button variant="ghost" onClick={()=>{setFrom('');setTo('');setPage(1);}}>Tarihleri temizle</Button>}
   </div>
   {!validDates
    ?<div className="p-5 pt-0"><WorkbenchNotice error message="Bitiş tarihi başlangıç tarihinden sonra olmalıdır."/></div>
    :<Result state={state}>{data&&<>
     <Table>
      <TableHeader><TableRow>
       <TableHead>Tarih</TableHead>
       <TableHead>Kaynak belge</TableHead>
       <TableHead>Kayıt türü</TableHead>
       <TableHead className="text-right">{product?'Miktar':'Tutar'}</TableHead>
      </TableRow></TableHeader>
      <TableBody>{data.movements.items.map(m=>{
       const source=sources[m.sourceType];
       return <TableRow key={m.id}>
        <TableCell className="whitespace-nowrap">
         <span className="block">{date(m.occurredAt)}</span>
         <small className="block text-[13px] text-ink-3">{formatInstant(m.occurredAt,{timeStyle:'medium'})}</small>
        </TableCell>
        <TableCell>
         {preview
          ?<strong className="font-semibold">{m.sourceNumber}</strong>
          :<Link className="text-link" to={source.path+encodeURIComponent(m.sourceId)}>{m.sourceNumber}</Link>}
         <small className="block text-[13px] text-ink-3">{source.label}</small>
        </TableCell>
        <TableCell><Badge variant={m.reversalOfId?'warn':'neutral'}>{m.reversalOfId?'Ters kayıt':'Asıl kayıt'}</Badge></TableCell>
        <TableCell className="text-right font-semibold whitespace-nowrap">{m.delta>0?'+':''}{format(m.delta)}</TableCell>
       </TableRow>;
      })}</TableBody>
     </Table>
     {data.movements.items.length===0&&<EmptyRows text="Tarih aralığını değiştirerek tekrar deneyin."/>}
     <WorkbenchPager page={page} size={20} total={data.movements.totalCount} set={setPage}/>
    </>}</Result>}
  </section>
  <LedgerNote>
   {product?'Artı giriş, eksi çıkıştır.':'Artı carinin borcunu artırır, eksi azaltır.'} Üstteki toplamlar yalnızca görünen sayfayı değil, seçilen dönemin
   tamamını kapsar. Günler Türkiye saatine göredir. İptal edilen belgeler silinmez, ters kayıtla kapatılır.
  </LedgerNote>
 </>;
}
