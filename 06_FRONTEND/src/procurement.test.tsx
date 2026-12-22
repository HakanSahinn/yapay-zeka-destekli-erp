import {beforeEach, expect, it, vi} from 'vitest';
import {fireEvent, render, screen, waitFor, within} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter, Route, Routes, useSearchParams} from 'react-router-dom';
import {setTokenProvider} from './api';
import {ProcurementDetail, ProcurementList} from './Procurement';
import type {Schemas} from './services';

const orderId = 'b775bb5e-90fd-4aec-b978-05856acee9f5';
const receiptId = '8f33a8df-0cb0-445a-a4c8-c63971ee8576';
const instant = '2026-12-22T00:00:00Z';
const version = 'AAAAAAAAAAI=';
const order: Schemas['OrderView'] = {
 id:orderId, number:'SIP-42', accountId:'a1', expectedAt:instant, status:2, idempotencyKey:'seed',
 rowVersion:version, items:[{id:'line-1', productId:'p1', quantity:10, unitPrice:5, taxRate:20, receivedQuantity:4, remainingQuantity:6}],
};
const receipt: Schemas['ReceiptView'] = {
 id:receiptId, number:'MK-42', accountId:'a1', purchaseOrderId:orderId, receivedAt:instant, status:2,
 rowVersion:version, idempotencyKey:'seed2', items:[{id:'r1', productId:'p1', purchaseOrderItemId:'line-1', quantity:4}],
};
type Call = {path: string; init: RequestInit};
const calls: Call[] = [];
let currentOrder: Schemas['OrderView'];
let failReceipt: boolean;
const json = (value: unknown, status = 200) => new Response(JSON.stringify(value), {status});

beforeEach(() => {
 calls.length = 0;
 currentOrder = order;
 failReceipt = false;
 setTokenProvider(() => 'test-memory-token');
 vi.stubGlobal('fetch', vi.fn(async (path: string, init: RequestInit = {}) => {
  calls.push({path, init});
  if (path.startsWith('/api/accounts?')) return json({items:[{id:'a1', code:'CAR-1', name:'Test tedarikçi'}]});
  if (path.startsWith('/api/products?')) return json({items:[{id:'p1', code:'STK-1', name:'Test ürün'}]});
  if (path === '/api/purchase-orders' && init.method === 'POST') {
   currentOrder = {...order, status:1};
   return json(currentOrder);
  }
  if (path.startsWith('/api/purchase-orders?')) return json({items:[currentOrder], totalCount:43});
  if (path.startsWith('/api/goods-receipts?')) return json({items:[receipt], totalCount:1});
  if (path === '/api/purchase-orders/' + orderId) return json(currentOrder);
  if (path === '/api/purchase-orders/' + orderId + '/post') {
   currentOrder = {...currentOrder, status:2};
   return json(currentOrder);
  }
  if (path === '/api/goods-receipts' && init.method === 'POST')
   return failReceipt ? json({detail:'Geçici bağlantı sorunu'}, 503) : json(receipt);
  if (path === '/api/goods-receipts/' + receiptId + '/cancel') return json({detail:'Belge değişti'}, 409);
  if (path === '/api/goods-receipts/' + receiptId + '/invoice') return json({id:'draft-invoice'});
  if (path === '/api/goods-receipts/' + receiptId) return json(receipt);
  return json({code:'K-01', name:'Test kartı'});
 }));
});

function InvoiceDestination() {
 const [params] = useSearchParams();
 return <p>Fatura {params.get('documentId')}</p>;
}
function mount(path: string, canWrite = true) {
 render(<MemoryRouter initialEntries={[path]}><Routes>
  <Route path="/orders" element={<ProcurementList kind="orders" canWrite={canWrite}/>}/>
  <Route path="/orders/:id" element={<ProcurementDetail kind="orders" canWrite={canWrite}/>}/>
  <Route path="/orders/receipts" element={<ProcurementList kind="receipts" canWrite={canWrite}/>}/>
  <Route path="/invoices" element={<InvoiceDestination/>}/>
  <Route path="/orders/receipts/:id" element={<ProcurementDetail kind="receipts" canWrite={canWrite}/>}/>
 </Routes></MemoryRouter>);
}

it('paginates and searches via the API, then opens the exact order', async () => {
 mount('/orders');
 await screen.findByRole('link', {name:'SIP-42'});
 await userEvent.click(screen.getByRole('button', {name:'Sonraki'}));
 await waitFor(() => expect(calls.some(call => call.path.includes('page=2'))).toBe(true));
 fireEvent.change(screen.getByLabelText('Belge numarası'), {target:{value:'SIP-42'}});
 await waitFor(() => expect(calls.at(-1)?.path).toContain('page=1&pageSize=20&search=SIP-42'));
 await userEvent.click(await screen.findByRole('link', {name:'SIP-42'}));
 expect(await screen.findByRole('heading', {name:'SIP-42'})).toBeVisible();
});

it('passes the linked order filter and keeps viewer actions read only', async () => {
 mount('/orders/' + orderId, false);
 await screen.findByRole('heading', {name:'SIP-42'});
 expect(screen.queryByRole('button', {name:'Mal kabul yap'})).not.toBeInTheDocument();
 expect(screen.queryByRole('button', {name:'Belgeyi iptal et'})).not.toBeInTheDocument();
 await userEvent.click(screen.getByRole('link', {name:'Bağlı mal kabuller'}));
 expect(await screen.findByRole('link', {name:'MK-42'})).toBeVisible();
 expect(calls.some(call => call.path.includes('purchaseOrderId=' + orderId))).toBe(true);
});

it('posts a draft using its detail RowVersion and refreshes the available actions', async () => {
 currentOrder = {...order, status:1};
 mount('/orders/' + orderId);
 await userEvent.click(await screen.findByRole('button', {name:'Siparişi onayla'}));
 await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', {name:'Siparişi onayla'}));
 expect(await screen.findByRole('button', {name:'Mal kabul yap'})).toBeVisible();
 const post = calls.find(call => call.path.endsWith('/post'))!;
 expect(JSON.parse(String(post.init.body))).toEqual({rowVersion:version});
});

it('retains partial quantities and the idempotency key when retrying the same receipt', async () => {
 failReceipt = true;
 mount('/orders/' + orderId);
 await userEvent.click(await screen.findByRole('button', {name:'Mal kabul yap'}));
 const dialog = within(screen.getByRole('dialog'));
 await userEvent.type(dialog.getByLabelText('Belge numarası'), 'MK-42');
 fireEvent.change(dialog.getByLabelText('Kabul tarihi'), {target:{value:'2026-12-22'}});
 const amount = dialog.getByLabelText('Kabul miktarı · 1');
 expect(amount).toHaveAttribute('max', '6');
 await userEvent.type(amount, '2.5');
 await userEvent.click(dialog.getByRole('button', {name:'Mal kabulü kaydet'}));
 expect(await dialog.findByRole('alert')).toHaveTextContent('Geçici bağlantı sorunu');
 expect(amount).toHaveValue(2.5);
 failReceipt = false;
 await userEvent.click(dialog.getByRole('button', {name:'Mal kabulü kaydet'}));
 expect(await screen.findByRole('heading', {name:'MK-42'})).toBeVisible();
 const bodies = calls.filter(call => call.path === '/api/goods-receipts' && call.init.method === 'POST').map(call =>
  JSON.parse(String(call.init.body)));
 expect(bodies).toHaveLength(2);
 expect(bodies[0]).toEqual(bodies[1]);
 expect(bodies[0]).toMatchObject({
  purchaseOrderId:orderId,
  items:[{purchaseOrderItemId:'line-1', quantity:2.5}],
  idempotencyKey:expect.any(String)
 });
});


it('reports a cancellation version conflict and explicitly reloads the document', async () => {
 mount('/orders/receipts/' + receiptId);
 await userEvent.click(await screen.findByRole('button', {name:'Belgeyi iptal et'}));
 const dialog = within(screen.getByRole('dialog'));
 await userEvent.click(dialog.getByRole('button', {name:'İptali onayla'}));
 expect(await dialog.findByRole('alert')).toHaveTextContent('Belge değişti');
 const write = calls.find(call => call.path.endsWith('/cancel'))!;
 expect(JSON.parse(String(write.init.body))).toEqual({rowVersion:version});
 await userEvent.click(dialog.getByRole('button', {name:'Belgeyi yenile'}));
 await screen.findByRole('heading', {name:'MK-42'});
 expect(calls.filter(call => call.path === '/api/goods-receipts/' + receiptId)).toHaveLength(2);
});

it('creates a linked invoice draft and opens its existing detail route', async () => {
 mount('/orders/receipts/' + receiptId);
 await userEvent.click(await screen.findByRole('button', {name:'Fatura taslağı oluştur'}));
 const dialog = within(screen.getByRole('dialog'));
 await userEvent.type(dialog.getByLabelText('Belge numarası'), 'FAT-42');
 fireEvent.change(dialog.getByLabelText('Fatura tarihi'), {target:{value:'2026-12-22'}});
 await userEvent.click(dialog.getByRole('button', {name:'Taslağı oluştur'}));
 expect(await screen.findByText('Fatura draft-invoice')).toBeVisible();
 const write = calls.find(call => call.path.endsWith('/invoice'))!;
 expect(JSON.parse(String(write.init.body))).toMatchObject({number:'FAT-42', idempotencyKey:expect.any(String)});
});

it('creates a draft with the selected supplier and product, then opens the detail', async () => {
 mount('/orders');
 await userEvent.click(screen.getByRole('button', {name:'Yeni sipariş'}));
 const dialog = within(screen.getByRole('dialog'));
 await userEvent.type(dialog.getByLabelText('Belge numarası'), 'SIP-42');
 fireEvent.change(dialog.getByLabelText('Beklenen teslim tarihi'), {target:{value:'2026-12-22'}});
 await dialog.findByRole('option', {name:'CAR-1 · Test tedarikçi'});
 await dialog.findByRole('option', {name:'STK-1 · Test ürün'});
 await userEvent.selectOptions(dialog.getByLabelText('Tedarikçi cari hesabı', {exact:true}), 'a1');
 await userEvent.selectOptions(dialog.getByLabelText('Ürün 1', {exact:true}), 'p1');
 await userEvent.click(dialog.getByRole('button', {name:'Taslağı oluştur'}));
 expect(await screen.findByRole('heading', {name:'SIP-42'})).toBeVisible();
 const write = calls.find(call => call.path === '/api/purchase-orders' && call.init.method === 'POST')!;
 expect(JSON.parse(String(write.init.body))).toMatchObject({
  number:'SIP-42',
  accountId:'a1',
  items:[{productId:'p1', quantity:1, unitPrice:0, taxRate:0}]
 });
});

it('panodaki yeni sipariş bağlantısı formu açar, Viewer için açmaz', async () => {
 mount('/orders?new=1');
 expect(await screen.findByRole('heading', {name:'Yeni satın alma siparişi'})).toBeVisible();
 await userEvent.click(screen.getByRole('button', {name:'Vazgeç'}));
 expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
});
it('Viewer yeni sipariş bağlantısıyla yalnızca listeyi görür', async () => {
 mount('/orders?new=1', false);
 await screen.findByRole('link', {name:'SIP-42'});
 expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
});
