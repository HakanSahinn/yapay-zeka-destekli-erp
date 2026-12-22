# Faz 1 mimari kararları

Entities <- DataAccess <- Business <- WebAPI; API ayrıca Business üzerinden entity'lere erişir.
EF Core DbContext Unit of Work sınırıdır; gereksiz generic repository eklenmez.
JWT ile doğrulanmış tenant bağlamı ve DB kaydı Faz 2'de birlikte etkinleşir.
API bu fazda yalnızca process canlılık endpoint'i içerir; DB readiness iddiasında bulunmaz.

## Veri bütünlüğü

Altı varlık BaseEntity'den türetilir. TenantId + IsDeleted tek query filter'da birleşir.
Tüm ilişkilerde TenantId bulunur; hareketin ürün/cari bağlantısı kaynak fatura ile de eşleştirilir.
RowVersion SQL Server rowversion'dır. Stok ve cari özetleri private setter taşır;
yalnızca Business assembly'si internal delta metotlarına erişebilir.
Bu uygulama sınırıdır; doğrudan SQL yazma yetkisi ayrıca sınırlandırılmalıdır.
Ürün/cari kodları silinmiş kayıtlarda da yeniden kullanılmaz.
Pozitif stok hareketi giriş; negatif çıkıştır. Pozitif cari hareket borç, negatif alacaktır.
Satış stok düşürür/cari borç artırır; satın alma stok artırır/cari alacak artırır.
Tutarlar 18,2; miktar/birim fiyat 18,4. Satır vergisi ve fiyatı işlem anında saklanır.
İlk kapsam tek depo/para birimi/birim; bu nedenle depo ve kur tabloları yoktur.

## Faz 2 kabul kriterleri

- Onay ve ters kayıt, hareketler ve özetler tek kısa DB transaction içinde tutulur.
- Aynı idempotency key aynı sonucu verir; farklı payload ile tekrar reddedilir.
- Taslak stok/cari etkilemez; onaylı satırlar/fatura mali alanları değişmez.
- RowVersion çakışması tüm işlemi geri alır; çift onay veya negatif stok üretmez.
- Kaynak hareket başına yalnızca bir ters kayıt; tutar/ürün/cari ve işaret kontrolü.
- Tenant izolasyonu, rollback, concurrency ve iptal bütünlüğü gerçek SQL Server ile test edilir.
- Tahsilat/ödeme/açılış stokları mevcut ilk şemada yoktur; eklenmeleri ayrıca onay gerektirir.
- Miktar, vergi ve satır toplamlarının yuvarlama politikası iş servislerinde açıkça tanımlanır.

## Çalıştırma

03_BACKEND_SOURCE_CODE içinde dotnet tool restore, dotnet restore ERP.sln,
dotnet build ERP.sln --no-restore kullanılır. API: dotnet run --project ERP.WebAPI.
dotnet ef komutları --project ERP.DataAccess ile çalıştırılır.
ERP_CONNECTION_STRING tasarım zamanı bağlantısını değiştirir; sırları dosyaya yazmayın.
DbContextFactory yalnızca tasarım zamanıdır; sabit örnek tenant üretimde kullanılmaz.