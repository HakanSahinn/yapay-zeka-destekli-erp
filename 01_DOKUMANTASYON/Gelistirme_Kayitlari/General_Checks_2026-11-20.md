# Genel test raporu — Faz 1–5

20 Kasım 2026, Türkiye saati. Genel koşu 16:07:33–16:09:18 arasında başarıyla tamamlandı. Ardından kalıcı demo veritabanının fiziksel/ilişkisel bütünlüğü ve test DB temizliği ayrıca doğrulandı.

## Sonuç

**95 otomatik regresyon kontrolü başarılı. Gerçek Keycloak girişleri, canlı fatura/MRP ve servis yeniden başlatma kalıcılığı da başarılı.** Derleme 0 hata / 0 uyarı. Fonksiyonel test başarısızlığı yok.

| Grup | Başarılı kontrol |
|---|---:|
| Backend stok/cari/fatura, transaction ve eşzamanlılık | 19 |
| JWT ve rol doğrulaması | 7 |
| Python model ve servis sözleşmesi birim kontrolleri | 10 |
| Python gerçek SQL/API entegrasyonu | 14 |
| ForecastClient ve gerçek HTTP üzerinden MRP | 45 |
| Toplam otomatik regresyon | **95** |

Önceki 81 kontrole ayrı duran 14 Python SQL/API kontrolü güncel koşucu içinde eklendi. Aynı 10 Python birim kontrolü tekrar sayılmadı. Aşağıdaki ek ortam kontrolleri bu sayıya dahil edilmedi.

## Doğrulanan davranışlar

- Build, migration/model uyumu ve Python bağımlılık tutarlılığı başarılı. Teslim SQL'i aynı boş test DB'ye iki kez uygulandı.
- Fatura idempotency, taslağın stok etkilememesi, alış/satış hareketleri ve vergi dahil cari işaretleri, negatif stok reddi, transaction rollback, stale RowVersion reddi, bir kez iptal/ters kayıt, hareket ve onaylı fatura değişmezliği doğrulandı.
- Tenant okuma/yazma izolasyonu; tokensız, yanlış issuer/audience/imza/süre ve rol senaryoları; gerçek Keycloak discovery/JWKS üzerinden Admin/Operator/Viewer erişimi doğrulandı.
- Python sentetik seed tutarlılığı, hata durumunda seed rollback, tekrar seed reddi, zamansal model kontrolleri, eksik geçmiş, yanlış servis anahtarı, DB arızası ve meşgul worker davranışları doğrulandı. Testte bilerek üretilen hata logları beklenen negatif senaryolardır.
- AI yanıt kimliği/tarih/miktar sözleşmesi, süre sınırı, iptal, hatalı upstream ve MRP hesaplaması; planlayıcı girişleri, yeterli gelen stokta sıfır öneri, stok sürümü değişiminde ret ve MRP'nin yazma yapmaması doğrulandı.
- Kalıcı ortamda üç rol gerçek authorization code + S256 PKCE ile giriş yaptı. Tokensız/geçersiz token 401, Viewer MRP isteği 403 döndü. Admin/Operator demo satın alma faturasını oluşturdu, onayladı ve iptal etti; stok ilk değerine döndü.
- stop → start → verify_restart sonrasında aynı tenant, üç kullanıcı/sub/parola, iptal faturası ve altı tablonun kayıt sayıları korundu. Stok/cari özetleri hareket toplamlarıyla tutarlı kaldı.
- Ek salt okunur DBCC CHECKDB ve DBCC CHECKCONSTRAINTS kontrolleri kalıcı ERP_Development üzerinde hata bildirmedi. İki PowerShell koşucusu parser kontrolünden geçti.

## Veri ve süreç durumu

Bu koşuya ait geçici `ERP_Phase2_Test_8c93b4f54f5d4d498e53f9871162d5b5` ve `ERP_Phase3_Test_2fed2e218ebc419d995614aef13e18ed` veritabanları temizlendi; yoklukları ayrıca sorguyla doğrulandı. Kalıcı ERP_Development korunuyor.

Canlı kontrol kalıcı demoda bir adet iptal edilmiş satın alma faturası ve onay/ters hareketlerini bilerek bıraktı. Test öncesi açık olan Keycloak, AI ve backend test sonunda yeniden açık duruma getirildi. Gerçek işletme/üretim veritabanına işlem uygulanmadı.

Makineye özgü sonuç özeti `.local/general-checks-last.json`, koşu günlüğü `.local/logs/general-checks-20261120-160733.log`, gerçek OIDC kontrol çıktısı `.local/last-check.json` içindedir. Python değerlendirme artifact'ları ve Model_Performans_Raporu.md bu koşuda yenilendi. Sırlar ve loglar git dışındadır.

## Bundan sonraki fazların kabul kuralı

Her fazın sonunda, o fazın kontrolleri eklendikten sonra proje kökünden:

```powershell
.\01_DOKUMANTASYON\run_general_checks.ps1
```

çalıştırılacak. Kural kök AGENTS.md içine kaydedildi. Başarısızlık varsa düzeltilip gerekli doğrulama yeniden yapılmadan faz tamamlandı sayılmayacak. Sonuç, kapsam ve sınırlamalar tarihli rapora yazılacak.

Genel koşucu önce yönetilen geliştirme servislerini durdurur; 95 regresyonu geçici DB'lerde çalıştırır; gerçek OIDC/demo kontrolü ve yeniden başlatma kalıcılığını doğrular; başlangıçtaki servis durumunu geri yükler. Faz 5 ortamının önceden kurulmuş olması gerekir. Hata oluşursa `.local/general-checks-last.json` ve servis loglarını inceleyin. Her canlı `check` bir iptal edilmiş demo fatura bırakır. Ortamı test sırasında başka işlem için kullanmayın. Ayrı fiziksel DBCC kontrolleri bu raporda ek elle doğrulamadır; genel koşucunun otomatik adımı değildir.

## Sınırlar ve mevcut uyarılar

Bu koşu tüm mevcut doğrulama programlarını kapsar; yük/stres testi, bağımsız güvenlik denetimi veya üretim hazır olma garantisi değildir. Eşzamanlı stok testi iki context'in aynı sürümü okuduğu kontrollü senaryodur. Kullanıcı arayüzü henüz bulunmadığından ekran testi yoktur.

Keycloak günlüklerinde dağıtımın deprecation uyarıları (özellikle full-scope-allowed) vardır; giriş/yetki testleri başarılıdır. Sentetik tahmin performansı gerçek satış verisi başarısı sayılmaz; üçüncü demo üründeki referans modelden kötü performans uyarısı model raporunda korunur. Yerel dev-file/LocalDB ve sertifika düzeni üretim kurulumu değildir.