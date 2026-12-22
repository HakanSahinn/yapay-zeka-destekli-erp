import {useEffect,useRef,useState,type ReactNode} from 'react';
import {Link,useLocation,useNavigate} from 'react-router-dom';
import {
 CalendarCheck,
 ChartLine,
 CircleHelp,
 FileClock,
 History,
 LayoutDashboard,
 LogOut,
 Menu,
 Package,
 PackageCheck,
 Receipt,
 Search,
 ShoppingCart,
 Users,
 Wallet,
 type LucideIcon
} from 'lucide-react';
import {Input} from '@/components/ui/input';
import {Sheet,SheetContent,SheetDescription,SheetHeader,SheetTitle} from '@/components/ui/sheet';
import {Assistant} from './Assistant';
import {DashboardContent} from './Dashboard';
import {demoData,loadDashboard,type DashboardData} from './dashboard-data';
import {GlobalSearch} from './GlobalSearch';
import {Notifications} from './Notifications';
import type {Session} from './types';

type MenuItem={label:string;to:string;icon:LucideIcon;roles?:string[];preview?:boolean};
const menu:{title?:string;items:MenuItem[]}[]=[
 {items:[{label:'Genel bakış',to:'/',icon:LayoutDashboard,preview:true}]},
 {title:'Satış',items:[
  {label:'Faturalar',to:'/invoices',icon:Receipt},
  {label:'Cariler',to:'/accounts',icon:Users,preview:true}
 ]},
 {title:'Satın alma ve depo',items:[
  {label:'Siparişler',to:'/orders',icon:ShoppingCart},
  {label:'Mal kabul',to:'/orders/receipts',icon:PackageCheck},
  {label:'Stok',to:'/products',icon:Package,preview:true}
 ]},
 {title:'Finans',items:[
  {label:'Tahsilat ve ödeme',to:'/finance/cash',icon:Wallet},
  {label:'Açık faturalar',to:'/finance/invoices',icon:FileClock},
  {label:'Dönem kapanışı',to:'/finance/period',icon:CalendarCheck},
  {label:'İşlem geçmişi',to:'/finance/audit',icon:History,roles:['Admin']}
 ]},
 {title:'Planlama',items:[{label:'Talep tahmini',to:'/mrp',icon:ChartLine,roles:['Admin','Operator']}]}
];
const roleNames:Record<string,string>={Admin:'Yönetici',Operator:'Operatör',Viewer:'İzleyici'};

/** Ekstre ve ayrıntı sayfaları, açıldıkları listenin menüsünde işaretli kalır. */
function activeItem(path:string){
 const target=path.replace(/^\/statements/,'').replace(/^\/finance$/,'/finance/cash');
 return menu.flatMap(group=>group.items)
  .filter(item=>item.to==='/'?target==='/':target===item.to||target.startsWith(item.to+'/'))
  .sort((first,second)=>second.to.length-first.to.length)[0]?.to;
}

export function Brand(){
 return <div className="brand-row">
  <svg width="28" height="28" viewBox="0 0 28 28" fill="none" aria-hidden>
   <rect width="28" height="28" rx="6" className="logo-box"/>
   <path d="M9 21V8h6.2a4 4 0 0 1 0 8H9m6 0 3.2 3.4" className="logo-letter" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round"/>
   <circle cx="19.6" cy="20.6" r="1.9" className="logo-dot"/>
  </svg>
  Rota ERP
 </div>;
}

export function DashboardShell({children,session,logout,busy=false,preview=false}:{
 children?:ReactNode;session?:Session;logout?:()=>void;busy?:boolean;preview?:boolean;
}){
 const [search,setSearch]=useState(''),
  [menuOpen,setMenuOpen]=useState(false),
  [help,setHelp]=useState(false),
  [data,setData]=useState<DashboardData|undefined>(preview?demoData:undefined),
  [error,setError]=useState(''),
  [revision,setRevision]=useState(0);
 const {pathname}=useLocation(),navigate=useNavigate();
 const searchInput=useRef<HTMLInputElement>(null),menuButton=useRef<HTMLButtonElement>(null),navigation=useRef<HTMLElement>(null);
 const path=preview?pathname.replace(/^\/design(?=\/|$)/,'')||'/':pathname;
 const onDashboard=path==='/',active=activeItem(path);
 const canWrite=!preview&&!!session?.roles.some(role=>role==='Admin'||role==='Operator');
 const scope=session?session.tenantId+'/'+session.subject:'preview';
 const warnings:Record<string,number|undefined>={'/products':data?.criticalStock,'/orders':data?.overdueOrders};

 // Menüdeki uyarılar ve panel, her ekran geçişinde sunucudaki güncel duruma bakar.
 useEffect(()=>{
  if(preview)return;
  const controller=new AbortController();
  setError('');
  loadDashboard(controller.signal).then(next=>{if(!controller.signal.aborted)setData(next);}).catch(reason=>{
   if(!controller.signal.aborted)setError(reason instanceof Error?reason.message:'Veriler alınamadı.');
  });
  return()=>controller.abort();
 },[preview,revision,pathname]);
 useEffect(()=>{
  const refresh=()=>setRevision(value=>value+1);
  window.addEventListener('erp-data-changed',refresh);
  return ()=>window.removeEventListener('erp-data-changed',refresh);
 },[]);
 useEffect(()=>{window.scrollTo(0,0);setMenuOpen(false);},[pathname]);
 useEffect(()=>{
  if(!menuOpen)return;
  navigation.current?.querySelector('a')?.focus();
  function key(event:KeyboardEvent){
   if(event.key!=='Escape')return;
   setMenuOpen(false);
   menuButton.current?.focus();
  }
  window.addEventListener('keydown',key);
  return()=>window.removeEventListener('keydown',key);
 },[menuOpen]);
 useEffect(()=>{
  if(!preview)return;
  function key(event:KeyboardEvent){
   if((event.ctrlKey||event.metaKey)&&event.key==='k'){event.preventDefault();searchInput.current?.focus();}
  }
  window.addEventListener('keydown',key);
  return()=>window.removeEventListener('keydown',key);
 },[preview]);

 const visible=(item:MenuItem)=>preview?item.preview:!item.roles||item.roles.some(role=>session?.roles.includes(role));
 return <div className={menuOpen?'shell menu-open':'shell'}>
  <a href="#main-content" className="sr-only focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-[60] focus:rounded-md focus:bg-white focus:p-3">
   İçeriğe geç
  </a>
  <aside className="sidebar" id="menu">
   <Brand/>
   <nav aria-label="Ana menü" ref={navigation}>
    {menu.map(group=>{
     const items=group.items.filter(visible);
     return items.length>0&&<div key={group.title??'panel'}>
      {group.title&&<h2>{group.title}</h2>}
      {items.map(item=>{
       const count=warnings[item.to];
       return <Link key={item.to} to={preview?('/design'+item.to).replace(/\/$/,''):item.to} aria-current={active===item.to?'page':undefined}>
        <item.icon size={18} aria-hidden/>{item.label}
        {count?<>{' '}<span className="nav-count">{count} <span className="sr-only">uyarı</span></span></>:null}
       </Link>;
      })}
     </div>;
    })}
   </nav>
   <div className="user-row">
    <span className="initials" aria-hidden>{(session?.name??'Örnek').slice(0,2).toLocaleUpperCase('tr-TR')}</span>
    <span className="min-w-0 flex-1">
     <strong>{session?.name??'Örnek kullanıcı'}</strong>
     <small>{session?session.roles.map(role=>roleNames[role]??role).join(', '):'Önizleme'}</small>
    </span>
    {logout&&<button type="button" className="icon-button" disabled={busy} onClick={logout} aria-label="Çıkış" title="Çıkış">
     <LogOut size={18} aria-hidden/>
    </button>}
   </div>
  </aside>
  <div className="backdrop" onClick={()=>setMenuOpen(false)}/>
  <div className="min-w-0">
   <header className="topbar">
    <button ref={menuButton} type="button" className="icon-button menu-button" aria-label="Menüyü aç" aria-expanded={menuOpen}
     aria-controls="menu" onClick={()=>setMenuOpen(true)}>
     <Menu size={20} aria-hidden/>
    </button>
    {preview
     ?<div className="search-box">
      <Search size={18} aria-hidden/>
      <Input ref={searchInput} aria-label="Global arama" maxLength={200} value={search}
       placeholder={onDashboard?'Sipariş veya firma ara':'Sipariş ara, Enter ile görüntüle'}
       onKeyDown={event=>{if(event.key==='Enter'&&!onDashboard)navigate('/design');}}
       onChange={event=>setSearch(event.target.value)}/>
     </div>
     :<GlobalSearch/>}
    <div className="ml-auto flex shrink-0 items-center gap-1">
     <Assistant data={data} preview={preview}/>
     <Notifications key={scope} scope={scope} critical={data?.criticalStock} overdue={data?.overdueOrders} preview={preview}/>
     <button type="button" className="icon-button max-sm:hidden" aria-label="Yardım" title="Yardım" onClick={()=>setHelp(true)}>
      <CircleHelp size={20} aria-hidden/>
     </button>
    </div>
   </header>
   <main id="main-content" className="content">
    {preview&&<div className="mb-5 flex flex-wrap items-center justify-between gap-2 rounded-md bg-brand-soft px-4 py-3 text-brand-dark">
     <span>Tasarım önizlemesi · Tüm veriler örnektir. API ve veritabanı işlemi yapılmaz.</span>
     <a href="https://localhost:7043" className="text-link">Gerçek çalışma alanına giriş</a>
    </div>}
    {onDashboard
     ?<DashboardContent data={data} error={error} revision={revision} preview={preview} canWrite={canWrite}
      search={search} setSearch={setSearch} retry={()=>setRevision(value=>value+1)}/>
     :children}
   </main>
  </div>
  <Sheet open={help} onOpenChange={setHelp}>
   <SheetContent>
    <SheetHeader><SheetTitle>Yardım</SheetTitle><SheetDescription>Günlük işlerin nereden yapıldığı</SheetDescription></SheetHeader>
    <dl className="flex-1 space-y-4 overflow-y-auto p-5 [&_dt]:font-semibold [&_dd]:text-ink-2">
     <div><dt>Satış yapmak</dt><dd>Faturalar ekranında taslak oluşturun. Stok ve cari bakiye, fatura onaylanınca değişir.</dd></div>
     <div><dt>Mal almak</dt><dd>Siparişi onaylayın, mal gelince mal kabul kaydı açın, ardından bu kayıttan fatura taslağı oluşturun.</dd></div>
     <div><dt>Tahsilat ve ödeme girmek</dt><dd>Tahsilat ve ödeme ekranında belge açıp onaylayın, sonra ilgili faturayla eşleyin.</dd></div>
     <div><dt>Ne kadar sipariş edeceğini görmek</dt><dd>Talep tahmini ekranında ürün seçin. Öneri yalnızca bilgi verir, sipariş açmaz.</dd></div>
     <div><dt>Hatalı belgeyi düzeltmek</dt><dd>Onaylı belgeler silinmez. İptal ettiğinizde ters kayıt oluşur ve geçmiş korunur.</dd></div>
     <div><dt>Hızlı arama</dt><dd>Ctrl K ile ürün, cari veya belge arayabilirsiniz.</dd></div>
    </dl>
   </SheetContent>
  </Sheet>
 </div>;
}
