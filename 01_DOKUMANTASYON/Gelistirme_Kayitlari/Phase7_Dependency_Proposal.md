# Faz 7 — React arayüz bağımlılık önerisi

**Son durum:** Kullanıcı bu öneriyi onayladı; paketler kuruldu ve Faz 7 tamamlandı. Aşağıdaki metin kurulum öncesi öneri kaydıdır. Gerçek manifest 06_FRONTEND/package.json; güncel testler Phase7_Checks.md.

20 Kasım 2026. Kullanıcı Faz 7'ye devam edilmesini, ardından “React tabanlı arayüz istiyorum; bağımlılık önerisini hazırla” seçeneğini istedi. React tercihi kesinleşti; aşağıdaki paketler henüz kurulmadı. Önceki Microsoft.AspNetCore.Authentication.OpenIdConnect 8.0.34 önerisi uygulanmadı ve bu plana dahil değildir.

## Önerilen yapı

`06_FRONTEND` altında React + TypeScript + Vite SPA. API ve veritabanı iş kuralları mevcut .NET katmanlarında kalır. Üretim derlemesi yerel .NET HTTPS uygulamasından `https://localhost:7043` üzerinde sunulur; ayrı hosting veya buluta yayın yoktur. Backend, statik dosya ve SPA callback/route desteği kazanır; mevcut JWT endpoint sözleşmeleri korunur. Bu entegrasyon şema veya NuGet/Python bağımlılığı gerektirmez.

Mevcut ortam: Node **24.21.0**, npm **11.19.0**. Paketlerin sürüm/engines/peerDependencies bilgileri npm registry üzerinden `npm view` ile okundu; paket kurulumu yapılmadı. Önerilen Vite/plugin React ve Vitest sürümlerinin metadata aralıkları birbirine uyar; React 19.3.1, React DOM peer aralığına uyar. jsdom Node 24.15+ ister; makinedeki Node bunu karşılar. Node tipleri mevcut runtime major'ına uygun 24 serisinden seçildi. Bu metadata kontrolüdür; derleme, kurulum çatışmaları veya güvenlik denetimi yapılmış sayılmaz.

## Doğrudan uygulama bağımlılıkları

| Paket | Sabit sürüm | Gerekçe |
|---|---|---|
| react | 19.3.1 | Bileşenler, ekran durumu ve formlar |
| react-dom | 19.3.1 | React'i tarayıcı DOM'una bağlama |
| react-router-dom | 7.18.6 | Geri/ileri, sayfa adresleri ve giriş callback rotası |
| oidc-client-ts | 3.5.0 | Keycloak authorization code + PKCE, state/nonce ve oturum akışı |

## Geliştirme ve test bağımlılıkları

| Paket | Sabit sürüm | Gerekçe |
|---|---|---|
| typescript | 7.0.2 | DTO ve bileşen tip kontrolü |
| vite | 8.3.8 | Geliştirme ve statik üretim derlemesi |
| @vitejs/plugin-react | 6.3.0 | React/Vite entegrasyonu ve geliştirme yenilemesi |
| @types/react | 19.3.0 | React tipleri |
| @types/react-dom | 19.3.0 | React DOM tipleri |
| @types/node | 24.19.2 | Vite/test yapılandırmasında Node tipleri |
| vitest | 5.1.1 | Otomatik frontend test koşucusu |
| @testing-library/react | 16.3.3 | Bileşenleri kullanıcı davranışı üzerinden doğrulama |
| @testing-library/dom | 10.4.2 | Testing Library peer bağımlılığı ve DOM sorguları |
| @testing-library/user-event | 14.6.13 | Klavye, seçim ve form etkileşimleri |
| @testing-library/jest-dom | 8.0.0 | Vitest ile DOM/erişilebilir durum assertion'ları |
| jsdom | 31.0.1 | Bileşen testlerinin DOM ortamı |

Toplam 4 uygulama + 12 geliştirme/test = **16 doğrudan paket**. Dolaylı bağımlılıklar npm tarafından çözülecek ve package-lock.json ile sabitlenecek. React Compiler ve plugin'in isteğe bağlı Babel/oxc peer paketlerini ayrıca eklemeyi önermiyorum. Tam önerilen manifest [Phase7_Package_Proposal.json](Phase7_Package_Proposal.json) içindedir; henüz gerçek package.json değildir.

HTTP için tarayıcının fetch/AbortController API'si; biçimlendirme için Intl; stiller için CSS kullanılacak. Bu fazda ayrıca Axios, Redux, UI kiti, grafik veya form kütüphanesi planlanmıyor. Sunucudaki FluentValidation ve yetki kontrolleri nihai otorite olmaya devam eder.

## OIDC ve yetki tasarımı

Keycloak'a mevcut CLI istemcisinden ayrı `erp-web` public client eklenir: authorization code + S256 PKCE, direct password grant kapalı, callback `https://localhost:7043/auth/callback`, web origin yalnızca `https://localhost:7043`. Browser'a client secret veya AI servis anahtarı verilmez. Kalıcı demo realm/kullanıcı/veritabanı korunur; istemci güncellemesi idempotent ve yalnızca yerel hedef için uygulanır.

SPA modelinde access/ID token'lar tarayıcı JavaScript belleğinde bulunur; önceki sunucu oturumu önerisindeki “token tarayıcıya verilmez” özelliği bu seçenekte geçerli değildir. Token'ları localStorage/sessionStorage'a yazmayan in-memory userStore; yalnızca kısa ömürlü redirect/PKCE state için sessionStorage planlanır. Sayfa yenilenince bellekteki oturum kaybolur; kullanıcı yeniden girişe yönlendirilir ve mevcut Keycloak SSO oturumu kullanılabilir. Sessiz yenileme/iframe zorunluluğu eklenmez. API isteğine açık Bearer header eklenir; erişim süresi dolunca yeniden giriş sunulur.

UI'daki rol görünürlüğü API'den doğrulanmış oturum bilgisiyle belirlenir; backend her istekte mevcut imza/süre/issuer/audience/tenant/rol doğrulamasını sürdürür. Viewer yazma/MRP aksiyonlarını kullanamaz. 401 oturum, 403 yetki, 409 sürüm çakışması ayrı açıklanır. XSS yüzeyini küçültmek için HTML enjeksiyonu kullanılmaz; CSP ve aynı origin sunum hazırlanır.

## Ekranlar ve kabul planı

Giriş/çıkış; özet; ürün/cari listeleri ve kart oluşturma/düzenleme; fatura liste/taslak oluşturma/düzenleme/onay/iptal; stok/cari ekstreleri; tedarik süresi ve teyitli girişle MRP önerisi. Formlarda kaydetme sırasında tekrar tıklama engeli, eksik/boş/yükleniyor/hata durumları; Türkçe metinler ve masaüstü/mobil kullanım hedeflenir. Fatura toplamı sunucudan alınır; stok/bakiye formdan yazılamaz. MRP otomatik sipariş oluşturmaz.

Onay sonrası: paketleri proje içinde sabitleme/kurulum ve lock; tip kontrolü/üretim derlemesi; rol/oturum, eski version, hata ve form akışları için anlamlı bileşen testleri; gerçek Keycloak ve mevcut LocalDB ile arayüz doğrulaması; mevcut **162** regresyonun tamamını ve yeni frontend kontrollerini faz sonu genel koşucuya dahil etme. Browser QA için mevcut bilgisayar kullanımı araçları kullanılır; jsdom testi gerçek tarayıcı testi olarak raporlanmaz. UI yazma testleri iptal edilen demo faturasının ötesinde kalıcı kart eklemeyi gerektirirse ayrı geçici test fixture'ı tercih edilir.

Bu belge paket/mimari önerisidir; Faz 7 teslimi veya başarılı test sonucu değildir. Kurulum onayından sonra uygulama geliştirmesine devam edilecektir.

## Kaynaklar

- [React: Vite ile sıfırdan React uygulaması](https://react.dev/learn/build-a-react-app-from-scratch)
- [Vite: Node gereksinimi ve başlangıç](https://vite.dev/guide/)
- [oidc-client-ts: UserManagerSettings ve storage ayarları](https://authts.github.io/oidc-client-ts/interfaces/UserManagerSettings.html)
- Kesin paket sürümleri ve peer/engine aralıkları: 20 Kasım 2026 tarihli npm registry metadata sorguları; son kurulumda çözümleme ve lock ayrıca doğrulanmalıdır.
