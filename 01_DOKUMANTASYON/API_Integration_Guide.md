# Güncel API istemcisi ve frontend bağlantıları

`06_FRONTEND/src/services.ts` içindeki `erp` nesnesi, [OpenAPI sözleşmesinin](OpenApi.v1.json) 57 operasyonunu tipli metotlar halinde sunar. 79 şema, path/query/body ve yanıt tipleri `src/generated/api-contract.ts` içinde üretilir. Yeni npm/NuGet/Python bağımlılığı gerektirmez. Sunucuda rol ve tenant doğrulaması esastır; istemci yetki sınırı değildir.

## Kullanım

```typescript
import {erp,type Schemas} from './services';

const products=await erp.listProducts({query:{page:1,pageSize:25,criticalOnly:false}});
const accountStatement=await erp.getAccountStatementV2({path:{id:accountId},query:{pageSize:25}});
const stockStatement=await erp.getStockStatementV2({path:{id:productId}});
const plan=await erp.suggestMrpFromOrders({body:{items:[{productId,leadTimeDays:7}]}});
const order: Schemas['OrderView']=await erp.getPurchaseOrder({path:{id:orderId}});
await erp.postPurchaseOrder({path:{id:order.id},body:{rowVersion:order.rowVersion}},{reason:'Sipariş doğrulandı'});
```

`erp` içinde session, ürün/cari, fatura, cash-transactions, purchase-orders, goods-receipts, v2 ekstre, manuel/açık sipariş MRP, allocation, vade/açık fatura, dönem, audit ve liveness/readiness metotları vardır. Tam metot adları `operations` anahtarlarından ve TypeScript otomatik tamamlamasından okunabilir. Eski v1 ekstre metotları sözleşmede uyumluluk için vardır; yeni ekranlarda v2 kullanılır.

Yazma body'leri sözleşmedeki DTO biçimini kullanır. `rowVersion` base64 metindir; sayı veya tarih gibi dönüştürülmez. Aynı amaçlanan işlemin tekrarında aynı idempotencyKey ve body korunur. İstemci yeni anahtar üretmez ve yazmaları otomatik tekrar etmez. Kapalı dönem veya409 durumunda güncel kaydı tekrar okuyup kullanıcı kararını alın.

## Taşıma, hata ve iptal

Doğrulanmış OIDC oturumu token sağlayıcısına `setTokenProvider` ile bağlanır. Bearer token yalnızca bellektedir; cookie gönderilmez. Liveness/readiness anonimdir ve Authorization göndermez. Hedef aynı origin altında API/health yollarıyla sınırlıdır; otomatik redirect izlenmez.

`RequestOptions` alanları `signal`, `reason` ve `timeoutMs` içerir. Gerekçe en fazla500 karakterdir ve `X-Change-Reason` olarak gider. Varsayılan zaman sınırı70 saniyedir; model işlemleri sunucunun mevcut zaman sınırına da tabidir. Ekrandan ayrılınca istek AbortSignal ile iptal edilir. İptal, oturum sonu olarak değerlendirilmez.

`ApiError.status` HTTP durumunu; ağ hatasında0, zaman sınırında504 değerini taşır. `traceId`, yanıttaki X-Trace-Id veya problem traceId alanıdır; `retryAfter` varsa korunur. Bozuk başarılı JSON502 olarak reddedilir.400/401/403/404/409/422/429/502/503 için açıklamalar vardır.401 oturumu uygulamaya bildirir. Ağ/zaman aşımı yazmanın başarısız olduğunu kanıtlamaz; tekrar göndermeden kaydı kontrol edin. Hata nesnesini loglarken token/body/parola yazmayın.

React okuma işlemleri `components.tsx` içindeki `useEndpoint` ile yapılır. Operasyonun response tipi otomatik türetilir; query/path değiştiğinde önceki istek iptal edilir. Yazmalar `erp` metotlarını çağırır; `useAction` çift gönderimi engeller. Mevcut generic `api` yardımcıları geriye uyumluluk için aynı taşıma katmanını kullanır.

## Mevcut ekranlardaki değişiklikler

- Oturum, genel bakış, kart listeleri/detay/bakım ve fatura listesi/detay/yazma işlemleri tipli istemciye bağlandı.
- Cari/stok ekstreleri v2 kullanır. Fatura, tahsilat/ödeme ve mal kabul kaynak numarası/türü görünür. Fatura bağlantısı ilgili detay penceresini açar.
- MRP varsayılan olarak açık satın alma siparişlerini kullanır. Planlayıcı beyanı ayrıca seçilebilir; manuel giriş açık siparişlere eklenip çift sayılmaz.
- Mal kabul bağlantılı fatura taslağına satır düzenleme sunulmaz; onayın stok girişini tekrarlamayacağı açıklanır.

Sipariş, mal kabul, tahsilat/ödeme, eşleme, vade, dönem ve işlem geçmişi ekranları da aynı istemciyi kullanır.

## Yenileme ve doğrulama

Proje kökünde:

```powershell
& .\04_AI_MODULE\.venv\Scripts\python.exe .\01_DOKUMANTASYON\generate_openapi.py
& .\04_AI_MODULE\.venv\Scripts\python.exe .\01_DOKUMANTASYON\generate_api_client.py
& .\04_AI_MODULE\.venv\Scripts\python.exe .\01_DOKUMANTASYON\generate_api_client.py --check
.\01_DOKUMANTASYON\run_general_checks.ps1
```

Üretim deterministiktir; `--check` sözleşmeyle istemci farklıysa başarısız olur. Genel/CI regresyonu bu kontrolü içerir. Sözleşmedeki gerçek route/DTO karşılığı backend testleriyle de doğrulanır.

Normal frontend testlerinde gerçek kimlik bilgisi gerektiren `live-api.test.ts` bilinçli olarak atlanır. Genel koşucu, ortam açıkken `check_live_api_client.py` ile gerçek üç rol JWT'lerini bellekte alır, ayrı GUID LocalDB + API/AI süreçlerini başlatır ve aynı TypeScript istemcisini gerçek HTTP üzerinden test eder. Sertifika/hostname doğrulaması kapatılmaz; yalnızca yerel geliştirme sertifikası Node test sürecine eklenir. Test sonunda DB silinir, kalıcı demo satır hashleri ve servis PID'leri değişmemiş olmalıdır. Bu jsdom/HTTP istemci kontrolüdür; tam tarayıcı ekran tıklama testi değildir.

Güncel sonuçlar [düzeltme raporundadır](Duzeltme_Raporu.md).
