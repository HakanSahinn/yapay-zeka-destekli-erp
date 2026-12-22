# Rota ERP kapsamlı test raporu

Genel regresyon ve tarayıcı işlem testleri **20 Kasım 2026** tarihinde gerçekleştirildi. Tarayıcı bağlantısındaki kesinti sonrasında **22 Kasım 2026** tarihinde son oturum kapatıldı; veritabanı bütünlüğü, hareket mutabakatı ve test kayıtlarının son durumu tekrar doğrulandı. Eski sonuçlar 22 Kasım'da yeniden çalıştırılmış gibi sunulmamıştır.

**Sonuç:** 211 genel regresyon geçti. Kaynak ZIP'ten ayrı dizinde tekrar kurulum/derleme geçti. Üç gerçek demo rolüyle tarayıcı işlemleri, mobil görünüm ve iki sekmede eşzamanlılık doğrulandı. Ürün kodunda düzeltme gerektiren bir hata saptanmadı. Bu sonuç, bütün olası girdilerin veya üretim ortamlarının sınandığı anlamına gelmez.

## Genel regresyon

Koşu: **20 Kasım 2026 17:38:14–17:41:02, Türkiye saati**. Koşucu `run_general_checks.ps1`; başlangıç servis durumu running, bitişte aynı durum geri yüklendi.

| Grup | Başarılı kontrol |
|---|---:|
| Ledger, transaction, rollback, concurrency | 19 |
| JWT kimlik ve yetki | 7 |
| Faz 6 SQL/HTTP sorgu, ekstre ve taslak düzenleme | 67 |
| Statik sunum, CSP ve session HTTP | 15 |
| React bileşen/API/auth | 24 |
| Python unit, veri kalitesi, rolling değerlendirme | 20 |
| Python SQL/API | 14 |
| Forecast/MRP sözleşmesi ve entegrasyonu | 45 |
| **Toplam** | **211** |

React tip/üretim derlemesi ve .NET derlemesi 0 hata/0 uyarı ile geçti. EF model drift yok; pip check temiz; SQL teslim betiği iki kez uygulandı. Ek sentetik CLI doğrulaması üç ürün × üç dış test penceresini ve rapor üzerine yazma korumasını sınadı. Gerçek CLI/web Keycloak PKCE/CORS, üç rol, 401/403, fatura yaşam döngüsü, stok geri dönüşü, canlı MRP ve servis restart kalıcılığı geçti.

Bu sayıya tarayıcı senaryoları, tekrar derleme testleri veya paket taramalarını ekleyerek yapay bir toplam oluşturulmadı.

## Gerçek tarayıcı testi

ChatGPT in-app browser içinde gerçek ERP ve Keycloak ekranları kullanıldı; giriş atlayan endpoint veya tarayıcıya enjekte edilmiş token kullanılmadı. Mevcut demo parolaları yalnızca yerel Keycloak formuna girildi, rapora alınmadı. [Senaryo kayıtları](Test_Evidence/browser-checks.json) 22 işlevsel senaryo grubunu ve bir kesinti sonrası toparlama kaydını içerir.

| Akış | Gözlenen sonuç |
|---|---|
| Operator girişi ve genel bakış | Gerçek PKCE sonrası rol ve sayaçlar yüklendi. |
| Ürün oluştur/düzenle/ara/kritik filtre | QA ürünü stok 0, kritik 5 ile oluştu; değişiklikler listede görüldü. |
| Cari oluştur/düzenle/ara | QA carisi bakiye 0 ile oluştu; ad güncellemesi kalıcıydı. |
| Fatura listesi/sayfalama/filtre | İkinci sayfaya geçildi; QA araması ve İptal filtresi doğru kayıtları gösterdi. |
| Taslak oluştur/düzenle | 1 × 100 + %20 = 120, ardından 2 × 100 + %20 = 240; satır ekleme/kaldırma çalıştı. |
| Taslak etkisizliği | SQL'de stok 0, cari 0; hareket etkisi yok. |
| Operator satın alma onayı | Stok 0→2, cari 0→−240; onaylı faturada düzenleme kontrolü yok. |
| Satın alma iptali | Stok 2→0, cari −240→0; asıl ve ters kayıtlar iki ekstrede görüldü. |
| Ekstre tarih filtresi | Hareketlerden önceki bitiş tarihiyle boş dönem döndü. |
| Zorunlu alanlar | Cari/ürün seçilmeden form kaydedilmedi. |
| Yetersiz stok satışı | 409 ve açık hata; taslak korundu, SQL'de stok/cari hareketi oluşmadı. Taslak sonra iptal edildi. |
| MRP geçmişsiz ürün | 422 hata açık gösterildi; sıfır talep/başarılı öneri üretilmedi. |
| MRP geçmişli ürün | DEMO-P3, 7 gün: öneri 169,0498; seçilen model MAE 7,2663, referans 3,8 ve kötüleşme uyarısı görünür. |
| Teyitli giriş | Girdi değişince eski sonuç temizlendi; 1000 girişle yeniden hesap 0 öneri verdi. |
| Viewer | Ürün/cari/fatura okunuyor; oluştur/düzenle kontrolleri yok; MRP ekranı yetki açıklamasıyla engelleniyor. API 403 ayrıca regresyonda doğrulandı. |
| Admin satış onayı/iptali | DEMO-P1 100→99→100, test carisi 0→120→0. |
| İki sekmede RowVersion | İlk güncelleme başarılı; eski sürümle ikinci kayıt 409 ve açık hata; veri üzerine yazılmadı. |
| Süre sonu, yenileme ve çıkış | Gerçek token süre sonunda giriş uyarısı; yenilemede bellek tokenı kayboldu; SSO yeniden giriş ve normal çıkış doğrulandı. |
| 390×844 görünüm | Giriş sonrası MRP'de document yatay taşması yok; ürün düzenleme modalının alanları ve düğmeleri görünür. Geçici viewport geri alındı. |

Son cari ekstresinde −240/+240/+120/−120 toplamı **0**, stok ekstresinde +2/−2 toplamı **0** görüldü. Son ekstre görüntüsündeki tab console hata kaydı 0'dı; bu, bütün ağ trafiğinde hiç beklenen 409/422 oluşmadığı anlamına gelmez.

### Ekran kanıtları

![İşlemler ve iptallerden sonra cari kapanış sıfır](Test_Evidence/final-account-zero.jpg)

Diğer kanıtlar: [stok ters kayıt](Test_Evidence/stock-reversal.jpg), [onaylı fatura](Test_Evidence/invoice-posted.jpg), [iptal fatura](Test_Evidence/invoice-cancelled.jpg), [yetersiz stok](Test_Evidence/insufficient-stock.jpg), [eski sürüm](Test_Evidence/stale-version.jpg), [MRP model uyarısı](Test_Evidence/mrp-warning.jpg), [Viewer](Test_Evidence/viewer-invoice.jpg), [mobil düzenleme](Test_Evidence/mobile-product-editor.jpg), [mobil MRP](Test_Evidence/mobile-mrp.jpg).

## Kaynak arşivinden tekrar üretim

Test edilen kaynak arşivi: `RotaERP-source-20261120T141224502037Z.zip`. Arşiv ve 112 dosyanın SHA-256 değerleri manifestle doğrulandı; yolların hedef dizin içinde kaldığı kontrol edildi. Arşiv `.local/source-verification` dizinine çıkarıldı.

Bu ayrı dizinde .NET tool restore/restore/build; npm ci/build ve 24 React testi; yeni Python venv, requirements kurulumu, pip check ve 20 Python testi; üç ürün × üç dönem değerlendirme başarılıydı. Mevcut node_modules veya .venv kopyalanmadı. Yeni demo DB/Keycloak kurulumu yapılmadı.

22 Kasım kontrolünde test edilen arşivin derleme/kaynak ve bağımlılık dosyalarından 76'sı mevcut proje ile hash düzeyinde eşleşiyordu. Sonradan eklenen bu rapor/kanıtlar ve paketleyicinin kanıt dosyası listesi ürün kodunu değiştirmez. Aynı bilgisayarın SDK/ODBC/LocalDB ve paket önbellekleri kullanılmıştır; bu test ikinci fiziksel Windows veya farklı işletim sistemi testi değildir.

## Bağımlılık taraması

20 Kasım 2026 anlık kayıtları: npm audit toplam 0 bilinen açık; NuGet doğrudan/geçişli paket raporunda uyarı yok; resmi PyPI sürüm JSON kayıtlarında 26/26 paket sorgusu başarılı, bildirilen açık 0. Paketler değiştirilmedi ve yeni tarayıcı/test paketi eklenmedi. Bunlar ilgili kaynakların o tarihte bildirdiği verilerdir; güvenlik garantisi veya bağımsız sızma testi değildir.

## Son SQL ve süreç doğrulaması

22 Kasım 2026'da DBCC CHECKDB/CHECKCONSTRAINTS temiz. Tüm ürünlerin özet stokları hareket toplamlarıyla ve tüm carilerin bakiyeleri hareket toplamlarıyla eşleşti: **0 uyuşmazlık**. API HTTPS health yanıtı alive; yönetilen Keycloak/AI/backend süreçleri çalışıyor. [Son bütünlük özeti](Test_Evidence/final-integrity.json), [aşamalı SQL kanıtları](Test_Evidence/ledger-snapshots.json).

Silinip ardından DB_ID yokluğu tekrar doğrulanan geçici DB'ler:

- `ERP_Phase2_Test_d9424cfd31c04fa69dc6cbb5bbdfe795`
- `ERP_Phase3_Test_85b541c5cd6d4b6bb369e8b1b3ce02f9`

Kalıcı demo ortamında bir QA ürün/cari kartı ve üç iptal edilmiş tarayıcı test faturası kaldı: `QA-ALIS-85707941`, `QA-SATIS-85707941`, `QA-ADMIN-85707941`. Genel test ayrıca kendi tek iptal edilmiş kontrol faturasını bıraktı. QA ürünü stok 0, QA carisi bakiye 0, DEMO-P1 stok 100; işlem etkileri geri alındı. Asıl/ters kayıtlar silinmedi. Başarısız QA satışı için hiç hareket olmadığı SQL ile doğrulandı.

## Kesinti ve sınırlar

Son yeniden girişten sonra çıkış çağrısında tarayıcı bağlantısı kesildi. O çağrının çıkışını başarılı saymadık. 22 Kasım'da sekme durumu yeniden okunarak Admin oturumu gözlendi ve çıkış tekrar uygulanıp giriş ekranı doğrulandı; finansal işlemler tekrarlanmadı.

Tarih alanında otomasyonun fill işlemi ilk denemede React değişiklik olayını uygulamadı; klavye ile değişiklik ve filtre sonucu doğrulandı. Hatalı datetime biçimiyle tarih alanını doldurma denemesi bir test aracı hatasıydı; ürün hatası veya başarılı test sayılmadı.

Gerçek müşteri verisi, başka fiziksel makine, Safari/Firefox/gerçek telefon, ekran okuyucu denetimi, üretim dağıtımı, gerçek yedekten geri yükleme ve yüksek hacimli yük testi bu ortamda doğrulanmadı. Mevcut koşucular transaction/eşzamanlılık ve AI meşgul/hata durumlarını kapsar; bunları kapasite testi olarak yorumlamayın. Üretim ve ikinci makineye erişim olmadan bu sınırlar kaldırılamaz.

## Yerel tam loglar

`.local/logs/comprehensive-general-output.log`, `general-checks-20261120-173814.log`, `comprehensive-source-output.log`, `comprehensive-npm-audit.json`, `comprehensive-nuget-audit.json`, `comprehensive-python-audit.json`, `comprehensive-final-integrity.json`. Özel makine logları kaynak arşivine alınmaz; rapor/ekran kanıtları sır içermez.
