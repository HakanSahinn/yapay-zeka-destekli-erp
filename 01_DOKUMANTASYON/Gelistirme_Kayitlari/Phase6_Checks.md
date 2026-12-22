# Faz 6 — Teslim ve genel test raporu

Tarih: 20 Kasım 2026. Genel koşu: **16:23:07–16:24:48 (Europe/Istanbul, UTC+03:00)**. Sonuç: **başarılı**. Faz 6 tamamlandı; Faz 7 başlatılmadı.

## Teslim

- Ürün/cari/fatura listeleri: sınırlandırılmış sayfalama, literal arama, izinli alanlarda sıralama; kritik stok, fatura türü/durumu/cari/tarih filtreleri.
- Stok hareketleri ve cari ekstreleri: tarih aralığı, devir/dönem/kapanış toplamları, sayfalı hareketler, ters kayıt ve kaynak fatura bağlantıları.
- Tenant için özet sayımlar, halen onaylı fatura tutarları ve cari alacak/borç bakiyeleri.
- Taslak faturanın başlık/satır düzenlemesi: iki SaveChanges tek transaction, sunucu toplamları, başlık RowVersion, sabit oluşturma anahtarı; onaylı/iptal fatura ve ledger koruması.
- Yeni paket, migration veya şema değişikliği yok. Arayüz henüz yok. API sözleşmesi [Phase6_Runbook.md](Phase6_Runbook.md) içindedir.

## Son genel koşunun kanıtı

Komut: `01_DOKUMANTASYON/run_general_checks.ps1`.

| Kontrol grubu | Başarılı kontrol |
|---|---:|
| Mevcut stok/cari/transaction/concurrency SQL kontrolleri | 19 |
| Mevcut JWT HTTP politikaları | 7 |
| Faz 6 gerçek SQL + imzalı JWT ile HTTP kontrolleri | 67 |
| Python unit testleri | 10 |
| Python SQL/API entegrasyonu | 14 |
| ForecastClient ve MRP uçtan uca | 45 |
| **Toplam** | **162** |

Ek olarak build **0 hata / 0 uyarı**, EF pending-model-change yok, pip check başarılı, teslim SQL dosyası aynı geçici DB'ye iki kez uygulandı. Eski 95 kontrol korunarak 67 yeni kontrol eklendi; alt grupların kendi ara toplamları yeniden sayılmadı.

67 yeni kontrol; varsayılan sorgu değerleri, tenant izolasyonu, eşit adlarda deterministik sayfalama, literal `%` araması, sıralama çevirileri, bozuk/taşan query değerleri, enum/tarih filtreleri, birleşik fatura araması, boş/dolu ekstreler, sayfadan bağımsız toplamlar, başlangıç/bitiş sınırları, ters kayıtlar, özet işaretleri, Viewer yazma yasağı, tenant dışı referans/okuma/yazma reddi, DTO doğrulama, sabit idempotency anahtarı, eski RowVersion, eşit toplamlı eşzamanlı düzenleme ve onaylı/iptal değişmezliğini içerir. Geçici DB'deki kontrollü INSERT trigger hatasıyla ikinci SaveChanges başarısız bırakıldı: başlık/version ve eski satırların tamamen geri geldiği doğrulandı. Trigger finally içinde kaldırıldı; test DB'si de temizlendi.

Kalıcı ortamda gerçek Keycloak auth code + S256 PKCE ile üç rol giriş yaptı. Her rol sayfalı ürün/cari/fatura listeleri, overview ve stok/cari ekstrelerini okudu. Viewer taslak düzenleme 403; Operator düzenleme başarılı; eski RowVersion ile tekrar 409. Aynı demo faturası onaylanıp iptal edildi; stok önceki değerine döndü, ledger özetleri mutabık kaldı, canlı Python MRP başarılı oldu. Bu kontroller 162 sayısına dahil değildir.

Servisler yeniden başlatıldı; aynı üç kullanıcının sub değerleri, tenant, iptal edilmiş kontrol faturası ve altı tablo sayımı korundu. Başlangıç `running` durumu geri yüklendi. Son durumda Keycloak, AI ve backend çalışıyor.

Genel koşudan sonra ERP_Development üzerinde salt okunur DBCC CHECKDB/CHECKCONSTRAINTS çalıştırıldı; hata/kısıt ihlali satırı yok. Bu DBCC adımı ayrıca çalıştırıldı; genel koşucuya otomatik eklenmiş değildir.

## Temizlik ve kayıtlar

Koşuda oluşturulup kaldırılan DB'ler:

- `ERP_Phase2_Test_6f42a4847978490f8782e54c19163738`
- `ERP_Phase3_Test_add6066bf5444ee6bc46350bf0452f9c`

Sonradan DB_ID sorgusuyla ikisinin de bulunmadığı doğrulandı. Kalıcı ERP_Development silinmedi; yalnızca bir iptal edilmiş demo kontrol faturası ve onun hareketleri eklendi. Taslak değiştirme eski taslak satırını yenisiyle değiştirdi; yeni kalıcı tablo oluşturulmadı.

Yerel kanıtlar (git dışı): `.local/general-checks-last.json` (passed=true, regressionChecks=162, regressionPassed/liveOidcInvoiceMrp/restartPersistence/restoredServices=true); `.local/last-check.json` (phase6ReadModels/phase6DraftEdit=true); `.local/logs/phase6-general-output.log`; `.local/logs/general-checks-20261120-162307.log`. Transcript tüm native stdout'u tutmayabilir; yönlendirilmiş phase6-general-output.log bu koşunun ayrıntılı çıktısıdır. Token/parolalar rapora veya test çıktısına yazılmadı.

## Bulunan ve düzeltilen sorunlar

İlk geliştirme derlemesi açık demo backend DLL kilidi nedeniyle başarısız oldu; yalnızca projeye ait yönetilen servisler durduruldu. İlk hedefli HTTP testleri varsayılan AsParameters değerlerinin required bağlanması ve yeni Guid'li satırların EF tarafından Modified sanılması sorunlarını yakaladı. Optional constructor parametreleri ve açık Added işaretlemesiyle düzeltildi. Son hedefli ve genel koşuların tamamı geçti; ilk başarısız denemeler başarı olarak sayılmadı.

## Sınırlar ve sonraki adım

Yük/stres testi, bağımsız güvenlik denetimi, test coverage yüzdesi ve UI testi yoktur. Ekstre/overview SERIALIZABLE okumaları yoğun eşzamanlı yazmada bekleme yaratabilir; deadlock mevcut 409 politikasına gider. Liste count/sayfa okumaları ayrı READ COMMITTED sorgularıdır; eşzamanlı veri değişiminde kayabilir. Taslak geçmişi saklanmaz; yalnızca en son satırlar kalır. Sentetik model başarısı gerçek veri başarısını kanıtlamaz; XGBoost'un referanstan kötü olduğu ürünün uyarısı model raporunda korunur. Beklenen negatif test istisnaları/Keycloak uyarıları loglarda bulunabilir; 0 build uyarısı tüm servis loglarının uyarısız olduğu anlamına gelmez.

Faz sonu mimari önerisi: Faz 7'de bu API'leri kullanan PKCE girişli web arayüzüne geçmek; frontend çatısı ve bağımlılıklarını kullanıcı onayıyla seçmek. Sonraki her fazda genişletilmiş genel koşucu yeniden çalıştırılmalıdır.
