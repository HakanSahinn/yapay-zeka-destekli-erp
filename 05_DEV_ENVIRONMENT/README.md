# Yerel geliştirme ortamı

Bu Windows ortamı LocalDB `ERP_Development`, gerçek Keycloak OIDC, .NET ERP API ve Python AI servisini birlikte çalıştırır. Üretim ortamı kurulumu değildir.

## Kullanım

Proje kökünde PowerShell ile:

```powershell
.\05_DEV_ENVIRONMENT\development.ps1 start
.\05_DEV_ENVIRONMENT\development.ps1 status
.\05_DEV_ENVIRONMENT\development.ps1 check
.\05_DEV_ENVIRONMENT\development.ps1 stop
```

`start` önce backend'i derler, sonra Keycloak → AI → ERP sırasıyla başlatır. Başarısızlıkta bu başlatmanın yönettiği süreçler durdurulur. `status` kaydedilmiş PID ve oluşturulma zamanını karşılaştırır; bu bir DB readiness testi değildir. `check` gerçek bağımlılıklardan geçen doğrulamadır. Zaten açık ortam için tekrar `start` çalıştırmadan önce `stop` kullanın. Başlatma, durdurma ve kontrol işlemleri eşzamanlı çalıştırılamaz.

| Servis | Yerel adres |
|---|---|
| ERP API | https://localhost:7043 |
| Keycloak yönetim paneli | https://localhost:8443/admin/ |
| OIDC issuer | https://localhost:8443/realms/ERP-demo |
| OIDC discovery | https://localhost:8443/realms/ERP-demo/.well-known/openid-configuration |
| Python AI | http://127.0.0.1:8000 |

Tüm dinleme adresleri loopback'tir. Keycloak HTTP kapalıdır; ERP ve OIDC geliştirme sertifikasıyla HTTPS kullanır. Python doğrulama aracı, sertifika ve hostname doğrulamasını kapatmadan yalnızca dışa aktarılmış yerel sertifikaya güvenir; bu aracın HTTPS güven deposuna sistemdeki diğer localhost sertifikaları eklenmez. Yerel çağrılar sistem proxy'sine gönderilmez. AI yalnızca backend erişimi için loopback HTTP kullanır. Windows hizmeti veya otomatik başlangıç kaydı eklenmez; kullanacağınız zaman `start` çalıştırın.

## Demo verisini tazeleme

```powershell
.\05_DEV_ENVIRONMENT\development.ps1 refresh_demo
```

Önce `.local/backups` altına doğrulanmış tam yedek alır, sonra demo firmasının **bütün kayıtlarını siler** ve iki yıllık yapay geçmişi düne kadar yeniden kurar: 10 ürün, 5 tedarikçi, 8 müşteri, faturalar, siparişler, mal kabuller, tahsilat ve ödemeler. Kullanıcılar ve parolalar değişmez. Sunumdan hemen önce çalıştırın; elle girilen belgeleri korumanız gerekiyorsa çalıştırmayın. Kurulum `04_AI_MODULE/demo_company.py` dosyasındadır.

## Kullanıcılar ve gizli bilgiler

`demo-admin`, `demo-operator`, `demo-viewer` kullanıcıları aynı demo tenant'a bağlıdır. Roller sırasıyla `Admin`, `Operator`, `Viewer` olarak token'a yazılır. Parolalar rastgele üretilmiştir; yalnızca yerel `.local/development.json` dosyasından okuyun. Keycloak yönetimi için `erp-bootstrap` geçici yöneticisinin parolası aynı dosyadaki `bootstrapPassword` alanındadır. Bu hesap yerel başlangıç içindir.

Realm `ERP-demo`, audience `erp-api`, public client `erp-demo-cli`. Giriş, Keycloak'ın kendi giriş formu üzerinden authorization code + S256 PKCE kullanır; parola grant'i kapalıdır. Kesin callback URI `http://127.0.0.1:8765/callback` olarak tanımlıdır. Kontrol aracı callback yönlendirmesini yakalar, state'i doğrular ve kodu token'la değiştirir; bir callback HTTP sunucusu açmaz. Token'ları dosyaya veya sohbete yazmaz. Faz 7 ile ayrı erp-web client ve https://localhost:7043/auth/callback eklendi; CLI callback korunur.

`.local/` git dışıdır. İçinde kullanıcı parolaları, tenant servis anahtarı, sertifika özel anahtarı, Keycloak H2 kimlik deposu, loglar, seed manifesti ve son kontrol çıktısı bulunur. `initialize`, bu dizinin erişimini mevcut Windows kullanıcısı ve SYSTEM ile sınırlar. Sırlar şifrelenmiş kasa yerine yerel ACL ile korunur; süreç ortamına yalnızca ihtiyaç duyan serviste aktarılır. Dizin paylaşılmamalıdır.

## İlk kurulum veya farklı bilgisayarda tekrar kurulum

Ön koşullar: .NET 8 uyumlu SDK/runtime, LocalDB `MSSQLLocalDB`, sqlcmd, ODBC Driver 18 ve proje `requirements.txt` bağımlılıklarıyla Python sanal ortamı. Yerel `.venv` makineye özgüdür; başka makinede yeniden oluşturulmalıdır.

```powershell
.\05_DEV_ENVIRONMENT\install_runtime.ps1
.\05_DEV_ENVIRONMENT\development.ps1 initialize
.\05_DEV_ENVIRONMENT\development.ps1 start
.\05_DEV_ENVIRONMENT\development.ps1 check
```

Runtime yükleyicisi `runtime-lock.json` içindeki sabit Java 25 ve Keycloak 26.8.2 arşivlerini indirir, SHA256 doğrular ve `.local/runtime` içine açar. Sistem Java'sı/PATH değişmez. Kurulu runtime dosyalarını ve Keycloak verisini tekrar kurulumda değiştirmez. İnternet indirmesi gerekir.

`initialize` yalnızca sabit `ERP_Development` hedefini oluşturur ve teslim SQL'ini idempotent uygular. Yeni rastgele demo tenant için `refresh_demo` ile aynı yapay firmayı kurar. Seed manifesti varsa yeniden veri eklemez. Manifest olmadan dolu tenant bulunursa veya manifest olup veri bulunamazsa otomatik onarım/üzerine yazma yapmadan durur. İkinci çalıştırma kullanıcı parolalarını, tenant'ı veya servis anahtarını değiştirmez. Geliştirme HTTPS sertifikasını mevcut kullanıcıda güvenilir yapar; ilk kurulum Windows onayı gerektirebilir. Export edilen sertifikanın süresi dolduğunda servisler kapatılıp sertifika yenileme işlemi ayrıca yapılmalıdır.

## Kalıcılık ve doğrulama

`check` üç rol için gerçek OIDC girişi, ürün okuma, tokensız/geçersiz token ile 401, Viewer MRP isteğiyle 403, Operator ile canlı MRP ve Admin/Operator ile satın alma faturası oluşturma/onaylama/iptalini doğrular. Stok eski değerine dönmelidir. Her `check` demo firmasına yazar: `DEV-` ile başlayan iptal edilmiş bir fatura, iki iptal tahsilat/ödeme ve ters hareketleri kalır. Önceki kayıtlar silinmez. Kontrol yarıda kesilirse son faturanın durumunu inceleyin; rastgele idempotency anahtarı önceki bir koşuyu otomatik toparlamaz.

```powershell
.\05_DEV_ENVIRONMENT\development.ps1 stop
.\05_DEV_ENVIRONMENT\development.ps1 start
.\05_DEV_ENVIRONMENT\development.ps1 verify_restart
```

`verify_restart` önceki kontrol faturasının iptal durumunda kaldığını, aynı tenant ve üç kullanıcı kimliğinin/parolalarının korunduğunu gerçek giriş ve API üzerinden salt okunur kontrol eder. Sonuç `.local/last-check.json` dosyasına yazılır. `stop` sadece kayıtlı ve oluşturulma zamanı eşleşen süreç ağaçlarını kapatır; LocalDB veritabanını, kullanıcıları, sertifikaları veya seed'i silmez. Windows arka plan süreçleri zorla sonlandırıldığı için devam eden isteğin bitmesini bekleyip durdurun. Keycloak dosya veritabanı bir sonraki başlangıçta normal kurtarma sürecini kullanır.

## Bilinen sınırlar

Yerel Keycloak dosya veritabanı, yerel sertifika ve Windows bütünleşik LocalDB bağlantısı demo içindir. AI aynı Windows kullanıcısı üzerinden DB'ye bağlandığından ayrı SQL salt okunur hesabı ile yetki sınırlandırması bu LocalDB kurulumunda sağlanmaz. Üretimde kalıcı sunucu DB'si, ayrı yetkili hesaplar, sertifika/secret yaşam döngüsü ve yedekleme gerekir. Faz 7 ile React arayüzü eklendi; bu paragraftaki yerel altyapı sınırları devam eder.

Yapay geçmiş, kurulduğu günün bir gün öncesinde biter. `start` tarihleri ilerletmez; aradaki günler tahminde sıfır satış sayılır. Sunumdan önce `refresh_demo` çalıştırın.

Resmi kaynaklar: [Keycloak Java kurulumu](https://www.keycloak.org/getting-started/getting-started-zip), [TLS yapılandırması](https://www.keycloak.org/server/enabletls), [realm import davranışı](https://www.keycloak.org/server/importExport). Yerel kurulum `start` ve `dev-file` kullanır; dağıtımın `start-dev` varsayılanlarına dayanmaz.

## Faz 7 React arayüzü

Node 24.21+ (24 serisi); ilk kurulumda 06_FRONTEND altında npm ci. development.ps1 start önce frontend/.NET derler; açık ortamda önce stop kullanın. UI https://localhost:7043. start mevcut ERP-demo realm içinde ayrı erp-web public PKCE client yapılandırmasını idempotent yönetir; CLI istemcisini/kullanıcıları korur. check artık üç rolün web PKCE/CORS ve /api/session eşleşmesini de doğrular. Token bellek oturumu, kullanım ve sınırlamalar ../06_FRONTEND/README.md ve ../01_DOKUMANTASYON/Gelistirme_Kayitlari/Phase7_Checks.md içindedir.


Faz 11: check ayrıca gerçek rollerle tahsilat/ödeme onay ve iptalini doğrular; iki iptal cash belgesi bırakır, net cari/stok etkisi sıfırdır. Tahsilat/ödeme veya mal kabul hareketi olan kartlarda v1 ekstre 409 verir; v2 kullanılır. Yeniden başlatma doğrulaması 16 tabloyu ve bu belgeleri kapsar. Ayrıntı ../01_DOKUMANTASYON/Gelistirme_Kayitlari/Payments_Runbook.md.

## Yerel sohbet modeli

Sohbet yapılandırması varsayılan olarak kapalıdır. MRP ve satın alma maliyet senaryosu bu ayardan bağımsız çalışır. Yerelde kurulu Ollama sunucusu ve önceden indirilmiş bir yerel model varsa ERP başlamadan önce PowerShell oturumunda Assistant__LocalModel ortam değişkenini o modelin yerel etiketiyle ayarla ve development.ps1 start komutunu çalıştır. Ayarı değiştirmek için ERP servislerini durdurup yeniden başlat. ERP yalnızca 127.0.0.1:11434 adresindeki /api/chat rotasını çağırır. Sohbete kullanıcı sorusu ve yetkili tenant için dört özet sayaç/tutar gönderilir. Üretken yanıt işlem veya stok/fatura kaydı oluşturmaz.
