import {expect,it,vi} from 'vitest';
import {render,screen,within} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter} from 'react-router-dom';
import {Notifications} from './Notifications';
import {setTokenProvider} from './api';

it('loads critical stock and overdue orders, and keeps read state private to the active account',async()=>{
 localStorage.clear();
 setTokenProvider(()=> 'test-memory-token');
 const requests=vi.fn(async(path:string)=>Response.json(path.startsWith('/api/stock-alerts?')&&path.includes('open=true') ?
  {
   totalCount:1,
   items:[{
    id:'alarm-1',
    productId:'p',
    productCode:'PR-1',
    productName:'Civata',
    unit:'ADET',
    stockAtAlert:2,
    currentStock:0,
    criticalStock:2,
    raisedAt:'2026-12-01T21:30:00Z',
    resolvedAt:null
   }]
  }
  :
  {orders:{totalCount:1,items:[{id:'o',number:'PO-1',accountName:'Deneme',expectedAt:'2020-01-15T00:00:00Z'}]}}));
 vi.stubGlobal('fetch',requests);
 const view=(scope:string)=><MemoryRouter><Notifications scope={scope} critical={1}/></MemoryRouter>;
 const first=render(view('tenant/operator'));
 expect(requests).not.toHaveBeenCalled();
 await userEvent.click(screen.getByRole('button',{name:'Bildirimler'}));
 const stocks=screen.getByRole('region',{name:'Kritik stok'});
 expect(await within(stocks).findByRole('link',{name:/Civata/})).toHaveAttribute('href','/statements/products/p');
 expect(within(stocks).getByText(/0 ADET mevcut · Eşik 2/)).toHaveTextContent('2 Ara 2026');
 expect(await screen.findByRole('link',{name:/PO-1/})).toHaveAttribute('href','/orders/o');
 await userEvent.click(within(stocks).getByRole('button',{name:'Okundu işaretle'}));
 expect(within(stocks).getByText('Okundu')).toBeVisible();
 first.unmount();
 const again=render(view('tenant/operator'));
 await userEvent.click(screen.getByRole('button',{name:'Bildirimler'}));
 expect(await screen.findByText('Okundu')).toBeVisible();
 again.unmount();
 render(view('other/operator'));
 await userEvent.click(screen.getByRole('button',{name:'Bildirimler'}));
 expect(await within(screen.getByRole('region',{name:'Kritik stok'})).findByRole('button',{name:'Okundu işaretle'})).toBeVisible();
});

