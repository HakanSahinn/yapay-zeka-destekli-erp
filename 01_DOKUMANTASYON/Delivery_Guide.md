# Rota ERP teslim ve kurulum rehberi

Bu teslim, stok ve cari hareketlerini fatura yaşam döngüsüyle yöneten, 30 günlük satış tahmininden stok ikmal önerisi üreten Windows geliştirme projesidir. Yerel demo çalışır durumdadır. Kaynak arşivi çalıştırılabilir üretim kurulumu veya veritabanı yedeği değildir.

## Teslimin içeriği

| Bileşen | Konum |
|---|---|
| Başlangıç ve genel kapsam | [Ana README](../README.md) |
| .NET çözümü ve SQL şeması | [Çözüm](../03_BACKEND_SOURCE_CODE/ERP.sln), [SQL](../02_VERITABANI/Database_Design_and_Scripts.sql) |
| Python bağımlılıkları ve değerlendirme | [AI rehberi](../04_AI_MODULE/README.md), [Faz 8](Gelistirme_Kayitlari/Phase8_Runbook.md) |
| React uygulaması | [Arayüz rehberi](../06_FRONTEND/README.md) |
| Yerel kimlik ve süreç yönetimi | [Ortam rehberi](../05_DEV_ENVIRONMENT/README.md) |
| Jüri sunumu ve teknik savunma | [Sunum](Rota_ERP_Juri_Sunumu.pdf), [Teknik özet](Technical_Summary.md) |
| Bitirme projesi teknik raporu | [PDF](Bitirme_Projesi_Teknik_Raporu.pdf), [Markdown](Bitirme_Projesi_Teknik_Raporu.md) |
| İlerleme raporu (genişletilmiş deneyler) | [PDF](Ilerleme_Raporu.pdf), [deney kodu](../04_AI_MODULE/experiments/README.md) |
| Gereksinim ve diyagramlar | [SRS](SRS_Gereksinim_Dokumani.pdf), [UML ve ER](UML_ve_ER_Diyagramlari.pdf) |
| Güncel test sonucu | [Düzeltme raporu](Duzeltme_Raporu.md) |

Kaynak arşivi yanında SHA-256 içeren manifest bulunur. Arşivde `.local`, parolalar, sertifikalar, Keycloak kimlik deposu, `.venv`, `node_modules`, derlenmiş çıktılar ve LocalDB dosyaları yoktur. Başka makinede bağımlılıklar tekrar kurulmalıdır. Yeni kurulum yeni demo tenant ve rastgele parolalar üretir; geliştirme bilgisayarının kimlikleri arşivde yoktur.

## Kurulu ortamı başlatma

Proje kökünde, PowerShell'de:

```powershell
.\05_DEV_ENVIRONMENT\development.ps1 status
# Ortam zaten açıksa doğrudan https://localhost:7043 adresine gidin.
# Kapalıysa:
.\05_DEV_ENVIRONMENT\development.ps1 start
```

`start` öncesinde zaten açık ortamı `stop` ile kapatın. Demo sırasında işlem devam ederken durdurmayın. Kullanıcılar demo-admin/demo-operator/demo-viewer; mevcut parolalar yalnızca yerel `.local/development.json` dosyasındadır. Bu dosyayı sunuma, arşive veya ekran kaydına eklemeyin. Giriş Keycloak formundan yapılır.

## Temiz Windows makinesinde kurulum

Ön koşullar mevcut sürümün kullandığı araçlardır: .NET 8 hedefini derleyebilen SDK ve .NET 8 runtime; SQL Server LocalDB `MSSQLLocalDB`; `sqlcmd`; ODBC Driver 18; Python 3.12+ (bu ortamda 3.12.16 ile doğrulandı); Node 24 serisi (bu ortamda 24.21.0), npm ve internet erişimi. Taşınabilir Java/Keycloak sürüm ve hash değerleri `05_DEV_ENVIRONMENT/runtime-lock.json` içinde kilitlidir. Bu rehber işletim sistemine otomatik ön koşul yüklemez.

Kaynakları kullanıcıya yazılabilir kısa bir dizine çıkarın. PowerShell'i o kökte açın. Komutlardan biri başarısız olursa sonraki adıma geçmeden hatayı çözün. PowerShell betik çalıştırmayı engellerse o pencerede önce `Set-ExecutionPolicy -Scope Process Bypass` verin.

```powershell
Push-Location 03_BACKEND_SOURCE_CODE
try {
  dotnet tool restore
  dotnet restore ERP.sln
  dotnet build ERP.sln --no-restore
} finally { Pop-Location }

Push-Location 04_AI_MODULE
try {
  python -m venv .venv
  .venv/Scripts/python.exe -m pip install -r requirements.txt
  .venv/Scripts/python.exe -m pip check
} finally { Pop-Location }

Push-Location 06_FRONTEND
try { npm ci; npm run build } finally { Pop-Location }
```

Aşağıdaki `initialize` adımı sabit `ERP_Development` veritabanını oluşturur/şemasını uygular, boş demo tenant'a sentetik veri ekler ve mevcut kullanıcı geliştirme sertifikasına güven ekler. Dolu ve manifesti uyuşmayan veriyi otomatik onarmaz.

```powershell
.\05_DEV_ENVIRONMENT\install_runtime.ps1
.\05_DEV_ENVIRONMENT\development.ps1 initialize
.\05_DEV_ENVIRONMENT\development.ps1 start
.\05_DEV_ENVIRONMENT\development.ps1 check
```

Ardından https://localhost:7043 adresini açın. Kurulumun tamamı ikinci bir bilgisayarda denenmedi. Kaynağın temiz bir kopyasında derleme ve birim testleri, geliştirme bilgisayarında başlatma ve yeniden başlatma akışı çalıştırıldı.

## Kabul ve arşiv üretimi

```powershell
.\01_DOKUMANTASYON\run_general_checks.ps1
.\04_AI_MODULE\.venv\Scripts\python.exe .\01_DOKUMANTASYON\build_delivery.py
```

Genel koşu ayrı geçici DB'ler oluşturup temizler; kalıcı demo tenant'ta iptal edilmiş bir kontrol faturası ve iki tahsilat/ödeme belgesi bırakır ve başlangıç servis durumunu geri yükler. Test raporunu güncellemeden önce `.local/general-checks-last.json` içindeki tarih ve `passed` alanını kontrol edin. Arşiv aracı test çalıştırmaz; arşiv adı tek başına başarı kanıtı değildir. Varsayılan çıktı `.local/deliveries` altındadır; arşiv ve manifest başka yere birlikte kopyalanabilir. Manifest her dosyanın hash'ini ve arşiv hash'ini taşır; dijital imza değildir.

## Sorun giderme

| Belirti | İzlenecek yol |
|---|---|
| Port/süreç çakışması | `status`, ardından yönetilen ortam için `stop`; ilgili olmayan süreçleri topluca kapatmayın. |
| Sertifika hatası | Makine saati, localhost adı ve sertifika süresini kontrol edin; TLS doğrulamasını kapatmayın. |
| 401 veya sayfa yenilemede giriş | Token bellektedir; Keycloak üzerinden yeniden giriş yapın. |
| 403 | Viewer yazamaz/MRP çalıştıramaz; uygun demo rolünü seçin. |
| 409 | Güncel kaydı açıp değişikliği yeniden değerlendirin; eski RowVersion'ı zorlamayın. |
| `.venv` açılmıyor | Python kurulu değilse veya yeri değiştiyse ortamı yeniden kurun: `python -m venv --upgrade 04_AI_MODULE\.venv`. |
| MRP 422/503 | Geçmiş yeterliliğini, AI sürecini ve özel logları kontrol edin; hata sıfır talep değildir. |
| Yeni tarihli demoda tahmin zayıflığı | `development.ps1 refresh_demo` yedek alıp demo verisini düne kadar yeniden kurar. Demo firmasındaki bütün kayıtlar silinir. |

Yerel Keycloak dosya deposu, Windows bütünleşik LocalDB bağlantısı ve geliştirme sertifikası üretim çözümü değildir. Sunucuya dağıtım; DB/kimlik yedeği, salt okunur AI hesabı, secret/sertifika yaşam döngüsü ve izleme için ayrı tasarım gerektirir. `dotnet publish` tek başına React `dist` dizinini paketlemez.
