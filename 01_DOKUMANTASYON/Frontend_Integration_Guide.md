# Rota ERP frontend entegrasyon rehberi

Bu rehber temel .NET API davranışını açıklar. Güncel 1.7.0 sözleşmesi 57 operasyon içerir; sipariş/mal kabul, ödeme eşleme, vade, dönem ve audit akışları [backend rehberinde](Professionalization_Runbook.md) tamamlanır. Cari için `/api/v2/accounts/{id}/statement`, stok için `/api/v2/products/{id}/movements` kullanın. `InvoiceView.goodsReceiptId` nullable bağlantı alanıdır. Audit okuma ve dönem kapanışı yalnızca Admin rolüne açıktır. Ürün ve cari kartı silme (`DELETE`) ile kritik stok alarmları (`/api/stock-alerts`) 1.6.0 ile eklendi. 1.7.0 ile panoya aylık satışlar, açık alacak ve borç, vadesi geçenler ve taslak sayısı; ürün listesine son 30 günlük satış ortalaması ve stok seyri; ikmal önerisine son satışlar geldi. Makine tarafından okunabilir sözleşme [OpenApi.v1.json](OpenApi.v1.json); REST istemcisi örnekleri [Api_Examples.http](Api_Examples.http). Sözleşme, [OpenAPI 3.0.3](https://spec.openapis.org/oas/v3.0.3) biçimindedir ve Swagger UI bağımlılığı içermez.

## Sözleşmeyi açma ve yenileme

Yerel geliştirme ortamında `https://localhost:7043/openapi/v1.json` kullanılabilir. Bağımsız API kurulumunda `ApiDocs__Enabled=true` verilmedikçe endpoint yoktur. JSON uygulama assembly'sine gömülür, dotnet publish ile birlikte taşınır; çalışma anında proje dizinine ihtiyaç duymaz. Doküman anonim okunabilir; iş endpoint'lerinin yetkisi değişmez. Python servisi ve UI yapılandırması ayrı sözleşmelerdir.

Kaynak güncelleme: proje kökünde `04_AI_MODULE/.venv/Scripts/python.exe 01_DOKUMANTASYON/generate_openapi.py`, ardından backend'i yeniden derleyin. Üreteç endpoint'leri otomatik keşfetmez; gözden geçirilmiş bir sözleşme kaynağıdır. Phase10Checks, route/metot/yetki/body/query ve DTO değişikliklerinin belgeyi eskiltmesini denetler. Yeni endpoint eklenirken üreteç ve test de güncellenmelidir.

## Kimlik, tenant ve roller

Yerel base URL `https://localhost:7043`; istekler `/api/...` altına gider. ERP API'sine `Authorization: Bearer <access_token>` gönderin. Parola, Keycloak yönetici bilgisi veya AI tenant servis anahtarı göndermeyin. Token issuer/audience/imza/süre doğrulamasından geçer. `sub` ve `tenant_id` sıfır olmayan GUID olmalıdır. Tenant body/query/header'dan seçilmez; JWT kimliğinden alınır.

| İşlem | Admin | Operator | Viewer |
|---|---|---|---|
| Session, liste, detay, ekstre, overview | Evet | Evet | Evet |
| Ürün/cari oluştur ve güncelle | Evet | Evet | Hayır |
| Fatura oluştur/düzenle/onayla/iptal | Evet | Evet | Hayır |
| MRP POST önerisi | Evet | Evet | Hayır |

İlk doğrulanmış profil için `GET /api/session`: subject, name, tenantId, roles. Gizli bir giriş/token üretim endpoint'i yoktur. Mevcut SPA, `erp-web` public client, authorization code + S256 PKCE ile Keycloak'a gider; access/ID token'ları JavaScript belleğinde tutar. Yenilemede tekrar giriş, süre dolumunda yeniden oturum gerekir. Token'ı kalıcı tarayıcı deposuna taşımak bu rehberin önerisi değildir.

Mevcut API cookie ile kimlik doğrulamaz. Mevcut dağıtım aynı origin'dir; farklı geliştirme origin'ine geniş CORS izni tanımlı değildir. Ayrı frontend sunucusu için kontrollü origin ve OIDC callback yapılandırması ayrıca ele alınmalıdır.

## Endpoint özeti

| Metot ve yol | İstek/yanıt |
|---|---|
| GET /health/live | Anonim; yalnızca process liveness, bağımlılık readiness değildir. |
| GET /api/session | Doğrulanmış profil |
| GET /api/products, /api/accounts, /api/invoices | PageResult |
| GET /api/products/{id}, /api/accounts/{id}, /api/invoices/{id} | Kart/fatura detayı |
| POST /api/products, /api/accounts | ProductWrite / AccountWrite → kart |
| PUT /api/products/{id}, /api/accounts/{id} | `{value: ..., rowVersion: ...}` → güncel kart |
| POST /api/invoices | InvoiceWrite → taslak |
| PUT /api/invoices/{id} | `{value: InvoiceWrite, rowVersion: ...}` → güncel taslak |
| POST /api/invoices/{id}/post, /cancel | `{rowVersion: ...}` → güncel fatura |
| GET /api/products/{id}/movements | Stok ekstresi |
| GET /api/accounts/{id}/statement | Cari ekstresi |
| GET /api/overview | Sayılar, onaylı işlem toplamları, cari borç/alacak özetleri |
| POST /api/mrp/suggestions | MrpRequest → salt okunur öneri |

Oluşturma dahil başarılı işlemler **200 OK** ve JSON döndürür; 201 veya Location başlığı beklemeyin. Liste ve DTO alanları camelCase'tir. Silme, genel PATCH, tahsilat, sipariş veya otomatik MRP-fatura endpoint'i mevcut v1'de yoktur. Şemada olmayan finansal alanları göndererek stok/bakiye değiştiremezsiniz. Bilinmeyen JSON alanlarının reddedildiğini varsaymayın; mevcut binding ek alanları yok sayabilir.

## Sayfalama ve filtreler

`page=1`, `pageSize=25`; pageSize 1–100. Yanıt `{items,page,pageSize,totalCount}`; totalCount bütün filtrelenmiş sonucun sayısıdır. Sayfa başlangıcı 1; boş sonuç veya son sayfanın ötesi boş items döndürebilir. Sayfa/boyut kombinasyonunun Skip değeri int kapasitesini aşamaz. Arama en çok 200 karakter; kod/ad, faturada numara/cari adında contains aramasıdır. SQL collation büyük/küçük harf davranışını belirler; tam metin/ranking araması değildir.

| Liste | sort değerleri | Ek filtre |
|---|---|---|
| products | code, name, stock, criticalStock | criticalOnly=true: stok ≤ kritik; false: stok > kritik; gönderilmezse tümü |
| accounts | code, name, balance | — |
| invoices | number, date, total, status | accountId, type, status, from, to |

Varsayılan sort ürün/cari için code, fatura için date; `desc=false`. Eşit değerlerde Id ile artan bağ kırılır. Liste count ve sayfa sorguları ayrı READ COMMITTED okumalarıdır; canlı güncellemede bunları tek anın snapshot'ı saymayın. Ekstre ve overview kısa SERIALIZABLE okuma kullanır.

Ekstrede page/pageSize/from/to vardır; hareketler OccurredAt ardından Id artan sıralanır. `opening` başlangıçtan önceki toplamdır; from yoksa 0. `change` tüm seçili dönemin net hareketi, `closing=opening+change`; yalnızca sayfadaki hareketleri toplayarak kapanış hesaplamayın. Delta işareti stokta giriş +/çıkış −, caride borç +/alacak −. reversalOfId doluysa ters kayıttır.

## Tarih ve sayı sözleşmesi

Tarih-saatleri ISO 8601 ve açık timezone ile gönderin: `2026-11-22T00:00:00+03:00` veya UTC `Z`. Query string'deki `+` karakterini URLSearchParams ile kodlayın. `from` dahil, `to` hariç; ikisi varsa from < to. Bir günü sorgulamak için o günün yerel gece yarısından sonraki günün gece yarısına aralık kurup UTC'ye çevirin. Fatura filtreleri InvoiceDate'e, ekstre filtreleri hareket OccurredAt'e uygulanır; bunlar aynı tarih olmak zorunda değildir. MRP planningDate UTC takvim günüdür, DateOnly `YYYY-MM-DD` döner.

InvoiceType JSON: **1 Satış, 2 Satın alma**. InvoiceStatus: **1 Taslak, 2 Onaylı, 3 İptal**. JSON enum adlarını string olarak göndermeyin; query filtrelerinde de sayısal biçimi kullanın.

Backend decimal kullanır; miktar/birim fiyat 4, parasal sonuç 2, vergi oranı 2 ondalık. Miktar (0, 1e9], birim fiyat [0,1e9], vergi [0,100]. Formda virgüllü yerel gösterimi JSON'a string olarak taşımayın. JSON sayıları ve JavaScript Number özellikle büyük parasal değerlerde hassasiyet kaybedebilir; resmi hesap backend sonucudur. Yeni frontend için decimal gösterim/hesap stratejisini ayrıca seçin; şu an yeni kütüphane eklenmedi.

Fatura satırı neti quantity × unitPrice üzerinden 2 basamağa, vergi yuvarlanmış net üzerinden 2 basamağa MidpointRounding.AwayFromZero ile yuvarlanır. Fatura toplamı satır sonuçlarının toplamıdır. Kullanıcı arayüzündeki geçici hesabı kesin mali toplam saymayın.

`rowVersion` tam 8 byte'ın **base64 string** gösterimidir; örnek `AAAAAAAAAAE=`. Sayı/tarih gibi yorumlamayın, kendiniz üretmeyin veya artırmayın. GET/POST/PUT yanıtından geldiği gibi bir sonraki değişiklikte gönderin. Ürün/cari/fatura düzenlemesinde `{value: ..., rowVersion: ...}` zarfı; onay/iptalde yalnızca `{rowVersion: ...}` kullanılır. HTTP If-Match/ETag tabanlı bir sözleşme yoktur.

## Fatura yaşam döngüsü ve idempotency

Taslak stok/cari etkilemez; PUT bütün satırları tek transaction'da değiştirir. Onay stok/cari hareketlerini ve özetlerini birlikte yazar. İptal kayıt silmez; onaylıysa ters hareket üretir. Onaylı/iptal faturanın mali içeriği düzenlenemez. Fatura 1–500 satır içerir.

`idempotencyKey`, oluşturma body alanıdır; header değildir. Tenant içinde benzersizdir. Aynı key ve aynı payload aynı faturayı döndürür; farklı payload 409. Tek kullanıcı işlemi için istemcide bir kez oluşturup ağ belirsizliğinde aynı payload/key ile tekrar kullanın. Taslak PUT işleminde oluşturma anahtarı korunmalıdır. Taslak değiştikten sonra eski oluşturma payload'ının yeniden gönderilmesi yeni taslak içeriğiyle çakışabilir. Kart POST işlemlerinde bu idempotency mekanizması yoktur.

Onay/iptal sonrasında yanıtın güncel rowVersion'ını kullanın. Aynı durumdaki tekrar bazı akışlarda aynı kaydı döndürebilir; eski sürümle kör tekrar garantisi vermeyin. 409 sonrasında GET ile gerçek durumu okuyup kullanıcıya karar verdirin. Ağ hatasında yeni anahtarla ikinci fatura yaratmadan önce mevcut işlemi sorgulayın.

## Hatalar ve yeniden deneme

| Durum | Frontend davranışı |
|---|---|
| 400 | Alanları/filtreleri düzeltin; kör tekrar etmeyin. |
| 401 | Access token geçersiz/eksik/süresi dolmuş; oturumu sonlandırıp yeniden giriş isteyin. |
| 403 | Rol veya tenant/subject claim koşulları sağlanmıyor; yazma denemeyin. |
| 404 | Tenant'a görünür kayıt yok veya route/GUID biçimi eşleşmiyor. |
| 409 | Sürüm, kod/idempotency, durum, stok veya transaction çakışması; güncel durumu yükleyin. |
| 422 | Tahmin için yeterli/geçerli geçmiş yok; başarılı sıfır talep gibi göstermeyin. |
| 502 | AI yanıtı/sözleşmesi geçersiz; kullanıcıya hata gösterin. |
| 503 | AI yapılandırması/ulaşım/meşgul/zaman sınırı; kontrollü tekrar seçeneği sunun. |
| 500 | Genel sunucu hatası; varsa traceId ile destek kaydı oluşturun. |

Business/validation hataları `application/problem+json`, title/status/detail/traceId içerebilir. Kimlik doğrulama, model binding, yanlış Content-Type, routing veya sunucu katmanı hatalarında JSON gelmeyebilir; boş gövde ve farklı durum kodlarını da yönetin. Her başarısız yanıt için koşulsuz `response.json()` çağırmayın. Stack trace veya SQL hatası kullanıcıya basılmaz. MRP'de otomatik retry yok; işlemleri üst üste göndermeyin. AbortController ile terk edilmiş ekran okumalarını iptal edin; sunucuya ulaştıktan sonra iptal edilen yazmanın kesinlikle geri alındığını varsaymayın.

## MRP kullanım ayrıntısı

En çok 10 farklı productId; leadTimeDays 1–30; confirmedIncomingQuantity 0–1e12 ve en çok 4 basamak. Mevcut stok ve kritik stok sunucudan alınır. Öneri `ceil4(max(0, demand + safety − current − incoming))`. Teyitli giriş bu uçta planlayıcı girdisidir; açık siparişlerden hesaplanması için `/api/mrp/from-orders` kullanılır. Test MAE, referans MAE ve modelUnderperformsBaseline bilgilerini görünür tutun. Sentetik başarıyı gerçek işletme başarısı olarak etiketlemeyin. Öneri hiçbir sipariş/fatura/hareket oluşturmaz.

## Doğrulama

`01_DOKUMANTASYON/run_general_checks.ps1` bütün mevcut kontrollerle sözleşme kontrollerini birlikte çalıştırır. Phase10Checks JSON tür/alanları, route/metot/rol ve temsilî gerçek HTTP yanıtlarını sınar; bağımsız tam kapsamlı bir OpenAPI validator veya tüm girdi kombinasyonlarının ispatı değildir. Dokümanın varsayılan kapalı oluşu da test edilir. Kopyalanmış secret veya canlı token içeren API örneklerini depoya eklemeyin.

## Sipariş, ödeme ve dönem uçları

Güncel sözleşme OpenApi.v1.json içindedir. Sipariş/mal kabul, ödeme eşleme/vade, dönem ve audit endpoint detayları Professionalization_Runbook.md dosyasındadır. InvoiceView.goodsReceiptId nullable eklenmiştir; doluysa stok mal kabul tarafından yönetilir ve fatura satırı düzenlenemez. Cari için /api/v2/accounts/{id}/statement, stok için /api/v2/products/{id}/movements kullanın; yeni kaynak geçmişinde eski endpoint açıklayıcı 409 döndürür. Admin dışındaki roller audit ve dönem kapanışına erişemez.

## Hazır TypeScript istemcisi

57 operasyonun tamamı için `06_FRONTEND/src/services.ts` içindeki `erp` kullanılır; tipler sözleşmeden üretilir. Mevcut ekranlar v2 ekstre/açık sipariş MRP dahil bu istemciye bağlandı. [Kullanım ve test rehberi](API_Integration_Guide.md), [güncel test sonucu](Duzeltme_Raporu.md).
