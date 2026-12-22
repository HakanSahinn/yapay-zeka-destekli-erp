# Faz 5 doğrulama sonuçları

Tarih: 20 Kasım 2026. Kalıcı yerel geliştirme/demo ortamı tamamlandı. Bu faz üretim dağıtımı değildir.

## Kurulan ortam

- LocalDB: `(localdb)\MSSQLLocalDB`, kalıcı `ERP_Development` veritabanı. Kullanıcı açık onayıyla oluşturuldu; teslim migration SQL'i uygulandı. Tekrar initialize sırasında SQL yeniden başarılı uygulandı, seed tekrarlanmadı.
- Taşınabilir Temurin OpenJDK 25.0.5.1+2 ve Keycloak 26.8.2. Java SHA256 ve Keycloak resmi SHA1 indirme sırasında doğrulandı; tekrar kurulum için her iki SHA256/URL `05_DEV_ENVIRONMENT/runtime-lock.json` içinde sabitlendi. Sistem Java/PATH değiştirilmedi.
- Keycloak realm `ERP-demo`, audience `erp-api`, public client `erp-demo-cli`, Admin/Operator/Viewer rolleri ve rastgele parolalı üç kullanıcı. İmza anahtarları ve kullanıcılar kalıcı Keycloak dosya deposunda.
- ERP ve OIDC HTTPS; Keycloak HTTP kapalı. AI loopback HTTP. Dinlemeler: ERP 127.0.0.1 ve ::1:7043; Keycloak 127.0.0.1:8443; AI 127.0.0.1:8000. 8080/9000 dinlemesi yok.
- `.local` ACL: mevcut Windows kullanıcısı ve SYSTEM FullControl; kalıtılan başka erişim yok. Sırlar, sertifika ve loglar git dışında.

## Bu fazda çalıştırılan kontroller

| Kontrol | Sonuç |
|---|---|
| ERP.sln build | 0 hata, 0 uyarı |
| Sabitlenmiş runtime yükleyicisinin tekrar çalıştırılması | Başarılı; mevcut runtime ve kimlik deposu korunuyor |
| Python yerel sertifika güveni | Hostname/sertifika doğrulaması açık; art arda 5 discovery çağrısı 200 |
| Üç demo rolünün gerçek Keycloak girişi | Authorization code + S256 PKCE başarılı; password grant kapalı |
| Gerçek discovery/JWKS üzerinden .NET JWT doğrulaması | Üç rol de ürün okuyabildi |
| Tokensız ve geçersiz token | 401 |
| Viewer MRP yazma isteği | 403 |
| Operator → ERP → Python → LocalDB → MRP | Başarılı |
| Admin taslak satın alma → Operator onay → Admin iptal | Başarılı; stok 100 → işlem → 100 |
| Stok ve cari hareket toplamlarının özetlerle karşılaştırılması | Fark yok |
| stop → initialize → start → verify_restart | Aynı tenant, üç kullanıcı/sub ve parolalar korunuyor; iptal faturası okunabiliyor; altı tablo sayısı aynı |
| PowerShell parser: development.ps1 ve install_runtime.ps1 | Sözdizimi hatası yok |
| Son süreç durumu | Keycloak, AI ve ERP açık; PID + oluşturulma zamanı kaydedilmiş |

Son başarılı canlı kontrol 16:02:58; yeniden başlatma doğrulaması 16:03:59 (Türkiye saati). Makineye özgü ayrıntılı sonuçlar `.local/last-check.json` içindedir; token/parola içermez. Giriş parolaları yalnızca yerel `.local/development.json` dosyasındadır.

## Kalıcı demo veri sayıları

| Tablo | Kayıt |
|---|---:|
| Products | 3 |
| Accounts | 1 |
| Invoices | 733 |
| InvoiceItems | 2195 |
| StockMovements | 2197 |
| AccountMovements | 735 |

İki başarılı canlı doğrulama birer satın alma faturası oluşturup iptal etti; bu iki faturanın kendisi, onay ve ters hareketleri bilerek kalıcı bırakıldı. İlk sentetik veri 731 fatura içeriyordu. Sıfırlama veya kayıt silme yapılmadı. Sonraki check çağrıları da birer iptal edilmiş demo fatura bırakır.

## Çözülen kurulum sorunları ve sınırlar

Keycloak start-dev varsayılan HTTP dinlemesi yerine `start`, açık `dev-file`, HTTPS ve loopback yapılandırması kullanıldı. Python tarafında sistem proxy'si yerel çağrılar için devre dışı bırakıldı; HTTPS güven deposu yalnızca export edilen geliştirme sertifikasına sabitlendi. Sertifika doğrulaması kapatılmadı. İlk başarısız başlangıçlar ve kontroller düzeltilip son akış tekrar çalıştırıldı.

Yeni NuGet/Python paketi veya ERP şema değişikliği yok. Önceki 81 kontrole bu raporun kontrolleri eklenerek yeni bir toplam üretilmedi; Faz 4 tam koşusu bu fazda yeniden çalıştırılmadı. Bu fazdaki doğrulama gerçek yerel OIDC ve kalıcı DB/servis yaşam döngüsüne odaklandı.

Yerel Keycloak dev-file, geçici bootstrap yönetici ve Windows kullanıcısıyla LocalDB erişimi üretim işletimi değildir. AI için SQL düzeyinde ayrı salt okunur hesap yok. Arayüz, otomatik başlangıç, yedekleme ve üretim dağıtımı kapsam dışındadır. Windows arka plan servis süreçleri stop sırasında zorla sonlandırılır; aktif istek bittikten sonra stop kullanın. Kalıcı ERP veritabanını silen bir komut eklenmedi.

Kullanım: `05_DEV_ENVIRONMENT/README.md`. Sıradaki önerilen çalışma Faz 6 API listeleme/arama/sayfalama ve taslak düzenlemedir; ayrıca faz onayı gerekir.