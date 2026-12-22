import {expect,it,vi} from 'vitest';
import {render,screen,within} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter, useLocation} from 'react-router-dom';
import {GlobalSearch} from './GlobalSearch';
import {setTokenProvider} from './api';

function LocationLabel(){
 const location=useLocation();
 return <p>{location.pathname+location.search}</p>;
}

it('searches available ERP modules and opens the selected source document',async()=>{
 setTokenProvider(()=> 'test-memory-token');
 const items:Record<string,unknown[]>={
  '/api/products':[{id:'p',code:'PR-100',name:'Atlas civata'}],
  '/api/accounts':[{id:'a',code:'CA-100',name:'Atlas Ltd'}],
  '/api/dashboard':[{id:'o',number:'SIP-100',accountName:'Atlas Ltd'}],
  '/api/invoices':[{id:'i',number:'FAT-100',accountName:'Atlas Ltd'}],
  '/api/goods-receipts':[{id:'r',number:'MK-100'}]
 };
 const requests=vi.fn(async(path:string)=>{
  const url=new URL(path,'https://erp.test');
  const rows=items[url.pathname];
  if(!rows)return new Response(null,{status:500});
  const page={items:rows,totalCount:rows.length};
  return Response.json(url.pathname==='/api/dashboard'?{orders:page}:page);
 });
 vi.stubGlobal('fetch',requests);
 render(<MemoryRouter><GlobalSearch/><LocationLabel/></MemoryRouter>);
 const operator=userEvent.setup();
 await operator.keyboard('{Control>}k{/Control}');
 const dialog=screen.getByRole('dialog',{name:'Global arama'});
 const input=within(dialog).getByRole('textbox',{name:'ERP kayıtlarında ara'});
 expect(input).toHaveFocus();
 await operator.type(input,'Atlas');
 const invoice=await within(dialog).findByRole('link',{name:/FAT-100/});
 expect(within(dialog).getByRole('link',{name:/Atlas civata/})).toHaveAttribute('href','/statements/products/p');
 expect(within(dialog).getByRole('link',{name:/SIP-100/})).toHaveAttribute('href','/orders/o');
 expect(within(dialog).getByRole('link',{name:'MK-100'})).toHaveAttribute('href','/orders/receipts/r');
 expect(requests).toHaveBeenCalledTimes(5);
 await operator.type(input,' ');
 expect(invoice).toBeVisible();
 await operator.click(invoice);
 expect(screen.getByText('/invoices?documentId=i')).toBeVisible();
});

