import {beforeEach,expect,it,vi} from 'vitest';
import {render,screen,waitFor} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter,Route,Routes} from 'react-router-dom';
import {setTokenProvider} from './api';
import {MrpPage} from './MrpWorkbench';
import {StatementPage} from './Statements';
import {Invoices} from './Invoices';

const response=(data:unknown)=>new Response(JSON.stringify(data),{status:200});
const card={id:'p1',code:'P-001',name:'Product',unit:'EA',criticalStock:0,currentStock:1,currentBalance:0,rowVersion:'AAAAAAAAAAE='};
beforeEach(()=>setTokenProvider(()=>'memory-token'));
it.each([
 ['accounts','CashTransaction','CASH-001','Tahsilat / ödeme'],
 ['products','GoodsReceipt','RECEIPT-001','Mal kabul']
])('renders %s v2 non-invoice movements',async(kind,sourceType,number,label)=>{
 const requests:string[]=[];
 vi.stubGlobal(
  'fetch',
  vi.fn(async(path:string)=>{
   requests.push(path);
   return response(path.includes('/v2/')
    ?{
     entityId:'p1',
     opening:0,
     change:1,
     closing:1,
     movements:{
      items:[{id:'movement',sourceType,sourceId:'source',sourceNumber:number,occurredAt:'2026-11-22T00:00:00Z',delta:1,reversalOfId:null}],
      page:1,
      pageSize:20,
      totalCount:1
     }
    }
    :card);
  })
 );
 render(<MemoryRouter initialEntries={['/statements/'+kind+'/p1']}>
  <Routes><Route path="/statements/:kind/:id" element={<StatementPage/>}/></Routes>
 </MemoryRouter>);
 expect(await screen.findByText(number)).toBeVisible();
 expect(screen.getByText(label)).toBeVisible();
 expect(screen.getByText('Kaynak belge')).toBeVisible();
 expect(requests.some(p=>p.startsWith('/api/v2/'+kind+'/p1/'))).toBe(true);
});
it('defaults MRP to recorded open orders without a manual incoming field',async()=>{
 const calls:{path:string;init:RequestInit}[]=[];
 vi.stubGlobal(
  'fetch',
  vi.fn(async(path:string,init:RequestInit)=>{
   calls.push({path,init});
   return response(path.startsWith('/api/products/p1')
    ?card
    :path.includes('/mrp/')
     ?{generatedAt:new Date().toISOString(),planningDate:'2026-11-22',incomingQuantitySource:'open_purchase_orders',suggestions:[]}
     :{items:[card],page:1,pageSize:20,totalCount:1});
  })
 );
 render(<MemoryRouter><MrpPage canWrite/></MemoryRouter>);
 await screen.findByRole('option',{name:/P-001/});
 await userEvent.selectOptions(screen.getByLabelText('Ürün'),'p1');
 expect(screen.queryByLabelText('Dönem içinde teyitli giriş miktarı')).not.toBeInTheDocument();
 expect(screen.getByLabelText(/^Tedarik süresi/).closest('label')).toHaveTextContent(/iki sipariş arasındaki günün toplamı/);
 await userEvent.click(screen.getByRole('button',{name:'İkmal önerisini hesapla'}));
 await waitFor(()=>expect(calls.some(c=>c.path==='/api/mrp/from-orders')).toBe(true));
 const call=calls.find(c=>c.path==='/api/mrp/from-orders')!;
 expect(JSON.parse(call.init.body as string)).toEqual({items:[{productId:'p1',leadTimeDays:30}],includeOverdue:true});
 await userEvent.click(screen.getByRole('checkbox',{name:/Geciken siparişleri/}));
 await userEvent.click(screen.getByRole('button',{name:'İkmal önerisini hesapla'}));
 await waitFor(()=>expect(calls.filter(c=>c.path==='/api/mrp/from-orders')).toHaveLength(2));
 const second=calls.filter(c=>c.path==='/api/mrp/from-orders')[1];
 expect(JSON.parse(second.init.body as string).includeOverdue).toBe(false);
});
it('receipt invoice cannot be edited and posting explains stock is not repeated',async()=>{
 const invoice={
  id:'i1',
  number:'RECEIPT-INVOICE',
  idempotencyKey:'KEY',
  accountId:'a1',
  type:2,
  status:1,
  invoiceDate:'2026-11-22T00:00:00Z',
  grandTotal:1,
  netTotal:1,
  taxTotal:0,
  rowVersion:'AAAAAAAAAAE=',
  goodsReceiptId:'r1',
  items:[{productId:'p1',quantity:1,unitPrice:1,taxRate:0,totalAmount:1}]
 };
 vi.stubGlobal(
  'fetch',
  vi.fn(async(path:string)=>
   response(path.startsWith('/api/products/')
    ?card
    :path.startsWith('/api/invoices/i1')?invoice:{items:[invoice],totalCount:1,page:1,pageSize:15}))
 );
 render(<MemoryRouter><Invoices canWrite/></MemoryRouter>);
 await screen.findByText('RECEIPT-INVOICE');
 await userEvent.click(screen.getByRole('button',{name:'İncele'}));
 await screen.findByRole('dialog');
 await screen.findByRole('button',{name:'Onayla'});
 expect(screen.queryByRole('button',{name:'Taslağı düzenle'})).not.toBeInTheDocument();
 await userEvent.click(screen.getByRole('button',{name:'Onayla'}));
 expect(screen.getByText(/mal kabulde oluşan stok tekrarlanmaz/)).toBeVisible();
});
