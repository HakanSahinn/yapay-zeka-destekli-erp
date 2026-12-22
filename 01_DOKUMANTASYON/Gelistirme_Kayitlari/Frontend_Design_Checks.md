# Frontend tasarım kabulü — 24 Kasım 2026

İlk kurumsal dashboard ve tasarım altyapısı ana proje klasöründe tamamlandı.

- React/TypeScript/Vite korundu; Tailwind CSS v4 Vite eklentisi, lucide-react, resmi shadcn/ui New York/Zinc bileşenleri kuruldu. @/* aliası çalışıyor.
- .codex/config.toml shadcn MCP tanımı ve .agents/skills/erp-ai-design/SKILL.md tasarım hafızası oluşturuldu. MCP dosyası yeni oturum yapılandırmasıdır; mevcut oturumda bağlı sunucu iddiası yoktur.
- Daraltılabilir menü, global arama, bildirim paneli, dört KPI, arama/durum/sıralama/sayfalama tablosu, CSV, salt okunur sipariş detayı ve AI Operasyon Asistanı Sheet hazır.
- Örnek dashboard API/DB çağrısı yapmaz; canlı mod gerçek tipli istemciyi kullanır. Hatalarda sahte veriye geçilmez. Mevcut giriş, ürün/cari/fatura/ekstre/MRP korunur.
- npm run dev artık gerçek HMR geliştirme sunucusudur: http://127.0.0.1:5173. Önizleme /design; gerçek hesap https://localhost:7043. Eski aynı origin watch davranışı npm run watch:backend komutuna taşındı.

## Güncel doğrulama

Genel koşu başlangıcı: 2026-11-24T16:02:58.2954395+03:00. Bitişi: 2026-11-24T16:06:25.0926488+03:00.

| Kapsam | Başarılı |
|---|---:|
| Backend | 277 |
| Frontend | 104 |
| Python birim | 28 |
| Python SQL/API | 14 |
| MRP/tahmin | 45 |
| Toplam regresyon | 468 |

13 yeni dashboard testi arama+filtre veri kümesini, sayfa sıfırlama/sınırlarını, global aramayı, boş durumu, menüyü, asistan sohbeti/Escape/odak dönüşünü, salt okunur detayı, canlı API hatasını ve doğru aylık toplam politikasını doğrular. Önceki 91 frontend testi geçti. Bir canlı istemci testi normal npm test sırasında sır yokken atlanır; genel koşuda ayrı gerçek JWT ve izole SQL/API/AI ile başarılı çalıştı.

Üretim build ve TypeScript hatasız geçti; kod bölünmesi sonrası ana JS yaklaşık 391 kB, giriş/diğer ekran modülü yaklaşık 99 kB (sıkıştırılmamış). Paket kurulumunun npm audit sonucu sıfır bulgu. Yeni NuGet/Python paketi veya migration yok.

İlk iki genel koşuda 468 regresyon ve canlı istemci testi geçti; test sonrası DBCC zaman aşımı nedeniyle koşular başarısız sayıldı. Geçici DB temizlendi ve kalıcı DB değişmedi. SQL oturum gözlemi DBCC ALLOC CHECK için RESOURCE_SEMAPHORE bellek beklemesini doğruladı: kontrol 22 MB isterken SQL bellek havuzunda yaklaşık 6 MB vardı. İzole API/AI süreçleri DBCC öncesinde kapatılır; sentetik veri üretimi kapanan ayrı sürece alınarak NumPy/pandas belleğinin kontrol yardımcısında tutulması önlendi. backup_restore.inspect içindeki tam CHECKDB, MAXDOP=1 ile ve 180 saniyelik üst sınırla çalıştırılır. SQL Server genel ayarları değiştirilmedi, denetimler azaltılmadı. Vite son genel koşu sırasında geçici durduruldu; ardından yeniden açıldı. Bu rapor hedefli canlı test ve düzeltme sonrası yeni tam başarılı genel koşuyu esas alır. İlk iki sonuç .local/logs/frontend-design-first-general-result.json ve frontend-design-second-general-result.json içinde korunur. MAXDOP davranışı: https://learn.microsoft.com/en-us/sql/t-sql/database-console-commands/dbcc-checkdb-transact-sql?view=sql-server-ver17 .

Gerçek OIDC/rol/fatura/tahsilat/v2/MRP akışları, canlı tipli istemci, DB bütünlüğü ve yeniden başlatma kalıcılığı geçti. Koşunun oluşturduğu geçici veritabanları temizlendi; başlangıç servis durumu geri yüklendi. Genel kontrol mevcut sözleşme gereği kalıcı demoda iptal edilmiş kontrol kayıtları bırakabilir; finansal net etki sıfırdır.

Tarayıcıda 1440px masaüstü, 768px tablet, 390px mobil incelendi. Mobil ve tablette sayfa yatay taşmadı; tablo kendi alanında kayar. Mobil asistan tam genişlik, hızlı analiz ve Türkçe kapat düğmesi doğrulandı. Aynı build HTTPS backend üzerinde /design yolunda açıldı, panel ve yanıt çalıştı; konsolda CSP hatası görülmedi. Yeni canlı dashboard için tam giriş sonrası tarayıcı turu yapıldığı iddia edilmez.

## Sınırlar

Sohbet alanı çalışan kural tabanlı ön analiz prototipidir; üretken LLM bağlı değildir. Gerçek XGBoost/MRP mevcut AI Analiz ekranındadır. AI tasarrufu örnek senaryoda gösterilir; canlı modda doğrulanmış model olmadığı için hesaplanmaz.

Canlı sipariş tablosu ilk 100 kaydı kapsar, sınır aşılırsa açık uyarı verir. Cari ad eşleştirmesi ilk 100 kartla sınırlıdır. Aylık satış filtre sonucu 100 faturayı aşarsa eksik toplam yerine çizgi gösterilir. Sonraki adım sunucuda toplulaştırılmış aylık rapor ve tam sipariş yönetimi ekranıdır.

Kaynaklar: 06_FRONTEND/README.md, Frontend_Design_Evidence.json, .local/general-checks-last.json, .local/regression-results.json, .local/logs/frontend-design-general.log. node_modules, package-lock.json ve dist içerikleri elle okunmadı; npm kurulum ve build işlemleri bunları normal şekilde yönetti.
