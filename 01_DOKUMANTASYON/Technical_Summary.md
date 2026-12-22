# Rota ERP teknik özet ve savunma notları

Rota ERP, satış/satın alma faturalarının stok ve cari etkilerini tutarlı kaydeder ve geçmiş satışlardan stok ikmal önerisi üretir. Hedef, ERP kayıt doğruluğunu koruyarak tahmin servisini iş akışına bağlamaktır. Tek depo, tek para birimi ve temel birim kapsamındadır.

## Mimari ve veri akışı

```mermaid
flowchart LR
    U[React arayüzü] -->|OIDC code ve PKCE| K[Yerel Keycloak]
    U -->|Bearer JWT ve HTTPS| A[ASP.NET Core WebAPI]
    A --> B[Business servisleri]
    B --> D[EF Core ve SQL Server]
    B -->|Tenant servis anahtarı| F[FastAPI tahmin servisi]
    F -->|Günlük onaylı satışlar| D
    F --> X[XGBoost ve haftalık referans]
    C[Çevrimdışı günlük CSV] --> E[Kalite kontrolü ve rolling değerlendirme]
```

React aynı API origin'inden statik sunulur. Public `erp-web` istemcisi authorization code/S256 PKCE kullanır; token yalnızca JavaScript belleğindedir. JWT issuer/audience/imza/süre, GUID subject/tenant ve roller API'de doğrulanır. Tenant kullanıcı formundan alınmaz. Şema 16 iş tablosu içerir: Products, Accounts, Invoices, InvoiceItems, StockMovements, AccountMovements, CashTransactions, PurchaseOrders, PurchaseOrderItems, GoodsReceipts, GoodsReceiptItems, AuditEvents, PaymentAllocations, InvoiceTerms, FinancialControls ve StockAlerts. Her varlık tenant/audit/soft-delete ve SQL RowVersion taşır.

## İş kuralları ve tasarım kararları

| Soru | Uygulamadaki karşılığı |
|---|---|
| Stok neden doğrudan düzenlenmiyor? | Hareket kayıtları esas kayıttır. Özet stok/bakiye Business tarafından aynı transaction'da güncellenir. |
| Onay/iptal nasıl güvenli? | Taslak etkisizdir; onay hareket yaratır; iptal ters hareket yaratır. Onaylı mali alanlar ve hareketler sonradan değiştirilmez. |
| Tekrarlanan istek? | Taslak oluşturma idempotency anahtarıyla korunur; aynı anahtar farklı payload ile kullanılamaz. |
| Eşzamanlı işlem? | RowVersion çakışması 409; bütün transaction geri alınır. Negatif stok ve çift onay engellenir. |
| Firma izolasyonu? | Query filter yanında yazma ve ilişkilerde TenantId kontrolü vardır; filtre tek başına güvenlik kabul edilmez. |
| Kritik stok alarmı? | Stok eşiğe indiğinde aynı transaction içinde alarm kaydı açılır, toparlanınca kapanır; ürün başına tek açık alarm olur. |
| AI neden ayrı servis? | Python veri/model araçları .NET iş kurallarından ayrı tutulur; sözleşme doğrulanır, ağ hatası sıfır talebe çevrilmez. |
| MRP sırasında uzun SQL transaction var mı? | HTTP çağrısı boyunca transaction tutulmaz; stok sürümü yeniden kontrol edilir, değiştiyse 409 döner. |

Miktar/birim fiyat decimal(18,4), parasal toplam decimal(18,2), vergi decimal(5,2). Tarayıcı çok büyük decimal değerleri JavaScript number ile eksiksiz gösteremeyebilir; resmi hesap backend decimal değeridir. UI finansal raporlama ürünü olarak doğrulanmadı.

## Tahmin ve değerlendirme yöntemi

Türkiye saatine göre tamamlanmış son 730 satış günü kullanılır; canlı servis en az 180 gün ister. Lags 1/7/14/28, geçmiş 7/28 ortalamaları, hafta günü, yıllık sin/cos ve zaman eğilimi XGBoost girdileridir. 30 gün recursive tahmin edilir. Haftalık seasonal-naive referansı, iki ardışık 30 günlük validation döneminde ortalama MAE ile karşılaştırılır. Eşitlikte basit referans seçilir. Son 30 günlük iç holdout model seçiminde kullanılmaz. Seçilen yaklaşım bütün gözlenmiş geçmişle gelecek için yeniden kurulur.

MAE/RMSE miktar birimindedir. MAPE sıfır gerçek satış günlerini hariç tutar ve dışlanan gün sayısını raporlar; WAPE toplam mutlak hatayı toplam satışa böler. Payda sıfırsa yüzde null olur. Faz 8 dış testleri, bu iç seçimi sadece her testin öncesindeki geçmiş üzerinde yeniden yapar. Üç sentetik ürünün üç dış pencere sonuçları [Faz 8 raporunda](Gelistirme_Kayitlari/Phase8_Checks.md) bulunur; üçüncü ürün referanstan kötü kalmıştır.

Canlı SQL okuyucu ilk satıştan sonraki gözlenmeyen günleri sıfır sayar; çevrimdışı CSV kalite kapısı ise eksik günlük satırı reddeder. Bunlar farklı kaynak sözleşmeleridir. Gerçek veride satış yokluğu ile eksik veri ayrımı ve stok tükenmesinin kayıp talebi ayrıca incelenmelidir.

## Stok ikmal hesabı

`yukarıYuvarla(max(0, tedarik süresindeki tahmini satış + kritik stok − mevcut stok − teyitli giriş))`

Tedarik süresi 1–30 gün; teyitli giriş varsayılan olarak açık siparişlerin tedarik penceresindeki kalan miktarıdır; ayrı manuel uç planlayıcı girdisini kabul eder. Adetle sayılan birimlerde sonuç tam sayıya, KG, LİTRE ve METRE gibi ölçülen birimlerde dört ondalığa yukarı yuvarlanır. API bir istekte en çok 10 farklı ürünü kabul eder; UI tek ürün gösterir. Bu kapsam üretim reçetesi/BOM veya otomatik satın alma siparişi değildir.

## Kanıt ve kapsam

Son test sonuçları [düzeltme raporunda](Duzeltme_Raporu.md), komutlar [teslim rehberinde](Delivery_Guide.md). SQL entegrasyonları gerçek LocalDB üzerinde; React testleri jsdom'da çalışır. Gerçek Keycloak PKCE ve servis yeniden başlatma API düzeyinde sınanır. Satış, onay, ekstre, iptal ve tahmin akışı 22 Aralık'ta gerçek tarayıcıda da çalıştırıldı. Başka bir bilgisayarda kurulum denenmedi.

Gerçek müşteri verisi sağlanmadı. Model cache'i, kalıcı model deposu, çoklu depo/kur ve üretim dağıtımı kapsam dışıdır. Sipariş, mal kabul, tahsilat/ödeme, eşleme, audit ve dönem kapanışı ekranlarıyla birlikte tamamlanmıştır. Sonraki iş, gereksinime göre gerçek veri değerlendirmesi veya ayrıca onaylanacak ERP genişletmesidir. Yeni tablo/paket ve gerçek DB yazımı kendi onay sınırlarına tabidir.
