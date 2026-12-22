import {useEffect,useRef,useState} from 'react';
import {MessageSquareText,Send} from 'lucide-react';
import {Button} from '@/components/ui/button';
import {Sheet,SheetContent,SheetDescription,SheetHeader,SheetTitle,SheetTrigger} from '@/components/ui/sheet';
import {cn} from '@/lib/utils';
import {useAction,useEndpoint} from './components';
import {currency,type DashboardData} from './dashboard-data';
import {erp} from './services';

type Message={role:'user'|'assistant';text:string};
const suggestions=['Stok risklerini değerlendir','Sipariş durumunu özetle','Bu ayın cirosunu açıkla'];

/** Dil modeli bağlı değilken yanıtlar yalnızca paneldeki sayılardan, sabit kurallarla üretilir. */
function ruleAnswer(question:string,data?:DashboardData){
 if(!data)return 'ERP verileri henüz yüklenmedi. Bağlantıyı kontrol edip tekrar deneyin; veri olmadan analiz üretmiyorum.';
 const text=question.toLocaleLowerCase('tr-TR');
 if(text.includes('stok')||text.includes('risk'))
  return `${data.criticalStock} ürün kritik stok seviyesinde. ${data.overdueOrders} satın alma siparişinin teslim tarihi geçti. Önce bu ürünleri ve tedarik tarihlerini inceleyin. Sipariş miktarı için Talep tahmini ekranında ürün bazında hesap yapın.`;
 if(text.includes('sipariş')||text.includes('operasyon')){
  const {completed,pending,critical,cancelled}=data.orderCounts;
  return `Satın alma siparişleri: ${completed} tamamlandı, ${pending} beklemede, ${critical} gecikmiş ve ${cancelled} iptal edildi.`;
 }
 if(text.includes('ciro')||text.includes('finans')||text.includes('satış'))
  return `Bu ayın vergi dahil onaylı satış toplamı ${currency(data.revenue)}. Bu değer kâr veya nakit akışı değildir.`;
 return 'Stok riskleri, sipariş durumu ve aylık ciro hakkında soru sorabilirsiniz. Talep tahmini kendi ekranında hesaplanır. Üretken sohbet modeli bağlı değil.';
}

export function Assistant({data,preview}:{data?:DashboardData;preview:boolean}){
 const [open,setOpen]=useState(false),[input,setInput]=useState(''),[messages,setMessages]=useState<Message[]>([]);
 const action=useAction(),end=useRef<HTMLDivElement>(null);
 const availability=useEndpoint('getAssistantStatus',{},0,open&&!preview);
 const localModel=availability.data?.enabled===true;
 useEffect(()=>{end.current?.scrollIntoView?.({block:'nearest'});},[messages]);
 function send(value:string){
  const question=value.trim();
  if(!question)return;
  void action.run(async()=>{
   const answer=localModel
    ?(await erp.askAssistant({body:{question}})).answer
    :(preview?'Örnek veri üzerinden: ':'')+ruleAnswer(question,data);
   setMessages(previous=>[...previous,{role:'user',text:question},{role:'assistant',text:answer}]);
   setInput('');
  });
 }
 return <Sheet open={open} onOpenChange={setOpen}>
  <SheetTrigger asChild>
   <Button variant="ghost" aria-label="AI Asistan" className="px-3 max-sm:w-11 max-sm:px-0">
    <MessageSquareText aria-hidden/><span className="max-sm:hidden">Asistan</span>
   </Button>
  </SheetTrigger>
  <SheetContent>
   <SheetHeader>
    <SheetTitle>AI Asistan</SheetTitle>
    <SheetDescription>
     {localModel?'Yerel sohbet modeli, ERP özetiyle yanıtlar.':'Kural tabanlı ön analiz. Sohbet modeli bağlı değil.'}
    </SheetDescription>
   </SheetHeader>
   <div className="flex-1 space-y-5 overflow-y-auto p-5">
    <div className="flex flex-wrap gap-2">
     {suggestions.map(text=>
      <Button key={text} variant="secondary" size="sm" disabled={!data||action.busy} onClick={()=>send(text)}>{text}</Button>)}
    </div>
    <div role="log" aria-live="polite" aria-label="Asistan sohbeti" className="space-y-3">
     {messages.length===0&&<p className="text-ink-3">Bir hızlı analiz seçin veya sorunuzu yazın.</p>}
     {messages.map((message,index)=>
      <p key={index} className={cn('w-fit max-w-[88%] rounded-lg px-3.5 py-2.5',message.role==='user'?'ml-auto bg-brand-soft':'bg-canvas')}>
       <span className="sr-only">{message.role==='user'?'Siz: ':'Asistan: '}</span>{message.text}
      </p>)}
     {action.busy&&localModel&&<p role="status" className="text-ink-3">Yerel model yanıt hazırlıyor…</p>}
     {action.error&&<p role="alert" className="text-bad">{action.error}</p>}
     <div ref={end}/>
    </div>
   </div>
   <form className="border-t p-4" onSubmit={event=>{event.preventDefault();send(input);}}>
    <div className="flex items-end gap-2">
     <textarea aria-label="Asistana mesaj" placeholder="Stok, sipariş veya ciro hakkında sorun" rows={2} maxLength={1000}
      value={input} disabled={action.busy} onChange={event=>setInput(event.target.value)}
      onKeyDown={event=>{if(event.key==='Enter'&&!event.shiftKey){event.preventDefault();send(input);}}}
      className="min-w-0 flex-1 resize-none rounded-md border border-control px-3 py-2 placeholder:text-ink-3 hover:border-control-hover"/>
     <Button type="submit" size="icon" aria-label="Mesaj gönder" disabled={!input.trim()||action.busy}><Send aria-hidden/></Button>
    </div>
    <p className="mt-2 text-[13px] text-ink-3">Ön analizdir. İşlem yapmaz; karar ve onay sizdedir.</p>
   </form>
  </SheetContent>
 </Sheet>;
}
