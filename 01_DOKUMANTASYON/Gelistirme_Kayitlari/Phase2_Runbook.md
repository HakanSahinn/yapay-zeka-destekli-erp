# Faz 2 — Çalıştırma ve doğrulama

## Yapılandırma

API şu ortam değişkenleri olmadan başlamaz:
- Jwt__Authority: gerçek HTTPS OIDC sağlayıcısının issuer adresi.
- Jwt__Audience: ERP API için tanımlanan audience.
- ConnectionStrings__ERP: MSSQL bağlantısı; sırları kaynak dosyasına yazmayın.

Token: imzalı, süresi geçmemiş; sub ve tenant_id boş olmayan GUID.
role claim: Admin, Operator veya Viewer. Viewer okuyabilir; Admin ve Operator yazabilir.
Tenant kullanıcıdan gelen DTO/header üzerinden alınmaz. OIDC sağlayıcısındaki claim ataması güvenilir olmalıdır.
Bu faz kullanıcı/parola kaydı veya token basan endpoint içermez. Gerçek sağlayıcı kurulumu yapılmadı;
HTTP testleri yalnızca test host'una verilen RSA anahtarı ve sabit metadata ile çalışır.
Üretimde discovery/JWKS HTTPS üzerinden sağlayıcıdan alınır.
API doğrudan HTTPS üzerinde veya HTTPS sonlandıran güvenilir ters proxy arkasında çalıştırılmalıdır.

03_BACKEND_SOURCE_CODE içinde:
- dotnet tool restore
- dotnet build ERP.sln
- dotnet run --project ERP.WebAPI
- dotnet run --project ERP.IntegrationChecks

Test koşucusu yalnızca kendi benzersiz ERP_Phase2_Test_<GUID> LocalDB veritabanını oluşturup finally bloğunda temizler.
Gerçek uygulama veritabanına migration uygulanmadı. Testler üretim ortamında çalıştırılmamalıdır.

## Endpoint sözleşmesi

| Metot | Yol | Açıklama |
|---|---|---|
| GET | /health/live | Process canlılığı; DB readiness değildir |
| GET | /api/products/{id} | Ürün DTO |
| POST | /api/products | Code, Name, Unit, CriticalStock |
| PUT | /api/products/{id} | Value: ürün alanları; RowVersion: Base64 |
| GET | /api/accounts/{id} | Cari DTO |
| POST | /api/accounts | Code, Name |
| PUT | /api/accounts/{id} | Value: cari alanları; RowVersion: Base64 |
| GET | /api/invoices/{id} | Fatura ve satır DTO |
| POST | /api/invoices | Number, IdempotencyKey, AccountId, Type, InvoiceDate, Items |
| POST | /api/invoices/{id}/post | RowVersion: Base64; taslağı onaylar |
| POST | /api/invoices/{id}/cancel | RowVersion: Base64; taslağı iptal eder veya onaylıyı ters kayıtla kapatır |

Type: 1 satış, 2 satın alma. Items: ProductId, Quantity, UnitPrice, TaxRate (yüzde).
Stok/bakiye, tenant ve audit alanları yazma DTO'larında bulunmaz.
Yeni kayıtlar sıfır stok/bakiye ile açılır. İlk stok satın alma ve onay üzerinden girilir.
İlk sürümde listeleme, silme, taslak satır düzenleme, tahsilat/ödeme ve açılış bakiyesi endpoint'leri yoktur.

## İşlem kuralları

Taslak hareket oluşturmaz. Onay ve iptal tüm stok/cari hareketlerini, özetleri ve fatura durumunu tek transaction içinde yazar.
Ürün bazında satırlar gruplanır; satış veya satın alma iptali negatif stok yaratıyorsa tamamı reddedilir.
RowVersion çakışması 409; DTO hatası 400; bulunamayan kayıt 404; kimlik hatası 401 ve yetki hatası 403.
Kısıt/benzersizlik ve deadlock çakışmaları 409; beklenmeyen hatalar ayrıntı sızdırmadan 500 ve traceId döndürür.
İstemci çakışmada güncel veriyi okumalı, otomatik kör tekrar yapmamalıdır.
Aynı idempotency anahtarı ve aynı içerik aynı faturayı döndürür; farklı içerik 409.
Onaylıyı tekrar onaylama ve iptal edilmişi tekrar iptal etme ek hareket yaratmaz.
Satır neti Quantity * UnitPrice; vergi yuvarlanmış net üzerinden hesaplanır.
Her satır net/vergi iki haneye AwayFromZero ile yuvarlanır; belge toplamı satır toplamıdır.
Hareketler ve fatura satırları güncellenemez; onaylı fatura mali alanları korunur.

## Doğrulama ve sınırlar

26 SQL/HTTP kontrolü başarılı. SQL kontrolleri gerçek LocalDB kullanır.
Eşzamanlılık testi iki DbContext'in aynı stok sürümünü okumasını sağlayıp sırayla commit ettirir;
eski sürümün reddini ve tüm hareketlerin geri alınmasını deterministik doğrular. Yük/stres testi değildir.
HTTP testleri anonymous, Viewer, tenant eksikliği, yanlış audience, süre, imza ve Operator DTO doğrulamasını kapsar.
Gerçek kurum OIDC sağlayıcısı, sertifika/claim eşlemesi ve üretim deployment doğrulanmadı.
Faz 3 başlamadan AI servisinin tenant izolasyonu ve sıfır satış metrik politikası netleştirilecek.