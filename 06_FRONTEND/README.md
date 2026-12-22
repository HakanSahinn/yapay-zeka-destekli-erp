# Rota ERP — React ve TypeScript arayüzü

React, TypeScript, Vite, Tailwind CSS v4, shadcn/ui New York, lucide-react. Node 24.21+ (24 serisi) ve npm gerekir. Mevcut Keycloak PKCE ve 57 operasyonlu tipli API istemcisi korunur.

## Tasarımı çalıştırma

Bu dizinde ilk kurulum için `npm ci`, ardından `npm run dev`.

- Geliştirme sunucusu: http://127.0.0.1:5173
- Açık önizleme: http://127.0.0.1:5173/design
- Dev sunucusunda `/` de tasarım önizlemesini açar. Örnek veriler etiketlidir; API/veritabanına istek göndermez.
- Gerçek giriş ve ERP: https://localhost:7043. Önizlemedeki modül bağlantıları bu adrese gider. Vite origin'i Keycloak'a eklenmedi; yeni kimlik doğrulama origin'i açılmadı.
- Backend ile aynı origin üzerinde kaynak değişikliklerini derlemek için `npm run watch:backend`; ardından 7043 sayfasını yenileyin. Bu, önceki build-watch davranışıdır.

Yerel tam ortam için proje kökünden `05_DEV_ENVIRONMENT/development.ps1 start`. Ortam zaten çalışıyorsa önce `stop` gerekir. Bu betik UI ve .NET'i derler, Keycloak/AI/API süreçlerini başlatır. `npm run dev` ayrı bir Vite sürecidir; yönetilen üç servisin stop/start işleminden bağımsızdır.

## Ekranlar

Bütün ekranlar aynı Lacivert tasarımını kullanır: iş alanına göre gruplanmış koyu menü, global arama (Ctrl/Cmd+K), bildirim paneli ve AI Asistan. Genel bakışta dört gösterge, aylık satışlar, bugün yapılacaklar, ürünlerin stok bitiş günü ve satın alma siparişleri bulunur.

- Renkler `src/theme.css`, ortak düzen `src/style.css`, grafikler `src/Charts.tsx` içindedir. Yazı tipi Public Sans uygulamanın içinden sunulur (`src/assets/fonts`, SIL OFL lisansı).
- Stok bitiş günü, mevcut stokun son 30 günün ortalama satışına bölümüdür; model tahmini değildir.
- Tüm ekran metinleri Türkçe; para ve tarih `tr-TR` biçimindedir.
- Arama ve filtre aynı veri kümesine uygulanır, değişiklikte ilk sayfaya dönülür. Boş sonuç ve canlı API hata/yeniden deneme durumları vardır.
- Tablo kendi alanında yatay kayar; sayfa yatay taşmaz. 360, 390, 768 ve 1440px genişliklerinde tarayıcı kontrolü yapıldı.

## Canlı verinin anlamı

src/dashboard-data.ts, tipli ERP istemcisiyle /api/dashboard sonucunu gösterir.

- Aylık ciro, Türkiye saatine göre bu ayki onaylı satışların vergi dahil toplamıdır. SQL üzerinde tam veri kümesinden hesaplanır.
- Aktif ve geciken sipariş sayıları, kalan miktarı olan onaylı belgelerden hesaplanır. Kritik stok ve cari eşlemesi sunucudan gelir.
- Sipariş araması belge numarası, cari adı ve cari kodunda sunucuda çalışır. Durum, sıralama ve sayfalama aynı sorgu kümesine uygulanır. Canlı dashboard CSV aktarımı açık sayfayı içerir.
- Talep tahmini ekranı, ikmal önerisinin yanında kullanıcı tarafından verilen maliyetle iki satın alma harcamasını kıyaslayabilir. Bu bir senaryodur.
- Yerel sohbet modeli ayarlanırsa AI Asistan yetkili çalışma alanının özetine dayalı model yanıtı alır. Model yapılandırılmadığında açıkça etiketlenen kural tabanlı özet çalışır. Örnek ekranlarda API çağrısı yoktur.

Finansal tabloların kesin hesapları backend decimal değerleriyle yapılır; JavaScript number ve yuvarlanmış KPI gösterimleri resmi muhasebe raporu yerine geçmez.

## Tasarım hafızası ve bileşenler

- Proje kökü `.agents/skills/erp-ai-design/SKILL.md`: sonraki ekranların tasarım ve doğrulama kuralları.
- `components.json`: New York, CSS değişkenleri ve `@/*` aliasları.
- `src/components/ui`: resmi shadcn CLI ile eklenen button, badge, input, sheet, table, separator.
- `src/theme.css`: Tailwind v4 giriş noktası ve renk değişkenleri. `src/style.css` components katmanındadır; Tailwind sınıfları onu geçersiz kılar.
- Resmi kurulum kaynakları: [Tailwind Vite](https://tailwindcss.com/docs/installation/using-vite), [shadcn Vite](https://ui.shadcn.com/docs/installation/vite), [shadcn MCP](https://ui.shadcn.com/docs/mcp).

## Doğrulama

`npm run build`: TypeScript ve üretim derlemesi. Giriş modülü ayrı yüklenerek ana paket 500kB altında tutulur.

`npm test`: frontend testleri; gerçek kimlik bilgisi isteyen bir canlı istemci testi normal çalıştırmada atlanır. Bu test zorunlu genel koşuda ayrı gerçek JWT/izole SQL/API/AI ortamında çalıştırılır.

Proje kökünden faz sonu genel kontrol: `01_DOKUMANTASYON/run_general_checks.ps1`. Güncel sonuç: `01_DOKUMANTASYON/Duzeltme_Raporu.md`.

Kaynak incelemelerinde node_modules, package-lock.json ve dist içerikleri okunmaz. npm bunları kurulum ve build sırasında normal biçimde yönetir. Sırlar `.local` içinde kalır; kaynak koduna veya Vite değişkenlerine gömülmez.

Tasarım önizlemesinde /design/products ve /design/accounts örnek verili salt okunur önizlemelerdir. Yeni/düzenle formları gerçek 7043 ortamında rol kontrollü çalışır.

