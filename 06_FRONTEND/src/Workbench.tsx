import type {ReactNode} from 'react';
import {ArrowLeft,ChevronLeft,ChevronRight,LoaderCircle,RefreshCw,Search} from 'lucide-react';
import {Link} from 'react-router-dom';
import {Button} from '@/components/ui/button';
import {Input} from '@/components/ui/input';
import {cn} from '@/lib/utils';

export const controlClass='h-10 max-w-full min-w-0 rounded-md border border-control bg-white pl-3 text-sm font-normal text-ink transition-colors hover:border-control-hover disabled:cursor-not-allowed disabled:opacity-60 max-sm:h-11';

export function ControlField({label,hint,children}:{label:string;hint?:string;children:ReactNode}){
 return <label className="flex min-w-0 flex-col gap-1.5 text-[13.5px] font-semibold">
  <span>{label}</span>{children}
  {hint&&<small className="text-[13px] font-normal text-ink-3">{hint}</small>}
 </label>;
}

export function SearchBox({label,placeholder,value,onChange}:{
 label:string;placeholder:string;value:string;onChange:(value:string)=>void;
}){
 return <div className="search-box">
  <Search size={18} aria-hidden/>
  <Input aria-label={label} placeholder={placeholder} value={value} maxLength={200} onChange={event=>onChange(event.target.value)}/>
 </div>;
}

export function Segmented<T extends string>({label,value,options,onChange}:{
 label:string;value:T;options:{value:T;label:string;count?:number}[];onChange:(value:T)=>void;
}){
 return <div className="segmented" role="group" aria-label={label}>
  {options.map(option=><button key={option.value} type="button" aria-pressed={option.value===value} onClick={()=>onChange(option.value)}>
   {option.label}{option.count!==undefined&&' '+option.count.toLocaleString('tr-TR')}
  </button>)}
 </div>;
}

export function WorkbenchTitle({title,description,children,back}:{title:string;description?:ReactNode;children?:ReactNode;back?:string}){
 return <div className="page-head">
  <div className="min-w-0">
   {back&&<Link to={back} className="back-link"><ArrowLeft size={16} aria-hidden/>Listeye dön</Link>}
   <h1>{title}</h1>
   {description&&<p>{description}</p>}
  </div>
  {children&&<div className="actions">{children}</div>}
 </div>;
}

/** Yan yana okunan özet rakamlar; her biri bir başlık, bir değer ve bir açıklamadır. */
export function Figures({items,className}:{items:{label:string;value:string;note?:ReactNode}[];className?:string}){
 return <dl className={cn('figures',items.length===3&&'three',className)}>
  {items.map(item=><div key={item.label}><dt>{item.label}</dt><dd>{item.value}</dd>{item.note&&<dd>{item.note}</dd>}</div>)}
 </dl>;
}

export function WorkbenchNotice({message,error=false,retry}:{message:string;error?:boolean;retry?:()=>void}){
 return <div
  role={error?'alert':'status'}
  className={cn(
   'my-4 flex flex-wrap items-center justify-between gap-3 rounded-md px-4 py-3 first:mt-0',
   error?'bg-bad-soft text-bad':'bg-brand-soft text-brand-dark'
  )}>
  <span className="min-w-0">{message}</span>
  {retry&&<Button type="button" variant="outline" size="sm" onClick={retry}><RefreshCw/>Tekrar dene</Button>}
 </div>;
}

export function LoadingRows({text='Veriler yükleniyor…'}:{text?:string}){
 return <div role="status" className="flex items-center justify-center gap-2.5 px-5 py-14 text-ink-3">
  <LoaderCircle size={18} className="animate-spin" aria-hidden/>{text}
 </div>;
}

export function EmptyRows({title='Bu filtrelerle eşleşen kayıt yok.',text='Aramanızı veya filtrelerinizi değiştirerek tekrar deneyin.',clear}:{
 title?:string;text?:string;clear?:()=>void;
}){
 return <div className="flex flex-col items-center gap-1 px-5 py-12 text-center">
  <h3 className="font-semibold">{title}</h3>
  <p className="text-[13px] text-ink-3">{text}</p>
  {clear&&<Button type="button" variant="outline" size="sm" className="mt-3" onClick={clear}>Filtreleri temizle</Button>}
 </div>;
}

export function WorkbenchPager({page,size,total,set,setSize}:{
 page:number;size:number;total:number;set:(page:number)=>void;setSize?:(size:number)=>void;
}){
 const pages=Math.max(1,Math.ceil(total/size));
 return <div className="table-foot">
  <span>{total===0?'0':`${(page-1)*size+1}–${Math.min(page*size,total)}`} / {total.toLocaleString('tr-TR')} kayıt</span>
  <div className="flex items-center gap-2.5">
   {setSize&&<select aria-label="Sayfa boyutu" className={controlClass+' h-[34px] text-[13.5px]'} value={size}
    onChange={event=>setSize(Number(event.target.value))}>
    {[15,25,50].map(count=><option key={count} value={count}>{count} kayıt</option>)}
   </select>}
   <span className="whitespace-nowrap">Sayfa {page} / {pages}</span>
   <Button type="button" aria-label="Önceki" title="Önceki sayfa" variant="outline" size="icon-sm" disabled={page<=1} onClick={()=>set(page-1)}>
    <ChevronLeft/>
   </Button>
   <Button type="button" aria-label="Sonraki" title="Sonraki sayfa" variant="outline" size="icon-sm" disabled={page>=pages} onClick={()=>set(page+1)}>
    <ChevronRight/>
   </Button>
  </div>
 </div>;
}

export function LedgerNote({children}:{children:ReactNode}){
 return <p className="mt-4 max-w-[90ch] text-[13px] text-ink-3">{children}</p>;
}
