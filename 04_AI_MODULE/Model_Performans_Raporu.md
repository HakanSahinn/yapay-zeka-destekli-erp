# Model Performans Raporu

## Veri ve deney tasarımı

Üretim zamanı (UTC): 2026-12-27T18:57:02.933501+00:00
Kaynak: ayrı, koşu sonunda temizlenen LocalDB üzerinde sentetik satışlar. 2024-12-27–2026-12-26; 730 gün ve 3 ürün.

RNG seed=42. Hafta sonu düşüşü, yıllık mevsimsellik ve belirli kampanya günlerinde sıçrama içerir. Gerçek işletme verisi kullanılmadı.

İlk iki validation penceresi 30'ar gündür; model, ortalama validation MAE ile seçilir. Son 30 gün bağımsız holdout testidir. Eşitlikte seasonal naive seçilir. Test sonucu model seçimine geri beslenmez.

XGBoost: 160 ağaç, max_depth=3, learning_rate=0.05, reg:squarederror, hist, random_state=42, n_jobs=1. Özellikler: hafta günü, yıllık sin/cos, zaman eğilimi, 1/7/14/28 günlük gecikmeler ve önceki 7/28 gün ortalamaları.

Tahmin recursive 30 adımdır; gelecek günlerin gerçek satışları gecikme/ortalama özelliklerine eklenmez. Referans son haftanın tekrarından oluşur. Canlı tahmin, seçilen yaklaşımın bütün tamamlanmış geçmişe yeniden fit edilmesiyle üretilir.

## Son 30 günlük test metrikleri

| Ürün | Aday | MAE | RMSE | MAPE % | WAPE % |
|---|---|---:|---:|---:|---:|
| Demo 1 | xgboost | 5.998 | 7.132 | 52.016 | 47.229 |
| Demo 1 | seasonal_naive | 11.000 | 12.660 | 92.916 | 86.614 |
| Demo 2 | xgboost | 10.182 | 11.513 | 70.913 | 49.266 |
| Demo 2 | seasonal_naive | 21.900 | 23.927 | 125.440 | 105.968 |
| Demo 3 | xgboost | 7.581 | 9.446 | 27.213 | 23.939 |
| Demo 3 | seasonal_naive | 24.533 | 28.242 | 82.134 | 77.474 |

## Model seçimi ve zayıflıklar

| Ürün | Validation seçimi | XGBoost validation MAE | Referans validation MAE | Seçilen model testte referanstan kötü mü? |
|---|---|---:|---:|---|
| Demo 1 | xgboost | 2.915 | 4.050 | Hayır |
| Demo 2 | xgboost | 4.912 | 7.100 | Hayır |
| Demo 3 | xgboost | 4.396 | 6.967 | Hayır |

MAE ve RMSE ürün miktarı birimindedir. MAPE sıfır gerçek satış günlerini dışlar; dışlanan gün sayısı ham JSON'da bulunur. WAPE bütün günleri kapsar. MAPE/WAPE paydası sıfırsa null kullanılır; sıfır günleri keyfi epsilon ile doldurulmaz.

ModelUnderperformsBaseline alanı, seçilen modelin son test MAE'si referanstan kötüyse planlayıcıya bunu bildirir. Bu uyarı seçim sürecini holdout'a göre geriye dönük değiştirmez. Üretimde izleme ve yeniden eğitim politikası gerekir.

## Sınırlar ve tekrar üretim

Sentetik başarı gerçek işletme başarısı değildir. Stok tükenmesinden kaynaklı gözlenemeyen kayıp talep modellenmez. Gelecek kampanya planı entegrasyonu yoktur. Güven aralığı/olasılıksal emniyet stoğu ve çoklu depo/kur modeli bu sürümde yoktur. Satın alma siparişi ve kısmi mal kabul takibi backend içinde mevcuttur.

MRP yalnızca öneri üretir: max(0, tedarik süresi içindeki tahmini satış + kritik stok - mevcut stok - teyitli giriş miktarı). Sipariş tabanlı uç açık siparişlerin tedarik penceresindeki kalan miktarını kullanır; manuel uç planlayıcı girdisini kullanır. İki kaynak birlikte toplanmaz. Miktar, adetle sayılan birimlerde tam sayıya, KG, LİTRE ve METRE gibi ölçülen birimlerde dört ondalığa yukarı yuvarlanır. Gelen mal miktarı, ilgili süre içinde varacak teyitli toplamdır; zaman bazlı teslimat/stockout simülasyonu yapılmaz.

Tam akış için 01_DOKUMANTASYON/run_full_checks.ps1 çalıştırılır. requirements.txt bütün Python sürümlerini sabitler. Phase4_Evaluation.json tam fold/test metriklerini, günlük tahminleri ve veri manifestini içerir; Mrp_E2E_Result.json doğrulanmış önerileri içerir.

Teknik kaynaklar: [XGBoost API](https://xgboost.readthedocs.io/en/stable/python/python_api.html), [zaman sıralı değerlendirme](https://scikit-learn.org/stable/modules/generated/sklearn.model_selection.TimeSeriesSplit.html).
