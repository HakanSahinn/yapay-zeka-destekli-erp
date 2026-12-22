import {beforeEach,expect,it,vi} from 'vitest';
import {api,setTokenProvider} from './api';

const ok=()=>new Response(JSON.stringify({ok:true}),{headers:{'Content-Type':'application/json'}});
const sent=()=>vi.mocked(globalThis.fetch).mock.calls.map(call=>new Headers(call[1]?.headers).get('Authorization'));
let expired=vi.fn<()=>void>();

beforeEach(()=>{
 vi.stubGlobal('fetch',vi.fn(async()=>ok()));
 expired=vi.fn<()=>void>();
 window.addEventListener('erp-expired',expired);
 return ()=>window.removeEventListener('erp-expired',expired);
});

it('süresi dolan erişim anahtarını yenileyip isteği sürdürür',async()=>{
 setTokenProvider(()=>undefined,async()=>'renewed-token');
 await expect(api('/products')).resolves.toEqual({ok:true});
 expect(sent()).toEqual(['Bearer renewed-token']);
 expect(expired).not.toHaveBeenCalled();
});

it('eş zamanlı istekler tek bir yenileme kullanır',async()=>{
 const renew=vi.fn(async()=>'renewed-token');
 setTokenProvider(()=>undefined,renew);
 await Promise.all([api('/products'),api('/accounts'),api('/invoices')]);
 expect(renew).toHaveBeenCalledOnce();
 expect(sent()).toEqual(Array(3).fill('Bearer renewed-token'));
});

it('oturum gerçekten bittiyse istek göndermeden oturum sonunu bildirir',async()=>{
 setTokenProvider(()=>undefined,async()=>undefined);
 await expect(api('/products')).rejects.toMatchObject({status:401});
 expect(globalThis.fetch).not.toHaveBeenCalled();
 expect(expired).toHaveBeenCalledOnce();
});

it('kimlik sunucusuna ulaşılamazsa kullanıcıyı oturumdan atmaz',async()=>{
 setTokenProvider(()=>undefined,async()=>{throw new TypeError('network');});
 await expect(api('/products')).rejects.toMatchObject({status:503});
 expect(expired).not.toHaveBeenCalled();
});
