# Backend işletim ve yeni modüller

Bu modüllerin ekranları tamamlandı ve tipli API istemcisini kullanır. Sayısal enumlar ve base64 RowVersion önceki sözleşmeyle aynıdır. Sözleşme `OpenApi.v1.json` dosyasında 1.7.0 sürümüdür; dosya/URL adının v1 olması tüm endpoint'lerin aynı sürümde olduğu anlamına gelmez.

## Siparişten faturaya

1. `POST /api/purchase-orders`: number, idempotencyKey, accountId, expectedAt ve benzersiz productId/quantity/unitPrice/taxRate satırları. Taslak oluşturur; finansal etkisi yoktur. Taslak satırları onay öncesinde güncel `rowVersion` ile `PUT /api/purchase-orders/{id}` üzerinden düzenlenebilir. Satın almada tedarikçi, satışta müşteri seçilir. İki yönlü ve türü belirtilmemiş eski kartlar iki işlemde de kullanılabilir. Adet ve kutu gibi sayılan birimlerde miktar tam sayı olmalıdır.
2. `POST /api/purchase-orders/{id}/post`: güncel rowVersion ile siparişi açar.
3. `POST /api/goods-receipts`: number, idempotencyKey, purchaseOrderId, receivedAt ve purchaseOrderItemId/quantity satırları. Doğrudan onaylı mal kabul oluşturur; kısmi kabul mümkündür. Yalnızca stok artar.
4. `POST /api/goods-receipts/{id}/invoice`: number, idempotencyKey, invoiceDate. Siparişte sabitlenmiş fiyat/vergiyle alış faturası taslağı oluşturur. Faturanın normal `/post` işlemi yalnızca cari borç doğurur; stok girişini tekrarlamaz. InvoiceView.goodsReceiptId bağlantıyı gösterir.
5. İptal sırası: varsa ödeme eşlemelerini çözün; bağlı faturayı iptal edin; mal kabulü güncel rowVersion ile iptal edin; sonra siparişi iptal edin. Stok eksiye düşecekse mal kabul iptali reddedilir. Yeniden işlem gerektiren 409 yanıtında güncel belgeyi okuyun; başka istek içeriğini körlemesine yeniden göndermeyin.

Siparişler `GET /api/purchase-orders`, mal kabuller `GET /api/goods-receipts?purchaseOrderId=...` ile sayfalanır. Detaylar `/{id}` ile okunur. Tam teslim edilmiş siparişin remainingQuantity değeri sıfırdır; açık durumunun Posted olması ek teslim izni vermez. Sistem tek depo/temel birim ve tek para birimi kapsamındadır; kalite karantinası, fiyat farkı, tedarikçi iade ve çoklu fatura bölüştürmesi içermez.

`POST /api/mrp/from-orders` gövdesi `items:[{productId,leadTimeDays}]` biçimindedir. Tedarik penceresi bitişinden önce beklenen açık sipariş miktarını kullanır. Gecikmiş siparişler varsayılan olarak dahildir. `includeOverdue: false` gönderilirse hesap dışı tutulur. `overdueIncomingQuantity` geciken miktarı gösterir. Manuel `/api/mrp/suggestions` korunur. Öneri sipariş oluşturmaz.

## Ekstreler ve ödeme eşleme

Cari için `/api/v2/accounts/{id}/statement`, stok için `/api/v2/products/{id}/movements` kullanın. Mal kabul geçmişi olan üründe eski stok ekstresi 409 verir; tahsilat/ödeme geçmişi olan caride eski cari ekstresi de 409 verir. Ters kayıtlar geçmişi kaldırmaz. Mevcut UI bu iki v2 endpoint'e geçirilmiştir; yeni ekranlar da aynı sözleşmeyi kullanmalıdır. Arayüz ekstreleri `desc=true` ile en yeni hareketten başlatır. Sorgu parametresi verilmezse eski tarihten yeniye sıralanır.

`POST /api/payment-allocations`: idempotencyKey, invoiceId, cashTransactionId, amount. Aynı carinin onaylı satış–tahsilat veya alış–ödeme belgelerini tutarı aşmadan eşler. Cari bakiye değişmez. `GET /api/invoices/{id}/allocations` geçmiş dahil eşlemeleri sayfalar. `POST /api/payment-allocations/{id}/reverse` güncel rowVersion ile çözer; kayıt silinmez. Aktif eşleme belgenin iptalini engeller. Ödenmiş faturaya erişmek için Finans ekranında Tümü seçilir veya `GET /api/open-invoices?includeSettled=true` kullanılır. `GET /api/cash-transactions?availableOnly=true` açık dönemde kullanılabilir tutarı (`availableAmount`) bulunan onaylı belgeleri getirir.

`PUT /api/invoices/{id}/due-date`: dueDate (`yyyy-MM-dd`) ve invoiceRowVersion. Vade varsayılan olarak faturanın Türkiye saatine göre günüdür. `/api/open-invoices` onaylı ve açık tutarı pozitif faturaları sayfalar, gecikme gününü gösterir. İptal belge rapora girmez; gelecekteki vadenin gecikmesi sıfırdır. Bu rapor kasa/banka mutabakatı veya tam muhasebe sistemi yerine geçmez.

## Denetim ve dönem kapanışı

Admin `GET /api/audit-events` ile page/pageSize/entityType/entityId/from/to filtrelerini kullanır. Değişiklikler ana kayıtla aynı SQL transaction içinde yazılır. Gerekçe için yazma isteklerinde en fazla 500 karakterlik `X-Change-Reason` başlığı gönderin. Türkçe karakterler için UTF-8 metnini yüzde kodlamasıyla `X-Change-Reason-Encoded` başlığında gönderin. İki başlıktan yalnızca birini kullanın ve gizli bilgi göndermeyin. Audit satırları değiştirilemez/silinemez. Geçmişe dönük eski işlem ayrıntıları üretilmez; doğrudan DBA SQL değişiklikleri uygulama audit'iyle yakalanmaz.

Admin `POST /api/financial-period/close` ile closedThrough (`yyyy-MM-dd`) ve reason gönderir. Yalnızca Türkiye saatine göre geçmiş günler kapanır; kapanış tarihi geriye alınamaz. Kapalı döneme ait belge onayı, iptali, vade değişikliği ve mal kabul reddedilir. Önceki dönemden devreden fatura, açık dönemin ödemesiyle eşlenebilir. Kapalı dönemin ödemesi eşlenemez. Ödeme veya eşleme tarihi kapalıysa eşleme geri alınamaz. Bu endpoint'i kalıcı demoda test amaçlı çağırmayın. Genel kontroller kapanışı yalnızca silinen test veritabanında dener.

## Sağlık, log ve OpenTelemetry

`/health/live` süreç canlılığını; `/health/ready` SQL ve AI erişimini gösterir. Hazır değilse HTTP 503 döner. Python `/health/ready` kendi SQL erişimini kontrol eder. Readiness veri kalitesi, Keycloak oturum açma veya bir ürünün tahmin üretmeye yetecek geçmişini garanti etmez; gerçek OIDC/MRP genel testte doğrulanır.

Loglar JSON biçiminde route şablonu, durum, süre ve traceId taşır; HTTP yanıtta `X-Trace-Id` vardır. AI JSON logları geçerli W3C traceparent kimliğini kullanır. OpenTelemetry .NET ASP.NET Core/HttpClient/SqlClient span'ları ve HTTP metrikleri üretir. Python iç işlemleri ayrı SDK span'ı üretmez; HTTP istemci span'ı ve AI log kimliğiyle ilişkilendirilir.

Export varsayılan kapalıdır. Güvendiğiniz OTLP HTTP/protobuf alıcısı için `Telemetry__Enabled=true`, `Telemetry__Endpoint=http://127.0.0.1:4318/` verin. Traces/metrics yolları otomatik eklenir. Uzak uç için HTTPS gerekir. Sürüm sabitlemeleri: Hosting/OTLP 1.15.3, ASP.NET Core/SqlClient 1.15.2, Http 1.15.1; .NET8 uyumlu bakım sürümleridir. Tam URL, SQL metni ve parametre değerleri export öncesi ayıklanır; resource/route/host bilgileri işletim verisidir. Üçüncü tarafa gönderim için önceden yapılandırılmış varsayılan adres yoktur. Lokal sahte alıcıyla gerçek OTLP payload testi vardır.

## Yedek ve geri yükleme

Proje kökünde PowerShell:

```powershell
& .\04_AI_MODULE\.venv\Scripts\python.exe .\05_DEV_ENVIRONMENT\backup_restore.py backup
& .\04_AI_MODULE\.venv\Scripts\python.exe .\05_DEV_ENVIRONMENT\backup_restore.py drill
```

İkinci komut yeni yedek alır, SHA/CHECKSUM denetler, benzersiz ERP_Restore_Test_GUID veritabanına geri yükler, CHECKDB/kısıt/ledger kontrolü yapar ve yalnızca o test DB'sini siler. Sonuç `.local/restores/<GUID>/result.json` olur. Yalnızca proje `.local/backups` dizininden `--backup` seçilebilir. Kalıcı DB üzerine RESTORE/REPLACE desteği yoktur.

`register_backup_task.ps1` mevcut kullanıcıya ait, her gün 12:00'de ve oturum açıkken çalışan `RotaERP-Development-Backup` görevini kaydeder. Kaçırılan zaman oturumda telafi edilir; görev sistem hesabı veya yükseltilmiş yetki kullanmaz. Görev mevcutsa yalnızca aynı kurulumun komutu güncellenir. Yedekler otomatik silinmez; disk kapasitesini düzenli kontrol edin. `.local` dizinini kaynak ZIP'e eklemeyin; gerçek ortam yedekleri için cihaz dışı şifreli saklama ayrıca kurulmalıdır.

## CI, performans ve AI izleme

`run_ci_checks.ps1` kilitli NuGet restore, tüm izole regresyonlar, sentetik performans ve NuGet güvenlik taramasını çalıştırır. GitHub Actions Windows workflow'u aynı komutu kullanır; LocalDB/sqlcmd/ODBC18 ön koşulları doğrulanır. Bu çalışma GitHub'a proje yayımlamaz; uzak koşu sonucu varsayılmaz. Gerçek Keycloak genel testi yerel `run_general_checks.ps1` içindedir; izole CI testleri demo kimlik bilgisi gerektirmez. CI betiği yapılandırılmış yerel demo açıksa DLL kilidini önlemek için servisleri durdurur ve finally içinde yeniden başlatır; durmuş ortamı başlatmaz, kısmi ortamı açıklayıcı hatayla reddeder. Sonuç `.local/ci-checks-last.json` dosyasındadır.

Performans ayrı silinen LocalDB üzerinde 5.000 ürün/2.000 cari, sekiz eşzamanlı istemci ve 160 sayfalama/arama okumasıdır. Rapor `.local/performance-last.json` içerir. Bu bir yerel uygulama/SQL ölçümüdür; üretim HTTP kapasitesi veya kullanıcı sayısı garantisi değildir.

Gerçek veri geldiğinde `evaluate_history.py` kalite kapısı ve rolling değerlendirme korunur. `monitor_forecasts.py` aynı günlük gerçekleşen CSV'yi ve `tenant_id,product_id,issued_at,date,quantity` başlıklı tahmin CSV'sini kabul eder. Tahmin hedef UTC gününden önce üretilmiş olmalıdır; yinelenen ürün/gün reddedilir. MAE/RMSE/WAPE ile son7/önceki28 günlük satış ortalama değişimini raporlar. WAPE oran eşiği varsayılan0.30; rapor metrikleri yüzde birimindedir. Gerçek veri yokken `--source synthetic` kullanın. Araç SQL yazmaz, modeli otomatik değiştirmez ve yeni rapor dosyası ister.

```powershell
& .\04_AI_MODULE\.venv\Scripts\python.exe .\04_AI_MODULE\monitor_forecasts.py --history <daily.csv> --predictions <predictions.csv> --tenant <GUID> --as-of <yyyy-MM-dd> --source real --output <new-report.json>
```
