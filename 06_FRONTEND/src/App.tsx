import {useEffect,useState} from 'react';
import {Routes,Route,useNavigate,Link} from 'react-router-dom';
import {ShieldCheck} from 'lucide-react';
import type {User} from 'oidc-client-ts';
import {Button} from '@/components/ui/button';
import {auth,renewAccessToken} from './auth';
import {businessDay} from './business-day';
import {StockRunout} from './Charts';
import {Brand,DashboardShell} from './Shell';
import {setTokenProvider} from './api';
import {erp} from './services';
import {Masters} from './Masters';
import {Invoices} from './Invoices';
import {Finance} from './Finance';
import {ProcurementDetail, ProcurementList} from './Procurement';
import {StatementPage} from './Statements';
import {MrpPage} from './MrpWorkbench';
import type {Session} from './types';
import {WorkbenchNotice,WorkbenchTitle} from './Workbench';
/** Giriş ekranındaki grafik; gerçek kayıt değildir ve ekranda böyle belirtilir. */
const sample={
 name:'Örnek ürün',unit:'ADET',stock:38,limit:25,average:3.4,
 history:[96,93,90,85,81,78,74,71,66,62,59,55,115,111,107,104,99,95,92,88,84,79,75,70,66,60,55,49,44,38]
};
let bootstrap:Promise<User|null>|undefined;
function startSession(){
 return bootstrap??=(async()=>{
  const manager=await auth();
  if(location.pathname==='/auth/callback'){try{return await manager.signinRedirectCallback();}finally{history.replaceState({},'', '/');}}
  return manager.getUser();
 })();
}
export function App(){
 const navigate=useNavigate();
 const [session,setSession]=useState<Session>(),
  [loading,setLoading]=useState(true),
  [error,setError]=useState(''),
  [busy,setBusy]=useState(false);
 useEffect(()=>{
  let mounted=true;
  startSession().then(async user=>{
   if(!user||user.expired)return;
   const manager=await auth();
   let current=user;
   manager.events.addUserLoaded(next=>{current=next;});
   setTokenProvider(()=>current.expired?undefined:current.access_token,renewAccessToken);
   const me=await erp.getSession();
   if(mounted){setSession(me);navigate('/',{replace:true});}
  }).catch(()=>{
   if(mounted)setError('Giriş tamamlanamadı. Tekrar giriş yapın.');
  }).finally(()=>{
   if(mounted)setLoading(false);
  });
  const expired=()=>{setTokenProvider(()=>undefined);setSession(undefined);setError('Oturumunuz sona erdi. Yeniden giriş yapın.');};
  window.addEventListener('erp-expired',expired);
  return()=>{mounted=false;window.removeEventListener('erp-expired',expired);};
 },[]);
 async function login(){
  setBusy(true);
  setError('');
  try{await (await auth()).signinRedirect();}catch{setError('Giriş sayfasına ulaşılamadı. Biraz sonra yeniden deneyin.');setBusy(false);}
 }
 async function logout(){
  setBusy(true);
  try{
   const manager=await auth();
   const u=await manager.getUser();
   setTokenProvider(()=>undefined);
   setSession(undefined);
   await manager.removeUser();
   await manager.signoutRedirect({id_token_hint:u?.id_token});
  }catch{setError('Yerel oturum kapatıldı. Kimlik sağlayıcısındaki oturumunuzu ayrıca kontrol edin.');setBusy(false);}
 }
 if(loading)return <div className="grid min-h-dvh place-items-center text-ink-3" role="status">Rota ERP yükleniyor…</div>;
 if(!session)return <div className="login">
  <section className="login-story">
   <Brand/>
   <div>
    <h1>Stok bitmeden önce haberiniz olur.</h1>
    <p>Satış, satın alma, depo ve cari hesaplar tek yerde. Talep tahmini, hangi ürünün ne zaman tükeneceğini gösterir.</p>
   </div>
   <figure>
    <StockRunout {...sample} today={businessDay()} height={220}/>
    <figcaption>Örnek veri: bir ürünün son 30 günlük stoğu ve ortalama satışla beklenen bitiş günü.</figcaption>
   </figure>
  </section>
  <section className="login-form"><div>
   <div>
    <h2>Hesabınıza giriş yapın</h2>
    <p className="mt-1.5 text-ink-3">Kurumunuzun giriş sayfasına yönlendirilirsiniz.</p>
   </div>
   {error&&<WorkbenchNotice message={error} error/>}
   <Button className="h-[46px] w-full text-[15px]" disabled={busy} onClick={()=>void login()}>{busy?'Yönlendiriliyor…':'Güvenli giriş'}</Button>
   <p className="note">
    <ShieldCheck size={18} className="shrink-0" aria-hidden/>
    Şifreniz bu uygulamada saklanmaz. Oturum süresi dolduğunda yeniden giriş yapmanız istenir.
   </p>
  </div></section>
 </div>;
 const canWrite=session.roles.some(x=>x==='Admin'||x==='Operator');
 return <DashboardShell session={session} logout={()=>void logout()} busy={busy}><Routes>
  <Route path="/products" element={<Masters key="products" kind="products" canWrite={canWrite}/>}/>
  <Route path="/accounts" element={<Masters key="accounts" kind="accounts" canWrite={canWrite}/>}/>
  <Route path="/invoices" element={<Invoices canWrite={canWrite}/>}/>
  <Route path="/statements/:kind/:id" element={<StatementPage/>}/>
  <Route path="/mrp" element={<MrpPage canWrite={canWrite}/>}/>
  <Route path="/finance/:section?" element={<Finance canWrite={canWrite} admin={session.roles.includes('Admin')} me={session.subject}/>}/>
  <Route path="/orders" element={<ProcurementList key="orders" kind="orders" canWrite={canWrite}/>}/>
  <Route path="/orders/:id" element={<ProcurementDetail kind="orders" canWrite={canWrite}/>}/>
  <Route path="/orders/receipts" element={<ProcurementList key="receipts" kind="receipts" canWrite={canWrite}/>}/>
  <Route path="/orders/receipts/:id" element={<ProcurementDetail kind="receipts" canWrite={canWrite}/>}/>
  <Route path="*" element={<WorkbenchTitle title="Sayfa bulunamadı" description="Adres değişmiş veya yanlış yazılmış olabilir.">
   <Button asChild variant="outline"><Link to="/">Genel bakışa dön</Link></Button>
  </WorkbenchTitle>}/>
 </Routes></DashboardShell>;
}
