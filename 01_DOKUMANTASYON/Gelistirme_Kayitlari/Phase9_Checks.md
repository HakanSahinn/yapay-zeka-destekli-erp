# Faz 9 teslim ve genel test raporu

Faz 9 teslim belgeleri ve kaynak arşivi hazırlığıdır. Yeni bağımlılık, DB şeması veya ürün davranışı değişmedi. Kullanıcının “Tamam devam et” talimatıyla başlatıldı.

## Teslim dosyaları

- [Kurulum ve teslim rehberi](../Delivery_Guide.md): mevcut bilgisayar, temiz Windows kurulum sırası, sorun giderme ve kaynak arşivi üretimi.
- Jüri demo senaryosu: yaklaşık 12 dakikalık fatura/ekstre/MRP/rol gösterimi ve örnek 240 tutarlı onay/iptal hesabı.
- [Teknik özet](../Technical_Summary.md): mimari diyagram, transaction/tenant/eşzamanlılık kararları, model yöntemi ve kapsam sınırları.
- [Kaynak paketleme aracı](../build_delivery.py): açık dosya politikası, sembolik link/reparse point dışlama, ZIP bütünlük ve SHA-256 doğrulaması, manifest, yerel belge bağlantı kontrolü.

## Genel test

Koşu: **2026-11-20T17:08:50.4843299+03:00 – 2026-11-20T17:11:13.1182780+03:00**. **211 regresyon başarılı**. Önceki fazların sonuçları bu koşu yerine kullanılmadı. Yeni ürün fonksiyonu eklenmediği için regresyon sayısı değişmedi.

| Kontrol grubu | Sayı |
|---|---:|
| Ledger/transaction/eşzamanlılık | 19 |
| JWT yetkilendirme | 7 |
| Faz 6 SQL/HTTP sorgu ve düzenleme | 67 |
| Faz 7 statik sunum ve session HTTP | 15 |
| React bileşen/API/auth | 24 |
| Python unit ve Faz 8 kalite/rolling | 20 |
| Python SQL/API | 14 |
| MRP/forecast sözleşmesi | 45 |
| Toplam | 211 |

Ek olarak üç sentetik ürün × üç dış test penceresi CLI değerlendirmesi ve rapor üzerine yazma reddi geçti. React üretim/tip derlemesi; .NET 0 hata/0 uyarı; pip bağımlılık kontrolü; EF model drift kontrolü başarılı. SQL teslim betiği iki kez uygulandı. Gerçek Keycloak CLI/web PKCE/CORS, üç rol, fatura düzenleme/onay/iptal, stok geri dönüşü, canlı MRP ve servis yeniden başlatma kalıcılığı geçti.

Başlangıç servis durumu `running`, geri yükleme `True`. Canlı test izin verilen bir iptal edilmiş kontrol faturası bıraktı; stok net değişmedi. DBCC CHECKDB/CHECKCONSTRAINTS temiz. Silinen ve sonrasında DB_ID yokluğu doğrulanan DB'ler: `ERP_Phase2_Test_163b6fec1644471f851b322a1d2d00e3` ve `ERP_Phase3_Test_67cbeadc3c6040de952ff9146810cca0`.

Kanıt logu: `PROJE_KLASORU\.local\logs\general-checks-20261120-170850.log`. Tam çıktı `.local/logs/phase9-general-output.log`; makineye özgü loglar arşive eklenmez. Güncel makine sonucu `.local/general-checks-last.json` sonraki koşularda değişebilir; bu rapor koşu tarihini sabitler.

## Kaynak arşivi ve belge kontrolü

Arşiv aracı dört teslim belgesinin yerel bağlantılarını kontrol eder. Kaynak dosyalarını açık uzantı/dosya listesiyle seçer; .local, .venv, node_modules, bin/obj/dist ve kimlik/DB dosyaları seçilmez. Her ZIP girdisi manifest hash'iyle ve ZIP CRC kontrolüyle doğrulanır. Bu doğrulamalar 211 ürün regresyonuna ek kontrol olarak değerlendirilir; sayıya eklenmez. Özel anahtar işaret kontrolü tam bir secret audit veya bağımlılık lisans denetimi değildir.

Özgün PDF SHA-256: `31697b18da7bdaf8832dc736298089f4164c2e35adb35c5ceddcfd7da6d51a49`; faz başındaki değerle aynı. Kaynak arşivi ve dış manifest `.local/deliveries` altında üretilir; güncel yollar `latest.json` içindedir. Dış manifest arşiv hash'ini de içerir. Bu arşiv bir source teslimidir; bağımlılık indirme ve yerel demo initialize adımları gerekir. Arşivdeki tarihsel raporlar kendi kapsamlarıyla geçerlidir.

## Sınırlar ve sonraki çalışma

Temiz fiziksel makinede baştan kurulum bu fazda denenmedi; kurulum adımları mevcut betik/kilit dosyalarıyla karşılaştırıldı. Yeni bir tarayıcı click-through yapılmadı; gerçek OIDC/API testini giriş sonrası tüm UI akışları testi olarak sunmayın. Sunum dosyası veya akademik kurum şablonunda tez bu fazın teslimi değildir; teknik metin ve demo planı hazırdır. Gerçek müşteri verisi, üretim dağıtımı, cache ve ERP kapsam genişletmeleri ayrıca ele alınır.

Faz 1–9 kapsamı tamamlanmıştır. Sonraki fazın ERP genişletmesi olması halinde iş kapsamı seçilmelidir; yeni paket/şema veya gerçek DB yazımı ilgili onay kurallarına tabidir.

## Gerçekleşen arşiv doğrulaması

112 kaynak dosyası ile ZIP üretildi; yerel belge bağlantıları, ZIP bütünlüğü ve her dosyanın SHA-256 değeri doğrulandı. Ayrı geçici fixture üzerinde özel anahtar başlığı reddi, .local/development.json dışlama, bozuk belge bağlantısı reddi ve başarılı arşiv üretimi sınandı. İlk paketleme kendi kontrol metnindeki anahtar işaretini yanlış pozitif saydı; satır başındaki gerçek PEM başlıklarını eşleyen kontrolle düzeltildi ve paketleme kontrolleri yeniden geçti. Bu düzeltme ürün/API kodunu değiştirmedi; genel ürün koşusu yukarıdaki tarihte geçerlidir.
