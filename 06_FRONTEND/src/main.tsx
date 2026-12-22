import React from 'react';
import ReactDOM from 'react-dom/client';
import {BrowserRouter} from 'react-router-dom';
const App=React.lazy(()=>import('./App').then(module=>({default:module.App})));
import './theme.css';
import {DesignPreview} from './DesignPreview';
// Yan paneller sayfa kaydırmasını kilitlerken küçük bir stil ekler. Sunucunun ürettiği tek kullanımlık
// anahtar, bu stilin sıkı içerik güvenliği politikasını gevşetmeden çalışmasını sağlar.
const nonce=document.querySelector<HTMLMetaElement>('meta[name="csp-nonce"]')?.content;
if(nonce)Object.assign(globalThis,{__webpack_nonce__:nonce});
ReactDOM.createRoot(document.getElementById('root')!).render(<React.StrictMode>
 <BrowserRouter>
  {(location.pathname==='/design'||location.pathname.startsWith('/design/')||(import.meta.env.DEV&&location.pathname==='/'))
   ?<DesignPreview/>
   :<React.Suspense fallback={<div role="status" className="grid min-h-dvh place-items-center text-ink-3">Rota ERP yükleniyor…</div>}><App/></React.Suspense>}
 </BrowserRouter>
</React.StrictMode>);
