Burdur Mehmet Akif Ersoy Üniversitesi

Bucak Bilgisayar ve Bilişim Fakültesi

Yazılım Mühendisliği Bölümü

# AI-Powered ERP: Yapay Zeka Destekli Akıllı Stok ve Talep Tahminleme Sistemi

Bitirme Projesi Teknik Raporu

## 1. Kapak ve Proje Künyesi

| | |
|---|---|
| Proje adı | AI-Powered ERP: Yapay Zeka Destekli Akıllı Stok ve Talep Tahminleme Sistemi (uygulama adı: Rota ERP) |
| Öğrenci | Hakan Şahin |
| Öğrenci numarası | 2312•••••• |
| Danışman | Dr. Öğretim Üyesi Melike Şişeci Çeşmeli |
| Rapor tarihi | 23 Aralık 2026 |
| GitHub deposu | https://github.com/HakanSahinn/yapay-zeka-destekli-erp |

## İçindekiler

- 2. Yönetici Özeti
- 3. Giriş, Problem Tanımı ve Proje Kapsamı
- 4. Gereksinim Analizi ve Sistem Modelleme
- 5. Sistem Mimarisi ve Kullanılan Teknolojiler
- 6. Veritabanı Tasarımı
- 7. Backend Geliştirme
- 8. Yapay Zeka Modülü ve Entegrasyon
- 9. Test, Doğrulama ve Çalıştırma Rehberi
- 10. Mevcut Durum, Teknik Zorluklar ve Sonuç
- 11. Kaynakça ve GitHub Deposu Eşleştirmesi

## 2. Yönetici Özeti

**Problem.** Küçük ve orta ölçekli işletmelerde satın alma miktarı çoğunlukla sezgiyle belirlenmekte; sonuçta ya stok tükenmekte ya da sermaye gereksiz stoğa bağlanmaktadır.

**Çözüm.** Bu projede cari, stok ve satış kayıtlarını tek veritabanında tutan, onaylı satış geçmişinden ürün bazında 30 günlük talebi tahmin eden ve satın alma miktarı öneren bir ERP uygulaması geliştirilmiştir. Stok kritik eşiğe indiğinde sistem kendiliğinden alarm kaydı açmaktadır.

**Teknoloji.** Sunucu tarafı .NET 8 üzerinde ASP.NET Core Web API ve Entity Framework Core 8 ile dört katmanlı olarak, veritabanı Microsoft SQL Server üzerinde, tahmin servisi Python, FastAPI ve XGBoost ile, kullanıcı arayüzü React ve TypeScript ile geliştirilmiştir. Kimlik doğrulama OpenID Connect üzerinden Keycloak ile yapılmaktadır.

**Durum.** Çekirdek modüller, tahmin servisi ve aralarındaki entegrasyon tamamlanmıştır. 23 Aralık 2026 tarihli son genel koşuda 719 otomatik kontrolün tamamı başarılı olmuştur. Tahmin modeli yalnızca yapay (sentetik) veriyle değerlendirilmiştir. Son 30 günlük testte XGBoost üç ürünün ikisinde haftalık referanstan daha düşük ortalama mutlak hata vermiştir. Referansın daha iyi olduğu ürün test dönemine göre değişmiştir. Gerçek işletme verisiyle doğrulama, ikinci bir bilgisayarda kurulum ve yük testi yapılmamıştır.

## 3. Giriş, Problem Tanımı ve Proje Kapsamı

### 3.1. Problem tanımı

Stok yönetiminde iki hata birbirine zıt maliyet üretir. Yetersiz stok satış kaybına, fazla stok ise depolama maliyetine ve nakit sıkışıklığına yol açar. İki hatanın ortak nedeni, sipariş kararının gelecekteki talebe ilişkin bir ölçüme dayanmamasıdır. Klasik stok programları mevcut miktarı gösterir; ancak bu miktarın tedarik süresi boyunca yetip yetmeyeceğini söylemez.

Projede bu soruya iki düzeyde yanıt verilmesi amaçlanmıştır: eşik tabanlı ve kesin bir kural olan **Kritik Stok Seviyesi Uyarı Sistemi** ile satış geçmişine dayanan ve istatistiksel bir yöntem olan **talep tahmini**. Tahminin güvenilir olabilmesi için önce kayıtların tutarlı olması gerektiğinden, çalışmanın ağırlıklı bölümü stok ve cari hareketlerinin doğru yazılmasına ayrılmıştır.

### 3.2. Çekirdek modüller ve sınırları

**Tablo 1.** Çekirdek modüllerin kapsamı

| Modül | Kapsadığı işler | Sınırı |
|---|---|---|
| Cari | Müşteri/tedarikçi kartı, borç–alacak bakiyesi, dönem ekstresi, tahsilat ve ödeme, faturayla eşleme, vade | Tek para birimi; banka bağlantısı ve resmî muhasebe fişi yoktur |
| Stok ve Kritik Stok Seviyesi Uyarı Sistemi | Ürün kartı, hareketlerden oluşan mevcut stok, ekstre, eşiğe inince açılan ve stok toparlanınca kapanan alarm | Tek depo, ürün başına tek birim; elle sayım düzeltmesi yoktur. Alarm uygulama içinde gösterilir, e-posta veya SMS gönderilmez |
| Satış | Taslak, onay ve iptal akışlı satış faturası; satırda miktar, fiyat ve KDV | İade belgesi ve e-Fatura/e-Arşiv yoktur |

Çekirdek modülleri destekleyen satın alma siparişi, kısmi mal kabul, alış faturası, mali dönem kapanışı ve değişiklik geçmişi de uygulanmıştır. Tahmin ve ikmal önerisi bu kayıtları yalnızca okur; kendiliğinden sipariş oluşturmaz.

### 3.3. Kapsam dışı bırakılan konular

Çoklu depo ve para birimi, iade ve sayım düzeltme belgeleri, e-Fatura, bordro ve üretim modülleri, mobil uygulama, bulut dağıtımı ve konteyner (Docker) paketlemesi bu çalışmanın kapsamı dışındadır. Bu konular Bölüm 10.3'te gelecek geliştirmeler olarak ele alınmıştır.

### 3.4. Geliştirme yöntemi

Çalışma fazlar halinde yürütülmüş; her fazın sonunda aynı genel kontrol betiği çalıştırılarak önceki davranışların bozulmadığı sınanmıştır. Kodlama ve belgelendirme aşamalarında yapay zekâ kodlama asistanlarından yararlanılmış, asistanın uyması gereken proje kuralları depodaki `AGENTS.md` dosyasında açıkça belirtilmiştir.

## 4. Gereksinim Analizi ve Sistem Modelleme

### 4.1. SRS özeti

Gereksinimler, proje tanım dosyasındaki istekler esas alınarak `SRS_Gereksinim_Dokumani.pdf` içinde toplanmıştır. Bu bölümdeki kodlar o belgeyle aynıdır. Sistemde üç rol tanımlıdır: **Viewer** firma kayıtlarını ve ekstreleri okur; **Operator** ayrıca kart ve belge işler, ikmal önerisi alır; **Admin** ayrıca mali dönemi kapatır ve değişiklik geçmişini görür.

### 4.2. Fonksiyonel gereksinimler

**Tablo 2.** Fonksiyonel gereksinimler ve koddaki karşılıkları

| Kod | Gereksinim | Karşılayan sınıf / dosya |
|---|---|---|
| F-01 | Müşteri, tedarikçi veya her ikisi olarak cari kart açılması | `MasterService` |
| F-02 | Kartların listelenmesi, aranması, düzenlenmesi; kullanılmamış kartın silinip geri alınması | `QueryService`, `MasterArchive.cs` |
| F-03 | Bakiyenin her onaylı belgeyle güncellenmesi | `InvoiceService`, `CashTransactionService` |
| F-04 | Dönem açılışı, hareketleri ve kapanışını veren cari ekstre | `AccountStatementV2.cs` |
| F-05 | Tahsilat/ödeme girişi, faturayla eşleme, vade izleme | `CashTransactionService`, `FinancialControlService` |
| F-06 | Ürün kartının kod, ad, birim ve kritik eşikle yönetilmesi | `MasterService` |
| F-07 | Mevcut stokun yalnızca onaylı belgelerin hareketleriyle değişmesi | `InvoiceService`, `ProcurementService` |
| F-08 | Stok eşiğe indiğinde alarm açılması, toparlanınca kapanması | `StockAlarm` |
| F-09 | Açık alarmların bildirim panelinde ve panoda görünmesi | `QueryService`, React arayüzü |
| F-10 | Ürünün giriş ve çıkışlarını gösteren stok ekstresi | `StockStatementV2.cs` |
| F-11 | Tarih, cari, ürün, miktar, fiyat ve KDV içeren fatura taslağı | `InvoiceService` |
| F-12 | Onayın stok ve cari etkisini tek işlemde yazması; yetersiz stokta ret | `InvoiceService` |
| F-13 | İptalin kaydı silmeden ters hareketle yapılması | `InvoiceService` |
| F-14 | Sipariş, tam/kısmi mal kabul ve teslimden alış faturası | `ProcurementService` |
| F-15 | Onaylı satışlardan 30 günlük günlük talep tahmini | `Demand_Forecasting.py`, `main.py` |
| F-16 | MAE, RMSE ve MAPE'nin referans modelle birlikte gösterilmesi | `Demand_Forecasting.py`, `MrpService` |
| F-17 | Talep, eşik, stok ve beklenen girişten satın alma önerisi | `MrpService`, `OrderPlanningService` |
| F-18 | Geçmiş yetersizse veya servis kapalıysa nedenin bildirilmesi | `ForecastClient`, `MrpService` |
| F-19 | Ciro, sipariş ve kritik stoku özetleyen pano | `DashboardQuery.cs` |
| F-20 | Mali dönemin kapatılması ve kapalı döneme kaydın engellenmesi | `FinancialControlService`, `FinanceGuard` |
| F-21 | Değişikliklerin kim, ne zaman, hangi alan bilgisiyle saklanması | `ErpDbContext` |

### 4.3. Fonksiyonel olmayan gereksinimler

**Tablo 3.** Fonksiyonel olmayan gereksinimler

| Kod | Nitelik | Uygulamadaki karşılığı |
|---|---|---|
| K-01 | Katmanlı mimari | Dört ayrı C# projesi ve tek yönlü bağımlılık (Bölüm 5.1) |
| K-02 | API-first | OpenAPI 3.0.3 sözleşmesi, sürüm 1.7.0; 57 işlem, 79 şema (Bölüm 5.3) |
| K-03 | Çok kiracılı yapı | Her tabloda `TenantId`; sorgu süzgeci, yazma denetimi ve bileşik yabancı anahtar |
| K-04 | Kimlik ve yetki | OpenID Connect + PKCE; her uçta sunucu tarafında rol denetimi |
| K-05 | SQL enjeksiyonuna karşı koruma | EF Core sorguları ve parametreli komutlar |
| K-06 | Bütünlük | Belge, hareket ve özet aynı transaction içinde; `RowVersion` ile eşzamanlılık denetimi |
| K-07 | Gevşek bağlılık | Tahmin ayrı süreçte çalışan bir HTTP servisidir; kapalıyken ERP'nin geri kalanı çalışır |
| K-08 | Kullanılabilirlik | Türkçe arayüz; 360, 768 ve 1440 piksel genişlikte yatay taşma olmadan çalışır |
| K-09 | Test edilebilirlik | Tek komutla çalışan 719 otomatik kontrol (Bölüm 9) |

### 4.4. Kullanım durumu diyagramı

```mermaid
flowchart LR
    V(["👤 Viewer"])
    O(["👤 Operator"])
    A(["👤 Admin"])
    subgraph S["Rota ERP"]
        direction TB
        U1(["Pano, bildirim ve ekstreleri incele"])
        U2(["Ürün ve cari kartı yönet"])
        U3(["Satış / alış faturası işle"])
        U4(["Tahsilat ve ödeme işle"])
        U5(["Sipariş ver, mal kabul et"])
        U6(["Talep tahmini ve ikmal önerisi al"])
        U7(["Mali dönemi kapat"])
        U8(["Değişiklik geçmişini incele"])
        U9(["Kritik stok alarmını aç / kapat"])
    end
    P["Tahmin servisi (Python)"]
    V --> U1
    O -. "Viewer yetkilerini içerir" .-> V
    A -. "Operator yetkilerini içerir" .-> O
    O --> U2 & U3 & U4 & U5 & U6
    A --> U7 & U8
    U3 -. "«include»" .-> U9
    U5 -. "«include»" .-> U9
    U6 --> P
```

*Şekil 1. Kullanım durumu diyagramı*

### 4.5. UML sınıf diyagramı

```mermaid
classDiagram
    direction LR
    class BaseEntity {
        <<abstract>>
        +Guid Id
        +Guid TenantId
        +DateTimeOffset CreatedAt
        +bool IsDeleted
        +byte[] RowVersion
    }
    class Account {
        +string Code
        +AccountType? Type
        +decimal CurrentBalance
        ~ApplyBalanceDelta(delta)
    }
    class Product {
        +string Code
        +decimal CriticalStock
        +decimal CurrentStock
        ~ApplyStockDelta(delta)
    }
    class Invoice {
        +InvoiceType Type
        +InvoiceStatus Status
        +decimal GrandTotal
    }
    class InvoiceItem {
        +decimal Quantity
        +decimal UnitPrice
        +decimal TaxRate
    }
    class StockMovement {
        +decimal Quantity
        +Guid? ReversalOfId
    }
    class AccountMovement {
        +decimal Amount
        +Guid? ReversalOfId
    }
    class StockAlert {
        +decimal StockAtAlert
        +DateTimeOffset? ResolvedAt
    }
    class CashTransaction {
        +CashTransactionType Type
        +decimal Amount
    }
    BaseEntity <|-- Account
    BaseEntity <|-- Product
    Account "1" --> "*" Invoice
    Account "1" --> "*" CashTransaction
    Account "1" --> "*" AccountMovement
    Invoice "1" *-- "1..*" InvoiceItem
    Product "1" --> "*" InvoiceItem
    Product "1" --> "*" StockAlert
    Product "1" --> "*" StockMovement
    InvoiceItem "0..1" --> "*" StockMovement
    Invoice "0..1" --> "*" AccountMovement
    CashTransaction "0..1" --> "*" AccountMovement
```

*Şekil 2. Çekirdek varlık sınıfları (seçilmiş üyelerle). Bütün varlıklar `BaseEntity` sınıfından türer; okunurluk için iki kalıtım oku çizilmiştir.*

`CurrentStock` ve `CurrentBalance` özelliklerinin değer atayıcıları `private`, bunları değiştiren `ApplyStockDelta` ve `ApplyBalanceDelta` yöntemleri `internal` olarak tanımlanmıştır. Bu yöntemlere yalnızca `ERP.Business` erişebildiği için stok ve bakiye API'den gelen veriyle doğrudan yazılamaz. Satın alma ve finansal kontrol sınıfları ile iş servislerinin diyagramı `UML_ve_ER_Diyagramlari.pdf` dosyasındadır.

## 5. Sistem Mimarisi ve Kullanılan Teknolojiler

### 5.1. Katmanlı mimari ve bağımlılıklar

```mermaid
flowchart TB
    UI["React arayüzü<br/>06_FRONTEND"] -->|"HTTPS + JWT"| API["ERP.WebAPI<br/>uç noktalar, kimlik, hata yanıtı"]
    UI -->|"OIDC + PKCE"| KC["Keycloak<br/>kimlik sunucusu"]
    API --> BL["ERP.Business<br/>iş kuralları, doğrulama"]
    BL --> DA["ERP.DataAccess<br/>ErpDbContext, migration'lar"]
    BL --> EN["ERP.Entities<br/>varlık sınıfları"]
    DA --> EN
    DA -->|"EF Core"| DB[("SQL Server")]
    BL -->|"HTTP + JSON<br/>IForecastClient"| AI["Python tahmin servisi<br/>FastAPI + XGBoost"]
    AI -->|"yalnızca SELECT"| DB
```

*Şekil 3. Bileşenler ve bağımlılık yönleri*

Proje başvuruları derleyici tarafından denetlenen tek yönlü bir zincir oluşturur: `ERP.Entities` hiçbir projeye bağlı değildir; `ERP.DataAccess` yalnızca `ERP.Entities`'e, `ERP.Business` bu ikisine, `ERP.WebAPI` ise yalnızca `ERP.Business`'a başvurur. Uç noktalar iş kuralı içermez; isteği ilgili servise iletir.

### 5.2. Teknoloji seçimi

**Tablo 4.** Kullanılan teknolojiler ve seçim gerekçeleri

| Teknoloji | Sürüm | Seçim gerekçesi |
|---|---|---|
| ASP.NET Core Web API | .NET 8 | Uzun süreli destek sürümüdür; bağımlılık enjeksiyonu, kimlik doğrulama ve yetki politikaları çerçevenin içindedir |
| Entity Framework Core | 8.0.34 | Şema sürümleri migration olarak saklanır; sorgular parametreli üretilir; genel sorgu süzgeci ve `rowversion` desteği çok kiracılı yapıyı kolaylaştırır |
| Microsoft SQL Server | LocalDB | Belge ve hareketin birlikte yazılması için ACID transaction, `CHECK` ve filtreli benzersiz indeks desteği gereklidir |
| FluentValidation | 12.1.1 | Girdi kurallarının uç noktalardan ayrı ve test edilebilir tutulması |
| Python / FastAPI | 3.12.16 / 0.165.0 | Veri bilimi kütüphanelerine doğrudan erişim; tip denetimli HTTP servisi |
| XGBoost | 3.4.1 | Gecikme ve takvim özellikleri arasındaki doğrusal olmayan ilişkileri tablo verisinde öğrenir; GPU gerektirmez |
| pandas / scikit-learn | 3.1.1 / 1.9.1 | Günlük serinin kurulması ve hata ölçülerinin hesaplanması |
| React / TypeScript | 19.3.1 / 7.0.2 | API sözleşmesinden üretilen tiplerle derleme anında denetlenen istemci |
| Keycloak | 26.8.2 | Parolanın ERP'ye hiç ulaşmadığı standart OpenID Connect akışı |

### 5.3. API-First ilkesinin karşılığı

Arayüz ile sunucu arasındaki tek sözleşme `01_DOKUMANTASYON/OpenApi.v1.json` dosyasıdır. Dosya `generate_openapi.py` ile, arayüzün TypeScript tipleri ise bu dosyadan `generate_api_client.py` ile üretilir. Genel test koşusu iki betiği `--check` seçeneğiyle çalıştırır; kod, sözleşme veya istemci birbirinden ayrılırsa koşu başarısız olur. Eski ekstre uçları korunmuş, genişletilen yanıtlar `/api/v2` altında yayımlanmıştır. Depoda Swagger arayüzü bulunmamaktadır; geliştirme ortamında sözleşme isteğe bağlı olarak `/openapi/v1.json` adresinden sunulur.

### 5.4. Gevşek bağlılık ilkesinin karşılığı

- İş katmanı tahmin servisini yalnızca `IForecastClient` arayüzü üzerinden tanır. Testlerde bu arayüzün sahte uygulaması kullanılmıştır.
- .NET ve Python süreçleri kod veya bellek paylaşmaz; aralarındaki bağ, sürüm numarası taşıyan bir JSON sözleşmesidir.
- Tahmin servisi kapalıyken fatura, stok ve cari işlemleri sürer; yalnızca ikmal önerisi 503 döner.
- İki servis aynı veritabanını kullanır. Python tarafı yalnızca `SELECT` çalıştırır; ancak bu sınır veritabanı yetkisiyle değil kodla sağlanmaktadır. Salt okunur bir SQL hesabı gelecek çalışmadır.

### 5.5. Çok kiracılı yapı

Bir veritabanında birden çok firmanın verisi tutulabilir. Firma kimliği istek gövdesinden alınmaz, doğrulanmış JWT içindeki `tenant_id` bilgisinden okunur. Koruma üç düzeyde uygulanmıştır: okumada `ErpDbContext` genel sorgu süzgeci, yazmada başka firmaya ait kaydı reddeden `SaveChanges` denetimi, veritabanında ise `TenantId` içeren bileşik yabancı anahtarlar.

## 6. Veritabanı Tasarımı

### 6.1. Ortak kolonlar ve bütünlük kuralları

**Tablo 5.** Bütün iş tablolarında bulunan kolonlar

| Kolon | Veri tipi | Görevi |
|---|---|---|
| `Id` | uniqueidentifier | Birincil anahtar (PK) |
| `TenantId` | uniqueidentifier | Firma kimliği; (TenantId, Id) ikilisi ayrıca benzersizdir ve yabancı anahtarların hedefidir |
| `CreatedAt`, `UpdatedAt` | datetimeoffset | Oluşturma ve değiştirme zamanı (`UpdatedAt` boş olabilir) |
| `CreatedBy` | uniqueidentifier, NULL | İşlemi yapan kullanıcı |
| `IsDeleted` | bit | Yumuşak silme işareti |
| `RowVersion` | rowversion | İyimser eşzamanlılık denetimi |

- Yabancı anahtarların tamamı `TenantId` ile birlikte tanımlanmış ve `ON DELETE NO ACTION` olarak ayarlanmıştır. Bir firmanın satırı başka bir firmanın kaydına bağlanamaz.
- Hareket tabloları esas kayıttır. `Products.CurrentStock` hareket miktarlarının, `Accounts.CurrentBalance` hareket tutarlarının toplamına eşittir.
- Hareketler silinmez ve değiştirilmez. İptal, `ReversalOfId` ile asıl harekete bağlanan ters kayıtla yapılır; filtreli benzersiz indeks aynı hareketin ikinci kez ters çevrilmesini engeller.
- Miktar ve birim fiyat `decimal(18,4)`, parasal toplamlar `decimal(18,2)` olarak saklanır.

### 6.2. ER diyagramı

Şema 16 iş tablosundan oluşur. Diyagramlar okunurluk için iki parçaya ayrılmış ve anahtar kolonlarla sınırlandırılmıştır; kolonların tamamı Bölüm 6.3'tedir.

```mermaid
erDiagram
    Accounts ||--o{ Invoices : "adına kesilir"
    Accounts ||--o{ CashTransactions : "öder / tahsil edilir"
    Accounts ||--o{ AccountMovements : "bakiyesini oluşturur"
    Invoices ||--|{ InvoiceItems : "içerir"
    Products ||--o{ InvoiceItems : "satılır / alınır"
    Products ||--o{ StockMovements : "stokunu oluşturur"
    Products ||--o{ StockAlerts : "uyarı üretir"
    InvoiceItems |o--o{ StockMovements : "kaynak"
    Invoices |o--o{ AccountMovements : "kaynak"
    CashTransactions |o--o{ AccountMovements : "kaynak"
    Accounts {
        uniqueidentifier Id PK
        nvarchar Code UK
        decimal CurrentBalance
    }
    Products {
        uniqueidentifier Id PK
        nvarchar Code UK
        decimal CriticalStock
        decimal CurrentStock
    }
    Invoices {
        uniqueidentifier Id PK
        uniqueidentifier AccountId FK
        uniqueidentifier GoodsReceiptId FK
        int Type
        int Status
        decimal GrandTotal
    }
    InvoiceItems {
        uniqueidentifier Id PK
        uniqueidentifier InvoiceId FK
        uniqueidentifier ProductId FK
        decimal Quantity
    }
    StockMovements {
        uniqueidentifier Id PK
        uniqueidentifier ProductId FK
        uniqueidentifier InvoiceItemId FK
        uniqueidentifier GoodsReceiptItemId FK
        uniqueidentifier ReversalOfId FK
        decimal Quantity
    }
    AccountMovements {
        uniqueidentifier Id PK
        uniqueidentifier AccountId FK
        uniqueidentifier InvoiceId FK
        uniqueidentifier CashTransactionId FK
        uniqueidentifier ReversalOfId FK
        decimal Amount
    }
    CashTransactions {
        uniqueidentifier Id PK
        uniqueidentifier AccountId FK
        decimal Amount
    }
    StockAlerts {
        uniqueidentifier Id PK
        uniqueidentifier ProductId FK
        datetimeoffset ResolvedAt
    }
```

*Şekil 4. ER diyagramı: cari, stok ve satış*

```mermaid
erDiagram
    Accounts ||--o{ PurchaseOrders : "tedarikçi"
    PurchaseOrders ||--|{ PurchaseOrderItems : "içerir"
    Products ||--o{ PurchaseOrderItems : "sipariş edilir"
    PurchaseOrders ||--o{ GoodsReceipts : "teslim alınır"
    GoodsReceipts ||--|{ GoodsReceiptItems : "içerir"
    PurchaseOrderItems ||--o{ GoodsReceiptItems : "karşılanır"
    GoodsReceiptItems |o--o{ StockMovements : "kaynak"
    GoodsReceipts |o--o{ Invoices : "faturalanır"
    Invoices ||--o| InvoiceTerms : "vadesi"
    Invoices ||--o{ PaymentAllocations : "kapatılır"
    CashTransactions ||--o{ PaymentAllocations : "dağıtılır"
    PurchaseOrders {
        uniqueidentifier Id PK
        uniqueidentifier AccountId FK
        datetimeoffset ExpectedAt
        int Status
    }
    PurchaseOrderItems {
        uniqueidentifier Id PK
        uniqueidentifier PurchaseOrderId FK
        uniqueidentifier ProductId FK
        decimal Quantity
    }
    GoodsReceipts {
        uniqueidentifier Id PK
        uniqueidentifier PurchaseOrderId FK
        datetimeoffset ReceivedAt
        int Status
    }
    GoodsReceiptItems {
        uniqueidentifier Id PK
        uniqueidentifier GoodsReceiptId FK
        uniqueidentifier PurchaseOrderItemId FK
        decimal Quantity
    }
    InvoiceTerms {
        uniqueidentifier Id PK
        uniqueidentifier InvoiceId FK
        date DueDate
    }
    PaymentAllocations {
        uniqueidentifier Id PK
        uniqueidentifier InvoiceId FK
        uniqueidentifier CashTransactionId FK
        decimal Amount
    }
    FinancialControls {
        uniqueidentifier Id PK
        date ClosedThrough
    }
    AuditEvents {
        uniqueidentifier Id PK
        nvarchar EntityType
        uniqueidentifier EntityId
    }
```

*Şekil 5. ER diyagramı: satın alma ve finansal kontrol. `FinancialControls` ve `AuditEvents` tablolarının başka tabloya yabancı anahtarı yoktur.*

![Kurulu veritabanının SSMS Database Diagram görüntüsü](Ekranlar/ssms-diyagram.png)

*Şekil 6. Kurulu veritabanının SSMS diyagramı: 16 tablo ve 23 yabancı anahtar. Görüntü ölçeği nedeniyle kısalan tablo adlarının tamamı Bölüm 6.3'tedir.*

### 6.3. Tablo yapıları

Aşağıda Tablo 5'teki ortak kolonlar tekrarlanmamıştır. FK, `TenantId` ile birlikte tanımlı bileşik yabancı anahtarı gösterir.

#### Accounts — Cari kartları (müşteri / tedarikçi)

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `Code` | nvarchar(50) |  | UNIQUE (TenantId, Code) |
| `Name` | nvarchar(200) |  | Unvan |
| `CurrentBalance` | decimal(18,2) |  | Hareketlerin toplamı; yalnızca iş katmanı değiştirir |
| `Address` | nvarchar(500), NULL |  |  |
| `Email` | nvarchar(254), NULL |  |  |
| `Phone` | nvarchar(30), NULL |  |  |
| `TaxNumber` | nvarchar(11), NULL |  | 10 haneli VKN / 11 haneli TCKN |
| `Type` | int, NULL |  | CHECK 1, 2, 3 (müşteri, tedarikçi, ikisi) |

#### Products — Stok kartları

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `Code` | nvarchar(50) |  | UNIQUE (TenantId, Code) |
| `Name` | nvarchar(200) |  |  |
| `Unit` | nvarchar(20) |  | Temel birim |
| `CriticalStock` | decimal(18,4) |  | CHECK ≥ 0; kritik stok eşiği |
| `CurrentStock` | decimal(18,4) |  | Hareketlerin toplamı; yalnızca iş katmanı değiştirir |

#### Invoices — Satış ve alış faturaları

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `Number` | nvarchar(50) |  | UNIQUE (TenantId, Number) |
| `IdempotencyKey` | nvarchar(100) |  | UNIQUE; aynı isteğin ikinci belge açmasını önler |
| `AccountId` | uniqueidentifier | FK |  |
| `Type` | int |  | CHECK 1, 2 (satış, alış) |
| `Status` | int |  | CHECK 1, 2, 3 (taslak, onaylı, iptal) |
| `InvoiceDate` | datetimeoffset |  |  |
| `NetTotal` | decimal(18,2) |  | CHECK ≥ 0 |
| `TaxTotal` | decimal(18,2) |  | CHECK ≥ 0 |
| `GrandTotal` | decimal(18,2) |  | CHECK = NetTotal + TaxTotal |
| `GoodsReceiptId` | uniqueidentifier, NULL | FK | Yalnızca alışta dolu olabilir (CHECK) |

#### InvoiceItems — Fatura satırları

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `InvoiceId` | uniqueidentifier | FK |  |
| `ProductId` | uniqueidentifier | FK |  |
| `LineNumber` | int |  | CHECK > 0; fatura içinde UNIQUE |
| `Quantity` | decimal(18,4) |  | CHECK > 0 |
| `UnitPrice` | decimal(18,4) |  | CHECK ≥ 0 |
| `TaxRate` | decimal(5,2) |  | CHECK 0–100 |
| `NetAmount` | decimal(18,2) |  | CHECK ≥ 0 |
| `TaxAmount` | decimal(18,2) |  | CHECK ≥ 0 |
| `TotalAmount` | decimal(18,2) |  | CHECK = NetAmount + TaxAmount |

#### StockMovements — Stok hareket defteri

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `InvoiceItemId` | uniqueidentifier, NULL | FK | Kaynaklardan yalnızca biri dolu (CHECK) |
| `ProductId` | uniqueidentifier | FK |  |
| `ReversalOfId` | uniqueidentifier, NULL | FK | Ters kaydın düzelttiği hareket; UNIQUE |
| `Quantity` | decimal(18,4) |  | CHECK ≠ 0; giriş artı, çıkış eksi |
| `OccurredAt` | datetimeoffset |  |  |
| `GoodsReceiptItemId` | uniqueidentifier, NULL | FK | Kaynaklardan yalnızca biri dolu (CHECK) |

#### AccountMovements — Cari hareket defteri

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `InvoiceId` | uniqueidentifier, NULL | FK | Kaynaklardan yalnızca biri dolu (CHECK) |
| `AccountId` | uniqueidentifier | FK |  |
| `ReversalOfId` | uniqueidentifier, NULL | FK | Ters kaydın düzelttiği hareket; UNIQUE |
| `Amount` | decimal(18,2) |  | Borç artı, alacak eksi |
| `OccurredAt` | datetimeoffset |  |  |
| `CashTransactionId` | uniqueidentifier, NULL | FK | Kaynaklardan yalnızca biri dolu (CHECK) |

#### CashTransactions — Tahsilat ve ödeme belgeleri

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `Number` | nvarchar(50) |  | UNIQUE (TenantId, Number) |
| `IdempotencyKey` | nvarchar(100) |  | UNIQUE |
| `AccountId` | uniqueidentifier | FK |  |
| `Type` | int |  | CHECK 1, 2 (tahsilat, ödeme) |
| `Status` | int |  | CHECK 1, 2, 3 |
| `TransactionDate` | datetimeoffset |  |  |
| `Amount` | decimal(18,2) |  | CHECK > 0 |
| `Description` | nvarchar(500), NULL |  |  |

#### PurchaseOrders — Satın alma siparişleri

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `Number` | nvarchar(50) |  | UNIQUE (TenantId, Number) |
| `IdempotencyKey` | nvarchar(100) |  | UNIQUE |
| `AccountId` | uniqueidentifier | FK | Tedarikçi |
| `ExpectedAt` | datetimeoffset |  | Beklenen teslim tarihi |
| `Status` | int |  | CHECK 1, 2, 3 |

#### PurchaseOrderItems — Sipariş satırları

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `PurchaseOrderId` | uniqueidentifier | FK |  |
| `ProductId` | uniqueidentifier | FK | Sipariş içinde UNIQUE |
| `Quantity` | decimal(18,4) |  | CHECK > 0 |
| `UnitPrice` | decimal(18,4) |  | CHECK ≥ 0 |
| `TaxRate` | decimal(5,2) |  | CHECK 0–100 |

#### GoodsReceipts — Mal kabul belgeleri

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `Number` | nvarchar(50) |  | UNIQUE (TenantId, Number) |
| `IdempotencyKey` | nvarchar(100) |  | UNIQUE |
| `PurchaseOrderId` | uniqueidentifier | FK |  |
| `AccountId` | uniqueidentifier | FK | Siparişin carisiyle aynı olmak zorunda |
| `ReceivedAt` | datetimeoffset |  |  |
| `Status` | int |  | CHECK 2, 3 (onaylı, iptal) |

#### GoodsReceiptItems — Mal kabul satırları

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `GoodsReceiptId` | uniqueidentifier | FK |  |
| `PurchaseOrderItemId` | uniqueidentifier | FK | Mal kabul içinde UNIQUE |
| `ProductId` | uniqueidentifier | FK | Sipariş satırının ürünüyle aynı |
| `Quantity` | decimal(18,4) |  | CHECK > 0 |

#### StockAlerts — Kritik stok alarmları

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `ProductId` | uniqueidentifier | FK | Ürün başına tek açık alarm (filtreli UNIQUE) |
| `StockAtAlert` | decimal(18,4) |  | Alarm anındaki stok |
| `CriticalStock` | decimal(18,4) |  | Alarm anındaki eşik |
| `ResolvedAt` | datetimeoffset, NULL |  | NULL ise alarm açıktır |

#### InvoiceTerms — Fatura vadeleri

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `InvoiceId` | uniqueidentifier | FK | UNIQUE; fatura başına tek vade |
| `DueDate` | date |  |  |

#### PaymentAllocations — Ödeme–fatura eşlemeleri

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `IdempotencyKey` | nvarchar(100) |  | UNIQUE |
| `AccountId` | uniqueidentifier | FK | Fatura ve ödemenin ortak carisi |
| `InvoiceId` | uniqueidentifier | FK |  |
| `CashTransactionId` | uniqueidentifier | FK |  |
| `Amount` | decimal(18,2) |  | CHECK > 0 |
| `IsReversed` | bit |  |  |
| `ReversedAt` | datetimeoffset, NULL |  | CHECK: yalnızca çözülmüş eşlemede dolu |

#### FinancialControls — Dönem kapanışı

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `ClosedThrough` | date |  | Firma başına tek kayıt (UNIQUE) |

#### AuditEvents — Değişiklik geçmişi

| Kolon | Veri tipi | Anahtar | Kısıt / açıklama |
|---|---|---|---|
| `EntityType` | nvarchar(80) |  |  |
| `EntityId` | uniqueidentifier |  | Değişen kaydın kimliği |
| `Action` | nvarchar(20) |  |  |
| `ChangesJson` | nvarchar(max) |  | Eski ve yeni değerler |
| `Reason` | nvarchar(500), NULL |  |  |
| `TraceId` | nvarchar(32), NULL |  | İstek izleme kimliği |

### 6.4. Test verisi ve varsayımlar

Projede gerçek işletme verisi kullanılmamıştır. Rastgele sayı üreteci sabit tohumla (`seed = 42`) çalıştırılarak birbirinden bağımsız iki yapay veri seti üretilmiştir.

**Tablo 6.** Yapay veri setleri

| Özellik | Değerlendirme verisi | Demo firması |
|---|---|---|
| Üreten betik | `seed_synthetic_data.py` | `demo_company.py` |
| Amaç | Model hatasının ölçülmesi | Uygulamanın gösterimi |
| Ürün / cari | 3 / 1 | 10 / 13 (5 tedarikçi, 8 müşteri) |
| Tarih aralığı | 23.12.2024–22.12.2026 (730 gün) | 22.12.2024–21.12.2026 |
| Fatura / fatura satırı | 731 / 2.193 (biri açılış alışı) | 2.421 / 13.793 (2.157 onaylı satış) |
| Stok / cari hareketi | 2.193 / 731 | 13.793 / 3.430 |
| Diğer belgeler | — | 265 sipariş, 263 mal kabul, 1.009 tahsilat/ödeme, 14 alarm |

Değerlendirme verisinde *p* numaralı ürünün (p = 0, 1, 2) günlük satışı, ortalaması aşağıdaki çarpımla bulunan Poisson dağılımından çekilmiştir:

```text
ortalama = (18 + 8p) × mevsim × hafta sonu × kampanya
mevsim     = 1 + 0,35 · sin(2π · yılın günü / 365,25 + 0,3p)
hafta sonu = 0,45 (cumartesi, pazar)    diğer günler 1
kampanya   = 2,2  (20–27 Kasım ve 10–15 Haziran)    diğer günler 1
```

Demo firması kurgusal bir kırtasiye toptancısıdır. Varsayımları şunlardır: KDV %20, müşteri vadesi 30 gün, tedarikçi vadesi 45 gün, aylık %1,5 fiyat artışı, tedarikçi başına 14 günde bir sipariş ve eldeki stokla sınırlı satış. Tablodaki sayılar kurulum anına aittir; genel test koşusu demo firmasına iptal edilmiş üç kontrol belgesi eklemektedir.

## 7. Backend Geliştirme

### 7.1. Klasör ve sınıf yapısı

```text
03_BACKEND_SOURCE_CODE/
├─ ERP.sln
├─ ERP.Entities/        BaseEntity, Account, Product, Invoice, InvoiceItem, StockMovement, AccountMovement,
│                       CashTransaction, StockAlert, Procurement.cs (sipariş, mal kabul), FinancialControls.cs
├─ ERP.DataAccess/      ErpDbContext, ErpDbContextFactory, ICurrentTenant, model yapılandırmaları
│  └─ Migrations/       InitialCreate, AddCashTransactions, AddProcurement, AddFinancialControls,
│                       AddAccountDetailsAndStockAlerts
├─ ERP.Business/        MasterService, InvoiceService, CashTransactionService, ProcurementService,
│                       FinancialControlService, QueryService, StockAlarm, StockOutlook, MrpService,
│                       OrderPlanningService, ForecastClient, FinanceGuard, BusinessCalendar, Validators
├─ ERP.WebAPI/          Program, ApiInfrastructure (CurrentTenant, ErrorMiddleware), *Registration sınıfları
├─ ERP.IntegrationChecks/   SQL Server ve HTTP üzerinde çalışan sunucu kontrolleri
└─ ERP.MrpChecks/           .NET → Python → SQL Server uçtan uca kontrolleri
```

### 7.2. API uç noktaları

Bütün uçlar minimal API biçiminde tanımlanmıştır. **Rol** sütununda **O** okuma (Viewer, Operator, Admin), **Y** yazma (Operator, Admin), **A** yalnızca Admin, **—** kimlik gerektirmeyen ucu gösterir. Başarılı yanıt 200'dür. Hatalar 400, 401, 403, 404, 409 ve 500; tahmin çağıran uçlarda ayrıca 422, 502 ve 503 kodlarıyla döner.

**Tablo 7.** API uç noktaları (57 işlem)

| Metot | URL | İşlev | İstek → yanıt | Rol |
|---|---|---|---|---|
| GET | `/health/live` | Uygulamanın ayakta olduğunu bildirir | `Health` | — |
| GET | `/health/ready` | SQL Server ve tahmin servisine ulaşılabildiğini denetler | `ReadinessView` | — |
| GET | `/api/session` | Oturumdaki kullanıcı, firma ve rolleri verir | `Session` | O |
| GET | `/api/products` | Ürünleri sayfalı listeler; arama, sıralama, kritik ve arşiv süzgeci | `PageProductView` | O |
| POST | `/api/products` | Ürün kartı açar | `ProductWrite` → `ProductView` | Y |
| GET | `/api/products/{id}` | Tek ürünü getirir | `ProductView` | O |
| PUT | `/api/products/{id}` | Ürün kartını günceller | `ProductEdit` → `ProductView` | Y |
| DELETE | `/api/products/{id}` | Kullanılmamış kartı siler (geri alınabilir) | `ProductView` | Y |
| PUT | `/api/products/{id}/archive` | Kartı arşivler veya geri alır | `ArchiveWrite` → `ProductView` | Y |
| GET | `/api/products/{id}/movements` | Fatura kaynaklı stok ekstresi (ilk sürüm) | `StatementView` | O |
| GET | `/api/v2/products/{id}/movements` | Fatura ve mal kabul kaynaklı stok ekstresi | `StockStatementV2` | O |
| GET | `/api/stock-alerts` | Kritik stok alarmlarını listeler; açık/kapalı süzgeci | `PageStockAlertView` | O |
| GET | `/api/accounts` | Carileri sayfalı listeler; tür süzgeci | `PageAccountView` | O |
| POST | `/api/accounts` | Cari kart açar | `AccountWrite` → `AccountView` | Y |
| GET | `/api/accounts/{id}` | Tek cariyi getirir | `AccountView` | O |
| PUT | `/api/accounts/{id}` | Cari kartı günceller | `AccountEdit` → `AccountView` | Y |
| DELETE | `/api/accounts/{id}` | Kullanılmamış cariyi siler (geri alınabilir) | `AccountView` | Y |
| PUT | `/api/accounts/{id}/archive` | Cariyi arşivler veya geri alır | `ArchiveWrite` → `AccountView` | Y |
| GET | `/api/accounts/{id}/statement` | Fatura kaynaklı cari ekstre (ilk sürüm) | `StatementView` | O |
| GET | `/api/v2/accounts/{id}/statement` | Fatura, tahsilat ve ödeme kaynaklı cari ekstre | `AccountStatementV2` | O |
| GET | `/api/invoices` | Faturaları listeler; cari, tür, durum, tarih süzgeci | `PageInvoiceSummary` | O |
| POST | `/api/invoices` | Taslak fatura oluşturur | `InvoiceWrite` → `InvoiceView` | Y |
| GET | `/api/invoices/{id}` | Faturayı satırlarıyla getirir | `InvoiceView` | O |
| PUT | `/api/invoices/{id}` | Taslağı günceller | `InvoiceEdit` → `InvoiceView` | Y |
| POST | `/api/invoices/{id}/post` | Onaylar; stok ve cari hareketlerini yazar | `VersionWrite` → `InvoiceView` | Y |
| POST | `/api/invoices/{id}/cancel` | İptal eder; ters hareket yazar | `VersionWrite` → `InvoiceView` | Y |
| GET | `/api/invoices/{id}/allocations` | Faturanın ödeme eşlemelerini listeler | `PageAllocationView` | O |
| PUT | `/api/invoices/{id}/due-date` | Vade tarihini belirler | `DueDateWrite` → `OpenInvoiceView` | Y |
| GET | `/api/open-invoices` | Açık faturaları ve kalan tutarları listeler | `PageOpenInvoiceView` | O |
| GET | `/api/cash-transactions` | Tahsilat ve ödemeleri listeler | `PageCashTransactionView` | O |
| POST | `/api/cash-transactions` | Taslak tahsilat/ödeme oluşturur | `CashTransactionWrite` → `CashTransactionView` | Y |
| GET | `/api/cash-transactions/{id}` | Tek belgeyi getirir | `CashTransactionView` | O |
| PUT | `/api/cash-transactions/{id}` | Taslağı günceller | `CashTransactionEdit` → `CashTransactionView` | Y |
| POST | `/api/cash-transactions/{id}/post` | Onaylar; cari hareketi yazar | `VersionWrite` → `CashTransactionView` | Y |
| POST | `/api/cash-transactions/{id}/cancel` | İptal eder; ters hareket yazar | `VersionWrite` → `CashTransactionView` | Y |
| POST | `/api/payment-allocations` | Ödemeyi faturayla eşler | `AllocationWrite` → `AllocationView` | Y |
| POST | `/api/payment-allocations/{id}/reverse` | Eşlemeyi çözer | `VersionWrite` → `AllocationView` | Y |
| GET | `/api/purchase-orders` | Siparişleri listeler | `PageOrderView` | O |
| POST | `/api/purchase-orders` | Taslak sipariş oluşturur | `PurchaseOrderWrite` → `OrderView` | Y |
| GET | `/api/purchase-orders/{id}` | Siparişi satırlarıyla getirir | `OrderView` | O |
| PUT | `/api/purchase-orders/{id}` | Taslağı günceller | `PurchaseOrderEdit` → `OrderView` | Y |
| POST | `/api/purchase-orders/{id}/post` | Siparişi onaylar | `VersionWrite` → `OrderView` | Y |
| POST | `/api/purchase-orders/{id}/cancel` | Siparişi iptal eder | `VersionWrite` → `OrderView` | Y |
| GET | `/api/goods-receipts` | Mal kabulleri listeler | `PageReceiptView` | O |
| POST | `/api/goods-receipts` | Tam veya kısmi mal kabul yapar; stoku artırır | `ReceiptWrite` → `ReceiptView` | Y |
| GET | `/api/goods-receipts/{id}` | Mal kabulü getirir | `ReceiptView` | O |
| POST | `/api/goods-receipts/{id}/cancel` | Mal kabulü iptal eder; ters hareket yazar | `VersionWrite` → `ReceiptView` | Y |
| POST | `/api/goods-receipts/{id}/invoice` | Teslimden alış faturası taslağı oluşturur | `ReceiptInvoiceWrite` → `InvoiceView` | Y |
| POST | `/api/mrp/suggestions` | Girilen beklenen girişle ikmal önerisi hesaplar | `MrpRequest` → `MrpResult` | Y |
| POST | `/api/mrp/from-orders` | Beklenen girişi açık siparişlerden alarak öneri hesaplar | `OrderMrpRequest` → `MrpResult` | Y |
| GET | `/api/overview` | Kart ve belge sayıları ile toplamlar | `OverviewView` | O |
| GET | `/api/dashboard` | Pano: ciro, siparişler, kritik stok, aylık satış | `DashboardView` | O |
| GET | `/api/financial-period` | Kapalı dönemin son gününü verir | `PeriodView` | O |
| POST | `/api/financial-period/close` | Dönemi seçilen güne kadar kapatır | `PeriodWrite` → `PeriodView` | A |
| GET | `/api/audit-events` | Değişiklik geçmişini listeler | `PageAuditView` | A |
| GET | `/api/assistant/status` | İsteğe bağlı yerel sohbet modelinin açık olup olmadığı | `AssistantAvailability` | O |
| POST | `/api/assistant/chat` | Özet sayılarla yerel modele soru sorar (varsayılan: kapalı) | `AssistantQuestion` → `AssistantAnswer` | O |

### 7.3. Örnek istek ve yanıtlar

Taslak fatura isteği (`Api_Examples.http`; kimlikler kısaltılmıştır):

```text
POST /api/invoices
Authorization: Bearer <erişim belirteci>

{ "number": "ALIS-001", "idempotencyKey": "alis-001", "accountId": "…", "type": 2,
  "invoiceDate": "2026-11-22T12:00:00+03:00",
  "items": [ { "productId": "…", "quantity": 2, "unitPrice": 100, "taxRate": 20 } ] }
```

Yanıt, `InvoiceView` şemasındadır. Sunucu bu istek için `netTotal` 200, `taxTotal` 40 ve `grandTotal` 240 değerlerini hesaplar, `status` alanını 1 (taslak) olarak döndürür. Onay için `POST /api/invoices/{id}/post` ucuna yalnızca `{ "rowVersion": "…" }` gönderilir.

Kullanımdaki bir belge numarasıyla yapılan isteğe test koşusunda alınan gerçek hata yanıtı:

```json
{ "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10", "title": "İstek reddedildi.", "status": 409,
  "detail": "Bu belge numarası daha önce kullanıldı.", "traceId": "c3e4128f5055b6b28f6598ae4d5648dd" }
```

`POST /api/mrp/suggestions` ucunun 23.12.2026 tarihli uçtan uca testte kaydedilen yanıtı (`artifacts/Mrp_E2E_Result.json`; ilk ürün, günlük diziler çıkarılmış, kesirler yuvarlanmıştır):

```json
{ "planningDate": "2026-12-23", "incomingQuantitySource": "planner_input",
  "suggestions": [ { "code": "DEMO-P1", "leadTimeDays": 30, "currentStock": 100, "safetyStock": 50,
      "confirmedIncomingQuantity": 0, "predictedDemand": 445.9108, "suggestedPurchaseQuantity": 396,
      "selectedModel": "xgboost", "selectedModelTestMae": 4.690, "baselineTestMae": 5.033,
      "modelUnderperformsBaseline": false } ],
  "skipped": [] }
```

### 7.4. Kritik Stok Seviyesi Uyarı Sistemi

Kural, stoku veya eşiği değiştiren her işlemde (fatura onayı ve iptali, mal kabul ve iptali, ürün kartı değişikliği) aynı transaction içinde değerlendirilir. Bu nedenle stok değişip alarmın yazılmadığı bir ara durum oluşmaz. Eşik 0 ise ürün izlenmez; bir ürünün aynı anda en fazla bir açık alarmı bulunur.

```csharp
// ERP.Business/CardRules.cs: kritik ürünün tek tanımı; pano, liste ve alarm aynı kuralı kullanır
public static readonly Expression<Func<Product, bool>> IsCritical = x => x.CriticalStock > 0 && x.CurrentStock <= x.CriticalStock;

// ERP.Business/StockAlarm.cs (Evaluate): SaveChanges öncesinde, değişen her ürün için
var critical = !product.IsDeleted && IsCritical(product);
var alert = open.GetValueOrDefault(product.Id);
if (critical && alert is null)
    db.StockAlerts.Add(new StockAlert
    {
        ProductId = product.Id,
        StockAtAlert = product.CurrentStock,
        CriticalStock = product.CriticalStock
    });
else if (!critical && alert is not null)
    alert.ResolvedAt = DateTimeOffset.UtcNow;
```

![Bildirim paneli: açık kritik stok alarmları ve geciken sipariş](Ekranlar/bildirim.png)

*Şekil 7. Açık alarmların bildirim panelinde gösterimi (yapay demo verisi)*

### 7.5. Fatura onayı ve tutarlılık

Onay işlemi tek transaction içinde sırasıyla şunları yapar: firma düzeyinde kilit alınır, istemcinin gönderdiği `RowVersion` güncel değerle karşılaştırılır, dönem ve tarih denetlenir, stok ve bakiye değişimi uygulanır, hareketler yazılır. Adımlardan biri başarısız olursa hiçbir değişiklik kalıcı olmaz.

```csharp
// ERP.Business/InvoiceService.cs (Change): onay ve iptal aynı yolu ters işaretle izler
decimal delta = group.Sum(x => x.Quantity) * (i.Type == InvoiceType.Sale ? -1 : 1) * (cancel ? -1 : 1);
var p = products[group.Key];
if (p.CurrentStock + delta < 0)
    throw new BusinessException(409, "Yetersiz stok; işlem bütünüyle geri alındı.");
p.ApplyStockDelta(delta);
```

Mal kabule bağlı alış faturası yalnızca cari hareketi üretir; stok mal kabulde artırıldığı için ikinci kez artırılmaz.

### 7.6. Güvenlik ve doğrulama önlemleri

**Tablo 8.** Uygulanan güvenlik ve doğrulama önlemleri

| Önlem | Uygulama |
|---|---|
| Kimlik doğrulama | JWT'nin imzası, yayımcısı, hedef kitlesi ve süresi denetlenir; saat sapması payı 30 saniyedir. Tarayıcı authorization code + PKCE (S256) kullanır, belirteç yalnızca bellekte tutulur |
| Yetkilendirme | `Read`, `Write` ve `Admin` politikaları; ayrıca geçerli `tenant_id` ve `sub` zorunludur |
| Firma ayrımı | Sorgu süzgeci, yazma denetimi ve bileşik yabancı anahtar (Bölüm 5.5) |
| Girdi doğrulama | FluentValidation: uzunluk, sayı aralığı ve ondalık sınırı, tarih, e-posta, telefon, 10/11 haneli vergi/kimlik numarası; iş katmanında belge ile cari türünün uyumu ve adetle sayılan birimlerde tam sayı miktar; veritabanında `CHECK` kısıtları |
| Yinelenen istek | `IdempotencyKey`: aynı içerik mevcut belgeyi döndürür, farklı içerik 409 alır |
| Eşzamanlılık | `RowVersion` uyuşmazlığı, kilit zaman aşımı ve benzersizlik ihlali 409'a çevrilir |
| Hata yanıtı | Problem Details biçimi ve izleme kimliği; beklenmeyen hatada iç ayrıntı istemciye verilmez |
| Gizli bilgiler | Bağlantı dizesi ve anahtarlar ortam değişkeninden okunur; depoda bulunmaz. Eksikse uygulama başlamaz |
| Servisler arası erişim | Firma başına ayrı, en az 32 karakterlik anahtar; Python tarafında sabit süreli karşılaştırma |
| Değişiklik geçmişi | Her kayıt değişikliğinin eski/yeni değeri `AuditEvents` tablosuna aynı transaction içinde yazılır |

Yapılandırmanın maskelenmiş biçimi aşağıdadır. Projede `appsettings.json` dosyası kullanılmamıştır; geliştirme ortamında bu değişkenleri `development.ps1` ayarlar.

```text
Jwt__Authority           = https://<kimlik sunucusu>/realms/<alan>
Jwt__Audience            = erp-api
ConnectionStrings__ERP   = Server=<sunucu>;Database=<veritabanı>;…
Ai__BaseUrl              = http://127.0.0.1:8000/
Ai__TenantKeys__<firma>  = ********************************
```

## 8. Yapay Zeka Modülü ve Entegrasyon

### 8.1. Veri ön işleme

Tahmin servisi eğitim verisini ERP veritabanından kendisi okur (`repository.py`). Uygulanan adımlar şunlardır:

1. Yalnızca onaylı satış faturalarının satırları alınır; taslak ve iptal belgeler ile alışlar dışarıda bırakılır.
2. Fatura zamanı Türkiye saatine çevrilir ve ürün başına günlük toplam bulunur. En fazla son 730 gün kullanılır; seri bir önceki günde biter.
3. İlk satıştan sonraki satışsız günler 0 ile doldurulur, böylece kesintisiz bir günlük seri elde edilir.
4. 180 günden kısa seri için tahmin üretilmez; servis 422 yanıtıyla nedenini bildirir.

### 8.2. Özellik mühendisliği

**Tablo 9.** Modele verilen on özellik (`Demand_Forecasting.py`, `features`)

| Grup | Özellikler | Amaç |
|---|---|---|
| Takvim | Haftanın günü; yılın gününün sinüs ve kosinüsü | Haftalık ve yıllık mevsimsellik |
| Eğilim | Serinin başından geçen gün sayısı | Uzun dönemli artış veya azalış |
| Gecikme | 1, 7, 14 ve 28 gün önceki satış | Yakın geçmiş ve haftalık tekrar |
| Hareketli ortalama | Son 7 ve son 28 günün ortalaması | Satış düzeyi |

Otuz günlük tahmin özyinelemeli üretilir: her günün tahmini seriye eklenir ve sonraki günün gecikme özelliklerini oluşturur. Negatif çıktılar 0'a çekilir. Gelecekteki gerçek satış hiçbir özelliğe girmez.

### 8.3. Eğitim, doğrulama ve test ayrımı

Zaman serisinde rastgele bölme geleceğin bilgisini eğitime sızdıracağı için veri zaman sırasıyla ayrılmıştır:

- **Doğrulama:** 24.09.2026 ve 24.10.2026 tarihlerinde başlayan 30'ar günlük iki pencere. Her pencerede model yalnızca o tarihten önceki veriyle eğitilir.
- **Model seçimi:** XGBoost ile haftalık referanstan, iki penceredeki ortalama MAE değeri düşük olan seçilir; eşitlikte referans tercih edilir.
- **Test:** 23.11.2026–22.12.2026 arasındaki son 30 gün. Bu dönem model seçiminde kullanılmaz.
- **Canlı tahmin:** Seçilen yöntem bütün geçmişle yeniden eğitilerek gelecek 30 gün için çalıştırılır.

Haftalık referans (seasonal naive), her gün için yedi gün önceki satışı tahmin olarak kullanan basit yöntemdir. Karmaşık bir modelin yararlı sayılabilmesi için bu yöntemi geçmesi beklenir.

```python
# 04_AI_MODULE/Demand_Forecasting.py: hiperparametreler
model = XGBRegressor(n_estimators=160, max_depth=3, learning_rate=.05,
                     objective="reg:squarederror", n_jobs=1, random_state=42,
                     subsample=1, colsample_bytree=1, tree_method="hist")
```

Hiperparametreler sabittir; otomatik hiperparametre araması yapılmamıştır.

### 8.4. Sonuçlar

**Tablo 10.** Son 30 günlük test sonuçları (yapay veri; MAE ve RMSE adet/gün, MAPE ve WAPE yüzde)

| Ürün | Yöntem | MAE | RMSE | MAPE (%) | WAPE (%) |
|---|---|---|---|---|---|
| Demo 1 | XGBoost | 4,69 | 5,79 | 34,29 | 31,48 |
|  | Haftalık referans | 5,03 | 6,83 | 37,55 | 33,78 |
| Demo 2 | XGBoost | 13,76 | 14,69 | 86,62 | 56,49 |
|  | Haftalık referans | 12,60 | 17,04 | 71,18 | 51,71 |
| Demo 3 | XGBoost | 11,10 | 13,29 | 35,49 | 30,94 |
|  | Haftalık referans | 15,07 | 20,43 | 45,25 | 42,01 |

**Tablo 11.** Doğrulama pencerelerinde MAE ve seçilen yöntem

| Ürün | Pencere 1: XGBoost / referans | Pencere 2: XGBoost / referans | Ortalama: XGBoost / referans | Seçilen |
|---|---|---|---|---|
| Demo 1 | 2,28 / 3,77 | 2,27 / 3,13 | 2,28 / 3,45 | XGBoost |
| Demo 2 | 3,08 / 4,17 | 4,06 / 6,57 | 3,57 / 5,37 | XGBoost |
| Demo 3 | 3,35 / 3,37 | 4,13 / 5,60 | 3,74 / 4,48 | XGBoost |

Demo 1 ve Demo 3 için XGBoost dört ölçütte de daha düşük hata vermiştir. Demo 2'de doğrulama pencereleri XGBoost'u seçtirmiş, bağımsız testte ise haftalık referansın MAE değeri daha düşük çıkmıştır. Bu ürünün 23–27 Kasım kampanya günlerinde XGBoost günde ortalama 12,69 adet eksik, kalan 25 günde 13,98 adet fazla tahmin yapmıştır. Satışların azaldığı bu ikinci bölümde MAPE %99,05'e yükselmiştir. Bu nedenle planlayıcı her ürün için referans hatasını ve model uyarısını birlikte görür.

**Kayan pencereli ikinci değerlendirme.** Tek bir test döneminin şansa bağlı olabileceği düşünülerek 20.11.2026 tarihi esas alınan ve art arda üç 30 günlük pencereden oluşan ayrı bir değerlendirme yapılmıştır.

**Tablo 12.** Kayan pencereli değerlendirme (üç pencerenin birleşik hatası; yapay veri)

| Ürün | Yöntem | MAE | RMSE | MAPE (%) | Pencere MAE değerleri |
|---|---|---|---|---|---|
| Demo 1 | Seçilen yöntem | 3,17 | 4,09 | 39,58 | 3,18 / 3,77 / 2,56 |
|  | Haftalık referans | 3,64 | 4,88 | 42,20 | 3,83 / 3,77 / 3,33 |
| Demo 2 | Seçilen yöntem | 3,61 | 5,08 | 30,57 | 4,49 / 3,02 / 3,31 |
|  | Haftalık referans | 3,93 | 4,90 | 33,79 | 4,67 / 3,27 / 3,87 |
| Demo 3 | Seçilen yöntem | 4,75 | 7,52 | 25,45 | 3,71 / 3,27 / 7,27 |
|  | Haftalık referans | 3,97 | 4,77 | 22,87 | 4,03 / 4,07 / 3,80 |

İlk iki üründe seçilen yöntemin MAE değeri daha düşüktür; ancak Demo 2'de RMSE referansın biraz üzerindedir. Demo 3'te ise seçilen yöntem referanstan **kötü** sonuç vermiştir; farkı üçüncü penceredeki sapma oluşturmaktadır (MAE 7,27'ye karşı 3,80). Dolayısıyla XGBoost'un her dönemde üstün olduğu söylenemez. Bu nedenle arayüzde her öneriyle birlikte referans modelin hatası da gösterilir ve seçilen yöntem referansın gerisindeyse kullanıcı uyarılır.

### 8.5. Gerçek ve tahmin grafiği

![Son 30 günlük testte gerçekleşen satış, XGBoost tahmini ve haftalık referans](Ekranlar/gercek-tahmin.svg)

*Şekil 8. Test döneminde günlük gerçekleşen satış ve tahminler, adet/gün (yapay veri; panellerin ölçekleri farklıdır)*

Testin ilk beş günü kampanya dönemidir. Haftalık referans, testten hemen önceki yedi günü tekrarlar. Bu aralıkta 20–22 Kasım kampanyası da bulunduğu için sonraki haftalarda aynı satış sıçramasını bekler. XGBoost da özellikle Demo 2'de kampanya sonrası satış düzeyini yüksek tahmin etmiştir. Grafik `build_report.py` tarafından aynı tohumla yeniden hesaplanır; hatalar kayıtlı sonuçlardan saparsa rapor üretilmez.

### 8.6. .NET ve Python arasındaki veri akışı

```mermaid
sequenceDiagram
    actor K as Kullanıcı (Operator)
    participant A as ERP.WebAPI
    participant M as MrpService
    participant P as Tahmin servisi (Python)
    participant D as SQL Server
    K->>A: POST /api/mrp/suggestions (JWT)
    A->>M: Suggest(ürünler, tedarik süresi)
    M->>D: Ürünleri ve RowVersion değerlerini oku
    M->>P: GET /v1/forecast/{productId}<br/>Bearer anahtar + X-Tenant-Id
    P->>D: Onaylı satışları oku (SELECT)
    P->>P: Doğrula, yöntem seç, 30 gün tahmin et
    P-->>M: JSON: günlük tahmin ve hata ölçüleri
    M->>M: Yanıtı denetle, öneriyi hesapla
    M->>D: Stok sürümü değişmiş mi?
    M-->>A: MrpResult
    A-->>K: 200 öneri / 409 stok değişti / 422, 502, 503 neden
```

*Şekil 9. İkmal önerisinin istek akışı*

Haberleşme HTTP üzerinden JSON ile yapılır. Python servisinin yanıtından bir kesit (Demo 1, 23.12.2026; diziler kısaltılmış, kesirler yuvarlanmıştır):

```json
{ "schema_version": 1, "horizon_days": 30, "trained_through": "2026-12-22", "selected_model": "xgboost",
  "total_predicted_quantity": 445.9108,
  "daily_forecast": [ { "date": "2026-12-23", "quantity": 16.3488 }, … ],
  "test_metrics": { "xgboost": { "mae": 4.690, "rmse": 5.790, "mape_percent": 34.293 },
                    "seasonal_naive": { "mae": 5.033, "rmse": 6.829, "mape_percent": 37.548 } } }
```

.NET tarafı yanıtı kullanmadan önce sürümü, firma ve ürün kimliğini, 30 ardışık günü ve günlük toplamı denetler. Çağrı 30 saniye, yanıt 64 KB ile sınırlıdır. Tahmin alınamazsa talep 0 sayılmaz, hata kullanıcıya bildirilir. Öneri aşağıdaki kuralla hesaplanır:

```csharp
// ERP.Business/MrpService.cs
decimal demand = prediction.DailyForecast.Take(input.LeadTimeDays).Sum(x => x.Quantity);
decimal shortage = Math.Max(0, demand + product.CriticalStock - product.CurrentStock - input.ConfirmedIncomingQuantity);
decimal quantity = ProductRules.RoundUpToOrder(shortage, product.Unit);
```

Demo 1 için 30 günlük tahmin 445,91 adet, kritik eşik 50 ve mevcut stok 100 adettir. Beklenen giriş sıfırken açık 395,91 adettir. Tam sayıya yukarı yuvarlama sonucunda 396 adet önerilir. `POST /api/mrp/from-orders` ucu beklenen girişi kullanıcıdan istemez; tedarik süresi içinde beklenen açık siparişlerin teslim edilmemiş miktarından hesaplar. Gecikmiş siparişler varsayılan olarak hesaba katılır ve ayrıca gösterilir; `includeOverdue: false` seçimiyle dışarıda bırakılır.

![İkmal önerisi ekranı: tahmini talep, önerilen miktar ve model hatası](Ekranlar/ikmal.png)

*Şekil 10. İkmal önerisi ekranı (yapay demo verisi)*

## 9. Test, Doğrulama ve Çalıştırma Rehberi

### 9.1. Test yaklaşımı

Kontroller `run_general_checks.ps1` betiğiyle tek komutla çalıştırılır. Veritabanı kontrolleri sahte bir depo yerine gerçek SQL Server LocalDB üzerinde, benzersiz adlı geçici veritabanlarında yapılır.

**Tablo 13.** Son genel koşu (23.12.2026, 00:05–00:09)

| Kontrol grubu | Başarılı | Başarısız |
|---|---|---|
| Sunucu: iş kuralları, SQL, HTTP, yetki, sözleşme | 426 | 0 |
| Arayüz (Vitest) | 190 | 0 |
| Python birim | 41 | 0 |
| Python SQL ve servis | 17 | 0 |
| Uçtan uca tahmin ve ikmal (.NET → Python → SQL) | 45 | 0 |
| **Toplam** | **719** | **0** |

Aynı koşuda üç rolle gerçek Keycloak girişi, canlı ikmal hesabı ve yeniden başlatma sonrası verinin korunması da sınanmıştır.

### 9.2. Senaryo bazlı testler

Kontrol adları koşu günlüğünde geçtiği biçimde verilmiştir.

**Tablo 14.** Seçilmiş test senaryoları

| Test adı | Girdi | Beklenen sonuç | Gerçekleşen sonuç | Durum |
|---|---|---|---|---|
| **T-01** Alış onayı `purchase receipt and repeat posting`, `purchase credit including tax` | 10 adet × 10 TL, KDV %20; onay iki kez gönderilir | Stok 10, cari bakiye −120; ikinci onay etkisiz | Stok 10, bakiye −120; tek hareket | Başarılı |
| **T-02** Satış onayı `sale debit including tax` | 3 adet × 10 TL, KDV %20 | Stok 7, bakiye −84 | Stok 7, bakiye −84 | Başarılı |
| **T-03** Yetersiz stok `insufficient stock rolls back`, `failed posting leaves no partial ledger` | Stok 7 iken 100 adetlik satış onayı | Ret; belge taslak kalır, hareket yazılmaz | Ret; hareket sayısı değişmedi | Başarılı |
| **T-04** Eşzamanlı satış `stale concurrent stock version rejected` | Stok 7 iken aynı anda iki adet 5'lik satış | Biri reddedilir | İkincisi reddedildi, stok 2 | Başarılı |
| **T-05** Yinelenen istek `idempotent draft retry`, `idempotency payload conflict` | Aynı anahtarla aynı, sonra farklı içerik | Önce aynı belge, sonra ret | Aynı kimlik döndü; farklı içerik reddedildi | Başarılı |
| **T-06** İptal `reversal restores stock exactly once` | Onaylı satışın iki kez iptali | Stok bir kez geri gelir | Tek ters hareket | Başarılı |
| **T-07** Kritik stok alarmı `stok tam eşiğe indiğinde alarm üretilir` | Eşik 5; stok 10'dan önce 4, sonra 1 adet satış | İlk satışta alarm yok, stok 5 olunca alarm açılır | Alarm stok 5'te açıldı | Başarılı |
| **T-08** Mükerrer alarm `açık alarm varken ikinci kayıt oluşmaz…` | Açık alarm varken 2 adet satış | İkinci kayıt oluşmaz | Tek açık alarm | Başarılı |
| **T-09** Fazla teslim `over receipt rolls back` | Siparişin kalanından fazla mal kabul | 409, değişiklik yok | 409, değişiklik yok | Başarılı |
| **T-10** Eşzamanlı mal kabul `eight competing receipts yield exactly one success` | 1 adetlik siparişe aynı anda 8 mal kabul | Yalnızca biri başarılı | 1 başarılı, 7 ret | Başarılı |
| **T-11** Kapalı dönem `backdated posting into closed period rejected` | Kapalı döneme tarihli belge onayı | 409 | 409 | Başarılı |
| **T-12** İleri tarih `ileri tarihli fatura onaylanamaz` | Gelecek tarihli fatura onayı | 409 | 409 “Belge ileri tarihli; tarihi gelmeden işlenemez.” | Başarılı |
| **T-13** Firma ayrımı `tenant read isolation`, `cross tenant write rejected` | Başka firmanın kaydını okuma ve yazma | Görünmez / reddedilir | Görünmedi / reddedildi | Başarılı |
| **T-14** Yetki `anonymous API rejected (401)`, `viewer write rejected (403)`, `expired JWT rejected (401)` | Belirteçsiz istek; Viewer ile yazma; süresi dolmuş belirteç | 401; 403; 401 | 401; 403; 401 | Başarılı |
| **T-15** Uçtan uca öneri `JWT -> .NET -> Python -> MSSQL -> recommendation (200)`, `recommendation formula DEMO-P1` | Demo 1, tedarik süresi 30 gün | 200; talep + 50 − 100, tam sayıya yuvarlanır | 200; öneri 396 | Başarılı |
| **T-16** Servis kesintisi `unreachable AI does not become zero demand` | Tahmin servisi kapalı | Hata döner, talep 0 sayılmaz | Hata döndü | Başarılı |
| **T-17** Salt okunurluk `MRP creates no invoice, movement or stock mutation` | Öneri isteği öncesi ve sonrası kayıtlar | Değişiklik yok | Değişiklik yok | Başarılı |

22 Aralık tarihli ayrı kontrolde satış akışı gerçek tarayıcıda (Edge) Operator rolüyle çalıştırılmıştır: taslak, onay ve iptal sonunda stok 2.844 → 2.842 → 2.844, cari bakiye 142.440,72 → 142.680,72 → 142.440,72 TL olarak izlenmiştir.

### 9.3. Başarım ölçümü ve sınırlar

22 Aralık 2026 tarihli ayrı bir ölçümde, 5.000 ürün ve 2.000 cari içeren geçici veritabanında 8 eşzamanlı istemciyle yapılan 160 liste okumasında ortanca süre 14,6 ms, 95. yüzdelik 38,4 ms ölçülmüştür. Ölçüm geliştirme bilgisayarında yapılmıştır; yük testi yerine geçmez. Yük testi, sızma testi ve ikinci bir bilgisayarda kurulum denemesi **yapılmamıştır**.

### 9.4. Sıfırdan kurulum ve çalıştırma

**Ön koşullar:** Windows, .NET 8 hedefini derleyebilen SDK ve .NET 8 çalışma zamanı, SQL Server LocalDB, `sqlcmd`, ODBC Driver 18, Python 3.12 veya üzeri (3.12.16 ile doğrulanmıştır), Node.js 24 ve internet erişimi. Komutlar deponun kökünde, PowerShell'de çalıştırılır.

**1. MSSQL betiği.** Tabloları ve küçük bir örnek firmayı `ERP_Ornek` adlı ayrı veritabanına kurar; şemayı incelemek için yeterlidir.

```powershell
Push-Location 02_VERITABANI
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i Create_Database.sql
Pop-Location
```

**2. .NET Core API.** Çözüm geri yüklenir ve derlenir.

```powershell
Push-Location 03_BACKEND_SOURCE_CODE
dotnet tool restore
dotnet restore ERP.sln
dotnet build ERP.sln --no-restore
Pop-Location
```

**3. Python servisi ve arayüz.** Bağımlılıklar kurulur, arayüz derlenir.

```powershell
Push-Location 04_AI_MODULE
python -m venv .venv
.venv/Scripts/python.exe -m pip install -r requirements.txt
Pop-Location
Push-Location 06_FRONTEND
npm ci
npm run build
Pop-Location
```

**4. Ortamın hazırlanması ve başlatılması.** `initialize`, uygulamanın kullandığı `ERP_Development` veritabanını migration'larla kurar, yapay demo verisini ekler ve yerel HTTPS sertifikasına güven tanımlar. `start` Keycloak, API ve Python servisini birlikte başlatır; `check` çalıştıklarını denetler.

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\05_DEV_ENVIRONMENT\install_runtime.ps1
.\05_DEV_ENVIRONMENT\development.ps1 initialize
.\05_DEV_ENVIRONMENT\development.ps1 start
.\05_DEV_ENVIRONMENT\development.ps1 check
```

**5. Kullanım ve test.** Uygulama https://localhost:7043 adresinde açılır. `demo-admin`, `demo-operator` ve `demo-viewer` kullanıcılarının parolaları kurulumda rastgele üretilir ve yalnızca yerel `.local/development.json` dosyasına yazılır. Testlerin tamamı `.\01_DOKUMANTASYON\run_general_checks.ps1` ile çalıştırılır.

## 10. Mevcut Durum, Teknik Zorluklar ve Sonuç

### 10.1. Tamamlananlar ve kalan işler

**Tablo 15.** Proje durumu

| Alan | Durum | Açıklama |
|---|---|---|
| Cari, stok, satış modülleri | Tamamlandı | F-01–F-13 |
| Kritik Stok Seviyesi Uyarı Sistemi | Tamamlandı | Otomatik açılan ve kapanan, tarihli alarm |
| Satın alma ve finansal kontroller | Tamamlandı | Sipariş, kısmi mal kabul, eşleme, dönem kapanışı, değişiklik geçmişi |
| Tahmin servisi ve ikmal önerisi | Tamamlandı | Yapay veriyle değerlendirildi |
| Kimlik, rol ve firma ayrımı | Tamamlandı | Kullanıcı ve firma açma ekranı yoktur; Keycloak üzerinden yönetilir |
| Web arayüzü | Tamamlandı | Dört ekran genişliğinde denendi |
| Gerçek işletme verisiyle doğrulama | Yapılmadı | Model başarısı hakkında genelleme yapılamaz |
| İkinci bilgisayarda kurulum | Yapılmadı | Temiz bir kaynak kopyasında derleme ve birim testleri çalıştırıldı |
| Yük ve sızma testi | Yapılmadı | — |

![Pano: aylık satış, stok bitiş günü ve bugün yapılacaklar](Ekranlar/pano.png)

*Şekil 11. Uygulamanın pano ekranı (yapay demo verisi)*

### 10.2. Karşılaşılan teknik zorluklar

**Tablo 16.** Geliştirme sırasında karşılaşılan sorunlar ve çözümleri

| Sorun | Nedeni | Çözüm |
|---|---|---|
| Gece 00.00–03.00 arasında kesilen belgeler önceki güne düşüyordu | Gün sınırı UTC'ye göre hesaplanıyordu | Sunucu, tahmin servisi ve arayüz aynı Türkiye iş gününü kullanacak biçimde düzenlendi (`BusinessCalendar.cs`, `business_day.py`, `business-day.ts`) |
| Oturum beş dakikada kapanıyordu | Erişim belirteci yenilenmiyordu | Kullanım sürerken belirteç kendiliğinden yenilenir; 5 dakika 20 saniyelik gerçek oturumda izlendi |
| Adetle sayılan ürüne kesirli miktar öneriliyordu | Tahmin toplamı doğrudan kullanılıyordu | Birime göre yukarı yuvarlama kuralı eklendi |
| “istanbul” araması “İSTANBUL” kaydını bulmuyordu | Büyük/küçük harfe ve aksana duyarlı karşılaştırma | Aramada `Latin1_General_100_CI_AI` karşılaştırması kullanıldı |
| Eşzamanlı onaylar aynı stoku iki kez kullanabilirdi | İki işlemin aynı değeri okuması | Transaction, firma düzeyinde uygulama kilidi ve `RowVersion` birlikte kullanıldı; T-04 ve T-10 ile sınandı |
| Veritabanı betiği boş sunucuda çalışmıyordu | Betik veritabanını oluşturmuyordu | Tek komutla kurulum yapan `Create_Database.sql` eklendi |
| Python ortamı bozuldu | Sanal ortam, silinen başka bir uygulamanın Python kopyasına bağlıydı | Projeye ait, sürümü sabit bir Python kopyasına geçildi |

### 10.3. Gelecek geliştirmeler

Aşağıdaki özellikler **kodda bulunmamaktadır**:

- **Model:** Gerçek satış verisiyle değerlendirme, kampanya ve tatil bilgisinin özellik olarak eklenmesi, hiperparametre araması, tahmin aralığı üretilmesi.
- **İş süreçleri:** Çoklu depo ve para birimi, iade belgesi, sayım düzeltmesi, açılış bakiyesi belgesi, e-Fatura/e-Arşiv, belge çıktısı, önerinin sipariş taslağına dönüştürülmesi.
- **Bildirim:** Alarmların e-posta veya SMS ile iletilmesi.
- **Dağıtım:** Docker paketlemesi, bulut ortamına kurulum, mobil uygulama.
- **Güvenlik ve işletim:** Tahmin servisi için salt okunur SQL hesabı, istek sınırlama, kullanıcı ve firma yönetim ekranı, yük ve sızma testi.

### 10.4. Sonuç

Çalışmada cari, stok ve satış kayıtlarını tutarlı biçimde yöneten bir ERP uygulaması ile bu kayıtlardan talep tahmini üreten bağımsız bir servis geliştirilmiş ve bütünleştirilmiştir. Stok ve bakiyenin yalnızca hareketlerle değişmesi, belgenin ve etkilerinin tek transaction içinde yazılması ve kritik stok kuralının aynı işlemde değerlendirilmesi, tahmin için güvenilir bir veri temeli sağlamıştır.

Son 30 günlük yapay veri testinde XGBoost'un MAE değeri haftalık referansa göre Demo 1'de %6,8 ve Demo 3'te %26,3 daha düşüktür. Demo 2'de ise %9,2 daha yüksektir. Kayan pencereli değerlendirmede referansın daha iyi olduğu ürün Demo 3'tür. Sonuçların ürüne ve döneme göre değişmesi, modelin referansla birlikte izlenmesini gerektirir. İşletme performansını ölçmek için gerçek satış verisiyle değerlendirme yapılmalıdır.

## 11. Kaynakça ve GitHub Deposu Eşleştirmesi

### 11.1. Kaynakça

1. T. Chen ve C. Guestrin, “XGBoost: A Scalable Tree Boosting System”, *Proc. 22nd ACM SIGKDD Int. Conf. on Knowledge Discovery and Data Mining*, 2016, s. 785–794. doi: 10.1145/2939672.2939785. https://arxiv.org/abs/1603.02754
2. R. J. Hyndman ve G. Athanasopoulos, *Forecasting: Principles and Practice*, 3. baskı, OTexts, 2021. https://otexts.com/fpp3/
3. XGBoost geliştiricileri, “Python API Reference”. https://xgboost.readthedocs.io/en/stable/python/python_api.html
4. scikit-learn geliştiricileri, “Cross-validation: evaluating estimator performance”. https://scikit-learn.org/stable/modules/cross_validation.html
5. Microsoft, “Minimal APIs quick reference”. https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
6. Microsoft, “Handling Concurrency Conflicts”, EF Core. https://learn.microsoft.com/en-us/ef/core/saving/concurrency
7. Microsoft, “Global Query Filters”, EF Core. https://learn.microsoft.com/en-us/ef/core/querying/filters
8. Microsoft, “rowversion (Transact-SQL)”. https://learn.microsoft.com/en-us/sql/t-sql/data-types/rowversion-transact-sql
9. FastAPI belgeleri. https://fastapi.tiangolo.com/
10. OpenAPI Initiative, “OpenAPI Specification v3.0.3”. https://spec.openapis.org/oas/v3.0.3
11. OpenID Foundation, “OpenID Connect Core 1.0”. https://openid.net/specs/openid-connect-core-1_0.html
12. IETF, “RFC 7636: Proof Key for Code Exchange by OAuth Public Clients”. https://www.rfc-editor.org/rfc/rfc7636
13. IETF, “RFC 7519: JSON Web Token (JWT)”. https://www.rfc-editor.org/rfc/rfc7519
14. IETF, “RFC 9457: Problem Details for HTTP APIs”. https://www.rfc-editor.org/rfc/rfc9457
15. Keycloak belgeleri. https://www.keycloak.org/documentation
16. React belgeleri. https://react.dev/

Çevrimiçi kaynaklara 22 Aralık 2026 tarihinde erişilmiştir.

### 11.2. GitHub deposu eşleştirmesi

Depo adresi: https://github.com/HakanSahinn/yapay-zeka-destekli-erp

**Tablo 17.** Depo dizinleri ve rapordaki karşılıkları

| Dizin | Başlıca dosyalar | Rapor bölümü |
|---|---|---|
| `01_DOKUMANTASYON` | `Bitirme_Projesi_Teknik_Raporu.md/.pdf`, `SRS_Gereksinim_Dokumani.pdf`, `UML_ve_ER_Diyagramlari.pdf`, `Rota_ERP_Juri_Sunumu.pdf`, `OpenApi.v1.json`, `Api_Examples.http`, `Delivery_Guide.md`, `Duzeltme_Raporu.md`, `run_general_checks.ps1`, `Ekranlar/` | 4, 7.2, 7.3, 9, 10 |
| `02_VERITABANI` | `Create_Database.sql`, `Database_Design_and_Scripts.sql`, `Sample_Data.sql` | 6, 9.4 |
| `03_BACKEND_SOURCE_CODE` | `ERP.sln`; `ERP.Entities`, `ERP.DataAccess`, `ERP.Business`, `ERP.WebAPI`, `ERP.IntegrationChecks`, `ERP.MrpChecks` | 5, 7, 9 |
| `04_AI_MODULE` | `Demand_Forecasting.py`, `main.py`, `repository.py`, `seed_synthetic_data.py`, `demo_company.py`, `evaluate_history.py`, `tests/`, `artifacts/`, `Model_Performans_Raporu.md/.pdf`, `requirements.txt` | 6.4, 8 |
| `05_DEV_ENVIRONMENT` | `install_runtime.ps1`, `development.ps1`, `backup_restore.py`, `runtime-lock.json` | 9.4 |
| `06_FRONTEND` | React arayüzü (`src/`), `package.json` | 5, 9 |

Beklenen dört dizine ek olarak geliştirme ortamı betikleri `05_DEV_ENVIRONMENT`, web arayüzü `06_FRONTEND` altında tutulmuştur.
