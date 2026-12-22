# Stok, cari ve ekstre arayüzü — 26 Kasım 2026

## Teslim edilen kapsam

- Stok & Depo ve Cari Hesaplar ekranları ortak Zinc/mavi tasarıma taşındı. Global özetler, arama, kritik stok filtresi, sıralama, sayfa boyutu ve gerçek sunucu sayfalaması var. Özetler görünen sayfa toplamı gibi sunulmaz.
- Yeni/düzenle kart formları erişilebilir shadcn Sheet oldu. Düzenlemeden önce güncel kart ve RowVersion alınır. Ayrıntı alma hatası açıkça gösterilir. 409'da form değerleri korunur. Kayıt sırasında çift gönderim ve paneli kapatma engellenir.
- Stok ve bakiye forma eklenmedi; yalnızca kart bilgisi düzenlenir. Viewer salt okur, Admin/Operator kart oluşturur/düzenler. Backend yetki ve tenant kontrolleri korundu.
- Stok/cari v2 ekstreleri yenilendi: devir, dönem hareketi, kapanış, kaynak belge/türü, ters kayıt, tarih aralığı ve sayfalama. Fatura bağlantısı mevcut ayrıntı ekranına gider. Toplamlar tüm döneme aittir.
- Geçersiz ekstre rotası API isteği göndermez. Bitiş tarihi başlangıçtan sonra değilse açıklama gösterilir ve hareket sorgusu gönderilmez. Tarihler mevcut API politikasına göre yerel gece yarısından UTC'ye dönüştürülür; bitiş hariçtir.
- /design/products, /design/accounts ve ekstreleri örnek verilerle, API/DB erişimi olmadan incelenebilir. Önizleme salt okunurdur; yazma düğmeleri yoktur. Örnek ekstrelerde kart kapanışı, negatif olmayan stok ve asıl/ters kayıt ilişkileri doğrulandı.
- Menüden stok/cari önizlemesine geçiş ve Enter ile genel sipariş araması çalışır. Sayfa değişince görünüm başa döner. Yeni paket, backend endpoint veya şema eklenmedi.

## Doğrulama

Genel koşu: 2026-11-26T10:04:26.0795995+03:00 – 2026-11-26T10:09:00.8328980+03:00.

| Kapsam | Başarılı |
|---|---:|
| Backend | 277 |
| Frontend | 119 |
| Python birim | 28 |
| Python SQL/API | 14 |
| MRP/tahmin | 45 |
| Toplam | 483 |

15 yeni frontend testi güncel sürümle düzenleme, 409/form koruma, ayrıntı hatası, çift kayıt engeli, bekleyen kayıtta Escape/kapama, yalnızca izin verilen kart alanlarını gönderme, Viewer, özet hatasında listeyi kullanma, filtre/sıralama/sayfa boyutu, global arama, önizleme izolasyonu, tarih/rota doğrulama ve örnek ledger tutarlılığını kapsar. Önceki 104 test de geçti.

TypeScript ve üretim build başarılı. Normal npm test içinde sır gerektiren tek canlı test atlanır; genel koşu bunu gerçek JWT ve izole SQL/API/Python ile ayrıca başarıyla çalıştırdı. Gerçek OIDC/rol/fatura/tahsilat/v2/MRP ve yeniden başlatma kalıcılığı geçti. Geçici DB temizliği ve başlangıç servis durumunun geri yüklenmesi doğrulandı.

Python sanal ortamının bağlı olduğu eski paketli çalışma zamanı kaldırılmıştı. Aynı Python 3.12.14 ile venv --upgrade --without-pip uygulandı; mevcut bağımlılıklar korundu, pip check geçti. Önceki pyvenv.cfg .local/backups/masters-ui-pyvenv-before.cfg içinde saklanır. Bu yerel onarımdır; bağımsız üretim Python kurulumu değildir.

## Görsel kontrol ve sınırlar

Stok, cari ve ekstre örnek ekranları tarayıcıda incelendi; 360px mobil, 768px tablet ve 1440px masaüstü yerleşimleri kontrol edildi. Tablo kendi alanında kayar. Yeni kart formlarının kayıt/409/rol davranışları bileşen + gerçek tipli API regresyonlarıyla doğrulandı; yeni formların tamamı için gerçek giriş sonrası tarayıcı kaydı yapıldığı iddia edilmez.

Bu adım stok/cari/ekstre tasarımını tamamlar. Sipariş/mal kabul ve diğer finans ekranlarının tamamı, gerçek LLM sohbeti ve dashboard sunucu toplulaştırmaları sonraki iş kapsamıdır. AI asistan hâlâ kural tabanlı ön analizdir. Gerçek modda örnek verilere sessiz dönüş yoktur.

## Önizleme

- http://127.0.0.1:5173/design/products
- http://127.0.0.1:5173/design/accounts
- Gerçek giriş ve veri: https://localhost:7043

Kanıtlar: Stock_Accounts_UI_Evidence.json, .local/general-checks-last.json, .local/regression-results.json ve .local/logs/masters-ui-general.log. Kaynaklar 06_FRONTEND/src/Masters.tsx, Statements.tsx, Workbench.tsx, DesignPreview.tsx, master-preview.ts ve master-ui.test.tsx. node_modules, package-lock.json ve dist içerikleri elle okunmadı.
