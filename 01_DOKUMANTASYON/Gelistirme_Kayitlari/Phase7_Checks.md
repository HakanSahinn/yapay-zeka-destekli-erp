# Faz 7 — React arayüzü ve genel test raporu

Tarih: **20 Kasım 2026**. Genel koşu: **2026-11-20T16:47:15.9785417+03:00–2026-11-20T16:49:38.8075390+03:00** (Türkiye, UTC+03:00). Sonuç: **başarılı**. Faz 7 tamamlandı; Faz 8 başlatılmadı.

## Teslim

Rota ERP arayüzü `06_FRONTEND` altında React/TypeScript/Vite ile oluşturuldu. Router ve oidc-client-ts dahil onaylanan 16 doğrudan npm paketi sabit sürümlerle ve lock dosyasıyla kuruldu. NuGet/Python paketi veya migration eklenmedi. Backend'de JWT ile korunan `/api/session`, public `/ui/config` ve opt-in statik/SPA sunumu eklendi. Mevcut iş kuralları, tenant filtreleri ve onay/iptal transaction'ları korunur.

Ekranlar: Keycloak giriş/çıkış; genel bakış; ürün/cari liste, filtre, kart oluşturma/düzenleme; fatura liste/tür/durum/tarih filtreleri, çok satırlı taslak oluşturma/düzenleme, detay, kullanıcı doğrulamasıyla onay/iptal; stok/cari ekstreleri; tek ürün MRP. Viewer yazma ve MRP kullanamaz; backend yetkileri her istekte uygulanır. Formlar işlem sürerken tekrar gönderimi engeller. Eski RowVersion 409 hatasıyla açıklanır; düzenleme formu korunur. Stok/bakiye formdan yazılmaz.

UI `https://localhost:7043` üzerinde API ile aynı origin'den sunulur. Keycloak'ta `erp-web` public client ayrı oluşturuldu; CLI istemcisi korunur. Authorization code + S256 PKCE; callback `/auth/callback`; origin yalnızca `https://localhost:7043`; direct password grant kapalı. Tarayıcıya client/AI sırrı verilmez. Access/ID token'lar yalnızca JS belleğinde; redirect state kısa ömürlü sessionStorage'da tutulur. Sayfa yenilemede tekrar giriş gerekir; Keycloak SSO oturumu kullanılabilir. API claim'leri doğrular; arayüz rol bilgisi bu API'den alınır.

## Genel koşu

Komut: `01_DOKUMANTASYON/run_general_checks.ps1`.

| Grup | Başarılı kontrol |
|---|---:|
| Mevcut SQL ledger/transaction/concurrency | 19 |
| Mevcut JWT HTTP | 7 |
| Faz 6 SQL/HTTP | 67 |
| Python unit | 10 |
| Python SQL/API | 14 |
| ForecastClient/MRP E2E | 45 |
| Faz 7 hosting/session HTTP | 15 |
| React/Vitest/Testing Library | 24 |
| **Toplam** | **201** |

React TypeScript kontrolü/üretim derlemesi başarılı. .NET build **0 hata / 0 uyarı**; EF model drift yok; pip check başarılı; teslim SQL'i aynı geçici DB'ye iki kez uygulandı. React testleri jsdom ortamındadır; gerçek tarayıcı olarak sayılmadı. npm audit bu koşudaki sorguda 0 bilinen açık bildirdi; bağımsız güvenlik denetimi değildir.

15 HTTP kontrolü gerçek uygulama pipeline'ında giriş HTML'i, no-store, CSP, MIME/referrer başlıkları, yalnızca public alan içeren config, SPA rotaları/callback, eksik API/asset/config yollarında 404, CSS/JS asset'leri, anonim/cookie-only reddi ve imzalı JWT'den session claim'lerini doğruladı. Cookie, API için kimlik doğrulama yöntemi yapılmadı.

24 React kontrolü: Bearer/credentials davranışı; token yokluğu; 400/401/403/409/503; oturum sonu olayı; sorgu/tarih dönüşümü; Viewer görünürlüğü; arama/kritik filtre; stok alanı sunmayan kart formu; boş/hata/tekrar dene; sayfa sınırları; Viewer fatura kısıtı; taslak version/idempotency korunması; çift gönderim engeli; Viewer MRP kısıtı; teyitli giriş/model uyarısı; overview; token belleği ve bilinmeyen callback state reddi.

Ek canlı kontroller (201'e dahil değildir): üç rol için mevcut CLI ve yeni `erp-web` istemcisiyle gerçek Keycloak login/PKCE; web token yanıtında tam origin CORS; aynı kullanıcı sub/tenant/rol doğrulaması; gerçek liste/ekstre/overview; Viewer 403; Operator taslak düzenleme, eski version 409, onay/iptal; stok ve cari ledger mutabakatı; gerçek Python MRP. Bir kontrol faturası kalıcı demo DB'de iptal edilmiş olarak bırakıldı. Ayrı hedefli doğrulama da bir iptal edilmiş demo faturası bıraktı; bu turn toplam iki canlı kontrol koştu. Mevcut kayıtlar silinmedi.

Servis stop/start sonrası altı tablo sayımı, tenant, üç kullanıcı/sub ve iptal faturası korundu. Başlangıç running durumu geri yüklendi; Keycloak/AI/backend çalışıyor. Web istemcisi iki yeniden başlatmada idempotent yönetildi.

## Görsel tarayıcı kontrolü ve sınırı

Gerçek tarayıcıda giriş ekranı, Keycloak'a S256 PKCE yönlendirmesi; son derlemede 1280×720 masaüstü ve 390×844 mobil görünüm kontrol edildi. Giriş ekranında yatay taşma yok; son tarayıcı error log listesi boş. Geçici viewport override geri alındı ve giriş sayfası açık bırakıldı. Ekran görüntüleri sohbet önizlemesinde gösterildi.

Tarayıcı otomasyonunda demo parolası girilmedi; giriş sonrası tüm ekranların gerçek tarayıcı üzerinden uçtan uca tıklanması/üç rolün görsel testi tamamlanmış gibi sunulmaz. Bu ekranların davranışı React bileşen testleri ve gerçek API/OIDC akışlarıyla doğrulandı. Erişilebilirlik için semantik etiketler, native dialog ve klavye/focus stilleri var; bağımsız erişilebilirlik denetimi yapılmadı.

## Bütünlük, temizlik ve kanıt

Genel koşudan sonra ERP_Development üzerinde salt okunur DBCC CHECKDB hatasız; CHECKCONSTRAINTS ihlal satırı yok. Bu ek DBCC adımları genel koşucuya otomatik eklenmedi. Geçici DB yokluğu DB_ID ile ayrıca doğrulandı:

- `ERP_Phase2_Test_6da59973afe74f89bdc211719e9fef8f`
- `ERP_Phase3_Test_21d2e290463349bc939ab20569e1c8a6`

Yerel/git dışı kanıtlar: `.local/general-checks-last.json` (201, passed/regressionPassed/liveOidcInvoiceMrp/restartPersistence/restoredServices=true); `.local/last-check.json` (phase7WebClient/phase7Hosting=true); `.local/phase7-integrity.json`; `.local/logs/phase7-general-output.log`; `.local/logs/phase7-npm-audit.json`. Transcript tüm native stdout'u içermeyebilir; phase7-general-output.log ayrıntılı yönlendirilmiş çıktıdır. Token/parolalar rapora veya test çıktısına yazılmadı.

## Sınırlar ve sonraki öneri

Yerel demo kurulumu; buluta/üretime yayın yok. `dotnet publish` tek başına dış dist dizinini paketlemez. `npm run dev`, build watch kullanır; canlı sunum aynı .NET HTTPS adresidir ve değişiklik sonrası sayfa yenilenir. Büyük veri/yük/stres testi yok. JavaScript number çok büyük decimal tutarları eksiksiz gösteremeyebilir; backend decimal/finansal kayıtları otoritedir. Tek ürün MRP ekranı, mevcut API'nin 10 ürün kapasitesini daraltmaz. Ekstre/overview SERIALIZABLE okuması ve liste READ COMMITTED sınırları Faz 6 rehberinde geçerlidir. Sentetik tahmin gerçek veri başarısı değildir; referanstan kötü model uyarısı UI'da korunur.

Faz sonu mimari önerisi: Faz 8'de gerçek veri hazırlığı ve ölçüme dayalı AI kalite çalışması; arayüz için büyük decimal gösterimi, kapsamlı gerçek tarayıcı akışları ve yük profili ayrıca ele alınabilir. Yeni paket/şema veya yeni faz yine kullanıcı onayıyla ilerler. Kullanım: [06_FRONTEND/README.md](../../06_FRONTEND/README.md).
