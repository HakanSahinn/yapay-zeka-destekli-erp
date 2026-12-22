# Faz 4 doğrulama — 20 Kasım 2026

- Backend build: 0 hata, 0 uyarı. Migration-model farkı yok.
- pip check: bağımlılık uyumsuzluğu yok.
- Mevcut ledger/JWT regresyon kontrolleri: 26 başarılı.
- Python model/yapılandırma testleri: 10 başarılı.
- Tahmin istemcisi ve canlı MRP kontrolleri: toplam 45 başarılı (26 bağlantısız + 19 canlı).
- Toplam: 81 başarılı kontrol.
- Database_Design_and_Scripts.sql gerçek boş test DB'sine iki kez başarıyla uygulandı; gerekli filtreli indeks oturum ayarları dosyada yer alıyor.
- İmzalı test JWT'si -> .NET HTTP -> HttpClient -> Python HTTP -> MSSQL -> satın alma önerisi doğrulandı.
- Eski/eksik/yanlış tenant veya ürüne ait AI yanıtı, süre aşımı, kapasite ve bağlantı hataları sıfır talep olarak kabul edilmedi.
- Stok sürümünün hesaplama sırasında değişmesi 409 ile reddedildi. MRP fatura/hareket veya stok mutasyonu oluşturmadı.
- Koşuların ayrı test veritabanları temizlendi; uygulama/üretim DB'sine yazılmadı. Test servisleri kapatıldı.

## Demo önerileri

30 günlük tahmin, stok 100 ve kritik stok 50 ile; teyitli giriş sıfır:

| Ürün | Tahmini satış (yaklaşık) | Satın alma (yaklaşık) | Model uyarısı |
|---|---:|---:|---|
| DEMO-P1 | 425.02 | 375.02 | Hayır |
| DEMO-P2 | 622.55 | 572.55 | Hayır |
| DEMO-P3 | 1029.57 | 979.57 | Evet: holdout MAE referanstan kötü |

Tam dört ondalıklı miktarlar 04_AI_MODULE/artifacts/Mrp_E2E_Result.json içindedir. Model_Performans_Raporu.md adayların MAE/RMSE/MAPE/WAPE metriklerini ve sınırlamaları içerir.

## Sınırlar

Veri sentetiktir; gerçek işletme performansını kanıtlamaz. JWT imza/rol/tenant hattı yerel test anahtarıyla doğrulandı; gerçek kurum sağlayıcısı bağlanmadı. Açık sipariş tablosu bulunmadığından teyitli giriş miktarı planlayıcı girdisidir. MRP salt okunur öneridir; reçete bazlı üretim MRP'si veya otomatik sipariş akışı değildir. Yük/stres testi, gerçek tedarikçi teslimat modeli ve üretime dağıtım yapılmadı.

Tekrar üretim: 01_DOKUMANTASYON/run_full_checks.ps1.