import {beforeEach, expect, it, vi} from 'vitest';
import {fireEvent, render, screen, within} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter, Routes, Route} from 'react-router-dom';
import {setTokenProvider} from './api';
import {Finance} from './Finance';

const writes:{path:string;body:unknown}[]=[];
const rowVersion='AAAAAAAAAAI=';
const invoice={
 id:'invoice1',
 number:'FAT-12',
 accountId:'abc',
 type:1,
 dueDate:'2026-12-20',
 total:150,
 allocated:0,
 outstanding:150,
 daysOverdue:2,
 rowVersion
};
const cash={
 id:'cash1',
 number:'TH-12',
 accountId:'abc',
 type:1,
 transactionDate:'2026-12-22T09:30:00Z',
 amount:120,
 availableAmount:80,
 description:null,
 status:2,
 rowVersion
};
const page=(items:unknown[])=>({items,page:1,pageSize:20,totalCount:items.length});
const paths:string[]=[];
beforeEach(()=>{
 writes.length=0;paths.length=0;
 setTokenProvider(()=> 'memory-token');
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit={})=>{
  paths.push(path);
  if(init.method!=='GET')writes.push({path,body:JSON.parse(String(init.body))});
  const data=path.startsWith('/api/open-invoices')?page([invoice]):
   path.startsWith('/api/invoices/invoice1/allocations')?page([]):
   path.startsWith('/api/cash-transactions?')?page([cash]):
   path==='/api/financial-period/close'?{closedThrough:'2026-12-20'}:
   path==='/api/financial-period'?{closedThrough:null}:cash;
  return new Response(JSON.stringify(data),{status:200});
 }));
});
function mount(section:string,canWrite=true,admin=false,me=''){
 return render(<MemoryRouter initialEntries={['/finance/'+section]}>
  <Routes><Route path="/finance/:section" element={<Finance canWrite={canWrite} admin={admin} me={me}/>}/></Routes>
 </MemoryRouter>);
}
it('filters allocation choices to the invoice account, posted status and compatible document type',async()=>{
 mount('invoices');
 await userEvent.click(await screen.findByRole('button',{name:'Eşlemeler'}));
 const dialog=within(screen.getByRole('dialog'));
 await userEvent.click(dialog.getByRole('button',{name:'Yeni eşleme'}));
 await dialog.findByRole('option',{name:/TH-12/});
 expect(paths.find(path=>path.startsWith('/api/cash-transactions?'))).toMatch(/accountId=abc&type=1&status=2/);
 await userEvent.selectOptions(dialog.getByLabelText('Uyumlu onaylı belge'),'cash1');
 expect(paths.find(path=>path.startsWith('/api/cash-transactions?'))).toContain('availableOnly=true');
 const amount=dialog.getByLabelText('Eşlenecek tutar (TL)');
 expect(amount).toHaveValue(80);
 expect(amount).toHaveAttribute('max','80');
 await userEvent.clear(amount);
 await userEvent.type(amount,'50');
 await userEvent.click(dialog.getByRole('button',{name:'Eşlemeyi kaydet'}));
 expect(await screen.findByText('Ödeme eşlendi.')).toBeVisible();
 expect(writes).toEqual([{
  path:'/api/payment-allocations',
  body:{invoiceId:'invoice1',cashTransactionId:'cash1',amount:50,idempotencyKey:expect.any(String)}
 }]);
});
it('ödenen fatura geçmişinden etkin eşlemeyi geri alır',async()=>{
 vi.stubGlobal('fetch',vi.fn(async(path:string,init:RequestInit={})=>{
  paths.push(path);
  if(init.method==='POST')writes.push({path,body:JSON.parse(String(init.body))});
  const items=path.includes('includeSettled=true')?[{...invoice,allocated:150,outstanding:0,daysOverdue:0}]:
   path.includes('/invoice1/allocations')?[{id:'link1',cashTransactionId:'cash1',rowVersion,amount:150,isReversed:false}]:[];
  return new Response(JSON.stringify(page(items)),{status:200});
 }));
 mount('invoices');
 await userEvent.click(await screen.findByRole('button',{name:'Tümü'}));
 await userEvent.click(await screen.findByRole('button',{name:'Eşlemeler'}));
 expect(screen.queryByRole('button',{name:'Yeni eşleme'})).not.toBeInTheDocument();
 await userEvent.click(await screen.findByRole('button',{name:'Geri al'}));
 await userEvent.click(screen.getByRole('button',{name:'Geri almayı doğrula'}));
 expect(await screen.findByText('Eşleme geri alındı.')).toBeVisible();
 expect(writes).toEqual([{path:'/api/payment-allocations/link1/reverse',body:{rowVersion}}]);
});
it('gecikmiş alacaklar sorgusuna fatura türünü ve vade filtresini ekler',async()=>{
 mount('invoices?type=1&overdue=1');
 await screen.findByText(invoice.number);
 expect(paths[0]).toContain('overdueOnly=true');
 expect(paths[0]).toContain('type=1');
});
it('shows period status without a closure action for non-admins',async()=>{
 mount('period',true,false);
 expect(await screen.findByText('Kayıtlı dönem kapanışı bulunmuyor.')).toBeVisible();
 expect(screen.queryByRole('button',{name:'Dönemi kapat'})).not.toBeInTheDocument();
 expect(writes).toHaveLength(0);
});
it('requires an explicit date, reason and confirmation before closing a period',async()=>{
 mount('period',true,true);
 await userEvent.click(await screen.findByRole('button',{name:'Dönemi kapat'}));
 const dialog=within(screen.getByRole('dialog'));
 fireEvent.change(dialog.getByLabelText('Kapanış tarihi'),{target:{value:'2026-12-20'}});
 await userEvent.type(dialog.getByLabelText('Gerekçe'),'Ay sonu kontrolü');
 await userEvent.click(dialog.getByRole('button',{name:'Kapanışı uygula'}));
 expect(writes).toHaveLength(0);
 await userEvent.click(dialog.getByLabelText('Dönemin kilitleneceğini onaylıyorum'));
 await userEvent.click(dialog.getByRole('button',{name:'Kapanışı uygula'}));
 expect(await screen.findByText(/tarihine kadar kapatıldı/)).toBeVisible();
 expect(writes).toEqual([{path:'/api/financial-period/close',body:{closedThrough:'2026-12-20',reason:'Ay sonu kontrolü'}}]);
});


it('ödeme belgesi araması yazarken odağını ve metnini korur',async()=>{
 mount('invoices');
 await userEvent.click(await screen.findByRole('button',{name:'Eşlemeler'}));
 const dialog=within(screen.getByRole('dialog'));
 await userEvent.click(dialog.getByRole('button',{name:'Yeni eşleme'}));
 await userEvent.type(await dialog.findByLabelText('Ödeme belgesi ara'),'TAH-1');
 expect(dialog.getByLabelText('Ödeme belgesi ara')).toHaveValue('TAH-1');
 expect(dialog.getByLabelText('Ödeme belgesi ara')).toHaveFocus();
 await vi.waitFor(()=>expect(paths.at(-1)).toContain('search=TAH-1'));
});
it('denetim kaydını Türkçe tür adıyla ve değişikliği yapan kullanıcıyla gösterir',async()=>{
 const event=(id:string,entityType:string,createdBy:string)=>({
  id,entityType,entityId:'e1',action:'Added',changesJson:'{}',reason:null,traceId:null,createdAt:'2026-12-22T09:00:00Z',createdBy
 });
 vi.stubGlobal('fetch',vi.fn(async(path:string)=>{
  paths.push(path);
  return new Response(JSON.stringify(page([event('a1','StockMovement','ben'),event('a2','Invoice','11111111-2222-3333-4444-555566667777')])));
 }));
 mount('audit',true,true,'ben');
 const table=within(await screen.findByRole('table',{name:'Denetim kayıtları'}));
 expect(table.getByRole('row',{name:/Stok hareketi.*Siz/})).toBeVisible();
 expect(table.getByRole('row',{name:/Fatura.*66667777/})).toBeVisible();
 await userEvent.selectOptions(screen.getByLabelText('Kayıt türü'),'Fatura');
 expect(paths.at(-1)).toContain('entityType=Invoice');
});
