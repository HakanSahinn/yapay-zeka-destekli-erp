import {previewAccounts,previewProducts,previewStatement} from './master-preview';
import {beforeEach,expect,it,vi} from 'vitest';
import {render,screen,waitFor,fireEvent,within} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter,Route,Routes} from 'react-router-dom';
import {Masters} from './Masters';
import {StatementPage} from './Statements';
import {DesignPreview} from './DesignPreview';
import {setTokenProvider} from './api';

const product={id:'p1',code:'STK-1',name:'Kontrol modülü',unit:'ADET',criticalStock:10,currentStock:5,rowVersion:'AAAAAAAAAAE='};
const account={id:'a1',code:'CAR-1',name:'Atlas Endüstri',currentBalance:-320,rowVersion:'AAAAAAAAAAE='};
const overview={productCount:42,accountCount:12,criticalProductCount:8,receivables:5000,payables:320};
const result=(value:unknown,status=200)=>new Response(JSON.stringify(value),{status});
let calls:{path:string;init:RequestInit}[];
beforeEach(()=>{
 calls=[];
 setTokenProvider(()=>'test-memory-token');
 vi.stubGlobal(
  'fetch',
  vi.fn(async(path:string,init:RequestInit={})=>{
   calls.push({path,init});
   if(path==='/api/overview')return result(overview);
   if(path==='/api/products/p1')return result({...product,rowVersion:'AAAAAAAAAAI='});
   if(path==='/api/accounts/a1')return result({...account,rowVersion:'AAAAAAAAAAI='});
   return result({items:[path.includes('accounts')?account:product],page:1,pageSize:15,totalCount:31});
  })
 );
});
const mount=(kind:'products'|'accounts'='products',canWrite=true,path='/')=>
 render(<MemoryRouter initialEntries={[path]}><Masters kind={kind} canWrite={canWrite}/></MemoryRouter>);
const lastList=()=>calls.filter(c=>c.path.startsWith('/api/products?')).at(-1)!.path;

it('stok özeti ve süzgeç sayıları sunucudaki tüm kartları anlatır',async()=>{
 mount();
 await screen.findByText('STK-1');
 expect(await screen.findByText('42 aktif ürün, 8 tanesi kritik stokta.')).toBeVisible();
 expect(screen.getByRole('button',{name:'Tümü 42'})).toHaveAttribute('aria-pressed','true');
 expect(screen.getByRole('button',{name:'Kritik 8'})).toBeVisible();
 expect(screen.getByRole('button',{name:'Yeterli 34'})).toBeVisible();
 expect(screen.getByText('Kritik',{exact:true})).toBeVisible();
});
it('liste önce bitecek ürünle açılır ve stoğun kaç gün yeteceğini gösterir',async()=>{
 const existing=fetch;
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit)=>path.startsWith('/api/products?')
  ?(calls.push({path,init}),result({items:[
   {...product,averageDailySales:.7,dailyStock:Array.from({length:30},(_,day)=>34-day)},
   {...product,id:'p2',code:'STK-2',averageDailySales:null,dailyStock:Array(30).fill(5)}
  ],page:1,pageSize:15,totalCount:2})):existing(path,init)));
 mount();
 const row=within((await screen.findByText('STK-1')).closest('tr')!);
 expect(row.getByText('7 gün')).toBeVisible();
 expect(row.getByRole('img')).toHaveAccessibleName(/7 gün yeter/);
 expect(within(screen.getByText('STK-2').closest('tr')!).getByText('Satış yok')).toBeVisible();
 expect(lastList()).toContain('sort=coverage');
 expect(lastList()).toContain('outlook=true');
});
it('panodaki kritik stok bağlantısı listeyi süzülmüş açar, yeterli süzgeci kalanları ister',async()=>{
 mount('products',true,'/products?critical=1');
 await screen.findByText('STK-1');
 expect(lastList()).toContain('criticalOnly=true');
 await userEvent.click(screen.getByRole('button',{name:/^Yeterli/}));
 await waitFor(()=>expect(lastList()).toContain('criticalOnly=false'));
});
it('sıralama, sayfa boyutu ve arama ilk sayfaya döner, kritik süzgeci korunur',async()=>{
 mount();
 await screen.findByText('STK-1');
 await userEvent.click(screen.getByRole('button',{name:'Sonraki'}));
 await waitFor(()=>expect(calls.some(c=>c.path.includes('page=2'))).toBe(true));
 await screen.findByText('STK-1');
 await userEvent.selectOptions(screen.getByLabelText('Sayfa boyutu'),'25');
 await userEvent.click(screen.getByRole('button',{name:/^Kritik/}));
 await userEvent.selectOptions(screen.getByLabelText('Sıralama'),'Stok miktarı');
 await userEvent.type(screen.getByLabelText('Ara'),'MODÜL');
 await waitFor(()=>{
  const latest=lastList();
  expect(latest).toContain('page=1');
  expect(latest).toContain('pageSize=25');
  expect(latest).toContain('criticalOnly=true');
  expect(latest).toContain('sort=stock');
  expect(latest).toContain('search=MOD%C3%9CL');
 });
});
it('product edits use the freshly fetched rowVersion and send no stock delta',async()=>{
 mount();
 await screen.findByText('STK-1');
 await userEvent.click(screen.getByRole('button',{name:'Düzenle'}));
 await screen.findByRole('dialog');
 const name=screen.getByLabelText('Ad');
 await userEvent.clear(name);
 await userEvent.type(name,'Yeni modül');
 await userEvent.click(screen.getByRole('button',{name:'Kaydet'}));
 await screen.findByText('Ürün kartı kaydedildi.');
 const update=calls.find(c=>c.init.method==='PUT')!;
 expect(update.path).toBe('/api/products/p1');
 expect(JSON.parse(update.init.body as string)).toEqual({
  rowVersion:'AAAAAAAAAAI=',
  value:{code:'STK-1',name:'Yeni modül',unit:'ADET',criticalStock:10}
 });
});
it('failed detail load is visible and never opens an editor with stale list data',async()=>{
 const existing=fetch;
 vi.stubGlobal(
  'fetch',
  vi.fn(async(path:string,init:RequestInit)=>path==='/api/products/p1'?result({detail:'Kart ayrıntısı alınamadı'},503):existing(path,init))
 );
 mount();
 await screen.findByText('STK-1');
 await userEvent.click(screen.getByRole('button',{name:'Düzenle'}));
 expect(await screen.findByRole('alert')).toHaveTextContent('Kart ayrıntısı alınamadı');
 expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
});
it('409 keeps unsaved form values and does not show success',async()=>{
 const existing=fetch;
 vi.stubGlobal(
  'fetch',
  vi.fn(async(path:string,init:RequestInit={})=>
   init.method==='PUT'?result({detail:'Kart başka bir işlemde güncellendi.'},409):existing(path,init))
 );
 mount();
 await screen.findByText('STK-1');
 await userEvent.click(screen.getByRole('button',{name:'Düzenle'}));
 await screen.findByRole('dialog');
 await userEvent.clear(screen.getByLabelText('Ad'));
 await userEvent.type(screen.getByLabelText('Ad'),'Korunacak değişiklik');
 await userEvent.click(screen.getByRole('button',{name:'Kaydet'}));
 expect(await screen.findByRole('alert')).toHaveTextContent('başka bir işlemde');
 expect(screen.getByLabelText('Ad')).toHaveValue('Korunacak değişiklik');
 expect(screen.queryByText('Ürün kartı kaydedildi.')).not.toBeInTheDocument();
});
it('pending save blocks duplicate submit, Escape and closing controls',async()=>{
 let finish:((r:Response)=>void)|undefined;
 const existing=fetch;
 vi.stubGlobal(
  'fetch',
  vi.fn((path:string,init:RequestInit={})=>
   init.method==='POST'?(calls.push({path,init}),new Promise<Response>(resolve=>{finish=resolve;})):existing(path,init))
 );
 mount();
 await screen.findByText('STK-1');
 await userEvent.click(screen.getByRole('button',{name:'Yeni ürün'}));
 await userEvent.type(screen.getByLabelText('Kod'),'NEW');
 await userEvent.type(screen.getByLabelText('Ad'),'Yeni ürün');
 const form=screen.getByRole('button',{name:'Kaydet'}).closest('form')!;
 fireEvent.submit(form);
 fireEvent.submit(form);
 await waitFor(()=>expect(screen.getByRole('button',{name:'Kaydediliyor…'})).toBeDisabled());
 expect(calls.filter(c=>c.init.method==='POST')).toHaveLength(1);
 expect(screen.getByRole('button',{name:'Pencereyi kapat'})).toBeDisabled();
 await userEvent.keyboard('{Escape}');
 expect(screen.getByRole('dialog')).toBeVisible();
 finish!(result(product));
 await screen.findByText('Ürün kartı kaydedildi.');
});
it('account creation writes only card identity and hides financial fields',async()=>{
 mount('accounts');
 await screen.findByText('CAR-1');
 await userEvent.click(screen.getByRole('button',{name:'Yeni cari'}));
 expect(screen.queryByLabelText('Bakiye')).not.toBeInTheDocument();
 await userEvent.type(screen.getByLabelText('Kod'),'CAR-NEW');
 await userEvent.type(screen.getByLabelText('Ad'),'Yeni firma');
 await userEvent.selectOptions(screen.getByLabelText('Tür'),'Müşteri');
 await userEvent.click(screen.getByRole('button',{name:'Kaydet'}));
 await screen.findByText('Cari hesap kartı kaydedildi.');
 const request=calls.find(c=>c.init.method==='POST')!;
 expect(JSON.parse(request.init.body as string)).toEqual({
  code:'CAR-NEW',
  name:'Yeni firma',
  type:1,
  taxNumber:null,
  phone:null,
  email:null,
  address:null
 });
});
it('Viewer has statement access and no create or edit actions for accounts',async()=>{
 mount('accounts',false);
 await screen.findByText('CAR-1');
 expect(screen.getByRole('link',{name:'Ekstre'})).toHaveAttribute('href','/statements/accounts/a1');
 expect(screen.queryByRole('button',{name:'Yeni cari'})).not.toBeInTheDocument();
 expect(screen.queryByRole('button',{name:'Düzenle'})).not.toBeInTheDocument();
 expect(screen.getByText('Borçlarımız')).toBeVisible();
});
it('summary failure leaves the card list usable and values unknown',async()=>{
 const existing=fetch;
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit)=>path==='/api/overview'?result({},503):existing(path,init)));
 mount();
 await screen.findByText('STK-1');
 expect(screen.getByText(/Özet verileri alınamadı/)).toBeVisible();
 expect(screen.getByRole('button',{name:'Yeni ürün'})).toBeEnabled();
 expect(screen.getByRole('button',{name:'Özeti yenile'})).toBeEnabled();
});
it('preview stock filters and account navigation never call the API',async()=>{
 render(<MemoryRouter initialEntries={['/design/products']}><DesignPreview/></MemoryRouter>);
 expect(screen.getByRole('heading',{name:'Stok'})).toBeVisible();
 await userEvent.click(screen.getByRole('button',{name:/^Kritik/}));
 expect(within(screen.getByRole('table')).getAllByRole('row')).toHaveLength(4);
 await userEvent.click(screen.getByRole('link',{name:'Cariler'}));
 expect(screen.getByRole('heading',{name:'Cariler'})).toBeVisible();
 expect(screen.queryByRole('button',{name:'Yeni cari'})).not.toBeInTheDocument();
 expect(fetch).not.toHaveBeenCalled();
});
it('preview statement follows its own card and period without API access',async()=>{
 render(<MemoryRouter initialEntries={['/design/statements/products/demo-product-1']}><DesignPreview/></MemoryRouter>);
 expect(screen.getByRole('heading',{name:'Endüstriyel kontrol modülü'})).toBeVisible();
 expect(screen.getByRole('table')).toHaveTextContent('Mal kabul');
 await userEvent.type(screen.getByLabelText('Başlangıç (dahil)'),'2026-11-15');
 expect(screen.getByRole('table')).not.toHaveTextContent('10 Kas 2026');
 expect(fetch).not.toHaveBeenCalled();
});
it('invalid statement route never requests a card or ledger',()=>{
 render(<MemoryRouter initialEntries={['/statements/unknown/p1']}>
  <Routes><Route path="/statements/:kind/:id" element={<StatementPage/>}/></Routes>
 </MemoryRouter>);
 expect(screen.getByRole('alert')).toHaveTextContent('Ekstre türü geçersiz');
 expect(fetch).not.toHaveBeenCalled();
});
it('invalid date range prevents a ledger request and gives an actionable error',async()=>{
 vi.stubGlobal(
  'fetch',
  vi.fn(async(path:string,init:RequestInit={})=>{
   calls.push({path,init});
   return result(path.includes('/v2/')?{opening:0,change:0,closing:0,movements:{items:[],page:1,pageSize:20,totalCount:0}}:product);
  })
 );
 render(<MemoryRouter initialEntries={['/statements/products/p1']}>
  <Routes><Route path="/statements/:kind/:id" element={<StatementPage/>}/></Routes>
 </MemoryRouter>);
 await screen.findByRole('table');
 fireEvent.change(screen.getByLabelText('Başlangıç (dahil)'),{target:{value:'2026-11-20'}});
 await waitFor(()=>expect(calls.some(c=>c.path.includes('from='))).toBe(true));
 const before=calls.length;
 fireEvent.change(screen.getByLabelText('Bitiş (hariç)'),{target:{value:'2026-11-19'}});
 expect(await screen.findByRole('alert')).toHaveTextContent('başlangıç tarihinden sonra');
 expect(calls).toHaveLength(before);
});


it('global search from a master page opens the matching dashboard results',async()=>{
 render(<MemoryRouter initialEntries={['/design/products']}><DesignPreview/></MemoryRouter>);
 await userEvent.type(screen.getByRole('textbox',{name:'Global arama'}),'Nova{Enter}');
 expect(screen.getByRole('heading',{name:'Genel bakış'})).toBeVisible();
 expect(within(screen.getByRole('table',{name:'Satın alma siparişleri'})).getAllByRole('row')).toHaveLength(3);
 expect(fetch).not.toHaveBeenCalled();
});
it('preview ledgers preserve card totals, valid reversals and nonnegative stock',()=>{
 for(const kind of ['products','accounts'] as const){
  for(const card of kind==='products'
   ?previewProducts
   :previewAccounts){
    const ledger=previewStatement(card,kind==='products','','',1);
    expect(ledger.closing).toBe(kind==='products'?card.currentStock:card.currentBalance);
    let balance=ledger.opening;
    for(const movement of ledger.movements.items){
     balance+=movement.delta;
     if(kind==='products')expect(balance).toBeGreaterThanOrEqual(0);
     if(movement.reversalOfId){
      const original=ledger.movements.items.find(row=>row.id===movement.reversalOfId)!;
      expect(original).toBeDefined();
      expect(movement.sourceId).toBe(original.sourceId);
      expect(movement.sourceType).toBe(original.sourceType);
      expect(movement.delta).toBe(-original.delta);
     }
    }
   }
 }
});



it('cari durumları işletmenin bakışıyla yazılır ve özet kartlarıyla çelişmez',async()=>{
 mount('accounts');
 await screen.findByText('CAR-1');
 expect(screen.getByText('Alacaklarımız')).toBeVisible();
 expect(screen.getByText('Borçlarımız')).toBeVisible();
 expect(screen.getByText('Bizden alacaklı')).toBeVisible();
});
it('kritik eşiği tanımlanmamış ürün kritik sayılmaz',async()=>{
 const existing=fetch;
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit)=>path.startsWith('/api/products?')
  ?result({items:[{...product,criticalStock:0,currentStock:0}],page:1,pageSize:15,totalCount:1}):existing(path,init)));
 mount();
 await screen.findByText('STK-1');
 expect(screen.queryByText('Kritik',{exact:true})).not.toBeInTheDocument();
 expect(screen.getByText('Eşik yok')).toBeVisible();
});
it('hareket saati Türkiye saatine göre gösterilir',async()=>{
 vi.stubGlobal('fetch',vi.fn(async(path:string)=>result(path.includes('/v2/')?{opening:0,change:1,closing:1,movements:{items:[
  {id:'m1',sourceType:'Invoice',sourceId:'i1',sourceNumber:'F-1',occurredAt:'2026-11-30T21:30:00Z',delta:1,reversalOfId:null}],
  page:1,
  pageSize:20,
  totalCount:1
 }
 }
  :product))
 );
 render(<MemoryRouter initialEntries={['/statements/products/p1']}>
  <Routes><Route path="/statements/:kind/:id" element={<StatementPage/>}/></Routes>
 </MemoryRouter>);
 expect(await screen.findByText('1 Ara 2026')).toBeVisible();
 expect(screen.getByText('00:30:00')).toBeVisible();
});
const supplier={
 id:'a1',
 code:'TED-1',
 name:'Güneş Kağıt',
 currentBalance:-320,
 rowVersion:'AAAAAAAAAAE=',
 type:2,
 taxNumber:'1234567890',
 phone:'0212 555 00 00',
 email:'satis@gunes.test',
 address:'İkitelli, İstanbul'
};
const withSupplier=()=>{const existing=fetch;vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit={})=>{
 if(path==='/api/accounts/a1'&&!init.method?.match(/PUT/)){calls.push({path,init});return result({...supplier,rowVersion:'AAAAAAAAAAI='});}
 if(path.startsWith('/api/accounts?')){
  calls.push({path,init});
  return result({items:[supplier,{...account,id:'a2',type:null}],page:1,pageSize:15,totalCount:2});
 }
 return existing(path,init);}));};
it('cari listesi türü ve iletişim bilgisini gösterir, türe göre süzer',async()=>{
 withSupplier();mount('accounts');
 const row=(await screen.findByText('TED-1')).closest('tr')!;
 expect(within(row).getByText('Tedarikçi')).toBeVisible();
 expect(within(row).getByText('0212 555 00 00')).toBeVisible();
 expect(within(screen.getByText('CAR-1').closest('tr')!).getByText('Belirtilmemiş')).toBeVisible();
 await userEvent.selectOptions(screen.getByLabelText('Cari türü'),'Müşteri');
 await waitFor(()=>expect(calls.at(-1)!.path).toContain('type=1'));
 expect(calls.at(-1)!.path).toContain('page=1');
});
it('cari düzenlemesi değiştirilmeyen iletişim bilgilerini korur',async()=>{
 withSupplier();mount('accounts');await screen.findByText('TED-1');
 await userEvent.click(screen.getAllByRole('button',{name:'Düzenle'})[0]);
 const dialog=within(await screen.findByRole('dialog'));
 await userEvent.clear(dialog.getByLabelText('Telefon'));
 await userEvent.type(dialog.getByLabelText('Telefon'),'0216 444 00 00');
 await userEvent.clear(dialog.getByLabelText('E-posta'));
 await userEvent.click(screen.getByRole('button',{name:'Kaydet'}));
 await screen.findByText('Cari hesap kartı kaydedildi.');
 expect(JSON.parse(calls.find(c=>c.init.method==='PUT')!.init.body as string)).toEqual({rowVersion:'AAAAAAAAAAI=',value:{
  code:'TED-1',name:'Güneş Kağıt',type:2,taxNumber:'1234567890',phone:'0216 444 00 00',email:null,address:'İkitelli, İstanbul'}});
});
it('kart silinmeden önce onay ister ve silinen kartın geri alınabileceğini söyler',async()=>{
 const existing=fetch;
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit={})=>init.method==='DELETE'?(calls.push({path,init}),result(product)):existing(path,init)));
 mount();
 await screen.findByText('STK-1');
 await userEvent.click(screen.getByRole('button',{name:'Sil'}));
 const dialog=within(await screen.findByRole('dialog'));
 expect(calls.some(c=>c.init.method==='DELETE')).toBe(false);
 expect(dialog.getByText(/Silinen kartlar listesinden geri alınabilir/)).toBeVisible();
 await userEvent.click(dialog.getByRole('button',{name:'Sil'}));
 expect(await screen.findByText('Kart silindi.')).toBeVisible();
 expect(calls.find(c=>c.init.method==='DELETE')!.path).toBe('/api/products/p1?rowVersion=AAAAAAAAAAE%3D');
});
it('kullanılmış kartın silinmesi reddedilince neden pencerede kalır',async()=>{
 const existing=fetch;
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit={})=>init.method==='DELETE'?result({detail:'Kart belgelerde kullanıldığı için silinemez.'},409):existing(path,init)));
 mount('accounts');
 await screen.findByText('CAR-1');
 await userEvent.click(screen.getByRole('button',{name:'Sil'}));
 const dialog=within(await screen.findByRole('dialog'));
 await userEvent.click(dialog.getByRole('button',{name:'Sil'}));
 expect(await dialog.findByRole('alert')).toHaveTextContent('Kart belgelerde kullanıldığı için silinemez.');
});
it('silinen kart geri alınır',async()=>{
 const existing=fetch;
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit={})=>path.endsWith('/archive')?(calls.push({path,init}),result(product)):existing(path,init)));
 mount();
 await screen.findByText('STK-1');
 await userEvent.selectOptions(screen.getByLabelText('Kart durumu'),'Silinen kartlar');
 await waitFor(()=>expect(calls.at(-1)!.path).toContain('archived=true'));
 await userEvent.click(await screen.findByRole('button',{name:'Geri al'}));
 await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button',{name:'Geri al'}));
 expect(await screen.findByText('Kart geri alındı.')).toBeVisible();
 expect(JSON.parse(calls.find(c=>c.path.endsWith('/archive'))!.init.body as string)).toEqual({archived:false,rowVersion:product.rowVersion});
});
it('cari ekstresi tutarları kuruşuyla gösterir',async()=>{
 vi.stubGlobal('fetch',vi.fn(async(path:string)=>path.includes('/statement')
  ?result({opening:0,change:-142440.72,closing:-142440.72,movements:{page:1,pageSize:20,totalCount:1,items:[
   {id:'m1',occurredAt:'2026-12-01T09:00:00Z',sourceType:'Invoice',sourceId:'i1',sourceNumber:'F-1',delta:-1250.5,reversalOfId:null}]}})
  :result(account)));
 render(<MemoryRouter initialEntries={['/statements/accounts/a1']}>
  <Routes><Route path="/statements/:kind/:id" element={<StatementPage/>}/></Routes>
 </MemoryRouter>);
 expect(await screen.findByText('-₺1.250,50')).toBeVisible();
 expect(screen.getAllByText('-₺142.440,72')).toHaveLength(2);
});
