import {beforeEach,expect,it,vi} from 'vitest';
import {render,screen,within,waitFor} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter} from 'react-router-dom';
import {DashboardShell} from './Shell';
import {csvCell,loadDashboard,orderStatus} from './dashboard-data';
import {setTokenProvider} from './api';
import type {Schemas} from './services';

const totals={completed:48,pending:29,critical:9,cancelled:6};
const dashboard=(change:object={})=>({
 monthlyRevenue:120000,activeOrders:107,criticalStock:2,overdueOrders:4,orderCounts:totals,
 monthlySales:Array.from({length:12},(_,index)=>({month:`2026-${String(index+1).padStart(2,'0')}-01`,total:1000*(index+1)})),
 overdueReceivables:{count:3,total:45000},overduePayables:{count:0,total:0},
 orders:{totalCount:132,items:[],page:1,pageSize:6},...change
});
const overview={receivables:310000,payables:125000,draftInvoiceCount:5};
const outlook={totalCount:2,page:1,pageSize:6,items:[
 {id:'p1',code:'STK-1',name:'A4 kâğıt',unit:'PAKET',criticalStock:40,currentStock:100,averageDailySales:18,dailyStock:Array(30).fill(100)},
 {id:'p2',code:'STK-2',name:'Toner',unit:'ADET',criticalStock:5,currentStock:60,averageDailySales:2,dailyStock:Array(30).fill(60)}
]};
/** Her adres kendi yanıtını verir; panel isteği yola göre değiştirilebilir. */
function serve(answer:(path:string)=>object=()=>dashboard()){
 const paths:string[]=[];
 vi.stubGlobal('fetch',vi.fn(async(path:string)=>{
  paths.push(path);
  return Response.json(path.startsWith('/api/overview')?overview:path.startsWith('/api/products')?outlook
   :path.includes('/assistant/status')?{enabled:false}:answer(path));
 }));
 return paths;
}
const session=(role='Viewer')=>({subject:'s',name:'Test Kişisi',tenantId:'t',roles:[role]});
const live=(role?:string,path='/')=>render(<MemoryRouter initialEntries={[path]}>
 <DashboardShell session={session(role)}><p>Alt ekran</p></DashboardShell>
</MemoryRouter>);

beforeEach(()=>{setTokenProvider(()=>'test-memory-token');vi.stubGlobal('fetch',vi.fn());});
const mount=()=>render(<MemoryRouter initialEntries={['/design']}><DashboardShell preview/></MemoryRouter>);
const table=()=>screen.getByRole('table',{name:'Satın alma siparişleri'});
it('önizleme API çağırmaz ve verilerin örnek olduğunu söyler',()=>{
 mount();
 expect(fetch).not.toHaveBeenCalled();
 expect(screen.getByText(/Tüm veriler örnektir/)).toBeVisible();
 expect(screen.getByRole('heading',{name:'Genel bakış'})).toBeVisible();
 expect(within(table()).getAllByRole('row')).toHaveLength(7);
 expect(screen.queryByRole('link',{name:'Yeni fatura'})).not.toBeInTheDocument();
});
it('search and status share one data set and reset the page',async()=>{
 mount();
 await userEvent.click(screen.getByRole('button',{name:'Sonraki'}));
 expect(screen.getByRole('button',{name:'Önceki'})).toBeEnabled();
 await userEvent.type(screen.getByRole('textbox',{name:'Siparişlerde ara'}),'Nova');
 expect(screen.getByRole('button',{name:'Önceki'})).toBeDisabled();
 expect(within(table()).getAllByRole('row')).toHaveLength(3);
 await userEvent.click(screen.getByRole('button',{name:/^Gecikti/}));
 expect(within(table()).getAllByRole('row')).toHaveLength(2);
 expect(within(table()).getByText('Sensör ve kontrol')).toBeVisible();
});
it('global search mirrors the table search and empty filters can be cleared',async()=>{
 mount();
 await userEvent.type(screen.getByRole('textbox',{name:'Global arama'}),'bulunmayan kayıt');
 expect(screen.getByRole('textbox',{name:'Siparişlerde ara'})).toHaveValue('bulunmayan kayıt');
 expect(screen.getByText('Eşleşen sipariş bulunamadı')).toBeVisible();
 await userEvent.click(screen.getByRole('button',{name:'Filtreleri temizle'}));
 expect(within(table()).getAllByRole('row')).toHaveLength(7);
});
it('son sayfada kalan siparişler görünür ve ileri düğmesi kapanır',async()=>{
 mount();
 expect(screen.getByRole('button',{name:'Önceki'})).toBeDisabled();
 await userEvent.click(screen.getByRole('button',{name:'Sonraki'}));
 await userEvent.click(screen.getByRole('button',{name:'Sonraki'}));
 expect(within(table()).getAllByRole('row')).toHaveLength(5);
 expect(screen.getByRole('button',{name:'Sonraki'})).toBeDisabled();
});
it('dar ekranda menü düğmeyle açılır, Escape ile kapanır ve odak düğmeye döner',async()=>{
 mount();
 const trigger=screen.getByRole('button',{name:'Menüyü aç'});
 expect(trigger).toHaveAttribute('aria-expanded','false');
 await userEvent.click(trigger);
 expect(trigger).toHaveAttribute('aria-expanded','true');
 expect(within(screen.getByRole('navigation',{name:'Ana menü'})).getByRole('link',{name:'Genel bakış'})).toHaveFocus();
 await userEvent.keyboard('{Escape}');
 expect(trigger).toHaveAttribute('aria-expanded','false');
 expect(trigger).toHaveFocus();
});
it('menü role göre kısalır ve açık ekranı işaretler',async()=>{
 serve();
 const viewer=live('Viewer','/orders/receipts/42');
 const menu=screen.getByRole('navigation',{name:'Ana menü'});
 expect(within(menu).getByRole('link',{name:'Mal kabul'})).toHaveAttribute('aria-current','page');
 expect(within(menu).getAllByRole('link').filter(link=>link.hasAttribute('aria-current'))).toHaveLength(1);
 expect(within(menu).queryByRole('link',{name:'Talep tahmini'})).not.toBeInTheDocument();
 expect(within(menu).queryByRole('link',{name:'İşlem geçmişi'})).not.toBeInTheDocument();
 expect(await within(menu).findByRole('link',{name:'Stok 2 uyarı'})).toHaveAttribute('href','/products');
 expect(within(menu).getByRole('link',{name:'Siparişler 4 uyarı'})).toHaveAttribute('href','/orders');
 viewer.unmount();
 live('Admin','/statements/accounts/c1');
 expect(screen.getByRole('link',{name:'Cariler'})).toHaveAttribute('aria-current','page');
 expect(screen.getByRole('link',{name:'İşlem geçmişi'})).toBeInTheDocument();
 expect(screen.getByRole('link',{name:'Talep tahmini'})).toBeInTheDocument();
});
it('assistant quick analysis and messages use example data and Escape restores focus',async()=>{
 mount();
 const trigger=screen.getByRole('button',{name:'AI Asistan'});
 await userEvent.click(trigger);
 const dialog=screen.getByRole('dialog');
 expect(within(dialog).getByText(/Sohbet modeli bağlı değil/)).toBeVisible();
 await userEvent.click(within(dialog).getByRole('button',{name:'Stok risklerini değerlendir'}));
 expect(within(dialog).getByRole('log')).toHaveTextContent('3 ürün kritik stok seviyesinde');
 await userEvent.type(screen.getByRole('textbox',{name:'Asistana mesaj'}),'Ciro nedir?');
 await userEvent.click(screen.getByRole('button',{name:'Mesaj gönder'}));
 expect(screen.getByRole('log')).toHaveTextContent('kâr veya nakit akışı değildir');
 await userEvent.keyboard('{Escape}');
 await waitFor(()=>expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
 expect(trigger).toHaveFocus();
 expect(fetch).not.toHaveBeenCalled();
});
it('order detail is read only and closes with Escape',async()=>{
 mount();
 await userEvent.click(screen.getByRole('button',{name:'SIP-2026-1842 detayları'}));
 expect(screen.getByRole('dialog')).toHaveTextContent('Atlas Endüstri A.Ş.');
 expect(screen.getByRole('dialog')).toHaveTextContent('Örnek kayıt');
 expect(screen.queryByRole('link',{name:'Siparişi aç'})).not.toBeInTheDocument();
 await userEvent.keyboard('{Escape}');
 await waitFor(()=>expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
});
it('live dashboard reports API failure without falling back to example values',async()=>{
 vi.stubGlobal('fetch',vi.fn(async()=>new Response(JSON.stringify({detail:'Servis kapalı'}),{status:503})));
 live();
 expect(await screen.findByRole('alert')).toHaveTextContent('Servis kapalı');
 expect(screen.queryByText('₺1.248.560')).not.toBeInTheDocument();
 expect(screen.getByRole('button',{name:'Tekrar dene'})).toBeEnabled();
});
it('canlı toplamlar sunucudan gelir, sayfadaki satır sayısından hesaplanmaz',async()=>{
 serve();
 const result=await loadDashboard(new AbortController().signal);
 expect(result).toMatchObject({revenue:120000,activeOrders:107,criticalStock:2,overdueOrders:4,total:132});
 expect(fetch).toHaveBeenCalledWith('/api/dashboard',expect.anything());
});
it('rakam şeridi ciro, açık alacak, açık borç ve kritik stoku gecikenlerle gösterir',async()=>{
 serve();
 const {container}=live();
 await screen.findByText('₺310.000');
 const figures=container.querySelector('.figures')!;
 expect(figures).toHaveTextContent('₺120.000');
 expect(figures).toHaveTextContent('Açık alacak₺310.000₺45.000 vadesi geçti');
 expect(figures).toHaveTextContent('Açık borç₺125.000Vadesi geçen yok');
 expect(figures).toHaveTextContent('Kritik stok2 ürün');
});
it('yapılacaklar yalnızca bekleyen işleri listeler ve ilgili ekrana götürür',async()=>{
 serve();
 live();
 const todo=await screen.findByRole('region',{name:'Bugün yapılacaklar'});
 await within(todo).findByRole('link',{name:/5 fatura taslağı/});
 expect(within(todo).getByRole('link',{name:/4 siparişin teslim tarihi geçti/})).toHaveAttribute('href','/orders?overdue=1');
 expect(within(todo).getByRole('link',{name:/5 fatura taslağı/})).toHaveAttribute('href','/invoices?status=1');
 expect(within(todo).getByRole('link',{name:/3 alacağın vadesi geçti/})).toHaveAttribute('href','/finance/invoices?overdue=1&type=1');
 expect(within(todo).getByRole('link',{name:/2 ürün kritik stokta/})).toHaveAttribute('href','/products?critical=1');
 expect(within(todo).getByRole('link',{name:/3 alacağın vadesi geçti/})).toHaveTextContent('₺45.000');
 expect(within(todo).queryByText(/borcun vadesi/)).not.toBeInTheDocument();
});
it('stok bitiş listesi önce bitecek ürünle açılır ve seçilen ürünün grafiğine geçer',async()=>{
 const paths=serve();
 live();
 expect(await screen.findByRole('heading',{name:'A4 kâğıt: stok ne zaman biter?'})).toBeVisible();
 expect(paths).toContain('/api/products?pageSize=6&sort=coverage&outlook=true');
 const choice=screen.getByRole('button',{name:/Toner/});
 expect(choice).toHaveTextContent('30 gün');
 await userEvent.click(choice);
 expect(choice).toHaveAttribute('aria-pressed','true');
 expect(screen.getByRole('heading',{name:'Toner: stok ne zaman biter?'})).toBeVisible();
});
it('yazma yetkisi olan kullanıcı panelden yeni fatura ve sipariş açar, izleyici açamaz',async()=>{
 serve();
 const viewer=live('Viewer');
 await screen.findByText('₺310.000');
 expect(screen.queryByRole('link',{name:'Yeni fatura'})).not.toBeInTheDocument();
 viewer.unmount();
 live('Operator');
 expect(screen.getByRole('link',{name:'Yeni fatura'})).toHaveAttribute('href','/invoices?new=1');
 expect(screen.getByRole('link',{name:'Yeni sipariş'})).toHaveAttribute('href','/orders?new=1');
});
it('başka ekrandan panele dönünce rakamlar yenilenir',async()=>{
 let revenue=120000;
 serve(()=>dashboard({monthlyRevenue:revenue}));
 live();
 await screen.findByText('₺120.000');
 await userEvent.click(screen.getByRole('link',{name:'Faturalar'}));
 expect(screen.getByText('Alt ekran')).toBeVisible();
 revenue=175000;
 await userEvent.click(screen.getByRole('link',{name:'Genel bakış'}));
 expect(await screen.findByText('₺175.000')).toBeVisible();
});
it('assistant uses the tenant-wide order summary even while the dashboard is filtered', async()=>{
 serve(path=>dashboard({orders:{totalCount:path.includes('status=critical')?9:92,items:[],page:1,pageSize:6}}));
 live();
 await screen.findByText(/ 92 kayıt/);
 await userEvent.click(screen.getByRole('button',{name:/^Gecikti/}));
 await screen.findByText(/ 9 kayıt/);
 await userEvent.click(screen.getByRole('button',{name:'AI Asistan'}));
 await userEvent.click(screen.getByRole('button',{name:'Sipariş durumunu özetle'}));
 expect(screen.getByRole('log')).toHaveTextContent('48 tamamlandı, 29 beklemede, 9 gecikmiş ve 6 iptal edildi');
});
it('live searching and sorting send a paged query to the server',async()=>{
 const paths=serve();
 live();
 await screen.findByText(/ 132 kayıt/);
 await userEvent.type(screen.getByRole('textbox',{name:'Siparişlerde ara'}),'Atlas');
 await userEvent.selectOptions(screen.getByRole('combobox',{name:'Sipariş sıralaması'}),'amount');
 await waitFor(()=>expect(paths.at(-1)).toMatch(/page=1&pageSize=6&search=Atlas&sort=amount/));
});
it.each([
 [1,0,'Beklemede'],
 [2,0,'Tamamlandı'],
 [2,4,'Gecikti'],
 [3,4,'İptal']
])('order state %i remaining %i maps to %s', (status,remainingQuantity,expected)=>{
 expect(orderStatus({status,expectedAt:'2020-01-01',items:[{remainingQuantity}]} as Schemas['OrderView'])).toBe(expected);
});


it('CSV hücresi formül başlatan karakteri silmeden etkisizleştirir',()=>{
 expect(csvCell('-5 derece depo')).toBe('"\'-5 derece depo"');
 expect(csvCell('=1+1')).toBe('"\'=1+1"');
 expect(csvCell('Atlas "A.Ş."')).toBe('"Atlas ""A.Ş."""');
 expect(csvCell(1250.5)).toBe('"1250.5"');
});
