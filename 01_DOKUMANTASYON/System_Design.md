# Sistem tasarımı

```mermaid
flowchart LR
  User[JWT ile istemci] --> API[ERP.WebAPI]
  API --> Business[ERP.Business]
  Business --> Data[ERP.DataAccess / Unit of Work]
  Data --> SQL[(MSSQL)]
  Business -->|HttpClient ve tenant servis sırrı| AI[Python FastAPI / XGBoost]
  AI -->|Salt okunur satış geçmişi| SQL
```

Katmanlar: Entities temel modeli taşır; DataAccess EF Core ve tenant bağlamını, Business işlemleri ve MRP'yi, WebAPI kimlik doğrulama/DTO sınırını taşır. Test projeleri bu katmanlara bağımlıdır; uygulama test projelerine bağımlı değildir.

```mermaid
erDiagram
    Account ||--o{ Invoice : "TenantId + AccountId"
    Invoice ||--o{ InvoiceItem : "TenantId + InvoiceId"
    Product ||--o{ InvoiceItem : "TenantId + ProductId"
    InvoiceItem ||--o{ StockMovement : "kaynak ve ters kayit"
    Product ||--o{ StockMovement : "TenantId + ProductId"
    Invoice ||--o{ AccountMovement : "kaynak ve ters kayit"
    Account ||--o{ AccountMovement : "TenantId + AccountId"
    Account ||--o{ CashTransaction : "TenantId + AccountId"
    CashTransaction ||--o{ AccountMovement : "kaynak ve ters kayit"
    Product ||--o{ StockAlert : "kritik stok alarmi"
    Account ||--o{ PurchaseOrder : "TenantId + AccountId"
    PurchaseOrder ||--|{ PurchaseOrderItem : "satirlar"
    PurchaseOrder ||--o{ GoodsReceipt : "kismi teslim"
    GoodsReceipt ||--|{ GoodsReceiptItem : "satirlar"
    GoodsReceiptItem ||--o{ StockMovement : "kaynak ve ters kayit"
    GoodsReceipt |o--o| Invoice : "alis faturasi"
    Invoice ||--o{ PaymentAllocation : "odeme esleme"
    CashTransaction ||--o{ PaymentAllocation : "odeme esleme"
    Invoice ||--o| InvoiceTerm : "vade"
```

Bütün alanlar [ER diyagramındadır](UML_ve_ER_Diyagramlari.pdf). Her varlık BaseEntity'den Id/TenantId/audit/IsDeleted/RowVersion alanlarını alır. Tenant ilişkileri composite foreign key ile korunur; stok hareketinin ürünü ve cari hareketinin hesabı kaynak fatura ile aynı olmalıdır. Ters kayıtlar orijinal harekete bağlanır; tek ters kayıt benzersiz indeksle sınırlandırılır.

Satış stokta eksi, caride artı (borç); satın alma stokta artı, caride eksi (alacak) hareket üretir. Taslak hareket üretmez. Onay ve iptal; invoice, hareket ve özetleri aynı kısa transaction içinde yazar. İptal ters kayıt kullanır; hareketler güncellenmez/silinmez. DTO, özet stok/bakiye veya tenant/audit alanı yazamaz.

AI ve MRP, bu transaction'ın dışında salt okunur hesaplama yapar. MRP, HTTP boyunca transaction tutmak yerine son aşamada RowVersion kontrol eder. Kalıcı mesaj kuyruğu/outbox veya otomatik satın alma siparişi oluşturma bu sürümde gerekmediğinden eklenmedi.

İlk tasarım kararları [Faz 1 notlarında](Gelistirme_Kayitlari/Architecture.md) saklanır.

## Faz 6 ekleri

QueryService tenant filtreli projection/sayfalama, stok-cari ekstreleri ve overview sağlar. Liste okumaları READ COMMITTED, her ekstre ve overview kendi kısa SERIALIZABLE transaction’ı içindedir. InvoiceService.Update sadece Draft başlık/satırlarını tek transaction ve başlık RowVersion kontrolüyle değiştirir; stok/cari hareketi üretmez. Ledger ve onaylı/iptal faturaların değişmezliği korunur. DTO/sorgu ayrıntıları Gelistirme_Kayitlari/Phase6_Runbook.md içindedir.

## Faz 7 ekleri

06_FRONTEND React SPA aynı .NET HTTPS origin’inden opt-in statik sunulur. Keycloak erp-web public client authorization code/S256 PKCE kullanır; token’lar browser JS belleğinde, redirect state kısa ömürlü sessionStorage’dadır. API Bearer doğrulaması değişmedi; /api/session doğrulanmış identity/role bilgisini sağlar. UI frontend içinde iş/ledger otoritesi taşımaz. Yeni NuGet, Python paketi veya şema yok. Dist harici klasörde olduğundan üretim paketleme ayrıca gerekir; bu teslim yereldir. 201 regresyon ve canlı web/CLI OIDC akışları Gelistirme_Kayitlari/Phase7_Checks.md içindedir.

## API sözleşmesi (Faz 10)

OpenAPI 3.0.3 JSON backend assembly içinde gömülüdür. Opt-in ApiDocs:Enabled ayarı /openapi/v1.json yolunu etkinleştirir; aynı origin yayın ve bağımsız publish çıktısı desteklenir. generate_openapi.py ile sözleşme yenilenir; gerçek route/rol/DTO/HTTP kontrolleri drift yakalar. Ayrıntı Frontend_Integration_Guide.md ve Gelistirme_Kayitlari/Phase10_Checks.md içindedir.

## Tahsilat/ödeme (Faz 11)

CashTransaction ayrı bir mali belgedir. AccountMovement, Invoice veya CashTransaction kaynağından tam birine tenant/cari composite FK ve XOR CHECK ile bağlanır. Onay/cancel, cari delta ve immutable hareketleri tek transaction içinde günceller; RowVersion faturayla yarışan güncellemeyi geri alır. StockMovement değişmedi. V2 cari ekstre tüm kaynakları kapsar; cash hareketli caride v1 409 verir. Yeni şema ve sözleşme detayları Gelistirme_Kayitlari/Payments_Runbook.md içindedir.

## Kritik stok alarmı ve cari ayrıntıları (22 Aralık 2026)

StockAlerts, stok eşiğe indiğinde açılıp toparlanınca kapanan kayıtları tutar. Değerlendirme, stoku değiştiren işlemle aynı transaction içindedir; filtreli benzersiz indeks ürün başına tek açık alarma izin verir. Accounts tablosuna tür, vergi/T.C. no, telefon, e-posta ve adres boş bırakılabilir sütunlar olarak eklendi. İş günü üç dilde de Türkiye saatidir: `BusinessCalendar.cs`, `business_day.py`, `business-day.ts`.
