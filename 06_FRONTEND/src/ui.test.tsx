import {beforeEach,describe,it,expect,vi} from 'vitest';
import {render,screen,waitFor,fireEvent,within} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter} from 'react-router-dom';
import {api,ApiError,setTokenProvider,query,range} from './api';
import {Masters} from './Masters';
import {InvoiceEditor,Invoices} from './Invoices';
import {MrpPage} from './MrpWorkbench';
import {WorkbenchPager} from './Workbench';
const card={id:'p1',code:'P-001',name:'Demo ürün',unit:'ADET',criticalStock:10,currentStock:5,rowVersion:'AQEBAQEBAQE='};
const invoice={
 id:'i1',
 number:'TEST',
 idempotencyKey:'KEY',
 accountId:'a1',
 type:2 as const,
 status:1,
 invoiceDate:'2026-11-20T00:00:00Z',
 grandTotal:12,
 netTotal:10,
 taxTotal:2,
 rowVersion:'AQEBAQEBAQE=',
 items:[{productId:'p1',quantity:1,unitPrice:10,taxRate:20,totalAmount:12}]
};
let calls:{url:string;options:RequestInit}[]=[];
const response=(data:unknown,status=200)=>new Response(JSON.stringify(data),{status,headers:{'Content-Type':'application/json'}});
beforeEach(()=>{
 calls=[];
 setTokenProvider(()=>'memory-token');
 vi.stubGlobal(
  'fetch',
  vi.fn(async(input:string,options:RequestInit={})=>{
   calls.push({url:input,options});
   if(input.includes('/products/p1'))return response(card);
   if(input.includes('/accounts/a1'))return response({...card,id:'a1',code:'A-001',name:'Demo cari'});
   if(input.includes('/mrp/'))
    return response({
     generatedAt:new Date().toISOString(),
     planningDate:'2026-11-20',
     suggestions:[{
      productId:'p1',
      code:'P-001',
      leadTimeDays:30,
      currentStock:5,
      safetyStock:10,
      confirmedIncomingQuantity:0,
      predictedDemand:20,
      suggestedPurchaseQuantity:25,
      selectedModel:'xgboost',
      selectedModelTestMae:8,
      baselineTestMae:5,
      selectedModelTestRmse:9,
      baselineTestRmse:6,
      selectedModelTestMapePercent:12.5,
      baselineTestMapePercent:null,
      modelUnderperformsBaseline:true,
      recentSales:[{date:'2026-11-18',quantity:1},{date:'2026-11-19',quantity:2}],
      dailyForecast:[{date:'2026-11-20',quantity:.5},{date:'2026-11-21',quantity:.5}]
     }],
     skipped:[]
    });
   if(input==='/api/overview')
    return response({
     productCount:3,
     accountCount:2,
     criticalProductCount:1,
     draftInvoiceCount:2,
     postedInvoiceCount:3,
     cancelledInvoiceCount:1,
     postedSalesTotal:100,
     postedPurchasesTotal:50,
     receivables:30,
     payables:20
    });
   if(input.startsWith('/api/invoices')&&options.method)return response(invoice);
   return response({
    items:[input.includes('/accounts')?{...card,id:'a1',name:'Demo cari',code:'A-001'}:card],
    page:1,
    pageSize:15,
    totalCount:1
   });
  })
 );
});
const mount=(element:React.ReactNode)=>render(<MemoryRouter>{element}</MemoryRouter>);
describe('API ve kullanıcı akışları',()=>{
 it('Bearer token ekler ve cookie göndermez',async()=>{
  await api('/products');
  expect(calls[0].options.credentials).toBe('omit');
  expect(new Headers(calls[0].options.headers).get('Authorization')).toBe('Bearer memory-token');
 });
 it('oturum yokken istek göndermez',async()=>{
  setTokenProvider(()=>undefined);
  await expect(api('/products')).rejects.toMatchObject({status:401});
  expect(calls).toHaveLength(0);
 });
 it.each([400,401,403,409,503])('%i hatasını sessiz başarıya çevirmeden gösterir',async status=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({detail:'Sunucu açıklaması'},status)));
  await expect(api('/products')).rejects.toBeInstanceOf(ApiError);
  await expect(api('/products')).rejects.toThrow('Sunucu açıklaması');
 });
 it('401 yanıtı uygulamaya oturum sonunu bildirir',async()=>{
  const listener=vi.fn();
  window.addEventListener('erp-expired',listener);
  try{
   vi.stubGlobal('fetch',vi.fn(async()=>response({},401)));
   await expect(api('/session')).rejects.toMatchObject({status:401});
   expect(listener).toHaveBeenCalledOnce();
  }finally{window.removeEventListener('erp-expired',listener);}
 });
 it('filtre özel karakterlerini kodlar ve boş filtreyi çıkarır',()=>{
  expect(query({search:'% &',page:2,empty:''})).toBe('?search=%25+%26&page=2');
 });
 it('tarih sınırlarını ISO offset ile gönderir',()=>{
  const r=range('2026-11-20','2026-11-21');
  expect(Date.parse(r.to)-Date.parse(r.from)).toBe(86400000);
  expect(r.from).toMatch(/Z$/);
 });
 it('Viewer ürünleri görür; yazma düğmeleri yoktur',async()=>{
  mount(<Masters kind="products" canWrite={false}/>);
  await screen.findByText('P-001');
  expect(screen.queryByText('Yeni ürün')).not.toBeInTheDocument();
  expect(screen.queryByRole('button',{name:'Düzenle'})).not.toBeInTheDocument();
  expect(screen.getByRole('link',{name:'Ekstre'})).toHaveAttribute('href','/statements/products/p1');
 });
 it('ürün araması ve kritik filtre API sorgusuna gider',async()=>{
  mount(<Masters kind="products" canWrite/>);
  await screen.findByText('P-001');
  await userEvent.type(screen.getByLabelText('Ara'),'DEMO');
  await userEvent.click(screen.getByRole('button',{name:/^Kritik/}));
  await waitFor(()=>expect(calls.some(c=>c.url.includes('search=DEMO')&&c.url.includes('criticalOnly=true'))).toBe(true));
 });
 it('yeni ürün formunda stok alanı sunulmaz',async()=>{
  mount(<Masters kind="products" canWrite/>);
  await userEvent.click(screen.getByRole('button',{name:'Yeni ürün'}));
  expect(screen.getByRole('dialog')).toBeVisible();
  expect(screen.getByLabelText(/^Emniyet stoğu/)).toBeVisible();
  expect(screen.queryByLabelText('Mevcut stok')).not.toBeInTheDocument();
 });
 it('hata ve tekrar dene durumu gösterir',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({},503)));
  mount(<Masters kind="products" canWrite={false}/>);
  expect(await screen.findByRole('alert')).toHaveTextContent('yanıt veremiyor');
  expect(screen.getByRole('button',{name:'Tekrar dene'})).toBeEnabled();
 });
 it('boş liste açıklanır',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({items:[],totalCount:0,page:1,pageSize:15})));
  mount(<Masters kind="accounts" canWrite={false}/>);
  expect(await screen.findByText('Bu filtrelerle eşleşen kayıt yok.')).toBeVisible();
 });
 it('sayfa kontrolleri ilk ve son sayfada sınırlandırılır',()=>{
  const set=vi.fn();
  mount(<WorkbenchPager page={1} size={15} total={1} set={set}/>);
  expect(screen.getByRole('button',{name:'Önceki'})).toBeDisabled();
  expect(screen.getByRole('button',{name:'Sonraki'})).toBeDisabled();
 });
 it('Viewer fatura oluşturma düğmesini göremez',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({items:[invoice],page:1,pageSize:15,totalCount:1})));
  mount(<Invoices canWrite={false}/>);
  await screen.findByText('TEST');
  expect(screen.queryByText('Yeni fatura')).not.toBeInTheDocument();
 });
 it('taslak değişimi version ve oluşturma anahtarını korur',async()=>{
  const saved=vi.fn();
  mount(<InvoiceEditor value={invoice} close={()=>{}} saved={saved}/>);
  await screen.findByRole('option',{name:/P-001/});
  await screen.findByText(/A-001/);
  fireEvent.submit(screen.getByRole('button',{name:'Taslağı kaydet'}).closest('form')!);
  await waitFor(()=>expect(saved).toHaveBeenCalledWith('i1'));
  const call=calls.find(c=>c.options.method==='PUT')!;
  const body=JSON.parse(call.options.body as string);
  expect(call.url).toBe('/api/invoices/i1');
  expect(body.rowVersion).toBe(invoice.rowVersion);
  expect(body.value.idempotencyKey).toBe('KEY');
  expect(body.value).not.toHaveProperty('currentStock');
 });
 it('fatura kaydı beklerken tekrar gönderme engellenir',async()=>{
  const fetch=globalThis.fetch;
  vi.stubGlobal(
   'fetch',
   vi.fn((url:string,options:RequestInit)=>options?.method&&options.method!=='GET'?new Promise(()=>{}):fetch(url,options))
  );
  mount(<InvoiceEditor value={invoice} close={()=>{}} saved={()=>{}}/>);
  const button=screen.getByRole('button',{name:'Taslağı kaydet'});
  const form=button.closest('form')!;
  fireEvent.submit(form);
  fireEvent.submit(form);
  await waitFor(()=>expect(screen.getByRole('button',{name:'Kaydediliyor…'})).toBeDisabled());
  expect((globalThis.fetch as ReturnType<typeof vi.fn>).mock.calls.filter(c=>c[1]?.method&&c[1].method!=='GET')).toHaveLength(1);
 });
 it('Viewer doğrudan MRP rotasında da işlem yapamaz',()=>{
  mount(<MrpPage canWrite={false}/>);
  expect(screen.getByText('Bu ekran Admin ve Operator rollerine açıktır.')).toBeVisible();
  expect(screen.queryByText('İkmal önerisini hesapla')).not.toBeInTheDocument();
 });
 it('MRP teyitli girişi gönderir ve zayıf model uyarısını korur',async()=>{
  mount(<MrpPage canWrite/>);
  await screen.findByRole('option',{name:/P-001/});
  await userEvent.selectOptions(screen.getByLabelText('Ürün'),'p1');
  await userEvent.selectOptions(screen.getByLabelText('Beklenen giriş kaynağı'),'manual');
  await userEvent.clear(screen.getByLabelText('Dönem içinde teyitli giriş miktarı'));
  await userEvent.type(screen.getByLabelText('Dönem içinde teyitli giriş miktarı'),'12');
  await userEvent.click(screen.getByRole('button',{name:'İkmal önerisini hesapla'}));
  expect(await screen.findByText(/referanstan daha yüksek hata/)).toBeVisible();
  const cells=(name:RegExp)=>within(screen.getByRole('row',{name})).getAllByRole('cell').map(cell=>cell.textContent);
  expect(cells(/^XGBoost/)).toEqual(['XGBoost','8','9','%12,5','Seçilen']);
  expect(cells(/^Haftalık referans/)).toEqual(['Haftalık referans','5','6','—','']);
  expect(screen.getByRole('img',{name:/Demo ürün: son 2 günün satışı ve 2 günlük tahmin/})).toBeVisible();
  const call=calls.find(c=>c.url.includes('/mrp/')&&c.options.method)!;
  expect(JSON.parse(call.options.body as string).items[0].confirmedIncomingQuantity).toBe(12);
 });
});

describe('kısayol bağlantıları',()=>{
 const open=(canWrite:boolean)=>render(<MemoryRouter initialEntries={['/invoices?new=1']}><Invoices canWrite={canWrite}/></MemoryRouter>);
 it('panodaki yeni fatura bağlantısı boş taslağı açar, kapatınca yeniden açılmaz',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({items:[],page:1,pageSize:15,totalCount:0})));
  open(true);
  expect(await screen.findByRole('heading',{name:'Yeni taslak fatura'})).toBeVisible();
  await userEvent.click(screen.getByRole('button',{name:'Pencereyi kapat'}));
  expect(screen.queryByRole('heading',{name:'Yeni taslak fatura'})).not.toBeInTheDocument();
 });
 it('Viewer aynı bağlantıyla fatura formu göremez',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({items:[],page:1,pageSize:15,totalCount:0})));
  open(false);
  await screen.findByText('Bu filtrelerle eşleşen kayıt yok.');
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
 });
});

describe('açıklayıcı mesajlar',()=>{
 it('sunucunun çakışma nedenini yanıltıcı ek olmadan gösterir',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({title:'İstek reddedildi.',detail:'Bu kod başka bir kartta kullanılıyor.'},409)));
  await expect(api('/products')).rejects.toThrow(/^Bu kod başka bir kartta kullanılıyor\.$/);
 });
 it('ayrıntı yoksa genel mesaj kullanır, başlığı eklemez',async()=>{
  vi.stubGlobal('fetch',vi.fn(async()=>response({title:'İstek reddedildi.'},409)));
  await expect(api('/products')).rejects.toThrow(/^Kayıt değişmiş .* yükleyin\.$/);
 });
 it('doğrudan satın alma faturasının stoğu artıracağını önceden söyler',async()=>{
  mount(<InvoiceEditor value={null} close={()=>{}} saved={()=>{}}/>);
  await screen.findByRole('option',{name:/P-001/});
  expect(screen.queryByText(/stok iki kez artar/)).not.toBeInTheDocument();
  fireEvent.change(screen.getByLabelText('Tür'),{target:{value:'2'}});
  expect(screen.getByText(/stok iki kez artar/)).toBeVisible();
 });
});
