# Model Performans Raporu

## Veri ve deney tasarımı

Üretim zamanı (UTC): 2026-12-22T21:16:39.907873+00:00
Kaynak: ayrı, koşu sonunda temizlenen LocalDB üzerinde sentetik satışlar. 2024-12-23–2026-12-22; 730 gün ve 3 ürün.

RNG seed=42. Hafta sonu düşüşü, yıllık mevsimsellik ve belirli kampanya günlerinde sıçrama içerir. Gerçek işletme verisi kullanılmadı.

İlk iki validation penceresi 30'ar gündür; model, ortalama validation MAE ile seçilir. Son 30 gün bağımsız holdout testidir. Eşitlikte seasonal naive seçilir. Test sonucu model seçimine geri beslenmez.

XGBoost: 160 ağaç, max_depth=3, learning_rate=0.05, reg:squarederror, hist, random_state=42, n_jobs=1. Özellikler: hafta günü, yıllık sin/cos, zaman eğilimi, 1/7/14/28 günlük gecikmeler ve önceki 7/28 gün ortalamaları.

Tahmin recursive 30 adımdır; gelecek günlerin gerçek satışları gecikme/ortalama özelliklerine eklenmez. Referans son haftanın tekrarından oluşur. Canlı tahmin, seçilen yaklaşımın bütün tamamlanmış geçmişe yeniden fit edilmesiyle üretilir.

## Son 30 günlük test metrikleri

| Ürün | Aday | MAE | RMSE | MAPE % | WAPE % |
|---|---|---:|---:|---:|---:|
| Demo 1 | xgboost | 4.690 | 5.790 | 34.293 | 31.477 |
| Demo 1 | seasonal_naive | 5.033 | 6.829 | 37.548 | 33.781 |
| Demo 2 | xgboost | 13.765 | 14.687 | 86.617 | 56.489 |
| Demo 2 | seasonal_naive | 12.600 | 17.035 | 71.178 | 51.710 |
| Demo 3 | xgboost | 11.098 | 13.286 | 35.492 | 30.942 |
| Demo 3 | seasonal_naive | 15.067 | 20.432 | 45.253 | 42.007 |

## Model seçimi ve zayıflıklar

| Ürün | Validation seçimi | XGBoost validation MAE | Referans validation MAE | Seçilen model testte referanstan kötü mü? |
|---|---|---:|---:|---|
| Demo 1 | xgboost | 2.280 | 3.450 | Hayır |
| Demo 2 | xgboost | 3.569 | 5.367 | Evet |
| Demo 3 | xgboost | 3.740 | 4.483 | Hayır |

MAE ve RMSE ürün miktarı birimindedir. MAPE sıfır gerçek satış günlerini dışlar; dışlanan gün sayısı ham JSON'da bulunur. WAPE bütün günleri kapsar. MAPE/WAPE paydası sıfırsa null kullanılır; sıfır günleri keyfi epsilon ile doldurulmaz.

ModelUnderperformsBaseline alanı, seçilen modelin son test MAE'si referanstan kötüyse planlayıcıya bunu bildirir. Bu uyarı seçim sürecini holdout'a göre geriye dönük değiştirmez. Üretimde izleme ve yeniden eğitim politikası gerekir.

## Sınırlar ve tekrar üretim

Sentetik başarı gerçek işletme başarısı değildir. Stok tükenmesinden kaynaklı gözlenemeyen kayıp talep modellenmez. Gelecek kampanya planı entegrasyonu yoktur. Güven aralığı/olasılıksal emniyet stoğu ve çoklu depo/kur modeli bu sürümde yoktur. Satın alma siparişi ve kısmi mal kabul takibi backend içinde mevcuttur.

MRP yalnızca öneri üretir: max(0, tedarik süresi içindeki tahmini satış + kritik stok - mevcut stok - teyitli giriş miktarı). Sipariş tabanlı uç açık siparişlerin tedarik penceresindeki kalan miktarını kullanır; manuel uç planlayıcı girdisini kullanır. İki kaynak birlikte toplanmaz. Miktar, adetle sayılan birimlerde tam sayıya, KG, LİTRE ve METRE gibi ölçülen birimlerde dört ondalığa yukarı yuvarlanır. Gelen mal miktarı, ilgili süre içinde varacak teyitli toplamdır; zaman bazlı teslimat/stockout simülasyonu yapılmaz.

Tam akış için 01_DOKUMANTASYON/run_full_checks.ps1 çalıştırılır. requirements.txt bütün Python sürümlerini sabitler. Phase4_Evaluation.json tam fold/test metriklerini, günlük tahminleri ve veri manifestini içerir; Mrp_E2E_Result.json doğrulanmış önerileri içerir.

Teknik kaynaklar: [XGBoost API](https://xgboost.readthedocs.io/en/stable/python/python_api.html), [zaman sıralı değerlendirme](https://scikit-learn.org/stable/modules/generated/sklearn.model_selection.TimeSeriesSplit.html).
