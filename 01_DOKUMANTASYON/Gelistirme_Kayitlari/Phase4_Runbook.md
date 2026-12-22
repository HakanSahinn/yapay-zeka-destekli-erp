# Faz 4 çalıştırma rehberi

## Yapılandırma

Backend `ERP.WebAPI` ortam değişkenleri:

| Anahtar | Değer |
|---|---|
| Jwt__Authority | Güvenilir gerçek OIDC sağlayıcısının HTTPS issuer adresi |
| Jwt__Audience | Bu ERP API için tanımlanmış audience |
| ConnectionStrings__ERP | Uygulama MSSQL bağlantısı |
| Ai__BaseUrl | Python adresi; `/` ile biter. HTTPS veya yalnızca loopback HTTP |
| Ai__TenantKeys__TENANT_GUID | İlgili tenant'a özel en az 32 karakterlik servis sırrı |

Sondaki TENANT_GUID ifadesini gerçek UUID ile değiştirin. Tenant sırları benzersiz ve boşluksuz olmalıdır. Sırları kaynak kontrolüne yazmayın; süreç ortamı veya dağıtımın secret yönetimini kullanın.

Python ortam değişkenleri:

| Anahtar | Değer |
|---|---|
| ERP_AI_CONNECTION_STRING | Aynı DB'ye ait salt okunur ODBC bağlantısı |
| ERP_AI_TENANT_KEYS | `{"TENANT_GUID":"aynı tenant servis sırrı"}` biçiminde JSON |
| ERP_AI_SEED_CONNECTION_STRING | Yalnızca açıkça talep edilen demo seed için ayrı yazma bağlantısı |

Üretimde sertifika doğrulaması açık MSSQL ve HTTPS/mTLS kullanın. Test koşucusunun LocalDB bağlantısındaki TrustServerCertificate=True ayarı yerel fixture içindir. Servis sırrı son kullanıcıya/tarayıcıya gönderilmez.

OIDC token sözleşmesi: imza/issuer/audience/süre doğrulanır; sub ve tenant_id boş olmayan GUID; role Admin veya Operator planlayabilir. Viewer okuyabilir fakat MRP POST çağıramaz. Kurum sağlayıcısı farklı claim adları kullanıyorsa güvenilir sağlayıcı eşlemesi yapılmalıdır. Bu sürüm parola/oturum veya token basan endpoint sunmaz.

## Veritabanı kurulumu

`02_VERITABANI/Database_Design_and_Scripts.sql` seçilmiş, önceden oluşturulmuş hedef DB içinde çalıştırılır. Veritabanı oluşturmaz/silmez. Şema ve indeksleri EF migration geçmişine göre uygular; tekrar çalıştırılabilir. Filtreli indeksler için gereken SET seçenekleri dosyanın başındadır.

Uygulama DB'sine bu çalışma sırasında script uygulanmadı. Gerçek hedef DB kurulumu ayrıca açıkça talep edilmelidir. AI hesabına gerekli Products/Invoices/InvoiceItems SELECT yetkileri verilmeli; demo seed yazma yetkisi bu hesaba verilmemelidir.

## Servisleri başlatma

Backend klasöründe `dotnet tool restore`, `dotnet build ERP.sln`, ardından yapılandırılmış bir HTTPS binding ile `dotnet run --project ERP.WebAPI --urls https://localhost:7043` kullanın. Yerel HTTPS için uygun geliştirme sertifikası gerekir.

AI klasöründe `.venv\Scripts\python -m uvicorn main:create_app --factory --host 127.0.0.1 --port 8000 --workers 1` kullanın. Ağdan erişimde TLS sonlandıran güvenilir proxy gereklidir.

GET /health/live uçları process canlılığını bildirir; DB/AI readiness kontrolü değildir.

## Satın alma önerisi sözleşmesi

JWT ile `POST /api/mrp/suggestions` gövdesi:

```json
{
  "items": [
    {
      "productId": "ürünün UUID değeri",
      "leadTimeDays": 30,
      "confirmedIncomingQuantity": 0
    }
  ]
}
```

Bir istekte 1–10 farklı ürün; tedarik süresi 1–30 gün. Teyitli giriş miktarı negatif olamaz ve dört ondalıkla sınırlıdır. TenantId gövdeden alınmaz. Şemada sipariş tablosu bulunmadığından gelen miktar, yetkili planlayıcının ilgili dönem içinde ulaşacağını teyit ettiği toplamdır; çıktı `incomingQuantitySource=planner_input` ile bunu belirtir.

Formül: `ceil4(max(0, ilk LeadTimeDays tahmini + CriticalStock - CurrentStock - ConfirmedIncomingQuantity))`.

CriticalStock emniyet stoğudur. Miktar stok birimindedir; adet dışı birimlerde de dört ondalık kullanılır. Süre içinde geliş günü bazında teslimat veya stok tükenme simülasyonu yapılmaz.

Yanıt her ürün için stok, emniyet stoğu, tahmini ihtiyaç, önerilen satın alma miktarı, seçilen model, test/reference MAE, karşılaştırma uyarısı ve StockRowVersion içerir. Miktarı sıfır olan ürünler de açıklanabilirlik için döner; satın alma listesi SuggestedPurchaseQuantity > 0 ile süzülebilir.

Öneri salt okunurdur; fatura/hareket/sipariş oluşturmaz. HTTP çağrısı boyunca DB transaction tutulmaz. Hesaplama sonunda stok sürümleri tekrar okunur; değişiklik varsa bütün sonuç 409 ile reddedilir. Yanıttan sonra stok yine değişebilir; gerçek satın alma/işlem onayında güncel durum ayrıca kontrol edilmelidir.

## Hata ve kalite davranışı

| HTTP | Anlam |
|---|---|
| 400 | Geçersiz planlama girdisi |
| 401/403 | JWT/rol yetkisi yok |
| 404 | Tenant'a ait ürün bulunamadı |
| 409 | Stok sürümü veya planlama günü hesaplama sırasında değişti |
| 422 | AI tarafında yeterli/geçerli tamamlanmış satış geçmişi yok |
| 502 | AI sözleşmesi/kimliği/tarih dizisi geçersiz veya beklenmeyen upstream yanıtı |
| 503 | AI yapılandırılmamış, erişilemiyor, meşgul veya süre sınırı aşıldı |

AI istemcisi yanıtı 64 KiB ile sınırlar; tenant/ürün, schema_version=1, dün biten geçmiş, bugünden başlayan sıralı 30 günlük tahmin, negatif olmayan sonlu miktarlar ve toplamı doğrular. Her AI çağrısı 30 saniye, bütün planlama isteği 60 saniye ile sınırlıdır. Otomatik retry veya sessiz sıfır tahmini yoktur. İstemci iptali korunur. HTTP redirect izlenmez.

ModelUnderperformsBaseline=true, seçilen modelin holdout MAE'sinin referanstan kötü kaldığını gösterir. Bu, üretim talep doğruluğu için garanti değildir. Test sonucuna bakarak geçmiş model seçimini değiştirmek yerine, üretimde izleme/yeniden eğitim gerekir.

## Tam doğrulama

`01_DOKUMANTASYON/run_full_checks.ps1` şu işleri yapar:

1. Backend build ve migration-model uyumu.
2. Teslim SQL'ini üretme; mevcut 26 ledger/JWT kontrolünü çalıştırma.
3. Bağımlılık kontrolü ve 10 Python model/yapılandırma testi.
4. Önceden onaylanan ayrı ERP_Phase3_Test_<GUID> düzeninde yalnızca bu koşunun DB'sini oluşturma; teslim SQL'ini iki kez uygulama.
5. Sentetik 730 gün/3 ürün; gerçek Python HTTP ve imzalı JWT kullanan .NET HTTP üzerinden MRP, tenant izolasyonu, süre, kimlik ve stok sürümü kontrolleri.
6. Test servislerini kapatma ve koşunun DB'sini temizleme; model ve MRP örneklerini artifact olarak saklama.

ERP.MrpChecks 26 bağlantısız tahmin kontrolü içerir; canlı fixture ile toplam 45 kontrole çıkar. Diğer 26, 10 Python birim ve 14 Python SQL/API kontrolüyle bu grupların toplamı 95'tir; Faz 6/7 ekleriyle güncel genel toplam 201'dir. Faz 4 teslimindeki eski koşu 81 kontrol içeriyordu. Bunlar console/unittest kontrolleridir; dotnet test keşfi için test framework paketi eklenmedi.

Gerçek kurum OIDC discovery/JWKS kurulumu, üretim sertifikaları, işletim sistemi servis kaydı ve gerçek işletme verisi bu doğrulamanın dışındadır.

Faz 5 notu: Kalıcı yerel ERP_Development ve gerçek Keycloak OIDC ortamı için 05_DEV_ENVIRONMENT/README.md rehberini kullanın. Yukarıdaki kurulmamış uygulama DB/OIDC ifadeleri Faz 4 teslim anını anlatır; üretim ortamı hâlâ kurulmamıştır.

Güncel faz sonu kabulü: 01_DOKUMANTASYON/run_general_checks.ps1, bu regresyonlara ek olarak gerçek Keycloak ve kalıcı ortam kontrollerini de çalıştırır. Python SQL/API entegrasyon kontrolleri E2E adımından önce aynı geçici DB içinde ayrı tenant ile çalışır.
