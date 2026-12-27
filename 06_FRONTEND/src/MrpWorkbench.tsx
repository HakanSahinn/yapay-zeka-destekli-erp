import {useState} from 'react';
import {Badge} from '@/components/ui/badge';
import {Button} from '@/components/ui/button';
import {Input} from '@/components/ui/input';
import {Table,TableBody,TableCell,TableHead,TableHeader,TableRow} from '@/components/ui/table';
import {qty,money} from './api';
import {formatInstant} from './business-day';
import {Demand} from './Charts';
import {useAction,useEndpoint} from './components';
import {CardPicker} from './Procurement';
import {erp,type Schemas} from './services';
import {ControlField,controlClass,EmptyRows,LedgerNote,LoadingRows,WorkbenchNotice,WorkbenchTitle} from './Workbench';

type Forecast=Schemas['MrpResult'];
type Suggestion=Schemas['MrpSuggestion'];
const rounded=(value:number)=>new Intl.NumberFormat('tr-TR',{maximumFractionDigits:2}).format(value);
const percent=(value:number|null)=>
 value==null?'—':new Intl.NumberFormat('tr-TR',{style:'percent',maximumFractionDigits:2}).format(value/100);

export function MrpPage({canWrite}:{canWrite:boolean}){
 const [product,setProduct]=useState('');
 const [days,setDays]=useState('30');
 const [includeOverdue,setIncludeOverdue]=useState(true);
 const [incoming,setIncoming]=useState('0');
 const [source,setSource]=useState<'orders'|'manual'>('orders');
 const [result,setResult]=useState<Forecast>();
 const action=useAction();
 const card=useEndpoint('getProduct',{path:{id:product}},0,canWrite&&!!product);
 const proposal=result?.suggestions[0];
 function reset(){setResult(undefined);}
 function run(){void action.run(async()=>{
  reset();
  const item={productId:product,leadTimeDays:Number(days)};
  setResult(await (source==='orders'?erp.suggestMrpFromOrders({body:{items:[item],includeOverdue}}):
   erp.suggestMrp({body:{items:[{...item,confirmedIncomingQuantity:Number(incoming)}]}})));
 });}
 return <>
  <WorkbenchTitle title="Talep tahmini"
   description="Geçmiş satışlardan önümüzdeki günlerin talebi hesaplanır ve ne kadar sipariş vermeniz gerektiği önerilir."/>
  {!canWrite?<WorkbenchNotice message="Bu ekran Admin ve Operator rollerine açıktır."/>:<div className="forecast">
   <section className="panel" aria-label="Tahmin girdileri">
    <form className="p-5" onSubmit={e=>{e.preventDefault();run();}}>
     <fieldset disabled={action.busy} className="space-y-5">
      <CardPicker label="Ürün" product value={product} onChange={value=>{setProduct(value);reset();}}/>
      <ControlField label="Tedarik süresi (gün)" hint="Malın gelme süresi ile iki sipariş arasındaki günün toplamı. Örnek: 7 günde geliyor ve haftada bir sipariş veriyorsanız 14.">
       <Input required type="number" min={1} max={30} step={1} value={days} onChange={e=>{setDays(e.target.value);reset();}}/>
      </ControlField>
      <ControlField label="Beklenen giriş kaynağı">
       <select className={controlClass} value={source} onChange={e=>{setSource(e.target.value==='orders'?'orders':'manual');reset();}}>
        <option value="orders">Açık satın alma siparişleri</option><option value="manual">Elle gireceğim</option>
       </select>
      </ControlField>
      {source==='orders'&&<label className="flex items-center gap-2 text-sm">
       <input type="checkbox" checked={includeOverdue} onChange={e=>{setIncludeOverdue(e.target.checked);reset();}}/>
       Geciken siparişleri beklenen girişe dahil et
      </label>}
      {source==='manual'&&<ControlField label="Dönem içinde teyitli giriş miktarı">
       <Input required type="number" min={0} max={1000000000000} step="0.0001" value={incoming}
        onChange={e=>{setIncoming(e.target.value);reset();}}/>
      </ControlField>}
      {action.error&&<WorkbenchNotice message={action.error} error/>}
      <Button type="submit" className="w-full">{action.busy?'Tahmin hesaplanıyor…':'İkmal önerisini hesapla'}</Button>
     </fieldset>
    </form>
   </section>
   <section className="grid min-w-0 gap-5" aria-live="polite" aria-label="Tahmin sonucu">
    {source==='orders'&&proposal&&!!proposal.overdueIncomingQuantity&&<WorkbenchNotice
     message={qty(proposal.overdueIncomingQuantity)+' '+(card.data?.unit??'birim')+' gecikmiş sipariş '+
      (includeOverdue?'beklenen girişe dahil edildi. Teslim tarihini tedarikçiyle teyit edin.':'hesaplamaya dahil edilmedi.')}/>}
    {proposal&&result
     ?<Proposal proposal={proposal} generatedAt={result.generatedAt} name={card.data?.name??proposal.code} unit={card.data?.unit??''}/>
     :<div className="panel">{action.busy
      ?<LoadingRows text="Model çalışıyor…"/>
      :result
       ?<EmptyRows title="Bu ürün için öneri üretilemedi." text={result.skipped?.[0]?.reason??'Ürün kartını ve satış geçmişini kontrol edin.'}/>
       :<EmptyRows title="Henüz hesaplama yapılmadı." text="Bir ürün ve tedarik süresi seçip hesaplamayı başlatın."/>}
     </div>}
   </section>
  </div>}
 </>;
}

function Proposal({proposal,generatedAt,name,unit}:{proposal:Suggestion;generatedAt:string;name:string;unit:string}){
 const amount=unit.toLocaleLowerCase('tr-TR'),days=proposal.leadTimeDays;
 return <>
  <section className="panel suggestion" aria-label="Sipariş önerisi">
   <div>
    <h2 className="font-semibold">Önerilen sipariş</h2>
    <strong>{qty(proposal.suggestedPurchaseQuantity)} <span>{amount}</span></strong>
    <p className="text-[13px] text-ink-3">{name}, {days} günlük tedarik süresi için</p>
   </div>
   <dl className="sum">
    <div><dt>Tahmini talep</dt><dd>{rounded(proposal.predictedDemand)}</dd></div>
    <div><dt>+ Emniyet stoğu</dt><dd>{qty(proposal.safetyStock)}</dd></div>
    <div><dt>− Mevcut stok</dt><dd>{qty(proposal.currentStock)}</dd></div>
    <div><dt>− Yoldaki mal</dt><dd>{qty(proposal.confirmedIncomingQuantity)}</dd></div>
   </dl>
  </section>
  {!!proposal.dailyForecast?.length&&<section className="panel">
   <div className="panel-head"><h2 className="panel-title">Günlük satış ve tahmin</h2></div>
   <div className="panel-body">
    <Demand name={name} unit={unit} sales={proposal.recentSales} forecast={proposal.dailyForecast} deviation={proposal.selectedModelTestMae}/>
    <p className="mt-3 text-[13px] text-ink-3">
     Açık bant, modelin test döneminde günde ortalama {rounded(proposal.selectedModelTestMae)} {amount} yanılmasını gösterir; kesin sınır değildir.
     {days<30&&' Öneri hesabına ilk '+days+' gün girer.'}
    </p>
   </div>
  </section>}
  <Accuracy proposal={proposal}/>
  <CostScenario key={generatedAt} recommendation={proposal.suggestedPurchaseQuantity}/>
  <LedgerNote>
   Hesaplama {formatInstant(generatedAt,{dateStyle:'medium',timeStyle:'short'})}. Öneri stok hareketi veya sipariş oluşturmaz.
  </LedgerNote>
 </>;
}

/** Seçilen modelin hatasını, geçen haftanın aynı gününü tekrarlayan basit yöntemle karşılaştırır. */
function Accuracy({proposal:p}:{proposal:Suggestion}){
 const learned=p.selectedModel==='xgboost';
 const row=(name:string,mae:number,rmse:number,mape:number|null,selected:boolean)=><TableRow>
  <TableCell className="font-semibold">{name}</TableCell>
  <TableCell className="text-right">{rounded(mae)}</TableCell>
  <TableCell className="text-right">{rounded(rmse)}</TableCell>
  <TableCell className="text-right">{percent(mape)}</TableCell>
  <TableCell>{selected&&<Badge variant="info">Seçilen</Badge>}</TableCell>
 </TableRow>;
 return <section className="panel">
  <div className="panel-head pb-4"><h2 className="panel-title">Model ne kadar isabetli?</h2></div>
  <Table aria-label="Model hataları">
   <TableHeader><TableRow>
    <TableHead>Yöntem</TableHead>
    <TableHead className="text-right">MAE</TableHead>
    <TableHead className="text-right">RMSE</TableHead>
    <TableHead className="text-right">MAPE</TableHead>
    <TableHead><span className="sr-only">Seçim</span></TableHead>
   </TableRow></TableHeader>
   <TableBody>
    {learned&&row('XGBoost',p.selectedModelTestMae,p.selectedModelTestRmse,p.selectedModelTestMapePercent,true)}
    {row('Haftalık referans',p.baselineTestMae,p.baselineTestRmse,p.baselineTestMapePercent,!learned)}
   </TableBody>
  </Table>
  <div className="space-y-2 px-5 py-4 text-[13px] text-ink-3">
   {!learned&&<p>Doğrulama dönemlerinde haftalık referans XGBoost'tan daha az hata verdiği için tahminde o kullanıldı.</p>}
   <p>
    Değerler ürünün son test döneminden gelir; küçük olan daha iyidir. MAPE, talebin sıfır olduğu günleri dışarıda bırakır. Ölçüm
    hesaplanamadığında çizgi gösterilir.
   </p>
   {p.modelUnderperformsBaseline&&<WorkbenchNotice message="Seçilen model son test döneminde referanstan daha yüksek hata verdi." error/>}
  </div>
 </section>;
}

function CostScenario({recommendation}:{recommendation:number}){
 const [planned,setPlanned]=useState('');
 const [unit,setUnit]=useState('');
 const quantity=Number(planned),cost=Number(unit);
 const valid=planned!==''&&unit!==''&&Number.isFinite(quantity)&&Number.isFinite(cost)&&quantity>=0&&cost>=0&&quantity<=1e12&&cost<=1e12;
 const delta=valid?(quantity-recommendation)*cost:0;
 return <section className="panel">
  <div className="panel-head"><h2 className="panel-title">Satın alma maliyeti senaryosu</h2></div>
  <div className="panel-body">
   <p className="mb-4 text-ink-3">
    Planladığınız miktarı öneriyle aynı birim maliyette karşılaştırın. Sonuç gerçekleşmiş tasarrufu ölçmez.
   </p>
   <div className="grid gap-5 sm:grid-cols-2">
    <ControlField label="Planlanan miktar">
     <Input type="number" min={0} max={1e12} step="0.0001" value={planned} onChange={e=>setPlanned(e.target.value)}/>
    </ControlField>
    <ControlField label="Birim alış maliyeti (TL)">
     <Input type="number" min={0} max={1e12} step="0.01" value={unit} onChange={e=>setUnit(e.target.value)}/>
    </ControlField>
   </div>
   {valid&&<p role="status" className="mt-4 font-semibold">
    {delta===0
     ?'İki senaryonun tutarı eşit.'
     :'Önerinin tahmini harcaması '+money(Math.abs(delta))+' TL daha '+(delta>0?'düşük.':'yüksek.')}
   </p>}
  </div>
 </section>;
}
