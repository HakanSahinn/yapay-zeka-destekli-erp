# Rota ERP

Yapay zeka destekli akıllı stok ve talep tahminleme sistemi. Cari, stok, satış ve satın alma kayıtlarını tek yerde tutar; satış geçmişinden gelecek 30 günün talebini tahmin eder ve ne kadar satın alınacağını önerir.

Bitirme projesi, Hakan Şahin.

![Genel bakış ekranı](01_DOKUMANTASYON/Ekranlar/pano.png)

## Neler yapar

- **Cari:** müşteri ve tedarikçi kartları, borç/alacak, dönem ekstresi, tahsilat ve ödeme, fatura eşleme ve vade.
- **Stok:** ürün kartları, hareketlerden hesaplanan mevcut stok, kritik eşiğe inince kendiliğinden açılan alarm.
- **Satış ve satın alma:** taslak, onay ve iptal akışlı faturalar; sipariş, kısmi mal kabul ve teslimden alış faturası.
- **Tahmin:** onaylı satışlardan 30 günlük talep; XGBoost ile haftalık referansın karşılaştırılması; MAE, RMSE, MAPE.
- **İkmal önerisi:** tahmini talep + kritik eşik − mevcut stok − beklenen giriş.
- **Güvenlik:** OpenID Connect ile oturum, Admin / Operator / Viewer rolleri, firma verilerinin ayrılması, değişiklik geçmişi.

![Talep tahmini ve ikmal önerisi ekranı](01_DOKUMANTASYON/Ekranlar/ikmal.png)

## Mimari

| Bölüm | Teknoloji |
|---|---|
| Sunucu | .NET 8, ASP.NET Core Web API, EF Core 8; Entities, DataAccess, Business ve WebAPI katmanları |
| Veritabanı | SQL Server (yerelde LocalDB), 16 iş tablosu |
| Tahmin servisi | Python, FastAPI, XGBoost |
| Arayüz | React, TypeScript, Vite, Tailwind CSS |
| Kimlik doğrulama | Keycloak, authorization code + PKCE |

Tahmin servisi ayrı çalışır ve satış geçmişini yalnızca okur; stok ve bakiyeyi sadece .NET iş katmanı değiştirir. Ayrıntılar [sistem tasarımında](01_DOKUMANTASYON/System_Design.md).

## Belgeler

| Belge | Konum |
|---|---|
| Bitirme projesi teknik raporu | [PDF](01_DOKUMANTASYON/Bitirme_Projesi_Teknik_Raporu.pdf), [Markdown](01_DOKUMANTASYON/Bitirme_Projesi_Teknik_Raporu.md) |
| İlerleme raporu: 256 ürün, on tahmin yöntemi, ikmal etkisi | [PDF](01_DOKUMANTASYON/Ilerleme_Raporu.pdf), [Markdown](01_DOKUMANTASYON/Ilerleme_Raporu.md) |
| Yazılım gereksinimleri (SRS) | [SRS_Gereksinim_Dokumani.pdf](01_DOKUMANTASYON/SRS_Gereksinim_Dokumani.pdf) |
| ER, sınıf, kullanım ve sıra diyagramları | [UML_ve_ER_Diyagramlari.pdf](01_DOKUMANTASYON/UML_ve_ER_Diyagramlari.pdf) |
| Model performans raporu | [Model_Performans_Raporu.pdf](04_AI_MODULE/Model_Performans_Raporu.pdf) |
| Jüri sunumu | [Rota_ERP_Juri_Sunumu.pdf](01_DOKUMANTASYON/Rota_ERP_Juri_Sunumu.pdf) |
| İsteklerin projedeki karşılığı | [Juri_Teslim_Kabul.md](01_DOKUMANTASYON/Juri_Teslim_Kabul.md) |
| Son düzeltmeler ve test sonucu | [Duzeltme_Raporu.md](01_DOKUMANTASYON/Duzeltme_Raporu.md) |
| API sözleşmesi | [OpenApi.v1.json](01_DOKUMANTASYON/OpenApi.v1.json) |

## Klasörler

| Klasör | İçerik |
|---|---|
| [01_DOKUMANTASYON](01_DOKUMANTASYON) | SRS, diyagramlar, sunum, rehberler, test ve paketleme betikleri |
| [02_VERITABANI](02_VERITABANI/README.md) | Kurulum SQL'i ve örnek veri |
| [03_BACKEND_SOURCE_CODE](03_BACKEND_SOURCE_CODE) | .NET çözümü ve testleri |
| [04_AI_MODULE](04_AI_MODULE/README.md) | Tahmin modeli, servis, değerlendirme ve demo verisi |
| [05_DEV_ENVIRONMENT](05_DEV_ENVIRONMENT/README.md) | Başlatma, yerel kimlik sunucusu, yedek ve geri yükleme |
| [06_FRONTEND](06_FRONTEND/README.md) | React arayüzü ve testleri |

`01_DOKUMANTASYON/Gelistirme_Kayitlari` geliştirme sürecinin tarihli test ve tasarım kayıtlarını saklar; içindeki sayılar kendi tarihlerine aittir. Yapay zekâ kodlama asistanıyla çalışma kuralları [AGENTS.md](AGENTS.md) dosyasındadır.

## Kurulum

Windows 10/11 gerekir. Ön koşullar: .NET 8 SDK, SQL Server LocalDB, `sqlcmd`, ODBC Driver 18, Python 3.12+, Node.js 24 (24.21 veya üstü) ve internet bağlantısı. Proje kökünde PowerShell ile:

```powershell
Set-ExecutionPolicy -Scope Process Bypass

# Bağımlılıklar
python -m venv 04_AI_MODULE\.venv
.\04_AI_MODULE\.venv\Scripts\python.exe -m pip install -r 04_AI_MODULE\requirements.txt
npm --prefix 06_FRONTEND ci

# Yerel kimlik sunucusu, veritabanı ve demo verisi
.\05_DEV_ENVIRONMENT\install_runtime.ps1
.\05_DEV_ENVIRONMENT\development.ps1 initialize

# Başlatma
.\05_DEV_ENVIRONMENT\development.ps1 start
```

`initialize`, `ERP_Development` veritabanını oluşturur, yapay demo firmasını yükler ve yerel HTTPS sertifikasına güven ister. Uygulama **https://localhost:7043** adresinde açılır. Kullanıcılar `demo-admin`, `demo-operator` ve `demo-viewer`; parolalar her kurulumda rastgele üretilir ve `.local/development.json` dosyasına yazılır.

Servisleri durdurmak için `development.ps1 stop` kullanılır; veriler kalır. Adımların açıklaması ve sorun giderme [teslim ve kurulum rehberindedir](01_DOKUMANTASYON/Delivery_Guide.md).

## Testler

```powershell
.\01_DOKUMANTASYON\run_general_checks.ps1
```

Birim, SQL, HTTP, arayüz ve uçtan uca tahmin kontrollerini, ardından gerçek oturum açma, satış ve yeniden başlatma akışını çalıştırır. Son koşuda 743 kontrolün tamamı geçti (27.12.2026).

## Sınırlar

Tek depo ve tek para birimiyle çalışır; e-Fatura ve mobil uygulama yoktur. Demo verisi yapaydır. Tahmin yöntemleri herkese açık iki gerçek satış kümesiyle de karşılaştırıldı; uygulamayı kullanan bir işletmenin verisiyle doğrulanmadı. Tam liste SRS'nin 5. bölümündedir.
