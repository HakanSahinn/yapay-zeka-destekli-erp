# Rota ERP Proje İnceleme Raporu

İşlevler mimari güvenilirlik ve frontend teslimi

22 Kasım 2026 · Europe/Istanbul

> Bu rapor 22 Kasım 2026 tarihindeki durumu anlatır ve değiştirilmeden saklanır. O tarihten sonra satın alma, mal kabul ve finans ekranları, otomatik kritik stok alarmı ve kart silme eklendi; tablo, işlem ve test sayıları ile model sonuçları değişti. Güncel durum için SRS_Gereksinim_Dokumani.pdf ve Duzeltme_Raporu.md dosyalarına bakın.

## 1 Yönetici değerlendirmesi

Rota ERP; ürün stoklarını, müşteri ve tedarikçi hesaplarını, faturaları, tahsilat ve ödemeleri, satın alma siparişlerini ve mal kabullerini aynı veri bütünlüğü kuralları altında yöneten bir ERP uygulamasıdır. Geçmiş satışlardan gelecek satış miktarını tahmin eden ayrı bir Python servisini, stok ikmal kararına yardımcı olacak şekilde iş akışına bağlar.

Yerel geliştirme kapsamındaki backend, veritabanı, gerçek kimlik doğrulama, API sözleşmesi ve tipli istemci tamamlanmıştır. Mevcut React ekranları bu istemciyi kullanmaktadır. Yeni satın alma, mal kabul, tahsilat/ödeme, eşleme, vade, audit ve dönem ekranları frontend çalışmasına bırakılmıştır. Bu rapor hem projeyi anlamak hem de frontend geliştirirken güvenli işlem sınırlarını görmek için hazırlanmıştır.

| Teslim unsuru | Durum |
| --- | --- |
| İş API ve kalıcı demo | Ana proje klasöründe çalışıyor |
| SQL şeması | 15 iş tablosu ve 4 uygulanmış migration |
| API sözleşmesi | 48 operasyon ve 63 şema |
| Tipli TypeScript istemcisi | 48 operasyon için üretilmiş tipler ve çağrılar |
| Genel regresyon | 455 başarılı kontrol |
| Gerçek istemci akışı | Ayrıca 1 geniş JWT HTTP SQL Python testi başarılı |
| Yeni modül ekranları | Frontend geliştirmesi bekleniyor |

Bu teslim yerel demo ve geliştirme ortamı için doğrulanmıştır. Üretim sunucusu, gerçek işletme verisiyle model başarısı, cihaz dışı yedekleme ve ikinci fiziksel makine doğrulaması bu kabulün içinde değildir. Bunlar frontend eksikliği olarak değil, gerçek kullanıma geçiş koşulları olarak değerlendirilmelidir.

Ana proje yolu PROJE_KLASORU; ERP adresi https://localhost:7043. Rapor tarihi 22 Kasım 2026, saat dilimi Europe/Istanbul. Güncel test zamanları ve sonuçları test bölümünde ayrıca verilmiştir.

## 2 Proje ne işe yarar

### İşletmede çözdüğü problem

Bir işletmede ürün miktarı, satış faturası ve müşteri borcu ayrı kaydedildiğinde aralarında tutarsızlık oluşabilir. Rota ERP, bir belgenin stok ve cari etkisini tek işleme bağlar. Fatura onaylanmadan gerçek stok veya bakiye değişmez; onayda hareketler ve özetler birlikte yazılır. İptalde kayıt silmek yerine ters hareket bırakılır. Böylece mevcut rakamın hangi belgelerden oluştuğu incelenebilir.

Satın alma süreci fiziksel teslim ile finansal borcu ayırır. Sipariş tedarik planını gösterir; mal kabul depoya giren miktarı gösterir; alış faturası tedarikçiye olan mali yükümlülüğü oluşturur. Bu ayrım kısmi teslimleri, henüz faturalanmamış kabulleri ve faturanın stok girişini yanlışlıkla ikinci kez artırmasını yönetmek için önemlidir.

### Kimler hangi amaçla kullanır

| Kullanıcı | Temel ihtiyaç |
| --- | --- |
| Operasyon sorumlusu | Kartlar, fatura, sipariş ve mal kabul işlemleri |
| Finans sorumlusu | Tahsilat/ödeme, eşleme, açık fatura ve vade takibi |
| Yönetici | Özetler, denetim geçmişi ve dönem kontrolü |
| Planlamacı | Stok, beklenen giriş ve tahminle ikmal önerisi |
| Frontend geliştiricisi | Sözleşmesi ve istemcisi hazır iş akışlarına ekran oluşturma |

### Bilerek sınırlandırılan kapsam

Sistem tek depo, tek para birimi ve temel stok birimi için tasarlanmıştır. Tam muhasebe, e Fatura mevzuat entegrasyonu, banka bağlantısı, çoklu döviz, çoklu depo, üretim reçetesi ve malzeme patlatma içermez. MRP adı burada stok ikmal önerisini ifade eder. Yasal muhasebe veya üretim planlama ürününün bütün yeteneklerinin bulunduğu düşünülmemelidir.

Yapay zekâ satın alma kararı vermez ve kendiliğinden sipariş oluşturmaz. Kullanıcının inceleyeceği bir miktar önerir. Tarihsel satış, gerçek talebin gözlenebilen kısmıdır; stok yokluğu nedeniyle kaçırılan satışlar mevcut veriden ölçülemez.

## 3 Modüller ve iş yetenekleri

| Modül | Backend davranışı | Ekran durumu |
| --- | --- | --- |
| Ürün ve cari | Kart, liste, arama, sıralama, sürümlü güncelleme | Mevcut |
| Fatura | Taslak, düzenleme, onay, iptal ve ters hareket | Mevcut |
| Stok ve cari ekstre | Kaynak türleriyle v2 hareket dökümü | Mevcut |
| Satın alma | Sipariş, onay, kalan teslim ve iptal | Yeni ekran gerekli |
| Mal kabul | Kısmi giriş ve kabulden alış faturası | Yeni ekran gerekli |
| Tahsilat ve ödeme | Taslak, düzenleme, onay ve ters kayıt | Yeni ekran gerekli |
| Eşleme ve vade | Fatura ödeme ilişkisi, açık tutar ve gecikme | Yeni ekran gerekli |
| Denetim ve dönem | Admin audit ve geçmiş gün kapatma | Yeni ekran gerekli |
| Planlama | Manuel veya açık sipariş tabanlı MRP | Mevcut temel ekran |
| İşletim | Health, log, trace, yedek ve restore araçları | Komut satırı araçları |

Liste uçları sayfalama ve tanımlı filtrelerle çalışır. Bütün veriyi tarayıcıya alıp frontend üzerinde filtreleme beklenmez. Kartların stok ve bakiye özetleri form alanı olarak yazılamaz; bunları değiştiren otorite iş servisleri ve hareket kayıtlarıdır.

Kart, belge ve hareketlerin tenant ilişkisi korunur. Aynı ürün veya cari farklı firmalarda aynı kimlikle ilişkilendirilemez. Belge durumları ve kaynak bağlantıları sunucuda doğrulandığı için bir düğmeyi gizlemek güvenlik mekanizması yerine geçmez.

Yeni ekranların iş kurallarını yeniden hesaplaması gerekmez. Örneğin açık faturanın kalan tutarı, siparişin kalan miktarı ve MRP sonucu API tarafından hesaplanır. Frontend bu sonuçları gösterir ve kullanıcının bir sonraki komutunu gönderir. Bu yaklaşım farklı ekranların farklı finansal sonuç üretmesini önler.

## 4 Sistem mimarisi

Uygulama, katmanlı bir .NET iş sistemi ile ayrı çalışan bir Python tahmin servisinden oluşur. Backend içindeki modüller aynı ilişkisel veritabanını ve transaction sınırını kullanır. Bu nedenle bütün backend için dağıtık mikroservis mimarisi iddiası doğru değildir; ayrı tahmin bileşeni olan katmanlı bir uygulamadır.

```mermaid
flowchart LR
 R[React] -->|JWT HTTPS| A[WebAPI ve Business]
 R -->|OIDC PKCE| K[Keycloak]
 A --> D[(EF Core MSSQL)]
 A --> P[Python FastAPI]
 P -->|Günlük satışlar| D
```

| Bileşen | Sorumluluk |
| --- | --- |
| ERP.Entities | Varlıklar, belge durumları ve temel veri modeli |
| ERP.DataAccess | EF Core, tenant filtreleri, FK ve SQL kısıtları, migration |
| ERP.Business | İş kuralları, transaction, fatura/cash/tedarik/finans/MRP servisleri |
| ERP.WebAPI | HTTP uçları, JWT ve rol kontrolü, hata ve gözlemleme sınırı |
| Python FastAPI | Günlük satışları okuma, model seçimi ve 30 günlük tahmin |
| React ve tipli istemci | Oturum, kullanıcı etkileşimi ve API çağrıları |

EF Core DbContext kısa iş işlemlerinin Unit of Work sınırıdır; ek bir genel repository katmanı kullanılmaz. Bir fatura onayında belge, hareket ve özet değişiklikleri aynı SQL transaction içinde tamamlanır. Tahmin gibi daha uzun ağ çağrıları sırasında SQL transaction açık tutulmaz; hesaplama sonunda kullanılan sürümler yeniden doğrulanır.

React aynı HTTPS origin üzerinden sunulur. Kullanıcı Keycloak üzerinde oturum açar, tarayıcı API için Bearer JWT gönderir. Python servis anahtarı tarayıcıya verilmez. Python, backend tarafından tenant için yetkilendirilmiş servis kimliğiyle çağrılır; yerel iletişim yalnızca loopback üzerinden yapılır.

## 5 Veritabanı ve veri sahipliği

SQL Server LocalDB üzerindeki ERP_Development kalıcı demo veritabanıdır. Dört migration uygulanmıştır; testlerde ayrıca model ile migration arasında fark olmadığı doğrulanır. Teslim SQL dosyası aynı test veritabanında iki kez çalıştırılarak tekrar uygulanabilirliği sınanır.

| Tablo grubu | Tablolar | Amaç |
| --- | --- | --- |
| Ana veriler | Products, Accounts | Ürün ve cari kartları ile özetler |
| Faturalar | Invoices, InvoiceItems | Belge başlığı ve sabitlenmiş fiyat/vergi satırları |
| Esas hareketler | StockMovements, AccountMovements | Stok/cari etkisi ve ters kayıtlar |
| Nakit belgeleri | CashTransactions | Tahsilat ve ödeme yaşam döngüsü |
| Sipariş | PurchaseOrders, PurchaseOrderItems | Beklenen teslim ve sipariş satırları |
| Mal kabul | GoodsReceipts, GoodsReceiptItems | Fiilî teslim ve kaynak satırları |
| Finansal kontrol | PaymentAllocations, InvoiceTerms, FinancialControls | Eşleme, vade ve kapanış |
| Denetim | AuditEvents | Aktör, değişen alanlar, gerekçe ve trace |

TenantId ve kaynak kimliklerini kapsayan bileşik yabancı anahtarlar, uygulamanın yanlış firmaya ilişki kurmasını veritabanı düzeyinde de engeller. Hareket kaynağı stok için fatura satırı veya mal kabul satırıdır; cari için fatura veya cash belgesidir. XOR kısıtları tek hareketin iki kaynağa birden bağlanmasını önler. Tek ters kayıt sınırı benzersiz indekslerle desteklenir.

SQL rowversion alanı son değişiklik sürümüdür; kullanıcı tarafından seçilen tarih değildir. Miktar ve birim fiyat decimal(18,4), parasal toplam decimal(18,2) ile saklanır. Finansal hesapların otoritesi backend decimal hesabıdır. Çok büyük değerler JavaScript number ile tam temsil edilemeyebileceğinden frontend tasarımında desteklenen sayı aralığı ayrıca ele alınmalıdır.

CurrentStock hareket miktarlarının toplamına, CurrentBalance cari hareket tutarlarının toplamına eşit olmalıdır. Son kontroller bütün tenant kayıtlarında bu eşitlikleri denetler. Bu mutabakat, yalnızca bir faturanın doğru görünmesinden daha güçlü bir bütünlük kontrolüdür.

## 6 Belge yaşam döngüsü ve işlem güvenliği

```mermaid
flowchart LR
 T[Taslak] --> O[Onaylı]
 O --> I[İptal ve ters kayıt]
```

Taslak belge düzenlenebilir ve stok/cari hareketi üretmez. Onay, iş kurallarını yeniden doğrular ve esas kayıtları üretir. Onaylı belgenin mali içeriği sonradan değiştirilmez. İptal, orijinal hareketi silmeden eşit büyüklükte ters hareket oluşturur. Aynı işlem ikinci kez uygulanarak stok veya bakiye tekrarlanamaz.

| İşlem | Stok | Cari |
| --- | --- | --- |
| Bağımsız alış faturası onayı | Artar | Azalır |
| Satış faturası onayı | Azalır | Artar |
| Tahsilat onayı | Değişmez | Azalır |
| Ödeme onayı | Değişmez | Artar |
| Mal kabul | Artar | Değişmez |
| Mal kabule bağlı alış faturası | Değişmez | Azalır |
| Fatura ödeme eşlemesi | Değişmez | Değişmez |

Pozitif cari tutar borç, negatif tutar alacak işaretidir. Satış müşterinin borcunu artırır; tahsilat bu borcu azaltır. Alış tedarikçiye olan yükümlülüğü negatif yönde gösterir; ödeme sıfıra yaklaştırır. Bunlar tek cari hareket modelinin işaret kurallarıdır; tam çift taraflı muhasebe defteri değildir.

Idempotency anahtarı aynı oluşturma komutunun tekrarlanmasını güvenli kılar. Aynı anahtarla farklı içerik gönderilirse çakışma döner. RowVersion ise başka kullanıcının arada değiştirdiği belgeye eski veriyle yazılmasını engeller. Bu iki mekanizma farklı sorunları çözer ve birlikte kullanılmalıdır.

Negatif stok üretecek onay veya ters kayıt reddedilir. Eşzamanlılık hatasında yalnızca başlık değil bütün transaction geri alınır. HTTP 409 alan frontend güncel belgeyi yeniden okumalı ve kullanıcıya çakışmayı açıklamalıdır. Ağ kesintisinde yazma isteği körlemesine tekrarlanmamalı; işlem sonucu önce mevcut anahtar ve belge üzerinden araştırılmalıdır.

## 7 Satın alma ve finans akışları

### Örnek satın alma

On adet ürün için sipariş açıldığını ve siparişin onaylandığını düşünelim. İlk teslimde altı adet kabul edilirse stok altı artar; siparişte dört adet kalan görünür. Kalan dört adet dışında yeni mal kabul yapılamaz. Siparişteki fiyat ve vergi, kabulden oluşturulan alış faturası taslağına taşınır. Bu fatura onaylandığında yalnızca cari etki doğar; altı adet stok ikinci kez eklenmez.

Aktif bağlı faturası olan mal kabul iptal edilemez. Güvenli geri alma sırası önce aktif ödeme eşlemelerini çözmek, bağlı faturayı iptal etmek, mal kabulü iptal etmek ve son olarak uygunsa siparişi iptal etmektir. Kabul edilen stok sonradan satılmışsa, stok eksiye düşeceği için mal kabul iptali reddedilir. Taslak sipariş satırları değiştirilemez; hatalı sipariş iptal edilip yeni anahtarla oluşturulur.

### Tahsilat ile fatura kapatma arasındaki fark

1.000 tutarlı bir satış faturası ve aynı cariye ait 600 tutarlı tahsilat varsayalım. Tahsilat onaylandığı anda cari bakiye 600 azalır. Bu tahsilatı faturaya eşlemek, hangi faturanın ne kadar kapandığını belirtir: faturanın açık tutarı 400 olur. Eşleme cari bakiyeyi yeniden azaltmaz. Eşlemeyi geri almak da yeni cari hareket üretmez; tahsilat hâlâ geçerlidir.

Eşleme yalnızca aynı tenant ve carideki onaylı satış ile tahsilat veya alış ile ödeme arasında yapılır. Fatura ya da nakit belgesinin kullanılabilir tutarı aşılamaz. Aktif eşleme bulunan belgeyi iptal etmek için önce eşleme çözülür. Vade değişikliği fatura sürümüyle korunur; açık fatura raporu kalan tutarı ve gecikme gününü sunar.

### Dönem kapanışı

Admin geçmiş bir UTC gününe kadar mali dönemi kapatabilir. Kapanış yalnızca ileri gider ve uygulamada yeniden açma ucu yoktur. Finansal yazmalar ile kapanış aynı tenant transaction kilidini paylaşır; böylece kapanışla yarışan geç kayıt denetlenir. Kalıcı demoda deneme amaçlı kapanış yapılmaz. Bu özellik yalnızca silinen test veritabanlarında sınanmıştır.

## 8 Yapay zekâ ve stok ikmal hesabı

Tahmin girdisi tenant için onaylı ve iptal edilmemiş satış faturalarından oluşan günlük seridir. En fazla son 730 tamamlanmış UTC gün kullanılır; bugün tamamlanmadığı için dışlanır. En az 180 günlük geçmiş gerekir. Canlı okuyucu ilk satıştan sonraki boş günleri sıfır sayar; çevrimdışı günlük CSV kalite kapısı eksik satırları reddeder. Gerçek veri hazırlanırken bu iki kaynak sözleşmesi dikkate alınmalıdır.

XGBoost; hafta günü, yıllık mevsimsellik, eğilim, 1/7/14/28 günlük gecikmeler ve önceki 7/28 gün ortalamalarıyla çalışır. Referans model son haftayı tekrarlar. İki ardışık 30 günlük validation penceresinde ortalama MAE karşılaştırılır; eşitlikte basit referans seçilir. Son 30 gün model seçimine katılmayan test penceresidir. Gelecek 30 günlük tahmin adım adım üretilir; geleceğin gerçek satışları özelliklere sızdırılmaz.

Öneri = yukarıYuvarla4(max(0, tahmini satış + emniyet stoğu - mevcut stok - teyitli giriş))

Örneğin tedarik süresindeki tahmini satış 180, emniyet stoğu 30, mevcut stok 100 ve teyitli giriş 40 ise öneri 70 birimdir. Bu yalnızca açıklayıcı bir hesap örneğidir. Sipariş tabanlı uç, ilgili tedarik penceresinden önce beklenen açık siparişlerin kalan miktarını kullanır; gecikmiş siparişler de dahildir. Manuel uç ayrı planlayıcı girdisi alır. Aynı giriş iki kaynaktan toplanmaz.

| Ölçü | Nasıl okunmalı |
| --- | --- |
| MAE | Ortalama mutlak hata; ürün miktarı biriminde |
| RMSE | Büyük hataları daha çok ağırlıklandırır |
| MAPE | Sıfır gerçek satış günleri dışlanır; dışlanan gün sayısı verilir |
| WAPE | Toplam mutlak hata / toplam satış; payda sıfırsa null |

Üç sentetik ürünün holdout metrikleri ve ayrıca üç dış pencere değerlendirmesi raporlanır. Bu iki deney aynı sonuç kümesi değildir. Bir sentetik deneyde modelin referansı geçmesi gerçek işletmede de geçeceğini göstermez. Tahmin hatası, yetersiz geçmiş veya yoğun servis sıfır talep olarak gizlenmez. Model çıktısı sipariş vermez; stok ve sipariş sürümleri hesaplama sırasında değişirse sonuç 409 ile reddedilir.

## 9 Sentetik model sonuçlarının yorumu

Son genel koşunun sentetik modeli 2024-11-22 ile 2026-11-21 arasındaki 730 günlük satış serisini kullanır. Üç ürün aynı deterministik veri üretim yaklaşımıyla hazırlanmıştır. Aşağıdaki metrikler model seçiminde kullanılmayan son 30 günlük test penceresine aittir.

| Ürün ve aday | MAE miktar | WAPE yüzde |
| --- | --- | --- |
| Demo 1 / XGBoost | 3.534 | 28.048 |
| Demo 1 / Haftalık referans | 5.067 | 40.212 |
| Demo 2 / XGBoost | 4.231 | 23.375 |
| Demo 2 / Haftalık referans | 6.033 | 33.333 |
| Demo 3 / XGBoost | 4.024 | 14.940 |
| Demo 3 / Haftalık referans | 5.667 | 21.040 |

Bu deneyde üç üründe de validation seçimi XGBoost olmuştur. Testteki haftalık referans karşılaştırması ayrıca gösterilir. Ürünün satış ölçeği değiştikçe MAE tek başına ürünler arası başarı sıralaması kurmak için yeterli değildir; WAPE, sıfır satış politikası ve işletmenin stok maliyeti birlikte incelenmelidir.

Phase8_Evaluation.json ayrı bir rolling değerlendirmedir: üç dış test penceresinde her seferinde yalnızca önceki geçmişle model seçimi yeniden yapılır. O tarihsel deneyde üçüncü ürünün birleşik seçili model hatası referanstan kötü kalmıştır. Son holdout tablosunun iyi olması bu eski dış test bulgusunu ortadan kaldırmaz. Model kalitesini tek olumlu tabloyla sunmamak gerekir.

### Gerçek işletme verisi geldiğinde

Önce ürün kimlikleri, günlük kapsam, eksik günler, iadeler, stok yokluğu ve olağan dışı kampanyalar incelenmelidir. Kalite kapısı geçtikten sonra dış test pencereleri işletmenin tedarik süresine göre değerlendirilmelidir. Kabul edilebilir hata eşiği ve yanlış ikmal maliyeti işletme tarafından belirlenmelidir. Mevcut CSV araçları SQL verisini değiştirmeden bu değerlendirmeyi yapabilir.

Sistem olasılıksal tahmin aralığı veya otomatik yeniden eğitim/sürüm terfisi sunmaz. Tahmin istek sırasında hesaplanır; kalıcı model deposu ya da cache yoktur. Bu durum yerel demo için basittir; üretim hacminde gecikme, tekrar üretilebilir model sürümü ve izleme ayrı tasarım kararı gerektirir.

## 10 Güvenlik ve denetlenebilirlik

Keycloak gerçek OIDC sağlayıcısıdır. React public istemci, authorization code ve S256 PKCE kullanır; tarayıcıya client secret konulmaz. Token JavaScript belleğinde tutulur. API; issuer, audience, imza, süre ve GUID biçimindeki sub ile tenant_id alanlarını doğrular. Geliştirme için kimlik kontrolünü atlayan bir token endpoint kullanılmaz.

| Yetki | Admin | Operator | Viewer |
| --- | --- | --- | --- |
| İş verilerini okuma | Var | Var | Var |
| Normal iş yazmaları | Var | Var | Yok |
| Audit olaylarını okuma | Var | Yok | Yok |
| Dönem kapatma | Var | Yok | Yok |

Firma izolasyonu yalnızca ekranda filtreleme değildir. Tenant kimliği doğrulanmış kimlik bağlamından alınır; EF okuma filtreleri, yazma kontrolleri ve bileşik ilişkiler bunu destekler. İstek gövdesindeki başka tenant kimliğiyle veri erişimi açılmaz. Bu teknik izolasyon, kullanıcı/rol sağlama ve gerçek işletme hesap yönetimi sürecinin ayrıca kurulması ihtiyacını kaldırmaz.

Audit olayları iş kaydıyla aynı SaveChanges transaction içinde yazılır. Aktör, değişen alanlar, önceki/yeni değerler, gerekçe ve trace ilişkisi korunur. X-Change-Reason en fazla 500 karakterdir. Denetim geçmişi uygulama üzerinden değiştirilemez veya silinemez; ancak doğrudan DBA SQL değişikliklerini yakalayan bağımsız bir veritabanı denetim sistemi değildir.

Python servisi tenant için ayrı ve benzersiz bir servis anahtarı ister. Anahtar yalnızca ait olduğu tenantı yetkilendirir. Yerel HTTP loopback dışına taşınacaksa ağ kısıtları ve HTTPS veya mTLS gerekir. Gerçek üretimde minimum yetkili SQL kullanıcıları, sır rotasyonu, sertifika yaşam döngüsü ve erişim kayıtları ayrıca işletilmelidir.

Kaynak paketine .local, sertifika özel anahtarı, token, parola, veritabanı yedeği veya bağımlılık klasörü alınmaz. Güvenlik taramalarının temiz olması bağımsız sızma testi yapıldığı veya hiç açık bulunamayacağı anlamına gelmez.

## 11 API sözleşmesi ve frontend devri

OpenAPI 3.0.3 sözleşmesinin sürümü 1.4.0 olup 48 operasyon ve 63 şema içerir. Sözleşme backend assembly içine gömülür; opt-in /openapi/v1.json adresinden sunulur. Üretilen TypeScript tiplerinin sözleşmeyle eşleşmesi --check komutuyla doğrulanır. Backend route ve DTO kontrolleri de sözleşme kaymasını yakalar.

Frontend doğrudan yeni fetch katmanları yazmak yerine src/services.ts içindeki erp metotlarını kullanmalıdır. Bu katman tanımlı path ve query alanlarını serileştirir, token sağlar ve ortak hata davranışını uygular. İstek iptali ve 70 saniye zaman sınırı vardır. Yazmalar otomatik yeniden denenmez. Public health istekleri Authorization taşımaz; normal API çağrıları aynı origin sınırında kalır.

| Yanıt | Frontend davranışı |
| --- | --- |
| 400 / 422 | İlgili alanları ve iş mesajını göster |
| 401 | Oturumun yenilenmesi için giriş akışını işlet |
| 403 | Yetki yetersizliğini göster; komutu tekrarlama |
| 404 | Kayıt bulunamadı veya erişilebilir değil mesajı |
| 409 | Güncel belgeyi oku; sürüm/iş kuralı çakışmasını açıkla |
| 503 / 504 / ağ hatası | İşlem durumunu araştır; yazmayı körlemesine tekrarlama |

ApiError hata durumunu, güvenli mesajı, traceId ve varsa retryAfter bilgisini taşır. RowVersion base64 olarak korunmalıdır. Aynı oluşturma niyeti için idempotencyKey sabit tutulmalı; gerçekten yeni belge için yeni anahtar üretilmelidir. Tarih alanlarının UTC iş günü semantiği ve tarih/saat ile yalnızca tarih ayrımı korunmalıdır.

Cari için /api/v2/accounts/{id}/statement, stok için /api/v2/products/{id}/movements kullanılmalıdır. Yeni kaynak geçmişi bulunan kartlarda eski v1 uçları bilinçli 409 döner. Ekstre satırında yalnızca invoiceId varsayılmamalı; sourceType, sourceId ve sourceNumber üzerinden fatura, cash ve mal kabul ayrılmalıdır.

İlk ekran sırası sipariş ve kısmi kabul, bağlı alış faturası, tahsilat/ödeme ve eşleme, açık fatura/vade, son olarak Admin audit ve kapanış olmalıdır. Her ekranın yükleniyor, boş sonuç, doğrulama hatası, yetki ve çakışma durumları tasarlanmalı; rol, mobil görünüm ve gerçek tarayıcı akışı ayrıca sınanmalıdır.

## 12 Çalıştırma ve işletim

```powershell
Set-Location 'PROJE_KLASORU'
.\05_DEV_ENVIRONMENT\development.ps1 status
.\05_DEV_ENVIRONMENT\development.ps1 start
```

Ortam zaten çalışıyorsa start tekrar verilmez. Yeniden başlatmak için stop ardından start kullanılır. Durdurma veritabanını veya kimlik deposunu silmez. ERP https://localhost:7043, Keycloak https://localhost:8443, AI http://127.0.0.1:8000 adresindedir. Demo kullanıcı adları demo-admin, demo-operator ve demo-viewer; parolalar yalnızca bu bilgisayarın .local/development.json dosyasındadır.

/health/live süreç canlılığını gösterir. /health/ready SQL ve AI erişimini sınar; hazır olmayan ortamda 503 verir. Readiness, kullanıcının oturum açabildiğini veya her üründe tahmine yetecek veri bulunduğunu garanti etmez. Bunlar gerçek OIDC ve MRP senaryolarıyla ayrıca doğrulanır.

JSON loglar route şablonu, süre, durum ve trace kimliğini taşır. Yanıttaki X-Trace-Id ile .NET ve AI logları ilişkilendirilebilir. OpenTelemetry dışa aktarımı varsayılan kapalıdır; tanımlanan alıcıya açıldığında .NET HTTP ve SQL spanları/metrikleri üretir. SQL metni ve tam URL gibi değerler ayıklanır. Python iç işlemleri ayrı SDK spanları üretmez.

```powershell
.\01_DOKUMANTASYON\run_general_checks.ps1
.\01_DOKUMANTASYON\run_ci_checks.ps1
& .\04_AI_MODULE\.venv\Scripts\python.exe .\05_DEV_ENVIRONMENT\backup_restore.py drill
```

Yedek COPY_ONLY ve CHECKSUM ile alınır; VERIFYONLY kontrol edilir. Drill gerçek geri yüklemeyi yeni ERP_Restore_Test_GUID hedefine yapar, bütünlük ve ledger kontrolünden sonra yalnızca kendi hedefini temizler. Kalıcı veritabanı üzerine RESTORE veya REPLACE desteği yoktur. Günlük RotaERP-Development-Backup görevi mevcut kullanıcı hesabında saat 12.00 için kuruludur; yedekler kendiliğinden silinmez.

Yeni bilgisayarda .NET 8, LocalDB, sqlcmd, ODBC Driver 18, Python 3.11+ ve Node 24.21+ 24 serisi ön koşulları gerekir. .venv ve node_modules taşınmaz; kilitli dosyalardan yeniden kurulur. İkinci fiziksel makinede tam kurulum bu çalışma içinde yapılmış sayılmaz.

## 13 Test sonuçları ve kabul kanıtı

Genel kabul koşusu 2026-11-22T20:51:11.5913659+03:00 ile 2026-11-22T20:54:15.1283866+03:00 arasında başarıyla tamamlandı. Başlangıçtaki çalışan servis durumu geri yüklendi. CI ek koşusu 2026-11-22T20:48:03.4459578+03:00 ile 2026-11-22T20:49:24.0013664+03:00 arasında tamamlandı; servis durumunu geri yükledi.

| Kontrol grubu | Sonuç |
| --- | --- |
| Backend SQL HTTP sözleşme | 277 başarılı |
| React ve tipli istemci | 91 başarılı |
| Python birim | 28 başarılı |
| Python SQL ve API | 14 başarılı |
| Tahmin ve MRP | 45 başarılı |
| Toplam regresyon | 455 başarılı |
| Gerçek JWT istemci akışı | Ayrıca 1 başarılı senaryo |
| Yedekten gerçek restore | Başarılı; test hedefi silindi |

Yerel performans: 5.000 ürün, 2.000 cari, 160 okuma ve 8 eşzamanlı istemci. P50 13.83 ms, P95 30.94 ms, en uzun 55.96 ms. Bu sayılar sentetik yerel uygulama/SQL okumalarıdır.

npm ve NuGet taramalarında bildirilen açık 0; 26 Python paketinin resmi PyPI sürüm kayıtlarında bildirilen açık 0. DBCC CHECKDB, CHECKCONSTRAINTS ve bütün tenant stok/cari mutabakatı temiz. Geçici test veritabanı kalmadı. Orijinal Bitirme Projesi PDF dosyasının SHA-256 değeri önceki kayıtla eşleşti.

CI ilk denemede çalışan API DLL kilidi nedeniyle derlenemedi. Betik servisleri durdurup finally içinde geri açacak şekilde düzeltildi; tam koşu geçti. Ayrı hata enjeksiyonunda da başarısızlığın iletilmesi ve servislerin geri açılması doğrulandı. İlk başarısızlık kabul sonucu olarak gösterilmedi.

Genel koşu transaction, tenant/rol, idempotency, ters kayıt, negatif stok, sürüm çakışması, sözleşme ve AI/MRP davranışlarını kapsar. SQL iki kez uygulanır; şema farkı aranır. Gerçek istemci senaryosu siparişten ödeme ve iptale uzanır; iç assertionlar ayrı test sayılmaz.

48 operasyonun tamamı sözleşme testinden geçer; hepsinin canlı çağrıldığı iddia edilmez. Kimlik bilgisi olmayan normal frontend koşusunda atlanan 1 test genel koşuda gerçek JWT ile ayrıca çalışır.

Yeni ekran tarayıcı turu, bağımsız sızma testi, üretim yükü ve gerçek veriyle model kabulü yapılmadı. Genel demo kontrolünün iptal belgeleri geçmişte korunur; net stok/bakiye etkisi sıfırdır. Dönem kapanışı yalnızca silinen test veritabanında sınandı.

## 14 Kalan işler ve inceleme rehberi

### Frontend başlamadan tamamlananlar

İş servisleri, migrationlar, kalıcı yerel demo, gerçek OIDC, rol/tenant güvenliği, API sözleşmesi, 48 metotlu tipli istemci, mevcut ekran bağlantıları, bütünlük kontrolleri, yedek/restore araçları ve yerel işletim betikleri hazırdır. Bu incelemede eski kapsamı anlatan teknik özet ve işletim rehberi güncellendi; model raporunu üreten kaynak da sipariş tabanlı MRP gerçeğine uyarlandı. Yeni paket veya şema eklenmedi.

| Sonraki iş | Tamamlanma ölçütü |
| --- | --- |
| Yeni modül ekranları | İlgili API akışının başarılı ve hata durumları kullanılabiliyor |
| Rol ve mobil doğrulama | Üç rolün yetkileri ve dar ekranda form/listeler sınanmış |
| Gerçek tarayıcı turu | Girişten belge iptaline kadar kullanıcı akışı kaydedilmiş |
| Gerçek veri değerlendirmesi | İşletme verisiyle kalite ve dış test sonuçları incelenmiş |
| Üretime geçiş | Sunucu, TLS, sırlar, SQL yetkileri ve cihaz dışı restore planı doğrulanmış |

### Projeyi incelerken sorulacak sorular

Bir fatura neden doğrudan silinemiyor? Çünkü etkisini kanıtlayan geçmiş korunur. Mal kabulden sonra fatura neden stok artırmıyor? Çünkü fiziksel giriş zaten yapılmıştır. Tahsilat eşlemesi bakiyeyi neden değiştirmiyor? Çünkü bakiye tahsilat onayında değişmiştir. Aynı ürün için AI neden farklı model seçebilir? Çünkü model tercihi geçmiş pencerelerde ölçülen hata ile belirlenir; tek bir model zorunlu tutulmaz.

MRP neden otomatik satın alma emri vermiyor? Çünkü önerinin doğruluğu veri kalitesine, tedarik varsayımlarına ve işletme kararına bağlıdır. 455 test neden üretim garantisi değildir? Çünkü testler belirli yerel koşullarda belirli davranışları kanıtlar; gerçek müşteri verisi, işletim yükü ve ortam güvenliği farklı kanıt ister.

İnceleme sırası bu rapor, OpenApi.v1.json, API_Integration_Guide.md ve Professionalization_Runbook.md olmalıdır. Ayrıntılı kaynakta ERP.Business iş kurallarını, ErpDbContext ilişkileri ve kısıtları, ERP.WebAPI HTTP/kimlik sınırını, 04_AI_MODULE model ve değerlendirmeyi gösterir. Faz raporları tarihsel kanıttır; güncel bütünsel sonuç bu rapor ve Final_Review_Evidence.json içindedir.

## 15 API operasyon envanteri

Aşağıdaki liste doğrudan teslim edilen OpenAPI sözleşmesinden alınmıştır. Yetki ayrıntıları sözleşme ve sunucudaki Read, Write ve Admin politikalarıyla birlikte incelenmelidir. Public health yolları kullanıcı tokenı istemez.

| Metot | Yol | Sözleşme yetkisi |
| --- | --- | --- |
| GET | /api/accounts | Read |
| POST | /api/accounts | Write |
| GET | /api/accounts/{id} | Read |
| PUT | /api/accounts/{id} | Write |
| GET | /api/accounts/{id}/statement | Read |
| GET | /api/audit-events | Admin |
| GET | /api/cash-transactions | Read |
| POST | /api/cash-transactions | Write |
| GET | /api/cash-transactions/{id} | Read |
| PUT | /api/cash-transactions/{id} | Write |
| POST | /api/cash-transactions/{id}/cancel | Write |
| POST | /api/cash-transactions/{id}/post | Write |
| GET | /api/financial-period | Read |
| POST | /api/financial-period/close | Admin |
| GET | /api/goods-receipts | Read |
| POST | /api/goods-receipts | Write |
| GET | /api/goods-receipts/{id} | Read |
| POST | /api/goods-receipts/{id}/cancel | Write |
| POST | /api/goods-receipts/{id}/invoice | Write |
| GET | /api/invoices | Read |
| POST | /api/invoices | Write |
| GET | /api/invoices/{id} | Read |
| PUT | /api/invoices/{id} | Write |
| GET | /api/invoices/{id}/allocations | Read |
| POST | /api/invoices/{id}/cancel | Write |
| PUT | /api/invoices/{id}/due-date | Write |
| POST | /api/invoices/{id}/post | Write |
| POST | /api/mrp/from-orders | Write |
| POST | /api/mrp/suggestions | Write |
| GET | /api/open-invoices | Read |
| GET | /api/overview | Read |
| POST | /api/payment-allocations | Write |
| POST | /api/payment-allocations/{id}/reverse | Write |
| GET | /api/products | Read |
| POST | /api/products | Write |
| GET | /api/products/{id} | Read |
| PUT | /api/products/{id} | Write |
| GET | /api/products/{id}/movements | Read |
| GET | /api/purchase-orders | Read |
| POST | /api/purchase-orders | Write |
| GET | /api/purchase-orders/{id} | Read |
| POST | /api/purchase-orders/{id}/cancel | Write |
| POST | /api/purchase-orders/{id}/post | Write |
| GET | /api/session | Read |
| GET | /api/v2/accounts/{id}/statement | Read |
| GET | /api/v2/products/{id}/movements | Read |
| GET | /health/live | Public |
| GET | /health/ready | Public |

## 16 Kanıt dosyaları ve teknik başvuru

Test toplamları yukarıdaki son koşuların makine okunur çıktılarından alınmıştır. Gizli yerel yapılandırma, parolalar ve tokenlar bu rapora eklenmemiştir. Kaynak teslim ZIP dosyası ve SHA manifesti proje içindeki .local/deliveries/latest.json işaretçisinden bulunur.

| Dosya | İnceleme amacı |
| --- | --- |
| Final_Review_Evidence.json | Bu raporun test, bütünlük ve güvenlik özeti |
| API_Integration_Guide.md | Tipli istemci ve frontend çağrı ilkeleri |
| OpenApi.v1.json | Request, response ve operasyon sözleşmesi |
| Professionalization_Runbook.md | Sipariş, finans ve işletim kuralları |
| System_Design.md | Katmanlar ve tarihsel mimari gelişimi |
| 04_AI_MODULE/Model_Performans_Raporu.md | Son sentetik model test metrikleri |
| 04_AI_MODULE/artifacts/Phase8_Evaluation.json | Ayrı dış test pencerelerinin ham sonuçları |
| Delivery_Guide.md | Kaynak paketi ve yeni makine adımları |

01_DOKUMANTASYON altında adı verilen dosyalar aynı dizindedir; 04_AI_MODULE yolları proje köküne göredir. Yerel ham kanıtlar: .local/general-checks-last.json, .local/ci-checks-last.json, .local/regression-results.json, .local/logs/api-client-live.json, .local/logs/final-restore.json, .local/performance-last.json ve .local/final-review-integrity.json.

### Uygulanmış migrationlar

20261120112758_InitialCreate; 20261122101926_AddCashTransactions; 20261122114124_AddProcurement; 20261122115025_AddFinancialControls.

### Teslimin kabul sınırı

Yeni frontend ekranlarına başlanmasını engelleyen bir backend veya API açığı bu koşularda tespit edilmedi. Testlerin başarılı olması yeni gereksinimlerin, gerçek işletme süreçlerinin veya gelecekte bulunabilecek hataların tümünün karşılandığı garantisi değildir. Yeni ekran geliştirmesi mevcut sözleşmeye dayanabilir; üretime geçiş ayrıca gerçek veri ve işletim kabulü gerektirir.
