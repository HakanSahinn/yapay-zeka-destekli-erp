# Faz 3 doğrulama — 20 Kasım 2026

- Backend build: 0 hata, 0 uyarı.
- pip check: No broken requirements found.
- unittest: 10 başarılı; LocalDB/HTTP entegrasyon: 14 başarılı.
- 730 gün, 3 ürün, 731 fatura; stok/cari ledger mutabakatı ve kısmi hatada rollback doğrulandı.
- Ayrı ERP_Phase3_Test_<GUID> veritabanına migration uygulandı, koşu sonunda temizlendi. Uygulama/üretim veritabanına yazılmadı.

| Ürün | Validation ile seçilen | Test XGBoost MAE | Test referans MAE |
|---|---|---:|---:|
| Demo 1 | xgboost | 2.559 | 3.333 |
| Demo 2 | xgboost | 3.313 | 3.867 |
| Demo 3 | xgboost | 7.266 | 3.800 |

Üçüncü üründe XGBoost validation ile seçildi fakat son holdout testte referanstan kötü kaldı. Test sonucuna bakıp model seçimini değiştirmek test sızıntısı yaratacağından seçim korunmuştur. Bu durum üretimde model izleme ve referansa dönüş politikası gerektirir. Sentetik veri sonucu gerçek işletme başarısı değildir.

Çalıştırma: 04_AI_MODULE/run_checks.ps1; Python 3.11+, ODBC Driver 18, .NET/yerel dotnet-ef ve LocalDB gerekir. Koşucu kendi test veritabanını oluşturup temizler. requirements.txt doğrulanan bütün Python paket sürümlerini sabitler.

Ara metrik ve 30 günlük tahminler: 04_AI_MODULE/artifacts/Phase3_Evaluation.json. Nihai Model_Performans_Raporu.md, SQL çıktısı ve .NET MrpService entegrasyonu Faz 4 kapsamındadır.
