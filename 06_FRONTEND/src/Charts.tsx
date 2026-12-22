import {useLayoutEffect,useRef,useState,type PointerEvent,type ReactNode} from 'react';
import {addDays,formatDay} from './business-day';
import {currency} from './dashboard-data';
import type {Schemas} from './services';

const whole=(value:number)=>new Intl.NumberFormat('tr-TR',{maximumFractionDigits:0}).format(value);
const precise=(value:number)=>new Intl.NumberFormat('tr-TR',{maximumFractionDigits:2}).format(value);
const short=(value:number)=>value>=1e6?precise(Math.round(value/1e5)/10)+' mn':value>=1000?whole(value/1000)+' bin':whole(value);
const lower=(unit:string)=>unit.toLocaleLowerCase('tr-TR');
const capital=(text:string)=>text.charAt(0).toLocaleUpperCase('tr-TR')+text.slice(1);
const monthName=(day:string)=>capital(formatDay(day,{month:'long',year:'numeric'}));

/** Mevcut stokun kaç tam gün yeteceği; son dönemde satış yoksa hesaplanamaz. */
export function coverDays(stock:number,average:number|null|undefined){
 return average&&average>0?Math.max(0,Math.floor(stock/average)):null;
}
export const coverText=(days:number|null,stock=0)=>days===null?'Satış yok':days===0?(stock>0?'1 günden az':'Bitti'):days>99?'99+ gün':days+' gün';

/** Eksen aralığı 1, 2, 2,5 veya 5'in katı olur; böylece etiketler yuvarlak sayılardır. */
function axis(highest:number){
 const raw=Math.max(highest,1)/4,power=10**Math.floor(Math.log10(raw));
 const step=[1,2,2.5,5,10].find(factor=>factor*power>=raw)!*power;
 const count=Math.ceil(highest/step)||1;
 return {top:count*step,ticks:Array.from({length:count+1},(_,index)=>index*step)};
}
type Point=[number,number];
const line=(points:Point[])=>points.map(([x,y],index)=>(index?'L':'M')+x.toFixed(1)+' '+y.toFixed(1)).join('');
function bar(x:number,y:number,width:number,height:number){
 if(height<=0)return '';
 const round=Math.min(4,height,width/2);
 return `M${x} ${y+height}V${y+round}Q${x} ${y} ${x+round} ${y}H${x+width-round}Q${x+width} ${y} ${x+width} ${y+round}V${y+height}Z`;
}

/** Grafik ölçülen genişlikte çizilir; yazılar pencereyle birlikte küçülmez. */
function useWidth(initial:number){
 const ref=useRef<HTMLDivElement>(null);
 const [width,setWidth]=useState(initial);
 useLayoutEffect(()=>{
  const element=ref.current;
  if(!element)return;
  const measure=()=>{if(element.clientWidth)setWidth(element.clientWidth);};
  measure();
  if(typeof ResizeObserver==='undefined')return;
  const observer=new ResizeObserver(measure);
  observer.observe(element);
  return()=>observer.disconnect();
 },[]);
 return [ref,width] as const;
}

type Hover={x:number;y:number;index:number};
function Tip({at,children}:{at:Hover;children:ReactNode}){
 const ref=useRef<HTMLDivElement>(null);
 useLayoutEffect(()=>{
  const element=ref.current!,box=element.getBoundingClientRect();
  const x=Math.max(8,Math.min(at.x+14,window.innerWidth-box.width-8)),y=at.y-box.height-12;
  element.style.transform=`translate(${x}px,${y<8?at.y+18:y}px)`;
 },[at]);
 return <div ref={ref} className="chart-tip" aria-hidden>{children}</div>;
}
function Grid({ticks,y,left,right,format}:{ticks:number[];y:(value:number)=>number;left:number;right:number;format:(value:number)=>string}){
 return <>{ticks.map(tick=><g key={tick}>
  <line x1={left} x2={right} y1={y(tick)} y2={y(tick)} className={tick?'grid-line':'base-line'}/>
  <text x={left-10} y={y(tick)+4} textAnchor="end">{format(tick)}</text>
 </g>)}</>;
}

export function MonthlySales({months,today,height=264}:{months:Schemas['MonthlySale'][];today:string;height?:number}){
 const [ref,width]=useWidth(640);
 const [hover,setHover]=useState<Hover>();
 if(!months.length)return null;
 const left=60,right=width-8,top=22,bottom=height-28,last=months.length-1;
 const {top:limit,ticks}=axis(Math.max(...months.map(month=>month.total)));
 const y=(value:number)=>top+(bottom-top)*(1-value/limit),band=(right-left)/months.length,size=Math.min(34,band*.62),wide=width>520;
 const active=hover&&months[hover.index],partial=(month:string)=>month.slice(0,7)===today.slice(0,7);
 return <div ref={ref} className="chart">
  <svg width={width} height={height} role="img" aria-label={`Aylık satışlar, ${monthName(months[0].month)} – ${monthName(months[last].month)}`}>
   <Grid ticks={ticks} y={y} left={left} right={right} format={short}/>
   {months.map((month,index)=>{
    const x=left+band*index+(band-size)/2,now=index===last;
    return <g key={month.month} data-month={month.month}
     onPointerMove={event=>setHover({x:event.clientX,y:event.clientY,index})} onPointerLeave={()=>setHover(undefined)}>
     <rect x={left+band*index} y={top} width={band} height={bottom-top} fill="transparent"/>
     <path d={bar(x,y(month.total),size,bottom-y(month.total))} className={now?'bar now':'bar'}/>
     {(wide||index%2===last%2)&&
      <text x={x+size/2} y={height-8} textAnchor="middle" className={now?'strong':undefined}>{formatDay(month.month,{month:'short'})}</text>}
     {index>=(wide?last-1:last)&&month.total>0&&<text x={wide?x+size/2:right} y={y(month.total)-7} textAnchor={wide?'middle':'end'} className="strong">{short(month.total)}</text>}
    </g>;
   })}
  </svg>
  {active&&<Tip at={hover}>
   <strong>{monthName(active.month)}</strong>
   {partial(active.month)&&<small>İlk {Number(today.slice(8))} gün</small>}
   <span>Satış <strong>{currency(active.total)}</strong></span>
  </Tip>}
  <table className="sr-only"><caption>Aylık satışlar</caption>
   <thead><tr><th scope="col">Ay</th><th scope="col">Satış, KDV dahil</th></tr></thead>
   <tbody>{months.map(month=><tr key={month.month}><td>{monthName(month.month)}</td><td>{currency(month.total)}</td></tr>)}</tbody>
  </table>
 </div>;
}

/** Son 30 günün stoku düz, ortalama satışla beklenen iniş kesikli çizilir. */
export function StockRunout({name,unit,stock,limit,average,history,today,small=false,height=small?40:272}:{
 name:string;unit:string;stock:number;limit:number;average:number|null|undefined;history:number[];today:string;small?:boolean;height?:number;
}){
 const [ref,width]=useWidth(small?196:640);
 const [hover,setHover]=useState<Hover>();
 const left=small?2:60,right=width-(small?4:12),top=small?4:18,bottom=height-(small?4:28),now=history.length-1,span=now+30;
 const highest=Math.max(...history,stock,limit,1)*1.06,scale=axis(highest),ceiling=small?highest:scale.top;
 const x=(index:number)=>left+(right-left)*index/span,y=(value:number)=>top+(bottom-top)*(1-Math.max(0,value)/ceiling);
 const days=coverDays(stock,average),length=average&&average>0&&stock>0?Math.min(30,stock/average):0;
 const ends=length>0&&length<30,past=history.map((value,index):Point=>[x(index),y(value)]);
 const expected=(index:number)=>index<=now?history[index]:average?Math.max(0,stock-average*(index-now)):stock;
 const endX=x(now+length),flip=endX>width-160,active=hover&&(hover.index<=now||length>0)?hover:undefined;
 const outlook=days===null?'son 30 günde satış yok':days===0?(stock>0?'1 günden az yeter':'stok bitti'):days>99?'99 günden uzun yeter':days+' gün yeter';
 function move(event:PointerEvent<SVGSVGElement>){
  const box=event.currentTarget.getBoundingClientRect();
  const index=Math.round((event.clientX-box.left-left)/(right-left)*span);
  setHover({x:event.clientX,y:event.clientY,index:Math.max(0,Math.min(span,index))});
 }
 return <div ref={ref} className="chart">
  <svg width={width} height={height} role="img" onPointerMove={small?undefined:move} onPointerLeave={small?undefined:()=>setHover(undefined)}
   aria-label={`${name}: mevcut stok ${precise(stock)} ${lower(unit)}, emniyet stoğu ${precise(limit)}, ${outlook}`}>
   {!small&&<>
    <Grid ticks={scale.ticks} y={y} left={left} right={right} format={short}/>
    {[0,10,20,29,39,49,59].filter((index,order)=>index<=span&&(width>=520||order%2===1)).map(index=>
     <text key={index} x={x(index)} y={height-8} textAnchor={index===0?'start':index===span?'end':'middle'} className={index===now?'strong':undefined}>
      {index===now?'Bugün':formatDay(addDays(today,index-now))}
     </text>)}
    <line x1={x(now)} x2={x(now)} y1={top} y2={bottom} className="base-line"/>
   </>}
   {limit>0&&<line x1={left} x2={right} y1={y(limit)} y2={y(limit)} className="limit-line"/>}
   {!small&&limit>0&&<text x={left+6} y={y(limit)-6} className="limit">Emniyet stoğu {precise(limit)}</text>}
   <path d={line(past)+`L${x(now)} ${bottom}L${x(0)} ${bottom}Z`} className="area"/>
   <path d={line(past)} className="series"/>
   {length>0&&<path d={line([[x(now),y(stock)],[endX,y(stock-average!*length)]])} className="series dashed"/>}
   <circle cx={x(now)} cy={y(stock)} r={small?3:4.5} className={limit>0&&stock<=limit?'dot end':'dot'}/>
   {!small&&ends&&<>
    <circle cx={endX} cy={y(0)} r={4.5} className="dot end"/>
    <text x={flip?endX-9:endX+9} y={y(0)-10} textAnchor={flip?'end':'start'} className="strong">{formatDay(addDays(today,days!))}: stok biter</text>
   </>}
   {active&&<line x1={x(active.index)} x2={x(active.index)} y1={top} y2={bottom} className="cursor"/>}
  </svg>
  {active&&<Tip at={active}>
   <strong>{formatDay(addDays(today,active.index-now))}</strong>
   <small>{active.index>now?'Yeni mal gelmezse beklenen':'Gerçekleşen'}</small>
   <span>Stok <strong>{whole(expected(active.index))} {lower(unit)}</strong></span>
  </Tip>}
 </div>;
}

/** Günlük satış, modelin tahmini ve tahminin test dönemindeki ortalama sapması. */
export function Demand({name,unit,sales,forecast,deviation,height=288}:{
 name:string;unit:string;sales:Schemas['DailyQuantity'][];forecast:Schemas['DailyQuantity'][];deviation:number;height?:number;
}){
 const [ref,width]=useWidth(640);
 const [hover,setHover]=useState<Hover>();
 if(!forecast.length)return null;
 const past=width<560?sales.slice(-30):sales,all=[...past,...forecast],count=past.length,span=all.length-1;
 const left=44,right=width-12,top=22,bottom=height-28;
 const scale=axis(Math.max(...past.map(day=>day.quantity),...forecast.map(day=>day.quantity+deviation),1));
 const x=(index:number)=>left+(right-left)*index/span,y=(value:number)=>top+(bottom-top)*(1-Math.max(0,value)/scale.top);
 const points=(rows:Schemas['DailyQuantity'][],from:number,shift=0)=>rows.map((day,index):Point=>[x(from+index),y(day.quantity+shift)]);
 const ahead=points(forecast,count),divider=x(count-.5),total=forecast.reduce((sum,day)=>sum+day.quantity,0);
 const joined:Point[]=count?[[x(count-1),y(past[count-1].quantity)],...ahead]:ahead;
 const step=width<560?30:15,marks=Array.from({length:Math.floor(span/step)+1},(_,index)=>index*step).filter(index=>span-index>=step/2||index===0);
 const active=hover&&all[hover.index],future=hover!==undefined&&hover.index>=count;
 function move(event:PointerEvent<SVGSVGElement>){
  const box=event.currentTarget.getBoundingClientRect();
  const index=Math.round((event.clientX-box.left-left)/(right-left)*span);
  setHover({x:event.clientX,y:event.clientY,index:Math.max(0,Math.min(span,index))});
 }
 return <div ref={ref} className="chart">
  <svg width={width} height={height} role="img" onPointerMove={move} onPointerLeave={()=>setHover(undefined)}
   aria-label={`${name}: son ${count} günün satışı ve ${forecast.length} günlük tahmin, toplam ${precise(total)} ${lower(unit)}`}>
   <Grid ticks={scale.ticks} y={y} left={left} right={right} format={precise}/>
   <path d={line(points(forecast,count,deviation))+line(points(forecast,count,-deviation).reverse()).replace('M','L')+'Z'} className="band"/>
   <line x1={divider} x2={divider} y1={top} y2={bottom} className="base-line"/>
   {count>0&&<path d={line(points(past,0))} className="series"/>}
   <path d={line(joined)} className="series dashed"/>
   {count>0&&<text x={divider-8} y={top-8} textAnchor="end">Gerçekleşen satış</text>}
   <text x={divider+8} y={top-8} className="strong">Tahmin</text>
   {[...marks,span].map(index=><text key={index} x={x(index)} y={height-8} textAnchor={index===0?'start':index===span?'end':'middle'}>
    {formatDay(all[index].date)}
   </text>)}
   {hover&&<line x1={x(hover.index)} x2={x(hover.index)} y1={top} y2={bottom} className="cursor"/>}
  </svg>
  {active&&<Tip at={hover}>
   <strong>{formatDay(active.date)}</strong>
   <span>{future?'Tahmin':'Satış'} <strong>{precise(active.quantity)}</strong></span>
   {future&&<small>± {precise(deviation)} test sapması</small>}
  </Tip>}
 </div>;
}
